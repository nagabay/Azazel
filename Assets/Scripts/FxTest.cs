#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Development check for the drawn effects. Runs only when StageTest/fx_request.txt sits next to the Assets folder
// (and StageTest/fx_done.txt does not): sets each effect off in front of the hero and photographs it into StageTest/fx_out.
// fx_request.txt may hold  stage=N  hero=N. Never part of a build.
public class FxTest : MonoBehaviour
{
    static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../StageTest"));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!File.Exists(Path.Combine(Dir, "fx_request.txt")) || File.Exists(Path.Combine(Dir, "fx_done.txt"))) return;
        Application.runInBackground = true;
        new GameObject("FxTest").AddComponent<FxTest>();
        GameUI.NoGuides = true;     // the first-time guide cards would hold the game still in the middle of a check
    }

    readonly List<string> log = new List<string>();
    int errors;
    string firstError = "", outDir;
    GameBootstrap boot;

    void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        errors++;
        if (firstError.Length == 0) firstError = message + " @ " + stack.Split('\n')[0];
    }

    void Shot(string name)
    {
        try { boot.TestView(Path.Combine(outDir, name + ".jpg"), 960, 600); log.Add("picture " + name); }
        catch (System.Exception e) { log.Add("PICTURE FAILED " + name + ": " + e.Message); }
    }

    IEnumerator Start()
    {
        Application.logMessageReceived += OnLog;
        outDir = Path.Combine(Dir, "fx_out");
        Directory.CreateDirectory(outDir);
        float wait = 0f;
        while ((!(boot = FindFirstObjectByType<GameBootstrap>()) || !boot.Map || !boot.Map.MapTexture) && wait < 40f) { wait += Time.unscaledDeltaTime; yield return null; }
        // Let the opening film hand over to the main menu first: it pauses the game when it does.
        GameUI ui = FindFirstObjectByType<GameUI>();
        wait = 0f;
        while (ui && !ui.MenuOpen && wait < 25f) { wait += Time.unscaledDeltaTime; yield return null; }
        yield return new WaitForSecondsRealtime(2f);
        int stage = 0, hero = 1;
        string tour = "";
        foreach (string raw in File.ReadAllLines(Path.Combine(Dir, "fx_request.txt")))
        {
            string line = raw.Trim();
            if (line.StartsWith("stage=")) int.TryParse(line.Substring(6), out stage);
            if (line.StartsWith("hero=")) int.TryParse(line.Substring(5), out hero);
            if (line.StartsWith("tour=")) tour = line.Substring(5);
        }
        boot.TestStart(hero, stage);
        yield return null;
        boot.TestQuiet();
        yield return new WaitForSeconds(1f);
        if (tour.Length > 0)
        {
            // A tour: for each stage listed, a picture of the street where the hero starts, a close one of the hero, and the safe zone.
            float t0 = Time.realtimeSinceStartup; int f0 = Time.frameCount;
            foreach (string part in tour.Split(','))
            {
                if (!int.TryParse(part, out int s)) continue;
                boot.TestJump(s);
                yield return null;
                boot.TestQuiet();
                yield return new WaitForSeconds(1.5f);
                if (boot.TestCrossing != Vector3.zero) { boot.Controller.Teleport(boot.TestCrossing + new Vector3(1.5f, 1f, -1.5f)); yield return new WaitForSeconds(1.2f); }
                else if (StageGrid.Active != null && StageGrid.Active.RandomOf(Cell.Road, out Vector3 road, 0, 9) ) { boot.Controller.Teleport(road + Vector3.up); yield return new WaitForSeconds(1.2f); }
                Shot($"tour_{s:00}_street");
                boot.TestZoom(0.55f);
                yield return new WaitForSeconds(1.2f);
                Vector3 toCam = Camera.main.transform.position - boot.PlayerTransform.position; toCam.y = 0f;
                boot.PlayerTransform.rotation = Quaternion.LookRotation(Quaternion.Euler(0f, 25f, 0f) * toCam);
                yield return null;
                Shot($"tour_{s:00}_hero");
                try { boot.TestView(Path.Combine(outDir, $"tour_{s:00}_hero_full.jpg"), 2800, 1750); } catch (System.Exception e) { log.Add("big picture failed: " + e.Message); }
                boot.TestZoom(0.8f);
                typeof(GameBootstrap).GetMethod("ArriveInTown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(boot, null);
                yield return new WaitForSeconds(2f);
                Shot($"tour_{s:00}_town");
                boot.TestZoom(1.3f);
                yield return new WaitForSeconds(1.2f);
                Shot($"tour_{s:00}_town_wide");
                boot.TestZoom(0.8f);
            }
            RenderScale scale = FindFirstObjectByType<RenderScale>();
            log.Insert(0, $"picture: drawn with {(scale ? scale.Lines : 0)} lines on a screen of {Screen.width}x{Screen.height} | last frame {Time.unscaledDeltaTime * 1000f:0} ms");
            log.Insert(0, $"errors {errors} {firstError} | average frame during the tour {(Time.realtimeSinceStartup - t0) / Mathf.Max(1, Time.frameCount - f0) * 1000f:0.0} ms");
            File.WriteAllLines(Path.Combine(Dir, "fx_done.txt"), log);
            UnityEditor.EditorApplication.isPlaying = false;
            yield break;
        }
        Transform h = boot.PlayerTransform;
        Vector3 p = h.position, f = h.forward, r = h.right;
        float frame0 = Time.realtimeSinceStartup;
        int frames0 = Time.frameCount;

        CombatFx.Explosion(p + f * 4f, 3.5f, new Color(1f, 0.55f, 0.15f));
        yield return new WaitForSeconds(0.1f);
        Shot("explosion_1");
        yield return new WaitForSeconds(0.3f);
        Shot("explosion_2");
        yield return new WaitForSeconds(1f);

        Vector3 muzzle = p + Vector3.up * 1.3f + r * 0.3f + f * 0.6f;
        CombatFx.Muzzle(muzzle, f, new Color(1f, 0.85f, 0.4f), 1.3f);
        CombatFx.Shot(this, muzzle, muzzle + f * 9f, new Color(1f, 0.85f, 0.4f));
        CombatFx.Impact(muzzle + f * 9f, new Color(1f, 0.85f, 0.4f), 6, 5f);
        yield return null;
        yield return null;
        Shot("gunshot");
        yield return new WaitForSeconds(0.6f);

        CombatFx.Slash(p, f, 2.6f, 60f, new Color(1f, 0.85f, 0.6f));
        CombatFx.Dust(p + f * 2f, 6);
        yield return new WaitForSeconds(0.06f);
        Shot("slash");
        yield return new WaitForSeconds(0.5f);

        Effects.Ring(p + f * 3f, 3f, new Color(1f, 0.45f, 0.1f), 0.5f);
        yield return new WaitForSeconds(0.2f);
        Shot("ring");

        Rift nearest = null;
        foreach (Rift x in Rift.All) if (x && (!nearest || (x.transform.position - p).sqrMagnitude < (nearest.transform.position - p).sqrMagnitude)) nearest = x;
        if (nearest)
        {
            boot.Controller.Teleport(nearest.transform.position + new Vector3(2.5f, 1f, -2.5f));
            yield return new WaitForSeconds(2.5f);
            Shot("rift");
            nearest.Flare();
            yield return new WaitForSeconds(0.2f);
            Shot("rift_flare");
        }
        else log.Add("no rift in this stage");

        // The possessed climb out of the cracks, are cut down, and burn away.
        var spawnerField = typeof(GameBootstrap).GetField("spawner", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        EnemySpawner sp = spawnerField != null ? spawnerField.GetValue(boot) as EnemySpawner : null;
        if (sp)
        {
            sp.paused = false;
            float waited = 0f;
            while (EnemyAI.All.Count < 3 && waited < 14f) { waited += Time.deltaTime; yield return null; }
            sp.paused = true;
            yield return new WaitForSeconds(0.15f);
            EnemyAI first = EnemyAI.All.Count > 0 ? EnemyAI.All[EnemyAI.All.Count - 1] : null;
            if (first)
            {
                boot.Controller.Teleport(first.transform.position + new Vector3(3f, 1f, -3f));
                yield return new WaitForSeconds(0.1f);
                Shot("climb_out");
                yield return new WaitForSeconds(1f);
                // Pointing at an enemy marks it, and the hero's aim goes to the enemy itself.
                PlayerController.TestHover = first;
                yield return new WaitForSeconds(0.3f);
                // (The enemy keeps walking between the hero's update and this line, so "at the enemy" allows for a frame of its movement.)
                Vector3 aim = boot.Combat.aimPoint - first.transform.position; aim.y = 0f;
                log.Add($"target: marked {(TargetMarker.Target == first)} | aimed at the enemy {(boot.Combat.aimTarget == first && aim.magnitude < 1.5f)} | ring shown {GameObject.Find("Target Marker") && GameObject.Find("Target Marker").transform.childCount == 2}");
                Shot("target");
                PlayerController.TestHover = null;
                yield return new WaitForSeconds(0.2f);
                log.Add($"target: cleared when the mouse leaves {(TargetMarker.Target == null)}");
                int alive = EnemyAI.All.Count;
                foreach (EnemyAI e in EnemyAI.All.ToArray()) if (e) e.GetComponent<Health>().TakeDamage(1e7f);
                yield return new WaitForSeconds(0.15f);
                Shot("death");
                yield return new WaitForSeconds(2.4f);
                Shot("death_ash");
                yield return new WaitForSeconds(1.2f);
                log.Add($"enemies: {alive} came out after {waited:0.0} s, all killed, {FindObjectsByType<EnemyAI>(FindObjectsSortMode.None).Length} bodies left after 3.7 s");
            }
            else log.Add("no enemy came out in 14 s");
        }

        // Into the safe zone (outside it the game pulls the hero back onto the stage).
        typeof(GameBootstrap).GetMethod("ArriveInTown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(boot, null);
        yield return new WaitForSeconds(1f);
        Portal gate = null;
        foreach (Portal x in FindObjectsByType<Portal>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (x && x.gameObject.activeInHierarchy && (x.transform.position - boot.PlayerTransform.position).sqrMagnitude < 60f * 60f) gate = x;
        if (gate)
        {
            boot.Controller.Teleport(gate.transform.position + new Vector3(3f, 1f, -3f));
            yield return new WaitForSeconds(2f);
            Shot("portal");
            log.Add("portal: " + gate.name + " open " + gate.open);
        }
        else log.Add("no portal standing in this stage");

        FireFx fire = FindFirstObjectByType<FireFx>();
        if (fire)
        {
            boot.Controller.Teleport(fire.transform.position + new Vector3(3f, 1f, -3f));
            yield return new WaitForSeconds(2.5f);
            Shot("fire");
            var sb = new System.Text.StringBuilder($"town light: exposure {InkEffect.StageExposure:0.00} brightness {InkEffect.Brightness:0.00} ambient {RenderSettings.ambientLight} |");
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.enabled && l.gameObject.activeInHierarchy && (l.type == LightType.Directional || (l.transform.position - fire.transform.position).sqrMagnitude < 30f * 30f))
                    sb.Append($" {l.type} {l.name} i{l.intensity:0.00} r{l.range:0} c{l.color.grayscale:0.0};");
            Renderer under = null;
            if (Physics.Raycast(fire.transform.position + new Vector3(4f, 3f, 0f), Vector3.down, out RaycastHit hit, 10f)) under = hit.collider.GetComponent<Renderer>();
            sb.Append(under ? $" | ground '{under.name}' shader {under.sharedMaterial.shader.name} colour {under.sharedMaterial.color}" : " | ground: no renderer under the ray");
            log.Add(sb.ToString());
        }
        else log.Add("no fire in this stage's safe zone");

        // Pavement is a real step: dropped onto it the hero stands on top of it, and he can walk off it and back on.
        if (StageGrid.Active != null && StageGrid.Active.RandomOf(Cell.Walk, out Vector3 paved, 0, 9))
        {
            boot.Controller.Teleport(paved + Vector3.up * 1f);
            yield return new WaitForSeconds(0.8f);
            float stood = boot.PlayerTransform.position.y;
            Vector3 road = Vector3.zero;
            bool found = false;
            for (int t = 0; t < 400 && !found; t++)
                if (StageGrid.Active.RandomOf(Cell.Road, out road, 0, 9) && (road - paved).sqrMagnitude < 30f * 30f) found = true;
            if (found)
            {
                boot.Controller.Teleport(road + Vector3.up * 1f);
                yield return new WaitForSeconds(0.6f);
                float onRoad = boot.PlayerTransform.position.y;
                boot.Controller.MoveTo(paved);
                float walked = 0f;
                while (walked < 8f && (boot.PlayerTransform.position - paved).sqrMagnitude > 1.5f * 1.5f) { walked += Time.deltaTime; yield return null; }
                yield return new WaitForSeconds(0.3f);
                Vector3 end = boot.PlayerTransform.position;
                log.Add($"pavement: dropped on it y {stood:0.00} | on the road y {onRoad:0.00} | walked road to pavement in {walked:0.0} s, arrived {((end - paved).magnitude < 2.5f ? "yes" : "NO")}, y {end.y:0.00}");
                Shot("pavement");
            }
            else log.Add($"pavement: dropped on it y {stood:0.00} (no road nearby to walk from)");
        }
        else log.Add("no pavement in this stage");

        float took = Time.realtimeSinceStartup - frame0;
        log.Insert(0, $"errors {errors} {firstError} | average frame during the run {took / Mathf.Max(1, Time.frameCount - frames0) * 1000f:0.0} ms");
        File.WriteAllLines(Path.Combine(Dir, "fx_done.txt"), log);
        UnityEditor.EditorApplication.isPlaying = false;
    }
}
#endif
