using System.Collections;
using UnityEngine;

// The look of a fight: muzzle flashes, ejected shells, sparks, slashes, jagged lightning, explosions, dust, camera shake.
// The light, fire and smoke are drawn by Fx.cs (comic-style particles from shared pools); only solid bits
// that bounce on the road (shell cases, chunks of asphalt) are still small objects.
public static class CombatFx
{
    public static float Shake;      // read and decayed by IsometricCamera

    public static void Kick(float amount) => Shake = Mathf.Min(0.7f, Mathf.Max(Shake, amount));

    static GameObject Bit(PrimitiveType type, Vector3 pos, Vector3 scale, Color color, float glow, Quaternion rot)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Object.Destroy(g.GetComponent<Collider>());
        g.transform.position = pos;
        g.transform.rotation = rot;
        g.transform.localScale = scale;
        Renderer r = g.GetComponent<Renderer>();
        Material m = r.material;
        m.color = color;
        if (glow > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", color * glow); }
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return g;
    }

    static void Fly(GameObject g, Vector3 velocity, float gravity, float life, float spin = 0f, bool grow = false)
    {
        FxBit b = g.AddComponent<FxBit>();
        b.velocity = velocity;
        b.gravity = gravity;
        b.life = life;
        b.spin = spin;
        b.grow = grow;
    }

    static void Flash(Vector3 pos, Color color, float intensity, float range, float life)
    {
        Light l = new GameObject("Flash").AddComponent<Light>();
        l.transform.position = pos;
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.gameObject.AddComponent<FxFade>().life = life;
    }

    // ---------- Guns ----------

    public static void Muzzle(Vector3 pos, Vector3 dir, Color color, float size = 1f)
    {
        // A spiky flash at the barrel, a tongue of fire and sparks thrown forward, a wisp of smoke left behind.
        Vector3 tip = pos + dir * 0.2f * size;
        Fx.Star(tip, color, 0.75f * size, 0.07f);
        Fx.Flash(tip, color, 1.3f * size, 0.08f);
        Fx.Flash(pos + dir * 0.55f * size, Color.Lerp(color, Color.white, 0.5f), 0.55f * size, 0.06f);
        Fx.Sparks(tip, Color.Lerp(color, Color.white, 0.3f), 3, 9f * size, dir * 2f, 0.07f);
        Fx.Smoke(tip, 1, 0.3f * size, new Color(0.75f, 0.75f, 0.78f, 0.5f), 0.03f, dir * 1.2f + Vector3.up * 0.5f, 0.45f);
        Flash(pos, color, 3.5f * size, 5f, 0.06f);
    }

    public static void Shell(Vector3 pos, Vector3 right)
    {
        GameObject g = Bit(PrimitiveType.Cylinder, pos, new Vector3(0.025f, 0.035f, 0.025f), new Color(0.9f, 0.7f, 0.25f), 0.6f, Random.rotation);
        Fly(g, right * Random.Range(1.5f, 2.5f) + Vector3.up * Random.Range(2f, 3f), 12f, 0.7f, 900f);
    }

    // Sparks where a shot or a blow lands.
    public static void Impact(Vector3 pos, Color color, int count = 5, float force = 4f)
    {
        float big = Mathf.Clamp(count / 5f, 0.7f, 2.2f);
        Fx.Star(pos, color, 0.6f * big, 0.1f);
        Fx.Flash(pos, color, 0.9f * big, 0.1f);
        Fx.Sparks(pos, Color.Lerp(color, Color.white, 0.25f), count + 2, force * 1.3f);
    }

    // The straight bright line of a bullet plus a thin slower streak behind it.
    public static void Shot(MonoBehaviour host, Vector3 from, Vector3 to, Color color, float width = 0.05f)
    {
        Tracer.Draw(host, from, to, Color.Lerp(color, Color.white, 0.55f), width * 0.9f, 0.07f);            // the bullet: a hot thin core
        Tracer.Draw(host, from, to, new Color(color.r, color.g, color.b, 0.5f), width * 3.2f, 0.14f);        // the glow it leaves in the air
    }

    // ---------- Melee ----------

    // A glowing arc in front of the hero, swept from one side to the other.
    public static void Slash(Vector3 center, Vector3 forward, float radius, float halfAngle, Color color)
    {
        // One drawn crescent sweeping out from the hero, a paler one inside it, and sparks off its edge.
        center.y += 0.9f;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        Quaternion q = Quaternion.LookRotation(forward.normalized);
        float wide = Mathf.Clamp(halfAngle / 60f, 0.6f, 1.5f);
        Vector2 from = new Vector2(radius * 1.5f * wide, radius * 1.5f), to = new Vector2(radius * 2.3f * wide, radius * 2.3f);
        Fx.Quad(Fx.SlashTex, true, center + forward.normalized * radius * 0.95f, q, from, to, color, 0.18f);
        Fx.Quad(Fx.SlashTex, true, center + forward.normalized * radius * 0.78f + Vector3.up * 0.02f, q, from * 0.8f, to * 0.85f, Color.Lerp(color, Color.white, 0.7f), 0.12f);
        Fx.Sparks(center + forward.normalized * radius * 0.8f, color, 4, 5f, forward.normalized);
    }

    // Chunks of road thrown up by a heavy blow.
    public static void Debris(Vector3 pos, int count, float force, Color color)
    {
        pos.y = GroundHeight.Y(pos) + 0.1f;
        for (int i = 0; i < count; i++)
        {
            Vector2 c = Random.insideUnitCircle.normalized;
            Vector3 v = new Vector3(c.x, Random.Range(0.8f, 1.6f), c.y);
            float s = Random.Range(0.08f, 0.22f);
            GameObject g = Bit(PrimitiveType.Cube, pos + new Vector3(c.x, 0f, c.y) * 0.5f, Vector3.one * s, color, 0f, Random.rotation);
            Fly(g, v * Random.Range(force * 0.5f, force), 14f, Random.Range(0.5f, 0.9f), 500f);
        }
    }

    public static void Dust(Vector3 pos, int count = 6)
    {
        pos.y = GroundHeight.Y(pos) + 0.15f;
        Fx.Smoke(pos, count, 0.55f, new Color(0.66f, 0.61f, 0.54f, 0.7f), 0.35f, Vector3.zero, 0.55f);
    }

    // ---------- Explosions and energy ----------

    public static void Explosion(Vector3 pos, float radius, Color color)
    {
        pos.y = GroundHeight.Y(pos) + 0.4f;
        // White-hot flash and a comic burst, a ball of flame thrown outward, black smoke rolling up after it,
        // sparks and chunks of road, a shock ring over the ground and a scorch of light where it went off.
        Fx.Flash(pos + Vector3.up * 0.3f, Color.white, radius * 2.6f, 0.12f);
        Fx.Flash(pos + Vector3.up * 0.3f, color, radius * 3.4f, 0.28f);
        Fx.Star(pos + Vector3.up * 0.5f, color, radius * 1.8f, 0.2f);
        Fx.Flames(pos, 14, radius * 0.55f, radius * 0.25f, radius * 1.5f, 0.5f);
        Fx.Flames(pos + Vector3.up * 0.3f, 6, radius * 0.7f, radius * 0.15f, 0.4f, 0.6f);
        Fx.Smoke(pos + Vector3.up * 0.6f, 9, radius * 0.5f, new Color(0.13f, 0.12f, 0.12f, 0.9f), radius * 0.3f, Vector3.up * 1.1f, 1.3f);
        Fx.Sparks(pos + Vector3.up * 0.2f, Color.Lerp(color, Color.white, 0.4f), 22, 12f, default, 0.11f);
        Fx.Quad(Fx.DiscTex, false, new Vector3(pos.x, GroundHeight.Y(pos) + 0.14f, pos.z), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Vector2.one * radius * 1.1f, Vector2.one * radius * 1.3f, new Color(0.03f, 0.02f, 0.02f, 0.6f), 3.5f);
        Debris(pos, 8, 6f, new Color(0.2f, 0.2f, 0.2f));
        Flash(pos + Vector3.up, color, 7f, radius * 3.5f, 0.2f);
        Effects.Ring(pos, radius, color, 0.3f);
        Kick(0.45f);
    }

    // A jagged bolt: the line is broken into pieces that are pushed off to the sides.
    public static void Lightning(MonoBehaviour host, Vector3 from, Vector3 to, Color color, float width = 0.07f)
    {
        float len = Vector3.Distance(from, to);
        int pieces = Mathf.Clamp(Mathf.RoundToInt(len / 0.8f), 3, 12);
        for (int pass = 0; pass < 2; pass++)
        {
            Vector3 prev = from;
            for (int i = 1; i <= pieces; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / (float)pieces);
                if (i < pieces) p += Random.insideUnitSphere * (pass == 0 ? 0.28f : 0.45f);
                Tracer.Draw(host, prev, p, pass == 0 ? color : new Color(color.r, color.g, color.b, 0.4f), pass == 0 ? width : width * 0.5f, pass == 0 ? 0.1f : 0.16f);
                prev = p;
            }
        }
        Impact(to, color, 4, 3f);
        Flash(to, color, 3f, 4f, 0.08f);
    }

    // Motes that rise and spin: buffs, charms, heals.
    public static void Rise(Vector3 pos, Color color, int count = 10, float radius = 0.7f)
    {
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count;
            Vector3 off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            Fx.Mote(pos + off + Vector3.up * Random.Range(0.1f, 0.6f), Vector3.up * Random.Range(1.5f, 2.6f) + Vector3.Cross(Vector3.up, off) * 1.5f, color, Random.Range(0.16f, 0.3f), Random.Range(0.5f, 0.9f));
        }
    }

    // Fading copies of light left behind by a dash.
    public static IEnumerator Trail(Transform who, float seconds, Color color)
    {
        float t = 0f;
        while (t < seconds && who)
        {
            GameObject g = Bit(PrimitiveType.Capsule, who.position, new Vector3(0.55f, 0.9f, 0.55f), color, 3f, who.rotation);
            Fly(g, Vector3.zero, 0f, 0.18f);
            t += 0.03f;
            yield return new WaitForSeconds(0.03f);
        }
    }
}

// One flying piece of an effect.
public class FxBit : MonoBehaviour
{
    public Vector3 velocity;
    public float gravity, life = 0.3f, spin;
    public bool grow;
    Vector3 baseScale, axis;
    float age;
    Material mat;

    void Start()
    {
        baseScale = transform.localScale;
        axis = Random.onUnitSphere;
        Renderer r = GetComponent<Renderer>();
        if (r) mat = r.material;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        float k = age / life;
        velocity.y -= gravity * Time.deltaTime;
        Vector3 p = transform.position + velocity * Time.deltaTime;
        float floor = GroundHeight.Y(p) + 0.03f;
        if (gravity > 0f && p.y < floor) { p.y = floor; velocity = new Vector3(velocity.x * 0.5f, -velocity.y * 0.35f, velocity.z * 0.5f); }
        transform.position = p;
        if (spin != 0f) transform.Rotate(axis, spin * Time.deltaTime, Space.World);
        transform.localScale = grow ? baseScale * (1f + k * 1.6f) * (1f - k * k) : baseScale * (1f - k * k);
    }

    void OnDestroy() { if (mat) Destroy(mat); }
}

public class FxFade : MonoBehaviour
{
    public float life = 0.1f;
    Light l;
    float start, age;
    void Start() { l = GetComponent<Light>(); if (l) start = l.intensity; }
    void Update()
    {
        age += Time.deltaTime;
        if (l) l.intensity = start * Mathf.Clamp01(1f - age / life);
        if (age >= life) Destroy(gameObject);
    }
}
