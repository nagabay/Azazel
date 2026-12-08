using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

// All screens: main menu (Diablo-style), hero select, load / save slots, difficulty,
// character & inventory screen, and the in-game HUD.
public partial class GameUI : MonoBehaviour
{
    GameBootstrap game;
    Transform canvas;
    GameObject menuRoot, hudRoot, invRoot;

    Text toastText;
    float toastUntil;

    RectTransform hpFill, xpFill, enemyBar, enemyFill;
    Text xpText, xpLevelLeft, xpLevelRight;
    int shownLevel;
    float levelFlashUntil;
    Image xpFillImg;
    Text hpText, levelText, goldText, killText, powerText, diffText, enemyName;
    readonly RectTransform[] skillShade = new RectTransform[PlayerCombat.SkillCount];
    readonly Text[] skillTimer = new Text[PlayerCombat.SkillCount];
    Text arsenalText;
    Text ammoCell, grenadeCell, rocketCell, aimHint;
    RawImage grenadeIcon;
    int shownGrenade = -1;
    Text potionText;
    RawImage miniMap, miniFog, bigMap, bigFog;
    RectTransform miniMarker, bigMarker, bigRoot;
    Text exploredText;
    const float MiniWindow = 56f;   // meters shown across the minimap
    // Waypoints (GameBootstrap.Waypoints.cs): numbered badges on both maps, a list beside the full map, and on the minimap
    // an arrow toward the next one with its name and distance over it.
    RectTransform miniBadgeRoot, bigBadgeRoot, miniArrow;
    readonly List<RectTransform> miniBadges = new List<RectTransform>(), bigBadges = new List<RectTransform>();
    Text wayText, wayList, sneakText;

    Item selected;

    public bool MenuOpen => menuRoot != null;
    public bool InventoryOpen => invRoot != null;

    public void Init(GameBootstrap g)
    {
        game = g;
        EventSystem events = FindFirstObjectByType<EventSystem>();
        if (events == null) events = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).GetComponent<EventSystem>();
        // The keyboard plays the game; it does not walk around the buttons. Without this, W A S D and the arrows would move
        // the highlight between buttons and Space would press the last button clicked.
        events.sendNavigationEvents = false;

        GameObject c = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        c.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = c.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvas = c.transform;

        LoadSettings();
        toastText = UIKit.TextAt(canvas, "", new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1400f, 60f), 34, TextAnchor.MiddleCenter);
        Outline toastEdge = toastText.gameObject.AddComponent<Outline>();
        toastEdge.effectColor = new Color(0f, 0f, 0f, 0.85f);
        toastEdge.effectDistance = new Vector2(2f, -2f);
        toastText.transform.parent.SetAsLastSibling();
    }

    void Update()
    {
        // The tutorial and the controls sheet take the keys while they are open.
        if (!TutorialKeys())
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (PlayerController.Aiming || PlayerController.AimEndedFrame == Time.frameCount) { }   // this Esc called a grenade throw off
                else if (MapOpen) SetMap(false);
                else if (InventoryOpen) CloseInventory();
                else if (WalletOpen) CloseWallet();
                else if (ShopOpen) CloseShop();
                else if (MenuOpen && game.InGame) Resume();
                else if (game.InGame) ShowMainMenu();
            }
            bool keys = game.InGame && !MenuOpen && !UIKit.Typing;
            if (keys && (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab)))
            {
                if (InventoryOpen && !skillsTab) CloseInventory();
                else { skillsTab = false; if (InventoryOpen) BuildInventory(); else OpenInventory(); }
            }
            if (keys && Input.GetKeyDown(KeyCode.K))
            {
                if (InventoryOpen && skillsTab) CloseInventory(); else OpenSkills();
            }
            // The full map: the game stands still while it is open.
            if (keys && !InventoryOpen && Input.GetKeyDown(KeyCode.M) && bigRoot) SetMap(!MapOpen);
            if (keys && Input.GetKeyDown(KeyCode.H)) ShowControls();
        }
        UpdateMaps();
        UpdateSubtitles();
        UpdateGuides();

        if (toastText)
        {
            Color col = toastText.color;
            col.a = Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.5f);
            toastText.color = col;
        }

        UpdateHudBars();
        UpdateWorldHud();
    }

    public void Toast(string message, Color color)
    {
        toastText.text = message;
        toastText.color = color;
        toastUntil = Time.unscaledTime + 2.5f;
        toastText.transform.parent.SetAsLastSibling();
    }

    // The full map, the tutorial and the controls sheet each hold the game still for as long as they are open,
    // whatever else opens or closes meanwhile.
    void SetPaused(bool paused) => Time.timeScale = paused || MapOpen || TutorialOpen ? 0f : 1f;

    void RefreshPause() => SetPaused(game != null && game.InGame && (MenuOpen || InventoryOpen));

    public bool MapOpen => bigRoot && bigRoot.gameObject.activeSelf;

    void SetMap(bool open)
    {
        if (!bigRoot || bigRoot.gameObject.activeSelf == open) return;
        bigRoot.gameObject.SetActive(open);
        if (open) bigRoot.SetAsLastSibling();
        RefreshPause();
    }

    // ---------------- Main menu ----------------

    static Texture2D gameLogo, studioLogo;
    static Texture2D GameLogo => gameLogo ? gameLogo : (gameLogo = Resources.Load<Texture2D>("Branding/azazel_logo"));
    static Texture2D StudioLogo => studioLogo ? studioLogo : (studioLogo = Resources.Load<Texture2D>("Branding/wondergames_logo"));

    void Title(RectTransform root)
    {
        if (GameLogo)
        {
            UIKit.Picture(root, GameLogo, new Vector2(0f, 1f), new Vector2(480f, -250f), new Vector2(720f, 402f));
            return;
        }
        UIKit.TextAt(root, "AZAZEL", new Vector2(0f, 1f), new Vector2(560f, -150f), new Vector2(900f, 150f), 128, TextAnchor.MiddleLeft, UIKit.Blood);
        UIKit.TextAt(root, "LORD OF EVIL", new Vector2(0f, 1f), new Vector2(560f, -245f), new Vector2(900f, 50f), 40, TextAnchor.MiddleLeft, UIKit.Bone);
    }

    // ---------------- Opening: studio logo, then the game logo ----------------

    public void ShowIntro(System.Action done)
    {
        // The studio and game logos, then the opening story told by the Doctor (painted panels, his voice).
        StartCoroutine(Intro(() => ShowPrologue(done)));
    }

    IEnumerator Intro(System.Action done)
    {
        RectTransform black = UIKit.Stretch(canvas, "Intro", Color.black);
        RectTransform white = UIKit.Stretch(black, "Studio", Color.white);
        Image whiteImg = white.GetComponent<Image>();
        RawImage studio = StudioLogo ? UIKit.Picture(white, StudioLogo, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1100f, 614f)) : null;
        Text studioText = studio ? null : UIKit.TextAt(white, "WONDER GAMES", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 200f), 120, TextAnchor.MiddleCenter, new Color(0.27f, 0.47f, 0.75f));
        Text presents = UIKit.TextAt(white, "PRESENTS", new Vector2(0.5f, 0.5f), new Vector2(0f, -320f), new Vector2(800f, 60f), 34, TextAnchor.MiddleCenter, new Color(0.35f, 0.35f, 0.38f));
        RawImage logo = GameLogo ? UIKit.Picture(black, GameLogo, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 726f)) : null;
        if (logo) logo.transform.SetAsLastSibling();

        bool skip = false;
        IEnumerator Fade(float from, float to, float seconds, System.Action<float> apply)
        {
            float t = 0f;
            while (t < seconds && !skip)
            {
                t += Time.unscaledDeltaTime;
                apply(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)));
                if (Input.anyKeyDown) skip = true;
                yield return null;
            }
            apply(to);
        }
        IEnumerator Hold(float seconds)
        {
            float t = 0f;
            while (t < seconds && !skip)
            {
                t += Time.unscaledDeltaTime;
                if (Input.anyKeyDown) skip = true;
                yield return null;
            }
        }
        void Studio(float a)
        {
            whiteImg.color = new Color(1f, 1f, 1f, a);
            if (studio) studio.color = new Color(1f, 1f, 1f, a);
            if (studioText) { Color c = studioText.color; c.a = a; studioText.color = c; }
            Color p = presents.color; p.a = a; presents.color = p;
        }
        void Game(float a)
        {
            if (!logo) return;
            logo.color = new Color(1f, 1f, 1f, a);
            float s = 0.94f + 0.06f * a;
            logo.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        Studio(0f);
        Game(0f);
        yield return Hold(0.4f);
        yield return Fade(0f, 1f, 0.9f, Studio);
        yield return Hold(2.2f);
        yield return Fade(1f, 0f, 0.7f, Studio);
        if (logo && !skip)
        {
            yield return Hold(0.3f);
            yield return Fade(0f, 1f, 1.1f, Game);
            yield return Hold(2f);
        }

        done();
        // Fade the whole intro away on top of the main menu.
        Studio(0f);
        black.SetAsLastSibling();
        Image blackImg = black.GetComponent<Image>();
        skip = false;
        yield return Fade(1f, 0f, 0.8f, a =>
        {
            blackImg.color = new Color(0f, 0f, 0f, a);
            Game(a);
        });
        Destroy(black.gameObject);
    }

    public void Resume()
    {
        if (menuRoot) Destroy(menuRoot);
        menuRoot = null;
        SetPaused(false);
    }

    void ShowSlots(bool saving)
    {
        RectTransform root = NewScreen(saving ? "Save Game" : "Load Game");
        Header(root, saving ? "SAVE GAME" : "LOAD GAME");

        for (int i = 0; i < SaveSystem.Slots; i++)
        {
            int slot = i;
            SaveData d = SaveSystem.Load(i);
            string label = d == null
                ? $"SLOT {i + 1}   —   Empty"
                : $"SLOT {i + 1}   —   {(string.IsNullOrEmpty(d.heroName) ? "" : d.heroName + ",  ")}{HeroDef.All[Mathf.Clamp(d.heroIndex, 0, HeroDef.All.Length - 1)].name}   ·   Level {d.level}   ·   Stage {d.stage + 1}   ·   {Difficulty.Tiers[Mathf.Clamp(d.difficulty, 0, Difficulty.Tiers.Length - 1)].name}   ·   {d.savedAt}";
            bool enabled = saving || d != null;

            RectTransform row = UIKit.Panel(root, "Slot", new Vector2(0.5f, 0.5f), new Vector2(0f, 150f - i * 150f), new Vector2(1300f, 120f), UIKit.PanelDark);
            UIKit.MenuEntry(row, label, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(1240f, 110f), 34, enabled, () =>
            {
                if (saving)
                {
                    game.SaveGame(slot);
                    Toast($"Saved to slot {slot + 1}", UIKit.Bone);
                    ShowSlots(true);
                }
                else if (game.LoadGame(slot))
                {
                    Resume();
                    Toast($"Loaded slot {slot + 1}", UIKit.Bone);
                }
            });
        }
        Back(root);
    }

    void ShowDifficulty()
    {
        RectTransform root = NewScreen("Difficulty");
        Header(root, "DIFFICULTY");
        int heroLevel = game.InGame && game.Stats ? game.Stats.level : SaveSystem.HighestLevel();

        for (int i = 0; i < Difficulty.Tiers.Length; i++)
        {
            int index = i;
            DifficultyTier t = Difficulty.Tiers[i];
            bool unlocked = heroLevel >= t.unlockLevel;
            bool current = i == Difficulty.Current;
            Color bg = current ? new Color(0.35f, 0.06f, 0.05f, 0.95f) : UIKit.PanelDark;
            RectTransform row = UIKit.Panel(root, t.name, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f - i * 88f), new Vector2(1300f, 78f), bg);
            string text = unlocked ? $"{t.name}" : $"{t.name}   (unlocks at hero level {t.unlockLevel})";
            UIKit.MenuEntry(row, text, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(560f, 70f), 34, unlocked, () =>
            {
                Difficulty.Current = index;
                ShowMainMenu();
            });
            UIKit.TextAt(row, t.blurb, new Vector2(1f, 0.5f), new Vector2(-340f, 0f), new Vector2(660f, 70f), 24, TextAnchor.MiddleRight, unlocked ? UIKit.Dim : new Color(1f, 1f, 1f, 0.25f));
        }
        if (game.InGame)
            UIKit.TextAt(root, "A new difficulty applies to monsters that spawn from now on.", new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(1200f, 40f), 26, TextAnchor.MiddleCenter, UIKit.Dim);
        Back(root);
    }

    // ---------------- Settings ----------------

    void LoadSettings()
    {
        PlayerController.Mode = (MoveMode)PlayerPrefs.GetInt("moveMode", 0);
        if (PlayerPrefs.HasKey("quality")) QualitySettings.SetQualityLevel(PlayerPrefs.GetInt("quality"), true);
        GameAudio.Load();
    }

    void ShowSettings()
    {
        RectTransform root = NewScreen("Settings");
        Header(root, "SETTINGS");
        int row = 0;
        void Entry(string text, System.Action action, bool opensScreen = false)
        {
            RectTransform bg = UIKit.Panel(root, "Row", new Vector2(0.5f, 0.5f), new Vector2(0f, 300f - row * 70f), new Vector2(1100f, 62f), UIKit.PanelDark);
            UIKit.MenuEntry(bg, text, new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(1040f, 58f), 28, true, () => { action(); if (!opensScreen) ShowSettings(); });
            row++;
        }

        string mode = PlayerController.Mode == MoveMode.ClickToMove ? "CLICK TO MOVE (classic)" : "WASD + MOUSE AIM";
        Entry("MOVEMENT:   " + mode, () =>
        {
            PlayerController.Mode = PlayerController.Mode == MoveMode.ClickToMove ? MoveMode.WASD : MoveMode.ClickToMove;
            PlayerPrefs.SetInt("moveMode", (int)PlayerController.Mode);
        });

        string[] q = QualitySettings.names;
        int ql = QualitySettings.GetQualityLevel();
        Entry("GRAPHICS:   " + (q.Length > 0 ? q[ql].ToUpper() : "DEFAULT"), () =>
        {
            if (q.Length == 0) return;
            int next = (QualitySettings.GetQualityLevel() + 1) % q.Length;
            QualitySettings.SetQualityLevel(next, true);
            PlayerPrefs.SetInt("quality", next);
        });

        Entry("PICTURE:   " + (RenderScale.Fast ? "FAST (softer)" : "SHARP"), () => { RenderScale.Fast = !RenderScale.Fast; });

        List<Vector2Int> res = Resolutions();
        Entry($"RESOLUTION:   {Screen.width} x {Screen.height}", () =>
        {
            if (res.Count == 0) return;
            int idx = res.FindIndex(r => r.x == Screen.width && r.y == Screen.height);
            Vector2Int nextRes = res[(idx + 1) % res.Count];
            Screen.SetResolution(nextRes.x, nextRes.y, Screen.fullScreenMode);
        });

        Entry("FULLSCREEN:   " + (Screen.fullScreen ? "ON" : "OFF"), () =>
        {
            Screen.fullScreenMode = Screen.fullScreen ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
        });

        string Pct(float v) => v <= 0.001f ? "mute" : Mathf.RoundToInt(v * 100f) + "%";
        Entry($"AUDIO:   music {Pct(GameAudio.Music)}  ·  effects {Pct(GameAudio.Sfx)}  ·  voice {Pct(GameAudio.Voice)}   >", ShowAudio, true);

        Entry("COMIC LOOK:   " + (ComicLook.Enabled ? "ON  (ink lines, halftone shading)" : "OFF  (models as sculpted)"), () =>
        {
            ComicLook.Enabled = !ComicLook.Enabled;
        });

        Entry($"BRIGHTNESS:   {Mathf.RoundToInt(InkEffect.Brightness * 100f)}%", () =>
        {
            float[] steps = { 1f, 1.2f, 1.4f, 1.6f, 1.8f, 2.1f };
            int i = 0;
            for (int k = 0; k < steps.Length; k++) if (Mathf.Abs(steps[k] - InkEffect.Brightness) < 0.05f) i = k;
            InkEffect.Brightness = steps[(i + 1) % steps.Length];
        });

        Entry("TEST MODE:   " + (GameBootstrap.TestMode ? "ON  (jump to any stage from the main menu)" : "OFF"), () =>
        {
            GameBootstrap.TestMode = !GameBootstrap.TestMode;
        });

        Entry("CONTROLS AND TUTORIAL   >", ShowControls, true);

        UIKit.TextAt(root, "Click a setting to change it. Resolution and fullscreen apply in a built game, not inside the Unity editor.", new Vector2(0.5f, 0f), new Vector2(0f, 128f), new Vector2(1400f, 40f), 22, TextAnchor.MiddleCenter, UIKit.Dim);
        Back(root);
    }

    static List<Vector2Int> Resolutions()
    {
        var list = new List<Vector2Int>();
        foreach (Resolution r in Screen.resolutions)
        {
            var v = new Vector2Int(r.width, r.height);
            if (r.width >= 1024 && !list.Contains(v)) list.Add(v);
        }
        return list;
    }

    void Quit()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------- HUD ----------------

    public void BuildHud()
    {
        ClearHud();
        RectTransform root = UIKit.Stretch(canvas, "HUD", Color.clear);
        hudRoot = root.gameObject;
        hudRoot.transform.SetAsFirstSibling();
        PlayerStats s = game.Stats;

        // Bottom center: skill bar, Diablo-style.
        SkillDef[] skills = SkillBook.For(s.hero.style);
        // Seven slots: left mouse, right mouse, then 1 to 5 (3, 4 and 5 are the combos).
        UIKit.Panel(root, "Skill Bar", new Vector2(0.5f, 0f), new Vector2(-50f, 95f), new Vector2(760f, 150f), new Color(0f, 0f, 0f, 0.55f)).GetComponent<Image>().raycastTarget = false;
        for (int i = 0; i < skills.Length && i < skillShade.Length; i++)
        {
            RectTransform slot = UIKit.Framed(root, skills[i].name, new Vector2(0.5f, 0f), new Vector2(-362f + i * 104f, 105f), new Vector2(100f, 116f),
                i >= 4 ? new Color(0.7f, 0.45f, 0.2f) : new Color(0.55f, 0.45f, 0.35f), new Color(0.12f, 0.08f, 0.07f));
            slot.GetComponent<Image>().raycastTarget = false;
            Text skillName = UIKit.Label(slot, skills[i].name, 20, TextAnchor.LowerCenter, UIKit.Bone);
            skillName.rectTransform.offsetMin = new Vector2(2f, 8f);
            skillName.rectTransform.offsetMax = new Vector2(-2f, -4f);
            // A long word is lettered a little smaller rather than broken in two ("SUPPRESS / IVE").
            int longest = 1;
            foreach (string word in skills[i].name.Split(' ')) longest = Mathf.Max(longest, word.Length);
            skillName.fontSize = Mathf.Clamp(Mathf.FloorToInt(98f / (0.58f * longest)), 15, 20);
            UIKit.TextAt(slot, skills[i].key, new Vector2(0f, 1f), new Vector2(26f, -16f), new Vector2(60f, 26f), 18, TextAnchor.MiddleLeft, Item.RarityColor(Rarity.Rare));
            RectTransform shade = UIKit.Stretch(slot, "Cooldown", new Color(0f, 0f, 0f, 0.7f));
            shade.offsetMin = new Vector2(3f, 3f);
            shade.offsetMax = new Vector2(-3f, -3f);
            shade.GetComponent<Image>().raycastTarget = false;
            skillShade[i] = shade;
            skillTimer[i] = UIKit.Label(slot, "", 30, TextAnchor.MiddleCenter, Color.white);
        }

        // Potion, left of the skill bar.
        RectTransform potion = UIKit.Framed(root, "Potion", new Vector2(0.5f, 0f), new Vector2(-549f, 105f), new Vector2(82f, 116f),
            new Color(0.6f, 0.1f, 0.1f), new Color(0.15f, 0.04f, 0.04f));
        potion.GetComponent<Image>().raycastTarget = false;
        UIKit.TextAt(potion, "Q", new Vector2(0f, 1f), new Vector2(22f, -16f), new Vector2(40f, 26f), 18, TextAnchor.MiddleLeft, Item.RarityColor(Rarity.Rare));
        potionText = UIKit.Label(potion, "", 20, TextAnchor.LowerCenter, UIKit.Bone);
        potionText.rectTransform.offsetMin = new Vector2(1f, 8f);
        potionText.rectTransform.offsetMax = new Vector2(-1f, -4f);
        potionText.fontSize = 17;

        // Life (left of the bar) and level.
        RectTransform hpBg = UIKit.Panel(root, "Life", new Vector2(0.5f, 0f), new Vector2(-50f, 196f), new Vector2(760f, 40f), new Color(0.035f, 0.043f, 0.063f, 0.92f));
        UIKit.AddOutline(hpBg, UIKit.BorderSteel);
        hpFill = UIKit.Stretch(hpBg, "Fill", Color.white);
        UIKit.Style(hpFill.GetComponent<Image>(), UIKit.LifeGradient);
        hpFill.offsetMin = new Vector2(3f, 3f);
        hpFill.offsetMax = new Vector2(-3f, -3f);
        hpFill.GetComponent<Image>().raycastTarget = false;
        hpText = UIKit.Label(hpBg, "", 24, TextAnchor.MiddleCenter);
        UIKit.TextAt(root, s.DisplayName + "  ·  " + s.hero.name, new Vector2(0.5f, 0f), new Vector2(-50f, 236f), new Vector2(760f, 34f), 24, TextAnchor.MiddleLeft, UIKit.Bone);
        levelText = UIKit.TextAt(root, "", new Vector2(0.5f, 0f), new Vector2(-50f, 236f), new Vector2(760f, 34f), 24, TextAnchor.MiddleRight, Item.RarityColor(Rarity.Legendary));
        // Above the name: rounds in the gun and spare, the grenade picked and the rockets left, the knife.
        BuildArsenal(root, s);

        BuildMinimap(root);

        // Level progress under the skill bar: current level on the left, next on the right.
        RectTransform xpBg = UIKit.Framed(root, "XP", new Vector2(0.5f, 0f), new Vector2(-50f, 15f), new Vector2(1000f, 28f),
            new Color(0.45f, 0.36f, 0.25f), new Color(0.04f, 0.03f, 0.05f, 0.9f));
        xpBg.GetComponent<Image>().raycastTarget = false;
        xpFill = UIKit.Stretch(xpBg, "Fill", Color.white);
        UIKit.Style(xpFill.GetComponent<Image>(), UIKit.ArcaneGradient);
        xpFill.offsetMin = new Vector2(3f, 3f);
        xpFill.offsetMax = new Vector2(-3f, -3f);
        xpFillImg = xpFill.GetComponent<Image>();
        xpFillImg.raycastTarget = false;
        xpText = UIKit.Label(xpBg, "", 15, TextAnchor.MiddleCenter, Color.white);
        xpLevelLeft = UIKit.TextAt(root, "", new Vector2(0.5f, 0f), new Vector2(-590f, 15f), new Vector2(70f, 28f), 22, TextAnchor.MiddleRight, Item.RarityColor(Rarity.Legendary));
        xpLevelRight = UIKit.TextAt(root, "", new Vector2(0.5f, 0f), new Vector2(490f, 15f), new Vector2(70f, 28f), 22, TextAnchor.MiddleLeft, UIKit.Dim);
        shownLevel = s.level;

        // Right of the bar: gold, kills, power.
        goldText = UIKit.TextAt(root, "", new Vector2(0.5f, 0f), new Vector2(560f, 170f), new Vector2(480f, 34f), 26, TextAnchor.MiddleRight, Item.RarityColor(Rarity.Rare));
        killText = UIKit.TextAt(root, "", new Vector2(0.5f, 0f), new Vector2(560f, 132f), new Vector2(480f, 32f), 24, TextAnchor.MiddleRight);
        powerText = UIKit.TextAt(root, "", new Vector2(0.5f, 0f), new Vector2(560f, 96f), new Vector2(480f, 32f), 24, TextAnchor.MiddleRight, Item.RarityColor(Rarity.Legendary));
        diffText = UIKit.TextAt(root, "", new Vector2(0.5f, 0f), new Vector2(560f, 62f), new Vector2(480f, 30f), 22, TextAnchor.MiddleRight, UIKit.Dim);

        // Top center: the enemy under the cursor.
        enemyBar = UIKit.Panel(root, "Enemy", new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(600f, 30f), new Color(0f, 0f, 0f, 0.7f));
        enemyBar.GetComponent<Image>().raycastTarget = false;
        enemyFill = UIKit.Stretch(enemyBar, "Fill", new Color(0.6f, 0.1f, 0.08f));
        enemyFill.offsetMin = new Vector2(2f, 2f);
        enemyFill.offsetMax = new Vector2(-2f, -2f);
        enemyFill.GetComponent<Image>().raycastTarget = false;
        enemyName = UIKit.TextAt(enemyBar, "", new Vector2(0.5f, 1f), new Vector2(0f, 22f), new Vector2(600f, 32f), 24, TextAnchor.MiddleCenter, UIKit.Bone);
        enemyBar.gameObject.SetActive(false);

        UIKit.MakeButton(root, "MENU", new Vector2(1f, 1f), new Vector2(-100f, -45f), new Vector2(150f, 50f), new Color(0f, 0f, 0f, 0.55f), 24, ShowMainMenu, UIKit.Bone);
        UIKit.MakeButton(root, "CHARACTER (I)", new Vector2(1f, 1f), new Vector2(-300f, -45f), new Vector2(220f, 50f), new Color(0f, 0f, 0f, 0.55f), 22, OpenInventory, UIKit.Bone);
        UIKit.MakeButton(root, "CONTROLS (H)", new Vector2(1f, 1f), new Vector2(-535f, -45f), new Vector2(230f, 50f), new Color(0f, 0f, 0f, 0.55f), 22, ShowControls, UIKit.Bone);
        // One short line: everything else is on the controls sheet (H).
        string hint = "H: all controls   ·   M: map   ·   I: character   ·   SPACE: jump   ·   CTRL: sneak   ·   T: portal to the safe zone";
        UIKit.TextAt(root, hint, new Vector2(0.5f, 1f), new Vector2(-330f, -20f), new Vector2(1180f, 30f), 20, TextAnchor.MiddleCenter, UIKit.Dim);

        BuildWorldHud(root);
        RefreshHud();
    }

    // Above the hero's name: a small cell for each piece of kit, its picture, its count and its key.
    void BuildArsenal(RectTransform root, PlayerStats s)
    {
        ammoCell = grenadeCell = rocketCell = aimHint = null;
        grenadeIcon = null;
        shownGrenade = -1;
        var cells = new System.Collections.Generic.List<(string icon, string key, int which)>();
        bool guns = Item.UsesMagazines((int)s.hero.style);
        if (guns) cells.Add(("AmmoBox", "R", 0));
        if (s.hero.style == CombatStyle.Ranged) { cells.Add(("FragGrenade", "C", 1)); cells.Add(("Bazooka", "E", 2)); }
        cells.Add(("Knife", "F", 3));
        const float gap = 8f;
        float Wd(int which) => which == 1 ? 300f : which == 3 ? 186f : 236f;    // the grenade cell lists all three kinds
        float total = -gap;
        foreach (var c in cells) total += Wd(c.which) + gap;
        float x = -50f - total / 2f;
        if (s.hero.style == CombatStyle.Ranged)
        {
            aimHint = UIKit.TextAt(root, "", new Vector2(0.5f, 0f), new Vector2(-50f, 345f), new Vector2(1100f, 34f), 22, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.55f));
            aimHint.raycastTarget = false;
            aimHint.gameObject.SetActive(false);
        }
        for (int i = 0; i < cells.Count; i++)
        {
            var c = cells[i];
            float w = Wd(c.which);
            RectTransform cell = UIKit.Panel(root, "Kit " + c.icon, new Vector2(0.5f, 0f), new Vector2(x + w / 2f, 290f), new Vector2(w, 50f), new Color(0f, 0f, 0f, 0.6f));
            x += w + gap;
            cell.GetComponent<Image>().raycastTarget = false;
            UIKit.AddOutline(cell, UIKit.BorderDim);
            Texture2D tex = Resources.Load<Texture2D>("ItemIcons/" + c.icon);
            if (tex)
            {
                RawImage pic = UIKit.Picture(cell, tex, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(44f, 44f));
                pic.raycastTarget = false;
                if (c.which == 1) grenadeIcon = pic;
            }
            Text t = UIKit.TextAt(cell, c.which == 3 ? "KNIFE" : "", new Vector2(0f, 0.5f), new Vector2(54f + (w - 84f) / 2f, 0f), new Vector2(w - 84f, 40f), 18, TextAnchor.MiddleLeft, new Color(1f, 0.88f, 0.6f));
            t.raycastTarget = false;
            t.supportRichText = true;
            UIKit.TextAt(cell, c.key, new Vector2(1f, 1f), new Vector2(-14f, -14f), new Vector2(28f, 26f), 20, TextAnchor.MiddleCenter, Item.RarityColor(Rarity.Rare));
            if (c.which == 0) ammoCell = t; else if (c.which == 1) grenadeCell = t; else if (c.which == 2) rocketCell = t;
        }
    }

    // ---------------- Map ----------------

    void BuildMinimap(RectTransform root)
    {
        MapSystem map = game.Map;
        if (!map || !map.MapTexture) return;

        // Minimap, bottom left. Rotated 45 degrees so "up" matches the camera, like Diablo IV.
        RectTransform frame = UIKit.Framed(root, "Minimap", new Vector2(0f, 0f), new Vector2(200f, 210f), new Vector2(330f, 330f),
            new Color(0.45f, 0.36f, 0.28f), new Color(0.02f, 0.02f, 0.02f));
        miniFrame = frame;
        frame.GetComponent<Image>().raycastTarget = false;
        RectTransform viewport = UIKit.Stretch(frame, "Viewport", new Color(1f, 1f, 1f, 1f));
        UIKit.Style(viewport.GetComponent<Image>(), UIKit.Cut);   // the map is clipped to the frame's cut corners
        viewport.offsetMin = new Vector2(4f, 4f);
        viewport.offsetMax = new Vector2(-4f, -4f);
        viewport.GetComponent<Image>().raycastTarget = false;
        Mask mask = viewport.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        RectTransform rotator = new GameObject("Rotator", typeof(RectTransform)).GetComponent<RectTransform>();
        rotator.SetParent(viewport, false);
        rotator.sizeDelta = new Vector2(322f * 1.42f, 322f * 1.42f);
        rotator.localEulerAngles = new Vector3(0f, 0f, 45f);
        miniMap = Raw(rotator, map.MapTexture);
        miniFog = Raw(rotator, map.FogTexture);

        miniBadgeRoot = UIKit.Stretch(frame, "Waypoints", Color.clear);
        miniBadges.Clear();
        bigBadges.Clear();
        miniArrow = Marker(frame, 40f, new Color(1f, 0.82f, 0.3f), new Color(1f, 0.95f, 0.7f));
        miniArrow.name = "Way Arrow";
        miniArrow.gameObject.SetActive(false);
        miniMarker = Marker(frame, 22f);
        exploredText = UIKit.TextAt(root, "", new Vector2(0f, 0f), new Vector2(200f, 395f), new Vector2(330f, 30f), 20, TextAnchor.MiddleCenter, UIKit.Dim);
        wayText = UIKit.TextAt(root, "", new Vector2(0f, 0f), new Vector2(215f, 446f), new Vector2(400f, 62f), 22, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.3f));
        sneakText = UIKit.TextAt(root, "SNEAKING", new Vector2(0f, 0f), new Vector2(200f, 500f), new Vector2(330f, 32f), 24, TextAnchor.MiddleCenter, new Color(0.65f, 1f, 0.75f));
        sneakText.gameObject.SetActive(false);

        // Full map (M), centered, north up.
        bigRoot = UIKit.Framed(root, "Full Map", new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(820f, 820f),
            new Color(0.45f, 0.36f, 0.28f), new Color(0.02f, 0.02f, 0.02f));
        bigRoot.GetComponent<Image>().raycastTarget = false;
        RectTransform inner = UIKit.Stretch(bigRoot, "Inner", Color.clear);
        inner.offsetMin = new Vector2(10f, 10f);
        inner.offsetMax = new Vector2(-10f, -10f);
        bigMap = Raw(inner, map.MapTexture);
        bigFog = Raw(inner, map.FogTexture);
        bigBadgeRoot = UIKit.Stretch(inner, "Waypoints", Color.clear);
        bigMarker = Marker(inner, 26f);
        StageDef here = game.Stage;
        UIKit.TextAt(bigRoot, here != null ? $"{here.name.ToUpper()}  ·  {here.actName}" : "THE MAP", new Vector2(0.5f, 1f), new Vector2(0f, 26f), new Vector2(800f, 40f), 30, TextAnchor.MiddleCenter, UIKit.Bone);
        // The list of places to go, to the right of the map.
        RectTransform listBox = UIKit.Card(bigRoot, "Way List", new Vector2(1f, 0.5f), new Vector2(250f, 20f), new Vector2(460f, 600f), new Color(0.03f, 0.035f, 0.05f, 0.94f));
        listBox.GetComponent<Image>().raycastTarget = false;
        UIKit.TitleAt(listBox, "WHERE TO GO", new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(420f, 40f), 28, TextAnchor.MiddleLeft);
        wayList = UIKit.TextAt(listBox, "", new Vector2(0.5f, 1f), new Vector2(0f, -325f), new Vector2(420f, 500f), 22, TextAnchor.UpperLeft, UIKit.TextMain);
        wayList.supportRichText = true;
        UIKit.TextAt(bigRoot, "GAME PAUSED   ·   M or Esc: back to the game", new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(800f, 34f), 22, TextAnchor.MiddleCenter, UIKit.ComicYellow);
        bigRoot.gameObject.SetActive(false);
    }

    static RawImage Raw(RectTransform parent, Texture tex)
    {
        GameObject go = new GameObject("Layer", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        RawImage img = go.GetComponent<RawImage>();
        img.texture = tex;
        img.raycastTarget = false;
        return img;
    }

    // An arrow made of a rotated square plus a tip, pointing "up" in its own space.
    static RectTransform Marker(RectTransform parent, float size) => Marker(parent, size, new Color(1f, 0.85f, 0.3f), new Color(1f, 0.95f, 0.6f));

    static RectTransform Marker(RectTransform parent, float size, Color bodyColor, Color tipColor)
    {
        RectTransform m = UIKit.Panel(parent, "Player", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), Color.clear);
        RectTransform body = UIKit.Panel(m, "Body", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.55f, size * 0.55f), bodyColor);
        body.localEulerAngles = new Vector3(0f, 0f, 45f);
        body.GetComponent<Image>().raycastTarget = false;
        RectTransform tip = UIKit.Panel(m, "Tip", new Vector2(0.5f, 0.5f), new Vector2(0f, size * 0.42f), new Vector2(size * 0.18f, size * 0.4f), tipColor);
        tip.GetComponent<Image>().raycastTarget = false;
        return m;
    }

    // A waypoint's badge: a small plate in its colour with its label ("1", "S2", "BOSS") in dark lettering.
    static RectTransform Badge(RectTransform parent)
    {
        RectTransform b = UIKit.Panel(parent, "Waypoint", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f), Color.white);
        Image img = b.GetComponent<Image>();
        UIKit.Style(img, UIKit.Cut4);
        img.raycastTarget = false;
        UIKit.AddOutline(b, new Color(0.03f, 0.02f, 0.03f, 1f), true);
        Text t = UIKit.Label(b, "", 20, TextAnchor.MiddleCenter, new Color(0.05f, 0.04f, 0.05f));
        t.font = UIKit.MetaFont;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
        foreach (Outline o in t.GetComponents<Outline>()) Destroy(o);      // dark letters on a bright plate: no ink edge
        foreach (Shadow sh in t.GetComponents<Shadow>()) Destroy(sh);
        return b;
    }

    static void SetBadge(RectTransform b, Waypoint w, Vector2 pos, float scale)
    {
        if (!b.gameObject.activeSelf) b.gameObject.SetActive(true);
        b.anchoredPosition = pos;
        b.sizeDelta = new Vector2(Mathf.Max(30f, 16f + w.label.Length * 13f), 30f) * scale;
        b.GetComponent<Image>().color = w.color;
        Text t = b.GetComponentInChildren<Text>();
        if (t && t.text != w.label) t.text = w.label;
    }

    void UpdateWaypoints(Transform hero, bool bigOpen)
    {
        if (!miniBadgeRoot) return;
        IReadOnlyList<Waypoint> ways = game.Waypoints;
        Waypoint next = game.NextWaypoint;
        while (miniBadges.Count < ways.Count) miniBadges.Add(Badge(miniBadgeRoot));
        for (int i = ways.Count; i < miniBadges.Count; i++) if (miniBadges[i].gameObject.activeSelf) miniBadges[i].gameObject.SetActive(false);

        // The minimap is turned 45 degrees and shows MiniWindow metres across 322 pixels, with the hero in the middle.
        const float pxPerMetre = 322f / MiniWindow, edge = 146f, k = 0.70710678f;
        bool arrow = false;
        for (int i = 0; i < ways.Count; i++)
        {
            Waypoint w = ways[i];
            float dx = w.at.x - hero.position.x, dz = w.at.z - hero.position.z;
            Vector2 p = new Vector2((dx - dz) * k, (dx + dz) * k) * pxPerMetre;
            float far = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));
            bool outside = far > edge;
            if (outside && w != next) { if (miniBadges[i].gameObject.activeSelf) miniBadges[i].gameObject.SetActive(false); continue; }
            if (outside) p *= edge / far;
            SetBadge(miniBadges[i], w, p, w == next ? 1f : 0.82f);
            if (w == next && outside)
            {
                // The way to go: an arrow just inside the badge, pointing out at it.
                arrow = true;
                Vector2 dir = p.normalized;
                miniArrow.anchoredPosition = p - dir * 40f;
                miniArrow.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                float beat = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 5f);
                miniArrow.localScale = new Vector3(beat, beat, 1f);
            }
        }
        if (miniArrow.gameObject.activeSelf != arrow) miniArrow.gameObject.SetActive(arrow);
        if (wayText)
        {
            string line = "";
            if (next != null)
            {
                float d = new Vector2(next.at.x - hero.position.x, next.at.z - hero.position.z).magnitude;
                line = $"NEXT: {next.label}  ·  {Mathf.RoundToInt(d)} m\n{next.title}";
            }
            if (wayText.text != line) wayText.text = line;
        }
        if (sneakText && sneakText.gameObject.activeSelf != PlayerController.Sneaking) sneakText.gameObject.SetActive(PlayerController.Sneaking);

        if (!bigOpen || !bigBadgeRoot) return;
        while (bigBadges.Count < ways.Count) bigBadges.Add(Badge(bigBadgeRoot));
        for (int i = ways.Count; i < bigBadges.Count; i++) if (bigBadges[i].gameObject.activeSelf) bigBadges[i].gameObject.SetActive(false);
        Vector2 size = bigBadgeRoot.rect.size;
        var list = new System.Text.StringBuilder();
        for (int i = 0; i < ways.Count; i++)
        {
            Waypoint w = ways[i];
            Vector2 uv = MapSystem.WorldToUV(w.at);
            SetBadge(bigBadges[i], w, new Vector2((uv.x - 0.5f) * size.x, (uv.y - 0.5f) * size.y), 1.15f);
            float d = new Vector2(w.at.x - hero.position.x, w.at.z - hero.position.z).magnitude;
            list.Append($"<color=#{ColorUtility.ToHtmlStringRGB(w.color)}>{w.label}</color>   {w.title}   <color=#8B98AD>{Mathf.RoundToInt(d)} m</color>\n\n");
        }
        if (ways.Count == 0) list.Append("Nothing is marked right now. The line at the top right of the screen says what to do.");
        else list.Append("<color=#8B98AD>1, 2, 3: your mission, in order.\nS: Ada's side jobs.  J: a shopkeeper's job.</color>");
        string text = list.ToString();
        if (wayList && wayList.text != text) wayList.text = text;
    }

    void UpdateMaps()
    {
        MapSystem map = game.Map;
        if (!hudRoot || !map || !miniMap || !game.InGame) return;
        Transform p = game.PlayerTransform;
        if (!p) return;

        Vector2 uv = MapSystem.WorldToUV(p.position);
        float w = MiniWindow * 1.42f / (MapSystem.HalfSize * 2f);
        Rect r = new Rect(uv.x - w * 0.5f, uv.y - w * 0.5f, w, w);
        miniMap.uvRect = r;
        miniFog.uvRect = r;

        float yaw = p.eulerAngles.y;
        miniMarker.localEulerAngles = new Vector3(0f, 0f, 45f - yaw);

        if (bigRoot && bigRoot.gameObject.activeSelf)
        {
            RectTransform inner = (RectTransform)bigMap.transform.parent;
            Vector2 size = inner.rect.size;
            bigMarker.anchoredPosition = new Vector2((uv.x - 0.5f) * size.x, (uv.y - 0.5f) * size.y);
            bigMarker.localEulerAngles = new Vector3(0f, 0f, -yaw);
        }
        if (exploredText && Time.frameCount % 30 == 0)
            exploredText.text = $"Explored {Mathf.RoundToInt(map.ExploredFraction() * 100f)}%";
        UpdateWaypoints(p, bigRoot && bigRoot.gameObject.activeSelf);
    }

    public void ClearHud()
    {
        bool mapWasOpen = MapOpen;
        if (hudRoot) Destroy(hudRoot);
        hudRoot = null;
        bigRoot = null;
        if (mapWasOpen) RefreshPause();
        CloseWallet();
        CloseInventory();
    }

    public void RefreshHud()
    {
        PlayerStats s = game.Stats;
        if (!hudRoot || !s) return;
        levelText.text = $"LEVEL {s.level}";
        if (potionText) potionText.text = $"POTION\n{s.potions}/{s.maxPotions}";
        goldText.text = Wallet.CoinValue >= 1f ? $"{Wallet.Money(s.gold)}  +  {Wallet.Money(Wallet.CoinValue)} coins  [B]" : $"{Wallet.Money(s.gold)}  [B] wallet";
        killText.text = $"{s.kills} kills";
        powerText.text = $"Power {s.Power}";
        diffText.text = Difficulty.Tier.name;
        if (InventoryOpen) BuildInventory();
    }

    void UpdateHudBars()
    {
        if (!hudRoot || !game.Stats) return;
        Health h = game.PlayerHealth;
        if (h)
        {
            float r = Mathf.Clamp01(h.Current / Mathf.Max(h.maxHealth, 1f));
            hpFill.anchorMax = new Vector2(r, 1f);
            hpText.text = $"{Mathf.CeilToInt(h.Current)} / {Mathf.CeilToInt(h.maxHealth)}";
        }
        PlayerStats st = game.Stats;
        float fill = Mathf.Clamp01(st.xp / st.XpToNext);
        xpFill.anchorMax = new Vector2(fill, 1f);
        if (st.level != shownLevel) { shownLevel = st.level; levelFlashUntil = Time.unscaledTime + 1.2f; }
        bool flash = Time.unscaledTime < levelFlashUntil;
        xpFillImg.color = flash ? Color.Lerp(Color.white, new Color(1f, 0.85f, 0.3f), Mathf.PingPong(Time.unscaledTime * 6f, 1f))
                                : Color.white;
        xpText.text = $"LEVEL {st.level}   ·   {Mathf.FloorToInt(st.xp)} / {Mathf.CeilToInt(st.XpToNext)} XP   ·   {Mathf.FloorToInt(fill * 100f)}%";
        xpLevelLeft.text = st.level.ToString();
        xpLevelRight.text = (st.level + 1).ToString();
        if (diffText) diffText.text = Difficulty.Tier.name;

        PlayerCombat combat = game.Combat;
        if (combat)
        {
            if (arsenalText) arsenalText.text = combat.ArsenalLine;
            if (ammoCell) ammoCell.text = combat.AmmoCell;
            if (grenadeCell) grenadeCell.text = combat.GrenadeCell;
            if (aimHint)
            {
                bool show = PlayerController.Aiming;
                if (aimHint.gameObject.activeSelf != show) aimHint.gameObject.SetActive(show);
                if (show) aimHint.text = combat.AimHint;
            }
            if (rocketCell) rocketCell.text = combat.RocketCell;
            if (grenadeIcon && combat.GrenadeKind != shownGrenade)
            {
                shownGrenade = combat.GrenadeKind;
                Texture2D t = Resources.Load<Texture2D>("ItemIcons/" + PlayerCombat.GrenadeIcons[shownGrenade]);
                if (t) grenadeIcon.texture = t;
            }
            for (int i = 0; i < skillShade.Length; i++)
            {
                if (!skillShade[i]) continue;
                float f = combat.CooldownFraction(i);
                skillShade[i].anchorMax = new Vector2(1f, f);
                float left = combat.CooldownRemaining(i);
                skillTimer[i].text = i > 0 && left > 0.05f ? Mathf.CeilToInt(left).ToString() : "";
            }
        }

        EnemyAI hovered = game.Controller ? game.Controller.Hovered : null;
        if (enemyBar)
        {
            bool show = hovered && !hovered.IsDead;
            enemyBar.gameObject.SetActive(show);
            if (show)
            {
                Health eh = hovered.GetComponent<Health>();
                enemyFill.anchorMax = new Vector2(Mathf.Clamp01(eh.Current / Mathf.Max(eh.maxHealth, 1f)), 1f);
                string who = hovered.IsCharmed ? hovered.name + "  (charmed)" : hovered.IsStunned ? hovered.name + "  (stunned)" : hovered.CanBeSurprised ? hovered.name + "  (has not seen you)" : hovered.name;
                enemyName.text = who + $"   ·   Level {game.Stats.level}";
            }
        }
    }

    // ---------------- Character & inventory ----------------

    static readonly ItemSlot[] LeftColumn = { ItemSlot.Helm, ItemSlot.Chest, ItemSlot.Gloves, ItemSlot.Boots };
    static readonly ItemSlot[] RightColumn = { ItemSlot.Amulet, ItemSlot.Ring, ItemSlot.Weapon, ItemSlot.Offhand };

    public void OpenInventory()
    {
        if (!game.InGame || MenuOpen) return;
        SetMap(false);
        SetPaused(true);
        selected = null;
        BuildInventory();
    }

    public void CloseInventory()
    {
        if (invRoot) Destroy(invRoot);
        invRoot = null;
        selected = null;
        if (!MenuOpen && game != null && game.InGame) SetPaused(false);
    }

    void BuildInventory()
    {
        if (invRoot) Destroy(invRoot);
        PlayerStats s = game.Stats;
        RectTransform root = UIKit.Stretch(canvas, "Inventory", new Color(0.02f, 0.01f, 0.01f, 0.9f));
        invRoot = root.gameObject;
        toastText.transform.parent.SetAsLastSibling();
        CharacterTabs(root);
        if (skillsTab)
        {
            UIKit.MakeButton(root, "X", new Vector2(1f, 1f), new Vector2(-70f, -60f), new Vector2(80f, 80f), new Color(0.3f, 0.05f, 0.05f, 0.9f), 40, CloseInventory);
            BuildSkills(root);
            return;
        }

        UIKit.TextAt(root, "CHARACTER", new Vector2(0.5f, 0.5f), new Vector2(-520f, 470f), new Vector2(700f, 70f), 48, TextAnchor.MiddleCenter, UIKit.Bone);
        UIKit.TextAt(root, "INVENTORY", new Vector2(0.5f, 0.5f), new Vector2(600f, 470f), new Vector2(700f, 70f), 48, TextAnchor.MiddleCenter, UIKit.Bone);
        UIKit.MakeButton(root, "X", new Vector2(1f, 1f), new Vector2(-70f, -60f), new Vector2(80f, 80f), new Color(0.3f, 0.05f, 0.05f, 0.9f), 40, CloseInventory);

        // Paperdoll: the hero in the middle, gear slots around.
        RectTransform doll = UIKit.Panel(root, "Hero", new Vector2(0.5f, 0.5f), new Vector2(-520f, 160f), new Vector2(300f, 470f), new Color(0.1f, 0.08f, 0.08f, 0.95f));
        UIKit.TextAt(doll, s.DisplayName, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(290f, 50f), 30, TextAnchor.MiddleCenter, UIKit.Bone);
        // The hero himself, live: gear shows on him as soon as it is put on. Drag to turn him.
        RenderTexture live = HeroPreview.Show(s.transform);
        if (live)
        {
            RawImage pic = Raw(doll, live);
            pic.raycastTarget = true;
            RectTransform prt = pic.GetComponent<RectTransform>();
            prt.offsetMin = new Vector2(4f, 62f);
            prt.offsetMax = new Vector2(-4f, -62f);
            pic.gameObject.AddComponent<HeroPreviewView>();
            pic.transform.SetAsFirstSibling();
        }
        UIKit.TextAt(doll, $"Level {s.level}", new Vector2(0f, 0f), new Vector2(75f, 32f), new Vector2(140f, 40f), 24, TextAnchor.MiddleCenter);
        UIKit.TextAt(doll, $"Power {s.Power}", new Vector2(1f, 0f), new Vector2(-80f, 32f), new Vector2(150f, 40f), 24, TextAnchor.MiddleCenter, Item.RarityColor(Rarity.Legendary));
        bool magazines = Item.UsesMagazines((int)s.hero.style);
        UIKit.TextAt(root, Wallet.Money(s.gold), new Vector2(0.5f, 0.5f), magazines ? new Vector2(-780f, -140f) : new Vector2(-520f, -100f), new Vector2(290f, 40f), 26, TextAnchor.MiddleCenter, Item.RarityColor(Rarity.Rare));

        for (int i = 0; i < 4; i++)
        {
            GearSlot(root, LeftColumn[i], new Vector2(-780f, 340f - i * 125f));
            GearSlot(root, RightColumn[i], new Vector2(-260f, 340f - i * 125f));
        }
        // The gun heroes' ninth slot, under the hero: the magazine.
        if (magazines) GearSlot(root, ItemSlot.Magazine, new Vector2(-520f, -140f));

        // Stats.
        string statsText =
            $"Damage per hit   {s.WeaponDamage * s.DamageMultiplier:0}\n" +
            $"Maximum Life   {s.MaxHealth:0}\n" +
            $"Armor   {s.Armor:0}  ({s.DamageReduction * 100f:0}% less damage taken)\n" +
            $"Attack Speed   +{s.Total(Stat.AttackSpeed):0.#}%\n" +
            $"Movement Speed   +{s.Total(Stat.MoveSpeed):0.#}%\n" +
            $"Critical Strike Chance   {s.CritChance * 100f:0.#}%";
        if (game.Combat && game.Combat.UsesAmmo)
            statsText += $"\nMagazine   {game.Combat.ClipSize} rounds   ·   carries {game.Combat.MaxReserve} spare";
        RectTransform statsPanel = UIKit.Panel(root, "Stats", new Vector2(0.5f, 0.5f), new Vector2(-520f, magazines ? -345f : -320f), new Vector2(820f, magazines ? 280f : 270f), UIKit.PanelDark);
        UIKit.Label(statsPanel, statsText, 26, TextAnchor.MiddleLeft, UIKit.Bone).GetComponent<RectTransform>().offsetMin = new Vector2(30f, 10f);

        // Bag grid: 6 x 5.
        for (int i = 0; i < PlayerStats.InventorySize; i++)
        {
            int col = i % 6, row = i / 6;
            Vector2 pos = new Vector2(330f + col * 108f, 370f - row * 108f);
            Item it = i < s.inventory.Count ? s.inventory[i] : null;
            ItemCell(root, it, pos, new Vector2(100f, 100f), false, ItemSlot.Weapon);
        }
        UIKit.TextAt(root, $"{s.inventory.Count} / {PlayerStats.InventorySize}", new Vector2(0.5f, 0.5f), new Vector2(600f, -150f), new Vector2(640f, 30f), 22, TextAnchor.MiddleRight, UIKit.Dim);

        if (selected != null) Tooltip(root, selected);
        else UIKit.TextAt(root, "Click an item to see its details.\nDouble-click it to put it on (or take it off).", new Vector2(0.5f, 0.5f), new Vector2(600f, -330f), new Vector2(640f, 90f), 26, TextAnchor.MiddleCenter, UIKit.Dim);
    }

    void GearSlot(RectTransform root, ItemSlot slot, Vector2 pos)
    {
        Item it = game.Stats.equipped[(int)slot];
        RectTransform cell = ItemCell(root, it, pos, new Vector2(115f, 115f), true, slot);
        if (it == null)
            UIKit.Label(cell, Item.SlotName(slot), 20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.35f));
    }

    RectTransform ItemCell(RectTransform root, Item it, Vector2 pos, Vector2 size, bool equipped, ItemSlot slot)
    {
        Color frame = it != null ? Item.RarityColor(it.rarity) : new Color(0.25f, 0.22f, 0.22f);
        if (it != null && it == selected) frame = Color.white;
        RectTransform cell = UIKit.Framed(root, it != null ? it.name : "Empty", new Vector2(0.5f, 0.5f), pos, size, frame, new Color(0.09f, 0.08f, 0.08f, 1f));
        ItemDrop drop = cell.gameObject.AddComponent<ItemDrop>();
        drop.ui = this; drop.gearSlot = equipped; drop.slot = slot;
        if (it == null) return cell;

        // The item's picture; its name only when there is no picture. Drag it onto a gear slot to wear it, or back into the bag to take it off.
        Texture2D icon = ItemIcons.For(it);
        if (icon) UIKit.Picture(cell, icon, new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), size * 0.84f).raycastTarget = false;
        else UIKit.Label(cell, it.name, 16, TextAnchor.MiddleCenter, Item.RarityColor(it.rarity));
        ItemDrag drag = cell.gameObject.AddComponent<ItemDrag>();
        drag.ui = this; drag.item = it; drag.icon = icon; drag.fromEquipped = equipped;
        UIKit.TextAt(cell, it.itemPower.ToString(), new Vector2(1f, 0f), new Vector2(-24f, 14f), new Vector2(60f, 22f), 16, TextAnchor.MiddleRight, UIKit.Dim);
        Button b = cell.gameObject.AddComponent<Button>();
        b.onClick.AddListener(() =>
        {
            // A second click on the same item, soon after the first: a double click. It puts the item on (or takes it off).
            bool twice = it == lastClicked && Time.unscaledTime - lastClickAt < 0.45f;
            lastClicked = it;
            lastClickAt = Time.unscaledTime;
            selected = it;
            if (twice) { lastClicked = null; QuickEquip(it, equipped); }
            else BuildInventory();
        });
        return cell;
    }

    Item lastClicked;
    float lastClickAt;

    // Double click: an item in the bag is put on; an item being worn goes back in the bag.
    void QuickEquip(Item it, bool worn)
    {
        PlayerStats s = game.Stats;
        if (!s || it == null) return;
        if (worn)
        {
            if (!s.Unequip(it.slot)) { Toast("Inventory full", new Color(1f, 0.4f, 0.35f)); BuildInventory(); }
            return;
        }
        bool done = s.Equip(it);
        if (s.equipNote != null) Toast(s.equipNote, new Color(1f, 0.6f, 0.35f));
        else if (done) SoundFX.Play(SoundFX.Click, s.transform.position, 0.5f);
        if (!done) BuildInventory();
    }

    void Tooltip(RectTransform root, Item it)
    {
        PlayerStats s = game.Stats;
        bool isEquipped = s.equipped[(int)it.slot] == it;
        Item worn = s.equipped[(int)it.slot];

        RectTransform tip = UIKit.Framed(root, "Tooltip", new Vector2(0.5f, 0.5f), new Vector2(600f, -338f), new Vector2(660f, 330f), Item.RarityColor(it.rarity), new Color(0.07f, 0.06f, 0.06f, 0.98f));
        UIKit.TextAt(tip, it.name, new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(620f, 44f), 30, TextAnchor.MiddleLeft, Item.RarityColor(it.rarity));
        UIKit.TextAt(tip, $"{it.rarity} {Item.SlotName(it.slot)}   ·   Item Power {it.itemPower}", new Vector2(0.5f, 1f), new Vector2(0f, -68f), new Vector2(620f, 30f), 22, TextAnchor.MiddleLeft, UIKit.Dim);

        var lines = new List<string> { it.BaseLabel };
        if (it.FitNote(s.hero) != null) lines.Add(it.FitNote(s.hero));
        else if (WeaponTraits.Note(it) != null) lines.Add(WeaponTraits.Note(it));
        foreach (Affix a in it.affixes) lines.Add(Item.StatLabel(a.stat, a.value));
        // Worn items use the whole width; an item that could replace one shares it with the comparison on the right.
        if (isEquipped) UIKit.TextAt(tip, string.Join("\n", lines), new Vector2(0.5f, 1f), new Vector2(0f, -165f), new Vector2(620f, 150f), 22, TextAnchor.UpperLeft, UIKit.Bone);
        else UIKit.TextAt(tip, string.Join("\n", lines), new Vector2(0f, 1f), new Vector2(180f, -172f), new Vector2(330f, 166f), 20, TextAnchor.UpperLeft, UIKit.Bone);

        if (!isEquipped)
        {
            string compare;
            Color cc;
            if (worn == null) { compare = "Slot is empty: an upgrade."; cc = new Color(0.4f, 1f, 0.4f); }
            else
            {
                int diff = it.itemPower - worn.itemPower;
                compare = diff >= 0 ? $"+{diff} Item Power vs equipped" : $"-{-diff} Item Power vs equipped";
                cc = diff >= 0 ? new Color(0.4f, 1f, 0.4f) : new Color(1f, 0.4f, 0.35f);
            }
            CompareStrip(tip, worn, it, compare, cc, new Vector2(-165f, -172f));

            UIKit.MakeButton(tip, "EQUIP", new Vector2(0f, 0f), new Vector2(110f, 40f), new Vector2(180f, 54f), new Color(0.15f, 0.4f, 0.15f, 1f), 26, () =>
            {
                selected = it;
                s.Equip(it);
                if (s.equipNote != null) Toast(s.equipNote, new Color(1f, 0.6f, 0.35f));
            });
            UIKit.MakeButton(tip, $"SALVAGE (+{s.SalvageValue(it)} gold)", new Vector2(1f, 0f), new Vector2(-170f, 40f), new Vector2(300f, 54f), new Color(0.35f, 0.08f, 0.06f, 1f), 22, () =>
            {
                selected = null;
                s.Salvage(it);
            });
        }
        else
        {
            UIKit.MakeButton(tip, "UNEQUIP", new Vector2(0f, 0f), new Vector2(120f, 40f), new Vector2(200f, 54f), new Color(0.25f, 0.22f, 0.2f, 1f), 26, () =>
            {
                if (!s.Unequip(it.slot)) Toast("Inventory full", new Color(1f, 0.4f, 0.35f));
            });
        }
    }

    // What would be replaced, at a glance: the item worn in that slot on the left, the item being looked at on the right,
    // an arrow between them in green (better) or red (worse), and the Item Power difference above.
    // `at` is the middle of the strip, measured from the top-right corner of the item's detail box.
    void CompareStrip(RectTransform tip, Item worn, Item it, string difference, Color verdict, Vector2 at, bool nameWorn = false)
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform strip = UIKit.Panel(tip, "Compare", new Vector2(1f, 1f), at, new Vector2(320f, 164f), Color.clear);
        UIKit.TextAt(strip, difference, mid, new Vector2(0f, 74f), new Vector2(320f, 26f), 18, TextAnchor.MiddleCenter, verdict);

        void Cell(Item item, float x, string tag, Color tagColor)
        {
            UIKit.MetaAt(strip, tag, mid, new Vector2(x, 48f), new Vector2(160f, 22f), 14, TextAnchor.MiddleCenter, tagColor);
            Color frame = item != null ? Item.RarityColor(item.rarity) : new Color(0.25f, 0.22f, 0.22f);
            RectTransform cell = UIKit.Framed(strip, item != null ? item.name : "Empty", mid, new Vector2(x, -4f), new Vector2(78f, 78f), frame, new Color(0.09f, 0.08f, 0.08f, 1f));
            cell.GetComponent<Image>().raycastTarget = false;
            Texture2D icon = ItemIcons.For(item);
            if (item == null) UIKit.Label(cell, "EMPTY", 13, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.35f));
            else if (icon) UIKit.Picture(cell, icon, mid, new Vector2(0f, 1f), new Vector2(66f, 66f));
            else UIKit.Label(cell, item.name, 12, TextAnchor.MiddleCenter, Item.RarityColor(item.rarity));
            UIKit.TextAt(strip, item != null ? $"Power {item.itemPower}" : "nothing worn", mid, new Vector2(x, -56f), new Vector2(160f, 22f), 16, TextAnchor.MiddleCenter,
                item != null ? UIKit.Bone : UIKit.Dim);
        }
        Cell(worn, -90f, "EQUIPPED NOW", UIKit.TextMuted);
        Cell(it, 90f, "THIS ITEM", UIKit.ComicYellow);

        // The arrow: a bar and a head, pointing from what is worn to what would replace it.
        RectTransform bar = UIKit.Panel(strip, "Arrow", mid, new Vector2(-5f, -4f), new Vector2(40f, 8f), verdict);
        bar.GetComponent<Image>().sprite = null;
        bar.GetComponent<Image>().raycastTarget = false;
        RectTransform head = UIKit.Panel(strip, "Arrow Head", mid, new Vector2(16f, -4f), new Vector2(18f, 18f), verdict);
        head.GetComponent<Image>().sprite = null;
        head.GetComponent<Image>().raycastTarget = false;
        head.localEulerAngles = new Vector3(0f, 0f, 45f);

        if (worn != null && nameWorn)
            UIKit.TextAt(strip, "replaces " + worn.name, mid, new Vector2(0f, -78f), new Vector2(330f, 20f), 13, TextAnchor.MiddleCenter, UIKit.Dim);
    }
}
