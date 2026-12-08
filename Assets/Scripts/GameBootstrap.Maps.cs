using System.Collections.Generic;
using UnityEngine;

// How a stage is put together. Every stage paints its own plan into a StageGrid (GameBootstrap.Layouts.cs),
// and this file turns the plan into a world: ground, boundary, streets, buildings, cars, rifts, the minimap.
public partial class GameBootstrap
{
    StageGrid grid;
    WorldCuller culler;
    Vector3 StageStart = new Vector3(0f, 1f, 0f);
    Vector3 ExitPoint;
    Vector3 lastSafe;
    float nextFlow;
    bool gridSealed;

    struct Seg { public Vector3 a, b; public float road, walk; public bool paved, lamps; }
    readonly List<Seg> segs = new List<Seg>();
    int segsPainted;

    static Vector3 V(float x, float z) => new Vector3(x, 0f, z);
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    static float YawTo(Vector3 facing) => Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
    static Vector3 Polar(float degrees, float radius) => new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad) * radius, 0f, Mathf.Sin(degrees * Mathf.Deg2Rad) * radius);

    // ---------------- Building a stage ----------------

    void BuildStage(StageDef s)
    {
        stage = s;
        // The old world is switched off first, so its walls are out of the physics scene before the new one is measured.
        if (world) { world.gameObject.SetActive(false); Destroy(world.gameObject); }
        if (town) Destroy(town.gameObject);
        world = new GameObject("World: " + s.name).transform;

        BuildLighting();
        NewGrid();
        LayStage();
        Seal();
        PlanBuildings();

        // The ground rolls (GroundHeight.cs). Level where it must be: the start, the exit, the buildings you can enter.
        var flat = new List<Vector4> { new Vector4(StageStart.x, 0f, StageStart.z, 9f) };
        if (ExitPoint != Vector3.zero) flat.Add(new Vector4(ExitPoint.x, 0f, ExitPoint.z, 7f));
        for (int i = 0; i < buildingLots.Count; i++)
        {
            Rect r = buildingLots[i];
            flat.Add(new Vector4(r.center.x, 0f, r.center.y, Mathf.Max(r.width, r.height) * 0.6f));
            // A level step in front of the door too, so the way in is never a bank of earth (on hilly stages it could cut
            // the inside off from the walking plan, and the possessed inside would have no way to the hero).
            if (i < buildingDoors.Count)
            {
                Vector2Int d = buildingDoors[i];
                Vector2 front = r.center + new Vector2(d.x * (r.width * 0.5f + 5f), d.y * (r.height * 0.5f + 5f));
                flat.Add(new Vector4(front.x, 0f, front.y, 6f));
            }
        }
        GroundHeight.Build(grid, grid.act, s.name.GetHashCode(), flat);

        Transform terrain = new GameObject("Terrain").transform;
        terrain.SetParent(world, false);
        grid.BuildMeshes(terrain);
        grid.BuildColliders(terrain);
        DressStreets();

        BuildBuildings();
        Vector3 start = grid.BakeNav(StageStart);
        StageStart = new Vector3(start.x, GroundHeight.Y(start) + 1f, start.z);
        Vector3 exit = grid.Snap(ExitPoint);
        ExitPoint = new Vector3(exit.x, GroundHeight.Y(exit), exit.z);
        lastSafe = StageStart;
        StreetFires(Random.Range(2, 5), grid.act <= 1);   // fires someone lit, in any corner
        ScatterRifts();
        GroundHeight.PlaceAll(world);       // everything that was set up for flat ground goes onto the slopes
        grid.BakeNav(StageStart);           // and the walking plan again, now that things stand where they will stay
        StageGrid.Active = grid;

        map.BuildMap(world, grid, ExitPoint);
        culler = world.gameObject.AddComponent<WorldCuller>();
        culler.focus = () => InTown ? TownOrigin : player ? player.transform.position : Vector3.zero;
        BuildTown();
    }

    void NewGrid()
    {
        StageGrid.Release();        // the last stage's meshes, materials and ground picture
        GroundHeight.Clear();
        grid = new StageGrid();
        grid.act = stage.side ? 6 : stage.act;
        grid.tint = Mathf.Clamp(1.16f - 0.3f * stage.sunIntensity, 0.72f, 1f);      // a high sun bleaches pale ground: hold it back
        segs.Clear();
        segsPainted = 0;
        gridSealed = false;
        lampsEvery = 30f;
        carCount = stage.cars * 2;
        StageStart = new Vector3(0f, 1f, 0f);
        ExitPoint = Vector3.zero;

        Color g = stage.ground;
        Color[] c = grid.colors;
        c[(int)Cell.Void] = Color.Lerp(g, Color.black, 0.5f);
        c[(int)Cell.Ground] = g;
        c[(int)Cell.Ground2] = Color.Lerp(g, Color.black, 0.1f);
        c[(int)Cell.Road] = stage.road;
        c[(int)Cell.Walk] = stage.sidewalk;
        c[(int)Cell.Dirt] = Color.Lerp(g, new Color(0.45f, 0.36f, 0.25f), 0.65f);
        c[(int)Cell.Wood] = new Color(0.42f, 0.32f, 0.2f);
        c[(int)Cell.Shallow] = new Color(0.2f, 0.36f, 0.34f);
        c[(int)Cell.Water] = new Color(0.1f, 0.2f, 0.26f);
        c[(int)Cell.Lava] = new Color(1f, 0.36f, 0.05f);
        c[(int)Cell.Block] = Color.Lerp(stage.road, Color.black, 0.35f);
        c[(int)Cell.Cliff] = new Color(0.5f, 0.38f, 0.28f);
        c[(int)Cell.Field] = new Color(0.42f, 0.58f, 0.18f);
        c[(int)Cell.Hedge] = new Color(0.16f, 0.36f, 0.14f);
        c[(int)Cell.Wall] = new Color(0.55f, 0.55f, 0.52f);
        c[(int)Cell.Pit] = Color.Lerp(g, Color.black, 0.6f);
        grid.glow[(int)Cell.Lava] = 1.15f;
        grid.heights[(int)Cell.Field] = 2.2f;
        grid.heights[(int)Cell.Hedge] = 1.8f;
        grid.heights[(int)Cell.Wall] = 1.5f;
        grid.heights[(int)Cell.Cliff] = 1.3f;
        grid.heights[(int)Cell.Block] = 0.6f;
        grid.borderHeight = 1.3f;
        grid.borderColor = Color.Lerp(stage.sidewalk, Color.black, 0.35f);
    }

    // A street is only noted down here; all of them are painted together, sidewalks first and roadways on top,
    // so that crossings come out clean.
    void Street(Vector3 a, Vector3 b, float road = 10f, float walk = 3f, bool paved = true, bool lamps = true)
    {
        segs.Add(new Seg { a = a, b = b, road = road, walk = walk, paved = paved, lamps = lamps });
    }

    void StreetPath(float road, float walk, bool paved, bool lamps, params Vector3[] pts)
    {
        for (int i = 0; i + 1 < pts.Length; i++) Street(pts[i], pts[i + 1], road, walk, paved, lamps);
    }

    void PaintStreets()
    {
        for (int i = segsPainted; i < segs.Count; i++)
            if (segs[i].walk > 0f) grid.Line(segs[i].a, segs[i].b, segs[i].road + segs[i].walk * 2f, Cell.Walk);
        for (int i = segsPainted; i < segs.Count; i++)
            grid.Line(segs[i].a, segs[i].b, segs[i].road, segs[i].paved ? Cell.Road : Cell.Dirt);
        segsPainted = segs.Count;
    }

    // Painting is over: from here on a layout only places things.
    void Seal()
    {
        if (gridSealed) return;
        gridSealed = true;
        PaintStreets();
        grid.Finish();
    }

    float lampsEvery = 30f;
    int carCount;
    public Vector3 TestCrossing;        // one of the zebra crossings of the stage (for the development pictures)

    // Lane paint, street lamps and abandoned cars along the streets the layout noted down.
    void DressStreets()
    {
        var paint = new QuadBatch();
        for (int i = 0; i < segs.Count; i++)
        {
            Seg s = segs[i];
            if (!s.paved) continue;
            Vector3 d = s.b - s.a;
            float len = d.magnitude;
            if (len < 6f) continue;
            d /= len;
            float yaw = YawTo(d);
            for (float t = 3f; t < len - 2f; t += 5.5f)
            {
                Vector3 p = s.a + d * t;
                if (InAnotherRoad(p, i)) continue;
                paint.AddFlat(p, 0.16f, 2.4f, yaw, 0.012f);
            }
        }
        // Zebra crossings: where a street runs into another one, a band of stripes is painted across it just before the junction.
        var crossings = new List<Vector3>();
        for (int i = 0; i < segs.Count; i++)
        {
            Seg s = segs[i];
            if (!s.paved || s.road < 5f) continue;
            Vector3 d = s.b - s.a;
            float len = d.magnitude;
            if (len < 12f) continue;
            d /= len;
            float yaw = YawTo(d);
            Vector3 side = new Vector3(d.z, 0f, -d.x);
            bool was = InAnotherRoad(s.a + d * 0.5f, i);
            for (float t = 1f; t < len; t += 0.5f)
            {
                bool now = InAnotherRoad(s.a + d * t, i);
                if (now == was) continue;
                Vector3 c = s.a + d * (now ? t - 2.2f : t + 1.7f);
                was = now;
                float along = Vector3.Dot(c - s.a, d);
                if (along < 1.5f || along > len - 1.5f || InAnotherRoad(c, i) || grid.At(c) != Cell.Road) continue;
                bool taken = false;
                foreach (Vector3 o in crossings) if ((o - c).sqrMagnitude < 9f) taken = true;
                if (taken) continue;
                crossings.Add(c);
                for (float w = -(s.road * 0.5f - 0.55f); w <= s.road * 0.5f - 0.5f; w += 0.95f)
                    if (grid.At(c + side * w) == Cell.Road) paint.AddFlat(c + side * w, 0.5f, 2.4f, yaw, 0.012f);
            }
        }
        TestCrossing = crossings.Count > 0 ? crossings[crossings.Count / 2] : Vector3.zero;
        paint.Build(world, "Lane Paint", StageGrid.Mat(new Color(0.85f, 0.85f, 0.78f)), false);

        Color pole = new Color(0.15f, 0.15f, 0.17f);
        for (int i = 0; i < segs.Count; i++)
        {
            Seg s = segs[i];
            if (!s.lamps) continue;
            Vector3 d = s.b - s.a;
            float len = d.magnitude;
            if (len < 20f) continue;
            d /= len;
            Vector3 side = new Vector3(d.z, 0f, -d.x);
            int n = 0;
            for (float t = 10f; t < len - 6f; t += lampsEvery, n++)
            {
                float sgn = n % 2 == 0 ? 1f : -1f;
                Vector3 p = s.a + d * t + side * sgn * (s.road * 0.5f + 0.9f);
                if (!grid.Walkable(p) || InAnotherRoad(p, i)) continue;
                Lamp(p, -side * sgn, pole);
            }
        }

        ScatterCars(carCount);
    }

    bool InAnotherRoad(Vector3 p, int self)
    {
        for (int j = 0; j < segs.Count; j++)
        {
            if (j == self) continue;
            Seg o = segs[j];
            Vector3 ab = o.b - o.a;
            float len2 = ab.sqrMagnitude;
            float t = len2 < 0.001f ? 0f : Mathf.Clamp01(Vector3.Dot(p - o.a, ab) / len2);
            if (Flat(p - (o.a + ab * t)).sqrMagnitude < o.road * o.road * 0.25f) return true;
        }
        return false;
    }

    readonly List<Vector3> carSpots = new List<Vector3>();

    void ScatterCars(int count)
    {
        carSpots.Clear();
        if (segs.Count == 0 || (cars.Length == 0 && regionCars.Count == 0)) return;
        float total = 0f;
        foreach (Seg s in segs) total += (s.b - s.a).magnitude;
        int made = 0;
        for (int t = 0; t < count * 4 && made < count; t++)
        {
            float pick = Random.Range(0f, total);
            Seg s = segs[0];
            foreach (Seg o in segs)
            {
                s = o;
                pick -= (o.b - o.a).magnitude;
                if (pick <= 0f) break;
            }
            Vector3 d = s.b - s.a;
            float len = d.magnitude;
            if (len < 12f || s.road < 7f) continue;
            d /= len;
            Vector3 side = new Vector3(d.z, 0f, -d.x);
            Vector3 p = s.a + d * Random.Range(5f, len - 5f) + side * (s.road * 0.5f - 1.5f) * (Random.value < 0.5f ? -1f : 1f);
            Cell c = grid.At(p);
            if (c != Cell.Road && c != Cell.Dirt) continue;
            if (Flat(p - StageStart).sqrMagnitude < 12f * 12f || Flat(p - ExitPoint).sqrMagnitude < 8f * 8f) continue;
            bool close = false;
            foreach (Vector3 q in carSpots) if ((q - p).sqrMagnitude < 8f * 8f) { close = true; break; }
            if (close) continue;
            float yaw = YawTo(d) + (Random.value < 0.5f ? 0f : 180f);
            yaw += Random.value < 0.3f ? Random.Range(-60f, 60f) : Random.Range(-8f, 8f);
            if (CarAt(p, yaw)) made++;
        }
    }

    GameObject CarAt(Vector3 pos, float yaw)
    {
        GameObject prefab = PickCar();
        if (!prefab) return null;
        GameObject car = ModelUtil.Spawn(prefab, prefab.name, world);
        ModelUtil.FitLength(car, prefab.name == "Camper" ? 5.4f : prefab.name == "Pickup" ? 5.2f : 4.6f);
        ModelUtil.AddBoxCollider(car);
        car.AddComponent<Fadeable>();
        // The kit's cars point along +z when unturned.
        car.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        ModelUtil.PlaceOnGround(car, pos, 0f);
        carSpots.Add(pos);
        return car;
    }

    // ---------------- Buildings ----------------

    GameObject PickBuilding(int minStories, int maxStories)
    {
        var fits = new List<GameObject>();
        foreach (GameObject b in buildings)
        {
            int st = Stories(b.name);
            if (st >= minStories && st <= maxStories) fits.Add(b);
        }
        if (fits.Count == 0) return buildings.Length > 0 ? buildings[Random.Range(0, buildings.Length)] : null;
        return fits[Random.Range(0, fits.Count)];
    }

    GameObject NamedBuilding(string part)
    {
        foreach (GameObject b in buildings) if (b.name.Contains(part)) return b;
        return null;
    }

    // One building with its front on the line that starts at 'origin' and runs 'along', looking toward 'facing'.
    // Returns null (and builds nothing) when it is wider than the room that is left.
    GameObject PlaceFacade(GameObject prefab, float height, Vector3 origin, Vector3 along, Vector3 facing, float room, out float width)
    {
        width = 0f;
        if (!prefab) return null;
        GameObject b = ModelUtil.Spawn(prefab, prefab.name, world);
        ModelUtil.FitHeight(b, height);
        Bounds bb = ModelUtil.GetBounds(b);
        width = bb.size.x;
        if (width > room)
        {
            b.SetActive(false);
            Destroy(b);
            return null;
        }
        ModelUtil.AddBoxCollider(b);
        b.AddComponent<Fadeable>();
        b.transform.rotation = Quaternion.Euler(0f, YawTo(facing), 0f);
        ModelUtil.PlaceOnGround(b, origin + along * (width * 0.5f) - facing * (bb.size.z * 0.5f), 0f);
        return b;
    }

    static readonly Color[] Brick =
    {
        new Color(0.45f, 0.24f, 0.18f), new Color(0.5f, 0.42f, 0.34f), new Color(0.32f, 0.33f, 0.36f), new Color(0.55f, 0.5f, 0.42f), new Color(0.36f, 0.22f, 0.2f),
    };

    // A row of buildings shoulder to shoulder, fronts on the line from 'from' to 'to'. What does not fit at the end is closed with a plain wall.
    void FacadeRow(Vector3 from, Vector3 to, Vector3 facing, int minStories, int maxStories, bool neon = false)
    {
        Vector3 along = to - from;
        float len = along.magnitude;
        if (len < 2f || buildings.Length == 0) return;
        along /= len;
        float cursor = 0f;
        for (int guard = 0; guard < 90 && cursor < len - 1.5f; guard++)
        {
            float room = len - cursor;
            GameObject prefab = PickBuilding(minStories, maxStories);
            GameObject b = PlaceFacade(prefab, Stories(prefab.name) * 3.3f + 1f, from + along * cursor, along, facing, room, out float w);
            if (!b)
            {
                w = Mathf.Min(room, Random.Range(5f, 8f));
                float h = Random.Range(minStories, maxStories + 1) * 3.3f;
                Vector3 c = from + along * (cursor + w * 0.5f) - facing * 4f;
                Vector3 size = Mathf.Abs(along.x) > 0.5f ? new Vector3(w, h, 8f) : new Vector3(8f, h, w);
                Slab(c, size.x, size.y, size.z, Brick[Random.Range(0, Brick.Length)]);
            }
            else if (neon || (stage.dressing == Dressing.City && Random.value < 0.25f)) DecorateFacade(b, along, facing);
            cursor += w + 0.2f;
        }
    }

    // Neon on the casino strip (and now and then in the city).
    void DecorateFacade(GameObject b, Vector3 along, Vector3 facing)
    {
        Bounds bb = ModelUtil.GetBounds(b);
        bool alongX = Mathf.Abs(along.x) > 0.5f;
        Vector3 face = bb.center + facing * ((alongX ? bb.extents.z : bb.extents.x) + 0.08f);
        float w = alongX ? bb.size.x : bb.size.z;
        float h = bb.size.y;
        Color[] hot = { new Color(1f, 0.1f, 0.6f), new Color(0.1f, 0.9f, 1f), new Color(1f, 0.8f, 0.1f), new Color(0.6f, 0.2f, 1f) };
        Color c = hot[Random.Range(0, hot.Length)];
        Vector3 vert = alongX ? new Vector3(0.25f, h * 0.8f, 0.12f) : new Vector3(0.12f, h * 0.8f, 0.25f);
        Props.Neon(world, face + along * (w * 0.5f - 0.4f) + Vector3.up * (-h * 0.05f), vert, c);
        Props.Neon(world, face - along * (w * 0.5f - 0.4f) + Vector3.up * (-h * 0.05f), vert, c);
        Vector3 horiz = alongX ? new Vector3(w * 0.9f, 0.3f, 0.12f) : new Vector3(0.12f, 0.3f, w * 0.9f);
        Props.Neon(world, face + Vector3.up * (h * 0.38f), horiz, hot[Random.Range(0, hot.Length)]);
        if (stage.dressing == Dressing.Casino && Random.value < 0.5f)
            Props.PointLight(world, face + facing * 2f, c, 2.2f, 12f);
    }

    // A city block: closed to the hero, buildings all the way round, a dark roofscape in the middle.
    void CityBlock(float x0, float z0, float x1, float z1, int minStories, int maxStories, bool neon = false)
    {
        grid.Rect(x0, z0, x1, z1, Cell.Block);
        FacadeRow(V(x0, z0), V(x1, z0), Vector3.back, minStories, maxStories, neon);
        FacadeRow(V(x0, z1), V(x1, z1), Vector3.forward, minStories, maxStories, neon);
        if (z1 - z0 > 36f)
        {
            FacadeRow(V(x0, z0 + 15f), V(x0, z1 - 15f), Vector3.left, minStories, maxStories, neon);
            FacadeRow(V(x1, z0 + 15f), V(x1, z1 - 15f), Vector3.right, minStories, maxStories, neon);
        }
        if (x1 - x0 > 24f && z1 - z0 > 24f)
            Props.Part(world, PrimitiveType.Cube, new Vector3((x0 + x1) * 0.5f, 2.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0 - 16f, 5f, z1 - z0 - 16f), new Color(0.13f, 0.13f, 0.15f)).name = "Block Core";
    }

    // The region's own landmark building, its front centred on a point.
    GameObject Landmark(Vector3 frontCenter, Vector3 facing, float scale = 1f)
    {
        if (!landmarks.TryGetValue(Mathf.Clamp(stage.act, 0, 5), out GameObject mark) || !mark) return null;
        GameObject b = ModelUtil.Spawn(mark, mark.name, world);
        ModelUtil.FitHeight(b, LandmarkHeight[Mathf.Clamp(stage.act, 0, LandmarkHeight.Length - 1)] * scale);
        ModelUtil.AddBoxCollider(b);
        b.AddComponent<Fadeable>();
        Bounds bb = ModelUtil.GetBounds(b);
        b.transform.rotation = Quaternion.Euler(0f, YawTo(facing), 0f);
        ModelUtil.PlaceOnGround(b, frontCenter - facing * (bb.size.z * 0.5f), 0f);
        return b;
    }

    // ---------------- Simple shapes for the stage's own structures ----------------

    // A box standing on the ground at 'at'.
    GameObject Slab(Vector3 at, float w, float h, float d, Color color, float yaw = 0f, bool solid = true, float glowing = 0f)
    {
        GameObject g = Props.Part(world, PrimitiveType.Cube, new Vector3(at.x, at.y + h * 0.5f, at.z), new Vector3(w, h, d), color, solid, glowing, new Vector3(0f, yaw, 0f));
        if (h + at.y >= 1.6f) g.AddComponent<Fadeable>();
        return g;
    }

    // A round post or tank standing on the ground at 'at'.
    GameObject Post(Vector3 at, float radius, float h, Color color, bool solid = true, float glowing = 0f)
    {
        GameObject g = Props.Part(world, PrimitiveType.Cylinder, new Vector3(at.x, at.y + h * 0.5f, at.z), new Vector3(radius * 2f, h * 0.5f, radius * 2f), color, solid, glowing);
        if (h + at.y >= 1.6f) g.AddComponent<Fadeable>();
        return g;
    }

    // A highway deck crossing overhead: you walk under it.
    void Overpass(Vector3 center, bool alongZ, float length, float pillarsAt)
    {
        const float up = 9f;
        Transform deck = Props.Group(world, "Overpass", center + Vector3.up * up);
        Color concrete = new Color(0.36f, 0.36f, 0.38f);
        Vector3 size = alongZ ? new Vector3(12f, 1.2f, length) : new Vector3(length, 1.2f, 12f);
        Props.Part(deck, PrimitiveType.Cube, center + Vector3.up * up, size, concrete);
        Vector3 rail = alongZ ? new Vector3(0.4f, 1f, length) : new Vector3(length, 1f, 0.4f);
        Vector3 off = alongZ ? Vector3.right * 5.8f : Vector3.forward * 5.8f;
        Props.Part(deck, PrimitiveType.Cube, center + Vector3.up * (up + 1.1f) + off, rail, concrete * 0.8f);
        Props.Part(deck, PrimitiveType.Cube, center + Vector3.up * (up + 1.1f) - off, rail, concrete * 0.8f);
        deck.gameObject.AddComponent<Fadeable>();
        Vector3 run = alongZ ? Vector3.forward : Vector3.right;
        Vector3 across = alongZ ? Vector3.right : Vector3.forward;
        foreach (int s in new[] { -1, 1 })
            foreach (int a in new[] { -1, 1 })
                Slab(center + run * (s * pillarsAt) + across * (a * 4f), 1.4f, up - 0.6f, 1.4f, concrete * 0.85f);
        Props.PointLight(world, center + Vector3.up * 7.4f, new Color(0.6f, 0.75f, 1f), 1.8f, 14f);
    }

    // ---------------- Scattering ----------------

    // Puts up to 'count' things on random cells of one kind, keeping the start and the exit clear.
    int Scatter(int count, Cell kind, System.Action<Vector3> make, float clear = 1.2f, int minFar = 0, int maxFar = 9)
    {
        Physics.SyncTransforms();
        int made = 0;
        for (int t = 0; t < count * 4 && made < count; t++)
        {
            if (!grid.RandomOf(kind, out Vector3 p, minFar, maxFar)) break;
            if (Flat(p - StageStart).sqrMagnitude < 81f || Flat(p - ExitPoint).sqrMagnitude < 81f) continue;
            if (clear > 0f && Physics.CheckSphere(GroundHeight.At(p) + Vector3.up * (clear + 0.35f), clear)) continue;
            make(p);
            made++;
        }
        return made;
    }

    // Cracks all over the stage, wherever a possessed could climb out and walk to the hero.
    void ScatterRifts()
    {
        var placed = new List<Vector3>();
        int want = Mathf.Clamp(grid.NavCount / 120, 14, 60);
        for (int t = 0; t < 5000 && placed.Count < want; t++)
        {
            Vector3 p = grid.RandomOpen();
            if (Flat(p - StageStart).sqrMagnitude < 15f * 15f) continue;
            if (!grid.Nav(p + Vector3.right * 2f) || !grid.Nav(p - Vector3.right * 2f) || !grid.Nav(p + Vector3.forward * 2f) || !grid.Nav(p - Vector3.forward * 2f)) continue;
            bool close = false;
            foreach (Vector3 q in placed) if ((q - p).sqrMagnitude < 19f * 19f) { close = true; break; }
            if (close) continue;
            placed.Add(p);
            Rift rift = Rift.Create(world, p, Random.Range(0f, 180f), Random.Range(0.8f, 1.4f), grid.colors[(int)grid.At(p)]);
            if (grid.At(p) == Cell.Walk) rift.transform.position += Vector3.up * grid.walkHeight;     // a crack in the pavement lies on the pavement
        }
    }

    // The possessed come out of the nearest cracks that are not right on top of the hero, and that they can walk from.
    Vector3 RiftSpawnPoint()
    {
        Vector3 hero = player.transform.position;
        grid.UpdateFlow(hero);
        var near = new List<Rift>();
        foreach (Rift r in Rift.All)
        {
            if (!r || !world || !r.transform.IsChildOf(world)) continue;
            float d = (r.transform.position - hero).sqrMagnitude;
            if (d > 24f * 24f && d < 58f * 58f && grid.WalkDistance(r.transform.position) < 95f) near.Add(r);
        }
        if (near.Count == 0) return grid.RandomNear(hero, 26f, 46f, out Vector3 away) ? GroundHeight.At(away, 1f) : RandomRoadPoint();
        Rift pick = near[Random.Range(0, near.Count)];
        pick.Flare();
        Vector2 j = Random.insideUnitCircle * 1.2f;
        return pick.transform.position + new Vector3(j.x, 1f, j.y);
    }

    // An open spot near the hero that can be walked from.
    Vector3 RandomRoadPoint()
    {
        Vector3 hero = player.transform.position;
        grid.UpdateFlow(hero);
        if (grid.RandomNear(hero, 12f, 34f, out Vector3 p) || grid.RandomNear(hero, 5f, 14f, out p)) return GroundHeight.At(p, 1f);
        return hero;
    }

    // A spot for things left behind and for trapped civilians: anywhere open, on pavement when the stage has some.
    Vector3 RandomSidewalkPoint()
    {
        bool paved = grid.CountOf(Cell.Walk) > 300;
        for (int t = 0; t < 30; t++)
        {
            Vector3 p = paved && Random.value < 0.7f ? grid.RandomOpen(Cell.Walk) : grid.RandomOpen();
            if (Flat(p - StageStart).sqrMagnitude < 12f * 12f) continue;
            return GroundHeight.At(p, 0.05f);
        }
        return GroundHeight.At(StageStart, 0.05f);
    }

    // Civilians trapped all over the stage.
    void SpawnCivilians(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 pos = RandomSidewalkPoint();
            if (townsfolk.Length > 0)
            {
                Civilian.Spawn(pos, townsfolk[Random.Range(0, townsfolk.Length)], new GameObject[0], true);
                continue;
            }
            bool female = Random.value < 0.5f && femaleBody;
            GameObject body = female ? femaleBody : maleBody;
            string[] styles = female ? new[] { "Hair_Long", "Hair_Buns", "Hair_BuzzedFemale" } : new[] { "Hair_SimpleParted", "Hair_Buzzed", "Hair_Beard", "" };
            GameObject hairModel = Hair(styles[Random.Range(0, styles.Length)]);
            Civilian.Spawn(pos, body, new[] { hairModel });
        }
    }

    // A point the hero can stand on, as close as possible to the one asked for.
    Vector3 SafePoint(Vector3 p)
    {
        if (grid == null) return p;
        Vector3 s = grid.Snap(p);
        return GroundHeight.At(s, 1f);
    }

    // Every frame: the possessed get a fresh way to the hero, and the hero is kept inside the stage whatever happens.
    void MapTick()
    {
        if (grid == null || !player || InTown) return;
        Vector3 p = player.transform.position;
        if (grid.Walkable(p)) lastSafe = p;
        else if (Controller) Controller.Teleport(new Vector3(lastSafe.x, Mathf.Max(lastSafe.y, 1f), lastSafe.z));
        if (Time.time >= nextFlow)
        {
            nextFlow = Time.time + 0.3f;
            grid.UpdateFlow(p);
        }
    }
}
