using UnityEngine;

// Makes the people of the world differ from one another: build, clothes colour, and something they wear or carry.
// Positions are in the local space of a ground-rooted character (feet at y = 0, head near 1.7).
public static class NpcLook
{
    static readonly Color[] Clothes =
    {
        new Color(0.75f, 0.85f, 1f), new Color(1f, 0.8f, 0.7f), new Color(0.8f, 1f, 0.8f), new Color(1f, 0.95f, 0.7f),
        new Color(0.85f, 0.75f, 1f), new Color(0.7f, 0.7f, 0.75f), new Color(1f, 0.7f, 0.75f), new Color(0.65f, 0.9f, 0.95f),
    };

    public static Color RandomClothes() => Clothes[Random.Range(0, Clothes.Length)];

    // Taller, shorter, broader, slimmer.
    public static void Build(Transform model)
    {
        if (!model) return;
        float w = Random.Range(0.9f, 1.14f);
        Vector3 s = model.localScale;
        model.localScale = new Vector3(s.x * w, s.y * Random.Range(0.94f, 1.05f), s.z * w);
    }

    static GameObject Bit(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color, Vector3 euler = default, float glow = 0f)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Object.Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.transform.localRotation = Quaternion.Euler(euler);
        Material m = g.GetComponent<Renderer>().material;
        m.color = color;
        if (glow > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", color * glow); }
        return g;
    }

    // A crouching survivor: what they managed to grab lies on the ground next to them.
    public static void Civilian(Transform root)
    {
        Color c = new[] { new Color(0.5f, 0.2f, 0.2f), new Color(0.2f, 0.35f, 0.5f), new Color(0.35f, 0.3f, 0.2f), new Color(0.2f, 0.4f, 0.25f), new Color(0.6f, 0.5f, 0.2f) }[Random.Range(0, 5)];
        Vector3 side = new Vector3(Random.value < 0.5f ? 0.6f : -0.6f, 0f, Random.Range(-0.2f, 0.3f));
        switch (Random.Range(0, 6))
        {
            case 0: Bit(root, PrimitiveType.Cube, side + Vector3.up * 0.28f, new Vector3(0.28f, 0.55f, 0.75f), c); break;                                   // suitcase
            case 1: Bit(root, PrimitiveType.Capsule, side + Vector3.up * 0.2f, new Vector3(0.35f, 0.4f, 0.35f), c, new Vector3(0f, 0f, 90f)); break;         // duffel bag
            case 2: Bit(root, PrimitiveType.Cube, side + Vector3.up * 0.2f, new Vector3(0.45f, 0.4f, 0.45f), new Color(0.65f, 0.5f, 0.35f)); break;          // cardboard box
            case 3:                                                                                                                                          // grocery bags
                Bit(root, PrimitiveType.Cube, side + Vector3.up * 0.2f, new Vector3(0.3f, 0.4f, 0.2f), new Color(0.9f, 0.9f, 0.85f));
                Bit(root, PrimitiveType.Cube, side + new Vector3(0.1f, 0.17f, 0.3f), new Vector3(0.28f, 0.34f, 0.2f), new Color(0.9f, 0.9f, 0.85f), new Vector3(0f, 30f, 0f));
                break;
            case 4: Bit(root, PrimitiveType.Sphere, side + Vector3.up * 0.2f, new Vector3(0.35f, 0.4f, 0.3f), c); break;                                     // backpack set down
            default: break;                                                                                                                                  // empty-handed
        }
    }

    // Shopkeepers stand upright, so they can wear things. Each trade looks its part and no two are the same.
    public static void Vendor(Transform root, VendorKind kind)
    {
        int v = Random.Range(0, 3);
        switch (kind)
        {
            case VendorKind.Healer:
                Bit(root, PrimitiveType.Cube, new Vector3(0f, 1.2f, 0.19f), new Vector3(0.22f, 0.07f, 0.02f), new Color(0.9f, 0.1f, 0.1f), glow: 0.6f);       // red cross on the chest
                Bit(root, PrimitiveType.Cube, new Vector3(0f, 1.2f, 0.19f), new Vector3(0.07f, 0.22f, 0.02f), new Color(0.9f, 0.1f, 0.1f), glow: 0.6f);
                if (v == 0) Bit(root, PrimitiveType.Cylinder, new Vector3(0f, 1.82f, 0f), new Vector3(0.3f, 0.05f, 0.3f), Color.white);                       // nurse cap
                else if (v == 1) Bit(root, PrimitiveType.Cube, new Vector3(0f, 1.62f, 0.14f), new Vector3(0.24f, 0.1f, 0.04f), new Color(0.6f, 0.85f, 0.9f)); // surgical mask
                else Bit(root, PrimitiveType.Cube, new Vector3(0.3f, 0.75f, 0f), new Vector3(0.12f, 0.3f, 0.36f), new Color(0.85f, 0.85f, 0.85f));            // first-aid bag
                break;
            case VendorKind.Gunsmith:
                Bit(root, PrimitiveType.Cube, new Vector3(0f, 0.95f, 0.17f), new Vector3(0.42f, 0.7f, 0.03f), new Color(0.3f, 0.22f, 0.15f));                 // leather apron
                Bit(root, PrimitiveType.Cube, new Vector3(0.05f, 1.25f, 0.18f), new Vector3(0.6f, 0.07f, 0.04f), new Color(0.2f, 0.15f, 0.1f), new Vector3(0f, 0f, 35f));   // bandolier
                if (v == 0) Bit(root, PrimitiveType.Cylinder, new Vector3(0f, 1.8f, 0.02f), new Vector3(0.34f, 0.06f, 0.4f), new Color(0.5f, 0.12f, 0.1f));   // cap
                else if (v == 1) Bit(root, PrimitiveType.Cylinder, new Vector3(0f, 1.8f, 0f), new Vector3(0.62f, 0.03f, 0.62f), new Color(0.45f, 0.35f, 0.22f)); // wide hat
                else Bit(root, PrimitiveType.Cube, new Vector3(0f, 1.66f, 0.14f), new Vector3(0.26f, 0.06f, 0.04f), new Color(0.05f, 0.05f, 0.05f));          // shooting glasses
                break;
            default:
                Bit(root, PrimitiveType.Cube, new Vector3(0f, 1.15f, -0.24f), new Vector3(0.4f, 0.5f, 0.22f), new Color(0.2f, 0.35f, 0.55f));                 // backpack
                if (v == 0) Bit(root, PrimitiveType.Cylinder, new Vector3(0f, 1.47f, 0f), new Vector3(0.3f, 0.06f, 0.3f), new Color(0.8f, 0.3f, 0.25f));      // scarf
                else if (v == 1) Bit(root, PrimitiveType.Sphere, new Vector3(0f, 1.8f, 0f), new Vector3(0.32f, 0.2f, 0.32f), new Color(0.3f, 0.5f, 0.35f));   // beanie
                else Bit(root, PrimitiveType.Cube, new Vector3(0f, 1.02f, 0.17f), new Vector3(0.44f, 0.08f, 0.05f), new Color(0.6f, 0.45f, 0.2f));            // tool belt
                break;
        }
    }
}
