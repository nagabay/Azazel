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
        log.Add("clips: " + string.Join(",", new[] { "Doctor_Idle", "Siren_Idle", "Siren_Shoot", "Rifle_Idle", "Rifle_Shoot" }.Select2(k => k + "=" + (AnimLibrary.Get(k) ? "yes" : "no"))));
        File.WriteAllLines(Path.Combine(Dir, "done.txt"), log);
        UnityEditor.EditorApplication.isPlaying = false;
    }

    void Run(GameBootstrap boot, string line, Vector3 at)
    {
        string[] f = line.Split(';');
        if (f[0] == "video") { RunVideo(boot, f, at); return; }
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
        if (human) tag += "_HUM";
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

    // "video;Hero;Clip;seconds": the same clip on the same hero twice, side by side: on the left the way the game plays it
    // today (joint angles copied as they are), on the right fitted to his own build. Frames go to GripTest/vid.
    void RunVideo(GameBootstrap boot, string[] f, Vector3 at)
    {
        HeroDef h = null;
        foreach (HeroDef d in HeroDef.All) if (d.modelFile == f[1]) h = d;
        if (h == null) { log.Add("no hero " + f[1]); return; }
        float seconds = float.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture);
        string dir = Path.Combine(Dir, "vid");
        Directory.CreateDirectory(dir);
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.transform.position = at;
        floor.transform.localScale = Vector3.one * 3f;
        floor.GetComponent<Renderer>().material.color = new Color(0.42f, 0.42f, 0.45f);

        var graphs = new PlayableGraph[2];
        var plays = new AnimationClipPlayable[2];
        var roots = new GameObject[2];
        float[] len = new float[2];
        for (int k = 0; k < 2; k++)
        {
            GameObject root = boot.BuildPoseDummy(h, at + Vector3.right * (k == 0 ? -1.25f : 1.25f) * h.height * 0.6f);
            roots[k] = root;
            root.AddComponent<EquipmentVisuals>().ShowGear((int)h.style, null, null);
            Animator anim = root.GetComponentInChildren<Animator>();
            if (!anim) anim = root.transform.GetChild(0).GetChild(0).gameObject.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            AnimationClip clip = AnimLibrary.Get(f[2], AnimLibrary.IsSculptRig(root.transform));
            if (k == 1)
            {
                Avatar av = HumanRig.Build(anim.gameObject, out string rep);
                log.Add("human " + f[1] + ": " + rep);
                clip = null;
                foreach (string file in new[] { "Assets/ART/HumanAnims/UAL2_Human.fbx", "Assets/ART/HumanAnims/UAL1_Human.fbx" })
                    foreach (Object o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(file))
                        if (o is AnimationClip hc && !hc.name.StartsWith("__preview__") && hc.name.Substring(hc.name.LastIndexOf('|') + 1) == f[2]) clip = hc;
                if (av) { anim.avatar = av; anim.Rebind(); }
            }
            if (!clip) { log.Add("no clip " + f[2] + " side " + k); return; }
            graphs[k] = PlayableGraph.Create("GripVideo" + k);
            graphs[k].SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graphs[k], "Animation", anim);
            plays[k] = AnimationClipPlayable.Create(graphs[k], clip);
            plays[k].SetApplyFootIK(k == 1);
            output.SetSourcePlayable(plays[k]);
            len[k] = clip.length;
        }

        RenderTexture wide = new RenderTexture(960, 540, 24);
        wide.antiAliasing = 4;
        RenderTexture keepRt = cam.targetTexture;
        cam.targetTexture = wide;
        cam.fieldOfView = 21f;
        Vector3 mid = at + Vector3.up * (h.height * 0.5f);
        Transform tr = roots[0].transform;
        cam.transform.position = mid + tr.forward * 9.5f + tr.right * 2.2f + Vector3.up * 0.8f;
        cam.transform.rotation = Quaternion.LookRotation(mid - cam.transform.position, Vector3.up);
        int frames = Mathf.RoundToInt(seconds * 30f);
        Texture2D tex = new Texture2D(wide.width, wide.height, TextureFormat.RGB24, false);
        for (int i = 0; i < frames; i++)
        {
            float t = i / 30f;
            for (int k = 0; k < 2; k++) { plays[k].SetTime(t % len[k]); graphs[k].Evaluate(0f); }
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = wide;
            tex.ReadPixels(new Rect(0, 0, wide.width, wide.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, f[1] + "_" + f[2] + "_" + i.ToString("0000") + ".jpg"), tex.EncodeToJPG(88));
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
