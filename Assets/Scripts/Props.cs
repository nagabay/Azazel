using UnityEngine;

// Simple low-poly props built from primitives, used to dress each region until real art arrives.
public static class Props
{
    // Sculpted props (ART/Props/<Name>.fbx with <Name>_tex.png), made from painted concept art. When one is there the
    // matching prop below uses it instead of the blocks; without it the blocks are still built, so nothing breaks.
    public static readonly string[] ModelNames = { "Oak", "Cypress", "DeadTree", "Palm", "Cactus", "Rock", "RockDesert", "TrashBin", "HayBale", "Crate",
        "Bench", "JerseyBarrier", "SchoolBus", "Container", "SiteOffice", "Excavator", "Rubble", "Dumpster", "Hydrant", "NewsBox", "Mailbox", "BusStop", "HotDogTruck", "TacoTruck", "Fountain", "Campfire", "BurnBarrel" };
    public static readonly System.Collections.Generic.Dictionary<string, GameObject> Models = new System.Collections.Generic.Dictionary<string, GameObject>();
    static readonly System.Collections.Generic.Dictionary<string, Material[]> tinted = new System.Collections.Generic.Dictionary<string, Material[]>();

    public static bool Has(string name) => Models.TryGetValue(name, out GameObject m) && m;

    // Places a sculpted prop standing on p, scaled to a height, turned by yaw. trunk > 0: only a thin post at the foot blocks
    // the way (a tree's crown does not); otherwise the whole prop is solid when solid is set.
    public static GameObject Sculpted(Transform parent, string name, Vector3 p, float height, float yaw, bool solid = true, float trunk = 0f, Color? tint = null)
    {
        GameObject g = ModelUtil.Spawn(Models[name], name, parent);
        g.transform.position = p;
        ModelUtil.FitHeight(g, height);
        ModelUtil.PlaceOnGround(g, p, p.y);
        if (tint.HasValue)
        {
            Color c = tint.Value;
            string key = name + ColorUtility.ToHtmlStringRGB(c);
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
            {
                if (!tinted.TryGetValue(key + r.sharedMaterials.Length, out Material[] ms))
                {
                    ms = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < ms.Length; i++) { ms[i] = new Material(r.sharedMaterials[i]); if (ms[i].HasProperty("_Color")) ms[i].color = c; }
                    tinted[key + r.sharedMaterials.Length] = ms;
                }
                r.sharedMaterials = ms;
            }
        }
        if (solid && trunk <= 0f) ModelUtil.AddBoxCollider(g);
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (solid && trunk > 0f)
        {
            CapsuleCollider cc = g.AddComponent<CapsuleCollider>();
            float s = Mathf.Max(0.0001f, g.transform.lossyScale.y);
            cc.radius = trunk / s;
            cc.height = Mathf.Min(height, 3f) / s;
            cc.center = g.transform.InverseTransformPoint(p + Vector3.up * Mathf.Min(height, 3f) * 0.5f);
        }
        g.AddComponent<Fadeable>();
        return g;
    }

    static float Dice(Vector3 p, int salt) => Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f + salt * 37.719f) * 43758.5453f) % 1f;

    public static GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color,
        bool collider = false, float glow = 0f, Vector3 euler = default)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        if (!collider) Object.Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        g.transform.localScale = scale;
        g.transform.rotation = Quaternion.Euler(euler);
        Material m = g.GetComponent<Renderer>().material;
        m.color = color;
        if (glow > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * glow);
        }
        return g;
    }

    // A root object that fades when it hides the hero, with a box collider over its parts.
    public static Transform Group(Transform parent, string name, Vector3 pos, bool solid = true)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.position = pos;
        return t;
    }

    public static void Finish(Transform group, bool solid = true, bool fade = true)
    {
        if (solid) ModelUtil.AddBoxCollider(group.gameObject);
        Merge(group);
        if (fade) group.gameObject.AddComponent<Fadeable>();
    }

    public static Light PointLight(Transform parent, Vector3 pos, Color color, float intensity, float range)
    {
        Light l = new GameObject("Light").AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.position = pos;
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        return l;
    }

    // A prop is built from many small blocks, and every block used to be drawn on its own. Merge() welds the plain blocks of one prop
    // that share a colour into a single mesh, so a tree or a crack in the road is a handful of draws instead of dozens.
    // Only plain blocks are welded: anything with a collider, children or a script of its own is left exactly as it is.
    public static void Merge(Transform root)
    {
        var groups = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<CombineInstance>>();
        var mats = new System.Collections.Generic.Dictionary<string, Material>();
        var casts = new System.Collections.Generic.Dictionary<string, UnityEngine.Rendering.ShadowCastingMode>();
        var gone = new System.Collections.Generic.List<GameObject>();
        Matrix4x4 toRoot = root.worldToLocalMatrix;
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
        {
            Transform t = mf.transform;
            if (t == root || t.childCount > 0 || !mf.sharedMesh || !t.gameObject.activeSelf) continue;
            MeshRenderer r = mf.GetComponent<MeshRenderer>();
            if (!r || mf.GetComponents<Component>().Length != 3) continue;       // Transform + MeshFilter + MeshRenderer and nothing else
            Material m = r.sharedMaterial;
            if (!m || r.sharedMaterials.Length != 1 || m.renderQueue >= 2450 || m.mainTexture) continue;
            Color32 c = m.color;
            Color e = m.IsKeywordEnabled("_EMISSION") ? m.GetColor("_EmissionColor") : Color.black;
            Texture wall = m.HasProperty("_DetailTex") ? m.GetTexture("_DetailTex") : null;
            string key = m.shader.name + c + e.ToString("F1") + (int)r.shadowCastingMode + (r.receiveShadows ? "r" : "") + (wall ? wall.name : "");
            if (!groups.TryGetValue(key, out var list)) { groups[key] = list = new System.Collections.Generic.List<CombineInstance>(); mats[key] = m; casts[key] = r.shadowCastingMode; }
            else Object.Destroy(m);                                              // one material is kept for the welded piece
            list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = toRoot * t.localToWorldMatrix });
            gone.Add(t.gameObject);
        }
        foreach (var kv in groups)
        {
            if (kv.Value.Count < 2 && gone.Count < 2) return;                    // a single block: nothing to weld
            Mesh mesh = new Mesh { name = root.name + " (welded)" };
            mesh.CombineMeshes(kv.Value.ToArray(), true, true);
            StageGrid.Owned.Add(mesh);
            GameObject g = new GameObject("Welded");
            g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mats[kv.Key];
            r.shadowCastingMode = casts[kv.Key];
        }
        foreach (GameObject g in gone) { g.SetActive(false); Object.Destroy(g); }
    }

    static float R(float a, float b) => Random.Range(a, b);

    // ---------------- Nature ----------------

    public static void Tree(Transform parent, Vector3 p, Color leaves, float size = 1f, bool mossy = false)
    {
        if (Has(mossy ? "Cypress" : "Oak"))
        {
            // The region's leaf colour still shows: a light wash of it over the painted crown.
            Color wash = Color.Lerp(Color.white, leaves / Mathf.Max(0.01f, leaves.maxColorComponent), 0.35f);
            wash = new Color(Mathf.Round(wash.r * 8f) / 8f, Mathf.Round(wash.g * 8f) / 8f, Mathf.Round(wash.b * 8f) / 8f);
            Sculpted(parent, mossy ? "Cypress" : "Oak", p, (mossy ? 6.4f : 5.2f) * size * (0.9f + Dice(p, 1) * 0.25f), Dice(p, 2) * 360f, true, 0.45f * size, wash);
            return;
        }
        Transform g = Group(parent, "Tree", p);
        // A trunk that widens at the foot and forks, and a crown built of several clumps: sunlit ones on top, a darker one underneath.
        // (Every tree is turned and shaped by where it stands, so no two in a row look the same, and the stage's own dice are left alone.)
        var dice = new System.Random(Mathf.RoundToInt(p.x * 13.7f) * 7919 + Mathf.RoundToInt(p.z * 11.3f));
        float D(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        Quaternion turn = Quaternion.Euler(0f, D(0f, 360f), 0f);
        Color bark = new Color(0.3f, 0.2f, 0.12f);
        Part(g, PrimitiveType.Cylinder, p + Vector3.up * 1.5f * size, new Vector3(0.35f, 1.5f, 0.35f) * size, bark);
        Part(g, PrimitiveType.Cylinder, p + Vector3.up * 0.22f * size, new Vector3(0.6f, 0.22f, 0.6f) * size, bark * 0.85f);
        Part(g, PrimitiveType.Sphere, p + Vector3.up * 3.7f * size, new Vector3(2.7f, 2.2f, 2.7f) * size, leaves);
        Part(g, PrimitiveType.Sphere, p + Vector3.up * 2.95f * size, new Vector3(3.1f, 1.3f, 3.1f) * size, leaves * 0.72f);
        Part(g, PrimitiveType.Sphere, p + turn * new Vector3(1.05f, 3.3f, 0.3f) * size, new Vector3(1.9f, 1.6f, 1.9f) * size * D(0.9f, 1.15f), leaves * 0.9f);
        Part(g, PrimitiveType.Sphere, p + turn * new Vector3(-0.85f, 3.55f, 0.7f) * size, new Vector3(1.7f, 1.5f, 1.7f) * size * D(0.9f, 1.15f), leaves * 1.08f);
        if (mossy)
            for (int i = 0; i < 3; i++)
                Part(g, PrimitiveType.Cube, p + new Vector3(R(-1f, 1f), 2.3f, R(-1f, 1f)) * size, new Vector3(0.15f, 1.4f, 0.15f) * size, new Color(0.45f, 0.5f, 0.35f));
        Finish(g);
    }

    public static void DeadTree(Transform parent, Vector3 p)
    {
        if (Has("DeadTree")) { Sculpted(parent, "DeadTree", p, 3.8f + Dice(p, 3) * 1.8f, Dice(p, 4) * 360f, true, 0.35f); return; }
        Transform g = Group(parent, "Dead Tree", p);
        Color bark = new Color(0.22f, 0.18f, 0.15f);
        Part(g, PrimitiveType.Cylinder, p + Vector3.up * 2f, new Vector3(0.3f, 2f, 0.3f), bark);
        Part(g, PrimitiveType.Cylinder, p + new Vector3(0.5f, 3.4f, 0f), new Vector3(0.14f, 0.9f, 0.14f), bark, euler: new Vector3(0f, 0f, -40f));
        Part(g, PrimitiveType.Cylinder, p + new Vector3(-0.4f, 3f, 0.2f), new Vector3(0.12f, 0.7f, 0.12f), bark, euler: new Vector3(20f, 0f, 45f));
        Finish(g);
    }

    public static void Palm(Transform parent, Vector3 p)
    {
        if (Has("Palm")) { Sculpted(parent, "Palm", p, 6.5f + Dice(p, 5) * 2f, Dice(p, 6) * 360f, true, 0.35f); return; }
        Transform g = Group(parent, "Palm", p);
        float h = R(6f, 8f);
        Part(g, PrimitiveType.Cylinder, p + Vector3.up * h * 0.5f, new Vector3(0.3f, h * 0.5f, 0.3f), new Color(0.45f, 0.35f, 0.22f));
        for (int i = 0; i < 6; i++)
        {
            float yaw = i * 60f + R(-10f, 10f);
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Part(g, PrimitiveType.Cube, p + Vector3.up * (h - 0.2f) + dir * 1.2f, new Vector3(0.7f, 0.08f, 2.6f), new Color(0.2f, 0.45f, 0.15f),
                euler: new Vector3(20f, yaw, 0f));
        }
        Finish(g);
    }

    public static void Cactus(Transform parent, Vector3 p)
    {
        if (Has("Cactus")) { Sculpted(parent, "Cactus", p, 2.4f + Dice(p, 7) * 1.6f, Dice(p, 8) * 360f, true, 0.4f); return; }
        Transform g = Group(parent, "Cactus", p);
        Color green = new Color(0.25f, 0.45f, 0.22f);
        float h = R(2.2f, 3.6f);
        Part(g, PrimitiveType.Capsule, p + Vector3.up * h * 0.5f, new Vector3(0.55f, h * 0.5f, 0.55f), green);
        Part(g, PrimitiveType.Capsule, p + new Vector3(0.55f, h * 0.55f, 0f), new Vector3(0.35f, 0.5f, 0.35f), green);
        Part(g, PrimitiveType.Capsule, p + new Vector3(-0.5f, h * 0.4f, 0f), new Vector3(0.32f, 0.45f, 0.32f), green);
        Finish(g);
    }

    public static void Rock(Transform parent, Vector3 p, Color color)
    {
        bool red = color.r > color.g + 0.08f;
        string kind = red && Has("RockDesert") ? "RockDesert" : Has("Rock") ? "Rock" : null;
        if (kind != null)
        {
            // Volcanic and swamp stone keep their own colour as a wash; the desert sandstone is painted already.
            Color wash = kind == "RockDesert" && color.r > 0.45f ? Color.white : Color.Lerp(Color.white, color / Mathf.Max(0.01f, color.maxColorComponent), 0.5f);
            wash = new Color(Mathf.Round(wash.r * 8f) / 8f, Mathf.Round(wash.g * 8f) / 8f, Mathf.Round(wash.b * 8f) / 8f);
            GameObject g = Sculpted(parent, kind, p, 0.7f + Dice(p, 9) * 1.6f, Dice(p, 10) * 360f, true, 0f, wash);
            g.name = "Rock";
            return;
        }
        float s = R(0.8f, 2.4f);
        GameObject r = Part(parent, PrimitiveType.Cube, p + Vector3.up * s * 0.3f, new Vector3(s * R(1f, 1.6f), s * 0.7f, s), color, true,
            euler: new Vector3(R(-15f, 15f), R(0f, 360f), R(-15f, 15f)));
        r.name = "Rock";
        // A boulder is never one block: a smaller, darker one leans against it.
        var dice = new System.Random(Mathf.RoundToInt(p.x * 9.1f) * 7919 + Mathf.RoundToInt(p.z * 7.3f));
        float D(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        for (int i = 0; i < 1 && s > 1.5f; i++)
        {
            Vector3 off = Quaternion.Euler(0f, D(0f, 360f), 0f) * Vector3.forward * s * D(0.45f, 0.7f);
            float k = s * D(0.35f, 0.6f);
            Part(parent, PrimitiveType.Cube, p + off + Vector3.up * k * 0.3f, new Vector3(k * D(0.9f, 1.4f), k * 0.75f, k), color * 0.85f,
                euler: new Vector3(D(-25f, 25f), D(0f, 360f), D(-25f, 25f))).name = "Rock Chip";
        }
    }

    public static void Water(Transform parent, Vector3 center, Vector3 size, Color color)
    {
        GameObject w = Part(parent, PrimitiveType.Cube, center + Vector3.up * 0.02f, new Vector3(size.x, 0.02f, size.z), color);
        w.name = "Water";
        Material m = w.GetComponent<Renderer>().material;
        m.SetFloat("_Glossiness", 0.95f);
        m.SetFloat("_Metallic", 0.2f);
    }

    // Long rows of crops: corn (tall) or grapevines (low).
    public static void CropRows(Transform parent, Vector3 center, Vector2 size, bool alongX, float height, Color color, float spacing)
    {
        float across = alongX ? size.y : size.x;
        float length = alongX ? size.x : size.y;
        for (float o = -across * 0.5f + spacing * 0.5f; o < across * 0.5f; o += spacing)
        {
            Vector3 pos = center + (alongX ? new Vector3(0f, height * 0.5f, o) : new Vector3(o, height * 0.5f, 0f));
            Vector3 scale = alongX ? new Vector3(length, height, spacing * 0.45f) : new Vector3(spacing * 0.45f, height, length);
            Color c = color * R(0.85f, 1.1f);
            c.a = 1f;
            Part(parent, PrimitiveType.Cube, pos, scale, c).name = "Crop Row";
        }
    }

    public static void Fence(Transform parent, Vector3 a, Vector3 b, Color color, float height = 1.1f)
    {
        Vector3 mid = (a + b) * 0.5f;
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.1f) return;
        Quaternion rot = Quaternion.LookRotation(d.normalized);
        GameObject rail = Part(parent, PrimitiveType.Cube, mid + Vector3.up * height * 0.75f, new Vector3(0.08f, 0.12f, len), color, true);
        rail.transform.rotation = rot;
        rail.name = "Fence";
        for (float t = 0f; t <= len; t += 2f)
            Part(parent, PrimitiveType.Cube, a + d.normalized * t + Vector3.up * height * 0.5f, new Vector3(0.12f, height, 0.12f), color);
    }

    // ---------------- Structures ----------------

    public static void House(Transform parent, Vector3 p, float yaw, Color wall, Color roof)
    {
        Transform g = Group(parent, "House", p);
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Part(g, PrimitiveType.Cube, p + Vector3.up * 1.6f, new Vector3(7f, 3.2f, 6f), wall, euler: new Vector3(0f, yaw, 0f));
        Part(g, PrimitiveType.Cube, p + Vector3.up * 3.9f, new Vector3(5.2f, 5.2f, 6.2f), roof, euler: new Vector3(0f, yaw, 45f) );
        Part(g, PrimitiveType.Cube, p + q * new Vector3(0f, 1f, -3.02f), new Vector3(1.1f, 2f, 0.05f), new Color(0.3f, 0.2f, 0.15f), euler: new Vector3(0f, yaw, 0f));
        Part(g, PrimitiveType.Cube, p + q * new Vector3(2f, 1.8f, -3.02f), new Vector3(1.2f, 1f, 0.05f), new Color(1f, 0.85f, 0.55f), glow: 0.6f, euler: new Vector3(0f, yaw, 0f));
        Part(g, PrimitiveType.Cube, p + q * new Vector3(-2f, 1.8f, -3.02f), new Vector3(1.2f, 1f, 0.05f), new Color(1f, 0.85f, 0.55f), glow: 0.6f, euler: new Vector3(0f, yaw, 0f));
        Finish(g);
    }

    public static void Shack(Transform parent, Vector3 p, float yaw)
    {
        Transform g = Group(parent, "Shack", p);
        Color wood = new Color(0.35f, 0.28f, 0.2f);
        Part(g, PrimitiveType.Cube, p + Vector3.up * 1.3f, new Vector3(5f, 2.6f, 4f), wood, euler: new Vector3(0f, yaw, 0f));
        Part(g, PrimitiveType.Cube, p + Vector3.up * 2.75f, new Vector3(5.6f, 0.2f, 4.8f), new Color(0.4f, 0.4f, 0.42f), euler: new Vector3(8f, yaw, 0f));
        for (int i = 0; i < 4; i++)
        {
            Vector3 corner = Quaternion.Euler(0f, yaw, 0f) * new Vector3(i % 2 == 0 ? -2.2f : 2.2f, 0f, i < 2 ? -1.8f : 1.8f);
            Part(g, PrimitiveType.Cylinder, p + corner + Vector3.down * 0.2f, new Vector3(0.2f, 0.5f, 0.2f), wood * 0.7f);
        }
        Finish(g);
    }

    public static void Silo(Transform parent, Vector3 p)
    {
        Transform g = Group(parent, "Silo", p);
        Color metal = new Color(0.65f, 0.66f, 0.68f);
        Part(g, PrimitiveType.Cylinder, p + Vector3.up * 6f, new Vector3(5f, 6f, 5f), metal);
        Part(g, PrimitiveType.Sphere, p + Vector3.up * 12f, new Vector3(5f, 2.6f, 5f), metal * 0.9f);
        Finish(g);
    }

    public static void Barn(Transform parent, Vector3 p, float yaw)
    {
        Transform g = Group(parent, "Barn", p);
        Color red = new Color(0.55f, 0.13f, 0.1f);
        Part(g, PrimitiveType.Cube, p + Vector3.up * 3f, new Vector3(10f, 6f, 14f), red, euler: new Vector3(0f, yaw, 0f));
        Part(g, PrimitiveType.Cube, p + Vector3.up * 6.5f, new Vector3(7.2f, 7.2f, 14.2f), new Color(0.3f, 0.3f, 0.3f), euler: new Vector3(0f, yaw, 45f));
        Finish(g);
    }

    public static void Tank(Transform parent, Vector3 p, float radius, float height)
    {
        Transform g = Group(parent, "Tank", p);
        Part(g, PrimitiveType.Cylinder, p + Vector3.up * height * 0.5f, new Vector3(radius * 2f, height * 0.5f, radius * 2f), new Color(0.75f, 0.73f, 0.68f));
        Part(g, PrimitiveType.Cylinder, p + Vector3.up * height * 0.8f, new Vector3(radius * 2.02f, 0.3f, radius * 2.02f), new Color(0.75f, 0.35f, 0.15f));
        Finish(g);
    }

    public static void Pipe(Transform parent, Vector3 a, Vector3 b, float radius, Color color)
    {
        Vector3 d = b - a;
        GameObject pipe = Part(parent, PrimitiveType.Cylinder, (a + b) * 0.5f, new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f), color);
        pipe.transform.rotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        pipe.name = "Pipe";
    }

    public static void Chapel(Transform parent, Vector3 p, float yaw)
    {
        Transform g = Group(parent, "Chapel", p);
        Color wall = new Color(0.62f, 0.6f, 0.55f);
        Part(g, PrimitiveType.Cube, p + Vector3.up * 3f, new Vector3(8f, 6f, 14f), wall, euler: new Vector3(0f, yaw, 0f));
        Part(g, PrimitiveType.Cube, p + Vector3.up * 6.6f, new Vector3(6f, 6f, 14.2f), new Color(0.25f, 0.2f, 0.18f), euler: new Vector3(0f, yaw, 45f));
        Vector3 front = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -6f);
        Part(g, PrimitiveType.Cube, p + front + Vector3.up * 6f, new Vector3(2.4f, 12f, 2.4f), wall);
        Part(g, PrimitiveType.Cube, p + front + Vector3.up * 13f, new Vector3(1.8f, 2.4f, 1.8f), new Color(0.25f, 0.2f, 0.18f), euler: new Vector3(0f, yaw + 45f, 0f));
        Part(g, PrimitiveType.Cube, p + front + new Vector3(0f, 4f, 0f) + front.normalized * 1.25f, new Vector3(0.9f, 1.6f, 0.05f), new Color(1f, 0.4f, 0.2f), glow: 1.5f, euler: new Vector3(0f, yaw, 0f));
        Finish(g);
    }

    public static void Gravestones(Transform parent, Vector3 center, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 p = center + new Vector3(R(-6f, 6f), 0f, R(-5f, 5f));
            Part(parent, PrimitiveType.Cube, p + Vector3.up * 0.5f, new Vector3(0.7f, 1f, 0.2f), new Color(0.45f, 0.45f, 0.45f), euler: new Vector3(R(-8f, 8f), R(-15f, 15f), R(-8f, 8f)));
        }
    }

    public static void Riverboat(Transform parent, Vector3 p, float yaw)
    {
        Transform g = Group(parent, "Riverboat", p);
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Color white = new Color(0.85f, 0.83f, 0.78f);
        Part(g, PrimitiveType.Cube, p + Vector3.up * 1f, new Vector3(22f, 2f, 7f), white * 0.8f, euler: new Vector3(0f, yaw, 0f));
        Part(g, PrimitiveType.Cube, p + Vector3.up * 3f, new Vector3(16f, 2f, 6f), white, euler: new Vector3(0f, yaw, 0f));
        Part(g, PrimitiveType.Cube, p + Vector3.up * 4.8f, new Vector3(8f, 1.6f, 5f), white, euler: new Vector3(0f, yaw, 0f));
        Part(g, PrimitiveType.Cylinder, p + q * new Vector3(-2f, 8f, 0f), new Vector3(0.9f, 3f, 0.9f), new Color(0.1f, 0.1f, 0.1f));
        Part(g, PrimitiveType.Cylinder, p + q * new Vector3(2f, 8f, 0f), new Vector3(0.9f, 3f, 0.9f), new Color(0.1f, 0.1f, 0.1f));
        Part(g, PrimitiveType.Cylinder, p + q * new Vector3(11.5f, 2.5f, 0f), new Vector3(5f, 0.6f, 5f), new Color(0.6f, 0.15f, 0.1f), euler: new Vector3(0f, yaw, 90f));
        Finish(g);
    }

    public static void Dock(Transform parent, Vector3 p, float yaw, float length)
    {
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Color wood = new Color(0.4f, 0.32f, 0.22f);
        Part(parent, PrimitiveType.Cube, p + q * new Vector3(0f, 0.3f, length * 0.5f), new Vector3(3f, 0.2f, length), wood, euler: new Vector3(0f, yaw, 0f)).name = "Dock";
        for (float t = 0f; t < length; t += 3f)
        {
            Part(parent, PrimitiveType.Cylinder, p + q * new Vector3(1.4f, 0f, t), new Vector3(0.25f, 0.6f, 0.25f), wood * 0.7f);
            Part(parent, PrimitiveType.Cylinder, p + q * new Vector3(-1.4f, 0f, t), new Vector3(0.25f, 0.6f, 0.25f), wood * 0.7f);
        }
    }

    public static void Scaffold(Transform parent, Vector3 p, float yaw, int floors)
    {
        Transform g = Group(parent, "Scaffold", p);
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Color steel = new Color(0.75f, 0.55f, 0.15f);
        for (int x = 0; x < 3; x++)
            for (int z = 0; z < 2; z++)
                Part(g, PrimitiveType.Cube, p + q * new Vector3(x * 4f - 4f, floors * 1.6f, z * 4f - 2f), new Vector3(0.18f, floors * 3.2f, 0.18f), steel);
        for (int f = 1; f <= floors; f++)
            Part(g, PrimitiveType.Cube, p + q * new Vector3(0f, f * 3.2f, 0f), new Vector3(8.4f, 0.15f, 4.4f), new Color(0.45f, 0.4f, 0.35f), euler: new Vector3(0f, yaw, 0f));
        Finish(g);
    }

    public static void Crane(Transform parent, Vector3 p, float yaw)
    {
        Transform g = Group(parent, "Crane", p);
        Color yellow = new Color(0.9f, 0.7f, 0.1f);
        Part(g, PrimitiveType.Cube, p + Vector3.up * 14f, new Vector3(1.6f, 28f, 1.6f), yellow);
        Part(g, PrimitiveType.Cube, p + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 28f, 8f), new Vector3(1.2f, 1.2f, 24f), yellow, euler: new Vector3(0f, yaw, 0f));
        Part(g, PrimitiveType.Cube, p + Vector3.up * 28.8f, new Vector3(0.4f, 0.4f, 0.4f), new Color(1f, 0.1f, 0.1f), glow: 4f);
        Finish(g, solid: false);
        ModelUtil.AddBoxCollider(g.GetChild(0).gameObject);
    }

    public static void Cone(Transform parent, Vector3 p)
    {
        Part(parent, PrimitiveType.Cylinder, p + Vector3.up * 0.4f, new Vector3(0.45f, 0.4f, 0.45f), new Color(1f, 0.45f, 0.05f));
        Part(parent, PrimitiveType.Cylinder, p + Vector3.up * 0.45f, new Vector3(0.47f, 0.06f, 0.47f), Color.white);
    }

    public static void Hangar(Transform parent, Vector3 p, float yaw)
    {
        Transform g = Group(parent, "Hangar", p);
        Color metal = new Color(0.45f, 0.46f, 0.42f);
        Part(g, PrimitiveType.Cylinder, p + Vector3.up * 0.5f, new Vector3(12f, 9f, 12f), metal, euler: new Vector3(90f, yaw, 0f));
        Part(g, PrimitiveType.Cube, p + Vector3.down * 3f, new Vector3(13f, 7f, 19f), metal, euler: new Vector3(0f, yaw, 0f));
        Finish(g);
    }

    public static void Radar(Transform parent, Vector3 p)
    {
        Transform g = Group(parent, "Radar", p);
        Part(g, PrimitiveType.Cylinder, p + Vector3.up * 3f, new Vector3(0.5f, 3f, 0.5f), new Color(0.5f, 0.5f, 0.5f));
        Part(g, PrimitiveType.Sphere, p + Vector3.up * 6.5f, new Vector3(5f, 1f, 5f), new Color(0.85f, 0.85f, 0.85f), euler: new Vector3(40f, R(0f, 360f), 0f));
        Part(g, PrimitiveType.Sphere, p + Vector3.up * 7.2f, Vector3.one * 0.3f, new Color(1f, 0.15f, 0.1f), glow: 4f);
        Finish(g);
    }

    public static void Pool(Transform parent, Vector3 p)
    {
        Part(parent, PrimitiveType.Cube, p + Vector3.up * 0.1f, new Vector3(7f, 0.2f, 4f), new Color(0.85f, 0.85f, 0.82f));
        Water(parent, p + Vector3.up * 0.12f, new Vector3(6.2f, 0f, 3.2f), new Color(0.2f, 0.6f, 0.85f));
    }

    public static void Neon(Transform parent, Vector3 pos, Vector3 size, Color color)
    {
        Part(parent, PrimitiveType.Cube, pos, size, color, glow: 3f).name = "Neon";
    }

    public static void Billboard(Transform parent, Vector3 p, float yaw, Color color)
    {
        Transform g = Group(parent, "Billboard", p);
        Part(g, PrimitiveType.Cube, p + Vector3.up * 3f, new Vector3(0.3f, 6f, 0.3f), new Color(0.3f, 0.3f, 0.3f));
        Part(g, PrimitiveType.Cube, p + Vector3.up * 7f, new Vector3(8f, 3.5f, 0.3f), color, glow: 0.8f, euler: new Vector3(0f, yaw, 0f));
        Finish(g);
    }

    // A ring of glowing stones: the main gate (and smaller rifts).
    public static Transform Ring(Transform parent, Vector3 center, float radius, Color color, int stones = 24, float stoneSize = 1.4f)
    {
        Transform g = Group(parent, "Ring", center);
        for (int i = 0; i < stones; i++)
        {
            float a = i * Mathf.PI * 2f / stones;
            Vector3 p = center + new Vector3(Mathf.Cos(a) * radius, radius + Mathf.Sin(a) * radius, 0f);
            Part(g, PrimitiveType.Cube, p, Vector3.one * stoneSize, color, glow: 2.5f, euler: new Vector3(0f, 0f, a * Mathf.Rad2Deg + 45f));
        }
        return g;
    }

    // Street and yard clutter. Each returns false when there is no sculpted model, so the caller builds its blocks instead.
    public static bool TrashBin(Transform parent, Vector3 p)
    {
        if (!Has("TrashBin")) return false;
        Sculpted(parent, "TrashBin", p, 1.15f, Dice(p, 11) * 360f);
        return true;
    }

    public static bool HayBale(Transform parent, Vector3 p)
    {
        if (!Has("HayBale")) return false;
        Sculpted(parent, "HayBale", p, 1.4f, Dice(p, 12) * 360f);
        return true;
    }

    public static bool Crate(Transform parent, Vector3 p, float size)
    {
        if (!Has("Crate")) return false;
        bool breakable = Dice(p, 15) < 0.33f;
        GameObject g = Sculpted(parent, "Crate", p, size * (0.85f + Dice(p, 13) * 0.3f), Dice(p, 14) * 90f, true, 0f, breakable ? BreakableCrate.Tint : (Color?)null);
        if (breakable) g.AddComponent<BreakableCrate>();
        return true;
    }

    // A crate set out to be smashed: the sculpted crate when it is loaded, otherwise a plain wooden box.
    public static BreakableCrate BreakableCrateAt(Transform parent, Vector3 p, float size)
    {
        GameObject g;
        if (Has("Crate")) g = Sculpted(parent, "Crate", p, size, Dice(p, 14) * 90f, true, 0f, BreakableCrate.Tint);
        else g = Part(parent, PrimitiveType.Cube, p + Vector3.up * size * 0.5f, Vector3.one * size, new Color(0.62f, 0.46f, 0.27f), true);
        return g.AddComponent<BreakableCrate>();
    }

    // A sculpted prop sized by its longest side (a bus, a container, a bench) instead of its height. The long side runs
    // along the prop's own forward axis, so yaw 0 lays it north-south. False when the model is missing.
    public static bool Long(Transform parent, string name, Vector3 p, float length, float yaw, bool solid = true)
    {
        if (!Has(name)) return false;
        GameObject g = ModelUtil.Spawn(Models[name], name, parent);
        g.transform.position = p;
        ModelUtil.FitHeight(g, 1f);
        Bounds b = ModelUtil.GetBounds(g);
        float longest = Mathf.Max(b.size.x, b.size.z, 0.01f);
        g.transform.localScale *= length / longest;
        ModelUtil.PlaceOnGround(g, p, p.y);
        if (solid) ModelUtil.AddBoxCollider(g);
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        g.AddComponent<Fadeable>();
        return true;
    }

    // Pavement clutter for city streets: a bin, a hydrant, a news box or a mailbox.
    public static bool StreetClutter(Transform parent, Vector3 p)
    {
        float r = Dice(p, 21);
        if (r < 0.3f && Has("Hydrant")) { Sculpted(parent, "Hydrant", p, 0.95f, Dice(p, 22) * 360f); return true; }
        if (r < 0.5f && Has("NewsBox")) { Sculpted(parent, "NewsBox", p, 1.25f, Dice(p, 22) * 360f); return true; }
        if (r < 0.65f && Has("Mailbox")) { Sculpted(parent, "Mailbox", p, 1.3f, Dice(p, 22) * 360f); return true; }
        return TrashBin(parent, p);
    }

    // A food truck left where it was serving: hot dogs or tacos.
    public static bool FoodTruck(Transform parent, Vector3 p, float yaw)
    {
        string kind = Dice(p, 31) < 0.5f ? "HotDogTruck" : "TacoTruck";
        if (!Has(kind)) kind = kind == "HotDogTruck" ? "TacoTruck" : "HotDogTruck";
        return Long(parent, kind, p, 6.4f, yaw);
    }

    // A stone fountain, sized by the width of its basin. With water it plays: a spout on top and spray falling back.
    public static bool Fountain(Transform parent, Vector3 p, float width, bool running)
    {
        if (!Long(parent, "Fountain", p, width, Dice(p, 41) * 360f)) return false;
        if (running)
        {
            Transform f = parent.GetChild(parent.childCount - 1);
            Bounds b = ModelUtil.GetBounds(f.gameObject);
            var go = new GameObject("Fountain Spray");
            go.transform.SetParent(f, true);
            go.transform.position = new Vector3(p.x, b.max.y - b.size.y * 0.05f, p.z);
            FountainFx fx = go.AddComponent<FountainFx>();
            fx.reach = width * 0.18f;
            fx.drop = b.size.y * 0.75f;
        }
        return true;
    }
}

// Water playing in a fountain: a jet from the top, drops arcing out and falling into the basin, a little mist.
public class FountainFx : MonoBehaviour
{
    public float reach = 1.5f, drop = 2f;
    float due, mistDue;
    static readonly Color Water = new Color(0.75f, 0.9f, 1f, 0.75f);

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 p = transform.position;
        due -= dt;
        while (due <= 0f)
        {
            due += 0.012f;
            Vector2 d = Random.insideUnitCircle.normalized * Random.Range(0.6f, 1f);
            Vector3 v = new Vector3(d.x * reach, Random.Range(1.2f, 2.2f), d.y * reach);
            Fx.Mote(p + Vector3.up * Random.Range(0f, 0.3f), v, Water, Random.Range(0.06f, 0.12f), Random.Range(0.5f, 0.8f));
            Vector3 fall = new Vector3(d.x * reach * 0.6f, -drop * 1.4f, d.y * reach * 0.6f);
            Fx.Mote(p + new Vector3(d.x, 0f, d.y) * reach * 0.55f, fall, Water, Random.Range(0.05f, 0.1f), 0.7f);
        }
        mistDue -= dt;
        if (mistDue <= 0f)
        {
            mistDue = Random.Range(0.3f, 0.6f);
            Fx.Smoke(p - Vector3.up * drop * 0.8f, 1, reach * 1.2f, new Color(0.85f, 0.92f, 1f, 0.18f), reach * 0.6f, Vector3.up * 0.2f, 1.6f);
        }
    }
}
