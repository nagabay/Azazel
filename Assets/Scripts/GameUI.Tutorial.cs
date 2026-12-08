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

    public bool TutorialOpen => tutorialRoot != null || controlsRoot != null || guideRoot != null;

    static bool TutorialSeen
    {
        // ("2": the tutorial was rewritten in Dec 2026, so players who saw the first one get the new one once.)
        get => PlayerPrefs.GetInt("tutorialSeen2", 0) == 1;
        set { PlayerPrefs.SetInt("tutorialSeen2", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    // Every control in the game, grouped by subject. With a hero in play the skills are named; otherwise they are described in general.
    // The tutorial (everything == false) opens with what the player is here to do and how a stage is finished, and ends with
    // how the hero grows; the controls sheet (everything == true) lists the same rows for both ways of moving.
    List<HelpStep> Steps(bool everything)
    {
        PlayerStats s = game.InGame ? game.Stats : null;
        SkillDef[] skills = s ? SkillBook.For(s.hero.style) : null;
        bool click = PlayerController.Mode == MoveMode.ClickToMove;
        bool veteran = s && s.hero.style == CombatStyle.Ranged;
        var steps = new List<HelpStep>();

        if (!everything)
        {
            var goal = new HelpStep { title = "YOUR MISSION: HOW TO GET ON", highlight = "Minimap",
                note = "Every stage goes the same way: do its mission, beat the boss that comes, take the portal on. The line at the top right of the screen always says what to do next." };
            goal.rows.Add(new HelpRow("The numbers on the minimap and the map are the places your mission sends you, in order.", "1", "2", "3"));
            goal.rows.Add(new HelpRow("The gold arrow on the edge of the minimap points toward the next one: follow it and you never need to open the map just to find your way.", "ARROW"));
            goal.rows.Add(new HelpRow("When the last one is done the stage's boss comes (BOSS). Beat it and the way out opens (EXIT).", "BOSS", "EXIT"));
            goal.rows.Add(new HelpRow("Any time: a portal to the safe zone. Heal for free, buy potions, trade, pick up side jobs, then step back through.", "T"));
            steps.Add(goal);
        }

        var move = new HelpStep { title = "MOVING", note = "Settings > Movement switches between click to move and WASD with mouse aim." };
        move.rows.Add(new HelpRow("Move. Hold two keys to move diagonally. The arrow keys work as well.", "W", "A", "S", "D"));
        if (click || everything) move.rows.Add(new HelpRow(everything ? "Click to move: click or hold on the ground to walk there." : "Click or hold on the ground to walk there.", "LEFT MOUSE"));
        move.rows.Add(new HelpRow("Jump.", "SPACE"));
        move.rows.Add(new HelpRow("Zoom the camera in and out.", "MOUSE WHEEL"));
        steps.Add(move);

        var fight = new HelpStep { title = "FIGHTING", highlight = skills != null ? skills[0].name : null };
        string basic = skills != null ? skills[0].name : "your basic attack";
        fight.rows.Add(new HelpRow(click ? $"Click an enemy to attack it with {basic}. Hold to keep attacking." : $"Attack toward the cursor with {basic}.", "LEFT MOUSE"));
        if (click || everything) fight.rows.Add(new HelpRow("Stand and fight: attack toward the cursor from where you stand, without taking a step. Hold both to keep shooting or swinging on the spot.", "SHIFT", "LEFT MOUSE"));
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

        var sneak = new HelpStep { title = "SNEAKING AND SURPRISE",
            note = "The possessed do not know where you are. Each pack is busy with its own thing until one of them sees you: \"?\" over a head means it thinks it saw something, \"!\" means it has, and it calls the others near it." };
        sneak.rows.Add(new HelpRow("Sneak: hold to move quietly at half speed. They see you much later, and hardly hear you at all.", "CTRL"));
        sneak.rows.Add(new HelpRow("Switch sneaking on and off, so you need not hold the key.", "V"));
        sneak.rows.Add(new HelpRow("Sneak attack: hit one that has not seen you and the blow does three times the damage. Come at them from behind.", "LEFT MOUSE"));
        sneak.rows.Add(new HelpRow("Guns are heard a block away and bring them over to look. Get out of sight and stay there, and they lose you again.", "?", "!"));
        steps.Add(sneak);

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

        var live = new HelpStep { title = "STAYING ALIVE", highlight = "Potion", note = "Red orbs dropped by enemies heal you and refill a potion. The healer in every safe zone heals you for free and sells potions." };
        live.rows.Add(new HelpRow("Drink a healing potion: 35% of your life.", "Q"));
        steps.Add(live);

        var gear = new HelpStep { title = "LOOT AND GEAR", highlight = "CHARACTER (I)",
            note = "Any hero can use any weapon, but one made for another hero is clumsy in your hands: less damage, slower attacks. The item's details say who it was made for." };
        gear.rows.Add(new HelpRow("Click an item on the ground to pick it up: the hero walks over and takes it. Nothing is taken just by walking past, so you choose what goes in your bag.", "LEFT MOUSE"));
        gear.rows.Add(new HelpRow("Hold to see the name of every item on the ground.", "ALT"));
        gear.rows.Add(new HelpRow("Open or close your character and inventory.", "I", "TAB"));
        gear.rows.Add(new HelpRow("In the inventory: put an item on, or take it off. One click shows it beside what you are wearing.", "DOUBLE CLICK"));
        steps.Add(gear);

        var map = new HelpStep { title = "THE MAP", highlight = "Minimap", note = "The minimap in the corner fills in as you explore. Its gold arrow points toward the next place your mission sends you; the line over it says how far." };
        map.rows.Add(new HelpRow("Open or close the full map, with every place to go listed beside it. The game is paused while it is open.", "M"));
        map.rows.Add(new HelpRow("On both maps: 1, 2, 3 your mission, in order. BOSS and EXIT when they come. S: Ada's side jobs. J: a shopkeeper's job.", "1", "S1", "J1"));
        steps.Add(map);

        var town = new HelpStep { title = "SAFE ZONES AND PEOPLE", highlight = "Rift Caller", note = "On the streets no keys are needed for the rest: walk into a portal to use it, up to a stash to open it, and up to a civilian to rescue them." };
        town.rows.Add(new HelpRow("Rift Caller: open a portal to the safe zone. Heal, shop, then step back through.", "T"));
        town.rows.Add(new HelpRow("In a safe zone, point at someone and they light up. Click anywhere on them to walk over and talk.", "LEFT MOUSE"));
        town.rows.Add(new HelpRow("Over a head: \"!\" they have a side job for you, \"?\" a job is done and they owe you your pay.", "!", "?"));
        town.rows.Add(new HelpRow("Open or close your wallet: dollars and coins.", "B"));
        steps.Add(town);

        var grow = new HelpStep { title = "LEVELING UP", highlight = "XP",
            note = "Every level also raises your life and your damage. The possessed grow with you, so better gear and well-spent skill points are what keep you ahead." };
        grow.rows.Add(new HelpRow("Kills, rescues and finished jobs give experience. The bar along the bottom of the screen fills toward the next level.", "XP"));
        grow.rows.Add(new HelpRow("Every level gives one skill point. Open the skill tree and spend it: point at a skill to read what it does.", "K"));
        steps.Add(grow);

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

    // How tall a row of help has to be for its text: the lettering is big, so a long line takes two or three.
    static float RowHeight(string text, float textWidth, int fontSize, float least)
    {
        float size = Mathf.Max(UIKit.MinFont, fontSize * 0.88f);
        int lines = Mathf.Max(1, Mathf.CeilToInt(text.Length * size * 0.6f / textWidth));
        return Mathf.Max(least, lines * size * 1.28f + 18f);
    }

    // A key drawn as a key: dark cap, yellow edge and letter. Returns its width.
    static float KeyCap(Transform parent, string label, Vector2 anchor, float left, float y, float height = 46f, int fontSize = 20)
    {
        fontSize = Mathf.Max(fontSize, UIKit.MinFont);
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

    // One row: its keys on the left, what they do on the right. y is the middle of the row, rowHeight its full height.
    static void KeyRow(Transform parent, HelpRow row, Vector2 anchor, float left, float y, float textLeft, float textWidth, int fontSize, float keyHeight = 46f, float rowHeight = 0f)
    {
        float x = left;
        foreach (string k in row.keys) x += KeyCap(parent, k, anchor, x, y, keyHeight, fontSize) + 8f;
        UIKit.TextAt(parent, row.text, anchor, new Vector2(textLeft + textWidth * 0.5f, y), new Vector2(textWidth, Mathf.Max(rowHeight, keyHeight + 14f)), fontSize, TextAnchor.MiddleLeft, UIKit.TextMain);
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
        if (TutorialSeen) ResetGuides();     // a replay: the short guides come up again too, each when its moment comes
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

        const float width = 1240f, keysWidth = 400f;
        float textWidth = width - keysWidth - 60f;
        var rowHeights = new List<float>();
        float rowsHeight = 0f;
        foreach (HelpRow row in st.rows) { float h = RowHeight(row.text, textWidth, 22, 64f); rowHeights.Add(h); rowsHeight += h; }
        float noteHeight = string.IsNullOrEmpty(st.note) ? 0f : RowHeight(st.note, width - 90f, 20, 56f) + 14f;
        float height = 160f + rowsHeight + noteHeight + 110f;
        RectTransform card = UIKit.Card(root, "Tutorial Card", new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(width, height),
            new Color(0.043f, 0.055f, 0.082f, 0.97f), new Color(1f, 0.86f, 0.2f, 0.75f));
        Vector2 topLeft = new Vector2(0f, 1f);
        UIKit.Chip(card, $"HOW TO PLAY  ·  {tutorialStep + 1} / {tutorialSteps.Count}", topLeft, new Vector2(190f, -40f), 300f, UIKit.EmberBright, fontSize: 14);
        UIKit.TitleAt(card, st.title, topLeft, new Vector2(width * 0.5f, -100f), new Vector2(width - 80f, 64f), 44, TextAnchor.MiddleLeft);
        // Progress: one pip per step.
        for (int i = 0; i < tutorialSteps.Count; i++)
        {
            RectTransform pip = UIKit.Panel(card, "Pip", new Vector2(1f, 1f), new Vector2(-50f - (tutorialSteps.Count - 1 - i) * 22f, -40f), new Vector2(14f, 14f),
                i == tutorialStep ? UIKit.ComicYellow : i < tutorialStep ? UIKit.EmberBright : UIKit.BorderSteel);
            pip.GetComponent<Image>().raycastTarget = false;
        }

        float y = -150f;
        for (int i = 0; i < st.rows.Count; i++)
        {
            KeyRow(card, st.rows[i], topLeft, 40f, y - rowHeights[i] * 0.5f, keysWidth + 10f, textWidth, 22, 46f, rowHeights[i]);
            y -= rowHeights[i];
        }
        if (!string.IsNullOrEmpty(st.note))
            UIKit.TextAt(card, st.note, topLeft, new Vector2(width * 0.5f, y - noteHeight * 0.5f - 4f), new Vector2(width - 90f, noteHeight), 20, TextAnchor.MiddleLeft, UIKit.TextMuted);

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
        if (guideRoot)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) CloseGuide();
            return true;
        }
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
        RectTransform root = UIKit.Stretch(canvas, "Controls", new Color(0.02f, 0.02f, 0.04f, 0.96f));
        controlsRoot = root.gameObject;
        toastUntil = 0f;   // a message still fading would sit on top of the sheet
        if (game.InGame) SetPaused(true);
        Vector2 top = new Vector2(0.5f, 1f);
        UIKit.TitleAt(root, "CONTROLS", top, new Vector2(0f, -62f), new Vector2(1400f, 80f), 56, TextAnchor.MiddleCenter);
        UIKit.MetaAt(root, "SCROLL WITH THE MOUSE WHEEL TO SEE THEM ALL", top, new Vector2(0f, -112f), new Vector2(1400f, 26f), 20, TextAnchor.MiddleCenter, UIKit.TextMuted);

        // The lettering is large, so the whole list does not fit on one screen: it scrolls.
        const float viewWidth = 1840f, viewHeight = 780f, colWidth = 900f, keysWidth = 330f, textWidth = colWidth - keysWidth - 20f;
        RectTransform view = UIKit.Panel(root, "View", new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(viewWidth, viewHeight), new Color(0f, 0f, 0f, 0.01f));
        view.GetComponent<Image>().sprite = null;
        view.gameObject.AddComponent<RectMask2D>();
        RectTransform content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(view, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;

        List<HelpStep> steps = Steps(true);
        // Two columns of about the same height.
        var stepHeights = new List<float>();
        float total = 0f;
        foreach (HelpStep st in steps)
        {
            float h = 52f;
            foreach (HelpRow row in st.rows) h += RowHeight(row.text, textWidth, 20, 50f);
            h += 18f;
            stepHeights.Add(h);
            total += h;
        }
        Vector2 topLeft = new Vector2(0f, 1f);
        float columnLeft = 10f, y = -10f, used = 0f, tallest = 0f;
        bool second = false;
        for (int i = 0; i < steps.Count; i++)
        {
            HelpStep st = steps[i];
            if (!second && used > 0f && used + stepHeights[i] * 0.5f > total * 0.5f) { second = true; columnLeft = viewWidth * 0.5f + 10f; y = -10f; }
            UIKit.TextAt(content, st.title, topLeft, new Vector2(columnLeft + colWidth * 0.5f, y - 20f), new Vector2(colWidth, 36f), 26, TextAnchor.MiddleLeft, UIKit.EmberBright);
            RectTransform line = UIKit.Panel(content, "Line", topLeft, new Vector2(columnLeft + colWidth * 0.5f, y - 44f), new Vector2(colWidth, 2f), new Color(1f, 1f, 1f, 0.14f));
            line.GetComponent<Image>().raycastTarget = false;
            y -= 52f;
            foreach (HelpRow row in st.rows)
            {
                float h = RowHeight(row.text, textWidth, 20, 50f);
                KeyRow(content, row, topLeft, columnLeft, y - h * 0.5f, columnLeft + keysWidth, textWidth, 20, 38f, h);
                y -= h;
            }
            y -= 18f;
            used += stepHeights[i];
            tallest = Mathf.Max(tallest, -y);
        }
        content.sizeDelta = new Vector2(0f, tallest + 20f);
        ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = view;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 60f;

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
