using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Starts automatically when you press Play in any scene.
// Builds a night-time US street intersection from the ART kits, then runs the game:
// main menu, heroes, enemies, loot, saves.
public partial class GameBootstrap : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<GameBootstrap>() == null)
            new GameObject("Game Bootstrap").AddComponent<GameBootstrap>();
    }

    const string BuildingsFolder = "Assets/ART/buildings";
    const string CarsFolder = "Assets/ART/cars";
    const string CharactersFolder = "Assets/ART/humans/Base Characters/Unity";
    const string HairFolder = "Assets/ART/humans/Hairstyles/Origin at 0/FBX (Unity)";
    const string AnimationsFile = "Assets/ART/Animation Library/Unity/UAL1_Standard.fbx";


    GameObject[] buildings, cars, bodies;
    GameObject maleBody, femaleBody;
    readonly Dictionary<EnemyKind, GameObject[]> cultModels = new Dictionary<EnemyKind, GameObject[]>();
    GameObject cultLeader;
    GameObject[] townsfolk = new GameObject[0];
    static readonly string[] TownsfolkNames = { "OfficeWoman", "Courier", "OldMan", "Student", "Dad", "Farmer", "Fisherman", "Trucker" };
    readonly Dictionary<string, GameObject> hair = new Dictionary<string, GameObject>();

    Transform world;
    GameObject player;
    EnemySpawner spawner;
    IsometricCamera iso;
    GameUI ui;
    MapSystem map;
    OcclusionFader fader;
    public MapSystem Map => map;
    Coroutine gameOverRoutine;

    public PlayerStats Stats { get; private set; }
    public bool InGame => player != null;
    public Health PlayerHealth => player ? player.GetComponent<Health>() : null;
    public PlayerController Controller => player ? player.GetComponent<PlayerController>() : null;
    public PlayerCombat Combat => player ? player.GetComponent<PlayerCombat>() : null;
    public Transform PlayerTransform => player ? player.transform : null;

    void Start()
    {
        UIKit.LoadFonts();
        LoadArt();
        BuildCamera();
        SoundFX.Init();
        map = gameObject.AddComponent<MapSystem>();
        BuildStage(StageDef.All[0]);

        Showcase = HeroShowcase.Create(this);
        ui = gameObject.AddComponent<GameUI>();
        ui.Init(this);
        EnemyAI.OnDiedAt += OnEnemyDied;
        Stash.OnOpen += OnStashOpened;
        BreakableCrate.OnBroken += OnCrateBroken;
        LootDrop.OnPickup += OnPickup;
        GoldDrop.OnPickup += OnGoldPickup;
        Civilian.OnRescued += OnCivilianRescued;
        Vendor.OnTalk += OnVendorTalk;
        Companion.OnTalk += OnAdaTalk;
        BossAI.Announce = msg => ui.ShowBanner("", msg);
        ui.ShowIntro(ui.ShowMainMenu);
    }

    void OnDestroy()
    {
        EnemyAI.OnDiedAt -= OnEnemyDied;
        Stash.OnOpen -= OnStashOpened;
        BreakableCrate.OnBroken -= OnCrateBroken;
        LootDrop.OnPickup -= OnPickup;
        Time.timeScale = 1f;
    }

    // ---------- Art loading ----------

    void LoadArt()
    {
        buildings = LoadModels(BuildingsFolder);
        ComicLook.Walls(buildings);
        cars = LoadModels(CarsFolder);
        maleBody = LoadModel(CharactersFolder + "/Superhero_Male_FullBody.fbx");
        femaleBody = LoadModel(CharactersFolder + "/Superhero_Female_FullBody.fbx");
        var list = new List<GameObject>();
        if (maleBody) list.Add(maleBody);
        if (femaleBody) list.Add(femaleBody);
        bodies = list.ToArray();
        foreach (string n in new[] { "Hair_Buzzed", "Hair_Beard", "Hair_Long", "Hair_Buns", "Hair_SimpleParted", "Hair_BuzzedFemale", "Eyebrows_Regular", "Eyebrows_Female" })
            hair[n] = LoadModel(HairFolder + "/" + n + ".fbx");
        AnimLibrary.Load(AnimationsFile);
        GunLibrary.Load("Assets/ART/Guns");
        foreach (HeroDef h in HeroDef.All)
        {
            if (string.IsNullOrEmpty(h.modelFile)) continue;
            GameObject m = LoadModel(HeroesFolder + "/" + h.modelFile + ".fbx");
            if (!m) continue;
            heroModels[h.modelFile] = m;
            bool rigged = FindBone(m.transform, "hand_r") && FindBone(m.transform, "neck_01");
            Debug.Log(rigged
                ? $"[Azazel] Custom model for {h.name}: {h.modelFile}.fbx"
                : $"[Azazel] {h.modelFile}.fbx has no Quaternius skeleton (hand_r / neck_01 missing): it will load, but animations won't move it.");
        }

        enemyModels.Clear();
        foreach (EnemyKind k in System.Enum.GetValues(typeof(EnemyKind)))
        {
            GameObject m = LoadModel(EnemiesFolder + "/" + k + ".fbx");
            if (m) enemyModels[k] = m;
        }
        foreach (string f in MeleeLibrary.Files) MeleeLibrary.Register(f, LoadModel("Assets/ART/Weapons/" + f + ".fbx"));
        foreach (string f in KitModels.Files) KitModels.Register(f, LoadModel("Assets/ART/Weapons/" + f + ".fbx"));
        bossModels.Clear();
        for (int act = 0; act < StageDef.Acts.Length; act++)
        {
            GameObject m = LoadModel(EnemiesFolder + "/Boss" + act + ".fbx");
            if (m) bossModels[act] = m;
        }
        Debug.Log($"[Azazel] Loaded {enemyModels.Count} enemy models and {bossModels.Count} boss models.");

        // The Order of the Gate (ART/Cult) wears the demons' roles: an acolyte fights like a possessed, a zealot shoots
        // like a spitter, chanters and ritualists rally the others like a howler, a bailiff is a brute; Grey Coat leads.
        cultModels.Clear();
        void Cult(EnemyKind k, params string[] names)
        {
            var found = new List<GameObject>();
            foreach (string n in names) { GameObject m = LoadModel("Assets/ART/Cult/Cult_" + n + ".fbx"); if (m) found.Add(m); }
            if (found.Count > 0) cultModels[k] = found.ToArray();
        }
        Cult(EnemyKind.Possessed, "Acolyte");
        Cult(EnemyKind.Spitter, "Zealot");
        Cult(EnemyKind.Howler, "Chanter", "Ritualist");
        Cult(EnemyKind.Brute, "Bailiff");
        cultLeader = LoadModel("Assets/ART/Cult/Cult_GreyCoat.fbx");
        // The townspeople to rescue (ART/Townsfolk): each one sculpted and painted. Loaded one by one so each gets its
        // painted texture (Civ_X.fbx + Civ_X_tex.png), like every other sculpted figure.
        var folk = new List<GameObject>();
        foreach (string n in TownsfolkNames) { GameObject m = LoadModel("Assets/ART/Townsfolk/Civ_" + n + ".fbx"); if (m) folk.Add(m); }
        townsfolk = folk.ToArray();
        Debug.Log($"[Azazel] Loaded {cultModels.Count} cult roles and {townsfolk.Length} townsfolk.");
        LoadStoryModels();

        // Each region's own landmark building (ART/Landmarks/Act0..Act5) and its own cars (ART/Vehicles).
        landmarks.Clear();
        for (int act = 0; act < StageDef.Acts.Length; act++)
        {
            GameObject m = LoadModel("Assets/ART/Landmarks/Act" + act + ".fbx");
            if (m) landmarks[act] = m;
        }
        regionCars.Clear();
        foreach (string n in new[] { "Taxi", "Police", "Wagon", "Pickup", "Camper", "Convertible" })
        {
            GameObject m = LoadModel("Assets/ART/Vehicles/" + n + ".fbx");
            if (m) regionCars[n] = m;
        }
        Debug.Log($"[Azazel] Loaded {landmarks.Count} landmark buildings and {regionCars.Count} region cars.");
        // Sculpted props (ART/Props): trees, rocks, cacti, crates, bins, hay.
        Props.Models.Clear();
        foreach (string n in Props.ModelNames)
        {
            GameObject m = LoadModel("Assets/ART/Props/" + n + ".fbx");
            if (m) Props.Models[n] = m;
        }
        Debug.Log($"[Azazel] Loaded {Props.Models.Count} sculpted props.");

        Debug.Log($"[Azazel] Loaded {buildings.Length} buildings, {cars.Length} cars, {bodies.Length} characters.");
    }

    readonly Dictionary<int, GameObject> landmarks = new Dictionary<int, GameObject>();
    readonly Dictionary<string, GameObject> regionCars = new Dictionary<string, GameObject>();
    static readonly float[] LandmarkHeight = { 13f, 8.5f, 12f, 7.5f, 6.5f, 12f };   // theater, house, barn + silo, bayou store, gas station, mission villa
    static readonly string[][] CarsOfRegion =
    {
        new[] { "Taxi", "Taxi", "Police" }, new[] { "Wagon", "Wagon", "Police" }, new[] { "Pickup", "Wagon" },
        new[] { "Pickup" }, new[] { "Camper", "Pickup" }, new[] { "Convertible", "Wagon" },
    };
    int landmarksPlaced;

    const string HeroesFolder = "Assets/ART/Heroes";
    const string EnemiesFolder = "Assets/ART/Enemies";
    readonly Dictionary<EnemyKind, GameObject> enemyModels = new Dictionary<EnemyKind, GameObject>();
    readonly Dictionary<int, GameObject> bossModels = new Dictionary<int, GameObject>();   // one per region: ART/Enemies/Boss0.fbx ... Boss5.fbx
    readonly Dictionary<string, GameObject> heroModels = new Dictionary<string, GameObject>();
    readonly Dictionary<string, GameObject> npcModels = new Dictionary<string, GameObject>();   // ART/NPCs/Healer.fbx, Gunsmith.fbx, Outfitter.fbx
    GameObject NpcModel(string name)
    {
        if (!npcModels.TryGetValue(name, out GameObject m)) npcModels[name] = m = LoadModel("Assets/ART/NPCs/" + name + ".fbx");
        return m;
    }

    // The hero's own model from ART/Heroes, if one was added.
    GameObject HeroModel(HeroDef h) =>
        !string.IsNullOrEmpty(h.modelFile) && heroModels.TryGetValue(h.modelFile, out GameObject m) ? m : null;

    static Transform FindBone(Transform t, string name)
    {
        if (t.name.ToLower() == name) return t;
        foreach (Transform c in t) { Transform r = FindBone(c, name); if (r) return r; }
        return null;
    }

    GameObject Hair(string name) => hair.TryGetValue(name, out GameObject g) ? g : null;

    static GameObject LoadModel(string path)
    {
        // Sculpted models keep their painted texture in a picture next to the model: Siren.fbx + Siren_tex.png.
        bool fbx = path.EndsWith(".fbx");
        string texPath = fbx ? path.Substring(0, path.Length - 4) + "_tex.png" : null;
        GameObject g = null;
        Texture2D tex = null, tex2 = null;
        string tex2Path = fbx ? path.Substring(0, path.Length - 4) + "_tex2.png" : null;   // used by the materials called Tex2
        if (ArtCatalog.Active)
        {
            g = ArtCatalog.Model(path);
            if (g && fbx) { tex = ArtCatalog.Texture(texPath); tex2 = ArtCatalog.Texture(tex2Path); }
        }
#if UNITY_EDITOR
        else
        {
            g = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (g && fbx)
            {
                // Full quality for the painted textures: no compression, sharp at a slant.
                TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (ti && (ti.textureCompression != TextureImporterCompression.Uncompressed || ti.maxTextureSize < 4096 || ti.anisoLevel < 8))
                {
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    ti.maxTextureSize = 4096;
                    ti.anisoLevel = 8;
                    ti.filterMode = FilterMode.Trilinear;
                    ti.SaveAndReimport();
                }
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                TextureImporter ti2 = AssetImporter.GetAtPath(tex2Path) as TextureImporter;
                if (ti2 && (ti2.textureCompression != TextureImporterCompression.Uncompressed || ti2.maxTextureSize < 2048 || ti2.anisoLevel < 8))
                {
                    ti2.textureCompression = TextureImporterCompression.Uncompressed;
                    ti2.maxTextureSize = 2048;
                    ti2.anisoLevel = 8;
                    ti2.filterMode = FilterMode.Trilinear;
                    ti2.SaveAndReimport();
                }
                tex2 = AssetDatabase.LoadAssetAtPath<Texture2D>(tex2Path);
            }
        }
#endif
        if (g && tex)
        {
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials)
                    if (m && m.HasProperty("_MainTex"))
                    {
                        m.mainTexture = tex2 && m.name.StartsWith("Tex2") ? tex2 : tex;
                        if (m.HasProperty("_Color")) m.color = Color.white;
                        ComicLook.Figure(m);   // the model as it was painted; the comic figure shader only when SETTINGS > COMIC LOOK is on
                    }
        }
        return g;
    }

    static GameObject[] LoadModels(string folder)
    {
        if (ArtCatalog.Active) return ArtCatalog.Folder(folder);
        var result = new List<GameObject>();
#if UNITY_EDITOR
        if (AssetDatabase.IsValidFolder(folder))
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                GameObject g = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (g) result.Add(g);
            }
#endif
        return result.ToArray();
    }

    // ---------- World ----------

    void BuildLighting()
    {
        StageDef s = stage;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = s.ambient;
        InkEffect.FitExposure(s.sunIntensity, s.ambient);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = s.sky;
        RenderSettings.fogStartDistance = s.fogStart;
        RenderSettings.fogEndDistance = s.fogEnd;
        if (Camera.main) Camera.main.backgroundColor = s.sky;

        Light moon = null;
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { moon = l; break; }
        if (!moon)
        {
            moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
        }
        LightningFlash storm = moon.GetComponent<LightningFlash>();
        if (storm) DestroyImmediate(storm);   // only the storm stage keeps lightning
        moon.color = s.sun;
        moon.intensity = s.sunIntensity;
        moon.shadows = LightShadows.Soft;
        moon.transform.rotation = Quaternion.Euler(s.sunPitch, -35f, 0f);
        sun = moon;
    }

    static int Stories(string name)
    {
        return name.Length > 0 && char.IsDigit(name[0]) ? name[0] - '0' : 2;
    }

    // Half the cars on a street are the region's own (taxis in the city, pickups in the heartland...), the rest come from the general kit.
    GameObject PickCar()
    {
        string[] names = CarsOfRegion[Mathf.Clamp(stage.act, 0, CarsOfRegion.Length - 1)];
        if (stage.side) names = new[] { "Convertible", "Taxi" };
        if (cars.Length == 0 || UnityEngine.Random.value < 0.55f)
        {
            string n = names[UnityEngine.Random.Range(0, names.Length)];
            if (regionCars.TryGetValue(n, out GameObject own)) return own;
        }
        return cars.Length > 0 ? cars[UnityEngine.Random.Range(0, cars.Length)] : null;
    }

    void Lamp(Vector3 basePos, Vector3 towardRoad, Color color)
    {
        GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        p.name = "Lamp Post";
        p.transform.SetParent(world, false);
        p.transform.position = basePos + Vector3.up * 3f;
        p.transform.localScale = new Vector3(0.18f, 3f, 0.18f);
        p.GetComponent<Renderer>().material.color = color;

        Vector3 headPos = basePos + Vector3.up * 6f + towardRoad * 1.2f;
        GameObject head = Box("Lamp Head", headPos, new Vector3(0.9f, 0.2f, 0.5f), new Color(1f, 0.85f, 0.6f));
        head.GetComponent<Collider>().enabled = false;
        p.AddComponent<Fadeable>().extra.Add(head.GetComponent<Renderer>());

        Light l = new GameObject("Lamp Light").AddComponent<Light>();
        l.transform.SetParent(world, false);
        l.transform.position = headPos + Vector3.down * 0.4f;
        l.type = LightType.Point;
        l.range = 16f;
        l.intensity = 2.2f;
        l.color = new Color(1f, 0.72f, 0.42f);
        l.enabled = stage.night || stage.sunPitch < 25f;
        if (!l.enabled) head.GetComponent<Renderer>().material.color = new Color(0.6f, 0.6f, 0.55f);
    }

    GameObject Box(string name, Vector3 pos, Vector3 size, Color color)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(world, false);
        g.transform.position = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().material.color = color;
        return g;
    }

    // ---------- Stage boundaries ----------

    // ---------- Game flow ----------

    public HeroShowcase Showcase { get; private set; }

    public void NewGame(int heroIndex, string heroName)
    {
        EndSession();
        HeroDef h = HeroDef.All[heroIndex];
        var d = new SaveData { heroIndex = heroIndex, heroName = heroName, level = 1, difficulty = Difficulty.Current };
        d.equipped.Add(ItemGenerator.Starter((int)h.style));
        d.inventory.Add(ItemGenerator.Generate((int)h.style, 1, 0.2f, null, Rarity.Magic));
        d.inventory.Add(ItemGenerator.Generate((int)h.style, 1, 0.2f, ItemSlot.Chest, Rarity.Common));
        BeginSession(d);
        ui.Toast(h.style == CombatStyle.Summoner
            ? "You built the RIFT CALLER. Press T to open a portal back to town."
            : "THE DOCTOR gave you the RIFT CALLER. Press T to open a portal back to town.", UIKit.Bone);
        ui.TutorialOnFirstGame();
    }

    public bool LoadGame(int slot)
    {
        SaveData d = SaveSystem.Load(slot);
        if (d == null) return false;
        EndSession();
        Difficulty.Current = d.difficulty;
        BeginSession(d);
        return true;
    }

    public void SaveGame(int slot)
    {
        if (Stats) SaveSystem.Save(slot, Stats, RememberSpot);
    }

    void BeginSession(SaveData d)
    {
        HeroDef h = HeroDef.All[Mathf.Clamp(d.heroIndex, 0, HeroDef.All.Length - 1)];
        BuildPlayer(h);

        Stats = player.AddComponent<PlayerStats>();
        Stats.hero = h;
        Stats.heroIndex = d.heroIndex;
        Stats.heroName = d.heroName;
        Stats.level = Mathf.Max(1, d.level);
        Stats.xp = d.xp;
        Stats.gold = d.gold;
        Wallet.Load(d);
        Stats.kills = d.kills;
        Stats.potions = Mathf.Clamp(d.potions, 0, Stats.maxPotions);
        Stats.stage = StageDef.Demo ? Mathf.Clamp(d.stage, 0, StageDef.PlayableCount - 1) : Mathf.Clamp(d.stage, 0, StageDef.All.Length - 1);
        Stats.storySeen = d.storySeen;
        Stats.unlockedStage = Mathf.Clamp(Mathf.Max(d.unlockedStage, Stats.stage), 0, StageDef.PlayableCount - 1);
        player.AddComponent<SkillTree>().LoadIds(d.skills);
        foreach (Item it in d.equipped)
            if (it != null && !string.IsNullOrEmpty(it.name)) Stats.equipped[(int)it.slot] = it;
        foreach (Item it in d.inventory)
            if (it != null && !string.IsNullOrEmpty(it.name)) Stats.inventory.Add(it);
        // An older save may hold a shield beside a two-handed weapon: the shield goes back in the bag.
        Item held = Stats.equipped[(int)ItemSlot.Weapon];
        if (held != null && held.TwoHanded && Stats.equipped[(int)ItemSlot.Offhand] != null)
        {
            Stats.inventory.Add(Stats.equipped[(int)ItemSlot.Offhand]);
            Stats.equipped[(int)ItemSlot.Offhand] = null;
        }
        Stats.ammo = d.ammo;
        if (d.grenades != null && d.grenades.Length == 3) Stats.grenades = d.grenades;
        Stats.rockets = d.rockets;
        Stats.grenadeType = Mathf.Clamp(d.grenadeType, 0, 2);
        Stats.story = d.story;
        Stats.adaBrief = d.adaBrief;
        Stats.npcJobs = d.npcJobs;

        Stats.OnChanged += ApplyStats;
        Stats.OnLevelUp += lvl =>
        {
            PlayerHealth.SetMax(Stats.MaxHealth);
            ui.Toast($"LEVEL {lvl}  ·  SKILL POINT READY (K)", Item.RarityColor(Rarity.Legendary));
            ui.Guide("levelup", "LEVEL UP!", "You gained a level: your life and your damage went up, and you were healed to full.",
                "Every level gives one skill point. Press K to open the skill tree and spend it: point at a skill to read what it does, click to learn it.",
                "The possessed grow with you. Better gear (I) and well-spent skill points are what keep you ahead of them.");
            SoundFX.Play(SoundFX.LevelUp, player.transform.position, 0.8f);
            if (lvl % 3 == 0) HeroSays(1);
        };

        iso.target = player.transform;
        fader.target = player.transform;
        Controller.cam = iso.transform;
        LootDrop.player = player.transform;
        HealthOrb.player = player.transform;
        GoldDrop.player = player.transform;
        AmmoPickup.player = player.transform;
        Civilian.player = player.transform;
        Portal.player = player.transform;
        Building.player = player.transform;
        Vendor.player = player.transform;
        ApplyStats();
        PlayerHealth.SetMax(Stats.MaxHealth);
        Time.timeScale = 1f;
        bool back = d.hasSpot && !d.startInField;
        LoadStage(Stats.stage, back ? d.inTown : !d.startInField);
        if (back) ReturnToSpot(d);
    }

    public void EndSession()
    {
        if (gameOverRoutine != null) StopCoroutine(gameOverRoutine);
        gameOverRoutine = null;
        ClearEnemies();
        foreach (RobotDrone d in RobotDrone.All.ToArray()) if (d) Destroy(d.gameObject);
        if (DoctorTurret.Current) Destroy(DoctorTurret.Current.gameObject);
        RobotDrone.Focus = null;
        foreach (LootDrop l in LootDrop.All.ToArray()) if (l) Destroy(l.gameObject);
        foreach (HealthOrb o in HealthOrb.All.ToArray()) if (o) Destroy(o.gameObject);
        foreach (GoldDrop g in GoldDrop.All.ToArray()) if (g) Destroy(g.gameObject);
        foreach (AmmoPickup a in AmmoPickup.All.ToArray()) if (a) Destroy(a.gameObject);
        foreach (SmokeCloud c in SmokeCloud.All.ToArray()) if (c) Destroy(c.gameObject);
        DoctorMech.ClearAll();
        GoldDrop.player = null;
        foreach (Civilian c in Civilian.All.ToArray()) if (c) Destroy(c.gameObject);
        Civilian.player = null;
        if (spawner) Destroy(spawner.gameObject);
        ClearStageState();
        if (player) Destroy(player);
        player = null;
        Stats = null;
        if (map) map.player = null;
        ui.ClearHud();
        iso.target = null;
        fader.target = null;
    }

    void ApplyStats()
    {
        if (!player || !Stats) return;
        Health h = PlayerHealth;
        h.armor = Stats.Armor;
        h.SetMaxKeepRatio(Stats.MaxHealth);
        Controller.moveSpeed = Stats.MoveSpeed;
        EquipmentVisuals ev = player.GetComponent<EquipmentVisuals>();
        if (ev) ev.Refresh(Stats);
        // The stance follows the weapon: a long gun is held with both hands.
        CharacterAnimator ca = player.GetComponent<CharacterAnimator>();
        if (ca)
        {
            Item weapon = Stats.equipped[(int)ItemSlot.Weapon];
            PlayerCombat pc = Combat;
            ca.SetIdle(pc && pc.peaceful ? "Idle_Loop" : Stats.hero.IdleFor(weapon));
            ca.SetAttack(Stats.hero.AttackFor(weapon));
        }
        ui.RefreshHud();
    }

    void OnEnemyDied(Vector3 pos)
    {
        if (!Stats) return;
        DifficultyTier tier = Difficulty.Tier;
        Stats.kills++;
        CountStageKill(pos);
        if (!InTown) JobCount(VendorKind.Gunsmith);
        float leech = Stats.Total(Stat.LifeOnKill);
        // Skill tree: healing on every kill, and the Brute's Rampage.
        SkillTree tree = Stats.Tree;
        if (tree && PlayerHealth)
        {
            float pct = tree.Special("b.wind") + tree.Special("d.leech");
            leech += PlayerHealth.maxHealth * pct / 100f;
            if (Combat) Combat.OnKill();
        }
        if (leech > 0f && PlayerHealth && !PlayerHealth.IsDead) PlayerHealth.Heal(leech);
        GoldDrop.Spawn(Mathf.Max(1, Mathf.RoundToInt(UnityEngine.Random.Range(3, 10) * (1f + tier.rewardBonus) * (1f + 0.15f * Stats.level) * EnemyDropScale)), pos);
        float xp = 14f * (1f + tier.rewardBonus) * (1f + 0.1f * Stats.level);
        Stats.AddXp(xp);
        DamageText.SpawnText(pos, $"+{Mathf.RoundToInt(xp)} XP", new Color(0.75f, 0.55f, 1f), 0.035f);
        if (UnityEngine.Random.value < 0.14f) HealthOrb.Spawn(pos);
        DropAmmo(pos, 0.3f, 0.08f, 0.025f);
        if (UnityEngine.Random.value < (0.25f + tier.lootLuck * 0.2f) * EnemyDropScale)
            LootDrop.Spawn(ItemGenerator.Generate((int)Stats.hero.style, Stats.level, tier.lootLuck), pos);
    }

    // Enemies drop 30% fewer items and 30% less money (design change, Nov 2026). Stage bosses keep their set rewards.
    public const float EnemyDropScale = 0.7f;

    // ---------- Things left behind: stashes to open and gear lying on the sidewalks ----------

    // Clothing and accessories only: the things a person drops when they run.
    static readonly ItemSlot[] WornSlots = { ItemSlot.Helm, ItemSlot.Chest, ItemSlot.Gloves, ItemSlot.Boots, ItemSlot.Amulet, ItemSlot.Ring, ItemSlot.Offhand };

    Item RandomWornItem(float luck)
    {
        ItemSlot slot = WornSlots[UnityEngine.Random.Range(0, WornSlots.Length)];
        return ItemGenerator.Generate((int)Stats.hero.style, Mathf.Max(Stats.level, stage.Level - 1), luck, slot);
    }

    void ScatterLeftBehind(int stashes, int looseItems)
    {
        Stash.player = player.transform;
        for (int i = 0; i < stashes; i++) Stash.Create(world, RandomSidewalkPoint());
        for (int i = 0; i < looseItems; i++) LootDrop.Spawn(RandomWornItem(Difficulty.Tier.lootLuck), RandomSidewalkPoint());
        for (int i = 0; i < 10; i++) Props.BreakableCrateAt(world, RandomSidewalkPoint(), UnityEngine.Random.Range(0.9f, 1.3f));
    }

    // A smashed crate: often a little money, sometimes a piece of gear or a weapon, now and then a health orb.
    void OnCrateBroken(BreakableCrate c)
    {
        if (!Stats || !c) return;
        Vector3 p = c.transform.position;
        DifficultyTier tier = Difficulty.Tier;
        if (UnityEngine.Random.value < 0.6f)
        {
            int n = UnityEngine.Random.value < 0.4f ? 2 : 1;
            for (int i = 0; i < n; i++) GoldDrop.Spawn(Mathf.RoundToInt(UnityEngine.Random.Range(5, 14) * (1f + tier.rewardBonus) * (1f + 0.15f * Stats.level)), p);
        }
        float roll = UnityEngine.Random.value;
        if (roll < 0.18f) LootDrop.Spawn(RandomWornItem(0.15f + tier.lootLuck), p + Vector3.right * 0.6f);
        else if (roll < 0.28f) LootDrop.Spawn(ItemGenerator.Generate((int)Stats.hero.style, Stats.level, 0.15f + tier.lootLuck, ItemSlot.Weapon), p + Vector3.right * 0.6f);
        if (UnityEngine.Random.value < 0.1f) HealthOrb.Spawn(p);
        DropAmmo(p, 0.45f, 0.3f, 0.08f);
    }

    // Ammunition for the heroes who use it: rounds for the gun heroes, grenades and rockets for the Veteran.
    // A hero running low finds a little more of it (so a long dry spell does not leave him only the knife).
    public void DropAmmo(Vector3 p, float rounds, float grenade, float rocket)
    {
        PlayerCombat c = Combat;
        if (!c || !Stats) return;
        if (c.UsesAmmo)
        {
            float low = c.Reserve < c.ClipSize ? 1.6f : 1f;
            if (UnityEngine.Random.value < rounds * low) AmmoPickup.Spawn(AmmoPickup.Kind.Rounds, p);
        }
        if (c.style == CombatStyle.Ranged)
        {
            if (UnityEngine.Random.value < grenade) AmmoPickup.Spawn(AmmoPickup.Kind.Grenade, p, UnityEngine.Random.Range(0, 3));
            if (UnityEngine.Random.value < rocket) AmmoPickup.Spawn(AmmoPickup.Kind.Rocket, p);
        }
    }

    void OnStashOpened(Stash st)
    {
        if (!Stats || !st) return;
        if (st.rare) { OpenRareBox(st); return; }
        Vector3 p = st.transform.position;
        DifficultyTier tier = Difficulty.Tier;
        int pieces = UnityEngine.Random.value < 0.35f ? 2 : 1;
        for (int i = 0; i < pieces; i++)
            LootDrop.Spawn(RandomWornItem(0.25f + tier.lootLuck), p + new Vector3(UnityEngine.Random.Range(-0.9f, 0.9f), 0f, UnityEngine.Random.Range(-0.9f, 0.9f)));
        if (UnityEngine.Random.value < 0.2f)
            LootDrop.Spawn(ItemGenerator.Generate((int)Stats.hero.style, Stats.level + 1, 0.4f + tier.lootLuck, ItemSlot.Weapon), p + Vector3.right * 0.8f);
        for (int i = 0; i < 2; i++) GoldDrop.Spawn(Mathf.RoundToInt(UnityEngine.Random.Range(8, 20) * (1f + tier.rewardBonus) * (1f + 0.15f * Stats.level)), p);
        SoundFX.Play(SoundFX.Loot, p, 0.7f);
        CombatFx.Rise(p, new Color(1f, 0.85f, 0.45f), 10, 0.5f);
        ui.Toast("You found something left behind.", new Color(1f, 0.85f, 0.55f));
    }

    void OnCivilianRescued(Civilian c)
    {
        if (!Stats || !c) return;
        DifficultyTier tier = Difficulty.Tier;
        float xp = 40f * (1f + tier.rewardBonus) * (1f + 0.1f * Stats.level);
        Stats.AddXp(xp);
        DamageText.SpawnText(c.transform.position, $"+{Mathf.RoundToInt(xp)} XP", new Color(0.75f, 0.55f, 1f), 0.04f);
        GoldDrop.Spawn(Mathf.RoundToInt(25 * (1f + tier.rewardBonus)), c.transform.position);
        if (UnityEngine.Random.value < 0.3f)
            LootDrop.Spawn(ItemGenerator.Generate((int)Stats.hero.style, Stats.level, tier.lootLuck), c.transform.position);
        ui.Toast("Civilian rescued", new Color(0.5f, 0.85f, 1f));
        JobCount(VendorKind.Outfitter);
        SoundFX.Play(SoundFX.Loot, c.transform.position, 0.5f);
        ui.RefreshHud();
    }

    void OnGoldPickup(GoldDrop g)
    {
        if (!Stats || !g) return;
        Stats.gold += g.amount;
        SoundFX.Play(SoundFX.Coin, player.transform.position, 0.5f);
        DamageText.SpawnText(player.transform.position, $"+${g.amount}", new Color(1f, 0.8f, 0.25f), 0.04f);
        ui.RefreshHud();
    }

    void OnPickup(LootDrop drop)
    {
        if (!Stats || !drop) return;
        if (Stats.AddToInventory(drop.item))
        {
            ui.Toast(drop.item.name, Item.RarityColor(drop.item.rarity));
            if (!drop.item.FitsHero(Stats.hero))
                ui.Guide("misfit", "NOT YOUR KIND OF WEAPON", $"The {drop.item.name} was made for {HeroDef.All[Mathf.Clamp(drop.item.heroStyle, 0, HeroDef.All.Length - 1)].name}'s way of fighting.",
                    "You can still use it: any hero can carry and use any weapon. But in your hands it does 40% less damage and attacks 20% slower, and its special trick is lost.",
                    "Keep it if its numbers still beat what you hold, or sell it to the weapons dealer. Weapons made for your hero say so in their details.");
            SoundFX.Play(SoundFX.Loot, player.transform.position, 0.6f);
            Destroy(drop.gameObject);
        }
        else
        {
            ui.Toast("Inventory full: salvage something first (press I)", new Color(1f, 0.4f, 0.35f));
        }
    }

    void ClearEnemies()
    {
        foreach (EnemyAI enemy in EnemyAI.All.ToArray())
            if (enemy) Destroy(enemy.gameObject);
        EnemyAI.All.Clear();
    }

    // ---------- Hero ----------

    void BuildPlayer(HeroDef h)
    {
        player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = h.name;
        player.transform.position = new Vector3(0f, 1f, 0f);
        Destroy(player.GetComponent<CapsuleCollider>());
        player.AddComponent<CharacterController>().radius = 0.45f;

        GameObject custom = HeroModel(h);
        GameObject body = custom ? custom : h.female && femaleBody ? femaleBody : maleBody;
        if (body)
        {
            player.GetComponent<Renderer>().enabled = false;
            var extras = new List<GameObject>();
            if (!custom) foreach (string n in h.hair) extras.Add(Hair(n));
            GameObject model = CharacterBuilder.Build(body, extras.ToArray(), player.transform, h.height);
            if (!custom) model.transform.localScale = Vector3.Scale(model.transform.localScale, new Vector3(h.width, 1f, h.width));
            if (AnimLibrary.Loaded)
            {
                CharacterAnimator ca = CharacterAnimator.Attach(player, model, h.IdleFor(null), h.moveClip, h.AttackFor(null), "Hit_Chest", "Death01", 3.5f);
                ca.attackSpeed = h.attackAnimSpeed;
                if (h.attackCycle != null && System.Array.TrueForAll(h.attackCycle, n => AnimLibrary.Get(n)))
                {
                    ca.attackCycle = h.attackCycle;
                    ca.attackCycleSpeed = h.attackCycleSpeed;
                }
            }
            else
            {
                player.AddComponent<ProceduralAnimator>().model = model.transform;
            }
            player.AddComponent<EquipmentVisuals>();
        }
        else
        {
            player.GetComponent<Renderer>().material.color = h.cardColor;
        }

        Health health = player.AddComponent<Health>();
        health.isPlayer = true;
        health.SetMax(h.health);
        health.OnDeath += _ => gameOverRoutine = StartCoroutine(GameOver());

        PlayerController pcNew = player.AddComponent<PlayerController>();
        pcNew.moveSpeed = h.moveSpeed;
        pcNew.mass = h.mass;
        player.AddComponent<PlayerCombat>().style = h.style;
    }

    // A hero for the menu showcase: model, breathing idle in their combat stance, starter weapon in hand.
    public GameObject BuildShowcaseHero(HeroDef h, Transform parent)
    {
        GameObject root = new GameObject("Showcase " + h.name);
        root.transform.SetParent(parent, false);
        GameObject custom = HeroModel(h);
        GameObject body = custom ? custom : h.female && femaleBody ? femaleBody : maleBody;
        if (!body)
        {
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = Vector3.up;
            cap.GetComponent<Renderer>().material.color = h.cardColor;
            return root;
        }
        Item starter = ItemGenerator.Starter((int)h.style);
        var extras = new List<GameObject>();
        if (!custom) foreach (string n in h.hair) extras.Add(Hair(n));
        GameObject model = CharacterBuilder.Build(body, extras.ToArray(), root.transform, h.height, 0f, false);
        if (!custom) model.transform.localScale = Vector3.Scale(model.transform.localScale, new Vector3(h.width, 1f, h.width));
        if (AnimLibrary.Loaded)
        {
            // On the hero-select cards everyone simply stands: relaxed, upright, weapon at the side. The fighting stances
            // (crouched, aiming, hands raised) read as twisted arms when a figure is shown alone and still.
            string pose = AnimLibrary.Get("Idle_Loop") ? "Idle_Loop" : h.IdleFor(starter);
            CharacterAnimator ca = CharacterAnimator.Attach(root, model, pose, h.moveClip, h.AttackFor(starter), "Hit_Chest", "Death01", 3.5f);
            ca.unscaledTime = true;
        }
        root.AddComponent<EquipmentVisuals>().ShowGear((int)h.style, starter);
        return root;
    }

    void BuildCamera()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
        }
        cam.fieldOfView = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = RenderSettings.fogColor;
        cam.cullingMask &= ~(1 << HeroShowcase.Layer);

        cam.allowHDR = true;   // bright lights go past white, so they can glow
        cam.gameObject.AddComponent<InkEffect>();
        ComicLook.Init();

        // Picture quality: smooth edges, sharp textures at a slant, crisp shadows, full skinning on the figures.
        QualitySettings.antiAliasing = 0;      // see RenderScale: full-size picture instead of smooth-edge sampling
        cam.allowMSAA = false;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
        QualitySettings.shadowResolution = ShadowResolution.Medium;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowDistance = 35f;
        QualitySettings.pixelLightCount = 2;   // each extra lamp on a surface is another full drawing pass: the biggest cost on a laptop
        QualitySettings.shadowCascades = 2;
        QualitySettings.skinWeights = SkinWeights.TwoBones;

        cam.gameObject.AddComponent<RenderScale>();
        cam.gameObject.AddComponent<LightBudget>().focus = () => player ? player.transform.position : cam.transform.position;
        iso = cam.gameObject.AddComponent<IsometricCamera>();
        fader = cam.gameObject.AddComponent<OcclusionFader>();
        iso.offset = new Vector3(-10f, 12.5f, -10f);     // lower and nearer than before: faces and bodies, not the tops of heads
        cam.transform.position = iso.offset;
        cam.transform.LookAt(Vector3.zero);
    }

    IEnumerator GameOver()
    {
        Controller.enabled = false;
        Combat.enabled = false;
        CharacterAnimator anim = player.GetComponent<CharacterAnimator>();
        if (anim) anim.PlayDeath();
        ui.Toast("YOU DIED", UIKit.Blood);
        yield return new WaitForSeconds(2.5f);

        ClearEnemies();
        foreach (RobotDrone d in RobotDrone.All.ToArray()) if (d) Destroy(d.gameObject);
        if (DoctorTurret.Current) Destroy(DoctorTurret.Current.gameObject);
        RobotDrone.Focus = null;
        ArriveInTown();   // like Diablo: you wake up in town
        RestoreStory();   // the Rift Engine and the Herald, if they still stand, are back at their posts
        RestoreObjectives();   // and the stage's works still standing

        PlayerHealth.SetMax(Stats.MaxHealth);
        Stats.potions = Stats.maxPotions;
        if (anim) anim.Revive();
        Controller.enabled = true;
        Combat.enabled = true;
        gameOverRoutine = null;
    }
}
