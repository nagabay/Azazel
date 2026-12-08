using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Development aid: when StageTest/skindiag.txt appears (one model path per line), writes how well each model's skin
// holds together to StageTest/skindiag_out.txt: points that sit in the same place but follow different joints (a crack
// opens there when the body moves) and neighbouring points whose joints differ sharply (the surface tears there).
[InitializeOnLoad]
static class SkinDiag
{
    static double next;
    static SkinDiag() { EditorApplication.update += Tick; }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../StageTest"));
        string req = Path.Combine(dir, "skindiag.txt");
        if (!File.Exists(req)) return;
        string[] lines = File.ReadAllLines(req);
        File.Delete(req);
        var sb = new StringBuilder();
        foreach (string l in lines)
        {
            string p = l.Trim();
            if (p.Length == 0) continue;
            try { sb.Append(Report(p)); }
            catch (System.Exception e) { sb.AppendLine("ERROR " + p + " " + e); }
        }
        File.WriteAllText(Path.Combine(dir, "skindiag_out.txt"), sb.ToString());
    }

    public static string Report(string path)
    {
        var sb = new StringBuilder();
        GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!go) return "no model " + path + "\n";
        SkinnedMeshRenderer[] rs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var names = new Dictionary<string, int>();
        var pos = new List<Vector3>();
        var w = new List<Dictionary<int, float>>();
        var meshOf = new List<int>();
        var tris = new List<int>();
        int mi = 0;
        foreach (SkinnedMeshRenderer r in rs)
        {
            Mesh m = r.sharedMesh;
            if (!m) continue;
            int b0 = pos.Count;
            Vector3[] v = m.vertices;
            BoneWeight[] bw = m.boneWeights;
            int[] map = new int[r.bones.Length];
            for (int i = 0; i < map.Length; i++)
            {
                string n = r.bones[i] ? r.bones[i].name : "?";
                if (!names.TryGetValue(n, out map[i])) { map[i] = names.Count; names[n] = map[i]; }
            }
            Matrix4x4 toRoot = go.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            for (int i = 0; i < v.Length; i++)
            {
                pos.Add(toRoot.MultiplyPoint3x4(v[i]));
                var d = new Dictionary<int, float>();
                if (bw.Length > i)
                {
                    Put(d, map, bw[i].boneIndex0, bw[i].weight0); Put(d, map, bw[i].boneIndex1, bw[i].weight1);
                    Put(d, map, bw[i].boneIndex2, bw[i].weight2); Put(d, map, bw[i].boneIndex3, bw[i].weight3);
                }
                w.Add(d);
                meshOf.Add(mi);
            }
            foreach (int t in m.triangles) tris.Add(b0 + t);
            sb.AppendLine($"  mesh {m.name} verts {v.Length} tris {m.triangles.Length / 3} bones {r.bones.Length} readable {m.isReadable} quality {r.quality}");
            mi++;
        }

        Bounds bb = new Bounds(pos[0], Vector3.zero);
        foreach (Vector3 p in pos) bb.Encapsulate(p);
        float h = bb.size.y, eps = h * 1e-5f;
        // Points in the same place.
        var cell = new Dictionary<(int, int, int), List<int>>();
        int[] id = new int[pos.Count];
        int unique = 0, splitGroups = 0, splitAcross = 0;
        float worst = 0f;
        for (int i = 0; i < pos.Count; i++)
        {
            var k = (Mathf.RoundToInt(pos[i].x / eps), Mathf.RoundToInt(pos[i].y / eps), Mathf.RoundToInt(pos[i].z / eps));
            if (!cell.TryGetValue(k, out var list)) { list = new List<int>(); cell[k] = list; id[i] = unique++; }
            else id[i] = id[list[0]];
            list.Add(i);
        }
        foreach (var list in cell.Values)
        {
            if (list.Count < 2) continue;
            float d = 0f; bool across = false;
            for (int i = 1; i < list.Count; i++) { d = Mathf.Max(d, Diff(w[list[0]], w[list[i]])); across |= meshOf[list[i]] != meshOf[list[0]]; }
            if (d > 0.1f) { splitGroups++; if (across) splitAcross++; }
            worst = Mathf.Max(worst, d);
        }
        // Neighbours that follow different joints.
        int edges = 0, torn = 0, veryTorn = 0;
        var seen = new HashSet<long>();
        var tornBones = new Dictionary<string, int>();
        string[] nameOf = new string[names.Count];
        foreach (var kv in names) nameOf[kv.Value] = kv.Key;
        for (int t = 0; t < tris.Count; t += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = tris[t + e], b = tris[t + (e + 1) % 3];
                long key = id[a] < id[b] ? (long)id[a] << 32 | (uint)id[b] : (long)id[b] << 32 | (uint)id[a];
                if (!seen.Add(key)) continue;
                edges++;
                float d = Diff(w[a], w[b]);
                if (d > 0.6f) torn++;
                if (d > 1.2f)
                {
                    veryTorn++;
                    string k = Top(w[a], nameOf) + " | " + Top(w[b], nameOf);
                    tornBones.TryGetValue(k, out int c); tornBones[k] = c + 1;
                }
            }
        // Open borders: edges used by one triangle only (after joining points in the same place).
        var use = new Dictionary<long, int>();
        for (int t = 0; t < tris.Count; t += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = id[tris[t + e]], b = id[tris[t + (e + 1) % 3]];
                long key = a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
                use.TryGetValue(key, out int c); use[key] = c + 1;
            }
        int open = 0; foreach (int c in use.Values) if (c == 1) open++;

        // How wide the fold is at each hinge: the share of the lower part, by distance along the limb from the joint.
        string[][] hinges = { new[] { "upperarm_l", "lowerarm_l", "hand_l" }, new[] { "thigh_l", "calf_l", "foot_l" }, new[] { "lowerarm_l", "hand_l", "middle_01_l" },
                              new[] { "calf_l", "foot_l", "ball_l" }, new[] { "clavicle_l", "upperarm_l", "lowerarm_l" }, new[] { "pelvis", "thigh_l", "calf_l" }, new[] { "spine_03", "neck_01", "Head" } };
        var tf = new Dictionary<string, Transform>();
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) if (!tf.ContainsKey(t.name)) tf[t.name] = t;
        foreach (string[] hg in hinges)
        {
            if (!tf.ContainsKey(hg[0]) || !tf.ContainsKey(hg[1]) || !tf.ContainsKey(hg[2]) || !names.ContainsKey(hg[0]) || !names.ContainsKey(hg[1])) continue;
            Vector3 J = go.transform.InverseTransformPoint(tf[hg[1]].position), E = go.transform.InverseTransformPoint(tf[hg[2]].position);
            Vector3 P0 = go.transform.InverseTransformPoint(tf[hg[0]].position);
            Vector3 axis = (E - J).normalized;
            int ia = names[hg[0]], ib = names[hg[1]];
            const int NB = 13; float step = 0.02f * h / 2f;   // bins of about 2 cm on a 2 m body
            float[] sum = new float[NB], rad = new float[NB]; int[] cnt = new int[NB];
            for (int i = 0; i < pos.Count; i++)
            {
                w[i].TryGetValue(ia, out float wa); w[i].TryGetValue(ib, out float wb);
                if (wa + wb < 0.6f) continue;
                Vector3 d = pos[i] - J;
                float along = Vector3.Dot(d, axis);
                int bin = Mathf.RoundToInt(along / step) + NB / 2;
                if (bin < 0 || bin >= NB) continue;
                sum[bin] += wb / (wa + wb); rad[bin] += (d - axis * along).magnitude; cnt[bin]++;
            }
            var line = new StringBuilder($"    fold {hg[0]}>{hg[1]} (upper {(J - P0).magnitude:0.00} m, lower {(E - J).magnitude:0.00} m, step {step * 100f:0.0} cm): ");
            for (int b = 0; b < NB; b++) line.Append(cnt[b] == 0 ? " --" : $" {sum[b] / cnt[b]:0.00}");
            float r = 0f; int rc = 0; for (int b = NB / 2 - 1; b <= NB / 2 + 1; b++) { r += rad[b]; rc += cnt[b]; }
            line.Append($"  radius {(rc > 0 ? r / rc : 0f) * 100f:0.0} cm");
            sb.AppendLine(line.ToString());
        }

        sb.Insert(0, $"{path}: height {h:0.00} verts {pos.Count} places {unique} | same place, different joints: {splitGroups} (between parts {splitAcross}, worst {worst:0.00}) | edges {edges} torn>0.6 {torn} torn>1.2 {veryTorn} | open edges {open}\n");
        var top = new List<KeyValuePair<string, int>>(tornBones);
        top.Sort((x, y) => y.Value.CompareTo(x.Value));
        for (int i = 0; i < Mathf.Min(12, top.Count); i++) sb.AppendLine($"    torn {top[i].Value}: {top[i].Key}");
        return sb.ToString();
    }

    static void Put(Dictionary<int, float> d, int[] map, int bone, float weight)
    {
        if (weight <= 0f || bone < 0 || bone >= map.Length) return;
        d.TryGetValue(map[bone], out float c); d[map[bone]] = c + weight;
    }

    static float Diff(Dictionary<int, float> a, Dictionary<int, float> b)
    {
        float d = 0f;
        foreach (var kv in a) { b.TryGetValue(kv.Key, out float o); d += Mathf.Abs(kv.Value - o); }
        foreach (var kv in b) if (!a.ContainsKey(kv.Key)) d += kv.Value;
        return d;
    }

    static string Top(Dictionary<int, float> a, string[] nameOf)
    {
        int best = -1; float bw = 0f;
        foreach (var kv in a) if (kv.Value > bw) { bw = kv.Value; best = kv.Key; }
        return best < 0 ? "none" : nameOf[best];
    }
}
