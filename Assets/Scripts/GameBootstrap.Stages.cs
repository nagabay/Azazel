using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Stages, towns, the Rift Caller and test mode.
//  - Every stage has its own map (GameBootstrap.Layouts.cs), built from a plan (StageGrid) by GameBootstrap.Maps.cs.
//  - Every stage has a town far off to the side: healer, gunsmith, outfitter, a campfire and a portal back.
//  - Kill enough possessed and the Rift Guardian comes. Beat it and the exit portal at the east end opens.
public partial class GameBootstrap
{
    static readonly Vector3 TownOrigin = new Vector3(0f, 0f, -400f);

    public static bool TestMode
    {
        get => PlayerPrefs.GetInt("testMode", 0) == 1;
        set => PlayerPrefs.SetInt("testMode", value ? 1 : 0);
    }

    StageDef stage = StageDef.All[0];
    Light sun;
    Transform town;
    Portal fieldPortal, exitPortal;
    EnemyAI guardian;
    int stageKills;
    bool guardianSpawned, exitOpen, casting;
    int casinoReturnStage = 12;

    public bool InTown { get; private set; }
    public StageDef Stage => stage;
    public EnemyAI Guardian => guardian && !guardian.IsDead ? guardian : StoryTarget ?? ObjectiveTarget;

    GameObject PickBuilding()
    {
        var fits = new List<GameObject>();
        foreach (GameObject b in buildings) if (Stories(b.name) <= stage.maxStories) fits.Add(b);
        if (fits.Count == 0)
        {
            GameObject lowest = buildings[0];
            foreach (GameObject b in buildings) if (Stories(b.name) < Stories(lowest.name)) lowest = b;
            return lowest;
        }
        return fits[Random.Range(0, fits.Count)];
    }

    // ---------------- The town ----------------

    static readonly string[,] VendorNames =
    {
        { "Nurse Rosa", "Big Sal", "Lola" },
        { "Doc Patel", "Hank", "Trish" },
        { "Granny Mae", "Earl", "Peggy" },
        { "Mama June", "Boudreaux", "Celeste" },
        { "Sister Ines", "Dusty", "Roxy" },
        { "Dr. Alvarez", "Marco", "Vanessa" },
    };
    static readonly bool[] HealerIsFemale = { true, false, true, true, true, false };

    void BuildTown()
    {
        town = new GameObject("Town: " + stage.townName).transform;
        Vector3 o = TownOrigin;

        GameObject ground = Props.Part(town, PrimitiveType.Cube, o + Vector3.down * 0.05f, new Vector3(60f, 0.1f, 60f), stage.ground, true);
        ground.name = "Town Ground";
        foreach (Vector3[] w in new[]
        {
            new[] { new Vector3(0f, 3f, 21f), new Vector3(44f, 6f, 1f) }, new[] { new Vector3(0f, 3f, -21f), new Vector3(44f, 6f, 1f) },
            new[] { new Vector3(21f, 3f, 0f), new Vector3(1f, 6f, 44f) }, new[] { new Vector3(-21f, 3f, 0f), new Vector3(1f, 6f, 44f) },
        })
            Props.Part(town, PrimitiveType.Cube, o + w[0], w[1], Color.black, true).GetComponent<Renderer>().enabled = false;

        // Each region shelters in a place that makes sense there (GameBootstrap.Towns.cs).
        DressTown(o);

        // Shopkeepers.
        int act = Mathf.Clamp(stage.act, 0, 5);
        GameObject Body(bool female) => female && femaleBody ? femaleBody : maleBody;
        Vendor.Create(town, o + new Vector3(-10f, 0f, 11f), 180f, VendorKind.Healer, VendorNames[act, 0], "HEALER",
            Body(HealerIsFemale[act]), new[] { Hair(HealerIsFemale[act] ? "Hair_Buns" : "Hair_SimpleParted") }, new Color(0.9f, 0.95f, 1f), new Color(0.85f, 0.85f, 0.9f), NpcModel("Healer"));
        Vendor.Create(town, o + new Vector3(0f, 0f, 12f), 180f, VendorKind.Gunsmith, VendorNames[act, 1], "WEAPONS",
            Body(false), new[] { Hair("Hair_Beard") }, new Color(0.8f, 0.7f, 0.6f), new Color(0.55f, 0.15f, 0.1f), NpcModel("Gunsmith"));
        Vendor.Create(town, o + new Vector3(10f, 0f, 11f), 180f, VendorKind.Outfitter, VendorNames[act, 2], "GEAR",
            Body(true), new[] { Hair("Hair_Long") }, new Color(0.95f, 0.8f, 0.9f), new Color(0.2f, 0.35f, 0.55f), NpcModel("Outfitter"));
        RestockVendors();

        // Portals: back to the streets, and in the desert town, the side quest.
        Portal.Create(town, o + new Vector3(0f, 0f, -12f), new Color(0.45f, 0.75f, 1f), "TO THE STREETS", true, LeaveTown);
        if (stage.act == StageDef.CasinoAct)
        {
            bool inCasino = stage.side;
            Portal.Create(town, o + new Vector3(15f, 0f, -6f), new Color(1f, 0.8f, 0.2f),
                inCasino ? "BACK TO THE DESERT" : "SIDE QUEST:\nLUCKY SEVEN STRIP", true,
                () => { if (inCasino) LoadStage(casinoReturnStage, true); else { casinoReturnStage = stage.index; LoadStage(StageDef.CasinoIndex, true); } });
        }

        // Town name over the square.
        GameObject sign = new GameObject("Town Sign");
        sign.transform.SetParent(town, false);
        sign.transform.position = o + new Vector3(0f, 7f, 14f);
        TextMesh tm = sign.AddComponent<TextMesh>();
        tm.font = UIKit.font;
        sign.GetComponent<MeshRenderer>().material = UIKit.font.material;
        tm.text = stage.townName.ToUpper();
        tm.anchor = TextAnchor.MiddleCenter;
        tm.fontSize = 64;
        tm.characterSize = 0.09f;
        tm.color = new Color(1f, 0.85f, 0.55f);
        sign.AddComponent<FaceCamera>();
        Props.PointLight(town, o + new Vector3(0f, 6f, 0f), new Color(1f, 0.85f, 0.65f), 1.2f, 30f);
        // A safe zone's lamps, lanterns and fires are set for the dark. Where the stage has a strong sun they would burn the place
        // out to white, so by day they are turned down (to about a seventh at desert noon); at night they stay as they are.
        InkEffect.FitExposure(stage.sunIntensity, stage.ambient);
        float day = Mathf.InverseLerp(1f, 0.62f, InkEffect.StageExposure);
        // (Even at night they are held to a little over half: the picture is brightened afterwards, and pale floors would glare.)
        if (town)
            foreach (Light l in town.GetComponentsInChildren<Light>(true)) l.intensity *= 0.55f * Mathf.Lerp(1f, 0.11f, day);
    }

    // ---------------- Rifts: cracks in the road the possessed climb out of ----------------

    bool NearRift(Vector3 p)
    {
        foreach (Rift r in Rift.All)
            if (r && (r.transform.position - p).sqrMagnitude < 2.5f * 2.5f) return true;
        return false;
    }

    GameObject PickTownBuilding()
    {
        var fits = new List<GameObject>();
        foreach (GameObject b in buildings) if (Stories(b.name) <= 3) fits.Add(b);
        return fits.Count > 0 ? fits[Random.Range(0, fits.Count)] : buildings[Random.Range(0, buildings.Length)];
    }

    void RestockVendors()
    {
        if (!Stats) return;
        int style = (int)Stats.hero.style;
        int lvl = Mathf.Max(Stats.level, stage.Level - 2);
        foreach (Vendor v in Vendor.All)
        {
            v.stock.Clear();
            if (v.kind == VendorKind.Gunsmith)
                for (int i = 0; i < 6; i++)
                    v.stock.Add(i < 2 ? ItemGenerator.OwnWeapon(style, lvl + Random.Range(0, 3), 0.4f, RollShopRarity())      // two made for this hero, two that may be anyone's
                        : ItemGenerator.Generate(style, lvl + Random.Range(0, 3), 0.4f, i < 4 ? ItemSlot.Weapon : ItemSlot.Offhand, RollShopRarity()));
            else if (v.kind == VendorKind.Outfitter)
            {
                ItemSlot[] slots = { ItemSlot.Helm, ItemSlot.Chest, ItemSlot.Gloves, ItemSlot.Boots, ItemSlot.Amulet, ItemSlot.Ring, ItemSlot.Chest, ItemSlot.Ring };
                foreach (ItemSlot s in slots) v.stock.Add(ItemGenerator.Generate(style, lvl + Random.Range(0, 3), 0.4f, s, RollShopRarity()));
            }
        }
    }

    static Rarity RollShopRarity()
    {
        float r = Random.value;
        return r < 0.04f ? Rarity.Legendary : r < 0.3f ? Rarity.Rare : Rarity.Magic;
    }

    void OnVendorTalk(Vendor v)
    {
        if (!Stats) return;
        if (v.kind == VendorKind.Healer)
        {
            // Healing is free. Potions to carry out are bought (the healer's window).
            if (PlayerHealth.Current < PlayerHealth.maxHealth - 0.5f)
            {
                PlayerHealth.Heal(PlayerHealth.maxHealth);
                ui.Say("healer_heal", v.displayName, "There. Good as new.", new Color(0.6f, 1f, 0.6f));
                Effects.Ring(player.transform.position, 1.5f, new Color(0.5f, 1f, 0.5f), 0.5f);
            }
        }
        // Everyone in the safe zone is talked to the same way: what they do for the hero, and the side job they have (GameUI.Npc.cs).
        ui.OpenNpc(v);
    }

    // ---------------- Loading and moving ----------------

    bool storyPlaying;

    public void LoadStage(int index, bool startInTown)
    {
        // Moving on to a stage for the first time: its story scene comes first, however the hero got here
        // (the exit portal, the stage list or a test key).
        if (Stats && !storyPlaying && index > 0 && index < StageDef.MainCount && index > Stats.stage
            && (Stats.storySeen & (1 << index)) == 0 && ui.HasInterlude(index))
        {
            Stats.storySeen |= 1 << index;
            storyPlaying = true;
            exitOpen = false;
            ui.ShowInterlude(index, () => { storyPlaying = false; LoadStage(index, startInTown); });
            return;
        }
        Music.Play(Music.StageKey(StageDef.All[Mathf.Clamp(index, 0, StageDef.All.Length - 1)], startInTown));
        if (!Stats) return;
        index = Mathf.Clamp(index, 0, StageDef.All.Length - 1);
        ClearField();
        ui.CloseShop();
        BuildStage(StageDef.All[index]);
        Stats.stage = index;
        if (!StageDef.All[index].side) Stats.unlockedStage = Mathf.Max(Stats.unlockedStage, index);

        stageKills = 0;
        guardianSpawned = false;
        exitOpen = false;
        bool last = index == StageDef.PlayableCount - 1;
        exitPortal = Portal.Create(world, ExitPoint, new Color(0.5f, 0.85f, 1f),
            stage.side ? "WAY OUT" : last ? (StageDef.Demo ? "THE END OF THE DEMO" : "THE END OF THE ROAD") : "TO THE NEXT STAGE", false, OnExitStage, 1.3f);

        if (spawner) Destroy(spawner.gameObject);
        spawner = new GameObject("Enemy Spawner").AddComponent<EnemySpawner>();
        spawner.player = player.transform;
        spawner.stats = Stats;
        spawner.spawnPoint = RiftSpawnPoint;
        spawner.riseFromRift = NearRift;
        spawner.stageIndex = stage.side ? 18 : index;
        spawner.bodyModels = bodies;
        spawner.kindModels = enemyModels;
        spawner.cultModels = cultModels;
        spawner.cultLeader = cultLeader;
        spawner.hairModels = new[] { Hair("Hair_Long"), Hair("Hair_Buns"), Hair("Hair_SimpleParted") };
        // A rising curve: the first street is a gentle start, and every stage after it asks a little more:
        // tougher possessed, more of them at once, bigger groups, arriving faster.
        int step = stage.side ? 13 : index;                 // 0 .. 17
        float curve = step / 17f;
        spawner.stageMultiplier = (step == 0 ? 0.7f : step == 1 ? 0.85f : 1f) * (1f + 0.07f * step);
        EnemySpawner.TuneInterval = Mathf.Lerp(6f, 3f, curve);
        EnemySpawner.TuneMaxAlive = Mathf.RoundToInt(Mathf.Lerp(6f, 16f, curve));
        EnemySpawner.TuneGroup = Mathf.Clamp(2 + step / 4, 2, 6);
        spawner.minLevel = Mathf.Max(1, stage.Level - 3);
        spawner.cultShare = Mathf.Lerp(0.10f, 0.30f, curve);    // the Order sends more of its people the further west the heroes get
        SpawnCivilians(26);
        ScatterLeftBehind(26, 16);
        StockBuildings();
        PlacePacks();

        map.ResetFog();
        SetUpQuests();     // after the fog, so the quest markers can lift it round their spots
        SetUpStory();      // stage 1's story mission (GameBootstrap.Story1.cs)
        SetUpObjectives(); // every other stage's end mission (GameBootstrap.Objectives.cs)
        SetUpNpcJobs();    // the shopkeepers' side jobs (GameBootstrap.Jobs.cs)
        if (Combat) Combat.ResupplyForStage();   // never sent out with an empty pouch
        ui.BuildHud();
        ApplyStats();
        ui.ShowBanner(stage.side ? "SIDE QUEST" : $"{stage.actName}  ·  STAGE {index + 1} OF {StageDef.MainCount}", stage.name.ToUpper());

        if (startInTown) ArriveInTown();
        else
        {
            StartCoroutine(HeroSaysSoon(0, 2.5f));
            InTown = false;
            SetPeaceful(false);
            TeleportPlayer(StageStart);
            spawner.paused = false;
            map.player = player.transform;
            ui.SetInTown(false, null);
        }
        UpdateObjective();
        PlaceCompanion();
    }

    void ArriveInTown()
    {
        InTown = true;
        Music.Play(Music.StageKey(stage, true));
        SetPeaceful(true);
        if (spawner) spawner.paused = true;
        TeleportPlayer(TownOrigin + new Vector3(0f, 1f, -8f));
        map.player = null;
        ui.SetInTown(true, stage.townName);
        SpawnAdaInTown();
        UpdateObjective();
    }

    void LeaveTown()
    {
        InTown = false;
        Music.Play(Music.StageKey(stage, false));
        SetPeaceful(false);
        Vector3 to = fieldPortal ? fieldPortal.transform.position + new Vector3(0f, 1f, -2f) : StageStart;
        if (fieldPortal) Destroy(fieldPortal.gameObject);
        fieldPortal = null;
        TeleportPlayer(SafePoint(to));
        if (spawner) spawner.paused = false;
        map.player = player.transform;
        ui.SetInTown(false, null);
        UpdateObjective();
    }

    // The safe zone: weapons go in the bag, the hero stands relaxed and cannot attack.
    void SetPeaceful(bool peace)
    {
        if (!player) return;
        PlayerCombat pc = Combat;
        if (pc) pc.peaceful = peace;
        EquipmentVisuals ev = player.GetComponent<EquipmentVisuals>();
        if (ev) ev.SetHolstered(peace);
        CharacterAnimator ca = player.GetComponent<CharacterAnimator>();
        if (ca && Stats) ca.SetIdle(peace ? "Idle_Loop" : Stats.hero.IdleFor(Stats.equipped[(int)ItemSlot.Weapon]));
    }

    void TeleportPlayer(Vector3 point)
    {
        PlayerController pc = Controller;
        if (pc) pc.Teleport(point);
        iso.Snap();
        if (culler) culler.Refresh();
        foreach (RobotDrone d in RobotDrone.All) if (d) d.transform.position = point + Vector3.up * 2f;
        if (DoctorTurret.Current) Destroy(DoctorTurret.Current.gameObject);
        RobotDrone.Focus = null;
    }

    // ---------------- The Rift Caller (T) ----------------

    void UseRiftCaller()
    {
        if (casting || !player || PlayerHealth.IsDead) return;
        if (InTown) { ui.Toast("You're already in town. Take the portal back to the streets.", UIKit.Dim); return; }
        StartCoroutine(CastRiftCaller());
    }

    IEnumerator CastRiftCaller()
    {
        casting = true;
        Controller.Stop();
        Controller.lockedUntil = Time.time + 1.1f;
        Effects.Ring(player.transform.position, 1.2f, new Color(0.45f, 0.75f, 1f), 1f);
        SoundFX.Play(SoundFX.Portal, player.transform.position, 0.7f);
        float hp = PlayerHealth.Current;
        yield return new WaitForSeconds(1f);
        casting = false;
        if (!player || PlayerHealth.IsDead) yield break;
        if (PlayerHealth.Current < hp - 0.5f) { ui.Toast("Interrupted!", UIKit.Blood); yield break; }

        if (fieldPortal) Destroy(fieldPortal.gameObject);
        Vector3 at = player.transform.position + player.transform.forward * 1.8f;
        at.y = 0f;
        fieldPortal = Portal.Create(world, at, new Color(0.45f, 0.75f, 1f), "TOWN PORTAL", true, () => { if (!InTown) ArriveInTown(); });
        ArriveInTown();
    }

    // ---------------- Stage progress ----------------

    // Kill streaks: quick kills one after another are called out and rewarded, so pushing forward pays more than hanging back.
    int streak;
    float streakUntil;

    void CountStreak(Vector3 pos)
    {
        streak = Time.time < streakUntil ? streak + 1 : 1;
        streakUntil = Time.time + 3.5f;
        string call = streak == 5 ? "KILLING SPREE" : streak == 10 ? "RAMPAGE" : streak == 20 ? "UNSTOPPABLE" : streak == 35 ? "LORD OF THE STREET" : null;
        if (call == null) return;
        ui.Toast($"{call}!   {streak} in a row", new Color(1f, 0.6f, 0.15f));
        for (int i = 0; i < 3; i++) GoldDrop.Spawn(Mathf.RoundToInt(streak * 2f * (1f + 0.15f * Stats.level)), pos);
        if (PlayerHealth && !PlayerHealth.IsDead) PlayerHealth.Heal(PlayerHealth.maxHealth * 0.08f);
        CombatFx.Rise(pos, new Color(1f, 0.6f, 0.15f), 14, 0.7f);
    }

    void CountStageKill(Vector3 pos)
    {
        if (!InTown) CountStreak(pos);
        if (InTown || guardianSpawned) return;
        stageKills++;
        // Three times on the way (a quarter, half, three quarters) a pack leader climbs out with its pack.
        int quarter = Mathf.Max(1, stage.killGoal / 4);
        if (stageKills < stage.killGoal && stageKills % quarter == 0 && spawner) SpawnPackLeader();
        if (stageKills >= stage.killGoal && !StoryStage && !UsesObjectives) SpawnGuardian();     // stage 1's boss waits in the lodge; the others come after their stage's objectives
        UpdateObjective();
    }

    static readonly string[] LeaderNames = { "Pack Leader", "Rift Lieutenant", "The Butcher of the Block" };
    int leadersSpawned;
    static readonly EnemyKind[] GuardianLooks = { EnemyKind.Brute, EnemyKind.Howler, EnemyKind.Bloater, EnemyKind.Spitter };
    static readonly EnemyKind[] LeaderLooks = { EnemyKind.Brute, EnemyKind.Runner, EnemyKind.Howler };

    void SpawnPackLeader()
    {
        Vector3 p = RandomRoadPoint();
        enemyModels.TryGetValue(LeaderLooks[leadersSpawned % LeaderLooks.Length], out GameObject look);
        EnemyAI leader = spawner.SpawnGuardian(p, LeaderNames[leadersSpawned % LeaderNames.Length], 5f + stage.index * 0.3f, 1.3f, look);
        leadersSpawned++;
        leader.GetComponent<Health>().OnDeath += _ =>
        {
            if (!leader || !Stats) return;
            Vector3 at = leader.transform.position;
            LootDrop.Spawn(RandomWornItem(0.5f + Difficulty.Tier.lootLuck), at);
            for (int i = 0; i < 3; i++) GoldDrop.Spawn(Mathf.RoundToInt(Random.Range(15, 30) * (1f + 0.15f * Stats.level)), at);
            HealthOrb.Spawn(at);
        };
        for (int i = 0; i < 3 + stage.index / 4; i++)
            spawner.SpawnMinion(p + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f)));
        ui.Toast("A PACK LEADER has climbed out of the rift!", new Color(0.8f, 0.4f, 1f));
        CombatFx.Kick(0.3f);
    }

    void SpawnGuardian() => SpawnGuardian(null);

    void SpawnGuardian(Vector3? near)
    {
        if (guardianSpawned || !spawner) return;
        guardianSpawned = true;
        Vector3 p = stage.dressing == Dressing.MainGate ? new Vector3(0f, 1f, 2f) : near.HasValue ? GroundHeight.At(SafePoint(near.Value), 1f) : RandomRoadPoint();
        GameObject bossModel = null;
        if (stage.actBoss && !stage.side) bossModels.TryGetValue(stage.act, out bossModel);
        // Lesser guardians wear one of the sculpted possessed, grown large, instead of a tinted plain body.
        if (!bossModel) enemyModels.TryGetValue(GuardianLooks[stage.index % GuardianLooks.Length], out bossModel);
        guardian = spawner.SpawnGuardian(p, stage.guardian, stage.guardianHealth * (stage.index == 0 ? 0.6f : stage.index == 1 ? 0.8f : 1f), stage.guardianScale, bossModel);
        guardian.GetComponent<Health>().OnDeath += _ => OnGuardianDown(guardian.transform.position);
        BossAI boss = guardian.gameObject.AddComponent<BossAI>();
        boss.target = player.transform;
        boss.actBoss = stage.actBoss;
        EnemySpawner sp = spawner;
        boss.spawnMinion = pos => sp ? sp.SpawnMinion(pos) : null;
        SoundFX.Play(SoundFX.Roar, guardian.transform.position);
        ui.ShowBanner(stage.actBoss ? "A GREAT EVIL APPROACHES" : "THE RIFT GUARDIAN HAS COME", stage.guardian.ToUpper());
        UpdateObjective();
    }

    void OnGuardianDown(Vector3 pos)
    {
        if (!Stats) return;
        HeroSays(2);
        DifficultyTier tier = Difficulty.Tier;
        int style = (int)Stats.hero.style;
        LootDrop.Spawn(ItemGenerator.Generate(style, Stats.level + 1, 1f, null, stage.actBoss ? Rarity.Legendary : Rarity.Rare), pos);
        LootDrop.Spawn(ItemGenerator.Generate(style, Stats.level, 0.8f, null, Rarity.Rare), pos + Vector3.right);
        if (stage.side) LootDrop.Spawn(ItemGenerator.Generate(style, Stats.level + 2, 1f, null, Rarity.Legendary), pos + Vector3.left);
        for (int i = 0; i < 5; i++) GoldDrop.Spawn(Mathf.RoundToInt((20 + 5 * Stats.level) * (1f + tier.rewardBonus)), pos);
        float xp = (stage.actBoss ? 400f : 180f) * (1f + tier.rewardBonus) * (1f + 0.1f * Stats.level);
        Stats.AddXp(xp);
        DamageText.SpawnText(pos, $"+{Mathf.RoundToInt(xp)} XP", new Color(0.75f, 0.55f, 1f), 0.06f);
        string news = Wallet.MarketEvent(stage.actBoss);
        if (news != null) ui.Toast(news, UIKit.Cyber);
        OpenExit();
    }

    // A save remembers where the hero stood and how far the stage had come.
    void RememberSpot(SaveData d)
    {
        if (!player || stage == null) return;
        Vector3 p = player.transform.position;
        d.hasSpot = true;
        d.inTown = InTown;
        d.px = p.x; d.py = p.y; d.pz = p.z;
        d.stageKills = stageKills;
        d.exitOpen = exitOpen;
        d.objDone = objectivesDone;
    }

    // After loading: back to that spot. The possessed are new (they are not saved), but the count of the fallen stands;
    // a guardian that was up when the game was saved comes again after one more kill.
    void ReturnToSpot(SaveData d)
    {
        if (!player || stage == null) return;
        if (!d.inTown)
        {
            TeleportPlayer(SafePoint(new Vector3(d.px, d.py, d.pz)));   // the nearest walkable spot, should something stand there now
            lastSafe = player.transform.position;
            stageKills = Mathf.Clamp(d.stageKills, 0, Mathf.Max(0, stage.killGoal - 1));
            if (d.exitOpen && !StoryStage) { guardianSpawned = true; OpenExit(); }
        }
        if (!d.exitOpen) ApplySavedObjectives(d.objDone);
        UpdateObjective();
    }

    void OpenExit()
    {
        exitOpen = true;
        if (exitPortal) exitPortal.SetOpen(true);
        ui.ShowBanner("THE RIFT IS SEALED", stage.side ? "THE WAY OUT IS OPEN" : "THE ROAD WEST IS OPEN: THE PORTAL IS MARKED ON YOUR MAP");
        UpdateObjective();
    }

    void OnExitStage()
    {
        if (!exitOpen) return;
        if (StoryExit()) return;        // stage 1: off to the safe zone, where Ada is
        if (stage.side) { LoadStage(casinoReturnStage, true); return; }
        int finished = stage.index + 1;
        if (StageDef.Demo && stage.index >= StageDef.PlayableCount - 1) { ui.ShowDemoEnd(); return; }
        if (stage.index >= StageDef.MainCount - 1)
        {
            // The end of the road: the last film, then the victory screen.
            if (ui.HasInterlude(finished)) { exitOpen = false; ui.ShowInterlude(finished, ui.ShowVictory); } else ui.ShowVictory();
            return;
        }
        Stats.unlockedStage = Mathf.Max(Stats.unlockedStage, stage.index + 1);
        // The story moves on between the stages: a film at the end of every region, a short piece between the others.
        LoadStage(finished, true);      // its story scene plays first (LoadStage)
    }

    void UpdateObjective()
    {
        if (!ui) return;
        string goal;
        string story = StoryObjective();
        if (story != null) goal = story;
        else if (InTown && AdaObjective() != null) goal = AdaObjective();
        else if (InTown) goal = "Rest, heal and shop. A \"!\" over someone's head: they have a job for you. Take the blue portal back to the streets.";
        else if (exitOpen) goal = "The way out is open: the portal is marked on your map (M).";
        else if (guardianSpawned) goal = $"Defeat {stage.guardian}.";
        else if (ObjectiveGoal() != null) goal = ObjectiveGoal();
        else goal = $"Thin out the possessed: {stageKills} / {stage.killGoal}";
        string title = stage.side ? $"SIDE QUEST  ·  {stage.name}" : $"STAGE {stage.index + 1}  ·  {stage.name}";
        ui.SetObjective(title, goal);
    }

    void ClearField()
    {
        ClearEnemies();
        foreach (LootDrop l in LootDrop.All.ToArray()) if (l) Destroy(l.gameObject);
        foreach (HealthOrb o in HealthOrb.All.ToArray()) if (o) Destroy(o.gameObject);
        foreach (GoldDrop g in GoldDrop.All.ToArray()) if (g) Destroy(g.gameObject);
        foreach (Civilian c in Civilian.All.ToArray()) if (c) Destroy(c.gameObject);
        if (fieldPortal) Destroy(fieldPortal.gameObject);
        fieldPortal = null;
        guardian = null;
    }

    void ClearStageState()
    {
        ClearField();
        if (companion) Destroy(companion.gameObject);
        companion = null;
        InTown = false;
        casting = false;
        Portal.player = null;
        Vendor.player = null;
    }

    // ---------------- Per-frame: keys, resting, test mode ----------------

    void Update()
    {
        if (!InGame || !Stats || ui.MenuOpen || ui.MapOpen || ui.TutorialOpen) return;   // the map and the tutorial hold the game still: no keys
        UpdatePacks();
        MapTick();
        JobTick();

        if (Input.GetKeyDown(KeyCode.T) && !ui.ShopOpen) UseRiftCaller();
        if (Input.GetKeyDown(KeyCode.B) && !ui.ShopOpen) ui.ToggleWallet();
        Wallet.Update(Time.deltaTime);

        // Nothing hostile is ever allowed inside the safe zone.
        if (InTown)
            foreach (EnemyAI e in EnemyAI.All.ToArray())
                if (e && (e.transform.position - TownOrigin).sqrMagnitude < 45f * 45f) Destroy(e.gameObject);

        // Resting in town heals you quickly.
        if (InTown && !PlayerHealth.IsDead && PlayerHealth.Current < PlayerHealth.maxHealth)
            PlayerHealth.Heal(PlayerHealth.maxHealth * 0.12f * Time.deltaTime);

        if (!TestMode) return;
        // Every test key has a letter twin, because on a laptop the F-row changes brightness and volume unless Fn is held:
        //   F5 or O  open the exit     F6 or N  next stage     P  previous stage     F7 or L  +1 level     F8 or G  +$1000
        if ((Input.GetKeyDown(KeyCode.F5) || Input.GetKeyDown(KeyCode.O)) && !InTown && !exitOpen)
        {
            if (guardian && !guardian.IsDead) guardian.GetComponent<Health>().TakeDamage(1e7f);
            else { guardianSpawned = true; OpenExit(); }
        }
        if (Input.GetKeyDown(KeyCode.P)) { LoadStage(stage.side ? casinoReturnStage : Mathf.Max(stage.index - 1, 0), false); return; }
        if (Input.GetKeyDown(KeyCode.F6) || Input.GetKeyDown(KeyCode.N)) LoadStage(stage.side ? casinoReturnStage : Mathf.Min(stage.index + 1, StageDef.PlayableCount - 1), false);
        if (Input.GetKeyDown(KeyCode.F7) || Input.GetKeyDown(KeyCode.L)) Stats.AddXp(Stats.XpToNext - Stats.xp + 1f);
        if (Input.GetKeyDown(KeyCode.F8) || Input.GetKeyDown(KeyCode.G)) { Stats.gold += 1000; ui.RefreshHud(); }
        // Enemy pacing, tuned live:  [ ]  time between groups   - =  most alive at once   9 0  group size
        if (Input.GetKeyDown(KeyCode.LeftBracket)) EnemySpawner.TuneInterval = Mathf.Max(0.5f, EnemySpawner.TuneInterval - 0.5f);
        if (Input.GetKeyDown(KeyCode.RightBracket)) EnemySpawner.TuneInterval = Mathf.Min(20f, EnemySpawner.TuneInterval + 0.5f);
        if (Input.GetKeyDown(KeyCode.Minus)) EnemySpawner.TuneMaxAlive = Mathf.Max(1, EnemySpawner.TuneMaxAlive - 1);
        if (Input.GetKeyDown(KeyCode.Equals)) EnemySpawner.TuneMaxAlive = Mathf.Min(60, EnemySpawner.TuneMaxAlive + 1);
        if (Input.GetKeyDown(KeyCode.Alpha9)) EnemySpawner.TuneGroup = Mathf.Max(1, EnemySpawner.TuneGroup - 1);
        if (Input.GetKeyDown(KeyCode.Alpha0)) EnemySpawner.TuneGroup = Mathf.Min(10, EnemySpawner.TuneGroup + 1);
    }

    // Test mode: jump straight into any stage.
    public void TestJump(int index)
    {
        if (!InGame) return;
        LoadStage(index, false);
        ui.Toast($"TEST: jumped to {StageDef.All[index].name}", new Color(0.4f, 1f, 1f));
    }

    public void TestStart(int heroIndex, int stageIndex)
    {
        EndSession();
        HeroDef h = HeroDef.All[heroIndex];
        StageDef s = StageDef.All[stageIndex];
        int style = (int)h.style;
        var d = new SaveData
        {
            heroIndex = heroIndex, heroName = "Tester", level = s.Level, gold = 2000, difficulty = Difficulty.Current,
            stage = stageIndex, unlockedStage = StageDef.PlayableCount - 1, startInField = true,
        };
        d.equipped.Add(ItemGenerator.OwnWeapon(style, s.Level, 0.5f, Rarity.Rare));
        foreach (ItemSlot slot in new[] { ItemSlot.Chest, ItemSlot.Helm, ItemSlot.Boots, ItemSlot.Gloves })
            d.equipped.Add(ItemGenerator.Generate(style, s.Level, 0.5f, slot, Rarity.Magic));
        BeginSession(d);
        ui.Toast("TEST MODE: F5 opens the exit · F6 next stage · F7 +1 level · F8 +1000 gold · T town", new Color(0.4f, 1f, 1f));
    }
}

// Lightning in the storm stage: the sun flashes now and then.
public class LightningFlash : MonoBehaviour
{
    Light l;
    float baseIntensity, next;

    void Start()
    {
        l = GetComponent<Light>();
        baseIntensity = l.intensity;
        next = Time.time + Random.Range(3f, 8f);
    }

    void Update()
    {
        if (!l) return;
        if (Time.time >= next)
        {
            StartCoroutine(Flash());
            next = Time.time + Random.Range(4f, 10f);
        }
    }

    IEnumerator Flash()
    {
        for (int i = 0; i < 2; i++)
        {
            l.intensity = baseIntensity * 6f;
            yield return new WaitForSeconds(0.06f);
            l.intensity = baseIntensity;
            yield return new WaitForSeconds(0.1f);
        }
    }

    void OnDestroy() { if (l) l.intensity = baseIntensity; }
}

// A campfire flame: wobbles and makes its light flicker.
public class Flicker : MonoBehaviour
{
    public Light target;
    Vector3 baseScale;
    void Start() => baseScale = transform.localScale;
    void Update()
    {
        float n = Mathf.PerlinNoise(Time.time * 6f, 0.3f);
        transform.localScale = baseScale * (0.85f + n * 0.3f);
        if (target) target.intensity = 2.4f + n * 1.4f;
    }
}

// Keeps a world-space label turned toward the camera.
public class FaceCamera : MonoBehaviour
{
    void LateUpdate() { if (Camera.main) transform.rotation = Camera.main.transform.rotation; }
}
