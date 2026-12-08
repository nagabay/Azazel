#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Development check for how the heroes hold their weapons. It only runs when a file GripTest/request.txt sits next to
// the Assets folder: each line "Hero;Weapon;Clip;0.5" poses that hero and saves pictures to GripTest/out. Never part of a build.
public class GripTest : MonoBehaviour
{
    static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../GripTest"));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!File.Exists(Path.Combine(Dir, "request.txt")) || File.Exists(Path.Combine(Dir, "done.txt"))) return;
        Application.runInBackground = true;
        new GameObject("GripTest").AddComponent<GripTest>();
    }

    readonly List<string> log = new List<string>();
    Camera cam;
    RenderTexture rt;
    int shot;

    IEnumerator Start()
    {
        GameBootstrap boot = null;
        float wait = 0f;
        while ((!(boot = FindFirstObjectByType<GameBootstrap>()) || !AnimLibrary.Loaded) && wait < 20f) { wait += Time.unscaledDeltaTime; yield return null; }
        yield return null;
        yield return null;

        Directory.CreateDirectory(Path.Combine(Dir, "out"));
        GameObject cg = new GameObject("GripTest Camera");
        cam = cg.AddComponent<Camera>();
        cam.enabled = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.72f, 0.72f, 0.74f);
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 50f;
        rt = new RenderTexture(560, 560, 24);
        cam.targetTexture = rt;
        GameObject lg = new GameObject("GripTest Light");
        Light l = lg.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 0.6f;
        lg.transform.rotation = Quaternion.Euler(40f, 150f, 0f);

        int n = 0;
        foreach (string raw in File.ReadAllLines(Path.Combine(Dir, "request.txt")))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            Vector3 at = new Vector3(600f + n * 12f, 300f, 600f);
            n++;
            if (line.StartsWith("video;")) { yield return StartCoroutine(RunVideo(boot, line.Split(';'), at)); continue; }
            try { Run(boot, line, at); }
            catch (System.Exception e) { log.Add("ERROR " + line + " : " + e); }
            yield return null;
        }
        foreach (string cn in new[] { "Doctor_Idle", "Idle_Loop" })
        {
            AnimationClip c = AnimLibrary.Get(cn);
            if (!c) continue;
            var bs = UnityEditor.AnimationUtility.GetCurveBindings(c);
            string sline = cn + " len " + c.length + " bindings " + bs.Length + ": ";
            var seen = new HashSet<string>();
            foreach (var b in bs) { string k = b.path + "|" + b.propertyName.Split('.')[0]; if (seen.Add(k) && seen.Count <= 14) sline += "[" + k + "] "; }
            log.Add(sline);
        }
        foreach (HeroDef hd in HeroDef.All)
        {
            GameObject d = boot.BuildPoseDummy(hd, new Vector3(0f, -500f, 0f));
            if (!d) continue;
            Transform m = d.transform.GetChild(0).GetChild(0);
            string sline = hd.modelFile + " root '" + m.name + "' rot " + m.localEulerAngles.ToString("F1") + " children:";
            foreach (Transform ch in m) sline += " " + ch.name + "(" + ch.localEulerAngles.ToString("F0") + ")";
            Animator an = d.GetComponentInChildren<Animator>();
            sline += " animator on '" + (an ? an.name : "none") + "' avatar " + (an && an.avatar ? an.avatar.name : "none");
            log.Add(sline);
            d.SetActive(false);
        }
        { var sbl = new System.Text.StringBuilder("lengths:"); foreach (string cn in AnimLibrary.Names) { AnimationClip c = AnimLibrary.Get(cn, true); if (c) sbl.Append(" " + cn + "=" + c.length.ToString("F2")); } log.Add(sbl.ToString()); }
        log.Add("clips: " + string.Join(",", new[] { "Doctor_Idle", "Siren_Idle", "Siren_Shoot", "Rifle_Idle", "Rifle_Shoot" }.Select2(k => k + "=" + (AnimLibrary.Get(k) ? "yes" : "no"))));
        File.WriteAllLines(Path.Combine(Dir, "done.txt"), log);
        UnityEditor.EditorApplication.isPlaying = false;
    }

    void Run(GameBootstrap boot, string line, Vector3 at)
    {
        string[] f = line.Split(';');
        if (f[0] == "survey") { RunSurvey(boot, f, at); return; }
        if (f[0] == "gun")
        {
            GameObject g = GunLibrary.Build(new Item { name = f[1], slot = ItemSlot.Weapon, heroStyle = 1 });
            if (!g) { log.Add("no gun for " + f[1]); return; }
            g.transform.position = at;
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
                log.Add("gun " + f[1] + " renderer " + r.GetType().Name + " " + r.name + " bounds c " + (r.bounds.center - at).ToString("F3") + " size " + r.bounds.size.ToString("F3") + " lossy " + r.transform.lossyScale.ToString("F4") + " enabled " + r.enabled + " mats " + r.sharedMaterials.Length);
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.transform.position = at;
            dot.transform.localScale = Vector3.one * 0.025f;
            dot.GetComponent<Renderer>().material.color = Color.red;
            cam.orthographic = true;
            cam.orthographicSize = 0.65f;
            Snap(at + Vector3.right * 3f, at, "gun_" + f[1].Replace(' ', '_') + "_side");      // picture: barrel should point right, top up
            Snap(at + Vector3.up * 3f, at, "gun_" + f[1].Replace(' ', '_') + "_top", Vector3.forward);
            cam.orthographic = false;
            g.SetActive(false);
            dot.SetActive(false);
            return;
        }

        HeroDef h = null;
        foreach (HeroDef d in HeroDef.All) if (d.modelFile == f[0]) h = d;
        if (h == null) { log.Add("no hero " + f[0]); return; }
        Item weapon = f[1].Length > 0 ? new Item { name = f[1], slot = ItemSlot.Weapon, heroStyle = (int)h.style, itemPower = 80 } : null;
        Item off = f.Length > 4 && f[4].Length > 0 ? new Item { name = f[4], slot = ItemSlot.Offhand, heroStyle = (int)h.style, itemPower = 80 } : null;
        string clipName = f[2] == "idle" ? h.IdleFor(weapon) : f[2] == "attack" ? h.AttackFor(weapon) : f[2];
        float t = float.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture);

        GameObject root = boot.BuildPoseDummy(h, at);
        if (!root) { log.Add("no model for " + f[0]); return; }
        root.AddComponent<EquipmentVisuals>().ShowGear((int)h.style, weapon, off);

        AnimationClip clip = AnimLibrary.Get(clipName, f.Length > 5 && f[5] == "lib" ? false : AnimLibrary.IsSculptRig(root.transform));
        Animator anim = root.GetComponentInChildren<Animator>();
        if (!anim) anim = root.transform.GetChild(0).GetChild(0).gameObject.AddComponent<Animator>();
        bool human = f.Length > 5 && f[5] == "human";
        HumanRig.TestSpacing = f.Length > 7 ? float.Parse(f[7], System.Globalization.CultureInfo.InvariantCulture) : -1f;
        if (human)
        {
            Avatar av = HumanRig.Build(anim.gameObject, out string rep);
            log.Add("human " + f[0] + ": " + rep);
            clip = null;
            foreach (string file in new[] { "Assets/ART/HumanAnims/UAL2_Human.fbx", "Assets/ART/HumanAnims/UAL1_Human.fbx" })
                foreach (Object o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(file))
                    if (o is AnimationClip hc && !hc.name.StartsWith("__preview__") && hc.name.Substring(hc.name.LastIndexOf('|') + 1) == clipName) clip = hc;
            if (av) { anim.avatar = av; anim.Rebind(); }
        }
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (clip)
        {
            PlayableGraph graph = PlayableGraph.Create("GripTest");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Animation", anim);
            AnimationClipPlayable cp = AnimationClipPlayable.Create(graph, clip);
            cp.SetApplyFootIK(human);
            output.SetSourcePlayable(cp);
            cp.SetTime(t * clip.length);
            graph.Evaluate(0f);
            graph.Destroy();
        }
        else log.Add("no clip " + clipName);
        anim.enabled = false;   // keep the sampled pose

        string tag = f[0] + "_" + f[1].Replace(' ', '_') + "_" + clipName + "_" + f[3];
        Transform tr = root.transform;
        Vector3 mid = at + Vector3.up * (h.height * 0.55f);
        cam.fieldOfView = 30f;
        if (f.Length > 5 && f[5] == "lib") tag += "_LIB";
        if (human) tag += "_HUM" + (f.Length > 7 ? f[7] : "");
        if (f.Length > 5 && f[5] == "enemy") tag += "";
        Snap(mid + tr.right * 5.2f, mid, tag + "_right");
        cam.fieldOfView = 17f;
        Vector3 chest = at + Vector3.up * (h.height * 0.72f);
        Snap(chest + tr.forward * 4.6f + tr.right * 1.2f, chest, tag + "_chest");
        Snap(chest - tr.forward * 4.6f + tr.right * 1.2f, chest, tag + "_backv");
        cam.fieldOfView = 30f;
        Snap(mid + tr.forward * 4.6f + tr.right * 2.4f, mid, tag + "_front");
        Snap(mid + Vector3.up * 4.2f + tr.forward * 3.2f - tr.right * 1.5f, mid, tag + "_iso");
        if (f.Length > 6 && f[6] == "joints")
        {
            // Close views of the places a body folds: elbow, knee, shoulder, hip.
            float sc = tr.GetChild(0).lossyScale.y;
            cam.fieldOfView = 16f;
            foreach (string jn in new[] { "lowerarm_l", "lowerarm_r", "calf_l", "calf_r", "upperarm_l", "upperarm_r", "thigh_l" })
            {
                Transform j = Find(tr, jn);
                if (!j) continue;
                Vector3 side = jn.EndsWith("_l") ? -tr.right : tr.right;
                Snap(j.position + side * 2.6f + tr.forward * 1.2f + Vector3.up * 0.2f, j.position, tag + "_J_" + jn + "_out");
                Snap(j.position - tr.forward * 2.6f + side * 1.0f + Vector3.up * 0.2f, j.position, tag + "_J_" + jn + "_back");
            }
            root.SetActive(false);
            return;
        }
        Transform hand = Find(tr, "hand_r");
        if (hand)
        {
            cam.fieldOfView = 22f;
            Vector3 hp = hand.position + hand.up * 0.12f * tr.GetChild(0).lossyScale.y;
            Snap(hp + tr.right * 1.6f + tr.forward * 0.5f + Vector3.up * 0.3f, hp, tag + "_handR");
            Snap(hp - tr.right * 1.6f + tr.forward * 0.9f + Vector3.up * 0.3f, hp, tag + "_handL");
            log.Add(tag + " hand_r lossyScale " + hand.lossyScale.ToString("F3") + " localPos " + hand.localPosition.ToString("F3") + " model scale " + tr.GetChild(0).lossyScale.ToString("F3"));
        }
        root.SetActive(false);
    }

    static AnimationClip HumanClip(string name)
    {
        AnimationClip clip = null;
        foreach (string file in new[] { "Assets/ART/HumanAnims/UAL2_Human.fbx", "Assets/ART/HumanAnims/UAL1_Human.fbx" })
            foreach (Object o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(file))
                if (o is AnimationClip hc && !hc.name.StartsWith("__preview__") && hc.name.Substring(hc.name.LastIndexOf('|') + 1) == name) clip = hc;
        return clip;
    }

    // A hero by name, or any character model by its path ("Assets/ART/Enemies/Runner.fbx").
    GameObject MakeDummy(GameBootstrap boot, string who, Vector3 at, out float height)
    {
        height = 1.9f;
        foreach (HeroDef d in HeroDef.All)
            if (d.modelFile == who)
            {
                height = d.height;
                GameObject r = boot.BuildPoseDummy(d, at);
                if (r) r.AddComponent<EquipmentVisuals>().ShowGear((int)d.style, null, null);
                return r;
            }
        GameObject body = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(who);
        if (!body) return null;
        GameObject root = new GameObject("Dummy " + Path.GetFileNameWithoutExtension(who));
        root.transform.position = at;
        CharacterBuilder.Build(body, null, root.transform, height, 0f, false);
        return root;
    }

    // How far the shoulders, the hips and the head are turned away from where the figure is meant to face (degrees).
    static string Facing(GameObject root)
    {
        Transform t = root.transform;
        float Yaw(string l, string r)
        {
            Transform a = Find(t, l), b = Find(t, r);
            if (!a || !b) return 0f;
            Vector3 v = b.position - a.position; v.y = 0f;
            return Vector3.SignedAngle(t.right, v, Vector3.up);
        }
        Transform head = Find(t, "head");
        Vector3 hf = head ? head.position - t.position : Vector3.zero;
        return $"shoulders {Yaw("upperarm_l", "upperarm_r"):0} hips {Yaw("thigh_l", "thigh_r"):0} feet {Yaw("foot_l", "foot_r"):0}";
    }

    // Whether the game gives this figure the clips made for the sculpted skeleton (it looks at the model's holder).
    static bool Sculpt(GameObject root) =>
        AnimLibrary.IsSculptRig(root.transform) || (root.transform.childCount > 0 && AnimLibrary.IsSculptRig(root.transform.GetChild(0)));

    static void PoseAt(GameObject root, AnimationClip clip, float t01, bool human)
    {
        Animator anim = root.GetComponentInChildren<Animator>();
        if (!anim) anim = root.transform.GetChild(0).GetChild(0).gameObject.AddComponent<Animator>();
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (!clip) return;
        PlayableGraph graph = PlayableGraph.Create("GripPose");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Animation", anim);
        AnimationClipPlayable cp = AnimationClipPlayable.Create(graph, clip);
        cp.SetApplyFootIK(human);
        output.SetSourcePlayable(cp);
        cp.SetTime(t01 * clip.length);
        graph.Evaluate(0f);
        graph.Destroy();
        anim.enabled = false;
    }

    // "survey;Clip;0.3": every character model of the game in that pose, twice: as the game plays it today (left) and fitted
    // to its own build (right). One picture per model in GripTest/out, and a line in the log saying whether the fit worked.
    void RunSurvey(GameBootstrap boot, string[] f, Vector3 at)
    {
        float t = float.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture);
        var who = new List<string>();
        foreach (HeroDef d in HeroDef.All) who.Add(d.modelFile);
        foreach (string folder in new[] { "Enemies", "Cult", "NPCs", "Townsfolk", "Story" })
        {
            string[] files = Directory.GetFiles(Path.Combine(Application.dataPath, "ART/" + folder), "*.fbx");
            System.Array.Sort(files);
            foreach (string file in files) who.Add("Assets/ART/" + folder + "/" + Path.GetFileName(file));
        }
        AnimationClip humanClip = HumanClip(f[1]);
        if (!humanClip) { log.Add("no human clip " + f[1]); return; }
        RenderTexture wide = new RenderTexture(640, 400, 24);
        wide.antiAliasing = 4;
        RenderTexture keepRt = rt;
        cam.targetTexture = wide; rt = wide;
        int n = 0;
        foreach (string w in who)
        {
            Vector3 here = at + Vector3.forward * 14f * (n++ + 1);
            string label = Path.GetFileNameWithoutExtension(w);
            GameObject a = MakeDummy(boot, w, here + Vector3.right * 0.85f, out float height);   // the camera faces the figures: +right is the LEFT of the picture
            if (!a) { log.Add("survey " + label + ": no model"); continue; }
            if (!a.GetComponentInChildren<SkinnedMeshRenderer>()) { log.Add("survey " + label + ": not a figure"); a.SetActive(false); continue; }
            PoseAt(a, AnimLibrary.Get(f[1], Sculpt(a)), t, false);
            GameObject b = MakeDummy(boot, w, here - Vector3.right * 0.85f, out height);
            Animator anim = b.GetComponentInChildren<Animator>();
            if (!anim) anim = b.transform.GetChild(0).GetChild(0).gameObject.AddComponent<Animator>();
            Avatar av = HumanRig.Build(anim.gameObject, out string rep);
            log.Add("survey " + label + ": " + rep);
            if (av) { anim.avatar = av; anim.Rebind(); PoseAt(b, humanClip, t, true); }
            if (n <= 5) log.Add("   turn " + label + ": as today " + Facing(a) + " | fitted " + Facing(b));
            Vector3 mid = here + Vector3.up * (height * 0.5f);
            cam.fieldOfView = 24f;
            Snap(mid + a.transform.forward * 7.2f + a.transform.right * 2.4f + Vector3.up * 0.5f, mid, "S_" + label);
            if (n <= 2) log.Add($"   sides {label}: as-today at picture x {cam.WorldToViewportPoint(a.transform.position).x:0.00}, fitted at picture x {cam.WorldToViewportPoint(b.transform.position).x:0.00} (0 = left edge)");
            a.SetActive(false); b.SetActive(false);
        }
        rt = keepRt; cam.targetTexture = keepRt;
    }

    // (The first figure built, k = 0, stands at +right so that it is on the LEFT of the picture: the camera faces them.)
    // "video;Hero;Clip;seconds": the same clip on the same hero twice, side by side: on the left the way the game plays it
    // today (joint angles copied as they are), on the right fitted to his own build. Frames go to GripTest/vid.
    IEnumerator RunVideo(GameBootstrap boot, string[] f, Vector3 at)
    {
        float seconds = float.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture);
        string dir = Path.Combine(Dir, "vid");
        Directory.CreateDirectory(dir);
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.transform.position = at;
        floor.transform.localScale = Vector3.one * 3f;
        floor.GetComponent<Renderer>().material.color = new Color(0.42f, 0.42f, 0.45f);

        float hgt = 1.9f;
        string vname = Path.GetFileNameWithoutExtension(f[1]);
        var graphs = new PlayableGraph[2];
        var plays = new AnimationClipPlayable[2];
        var roots = new GameObject[2];
        float[] len = new float[2];
        for (int k = 0; k < 2; k++)
        {
            GameObject root = MakeDummy(boot, f[1], at + Vector3.right * (k == 0 ? 1.25f : -1.25f) * 1.2f, out hgt);
            if (!root) { log.Add("no model " + f[1]); yield break; }
            roots[k] = root;
            Animator anim = root.GetComponentInChildren<Animator>();
            if (!anim) anim = root.transform.GetChild(0).GetChild(0).gameObject.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            AnimationClip clip = AnimLibrary.Get(f[2], Sculpt(root));
            // "video;Hero;ClipA;seconds;ClipB;Weapon": two clips of today's game side by side, weapon in hand, no fitting.
            bool twoClips = f.Length > 4 && f[4].Length > 0;
            if (f.Length > 5 && f[5].Length > 0)
                foreach (HeroDef d in HeroDef.All)
                    if (d.modelFile == f[1]) root.GetComponent<EquipmentVisuals>().ShowGear((int)d.style, new Item { name = f[5], slot = ItemSlot.Weapon, heroStyle = (int)d.style, itemPower = 80 }, null);
            if (k == 1 && twoClips) clip = AnimLibrary.Get(f[4], Sculpt(root));
            else if (k == 1)
            {
                Avatar av = HumanRig.Build(anim.gameObject, out string rep);
                log.Add("human " + f[1] + ": " + rep);
                clip = null;
                foreach (string file in new[] { "Assets/ART/HumanAnims/UAL2_Human.fbx", "Assets/ART/HumanAnims/UAL1_Human.fbx" })
                    foreach (Object o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(file))
                        if (o is AnimationClip hc && !hc.name.StartsWith("__preview__") && hc.name.Substring(hc.name.LastIndexOf('|') + 1) == f[2]) clip = hc;
                if (av) { anim.avatar = av; anim.Rebind(); }
            }
            if (!clip) { log.Add("no clip " + f[2] + " side " + k); yield break; }
            graphs[k] = PlayableGraph.Create("GripVideo" + k);
            graphs[k].SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graphs[k], "Animation", anim);
            plays[k] = AnimationClipPlayable.Create(graphs[k], clip);
            plays[k].SetApplyFootIK(k == 1 && !twoClips);
            output.SetSourcePlayable(plays[k]);
            len[k] = clip.length;
        }

        RenderTexture wide = new RenderTexture(960, 540, 24);
        wide.antiAliasing = 4;
        RenderTexture keepRt = cam.targetTexture;
        cam.targetTexture = wide;
        cam.fieldOfView = 21f;
        Vector3 mid = at + Vector3.up * (hgt * 0.5f);
        Transform tr = roots[0].transform;
        cam.transform.position = mid + tr.forward * 9.5f - tr.right * 2.2f + Vector3.up * 0.8f;
        cam.transform.rotation = Quaternion.LookRotation(mid - cam.transform.position, Vector3.up);
        int frames = Mathf.RoundToInt(seconds * 30f);
        Texture2D tex = new Texture2D(wide.width, wide.height, TextureFormat.RGB24, false);
        for (int i = 0; i < frames; i++)
        {
            float t = i / 30f;
            for (int k = 0; k < 2; k++) { plays[k].SetTime(t % len[k]); graphs[k].Evaluate(0f); }
            yield return null;      // the skin only follows the joints once per frame: all the frames in one go came out identical
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = wide;
            tex.ReadPixels(new Rect(0, 0, wide.width, wide.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, vname + "_" + f[2] + "_" + i.ToString("0000") + ".jpg"), tex.EncodeToJPG(88));
        }
        Destroy(tex);
        cam.targetTexture = keepRt;
        for (int k = 0; k < 2; k++) { graphs[k].Destroy(); roots[k].SetActive(false); }
        floor.SetActive(false);
        log.Add("video " + f[1] + " " + f[2] + " frames " + frames + " lengths " + len[0].ToString("F2") + " / " + len[1].ToString("F2"));
    }

    void Snap(Vector3 from, Vector3 to, string name, Vector3? up = null)
    {
        cam.transform.position = from;
        cam.transform.rotation = Quaternion.LookRotation(to - from, up ?? Vector3.up);
        cam.Render();
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(Path.Combine(Dir, "out", (shot++).ToString("000") + "_" + name + ".png"), tex.EncodeToPNG());
        Destroy(tex);
    }

    static Transform Find(Transform t, string name)
    {
        if (t.name.ToLower() == name) return t;
        foreach (Transform c in t) { Transform r = Find(c, name); if (r) return r; }
        return null;
    }
}

static class GripTestExt
{
    public static IEnumerable<string> Select2(this string[] a, System.Func<string, string> f) { foreach (string s in a) yield return f(s); }
}
#endif
