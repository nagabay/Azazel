#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Development check for the stage maps. It only runs when a file StageTest/request.txt sits next to the Assets folder
// (and StageTest/done.txt does not): every stage asked for is loaded, measured and photographed. Never part of a build.
//   request.txt lines:  stages=all | stages=0,7,18     hero=1     shots=1
public class StageTest : MonoBehaviour
{
    static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../StageTest"));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!File.Exists(Path.Combine(Dir, "request.txt")) || File.Exists(Path.Combine(Dir, "done.txt"))) return;
        Application.runInBackground = true;
        new GameObject("StageTest").AddComponent<StageTest>();
        GameUI.NoGuides = true;     // the first-time guide cards would hold the game still in the middle of a check
    }

    readonly List<string> log = new List<string>();
    int errors;
    string firstError = "";

    void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        errors++;
        if (firstError.Length == 0)
        {
            string[] lines = stack.Split('\n');
            firstError = message + " @ " + (lines.Length > 0 ? lines[0] : "") + (lines.Length > 1 ? " < " + lines[1] : "");
        }
    }

    IEnumerator Start()
    {
        Application.logMessageReceived += OnLog;
        GameBootstrap boot = null;
        float wait = 0f;
        while ((!(boot = FindFirstObjectByType<GameBootstrap>()) || !boot.Map || !boot.Map.MapTexture) && wait < 40f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return new WaitForSecondsRealtime(1f);

        var stages = new List<int>();
        int hero = 1;
        bool shots = true;
        foreach (string raw in File.ReadAllLines(Path.Combine(Dir, "request.txt")))
        {
            string line = raw.Trim();
            if (line.StartsWith("hero=")) int.TryParse(line.Substring(5), out hero);
            else if (line.StartsWith("shots=")) shots = line.Substring(6).Trim() != "0";
            else if (line.StartsWith("perf=")) perf = line.Substring(5).Trim() != "0";
            else if (line.StartsWith("hold=")) hold = line.Substring(5).Trim() != "0";
            else if (line.StartsWith("showcase=")) showcase = line.Substring(9).Trim() != "0";
            else if (line.StartsWith("town=")) town = line.Substring(5).Trim() != "0";
            else if (line.StartsWith("gear=")) gear = line.Substring(5).Trim() != "0";
            else if (line.StartsWith("towngear=")) int.TryParse(line.Substring(9), out townGear);
            else if (line.StartsWith("doctor=")) doctor = line.Substring(7).Trim() != "0";
            else if (line.StartsWith("zoom=")) float.TryParse(line.Substring(5).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out zoom);
            else if (line.StartsWith("stages=") && line != "stages=all")
                foreach (string part in line.Substring(7).Split(','))
                    if (int.TryParse(part.Trim(), out int n) && n >= 0 && n < StageDef.All.Length) stages.Add(n);
        }
        if (stages.Count == 0) for (int i = 0; i < StageDef.All.Length; i++) stages.Add(i);
        string outDir = Path.Combine(Dir, "out");
        Directory.CreateDirectory(outDir);
        if (!boot) { log.Add("NO GAME: GameBootstrap never appeared"); stages.Clear(); }
        log.Add($"boot errors {errors} {firstError}");

        foreach (int idx in stages)
        {
            int before = errors;
            firstError = "";
            float t0 = Time.realtimeSinceStartup;
            string failed = null;
            try { boot.TestStart(hero, idx); }
            catch (System.Exception e) { failed = e.ToString(); }
            float buildMs = (Time.realtimeSinceStartup - t0) * 1000f;
            if (failed != null)
            {
                log.Add($"STAGE {idx:00} FAILED TO BUILD: {failed}");
                File.WriteAllLines(Path.Combine(Dir, "progress.txt"), log);
                continue;
            }
            yield return null;
            boot.TestQuiet();
            yield return null;
            yield return null;

            string report;
            try { report = boot.TestReport(); }
            catch (System.Exception e) { report = "REPORT FAILED: " + e; }

            // How long a frame takes standing at the start (the editor in the background: a rough figure only).
            boot.TestGoto(boot.TestStartPoint);
            yield return null;
            float f0 = Time.realtimeSinceStartup;
            for (int i = 0; i < 20; i++) yield return null;
            float frameMs = (Time.realtimeSinceStartup - f0) / 20f * 1000f;

            string tag = idx.ToString("00");
            if (zoom > 0f) boot.TestZoom(zoom);
            if (shots)
            {
                try
                {
                    boot.TestSaveMap(Path.Combine(outDir, tag + "_map.png"));
                    boot.TestOverview(Path.Combine(outDir, tag + "_over.jpg"), 1000);
                    boot.TestView(Path.Combine(outDir, tag + "_a.jpg"), zoom > 0f ? 1920 : 960, zoom > 0f ? 1200 : 600);
                }
                catch (System.Exception e) { log.Add($"STAGE {tag} PICTURE FAILED: {e.Message}"); }
                boot.TestGoto(boot.TestMidPoint);
                yield return null;
                yield return null;
                try { boot.TestView(Path.Combine(outDir, tag + "_b.jpg"), 960, 600); }
                catch (System.Exception e) { log.Add($"STAGE {tag} PICTURE FAILED: {e.Message}"); }
                boot.TestGoto(boot.TestExitPoint);
                yield return null;
                yield return null;
                try { boot.TestView(Path.Combine(outDir, tag + "_c.jpg"), 960, 600); }
                catch (System.Exception e) { log.Add($"STAGE {tag} PICTURE FAILED: {e.Message}"); }
            }
            log.Add($"STAGE {tag} {boot.TestStageName} | build {buildMs:0} ms | frame {frameMs:0.0} ms | {report} | errors {errors - before} {firstError}");
            File.WriteAllLines(Path.Combine(Dir, "progress.txt"), log);
        }

        if (gear && boot)
        {
            // The hero in each of his looks: as sculpted, then both sets of gear.
            for (int v = 0; v <= 2; v++)
            {
                boot.TestGear(v);
                yield return null;
                yield return null;
                boot.TestZoom(zoom > 0f ? zoom : 0.4f);
                try { boot.TestView(Path.Combine(outDir, "gear_" + v + ".jpg"), 1280, 800); }
                catch (System.Exception e) { log.Add("GEAR PICTURE FAILED: " + e.Message); }
            }
            boot.TestGear(0);
        }
        if (town && boot)
        {
            // The three shopkeepers of the safe zone, one picture each.
            boot.LoadStage(stages.Count > 0 ? stages[0] : 0, true);
            yield return new WaitForSecondsRealtime(2f);
            if (townGear > 0) { boot.TestGear(townGear); yield return null; }
            for (int i = 0; i < 3; i++)
            {
                try { boot.TestTownView(Path.Combine(outDir, "town_" + i + ".jpg"), -10f + 10f * i, townZoom); }
                catch (System.Exception e) { log.Add("TOWN PICTURE FAILED: " + e.Message); }
                yield return null;
            }
        }
        if (showcase && boot && boot.Showcase)
        {
            // The hero-select cards: each hero as the menu films him.
            boot.Showcase.SetActive(true);
            for (int f = 0; f < 3; f++)
            {
                yield return new WaitForSecondsRealtime(0.8f);
                for (int i = 0; i < boot.Showcase.textures.Length; i++)
                {
                    RenderTexture rt = boot.Showcase.textures[i], was = RenderTexture.active;
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = was;
                    File.WriteAllBytes(Path.Combine(outDir, "showcase_" + i + "_" + f + ".jpg"), tex.EncodeToJPG(88));
                    Destroy(tex);
                }
            }
            boot.Showcase.SetActive(false);
        }
        if (doctor && boot && boot.Controller)
        {
            IEnumerator e = Doctor(boot, outDir, log);
            while (e.MoveNext()) yield return e.Current;
        }
        if (perf && boot)
        {
            IEnumerator e = Perf(boot);
            while (e.MoveNext()) yield return e.Current;
        }
        File.WriteAllLines(Path.Combine(Dir, "done.txt"), log);
        if (hold) yield break;      // stay in the stage, so it can be played by hand
        UnityEditor.EditorApplication.isPlaying = false;
    }

    bool perf, hold, showcase, doctor, town, gear;
    int townGear;
    const float townZoom = 0.4f;

    // The Doctor's robots: three drones that build themselves and stay, an order to swarm one enemy, a turret on the ground.
    IEnumerator Doctor(GameBootstrap boot, string outDir, List<string> log)
    {
        PlayerCombat pc = boot.Controller.GetComponent<PlayerCombat>();
        Health hp = pc.GetComponent<Health>();
        Transform me = pc.transform;
        boot.TestGoto(boot.TestStartPoint);
        boot.TestFight();
        yield return new WaitForSeconds(12f);
        log.Add($"DOCTOR drones after 12 s: {RobotDrone.CountFor(me)} (want 3)");
        float t0 = Time.time;
        EnemyAI e = null;
        while (Time.time - t0 < 25f && !(e = Tracer.Nearest(me.position, 14f))) yield return null;
        log.Add($"DOCTOR drones after {Time.time - t0 + 12f:0} s: {RobotDrone.CountFor(me)} (old ones were gone after 15) | enemy in reach: {(e ? e.name : "none")}");
        if (e)
        {
            e.GetComponent<Health>().SetMax(900f);      // tough enough to watch the swarm work on it
            pc.aimTarget = e; pc.aimPoint = e.transform.position;
            bool ok = pc.UseSkill(1);
            log.Add($"DOCTOR order on enemy: used {ok}, focus set {RobotDrone.Focus == e}, turret {(DoctorTurret.Current ? "placed (wrong)" : "none")}");
            float t1 = Time.time; int step = 0;
            while (e && !e.IsDead && Time.time - t1 < 12f)
            {
                if (Time.time - t1 >= step * 0.5f && step < 8)
                {
                    float near = 0f; int n = 0;
                    foreach (RobotDrone d in RobotDrone.All) if (d) { near += Vector3.Distance(d.transform.position, e.transform.position); n++; }
                    log.Add($"DOCTOR   {step * 0.5f:0.0} s: drones {near / Mathf.Max(n, 1):0.0} m from the ordered enemy, Doctor {Vector3.Distance(me.position, e.transform.position):0.0} m, its life {e.GetComponent<Health>().Current:0}");
                    if (step == 3) try { boot.TestView(Path.Combine(outDir, "doctor_order.jpg"), 1920, 1200); } catch (System.Exception x) { log.Add("PICTURE FAILED " + x.Message); }
                    step++;
                }
                yield return null;
            }
            log.Add($"DOCTOR ordered enemy dead: {!e || e.IsDead} after {Time.time - t1:0.0} s");
            yield return new WaitForSeconds(1f);
            float home = 0f; int m = 0;
            foreach (RobotDrone d in RobotDrone.All) if (d) { home += Vector3.Distance(d.transform.position, me.position); m++; }
            log.Add($"DOCTOR 1 s later: focus {(RobotDrone.Focus ? "still set" : "none")}, drones {home / Mathf.Max(m, 1):0.0} m from the Doctor");
        }
        int killsBefore = 0;
        foreach (EnemyAI a in EnemyAI.All) if (a && !a.IsDead) killsBefore++;
        Vector3 spot = me.position + me.forward * 5f;
        pc.aimTarget = null; pc.aimPoint = spot;
        bool placed = pc.UseSkill(1);
        log.Add($"DOCTOR order on ground: used {placed}, turret {(DoctorTurret.Current ? "placed" : "none")}, at {(DoctorTurret.Current ? Vector3.Distance(DoctorTurret.Current.transform.position, spot) : -1f):0.0} m from the point");
        yield return new WaitForSeconds(1f);
        try { boot.TestView(Path.Combine(outDir, "doctor_turret.jpg"), 1920, 1200); } catch (System.Exception x) { log.Add("PICTURE FAILED " + x.Message); }
        pc.aimTarget = null; pc.aimPoint = spot + me.right * 3f;
        log.Add($"DOCTOR second turret 1 s later: used {pc.UseSkill(1)} (want False: 4 s between moves)");
        yield return new WaitForSeconds(8f);
        try { boot.TestView(Path.Combine(outDir, "doctor_fight.jpg"), 1920, 1200); } catch (System.Exception x) { log.Add("PICTURE FAILED " + x.Message); }
        int turrets = Object.FindObjectsByType<DoctorTurret>(FindObjectsSortMode.None).Length;
        log.Add($"DOCTOR after 8 s more: turrets {turrets}, drones {RobotDrone.CountFor(me)}, life {hp.Current:0}/{hp.maxHealth:0}");
    }
    float zoom;

    // Where the frame time goes: the same view measured again with one thing switched off each time.
    static readonly string[] Markers = { "PlayerLoop", "Camera.Render", "Shadows.RenderShadowMap", "Render.OpaqueGeometry", "Culling", "BehaviourUpdate", "LateBehaviourUpdate",
        "FixedUpdate.PhysicsFixedUpdate", "Director.ProcessFrame", "MeshSkinning.Update", "UGUI.Rendering.RenderOverlays", "PostLateUpdate.PlayerUpdateCanvases", "Gfx.WaitForPresentOnGfxThread", "GC.Collect", "Camera.ImageEffects" };

    IEnumerator Measure(string label)
    {
        for (int i = 0; i < 6; i++) yield return null;
        var rec = new Unity.Profiling.ProfilerRecorder[Markers.Length];
        var sum = new double[Markers.Length];
        for (int i = 0; i < Markers.Length; i++) rec[i] = Unity.Profiling.ProfilerRecorder.StartNew(new Unity.Profiling.ProfilerCategory("Internal"), Markers[i]);
        const int N = 24;
        float t0 = Time.realtimeSinceStartup;
        int batches = 0, setpass = 0, tris = 0, casters = 0;
        for (int f = 0; f < N; f++)
        {
            yield return null;
            for (int i = 0; i < Markers.Length; i++) if (rec[i].Valid) sum[i] += rec[i].LastValue / 1e6;
            batches = UnityEditor.UnityStats.batches; setpass = UnityEditor.UnityStats.setPassCalls; tris = UnityEditor.UnityStats.triangles; casters = UnityEditor.UnityStats.shadowCasters;
        }
        float ms = (Time.realtimeSinceStartup - t0) / N * 1000f;
        var sb = new System.Text.StringBuilder();
        sb.Append($"PERF {label,-22} {ms,7:0.0} ms | batches {batches} setpass {setpass} tris {tris / 1000}k casters {casters} |");
        for (int i = 0; i < Markers.Length; i++) { if (rec[i].Valid && sum[i] / N >= 0.3) sb.Append($" {Markers[i]} {sum[i] / N:0.0}"); rec[i].Dispose(); }
        log.Add(sb.ToString());
        File.WriteAllLines(Path.Combine(Dir, "progress.txt"), log);
    }

    IEnumerator Perf(GameBootstrap boot)
    {
        boot.TestGoto(boot.TestStartPoint);
        yield return new WaitForSecondsRealtime(1f);
        Camera cam = Camera.main;
        int behaviours = 0, animators = 0, skinned = 0, rigid = 0, colliders = FindObjectsByType<Collider>(FindObjectsSortMode.None).Length;
        foreach (MonoBehaviour m in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) if (m.isActiveAndEnabled) behaviours++;
        foreach (Animator a in FindObjectsByType<Animator>(FindObjectsSortMode.None)) if (a.isActiveAndEnabled) animators++;
        skinned = FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Length;
        rigid = FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Length;
        int lightsOn = 0, renderersOn = 0, mats = 0;
        var seen = new HashSet<Material>();
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.isActiveAndEnabled) lightsOn++;
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled && r.gameObject.activeInHierarchy) { renderersOn++; foreach (Material m in r.sharedMaterials) if (m) seen.Add(m); }
        mats = seen.Count;
        var byType = new Dictionary<string, int>();
        foreach (MonoBehaviour m in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) if (m.isActiveAndEnabled) { string n = m.GetType().Name; byType[n] = byType.TryGetValue(n, out int c) ? c + 1 : 1; }
        var top = new List<KeyValuePair<string, int>>(byType); top.Sort((a, b) => b.Value.CompareTo(a.Value));
        string tops = ""; for (int i = 0; i < Mathf.Min(12, top.Count); i++) tops += top[i].Key + " " + top[i].Value + ", ";
        log.Add($"PERF scene: screen {Screen.width}x{Screen.height} cam {cam.pixelWidth}x{cam.pixelHeight} msaa {QualitySettings.antiAliasing} quality {QualitySettings.names[QualitySettings.GetQualityLevel()]} pixelLights {QualitySettings.pixelLightCount} vsync {QualitySettings.vSyncCount} target {Application.targetFrameRate} | active renderers {renderersOn} materials {mats} lights on {lightsOn} | behaviours {behaviours} animators {animators} skinned {skinned} rigidbodies {rigid} colliders {colliders} | {tops}");

        foreach (Camera c in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            log.Add($"PERF camera '{c.name}' on {c.isActiveAndEnabled} target {(c.targetTexture ? c.targetTexture.width + "x" + c.targetTexture.height + " aa" + c.targetTexture.antiAliasing : "screen")} mask {c.cullingMask} depth {c.depth} hdr {c.allowHDR} effects {c.GetComponents<InkEffect>().Length} parent {(c.transform.parent ? c.transform.parent.name : "-")}");
        foreach (UnityEngine.Video.VideoPlayer v in FindObjectsByType<UnityEngine.Video.VideoPlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            log.Add($"PERF video '{v.name}' active {v.isActiveAndEnabled} playing {v.isPlaying} {v.width}x{v.height}");
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c.isRootCanvas) log.Add($"PERF canvas '{c.name}' mode {c.renderMode} graphics {c.GetComponentsInChildren<UnityEngine.UI.Graphic>().Length} raw {c.GetComponentsInChildren<UnityEngine.UI.RawImage>().Length}");
        IEnumerator e;
        e = Measure("baseline"); while (e.MoveNext()) yield return e.Current;
        if (File.Exists(Path.Combine(Dir, "floor.txt")))
        {
            int mask0 = cam.cullingMask; cam.cullingMask = 0;
            var cv = new List<Canvas>();
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.enabled) { cv.Add(c); c.enabled = false; }
            e = Measure("floor: no world, no ui"); while (e.MoveNext()) yield return e.Current;
            InkEffect ik = cam.GetComponent<InkEffect>(); if (ik) ik.enabled = false;
            e = Measure("floor: + no ink"); while (e.MoveNext()) yield return e.Current;
            cam.enabled = false;
            e = Measure("floor: + world camera off"); while (e.MoveNext()) yield return e.Current;
            int vs = QualitySettings.vSyncCount; QualitySettings.vSyncCount = 0;
            e = Measure("floor: + vsync off"); while (e.MoveNext()) yield return e.Current;
            cam.enabled = true; cam.cullingMask = mask0; if (ik) ik.enabled = true;
            foreach (Canvas c in cv) if (c) c.enabled = true;
            e = Measure("everything, vsync off"); while (e.MoveNext()) yield return e.Current;
            QualitySettings.vSyncCount = vs;
            yield break;
        }
        e = Measure("baseline again"); while (e.MoveNext()) yield return e.Current;

        var points = new List<Light>();
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.type != LightType.Directional) points.Add(l);
        foreach (Light l in points) l.enabled = false;
        e = Measure("point lights off"); while (e.MoveNext()) yield return e.Current;
        foreach (Light l in points) if (l) l.enabled = true;

        ShadowQuality sq = QualitySettings.shadows;
        QualitySettings.shadows = ShadowQuality.Disable;
        e = Measure("shadows off"); while (e.MoveNext()) yield return e.Current;
        QualitySettings.shadows = sq;

        InkEffect ink = cam.GetComponent<InkEffect>();
        if (ink) { ink.enabled = false; e = Measure("ink effect off"); while (e.MoveNext()) yield return e.Current; ink.enabled = true; }

        int aa = QualitySettings.antiAliasing; bool hdr = cam.allowHDR;
        QualitySettings.antiAliasing = 0; cam.allowMSAA = false;
        e = Measure("msaa off"); while (e.MoveNext()) yield return e.Current;
        cam.allowHDR = false;
        e = Measure("msaa+hdr off"); while (e.MoveNext()) yield return e.Current;
        QualitySettings.antiAliasing = aa; cam.allowMSAA = true; cam.allowHDR = hdr;

        var canvases = new List<Canvas>();
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.enabled) { canvases.Add(c); c.enabled = false; }
        e = Measure("ui off"); while (e.MoveNext()) yield return e.Current;
        foreach (Canvas c in canvases) if (c) c.enabled = true;

        int mask = cam.cullingMask;
        cam.cullingMask = 0;
        e = Measure("nothing drawn"); while (e.MoveNext()) yield return e.Current;
        cam.cullingMask = mask;

        foreach (Light l in points) l.enabled = false;
        QualitySettings.shadows = ShadowQuality.Disable;
        if (ink) ink.enabled = false;
        e = Measure("lights+shadows+ink off"); while (e.MoveNext()) yield return e.Current;
        foreach (Light l in points) if (l) l.enabled = true;
        QualitySettings.shadows = sq;
        if (ink) ink.enabled = true;

        // The same spot in a fight: the enemies come out for a while, then the frame is measured again.
        EnemySpawner sp = FindFirstObjectByType<EnemySpawner>();
        if (sp)
        {
            sp.paused = false;
            yield return new WaitForSecondsRealtime(14f);
            int enemies = FindObjectsByType<EnemyAI>(FindObjectsSortMode.None).Length;
            e = Measure("in a fight, " + enemies + " enemies"); while (e.MoveNext()) yield return e.Current;
            sp.paused = true;
        }
    }

    void OnDestroy() => Application.logMessageReceived -= OnLog;
}
#endif
