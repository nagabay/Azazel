using System.Collections.Generic;
using UnityEngine;

// Buildings you can walk into. Not every building on a stage opens, but a few do: a corner store in the city, a house in the
// suburbs, a barn in the heartland, a shack on the bayou, a trailer in the desert, a villa in the valley. Inside: possessed
// lying in wait (they wake when the hero comes in), and a strongbox with better loot than anything on the street.
// The walls are part of the stage plan (Cell.Wall), so the boundary, the minimap and the way the possessed find the hero
// all know about them; the doorway is a gap in the wall.
public partial class GameBootstrap
{
    readonly List<Rect> buildingLots = new List<Rect>();        // world x/z of each building, walls included
    readonly List<Vector2Int> buildingDoors = new List<Vector2Int>();   // which side the door is on: (dx, dz)
    public static readonly List<Building> Buildings = new List<Building>();
    public const int LotW = 8, LotD = 6;        // in cells (16 x 12 m); even, so the doorway falls exactly on two cells

    // Finds room for the buildings and cuts them into the plan. Runs after the layout is painted, before the ground is drawn.
    void PlanBuildings()
    {
        buildingLots.Clear();
        buildingDoors.Clear();
        PlanLodge();        // stage 1: the Order's lodge by the exit comes first (GameBootstrap.Story1.cs)
        int want = stage.side ? 2 : 2 + Mathf.Min(2, (System.Array.IndexOf(StageDef.All, stage) + 2) / 6);
        Physics.SyncTransforms();
        for (int t = 0; t < 3000 && buildingLots.Count < want; t++)
        {
            Vector3 c = StageGrid.Center(Random.Range(8, StageGrid.N - 8), Random.Range(8, StageGrid.N - 8));
            bool turn = Random.value < 0.5f;
            bool small = t > 1500;          // a smaller building when the big one finds no room
            int lw = small ? 6 : LotW, ld = small ? 6 : LotD;
            int w = turn ? ld : lw, d = turn ? lw : ld;
            int cx0 = StageGrid.C(c.x) - w / 2, cz0 = StageGrid.C(c.z) - d / 2;   // the lot starts on a cell edge
            if (cx0 < 6 || cz0 < 6 || cx0 + w > StageGrid.N - 6 || cz0 + d > StageGrid.N - 6) continue;
            Vector3 lo = StageGrid.Center(cx0, cz0) - new Vector3(1f, 0f, 1f), hi = StageGrid.Center(cx0 + w - 1, cz0 + d - 1) + new Vector3(1f, 0f, 1f);
            Rect r = Rect.MinMaxRect(lo.x, lo.z, hi.x, hi.z);
            Vector2 mid = r.center;
            if ((mid - new Vector2(StageStart.x, StageStart.z)).magnitude < 24f) continue;
            if (ExitPoint != Vector3.zero && (mid - new Vector2(ExitPoint.x, ExitPoint.z)).magnitude < 20f) continue;
            bool far = true;
            foreach (Rect o in buildingLots) if ((o.center - mid).magnitude < 45f) { far = false; break; }
            if (!far) continue;
            // Open ground all round (one cell of margin), no street, no water, nothing standing there yet.
            bool ok = true;
            for (int z = cz0 - 1; z <= cz0 + d && ok; z++)
                for (int x = cx0 - 1; x <= cx0 + w && ok; x++)
                {
                    Cell k = grid.At(StageGrid.Center(x, z));
                    bool edge = x == cx0 - 1 || z == cz0 - 1 || x == cx0 + w || z == cz0 + d;
                    // Late tries in a stage that is nearly all street: a plaza or a wide sidewalk will do.
                    ok = k == Cell.Ground || k == Cell.Ground2 || k == Cell.Dirt || ((edge || t > 2200) && k == Cell.Walk);
                }
            if (!ok) continue;
            // Small things in the way (a tree, a bin, a cone) are cleared; anything big rules the spot out.
            Collider[] hits = Physics.OverlapBox(new Vector3(mid.x, 2f, mid.y), new Vector3(r.width * 0.5f + 1f, 1.8f, r.height * 0.5f + 1f), Quaternion.identity, ~(1 << StageGrid.BoundaryLayer));
            var clear = new HashSet<GameObject>();
            bool big = false;
            foreach (Collider hc in hits)
            {
                Transform top = hc.transform;
                while (top.parent && top.parent != world) top = top.parent;
                if (top.parent != world) { big = true; break; }
                Bounds bb = hc.bounds;
                if (bb.size.x > 5f || bb.size.z > 5f) { big = true; break; }
                clear.Add(top.gameObject);
            }
            if (big) continue;
            foreach (GameObject g in clear) { g.SetActive(false); Destroy(g); }

            // The door faces the start of the stage (that is where the hero comes from), on one of the four sides.
            Vector2 toStart = new Vector2(StageStart.x, StageStart.z) - mid;
            Vector2Int door = Mathf.Abs(toStart.x) > Mathf.Abs(toStart.y) ? new Vector2Int(toStart.x > 0 ? 1 : -1, 0) : new Vector2Int(0, toStart.y > 0 ? 1 : -1);

            // Walls round the edge, floorboards inside, a 4 m gap for the door in the middle of its side.
            grid.Rect(lo.x, lo.z, hi.x, hi.z, Cell.Wall);
            grid.Rect(lo.x + 2f, lo.z + 2f, hi.x - 2f, hi.z - 2f, Cell.Wood);
            Vector2 dm = mid + new Vector2(door.x * r.width * 0.5f, door.y * r.height * 0.5f);
            if (door.x != 0) grid.Rect(dm.x - 1.1f, dm.y - 2f, dm.x + 1.1f, dm.y + 2f, Cell.Wood);
            else grid.Rect(dm.x - 2f, dm.y - 1.1f, dm.x + 2f, dm.y + 1.1f, Cell.Wood);
            buildingLots.Add(r);
            buildingDoors.Add(door);
        }
        if (buildingLots.Count > 0) grid.Finish();
    }

    // The visible building, once the ground is drawn.
    void BuildBuildings()
    {
        Buildings.Clear();
        for (int i = 0; i < buildingLots.Count; i++)
            Buildings.Add(Building.Create(world, buildingLots[i], buildingDoors[i], grid.act, stage.side, i == lodgeLot));
    }

    // Who waits inside, and what they guard. Runs once the spawner is ready.
    void StockBuildings()
    {
        for (int bi = 0; bi < Buildings.Count; bi++)
        {
            Building b = Buildings[bi];
            if (!b || bi == lodgeLot) continue;
            Rect r = b.lot;
            int count = Random.Range(2, 4) + (System.Array.IndexOf(StageDef.All, stage) >= 6 ? 1 : 0);
            for (int k = 0; k < count; k++)
            {
                Vector3 p = new Vector3(Random.Range(r.xMin + 3f, r.xMax - 3f), 0f, Random.Range(r.yMin + 3f, r.yMax - 3f));
                EnemyAI e = spawner.SpawnDormant(GroundHeight.At(p, 1f), Random.value < 0.25f);
                if (e) b.lurkers.Add(e);
            }
            Vector2 back = r.center - new Vector2(b.door.x, b.door.y) * (Mathf.Min(r.width, r.height) * 0.5f - 3f);
            Stash box = Stash.Create(world, new Vector3(back.x, 0f, back.y));
            box.rare = true;
            box.transform.position = GroundHeight.At(box.transform.position, 0.15f);
            b.box = box;
        }
    }

    // A strongbox from inside a building: better than a bag on the street.
    void OpenRareBox(Stash st)
    {
        Vector3 p = st.transform.position;
        DifficultyTier tier = Difficulty.Tier;
        int style = (int)Stats.hero.style;
        Rarity top = Random.value < 0.18f ? Rarity.Legendary : Rarity.Rare;
        LootDrop.Spawn(ItemGenerator.Generate(style, Stats.level + 1, 0.7f + tier.lootLuck, Random.value < 0.6f ? ItemSlot.Weapon : (ItemSlot?)null, top), p + Vector3.right * 0.8f);
        LootDrop.Spawn(ItemGenerator.Generate(style, Stats.level + 1, 0.6f + tier.lootLuck, null, Rarity.Rare), p - Vector3.right * 0.8f);
        if (Random.value < 0.5f) LootDrop.Spawn(RandomWornItem(0.6f + tier.lootLuck), p + Vector3.forward * 0.8f);
        for (int i = 0; i < 3; i++) GoldDrop.Spawn(Mathf.RoundToInt(Random.Range(15, 30) * (1f + tier.rewardBonus) * (1f + 0.15f * Stats.level)), p);
        SoundFX.Play(SoundFX.Loot, p, 0.9f);
        CombatFx.Rise(p, new Color(1f, 0.7f, 0.25f), 18, 0.7f);
        ui.Toast("A strongbox! Somebody hid the good stuff in here.", new Color(1f, 0.8f, 0.4f));
    }
}

// One building you can walk into: walls on the plan's wall cells, a roof that lifts away while the hero is inside,
// furniture that fits the region, a light.
public class Building : MonoBehaviour
{
    public Rect lot;
    public Vector2Int door;
    public readonly List<EnemyAI> lurkers = new List<EnemyAI>();
    public Stash box;
    GameObject roof;
    Transform hero;
    public static Transform player;
    public bool HeroInside { get; private set; }
    public System.Action onHeroEnters;      // a story building's moment (the Order's lodge)

    struct Look { public string name, sign; public Color wall, trim, roof, floor, signColor; }
    static Look For(int act, bool side)
    {
        if (side) return new Look { name = "Back Office", sign = "STAFF ONLY", wall = new Color(0.22f, 0.15f, 0.2f), trim = new Color(0.8f, 0.65f, 0.25f), roof = new Color(0.12f, 0.1f, 0.12f), floor = new Color(0.35f, 0.12f, 0.14f), signColor = new Color(1f, 0.85f, 0.3f) };
        switch (act)
        {
            case 0: return new Look { name = "Corner Store", sign = "DELI 24H", wall = new Color(0.45f, 0.22f, 0.17f), trim = new Color(0.25f, 0.25f, 0.27f), roof = new Color(0.2f, 0.2f, 0.22f), floor = new Color(0.55f, 0.55f, 0.5f), signColor = new Color(0.3f, 1f, 0.5f) };
            case 1: return new Look { name = "House", sign = "SOLD", wall = new Color(0.78f, 0.74f, 0.62f), trim = new Color(0.95f, 0.95f, 0.92f), roof = new Color(0.32f, 0.25f, 0.24f), floor = new Color(0.5f, 0.38f, 0.26f), signColor = new Color(1f, 0.3f, 0.25f) };
            case 2: return new Look { name = "Barn", sign = "FEED & SEED", wall = new Color(0.55f, 0.16f, 0.12f), trim = new Color(0.9f, 0.88f, 0.8f), roof = new Color(0.3f, 0.3f, 0.32f), floor = new Color(0.45f, 0.36f, 0.22f), signColor = new Color(1f, 0.9f, 0.6f) };
            case 3: return new Look { name = "Shack", sign = "BAIT", wall = new Color(0.4f, 0.34f, 0.27f), trim = new Color(0.25f, 0.22f, 0.18f), roof = new Color(0.35f, 0.33f, 0.3f), floor = new Color(0.36f, 0.28f, 0.2f), signColor = new Color(1f, 0.6f, 0.2f) };
            case 4: return new Look { name = "Trailer", sign = "NO VACANCY", wall = new Color(0.82f, 0.8f, 0.74f), trim = new Color(0.55f, 0.32f, 0.2f), roof = new Color(0.6f, 0.58f, 0.55f), floor = new Color(0.4f, 0.36f, 0.3f), signColor = new Color(1f, 0.25f, 0.4f) };
            default: return new Look { name = "Villa", sign = "BODEGA", wall = new Color(0.88f, 0.8f, 0.66f), trim = new Color(0.72f, 0.38f, 0.22f), roof = new Color(0.7f, 0.34f, 0.2f), floor = new Color(0.62f, 0.45f, 0.32f), signColor = new Color(1f, 0.85f, 0.5f) };
        }
    }

    public static Building Create(Transform world, Rect lot, Vector2Int door, int act, bool side, bool lodge = false)
    {
        Look look = For(act, side);
        // The Order's lodge: dark timber, a stone floor, a sign in old gold; furnished by the story, not as a shop.
        if (lodge) look = new Look { name = "Lodge", sign = "THE ORDER", wall = new Color(0.17f, 0.12f, 0.12f), trim = new Color(0.45f, 0.33f, 0.16f), roof = new Color(0.1f, 0.08f, 0.09f), floor = new Color(0.27f, 0.25f, 0.27f), signColor = new Color(0.3f, 0.08f, 0.1f) };
        GameObject root = new GameObject("Building: " + look.name);
        root.transform.SetParent(world, false);
        root.transform.position = new Vector3(lot.center.x, 0f, lot.center.y);
        Building b = root.AddComponent<Building>();
        b.lot = lot;
        b.door = door;
        root.AddComponent<Draped>();          // it stands on its own level patch of ground
        Transform t = root.transform;
        Vector3 c = t.position;
        float w = lot.width, d = lot.height, h = 3.6f, thick = 2.05f;

        GameObject P(PrimitiveType type, Vector3 at, Vector3 size, Color col, float glow = 0f, Vector3 euler = default, bool solid = false) =>
            Props.Part(t, type, c + at, size, col, solid, glow, euler);

        // Floor, then the four walls (each a run of 2 m blocks along the wall cells), leaving the doorway open.
        P(PrimitiveType.Cube, new Vector3(0f, 0.03f, 0f), new Vector3(w - 3.8f, 0.06f, d - 3.8f), look.floor);
        var walls = new List<GameObject>();
        void Wall(Vector3 from, Vector3 to)
        {
            Vector3 mid = (from + to) * 0.5f;
            float len = (to - from).magnitude;
            if (len < 0.1f) return;
            bool alongX = Mathf.Abs(to.x - from.x) > Mathf.Abs(to.z - from.z);
            Vector3 size = alongX ? new Vector3(len, h, thick) : new Vector3(thick, h, len);
            GameObject g = P(PrimitiveType.Cube, mid + Vector3.up * h * 0.5f, size, look.wall);
            walls.Add(g);
            // A trim band along the top, a darker footing along the bottom, and siding lines between.
            // (They hang under the wall, so they fade with it when it hides the hero.)
            P(PrimitiveType.Cube, mid + Vector3.up * (h - 0.15f), size + new Vector3(alongX ? 0f : 0.1f, -h + 0.3f, alongX ? 0.1f : 0f), look.trim).transform.SetParent(g.transform, true);
            P(PrimitiveType.Cube, mid + Vector3.up * 0.3f, size + new Vector3(alongX ? 0f : 0.12f, -h + 0.6f, alongX ? 0.12f : 0f), look.wall * 0.55f).transform.SetParent(g.transform, true);
            for (float y = 1.1f; y < h - 0.4f; y += 0.6f)
                P(PrimitiveType.Cube, mid + Vector3.up * y, size + new Vector3(alongX ? 0f : 0.04f, -h + 0.05f, alongX ? 0.04f : 0f), look.wall * 0.8f).transform.SetParent(g.transform, true);
        }
        float hx = w * 0.5f - 1f, hz = d * 0.5f - 1f;      // centre line of the wall cells
        const float gap = 2f;                               // half the doorway
        Vector3 L(float x, float z) => new Vector3(x, 0f, z);
        // South (-z), north (+z), west (-x), east (+x); the door side is split around the gap.
        if (door == new Vector2Int(0, -1)) { Wall(L(-hx - 1f, -hz), L(-gap, -hz)); Wall(L(gap, -hz), L(hx + 1f, -hz)); } else Wall(L(-hx - 1f, -hz), L(hx + 1f, -hz));
        if (door == new Vector2Int(0, 1)) { Wall(L(-hx - 1f, hz), L(-gap, hz)); Wall(L(gap, hz), L(hx + 1f, hz)); } else Wall(L(-hx - 1f, hz), L(hx + 1f, hz));
        if (door == new Vector2Int(-1, 0)) { Wall(L(-hx, -hz + 1f), L(-hx, -gap)); Wall(L(-hx, gap), L(-hx, hz - 1f)); } else Wall(L(-hx, -hz + 1f), L(-hx, hz - 1f));
        if (door == new Vector2Int(1, 0)) { Wall(L(hx, -hz + 1f), L(hx, -gap)); Wall(L(hx, gap), L(hx, hz - 1f)); } else Wall(L(hx, -hz + 1f), L(hx, hz - 1f));
        foreach (GameObject g in walls) g.AddComponent<Fadeable>();
        foreach (Vector3 corner in new[] { L(-hx, -hz), L(hx, -hz), L(-hx, hz), L(hx, hz) })      // corner posts
            P(PrimitiveType.Cube, corner + Vector3.up * (h * 0.5f + 0.05f), new Vector3(thick + 0.2f, h + 0.1f, thick + 0.2f), look.trim * 0.85f);

        // Over the door: a lintel and the sign. A broken door leans beside the opening.
        Vector3 doorMid = new Vector3(door.x * hx, 0f, door.y * hz);
        Vector3 outward = new Vector3(door.x, 0f, door.y);
        Vector3 across = Vector3.Cross(Vector3.up, outward);
        P(PrimitiveType.Cube, doorMid + Vector3.up * (h - 0.5f), new Vector3(door.x != 0 ? thick : gap * 2f, 1f, door.x != 0 ? gap * 2f : thick), look.wall).AddComponent<Fadeable>();
        P(PrimitiveType.Cube, doorMid + outward * 1.1f + Vector3.up * (h - 0.5f), new Vector3(door.x != 0 ? 0.08f : 3f, 0.55f, door.x != 0 ? 3f : 0.08f), look.signColor, 1.6f);
        TextMesh label = new GameObject("Sign").AddComponent<TextMesh>();
        label.transform.SetParent(t, false);
        label.transform.position = c + doorMid + outward * 1.16f + Vector3.up * (h - 0.5f);
        label.transform.rotation = Quaternion.LookRotation(-outward);
        label.text = look.sign;
        label.anchor = TextAnchor.MiddleCenter;
        label.characterSize = 0.07f;
        label.fontSize = 48;
        label.color = new Color(0.1f, 0.06f, 0.05f);
        P(PrimitiveType.Cube, doorMid + outward * 1.3f + across * (gap + 0.7f) + Vector3.up * 1.1f, new Vector3(door.x != 0 ? 0.1f : 1.1f, 2.1f, door.x != 0 ? 1.1f : 0.1f), look.trim * 0.6f, 0f, new Vector3(door.x != 0 ? 12f : 0f, 0f, door.x != 0 ? 0f : -12f));
        // Boarded windows on the other walls.
        foreach (Vector3 face2 in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
        {
            if (face2 == outward) continue;
            float reach = face2.x != 0f ? hx : hz;
            Vector3 face = face2 * (reach + thick * 0.5f + 0.02f);
            Vector3 along = Vector3.Cross(Vector3.up, face2);
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 at = face + along * k * (face2.x != 0f ? hz : hx) * 0.45f + Vector3.up * 1.8f;
                P(PrimitiveType.Cube, at, face2.x != 0f ? new Vector3(0.05f, 1f, 1.4f) : new Vector3(1.4f, 1f, 0.05f), new Color(0.05f, 0.05f, 0.07f));
                for (int p = 0; p < 2; p++)
                    P(PrimitiveType.Cube, at + face2 * 0.03f + Vector3.up * (p * 0.4f - 0.2f), face2.x != 0f ? new Vector3(0.05f, 0.18f, 1.6f) : new Vector3(1.6f, 0.18f, 0.05f), new Color(0.48f, 0.38f, 0.26f), 0f, face2.x != 0f ? new Vector3(Random.Range(-8f, 8f), 0f, 0f) : new Vector3(0f, 0f, Random.Range(-8f, 8f)));
            }
        }

        // The roof (lifted away while the hero is inside).
        b.roof = P(PrimitiveType.Cube, new Vector3(0f, h + 0.15f, 0f), new Vector3(w + 0.3f, 0.3f, d + 0.3f), look.roof);
        // A light inside: an old fluorescent tube, a little cold and unsteady.
        Light inside = Props.PointLight(t, c + Vector3.up * (h - 0.5f), new Color(0.85f, 0.92f, 1f), 1.4f, Mathf.Max(w, d) * 0.8f);
        P(PrimitiveType.Cube, Vector3.up * (h - 0.1f), new Vector3(1.4f, 0.06f, 0.25f), new Color(0.85f, 0.95f, 1f), 2f).AddComponent<Flicker>().target = inside;

        if (!lodge) Furnish(b, t, c, act, side, w, d, outward, look);
        return b;
    }

    // What stands inside, by region. Everything keeps away from the doorway.
    static void Furnish(Building b, Transform t, Vector3 c, int act, bool side, float w, float d, Vector3 outward, Look look)
    {
        float ix = w * 0.5f - 2.4f, iz = d * 0.5f - 2.4f;     // inner half size
        GameObject P(PrimitiveType type, Vector3 at, Vector3 size, Color col, float glow = 0f, Vector3 euler = default, bool solid = false) =>
            Props.Part(t, type, c + at, size, col, solid, glow, euler);
        Vector3 back = -outward;
        Vector3 across = Vector3.Cross(Vector3.up, outward);
        float depth = Mathf.Abs(outward.x) > 0f ? ix : iz, width = Mathf.Abs(outward.x) > 0f ? iz : ix;
        // Along the back wall: shelves / stalls / racks; along the sides: a counter, crates, beds.
        for (int k = -1; k <= 1; k++)
        {
            Vector3 at = back * (depth - 0.4f) + across * k * width * 0.6f;
            switch (side ? 6 : act)
            {
                case 0:   // shelves of a looted store, a glowing fridge
                    P(PrimitiveType.Cube, at + Vector3.up * 0.9f, Box(outward, 1.6f, 1.8f, 0.5f), new Color(0.6f, 0.62f, 0.66f));
                    if (k == 1) P(PrimitiveType.Cube, at + outward * 0.27f + Vector3.up * 1f, Box(outward, 1.2f, 1.4f, 0.04f), new Color(0.6f, 0.9f, 1f), 1.2f);
                    break;
                case 1:   // a sofa, a TV on a cabinet, a bookcase
                    if (k == 0) { P(PrimitiveType.Cube, at + Vector3.up * 0.4f, Box(outward, 2.2f, 0.8f, 0.9f), new Color(0.35f, 0.4f, 0.5f)); }
                    else P(PrimitiveType.Cube, at + Vector3.up * 1f, Box(outward, 1.1f, 2f, 0.4f), new Color(0.4f, 0.28f, 0.18f));
                    break;
                case 2:   // hay bales and a tractor tyre
                    P(PrimitiveType.Cube, at + Vector3.up * 0.45f, Box(outward, 1.4f, 0.9f, 0.9f), new Color(0.85f, 0.72f, 0.35f));
                    if (k == 0) P(PrimitiveType.Cube, at + outward * 0.9f + Vector3.up * 1.3f, Box(outward, 1.4f, 0.9f, 0.9f), new Color(0.8f, 0.68f, 0.33f));
                    break;
                case 3:   // crates and fishing nets
                    P(PrimitiveType.Cube, at + Vector3.up * 0.4f, Vector3.one * 0.8f, new Color(0.45f, 0.35f, 0.22f), 0f, new Vector3(0f, Random.Range(0f, 40f), 0f));
                    break;
                case 4:   // lockers
                    P(PrimitiveType.Cube, at + Vector3.up * 0.95f, Box(outward, 1.5f, 1.9f, 0.5f), new Color(0.45f, 0.5f, 0.45f));
                    break;
                case 5:   // wine racks
                    P(PrimitiveType.Cube, at + Vector3.up * 1f, Box(outward, 1.6f, 2f, 0.5f), new Color(0.38f, 0.22f, 0.14f));
                    for (int r = 0; r < 3; r++) P(PrimitiveType.Cube, at + outward * 0.26f + Vector3.up * (0.5f + r * 0.5f), Box(outward, 1.4f, 0.08f, 0.02f), new Color(0.25f, 0.05f, 0.08f));
                    break;
                default:  // slot machines
                    P(PrimitiveType.Cube, at + Vector3.up * 0.8f, Box(outward, 0.8f, 1.6f, 0.7f), new Color(0.25f, 0.1f, 0.12f));
                    P(PrimitiveType.Cube, at + outward * 0.36f + Vector3.up * 1.1f, Box(outward, 0.6f, 0.5f, 0.03f), new Color(1f, 0.8f, 0.3f), 1.5f);
                    break;
            }
        }
        // A side counter or table, knocked askew, and junk on the floor.
        Vector3 sideAt = across * (width - 0.6f);
        P(PrimitiveType.Cube, sideAt + Vector3.up * 0.5f, Box(across, 2.4f, 1f, 0.7f), look.trim * 0.8f, 0f, new Vector3(0f, Random.Range(-10f, 10f), 0f));
        for (int k = 0; k < 10; k++)
            P(PrimitiveType.Cube, new Vector3(Random.Range(-ix, ix), 0.07f, Random.Range(-iz, iz)), new Vector3(Random.Range(0.15f, 0.4f), 0.03f, Random.Range(0.2f, 0.45f)), new Color(0.8f, 0.78f, 0.72f) * Random.Range(0.6f, 1f), 0f, new Vector3(0f, Random.Range(0f, 180f), 0f));
    }

    // A box 'width' across the facing, 'height' tall, 'depth' along it.
    static Vector3 Box(Vector3 facing, float width, float height, float depth) =>
        Mathf.Abs(facing.x) > 0.5f ? new Vector3(depth, height, width) : new Vector3(width, height, depth);

    void Update()
    {
        Transform p = player;
        if (!p) return;
        Vector3 at = p.position;
        bool inside = lot.Contains(new Vector2(at.x, at.z));
        if (inside != HeroInside)
        {
            HeroInside = inside;
            if (roof) roof.SetActive(!inside);
            // Wake everyone inside when the hero walks in.
            if (inside) foreach (EnemyAI e in lurkers) if (e && e.dormant) e.wakeRadius = 99f;
            if (inside && onHeroEnters != null) { System.Action a = onHeroEnters; onHeroEnters = null; a(); }
        }
    }
}
