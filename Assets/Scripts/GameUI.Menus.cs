using UnityEngine;
using UnityEngine.UI;

// Menu screens in the game's look: shared frame (backdrop, top bar), the main menu with the
// spinning rift, hero select (roster / stage / inspector) and hero naming.
public partial class GameUI
{
    static int selectedHero;
    static int selectedAbility;

    // Every menu screen: dark veil over the world, glows, grid, embers and the top bar.
    static Texture2D menuArt;
    static Texture2D MenuArt => menuArt ? menuArt : (menuArt = Resources.Load<Texture2D>("Branding/menu_art"));

    RectTransform NewScreen(string name, float dim = 0.78f)
    {
        if (menuRoot) Destroy(menuRoot);
        if (game.Showcase) game.Showcase.SetActive(false);
        Color veil = UIKit.Void;
        veil.a = dim;
        RectTransform root = UIKit.Stretch(canvas, name, veil);
        menuRoot = root.gameObject;
        UIFx.Backdrop(root);
        TopBar(root);
        toastText.transform.parent.SetAsLastSibling();
        return root;
    }

    void TopBar(RectTransform root)
    {
        UIKit.Chip(root, "WONDER GAMES", new Vector2(0f, 1f), new Vector2(150f, -40f), 230f, new Color(0.8f, 0.84f, 0.9f), diamond: true);
        RectTransform tabs = UIKit.Panel(root, "Tabs", new Vector2(0f, 1f), new Vector2(560f, -40f), new Vector2(520f, 44f), new Color(0.04f, 0.047f, 0.07f, 0.85f));
        UIKit.AddOutline(tabs, UIKit.BorderDim);
        string current = root.name;
        void Tab(string label, float x, bool on, System.Action go)
        {
            Button b = UIKit.MakeButton(tabs, label, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(120f, 34f),
                on ? new Color(0.55f, 0.15f, 0.06f, 0.85f) : new Color(0f, 0f, 0f, 0.01f), 17, go, on ? Color.white : UIKit.TextMuted);
            if (!on) b.GetComponent<Image>().sprite = null;
        }
        Tab("MENU", 68f, current == "Main Menu", ShowMainMenu);
        Tab("HEROES", 194f, current == "Hero Select" || current == "Name Hero", ShowHeroSelect);
        Tab("LOAD", 320f, current == "Load Game", () => ShowSlots(false));
        Tab("SETTINGS", 446f, current == "Settings", ShowSettings);

        float x = -150f;
        UIKit.Chip(root, Difficulty.Tier.name.ToUpper(), new Vector2(1f, 1f), new Vector2(x, -40f), 220f, UIKit.EmberBright);
        if (game.InGame && game.Stats)
        {
            UIKit.Chip(root, Wallet.Money(game.Stats.gold), new Vector2(1f, 1f), new Vector2(x - 240f, -40f), 220f, UIKit.Gold);
            UIKit.Chip(root, $"LV {game.Stats.level}", new Vector2(1f, 1f), new Vector2(x - 420f, -40f), 120f, UIKit.Arcane);
        }
        RectTransform line = UIKit.Panel(root, "Line", new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(1864f, 1f), new Color(1f, 1f, 1f, 0.08f));
        line.GetComponent<Image>().raycastTarget = false;
    }

    void Header(RectTransform root, string text)
    {
        UIKit.TitleAt(root, text, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(1400f, 80f), 56, TextAnchor.MiddleCenter);
    }

    void Back(RectTransform root)
    {
        UIKit.PolyButton(root, "BACK", "ESC", new Vector2(0f, 0f), new Vector2(210f, 64f), new Vector2(320f, 58f), false, true, ShowMainMenu, 24);
    }

    // ---------------- Main menu ----------------

    public void ShowMainMenu()
    {
        CloseInventory();
        SetMap(false);
        SetPaused(game.InGame);
        RectTransform root = NewScreen("Main Menu", MenuArt ? 0.0f : 0.78f);
        if (MenuArt)
        {
            // Painted key art behind the menu, drifting slowly, darkened on the left where the buttons are.
            RawImage art = UIKit.Picture(root, MenuArt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
            AspectRatioFitter fit = art.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = (float)MenuArt.width / MenuArt.height;
            art.raycastTarget = false;
            art.gameObject.AddComponent<SlowZoom>();
            art.transform.SetAsFirstSibling();
            RectTransform shade = UIKit.Panel(root, "Shade", new Vector2(0f, 0.5f), new Vector2(380f, 0f), new Vector2(900f, 1200f), new Color(0.02f, 0.02f, 0.04f, 0.72f));
            shade.GetComponent<Image>().raycastTarget = false;
            shade.SetSiblingIndex(1);
        }
        if (!game.InGame) Music.Play("theme");

        // Left column: tag, logo, buttons.
        const float colX = 330f;
        UIKit.Chip(root, "DEMONS & MONSTERS  ·  PC  ·  v0.5", new Vector2(0f, 0.5f), new Vector2(colX - 70f, 428f), 380f, UIKit.EmberBright, fontSize: 13);
        if (GameLogo) UIKit.Picture(root, GameLogo, new Vector2(0f, 0.5f), new Vector2(colX, 258f), new Vector2(540f, 302f));
        else UIKit.TitleAt(root, "AZAZEL", new Vector2(0f, 0.5f), new Vector2(colX, 260f), new Vector2(560f, 140f), 110, TextAnchor.MiddleLeft);

        float y = 92f;
        void AddButton(string text, string meta, bool primary, bool enabled, System.Action action)
        {
            float h = primary ? 72f : 54f;
            y -= h * 0.5f;
            UIKit.PolyButton(root, text, meta, new Vector2(0f, 0.5f), new Vector2(colX, y), new Vector2(520f, h), primary, enabled, action, primary ? 30 : 24);
            y -= h * 0.5f + 10f;
        }

        PlayerStats s = game.InGame ? game.Stats : null;
        if (s) AddButton("CONTINUE", $"LV {s.level}  ·  STAGE {s.stage + 1}", true, true, Resume);
        AddButton("NEW GAME", $"{HeroDef.All.Length} HEROES", !s, true, ShowHeroSelect);
        AddButton("LOAD GAME", $"{SaveSystem.Slots} SLOTS", false, true, () => ShowSlots(false));
        AddButton("SAVE GAME", s ? "" : "IN GAME ONLY", false, s, () => ShowSlots(true));
        AddButton("DIFFICULTY", Difficulty.Tier.name.ToUpper(), false, true, ShowDifficulty);
        if (GameBootstrap.TestMode && !StageDef.Demo) AddButton("TEST: JUMP TO STAGE", $"{StageDef.MainCount} STAGES", false, true, ShowStageSelect);
        AddButton("FEEDBACK", "TELL US", false, true, ShowFeedback);
        AddButton("SETTINGS", "", false, true, ShowSettings);
        AddButton("QUIT", "", false, true, Quit);

        // Center-right: the rift, slowly turning, with the hero card in its heart.
        Vector2 riftPos = new Vector2(250f, -20f);
        RawImage glow = UIFx.Glow(root, new Vector2(0.5f, 0.5f), riftPos, new Vector2(900f, 900f), new Color(1f, 0.3f, 0.08f, 0.35f));
        glow.gameObject.AddComponent<Pulse>().period = 4f;
        RawImage ring = UIKit.Picture(root, UIFx.RiftRing, new Vector2(0.5f, 0.5f), riftPos, new Vector2(660f, 660f));
        ring.color = new Color(1f, 0.45f, 0.18f, 0.9f);
        ring.gameObject.AddComponent<Spin>();
        RawImage inner = UIKit.Picture(root, UIFx.RiftRingInner, new Vector2(0.5f, 0.5f), riftPos, new Vector2(660f, 660f));
        inner.color = new Color(1f, 0.6f, 0.3f, 0.55f);
        inner.gameObject.AddComponent<Spin>().degreesPerSecond = 360f / 60f;

        RectTransform core = UIKit.Card(root, "Rift Core", new Vector2(0.5f, 0.5f), riftPos, new Vector2(420f, 270f),
            new Color(0.043f, 0.055f, 0.082f, 0.9f), new Color(1f, 0.42f, 0.19f, 0.5f));
        if (s)
        {
            UIKit.TextAt(core, "THE HUNT CONTINUES", new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(380f, 34f), 24, TextAnchor.MiddleCenter, UIKit.EmberBright);
            StageDef st = game.Stage;
            UIKit.TextAt(core, $"{st.actName}\n{st.name}", new Vector2(0.5f, 1f), new Vector2(0f, -95f), new Vector2(380f, 64f), 19, TextAnchor.MiddleCenter, UIKit.TextMuted);
            UIKit.Chip(core, $"{s.DisplayName.ToUpper()}  ·  {s.hero.name}", new Vector2(0.5f, 0f), new Vector2(0f, 90f), 360f, s.hero.accent, fontSize: 14);
            UIKit.MetaAt(core, $"POWER {s.Power}   ·   KILLS {s.kills}", new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(380f, 30f), 15, TextAnchor.MiddleCenter, UIKit.Gold);
        }
        else
        {
            UIKit.TextAt(core, "THE GATE IS OPEN", new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(380f, 34f), 24, TextAnchor.MiddleCenter, UIKit.EmberBright);
            UIKit.TextAt(core, "A cult has torn a rift beneath the city.\nFrom coast to coast, the possessed are rising.", new Vector2(0.5f, 1f), new Vector2(0f, -105f), new Vector2(380f, 80f), 19, TextAnchor.MiddleCenter, UIKit.TextMuted);
            UIKit.Chip(core, "NO HERO IN PLAY", new Vector2(0.5f, 0f), new Vector2(0f, 48f), 260f, UIKit.TextMuted, fontSize: 14);
        }
    }

    // ---------------- Hero select ----------------

    static readonly string[] RatingNames = { "Health", "Damage", "Range", "Control", "Difficulty" };
    // What each rating on the hero-select screen means (shown when the mouse is over it).
    static readonly string[] RatingAbout =
    {
        "How much punishment the hero takes before going down. High: you can stand in the middle of a fight. Low: stay out of reach.",
        "How hard the hero hits. High: enemies drop fast. Low: fights take longer, so position and skills matter more.",
        "How far the hero's attacks reach. High: you kill from across the street. Low: you have to walk up to every enemy.",
        "How well the hero stops enemies from acting: stuns, knockbacks, slows, blinding smoke, and charming enemies so they fight for you. High control wins fights by taking enemies out of them, not by raw damage.",
        "How much skill the hero asks of you. Low: forgiving, good for a first game. High: fragile or tricky, strong once you know the skills.",
    };

    void ShowHeroSelect()
    {
        RectTransform root = NewScreen("Hero Select", 0.35f);
        selectedHero = Mathf.Clamp(selectedHero, 0, HeroDef.All.Length - 1);
        HeroDef h = HeroDef.All[selectedHero];
        HeroShowcase show = game.Showcase;
        Header(root, "CHOOSE YOUR HERO");

        // ---- All four heroes together on one stage: click one to pick him ----
        if (show)
        {
            show.SetLineup(true);
            show.selected = selectedHero;
            RawImage stagePic = UIKit.Picture(root, show.lineupTexture, new Vector2(0.5f, 0.5f), new Vector2(0f, 130f), new Vector2(1920f, 1080f));
            stagePic.raycastTarget = true;
            stagePic.transform.SetSiblingIndex(1);
            LineupPicker pick = stagePic.gameObject.AddComponent<LineupPicker>();
            pick.showcase = show;
            pick.onPick = i => { if (i == selectedHero) return; selectedHero = i; selectedAbility = 0; if (SoundFX.Click) SoundFX.Play(SoundFX.Click, Camera.main ? Camera.main.transform.position : Vector3.zero, 0.5f); ShowHeroSelect(); };
            pick.onChoose = i => { selectedHero = i; ShowNameHero(i); };

            // A name plate under each hero, in his colour; the chosen one is lit.
            RectTransform picRt = stagePic.rectTransform;
            for (int i = 0; i < HeroDef.All.Length; i++)
            {
                HeroDef hd = HeroDef.All[i];
                bool on = i == selectedHero;
                Vector2 feet = show.FeetOnPicture(i);
                Vector2 pos = new Vector2((feet.x - 0.5f) * picRt.sizeDelta.x, (feet.y - 0.5f) * picRt.sizeDelta.y + 130f - 62f);
                RectTransform plate = UIKit.Panel(root, "Plate " + hd.name, new Vector2(0.5f, 0.5f), pos, new Vector2(320f, 76f),
                    on ? new Color(hd.accent.r * 0.3f, hd.accent.g * 0.3f, hd.accent.b * 0.3f, 0.95f) : new Color(0.04f, 0.045f, 0.065f, 0.82f));
                UIKit.AddOutline(plate, on ? hd.accent : UIKit.BorderDim);
                int idx = i;
                plate.gameObject.AddComponent<Button>().onClick.AddListener(() => pick.onPick(idx));
                UIKit.TitleAt(plate, hd.name, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(310f, 34f), on ? 28 : 24, TextAnchor.MiddleCenter, on ? Color.white : UIKit.TextMain);
                UIKit.MetaAt(plate, hd.classTag, new Vector2(0.5f, 0.5f), new Vector2(0f, -19f), new Vector2(310f, 24f), 20, TextAnchor.MiddleCenter, on ? hd.accent : UIKit.TextMuted);
            }
        }

        // ---- The chosen hero: who he is, how he fights ----
        RectTransform info = UIKit.Card(root, "Inspector", new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1820f, 270f),
            new Color(0.035f, 0.04f, 0.058f, 0.93f), new Color(h.accent.r, h.accent.g, h.accent.b, 0.6f));
        UIKit.TitleAt(info, h.name, new Vector2(0f, 1f), new Vector2(230f, -42f), new Vector2(420f, 52f), 40, TextAnchor.MiddleLeft, Color.white);
        UIKit.TextAt(info, h.role, new Vector2(0f, 1f), new Vector2(230f, -82f), new Vector2(420f, 28f), 18, TextAnchor.MiddleLeft, h.accent);
        Text lore = UIKit.TextAt(info, h.lore ?? "", new Vector2(0f, 1f), new Vector2(230f, -170f), new Vector2(420f, 140f), 16, TextAnchor.UpperLeft, UIKit.TextMuted);
        lore.lineSpacing = 1.1f;

        Sprite statFill = UIKit.Gradient(h.accent, Color.white);
        Text detailTitle = null, detailBody = null;     // the box on the right: an ability, or the rating under the mouse
        SkillDef[] skills = SkillBook.For(h.style);
        selectedAbility = Mathf.Clamp(selectedAbility, 0, skills.Length - 1);
        void Detail(int rating)
        {
            if (!detailTitle || !detailBody) return;
            detailTitle.text = rating >= 0 ? RatingNames[rating].ToUpper() : skills[selectedAbility].name.ToUpper();
            detailBody.text = rating >= 0 ? RatingAbout[rating] : skills[selectedAbility].description;
        }
        for (int r = 0; r < RatingNames.Length; r++)
        {
            int ri = r;
            float v = h.ratings != null && r < h.ratings.Length ? h.ratings[r] : 0.5f;
            float ry = -40f - r * 44f;
            // Point at a rating to read what it means.
            RectTransform hit = UIKit.Panel(info, "Rating " + RatingNames[r], new Vector2(0f, 1f), new Vector2(640f, ry - 8f), new Vector2(310f, 42f), new Color(0f, 0f, 0f, 0.01f));
            hit.GetComponent<Image>().sprite = null;
            HoverCall hc = hit.gameObject.AddComponent<HoverCall>();
            hc.enter = () => Detail(ri);
            hc.exit = () => Detail(-1);
            UIKit.TextAt(info, RatingNames[r], new Vector2(0f, 1f), new Vector2(640f, ry), new Vector2(300f, 24f), 16, TextAnchor.MiddleLeft, UIKit.TextMain);
            UIKit.MetaAt(info, Mathf.RoundToInt(v * 100f).ToString(), new Vector2(0f, 1f), new Vector2(640f, ry), new Vector2(300f, 24f), 13, TextAnchor.MiddleRight, h.accent);
            UIKit.Bar(info, new Vector2(0f, 1f), new Vector2(640f, ry - 19f), new Vector2(290f, 10f), v, statFill);
        }
        UIKit.MetaAt(info, "POINT AT A RATING OR CLICK A SKILL TO READ WHAT IT DOES", new Vector2(0f, 1f), new Vector2(1180f, -22f), new Vector2(700f, 24f), 14, TextAnchor.MiddleLeft, UIKit.TextMuted);

        // The hero's skills: a box per key (its name and what it does show beside them when it is picked).
        for (int k = 0; k < skills.Length; k++)
        {
            int ki = k;
            bool on = k == selectedAbility;
            RectTransform box = UIKit.Panel(info, skills[k].name, new Vector2(0f, 1f), new Vector2(880f + k * 84f, -78f), new Vector2(78f, 60f),
                on ? new Color(0.137f, 0.118f, 0.176f, 0.95f) : new Color(0.063f, 0.078f, 0.114f, 0.95f));
            UIKit.AddOutline(box, on ? h.accent : UIKit.BorderSteel);
            box.gameObject.AddComponent<Button>().onClick.AddListener(() => { selectedAbility = ki; ShowHeroSelect(); });
            Text keyText = UIKit.Label(box, skills[k].key, 20, TextAnchor.MiddleCenter, on ? Color.white : h.accent);
            keyText.font = UIKit.MetaFont;
            keyText.rectTransform.offsetMin = keyText.rectTransform.offsetMax = Vector2.zero;
        }
        detailTitle = UIKit.TextAt(info, "", new Vector2(0f, 1f), new Vector2(1160f, -132f), new Vector2(660f, 28f), 22, TextAnchor.MiddleLeft, h.accent);
        detailBody = UIKit.TextAt(info, "", new Vector2(0f, 1f), new Vector2(1160f, -206f), new Vector2(660f, 110f), 20, TextAnchor.UpperLeft, new Color(0.8f, 0.84f, 0.88f));
        Detail(-1);

        UIKit.PolyButton(info, "CHOOSE HERO", "ENTER", new Vector2(1f, 0.5f), new Vector2(-180f, 28f), new Vector2(300f, 72f), true, true, () => ShowNameHero(selectedHero), 28);
        UIKit.PolyButton(info, "BACK", "ESC", new Vector2(1f, 0.5f), new Vector2(-180f, -60f), new Vector2(300f, 52f), false, true, ShowMainMenu, 20);
        if (game.InGame)
            UIKit.TextAt(root, "Starting a new game ends the current one. Save first if you want to keep it.", new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(1200f, 30f), 17, TextAnchor.MiddleCenter, UIKit.TextMuted);
        UIKit.MetaAt(root, "CLICK A HERO TO SEE HIM  ·  DOUBLE-CLICK OR ENTER TO CHOOSE  ·  LEFT / RIGHT ARROWS TO BROWSE", new Vector2(0.5f, 1f), new Vector2(0f, -185f), new Vector2(1700f, 26f), 14, TextAnchor.MiddleCenter, UIKit.TextMuted);

        root.gameObject.AddComponent<KeyAction>().Init(KeyCode.Return, () => ShowNameHero(selectedHero));
        root.gameObject.AddComponent<KeyAction>().Init(KeyCode.RightArrow, () => { selectedHero = (selectedHero + 1) % HeroDef.All.Length; selectedAbility = 0; ShowHeroSelect(); });
        root.gameObject.AddComponent<KeyAction>().Init(KeyCode.LeftArrow, () => { selectedHero = (selectedHero + HeroDef.All.Length - 1) % HeroDef.All.Length; selectedAbility = 0; ShowHeroSelect(); });
    }

    // ---------------- Naming the hero ----------------

    void ShowNameHero(int index)
    {
        HeroDef h = HeroDef.All[index];
        RectTransform root = NewScreen("Name Hero");
        Header(root, "NAME YOUR HERO");

        RectTransform frame = UIKit.Card(root, "Portrait", new Vector2(0.5f, 0.5f), new Vector2(-380f, -50f), new Vector2(560f, 720f),
            new Color(0.04f, 0.047f, 0.07f, 0.92f), new Color(h.accent.r, h.accent.g, h.accent.b, 0.7f));
        UIFx.Glow(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 720f), new Color(h.accent.r, h.accent.g, h.accent.b, 0.2f));
        UIFx.Glow(frame, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(400f, 90f), new Color(h.accent.r, h.accent.g, h.accent.b, 0.55f));
        if (game.Showcase && game.Showcase.textures != null && index < game.Showcase.textures.Length)
            UIKit.Picture(frame, game.Showcase.textures[index], new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(536f, 670f)).gameObject.AddComponent<FloatY>();

        RectTransform panel = UIKit.Card(root, "Name Panel", new Vector2(0.5f, 0.5f), new Vector2(330f, -50f), new Vector2(720f, 720f));
        UIKit.Chip(panel, h.classTag, new Vector2(0.5f, 1f), new Vector2(0f, -50f), 300f, h.accent, fontSize: 14);
        UIKit.TitleAt(panel, h.name, new Vector2(0.5f, 1f), new Vector2(0f, -115f), new Vector2(660f, 70f), 50, TextAnchor.MiddleCenter, Color.white);
        UIKit.TextAt(panel, h.role, new Vector2(0.5f, 1f), new Vector2(0f, -165f), new Vector2(660f, 36f), 20, TextAnchor.MiddleCenter, h.accent);
        UIKit.TextAt(panel, "Skills: " + SkillBook.Names(h.style), new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(660f, 36f), 18, TextAnchor.MiddleCenter, UIKit.TextMuted);

        UIKit.MetaAt(panel, "HERO NAME", new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(560f, 30f), 14, TextAnchor.MiddleLeft, UIKit.TextMuted);
        InputField field = UIKit.InputBox(panel, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(560f, 84f), 42, "Type a name...", 16);
        string[] pool = h.suggestedNames != null && h.suggestedNames.Length > 0 ? h.suggestedNames : new[] { h.name };
        field.text = pool[Random.Range(0, pool.Length)];

        void Begin()
        {
            string n = field.text.Trim();
            if (n.Length == 0) n = pool[0];
            Resume();
            if (menuRoot) Destroy(menuRoot);
            ShowStory(() => game.NewGame(index, n));
        }

        UIKit.PolyButton(panel, "RANDOM NAME", "", new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(560f, 58f), false, true,
            () => field.text = pool[Random.Range(0, pool.Length)], 24);
        UIKit.PolyButton(panel, "BEGIN", "ENTER", new Vector2(0.5f, 0.5f), new Vector2(0f, -200f), new Vector2(560f, 76f), true, true, Begin, 32);
        field.onEndEdit.AddListener(_ => { if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Begin(); });
        field.ActivateInputField();

        UIKit.PolyButton(root, "BACK", "ESC", new Vector2(0f, 0f), new Vector2(210f, 64f), new Vector2(320f, 58f), false, true, ShowHeroSelect, 24);
        if (game.Showcase) game.Showcase.SetActive(true);
    }
}

// The line-up picture on the hero-select screen: pointing at a hero lights him, clicking picks him, a double click chooses him.
public class LineupPicker : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
{
    public HeroShowcase showcase;
    public System.Action<int> onPick, onChoose;
    RectTransform rt;
    Canvas canvas;

    void Awake() { rt = GetComponent<RectTransform>(); canvas = GetComponentInParent<Canvas>(); }

    int HeroUnder(Vector2 screen)
    {
        if (!showcase || !rt) return -1;
        Camera cam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, cam, out Vector2 local)) return -1;
        Rect r = rt.rect;
        return showcase.HeroAt(new Vector2((local.x - r.x) / r.width, (local.y - r.y) / r.height));
    }

    void Update()
    {
        if (showcase) showcase.hovered = HeroUnder(Input.mousePosition);
    }

    void OnDisable() { if (showcase) showcase.hovered = -1; }

    public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e)
    {
        int i = HeroUnder(e.position);
        if (i < 0) return;
        if (e.clickCount >= 2) onChoose?.Invoke(i); else onPick?.Invoke(i);
    }
}

// Runs an action when a key is pressed while this screen is open (Enter to choose a hero).
public class KeyAction : MonoBehaviour
{
    KeyCode key;
    System.Action action;
    public void Init(KeyCode k, System.Action a) { key = k; action = a; }
    void Update() { if (action != null && (Input.GetKeyDown(key) || (key == KeyCode.Return && Input.GetKeyDown(KeyCode.KeypadEnter)))) action(); }
}

// Calls back when the mouse comes over a piece of the screen and when it leaves (ratings on the hero-select screen).
public class HoverCall : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
{
    public System.Action enter, exit;
    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => enter?.Invoke();
    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => exit?.Invoke();
}
