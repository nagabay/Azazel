using UnityEngine;

// Shown while a grenade throw is being aimed (right mouse held): the arc the grenade will fly and the circle its blast will cover.
// The arc is drawn from Effects.GrenadePoint, the same curve the thrown grenade follows, and the circle is the blast radius
// the explosion really uses, so what is shown is what happens.
public class GrenadePreview : MonoBehaviour
{
    const int ArcPoints = 28, RingPoints = 48;

    static GrenadePreview instance;
    static Material material;
    LineRenderer arc, ring;
    Transform disc, mark;
    Renderer discRenderer;

    public static bool Visible => instance && instance.gameObject.activeSelf;
    public static Vector3 Landing { get; private set; }     // where the shown throw comes down

    static LineRenderer Line(Transform parent, string name, int points, bool loop, float width)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.material = material;
        lr.positionCount = points;
        lr.loop = loop;
        lr.useWorldSpace = true;
        lr.startWidth = lr.endWidth = width;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        return lr;
    }

    static Transform Flat(Transform parent, string name, out Renderer r)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        r = go.GetComponent<Renderer>();
        r.sharedMaterial = new Material(material);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    static GrenadePreview Get()
    {
        if (instance) return instance;
        if (!material) material = new Material(Shader.Find("Sprites/Default"));
        GameObject g = new GameObject("Grenade Preview");
        instance = g.AddComponent<GrenadePreview>();
        instance.arc = Line(g.transform, "Arc", ArcPoints, false, 0.13f);
        instance.ring = Line(g.transform, "Blast Edge", RingPoints, true, 0.12f);
        instance.disc = Flat(g.transform, "Blast Area", out instance.discRenderer);
        instance.mark = Flat(g.transform, "Landing Point", out Renderer markRenderer);
        markRenderer.sharedMaterial.color = new Color(1f, 0.95f, 0.7f, 0.95f);
        instance.mark.localScale = new Vector3(0.35f, 0.01f, 0.35f);
        return instance;
    }

    // enemiesInBlast: how many would be hit, so the circle can warn or promise.
    public static void Show(Vector3 from, Vector3 to, float radius, int enemiesInBlast)
    {
        GrenadePreview p = Get();
        if (!p.gameObject.activeSelf) p.gameObject.SetActive(true);
        Landing = to;

        bool hits = enemiesInBlast > 0;
        Color edge = hits ? new Color(1f, 0.3f, 0.12f, 1f) : new Color(1f, 0.72f, 0.2f, 0.95f);
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 9f);

        // The flight, fading in from the hand so the eye is led to the landing point.
        for (int i = 0; i < ArcPoints; i++)
            p.arc.SetPosition(i, Effects.GrenadePoint(from, to, i / (ArcPoints - 1f)));
        p.arc.startColor = new Color(1f, 0.9f, 0.6f, 0.45f);
        p.arc.endColor = new Color(edge.r, edge.g, edge.b, 0.95f);

        Vector3 ground = new Vector3(to.x, GroundHeight.Y(to) + 0.19f, to.z);
        for (int i = 0; i < RingPoints; i++)
        {
            float a = i / (float)RingPoints * Mathf.PI * 2f;
            p.ring.SetPosition(i, ground + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
        }
        p.ring.startColor = p.ring.endColor = new Color(edge.r, edge.g, edge.b, edge.a * pulse);

        p.disc.position = new Vector3(to.x, GroundHeight.Y(to) + 0.165f, to.z);
        p.disc.localScale = new Vector3(radius * 2f, 0.005f, radius * 2f);
        p.discRenderer.sharedMaterial.color = new Color(edge.r, edge.g, edge.b, hits ? 0.3f : 0.16f);
        p.mark.position = new Vector3(to.x, GroundHeight.Y(to) + 0.18f, to.z);
    }

    public static void Hide()
    {
        if (instance && instance.gameObject.activeSelf) instance.gameObject.SetActive(false);
    }
}
