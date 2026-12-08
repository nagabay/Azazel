using UnityEngine;

// The stage map: a drawn top-down plan (ground, roads, water, buildings, cars, the way out) plus fog of war
// that clears as the hero explores. GameUI shows it as a minimap and a full map (M).
public class MapSystem : MonoBehaviour
{
    public const float HalfSize = StageGrid.Half;   // the map covers the whole stage plan
    const int MapRes = 800;                          // 0.5 m per pixel
    const int FogRes = 256;                          // about 1.5 m per pixel
    public float revealRadius = 18f;

    public Texture2D MapTexture { get; private set; }
    public Texture2D FogTexture { get; private set; }
    public Transform player;

    Color32[] fog;
    float nextReveal;
    bool fogDirty;

    public static Vector2 WorldToUV(Vector3 p) =>
        new Vector2((p.x + HalfSize) / (HalfSize * 2f), (p.z + HalfSize) / (HalfSize * 2f));

    // Draw the plan from the stage grid and from what stands in the world. Call after the world is built.
    public void BuildMap(Transform world, StageGrid grid, Vector3 exit)
    {
        Physics.SyncTransforms();
        if (MapTexture) Destroy(MapTexture);
        MapTexture = new Texture2D(MapRes, MapRes, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[MapRes * MapRes];
        Color32 building = new Color32(120, 86, 58, 255);
        Color32 buildingEdge = new Color32(170, 128, 86, 255);
        Color32 car = new Color32(60, 90, 140, 255);

        float m = HalfSize * 2f / MapRes;
        for (int y = 0; y < MapRes; y++)
            for (int x = 0; x < MapRes; x++)
                px[y * MapRes + x] = grid.MapColor(-HalfSize + (x + 0.5f) * m, -HalfSize + (y + 0.5f) * m);

        foreach (BoxCollider bc in world.GetComponentsInChildren<BoxCollider>())
        {
            if (bc.gameObject.layer == StageGrid.BoundaryLayer) continue;                   // the invisible boundary
            Bounds b = bc.bounds;
            if (b.size.y < 0.6f || b.size.x > 130f || b.size.z > 130f || b.min.y > 3f) continue;   // the ground, paint, things overhead
            bool isBuilding = b.size.y > 2.5f;
            PaintRect(px, b, isBuilding ? building : car, isBuilding ? buildingEdge : car);
        }

        // The way out, always marked.
        PaintRect(px, new Bounds(exit, new Vector3(9f, 1f, 9f)), new Color32(40, 60, 70, 255), new Color32(90, 220, 255, 255));
        PaintRect(px, new Bounds(exit, new Vector3(4f, 1f, 4f)), new Color32(90, 220, 255, 255), new Color32(200, 250, 255, 255));

        MapTexture.SetPixels32(px);
        MapTexture.Apply();
        ResetFog();
    }

    static void PaintRect(Color32[] px, Bounds b, Color32 fill, Color32 edge)
    {
        float m = HalfSize * 2f / MapRes;
        int x0 = Mathf.Clamp(Mathf.FloorToInt((b.min.x + HalfSize) / m), 0, MapRes - 1);
        int x1 = Mathf.Clamp(Mathf.CeilToInt((b.max.x + HalfSize) / m), 0, MapRes - 1);
        int y0 = Mathf.Clamp(Mathf.FloorToInt((b.min.z + HalfSize) / m), 0, MapRes - 1);
        int y1 = Mathf.Clamp(Mathf.CeilToInt((b.max.z + HalfSize) / m), 0, MapRes - 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                px[y * MapRes + x] = (x == x0 || x == x1 || y == y0 || y == y1) ? edge : fill;
    }

    public void ResetFog()
    {
        if (FogTexture == null)
            FogTexture = new Texture2D(FogRes, FogRes, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        fog = new Color32[FogRes * FogRes];
        for (int i = 0; i < fog.Length; i++) fog[i] = new Color32(6, 4, 4, 255);
        FogTexture.SetPixels32(fog);
        FogTexture.Apply();
    }

    void Update()
    {
        if (fog == null || !player || Time.time < nextReveal) return;
        nextReveal = Time.time + 0.15f;
        Reveal(player.position);
        if (fogDirty)
        {
            FogTexture.SetPixels32(fog);
            FogTexture.Apply();
            fogDirty = false;
        }
    }

    void Reveal(Vector3 p)
    {
        float m = HalfSize * 2f / FogRes;
        int cx = Mathf.FloorToInt((p.x + HalfSize) / m);
        int cy = Mathf.FloorToInt((p.z + HalfSize) / m);
        int r = Mathf.CeilToInt(revealRadius / m);
        for (int y = cy - r; y <= cy + r; y++)
        {
            if (y < 0 || y >= FogRes) continue;
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (x < 0 || x >= FogRes) continue;
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) * m;
                if (d > revealRadius) continue;
                // Soft edge: fully clear inside 70% of the radius.
                byte a = (byte)(Mathf.Clamp01((d - revealRadius * 0.7f) / (revealRadius * 0.3f)) * 255f);
                int i = y * FogRes + x;
                if (a < fog[i].a) { fog[i].a = a; fogDirty = true; }
            }
        }
    }

    // A quest marker: a coloured dot with a dark ring painted on the map, and the fog lifted a little round it
    // so the player can see where to go. Unmark restores what was under it.
    readonly System.Collections.Generic.Dictionary<int, (int x, int y, int r, Color32[] saved)> marks =
        new System.Collections.Generic.Dictionary<int, (int x, int y, int r, Color32[] saved)>();
    int nextMark = 1;

    public int Mark(Vector3 p, Color color)
    {
        if (!MapTexture) return -1;
        float m = HalfSize * 2f / MapRes;
        int cx = Mathf.FloorToInt((p.x + HalfSize) / m), cy = Mathf.FloorToInt((p.z + HalfSize) / m), r = 9;
        var saved = new Color32[(2 * r + 1) * (2 * r + 1)];
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                int px = cx + x, py = cy + y;
                if (px < 0 || py < 0 || px >= MapRes || py >= MapRes) continue;
                saved[(y + r) * (2 * r + 1) + (x + r)] = MapTexture.GetPixel(px, py);
                float d = Mathf.Sqrt(x * x + y * y);
                if (d <= r - 3) MapTexture.SetPixel(px, py, color);
                else if (d <= r) MapTexture.SetPixel(px, py, new Color(0.05f, 0.03f, 0.03f));
            }
        MapTexture.Apply();
        float keep = revealRadius; revealRadius = 10f; Reveal(p); revealRadius = keep;
        int id = nextMark++;
        marks[id] = (cx, cy, r, saved);
        return id;
    }

    public void Unmark(int id)
    {
        if (!MapTexture || !marks.TryGetValue(id, out var mk)) return;
        for (int y = -mk.r; y <= mk.r; y++)
            for (int x = -mk.r; x <= mk.r; x++)
            {
                int px = mk.x + x, py = mk.y + y;
                if (px < 0 || py < 0 || px >= MapRes || py >= MapRes) continue;
                MapTexture.SetPixel(px, py, mk.saved[(y + mk.r) * (2 * mk.r + 1) + (x + mk.r)]);
            }
        MapTexture.Apply();
        marks.Remove(id);
    }

    public float ExploredFraction()
    {
        if (fog == null) return 0f;
        int clear = 0;
        foreach (Color32 c in fog) if (c.a < 128) clear++;
        return clear / (float)fog.Length;
    }
}
