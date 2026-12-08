using System.Collections.Generic;
using UnityEngine;

// A crack torn in the road, glowing from below. This is where the possessed climb out.
public class Rift : MonoBehaviour
{
    public static readonly List<Rift> All = new List<Rift>();
    Light glow;
    float flare;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public static Rift Create(Transform parent, Vector3 at, float yaw, float size, Color road)
    {
        at.y = 0f;
        GameObject root = new GameObject("Rift");
        root.transform.SetParent(parent, false);
        root.transform.position = at;
        Rift rift = root.AddComponent<Rift>();

        Color dark = new Color(0.02f, 0.015f, 0.02f);
        Color hot = new Color(1f, 0.32f, 0.06f);
        Color rubble = Color.Lerp(road, Color.black, 0.25f);

        // A zigzag of segments: black gap, a glowing vein inside it, hairline cracks branching off.
        int segments = Mathf.RoundToInt(7 + size * 3.5f);
        float heading = yaw;
        Vector3 p = at - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * segments * 0.42f * size;
        for (int i = 0; i < segments; i++)
        {
            heading = yaw + Random.Range(-46f, 46f);
            float len = Random.Range(0.7f, 1.25f) * size;
            Quaternion q = Quaternion.Euler(0f, heading, 0f);
            Vector3 mid = p + q * Vector3.forward * len * 0.5f;
            float taper = 1f - Mathf.Abs(i - (segments - 1) * 0.5f) / segments;      // widest in the middle
            float width = (0.22f + 0.5f * taper) * size;
            Props.Part(root.transform, PrimitiveType.Cube, mid + Vector3.up * 0.012f, new Vector3(width, 0.012f, len + 0.15f), dark, euler: new Vector3(0f, heading, 0f));
            Props.Part(root.transform, PrimitiveType.Cube, mid + Vector3.up * 0.02f, new Vector3(width * 0.3f, 0.012f, len * 1.02f), Color.Lerp(hot, new Color(1f, 0.8f, 0.3f), taper * 0.6f), glow: 3.5f, euler: new Vector3(0f, heading + Random.Range(-6f, 6f), 0f));
            if (Random.value < 0.7f)
            {
                float side = heading + (Random.value < 0.5f ? 1f : -1f) * Random.Range(40f, 75f);
                float bl = Random.Range(0.8f, 1.8f) * size;
                Vector3 bm = mid + Quaternion.Euler(0f, side, 0f) * Vector3.forward * bl * 0.5f;
                Props.Part(root.transform, PrimitiveType.Cube, bm + Vector3.up * 0.011f, new Vector3(0.07f * size, 0.01f, bl), dark, euler: new Vector3(0f, side, 0f));
            }
            // Slabs of asphalt pushed up along the edges.
            if (Random.value < 0.8f)
            {
                Vector3 edge = mid + q * Vector3.right * (width * 0.5f + 0.25f) * (Random.value < 0.5f ? 1f : -1f);
                Props.Part(root.transform, PrimitiveType.Cube, edge + Vector3.up * 0.08f, new Vector3(Random.Range(0.4f, 0.9f), 0.1f, Random.Range(0.4f, 0.9f)) * size, rubble,
                    euler: new Vector3(Random.Range(-18f, 18f), Random.Range(0f, 90f), Random.Range(-18f, 18f)));
            }
            p += q * Vector3.forward * len;
        }

        // The heat of it: light spilling over the road along the whole crack, a hotter pool at its heart, embers and smoke climbing out.
        float reach = segments * 0.9f * size;
        Quaternion lie = Quaternion.Euler(0f, yaw, 0f);
        FxQuad spill = Fx.Quad(Fx.DiscTex, true, at + Vector3.up * 0.035f, lie, new Vector2(2.6f * size, reach * 1.15f), new Vector2(2.6f * size, reach * 1.15f), new Color(1f, 0.36f, 0.08f, 0.34f), 0f, root.transform);
        spill.pulse = 0.5f;
        spill.pulseSpeed = 1.6f;
        FxQuad heart = Fx.Quad(Fx.DiscTex, true, at + Vector3.up * 0.04f, lie, new Vector2(1.3f * size, reach * 0.5f), new Vector2(1.3f * size, reach * 0.5f), new Color(1f, 0.7f, 0.25f, 0.5f), 0f, root.transform);
        heart.pulse = 0.6f;
        heart.pulseSpeed = 4f;
        SmolderFx smolder = root.AddComponent<SmolderFx>();
        smolder.length = reach;
        smolder.yaw = yaw;
        GameObject core = Props.Part(root.transform, PrimitiveType.Sphere, at + Vector3.up * 0.02f, new Vector3(0.5f, 0.06f, 0.5f) * size, hot, glow: 4f);
        rift.glow = Props.PointLight(root.transform, at + Vector3.up * 0.8f, new Color(1f, 0.4f, 0.12f), 1.4f, 5f + 2f * size);
        core.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Props.Merge(root.transform);
        return rift;
    }

    // Something is coming up.
    public void Flare()
    {
        flare = 1f;
        Effects.Ring(transform.position, 2.2f, new Color(1f, 0.35f, 0.08f), 0.45f);
        // Something forces its way up: fire spits out of the crack, the road throws sparks and dust.
        Fx.Flames(transform.position, 7, 0.7f, 0.5f, 1.2f, 0.5f);
        Fx.Sparks(transform.position + Vector3.up * 0.2f, new Color(1f, 0.6f, 0.2f), 12, 8f);
        Fx.Smoke(transform.position + Vector3.up * 0.3f, 4, 0.8f, new Color(0.14f, 0.11f, 0.1f, 0.8f), 0.5f, Vector3.up * 0.8f, 1.2f);
    }

    void Update()
    {
        flare = Mathf.MoveTowards(flare, 0f, Time.deltaTime * 1.5f);
        if (glow) glow.intensity = 1.1f + 0.5f * Mathf.PerlinNoise(Time.time * 3f, transform.position.x) + flare * 4f;
    }
}
