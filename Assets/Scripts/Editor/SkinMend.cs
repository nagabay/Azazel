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

    public override uint GetVersion() => 6;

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
    const bool RebuildFingers = false;

    static void Mend(SkinnedMeshRenderer[] rs, Transform root)
    {
        // Every point of every part, in one list, with its joints by name (the parts may number their joints differently).
        var jointId = new Dictionary<string, int>();
        var jointAt = new Dictionary<int, Transform>();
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
                if (!jointId.TryGetValue(n, out map[i])) { map[i] = jointId.Count; jointId[n] = map[i]; if (r.bones[i]) jointAt[map[i]] = r.bones[i]; }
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

        var placePos = new Vector3[places];
        for (int i = 0; i < pos.Count; i++) placePos[place[i]] = pos[i];
        if (RebuildFingers) Fingers(pw, placePos, nb, jointId, jointAt, root);
        Hinges(pw, jointId, jointAt);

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

    // 3. Hands. In the sculpts a point on one finger often follows a joint of another finger, or the wrong knuckle of its
    //    own, which throws spikes out of a closing fist. How much of a point belongs to the fingers at all is kept (evened
    //    out with its neighbours); which finger and which knuckle is decided again from where the point actually sits.
    static void Fingers(Dictionary<int, float>[] pw, Vector3[] at, HashSet<int>[] nb, Dictionary<string, int> jointId, Dictionary<int, Transform> jointAt, Transform root)
    {
        foreach (string side in new[] { "_l", "_r" })
        {
            var chains = new List<List<int>>();
            var isFinger = new HashSet<int>();
            foreach (string f in new[] { "thumb", "index", "middle", "ring", "pinky" })
            {
                var c = new List<int>();
                foreach (string seg in new[] { "_01", "_02", "_03" })
                    if (jointId.TryGetValue(f + seg + side, out int id) && jointAt.ContainsKey(id)) c.Add(id);
                if (c.Count < 2) continue;
                chains.Add(c);
                foreach (int id in c) isFinger.Add(id);
                if (jointId.TryGetValue(f + "_04_leaf" + side, out int leaf)) isFinger.Add(leaf);
            }
            if (chains.Count < 2 || !jointId.TryGetValue("hand" + side, out int hand)) continue;
            var a = new List<Vector3[]>();
            foreach (var c in chains)
            {
                var pts = new Vector3[c.Count + 1];
                for (int i = 0; i < c.Count; i++) pts[i] = root.InverseTransformPoint(jointAt[c[i]].position);
                Transform last = jointAt[c[c.Count - 1]];
                pts[c.Count] = last.childCount > 0 ? root.InverseTransformPoint(last.GetChild(0).position) : pts[c.Count - 1] + (pts[c.Count - 1] - pts[c.Count - 2]) * 0.8f;
                a.Add(pts);
            }

            var share = new Dictionary<int, float>();      // place -> how much of it the fingers hold
            for (int p = 0; p < pw.Length; p++)
            {
                if (pw[p] == null) continue;
                float f = 0f;
                foreach (var kv in pw[p]) if (isFinger.Contains(kv.Key)) f += kv.Value;
                if (f > 0f) share[p] = f;
            }
            for (int round = 0; round < 3; round++)
            {
                var next = new Dictionary<int, float>(share.Count);
                foreach (var kv in share)
                {
                    if (nb[kv.Key] == null || nb[kv.Key].Count == 0) { next[kv.Key] = kv.Value; continue; }
                    float sum = 0f;
                    foreach (int q in nb[kv.Key]) { share.TryGetValue(q, out float o); sum += o; }
                    next[kv.Key] = 0.5f * kv.Value + 0.5f * sum / nb[kv.Key].Count;
                }
                share = next;
            }

            var keys = new List<int>(8);
            foreach (var kv in share)
            {
                int p = kv.Key;
                float f = Mathf.Clamp01(kv.Value), old = 0f;
                keys.Clear(); keys.AddRange(pw[p].Keys);
                foreach (int k in keys) if (isFinger.Contains(k)) { old += pw[p][k]; pw[p].Remove(k); }
                // The rest of the point (hand, forearm) makes room for the new finger share.
                float rest = 0f;
                foreach (float v in pw[p].Values) rest += v;
                if (rest > 1e-5f) { keys.Clear(); keys.AddRange(pw[p].Keys); foreach (int k in keys) pw[p][k] *= (1f - f) / rest; }
                else Add(pw[p], hand, 1f - f);
                if (f <= 0.001f) continue;

                int best = 0, seg = 0; float bestD = float.MaxValue, u = 0f;
                for (int c = 0; c < chains.Count; c++)
                    for (int sgm = 0; sgm + 1 < a[c].Length; sgm++)
                    {
                        Vector3 ab = a[c][sgm + 1] - a[c][sgm];
                        float t = ab.sqrMagnitude > 1e-12f ? Mathf.Clamp01(Vector3.Dot(at[p] - a[c][sgm], ab) / ab.sqrMagnitude) : 0f;
                        float d = (at[p] - (a[c][sgm] + ab * t)).magnitude;
                        if (d < bestD) { bestD = d; best = c; seg = sgm; u = t; }
                    }
                float len = (a[best][seg + 1] - a[best][seg]).magnitude;
                float own = 1f; int other = -1;
                if (seg > 0)
                {
                    float hw = 0.3f * Mathf.Min(len, (a[best][seg] - a[best][seg - 1]).magnitude);
                    if (u * len < hw) { own = Mathf.SmoothStep(0.5f, 1f, u * len / hw); other = seg - 1; }
                }
                if (other < 0 && seg + 1 < chains[best].Count)
                {
                    float hw = 0.3f * Mathf.Min(len, (a[best][seg + 2] - a[best][seg + 1]).magnitude);
                    if ((1f - u) * len < hw) { own = Mathf.SmoothStep(0.5f, 1f, (1f - u) * len / hw); other = seg + 1; }
                }
                Add(pw[p], chains[best][seg], f * own);
                if (other >= 0) Add(pw[p], chains[best][other], f * (1f - own));
                Normalise(pw[p]);
            }
        }
    }

    static float ToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 1e-12f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return (p - (a + ab * t)).magnitude;
    }

    // 4. Elbows, knees, wrists, ankles and knuckles fold like hinges. The sculpts spread each of these folds over the whole
    //    limb, so a bent arm curved like a hose. Where a point is shared between the two sides of a hinge, the share is made
    //    more decided: the fold narrows to about the thickness of the limb and the joint reads as a joint.
    static void Hinges(Dictionary<int, float>[] pw, Dictionary<string, int> jointId, Dictionary<int, Transform> jointAt)
    {
        var power = new Dictionary<int, float>();        // by the lower joint of the hinge
        var upper = new Dictionary<int, int>();
        foreach (var kv in jointId)
        {
            string n = kv.Key.ToLower();
            float pwr = n.StartsWith("lowerarm_") || n.StartsWith("calf_") ? 3.2f
                : n.StartsWith("hand_") || n.StartsWith("foot_") || n.StartsWith("ball_") ? 2.6f
                : n == "head" || n.StartsWith("neck_") ? 1.6f : 0f;
            if (pwr <= 0f || !jointAt.TryGetValue(kv.Value, out Transform t) || !t.parent) continue;
            if (!jointId.TryGetValue(t.parent.name, out int up)) continue;
            power[kv.Value] = pwr; upper[kv.Value] = up;
        }
        var keys = new List<int>(8);
        for (int p = 0; p < pw.Length; p++)
        {
            var d = pw[p];
            if (d == null || d.Count < 2) continue;
            int a = -1, b = -1; float wa = 0f, wb = 0f;
            foreach (var kv in d)
            {
                if (kv.Value > wa) { b = a; wb = wa; a = kv.Key; wa = kv.Value; }
                else if (kv.Value > wb) { b = kv.Key; wb = kv.Value; }
            }
            if (b < 0) continue;
            float pwr = upper.TryGetValue(a, out int ua) && ua == b ? power[a] : upper.TryGetValue(b, out int ub) && ub == a ? power[b] : 0f;
            if (pwr <= 0f) continue;
            keys.Clear(); keys.AddRange(d.Keys);
            foreach (int k in keys) d[k] = Mathf.Pow(d[k], pwr);
            Normalise(d);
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
