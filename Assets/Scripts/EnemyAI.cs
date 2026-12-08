using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

[RequireComponent(typeof(CharacterController), typeof(Health))]
public class EnemyAI : MonoBehaviour
{
    public static readonly List<EnemyAI> All = new List<EnemyAI>();
    // The ones out and about: hunting the hero, or wandering from the cracks (not those posted in a pack or inside a building).
    public static int ActiveCount { get { int n = 0; foreach (EnemyAI e in All) if (e && (!e.dormant || e.roams)) n++; return n; } }
    public static event Action OnAnyDeath;
    public static event Action<Vector3> OnDiedAt;

    public Transform target;
    public float speed = 3.2f;
    public float attackRange = 1.5f;
    public float damage = 10f;
    public float attackCooldown = 1.1f;
    public float separation = 1.2f;
    public float mass = 1f;         // 1 = an ordinary possessed. Decides how far a blow throws it, how fast it gets going and turns, and who shoves whom.
    Vector3 walk;                   // the speed it really has: builds up and bleeds off by weight
    public EnemyKind kind;          // what sort of possessed this is (see EnemyTypes.cs)
    public float keepDistance;      // > 0: stays about this far from the hero (spitters, howlers)
    public bool noMelee;            // never swings: its EnemyAbility does the hurting
    public bool elite;
    public bool cult;               // a member of the Order: a living person, not a possessed one
    public EnemyAI leader;          // set on the escort of a champion: they falter when it falls
    float hasteUntil;
    public void Haste(float seconds) => hasteUntil = Mathf.Max(hasteUntil, Time.time + seconds);
    public bool IsHasted => Time.time < hasteUntil;

    CharacterController cc;
    Health health;
    float nextAttack;
    Vector3 knockback;
    float verticalVelocity;

    public bool IsDead => health == null || health.IsDead;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        health.OnDeath += Die;
        health.OnChanged += OnHealthChanged;
        lastLife = health.Current;
    }

    // Any hurt wakes it (and it calls the others near it), wherever the hurt came from.
    float lastLife = -1f;
    bool diedUnaware;
    void OnHealthChanged(float now, float max)
    {
        bool hurt = now < lastLife - 0.01f;
        lastLife = now;
        if (!hurt || !dormant) return;
        if (now <= 0f) { diedUnaware = true; return; }     // cut down before it knew: nobody was warned by it
        Alert(true);
    }

    void OnEnable() { All.Add(this); aggroAt = Time.time + Random.Range(0.3f, 0.9f); }
    void OnDisable() { All.Remove(this); DropSlot(); }

    // The same blow throws a small runner across the street and barely moves a brute.
    public void Knockback(Vector3 force) => knockback = force / Mathf.Clamp(mass, 0.45f, 12f);

    float stunnedUntil;
    public bool IsStunned => Time.time < stunnedUntil;
    public void Stun(float seconds) => stunnedUntil = Mathf.Max(stunnedUntil, Time.time + seconds);
    // Lost in the Veteran's smoke: it cannot see to fight, and stands coughing until the air clears (not a stun: no cash-in bonus).
    float blindUntil;
    public void Blind(float seconds) => blindUntil = Mathf.Max(blindUntil, Time.time + seconds);
    public bool IsBlind => Time.time < blindUntil;

    // Charmed by the Siren: attacks the nearest other enemy instead of the player.
    float charmedUntil;
    GameObject charmMarker;
    public bool IsCharmed => Time.time < charmedUntil;

    public float busyUntil;   // a boss using an ability stands still
    public bool IsBusy => Time.time < busyUntil;

    public void Charm(float seconds)
    {
        if (IsDead) return;
        charmedUntil = Mathf.Max(charmedUntil, Time.time + seconds);
        if (!charmMarker)
        {
            charmMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            charmMarker.name = "Charm";
            Destroy(charmMarker.GetComponent<Collider>());
            charmMarker.transform.SetParent(transform, false);
            charmMarker.transform.localPosition = Vector3.up * 2.3f;
            charmMarker.transform.localScale = Vector3.one * 0.3f;
            Renderer r = charmMarker.GetComponent<Renderer>();
            r.material.color = new Color(0.75f, 0.35f, 1f);
            r.material.EnableKeyword("_EMISSION");
            r.material.SetColor("_EmissionColor", new Color(0.75f, 0.35f, 1f) * 2.5f);
        }
        charmMarker.SetActive(true);
    }

    Transform CharmTarget()
    {
        EnemyAI best = null;
        float bestD = 25f;
        foreach (EnemyAI e in All)
        {
            if (e == this || !e || e.IsDead || e.IsCharmed) continue;
            float d = Vector3.Distance(transform.position, e.transform.position);
            if (d < bestD) { bestD = d; best = e; }
        }
        return best ? best.transform : null;
    }

    // ---------------- Tactics ----------------
    // The possessed hunt as a crowd, not a queue. Only a few may be at the hero's throat at once (they hold an "attack slot");
    // the rest circle just out of reach, spread around him, and step in when a slot frees up. Those that engage come at him
    // from their own side, so a group closes like a ring instead of a line. Every swing is wound up first, so it can be dodged.
    static readonly List<EnemyAI> attackers = new List<EnemyAI>();
    public static int MaxAttackers => Mathf.Clamp(3 + Difficulty.Current, 3, 6);
    bool slot;                 // holds an attack slot
    float slotSince;
    float strafe = 1f, nextRethink, ringRadius;
    float windupEnd = -1f;     // a swing on its way
    float aggroAt;             // notices the hero from here on (a newcomer takes a moment to get its bearings)
    bool fled;                 // has already broken off once when badly hurt
    float fleeUntil;

    // ---------------- Awareness ----------------
    // The possessed do not know where the hero is. Until one of them notices him it is busy with its own thing: standing about,
    // ambling round its patch, crouched over something with the rest of its pack, or walking a beat. It notices him by sight
    // (in front of it, within wakeRadius, nothing in the way: slower the further off he is and much slower when he sneaks) or
    // because he is right beside it. A "?" over its head: it thinks it saw something. A "!": it has, and it calls the others
    // near it. Gunfire and fighting are heard further off and bring them over to look. A hero who gets away and stays out of
    // sight is lost again: they search where they last saw him, then go back to their own business.
    // An unaware one can be crept up on from behind and hit hard (PlayerCombat: sneak attack).
    public bool dormant;       // unaware of the hero (set for packs, people posted somewhere, lurkers inside buildings; see Building.cs)
    public float wakeRadius = 4.5f;      // how far it sees. 0: sees nothing at all (a set piece that is woken by the story)
    public bool roams;         // came out of a crack and wanders: counts against the spawner's cap even while unaware
    public enum OwnThing { Stand, Loiter, Huddle, Patrol }
    public OwnThing ownThing = OwnThing.Stand;
    public float roamRadius = 5f;
    public bool neverForgets;  // once it has seen the hero it never gives up (quest set pieces)
    public bool Unaware => dormant;
    public bool CanBeSurprised => dormant && wakeRadius > 0f && wakeRadius < 90f && !boss;
    public float Notice => notice;
    public static int Alerts;            // for the development check

    Vector3 home, wanderTo, investigateAt, lastKnown;
    bool hasHome, wandering, investigating, looked;
    float notice, alertAt = -1f, idleUntil, wanderUntil, investigateUntil, lookUntil = -1f, lookDir = 1f;
    float lastSensed, nextSense;
    static float lastRoar;

    public void SetHome(Vector3 p) { home = p; hasHome = true; }

    // It has noticed the hero: from here on it hunts him. shout: the others near it hear and follow a moment later.
    public void Alert(bool shout = true)
    {
        if (!dormant || IsDead) return;
        dormant = false;
        notice = 0f;
        looked = investigating = wandering = false;
        alertAt = -1f;
        aggroAt = Time.time + 0.15f;
        lastSensed = Time.time;
        Alerts++;
        DamageText.SpawnText(transform.position + Vector3.up * 2f, "!", new Color(1f, 0.3f, 0.2f), 0.06f);
        if (Time.time - lastRoar > 0.6f) { lastRoar = Time.time; SoundFX.Play(SoundFX.Roar, transform.position, 0.35f); }
        if (ownThing == OwnThing.Huddle)
        {
            CharacterAnimator ca = GetComponent<CharacterAnimator>();
            if (ca) ca.SetIdle(AnimLibrary.First("Zombie_Idle_Loop", "Idle_Loop"));
        }
        if (!shout) return;
        foreach (EnemyAI e in All)
        {
            if (e == this || !e || e.IsDead || !e.dormant || e.wakeRadius <= 0f) continue;
            Vector3 d = e.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 9f * 9f) continue;
            float when = Time.time + Random.Range(0.25f, 0.8f);
            e.alertAt = e.alertAt > 0f ? Mathf.Min(e.alertAt, when) : when;
        }
    }

    // A noise somewhere (a shot, a fight): the unaware ones in earshot come to look; the ones right beside it know at once.
    public static void Noise(Vector3 at, float radius)
    {
        foreach (EnemyAI e in All)
        {
            if (!e || e.IsDead || !e.dormant || e.wakeRadius <= 0f || e.wakeRadius >= 90f) continue;
            Vector3 d = e.transform.position - at;
            d.y = 0f;
            float m = d.magnitude;
            if (m > radius) continue;
            if (m < radius * 0.3f) { float when = Time.time + Random.Range(0.1f, 0.4f); e.alertAt = e.alertAt > 0f ? Mathf.Min(e.alertAt, when) : when; }
            else e.Hear(at);
        }
    }

    void Hear(Vector3 at)
    {
        if (!dormant || boss) return;
        investigating = true;
        investigateAt = at;
        investigateUntil = Time.time + 10f;
        lookUntil = -1f;
        wandering = false;
        if (!looked)
        {
            looked = true;
            DamageText.SpawnText(transform.position + Vector3.up * 2f, "?", new Color(1f, 0.9f, 0.5f), 0.05f);
        }
    }

    // Lost him: it goes to where it last saw him, looks round, and then that is its patch.
    void LoseHero()
    {
        dormant = true;
        DropSlot();
        windupEnd = -1f;
        notice = 0f;
        looked = true;
        wandering = false;
        investigating = true;
        investigateAt = lastKnown;
        investigateUntil = Time.time + 12f;
        lookUntil = -1f;
        hasHome = false;
        if (ownThing == OwnThing.Stand || ownThing == OwnThing.Huddle) ownThing = OwnThing.Loiter;
        roamRadius = Mathf.Max(roamRadius, 7f);
        wakeRadius = Mathf.Clamp(wakeRadius, 11f, 16f);
        DamageText.SpawnText(transform.position + Vector3.up * 2f, "?", new Color(1f, 0.9f, 0.5f), 0.05f);
    }

    // Unaware: looks out for the hero, and otherwise gets on with its own thing. True when it has just noticed him.
    bool UpdateUnaware()
    {
        Vector3 dd = target.position - transform.position;
        dd.y = 0f;
        float d = dd.magnitude;
        if (alertAt > 0f && Time.time >= alertAt) { Alert(false); return true; }
        if (IsStunned || IsBusy || IsBlind) { Settle(); return false; }

        bool perceived = false;
        float rate = 0f;
        if (wakeRadius > 0f)
        {
            // Set pieces keep their old rule: inside the radius, it wakes (a boss at its post, a lurker when the hero walks in).
            if (wakeRadius >= 90f || (boss && d <= wakeRadius)) { Alert(true); return true; }
            bool sneaking = PlayerController.Sneaking;
            float see = wakeRadius * (investigating ? 1.25f : 1f);
            float near = Mathf.Min(see, sneaking ? 1.3f : 3f);
            if (d <= near) { perceived = true; rate = 5f; }
            else if (d <= see)
            {
                float half = investigating || looked ? 100f : 62f;      // it sees in front of it, wider once something has caught its eye
                if (Vector3.Angle(transform.forward, dd) <= half && (StageGrid.Active == null || StageGrid.Active.LineClear(transform.position, target.position)))
                {
                    perceived = true;
                    rate = 1f / (Mathf.Lerp(0.3f, 1.5f, Mathf.InverseLerp(near, see, d)) * (sneaking ? 2.2f : 1f));
                }
            }
        }
        if (perceived)
        {
            notice += rate * Time.deltaTime;
            if (!looked && notice > 0.25f)
            {
                looked = true;
                DamageText.SpawnText(transform.position + Vector3.up * 2f, "?", new Color(1f, 0.9f, 0.5f), 0.05f);
            }
            if (notice >= 1f) { Alert(true); return true; }
            // Something is there: it stops and turns to look.
            if (d > 0.05f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dd), 160f * Time.deltaTime);
            Settle();
            return false;
        }
        notice = Mathf.Max(0f, notice - 0.35f * Time.deltaTime);
        if (notice <= 0f && !investigating) looked = false;
        DoOwnThing();
        return false;
    }

    void DoOwnThing()
    {
        if (!hasHome) SetHome(transform.position);
        Vector3 me = transform.position;
        Vector3 move = Vector3.zero, face = Vector3.zero;
        float amble = Mathf.Clamp(speed * 0.5f, 0.9f, 1.5f);

        if (investigating)
        {
            Vector3 to = investigateAt - me;
            to.y = 0f;
            if (to.magnitude > 1.6f && Time.time < investigateUntil)
            {
                move = Steer(investigateAt, to.normalized, false) * Mathf.Min(speed, 2.6f) * 0.75f;
                face = move;
            }
            else
            {
                // There: a look round, one way then the other, and back to its own business here.
                if (lookUntil < 0f) { lookUntil = Time.time + 2.6f; lookDir = Random.value < 0.5f ? -1f : 1f; }
                transform.Rotate(0f, 75f * lookDir * (Time.time > lookUntil - 1.3f ? -1f : 1f) * Time.deltaTime, 0f);
                if (Time.time >= lookUntil) { investigating = false; lookUntil = -1f; looked = false; SetHome(me); idleUntil = Time.time + Random.Range(0.5f, 2f); }
            }
        }
        else if (ownThing == OwnThing.Huddle)
        {
            Vector3 to = home - me;      // crouched round something, backs to the street
            to.y = 0f;
            if (to.sqrMagnitude > 0.04f) face = to;
        }
        else if (ownThing == OwnThing.Loiter || ownThing == OwnThing.Patrol)
        {
            if (!wandering)
            {
                if (Time.time >= idleUntil)
                {
                    // Somewhere new to amble to: near home, in a straight clear line from here.
                    for (int t = 0; t < 6 && !wandering; t++)
                    {
                        Vector2 r = Random.insideUnitCircle * roamRadius;
                        Vector3 p = home + new Vector3(r.x, 0f, r.y);
                        if ((p - me).sqrMagnitude < 2.5f) continue;
                        StageGrid g = StageGrid.Active;
                        if (g != null && (!g.Nav(p) || !g.LineClear(me, p))) continue;
                        wanderTo = p;
                        wandering = true;
                        wanderUntil = Time.time + (p - me).magnitude / amble + 1.5f;
                    }
                    if (!wandering) idleUntil = Time.time + 1f;
                }
            }
            else
            {
                Vector3 to = wanderTo - me;
                to.y = 0f;
                if (to.magnitude < 0.7f || Time.time > wanderUntil)
                {
                    wandering = false;
                    idleUntil = Time.time + (ownThing == OwnThing.Patrol ? Random.Range(0.6f, 2.5f) : Random.Range(2f, 6f));
                }
                else { move = to.normalized * amble; face = move; }
            }
        }

        if (face.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), 220f * Time.deltaTime);
        // Keep off each other's toes while ambling.
        if (move.sqrMagnitude > 0.001f)
            foreach (EnemyAI other in All)
            {
                if (other == this || !other) continue;
                Vector3 away = me - other.transform.position;
                away.y = 0f;
                float m = away.magnitude;
                if (m < separation && m > 0.001f) move += away / m * (separation - m) * 3f;
            }
        knockback = Vector3.Lerp(knockback, Vector3.zero, 8f * Time.deltaTime);
        verticalVelocity = cc.isGrounded ? -1f : verticalVelocity + Physics.gravity.y * Time.deltaTime;
        walk = Vector3.MoveTowards(walk, move, 6f * Time.deltaTime);
        cc.Move((walk + knockback + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    float Windup => kind == EnemyKind.Brute ? 0.55f : kind == EnemyKind.Runner ? 0.22f : elite ? 0.42f : 0.36f;

    public bool boss;          // a stage guardian: never waits its turn

    bool TakeSlot()
    {
        if (slot || boss || noMelee) return true;
        attackers.RemoveAll(a => !a || a.IsDead || !a.slot || !a.isActiveAndEnabled);
        if (attackers.Count >= MaxAttackers)
        {
            // A champion or a brute shoulders in ahead of the small fry.
            if (!(elite || kind == EnemyKind.Brute)) return false;
            EnemyAI weakest = null;
            foreach (EnemyAI a in attackers) if (!a.elite && a.kind != EnemyKind.Brute) { weakest = a; break; }
            if (!weakest) return false;
            weakest.DropSlot();
        }
        slot = true;
        slotSince = Time.time;
        attackers.Add(this);
        return true;
    }

    void DropSlot()
    {
        if (!slot) return;
        slot = false;
        attackers.Remove(this);
    }

    // Where it wants to stand: out along its own bearing from the hero, pushed away from the bearings the other engaged ones hold.
    Vector3 RingPoint(Vector3 hero, float radius)
    {
        Vector3 me = transform.position - hero;
        me.y = 0f;
        if (me.sqrMagnitude < 0.01f) me = transform.forward;
        float ang = Mathf.Atan2(me.z, me.x);
        float push = 0f;
        foreach (EnemyAI o in All)
        {
            if (o == this || !o || o.IsDead || o.keepDistance > 0f) continue;
            Vector3 v = o.transform.position - hero;
            v.y = 0f;
            if (v.sqrMagnitude > (radius + 3f) * (radius + 3f)) continue;
            float d = Mathf.DeltaAngle(Mathf.Atan2(v.z, v.x) * Mathf.Rad2Deg, ang * Mathf.Rad2Deg);
            if (Mathf.Abs(d) < 55f) push += Mathf.Sign(d == 0f ? GetInstanceID() % 2 - 0.5f : d) * (55f - Mathf.Abs(d)) / 55f;
        }
        ang += Mathf.Clamp(push, -1.5f, 1.5f) * 0.6f;
        return hero + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * radius;
    }

    void Update()
    {
        if (IsDead || !target) return;
        if ((target.position - transform.position).sqrMagnitude > 70f * 70f) { DropSlot(); return; }   // hero is in town: wait
        bool charmed = IsCharmed;
        if (charmMarker && charmMarker.activeSelf != charmed) charmMarker.SetActive(charmed);
        if (dormant && !charmed)
        {
            if (!UpdateUnaware()) return;      // it has not noticed him: it went on with its own thing
        }
        else if (!charmed && Time.time >= nextSense)
        {
            // Hunting: does it still know where he is? Out of sight and far off for long enough, and it loses him.
            nextSense = Time.time + 0.25f;
            Vector3 dh = target.position - transform.position;
            dh.y = 0f;
            float far = dh.magnitude;
            bool sees = far < 7f || (far < 30f && (StageGrid.Active == null || StageGrid.Active.LineClear(transform.position, target.position)));
            if (sees || lastSensed <= 0f) { lastSensed = Time.time; lastKnown = target.position; }
            else if (!boss && !neverForgets && windupEnd < 0f && far > 12f && Time.time - lastSensed > 7f) { LoseHero(); return; }
        }
        if (IsStunned || IsBusy || IsBlind || charmed) { windupEnd = -1f; DropSlot(); }
        if (IsStunned || IsBusy || IsBlind) { Settle(); return; }

        Transform goal = target;
        if (charmed)
        {
            goal = CharmTarget();
            if (!goal) { Settle(); return; }
        }

        Vector3 toTarget = goal.position - transform.position;
        toTarget.y = 0f;
        float dist = toTarget.magnitude;
        Vector3 dirTo = dist > 0.01f ? toTarget / dist : transform.forward;
        Vector3 move = Vector3.zero;
        Vector3 face = toTarget;
        float run = speed * (IsHasted ? 1.4f : 1f);

        // A swing on its way: stand, lean in, and only at the end does it land, if the hero is still there.
        if (windupEnd > 0f)
        {
            if (Time.time >= windupEnd)
            {
                windupEnd = -1f;
                if (dist <= attackRange * 1.35f && Vector3.Angle(transform.forward, toTarget) < 75f)
                {
                    Health targetHealth = goal.GetComponent<Health>();
                    if (targetHealth) targetHealth.TakeDamage(charmed ? damage * 2f : damage);
                    knockback += dirTo * 2.5f;     // the lunge into the blow
                }
                // After a swing the slot goes to someone else now and then, so the ring keeps turning.
                if (slot && Time.time - slotSince > 2.5f && Random.value < 0.5f) { DropSlot(); nextRethink = Time.time + 1.2f; }
            }
            else
            {
                if (dist > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toTarget), 200f * Time.deltaTime);
                Settle();
                return;
            }
        }

        if (charmed)
        {
            if (dist > attackRange) move = dirTo * run;
            else TryStrike();
        }
        else if (Time.time < fleeUntil)
        {
            // Badly hurt, it breaks away for a moment before it comes again.
            move = Steer(transform.position - dirTo * 8f, -dirTo, false) * run * 0.9f;
            face = -toTarget;
        }
        else if (keepDistance > 0f)
        {
            // Ranged kinds hold their distance, sidestep while they wait, and come closer when they cannot see the hero.
            bool clear = StageGrid.Active == null || StageGrid.Active.LineClear(transform.position, goal.position);
            if (Time.time >= nextRethink) { nextRethink = Time.time + Random.Range(1.5f, 3f); if (Random.value < 0.45f) strafe = -strafe; }
            Vector3 side = Vector3.Cross(Vector3.up, dirTo) * strafe;
            if (!clear || dist > keepDistance + 1.5f) move = Steer(goal.position, dirTo, false) * run;
            else if (dist < keepDistance - 3f) move = (-dirTo * 0.8f + side * 0.4f).normalized * run * 0.8f;
            else move = side * run * 0.45f;
        }
        else
        {
            if (Time.time < aggroAt) { move = Vector3.zero; }
            else if (dist > 14f || !TakeSlot())
            {
                // Out of reach of a slot: close in to the ring and circle there, spread around the hero.
                if (dist > 14f) DropSlot();
                if (Time.time >= nextRethink)
                {
                    nextRethink = Time.time + Random.Range(1.2f, 2.6f);
                    if (Random.value < 0.35f) strafe = -strafe;
                    ringRadius = kind == EnemyKind.Runner ? Random.Range(4.8f, 6.8f) : Random.Range(3.9f, 5.3f);
                }
                if (ringRadius <= 0f) ringRadius = 4f;
                if (dist > ringRadius + 2.5f) move = Steer(RingPoint(goal.position, ringRadius), dirTo, false) * run;
                else
                {
                    // On the ring: drift sideways around the hero, keeping the distance, now and then a feint forward.
                    Vector3 side = Vector3.Cross(Vector3.up, dirTo) * strafe;
                    float hold = (dist - ringRadius) * 1.3f;
                    move = (side * 0.55f + dirTo * hold).normalized * run * (kind == EnemyKind.Runner ? 0.8f : 0.45f);
                    // Too close to wait politely: it swings anyway.
                    if (dist <= attackRange) TryStrike();
                }
            }
            else
            {
                // Holding a slot: come in from its own side, then swing.
                if (dist > attackRange)
                {
                    Vector3 spot = RingPoint(goal.position, Mathf.Max(0.8f, attackRange * 0.75f));
                    Vector3 toSpot = spot - transform.position;
                    toSpot.y = 0f;
                    Vector3 way = dist > 6f ? dirTo : (toSpot.sqrMagnitude > 0.04f ? toSpot.normalized : dirTo);
                    move = Steer(dist > 6f ? goal.position : spot, way, false) * run;
                }
                else TryStrike();
            }
            // Badly hurt and not a champion: once, it may break away.
            if (!fled && !elite && kind != EnemyKind.Brute && health.Current < health.maxHealth * 0.22f && dist < 4f && Random.value < 0.006f)
            {
                fled = true;
                fleeUntil = Time.time + 1.6f;
                DropSlot();
            }
        }

        if (face.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), 540f / Mathf.Sqrt(Mathf.Clamp(mass, 0.4f, 9f)) * Time.deltaTime);   // turns, doesn't snap

        foreach (EnemyAI other in All)
        {
            if (other == this) continue;
            Vector3 away = transform.position - other.transform.position;
            away.y = 0f;
            float m = away.magnitude;
            if (m < separation && m > 0.001f) move += away / m * (separation - m) * 4f * Mathf.Clamp(2f * other.mass / (mass + other.mass), 0.25f, 1.75f);   // the heavier one holds its ground
        }

        knockback = Vector3.Lerp(knockback, Vector3.zero, 8f * Time.deltaTime);
        verticalVelocity = cc.isGrounded ? -1f : verticalVelocity + Physics.gravity.y * Time.deltaTime;
        float gain = Mathf.Max(speed, 1f) / (0.16f * Mathf.Clamp(mass, 0.4f, 6f));
        walk = Vector3.MoveTowards(walk, move, gain * Time.deltaTime);
        cc.Move((walk + knockback + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    // Starts a swing if it can: the arm goes back now, the blow lands at the end of the wind-up.
    void TryStrike()
    {
        if (noMelee || Time.time < nextAttack || windupEnd > 0f) return;
        nextAttack = Time.time + attackCooldown + Windup;
        windupEnd = Time.time + Windup;
        CharacterAnimator.TriggerAttack(gameObject);
    }

    // Standing still (stunned, waiting, winding up): only the knockback and gravity move it.
    void Settle()
    {
        knockback = Vector3.Lerp(knockback, Vector3.zero, 8f * Time.deltaTime);
        walk = Vector3.MoveTowards(walk, Vector3.zero, 20f * Time.deltaTime);
        verticalVelocity = cc.isGrounded ? -1f : verticalVelocity + Physics.gravity.y * Time.deltaTime;
        cc.Move((walk + knockback + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    // Around corners: the stage plan knows the way to the hero when the straight line is blocked.
    Vector3 Steer(Vector3 goalPos, Vector3 straight, bool charmed) =>
        charmed || StageGrid.Active == null ? straight : StageGrid.Active.Steer(transform.position, goalPos, straight);

    void Die(Health h)
    {
        All.Remove(this);
        DropSlot();
        cc.enabled = false;
        // A champion's escort falters for a moment when it falls: a reason to cut the leader down first.
        if (elite)
            foreach (EnemyAI f in All)
                if (f && f.leader == this && !f.IsDead)
                {
                    f.Stun(1.4f);
                    DamageText.SpawnText(f.transform.position + Vector3.up * 2.3f, "?", new Color(1f, 0.9f, 0.6f), 0.045f);
                }
        SoundFX.Play(SoundFX.Die, transform.position, 0.5f);
        if (charmMarker) charmMarker.SetActive(false);
        // Cut down before it knew he was there: the ones close by heard something and come to look, but they do not know.
        if (diedUnaware)
            foreach (EnemyAI e in All)
            {
                if (!e || e == this || e.IsDead || !e.dormant || e.wakeRadius <= 0f || e.wakeRadius >= 90f) continue;
                Vector3 d = e.transform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude < 7f * 7f) e.Hear(transform.position);
            }
        OnAnyDeath?.Invoke();
        OnDiedAt?.Invoke(transform.position);
        // The thing inside lets go: a burst of dark smoke and cinders as the body drops.
        Vector3 chest = transform.position + Vector3.up * 0.9f;
        Fx.Smoke(chest, 3, 0.7f, new Color(0.1f, 0.06f, 0.1f, 0.85f), 0.3f, Vector3.up * 0.6f, 0.8f);
        Fx.Sparks(chest, new Color(1f, 0.45f, 0.12f), 7, 5f);

        CharacterAnimator anim = GetComponent<CharacterAnimator>();
        if (anim)
        {
            anim.PlayDeath();
            StartCoroutine(SinkAndDestroy(2f));
        }
        else
        {
            StartCoroutine(Shrink());
        }
    }

    IEnumerator SinkAndDestroy(float delay)
    {
        yield return new WaitForSeconds(delay);
        // The body does not sink through the road: it burns away to ash where it lies, cinders rising off it, and leaves a scorch.
        Vector3 at = transform.position, scale = transform.localScale;
        Fx.Quad(Fx.DiscTex, false, new Vector3(at.x, at.y + 0.14f, at.z), Quaternion.identity, Vector2.one * 1.2f, Vector2.one * 1.7f, new Color(0.03f, 0.02f, 0.03f, 0.55f), 5f);
        float t = 0f, due = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.9f;
            due -= Time.deltaTime;
            if (due <= 0f)
            {
                due = 0.05f;
                Fx.Embers(at + Vector3.up * 0.25f, new Color(1f, 0.5f, 0.15f), 2, 0.5f, 1.6f);
                if (UnityEngine.Random.value < 0.35f) Fx.Smoke(at + Vector3.up * 0.3f, 1, 0.5f, new Color(0.08f, 0.06f, 0.08f, 0.6f), 0.3f, Vector3.up * 0.8f, 0.9f);
            }
            transform.localScale = scale * Mathf.Lerp(1f, 0.05f, t * t);
            yield return null;
        }
        Fx.Flash(at + Vector3.up * 0.2f, new Color(1f, 0.45f, 0.12f), 1.4f, 0.2f);
        Destroy(gameObject);
    }

    IEnumerator Shrink()
    {
        Vector3 start = transform.localScale;
        float t = 0f;
        while (t < 0.4f)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(start, Vector3.zero, t / 0.4f);
            yield return null;
        }
        Destroy(gameObject);
    }
}
