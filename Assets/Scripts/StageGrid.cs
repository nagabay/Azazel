using System.Collections.Generic;
using UnityEngine;

// What a 2 x 2 m square of a stage is made of.
// Ground .. Shallow can be walked on; everything else cannot.
public enum Cell : byte
{
    Void,                                               // outside the stage
    Ground, Ground2, Road, Walk, Dirt, Wood, Shallow,   // walkable
    Water, Lava, Block, Cliff, Field, Hedge, Wall, Pit, // blocked
}

// The plan of one stage: a 400 x 400 m square cut into 2 m cells.
// Each stage paints its own shape into it (streets, islands, a maze, a spiral...). From the plan come
//  - the ground you see (one mesh per kind of cell, blocked kinds standing up as corn, hedges, rock terraces, kerbs),
//  - the boundary: a wall of colliders on every blocked cell that touches a walkable one, so the hero can never leave,
//  - the minimap, the places things may spawn, and the way the possessed find their way around corners.
public class StageGrid
{
    public const float Half = 200f;
    public const float S = 2f;
    public const int N = 200;
    public const int Kinds = 16;
    public const Cell Any = (Cell)255;
    public const int BoundaryLayer = 2;     // "Ignore Raycast": stops bodies, never bullets, clicks or overlap checks

    public static StageGrid Active;

    public const int FN = 1600;             // the same plan again at 0.25 m, only to draw the ground with smooth edges
    public const float FS = 0.25f;

    public readonly Cell[] cells = new Cell[N * N];
    readonly Cell[] fine = new Cell[FN * FN];
    public float tint = 1f;                 // darkens the ground under a strong sun
    public readonly Color[] colors = new Color[Kinds];
    public readonly float[] heights = new float[Kinds];
    public readonly float[] glow = new float[Kinds];
    public float walkHeight = 0.12f;                    // pavement stands a kerb's height above the road
    public float borderHeight = 1.3f;                   // the strip of Void right next to the walkable area stands up as the visible border
    public Color borderColor = new Color(0.3f, 0.3f, 0.3f);

    byte[] far;                 // blocked cells: how many cells away the nearest walkable cell is (capped at 9); walkable cells: 0
    bool[] nav;                 // walkable, nothing standing on it, and reachable from the start
    readonly List<int> navCells = new List<int>();
    List<int>[] byKind;
    public int WalkableCount { get; private set; }
    public int NavCount => navCells.Count;
    public int BoundaryBoxes { get; private set; }

    public static bool CanWalk(Cell c) => c >= Cell.Ground && c <= Cell.Shallow;
    static int I(int x, int z) => z * N + x;
    public static int C(float w) => Mathf.Clamp(Mathf.FloorToInt((w + Half) / S), 0, N - 1);
    public static Vector3 Center(int x, int z) => new Vector3(-Half + (x + 0.5f) * S, 0f, -Half + (z + 0.5f) * S);
    static Vector3 Center(int i) => Center(i % N, i / N);
    static bool Inside(Vector3 p) => p.x > -Half && p.x < Half && p.z > -Half && p.z < Half;

    public Cell At(Vector3 p) => Inside(p) ? cells[I(C(p.x), C(p.z))] : Cell.Void;
    public bool Walkable(Vector3 p) => CanWalk(At(p));
    public int Far(Vector3 p) => far != null && Inside(p) ? far[I(C(p.x), C(p.z))] : 9;
    public bool Nav(Vector3 p) => nav != null && Inside(p) && nav[I(C(p.x), C(p.z))];

    // ---------------- Painting ----------------
    // Everything is painted twice: into the 2 m plan the game runs on, and into the fine copy the ground is drawn from.

    static int Ci(float w, float s, int n) => Mathf.Clamp(Mathf.FloorToInt((w + Half) / s), 0, n - 1);

    public void Rect(float x0, float z0, float x1, float z1, Cell k, Cell only = Any)
    {
        RectOn(cells, N, S, x0, z0, x1, z1, k, only);
        RectOn(fine, FN, FS, x0, z0, x1, z1, k, only);
    }

    static void RectOn(Cell[] a, int n, float s, float x0, float z0, float x1, float z1, Cell k, Cell only)
    {
        int ax = Ci(Mathf.Min(x0, x1), s, n), bx = Ci(Mathf.Max(x0, x1) - 0.01f, s, n);
        int az = Ci(Mathf.Min(z0, z1), s, n), bz = Ci(Mathf.Max(z0, z1) - 0.01f, s, n);
        for (int z = az; z <= bz; z++)
        {
            int row = z * n;
            for (int x = ax; x <= bx; x++)
                if (only == Any || a[row + x] == only) a[row + x] = k;
        }
    }

    // The outline of a rectangle, one cell (2 m) thick.
    public void Outline(float x0, float z0, float x1, float z1, Cell k, Cell only = Any)
    {
        Rect(x0, z0, x1, z0 + S, k, only);
        Rect(x0, z1 - S, x1, z1, k, only);
        Rect(x0, z0, x0 + S, z1, k, only);
        Rect(x1 - S, z0, x1, z1, k, only);
    }

    public void Disc(Vector3 c, float r, Cell k, Cell only = Any) => Ring(c, 0f, r, k, 0f, 360f, only);

    // A ring (or a pie slice of one) between two radii. Angles in degrees, counter-clockwise from +x.
    public void Ring(Vector3 c, float r0, float r1, Cell k, float a0 = 0f, float a1 = 360f, Cell only = Any)
    {
        RingOn(cells, N, S, c, r0, r1, k, a0, a1, only);
        RingOn(fine, FN, FS, c, r0, r1, k, a0, a1, only);
    }

    static void RingOn(Cell[] a, int n, float s, Vector3 c, float r0, float r1, Cell k, float a0, float a1, Cell only)
    {
        bool full = a1 - a0 >= 359.9f;
        float r0s = r0 * r0, r1s = r1 * r1;
        for (int z = Ci(c.z - r1, s, n); z <= Ci(c.z + r1, s, n); z++)
        {
            float dz = -Half + (z + 0.5f) * s - c.z;
            int row = z * n;
            for (int x = Ci(c.x - r1, s, n); x <= Ci(c.x + r1, s, n); x++)
            {
                float dx = -Half + (x + 0.5f) * s - c.x;
                float m = dx * dx + dz * dz;
                if (m < r0s || m > r1s) continue;
                if (!full)
                {
                    float ang = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
                    while (ang < a0) ang += 360f;
                    if (ang > a1) continue;
                }
                if (only == Any || a[row + x] == only) a[row + x] = k;
            }
        }
    }

    // A disc with an uneven edge: islands, clearings, meadows.
    public void Blob(Vector3 c, float r, Cell k, float wobble = 0.25f, Cell only = Any)
    {
        // The edge, as a radius for every half degree.
        float seed = Mathf.Abs(c.x * 0.137f + c.z * 0.713f) + 3.1f;
        var edge = new float[720];
        for (int i = 0; i < 720; i++)
        {
            float t = i * 0.5f * Mathf.Deg2Rad;
            edge[i] = r * (1f + wobble * (Mathf.PerlinNoise(seed + Mathf.Cos(t) * 1.6f, seed + Mathf.Sin(t) * 1.6f) * 2f - 1f));
        }
        BlobOn(cells, N, S, c, r, k, wobble, only, edge);
        BlobOn(fine, FN, FS, c, r, k, wobble, only, edge);
    }

    static void BlobOn(Cell[] a, int n, float s, Vector3 c, float r, Cell k, float wobble, Cell only, float[] edge)
    {
        float max = r * (1f + wobble), min = r * (1f - wobble);
        for (int z = Ci(c.z - max, s, n); z <= Ci(c.z + max, s, n); z++)
        {
            float dz = -Half + (z + 0.5f) * s - c.z;
            int row = z * n;
            for (int x = Ci(c.x - max, s, n); x <= Ci(c.x + max, s, n); x++)
            {
                float dx = -Half + (x + 0.5f) * s - c.x;
                float m = Mathf.Sqrt(dx * dx + dz * dz);
                if (m > max) continue;
                if (m > min)
                {
                    float ang = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
                    if (ang < 0f) ang += 360f;
                    if (m > edge[Mathf.Clamp((int)(ang * 2f), 0, 719)]) continue;
                }
                if (only == Any || a[row + x] == only) a[row + x] = k;
            }
        }
    }

    public void Line(Vector3 a, Vector3 b, float width, Cell k, Cell only = Any)
    {
        LineOn(cells, N, S, a, b, width, k, only);
        LineOn(fine, FN, FS, a, b, width, k, only);
    }

    static void LineOn(Cell[] g, int n, float s, Vector3 a, Vector3 b, float width, Cell k, Cell only)
    {
        float h = width * 0.5f, hs = h * h;
        float abx = b.x - a.x, abz = b.z - a.z;
        float len2 = abx * abx + abz * abz;
        for (int z = Ci(Mathf.Min(a.z, b.z) - h, s, n); z <= Ci(Mathf.Max(a.z, b.z) + h, s, n); z++)
        {
            float pz = -Half + (z + 0.5f) * s;
            int row = z * n;
            for (int x = Ci(Mathf.Min(a.x, b.x) - h, s, n); x <= Ci(Mathf.Max(a.x, b.x) + h, s, n); x++)
            {
                float px = -Half + (x + 0.5f) * s;
                float t = len2 < 0.0001f ? 0f : Mathf.Clamp01(((px - a.x) * abx + (pz - a.z) * abz) / len2);
                float dx = px - (a.x + abx * t), dz = pz - (a.z + abz * t);
                if (dx * dx + dz * dz > hs) continue;
                if (only == Any || g[row + x] == only) g[row + x] = k;
            }
        }
    }

    public void Path(Cell k, float width, Cell only, params Vector3[] pts)
    {
        for (int i = 0; i + 1 < pts.Length; i++) Line(pts[i], pts[i + 1], width, k, only);
    }

    // ---------------- Sealing the plan ----------------

    // Call once when painting is done. Nothing walkable is left at the very edge, the open ground gets its second tone,
    // and every blocked cell learns how far it is from the walkable area.
    public void Finish()
    {
        WalkableCount = 0;
        for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                int i = I(x, z);
                bool edge = x < 3 || z < 3 || x >= N - 3 || z >= N - 3;
                if (edge && CanWalk(cells[i])) cells[i] = Cell.Void;
                if (cells[i] == Cell.Ground && Mathf.PerlinNoise(x * 0.09f + 17.3f, z * 0.09f + 5.1f) > 0.6f) cells[i] = Cell.Ground2;
                if (CanWalk(cells[i])) WalkableCount++;
            }

        const int guard = (int)(3 * S / FS);
        for (int z = 0; z < FN; z++)
            for (int x = 0; x < FN; x++)
            {
                if (x >= guard && z >= guard && x < FN - guard && z < FN - guard) { x = FN - guard - 1; continue; }     // jump across the middle of the row
                if (CanWalk(fine[z * FN + x])) fine[z * FN + x] = Cell.Void;
            }

        far = new byte[N * N];
        var queue = new Queue<int>();
        for (int i = 0; i < far.Length; i++)
        {
            if (CanWalk(cells[i])) { far[i] = 0; queue.Enqueue(i); }
            else far[i] = 9;
        }
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            int x = i % N, z = i / N;
            if (far[i] >= 8) continue;
            byte next = (byte)(far[i] + 1);
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if ((dx == 0 && dz == 0) || nx < 0 || nz < 0 || nx >= N || nz >= N) continue;
                    int j = I(nx, nz);
                    if (far[j] > next) { far[j] = next; queue.Enqueue(j); }
                }
        }

        byKind = new List<int>[Kinds];
        for (int k = 0; k < Kinds; k++) byKind[k] = new List<int>();
        for (int i = 0; i < cells.Length; i++)
        {
            Cell c = cells[i];
            byKind[(int)(c == Cell.Ground2 ? Cell.Ground : c)].Add(i);
        }
    }

    // A random spot on a cell of this kind (Ground includes its second tone). False when the stage has none.
    public bool RandomOf(Cell kind, out Vector3 p, int minFar = 0, int maxFar = 9)
    {
        p = Vector3.zero;
        List<int> list = byKind != null ? byKind[(int)kind] : null;
        if (list == null || list.Count == 0) return false;
        for (int t = 0; t < 30; t++)
        {
            int i = list[Random.Range(0, list.Count)];
            if (far[i] < minFar || far[i] > maxFar) continue;
            p = Center(i) + new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.8f, 0.8f));
            return true;
        }
        return false;
    }

    public int CountOf(Cell kind) => byKind != null ? byKind[(int)kind].Count : 0;

    float HeightOf(int x, int z)
    {
        if (x < 0 || z < 0 || x >= N || z >= N) return 0f;
        int i = I(x, z);
        switch (cells[i])
        {
            case Cell.Lava: return -0.3f;       // its own glowing surface, a step below the rock
            case Cell.Field: return heights[(int)Cell.Field] - ((z & 1) == 0 ? 0f : 0.35f);
            case Cell.Hedge: return heights[(int)Cell.Hedge];
            case Cell.Wall: return heights[(int)Cell.Wall];
            case Cell.Cliff:
            {
                // Terraces that climb away from the path, so the rock near the hero never hides him.
                float h = Mathf.Min(far[i], 5) * heights[(int)Cell.Cliff];
                if (far[i] >= 2) h += Mathf.PerlinNoise(x * 0.31f + 9.7f, z * 0.31f + 2.3f) * heights[(int)Cell.Cliff];
                return h;
            }
            case Cell.Pit: return -Mathf.Min(far[i], 5) * 1.1f;
            case Cell.Block: return far[i] >= 2 ? heights[(int)Cell.Block] : 0f;     // a plinth, set back from the edge the fronts stand on
            case Cell.Void: return far[i] == 1 ? borderHeight : 0f;
            default: return 0f;
        }
    }

    // ---------------- What you see ----------------

    static Material baseMat;

    public static Material Mat(Color c, float emission = 0f, float gloss = 0f)
    {
        if (!baseMat)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            baseMat = new Material(q.GetComponent<Renderer>().sharedMaterial);
            Object.Destroy(q);
        }
        Material m = new Material(baseMat);
        Owned.Add(m);
        c.a = 1f;
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
        }
        return m;
    }

    public void BuildMeshes(Transform parent)
    {
        // Everything flat is one sheet with the ground painted on it. What stands up (corn, hedges, rock, the border, plinths)
        // or drops away (pits) gets tops and sides of its own, one batch per kind.
        const int Border = Kinds, FieldAlt = Kinds + 1, Total = Kinds + 2;
        var sheet = new QuadBatch();
        var tops = new QuadBatch[Total];
        var sides = new QuadBatch[Total];
        for (int k = 0; k < Total; k++) { tops[k] = new QuadBatch(); sides[k] = new QuadBatch(); }

        for (int z = 0; z < N; z++)
        {
            int x = 0;
            while (x < N)
            {
                float h = HeightOf(x, z);
                bool flat = Mathf.Abs(h) < 0.001f;
                int slot = flat ? -1 : Slot(x, z, Border, FieldAlt);
                int end = x + 1;
                while (end < N)
                {
                    float h2 = HeightOf(end, z);
                    bool flat2 = Mathf.Abs(h2) < 0.001f;
                    if (flat != flat2 || (!flat && (Slot(end, z, Border, FieldAlt) != slot || Mathf.Abs(h2 - h) > 0.001f))) break;
                    end++;
                }
                float x0 = -Half + x * S, x1 = -Half + end * S, z0 = -Half + z * S, z1 = z0 + S;
                (flat ? sheet : tops[slot]).Add(new Vector3(x0, h, z0), new Vector3(x0, h, z1), new Vector3(x1, h, z1), new Vector3(x1, h, z0));
                x = end;
            }
        }

        for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                float h = HeightOf(x, z);
                int slot = Slot(x, z, Border, FieldAlt);
                float x0 = -Half + x * S, x1 = x0 + S, z0 = -Half + z * S, z1 = z0 + S;
                Wall(sides[slot], h, HeightOf(x - 1, z), new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1));
                Wall(sides[slot], h, HeightOf(x + 1, z), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0));
                Wall(sides[slot], h, HeightOf(x, z - 1), new Vector3(x1, 0f, z0), new Vector3(x0, 0f, z0));
                Wall(sides[slot], h, HeightOf(x, z + 1), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1));
            }

        sheet.Build(parent, "Ground Sheet", GroundMaterial(), false, true);
        for (int k = 0; k < Total; k++)
        {
            Color c = (k == Border ? borderColor : k == FieldAlt ? colors[(int)Cell.Field] * 0.82f : colors[k]) * tint;
            float e = k < Kinds ? glow[k] : 0f;
            string name = k == Border ? "Border" : k == FieldAlt ? "Field rows" : ((Cell)k).ToString();
            tops[k].Build(parent, "Top " + name, Mat(c, e), true);
            sides[k].Build(parent, "Side " + name, Mat(c * 0.72f, e * 0.6f), true);
        }
        BuildPavement(parent);
        bool paintedRoad = BuildRoad(parent);

        // A road is never one clean colour: grit, hairline cracks and old repairs, laid over the asphalt (and only the asphalt:
        // sand, grass and earth keep their own mottling).
        var grain = new QuadBatch();
        for (int z = 0; z < N && !paintedRoad; z++)
        {
            int x = 0;
            while (x < N)
            {
                if (cells[I(x, z)] != Cell.Road) { x++; continue; }
                int end = x;
                while (end + 1 < N && cells[I(end + 1, z)] == Cell.Road) end++;
                float x0 = -Half + x * S, x1 = -Half + (end + 1) * S, z0 = -Half + z * S, z1 = z0 + S;
                grain.Add(new Vector3(x0, 0.012f, z0), new Vector3(x0, 0.012f, z1), new Vector3(x1, 0.012f, z1), new Vector3(x1, 0.012f, z0));
                x = end + 1;
            }
        }
        Material grainMat = Fx.Mat(GrainTexture(), false);
        grainMat.mainTextureScale = new Vector2(Half * 2f / 12f, Half * 2f / 12f);     // one tile every 12 m
        grainMat.renderQueue = 2900;
        Owned.Add(grainMat);
        grain.Build(parent, "Ground Grain", grainMat, false, true);

        // Far beyond the plan: one large sheet, so the world never ends in nothing.
        var skirt = new QuadBatch();
        float far2 = Half + 400f;
        float skirtY = Mathf.Min(-0.05f, GroundHeight.Lowest - 0.4f);
        skirt.Add(new Vector3(-far2, skirtY, -far2), new Vector3(-far2, skirtY, far2), new Vector3(far2, skirtY, far2), new Vector3(far2, skirtY, -far2));
        skirt.Build(parent, "Beyond", Mat(colors[(int)Cell.Void] * tint), false);
    }

    // Pavement stands a kerb's height above the road. It is cut from the fine plan (0.25 m), not from the 2 m cells,
    // so a kerb that runs at an angle is a clean line and not a staircase. The top is paved with slabs; the kerb is its own, paler stone.
    // It is a real step: bodies climb onto it. (Boundary layer: never in the way of clicks, shots or spawn checks.)
    // Cuts every area of one kind out of the fine plan (0.25 m) as flat strips at height h; rows that match are joined into one piece.
    // `kerb` (may be null) receives the upright faces round the edge.
    void Strips(Cell kind, float h, QuadBatch top, QuadBatch kerb, QuadBatch trimTop = null, QuadBatch trimKerb = null)
    {
        bool Paved(int x, int z) => x >= 0 && z >= 0 && x < FN && z < FN && fine[z * FN + x] == kind;

        // Strips of pavement that are the same from one row to the next are joined into one piece.
        var open = new Dictionary<int, int>();      // a strip (from x to end) -> the row it began in
        var next = new Dictionary<int, int>();
        void Close(int key, int zStart, int zEnd)
        {
            float x0 = -Half + (key / 2048) * FS, x1 = -Half + (key % 2048 + 1) * FS, z0 = -Half + zStart * FS, z1 = -Half + zEnd * FS;
            top.Add(new Vector3(x0, h, z0), new Vector3(x0, h, z1), new Vector3(x1, h, z1), new Vector3(x1, h, z0));
            if (kerb != null) Wall(kerb, h, 0f, new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1));
            if (kerb != null) Wall(kerb, h, 0f, new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0));
        }
        for (int z = 0; z <= FN; z++)
        {
            next.Clear();
            int x = 0;
            while (z < FN && x < FN)
            {
                if (fine[z * FN + x] != kind) { x++; continue; }
                int end = x;
                while (end + 1 < FN && fine[z * FN + end + 1] == kind) end++;
                int key = x * 2048 + end;
                if (open.TryGetValue(key, out int began)) { next[key] = began; open.Remove(key); }
                else next[key] = z;
                x = end + 1;
            }
            foreach (var kv in open) Close(kv.Key, kv.Value, z);
            var swap = open; open = next; next = swap;
        }
        if (kerb == null) return;
        if (trimTop == null) trimTop = top;
        if (trimKerb == null) trimKerb = kerb;
        // An edge that runs at an angle across the plan comes out as a staircase of 25 cm steps. Each step (a run of unpaved squares
        // lying along paving, starting in a corner of it) is filled with a thin wedge from tip to tip, so the kerb is one straight line.
        const int MaxRun = 12;
        for (int z = 0; z < FN; z++)
            for (int x = 0; x < FN; x++)
            {
                int at = z * FN + x;
                if (fine[at] == kind) continue;
                // (Nearly every square has no paving beside it at all: those are passed over at once.)
                bool beside = (x > 0 && fine[at - 1] == kind) || (x < FN - 1 && fine[at + 1] == kind);
                bool across = (z > 0 && fine[at - FN] == kind) || (z < FN - 1 && fine[at + FN] == kind);
                if (!beside || !across) continue;
                for (int c = 0; c < 4; c++)
                {
                    int sx = (c & 1) == 0 ? 1 : -1, sz = (c & 2) == 0 ? 1 : -1;
                    if (!Paved(x - sx, z) || !Paved(x, z - sz) || Paved(x + sx, z) && Paved(x, z + sz)) continue;
                    int n = 1, m = 1;
                    while (n <= MaxRun && !Paved(x + sx * n, z) && Paved(x + sx * n, z - sz)) n++;
                    while (m <= MaxRun && !Paved(x, z + sz * m) && Paved(x - sx, z + sz * m)) m++;
                    bool nOk = n <= MaxRun && !Paved(x + sx * n, z), mOk = m <= MaxRun && !Paved(x, z + sz * m);
                    if (!nOk && !mOk) continue;
                    Vector3 p = new Vector3(-Half + (sx > 0 ? x : x + 1) * FS, h, -Half + (sz > 0 ? z : z + 1) * FS);
                    bool along = nOk && (!mOk || n >= m);
                    Vector3 a = p + (along ? new Vector3(0f, 0f, sz * FS) : new Vector3(sx * FS, 0f, 0f));
                    Vector3 b = p + (along ? new Vector3(sx * n * FS, 0f, 0f) : new Vector3(0f, 0f, sz * m * FS));
                    if ((a - p).z * (b - a).x - (a - p).x * (b - a).z < 0f) { Vector3 t = a; a = b; b = t; }
                    trimTop.Add(p, a, b, b);
                    Wall(trimKerb, h, 0f, new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z));
                }
            }
        // The kerb faces that run along x: wherever one row is paved and the next is not.
        for (int z = 0; z <= FN; z++)
        {
            float zz = -Half + z * FS;
            int x = 0;
            while (x < FN)
            {
                bool a = Paved(x, z), b = Paved(x, z - 1);
                if (a == b) { x++; continue; }
                int end = x;
                while (end + 1 < FN && Paved(end + 1, z) == a && Paved(end + 1, z - 1) == b) end++;
                if (kerb != null) Wall(kerb, h, 0f, new Vector3(-Half + x * FS, 0f, zz), new Vector3(-Half + (end + 1) * FS, 0f, zz));
                x = end + 1;
            }
        }
    }

    void BuildPavement(Transform parent)
    {
        if (walkHeight <= 0.001f) return;
        float h = walkHeight;
        var top = new QuadBatch();
        var kerb = new QuadBatch();
        // (The thin wedges that straighten a slanting kerb are only seen, never stood on: they stay out of the solid mesh.)
        var trimTop = new QuadBatch();
        var trimKerb = new QuadBatch();
        Strips(Cell.Walk, h, top, kerb, trimTop, trimKerb);
        if (top.Count == 0) return;

        Color c = colors[(int)Cell.Walk] * tint;
        // Painted paving (Resources/Ground/city_pavement: four slabs to a tile, so a tile is 4 m) when it is there; drawn slabs otherwise.
        Texture2D painted = Resources.Load<Texture2D>("Ground/city_pavement");
        Material slabs = Mat(painted ? c * 1.2f : c);
        slabs.mainTexture = painted ? painted : SlabTexture();
        slabs.mainTextureScale = painted ? new Vector2(N / 2f, N / 2f) : new Vector2(N, N);
        GameObject topObject = top.Build(parent, "Pavement", slabs, false, true);       // a 12 cm step throws no shadow worth its cost
        Material kerbStone = Mat(Color.Lerp(c, Color.white, 0.25f) * 0.78f);
        GameObject kerbObject = kerb.Build(parent, "Kerb", kerbStone, false);
        if (trimTop.Count > 0) trimTop.Build(parent, "Pavement Trim", slabs, false, true);
        if (trimKerb.Count > 0) trimKerb.Build(parent, "Kerb Trim", kerbStone, false);
        Debug.Log($"[Azazel] Pavement: {top.Count} pieces, {kerb.Count} kerb faces, {trimTop.Count} wedges");
        foreach (GameObject g in new[] { topObject, kerbObject })
        {
            if (!g) continue;
            g.layer = BoundaryLayer;
            g.AddComponent<MeshCollider>().sharedMesh = g.GetComponent<MeshFilter>().sharedMesh;
        }
    }

    // The road, when there is painted asphalt for it (Resources/Ground/city_asphalt): the asphalt laid over every road on the plan,
    // lit like everything else and tinted to the stage's own road colour, with manhole covers set into it here and there.
    // Returns false when there is no painted asphalt (the drawn grain is used instead).
    bool BuildRoad(Transform parent)
    {
        bool road = Layer(parent, Cell.Road, "city_asphalt", 8f, "Road");
        // The open ground of each region has its own painted surface, tinted to the stage's colours:
        // concrete in the city, lawn in the suburbs, prairie in the heartland and the valley, mud in the South, sand in the desert.
        string ground = GroundByAct[Mathf.Clamp(act, 0, GroundByAct.Length - 1)];
        Layer(parent, Cell.Ground, ground, 8f, "Ground");
        Layer(parent, Cell.Ground2, ground, 8f, "Ground 2");
        Layer(parent, Cell.Dirt, act == 4 || act == 6 ? "cracked_earth" : "dirt", 6f, "Dirt");
        Layer(parent, Cell.Wood, "planks", 3f, "Wood");
        if (!road) return false;

        Texture2D cover = Resources.Load<Texture2D>("Ground/manhole");
        if (cover && byKind != null && byKind[(int)Cell.Road].Count > 0)
        {
            var covers = new QuadBatch();
            var list = byKind[(int)Cell.Road];
            var rng = new System.Random(list.Count);
            int want = Mathf.Clamp(list.Count / 110, 4, 60);
            for (int n = 0, tries = 0; n < want && tries < want * 20; tries++)
            {
                int i = list[rng.Next(list.Count)];
                int x = i % N, z = i / N;
                // Only well inside a road, never at its edge.
                if (x < 1 || z < 1 || x >= N - 1 || z >= N - 1 || cells[i - 1] != Cell.Road || cells[i + 1] != Cell.Road || cells[i - N] != Cell.Road || cells[i + N] != Cell.Road) continue;
                covers.AddFlat(Center(i) + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f), 1.1f, 1.1f, rng.Next(360), 0.009f);
                n++;
            }
            Material cm = Mat(Color.white * Mathf.Clamp(tint * 0.9f, 0.5f, 1f));
            cm.mainTexture = cover;
            cm.SetFloat("_Mode", 1f);                       // cut out along the picture's alpha
            cm.EnableKeyword("_ALPHATEST_ON");
            cm.SetFloat("_Cutoff", 0.5f);
            cm.renderQueue = 2450;
            GameObject g = covers.Build(parent, "Manhole Covers", cm, false);
            if (g) QuadUV(g.GetComponent<MeshFilter>().sharedMesh);
        }
        return true;
    }

    public int act;     // which region the stage is in (6: the casino side quest)
    static readonly string[] GroundByAct = { "city_concrete", "grass", "prairie", "swamp", "sand", "prairie", "sand" };

    // Lays one painted surface (Resources/Ground/<picture>, one tile every `tile` metres) over every area of one kind.
    // It is lit like everything else and multiplied by the stage's own colour for that kind. False when the picture or the kind is missing.
    bool Layer(Transform parent, Cell kind, string picture, float tile, string name)
    {
        Texture2D tex = Resources.Load<Texture2D>("Ground/" + picture);
        if (!tex) return false;
        var q = new QuadBatch();
        Strips(kind, 0.004f, q, null);
        if (q.Count == 0) return false;
        Material m = Mat(colors[(int)kind] * tint * 1.2f);
        m.mainTexture = tex;
        m.mainTextureScale = Vector2.one * (Half * 2f / tile);
        q.Build(parent, name, m, false, true);
        return true;
    }

    // Gives every quad of a mesh the whole picture (0..1 from corner to corner).
    static void QuadUV(Mesh mesh)
    {
        var uv = new Vector2[mesh.vertexCount];
        for (int i = 0; i + 3 < uv.Length; i += 4) { uv[i] = new Vector2(0f, 0f); uv[i + 1] = new Vector2(0f, 1f); uv[i + 2] = new Vector2(1f, 1f); uv[i + 3] = new Vector2(1f, 0f); }
        mesh.uv = uv;
    }

    static Texture2D slabTex, grainTex;

    // One paving slab: pale, a little uneven, a dark joint round its edge and a seam across the middle.
    static Texture2D SlabTexture()
    {
        if (slabTex) return slabTex;
        const int T = 128;
        slabTex = new Texture2D(T, T, TextureFormat.RGBA32, true) { name = "Pavement", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 6 };
        var px = new Color[T * T];
        for (int y = 0; y < T; y++)
            for (int x = 0; x < T; x++)
            {
                float v = 0.9f + 0.1f * Mathf.PerlinNoise(x * 0.09f + 3.1f, y * 0.09f + 7.7f);
                int edge = Mathf.Min(Mathf.Min(x, T - 1 - x), Mathf.Min(y, T - 1 - y));
                int seam = Mathf.Min(Mathf.Abs(x - T / 2), Mathf.Abs(y - T / 2));
                if (edge < 2) v *= 0.55f;
                else if (edge < 4) v *= 0.82f;
                else if (seam < 1) v *= 0.7f;
                else if (seam < 2) v *= 0.88f;
                px[y * T + x] = new Color(v, v, v, 1f);
            }
        slabTex.SetPixels(px);
        slabTex.Apply(true, true);
        return slabTex;
    }

    // Dark marks only (black, with how strong in the alpha): fine grit everywhere, a few hairline cracks, two old patches of tar.
    static Texture2D GrainTexture()
    {
        if (grainTex) return grainTex;
        const int T = 256;
        var a = new float[T * T];
        var rng = new System.Random(11);
        for (int y = 0; y < T; y++)
            for (int x = 0; x < T; x++)
            {
                float u = x / (float)T * Mathf.PI * 2f, w = y / (float)T * Mathf.PI * 2f;       // wraps: the tile has no seam
                float blotch = 0.5f + 0.25f * Mathf.Sin(u * 2f + Mathf.Cos(w * 3f)) + 0.25f * Mathf.Sin(w * 3f + Mathf.Sin(u * 2f) * 1.7f);
                a[y * T + x] = 0.05f * blotch + (rng.NextDouble() < 0.07 ? 0.1f : 0f) + (float)rng.NextDouble() * 0.035f;
            }
        void Mark(int x, int y, float v) { int i = ((y % T + T) % T) * T + (x % T + T) % T; a[i] = Mathf.Max(a[i], v); }
        for (int c = 0; c < 5; c++)            // cracks: a wandering line, thinner toward its end
        {
            float x = rng.Next(T), y = rng.Next(T), heading = (float)rng.NextDouble() * 6.28f;
            int len = 60 + rng.Next(90);
            for (int s = 0; s < len; s++)
            {
                heading += ((float)rng.NextDouble() - 0.5f) * 0.7f;
                x += Mathf.Cos(heading); y += Mathf.Sin(heading);
                float v = 0.42f * (1f - s / (float)len * 0.6f);
                Mark((int)x, (int)y, v);
                if (s < len / 2) Mark((int)x + 1, (int)y, v * 0.6f);
            }
        }
        for (int p = 0; p < 2; p++)            // repairs
        {
            int x0 = rng.Next(T), y0 = rng.Next(T), w = 26 + rng.Next(30), h = 14 + rng.Next(18);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    Mark(x0 + x, y0 + y, (x == 0 || y == 0 || x == w - 1 || y == h - 1) ? 0.3f : 0.13f);
        }
        grainTex = new Texture2D(T, T, TextureFormat.RGBA32, true) { name = "Road Grain", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 6 };
        var px = new Color[T * T];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(0f, 0f, 0f, Mathf.Clamp01(a[i]));
        grainTex.SetPixels(px);
        grainTex.Apply(true, true);
        return grainTex;
    }

    // How much the ground of each kind is mottled (0: flat colour).
    static readonly float[] Mottle = { 0.1f, 0.15f, 0.15f, 0.05f, 0.04f, 0.11f, 0.05f, 0.12f, 0.14f, 0.5f, 0.05f, 0f, 0.08f, 0f, 0f, 0f };

    // The ground, painted from the fine plan: 0.25 m to the pixel, smoothed by the filter, mottled so large areas are not one flat colour.
    // Water shines (smoothness lives in the alpha channel).
    Material GroundMaterial()
    {
        const int NR = 201;                                 // mottling noise, one value every 2 m
        var noise = new float[NR * NR];
        for (int z = 0; z < NR; z++)
            for (int x = 0; x < NR; x++)
                noise[z * NR + x] = Mathf.PerlinNoise(x * 0.11f + 17.3f, z * 0.11f + 5.1f) * 0.65f + Mathf.PerlinNoise(x * 0.37f + 3.9f, z * 0.37f + 41.7f) * 0.35f;

        var table = new Color32[Kinds];
        for (int k = 0; k < Kinds; k++)
        {
            Color c = colors[k] * tint;
            c.a = k == (int)Cell.Water ? 0.85f : k == (int)Cell.Shallow ? 0.6f : k == (int)Cell.Lava ? 0.35f : 0f;
            table[k] = c;
        }
        var px = new Color32[FN * FN];
        float step = FS / S;
        for (int z = 0; z < FN; z++)
        {
            float nz = Mathf.Min(z * step, NR - 1.001f);
            int iz = (int)nz;
            float fz = nz - iz;
            int row = z * FN;
            for (int x = 0; x < FN; x++)
            {
                int k = (int)fine[row + x];
                Color32 c = table[k];
                float m = Mottle[k];
                if (m > 0f)
                {
                    float nx = Mathf.Min(x * step, NR - 1.001f);
                    int ix = (int)nx;
                    float fx = nx - ix;
                    int o = iz * NR + ix;
                    float v = Mathf.Lerp(Mathf.Lerp(noise[o], noise[o + 1], fx), Mathf.Lerp(noise[o + NR], noise[o + NR + 1], fx), fz);
                    float f = 1f - m * Mathf.Clamp01((v - 0.38f) * 4f);
                    c.r = (byte)(c.r * f);
                    c.g = (byte)(c.g * f);
                    c.b = (byte)(c.b * f);
                }
                px[row + x] = c;
            }
        }
        Texture2D tex = new Texture2D(FN, FN, TextureFormat.RGBA32, true) { name = "Ground", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
        tex.SetPixels32(px);
        tex.Apply(true, false);
        Owned.Add(tex);

        Material mat = Mat(Color.white);
        mat.mainTexture = tex;
        mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        mat.SetFloat("_SmoothnessTextureChannel", 1f);
        mat.SetFloat("_GlossMapScale", 1f);
        return mat;
    }

    // Meshes, materials and textures made for a stage. They do not go away with the stage's objects: Release() clears them.
    public static readonly List<Object> Owned = new List<Object>();

    public static void Release()
    {
        foreach (Object o in Owned) if (o) Object.Destroy(o);
        Owned.Clear();
    }

    int Slot(int x, int z, int border, int fieldAlt)
    {
        int i = I(x, z);
        Cell c = cells[i];
        if (c == Cell.Void && far[i] == 1 && borderHeight > 0.01f) return border;
        if (c == Cell.Field && (z & 1) == 1) return fieldAlt;
        return (int)c;
    }

    static void Wall(QuadBatch b, float h, float neighbour, Vector3 p, Vector3 q)
    {
        if (h <= neighbour + 0.01f) return;
        Vector3 a0 = new Vector3(p.x, neighbour, p.z), a1 = new Vector3(p.x, h, p.z);
        Vector3 b0 = new Vector3(q.x, neighbour, q.z), b1 = new Vector3(q.x, h, q.z);
        b.Add(a0, a1, b1, b0);
        b.Add(b0, b1, a1, a0);      // both faces: no guessing which way round
    }

    // ---------------- What stops you ----------------

    public void BuildColliders(Transform parent)
    {
        GameObject ground = new GameObject("Ground");
        ground.transform.SetParent(parent, false);
        BoxCollider gc = ground.AddComponent<BoxCollider>();
        // With rolling ground the height mesh is the floor; the box stays below everything as a safety net.
        float under = GroundHeight.On ? GroundHeight.Lowest - 1.5f : 0f;
        gc.center = new Vector3(0f, under - 0.5f, 0f);
        gc.size = new Vector3(Half * 2f + 400f, 1f, Half * 2f + 400f);
        GroundHeight.BuildCollider(parent);

        // Every blocked cell that touches a walkable one (corners count) gets a wall. Runs along x are joined,
        // and equal runs in neighbouring rows are stacked into one box.
        GameObject wallRoot = new GameObject("Stage Boundary");
        wallRoot.transform.SetParent(parent, false);
        wallRoot.layer = BoundaryLayer;
        var open = new Dictionary<int, Vector2Int>();   // key: run (x0, x1)  value: (first row, last row)
        var next = new Dictionary<int, Vector2Int>();
        BoundaryBoxes = 0;
        for (int z = 0; z <= N; z++)
        {
            next.Clear();
            if (z < N)
            {
                int x = 0;
                while (x < N)
                {
                    if (!IsEdge(x, z)) { x++; continue; }
                    int end = x;
                    while (end + 1 < N && IsEdge(end + 1, z)) end++;
                    int key = x * 1000 + end;
                    if (open.TryGetValue(key, out Vector2Int run)) { next[key] = new Vector2Int(run.x, z); open.Remove(key); }
                    else next[key] = new Vector2Int(z, z);
                    x = end + 1;
                }
            }
            foreach (KeyValuePair<int, Vector2Int> kv in open)
            {
                int x0 = kv.Key / 1000, x1 = kv.Key % 1000;
                BoxCollider bc = wallRoot.AddComponent<BoxCollider>();
                float wx0 = -Half + x0 * S, wx1 = -Half + (x1 + 1) * S;
                float wz0 = -Half + kv.Value.x * S, wz1 = -Half + (kv.Value.y + 1) * S;
                float lo = 0f, hi = 0f;
                if (GroundHeight.On)
                {
                    lo = float.MaxValue; hi = float.MinValue;
                    for (float sx = wx0; sx <= wx1 + 0.01f; sx += S)
                        for (float sz = wz0; sz <= wz1 + 0.01f; sz += S) { float y = GroundHeight.Y(sx, sz); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                }
                bc.center = new Vector3((wx0 + wx1) * 0.5f, (lo + hi) * 0.5f + 3f, (wz0 + wz1) * 0.5f);
                bc.size = new Vector3(wx1 - wx0, 10f + (hi - lo), wz1 - wz0);
                BoundaryBoxes++;
            }
            open.Clear();
            foreach (KeyValuePair<int, Vector2Int> kv in next) open[kv.Key] = kv.Value;
        }
    }

    bool IsEdge(int x, int z) => far[I(x, z)] == 1;

    // ---------------- Where things can stand, and how the possessed find the hero ----------------

    // Call when everything solid is in place. A cell is open when it is walkable, nothing stands on it,
    // and it can be reached on foot from the start.
    public Vector3 BakeNav(Vector3 start)
    {
        Physics.SyncTransforms();
        bool[] free = new bool[N * N];
        Collider[] buf = new Collider[12];
        Vector3 half = new Vector3(0.78f, 0.6f, 0.78f);
        int mask = ~(1 << BoundaryLayer);
        for (int i = 0; i < cells.Length; i++)
        {
            if (!CanWalk(cells[i])) continue;
            Vector3 c = Center(i);
            c.y = GroundHeight.Y(c);           // measured above the rolling ground, not above y = 0 (the ground itself is a collider)
            int n = Physics.OverlapBoxNonAlloc(c + Vector3.up * 0.85f, half, buf, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            for (int j = 0; j < n; j++)
            {
                Collider k = buf[j];
                if (k is CharacterController || k.GetComponentInParent<EnemyAI>() || k.GetComponentInParent<Companion>()) continue;   // bodies don't block the plan
                if (k is MeshCollider && k.name == "Ground Height") continue;       // nor does the ground itself where it slopes: bodies walk up it
                blocked = true; break;
            }
            free[i] = !blocked;
        }

        int s = NearestIn(free, start);
        nav = new bool[N * N];
        navCells.Clear();
        if (s < 0) return start;
        var queue = new Queue<int>();
        nav[s] = true;
        queue.Enqueue(s);
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            navCells.Add(i);
            int x = i % N, z = i / N;
            if (x > 0) Visit(i - 1, free, queue);
            if (x < N - 1) Visit(i + 1, free, queue);
            if (z > 0) Visit(i - N, free, queue);
            if (z < N - 1) Visit(i + N, free, queue);
        }
        flowDist = new int[N * N];
        flowMark = new int[N * N];
        flowQueue = new int[N * N];
        return Center(s);
    }

    void Visit(int j, bool[] free, Queue<int> queue)
    {
        if (!free[j] || nav[j]) return;
        nav[j] = true;
        queue.Enqueue(j);
    }

    static int NearestIn(bool[] ok, Vector3 p)
    {
        int cx = C(p.x), cz = C(p.z);
        for (int r = 0; r < 60; r++)
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= N || z >= N) continue;
                    if (ok[I(x, z)]) return I(x, z);
                }
        return -1;
    }

    // The nearest open spot to a point (the point itself when it is open).
    public Vector3 Snap(Vector3 p)
    {
        if (nav == null) return p;
        if (Nav(p)) return new Vector3(p.x, GroundHeight.Y(p), p.z);
        int i = NearestIn(nav, p);
        return i < 0 ? p : Center(i);
    }

    public Vector3 RandomOpen()
    {
        if (navCells.Count == 0) return Vector3.zero;
        return Center(navCells[Random.Range(0, navCells.Count)]) + new Vector3(Random.Range(-0.7f, 0.7f), 0f, Random.Range(-0.7f, 0.7f));
    }

    // An open spot of one kind of ground (falls back to any open spot).
    public Vector3 RandomOpen(Cell kind)
    {
        for (int t = 0; t < 40; t++)
        {
            Vector3 p = RandomOpen();
            Cell c = At(p);
            if (c == kind || (kind == Cell.Ground && c == Cell.Ground2)) return p;
        }
        return RandomOpen();
    }

    // An open spot between rMin and rMax from a point, that the possessed can actually walk from.
    public bool RandomNear(Vector3 around, float rMin, float rMax, out Vector3 p)
    {
        for (int t = 0; t < 50; t++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f), r = Random.Range(rMin, rMax);
            p = new Vector3(around.x + Mathf.Cos(a) * r, 0f, around.z + Mathf.Sin(a) * r);
            if (Nav(p) && WalkDistance(p) < rMax * 2.2f) return true;
        }
        p = around;
        return false;
    }

    int[] flowDist, flowMark, flowQueue;
    int flowStamp;
    const int FlowReach = 48;       // cells: about 96 m around the hero

    // Breadth-first distances from the hero over the open cells near him. Cheap enough to redo a few times a second.
    public void UpdateFlow(Vector3 hero)
    {
        if (nav == null) return;
        flowStamp++;
        int s = Nav(hero) ? I(C(hero.x), C(hero.z)) : NearestIn(nav, hero);
        if (s < 0) return;
        int hx = s % N, hz = s / N;
        int head = 0, tail = 0;
        flowMark[s] = flowStamp;
        flowDist[s] = 0;
        flowQueue[tail++] = s;
        while (head < tail)
        {
            int i = flowQueue[head++];
            int x = i % N, z = i / N, d = flowDist[i] + 1;
            if (x > 0 && x - 1 >= hx - FlowReach) Flow(i - 1, d, ref tail);
            if (x < N - 1 && x + 1 <= hx + FlowReach) Flow(i + 1, d, ref tail);
            if (z > 0 && z - 1 >= hz - FlowReach) Flow(i - N, d, ref tail);
            if (z < N - 1 && z + 1 <= hz + FlowReach) Flow(i + N, d, ref tail);
        }
    }

    void Flow(int j, int d, ref int tail)
    {
        if (!nav[j] || flowMark[j] == flowStamp) return;
        flowMark[j] = flowStamp;
        flowDist[j] = d;
        flowQueue[tail++] = j;
    }

    // How far (in metres, on foot) a spot is from the hero. Very large when there is no way.
    public float WalkDistance(Vector3 p)
    {
        if (nav == null || !Inside(p)) return 1e6f;
        int i = I(C(p.x), C(p.z));
        return flowMark != null && flowMark[i] == flowStamp ? flowDist[i] * S : 1e6f;
    }

    public bool LineClear(Vector3 a, Vector3 b)
    {
        if (nav == null) return true;
        Vector3 d = b - a;
        d.y = 0f;
        float len = d.magnitude;
        int steps = Mathf.CeilToInt(len / 0.9f);
        for (int s = 1; s < steps; s++)
            if (!Nav(a + d * (s / (float)steps))) return false;
        return true;
    }

    // Which way a body at 'from' should walk to reach the hero: straight when nothing is in the way, otherwise around it.
    public Vector3 Steer(Vector3 from, Vector3 to, Vector3 straight)
    {
        if (nav == null || flowMark == null || !Inside(from)) return straight;
        if (LineClear(from, to)) return straight;
        int x = C(from.x), z = C(from.z), i = I(x, z);
        if (flowMark[i] != flowStamp) return straight;
        int best = flowDist[i], bx = -1, bz = -1;
        for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = x + dx, nz = z + dz;
                if ((dx == 0 && dz == 0) || nx < 0 || nz < 0 || nx >= N || nz >= N) continue;
                int j = I(nx, nz);
                if (flowMark[j] != flowStamp || flowDist[j] >= best) continue;
                if (dx != 0 && dz != 0 && (flowMark[I(nx, z)] != flowStamp || flowMark[I(x, nz)] != flowStamp)) continue;   // no cutting corners
                best = flowDist[j];
                bx = nx;
                bz = nz;
            }
        if (bx < 0) return straight;
        Vector3 dir = Center(bx, bz) - from;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : straight;
    }

    // ---------------- The minimap ----------------

    static readonly Color32[] MapColors =
    {
        new Color32(10, 8, 8, 255),      // Void
        new Color32(46, 50, 38, 255),    // Ground
        new Color32(52, 56, 42, 255),    // Ground2
        new Color32(80, 80, 88, 255),    // Road
        new Color32(108, 106, 98, 255),  // Walk
        new Color32(92, 76, 54, 255),    // Dirt
        new Color32(128, 98, 62, 255),   // Wood
        new Color32(56, 96, 104, 255),   // Shallow
        new Color32(22, 46, 66, 255),    // Water
        new Color32(200, 78, 22, 255),   // Lava
        new Color32(22, 22, 25, 255),    // Block
        new Color32(54, 43, 36, 255),    // Cliff
        new Color32(40, 58, 28, 255),    // Field
        new Color32(30, 54, 30, 255),    // Hedge
        new Color32(74, 74, 74, 255),    // Wall
        new Color32(14, 11, 10, 255),    // Pit
    };

    public Color32 MapColor(float wx, float wz)
    {
        int i = I(C(wx), C(wz));
        Cell c = cells[i];
        if (c == Cell.Void && far != null && far[i] == 1) return new Color32(150, 150, 150, 255);   // the border, drawn as a clear line
        if (!CanWalk(c) && c != Cell.Water && c != Cell.Lava) return MapColors[(int)c];              // what stands up is drawn as the game has it
        return MapColors[(int)fine[Ci(wz, FS, FN) * FN + Ci(wx, FS, FN)]];
    }
}

// Collects flat quads and turns them into one mesh.
public class QuadBatch
{
    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<int> tris = new List<int>();

    public int Count => verts.Count / 4;

    // Corners clockwise as seen from the side the quad faces.
    public void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int i = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
        tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
    }

    // A flat rectangle lying on the ground, 'length' along its heading (degrees, 0 = +z).
    public void AddFlat(Vector3 center, float width, float length, float yaw, float y)
    {
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 r = q * Vector3.right * (width * 0.5f), f = q * Vector3.forward * (length * 0.5f);
        center.y = y;
        Add(center - r - f, center - r + f, center + r + f, center + r - f);
    }

    // planarUV: texture coordinates from the position on the stage plan (the whole plan is 0..1).
    public GameObject Build(Transform parent, string name, Material mat, bool castShadows, bool planarUV = false)
    {
        if (verts.Count == 0) return null;
        bool onStage = parent && parent.position.sqrMagnitude < 1f;
        bool draped = GroundHeight.On && onStage;   // stage meshes follow the rolling ground
        if (draped) GroundHeight.Drape(verts, tris);
        Mesh m = new Mesh { name = name };
        StageGrid.Owned.Add(m);
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(verts);
        if (planarUV)
        {
            var uv = new List<Vector2>(verts.Count);
            float size = StageGrid.Half * 2f;
            foreach (Vector3 v in verts) uv.Add(new Vector2((v.x + StageGrid.Half) / size, (v.z + StageGrid.Half) / size));
            m.SetUVs(0, uv);
        }
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        if (draped) g.AddComponent<Draped>();
        else if (onStage && GroundHeight.Collecting) GroundHeight.Later(g, verts, tris, planarUV);   // drawn before the ground was shaped: draped when it is
        g.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }
}

// Switches off the scenery that is far from the hero (and its lamps), and back on as he comes near.
// The stages are large; only what is around the hero has to be drawn.
public class WorldCuller : MonoBehaviour
{
    public System.Func<Vector3> focus;
    public float radius = 85f;

    readonly List<GameObject> items = new List<GameObject>();
    readonly List<Bounds> bounds = new List<Bounds>();
    readonly Dictionary<int, Bounds> known = new Dictionary<int, Bounds>();
    int scanned;
    float next;

    public void Refresh()
    {
        next = 0f;
        Tick();
    }

    void Update()
    {
        if (Time.unscaledTime >= next) Tick();
    }

    void Tick()
    {
        next = Time.unscaledTime + 0.3f;
        Scan();
        Vector3 f = focus != null ? focus() : Vector3.zero;
        float r2 = radius * radius;
        for (int i = 0; i < items.Count; i++)
        {
            GameObject go = items[i];
            if (!go) continue;
            Bounds b = bounds[i];
            bool on = b.SqrDistance(new Vector3(f.x, Mathf.Clamp(0f, b.min.y, b.max.y), f.z)) < r2;
            if (go.activeSelf != on) go.SetActive(on);
        }
    }

    void Scan()
    {
        Transform t = transform;
        if (t.childCount < scanned)
        {
            items.Clear();
            bounds.Clear();
            scanned = 0;
        }
        for (; scanned < t.childCount; scanned++)
        {
            GameObject go = t.GetChild(scanned).gameObject;
            if (go.name == "Terrain" || go.GetComponent<Portal>()) continue;
            int id = go.GetInstanceID();
            if (!known.TryGetValue(id, out Bounds b))
            {
                b = new Bounds(go.transform.position, Vector3.zero);
                bool any = false;
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { b = r.bounds; any = true; }
                    else b.Encapsulate(r.bounds);
                }
                known[id] = b;
            }
            items.Add(go);
            bounds.Add(b);
        }
    }
}
