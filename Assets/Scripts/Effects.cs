using System.Collections;
using UnityEngine;

// Simple visual effects built from primitives: expanding shockwave rings and a thrown grenade.
public class Effects : MonoBehaviour
{
    static Effects host;

    static Effects Host
    {
        get
        {
            if (!host) host = new GameObject("Effects").AddComponent<Effects>();
            return host;
        }
    }

    static Material Glow(Renderer r, Color c, float intensity)
    {
        Material m = r.material;
        m.color = c;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * intensity);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return m;
    }

    // A ring racing outward over the ground: blasts, stomps, auras going off.
    public static void Ring(Vector3 center, float radius, Color color, float duration = 0.3f)
    {
        Fx.Shockwave(center, radius, color, duration);
    }

    // Where a grenade thrown from `from` to `to` is, k = 0 (leaving the hand) to 1 (landing).
    // The flight itself and the aiming preview (GrenadePreview) both read this, so they cannot disagree.
    public static Vector3 GrenadePoint(Vector3 from, Vector3 to, float k)
    {
        Vector3 p = Vector3.Lerp(from, to, k);
        p.y = Mathf.Lerp(from.y, 0.15f, k) + Mathf.Sin(k * Mathf.PI) * 2.5f;
        return p;
    }

    public static void Grenade(Vector3 from, Vector3 to, float fuse, System.Action<Vector3> onExplode)
    {
        Host.StartCoroutine(Host.GrenadeRoutine(from, to, fuse, new Color(1f, 0.55f, 0.15f), onExplode));
    }

    // The Veteran's grenades: frag, smoke and flash each fly in their own colour.
    public static void Grenade(Vector3 from, Vector3 to, float fuse, Color ring, System.Action<Vector3> onExplode)
    {
        Host.StartCoroutine(Host.GrenadeRoutine(from, to, fuse, ring, onExplode));
    }

    IEnumerator GrenadeRoutine(Vector3 from, Vector3 to, float fuse, Color ring, System.Action<Vector3> onExplode)
    {
        bool frag = ring.r > 0.9f && ring.g < 0.7f;
        GameObject g = KitModels.Make("FragGrenade", 0.3f);
        if (g)
        {
            if (!frag) KitModels.Tint(g, ring.b > 0.95f && ring.r < 0.9f ? new Color(0.35f, 0.38f, 0.45f) : new Color(0.85f, 0.87f, 0.9f));
            foreach (Transform c in g.transform) c.localPosition -= Vector3.up * 0.15f;   // tumble about its middle
        }
        else
        {
            g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(g.GetComponent<Collider>());
            g.transform.localScale = new Vector3(0.2f, 0.27f, 0.2f);     // egg-shaped, tumbling, trailing a thread of smoke
            Glow(g.GetComponent<Renderer>(), new Color(0.35f, 0.4f, 0.25f), 0.3f);
        }
        float t = 0f, smokeDue = 0f;
        while (t < fuse)
        {
            t += Time.deltaTime;
            float k = t / fuse;
            g.transform.position = GrenadePoint(from, to, k);
            g.transform.Rotate(540f * Time.deltaTime, 320f * Time.deltaTime, 0f);
            smokeDue -= Time.deltaTime;
            if (smokeDue <= 0f) { smokeDue = 0.04f; Fx.Smoke(g.transform.position, 1, 0.16f, new Color(0.8f, 0.8f, 0.8f, 0.4f), 0.01f, Vector3.zero, 0.3f); }
            yield return null;
        }
        Destroy(g);
        Ring(to, 3.5f, ring, 0.35f);
        onExplode?.Invoke(to);
    }
}
