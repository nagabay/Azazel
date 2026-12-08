using System.Collections.Generic;
using UnityEngine;

// The nineteen stage plans. No two share a shape:
//   1 Midtown: a street grid between closed blocks      2 Underpass: a sunken expressway, no buildings at all
//   3 The Tower: one fenced building site               4 Maple Court: a loop road with cul-de-sacs and lawns
//   5 Strip Mall: a sea of parking                      6 Refinery: tank farms and pipe racks
//   7 Elm Falls: main street, square, rail, creek       8 Corn Sea: a maze cut through corn
//   9 Twister Mill: open prairie split by a river      10 Bayou: islands, boardwalks and fords
//  11 Wharf: a quay, piers and two riverboats          12 Chapel: rings of water around a mound
//  13 Highway: one endless road and three stops        14 Dam: a canyon trail up to the crest
//  15 Area Zero: a geometric base with a runway        16 Vineyard: stacked terraces
//  17 Estates: a ridge road and walled mansions        18 Main Gate: a spiral over lava
//  side quest Casino: one boulevard with forecourts
public partial class GameBootstrap
{
    void LayStage()
    {
        switch (stage.dressing)
        {
            case Dressing.City: LayMidtown(); break;
            case Dressing.Underpass: LayUnderpass(); break;
            case Dressing.Construction: LayTower(); break;
            case Dressing.Lawns: LayMapleCourt(); break;
            case Dressing.StripMall: LayStripMall(); break;
            case Dressing.Refinery: LayRefinery(); break;
            case Dressing.SmallTown: LayElmFalls(); break;
            case Dressing.CornFields: LayCornSea(); break;
            case Dressing.Storm: LayTwisterMill(); break;
            case Dressing.Bayou: LayBayou(); break;
            case Dressing.Wharf: LayWharf(); break;
            case Dressing.Chapel: LayChapel(); break;
            case Dressing.Highway: LayHighway(); break;
            case Dressing.Dam: LayDam(); break;
            case Dressing.SecretBase: LayAreaZero(); break;
            case Dressing.Casino: LayCasino(); break;
            case Dressing.Vineyard: LayVineyard(); break;
            case Dressing.Estates: LayEstates(); break;
            default: LayMainGate(); break;
        }
    }

    static readonly Color Leaves = new Color(0.2f, 0.4f, 0.15f);
    static readonly Color Concrete = new Color(0.5f, 0.5f, 0.5f);
    static readonly Color White = new Color(0.86f, 0.85f, 0.8f);

    void StartAt(float x, float z) => StageStart = new Vector3(x, 1f, z);
    void ExitAt(float x, float z) => ExitPoint = new Vector3(x, 0f, z);
    void PlantTree(Vector3 p) => Props.Tree(world, p, Leaves * Random.Range(0.85f, 1.15f), Random.Range(0.9f, 1.35f));

    // ================= ACT 1: THE CITY =================

    // 1. Midtown Panic: avenues and cross streets between closed blocks of tall buildings, one open square.
    void LayMidtown()
    {
        float[] ax = { -160f, -80f, 0f, 80f, 160f };
        float[] sz = { -120f, -40f, 40f, 120f };
        grid.colors[(int)Cell.Block] = new Color(0.07f, 0.07f, 0.08f);
        grid.Rect(-200, -200, 200, 200, Cell.Block);
        foreach (float x in ax) Street(V(x, sz[0]), V(x, sz[3]));
        foreach (float z in sz) Street(V(ax[0], z), V(ax[4], z));
        PaintStreets();
        grid.Rect(-72, -32, -8, 32, Cell.Walk);                 // Halden Square
        grid.Disc(V(-40, -14), 7f, Cell.Water);
        StartAt(-160, -120);
        ExitAt(160, 120);
        carCount = 46;
        Seal();

        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 3; j++)
            {
                if (i == 1 && j == 1) continue;
                CityBlock(ax[i] + 8f, sz[j] + 8f, ax[i + 1] - 8f, sz[j + 1] - 8f, 3, 9);
            }
        // The city goes on beyond the last streets: a closed wall of buildings all round.
        FacadeRow(V(-168, -128), V(-168, 128), Vector3.right, 4, 9);
        FacadeRow(V(168, -128), V(168, 128), Vector3.left, 4, 9);
        FacadeRow(V(-168, -128), V(168, -128), Vector3.forward, 4, 9);
        FacadeRow(V(-168, 128), V(168, 128), Vector3.back, 4, 9);

        Landmark(V(-40, 10), Vector3.back);                     // the theater looks over the square
        if (!Props.Fountain(world, V(-40, -14), 14f, true)) Post(V(-40, -14), 1.2f, 3.4f, Concrete);
        Props.PointLight(world, new Vector3(-40f, 4f, -14f), new Color(0.4f, 0.8f, 1f), 2.5f, 16f);
        foreach (float x in new[] { -66f, -52f, -28f, -14f })
        {
            PlantTree(V(x, -27));
            if (!Props.Long(world, "Bench", V(x, -4), 2.3f, 90f)) Slab(V(x, -4), 2.4f, 0.5f, 0.7f, new Color(0.3f, 0.22f, 0.15f));
        }
        if (KerbClutter(40) == 0) Scatter(26, Cell.Walk, p => Slab(p, 0.9f, 1.1f, 0.9f, new Color(0.1f, 0.25f, 0.15f)), 0.6f);   // hydrants, mailboxes, news boxes, bins at the kerb
        KerbBenches(12);
        KerbLong("BusStop", 3.6f, 1.1f, 6);
        KerbFoodTrucks(6);                                       // lunch abandoned mid-order
        Scatter(14, Cell.Walk, p => Props.Long(world, "Dumpster", p, 2.1f, Random.Range(0, 4) * 90f), 1.4f);
        Scatter(10, Cell.Walk, p => Props.Long(world, "Rubble", p, Random.Range(2.5f, 4f), Random.Range(0f, 360f)), 1.6f);
    }

    // 2. Downtown Underpass: a sunken expressway bending under the interchange. Concrete, pillars, a dead traffic jam; not one building.
    void LayUnderpass()
    {
        grid.colors[(int)Cell.Cliff] = new Color(0.38f, 0.38f, 0.4f);
        grid.heights[(int)Cell.Cliff] = 1.5f;
        grid.colors[(int)Cell.Water] = new Color(0.1f, 0.16f, 0.14f);
        grid.Rect(-200, -200, 200, 200, Cell.Cliff);
        StreetPath(22f, 3f, true, true, V(-186, -120), V(-60, -120), V(-60, -10), V(70, -10), V(70, 100), V(186, 100));
        PaintStreets();
        grid.Rect(-150, -106, -84, -56, Cell.Walk);             // commuter parking
        grid.Rect(-10, -80, 50, -24, Cell.Road);                // bus depot
        grid.Rect(84, 20, 150, 72, Cell.Walk);                  // maintenance yard
        grid.Line(V(-44, 18), V(54, 18), 10f, Cell.Water);      // storm canal
        grid.Line(V(-60, 32), V(70, 32), 6f, Cell.Walk);        // the walkway along it
        grid.Rect(-66, 0, -54, 35, Cell.Walk);
        StartAt(-178, -120);
        ExitAt(178, 100);
        carCount = 70;
        lampsEvery = 26f;
        Seal();

        Overpass(V(-160, -120), true, 76f, 12.6f);
        Overpass(V(-100, -120), true, 76f, 12.6f);
        Overpass(V(-60, -82), false, 76f, 12.6f);
        Overpass(V(-60, -46), false, 76f, 12.6f);
        Overpass(V(-22, -10), true, 76f, 12.6f);
        Overpass(V(32, -10), true, 76f, 12.6f);
        Overpass(V(70, 34), false, 76f, 12.6f);
        Overpass(V(70, 72), false, 76f, 12.6f);
        Overpass(V(112, 100), true, 76f, 12.6f);
        Overpass(V(152, 100), true, 76f, 12.6f);

        Color bus = new Color(0.85f, 0.7f, 0.15f);
        for (int i = 0; i < 5; i++) if (!Props.Long(world, "SchoolBus", V(i * 10f, -56), 11f, 0f)) Slab(V(i * 10f, -56), 2.7f, 3.2f, 11f, i % 2 == 0 ? bus : White);
        for (float x = -144f; x <= -90f; x += 6f)
            foreach (float z in new[] { -98f, -80f, -64f })
                if (Random.value < 0.4f) CarAt(V(x, z), Random.value < 0.5f ? 0f : 180f);
        for (int i = 0; i < 6; i++) if (!Props.Long(world, "Container", V(92 + i * 9f, 64), 6f, 0f)) Slab(V(92 + i * 9f, 64), 2.5f, 2.6f, 6f, Brick[i % Brick.Length]);
        if (!Props.Long(world, "SiteOffice", V(140, 30), 9f, 90f)) Slab(V(140, 30), 9f, 3f, 5f, White);
        Scatter(18, Cell.Walk, p => Props.Long(world, "Rubble", p, Random.Range(2.5f, 4.5f), Random.Range(0f, 360f)), 1.6f);
        KerbFoodTrucks(4);
        Scatter(10, Cell.Walk, p => Props.Long(world, "Dumpster", p, 2.1f, Random.Range(0, 4) * 90f), 1.4f);
        Scatter(50, Cell.Walk, p => Props.Cone(world, p), 0.4f);
        Scatter(24, Cell.Walk, p => { if (!Props.Long(world, "JerseyBarrier", p, 2.8f, Random.Range(0f, 180f))) Slab(p, 2.6f, 0.9f, 0.6f, Concrete, Random.Range(0f, 180f)); }, 1.2f);    // concrete barriers knocked about
    }

    // 3. The Unfinished Tower: one great fenced building site. The skeleton of the tower stands in the middle; a pit, cranes, a container yard.
    void LayTower()
    {
        grid.colors[(int)Cell.Dirt] = new Color(0.36f, 0.3f, 0.22f);
        grid.colors[(int)Cell.Pit] = new Color(0.16f, 0.13f, 0.1f);
        grid.borderHeight = 1.5f;
        grid.borderColor = new Color(0.72f, 0.58f, 0.34f);      // plywood hoarding
        grid.Rect(-150, -140, 150, 140, Cell.Dirt);
        grid.Rect(-44, -44, 44, 44, Cell.Walk);                 // the tower's ground slab
        grid.Disc(V(-92, 82), 34f, Cell.Pit);                   // the excavation next door
        Street(V(-150, 0), V(-44, 0), 9f, 0f, false, false);
        Street(V(44, 0), V(150, 0), 9f, 0f, false, false);
        Street(V(0, -140), V(0, -44), 9f, 0f, false, false);
        Street(V(0, 44), V(0, 140), 9f, 0f, false, false);
        StartAt(-142, 0);
        ExitAt(128, -126);
        carCount = 10;
        Seal();

        Color steel = new Color(0.42f, 0.42f, 0.44f);
        for (float x = -40f; x <= 40f; x += 16f)
            for (float z = -40f; z <= 40f; z += 16f)
                Slab(V(x, z), 1.3f, 13.4f, 1.3f, steel);
        Transform floors = Props.Group(world, "Tower Floors", Vector3.zero);
        for (int f = 1; f <= 3; f++)
            Props.Part(floors, PrimitiveType.Cube, new Vector3(0f, 4.4f * f, 0f), new Vector3(86f, 0.5f, 86f), Concrete);
        Props.Finish(floors, solid: false);
        Slab(V(0, 0), 9f, 18f, 9f, Concrete * 0.8f);            // the lift core
        foreach (float x in new[] { -30f, 30f })
        {
            Props.Scaffold(world, V(x, 49), 0f, 4);
            Props.Scaffold(world, V(x, -49), 0f, 4);
            Props.Scaffold(world, V(49, x), 90f, 4);
            Props.Scaffold(world, V(-49, x), 90f, 4);
        }
        Props.Crane(world, V(-112, -102), 30f);
        Props.Crane(world, V(106, 96), 200f);

        Color[] box = { new Color(0.7f, 0.2f, 0.15f), new Color(0.15f, 0.35f, 0.6f), new Color(0.2f, 0.5f, 0.3f), new Color(0.8f, 0.55f, 0.1f) };
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++)
            {
                if (Random.value > 0.85f) continue;
                Vector3 p = V(54 + i * 16f, -122 + j * 14f);
                if (Props.Has("Container"))
                {
                    Props.Long(world, "Container", p, 12f, 90f);
                    if (Random.value < 0.4f) Props.Long(world, "Container", p + Vector3.up * 2.9f, 12f, 90f);
                    continue;
                }
                Slab(p, 12f, 2.6f, 2.5f, box[Random.Range(0, box.Length)]);
                if (Random.value < 0.4f) Slab(p + Vector3.up * 2.6f, 12f, 2.6f, 2.5f, box[Random.Range(0, box.Length)]);
            }
        for (int i = 0; i < 3; i++) if (!Props.Long(world, "SiteOffice", V(-132, 14 + i * 8f), 9f, 90f)) Slab(V(-132, 14 + i * 8f), 10f, 2.8f, 3.2f, White);     // site offices
        for (int i = 0; i < 8; i++)
            Props.Pipe(world, new Vector3(70f, 0.5f + (i / 4) * 1f, 60f + (i % 4) * 1.1f), new Vector3(110f, 0.5f + (i / 4) * 1f, 60f + (i % 4) * 1.1f), 0.5f, steel);
        Scatter(14, Cell.Dirt, p => { if (!Props.Long(world, "Rubble", p, Random.Range(3.5f, 5.5f), Random.Range(0f, 360f))) Props.Part(world, PrimitiveType.Sphere, p + Vector3.up * 0.5f, new Vector3(5f, 2.6f, 5f), new Color(0.45f, 0.42f, 0.38f), true); }, 3f);
        Scatter(4, Cell.Dirt, p => Digger(p, Random.Range(0f, 360f)), 4f);
        Scatter(60, Cell.Dirt, p => Props.Cone(world, p), 0.4f);
        foreach (float a in new[] { 20f, 110f, 200f, 290f })
            Props.PointLight(world, V(-92, 82) + Polar(a, 38f) + Vector3.up * 6f, new Color(1f, 0.9f, 0.7f), 2.4f, 22f);
        // The city carries on behind the hoarding.
        FacadeRow(V(-150, 150), V(150, 150), Vector3.back, 4, 9);
        FacadeRow(V(160, -140), V(160, 140), Vector3.left, 4, 9);
    }

    void Digger(Vector3 p, float yaw)
    {
        if (Props.Long(world, "Excavator", p, 8f, yaw)) return;
        Color yellow = new Color(0.9f, 0.68f, 0.1f);
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Slab(p, 3f, 1f, 5f, new Color(0.15f, 0.15f, 0.15f), yaw);
        Slab(p + Vector3.up * 1f, 2.6f, 1.8f, 3f, yellow, yaw);
        Props.Part(world, PrimitiveType.Cube, p + q * new Vector3(0f, 3.4f, 3.2f), new Vector3(0.5f, 0.5f, 5f), yellow, false, 0f, new Vector3(-28f, yaw, 0f));
        Props.Part(world, PrimitiveType.Cube, p + q * new Vector3(0f, 2.6f, 6.2f), new Vector3(0.45f, 0.45f, 4f), yellow, false, 0f, new Vector3(55f, yaw, 0f));
    }

    // ================= ACT 2: THE SUBURBS =================

    // 4. Maple Court: a loop road with five cul-de-sacs, houses on open lawns, a park and a pond in the middle.
    void LayMapleCourt()
    {
        grid.borderHeight = 1.4f;
        grid.borderColor = new Color(0.17f, 0.36f, 0.15f);      // the estate's boundary hedge
        const int n = 28;
        var loop = new Vector3[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float a = i * 360f / n * Mathf.Deg2Rad;
            loop[i] = V(Mathf.Cos(a) * 118f, Mathf.Sin(a) * 84f);
        }
        grid.Path(Cell.Ground, 72f, StageGrid.Any, loop);
        grid.Blob(V(0, 0), 56f, Cell.Ground, 0.2f);
        float[] spurs = { 35f, 145f, 215f, 270f, 325f };
        var ends = new List<Vector3>();
        foreach (float sa in spurs)
        {
            float a = sa * Mathf.Deg2Rad;
            Vector3 p0 = V(Mathf.Cos(a) * 118f, Mathf.Sin(a) * 84f);
            Vector3 end = p0 + p0.normalized * 52f;
            grid.Line(p0, end, 60f, Cell.Ground);
            grid.Disc(end, 30f, Cell.Ground);
            Street(p0, end, 8f, 2f);
            ends.Add(end);
        }
        grid.Line(V(-192, 0), V(-118, 0), 44f, Cell.Ground);
        Street(V(-192, 0), V(-118, 0), 8f, 2f);
        StreetPath(8f, 2f, true, true, loop);
        PaintStreets();
        foreach (Vector3 end in ends)
        {
            grid.Disc(end, 13f, Cell.Walk);
            grid.Disc(end, 10.5f, Cell.Road);
        }
        grid.Blob(V(8, 4), 15f, Cell.Water, 0.3f);
        StartAt(-184, 0);
        ExitAt(ends[0].x, ends[0].z);
        carCount = 22;
        Seal();

        var houses = new List<Vector3>();
        Landmark(V(0, 99), Vector3.back);
        houses.Add(V(0, 106));
        for (int i = 0; i < n; i++)
        {
            Vector3 p = loop[i], o = p.normalized;
            TryHouse(p + o * 19f, p, houses);
            if ((p - o * 19f).magnitude > 72f) TryHouse(p - o * 19f, p, houses);
        }
        for (int e = 0; e < ends.Count; e++)
            foreach (float k in new[] { -75f, 0f, 75f })
                TryHouse(ends[e] + Polar(spurs[e] + k, 23f), ends[e], houses);

        Scatter(150, Cell.Ground, PlantTree, 1.6f);
        Scatter(70, Cell.Void, PlantTree, 0f, 2, 6);
        // The park: a bandstand, benches, swings.
        Post(V(-22, -8), 4f, 0.4f, White);
        foreach (float a in new[] { 0f, 90f, 180f, 270f }) Post(V(-22, -8) + Polar(a + 45f, 3.2f), 0.15f, 3f, White, false);
        Props.Part(world, PrimitiveType.Cylinder, new Vector3(-22f, 3.2f, -8f), new Vector3(9f, 0.25f, 9f), new Color(0.5f, 0.2f, 0.18f));
        for (int i = 0; i < 6; i++) Slab(V(0, 0) + Polar(i * 60f + 20f, 30f), 2.4f, 0.5f, 0.7f, new Color(0.35f, 0.25f, 0.16f), -(i * 60f + 20f));
        Slab(V(-10, 30), 4f, 2.4f, 0.2f, new Color(0.8f, 0.2f, 0.2f), 20f, false);
    }

    void TryHouse(Vector3 pos, Vector3 toward, List<Vector3> houses)
    {
        Cell c = grid.At(pos);
        if (c != Cell.Ground && c != Cell.Ground2) return;
        foreach (Seg s in segs)
        {
            Vector3 ab = s.b - s.a;
            float t = Mathf.Clamp01(Vector3.Dot(pos - s.a, ab) / Mathf.Max(ab.sqrMagnitude, 0.001f));
            if ((pos - (s.a + ab * t)).magnitude < s.road * 0.5f + s.walk + 6.5f) return;
        }
        foreach (Vector3 h in houses) if ((h - pos).sqrMagnitude < 15f * 15f) return;
        if (Flat(pos - StageStart).magnitude < 14f || Flat(pos - ExitPoint).magnitude < 14f) return;
        houses.Add(pos);
        Color wall = new Color(Random.Range(0.6f, 0.95f), Random.Range(0.6f, 0.9f), Random.Range(0.55f, 0.85f));
        Props.House(world, pos, YawTo(toward - pos) + 180f, wall, new Color(0.3f, 0.25f, 0.25f));
    }

    // 5. Strip Mall Row: a sea of parking in front of one long mall, a big-box store, a gas station, the six-lane road behind.
    void LayStripMall()
    {
        grid.borderHeight = 0.9f;
        grid.borderColor = new Color(0.6f, 0.6f, 0.6f);         // guard rail
        grid.colors[(int)Cell.Block] = new Color(0.14f, 0.14f, 0.15f);
        grid.Rect(-170, -89, 150, -70, Cell.Ground);            // the grass verge
        grid.Rect(-170, -70, 150, 70, Cell.Road);               // the lot
        grid.Rect(-170, 62, 150, 70, Cell.Walk);                // the arcade along the shops
        grid.Rect(142, -40, 150, 62, Cell.Walk);
        grid.Rect(-170, 70, 190, 112, Cell.Block);              // the mall
        grid.Rect(150, -40, 190, 70, Cell.Block);
        grid.Rect(-170, -20, -112, 62, Cell.Block);             // SAVE-MORE, the big box
        Street(V(-192, -100), V(192, -100), 16f, 3f);
        foreach (float x in new[] { -130f, 0f, 112f }) Street(V(x, -100), V(x, -66), 8f, 0f, true, false);
        StartAt(-184, -100);
        ExitAt(136, 54);
        carCount = 30;
        Seal();

        FacadeRow(V(-112, 70), V(150, 70), Vector3.back, 1, 1);
        FacadeRow(V(150, 62), V(150, -38), Vector3.left, 1, 2);
        Slab(V(-141, 21), 58f, 9f, 82f, new Color(0.2f, 0.3f, 0.5f));
        Props.Neon(world, new Vector3(-111.8f, 7f, 21f), new Vector3(0.2f, 1.6f, 40f), new Color(1f, 0.85f, 0.2f));
        Slab(V(-141, 68), 58f, 9f, 8f, new Color(0.2f, 0.3f, 0.5f));

        // Parking: painted bays, and a lot of cars nobody came back for.
        var bays = new QuadBatch();
        foreach (float z in new[] { -52f, -30f, -8f, 14f, 36f })
            for (float x = -100f; x <= 130f; x += 3f)
            {
                bays.AddFlat(V(x - 1.5f, z), 0.12f, 5.2f, 0f, 0.012f);
                if (Mathf.Abs(x) < 7f || Mathf.Abs(x - 112f) < 7f) continue;        // the drive lanes stay open
                if (Random.value < 0.14f) CarAt(V(x, z), Random.value < 0.5f ? 0f : 180f);
            }
        bays.Build(world, "Parking Bays", StageGrid.Mat(new Color(0.85f, 0.85f, 0.78f)), false);
        Color pole = new Color(0.15f, 0.15f, 0.17f);
        foreach (float z in new[] { -41f, 3f, 47f })
            for (float x = -90f; x <= 130f; x += 44f) Lamp(V(x, z), Vector3.right, pole);

        // The gas station.
        Vector3 gas = V(60, -41);
        Props.Part(world, PrimitiveType.Cube, gas + Vector3.up * 5f, new Vector3(22f, 0.6f, 12f), new Color(0.85f, 0.15f, 0.12f)).AddComponent<Fadeable>();
        foreach (int a in new[] { -1, 1 })
            foreach (int b in new[] { -1, 1 })
            {
                Slab(gas + new Vector3(a * 9f, 0f, b * 4f), 0.5f, 5f, 0.5f, White);
                Slab(gas + new Vector3(a * 4.5f, 0f, b * 2f), 0.8f, 1.5f, 0.5f, new Color(0.8f, 0.8f, 0.2f));
            }
        Props.PointLight(world, gas + Vector3.up * 4f, new Color(1f, 0.95f, 0.85f), 2.5f, 18f);
        for (int i = 0; i < 5; i++) Props.Billboard(world, V(-150 + i * 72f, -80), 0f, new Color(Random.value, Random.value * 0.6f, Random.value));
        Scatter(40, Cell.Road, p => Slab(p, 0.6f, 1f, 0.9f, new Color(0.6f, 0.62f, 0.65f), Random.Range(0f, 180f)), 0.7f);     // shopping carts
        Scatter(30, Cell.Ground, PlantTree, 1.6f);
    }

    // 6. The Refinery: tank farms behind low walls, pipe racks overhead, process units, a flare.
    void LayRefinery()
    {
        grid.borderHeight = 1.6f;
        grid.borderColor = new Color(0.42f, 0.44f, 0.42f);      // chain-link fence
        grid.heights[(int)Cell.Wall] = 1f;
        grid.colors[(int)Cell.Block] = new Color(0.2f, 0.18f, 0.15f);
        grid.Rect(-176, -126, 176, 126, Cell.Ground);
        Street(V(-176, 0), V(176, 0), 10f, 0f);
        Street(V(-60, -126), V(-60, 126), 8f, 0f);
        Street(V(70, -126), V(70, 126), 8f, 0f);
        PaintStreets();
        float[,] tanks =
        {
            { -125, 72, 23 }, { -122, -66, 22 }, { 5, 78, 25 }, { 5, -74, 23 }, { 126, 76, 21 }, { 126, -72, 23 }, { 5, -25, 11 }, { 5, 28, 11 }, { 124, -20, 9 },
        };
        for (int i = 0; i < tanks.GetLength(0); i++)
        {
            Vector3 c = V(tanks[i, 0], tanks[i, 1]);
            grid.Disc(c, tanks[i, 2] + 4f, Cell.Wall);
            grid.Disc(c, tanks[i, 2] + 1.5f, Cell.Block);
        }
        grid.Rect(-166, 14, -84, 38, Cell.Block);               // process unit one
        grid.Rect(90, 14, 162, 40, Cell.Block);                 // process unit two
        grid.Blob(V(-124, -112), 9f, Cell.Water, 0.2f);         // an oily pond
        StartAt(-170, 0);
        ExitAt(70, 118);
        carCount = 10;
        Seal();

        for (int i = 0; i < tanks.GetLength(0); i++)
            Props.Tank(world, V(tanks[i, 0], tanks[i, 1]), tanks[i, 2] - 1.5f, Random.Range(8f, 14f));
        Color pipe = new Color(0.6f, 0.55f, 0.45f), rust = new Color(0.5f, 0.3f, 0.18f);
        foreach (float[] u in new[] { new[] { -166f, 14f, -84f, 38f }, new[] { 90f, 14f, 162f, 40f } })
        {
            for (float x = u[0] + 6f; x < u[2] - 4f; x += 9f)
            {
                Post(V(x, (u[1] + u[3]) * 0.5f + Random.Range(-5f, 5f)), Random.Range(1.2f, 2.2f), Random.Range(9f, 18f), pipe);
                Slab(V(x + 4f, u[1] + 6f), 5f, Random.Range(3f, 6f), 6f, rust);
            }
            Props.Pipe(world, new Vector3(u[0], 5f, u[3] - 4f), new Vector3(u[2], 5f, u[3] - 4f), 0.5f, pipe);
            Props.Pipe(world, new Vector3(u[0], 6.2f, u[3] - 6f), new Vector3(u[2], 6.2f, u[3] - 6f), 0.4f, rust);
        }
        // Pipe racks over the main road, on steel legs.
        for (int k = 0; k < 3; k++)
            for (float x = -170f; x < 170f; x += 34f)
                Props.Pipe(world, new Vector3(x, 6f + k * 0.5f, 8.5f + k * 0.9f), new Vector3(x + 34f, 6f + k * 0.5f, 8.5f + k * 0.9f), 0.35f, k == 1 ? rust : pipe);
        for (float x = -170f; x <= 170f; x += 17f) Slab(V(x, 9.4f), 0.4f, 6f, 0.4f, new Color(0.3f, 0.3f, 0.32f));
        // The flare stack.
        Vector3 flare = V(-20, -112);
        Post(flare, 1f, 30f, new Color(0.3f, 0.3f, 0.32f));
        GameObject flame = Props.Part(world, PrimitiveType.Sphere, flare + Vector3.up * 32f, new Vector3(3f, 5f, 3f), new Color(1f, 0.55f, 0.15f), false, 3.5f);
        flame.AddComponent<Flicker>().target = Props.PointLight(world, flare + Vector3.up * 28f, new Color(1f, 0.55f, 0.2f), 3f, 60f);
        for (int i = 0; i < 8; i++) Slab(V(-150 + i * 15f, -118), 12f, 3.2f, 3f, new Color(0.14f, 0.14f, 0.15f));     // tank wagons on the spur
        Scatter(40, Cell.Ground, p => Post(p, 0.35f, 1.1f, new Color(0.2f, 0.35f, 0.6f)), 0.8f);                       // drums
        Scatter(14, Cell.Ground, p => Slab(p, 2.4f, 2.4f, 2.4f, rust, Random.Range(0f, 90f)), 2f);
    }

    // ================= ACT 3: THE HEARTLAND =================

    // 7. Main Street, Elm Falls: one main street of shopfronts, the courthouse square, the railway, a creek, the fairground. Wheat all round.
    void LayElmFalls()
    {
        grid.colors[(int)Cell.Field] = new Color(0.74f, 0.62f, 0.25f);
        grid.heights[(int)Cell.Field] = 1.2f;
        grid.colors[(int)Cell.Water] = new Color(0.2f, 0.36f, 0.45f);
        grid.Rect(-200, -200, 200, 200, Cell.Field);
        grid.Blob(V(0, 0), 150f, Cell.Ground, 0.22f);
        grid.Rect(-150, -100, 150, 100, Cell.Ground);
        grid.Disc(V(105, 0), 44f, Cell.Walk);                   // the square
        grid.Ring(V(105, 0), 29f, 39f, Cell.Road);
        grid.Disc(V(105, 0), 29f, Cell.Ground);
        grid.Line(V(-140, -150), V(-112, 150), 8f, Cell.Dirt, Cell.Ground);     // the railway
        grid.Path(Cell.Water, 9f, StageGrid.Any, V(-190, -70), V(-90, -62), V(0, -78), V(80, -60), V(190, -72));
        grid.Disc(V(40, -118), 22f, Cell.Dirt, Cell.Ground);    // the ball field
        Street(V(-150, 0), V(66, 0), 10f, 4f);
        Street(V(-30, -92), V(-30, 92), 7f, 0f, false, false);
        Street(V(50, -50), V(50, 86), 7f, 0f, false, false);
        PaintStreets();
        grid.Rect(-35, -84, -25, -56, Cell.Wood);               // the bridge
        grid.Rect(96, -76, 108, -52, Cell.Shallow);             // the ford
        StartAt(-146, 0);
        ExitAt(140, 0);
        carCount = 14;
        Seal();

        FacadeRow(V(-100, 9), V(-36, 9), Vector3.back, 1, 2);
        FacadeRow(V(-24, 9), V(44, 9), Vector3.back, 1, 2);
        FacadeRow(V(-100, -9), V(-36, -9), Vector3.forward, 1, 2);
        FacadeRow(V(-24, -9), V(44, -9), Vector3.forward, 1, 2);
        GameObject hall = NamedBuilding("Columns");
        PlaceFacade(hall ? hall : PickBuilding(2, 2), 10f, V(98, -9), Vector3.forward, Vector3.left, 40f, out _);      // the courthouse faces down Main Street
        Post(V(105, 18), 3f, 0.4f, White);
        Props.Part(world, PrimitiveType.Cylinder, new Vector3(105f, 3.3f, 18f), new Vector3(7f, 0.25f, 7f), new Color(0.3f, 0.45f, 0.3f));
        foreach (float a in new[] { 45f, 135f, 225f, 315f }) Post(V(105, 18) + Polar(a, 2.6f), 0.14f, 3.2f, White, false);

        // The railway: rails, wagons, the grain elevator.
        Vector3 r0 = V(-140, -150), r1 = V(-112, 150);
        float ryaw = YawTo(r1 - r0);
        Vector3 rside = Quaternion.Euler(0f, ryaw, 0f) * Vector3.right;
        foreach (float o in new[] { -0.75f, 0.75f })
            Props.Part(world, PrimitiveType.Cube, (r0 + r1) * 0.5f + rside * o + Vector3.up * 0.1f, new Vector3(0.14f, 0.16f, 306f), new Color(0.2f, 0.2f, 0.22f), false, 0f, new Vector3(0f, ryaw, 0f));
        for (int i = 0; i < 4; i++)
            Slab(Vector3.Lerp(r0, r1, 0.52f + i * 0.045f), 3f, 3.6f, 12f, Brick[i % Brick.Length], ryaw);
        Landmark(V(-104, 52), Vector3.back);
        Props.Silo(world, V(-104, 30));
        Props.Silo(world, V(-96, 30));

        foreach (float z in new[] { 30f, 55f, 80f })
        {
            Props.House(world, V(-46, z), YawTo(Vector3.right) + 180f, White, new Color(0.35f, 0.2f, 0.15f));
            Props.House(world, V(-14, z), YawTo(Vector3.left) + 180f, new Color(0.8f, 0.78f, 0.6f), new Color(0.3f, 0.3f, 0.32f));
            Props.House(world, V(34, z), YawTo(Vector3.right) + 180f, new Color(0.7f, 0.8f, 0.85f), new Color(0.35f, 0.2f, 0.15f));
            Props.House(world, V(66, z), YawTo(Vector3.left) + 180f, White, new Color(0.3f, 0.3f, 0.32f));
        }
        Props.Chapel(world, V(-78, -36), 0f);
        // The fairground and the ball field.
        Props.Ring(world, new Vector3(-90f, 1f, -118f), 9f, new Color(1f, 0.5f, 0.2f), 20, 1f);
        Slab(V(-90, -118), 0.6f, 10f, 0.6f, White);
        Color[] tent = { new Color(0.8f, 0.2f, 0.2f), new Color(0.9f, 0.85f, 0.7f), new Color(0.2f, 0.4f, 0.7f) };
        for (int i = 0; i < 7; i++) Slab(V(-128 + i * 11f, -96), 5f, 2.8f, 4f, tent[i % 3]);
        for (int i = 0; i < 3; i++) Slab(V(22 + i * 12f, -146 + i * 1f), 10f, 1.2f + i * 0.6f, 2f, new Color(0.45f, 0.4f, 0.36f));
        Props.Fence(world, V(18, -98), V(62, -98), White, 2.6f);
        Scatter(120, Cell.Ground, PlantTree, 1.6f);
    }

    // 8. The Corn Sea: no streets, no town. A maze of tracks cut through corn taller than a man, a few clearings, one farm at the far corner.
    void LayCornSea()
    {
        grid.colors[(int)Cell.Field] = new Color(0.42f, 0.56f, 0.16f);
        grid.heights[(int)Cell.Field] = 2.3f;
        grid.Rect(-200, -200, 200, 200, Cell.Field);
        const int cols = 5, rows = 4, count = cols * rows;
        var node = new Vector3[count];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
                node[r * cols + c] = V(-150 + c * 75f + Random.Range(-10f, 10f), -120 + r * 80f + Random.Range(-10f, 10f));

        // A wandering walk that reaches every clearing once, then a few extra tracks so there is more than one way round.
        var edges = new List<Vector2Int>();
        var seen = new bool[count];
        var stack = new Stack<int>();
        stack.Push(0);
        seen[0] = true;
        while (stack.Count > 0)
        {
            int cur = stack.Peek(), c = cur % cols, r = cur / cols;
            var opts = new List<int>();
            if (c > 0 && !seen[cur - 1]) opts.Add(cur - 1);
            if (c < cols - 1 && !seen[cur + 1]) opts.Add(cur + 1);
            if (r > 0 && !seen[cur - cols]) opts.Add(cur - cols);
            if (r < rows - 1 && !seen[cur + cols]) opts.Add(cur + cols);
            if (opts.Count == 0) { stack.Pop(); continue; }
            int nx = opts[Random.Range(0, opts.Count)];
            seen[nx] = true;
            edges.Add(new Vector2Int(cur, nx));
            stack.Push(nx);
        }
        for (int k = 0; k < 6; k++)
        {
            int a = Random.Range(0, count);
            int b = a % cols < cols - 1 && Random.value < 0.5f ? a + 1 : a + cols;
            if (b < count) edges.Add(new Vector2Int(a, b));
        }
        foreach (Vector2Int e in edges)
        {
            Vector3 a = node[e.x], b = node[e.y];
            Vector3 mid = (a + b) * 0.5f + V(Random.Range(-9f, 9f), Random.Range(-9f, 9f));
            grid.Line(a, mid, 8f, Cell.Dirt);
            grid.Line(mid, b, 8f, Cell.Dirt);
        }
        for (int i = 0; i < count; i++) grid.Blob(node[i], Random.Range(7f, 11f), Cell.Dirt, 0.3f);

        int far = count - 1, circle = 2 * cols + 2, scare = 3 * cols + 1, pivot = 3, wreck = cols + 1;
        grid.Blob(node[far], 34f, Cell.Ground, 0.15f);              // the farm
        grid.Disc(node[circle], 26f, Cell.Ground);                  // the crop circle
        grid.Ring(node[circle], 9f, 11.5f, Cell.Field, 30f, 330f);
        grid.Ring(node[circle], 17f, 19.5f, Cell.Field, 200f, 500f);
        grid.Blob(node[scare], 15f, Cell.Dirt, 0.25f);
        grid.Disc(node[pivot], 20f, Cell.Ground);
        grid.Blob(node[wreck], 13f, Cell.Dirt, 0.25f);
        StartAt(node[0].x, node[0].z);
        ExitAt(node[far].x - 14f, node[far].z - 14f);
        carCount = 0;
        Seal();

        Vector3 f = node[far];
        Props.Barn(world, f + V(10, 12), 0f);
        Props.Silo(world, f + V(-6, 16));
        Props.House(world, f + V(-16, -2), 90f, White, new Color(0.35f, 0.2f, 0.15f));
        PlantTree(f + V(18, -12));
        CarAt(f + V(2, -8), 40f);
        Scarecrow(node[scare]);
        foreach (float a in new[] { 60f, 180f, 300f }) Scarecrow(node[scare] + Polar(a, 9f));
        // The irrigation pivot: a long pipe on wheels turning about a post.
        Vector3 pv = node[pivot];
        Post(pv, 0.5f, 3.2f, Concrete);
        Props.Pipe(world, pv + Vector3.up * 3f, pv + Polar(25f, 18f) + Vector3.up * 3f, 0.25f, new Color(0.7f, 0.72f, 0.75f));
        for (int i = 1; i <= 3; i++) Slab(pv + Polar(25f, i * 6f), 0.3f, 3f, 2.2f, new Color(0.3f, 0.3f, 0.32f), -25f);
        CarAt(node[wreck], 70f);
        Props.DeadTree(world, node[wreck] + V(5, 3));
        Props.PointLight(world, node[circle] + Vector3.up * 3f, new Color(0.5f, 1f, 0.6f), 2.5f, 26f);
        Scatter(26, Cell.Dirt, p => { if (!Props.HayBale(world, p)) Props.Part(world, PrimitiveType.Cylinder, p + Vector3.up * 0.7f, new Vector3(1.5f, 0.7f, 1.5f), new Color(0.75f, 0.65f, 0.3f), true, 0f, new Vector3(90f, Random.Range(0f, 180f), 0f)); }, 1.4f);   // hay bales
    }

    void Scarecrow(Vector3 p)
    {
        Color straw = new Color(0.7f, 0.6f, 0.3f);
        Slab(p, 0.18f, 2.6f, 0.18f, new Color(0.3f, 0.2f, 0.12f));
        Props.Part(world, PrimitiveType.Cube, p + Vector3.up * 1.9f, new Vector3(2f, 0.16f, 0.16f), new Color(0.3f, 0.2f, 0.12f));
        Props.Part(world, PrimitiveType.Cube, p + Vector3.up * 1.6f, new Vector3(0.7f, 0.9f, 0.3f), new Color(0.4f, 0.25f, 0.2f));
        Props.Part(world, PrimitiveType.Sphere, p + Vector3.up * 2.45f, Vector3.one * 0.5f, straw);
    }

    // 9. Twister Mill: wide open prairie under the storm, torn by the tornado's track and cut in two by a river.
    void LayTwisterMill()
    {
        grid.borderHeight = 1.2f;
        grid.borderColor = new Color(0.2f, 0.22f, 0.16f);       // a dark hedgerow
        grid.colors[(int)Cell.Water] = new Color(0.16f, 0.22f, 0.24f);
        grid.Blob(V(0, 0), 150f, Cell.Ground, 0.2f);
        grid.Rect(-156, -114, 156, 114, Cell.Ground);
        grid.Path(Cell.Dirt, 26f, Cell.Ground, V(-190, -146), V(-80, -60), V(-10, 10), V(60, 40), V(180, 136));    // where the twister went through
        grid.Path(Cell.Water, 14f, StageGrid.Any, V(40, -200), V(20, -100), V(55, -20), V(25, 60), V(50, 200));
        Street(V(-150, 44), V(-52, 44), 7f, 0f, false, false);
        PaintStreets();
        grid.Rect(22, -65, 54, -57, Cell.Wood);                 // the bridge
        grid.Rect(24, 14, 54, 38, Cell.Shallow);                // the ford, where the track crosses
        StartAt(-128, -96);
        ExitAt(132, 98);
        carCount = 4;
        Seal();

        Color[] trailer = { White, new Color(0.6f, 0.7f, 0.75f), new Color(0.75f, 0.7f, 0.55f) };
        for (int i = 0; i < 12; i++)
        {
            Vector3 p = V(-140 + (i % 6) * 15f + Random.Range(-3f, 3f), 30 + (i / 6) * 28f + Random.Range(-3f, 3f));
            GameObject t = Slab(p, 3.2f, 2.8f, 10f, trailer[i % 3], Random.Range(0f, 180f));
            if (i % 4 == 3) t.transform.rotation = Quaternion.Euler(Random.Range(60f, 90f), Random.Range(0f, 180f), 0f);      // thrown on its side
        }
        Landmark(V(120, -34), Vector3.left);
        Props.Silo(world, V(104, -64));
        Props.Silo(world, V(113, -66));
        Props.Barn(world, V(134, -70), 20f);
        // The mill: a tower with four sails, one of them gone.
        Vector3 mill = V(92, 4);
        Slab(mill, 5f, 14f, 5f, new Color(0.4f, 0.33f, 0.25f));
        for (int i = 0; i < 3; i++)
            Props.Part(world, PrimitiveType.Cube, mill + new Vector3(-2.8f, 13f, 0f), new Vector3(0.2f, 15f, 1.4f), White, false, 0f, new Vector3(i * 90f + 20f, 0f, 0f));
        // The water tower, down.
        Props.Part(world, PrimitiveType.Cylinder, new Vector3(-40f, 3f, -70f), new Vector3(7f, 5f, 7f), new Color(0.55f, 0.6f, 0.62f), true, 0f, new Vector3(0f, 30f, 80f)).AddComponent<Fadeable>();
        for (int i = 0; i < 10; i++)
        {
            Vector3 a = V(Random.Range(-140f, 140f), Random.Range(-100f, 100f));
            if (grid.Walkable(a)) Props.Fence(world, a, a + Polar(Random.Range(0f, 360f), Random.Range(6f, 14f)), new Color(0.35f, 0.28f, 0.2f));
        }
        Scatter(70, Cell.Ground, p => Props.DeadTree(world, p), 1.4f);
        Scatter(30, Cell.Dirt, p => Slab(p, Random.Range(1f, 3f), Random.Range(0.3f, 1f), Random.Range(1f, 3f), Brick[Random.Range(0, Brick.Length)], Random.Range(0f, 180f)), 1.6f);    // wreckage
        Scatter(8, Cell.Ground, p => CarAt(p, Random.Range(0f, 360f)), 3f);
        Scatter(50, Cell.Void, p => Props.DeadTree(world, p), 0f, 2, 5);
        sun.gameObject.AddComponent<LightningFlash>();
    }

    // ================= ACT 4: THE DEEP SOUTH =================

    // 10. Bayou Landing: black water everywhere. Mud islands joined by boardwalks and fords; no road, no car, no town.
    void LayBayou()
    {
        grid.colors[(int)Cell.Water] = new Color(0.1f, 0.18f, 0.13f);
        grid.colors[(int)Cell.Shallow] = new Color(0.2f, 0.32f, 0.22f);
        grid.colors[(int)Cell.Void] = new Color(0.07f, 0.12f, 0.09f);
        grid.Rect(-200, -200, 200, 200, Cell.Water);
        float[,] isle =
        {
            { -150, -112, 26 }, { -80, -62, 30 }, { -152, 12, 24 }, { -60, 52, 34 }, { 0, -118, 22 }, { 32, -22, 30 },
            { -12, 126, 26 }, { 92, 72, 32 }, { 112, -92, 28 }, { 160, -12, 24 }, { 150, 132, 27 },
        };
        int[,] walks = { { 0, 1 }, { 1, 3 }, { 2, 3 }, { 3, 6 }, { 5, 7 }, { 7, 10 }, { 8, 9 }, { 4, 8 } };
        int[,] fords = { { 1, 4 }, { 1, 5 }, { 5, 8 }, { 3, 5 }, { 7, 9 }, { 0, 2 }, { 6, 7 } };
        Vector3 Isle(int i) => V(isle[i, 0], isle[i, 1]);
        for (int i = 0; i < fords.GetLength(0); i++) grid.Line(Isle(fords[i, 0]), Isle(fords[i, 1]), 12f, Cell.Shallow);
        for (int i = 0; i < walks.GetLength(0); i++) grid.Line(Isle(walks[i, 0]), Isle(walks[i, 1]), 6f, Cell.Wood);
        for (int i = 0; i < isle.GetLength(0); i++) grid.Blob(Isle(i), isle[i, 2], Cell.Ground, 0.3f);
        StartAt(-150, -112);
        ExitAt(150, 132);
        carCount = 0;
        Seal();

        Color moss = new Color(0.14f, 0.24f, 0.11f);
        Scatter(95, Cell.Ground, p => Props.Tree(world, p, moss, Random.Range(1.1f, 1.5f), true), 1.6f);
        Scatter(70, Cell.Water, p => Props.Tree(world, p, moss, Random.Range(1.2f, 1.7f), true), 0f, 2, 9);
        Scatter(30, Cell.Shallow, p => Props.DeadTree(world, p), 1.4f);
        Landmark(Isle(3) + V(0, 6), Vector3.back);
        foreach (int i in new[] { 1, 5, 7, 8, 10 })
        {
            Props.Shack(world, Isle(i) + V(Random.Range(-6f, 6f), Random.Range(4f, 9f)), Random.Range(-30f, 30f));
            Props.PointLight(world, Isle(i) + Vector3.up * 3f, new Color(1f, 0.75f, 0.4f), 2f, 16f);
        }
        Props.Dock(world, Isle(0) + V(-4, -20), 180f, 14f);
        Props.Dock(world, Isle(9) + V(14, 0), 90f, 12f);
        // Lantern posts along the boardwalks.
        for (int i = 0; i < walks.GetLength(0); i++)
        {
            Vector3 a = Isle(walks[i, 0]), b = Isle(walks[i, 1]);
            Vector3 mid = (a + b) * 0.5f;
            Vector3 side = Quaternion.Euler(0f, 90f, 0f) * (b - a).normalized * 3.6f;
            Post(mid + side, 0.12f, 2.6f, new Color(0.3f, 0.22f, 0.14f), false);
            Props.PointLight(world, mid + side + Vector3.up * 2.8f, new Color(1f, 0.8f, 0.45f), 1.8f, 12f);
        }
        Scatter(10, Cell.Water, p => Slab(p + Vector3.down * 0.2f, 1.6f, 0.7f, 4.4f, new Color(0.3f, 0.26f, 0.18f), Random.Range(0f, 180f), false), 0f, 1, 3);     // skiffs
    }

    // 11. Riverboat Wharf: the river along one side, a long quay, six piers, two riverboats you can board, warehouses and a market behind.
    void LayWharf()
    {
        grid.colors[(int)Cell.Water] = new Color(0.08f, 0.14f, 0.16f);
        grid.colors[(int)Cell.Block] = new Color(0.16f, 0.12f, 0.1f);
        grid.borderHeight = 1.6f;
        grid.borderColor = new Color(0.4f, 0.22f, 0.17f);       // the brick wall at the back of the yards
        grid.Rect(-200, 40, 200, 200, Cell.Water);
        grid.Rect(-182, -42, 182, 40, Cell.Walk);               // the quay and the alleys
        grid.Rect(-122, -104, 60, -42, Cell.Walk);              // the market
        grid.Rect(60, -112, 182, -42, Cell.Dirt);               // the cargo yard
        grid.Rect(-182, -104, -122, -42, Cell.Dirt);
        float[,] sheds = { { -172, -112 }, { -100, -42 }, { -30, 30 }, { 42, 100 }, { 112, 172 } };
        for (int i = 0; i < 5; i++) grid.Rect(sheds[i, 0], -36, sheds[i, 1], 2, Cell.Block);
        float[,] piers = { { -150, 50 }, { -80, 80 }, { -20, 40 }, { 40, 70 }, { 104, 55 }, { 160, 35 } };
        for (int i = 0; i < 6; i++)
        {
            grid.Rect(piers[i, 0] - 4, 40, piers[i, 0] + 4, 40 + piers[i, 1], Cell.Wood);
            if (i % 2 == 0) grid.Rect(piers[i, 0] - 13, 32 + piers[i, 1], piers[i, 0] + 13, 40 + piers[i, 1], Cell.Wood);
        }
        // Two riverboats: the decks can be walked, the cabins cannot.
        grid.Rect(50, 66, 94, 88, Cell.Wood);
        grid.Rect(44, 74, 50, 78, Cell.Wood);
        grid.Rect(60, 72, 84, 82, Cell.Block);
        grid.Rect(-132, 68, -92, 88, Cell.Wood);
        grid.Rect(-92, 76, -84, 80, Cell.Wood);
        grid.Rect(-124, 74, -100, 82, Cell.Block);
        Street(V(-178, 14), V(178, 14), 10f, 0f);
        StartAt(-166, -74);
        ExitAt(89, 77);
        carCount = 8;
        Seal();

        Color brick = new Color(0.42f, 0.24f, 0.18f), roof = new Color(0.2f, 0.2f, 0.22f);
        for (int i = 0; i < 5; i++)
        {
            float cx = (sheds[i, 0] + sheds[i, 1]) * 0.5f, w = sheds[i, 1] - sheds[i, 0];
            Slab(V(cx, -17), w, 8f, 38f, i % 2 == 0 ? brick : brick * 0.8f);
            Props.Part(world, PrimitiveType.Cube, new Vector3(cx, 8.6f, -17f), new Vector3(w, 1.2f, 30f), roof).AddComponent<Fadeable>();
            Props.Neon(world, new Vector3(cx, 6.4f, 2.1f), new Vector3(w * 0.5f, 0.5f, 0.12f), new Color(1f, 0.7f, 0.3f));
        }
        Riverboat(V(72, 77), 44f);
        Riverboat(V(-112, 78), 40f);
        Landmark(V(-30, -100), Vector3.forward);
        Color[] awning = { new Color(0.7f, 0.2f, 0.2f), new Color(0.85f, 0.8f, 0.6f), new Color(0.2f, 0.45f, 0.35f) };
        for (int i = 0; i < 12; i++)
        {
            Vector3 p = V(-106 + (i % 6) * 26f, -58 - (i / 6) * 18f);
            Slab(p, 5f, 1f, 2.4f, new Color(0.4f, 0.3f, 0.2f));
            Props.Part(world, PrimitiveType.Cube, p + Vector3.up * 2.8f, new Vector3(5.6f, 0.15f, 3.4f), awning[i % 3], false, 0f, new Vector3(8f, 0f, 0f));
        }
        Scatter(40, Cell.Dirt, p => { if (!Props.Crate(world, p, 1.8f)) Slab(p, 2f, Random.Range(1.2f, 2.4f), 2f, new Color(0.45f, 0.36f, 0.24f), Random.Range(0f, 90f)); }, 1.6f);    // crates
        Scatter(26, Cell.Dirt, p => Slab(p, 2.2f, 1.4f, 1.4f, White * 0.95f), 1.4f);                                                             // cotton bales
        Scatter(34, Cell.Walk, p => Post(p, 0.4f, 1.1f, new Color(0.36f, 0.26f, 0.16f)), 0.8f);                                                  // barrels
        Scatter(16, Cell.Wood, p => Post(p, 0.25f, 1.2f, new Color(0.25f, 0.2f, 0.15f)), 0.7f);                                                  // bollards
    }

    void Riverboat(Vector3 c, float length)
    {
        Color white = White, red = new Color(0.6f, 0.15f, 0.1f);
        Slab(c, length * 0.52f, 3.2f, 9f, white);
        Slab(c + Vector3.up * 3.2f, length * 0.4f, 2.6f, 7f, white * 0.95f);
        Slab(c + Vector3.up * 5.8f, length * 0.18f, 2f, 5f, white);
        Post(c + new Vector3(-3f, 5.8f, 0f), 0.6f, 6f, new Color(0.1f, 0.1f, 0.1f), false);
        Post(c + new Vector3(3f, 5.8f, 0f), 0.6f, 6f, new Color(0.1f, 0.1f, 0.1f), false);
        Props.Part(world, PrimitiveType.Cylinder, c + new Vector3(length * 0.5f + 2f, 2.2f, 0f), new Vector3(5f, 4.5f, 5f), red, false, 0f, new Vector3(90f, 0f, 0f));
        Props.Neon(world, c + new Vector3(0f, 3.1f, -4.6f), new Vector3(length * 0.5f, 0.2f, 0.1f), new Color(1f, 0.8f, 0.4f));
        Props.PointLight(world, c + new Vector3(0f, 4f, -7f), new Color(1f, 0.8f, 0.5f), 2.2f, 18f);
    }

    // 12. The Drowned Chapel: rings. A levee round the outside, deep water, a flooded graveyard to wade through, the chapel on its mound.
    void LayChapel()
    {
        grid.colors[(int)Cell.Water] = new Color(0.1f, 0.17f, 0.13f);
        grid.colors[(int)Cell.Shallow] = new Color(0.22f, 0.3f, 0.22f);
        grid.borderHeight = 1.5f;
        grid.borderColor = new Color(0.1f, 0.2f, 0.1f);         // the swamp closes in behind the levee
        Vector3 o = V(0, 0);
        grid.Disc(o, 150f, Cell.Water);
        grid.Ring(o, 132f, 148f, Cell.Dirt);                    // the levee
        grid.Disc(Polar(0f, 142f), 15f, Cell.Dirt);
        grid.Disc(Polar(180f, 142f), 15f, Cell.Dirt);
        foreach (float a in new[] { 45f, 135f, 225f, 315f }) grid.Line(Polar(a, 134f), Polar(a, 60f), 8f, Cell.Dirt);     // causeways
        grid.Disc(Polar(225f, 96f), 13f, Cell.Shallow);         // one of them has washed out
        grid.Disc(Polar(45f, 100f), 10f, Cell.Shallow);
        grid.Disc(o, 64f, Cell.Shallow);                        // the drowned graveyard
        grid.Blob(o, 28f, Cell.Ground, 0.15f);                  // the mound
        StartAt(-100, -99);
        ExitAt(0, -17);
        carCount = 0;
        Seal();

        Props.Chapel(world, V(0, 6), 0f);
        for (int i = 0; i < 16; i++)
        {
            float a = i * 22.5f + Random.Range(-6f, 6f);
            Props.Gravestones(world, Polar(a, Random.Range(38f, 58f)), 8);
        }
        foreach (float a in new[] { 0f, 90f, 180f, 270f })
        {
            Vector3 p = Polar(a + 10f, 47f);
            Slab(p, 4f, 3.4f, 5f, new Color(0.45f, 0.45f, 0.43f), -a);
            Props.Part(world, PrimitiveType.Cube, p + Vector3.up * 3.7f, new Vector3(4.6f, 0.5f, 5.6f), new Color(0.3f, 0.3f, 0.3f), false, 0f, new Vector3(0f, -a, 0f));
        }
        Color iron = new Color(0.12f, 0.12f, 0.13f);
        for (int i = 0; i < 16; i++)
        {
            if (i % 4 == 1 || i % 4 == 2) continue;      // gaps at the causeways
            Props.Fence(world, Polar(i * 22.5f, 31f), Polar((i + 1) * 22.5f, 31f), iron, 1.5f);
        }
        Scatter(26, Cell.Shallow, p => Props.DeadTree(world, p), 1.4f);
        Scatter(40, Cell.Water, p => Props.DeadTree(world, p), 0f, 2, 9);
        Scatter(60, Cell.Void, p => Props.Tree(world, p, new Color(0.12f, 0.22f, 0.1f), 1.4f, true), 0f, 2, 6);
        for (int i = 0; i < 12; i++)
        {
            Vector3 p = Polar(i * 30f + 15f, 147f);
            Post(p, 0.12f, 2.6f, new Color(0.3f, 0.22f, 0.14f), false);
            Props.PointLight(world, p + Vector3.up * 2.8f, new Color(1f, 0.8f, 0.45f), 1.8f, 14f);
        }
        Props.Shack(world, Polar(0f, 146f), 90f);
        Props.Shack(world, Polar(180f, 146f), -90f);
        Props.PointLight(world, new Vector3(0f, 5f, -4f), new Color(1f, 0.4f, 0.2f), 2.5f, 26f);
    }

    // ================= ACT 5: THE DESERT =================

    // 13. Lonesome Highway: one straight road across the whole map between red mesas, and three places to pull over.
    void LayHighway()
    {
        grid.colors[(int)Cell.Cliff] = new Color(0.62f, 0.38f, 0.26f);
        grid.heights[(int)Cell.Cliff] = 1.5f;
        grid.Rect(-200, -200, 200, 200, Cell.Cliff);
        for (float x = -196f; x < 196f; x += 4f)
        {
            float n = 30f + 22f * Mathf.PerlinNoise(x * 0.021f + 3.3f, 0.7f), s = 30f + 22f * Mathf.PerlinNoise(x * 0.019f + 8.1f, 4.2f);
            grid.Rect(x, -s, x + 4f, n, Cell.Ground);
        }
        grid.Blob(V(-104, 40), 46f, Cell.Ground, 0.2f);         // gas and a diner
        grid.Blob(V(10, -50), 54f, Cell.Ground, 0.2f);          // the motel
        grid.Blob(V(122, 44), 50f, Cell.Ground, 0.2f);          // the drive-in
        grid.Line(V(-196, 0), V(196, 0), 18f, Cell.Dirt);       // the shoulders
        Street(V(-196, 0), V(196, 0), 12f, 0f, true, false);
        StartAt(-188, 0);
        ExitAt(188, 0);
        carCount = 26;
        Seal();

        // The gas station and the diner.
        if (!Landmark(V(-116, 26), Vector3.back)) Slab(V(-116, 32), 12f, 4f, 8f, White);
        Slab(V(-88, 46), 18f, 4f, 7f, new Color(0.75f, 0.78f, 0.8f));
        Props.Neon(world, new Vector3(-88f, 4.6f, 42.4f), new Vector3(14f, 0.8f, 0.15f), new Color(1f, 0.2f, 0.3f));
        Props.Billboard(world, V(-70, 22), 0f, new Color(1f, 0.6f, 0.2f));
        // The motel: three wings round a pool, open to the road.
        Color stucco = new Color(0.85f, 0.7f, 0.55f);
        Slab(V(10, -86), 46f, 3.6f, 7f, stucco);
        Slab(V(-16, -66), 7f, 3.6f, 34f, stucco);
        Slab(V(36, -66), 7f, 3.6f, 34f, stucco);
        Props.Pool(world, V(10, -62));
        Props.Billboard(world, V(-22, -30), 0f, new Color(0.2f, 0.9f, 1f));
        for (int i = 0; i < 5; i++) if (Random.value < 0.7f) CarAt(V(-4 + i * 7f, -74), 0f);
        // The drive-in: the screen, the booth, cars still facing the picture.
        Slab(V(122, 80) + Vector3.up * 3f, 30f, 13f, 1f, White);
        Slab(V(108, 80), 1f, 3f, 1f, Concrete);
        Slab(V(136, 80), 1f, 3f, 1f, Concrete);
        Slab(V(122, 26), 6f, 3f, 5f, new Color(0.5f, 0.3f, 0.25f));
        for (int r = 0; r < 3; r++)
            for (int i = -3; i <= 3; i++)
                if (Random.value < 0.6f) CarAt(V(122 + i * 7f, 62 - r * 11f), 0f);
        // Power poles along the road.
        for (float x = -190f; x <= 190f; x += 38f)
        {
            Slab(V(x, 11.5f), 0.3f, 8f, 0.3f, new Color(0.3f, 0.22f, 0.14f));
            Props.Part(world, PrimitiveType.Cube, new Vector3(x, 7.4f, 11.5f), new Vector3(0.2f, 0.2f, 2.6f), new Color(0.3f, 0.22f, 0.14f));
        }
        for (int i = 0; i < 4; i++) Props.Billboard(world, V(-150 + i * 95f, -15), 0f, new Color(0.9f, 0.75f, 0.4f));
        Scatter(110, Cell.Ground, p => Props.Cactus(world, p), 1.2f);
        Scatter(60, Cell.Ground, p => Props.Rock(world, p, new Color(0.6f, 0.42f, 0.3f)), 1.4f);
        Scatter(50, Cell.Cliff, p => Props.Cactus(world, p + Vector3.up * 1.4f), 0f, 1, 2);
    }

    // 14. Hollow Rock Dam: a trail that winds up a canyon, over the river three times, to the powerhouse and along the top of the dam.
    void LayDam()
    {
        grid.colors[(int)Cell.Cliff] = new Color(0.56f, 0.42f, 0.33f);
        grid.heights[(int)Cell.Cliff] = 1.6f;
        grid.colors[(int)Cell.Water] = new Color(0.16f, 0.36f, 0.42f);
        grid.Rect(-200, -200, 200, 200, Cell.Cliff);
        grid.Path(Cell.Dirt, 14f, StageGrid.Any, V(-150, -150), V(60, -150), V(112, -108), V(60, -50), V(-70, -50), V(-122, -8), V(-80, 52), V(80, 52), V(130, 92), V(130, 138));
        grid.Path(Cell.Dirt, 12f, StageGrid.Any, V(-122, -8), V(-152, 62), V(-140, 138));        // the old mule track: steeper, shorter
        grid.Path(Cell.Dirt, 10f, StageGrid.Any, V(60, -50), V(150, -28));                       // a side canyon
        grid.Disc(V(152, -28), 13f, Cell.Dirt);
        grid.Rect(60, 100, 150, 134, Cell.Walk);                // the powerhouse apron
        grid.Rect(-200, 152, 200, 200, Cell.Water);             // the reservoir
        grid.Rect(-60, 96, 56, 134, Cell.Water, Cell.Cliff);    // the plunge pool
        grid.Path(Cell.Water, 12f, Cell.Cliff, V(0, 96), V(-30, 40), V(30, -20), V(-20, -80), V(10, -140), V(0, -200));
        grid.Path(Cell.Shallow, 12f, Cell.Dirt, V(0, 96), V(-30, 40), V(30, -20), V(-20, -80), V(10, -140), V(0, -200));
        Street(V(-150, 143), V(150, 143), 12f, 2f);             // the road along the crest
        PaintStreets();
        // Where the trail meets the river it wades; three of the crossings have a bridge.
        grid.Rect(-4, -158, 22, -142, Cell.Wood, Cell.Shallow);
        grid.Rect(-12, -58, 22, -42, Cell.Wood, Cell.Shallow);
        grid.Rect(-38, 44, -10, 60, Cell.Wood, Cell.Shallow);
        StartAt(-144, -150);
        ExitAt(-140, 143);
        carCount = 9;
        Seal();

        Slab(V(98, 116), 34f, 10f, 16f, new Color(0.66f, 0.64f, 0.58f));           // the powerhouse
        for (int i = 0; i < 5; i++)
            Props.Part(world, PrimitiveType.Cube, new Vector3(84f + i * 7f, 6f, 107.9f), new Vector3(3f, 3f, 0.1f), new Color(1f, 0.85f, 0.5f), false, 1.2f);
        for (int i = 0; i < 4; i++) Slab(V(130 + (i % 2) * 8f, 108 + (i / 2) * 8f), 3f, 3.4f, 3f, new Color(0.4f, 0.45f, 0.42f));    // transformers
        Props.Fence(world, V(124, 102), V(146, 102), Concrete, 2.2f);
        for (int i = 0; i < 4; i++) Post(V(-90 + i * 60f, 158), 3.2f, 11f, new Color(0.66f, 0.64f, 0.58f), false);                     // intake towers in the lake
        Slab(V(0, 135) + Vector3.down * 0.2f, 122f, 1.4f, 2f, new Color(0.6f, 0.58f, 0.54f));                                          // the parapet above the drop
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = V(-60 + i * 62f, 74);
            if (grid.Walkable(p)) continue;
            Slab(p, 1.6f, 18f, 1.6f, new Color(0.45f, 0.45f, 0.47f));                                                                  // pylons
        }
        Props.Shack(world, V(152, -28), 200f);
        Scatter(14, Cell.Dirt, p => Props.Rock(world, p, new Color(0.56f, 0.42f, 0.32f)), 1.6f);
        Scatter(80, Cell.Cliff, p => Props.Rock(world, p + Vector3.up * 1.5f, new Color(0.5f, 0.38f, 0.3f)), 0f, 1, 2);
        Scatter(40, Cell.Cliff, p => Props.Cactus(world, p + Vector3.up * 1.5f), 0f, 1, 2);
    }

    // 15. Area Zero: drawn with a ruler. A double perimeter, a runway, hangars in a row, barracks in a square, the test site in the middle.
    void LayAreaZero()
    {
        grid.borderHeight = 1.6f;
        grid.borderColor = new Color(0.5f, 0.5f, 0.48f);        // the outer concrete wall
        grid.heights[(int)Cell.Wall] = 1.4f;
        grid.colors[(int)Cell.Wall] = new Color(0.4f, 0.42f, 0.4f);
        grid.colors[(int)Cell.Pit] = new Color(0.5f, 0.08f, 0.05f);
        grid.glow[(int)Cell.Pit] = 1.2f;
        grid.Rect(-172, -152, 172, 152, Cell.Ground);
        grid.Outline(-160, -140, 160, 140, Cell.Wall);          // the inner fence; the patrol road runs between the two
        grid.Rect(-6, -142, 6, -138, Cell.Ground);
        grid.Rect(-6, 138, 6, 142, Cell.Ground);
        grid.Rect(-162, -6, -158, 6, Cell.Ground);
        grid.Rect(158, -6, 162, 6, Cell.Ground);
        grid.Rect(-150, -126, 150, -96, Cell.Road);             // the runway
        grid.Rect(-150, -62, 150, -42, Cell.Walk);              // the apron
        grid.Disc(V(0, 56), 52f, Cell.Walk);                    // the test site
        grid.Disc(V(0, 56), 15f, Cell.Pit);
        grid.Disc(V(-72, 124), 10f, Cell.Walk);                 // helipads
        grid.Disc(V(72, 124), 10f, Cell.Walk);
        Street(V(-100, -96), V(-100, -62), 12f, 0f, true, false);
        Street(V(100, -96), V(100, -62), 12f, 0f, true, false);
        Street(V(0, -42), V(0, 4), 10f, 0f, true, false);
        StartAt(-166, -146);
        ExitAt(0, 128);
        carCount = 10;
        Seal();

        foreach (float x in new[] { -120f, -60f, 0f, 60f, 120f })
            if (x != 0f) Props.Hangar(world, V(x, -24), 0f);
        Color bunker = new Color(0.42f, 0.44f, 0.4f), red = new Color(1f, 0.15f, 0.1f);
        foreach (int a in new[] { -1, 1 })
            foreach (int b in new[] { -1, 1 })
                Slab(V(a * 74f, 56 + b * 40f), 26f, 5f, 14f, bunker);
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = V(0, 56) + Polar(i * 45f, 21f);
            Slab(p, 1f, 6f, 1f, bunker * 0.7f);
            Props.Part(world, PrimitiveType.Sphere, p + Vector3.up * 6.3f, Vector3.one * 0.5f, red, false, 4f);
        }
        Props.Ring(world, new Vector3(0f, 0f, 82f), 9f, red);
        Props.PointLight(world, new Vector3(0f, 4f, 56f), red, 4f, 40f);
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                Slab(V(-146 + i * 22f, 74 + j * 20f), 16f, 3.6f, 7f, new Color(0.5f, 0.48f, 0.4f));      // barracks
        Props.Radar(world, V(132, 112));
        Props.Radar(world, V(142, 66));
        Props.Radar(world, V(112, 128));
        foreach (int a in new[] { -1, 1 })
            foreach (int b in new[] { -1, 1 })
            {
                Vector3 p = V(a * 150f, b * 130f);                                                        // watchtowers
                Slab(p, 1f, 9f, 1f, bunker * 0.7f);
                Slab(p + Vector3.up * 9f, 4f, 2.4f, 4f, bunker);
                Props.PointLight(world, p + Vector3.up * 8f, new Color(1f, 0.95f, 0.8f), 2.2f, 26f);
            }
        // Runway lights and paint.
        var paint = new QuadBatch();
        for (float x = -140f; x <= 140f; x += 14f)
        {
            paint.AddFlat(V(x, -111), 0.5f, 8f, 90f, 0.012f);
            foreach (float z in new[] { -125f, -97f })
                Props.Part(world, PrimitiveType.Cube, new Vector3(x, 0.12f, z), new Vector3(0.3f, 0.24f, 0.3f), new Color(0.3f, 0.7f, 1f), false, 3f);
        }
        paint.Build(world, "Runway Paint", StageGrid.Mat(White), false);
        foreach (int s in new[] { -1, 1 })
        {
            Slab(V(s * 72f, 124), 2.4f, 2.4f, 7f, new Color(0.25f, 0.3f, 0.22f), 30f);                    // helicopters
            Props.Part(world, PrimitiveType.Cube, new Vector3(s * 72f, 2.8f, 124f), new Vector3(11f, 0.1f, 0.5f), new Color(0.1f, 0.1f, 0.1f), false, 0f, new Vector3(0f, 70f, 0f));
        }
        for (int i = 0; i < 6; i++) if (Random.value < 0.7f) CarAt(V(-130 + i * 50f, -52), 90f);
        Scatter(30, Cell.Ground, p => { if (!Props.Crate(world, p, 1.5f)) Slab(p, 2f, 1.4f, 2f, new Color(0.3f, 0.35f, 0.25f), Random.Range(0f, 90f)); }, 1.6f);     // supply crates
        Scatter(40, Cell.Ground, p => Props.Rock(world, p, new Color(0.5f, 0.42f, 0.34f)), 1.4f);
    }

    // Side quest. Lucky Seven Strip: a single wide boulevard, casinos set back behind their forecourts: a lake, a pyramid, a wheel.
    void LayCasino()
    {
        grid.colors[(int)Cell.Block] = new Color(0.06f, 0.05f, 0.08f);
        grid.colors[(int)Cell.Water] = new Color(0.1f, 0.3f, 0.5f);
        grid.Rect(-200, -200, 200, 200, Cell.Block);
        grid.Rect(-112, -172, -19, -80, Cell.Walk);             // the lake forecourt
        grid.Rect(19, -152, 104, -76, Cell.Walk);               // the pyramid forecourt
        grid.Rect(-104, -42, -19, 52, Cell.Walk);               // the wheel
        grid.Rect(19, -46, 94, 56, Cell.Walk);                  // the Lucky Seven
        grid.Disc(V(0, 150), 46f, Cell.Walk);                   // The House
        Street(V(0, -184), V(0, 150), 22f, 8f);
        Street(V(-64, -62), V(64, -62), 10f, 4f);
        Street(V(-64, 72), V(64, 72), 10f, 4f);
        PaintStreets();
        grid.Blob(V(-66, -126), 24f, Cell.Water, 0.12f);
        grid.Rect(44, -132, 84, -92, Cell.Block);               // the pyramid stands here
        StartAt(0, -176);
        ExitAt(0, 164);
        carCount = 40;
        lampsEvery = 22f;
        Seal();

        Color[] hot = { new Color(1f, 0.1f, 0.6f), new Color(0.1f, 0.9f, 1f), new Color(1f, 0.8f, 0.1f), new Color(0.6f, 0.2f, 1f) };
        void Casino(Vector3 at, float w, float h, float d, Color body, Color neon)
        {
            Slab(at, w, h, d, body);
            for (int i = 1; i <= 3; i++)
                Props.Part(world, PrimitiveType.Cube, at + Vector3.up * (h * i / 4f), new Vector3(w + 0.3f, 0.4f, d + 0.3f), neon, false, 3f).name = "Neon";
            Props.PointLight(world, at + new Vector3(0f, 6f, -d * 0.5f - 4f), neon, 2.6f, 24f);
        }
        Casino(V(-150, -126), 50f, 34f, 70f, new Color(0.25f, 0.2f, 0.3f), hot[1]);
        Casino(V(140, -112), 44f, 26f, 60f, new Color(0.3f, 0.22f, 0.12f), hot[2]);
        Casino(V(-140, 6), 44f, 30f, 80f, new Color(0.2f, 0.12f, 0.22f), hot[0]);
        Casino(V(128, 6), 44f, 38f, 90f, new Color(0.3f, 0.08f, 0.1f), hot[2]);
        Casino(V(0, 188), 100f, 30f, 18f, new Color(0.12f, 0.1f, 0.16f), hot[3]);
        // The pyramid.
        for (int i = 0; i < 6; i++)
            Slab(V(64, -112) + Vector3.up * (i * 3.4f), 40f - i * 6.5f, 3.4f, 40f - i * 6.5f, new Color(0.75f, 0.6f, 0.25f) * (1f - i * 0.05f));
        Props.Part(world, PrimitiveType.Cylinder, new Vector3(64f, 60f, -112f), new Vector3(1.2f, 40f, 1.2f), new Color(0.8f, 0.9f, 1f), false, 4f);
        // The wheel.
        Props.Ring(world, new Vector3(-62f, 3f, 6f), 20f, hot[0], 30, 1.6f);
        Slab(V(-62, 6), 1.4f, 24f, 1.4f, White);
        Props.PointLight(world, new Vector3(-62f, 10f, 0f), hot[0], 3f, 34f);
        // The Lucky Seven's sign.
        Slab(V(40, 6) + Vector3.up * 9f, 1.2f, 2.2f, 9f, hot[2], 0f, false, 3f);
        Props.Part(world, PrimitiveType.Cube, new Vector3(40f, 5.2f, 8f), new Vector3(1.2f, 9f, 2.2f), hot[2], false, 3f, new Vector3(-22f, 0f, 0f));
        Slab(V(40, 6), 1.6f, 1.4f, 12f, new Color(0.2f, 0.2f, 0.22f));
        // Small fronts between the giants.
        FacadeRow(V(-19, -80), V(-19, -70), Vector3.right, 1, 2, true);
        FacadeRow(V(-19, 52), V(-19, 64), Vector3.right, 1, 2, true);
        FacadeRow(V(-19, 80), V(-19, 112), Vector3.right, 2, 4, true);
        FacadeRow(V(19, 112), V(19, 80), Vector3.left, 2, 4, true);
        FacadeRow(V(19, 64), V(19, 56), Vector3.left, 1, 2, true);
        for (float z = -170f; z <= 100f; z += 18f)
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 p = V(s * 15f, z);
                if (grid.At(p) == Cell.Walk && !InAnotherRoad(p, -1)) Props.Palm(world, p);
            }
        for (int i = 0; i < 6; i++) Props.Billboard(world, V(i % 2 == 0 ? -17.5f : 17.5f, -150 + i * 52f), 90f, hot[i % 4]);
        Scatter(30, Cell.Walk, p => Slab(p, 0.8f, 1.6f, 0.8f, hot[Random.Range(0, 4)], 0f, true, 1.5f), 0.7f);     // slot machines dragged outside
    }

    // ================= ACT 6: THE VALLEY =================

    // 16. Vineyard Hills: terraces. Six long curved paths between the vines, one above the other, joined at alternate ends; the winery on top.
    void LayVineyard()
    {
        grid.colors[(int)Cell.Field] = new Color(0.3f, 0.42f, 0.2f);
        grid.heights[(int)Cell.Field] = 1.35f;
        grid.Rect(-200, -200, 200, 200, Cell.Field);
        Vector3 c = V(0, -330);
        float[] radius = { 172f, 222f, 272f, 322f, 372f, 422f };
        var half = new float[radius.Length];
        for (int i = 0; i < radius.Length; i++)
        {
            half[i] = Mathf.Min(Mathf.Asin(160f / radius[i]), Mathf.Acos(Mathf.Min(1f, 142f / radius[i]))) * Mathf.Rad2Deg;
            grid.Ring(c, radius[i] - 4f, radius[i] + 4f, Cell.Dirt, 90f - half[i], 90f + half[i]);
        }
        for (int i = 0; i + 1 < radius.Length; i++)
        {
            float a = 90f + (i % 2 == 0 ? -1f : 1f) * (Mathf.Min(half[i], half[i + 1]) - 1.5f);       // east end, then west end, then east...
            grid.Line(c + Polar(a, radius[i]), c + Polar(a, radius[i + 1]), 8f, Cell.Dirt);
        }
        grid.Line(c + Polar(93f, radius[1]), c + Polar(93f, radius[2]), 6f, Cell.Dirt);     // two flights of steps up the middle
        grid.Line(c + Polar(87f, radius[3]), c + Polar(87f, radius[4]), 6f, Cell.Dirt);
        foreach (int i in new[] { 0, 2, 3, 5 })
            grid.Disc(c + Polar(90f + (i % 2 == 0 ? -0.5f : 0.5f) * half[i], radius[i]), 12f, Cell.Dirt);      // landings
        grid.Blob(V(0, 134), 48f, Cell.Ground, 0.12f);          // the winery yard
        Vector3 s0 = c + Polar(90f + half[0] - 3f, radius[0]);
        grid.Disc(s0, 11f, Cell.Dirt);
        StartAt(s0.x, s0.z);
        ExitAt(0, 120);
        carCount = 0;
        Seal();

        if (!Landmark(V(0, 150), Vector3.back)) Slab(V(0, 158), 30f, 8f, 14f, new Color(0.9f, 0.85f, 0.72f));
        Slab(V(-28, 140), 10f, 4f, 16f, new Color(0.9f, 0.85f, 0.72f));
        Slab(V(28, 140), 10f, 4f, 16f, new Color(0.9f, 0.85f, 0.72f));
        Post(V(0, 128), 2.2f, 0.7f, Concrete);
        Post(V(0, 128), 0.4f, 2.2f, Concrete, false);
        for (int i = 0; i < 10; i++) Props.Part(world, PrimitiveType.Cylinder, new Vector3(-20f + (i % 5) * 1.5f, 0.7f + (i / 5) * 1.3f, 112f), new Vector3(1.3f, 0.9f, 1.3f), new Color(0.4f, 0.26f, 0.15f), i < 5, 0f, new Vector3(90f, 0f, 0f));
        foreach (int i in new[] { 0, 2, 3, 5 })
        {
            Vector3 p = c + Polar(90f + (i % 2 == 0 ? -0.5f : 0.5f) * half[i], radius[i]);
            Props.Shack(world, p + V(0, 5), 0f);
            for (int k = 0; k < 4; k++) Slab(p + V(-6 + k * 1.2f, -5), 1f, 0.8f, 1f, new Color(0.45f, 0.36f, 0.24f));
        }
        // Wind machines over the vines, cypresses on the top terrace.
        for (int i = 0; i < 5; i++)
        {
            Vector3 p = c + Polar(70f + i * 10f, radius[1 + i % 4] + 25f);
            Slab(p, 0.4f, 10f, 0.4f, Concrete, 0f, false);
            Props.Part(world, PrimitiveType.Cube, p + Vector3.up * 10f, new Vector3(6f, 0.15f, 0.6f), White, false, 0f, new Vector3(0f, i * 40f, 15f));
        }
        for (float a = 90f - half[5] + 2f; a < 90f + half[5]; a += 2.2f)
        {
            Vector3 p = c + Polar(a, radius[5] + 7f);
            if (!grid.Walkable(p)) Props.Part(world, PrimitiveType.Capsule, p + Vector3.up * 4f, new Vector3(1.6f, 4f, 1.6f), new Color(0.12f, 0.28f, 0.14f)).AddComponent<Fadeable>();
        }
        CarAt(s0 + V(4, 3), 60f);
        Scatter(40, Cell.Dirt, p => { if (!Props.Crate(world, p, 0.9f)) Slab(p, 1f, 0.8f, 1f, new Color(0.45f, 0.36f, 0.24f), Random.Range(0f, 90f)); }, 1f);     // picking crates
        Scatter(14, Cell.Ground, PlantTree, 1.6f);
    }

    // 17. Hilltop Estates: a road winding along the ridge, and five walled estates off it, each with its own folly.
    void LayEstates()
    {
        grid.colors[(int)Cell.Cliff] = new Color(0.52f, 0.47f, 0.28f);
        grid.heights[(int)Cell.Cliff] = 1f;
        grid.colors[(int)Cell.Water] = new Color(0.2f, 0.6f, 0.85f);
        grid.Rect(-200, -200, 200, 200, Cell.Cliff);
        float[,] lot = { { -172, -162, -70, -92 }, { 60, -122, 172, -32 }, { -172, -52, -60, 42 }, { 60, 8, 172, 100 }, { -176, 68, -40, 172 } };
        float[,] gate = { { -70, -127, -36, -127 }, { 60, -77, 14, -77 }, { -60, -5, -26, -5 }, { 60, 54, 28, 54 }, { -40, 116, -6, 116 } };
        for (int i = 0; i < 5; i++)
        {
            grid.Rect(lot[i, 0], lot[i, 1], lot[i, 2], lot[i, 3], Cell.Ground);
            grid.Outline(lot[i, 0], lot[i, 1], lot[i, 2], lot[i, 3], Cell.Hedge);
            Street(V(gate[i, 0], gate[i, 1]), V(gate[i, 2], gate[i, 3]), 7f, 2f, true, false);
        }
        // The hedge maze in the third estate.
        const float mx0 = -166, mz0 = -46, mx1 = -114, mz1 = 36;
        for (int k = 0; k < 3; k++)
        {
            float d = 6f + k * 8f;
            grid.Outline(mx0 + d, mz0 + d, mx1 - d, mz1 - d, Cell.Hedge);
            if (k % 2 == 0) grid.Rect(-143, mz0 + d, -137, mz0 + d + 2f, Cell.Ground);
            else grid.Rect(-143, mz1 - d - 2f, -137, mz1 - d, Cell.Ground);
        }
        grid.Disc(V(118, 62), 20f, Cell.Ground2);               // the putting green
        grid.Blob(V(134, 36), 8f, Cell.Dirt, 0.3f);
        grid.Rect(96, -70, 132, -46, Cell.Walk);                // the tennis court
        grid.Rect(-150, -150, -132, -138, Cell.Water);          // pools
        grid.Rect(-150, 96, -112, 112, Cell.Water);
        StreetPath(9f, 2.5f, true, true, V(-10, -192), V(-40, -130), V(20, -70), V(-30, -10), V(30, 50), V(-10, 110), V(10, 176));
        StartAt(-10, -186);
        ExitAt(-128, 142);
        carCount = 18;
        Seal();

        Color cream = new Color(0.92f, 0.88f, 0.78f), pink = new Color(0.9f, 0.75f, 0.68f), grey = new Color(0.8f, 0.8f, 0.82f);
        Mansion(V(-124, -112), 0f, cream);
        Mansion(V(126, -98), 0f, grey);
        Mansion(V(-86, 6), 90f, pink);
        Mansion(V(120, 22), 0f, cream);
        if (!Landmark(V(-110, 150), Vector3.back, 1.3f)) Mansion(V(-110, 158), 0f, cream);
        Slab(V(114, -58), 0.1f, 1.1f, 20f, White, 0f, false);                                   // the net
        Props.Fence(world, V(96, -72), V(132, -72), new Color(0.2f, 0.3f, 0.2f), 3f);
        Slab(V(118, 62), 0.08f, 2.4f, 0.08f, White, 0f, false);
        Post(V(-140, -5), 1.6f, 0.6f, Concrete);
        Slab(V(-140, -5), 0.8f, 3.2f, 0.8f, White);                                             // the statue at the heart of the maze
        Post(V(-64, 146), 9f, 0.15f, Concrete, false);                                          // the helipad
        Slab(V(-64, 146), 2.4f, 2.4f, 7f, new Color(0.15f, 0.15f, 0.18f), 30f);
        for (int i = 0; i < 6; i++) Slab(V(-152 + i * 8f, 90), 1f, 2.8f, 1f, White);            // a colonnade by the pool
        Scatter(70, Cell.Ground, p => Props.Palm(world, p), 1.2f);
        Scatter(60, Cell.Cliff, p => Props.Palm(world, p), 0f, 1, 2);
        Scatter(20, Cell.Walk, p => Slab(p, 0.9f, 1.1f, 0.9f, new Color(0.15f, 0.2f, 0.15f)), 0.6f);
    }

    void Mansion(Vector3 c, float yaw, Color wall)
    {
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Color roof = new Color(0.65f, 0.3f, 0.2f);
        Slab(c, 24f, 7f, 12f, wall, yaw);
        Slab(c + q * new Vector3(-15f, 0f, 3f), 8f, 5f, 16f, wall * 0.95f, yaw);
        Slab(c + q * new Vector3(15f, 0f, 3f), 8f, 5f, 16f, wall * 0.95f, yaw);
        Props.Part(world, PrimitiveType.Cube, c + Vector3.up * 7.3f, new Vector3(25f, 0.6f, 13f), roof, false, 0f, new Vector3(0f, yaw, 0f)).AddComponent<Fadeable>();
        for (int i = -2; i <= 2; i++)
        {
            Slab(c + q * new Vector3(i * 3.6f, 0f, -7.4f), 0.6f, 5f, 0.6f, White);
            Props.Part(world, PrimitiveType.Cube, c + q * new Vector3(i * 4f, 4.6f, -6.05f), new Vector3(1.6f, 1.6f, 0.08f), new Color(1f, 0.85f, 0.55f), false, 0.8f, new Vector3(0f, yaw, 0f));
        }
        Props.Part(world, PrimitiveType.Cube, c + q * new Vector3(0f, 5.3f, -7.4f), new Vector3(16f, 0.6f, 2.4f), wall, false, 0f, new Vector3(0f, yaw, 0f));
    }

    // 18. The Main Gate: nothing built by anyone. A path of burnt rock spirals in over a lake of fire to the gate itself.
    void LayMainGate()
    {
        grid.colors[(int)Cell.Cliff] = new Color(0.2f, 0.1f, 0.08f);
        grid.heights[(int)Cell.Cliff] = 1.7f;
        grid.colors[(int)Cell.Dirt] = new Color(0.24f, 0.17f, 0.15f);
        grid.colors[(int)Cell.Walk] = new Color(0.13f, 0.11f, 0.12f);
        grid.Rect(-200, -200, 200, 200, Cell.Cliff);
        grid.Disc(V(0, 0), 178f, Cell.Lava);
        float R(float deg) => 162f - 114f * deg / 900f;
        for (float a = 0f; a <= 900f; a += 2f) grid.Disc(Polar(a, R(a)), 9f, Cell.Dirt);
        grid.Line(Polar(140f, R(140f)), Polar(140f, R(500f)), 8f, Cell.Dirt);       // two bridges of rock between the coils
        grid.Line(Polar(300f, R(300f)), Polar(300f, R(660f)), 8f, Cell.Dirt);
        grid.Disc(V(0, 0), 44f, Cell.Walk);                                         // the arena
        StartAt(162, 0);
        ExitAt(0, -14);
        carCount = 0;
        Seal();

        Props.Ring(world, new Vector3(0f, 0f, 10f), 9f, new Color(1f, 0.2f, 0.05f));
        Props.PointLight(world, new Vector3(0f, 6f, 6f), new Color(1f, 0.25f, 0.05f), 4f, 34f);
        Color obsidian = new Color(0.08f, 0.06f, 0.07f), ember = new Color(1f, 0.3f, 0.08f);
        for (float a = 20f; a < 900f; a += 34f)
        {
            Vector3 p = Polar(a, R(a) + 13f);
            if (grid.Walkable(p)) continue;
            Slab(p, 1.6f, Random.Range(6f, 11f), 1.6f, obsidian, a);                // standing stones in the fire
            Props.Part(world, PrimitiveType.Cube, p + Vector3.up * 3f, new Vector3(1.7f, 0.3f, 1.7f), ember, false, 3f, new Vector3(0f, a, 0f));
        }
        for (float a = 0f; a < 900f; a += 70f)
            Props.PointLight(world, Polar(a, R(a) - 12f) + Vector3.up * 2f, ember, 2.4f, 22f);
        for (int i = 0; i < 8; i++) Slab(Polar(i * 45f + 22f, 40f), 2f, 7f, 2f, obsidian, i * 45f);
        Scatter(26, Cell.Dirt, p => Props.DeadTree(world, p), 1.4f);
        Scatter(24, Cell.Dirt, p => Props.Rock(world, p, new Color(0.3f, 0.14f, 0.1f)), 1.4f);
        Scatter(70, Cell.Dirt, p => Props.Part(world, PrimitiveType.Cube, p + Vector3.up * 0.08f, new Vector3(0.7f, 0.1f, 0.14f), White, false, 0f, new Vector3(0f, Random.Range(0f, 180f), 0f)), 0f);    // bones
        Scatter(60, Cell.Cliff, p => Props.Rock(world, p + Vector3.up * 1.6f, new Color(0.25f, 0.12f, 0.1f)), 0f, 1, 3);
    }
}
