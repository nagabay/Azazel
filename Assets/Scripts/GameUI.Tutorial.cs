using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// How to play. Two things, built from the same list of steps:
//   the tutorial: one small popup per subject, shown step by step on a player's first new game (the game waits meanwhile);
//   the controls sheet: every key on one screen, opened with H in the game or from Settings, with a button to replay the tutorial.
// A key added to the game belongs in Steps() below, so both stay complete.
public partial class GameUI
{
    class HelpRow
    {
        public string text;
        public string[] keys;
        public HelpRow(string text, params string[] keys) { this.text = text; this.keys = keys; }
    }

    class HelpStep
    {
        public string title, note, highlight;   // highlight: the name of the HUD element this step is about
        public List<HelpRow> rows = new List<HelpRow>();
    }

    GameObject tutorialRoot, controlsRoot;
    List<HelpStep> tutorialSteps;
    int tutorialStep;

    public bool TutorialOpen => tutorialRoot != null || controlsRoot != null;

    static bool TutorialSeen
    {
        get => PlayerPrefs.GetInt("tutorialSeen", 0) == 1;
        set { PlayerPrefs.SetInt("tutorialSeen", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    // Every control in the game, grouped by subject. With a hero in play the skills are named; otherwise they are described in general.
    List<HelpStep> Steps(bool everything)
    {
        PlayerStats s = game.InGame ? game.Stats : null;
        SkillDef[] skills = s ? SkillBook.For(s.hero.style) : null;
        bool click = PlayerController.Mode == MoveMode.ClickToMove;
        bool veteran = s && s.hero.style == CombatStyle.Ranged;
        var steps = new List<HelpStep>();

        var move = new HelpStep { title = "MOVING", note = "Settings > Movement switches between click to move and WASD with mouse aim." };
        move.rows.Add(new HelpRow("Move. Hold two keys to move diagonally.", "W", "A", "S", "D"));
        move.rows.Add(new HelpRow("The arrow keys move you as well.", "ARROWS"));
        if (click || everything) move.rows.Add(new HelpRow(everything ? "Click to move: click or hold on the ground to walk there." : "Click or hold on the ground to walk there.", "LEFT MOUSE"));
        move.rows.Add(new HelpRow("Zoom the camera in and out.", "MOUSE WHEEL"));
        steps.Add(move);

        var fight = new HelpStep { title = "FIGHTING", highlight = skills != null ? skills[0].name : null, note = "The bar at the top of the screen is the life of the enemy under your cursor." };
        string basic = skills != null ? skills[0].name : "your basic attack";
        fight.rows.Add(new HelpRow(click ? $"Click an enemy to attack it with {basic}. Hold to keep attacking." : $"Attack toward the cursor with {basic}.", "LEFT MOUSE"));
        if (click || everything) fight.rows.Add(new HelpRow("Attack on the spot, without walking.", "SHIFT", "LEFT MOUSE"));
        fight.rows.Add(new HelpRow("Attack toward the cursor.", "SPACE"));
        fight.note = "Point at an enemy and it is marked in red: a left click attacks it and a right click sends your skill at it. Its life shows at the top of the screen.";
        steps.Add(fight);

        var skill = new HelpStep { title = "SKILLS", highlight = "Skill Bar", note = "A skill needs a moment to recharge: the number on its slot counts the seconds." };
        if (skills != null)
        {
            string[] keys = { "RIGHT MOUSE", "1", "2", "3", "4", "5" };
            for (int i = 1; i < skills.Length && i <= keys.Length; i++)
                if (!(veteran && i == 1)) skill.rows.Add(new HelpRow($"{skills[i].name}: {skills[i].description}", keys[i - 1]));
        }
        else
        {
            skill.rows.Add(new HelpRow("Your hero's skills, used at the cursor. Each hero has its own.", "RIGHT MOUSE", "1", "2"));
            skill.rows.Add(new HelpRow("Combos: a chain of blows in one press.", "3", "4", "5"));
        }
        if (veteran || everything)
        {
            skill.rows.Insert(veteran ? 0 : skill.rows.Count, new HelpRow(veteran
                ? "Grenade: hold to aim. The arc and the circle show where it lands and what it hits. Let go to throw."
                : "The Veteran's grenade: hold to aim and see where it lands, let go to throw.", "HOLD RIGHT MOUSE"));
            skill.rows.Insert(veteran ? 1 : skill.rows.Count, new HelpRow("While aiming a grenade: call the throw off.", "X"));
        }
        steps.Add(skill);

        bool guns = s && (s.hero.style == CombatStyle.Ranged || s.hero.style == CombatStyle.Manipulator);
        var kit = new HelpStep { title = "KNIFE AND AMMO", note = "Rounds, grenades and rockets drop from the possessed and lie in crates. Walk over them to pick them up." };
        kit.rows.Add(new HelpRow("Knife: slash, slash, stab. Comes out by itself when an enemy is right on top of you or the gun is empty.", "F"));
        if (guns || everything) kit.rows.Add(new HelpRow("Reload. The gun also reloads by itself when the magazine runs dry.", "R"));
        if (veteran || everything)
        {
            kit.rows.Add(new HelpRow("Veteran: pick the grenade: frag (blast), smoke (blinds), flash (stuns). Also the mouse wheel while aiming.", "C"));
            kit.rows.Add(new HelpRow("Veteran: fire the bazooka toward the cursor.", "E"));
        }
        steps.Add(kit);

        var live = new HelpStep { title = "STAYING ALIVE", highlight = "Potion", note = "Red orbs dropped by enemies heal you and refill a potion. Resting in a safe zone heals you fully." };
        live.rows.Add(new HelpRow("Drink a healing potion: 35% of your life.", "Q"));
        steps.Add(live);

        var gear = new HelpStep { title = "LOOT AND GEAR", highlight = "CHARACTER (I)", note = "Walk over loot to pick it up. In the inventory, click an item to see it beside the one you are wearing, then press EQUIP or drag it onto its slot." };
        gear.rows.Add(new HelpRow("Open or close your character and inventory.", "I", "TAB"));
        gear.rows.Add(new HelpRow("Hold to see the name of every item on the ground.", "ALT"));
        steps.Add(gear);

        var map = new HelpStep { title = "THE MAP", highlight = "Minimap", note = "The minimap in the corner fills in as you explore the stage." };
        map.rows.Add(new HelpRow("Open or close the full map. The game is paused while it is open.", "M"));
        steps.Add(map);

        var town = new HelpStep { title = "SAFE ZONES AND PEOPLE", highlight = "Rift Caller", note = "No keys needed for the rest: walk into a portal to use it, up to a stash to open it, and up to a civilian to rescue them." };
        town.rows.Add(new HelpRow("Rift Caller: open a portal to the safe zone. Heal, shop, then step back through.", "T"));
        town.rows.Add(new HelpRow("In a safe zone, click a shopkeeper to walk over and trade.", "LEFT MOUSE"));
        town.rows.Add(new HelpRow("Open or close your wallet: dollars and coins.", "B"));
        steps.Add(town);

        var menus = new HelpStep { title = "MENUS AND HELP", highlight = "CONTROLS (H)", note = "The game is paused while a menu, the inventory, the map or this help is open." };
        menus.rows.Add(new HelpRow("Close the open window. With nothing open: the menu, where you save, load and change settings.", "ESC"));
        menus.rows.Add(new HelpRow("Show every control on one screen, any time.", "H"));
        menus.rows.Add(new HelpRow("Confirm in menus: choose the hero, begin the game.", "ENTER"));
        if (everything) menus.rows.Add(new HelpRow("Skip the opening film or a story scene.", "ESC", "ANY KEY"));
        steps.Add(menus);

        if (everything && GameBootstrap.TestMode)
        {
            var test = new HelpStep { title = "TEST MODE (SETTINGS)" };
            test.rows.Add(new HelpRow("Open the stage exit  ·  next stage  ·  previous stage.", "F5 / O", "F6 / N", "P"));
            test.rows.Add(new HelpRow("Gain a level  ·  gain $1000.", "F7 / L", "F8 / G"));
            test.rows.Add(new HelpRow("Enemy pacing: time between groups  ·  most alive  ·  group size.", "[  ]", "-  =", "9  0"));
            steps.Add(test);
        }
        return steps;
    }

    // A key drawn as a key: dark cap, yellow edge and letter. Returns its width.
    static float KeyCap(Transform parent, string label, Vector2 anchor, float left, float y, float height = 46f, int fontSize = 20)
    {
        float w = Mathf.Max(height + 8f, 28f + label.Length * fontSize * 0.74f);
        RectTransform cap = UIKit.Panel(parent, "Key " + label, anchor, new Vector2(left + w * 0.5f, y), new Vector2(w, height), new Color(0.1f, 0.11f, 0.16f, 1f));
        cap.GetComponent<Image>().raycastTarget = false;
        UIKit.AddOutline(cap, UIKit.ComicYellow);
        Text t = UIKit.Label(cap, label, fontSize, TextAnchor.MiddleCenter, UIKit.ComicYellow);
        t.font = UIKit.MetaFont;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
        return w;
    }

    static void KeyRow(Transform parent, HelpRow row, Vector2 anchor, float left, float y, float textLeft, float textWidth, int fontSize, float keyHeight = 46f)
    {
        float x = left;
        foreach (string k in row.keys) x += KeyCap(parent, k, anchor, x, y, keyHeight, fontSize >= 20 ? 20 : 17) + 8f;
        UIKit.TextAt(parent, row.text, anchor, new Vector2(textLeft + textWidth * 0.5f, y), new Vector2(textWidth, keyHeight + 14f), fontSize, TextAnchor.MiddleLeft, UIKit.TextMain);
    }

    // ---------------- The tutorial ----------------

    // Called when a new game begins: the first time only. Later it is replayed from the controls sheet.
    public void TutorialOnFirstGame()
    {
        if (!TutorialSeen) StartTutorial();
    }

    public void StartTutorial()
    {
        if (!game.InGame || !hudRoot) return;
        CloseControls();
        if (menuRoot) Resume();
        CloseInventory();
        CloseWallet();
        SetMap(false);
        tutorialSteps = Steps(false);
        tutorialStep = 0;
        ShowTutorialStep();
        SetPaused(true);
    }

    void ShowTutorialStep()
    {
        if (tutorialRoot) Destroy(tutorialRoot);
        HelpStep st = tutorialSteps[tutorialStep];
        RectTransform root = UIKit.Stretch(canvas, "Tutorial", new Color(0.01f, 0.01f, 0.03f, 0.45f));
        tutorialRoot = root.gameObject;

        // A bright frame around the part of the screen this step is about.
        Transform found = st.highlight != null && hudRoot ? hudRoot.transform.Find(st.highlight) : null;
        if (found && found.gameObject.activeInHierarchy)
        {
            RectTransform target = (RectTransform)found;
            RectTransform frame = UIKit.Panel(root, "Highlight", new Vector2(0.5f, 0.5f), Vector2.zero, target.rect.size + new Vector2(26f, 26f), UIKit.ComicYellow);
            Image fi = frame.GetComponent<Image>();
            UIKit.Style(fi, UIKit.CutLine4);
            fi.raycastTarget = false;
            frame.position = target.TransformPoint(target.rect.center);
            Pulse p = frame.gameObject.AddComponent<Pulse>();
            p.period = 1.1f;
            p.min = 0.35f;
        }

        const float width = 1000f, rowStep = 68f;
        float height = 170f + st.rows.Count * rowStep + (string.IsNullOrEmpty(st.note) ? 0f : 76f) + 100f;
        RectTransform card = UIKit.Card(root, "Tutorial Card", new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(width, height),
            new Color(0.043f, 0.055f, 0.082f, 0.97f), new Color(1f, 0.86f, 0.2f, 0.75f));
        Vector2 topLeft = new Vector2(0f, 1f);
        UIKit.Chip(card, $"HOW TO PLAY  ·  {tutorialStep + 1} / {tutorialSteps.Count}", topLeft, new Vector2(170f, -40f), 260f, UIKit.EmberBright, fontSize: 14);
        UIKit.TitleAt(card, st.title, topLeft, new Vector2(width * 0.5f, -100f), new Vector2(width - 80f, 64f), 44, TextAnchor.MiddleLeft);
        // Progress: one pip per step.
        for (int i = 0; i < tutorialSteps.Count; i++)
        {
            RectTransform pip = UIKit.Panel(card, "Pip", new Vector2(1f, 1f), new Vector2(-50f - (tutorialSteps.Count - 1 - i) * 22f, -40f), new Vector2(14f, 14f),
                i == tutorialStep ? UIKit.ComicYellow : i < tutorialStep ? UIKit.EmberBright : UIKit.BorderSteel);
            pip.GetComponent<Image>().raycastTarget = false;
        }

        float y = -180f;
        foreach (HelpRow row in st.rows)
        {
            KeyRow(card, row, topLeft, 40f, y, 370f, width - 410f, 20);
            y -= rowStep;
        }
        if (!string.IsNullOrEmpty(st.note))
            UIKit.TextAt(card, st.note, topLeft, new Vector2(width * 0.5f, y - 10f), new Vector2(width - 80f, 64f), 18, TextAnchor.MiddleLeft, UIKit.TextMuted);

        bool last = tutorialStep == tutorialSteps.Count - 1;
        Vector2 bottom = new Vector2(0.5f, 0f);
        if (tutorialStep > 0)
            UIKit.PolyButton(card, "BACK", "BKSP", bottom, new Vector2(-370f, 56f), new Vector2(200f, 56f), false, true, () => TutorialGo(-1), 22);
        if (!last)
            UIKit.PolyButton(card, "SKIP TUTORIAL", "ESC", bottom, new Vector2(-95f, 56f), new Vector2(310f, 56f), false, true, EndTutorial, 22);
        UIKit.PolyButton(card, last ? "START PLAYING" : "NEXT", "ENTER", bottom, new Vector2(290f, 56f), new Vector2(360f, 64f), true, true, () => TutorialGo(1), 28);
        toastText.transform.parent.SetAsLastSibling();
    }

    void TutorialGo(int by)
    {
        int next = tutorialStep + by;
        if (next < 0) return;
        if (next >= tutorialSteps.Count) { EndTutorial(); return; }
        tutorialStep = next;
        SoundFX.Play(SoundFX.Click, Camera.main ? Camera.main.transform.position : Vector3.zero, 0.5f);
        ShowTutorialStep();
    }

    void EndTutorial()
    {
        if (tutorialRoot) Destroy(tutorialRoot);
        tutorialRoot = null;
        TutorialSeen = true;
        RefreshPause();
        Toast("Press H any time to see the controls again.", UIKit.ComicYellow);
    }

    // Keys while the tutorial or the controls sheet is open. True when one of them was open (the game's own keys then wait).
    bool TutorialKeys()
    {
        if (tutorialRoot)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) EndTutorial();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) TutorialGo(1);
            else if (Input.GetKeyDown(KeyCode.Backspace)) TutorialGo(-1);
            return true;
        }
        if (controlsRoot)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.H)) CloseControls();
            return true;
        }
        return false;
    }

    // ---------------- The controls sheet ----------------

    public void ShowControls()
    {
        if (controlsRoot) Destroy(controlsRoot);
        if (game.InGame) { CloseInventory(); CloseWallet(); SetMap(false); }
        RectTransform root = UIKit.Stretch(canvas, "Controls", new Color(0.02f, 0.02f, 0.04f, 0.95f));
        controlsRoot = root.gameObject;
        toastUntil = 0f;   // a message still fading would sit on top of the sheet
        if (game.InGame) SetPaused(true);
        Vector2 top = new Vector2(0.5f, 1f);
        UIKit.TitleAt(root, "CONTROLS", top, new Vector2(0f, -70f), new Vector2(1400f, 80f), 56, TextAnchor.MiddleCenter);

        List<HelpStep> steps = Steps(true);
        int total = 0;
        foreach (HelpStep st in steps) total += st.rows.Count + 1;
        float columnLeft = -900f, y = -140f;
        int used = 0;
        const float rowStep = 43f, headStep = 42f;
        for (int i = 0; i < steps.Count; i++)
        {
            HelpStep st = steps[i];
            // The second column starts where roughly half of the lines are behind us.
            if (columnLeft < 0f && used > 0 && used + (st.rows.Count + 1) * 0.5f > total * 0.5f) { columnLeft = 30f; y = -140f; }
            UIKit.TextAt(root, st.title, top, new Vector2(columnLeft + 435f, y), new Vector2(870f, 36f), 22, TextAnchor.MiddleLeft, UIKit.EmberBright);
            RectTransform line = UIKit.Panel(root, "Line", top, new Vector2(columnLeft + 435f, y - 20f), new Vector2(870f, 1f), new Color(1f, 1f, 1f, 0.12f));
            line.GetComponent<Image>().raycastTarget = false;
            y -= headStep;
            foreach (HelpRow row in st.rows)
            {
                KeyRow(root, row, top, columnLeft, y, columnLeft + 300f, 570f, 16, 36f);
                y -= rowStep;
            }
            y -= 8f;
            used += st.rows.Count + 1;
        }

        Vector2 bottom = new Vector2(0.5f, 0f);
        UIKit.PolyButton(root, "REPLAY THE TUTORIAL", game.InGame ? "STEP BY STEP" : "IN GAME ONLY", bottom, new Vector2(-250f, 62f), new Vector2(460f, 60f), false, game.InGame, StartTutorial, 24);
        UIKit.PolyButton(root, "CLOSE", "ESC", bottom, new Vector2(230f, 62f), new Vector2(420f, 60f), true, true, CloseControls, 26);
        toastText.transform.parent.SetAsLastSibling();
    }

    void CloseControls()
    {
        if (controlsRoot) Destroy(controlsRoot);
        controlsRoot = null;
        RefreshPause();
    }
}
