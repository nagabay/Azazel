using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The Doctor's war robot (design change, Nov 2026). Key 4 calls it in: a four-legged machine that walks into the fight on its
// own and works for a limited time, 10 seconds at level 1 and up to a minute at the top level. It grows with the Doctor:
//   level 1   GUNNER   the turret on its back shoots the nearest possessed
//   level 10  BOMBER   when its time is up it runs into the crowd and blows itself up
//   level 20  HIVE     every few seconds it lets out a small robot that runs at an enemy and bursts
// One at a time: calling it again replaces it. The model is Assets/ART/Weapons/DoctorMech.fbx (a body with four legs named
// Leg_FL, Leg_FR, Leg_BL, Leg_BR, each pivoting at the hip); without it, it is built from simple shapes.
public class DoctorMech : MonoBehaviour
{
    public static readonly List<DoctorMech> All = new List<DoctorMech>();
    static readonly Color Cyan = new Color(0.3f, 0.95f, 1f);
    static readonly Color Fire = new Color(1f, 0.55f, 0.15f);

    public const int BomberLevel = 10, HiveLevel = 20;
    public const float Height = 1.25f, Speed = 5.2f, Range = 10f, Leash = 24f;

    public static float Duration(PlayerStats s)
    {
        int lvl = s ? s.level : 1;
        return Mathf.Round(Mathf.Lerp(10f, 60f, (lvl - 1f) / (PlayerStats.MaxLevel - 1f)));
    }
    public static float Cooldown(PlayerStats s) => Duration(s) + 12f;
    public static int Tier(PlayerStats s) => !s ? 1 : s.level >= HiveLevel ? 3 : s.level >= BomberLevel ? 2 : 1;
    public static string TierName(int t) => t >= 3 ? "HIVE" : t == 2 ? "BOMBER" : "GUNNER";

    public Transform owner;
    public PlayerStats stats;
    public int tier = 1;
    public float until;
    public float overclockUntil;

    Transform body, turret;
    readonly Transform[] legs = new Transform[4];          // FL, FR, BL, BR
    readonly Quaternion[] legRest = new Quaternion[4];
    float gait, nextShot, nextMini;
    bool ending;
    Vector3 lastPos;

    public static DoctorMech Summon(Transform owner, PlayerStats stats, Vector3 at)
    {
        foreach (DoctorMech m in All.ToArray()) if (m && m.owner == owner) Destroy(m.gameObject);
        GameObject root = new GameObject("Doctor Mech");
        root.transform.position = GroundHeight.At(at);
        root.transform.rotation = owner ? Quaternion.LookRotation(Flat(owner.forward)) : Quaternion.identity;
        DoctorMech mech = root.AddComponent<DoctorMech>();
        mech.owner = owner;
        mech.stats = stats;
        mech.tier = Tier(stats);
        mech.until = Time.time + Duration(stats);
        mech.Build(Height * CharacterBuilder.WorldScale * 1.1f, false);
        mech.lastPos = root.transform.position;

        // It comes in on a bolt from the Doctor.
        Effects.Ring(root.transform.position, 2.5f, Cyan, 0.4f);
        CombatFx.Rise(root.transform.position, Cyan, 16, 1f);
        if (owner) CombatFx.Lightning(mech, owner.position + Vector3.up * 1.2f, root.transform.position + Vector3.up, Cyan, 0.08f);
        SoundFX.Play(SoundFX.Zap, root.transform.position, 0.8f);
        DamageText.SpawnText(root.transform.position + Vector3.up * 2.4f, $"{TierName(mech.tier)}  ·  {Duration(stats):0}s", Cyan, 0.045f);
        mech.StartCoroutine(mech.Grow(root.transform, 0.35f));
        return mech;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward; }

    IEnumerator Grow(Transform t, float seconds)
    {
        Vector3 full = t.localScale;
        for (float k = 0f; k < 1f; k += Time.deltaTime / seconds)
        {
            t.localScale = full * Mathf.SmoothStep(0.2f, 1f, k);
            yield return null;
        }
        t.localScale = full;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public static void ClearAll()
    {
        foreach (DoctorMech m in All.ToArray()) if (m) Destroy(m.gameObject);
        foreach (MiniMech m in MiniMech.All.ToArray()) if (m) Destroy(m.gameObject);
    }

    // ---------------- The body ----------------

    static readonly string[] LegNames = { "Leg_FL", "Leg_FR", "Leg_BL", "Leg_BR" };

    // Also used by the small robots of the Hive (mini = true).
    public void Build(float height, bool mini)
    {
        GameObject model = KitModels.Make("DoctorMech", height);
        if (model)
        {
            model.transform.SetParent(transform, false);
            model.transform.localRotation = Quaternion.Euler(0f, KitModels.MechYaw, 0f);
            body = model.transform;
            for (int i = 0; i < 4; i++) legs[i] = Find(model.transform, LegNames[i]);
            turret = Find(model.transform, "Turret");
        }
        else
        {
            // Simple shapes: a box on four legs, a gun on its back, a cyan eye.
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            float k = height / 1.25f;
            Part(PrimitiveType.Cube, body, new Vector3(0f, 0.8f, 0f) * k, new Vector3(0.7f, 0.42f, 1.2f) * k, new Color(0.28f, 0.3f, 0.34f));
            Part(PrimitiveType.Cube, body, new Vector3(0f, 0.85f, 0.72f) * k, new Vector3(0.42f, 0.3f, 0.35f) * k, new Color(0.22f, 0.24f, 0.28f));
            GameObject eye = Part(PrimitiveType.Sphere, body, new Vector3(0f, 0.86f, 0.9f) * k, Vector3.one * 0.14f * k, Cyan);
            Glow(eye, Cyan, 2.5f);
            turret = new GameObject("Turret").transform;
            turret.SetParent(body, false);
            turret.localPosition = new Vector3(0f, 1.1f, -0.1f) * k;
            Part(PrimitiveType.Cube, turret, Vector3.zero, new Vector3(0.32f, 0.18f, 0.36f) * k, new Color(0.2f, 0.21f, 0.25f));
            Part(PrimitiveType.Cylinder, turret, new Vector3(0f, 0f, 0.35f) * k, new Vector3(0.07f, 0.25f, 0.07f) * k, new Color(0.1f, 0.1f, 0.12f)).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                Transform hip = new GameObject(LegNames[i]).transform;
                hip.SetParent(body, false);
                hip.localPosition = new Vector3(i % 2 == 0 ? -0.3f : 0.3f, 0.65f, i < 2 ? 0.45f : -0.45f) * k;
                Part(PrimitiveType.Cube, hip, new Vector3(0f, -0.32f, 0f) * k, new Vector3(0.12f, 0.65f, 0.12f) * k, new Color(0.18f, 0.19f, 0.22f));
                Part(PrimitiveType.Cylinder, hip, new Vector3(0f, -0.63f, 0f) * k, new Vector3(0.18f, 0.03f, 0.18f) * k, new Color(0.15f, 0.15f, 0.17f));
                legs[i] = hip;
            }
        }
        for (int i = 0; i < 4; i++) if (legs[i]) legRest[i] = legs[i].localRotation;
        if (tier == 2 && !mini) TintAccent(new Color(1f, 0.6f, 0.25f));
        if (tier >= 3 && !mini) TintAccent(new Color(0.75f, 0.45f, 1f));
    }

    static Transform Find(Transform t, string name)
    {
        if (t.name == name || t.name.StartsWith(name + ".")) return t;
        foreach (Transform c in t) { Transform f = Find(c, name); if (f) return f; }
        return null;
    }

    static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color c)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().material.color = c;
        return g;
    }

    static void Glow(GameObject g, Color c, float k)
    {
        Material m = g.GetComponent<Renderer>().material;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * k);
    }

    // The bomber glows orange, the hive violet: a small light on its back says which robot came.
    void TintAccent(Color c)
    {
        GameObject lamp = Part(PrimitiveType.Sphere, body, Vector3.zero, Vector3.one * 0.18f, c);
        Glow(lamp, c, 3f);
        lamp.transform.position = transform.position + Vector3.up * Height * CharacterBuilder.WorldScale * 1.15f;
        lamp.transform.SetParent(transform, true);
    }

    // Walk: diagonal legs swing together, the body bobs. Turns about the robot's own right axis, whatever the file's axes.
    public void Animate(float moved)
    {
        gait += moved * 3.2f;
        float swing = Mathf.Clamp01(moved / Mathf.Max(0.001f, Speed * Time.deltaTime)) * 28f;
        for (int i = 0; i < 4; i++)
        {
            if (!legs[i]) continue;
            float phase = (i == 0 || i == 3) ? 0f : Mathf.PI;
            float a = Mathf.Sin(gait + phase) * swing;
            Transform p = legs[i].parent;
            Quaternion world = Quaternion.AngleAxis(a, transform.right);
            legs[i].localRotation = (p ? Quaternion.Inverse(p.rotation) * world * p.rotation : world) * legRest[i];
        }
        if (body) body.localPosition = Vector3.up * Mathf.Abs(Mathf.Sin(gait)) * 0.04f * Mathf.Clamp01(swing / 20f);
    }

    // ---------------- Its work ----------------

    EnemyAI Target()
    {
        if (RobotDrone.FocusValid(owner) && (RobotDrone.Focus.transform.position - transform.position).sqrMagnitude < 18f * 18f) return RobotDrone.Focus;
        return Tracer.Nearest(transform.position, 16f);
    }

    void Update()
    {
        PlayerCombat pc = owner ? owner.GetComponent<PlayerCombat>() : null;
        if (!owner || !pc || pc.peaceful) { Destroy(gameObject); return; }
        if (ending) return;
        if ((owner.position - transform.position).sqrMagnitude > Leash * Leash)
            transform.position = GroundHeight.At(owner.position - owner.forward * 2.5f);      // left behind: it catches up

        if (Time.time >= until) { StartCoroutine(tier >= 2 ? Detonate() : PowerDown()); return; }

        EnemyAI e = Target();
        Vector3 goal;
        float stopAt;
        if (e) { goal = e.transform.position; stopAt = Range * 0.6f; }
        else { goal = owner.position - owner.forward * 2.5f + owner.right * 1.5f; stopAt = 1f; }
        Vector3 to = goal - transform.position;
        to.y = 0f;
        float dist = to.magnitude;
        Vector3 step = Vector3.zero;
        if (dist > stopAt)
        {
            step = to / dist * Mathf.Min(Speed * Time.deltaTime, dist - stopAt);
            Vector3 next = transform.position + step;
            if (StageGrid.Active != null && !StageGrid.Active.Walkable(next)) step = Vector3.zero;
            else transform.position = GroundHeight.At(next);
        }
        Vector3 face = e ? e.transform.position - transform.position : step;
        face.y = 0f;
        if (face.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), 8f * Time.deltaTime);
        Animate(step.magnitude);

        if (e && dist <= Range && Time.time >= nextShot) Shoot(e);
        if (tier >= 3 && e && Time.time >= nextMini && MiniMech.All.Count < 4)
        {
            nextMini = Time.time + 3.5f;
            MiniMech.Launch(this, stats, transform.position + transform.forward * -0.6f);
        }
    }

    float Servo => stats && stats.Tree ? 1f + stats.Tree.Special("d.servo") / 100f : 1f;

    void Shoot(EnemyAI e)
    {
        bool over = Time.time < overclockUntil;
        nextShot = Time.time + (over ? 0.22f : 0.42f);
        Vector3 muzzle = turret ? turret.position + transform.forward * 0.4f : transform.position + Vector3.up * Height + transform.forward * 0.5f;
        Vector3 aim = e.transform.position + Vector3.up * 0.4f;
        bool crit = false;
        float dmg = stats ? stats.RollDamage(0.5f * Servo, out crit) : 20f;
        if (e == RobotDrone.Focus) dmg *= 1.25f;
        e.GetComponent<Health>().TakeDamage(dmg, crit);
        Tracer.Draw(this, muzzle, aim, Cyan, 0.06f);
        CombatFx.Muzzle(muzzle, (aim - muzzle).normalized, Cyan, 0.7f);
        CombatFx.Impact(aim, Cyan, 3, 3f);
        SoundFX.Play(SoundFX.Rifle, transform.position, 0.3f);
    }

    IEnumerator PowerDown()
    {
        ending = true;
        Effects.Ring(transform.position, 2f, Cyan, 0.4f);
        CombatFx.Rise(transform.position, Cyan, 12, 0.8f);
        Vector3 full = transform.localScale;
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.4f) { transform.localScale = full * (1f - k); yield return null; }
        Destroy(gameObject);
    }

    // The bomber's end: it runs at the thickest knot of possessed nearby and goes off.
    IEnumerator Detonate()
    {
        ending = true;
        DamageText.SpawnText(transform.position + Vector3.up * 2.2f, "BOOM IN 1...", Fire, 0.045f);
        EnemyAI e = Target();
        float t = 0f;
        while (t < 1.1f)
        {
            t += Time.deltaTime;
            if (e && !e.IsDead)
            {
                Vector3 to = e.transform.position - transform.position;
                to.y = 0f;
                if (to.magnitude > 0.8f)
                {
                    Vector3 step = to.normalized * Speed * 1.7f * Time.deltaTime;
                    if (StageGrid.Active == null || StageGrid.Active.Walkable(transform.position + step)) transform.position = GroundHeight.At(transform.position + step);
                    transform.rotation = Quaternion.LookRotation(to);
                    Animate(step.magnitude);
                }
            }
            if (Mathf.Repeat(t, 0.2f) < Time.deltaTime) Effects.Ring(transform.position, 1.2f, Fire, 0.15f);
            yield return null;
        }
        Vector3 p = transform.position;
        float r = 4.5f;
        CombatFx.Explosion(p, r, Fire);
        Effects.Ring(p, r * 1.15f, new Color(1f, 0.8f, 0.4f), 0.35f);
        CombatFx.Debris(p, 16, 8f, new Color(0.25f, 0.26f, 0.3f));
        CombatFx.Kick(0.55f);
        SoundFX.Play(SoundFX.Explosion, p, 1f);
        foreach (EnemyAI o in EnemyAI.All.ToArray())
        {
            if (!o || o.IsDead || o.IsCharmed) continue;
            Vector3 d = o.transform.position - p;
            d.y = 0f;
            if (d.magnitude > r) continue;
            bool crit = false;
            float dmg = stats ? stats.RollDamage(4f * Servo, out crit) : 120f;
            o.GetComponent<Health>().TakeDamage(dmg, crit);
            o.Knockback(d.normalized * 10f);
            o.Stun(0.5f);
        }
        BreakableCrate.BlastAt(p, r);
        Destroy(gameObject);
    }
}

// The hive's small robots: a quarter the size, they run straight at an enemy and burst on it.
public class MiniMech : MonoBehaviour
{
    public static readonly List<MiniMech> All = new List<MiniMech>();
    static readonly Color Violet = new Color(0.75f, 0.45f, 1f);
    PlayerStats stats;
    DoctorMech look;
    float until;
    EnemyAI target;

    public static void Launch(DoctorMech from, PlayerStats stats, Vector3 at)
    {
        GameObject g = new GameObject("Mini Mech");
        g.transform.position = GroundHeight.At(at);
        g.transform.rotation = from.transform.rotation;
        MiniMech m = g.AddComponent<MiniMech>();
        m.stats = stats;
        m.until = Time.time + 8f;
        m.look = g.AddComponent<DoctorMech>();
        m.look.enabled = false;           // borrowed only for the body and the walk
        m.look.Build(DoctorMech.Height * CharacterBuilder.WorldScale * 0.4f, true);
        Effects.Ring(g.transform.position, 0.9f, Violet, 0.25f);
        SoundFX.Play(SoundFX.Click, g.transform.position, 0.5f);
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update()
    {
        if (Time.time >= until) { Burst(); return; }
        if (!target || target.IsDead) target = Tracer.Nearest(transform.position, 16f);
        if (!target) { look.Animate(0f); return; }
        Vector3 to = target.transform.position - transform.position;
        to.y = 0f;
        if (to.magnitude < 0.9f) { Burst(); return; }
        Vector3 step = to.normalized * 7.5f * Time.deltaTime;
        if (StageGrid.Active == null || StageGrid.Active.Walkable(transform.position + step)) transform.position = GroundHeight.At(transform.position + step);
        transform.rotation = Quaternion.LookRotation(to);
        look.Animate(step.magnitude * 1.8f);
    }

    void Burst()
    {
        Vector3 p = transform.position;
        CombatFx.Explosion(p, 2f, Violet);
        SoundFX.Play(SoundFX.Explosion, p, 0.45f);
        foreach (EnemyAI o in EnemyAI.All.ToArray())
        {
            if (!o || o.IsDead || o.IsCharmed) continue;
            Vector3 d = o.transform.position - p;
            d.y = 0f;
            if (d.magnitude > 2f) continue;
            bool crit = false;
            float dmg = stats ? stats.RollDamage(1.2f * (stats.Tree ? 1f + stats.Tree.Special("d.servo") / 100f : 1f), out crit) : 40f;
            o.GetComponent<Health>().TakeDamage(dmg, crit);
            o.Knockback(d.normalized * 5f);
        }
        Destroy(gameObject);
    }
}
