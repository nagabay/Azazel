using System.Collections;
using UnityEngine;

// The kinds of possessed. Each one asks the player a different question, the way good action RPGs do:
//   Possessed  the crowd. Walks at you and swings.                      -> "can you keep moving?"
//   Runner     small, fast, weak, comes in packs and lunges.            -> "can you deal with a swarm?"
//   Brute      huge and slow. Marks the ground, then slams it.          -> "can you step out in time?"
//   Spitter    keeps its distance and spits slow bolts you can dodge.   -> "can you close the gap?"
//   Bloater    runs at you and bursts. Bursts hurt other possessed too. -> "can you kill it far away, or use it?"
//   Howler     stays back and howls: everything near it gets faster.    -> "do you pick the right target first?"
// Any of them can also be a Champion: bigger, tougher, glowing, and it drops money.
// A stun (or the Siren's charm) interrupts an ability that is winding up.
public enum EnemyKind { Possessed, Runner, Brute, Spitter, Bloater, Howler }

public struct EnemyProfile
{
    public string name;
    public float scale, health, damage, speedMin, speedMax, cooldown, range, keepDistance;
    public bool noMelee;
    public Color tint;

    public static EnemyProfile For(EnemyKind k)
    {
        switch (k)
        {
            case EnemyKind.Runner:
                return new EnemyProfile { name = "Runner", scale = 0.78f, health = 0.45f, damage = 0.6f, speedMin = 4.0f, speedMax = 4.6f, cooldown = 0.8f, range = 1.3f, tint = new Color(0.62f, 0.7f, 0.62f) };
            case EnemyKind.Brute:
                return new EnemyProfile { name = "Brute", scale = 1.45f, health = 3.2f, damage = 1.6f, speedMin = 1.7f, speedMax = 2.0f, cooldown = 1.6f, range = 2.1f, tint = new Color(0.55f, 0.26f, 0.2f) };
            case EnemyKind.Spitter:
                return new EnemyProfile { name = "Spitter", scale = 0.95f, health = 0.7f, damage = 0.9f, speedMin = 2.4f, speedMax = 2.8f, cooldown = 1.1f, range = 1.5f, keepDistance = 9f, noMelee = true, tint = new Color(0.45f, 0.75f, 0.32f) };
            case EnemyKind.Bloater:
                return new EnemyProfile { name = "Bloater", scale = 1.15f, health = 1.3f, damage = 1f, speedMin = 2.9f, speedMax = 3.3f, cooldown = 1.1f, range = 1.5f, noMelee = true, tint = new Color(0.95f, 0.6f, 0.25f) };
            case EnemyKind.Howler:
                return new EnemyProfile { name = "Howler", scale = 1.05f, health = 1.1f, damage = 0.7f, speedMin = 2.3f, speedMax = 2.6f, cooldown = 1.1f, range = 1.5f, keepDistance = 7f, noMelee = true, tint = new Color(0.6f, 0.35f, 0.85f) };
            default:
                return new EnemyProfile { name = "Possessed", scale = 1f, health = 1f, damage = 1f, speedMin = 2.2f, speedMax = 3.0f, cooldown = 1.1f, range = 1.5f, tint = new Color(0.75f, 0.35f, 0.35f) };
        }
    }

    // Small shapes that make each kind readable at a glance from the camera's height.
    // Local space of the enemy root: feet at y = -1, head near y = +0.8.
    public static Transform Decorate(Transform root, EnemyKind k, bool elite)
    {
        Transform x = new GameObject("Extras").transform;
        x.SetParent(root, false);
        switch (k)
        {
            case EnemyKind.Brute:
                Color horn = new Color(0.85f, 0.8f, 0.7f);
                Bit(x, PrimitiveType.Cube, new Vector3(0.2f, 1.0f, 0.02f), new Vector3(0.09f, 0.4f, 0.09f), horn, 0f, new Vector3(0f, 0f, -28f));
                Bit(x, PrimitiveType.Cube, new Vector3(-0.2f, 1.0f, 0.02f), new Vector3(0.09f, 0.4f, 0.09f), horn, 0f, new Vector3(0f, 0f, 28f));
                Bit(x, PrimitiveType.Cube, new Vector3(0.42f, 0.5f, 0f), new Vector3(0.28f, 0.2f, 0.34f), new Color(0.25f, 0.22f, 0.22f), 0f, new Vector3(0f, 0f, -20f));
                Bit(x, PrimitiveType.Cube, new Vector3(-0.42f, 0.5f, 0f), new Vector3(0.28f, 0.2f, 0.34f), new Color(0.25f, 0.22f, 0.22f), 0f, new Vector3(0f, 0f, 20f));
                break;
            case EnemyKind.Spitter:
                Bit(x, PrimitiveType.Sphere, new Vector3(0f, 0.42f, 0.24f), new Vector3(0.3f, 0.34f, 0.26f), new Color(0.5f, 1f, 0.2f), 2.5f);
                Bit(x, PrimitiveType.Sphere, new Vector3(0.16f, 0.2f, 0.2f), Vector3.one * 0.16f, new Color(0.5f, 1f, 0.2f), 2f);
                break;
            case EnemyKind.Bloater:
                Bit(x, PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0.12f), new Vector3(0.95f, 0.85f, 0.9f), new Color(1f, 0.45f, 0.1f), 1.6f).AddComponent<Throb>();
                break;
            case EnemyKind.Howler:
                Bit(x, PrimitiveType.Cylinder, new Vector3(0f, 1.15f, 0f), new Vector3(0.55f, 0.015f, 0.55f), new Color(0.75f, 0.35f, 1f), 3f);
                Bit(x, PrimitiveType.Cube, new Vector3(0f, 0.3f, -0.22f), new Vector3(0.75f, 0.9f, 0.06f), new Color(0.2f, 0.1f, 0.3f));   // ragged cloak
                break;
            case EnemyKind.Runner:
                Bit(x, PrimitiveType.Cube, new Vector3(0f, 0.55f, -0.16f), new Vector3(0.1f, 0.5f, 0.1f), new Color(0.2f, 0.2f, 0.2f), 0f, new Vector3(25f, 0f, 0f));   // spine ridge
                break;
        }
        if (elite)
        {
            Bit(x, PrimitiveType.Cylinder, new Vector3(0f, -0.95f, 0f), new Vector3(1.5f, 0.01f, 1.5f), new Color(1f, 0.8f, 0.2f), 2.5f);
            Light l = new GameObject("Champion Light").AddComponent<Light>();
            l.transform.SetParent(x, false);
            l.transform.localPosition = Vector3.up * 0.6f;
            l.type = LightType.Point;
            l.color = new Color(1f, 0.75f, 0.25f);
            l.intensity = 1.6f;
            l.range = 4f;
        }
        return x;
    }

    static GameObject Bit(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color, float glow = 0f, Vector3 euler = default)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Object.Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.transform.localRotation = Quaternion.Euler(euler);
        Renderer r = g.GetComponent<Renderer>();
        r.material.color = color;
        if (glow > 0f)
        {
            r.material.EnableKeyword("_EMISSION");
            r.material.SetColor("_EmissionColor", color * glow);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return g;
    }
}

// What a kind does besides walking and swinging.
[RequireComponent(typeof(EnemyAI))]
public class EnemyAbility : MonoBehaviour
{
    public Transform target;
    public int championGold;

    EnemyAI ai;
    Health health;
    CharacterController cc;
    float next;

    void Start()
    {
        ai = GetComponent<EnemyAI>();
        health = GetComponent<Health>();
        cc = GetComponent<CharacterController>();
        next = Time.time + Random.Range(1.5f, 3f);
        health.OnDeath += OnDeath;
    }

    void OnDeath(Health h)
    {
        Vector3 p = transform.position;
        if (ai.kind == EnemyKind.Bloater) Blast.At(p, 3.2f, 0.75f, ai.damage * 2.2f, target, this);
        if (ai.elite) for (int i = 0; i < 3; i++) GoldDrop.Spawn(Mathf.Max(1, Mathf.RoundToInt(championGold * GameBootstrap.EnemyDropScale)), p);
    }

    float Dist()
    {
        Vector3 d = target.position - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    bool Interrupted => !ai || ai.IsDead || ai.IsStunned || ai.IsBlind || ai.IsCharmed;

    void Update()
    {
        if (!target || !ai || ai.IsDead || ai.IsCharmed || ai.IsStunned || ai.IsBlind || ai.IsBusy || ai.dormant) return;
        float d = Dist();
        if (d > 40f) return;

        // The bloater has no timer: it pops the moment it reaches you.
        if (ai.kind == EnemyKind.Bloater)
        {
            if (d < 2.1f) { health.showDamageNumbers = false; health.TakeDamage(1e7f); }
            return;
        }
        if (Time.time < next) return;

        switch (ai.kind)
        {
            case EnemyKind.Runner:
                if (d > 3f && d < 7f) { next = Time.time + Random.Range(3f, 4.5f); StartCoroutine(Lunge()); }
                break;
            case EnemyKind.Brute:
                if (d < 5f) { next = Time.time + Random.Range(4.5f, 6f); StartCoroutine(Slam()); }
                break;
            case EnemyKind.Spitter:
                if (d < 15f) { next = Time.time + Random.Range(2.2f, 3f); StartCoroutine(Spit()); }
                break;
            case EnemyKind.Howler:
                if (d < 16f) { next = Time.time + Random.Range(6.5f, 8f); StartCoroutine(Howl()); }
                break;
        }
    }

    void Face(Vector3 p)
    {
        Vector3 d = p - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
    }

    void Hurt(float amount)
    {
        Health h = target ? target.GetComponent<Health>() : null;
        if (h && !h.IsDead) h.TakeDamage(amount);
    }

    IEnumerator Lunge()
    {
        Vector3 dir = target.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) yield break;
        dir.Normalize();
        const float length = 6f, wind = 0.4f, duration = 0.25f;
        Face(transform.position + dir);
        ai.busyUntil = Time.time + wind + duration + 0.25f;
        Telegraph.Lane(transform.position, dir, length, 1.1f, wind);
        yield return new WaitForSeconds(wind);
        if (Interrupted) yield break;
        bool hit = false;
        float t = 0f;
        while (t < duration && !Interrupted)
        {
            t += Time.deltaTime;
            if (cc && cc.enabled) cc.Move(dir * (length / duration) * Time.deltaTime);
            if (!hit && target && Dist() < 1.2f) { hit = true; Hurt(ai.damage * 1.3f); CharacterAnimator.TriggerAttack(gameObject); }
            yield return null;
        }
    }

    IEnumerator Slam()
    {
        Vector3 at = target.position;
        at.y = GroundHeight.Y(at);
        Face(at);
        const float wind = 0.95f, radius = 2.7f;
        ai.busyUntil = Time.time + wind + 0.35f;
        Telegraph.Circle(at, radius, wind);
        yield return new WaitForSeconds(wind);
        if (Interrupted) yield break;
        CharacterAnimator.TriggerAttack(gameObject);
        Effects.Ring(at, radius + 0.2f, new Color(1f, 0.45f, 0.1f), 0.35f);
        SoundFX.Play(SoundFX.Explosion, at, 0.6f);
        Vector3 d = target.position - at;
        d.y = 0f;
        if (d.magnitude <= radius) Hurt(ai.damage * 2.2f);
    }

    IEnumerator Spit()
    {
        Face(target.position);
        ai.busyUntil = Time.time + 0.75f;
        Color boltColor = ai.cult ? new Color(1f, 0.85f, 0.5f) : new Color(0.5f, 1f, 0.2f);   // a zealot fires a round; a spitter spits
        Effects.Ring(transform.position, 0.9f, boltColor, 0.45f);
        yield return new WaitForSeconds(0.45f);
        if (Interrupted || !target) yield break;
        Face(target.position);
        CharacterAnimator.TriggerAttack(gameObject);
        SoundFX.Play(ai.cult ? SoundFX.Pistol : SoundFX.Zap, transform.position, 0.4f);
        Vector3 from = transform.position + Vector3.up * 0.4f + transform.forward * 0.5f;
        EnemyBolt.Fire(from, target.position + Vector3.up * 0.2f, target, ai.damage, boltColor);
    }

    IEnumerator Howl()
    {
        ai.busyUntil = Time.time + 0.9f;
        Effects.Ring(transform.position, 1.5f, new Color(0.75f, 0.35f, 1f), 0.6f);
        yield return new WaitForSeconds(0.6f);
        if (Interrupted) yield break;
        SoundFX.Play(SoundFX.Roar, transform.position, 0.5f);
        Effects.Ring(transform.position, 9f, new Color(0.75f, 0.35f, 1f), 0.5f);
        DamageText.SpawnText(transform.position + Vector3.up, "HOWL!", new Color(0.8f, 0.5f, 1f), 0.05f);
        foreach (EnemyAI e in EnemyAI.All)
            if (e && e != ai && !e.IsDead && (e.transform.position - transform.position).sqrMagnitude < 81f) e.Haste(4.5f);
    }
}

// A slow glowing bolt. It flies in a straight line to where the hero stood, so stepping aside dodges it.
public class EnemyBolt : MonoBehaviour
{
    Transform target;
    Vector3 dir;
    float damage, life = 3f;
    const float Speed = 10f;

    public static void Fire(Vector3 from, Vector3 to, Transform target, float damage, Color color)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.name = "Spit";
        Destroy(g.GetComponent<Collider>());
        g.transform.position = from;
        g.transform.localScale = Vector3.one * 0.38f;
        Renderer r = g.GetComponent<Renderer>();
        r.material.color = color;
        r.material.EnableKeyword("_EMISSION");
        r.material.SetColor("_EmissionColor", color * 3f);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Vector3 d = to - from;
        d.y = 0f;
        EnemyBolt b = g.AddComponent<EnemyBolt>();
        b.dir = d.sqrMagnitude > 0.001f ? d.normalized : Vector3.forward;
        b.target = target;
        b.damage = damage;
    }

    void Update()
    {
        transform.position += dir * Speed * Time.deltaTime;
        life -= Time.deltaTime;
        if (target)
        {
            Vector3 d = target.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.75f * 0.75f)
            {
                Health h = target.GetComponent<Health>();
                if (h && !h.IsDead) h.TakeDamage(damage);
                Effects.Ring(transform.position, 0.9f, new Color(0.5f, 1f, 0.2f), 0.2f);
                Destroy(gameObject);
                return;
            }
        }
        if (life <= 0f) Destroy(gameObject);
    }
}

// A marked explosion that goes off a moment later. Hurts the hero and every possessed inside it.
public class Blast : MonoBehaviour
{
    public static void At(Vector3 at, float radius, float delay, float damage, Transform hero, Object source)
    {
        Blast b = new GameObject("Blast").AddComponent<Blast>();
        b.StartCoroutine(b.Run(at, radius, delay, damage, hero));
    }

    IEnumerator Run(Vector3 at, float radius, float delay, float damage, Transform hero)
    {
        at.y = GroundHeight.Y(at);
        Telegraph.Circle(at, radius, delay);
        yield return new WaitForSeconds(delay);
        Effects.Ring(at, radius + 0.3f, new Color(1f, 0.5f, 0.1f), 0.4f);
        SoundFX.Play(SoundFX.Explosion, at, 0.8f);
        if (hero)
        {
            Vector3 d = hero.position - at;
            d.y = 0f;
            Health h = hero.GetComponent<Health>();
            if (d.magnitude <= radius && h && !h.IsDead) h.TakeDamage(damage);
        }
        foreach (EnemyAI e in EnemyAI.All.ToArray())
        {
            if (!e || e.IsDead) continue;
            Vector3 d = e.transform.position - at;
            d.y = 0f;
            if (d.magnitude > radius) continue;
            Health h = e.GetComponent<Health>();
            if (h) h.TakeDamage(Mathf.Max(damage * 4f, h.maxHealth * 0.35f));
        }
        Destroy(gameObject);
    }
}

// The bloater's belly pulses.
public class Throb : MonoBehaviour
{
    Vector3 baseScale;
    void Start() => baseScale = transform.localScale;
    void Update() => transform.localScale = baseScale * (1f + 0.07f * Mathf.Sin(Time.time * 7f));
}

// Climbing out of a crack in the road: the body rises from under the asphalt while the enemy stands still.
public class Emerge : MonoBehaviour
{
    public Transform[] parts;
    Vector3[] home;
    float t;
    const float Duration = 0.7f, Depth = 2.2f;

    void Start()
    {
        home = new Vector3[parts.Length];
        for (int i = 0; i < parts.Length; i++) if (parts[i]) home[i] = parts[i].localPosition;
        EnemyAI ai = GetComponent<EnemyAI>();
        if (ai) ai.busyUntil = Mathf.Max(ai.busyUntil, Time.time + Duration);
        Apply(0f);
    }

    void Update()
    {
        t += Time.deltaTime;
        Apply(Mathf.Clamp01(t / Duration));
        if (t >= Duration) Destroy(this);
    }

    void Apply(float k)
    {
        k = 1f - (1f - k) * (1f - k);
        for (int i = 0; i < parts.Length; i++)
            if (parts[i]) parts[i].localPosition = home[i] + Vector3.down * Depth * (1f - k);
    }
}
