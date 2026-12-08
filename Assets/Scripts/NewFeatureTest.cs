using System.Linq;
#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

// Development check for the November 26 features: the hero line-up, combos, skill trees, smarter enemies, ground height,
// buildings you can walk into. Runs only when StageTest/nf_request.txt is there (and nf_done.txt is not).
// Each line of the request names a part to run. Pictures go to StageTest/nf_out, results to nf_done.txt. Never part of a build.
public partial class NewFeatureTest : MonoBehaviour
{
    static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../StageTest"));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!File.Exists(Path.Combine(Dir, "nf_request.txt")) || File.Exists(Path.Combine(Dir, "nf_done.txt"))) return;
        Application.runInBackground = true;
        new GameObject("NewFeatureTest").AddComponent<NewFeatureTest>();
        GameUI.NoGuides = true;     // the first-time guide cards would hold the game still in the middle of a check
    }

    readonly List<string> log = new List<string>();
    int errors;
    string firstError = "";
    string outDir;
    GameBootstrap boot;
    GameUI ui;
    readonly HashSet<string> parts = new HashSet<string>();
    readonly Dictionary<string, string> args = new Dictionary<string, string>();

    void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        errors++;
        if (firstError.Length == 0) firstError = message + " @ " + stack.Split('\n')[0];
        if (errors < 6) Note("ERROR " + message + " @ " + string.Join(" | ", System.Array.FindAll(stack.Split('\n'), x => x.Length > 0 && !x.StartsWith("UnityEngine.")).Take(5)));
    }

    void Note(string s)
    {
        log.Add(s);
        File.WriteAllLines(Path.Combine(Dir, "nf_progress.txt"), log);
    }

    void Check(string what, bool ok, string detail = "") => Note((ok ? "PASS  " : "FAIL  ") + what + (detail.Length > 0 ? "   [" + detail + "]" : ""));

    static object Call(object target, string method, params object[] a)
    {
        MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (m == null) throw new System.Exception("no method " + method);
        return m.Invoke(target, a);
    }

    static void SetStatic(System.Type t, string field, object value) =>
        t.GetField(field, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).SetValue(null, value);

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
        outDir = Path.Combine(Dir, "nf_out");
        Directory.CreateDirectory(outDir);
        foreach (string line in File.ReadAllLines(Path.Combine(Dir, "nf_request.txt")))
        {
            string l = line.Trim();
            if (l.Length == 0) continue;
            int eq = l.IndexOf('=');
            if (eq > 0) { args[l.Substring(0, eq)] = l.Substring(eq + 1); parts.Add(l.Substring(0, eq)); }
            else parts.Add(l);
        }
        float wait = 0f;
        GameUI.SkipStory = true;
        while ((!(boot = FindFirstObjectByType<GameBootstrap>()) || !boot.Map || !boot.Map.MapTexture) && wait < 40f) { wait += Time.unscaledDeltaTime; yield return null; }
        ui = FindFirstObjectByType<GameUI>();
        if (!boot || !ui) { Note("NO GAME"); Finish(); yield break; }
        wait = 0f;
        while (!ui.MenuOpen && wait < 25f) { wait += Time.unscaledDeltaTime; yield return null; }
        yield return new WaitForSecondsRealtime(2f);
        Note($"boot errors {errors} {firstError}");

        if (parts.Contains("heroselect")) yield return HeroSelect();
        if (parts.Contains("skills")) yield return Skills();
        if (parts.Contains("combo")) yield return Combo();
        yield return MoreParts();
        Finish();
    }

    // ---------------- The hero line-up ----------------
    IEnumerator HeroSelect()
    {
        SetStatic(typeof(GameUI), "selectedHero", 0);
        Call(ui, "ShowHeroSelect");
        yield return new WaitForSecondsRealtime(1.5f);
        HeroShowcase show = boot.Showcase;
        Check("line-up is on", show && show.Lineup && show.lineupCam && show.lineupCam.enabled, "");
        yield return Shot("hs_0_brute");
        // Click on the Siren in the picture (what the picker would do).
        int under = -1;
        if (show) for (float x = 0.05f; x < 0.95f && under != 3; x += 0.01f) under = show.HeroAt(new Vector2(x, 0.45f)) == 3 ? 3 : under;
        Check("the Siren can be picked from the picture", under == 3, $"found {under}");
        for (int i = 0; i < 4 && show; i++)
        {
            Vector2 f = show.FeetOnPicture(i);
            Note($"hero {i} feet on picture {f.x:0.00},{f.y:0.00}  under at feet+0.2: {show.HeroAt(new Vector2(f.x, f.y + 0.2f))}");
        }
        SetStatic(typeof(GameUI), "selectedHero", 3);
        Call(ui, "ShowHeroSelect");
        yield return new WaitForSecondsRealtime(1.6f);
        yield return Shot("hs_1_siren");
        if (show) show.hovered = 1;
        yield return new WaitForSecondsRealtime(0.8f);
        yield return Shot("hs_2_hover_veteran");
        Call(ui, "ShowNameHero", 3);
        yield return new WaitForSecondsRealtime(1f);
        Check("name screen turns the line-up off", show && !show.Lineup, "");
        yield return Shot("hs_3_name");
        Call(ui, "ShowMainMenu");
        yield return new WaitForSecondsRealtime(0.5f);
    }

    // ---------------- Skill trees ----------------
    IEnumerator Skills()
    {
        for (int hero = 0; hero < 4; hero++)
        {
            boot.TestStart(hero, 0);
            yield return Frames(5);
            boot.TestQuiet();
            PlayerStats st = boot.Stats;
            st.level = 9;
            SkillTree tree = st.Tree;
            Check($"hero {hero}: has a tree with 8 points", tree && tree.Unspent == 8, tree ? $"unspent {tree.Unspent}" : "no tree");
            float lifeBefore = st.MaxHealth;
            // Spend: three in the first branch, then into the second.
            TreeBranch[] b = tree.Branches;
            int spent = 0;
            for (int k = 0; k < 3; k++) if (tree.Spend(b[0], b[0].nodes[0])) spent++;
            bool lockedTier2 = !tree.CanSpend(b[1], b[1].nodes[1]);
            if (tree.Spend(b[0], b[0].nodes[1])) spent++;
            if (tree.Spend(b[1], b[1].nodes[0])) spent++;
            if (tree.Spend(b[1], b[1].nodes[0])) spent++;
            if (tree.Spend(b[1], b[1].nodes[1])) spent++;
            Check($"hero {hero}: spending works and tiers lock", spent == 7 && lockedTier2, $"spent {spent} locked {lockedTier2}");
            if (hero == 0) Check("Brute: Thick Skull raises max life", st.MaxHealth > lifeBefore, $"{lifeBefore:0} -> {st.MaxHealth:0}");
            ui.OpenSkills();
            yield return Frames(3);
            yield return Shot($"sk_{hero}_tree");
            // Save and load keep the points.
            string[] ids = tree.SaveIds();
            tree.ResetAll();
            tree.LoadIds(ids);
            Check($"hero {hero}: points survive save and load", tree.Spent == 7, $"spent {tree.Spent}");
            ui.CloseInventory();
            yield return Frames(2);
        }
        ui.OpenInventory();
        yield return Frames(3);
        yield return Shot("sk_char_tab");
        ui.CloseInventory();
    }

    // ---------------- Combos ----------------
    IEnumerator Combo()
    {
        for (int hero = 0; hero < 4; hero++)
        {
            boot.TestStart(hero, 2);
            yield return Frames(5);
            boot.TestQuiet();
            yield return new WaitForSeconds(0.5f);
            PlayerCombat pc = boot.Combat;
            Transform h = boot.PlayerTransform;
            var seen = new List<int>();
            System.Action<int, int> rec = (s, n) => seen.Add(s);
            PlayerCombat.OnCombo += rec;
            // A dummy crowd in front.
            EnemySpawner sp = FindFirstObjectByType<EnemySpawner>();
            var crowd = new List<EnemyAI>();
            for (int i = 0; i < 4; i++)
            {
                EnemyAI e = sp.SpawnMinion(h.position + h.forward * (hero == 0 ? 1.6f : 5f) + h.right * (i - 1.5f) * 0.9f);
                e.speed = 0f;
                e.GetComponent<Health>().SetMax(100000f);
                crowd.Add(e);
            }
            yield return new WaitForSeconds(0.6f);
            pc.aimPoint = h.position + h.forward * 4f;
            if (crowd.Count > 0) pc.aimTarget = crowd[1];
            for (int k = 0; k < 4; k++)
            {
                pc.readyAt[0] = 0f;
                pc.UseSkill(0);
                if (k == 2) yield return Shot($"cb_{hero}_finisher");
                yield return new WaitForSeconds(0.35f);
            }
            pc.readyAt[0] = 0f;
            yield return new WaitForSeconds(2.2f);
            pc.UseSkill(0);
            PlayerCombat.OnCombo -= rec;
            Check($"hero {hero}: blows go 1,2,3 then start over, and restart after a pause",
                seen.Count == 5 && seen[0] == 1 && seen[1] == 2 && seen[2] == 3 && seen[3] == 1 && seen[4] == 1, string.Join(",", seen));
            foreach (EnemyAI e in crowd) if (e) Destroy(e.gameObject);
            yield return new WaitForSeconds(0.3f);
        }
    }

    void Finish()
    {
        Note($"errors total {errors} first: {firstError}");
        File.WriteAllLines(Path.Combine(Dir, "nf_done.txt"), log);
        File.Delete(Path.Combine(Dir, "nf_request.txt"));
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
#endif
