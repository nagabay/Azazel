using System;
using System.Collections.Generic;
using UnityEngine;

// A crate you can smash open for gear and money. About a third of the street crates are breakable, plus a few set
// out on the sidewalks of every stage; a lighter, warmer wood tells them apart from the solid props.
// The hero's basic attacks hit it: up close and facing it (any hero), or for the gun heroes a shot whose line passes
// next to it. Grenades and blasts nearby break it outright. Two hits for most heroes, one for the Brute.
public class BreakableCrate : MonoBehaviour
{
    public static readonly List<BreakableCrate> All = new List<BreakableCrate>();
    public static event Action<BreakableCrate> OnBroken;
    public static readonly Color Tint = new Color(1f, 0.8f, 0.52f);

    public int hits = 2;
    bool broken;
    float wobble;
    Vector3 baseScale;

    static bool hooked;
    static PlayerCombat hero;

    void Awake() => baseScale = transform.localScale;

    void OnEnable()
    {
        All.Add(this);
        if (!hooked) { hooked = true; PlayerCombat.OnCombo += (_, __) => OnHeroAttack(); }
    }

    void OnDisable() => All.Remove(this);

    void Update()
    {
        if (wobble <= 0f) return;
        wobble = Mathf.Max(0f, wobble - Time.deltaTime * 6f);
        float k = 1f + Mathf.Sin(wobble * 20f) * 0.06f * wobble;
        transform.localScale = new Vector3(baseScale.x * k, baseScale.y / k, baseScale.z * k);
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    static void OnHeroAttack()
    {
        if (!hero) hero = UnityEngine.Object.FindFirstObjectByType<PlayerCombat>();
        if (!hero || All.Count == 0) return;
        Vector3 from = hero.transform.position;
        Vector3 fwd = hero.transform.forward; fwd.y = 0f;
        bool melee = hero.style == CombatStyle.Melee;
        Vector3 aim = hero.aimPoint - from; aim.y = 0f;
        float aimLen = Mathf.Min(aim.magnitude, 14f);
        Vector3 aimDir = aim.sqrMagnitude > 0.01f ? aim.normalized : fwd.normalized;

        foreach (BreakableCrate c in All.ToArray())
        {
            if (!c || c.broken) continue;
            Vector3 to = c.transform.position - from; to.y = 0f;
            float d = to.magnitude;
            bool hit = d < (melee ? 3f : 2.4f) && Vector3.Angle(fwd, to) < 70f;
            if (!hit && !melee && d < 14f)
            {
                float along = Vector3.Dot(to, aimDir);
                if (along > 0f && along <= aimLen + 0.8f && Flat(to - aimDir * along) < 1.0f) hit = true;
            }
            if (hit) c.TakeHit(melee ? 2 : 1);
        }
    }

    // A grenade or blast at this spot: every crate in reach breaks.
    public static void BlastAt(Vector3 at, float radius)
    {
        foreach (BreakableCrate c in All.ToArray())
            if (c && !c.broken && Flat(c.transform.position - at) <= radius + 0.5f) c.TakeHit(99);
    }

    public void TakeHit(int amount)
    {
        if (broken) return;
        hits -= amount;
        wobble = 1f;
        Vector3 p = transform.position + Vector3.up * 0.5f;
        CombatFx.Impact(p, new Color(0.75f, 0.55f, 0.3f), 4, 3f);
        SoundFX.Play(SoundFX.Hit, p, 0.4f);
        if (hits <= 0) Break();
    }

    void Break()
    {
        broken = true;
        Vector3 p = transform.position + Vector3.up * 0.4f;
        CombatFx.Debris(p, 12, 5f, new Color(0.55f, 0.4f, 0.24f));
        CombatFx.Dust(p, 6);
        CombatFx.Kick(0.08f);
        OnBroken?.Invoke(this);
        Destroy(gameObject);
    }
}
