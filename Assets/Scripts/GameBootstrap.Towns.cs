using UnityEngine;

// The safe zone of every region is a place that makes sense there:
//   The City        a floor of an abandoned office tower
//   The Suburbs     a shut-down shopping mall
//   The Heartland   a grain co-op farmyard
//   The Deep South  a bait shop on a bayou dock
//   The Desert      a camp around a campfire        (side quest: the casino's staff lounge)
//   The Valley      a mission winery courtyard
// The camera looks from the south-west, so tall walls stand only on the north (+z) and east (+x) sides.
// The shopkeepers stand at (-10, 11), (0, 12), (10, 11); the hero arrives at (0, -8); the portal is at (0, -12).
public partial class GameBootstrap
{
    Vector3 townO;

    GameObject TP(PrimitiveType type, Vector3 pos, Vector3 scale, Color color, bool solid = false, float glow = 0f, Vector3 euler = default)
        => Props.Part(town, type, townO + pos, scale, color, solid, glow, euler);
    GameObject Box(Vector3 pos, Vector3 scale, Color color, bool solid = false, float glow = 0f, Vector3 euler = default)
        => TP(PrimitiveType.Cube, pos, scale, color, solid, glow, euler);
    GameObject Cyl(Vector3 pos, Vector3 scale, Color color, bool solid = false, float glow = 0f, Vector3 euler = default)
        => TP(PrimitiveType.Cylinder, pos, scale, color, solid, glow, euler);

    // A safe zone's floor: a slab of the given size with a painted surface from Resources/Ground laid over it (one tile every `tile` metres).
    // The colour is held to a middle brightness, so a pale floor under the lamps never burns out to white.
    GameObject Floor(Vector3 pos, Vector3 size, Color c, string picture, float tile)
    {
        float top = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        if (top > 0.5f) c *= 0.5f / top;
        c.a = 1f;
        GameObject g = Box(pos, size, c);
        Texture2D tex = Resources.Load<Texture2D>("Ground/" + picture);
        if (!tex) return g;
        g.name = "Floor (" + picture + ")";
        Material m = g.GetComponent<Renderer>().material;
        m.color = c * 1.2f;
        m.mainTexture = tex;
        m.mainTextureScale = new Vector2(size.x / tile, size.z / tile);
        return g;
    }

    void TownLabel(Vector3 pos, string text, Color color, float size = 0.05f)
    {
        GameObject g = new GameObject("Sign: " + text);
        g.transform.SetParent(town, false);
        g.transform.position = townO + pos;
        TextMesh tm = g.AddComponent<TextMesh>();
        tm.font = UIKit.font;
        g.GetComponent<MeshRenderer>().material = UIKit.font.material;
        tm.text = text;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.fontSize = 64;
        tm.characterSize = size;
        tm.color = color;
        g.AddComponent<FaceCamera>();
    }

    // Signs over the three shopkeepers.
    void ShopSigns(string healer, string guns, string gear)
    {
        // High over the stalls, clear of the names and the "!" marks over the shopkeepers' heads.
        TownLabel(new Vector3(-10f, 6.2f, 13f), healer, new Color(0.6f, 1f, 0.7f));
        TownLabel(new Vector3(0f, 6.2f, 14f), guns, new Color(1f, 0.6f, 0.45f));
        TownLabel(new Vector3(10f, 6.2f, 13f), gear, new Color(0.6f, 0.8f, 1f));
    }

    void Fire(Vector3 at, bool barrel)
    {
        if (barrel && Props.Has("BurnBarrel")) Props.Sculpted(town, "BurnBarrel", townO + at, 1.1f, Random.Range(0f, 360f));
        else if (!barrel && Props.Has("Campfire")) Props.Long(town, "Campfire", townO + at, 2.3f, Random.Range(0f, 360f), false);
        else if (barrel)
            Cyl(at + Vector3.up * 0.5f, new Vector3(0.8f, 0.5f, 0.8f), new Color(0.25f, 0.2f, 0.18f), true);
        else
        {
            // A real campfire: a bed of ash and char, a ring of stones, logs leaning together over the heart of the fire.
            Vector3 o = townO + at;
            Props.Part(town, PrimitiveType.Cylinder, o + Vector3.up * 0.03f, new Vector3(2.3f, 0.03f, 2.3f), new Color(0.09f, 0.08f, 0.08f));
            Props.Part(town, PrimitiveType.Cylinder, o + Vector3.up * 0.05f, new Vector3(1.1f, 0.03f, 1.1f), new Color(1f, 0.4f, 0.08f), glow: 2.5f);
            for (int i = 0; i < 9; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 40f + Random.Range(-8f, 8f), 0f) * Vector3.forward;
                float s = Random.Range(0.3f, 0.46f);
                Props.Part(town, PrimitiveType.Sphere, o + dir * 1.08f + Vector3.up * s * 0.3f, new Vector3(s * 1.2f, s * 0.75f, s), Color.Lerp(new Color(0.34f, 0.33f, 0.35f), new Color(0.2f, 0.19f, 0.2f), Random.value),
                    euler: new Vector3(0f, Random.Range(0f, 180f), 0f));
            }
            for (int i = 0; i < 6; i++)
            {
                float yaw = i * 60f + Random.Range(-10f, 10f);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Props.Part(town, PrimitiveType.Cylinder, o - dir * 0.3f + Vector3.up * 0.44f, new Vector3(0.17f, 0.6f, 0.17f), Color.Lerp(new Color(0.3f, 0.19f, 0.1f), new Color(0.12f, 0.08f, 0.06f), Random.value * 0.7f),
                    euler: new Vector3(36f, yaw, 0f));
            }
        }
        float h = barrel ? 1.05f : 0.3f;
        Light l = Props.PointLight(town, townO + at + Vector3.up * (h + 0.9f), new Color(1f, 0.6f, 0.25f), 2f, 11f);
        GameObject fire = new GameObject("Fire");
        fire.transform.SetParent(town, false);
        fire.transform.position = townO + at + Vector3.up * h;
        FireFx burn = fire.AddComponent<FireFx>();
        burn.size = barrel ? 0.8f : 1.35f;
        burn.aboveGround = h;
        burn.lamp = l;
    }

    void Seats(Vector3 center, float radius, Color color, params float[] angles)
    {
        foreach (float a in angles)
        {
            Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            // A bench: a thick plank on two blocks (the plank is the solid part).
            Vector3 at = center + dir * radius, along = Quaternion.Euler(0f, a + 90f, 0f) * Vector3.right;
            Floor(at + Vector3.up * 0.42f, new Vector3(2.4f, 0.16f, 0.62f), color * 1.5f, "planks", 2.4f).transform.rotation = Quaternion.Euler(0f, a + 90f, 0f);
            Box(at + Vector3.up * 0.25f, new Vector3(2.4f, 0.5f, 0.6f), Color.black, true, euler: new Vector3(0f, a + 90f, 0f)).GetComponent<Renderer>().enabled = false;
            foreach (float e in new[] { -0.85f, 0.85f })
                Box(at + along * e + Vector3.up * 0.17f, new Vector3(0.28f, 0.34f, 0.5f), color * 0.7f, euler: new Vector3(0f, a + 90f, 0f));
        }
    }

    // A crate: boarded sides, and a darker frame of battens round every edge.
    void Crate(Vector3 p, float s, Color c)
    {
        float yaw = Random.Range(0f, 40f);
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 mid = p + Vector3.up * s * 0.5f, e = new Vector3(0f, yaw, 0f);
        GameObject body = Floor(mid, Vector3.one * s, c * 1.3f, "planks", s * 1.5f);
        body.transform.rotation = q;
        body.AddComponent<BoxCollider>();
        Color frame = c * 0.6f; frame.a = 1f;
        float t = s * 0.09f, h = s * 0.5f;
        foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
                Box(mid + q * new Vector3(x * (h - t * 0.3f), 0f, z * (h - t * 0.3f)), new Vector3(t, s + t * 0.4f, t), frame, euler: e);
        foreach (float y in new[] { -1f, 1f })
            foreach (float x in new[] { -1f, 1f })
            {
                Box(mid + q * new Vector3(x * (h - t * 0.3f), y * (h - t * 0.3f), 0f), new Vector3(t, t, s), frame, euler: e);
                Box(mid + q * new Vector3(0f, y * (h - t * 0.3f), x * (h - t * 0.3f)), new Vector3(s, t, t), frame, euler: e);
            }
    }

    void DressTown(Vector3 o)
    {
        townO = o;
        if (stage.side) TownCasinoLounge();
        else switch (stage.act)
        {
            case 0: TownOfficeFloor(); break;
            case 1: TownMall(); break;
            case 2: TownCoop(); break;
            case 3: TownBaitShop(); break;
            case 4: TownDesertCamp(); break;
            default: TownWinery(); break;
        }
    }

    // ---------- The City: 14th floor of an abandoned office tower ----------
    void TownOfficeFloor()
    {
        Color carpet = new Color(0.2f, 0.23f, 0.29f), wall = new Color(0.34f, 0.35f, 0.38f), desk = new Color(0.5f, 0.42f, 0.33f);
        Box(new Vector3(0f, 0.02f, 0f), new Vector3(40f, 0.04f, 36f), carpet);
        // North wall: floor-to-ceiling windows onto the burning city. East wall: solid, with the barricaded stairwell.
        Box(new Vector3(0f, 0.4f, 17.5f), new Vector3(40f, 0.8f, 0.4f), wall, true);
        Box(new Vector3(0f, 4.2f, 17.5f), new Vector3(40f, 0.5f, 0.4f), wall);
        for (int i = -3; i <= 3; i++)
        {
            Box(new Vector3(i * 5.7f, 2.4f, 17.6f), new Vector3(5.3f, 3.2f, 0.08f), new Color(0.12f, 0.2f, 0.4f), glow: 0.9f);
            Box(new Vector3(i * 5.7f + 2.85f, 2.3f, 17.5f), new Vector3(0.3f, 4.4f, 0.45f), wall);
            // Far-off towers and fires seen through the glass.
            Box(new Vector3(i * 5.7f + Random.Range(-1.5f, 1.5f), Random.Range(1.6f, 2.6f), 17.7f), new Vector3(1.1f, Random.Range(1.2f, 2.6f), 0.05f), new Color(0.04f, 0.05f, 0.09f));
            if (i % 2 == 0) Box(new Vector3(i * 5.7f + 1.2f, 1.2f, 17.72f), new Vector3(0.5f, 0.35f, 0.04f), new Color(1f, 0.4f, 0.1f), glow: 3f);
        }
        Box(new Vector3(19.8f, 2.2f, 0f), new Vector3(0.4f, 4.4f, 36f), wall, true).AddComponent<Fadeable>();
        Box(new Vector3(19.5f, 1.1f, -4f), new Vector3(0.15f, 2.2f, 1.3f), new Color(0.45f, 0.1f, 0.1f));                       // stairwell door
        TownLabel(new Vector3(19f, 2.9f, -4f), "STAIRS: SEALED", new Color(1f, 0.4f, 0.3f), 0.03f);
        for (int i = 0; i < 3; i++) Box(new Vector3(19.35f, 0.6f + i * 0.6f, -4f), new Vector3(0.1f, 0.18f, 2.2f), desk, euler: new Vector3(Random.Range(-14f, 14f), 0f, 0f));
        Box(new Vector3(18.6f, 0.45f, -4f), new Vector3(0.9f, 0.9f, 1.6f), new Color(0.3f, 0.3f, 0.32f), true, euler: new Vector3(0f, 12f, 0f));   // filing cabinet shoved against it
        foreach (Vector3 c in new[] { new Vector3(-13f, 0f, 5f), new Vector3(13f, 0f, 5f), new Vector3(-13f, 0f, -10f), new Vector3(13f, 0f, -10f) })
            Box(c + Vector3.up * 2.2f, new Vector3(0.9f, 4.4f, 0.9f), wall, true).AddComponent<Fadeable>();

        // Cubicles, most of them wrecked.
        for (int row = 0; row < 2; row++)
            for (int i = 0; i < 4; i++)
            {
                float side = row == 0 ? -1f : 1f;
                Vector3 p = new Vector3(side * (6.5f + (i % 2) * 5f), 0f, -3f - (i / 2) * 5.5f);
                bool wrecked = Random.value < 0.4f;
                Box(p + new Vector3(0f, 0.65f, 1.1f), new Vector3(2.6f, 1.3f, 0.1f), new Color(0.42f, 0.45f, 0.5f), true);
                Box(p + new Vector3(1.3f * side, 0.65f, 0f), new Vector3(0.1f, 1.3f, 2.2f), new Color(0.42f, 0.45f, 0.5f), true);
                Box(p + new Vector3(0f, 0.72f, 0.55f), new Vector3(2.2f, 0.08f, 0.9f), desk, euler: wrecked ? new Vector3(0f, 0f, 14f) : default);
                if (!wrecked)
                {
                    bool on = Random.value < 0.35f;
                    Box(p + new Vector3(0.2f, 1.05f, 0.8f), new Vector3(0.6f, 0.4f, 0.05f), on ? new Color(0.3f, 0.8f, 1f) : new Color(0.05f, 0.05f, 0.06f), glow: on ? 1.8f : 0f);
                    Box(p + new Vector3(-0.6f, 0.8f, 0.5f), new Vector3(0.3f, 0.06f, 0.4f), Color.white);   // paperwork
                }
                Box(p + new Vector3(0f, 0.35f, -0.4f), new Vector3(0.55f, 0.7f, 0.55f), new Color(0.12f, 0.12f, 0.14f), euler: new Vector3(wrecked ? 80f : 0f, Random.Range(0f, 90f), 0f));
            }
        for (int i = 0; i < 26; i++)   // loose paper on the carpet
            Box(new Vector3(Random.Range(-17f, 17f), 0.045f, Random.Range(-15f, 15f)), new Vector3(0.3f, 0.005f, 0.42f), new Color(0.9f, 0.9f, 0.85f), euler: new Vector3(0f, Random.Range(0f, 180f), 0f));

        // The middle: break-room sofas pulled around a camping lantern and a space heater.
        Vector3 mid = new Vector3(0f, 0f, 1f);
        Box(mid + Vector3.up * 0.22f, new Vector3(1.3f, 0.44f, 1.3f), desk, true);
        GameObject lantern = Cyl(mid + Vector3.up * 0.62f, new Vector3(0.25f, 0.2f, 0.25f), new Color(1f, 0.85f, 0.55f), glow: 3f);
        lantern.AddComponent<Flicker>().target = Props.PointLight(town, townO + mid + Vector3.up * 1.4f, new Color(1f, 0.8f, 0.55f), 2.6f, 14f);
        Seats(mid, 3.1f, new Color(0.3f, 0.2f, 0.22f), 40f, 160f, 280f);
        for (int i = 0; i < 3; i++)   // sleeping bags
            TP(PrimitiveType.Capsule, new Vector3(-4.5f + i * 1.3f, 0.14f, -6.5f), new Vector3(0.6f, 0.95f, 0.22f), new[] { new Color(0.2f, 0.4f, 0.25f), new Color(0.5f, 0.2f, 0.2f), new Color(0.2f, 0.3f, 0.5f) }[i], euler: new Vector3(90f, 12f * i, 0f));

        // Break room, server room, copy room: where the three shopkeepers set up.
        Box(new Vector3(-13.5f, 1f, 15.5f), new Vector3(0.9f, 2f, 0.9f), new Color(0.75f, 0.1f, 0.1f), true);                   // vending machine
        Box(new Vector3(-13.5f, 1.2f, 15.02f), new Vector3(0.7f, 1.1f, 0.05f), new Color(0.9f, 0.95f, 1f), glow: 1.2f);
        Cyl(new Vector3(-6.5f, 0.6f, 15.5f), new Vector3(0.4f, 0.6f, 0.4f), Color.white, true);                                 // water cooler
        Cyl(new Vector3(-6.5f, 1.45f, 15.5f), new Vector3(0.36f, 0.25f, 0.36f), new Color(0.4f, 0.7f, 1f), glow: 0.5f);
        for (int i = 0; i < 3; i++)                                                                                             // server racks
        {
            Box(new Vector3(-2.2f + i * 2.2f, 1.1f, 16.2f), new Vector3(1f, 2.2f, 1f), new Color(0.08f, 0.08f, 0.1f), true);
            Box(new Vector3(-2.2f + i * 2.2f, 1.2f + i * 0.2f, 15.68f), new Vector3(0.7f, 0.06f, 0.03f), new Color(0.2f, 1f, 0.4f), glow: 3f);
        }
        Box(new Vector3(13.5f, 0.6f, 15.6f), new Vector3(1.5f, 1.2f, 1f), new Color(0.8f, 0.8f, 0.78f), true);                  // copier
        Box(new Vector3(6f, 2.1f, 17.2f), new Vector3(3f, 1.6f, 0.06f), Color.white);                                           // whiteboard
        TownLabel(new Vector3(6f, 2.1f, 17f), "DAY 12\nNO ONE GOES\nBELOW 9", new Color(0.8f, 0.1f, 0.1f), 0.028f);
        ShopSigns("BREAK ROOM: MEDIC", "SERVER ROOM: ARMORY", "COPY ROOM: SUPPLY");
        Box(new Vector3(-2f, 2.3f, -15.5f), new Vector3(0.25f, 4.6f, 0.25f), new Color(0.6f, 0.6f, 0.62f));                     // elevator frame around the portal
        Box(new Vector3(2f, 2.3f, -15.5f), new Vector3(0.25f, 4.6f, 0.25f), new Color(0.6f, 0.6f, 0.62f));
        TownLabel(new Vector3(0f, 4.2f, -14f), "FREIGHT ELEVATOR", new Color(0.7f, 0.85f, 1f), 0.03f);
    }

    // ---------- The Suburbs: a shut-down shopping mall ----------
    void TownMall()
    {
        Color tileA = new Color(0.78f, 0.74f, 0.66f), tileB = new Color(0.62f, 0.56f, 0.5f), wall = new Color(0.82f, 0.8f, 0.76f);
        Floor(new Vector3(0f, 0.02f, 0f), new Vector3(40f, 0.04f, 36f), tileA, "city_pavement", 4f);

        // Three storefronts along the north side.
        Color[] neon = { new Color(0.3f, 1f, 0.5f), new Color(1f, 0.25f, 0.2f), new Color(0.3f, 0.6f, 1f) };
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 12.5f;
            Box(new Vector3(x, 4.1f, 17.2f), new Vector3(12f, 1.6f, 0.6f), wall, false);
            Box(new Vector3(x - 5.6f, 1.7f, 17.2f), new Vector3(0.8f, 3.4f, 0.6f), wall, true);
            Box(new Vector3(x + 5.6f, 1.7f, 17.2f), new Vector3(0.8f, 3.4f, 0.6f), wall, true);
            Box(new Vector3(x, 1.7f, 17.6f), new Vector3(10.4f, 3.4f, 0.1f), new Color(0.08f, 0.1f, 0.12f), true);              // dark shop behind
            Box(new Vector3(x + 2.5f, 2.6f, 17.3f), new Vector3(5f, 1.6f, 0.08f), new Color(0.55f, 0.57f, 0.6f));                // shutter, half down
            Props.Neon(town, townO + new Vector3(x, 4.1f, 16.85f), new Vector3(7.5f, 0.12f, 0.08f), neon[i + 1]);
        }
        Box(new Vector3(19.8f, 2.4f, 0f), new Vector3(0.4f, 4.8f, 36f), wall, true).AddComponent<Fadeable>();
        for (int i = -1; i <= 1; i++) Box(new Vector3(19.55f, 1.7f, i * 10f), new Vector3(0.08f, 2.6f, 6f), new Color(0.1f, 0.12f, 0.15f));   // dead shop windows
        ShopSigns("PHARMACY", "SPORTING GOODS", "OUTDOOR CO.");

        // The atrium: a dry fountain, benches, planters.
        Vector3 mid = new Vector3(0f, 0f, 1f);
        if (!Props.Fountain(town, townO + mid, 4.8f, false))
        {
            Cyl(mid + Vector3.up * 0.25f, new Vector3(4.6f, 0.25f, 4.6f), new Color(0.6f, 0.6f, 0.62f), true);
            Cyl(mid + Vector3.up * 0.46f, new Vector3(4f, 0.05f, 4f), new Color(0.2f, 0.25f, 0.25f));
            Cyl(mid + Vector3.up * 1f, new Vector3(0.5f, 1f, 0.5f), new Color(0.65f, 0.65f, 0.67f));
            TP(PrimitiveType.Sphere, mid + Vector3.up * 2.1f, Vector3.one * 0.8f, new Color(0.7f, 0.7f, 0.72f));
        }
        Props.PointLight(town, townO + mid + Vector3.up * 4f, new Color(0.75f, 0.85f, 1f), 1.1f, 18f);                          // skylight
        Seats(mid, 4.4f, new Color(0.4f, 0.3f, 0.22f), 0f, 90f, 180f, 270f);
        foreach (Vector3 c in new[] { new Vector3(-8f, 0f, -7f), new Vector3(8f, 0f, -7f), new Vector3(-15f, 0f, 7f), new Vector3(15f, 0f, 7f) })
        {
            Box(c + Vector3.up * 0.35f, new Vector3(1.6f, 0.7f, 1.6f), new Color(0.5f, 0.45f, 0.4f), true);
            Props.Tree(town, townO + c + Vector3.up * 0.6f, new Color(0.25f, 0.42f, 0.2f), 0.55f);
        }
        // Escalator to the dark upper level, and an info kiosk.
        Box(new Vector3(-16f, 1.7f, -4f), new Vector3(2.2f, 0.3f, 9f), new Color(0.25f, 0.25f, 0.28f), true, euler: new Vector3(-22f, 0f, 0f));
        Box(new Vector3(-17.1f, 2.3f, -4f), new Vector3(0.1f, 0.9f, 9f), new Color(0.5f, 0.7f, 0.8f), euler: new Vector3(-22f, 0f, 0f));
        Box(new Vector3(-14.9f, 2.3f, -4f), new Vector3(0.1f, 0.9f, 9f), new Color(0.5f, 0.7f, 0.8f), euler: new Vector3(-22f, 0f, 0f));
        Cyl(new Vector3(9f, 0.6f, -12f), new Vector3(1.6f, 0.6f, 1.6f), new Color(0.3f, 0.5f, 0.6f), true);
        Box(new Vector3(9f, 1.9f, -12f), new Vector3(0.9f, 1.2f, 0.1f), new Color(0.4f, 0.9f, 1f), glow: 1.5f, euler: new Vector3(0f, 35f, 0f));
        // The main doors, barricaded with shopping carts.
        for (int i = 0; i < 7; i++)
            Box(new Vector3(-12f + i * 1.1f + (i > 2 ? 9f : 0f), 0.5f, -16.5f + Random.Range(-0.4f, 0.4f)), new Vector3(0.6f, 0.7f, 1f), new Color(0.65f, 0.67f, 0.7f), true,
                euler: new Vector3(Random.value < 0.3f ? 90f : 0f, Random.Range(-30f, 30f), 0f));
        TownLabel(new Vector3(0f, 4.4f, -15f), "SOUTH ENTRANCE", new Color(0.7f, 0.85f, 1f), 0.03f);
    }

    // ---------- The Heartland: the grain co-op yard ----------
    void TownCoop()
    {
        Color dirt = new Color(0.45f, 0.36f, 0.24f), wood = new Color(0.45f, 0.3f, 0.18f), hay = new Color(0.85f, 0.72f, 0.3f);
        Floor(new Vector3(0f, 0.02f, 0f), new Vector3(38f, 0.04f, 36f), dirt, "dirt", 6f);
        Props.Barn(town, townO + new Vector3(-11f, 0f, 20f), 180f);
        Props.Silo(town, townO + new Vector3(7f, 0f, 20f));
        Props.Silo(town, townO + new Vector3(13f, 0f, 21f));
        Props.Tank(town, townO + new Vector3(18f, 0f, -12f), 2f, 5f);
        Props.Fence(town, townO + new Vector3(-19f, 0f, -17f), townO + new Vector3(-19f, 0f, 14f), wood);
        Props.Fence(town, townO + new Vector3(-19f, 0f, -17f), townO + new Vector3(-4f, 0f, -17f), wood);
        Props.Fence(town, townO + new Vector3(4f, 0f, -17f), townO + new Vector3(19f, 0f, -17f), wood);
        Props.CropRows(town, townO + new Vector3(-26f, 0f, 0f), new Vector2(10f, 30f), false, 1.6f, new Color(0.45f, 0.6f, 0.2f), 1.6f);
        Fire(new Vector3(0f, 0f, 1f), true);
        for (int i = 0; i < 3; i++)   // hay bales to sit on
        {
            Vector3 dir = Quaternion.Euler(0f, 40f + i * 120f, 0f) * Vector3.forward;
            Box(new Vector3(0f, 0.4f, 1f) + dir * 3.1f, new Vector3(2f, 0.8f, 1f), hay, true, euler: new Vector3(0f, 130f + i * 120f, 0f));
        }
        for (int i = 0; i < 5; i++)
            Cyl(new Vector3(14f + (i % 2) * 1.7f, 0.75f, 2f + i * 1.9f), new Vector3(1.5f, 0.6f, 1.5f), hay, true, euler: new Vector3(90f, Random.Range(0f, 30f), 0f));
        // The tractor.
        Vector3 t = new Vector3(-14f, 0f, -8f);
        Box(t + new Vector3(0f, 1.1f, 0f), new Vector3(1.5f, 1f, 3.2f), new Color(0.15f, 0.5f, 0.2f), true);
        Box(t + new Vector3(0f, 2f, -0.8f), new Vector3(1.4f, 1.1f, 1.3f), new Color(0.12f, 0.4f, 0.16f));
        foreach (Vector3 w in new[] { new Vector3(0.9f, 0.8f, -0.9f), new Vector3(-0.9f, 0.8f, -0.9f) }) Cyl(t + w, new Vector3(1.6f, 0.2f, 1.6f), new Color(0.08f, 0.08f, 0.08f), euler: new Vector3(0f, 0f, 90f));
        foreach (Vector3 w in new[] { new Vector3(0.8f, 0.45f, 1.2f), new Vector3(-0.8f, 0.45f, 1.2f) }) Cyl(t + w, new Vector3(0.9f, 0.15f, 0.9f), new Color(0.08f, 0.08f, 0.08f), euler: new Vector3(0f, 0f, 90f));
        for (int i = 0; i < 6; i++)   // grain sacks by the stalls
            TP(PrimitiveType.Capsule, new Vector3(-5f + (i % 3) * 0.8f, 0.25f + (i / 3) * 0.4f, 13.5f), new Vector3(0.6f, 0.45f, 0.5f), new Color(0.75f, 0.68f, 0.5f), euler: new Vector3(0f, 0f, 90f));
        ShopSigns("VET'S OFFICE", "FEED & FIREARMS", "GENERAL STORE");
        Props.PointLight(town, townO + new Vector3(-11f, 5f, 15f), new Color(1f, 0.85f, 0.6f), 1.8f, 14f);
    }

    // ---------- The Deep South: a bait shop on a bayou dock ----------
    void TownBaitShop()
    {
        Color plank = new Color(0.4f, 0.29f, 0.19f), plankDark = new Color(0.3f, 0.21f, 0.14f), swamp = new Color(0.1f, 0.22f, 0.16f);
        Props.Water(town, townO + new Vector3(0f, 0.03f, 0f), new Vector3(58f, 0f, 58f), swamp);
        Floor(new Vector3(0f, 0.12f, 0f), new Vector3(36f, 0.24f, 34f), plank * 1.15f, "planks", 3f);
        for (int i = 0; i < 10; i++)   // pilings
        {
            float x = -18f + (i % 5) * 9f;
            Cyl(new Vector3(x, 0.7f, i < 5 ? -17.2f : 17.2f), new Vector3(0.45f, 0.9f, 0.45f), plankDark);
        }
        Props.Shack(town, townO + new Vector3(-12f, 0.2f, 20f), 180f);
        Props.Shack(town, townO + new Vector3(11f, 0.2f, 20f), 180f);
        Props.Dock(town, townO + new Vector3(18f, 0.1f, -6f), 90f, 12f);
        Props.Riverboat(town, townO + new Vector3(27f, 0f, 8f), 0f);
        foreach (Vector3 c in new[] { new Vector3(-24f, 0f, 14f), new Vector3(-25f, 0f, -10f), new Vector3(24f, 0f, -20f), new Vector3(-8f, 0f, 26f) })
            Props.Tree(town, townO + c, new Color(0.15f, 0.25f, 0.12f), 1.3f, mossy: true);
        Fire(new Vector3(0f, 0.24f, 1f), true);   // fish-fry drum
        Seats(new Vector3(0f, 0.24f, 1f), 3.1f, plankDark, 40f, 160f, 280f);
        foreach (Vector3 c in new[] { new Vector3(-16f, 0f, -14f), new Vector3(16f, 0f, 12f), new Vector3(-16f, 0f, 10f), new Vector3(6f, 0f, -15f) })
        {
            Box(c + Vector3.up * 1.6f, new Vector3(0.14f, 3f, 0.14f), plankDark);   // lantern posts
            TP(PrimitiveType.Sphere, c + Vector3.up * 3.1f, Vector3.one * 0.35f, new Color(1f, 0.8f, 0.4f), glow: 3f);
            Props.PointLight(town, townO + c + Vector3.up * 3f, new Color(1f, 0.75f, 0.4f), 1.5f, 9f);
        }
        for (int i = 0; i < 5; i++) Crate(new Vector3(13f + (i % 2) * 1.1f, 0.24f, -2f + i * 1f), 0.8f, new Color(0.35f, 0.4f, 0.3f));   // crab traps
        Box(new Vector3(-15f, 0.5f, 3f), new Vector3(1.2f, 0.5f, 3.6f), new Color(0.5f, 0.55f, 0.5f), true, euler: new Vector3(0f, 20f, 0f));   // upturned skiff
        ShopSigns("MAMA JUNE'S REMEDIES", "BAIT, TACKLE & BULLETS", "DRY GOODS");
    }

    // ---------- The Desert: a camp around a fire ----------
    void TownDesertCamp()
    {
        // The camp stands on the same sand as the stage outside it, held back under the desert sun in the same way.
        Color sand = grid != null ? grid.colors[(int)Cell.Ground] * grid.tint : new Color(0.72f, 0.58f, 0.4f);
        sand.a = 1f;
        Floor(new Vector3(0f, 0.02f, 0f), new Vector3(60f, 0.04f, 60f), sand, "sand", 8f);   // the same painted sand as the stage outside
        Fire(new Vector3(0f, 0f, 1f), false);       // the fire brings its own ring of stones
        Seats(new Vector3(0f, 0f, 1f), 3.3f, new Color(0.4f, 0.28f, 0.17f), 40f, 160f, 280f);
        // Tents.
        Color[] canvas = { new Color(0.45f, 0.5f, 0.35f), new Color(0.65f, 0.55f, 0.4f), new Color(0.35f, 0.4f, 0.45f) };
        Vector3[] tents = { new Vector3(-13f, 0f, -6f), new Vector3(-15f, 0f, 3f), new Vector3(13f, 0f, -9f) };
        for (int i = 0; i < 3; i++)
        {
            float yaw = 30f + i * 50f;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Box(tents[i] + q * new Vector3(0.75f, 0.95f, 0f) , new Vector3(0.08f, 2.3f, 3.6f), canvas[i], false, euler: new Vector3(0f, yaw, 38f));
            Box(tents[i] + q * new Vector3(-0.75f, 0.95f, 0f), new Vector3(0.08f, 2.3f, 3.6f), canvas[i], false, euler: new Vector3(0f, yaw, -38f));
            Box(tents[i] + Vector3.up * 0.06f, new Vector3(2.6f, 0.08f, 3.4f), new Color(0.3f, 0.3f, 0.32f), false, euler: new Vector3(0f, yaw, 0f));
            Box(tents[i] + Vector3.up * 0.9f, new Vector3(2f, 1.8f, 3f), Color.black, true, euler: new Vector3(0f, yaw, 0f)).GetComponent<Renderer>().enabled = false;
        }
        // The medic's trailer (north-west) and the ammo pickup (north).
        Vector3 rv = new Vector3(-10f, 0f, 16f);
        Box(rv + Vector3.up * 1.7f, new Vector3(7f, 2.4f, 2.6f), new Color(0.85f, 0.86f, 0.85f), true);
        Box(rv + new Vector3(0f, 1.3f, -1.32f), new Vector3(7f, 0.25f, 0.04f), new Color(0.8f, 0.3f, 0.2f));
        Box(rv + new Vector3(1.8f, 2f, -1.32f), new Vector3(1.4f, 0.8f, 0.04f), new Color(1f, 0.85f, 0.55f), glow: 1.2f);
        foreach (float x in new[] { -2.2f, 2.2f }) Cyl(rv + new Vector3(x, 0.45f, -1.2f), new Vector3(0.9f, 0.15f, 0.9f), new Color(0.08f, 0.08f, 0.08f), euler: new Vector3(90f, 0f, 0f));
        Vector3 truck = new Vector3(2.5f, 0f, 16.5f);
        Box(truck + Vector3.up * 0.95f, new Vector3(5f, 0.9f, 2.1f), new Color(0.55f, 0.2f, 0.12f), true);
        Box(truck + new Vector3(1.2f, 1.8f, 0f), new Vector3(1.8f, 0.9f, 1.9f), new Color(0.5f, 0.18f, 0.1f));
        for (int i = 0; i < 3; i++) Box(truck + new Vector3(-1.9f + i * 0.9f, 1.65f, 0f), new Vector3(0.75f, 0.5f, 1.2f), new Color(0.3f, 0.35f, 0.22f));   // ammo crates in the bed
        foreach (float x in new[] { -1.6f, 1.6f }) Cyl(truck + new Vector3(x, 0.45f, -1.05f), new Vector3(0.9f, 0.15f, 0.9f), new Color(0.08f, 0.08f, 0.08f), euler: new Vector3(90f, 0f, 0f));
        // String lights between poles.
        Vector3[] poles = { new Vector3(-16f, 0f, 12f), new Vector3(-5f, 0f, 9f), new Vector3(6f, 0f, 9f), new Vector3(16f, 0f, 12f) };
        for (int i = 0; i < poles.Length; i++)
        {
            Box(poles[i] + Vector3.up * 1.9f, new Vector3(0.12f, 3.8f, 0.12f), new Color(0.3f, 0.25f, 0.2f));
            if (i == 0) continue;
            for (int k = 1; k < 6; k++)
            {
                Vector3 p = Vector3.Lerp(poles[i - 1], poles[i], k / 6f) + Vector3.up * (3.7f - Mathf.Sin(k / 6f * Mathf.PI) * 0.5f);
                TP(PrimitiveType.Sphere, p, Vector3.one * 0.16f, new Color(1f, 0.85f, 0.5f), glow: 3f);
            }
        }
        foreach (Vector3 c in new[] { new Vector3(-18f, 0f, -15f), new Vector3(17f, 0f, 2f), new Vector3(-19f, 0f, 9f), new Vector3(8f, 0f, -16f), new Vector3(18f, 0f, 17f) })
            Props.Cactus(town, townO + c);
        foreach (Vector3 c in new[] { new Vector3(16f, 0f, -15f), new Vector3(-8f, 0f, -15f), new Vector3(19f, 0f, 8f) })
            Props.Rock(town, townO + c, new Color(0.6f, 0.45f, 0.35f));
        for (int i = 0; i < 3; i++) Cyl(new Vector3(15f + i * 1f, 0.55f, -4f), new Vector3(0.75f, 0.55f, 0.75f), new Color(0.2f, 0.35f, 0.55f), true);   // water barrels
        ShopSigns("MEDIC TRAILER", "AMMO TRUCK", "TRADING POST");
    }

    // ---------- The side quest: the casino's staff lounge ----------
    void TownCasinoLounge()
    {
        Color carpet = new Color(0.45f, 0.08f, 0.1f), wall = new Color(0.18f, 0.1f, 0.12f), brass = new Color(0.9f, 0.7f, 0.3f);
        Box(new Vector3(0f, 0.02f, 0f), new Vector3(40f, 0.04f, 36f), carpet);
        for (int x = -3; x <= 3; x++) for (int z = -2; z <= 2; z++)
            Box(new Vector3(x * 5.6f, 0.035f, z * 6.4f), new Vector3(1.2f, 0.02f, 1.2f), brass * 0.6f, euler: new Vector3(0f, 45f, 0f));
        Box(new Vector3(0f, 2.3f, 17.5f), new Vector3(40f, 4.6f, 0.4f), wall, true);
        Box(new Vector3(19.8f, 2.3f, 0f), new Vector3(0.4f, 4.6f, 36f), wall, true).AddComponent<Fadeable>();
        Props.Neon(town, townO + new Vector3(0f, 4.2f, 17.2f), new Vector3(30f, 0.12f, 0.08f), new Color(1f, 0.8f, 0.2f));
        Props.Neon(town, townO + new Vector3(0f, 3.8f, 17.2f), new Vector3(30f, 0.08f, 0.08f), new Color(1f, 0.2f, 0.5f));
        for (int i = 0; i < 6; i++)   // slot machines along the east wall
        {
            Vector3 p = new Vector3(18.8f, 0f, -12f + i * 3.4f);
            Box(p + Vector3.up * 0.9f, new Vector3(0.9f, 1.8f, 1f), new Color(0.6f, 0.1f, 0.15f), true);
            Box(p + new Vector3(-0.47f, 1.25f, 0f), new Vector3(0.04f, 0.5f, 0.7f), new[] { new Color(0.3f, 1f, 0.5f), new Color(1f, 0.8f, 0.2f), new Color(0.4f, 0.7f, 1f) }[i % 3], glow: 2.5f);
        }
        foreach (Vector3 c in new[] { new Vector3(-9f, 0f, -6f), new Vector3(9f, 0f, -6f), new Vector3(0f, 0f, 1f) })   // card tables
        {
            Cyl(c + Vector3.up * 0.8f, new Vector3(2.6f, 0.06f, 2.6f), new Color(0.1f, 0.4f, 0.2f), true);
            Cyl(c + Vector3.up * 0.4f, new Vector3(0.5f, 0.4f, 0.5f), wall);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI / 2f + 0.6f;
                Cyl(c + new Vector3(Mathf.Cos(a) * 1.9f, 0.3f, Mathf.Sin(a) * 1.9f), new Vector3(0.6f, 0.3f, 0.6f), brass * 0.7f, true);
            }
        }
        Props.PointLight(town, townO + new Vector3(0f, 3.5f, 1f), new Color(1f, 0.8f, 0.5f), 2.5f, 16f);
        Box(new Vector3(-15f, 0.6f, 6f), new Vector3(1f, 1.2f, 9f), new Color(0.25f, 0.14f, 0.1f), true);   // the bar
        for (int i = 0; i < 8; i++)
            Cyl(new Vector3(-15f, 1.4f, 2.5f + i * 1f), new Vector3(0.12f, 0.2f, 0.12f), new[] { new Color(0.2f, 0.6f, 0.3f), new Color(0.7f, 0.5f, 0.2f), new Color(0.6f, 0.2f, 0.2f) }[i % 3], glow: 0.4f);
        ShopSigns("HOUSE DOCTOR", "SECURITY CAGE", "COAT CHECK");
    }

    // ---------- The Valley: a mission winery courtyard ----------
    void TownWinery()
    {
        Color stone = new Color(0.62f, 0.54f, 0.44f), stucco = new Color(0.92f, 0.88f, 0.8f), tile = new Color(0.65f, 0.3f, 0.2f), oak = new Color(0.42f, 0.27f, 0.16f);
        Floor(new Vector3(0f, 0.02f, 0f), new Vector3(38f, 0.04f, 36f), stone, "city_pavement", 4f);
        // The mission wall along the north, with arches and the bell.
        for (int i = -3; i <= 3; i++)
        {
            Box(new Vector3(i * 5.6f + 2.8f, 2f, 17.5f), new Vector3(1.2f, 4f, 0.8f), stucco, true);
            Box(new Vector3(i * 5.6f, 3.6f, 17.5f), new Vector3(4.6f, 0.9f, 0.8f), stucco);
            Box(new Vector3(i * 5.6f, 4.25f, 17.4f), new Vector3(5.8f, 0.3f, 1.4f), tile, false, euler: new Vector3(-12f, 0f, 0f));
        }
        Box(new Vector3(-16.8f, 2f, 17.5f), new Vector3(1.2f, 4f, 0.8f), stucco, true);
        Box(new Vector3(0f, 5.6f, 17.5f), new Vector3(3f, 2.4f, 0.8f), stucco);
        Box(new Vector3(0f, 5.6f, 17.3f), new Vector3(1.3f, 1.4f, 0.5f), new Color(0.1f, 0.08f, 0.08f));
        TP(PrimitiveType.Sphere, new Vector3(0f, 5.5f, 17.1f), new Vector3(0.8f, 0.9f, 0.8f), new Color(0.9f, 0.7f, 0.25f));    // the mission bell
        Box(new Vector3(19.6f, 1.6f, 0f), new Vector3(0.6f, 3.2f, 36f), stucco, true).AddComponent<Fadeable>();
        // Fountain in the middle of the courtyard.
        Vector3 mid = new Vector3(0f, 0f, 1f);
        if (!Props.Fountain(town, townO + mid, 4.6f, true))
        {
            Cyl(mid + Vector3.up * 0.3f, new Vector3(4.2f, 0.3f, 4.2f), stucco, true);
            Props.Water(town, townO + mid + Vector3.up * 0.62f, new Vector3(3.4f, 0f, 3.4f), new Color(0.2f, 0.5f, 0.7f));
            Cyl(mid + Vector3.up * 1.1f, new Vector3(0.4f, 1.1f, 0.4f), stucco);
            Cyl(mid + Vector3.up * 2.1f, new Vector3(1.4f, 0.08f, 1.4f), stucco);
        }
        Seats(mid, 4.2f, oak, 45f, 135f, 225f, 315f);
        Fire(new Vector3(-9f, 0f, -8f), false);   // fire pit
        // Barrels, the long table, vines.
        for (int i = 0; i < 6; i++)
            Cyl(new Vector3(14f + (i % 3) * 1.3f, 0.6f + (i / 3) * 1.15f, 13f), new Vector3(1.1f, 0.7f, 1.1f), oak, i < 3, euler: new Vector3(90f, 0f, 0f));
        for (int i = 0; i < 4; i++) Cyl(new Vector3(-17f, 0.7f, 6f + i * 1.5f), new Vector3(1f, 0.7f, 1f), oak, true);
        Box(new Vector3(9f, 0.8f, -8f), new Vector3(6f, 0.12f, 1.4f), oak, true);
        for (int i = 0; i < 5; i++) Cyl(new Vector3(6.8f + i * 1.1f, 1.08f, -8f + Random.Range(-0.3f, 0.3f)), new Vector3(0.12f, 0.22f, 0.12f), new Color(0.15f, 0.3f, 0.15f));
        Props.CropRows(town, townO + new Vector3(-27f, 0f, 0f), new Vector2(10f, 32f), false, 1.3f, new Color(0.3f, 0.5f, 0.2f), 2f);
        Props.CropRows(town, townO + new Vector3(0f, 0f, -25f), new Vector2(36f, 8f), true, 1.3f, new Color(0.3f, 0.5f, 0.2f), 2f);
        foreach (Vector3 c in new[] { new Vector3(-18f, 0f, -15f), new Vector3(18f, 0f, -15f), new Vector3(-18f, 0f, 15f) })
        {
            TP(PrimitiveType.Capsule, c + Vector3.up * 3f, new Vector3(1.1f, 3f, 1.1f), new Color(0.12f, 0.28f, 0.14f), true);   // cypress
            Cyl(c + Vector3.up * 0.4f, new Vector3(0.3f, 0.4f, 0.3f), oak);
        }
        for (int k = 0; k < 12; k++)   // string lights across the yard
            TP(PrimitiveType.Sphere, new Vector3(-16f + k * 2.9f, 3.9f - Mathf.Sin(k / 11f * Mathf.PI) * 0.8f, 9f), Vector3.one * 0.16f, new Color(1f, 0.85f, 0.5f), glow: 3f);
        ShopSigns("INFIRMARY", "CELLAR ARMORY", "TASTING ROOM STORE");
    }
}
