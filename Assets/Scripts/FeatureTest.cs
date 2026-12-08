#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

// Development check for the controls and comfort features: music volume, WASD, the map pause, the grenade preview,
// the gear comparison, subtitles, the tutorial. It only runs when a file StageTest/feature_request.txt sits next to the
// Assets folder (and StageTest/feature_done.txt does not). It plays the game through each feature, writes what it measured
// to feature_done.txt and pictures to StageTest/feature_out. Never part of a build.
public class FeatureTest : MonoBehaviour
{
    static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../StageTest"));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!File.Exists(Path.Combine(Dir, "feature_request.txt")) || File.Exists(Path.Combine(Dir, "feature_done.txt"))) return;
        Application.runInBackground = true;
        new GameObject("FeatureTest").AddComponent<FeatureTest>();
        GameUI.NoGuides = true;     // the first-time guide cards would hold the game still in the middle of a check
    }

    readonly List<string> log = new List<string>();
    int errors, failed;
    string firstError = "";
    string outDir;
    GameBootstrap boot;
    GameUI ui;

    void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        errors++;
        if (firstError.Length == 0) firstError = message + " @ " + stack.Split('\n')[0];
    }

    void Check(string what, bool ok, string detail = "")
    {
        if (!ok) failed++;
        log.Add((ok ? "PASS  " : "FAIL  ") + what + (detail.Length > 0 ? "   [" + detail + "]" : ""));
        File.WriteAllLines(Path.Combine(Dir, "feature_progress.txt"), log);
    }

    static object Call(object target, string method, params object[] args)
    {
        MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (m == null) throw new System.Exception("no method " + method);
        return m.Invoke(target, args);
    }

    static void SetField(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(target, value);

    IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

    IEnumerator Shot(string name)
    {
        yield return null;
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name + ".png"));
        yield return null;
        yield return null;
    }

    IEnumerator Start()
    {
        Application.logMessageReceived += OnLog;
        outDir = Path.Combine(Dir, "feature_out");
        Directory.CreateDirectory(outDir);
        float wait = 0f;
        while ((!(boot = FindFirstObjectByType<GameBootstrap>()) || !boot.Map || !boot.Map.MapTexture) && wait < 40f) { wait += Time.unscaledDeltaTime; yield return null; }
        ui = FindFirstObjectByType<GameUI>();
        if (!boot || !ui) { log.Add("NO GAME"); Finish(); yield break; }
        // Let the opening film hand over to the main menu.
        wait = 0f;
        while (!ui.MenuOpen && wait < 25f) { wait += Time.unscaledDeltaTime; yield return null; }
        yield return new WaitForSecondsRealtime(2.5f);
        log.Add($"boot errors {errors} {firstError}");

        float keepMaster = GameAudio.Master, keepMusic = GameAudio.Music, keepSfx = GameAudio.Sfx, keepVoice = GameAudio.Voice;
        bool keepSubs = GameAudio.Subtitles;
        MoveMode keepMode = PlayerController.Mode;
        int keepSeen = PlayerPrefs.GetInt("tutorialSeen", 0);
        GameAudio.Subtitles = true;

        // ---------------- 7. Music volume on its own ----------------
        GameAudio.Master = 0.8f; GameAudio.Music = 1f; GameAudio.Sfx = 1f; GameAudio.Voice = 1f; GameAudio.Save();
        yield return new WaitForSecondsRealtime(1.5f);
        AudioSource[] music = GameObject.Find("Music") ? GameObject.Find("Music").GetComponents<AudioSource>() : new AudioSource[0];
        float Loudest() { float v = 0f; foreach (AudioSource a in music) if (a.isPlaying) v = Mathf.Max(v, a.volume); return v; }
        float full = Loudest();
        Check("music is playing on the menu at full setting", full > 0.5f, $"source volume {full:0.00}");
        GameAudio.Music = 0.5f; GameAudio.Save();
        yield return Frames(3);
        Check("music slider at 50% halves the music at once", Mathf.Abs(Loudest() - full * 0.5f) < 0.02f, $"{Loudest():0.000} vs {full * 0.5f:0.000}");
        GameAudio.Music = 0f; GameAudio.Save();
        yield return Frames(3);
        Check("music slider at 0 mutes the music", Loudest() <= 0.0001f, $"{Loudest():0.000}");
        Check("muting music leaves master, effects and voice alone",
            Mathf.Approximately(AudioListener.volume, 0.8f) && Mathf.Approximately(GameAudio.Sfx, 1f) && Mathf.Approximately(GameAudio.Voice, 1f),
            $"listener {AudioListener.volume:0.00} sfx {GameAudio.Sfx:0.00} voice {GameAudio.Voice:0.00}");
        GameAudio.Music = 0.35f; GameAudio.Sfx = 0.6f; GameAudio.Voice = 0.7f; GameAudio.Save();
        GameAudio.Music = GameAudio.Sfx = GameAudio.Voice = -1f;
        GameAudio.Load();   // what a new session reads back
        Check("volumes are saved and read back", Mathf.Approximately(GameAudio.Music, 0.35f) && Mathf.Approximately(GameAudio.Sfx, 0.6f) && Mathf.Approximately(GameAudio.Voice, 0.7f),
            $"music {GameAudio.Music} sfx {GameAudio.Sfx} voice {GameAudio.Voice}");
        Call(ui, "ShowAudio");
        yield return Shot("7_audio_settings");
        Call(ui, "ShowSettings");
        yield return Shot("7_settings");
        GameAudio.Master = keepMaster; GameAudio.Music = keepMusic; GameAudio.Sfx = keepSfx; GameAudio.Voice = keepVoice; GameAudio.Save();

        // ---------------- Into the game: the Veteran, stage 1 ----------------
        PlayerController.Mode = MoveMode.ClickToMove;
        string startFail = null;
        try { boot.TestStart(1, 0); } catch (System.Exception e) { startFail = e.ToString(); }
        if (startFail != null) { log.Add("GAME DID NOT START: " + startFail); Finish(); yield break; }
        yield return Frames(5);
        boot.TestQuiet();
        yield return new WaitForSecondsRealtime(1f);
        PlayerController pc = boot.Controller;
        PlayerCombat combat = boot.Combat;
        Transform hero = boot.PlayerTransform;
        Check("game started with the Veteran", pc && combat && hero && Time.timeScale == 1f, $"timeScale {Time.timeScale}");

        // ---------------- 4. WASD ----------------
        Vector3 f = Vector3.ProjectOnPlane(pc.cam.forward, Vector3.up).normalized, r = Vector3.ProjectOnPlane(pc.cam.right, Vector3.up).normalized;
        var dirs = new (string name, Vector2 keys)[] { ("W", new Vector2(0, 1)), ("S", new Vector2(0, -1)), ("D", new Vector2(1, 0)), ("A", new Vector2(-1, 0)), ("W+D", new Vector2(1, 1)), ("S+A", new Vector2(-1, -1)) };
        float straight = 0f;
        foreach (var d in dirs)
        {
            boot.TestGoto(boot.TestStartPoint);
            yield return Frames(3);
            Vector3 from = hero.position;
            PlayerController.TestKeys = d.keys;
            yield return new WaitForSeconds(0.8f);
            PlayerController.TestKeys = Vector2.zero;
            Vector3 moved = hero.position - from; moved.y = 0f;
            Vector3 want = (f * d.keys.y + r * d.keys.x).normalized;
            float along = Vector3.Dot(moved.normalized, want);
            if (d.name == "W") straight = moved.magnitude;
            Check($"{d.name} moves the hero the right way (click-to-move scheme)", moved.magnitude > 1.5f && along > 0.95f, $"moved {moved.magnitude:0.0} m, direction match {along:0.00}");
            if (d.name == "W+D") Check("diagonal is no faster than straight", moved.magnitude < straight * 1.1f + 0.3f, $"{moved.magnitude:0.0} m vs {straight:0.0} m");
            yield return new WaitForSeconds(0.4f);
        }
        Vector3 rest = hero.position;
        yield return new WaitForSeconds(0.5f);
        Check("hero stops when the keys are let go", (hero.position - rest).magnitude < 0.3f, $"drift {(hero.position - rest).magnitude:0.00} m");
        PlayerController.TestKeys = null;

        // ---------------- 3. The map pauses the game ----------------
        yield return Shot("0_hud");
        float tBefore = Time.time;
        Call(ui, "SetMap", true);
        yield return Frames(2);
        Check("opening the map pauses the game", ui.MapOpen && Time.timeScale == 0f, $"timeScale {Time.timeScale}");
        Vector3 at = hero.position;
        PlayerController.TestKeys = new Vector2(0, 1);
        PlayerController.TestRightMouse = true;
        int blastsBefore = PlayerCombat.GrenadeBlasts;
        float clock = Time.time;
        yield return new WaitForSecondsRealtime(1f);
        Check("with the map open: game time stands still", Mathf.Approximately(Time.time, clock), $"advanced {Time.time - clock:0.000} s in 1 s");
        Check("with the map open: held keys do not move the hero", (hero.position - at).magnitude < 0.01f, $"moved {(hero.position - at).magnitude:0.000} m");
        Check("with the map open: right mouse does not aim or throw", !PlayerController.Aiming && !GrenadePreview.Visible && !combat.UseSkill(1), "");
        yield return Shot("3_map_open_paused");
        PlayerController.TestKeys = null;
        PlayerController.TestRightMouse = false;
        ui.OpenInventory();
        yield return Frames(2);
        Check("opening the inventory over the map closes the map and stays paused", !ui.MapOpen && ui.InventoryOpen && Time.timeScale == 0f, "");
        ui.CloseInventory();
        yield return Frames(2);
        Check("closing the inventory resumes", Time.timeScale == 1f, "");
        Call(ui, "SetMap", true);
        yield return Frames(2);
        Call(ui, "SetMap", false);
        yield return Frames(2);
        Check("closing the map resumes the game", !ui.MapOpen && Time.timeScale == 1f, $"timeScale {Time.timeScale}");
        yield return new WaitForSeconds(0.3f);
        Check("no grenade was thrown by the keys held under the map", PlayerCombat.GrenadeBlasts == blastsBefore && !PlayerController.Aiming, "");

        // ---------------- 5. Grenade preview ----------------
        PlayerController.TestRightMouse = null;
        for (int n = 0; n < 3; n++)
        {
            combat.readyAt[1] = 0f;
            boot.TestGoto(boot.TestStartPoint);
            yield return Frames(3);
            PlayerController.TestRightMouse = true;
            yield return new WaitForSeconds(0.4f);
            bool aiming = PlayerController.Aiming, visible = GrenadePreview.Visible;
            if (n == 0)
            {
                Check("holding right mouse shows the preview and throws nothing", aiming && visible && PlayerCombat.GrenadeBlasts == blastsBefore, $"aiming {aiming} visible {visible}");
                // The arc that is drawn against the curve the grenade flies.
                LineRenderer arc = GameObject.Find("Grenade Preview").transform.Find("Arc").GetComponent<LineRenderer>();
                float worst = 0f;
                Vector3 from = combat.GrenadeFrom, to = GrenadePreview.Landing;
                for (int i = 0; i < arc.positionCount; i++)
                    worst = Mathf.Max(worst, (arc.GetPosition(i) - Effects.GrenadePoint(from, to, i / (arc.positionCount - 1f))).magnitude);
                Check("the drawn arc is the grenade's flight curve", worst < 0.2f, $"largest gap {worst:0.000} m");
                yield return Shot("5_grenade_preview");
            }
            Vector3 predicted = GrenadePreview.Landing;
            int before = PlayerCombat.GrenadeBlasts;
            PlayerController.TestRightMouse = false;
            yield return Frames(2);
            Check($"throw {n + 1}: letting go hides the preview", !GrenadePreview.Visible && !PlayerController.Aiming, "");
            float waited = 0f;
            while (PlayerCombat.GrenadeBlasts == before && waited < 3f) { waited += Time.deltaTime; yield return null; }
            float miss = (PlayerCombat.LastGrenadeBlast - predicted).magnitude;
            Check($"throw {n + 1}: the grenade goes off where the preview showed", PlayerCombat.GrenadeBlasts == before + 1 && miss < 0.25f,
                $"miss {miss:0.000} m, flight {waited:0.00} s, range {(predicted - hero.position).magnitude:0.0} m");
            yield return new WaitForSeconds(0.5f);
        }
        // Called off by a pause: no throw.
        combat.readyAt[1] = 0f;
        PlayerController.TestRightMouse = true;
        yield return new WaitForSeconds(0.3f);
        int blasts = PlayerCombat.GrenadeBlasts;
        Call(ui, "SetMap", true);
        yield return Frames(3);
        Check("pausing while aiming calls the throw off and hides the preview", !PlayerController.Aiming && !GrenadePreview.Visible, "");
        PlayerController.TestRightMouse = false;
        Call(ui, "SetMap", false);
        yield return new WaitForSeconds(1.2f);
        Check("the called-off throw never happens", PlayerCombat.GrenadeBlasts == blasts, "");
        PlayerController.TestRightMouse = null;

        // ---------------- 6. Gear comparison ----------------
        PlayerStats stats = boot.Stats;
        foreach (ItemSlot slot in new[] { ItemSlot.Weapon, ItemSlot.Chest, ItemSlot.Helm, ItemSlot.Ring })
        {
            Item it = ItemGenerator.Generate((int)stats.hero.style, Mathf.Max(1, stats.level), 0.2f, slot, Rarity.Rare);
            if (!stats.AddToInventory(it)) { Check("room in the bag for a test item", false); continue; }
            ui.OpenInventory();
            SetField(ui, "selected", it);
            Call(ui, "BuildInventory");
            yield return Frames(2);
            GameObject strip = GameObject.Find("Compare");
            Item worn = stats.equipped[(int)slot];
            int pictures = strip ? strip.GetComponentsInChildren<UnityEngine.UI.RawImage>().Length : 0;
            int wanted = (ItemIcons.For(it) ? 1 : 0) + (worn != null && ItemIcons.For(worn) ? 1 : 0);
            Check($"comparison for {slot}: worn item and new item shown side by side", strip && pictures == wanted && wanted >= 1,
                $"worn {(worn != null ? worn.name : "nothing")}, new {it.name}, pictures {pictures}");
            if (slot == ItemSlot.Weapon || slot == ItemSlot.Helm) yield return Shot("6_compare_" + slot);
            ui.CloseInventory();
            stats.inventory.Remove(it);
            yield return Frames(2);
        }

        // The same comparison in a shop.
        Vendor seller = null;
        foreach (Vendor v in Vendor.All) if (v && v.kind != VendorKind.Healer && v.stock.Count > 0) seller = v;
        if (seller)
        {
            ui.OpenShop(seller);
            SetField(ui, "shopSelected", seller.stock[0]);
            SetField(ui, "shopSelectedFromBag", false);
            Call(ui, "BuildShop");
            yield return Frames(2);
            Check("comparison in the shop: worn item and item for sale side by side", GameObject.Find("Compare"), seller.stock[0].name);
            yield return Shot("6_compare_shop");
            ui.CloseShop();
            yield return Frames(2);
        }
        else log.Add("NOTE  no shopkeeper with stock in this stage: shop comparison not pictured");

        // ---------------- 1. Subtitles follow the voice ----------------
        const int rate = 22050;
        AudioClip clip = AudioClip.Create("Test Voice", rate * 3, 1, rate, false);
        var data = new float[rate * 3];
        for (int i = 0; i < data.Length; i++) data[i] = Mathf.Sin(i * 0.05f) * 0.02f;
        clip.SetData(data, 0);
        string sheet = "0.50 1.30 The gate is open.\n1.60 2.60 Nobody is coming for us.";
        List<Voice.Cue> cues = Voice.ParseCues(sheet, 3f);
        Voice.Say(clip, "Tester", null, sheet);
        float started = -1f, worstDrift = 0f, firstShown = -1f, lastShown = -1f;
        bool early = false, wrongPhrase = false, wrongWords = false;
        float guard = 0f;
        yield return null;
        while (guard < 6f)
        {
            guard += Time.unscaledDeltaTime;
            if (!Voice.Speaking) break;
            float pos = Voice.Position;
            if (started < 0f && pos > 0f) started = Time.realtimeSinceStartup - pos;
            if (started >= 0f) worstDrift = Mathf.Max(worstDrift, Mathf.Abs((Time.realtimeSinceStartup - started) - pos));
            if (Voice.Active)
            {
                if (firstShown < 0f) firstShown = pos;
                lastShown = pos;
                if (pos < 0.5f) early = true;
                Voice.Cue cue = pos >= 1.6f ? cues[1] : cues[0];
                string all = (Voice.Spoken + Voice.Upcoming).Trim();
                if (all != string.Join(" ", cue.words)) wrongPhrase = true;
                int said = 0;
                foreach (float w in cue.wordAt) if (w <= pos) said++;
                int shownWords = Voice.Spoken.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Length;
                if (shownWords != said) wrongWords = true;
            }
            yield return null;
        }
        yield return Frames(2);
        GameObject subs = GameObject.Find("Subtitles");
        Check("subtitle clock is the voice's own playback position", started >= 0f && worstDrift < 0.12f, $"largest gap to real time {worstDrift * 1000f:0} ms");
        Check("subtitle does not appear before the first word", !early && firstShown >= 0.5f && firstShown < 0.62f, $"first shown at {firstShown:0.00} s, phrase starts 0.50 s");
        Check("each phrase is shown only while it is spoken, words lighting up in step", !wrongPhrase && !wrongWords, $"phrase ok {!wrongPhrase}, words ok {!wrongWords}");
        Check("subtitle is gone when the voice ends", !Voice.Active && !Voice.Speaking && (!subs || !subs.activeSelf) && lastShown <= 2.8f, $"last shown at {lastShown:0.00} s of a 3.00 s clip, phrase ends 2.60 s");
        // The same line again, only for a picture (taking a picture stalls the game, so it is kept out of the timing run).
        Voice.Say(clip, "Tester", null, sheet);
        guard = 0f;
        while (Voice.Speaking && Voice.Position < 2.1f && guard < 4f) { guard += Time.unscaledDeltaTime; yield return null; }
        yield return Shot("1_subtitle");
        Voice.Stop();
        yield return Frames(2);
        // A line with no recording: shown at reading speed, then gone.
        float length = Voice.Say("no_such_recording", "Doc", "There. Good as new. Potions refilled.");
        float seen = 0f; guard = 0f;
        yield return null;
        while (Voice.Speaking && guard < 8f) { guard += Time.unscaledDeltaTime; if (Voice.Active) seen += Time.unscaledDeltaTime; yield return null; }
        Check("a line without a recording is still subtitled, then cleared", seen > length * 0.7f && guard < length + 0.5f && !Voice.Active, $"line {length:0.0} s, shown {seen:0.0} s");

        // ---------------- 2. Tutorial and controls sheet ----------------
        ui.StartTutorial();
        yield return Frames(2);
        Check("the tutorial opens and holds the game", ui.TutorialOpen && Time.timeScale == 0f, "");
        int steps = 0;
        while (ui.TutorialOpen && steps < 20)
        {
            steps++;
            yield return Shot("2_tutorial_" + steps);
            Call(ui, "TutorialGo", 1);
            yield return Frames(2);
        }
        Check("the tutorial is walked through step by step and then hands the game back", steps >= 6 && steps <= 10 && !ui.TutorialOpen && Time.timeScale == 1f, $"{steps} steps");
        ui.ShowControls();
        yield return Frames(2);
        Check("the controls sheet opens (H) and holds the game", ui.TutorialOpen && Time.timeScale == 0f, "");
        yield return Shot("2_controls_sheet");
        Call(ui, "CloseControls");
        yield return Frames(2);
        Check("closing the controls sheet resumes", !ui.TutorialOpen && Time.timeScale == 1f, "");

        // ---------------- A real new game: first-time tutorial, another hero, the WASD scheme ----------------
        PlayerPrefs.SetInt("tutorialSeen", 0);
        boot.NewGame(0, "Rookie");
        yield return Frames(3);
        Check("a player's first new game opens the tutorial by itself", ui.TutorialOpen && Time.timeScale == 0f, "");
        steps = 0;
        while (ui.TutorialOpen && steps < 20) { steps++; Call(ui, "TutorialGo", 1); yield return Frames(2); }
        Check("after it, the game runs", !ui.TutorialOpen && Time.timeScale == 1f && PlayerPrefs.GetInt("tutorialSeen", 0) == 1, $"{steps} steps");
        boot.NewGame(0, "Rookie");
        yield return Frames(3);
        Check("the next new game does not show the tutorial again", !ui.TutorialOpen && Time.timeScale == 1f, "");
        boot.TestJump(0);   // a new game begins in the safe zone, where nobody fights: out to the street
        yield return Frames(3);
        boot.TestQuiet();
        yield return new WaitForSecondsRealtime(0.5f);
        pc = boot.Controller; combat = boot.Combat; hero = boot.PlayerTransform;
        PlayerController.TestRightMouse = true;
        yield return new WaitForSeconds(0.3f);
        Check("a hero without a grenade: right mouse uses the skill at once, as before, with no aiming", !PlayerController.Aiming && !GrenadePreview.Visible && combat.CooldownRemaining(1) > 0f,
            $"cooldown left {combat.CooldownRemaining(1):0.0} s, safe zone {combat.peaceful}, in town {boot.InTown}");
        PlayerController.TestRightMouse = null;
        PlayerController.Mode = MoveMode.WASD;
        yield return new WaitForSeconds(1f);
        Vector3 start = hero.position;
        f = Vector3.ProjectOnPlane(pc.cam.forward, Vector3.up).normalized;
        PlayerController.TestKeys = new Vector2(0, 1);
        yield return new WaitForSeconds(0.8f);
        PlayerController.TestKeys = null;
        Vector3 went = hero.position - start; went.y = 0f;
        Check("W moves the hero in the WASD scheme too", went.magnitude > 1.5f && Vector3.Dot(went.normalized, f) > 0.95f, $"moved {went.magnitude:0.0} m");

        GameAudio.Subtitles = keepSubs; GameAudio.Save();
        PlayerController.Mode = keepMode;
        PlayerPrefs.SetInt("tutorialSeen", keepSeen);
        PlayerPrefs.Save();
        log.Add($"errors during the run {errors} {firstError}");
        Finish();
    }

    void Finish()
    {
        PlayerController.TestKeys = null;
        PlayerController.TestRightMouse = null;
        log.Insert(0, failed == 0 && errors == 0 ? "ALL PASSED" : $"FAILED {failed}, errors {errors}");
        File.WriteAllLines(Path.Combine(Dir, "feature_done.txt"), log);
        UnityEditor.EditorApplication.isPlaying = false;
    }
}
#endif
