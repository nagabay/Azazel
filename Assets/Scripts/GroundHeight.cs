using System.Collections.Generic;
using UnityEngine;

// The ground is not flat: every stage rolls in its own way (city streets up and down a hill, the long swells of the farmland,
// dunes in the desert, steep hills in the valley). The stage plan is still drawn flat; this height is added afterwards:
//  - to every vertex of the ground meshes (QuadBatch drapes them as they are built),
//  - to everything standing on the stage (Drape moves each piece up or down to the ground under it),
//  - to the ground collider (one height mesh), so bodies walk up and down the slopes.
// Water, lava and pits stay level; so do the start, the exit and the buildings you can walk into (flat zones).
public static class GroundHeight
{
    public static bool On { get; private set; }
    const int N = StageGrid.N;          // cells across
    const float S = StageGrid.S, Half = StageGrid.Half;
    static float[] h;                   // (N+1) x (N+1) heights at the cell corners
    static float lowest, highest;
    public static float Lowest => lowest;

    public static void Clear() { On = false; h = null; lowest = highest = 0f; Collecting = true; pending.Clear(); }

    // Meshes drawn on the stage before its height was known (parking bays and the like): draped as soon as it is.
    public static bool Collecting;
    struct Pending { public GameObject g; public List<Vector3> v; public List<int> t; public bool uv; }
    static readonly List<Pending> pending = new List<Pending>();
    public static void Later(GameObject g, List<Vector3> v, List<int> t, bool planarUV) =>
        pending.Add(new Pending { g = g, v = new List<Vector3>(v), t = new List<int>(t), uv = planarUV });

    static void DrapePending()
    {
        foreach (Pending p in pending)
        {
            if (!p.g) continue;
            MeshFilter mf = p.g.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) continue;
            Drape(p.v, p.t);
            Mesh m = mf.sharedMesh;
            m.Clear();
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(p.v);
            if (p.uv)
            {
                var uv = new List<Vector2>(p.v.Count);
                foreach (Vector3 q in p.v) uv.Add(new Vector2((q.x + Half) / (Half * 2f), (q.z + Half) / (Half * 2f)));
                m.SetUVs(0, uv);
            }
            m.SetTriangles(p.t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            if (!p.g.GetComponent<Draped>()) p.g.AddComponent<Draped>();
            MeshCollider mc = p.g.GetComponent<MeshCollider>();
            if (mc) { mc.sharedMesh = null; mc.sharedMesh = m; }
        }
        pending.Clear();
        Collecting = false;
    }

    // Height at a point; 0 outside the stage (the town, the showcase).
    public static float Y(float x, float z)
    {
        if (!On || h == null) return 0f;
        float fx = (x + Half) / S, fz = (z + Half) / S;
        if (fx < 0f || fz < 0f || fx > N || fz > N) return 0f;
        int x0 = Mathf.Min((int)fx, N - 1), z0 = Mathf.Min((int)fz, N - 1);
        float tx = fx - x0, tz = fz - z0;
        int i = z0 * (N + 1) + x0;
        float a = h[i], b = h[i + 1], c = h[i + N + 1], d = h[i + N + 2];
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
    }

    public static float Y(Vector3 p) => Y(p.x, p.z);

    // The same point, put on the ground (plus 'above').
    public static Vector3 At(Vector3 p, float above = 0f) => new Vector3(p.x, Y(p.x, p.z) + above, p.z);

    // How each region rolls: height of the swells (m), their length (m), and what kind of shape they make.
    struct Shape { public float amp, wave, dune, ridgeDir; }
    static Shape For(int act)
    {
        switch (act)
        {
            case 0: return new Shape { amp = 3.6f, wave = 52f };            // the city: streets that climb and drop like a hilly downtown
            case 1: return new Shape { amp = 3.4f, wave = 46f };            // the suburbs: rolling lawns
            case 2: return new Shape { amp = 3.0f, wave = 70f };            // the heartland: long swells
            case 3: return new Shape { amp = 1.6f, wave = 38f };            // the south: low and wet
            case 4: return new Shape { amp = 2.2f, wave = 70f, dune = 5.5f, ridgeDir = 35f };   // the desert: dunes
            case 5: return new Shape { amp = 6f, wave = 60f };              // the valley: real hills
            default: return new Shape { amp = 1.2f, wave = 55f };           // the casino strip
        }
    }

    // Builds the height of the stage from its plan. flat: areas that must stay level (centre, radius).
    public static void Build(StageGrid grid, int act, int seed, List<Vector4> flat)
    {
        Shape sh = For(act);
        var rnd = new System.Random(seed);
        float ox = (float)rnd.NextDouble() * 1000f, oz = (float)rnd.NextDouble() * 1000f;
        float ox2 = (float)rnd.NextDouble() * 1000f, oz2 = (float)rnd.NextDouble() * 1000f;

        // How much of the height each cell may take: none on water and lava and in pits, none in the flat zones,
        // and a soft blend in between so the shores and the edges of the flat places are gentle.
        var mask = new float[N * N];
        for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                Cell c = grid.cells[z * N + x];
                mask[z * N + x] = c == Cell.Water || c == Cell.Lava || c == Cell.Shallow || c == Cell.Pit ? 0f : 1f;
            }
        foreach (Vector4 f in flat)
        {
            float r = f.w + 2f;
            int cx0 = StageGrid.C(f.x - r), cx1 = StageGrid.C(f.x + r), cz0 = StageGrid.C(f.z - r), cz1 = StageGrid.C(f.z + r);
            for (int z = cz0; z <= cz1; z++)
                for (int x = cx0; x <= cx1; x++)
                {
                    Vector3 c = StageGrid.Center(x, z);
                    if ((c.x - f.x) * (c.x - f.x) + (c.z - f.z) * (c.z - f.z) <= r * r) mask[z * N + x] = 0f;
                }
        }
        // Shrink the zero areas outward by blurring the mask a few times (each pass widens the soft edge by one cell).
        var tmp = new float[N * N];
        for (int pass = 0; pass < 5; pass++)
        {
            for (int z = 0; z < N; z++)
                for (int x = 0; x < N; x++)
                {
                    float m = mask[z * N + x];
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = x + dx, zz = z + dz;
                            if (xx < 0 || zz < 0 || xx >= N || zz >= N) continue;
                            m = Mathf.Min(m, Mathf.Lerp(mask[zz * N + xx], 1f, 0.45f));
                        }
                    tmp[z * N + x] = m;
                }
            System.Array.Copy(tmp, mask, mask.Length);
        }

        h = new float[(N + 1) * (N + 1)];
        lowest = float.MaxValue; highest = float.MinValue;
        Quaternion ridge = Quaternion.Euler(0f, sh.ridgeDir, 0f);
        for (int z = 0; z <= N; z++)
            for (int x = 0; x <= N; x++)
            {
                float wx = -Half + x * S, wz = -Half + z * S;
                // Two octaves of smooth noise, the second at half the size and a third of the height.
                float n = (Mathf.PerlinNoise(ox + wx / sh.wave, oz + wz / sh.wave) - 0.5f) * 2f;
                n += (Mathf.PerlinNoise(ox2 + wx / (sh.wave * 0.5f), oz2 + wz / (sh.wave * 0.5f)) - 0.5f) * 0.66f;
                float y = n * sh.amp;
                if (sh.dune > 0f)
                {
                    // Dunes: long crests across the wind, sharp on top, stretched along one direction.
                    Vector3 r = ridge * new Vector3(wx, 0f, wz);
                    float d = Mathf.PerlinNoise(ox2 + r.x / 38f, oz2 + r.z / 110f);
                    float crest = 1f - Mathf.Abs(d * 2f - 1f);
                    y += (crest * crest - 0.35f) * sh.dune;
                }
                // The corner takes the smallest mask of the four cells around it.
                float m = 1f;
                for (int dz = -1; dz <= 0; dz++)
                    for (int dx = -1; dx <= 0; dx++)
                    {
                        int cx = Mathf.Clamp(x + dx, 0, N - 1), cz = Mathf.Clamp(z + dz, 0, N - 1);
                        m = Mathf.Min(m, mask[cz * N + cx]);
                    }
                m = m * m * (3f - 2f * m);
                y *= m;
                h[z * (N + 1) + x] = y;
                lowest = Mathf.Min(lowest, y);
                highest = Mathf.Max(highest, y);
            }
        On = true;
        DrapePending();
    }

    // ---- Draping meshes ----

    // Adds the height to a list of quads (four corners each), cutting each quad into pieces no longer than one cell first,
    // so a long strip of road bends over the hills instead of cutting through them.
    public static void Drape(List<Vector3> verts, List<int> tris)
    {
        if (!On) return;
        var nv = new List<Vector3>(verts.Count * 2);
        var nt = new List<int>(tris.Count * 2);
        for (int q = 0; q + 3 < verts.Count; q += 4)
        {
            Vector3 a = verts[q], b = verts[q + 1], c = verts[q + 2], d = verts[q + 3];
            bool outside = Out(a) && Out(b) && Out(c) && Out(d);
            if (FlatLen(a, b) > 450f || FlatLen(b, c) > 450f || outside)
            {
                // The far ground beyond the stage, and anything outside it, stays as it is.
                int s0 = nv.Count;
                nv.Add(a); nv.Add(b); nv.Add(c); nv.Add(d);
                nt.Add(s0); nt.Add(s0 + 1); nt.Add(s0 + 2); nt.Add(s0); nt.Add(s0 + 2); nt.Add(s0 + 3);
                continue;
            }
            int nu = Mathf.Clamp(Mathf.CeilToInt(FlatLen(a, b) / S), 1, 220);
            int nw = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(FlatLen(b, c), FlatLen(a, d)) / S), 1, 220);
            nu = Mathf.Max(nu, Mathf.Clamp(Mathf.CeilToInt(FlatLen(d, c) / S), 1, 220));
            int start = nv.Count;
            for (int j = 0; j <= nw; j++)
            {
                float t = (float)j / nw;
                Vector3 l = Vector3.Lerp(a, d, t), r = Vector3.Lerp(b, c, t);
                for (int i = 0; i <= nu; i++)
                {
                    Vector3 p = Vector3.Lerp(l, r, (float)i / nu);
                    p.y += Y(p.x, p.z);
                    nv.Add(p);
                }
            }
            for (int j = 0; j < nw; j++)
                for (int i = 0; i < nu; i++)
                {
                    int p0 = start + j * (nu + 1) + i, p1 = p0 + 1, p3 = p0 + nu + 1, p2 = p3 + 1;
                    // a=p0 b=p1 c=p2 d=p3 in the original winding (a, b, c) (a, c, d)
                    nt.Add(p0); nt.Add(p1); nt.Add(p2);
                    nt.Add(p0); nt.Add(p2); nt.Add(p3);
                }
        }
        verts.Clear(); verts.AddRange(nv);
        tris.Clear(); tris.AddRange(nt);
    }

    static bool Out(Vector3 v) => Mathf.Abs(v.x) > Half || Mathf.Abs(v.z) > Half;
    static float FlatLen(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    // The ground the bodies walk on: one mesh of the whole height field.
    public static void BuildCollider(Transform parent)
    {
        if (!On) return;
        var v = new Vector3[(N + 1) * (N + 1)];
        for (int z = 0; z <= N; z++)
            for (int x = 0; x <= N; x++)
                v[z * (N + 1) + x] = new Vector3(-Half + x * S, h[z * (N + 1) + x], -Half + z * S);
        var t = new int[N * N * 6];
        int k = 0;
        for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                int i = z * (N + 1) + x;
                t[k++] = i; t[k++] = i + N + 1; t[k++] = i + N + 2;
                t[k++] = i; t[k++] = i + N + 2; t[k++] = i + 1;
            }
        Mesh m = new Mesh { name = "Ground Height", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices = v;
        m.triangles = t;
        m.RecalculateBounds();
        StageGrid.Owned.Add(m);
        GameObject g = new GameObject("Ground Height");
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshCollider>().sharedMesh = m;
    }

    // ---- Putting things on the ground ----

    // Everything on the stage that was placed for flat ground goes up or down to the ground under it. A big piece is set
    // on the lowest point under its footprint, so it sinks a little into the slope instead of floating over it.
    public static void PlaceAll(Transform world)
    {
        if (!On || !world) return;
        var kids = new List<Transform>();
        foreach (Transform t in world) kids.Add(t);
        foreach (Transform t in kids)
        {
            if (!t || t.GetComponent<Draped>() || t.name == "Terrain") continue;
            Place(t);
        }
    }

    public static void Place(Transform t)
    {
        if (!On || !t || t.GetComponent<Draped>()) return;
        Vector3 p = t.position;
        Bounds b = default;
        bool any = false;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
        {
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        Vector3 c = any ? b.center : p;
        float y = Y(c.x, c.z);
        float size = any ? Mathf.Max(b.size.x, b.size.z) : 0f;
        Vector4 footing = Vector4.zero;        // bottom, top, width, depth (world)
        string nm = t.name;
        if (nm == "Oak" || nm == "Cypress" || nm == "DeadTree" || nm == "Palm" || nm == "Cactus" || nm == "Tree" || nm == "Dead Tree")
        {
            // Plants grow straight up whatever the slope: the foot of the trunk is set a little into the ground.
            t.position = p + Vector3.up * (Y(p.x, p.z) - 0.12f);
            t.gameObject.AddComponent<Draped>();
            return;
        }
        if (any && size > 2.5f)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i <= 4; i++)
                for (int j = 0; j <= 4; j++)
                {
                    float g = Y(Mathf.Lerp(b.min.x, b.max.x, i / 4f), Mathf.Lerp(b.min.z, b.max.z, j / 4f));
                    lo = Mathf.Min(lo, g); hi = Mathf.Max(hi, g);
                }
            if (IsBuilding(t, b))
            {
                // A building on a slope stands level on the high side, on a stone footing that goes down to the low side,
                // the way real buildings on a hill do. Nothing of it is swallowed by the ground.
                y = hi;
                if (hi - lo > 0.08f) footing = new Vector4(lo - 0.4f, hi + 0.03f, b.size.x + 0.3f, b.size.z + 0.3f);
            }
            else if (size < 9f)
            {
                // A car, a bench, a crate: it sits on the slope, tilted with it.
                Vector3 n = Normal(c.x, c.z, Mathf.Max(1f, size * 0.4f));
                t.rotation = Quaternion.FromToRotation(Vector3.up, n) * t.rotation;
                y = Y(c.x, c.z);
            }
            else y = Mathf.Lerp(lo, hi, 0.6f);
        }
        t.position = p + Vector3.up * y;
        if (footing.z > 0f)
        {
            GameObject foot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(foot.GetComponent<Collider>());
            foot.name = "Footing";
            foot.transform.position = new Vector3(c.x, (footing.x + footing.y) * 0.5f, c.z);
            foot.transform.localScale = new Vector3(footing.z, footing.y - footing.x, footing.w);
            Material m = foot.GetComponent<Renderer>().material;
            m.color = new Color(0.36f, 0.34f, 0.32f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
            foot.transform.SetParent(t, true);
        }
        t.gameObject.AddComponent<Draped>();
    }

    // Big, solid and boxy, standing on the ground: a building (not a bridge, a crane, a pipe run or a sign).
    static bool IsBuilding(Transform t, Bounds b)
    {
        string n = t.name.ToLower();
        foreach (string skip in new[] { "overpass", "crane", "scaffold", "pipe", "bridge", "billboard", "floors", "fence", "power", "rail", "tree", "rock", "water", "crop", "field", "ring" })
            if (n.Contains(skip)) return false;
        if (b.size.y < 2.5f || b.size.x < 3f || b.size.z < 3f) return false;
        return t.GetComponentInChildren<Collider>(true) != null;
    }

    // Which way the ground faces at a point (measured over 'span' metres).
    public static Vector3 Normal(float x, float z, float span = 1f)
    {
        float dx = Y(x + span, z) - Y(x - span, z), dz = Y(x, z + span) - Y(x, z - span);
        return new Vector3(-dx, 2f * span, -dz).normalized;
    }

    // Where a ray from the camera meets the ground (for clicks on the ground).
    public static bool Raycast(Ray ray, out Vector3 point)
    {
        point = Vector3.zero;
        if (!On)
        {
            Plane flatGround = new Plane(Vector3.up, new Vector3(0f, 0.1f, 0f));
            if (!flatGround.Raycast(ray, out float d)) return false;
            point = ray.GetPoint(d);
            return true;
        }
        float prev = 0f;
        float prevGap = ray.origin.y - Y(ray.origin.x, ray.origin.z);
        for (float t = 0.5f; t < 400f; t += 0.5f)
        {
            Vector3 p = ray.GetPoint(t);
            float gap = p.y - Y(p.x, p.z) - 0.1f;
            if (gap <= 0f)
            {
                float f = prevGap / Mathf.Max(0.0001f, prevGap - gap);
                point = ray.GetPoint(Mathf.Lerp(prev, t, f));
                point.y = Y(point.x, point.z);
                return true;
            }
            prev = t;
            prevGap = gap;
        }
        return false;
    }
}

// Marks a piece that already sits on the rolling ground (so it is not lifted twice).
public class Draped : MonoBehaviour { }
