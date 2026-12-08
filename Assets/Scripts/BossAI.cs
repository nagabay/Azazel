using System;
using System.Collections;
using UnityEngine;

// Turns a Rift Guardian into a real boss fight. Every few seconds it stops and uses an ability,
// always shown first on the ground (a red circle or lane) so a careful player can step out of it:
//   Slam    a circle under the hero, then a heavy blow there
//   Charge  a lane toward the hero, then a rush down it
//   Summon  calls three possessed to its side
//   Nova    (below half health) a ring of fire rolling outward from the boss
//   Rain    (act bosses, enraged) circles falling all around the hero
// Phases (design doc): at 66% the fire ring joins its moves and a wave of minions comes; at 33% it enrages: faster, more often.
[RequireComponent(typeof(EnemyAI))]
public class BossAI : MonoBehaviour
{
    public static Action<string> Announce;   // set by the game: shows a line on screen

    public Transform target;
    public bool actBoss;
    public Func<Vector3, EnemyAI> spawnMinion;

    EnemyAI ai;
    Health health;
    CharacterController cc;
    float nextAbility;
    bool enraged, novaUnlocked;

    float Damage => ai.damage;

    void Start()
    {
        ai = GetComponent<EnemyAI>();
        health = GetComponent<Health>();
        cc = GetComponent<CharacterController>();
        nextAbility = Time.time + 3f;
    }

    void Update()
    {
        if (!target || ai.IsDead || ai.IsCharmed || ai.IsBusy || ai.IsBlind || ai.dormant) return;
        float ratio = health.Current / Mathf.Max(health.maxHealth, 1f);
        if (!novaUnlocked && ratio < 0.66f) { novaUnlocked = true; PhaseTwo(); }
        if (!enraged && ratio < 0.33f)
        {
            enraged = true;
            ai.speed *= 1.3f;
            ai.damage *= 1.25f;
            Announce?.Invoke($"{name.ToUpper()} IS ENRAGED!");
            SoundFX.Play(SoundFX.Roar, transform.position);
            Effects.Ring(transform.position, 4f, new Color(1f, 0.15f, 0.05f), 0.6f);
        }

        if (Time.time < nextAbility) return;
        Vector3 to = target.position - transform.position;
        to.y = 0f;
        if (to.magnitude > 24f) return;

        float gap = actBoss ? UnityEngine.Random.Range(2.6f, 4f) : UnityEngine.Random.Range(3.5f, 5f);
        if (enraged) gap *= 0.6f;
        nextAbility = Time.time + gap;

        int pick = UnityEngine.Random.Range(0, novaUnlocked ? (actBoss && enraged ? 5 : 4) : 3);
        switch (pick)
        {
            case 0: StartCoroutine(Slam()); break;
            case 1: StartCoroutine(Charge()); break;
            case 2: StartCoroutine(Summon()); break;
            case 3: StartCoroutine(Nova()); break;
            default: StartCoroutine(Rain()); break;
        }
    }

    // Phase two (design doc: three phases at 66% and 33%): a roar, a push back, a wave of minions, and the fire ring joins its moves.
    void PhaseTwo()
    {
        Announce?.Invoke($"{name.ToUpper()} GROWS STRONGER!");
        SoundFX.Play(SoundFX.Roar, transform.position);
        Effects.Ring(transform.position, 5f, new Color(0.7f, 0.2f, 0.9f), 0.6f);
        CombatFx.Kick(0.5f);
        nextAbility = Time.time + 1.5f;
        StartCoroutine(Summon());
    }

    void Face(Vector3 p)
    {
        Vector3 d = p - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
    }

    void HurtTarget(float amount)
    {
        Health h = target ? target.GetComponent<Health>() : null;
        if (h && !h.IsDead) h.TakeDamage(amount);
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

    IEnumerator Slam()
    {
        Vector3 at = target.position;
        Face(at);
        float wind = enraged ? 0.8f : 1.1f;
        ai.busyUntil = Time.time + wind + 0.4f;
        Telegraph.Circle(at, 3.2f, wind);
        yield return new WaitForSeconds(wind);
        if (ai.IsDead) yield break;
        CharacterAnimator.TriggerAttack(gameObject);
        Effects.Ring(at, 3.4f, new Color(1f, 0.45f, 0.1f), 0.4f);
        SoundFX.Play(SoundFX.Explosion, at);
        if (target && Flat(target.position, at) <= 3.2f) HurtTarget(Damage * 2.5f);
    }

    IEnumerator Charge()
    {
        Vector3 start = transform.position;
        Vector3 dir = target.position - start;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) yield break;
        dir.Normalize();
        float length = 14f;
        Face(start + dir);
        float wind = enraged ? 0.6f : 0.85f;
        ai.busyUntil = Time.time + wind + 0.6f;
        Telegraph.Lane(start, dir, length, 2.2f, wind);
        yield return new WaitForSeconds(wind);
        if (ai.IsDead) yield break;

        SoundFX.Play(SoundFX.Roar, transform.position);
        bool hit = false;
        float t = 0f, duration = 0.45f;
        while (t < duration && !ai.IsDead)
        {
            t += Time.deltaTime;
            if (cc && cc.enabled) cc.Move(dir * (length / duration) * Time.deltaTime);
            if (!hit && target && Flat(target.position, transform.position) < 1.9f)
            {
                hit = true;
                HurtTarget(Damage * 2f);
            }
            yield return null;
        }
    }

    IEnumerator Summon()
    {
        if (spawnMinion == null) yield break;
        ai.busyUntil = Time.time + 1f;
        Effects.Ring(transform.position, 2.5f, new Color(0.7f, 0.2f, 0.9f), 0.8f);
        SoundFX.Play(SoundFX.Portal, transform.position);
        yield return new WaitForSeconds(0.8f);
        if (ai.IsDead) yield break;
        int count = enraged ? 5 : 3;
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count;
            spawnMinion(transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3f);
        }
    }

    IEnumerator Nova()
    {
        ai.busyUntil = Time.time + 1.6f;
        Telegraph.Circle(transform.position, 1.6f, 0.6f);
        yield return new WaitForSeconds(0.6f);
        if (ai.IsDead) yield break;
        SoundFX.Play(SoundFX.Explosion, transform.position);
        Vector3 center = transform.position;
        GameObject wave = Telegraph.Wave(center);
        bool hit = false;
        float t = 0f, duration = 1.2f, maxRadius = 10f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float r = Mathf.Lerp(0.5f, maxRadius, t / duration);
            if (wave) wave.transform.localScale = new Vector3(r * 2f, 0.05f, r * 2f);
            if (!hit && target && Mathf.Abs(Flat(target.position, center) - r) < 0.8f)
            {
                hit = true;
                HurtTarget(Damage * 1.8f);
            }
            yield return null;
        }
        if (wave) Destroy(wave);
    }

    IEnumerator Rain()
    {
        ai.busyUntil = Time.time + 1.2f;
        SoundFX.Play(SoundFX.Roar, transform.position);
        for (int i = 0; i < 6; i++)
        {
            Vector3 p = target.position + new Vector3(UnityEngine.Random.Range(-6f, 6f), 0f, UnityEngine.Random.Range(-6f, 6f));
            if (i == 0) p = target.position;
            StartCoroutine(FallingBlow(p, 1f + i * 0.15f));
        }
        yield break;
    }

    IEnumerator FallingBlow(Vector3 at, float wind)
    {
        Telegraph.Circle(at, 2.2f, wind);
        yield return new WaitForSeconds(wind);
        Effects.Ring(at, 2.3f, new Color(1f, 0.3f, 0.05f), 0.35f);
        SoundFX.Play(SoundFX.Explosion, at, 0.6f);
        if (target && Flat(target.position, at) <= 2.2f) HurtTarget(Damage * 1.5f);
    }
}

// Danger marks on the ground: a red area that fills up, then the blow lands.
public static class Telegraph
{
    static Material fadeMat;

    static Material Mat(Color c)
    {
        if (!fadeMat)
        {
            fadeMat = new Material(Shader.Find("Standard"));
            fadeMat.SetFloat("_Mode", 2f);
            fadeMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            fadeMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            fadeMat.SetInt("_ZWrite", 0);
            fadeMat.EnableKeyword("_ALPHABLEND_ON");
            fadeMat.renderQueue = 3000;
        }
        Material m = new Material(fadeMat) { color = c };
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(c.r, c.g, c.b) * 0.8f);
        return m;
    }

    static GameObject Flat(PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Color c)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        UnityEngine.Object.Destroy(g.GetComponent<Collider>());
        g.transform.position = pos;
        g.transform.rotation = rot;
        g.transform.localScale = scale;
        Renderer r = g.GetComponent<Renderer>();
        r.material = Mat(c);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    public static void Circle(Vector3 at, float radius, float seconds)
    {
        at.y = GroundHeight.Y(at) + 0.15f;
        GameObject outer = Flat(PrimitiveType.Cylinder, at, new Vector3(radius * 2f, 0.01f, radius * 2f), Quaternion.identity, new Color(1f, 0.1f, 0.05f, 0.25f));
        GameObject inner = Flat(PrimitiveType.Cylinder, at + Vector3.up * 0.01f, Vector3.zero, Quaternion.identity, new Color(1f, 0.2f, 0.05f, 0.45f));
        outer.AddComponent<TelegraphFill>().Init(inner.transform, new Vector3(radius * 2f, 0.01f, radius * 2f), seconds);
    }

    public static void Lane(Vector3 from, Vector3 dir, float length, float width, float seconds)
    {
        Vector3 c = from + dir * length * 0.5f;
        c.y = GroundHeight.Y(c) + 0.15f;
        Quaternion rot = Quaternion.LookRotation(dir);
        GameObject outer = Flat(PrimitiveType.Cube, c, new Vector3(width, 0.01f, length), rot, new Color(1f, 0.1f, 0.05f, 0.25f));
        GameObject inner = Flat(PrimitiveType.Cube, c + Vector3.up * 0.01f, Vector3.zero, rot, new Color(1f, 0.2f, 0.05f, 0.45f));
        outer.AddComponent<TelegraphFill>().Init(inner.transform, new Vector3(width, 0.01f, length), seconds);
    }

    public static GameObject Wave(Vector3 center)
    {
        center.y = GroundHeight.Y(center) + 0.16f;
        return Flat(PrimitiveType.Cylinder, center, new Vector3(1f, 0.05f, 1f), Quaternion.identity, new Color(1f, 0.4f, 0.05f, 0.35f));
    }
}

public class TelegraphFill : MonoBehaviour
{
    Transform inner;
    Vector3 full;
    float duration, t;

    public void Init(Transform innerPart, Vector3 fullScale, float seconds)
    {
        inner = innerPart;
        full = fullScale;
        duration = Mathf.Max(seconds, 0.05f);
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / duration);
        if (inner) inner.localScale = new Vector3(full.x * k, full.y, full.z * (inner.GetComponent<MeshFilter>().sharedMesh.name.Contains("Cube") ? 1f : k));
        if (t >= duration)
        {
            if (inner) Destroy(inner.gameObject);
            Destroy(gameObject);
        }
    }
}
