using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Mends the skin of the sculpted characters as they are imported, so their surface no longer tears when they move.
// The sculpts come out of the modelling pass with two faults:
//   1. Points that sit in the same place (the two sides of a texture seam, the border between two gear parts) follow
//      different joints, so a crack opens between them as soon as the body bends. Every such group gets one shared answer.
//   2. Here and there a point follows a completely different joint from its neighbours, so one triangle is pulled out of
//      the surface like a shard. Those points are blended with their neighbours.
// Nothing about the shape, the textures or the skeleton changes: only which joints each point follows.
class SkinMend : AssetPostprocessor
{
    static readonly string[] Folders = { "Assets/ART/Heroes/", "Assets/ART/Enemies/", "Assets/ART/Cult/", "Assets/ART/NPCs/", "Assets/ART/Townsfolk/", "Assets/ART/Story/" };

    public override uint GetVersion() => 3;

    void OnPostprocessModel(GameObject root)
    {
        bool ours = false;
        foreach (string f in Folders) ours |= assetPath.StartsWith(f);
        if (!ours) return;
        SkinnedMeshRenderer[] rs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (rs.Length == 0) return;
        try { Mend(rs, root.transform); }
        catch (System.Exception e) { Debug.LogWarning("[Azazel] SkinMend skipped " + assetPath + ": " + e.Message); }
    }

    const int Top = 4;

    static void Mend(SkinnedMeshRenderer[] rs, Transform root)
    {
        // Every point of every part, in one list, with its joints by name (the parts may number their joints differently).
        var jointId = new Dictionary<string, int>();
        var pos = new List<Vector3>();
        var w = new List<Dictionary<int, float>>();
        var tris = new List<int>();
        var first = new List<int>();
        foreach (SkinnedMeshRenderer r in rs)
        {
            Mesh m = r.sharedMesh;
            first.Add(pos.Count);
            if (!m) continue;
            int b0 = pos.Count;
            Vector3[] v = m.vertices;
            BoneWeight[] bw = m.boneWeights;
            if (bw.Length != v.Length) { for (int i = 0; i < v.Length; i++) { pos.Add(v[i]); w.Add(new Dictionary<int, float>()); } continue; }
            int[] map = new int[r.bones.Length];
            for (int i = 0; i < map.Length; i++)
            {
                string n = r.bones[i] ? r.bones[i].name : "?" + i;
                if (!jointId.TryGetValue(n, out map[i])) { map[i] = jointId.Count; jointId[n] = map[i]; }
            }
            Matrix4x4 toRoot = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
            for (int i = 0; i < v.Length; i++)
            {
                pos.Add(toRoot.MultiplyPoint3x4(v[i]));
                var d = new Dictionary<int, float>(4);
                Put(d, map, bw[i].boneIndex0, bw[i].weight0); Put(d, map, bw[i].boneIndex1, bw[i].weight1);
                Put(d, map, bw[i].boneIndex2, bw[i].weight2); Put(d, map, bw[i].boneIndex3, bw[i].weight3);
                w.Add(d);
            }
            foreach (int t in m.triangles) tris.Add(b0 + t);
        }
        if (pos.Count == 0) return;

        // 1. Points in the same place become one "place".
        Bounds bb = new Bounds(pos[0], Vector3.zero);
        foreach (Vector3 p in pos) bb.Encapsulate(p);
        float eps = Mathf.Max(bb.size.y, 0.01f) * 1e-4f;
        int[] parent = new int[pos.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        var grid = new Dictionary<(int, int, int), List<int>>();
        for (int i = 0; i < pos.Count; i++)
        {
            int cx = Mathf.FloorToInt(pos[i].x / eps), cy = Mathf.FloorToInt(pos[i].y / eps), cz = Mathf.FloorToInt(pos[i].z / eps);
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                if (grid.TryGetValue((cx + x, cy + y, cz + z), out var near))
                    foreach (int j in near) if ((pos[j] - pos[i]).sqrMagnitude <= eps * eps) Union(parent, i, j);
            if (!grid.TryGetValue((cx, cy, cz), out var here)) { here = new List<int>(); grid[(cx, cy, cz)] = here; }
            here.Add(i);
        }
        int[] place = new int[pos.Count];
        var placeOf = new Dictionary<int, int>();
        for (int i = 0; i < pos.Count; i++)
        {
            int r = Find(parent, i);
            if (!placeOf.TryGetValue(r, out place[i])) { place[i] = placeOf.Count; placeOf[r] = place[i]; }
        }
        int places = placeOf.Count;
        var pw = new Dictionary<int, float>[places];
        int[] members = new int[places];
        for (int i = 0; i < pos.Count; i++)
        {
            if (pw[place[i]] == null) pw[place[i]] = new Dictionary<int, float>(4);
            foreach (var kv in w[i]) Add(pw[place[i]], kv.Key, kv.Value);
            members[place[i]]++;
        }
        for (int p = 0; p < places; p++) Normalise(pw[p]);

        // 2. Places that disagree sharply with a neighbour are blended with their neighbours, a few rounds.
        var nb = new HashSet<int>[places];
        for (int t = 0; t + 2 < tris.Count; t += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = place[tris[t + e]], b = place[tris[t + (e + 1) % 3]];
                if (a == b) continue;
                (nb[a] ??= new HashSet<int>()).Add(b);
                (nb[b] ??= new HashSet<int>()).Add(a);
            }
        for (int round = 0; round < 4; round++)
        {
            var fix = new List<int>();
            for (int p = 0; p < places; p++)
            {
                if (nb[p] == null) continue;
                foreach (int q in nb[p]) if (Diff(pw[p], pw[q]) > 0.6f) { fix.Add(p); break; }
            }
            if (fix.Count == 0) break;
            var next = new Dictionary<int, float>[fix.Count];
            for (int i = 0; i < fix.Count; i++)
            {
                int p = fix[i];
                var d = new Dictionary<int, float>(8);
                foreach (var kv in pw[p]) Add(d, kv.Key, kv.Value * 0.5f);
                float share = 0.5f / nb[p].Count;
                foreach (int q in nb[p]) foreach (var kv in pw[q]) Add(d, kv.Key, kv.Value * share);
                next[i] = d;
            }
            for (int i = 0; i < fix.Count; i++) { pw[fix[i]] = next[i]; Normalise(pw[fix[i]]); }
        }

        // Write every part back: each point takes the answer of its place, strongest four joints.
        for (int ri = 0; ri < rs.Length; ri++)
        {
            SkinnedMeshRenderer r = rs[ri];
            Mesh m = r.sharedMesh;
            if (!m || m.boneWeights.Length != m.vertexCount) continue;
            var back = new Dictionary<int, int>();
            for (int i = 0; i < r.bones.Length; i++)
            {
                string n = r.bones[i] ? r.bones[i].name : "?" + i;
                if (jointId.TryGetValue(n, out int id) && !back.ContainsKey(id)) back[id] = i;
            }
            BoneWeight[] bw = m.boneWeights;
            var best = new List<KeyValuePair<int, float>>(8);
            for (int i = 0; i < bw.Length; i++)
            {
                best.Clear();
                foreach (var kv in pw[place[first[ri] + i]]) if (back.ContainsKey(kv.Key)) best.Add(kv);
                if (best.Count == 0) continue;
                best.Sort((x, y) => y.Value.CompareTo(x.Value));
                float sum = 0f;
                for (int k = 0; k < Mathf.Min(Top, best.Count); k++) sum += best[k].Value;
                if (sum <= 0f) continue;
                BoneWeight o = new BoneWeight();
                o.boneIndex0 = back[best[0].Key]; o.weight0 = best[0].Value / sum;
                if (best.Count > 1) { o.boneIndex1 = back[best[1].Key]; o.weight1 = best[1].Value / sum; }
                if (best.Count > 2) { o.boneIndex2 = back[best[2].Key]; o.weight2 = best[2].Value / sum; }
                if (best.Count > 3) { o.boneIndex3 = back[best[3].Key]; o.weight3 = best[3].Value / sum; }
                bw[i] = o;
            }
            m.boneWeights = bw;
        }
    }

    static int Find(int[] p, int i) { while (p[i] != i) { p[i] = p[p[i]]; i = p[i]; } return i; }
    static void Union(int[] p, int a, int b) { a = Find(p, a); b = Find(p, b); if (a != b) p[a] = b; }

    static void Put(Dictionary<int, float> d, int[] map, int bone, float weight)
    {
        if (weight <= 0f || bone < 0 || bone >= map.Length) return;
        Add(d, map[bone], weight);
    }

    static void Add(Dictionary<int, float> d, int k, float v) { d.TryGetValue(k, out float c); d[k] = c + v; }

    static void Normalise(Dictionary<int, float> d)
    {
        if (d == null) return;
        float s = 0f;
        foreach (float v in d.Values) s += v;
        if (s <= 0f) return;
        var keys = new List<int>(d.Keys);
        foreach (int k in keys) d[k] /= s;
    }

    static float Diff(Dictionary<int, float> a, Dictionary<int, float> b)
    {
        float d = 0f;
        foreach (var kv in a) { b.TryGetValue(kv.Key, out float o); d += Mathf.Abs(kv.Value - o); }
        foreach (var kv in b) if (!a.ContainsKey(kv.Key)) d += kv.Value;
        return d;
    }
}
