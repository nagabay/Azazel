using System;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    public Transform player;
    public int startCount = 3;
    public float enemyHealth = 70f;
    public float enemyDamage = 10f;
    public PlayerStats stats;   // monsters scale with the hero's level, like in Diablo IV

    // Set by GameBootstrap. If empty, enemies are red capsules.
    public GameObject[] bodyModels;
    public GameObject[] hairModels;
    public System.Collections.Generic.Dictionary<EnemyKind, GameObject[]> cultModels;   // the Order's people, by the role they fight in
    public GameObject cultLeader;      // Grey Coat: leads a cult pack as its champion
    public float cultShare;            // 0..1: how many of the kinds that have a cult member come as one
    public System.Collections.Generic.Dictionary<EnemyKind, GameObject> kindModels;   // a sculpted model per kind (ART/Enemies), when there is one
    public Func<Vector3> spawnPoint;
    public float stageMultiplier = 1f;   // later stages hit harder
    public int minLevel = 1;             // monsters are at least this level, whatever the hero's
    public bool paused;                  // the hero is in town
    public int stageIndex;               // new kinds of possessed join as the journey goes on
    public Func<Vector3, bool> riseFromRift;   // set by the game: true when the spawn point is a crack in the road

    // Live tuning (test mode keys) and the numbers shown by the spawn meter.
    public static float TuneInterval = 4f;   // seconds between groups
    public static int TuneMaxAlive = 12;     // never more than this many alive at once
    public static int TuneGroup = 3;         // biggest group that arrives together
    static readonly System.Collections.Generic.Queue<float> spawnTimes = new System.Collections.Generic.Queue<float>();
    static readonly System.Collections.Generic.Queue<float> killTimes = new System.Collections.Generic.Queue<float>();
    static float meterStart;
    static bool hooked;

    static float PerMinute(System.Collections.Generic.Queue<float> q)
    {
        while (q.Count > 0 && Time.time - q.Peek() > 60f) q.Dequeue();
        float window = Mathf.Clamp(Time.time - meterStart, 5f, 60f);
        return q.Count * 60f / window;
    }
    public static float SpawnsPerMinute => PerMinute(spawnTimes);
    public static float KillsPerMinute => PerMinute(killTimes);
    public static void ResetMeter() { spawnTimes.Clear(); killTimes.Clear(); meterStart = Time.time; }

    float nextSpawn;
    int wave;
    public float nextAmbush;     // from the second stage on, every minute or so, if there is room

    void Start()
    {
        if (!hooked) { hooked = true; EnemyAI.OnDiedAt += _ => killTimes.Enqueue(Time.time); }
        ResetMeter();
        for (int i = 0; i < startCount; i++) Spawn();
        nextSpawn = Time.time + TuneInterval;
        nextAmbush = Time.time + UnityEngine.Random.Range(35f, 55f);
    }

    // One that climbed out of a crack: it does not know where the hero is. It wanders its part of the street until it sees him.
    static void MakeRoamer(EnemyAI e)
    {
        if (!e) return;
        e.roams = true;
        e.dormant = true;
        e.wakeRadius = e.kind == EnemyKind.Runner ? 14f : 12f;
        e.ownThing = EnemyAI.OwnThing.Patrol;
        e.roamRadius = UnityEngine.Random.Range(9f, 16f);
    }

    float nextCull;

    void Update()
    {
        if (!player) return;
        // Wanderers the hero has left far behind go back down the cracks, so new ones can come up where he is.
        if (Time.time >= nextCull)
        {
            nextCull = Time.time + 2f;
            foreach (EnemyAI e in EnemyAI.All.ToArray())
            {
                if (!e || !e.roams || !e.dormant || e.IsDead) continue;
                Vector3 d = e.transform.position - player.position;
                d.y = 0f;
                if (d.sqrMagnitude > 62f * 62f && d.sqrMagnitude < 70f * 70f * 4f && !paused) Destroy(e.gameObject);
            }
        }
        if (paused || Time.time < nextSpawn) return;
        nextSpawn = Time.time + TuneInterval;
        int room = TuneMaxAlive - EnemyAI.ActiveCount;
        // Now and then, from the second stage on, they spring a trap: several cracks open around the hero at once.
        if (stageIndex >= 1 && Time.time >= nextAmbush && room >= 3)
        {
            nextAmbush = Time.time + UnityEngine.Random.Range(45f, 70f);
            StartCoroutine(Ambush(Mathf.Min(room + 2, 3 + stageIndex / 4 + TuneGroup / 2)));
            nextSpawn += TuneInterval;      // and then a breather
            return;
        }
        if (room <= 0) return;

        wave++;
        int count = Mathf.Min(Mathf.Min(1 + wave / 3, TuneGroup), room);   // groups grow to a limit and never pass the cap
        StartCoroutine(Staggered(count));
    }

    // A group does not pop out in one frame: one after another, a breath apart.
    System.Collections.IEnumerator Staggered(int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (paused || !player) yield break;
            Spawn();
            yield return new WaitForSeconds(UnityEngine.Random.Range(0.15f, 0.45f));
        }
    }

    public static int Ambushes;   // for the development check

    System.Collections.IEnumerator Ambush(int count)
    {
        Vector3 hero = player.position;
        var near = new System.Collections.Generic.List<Rift>();
        foreach (Rift r in Rift.All)
        {
            if (!r) continue;
            Vector3 d = r.transform.position - hero;
            d.y = 0f;
            if (d.magnitude > 8f && d.magnitude < 24f) near.Add(r);
        }
        // Cracks on different sides of him: each one at least 70 degrees round from the others.
        var picks = new System.Collections.Generic.List<Rift>();
        while (near.Count > 0 && picks.Count < 3)
        {
            Rift r = near[UnityEngine.Random.Range(0, near.Count)];
            near.Remove(r);
            Vector3 a = r.transform.position - hero;
            bool apart = true;
            foreach (Rift q in picks)
            {
                Vector3 b = q.transform.position - hero;
                if (Vector3.Angle(new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z)) < 70f) { apart = false; break; }
            }
            if (apart) picks.Add(r);
        }
        // Not enough cracks round him: they burst out of the ground itself, on three sides.
        var spots = new System.Collections.Generic.List<Vector3>();
        foreach (Rift r in picks) spots.Add(r.transform.position);
        if (picks.Count < 2 && StageGrid.Active != null)
        {
            spots.Clear();
            float a0 = UnityEngine.Random.Range(0f, 360f);
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = hero + Quaternion.Euler(0f, a0 + k * 120f, 0f) * Vector3.forward * UnityEngine.Random.Range(9f, 13f);
                Vector3 s2 = StageGrid.Active.Snap(p);
                if ((s2 - hero).sqrMagnitude > 25f) spots.Add(s2);
            }
        }
        if (spots.Count < 2) { yield return Staggered(Mathf.Min(count, TuneGroup)); yield break; }
        Ambushes++;
        DamageText.SpawnText(hero + Vector3.up * 2.6f, "AMBUSH!", new Color(1f, 0.25f, 0.15f), 0.06f);
        SoundFX.Play(SoundFX.Roar, hero, 0.6f);
        CombatFx.Kick(0.2f);
        foreach (Rift r in picks) if (r) r.Flare();
        for (int i = 0; i < count; i++)
        {
            if (paused || !player) yield break;
            Vector3 at = spots[i % spots.Count];
            Vector2 j = UnityEngine.Random.insideUnitCircle * 1.2f;
            EnemyAI e = SpawnAt(at + new Vector3(j.x, 1f, j.y), null, PickKind(), false);
            if (e) e.gameObject.AddComponent<ClimbOut>();
            spawnTimes.Enqueue(Time.time);
            yield return new WaitForSeconds(0.18f);
        }
    }

    int MonsterLevel => Mathf.Max(stats ? stats.level : 1, minLevel);
    // An ordinary possessed's life at this stage and difficulty (story set pieces scale from it).
    public float BaseHealth => enemyHealth * (1f + 0.18f * (MonsterLevel - 1)) * Difficulty.Tier.enemyHealth * stageMultiplier;

    void Spawn()
    {
        Vector3 pos = spawnPoint != null ? spawnPoint() : player.position + new Vector3(12f, 0f, 0f);
        EnemyKind kind = PickKind();
        bool champion = stageIndex >= 1 && kind != EnemyKind.Runner && kind != EnemyKind.Bloater && UnityEngine.Random.value < 0.06f;
        var risen = SpawnAt(pos, null, kind, champion);
        if (risen && spawnPoint != null && !risen.cult) risen.gameObject.AddComponent<ClimbOut>();     // it hauls itself up out of the crack (the Order's people just walk in)
        MakeRoamer(risen);
        spawnTimes.Enqueue(Time.time);
        // A champion leads a pack: two possessed come out with it and falter when it falls (design doc: packs with a leader).
        if (champion && risen)
            for (int i = 0; i < 2 && EnemyAI.All.Count < TuneMaxAlive + 2; i++)
            {
                var follower = SpawnAt(pos + new Vector3(UnityEngine.Random.Range(-2f, 2f), 0f, UnityEngine.Random.Range(-2f, 2f)), null, EnemyKind.Possessed, false);
                if (!follower) continue;
                follower.leader = risen;
                MakeRoamer(follower);
                if (spawnPoint != null && !follower.cult) follower.gameObject.AddComponent<ClimbOut>();
                spawnTimes.Enqueue(Time.time);
            }
        // Runners never come alone.
        if (kind == EnemyKind.Runner)
            for (int i = 0; i < 2 && EnemyAI.All.Count < TuneMaxAlive + 1; i++)
            {
                var runner = SpawnAt(pos + new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 0f, UnityEngine.Random.Range(-1.5f, 1.5f)), null, EnemyKind.Runner, false);
                MakeRoamer(runner);
                if (runner && spawnPoint != null) runner.gameObject.AddComponent<ClimbOut>();
                spawnTimes.Enqueue(Time.time);
            }
    }

    static int Alive(EnemyKind k)
    {
        int n = 0;
        foreach (EnemyAI e in EnemyAI.All) if (e && e.kind == k && !e.IsDead) n++;
        return n;
    }

    // Each stage teaches one more kind: runners first, then brutes, spitters, bloaters, and howlers last.
    EnemyKind PickKind()
    {
        int s = stageIndex;
        float runner = s >= 1 || wave >= 3 ? 20f : 0f;
        float brute = s >= 1 && Alive(EnemyKind.Brute) < 2 ? 10f : 0f;
        float spitter = s >= 2 && Alive(EnemyKind.Spitter) < 3 ? 14f : 0f;
        float bloater = s >= 3 && Alive(EnemyKind.Bloater) < 2 ? 10f : 0f;
        float howler = s >= 5 && Alive(EnemyKind.Howler) < 1 ? 6f : 0f;
        float r = UnityEngine.Random.value * (50f + runner + brute + spitter + bloater + howler);
        if ((r -= runner) < 0f) return EnemyKind.Runner;
        if ((r -= brute) < 0f) return EnemyKind.Brute;
        if ((r -= spitter) < 0f) return EnemyKind.Spitter;
        if ((r -= bloater) < 0f) return EnemyKind.Bloater;
        if ((r -= howler) < 0f) return EnemyKind.Howler;
        return EnemyKind.Possessed;
    }

    // The stage boss: a bigger, much tougher possessed, with its name over its head.
    // A region's great boss brings its own sculpted model; lesser guardians are a purple-tinted possessed.
    public EnemyAI SpawnGuardian(Vector3 pos, string name, float healthMult, float scale, GameObject model = null)
    {
        EnemyAI e = SpawnAt(pos, model ? Color.white : new Color(0.55f, 0.1f, 0.6f), EnemyKind.Possessed, false, model);
        e.name = name;
        e.boss = true;
        e.transform.localScale = Vector3.one * scale;
        e.mass *= scale * scale * 1.6f;      // a guardian is a giant: far heavier than its size alone suggests
        Health h = e.GetComponent<Health>();
        h.SetMax(h.maxHealth * healthMult);
        e.damage *= 2.2f;
        e.speed *= 0.85f;
        e.attackRange *= scale * 0.8f;
        return e;
    }

    // One waiting inside a building: still until the hero comes in (or hurts it).
    public EnemyAI SpawnDormant(Vector3 pos, bool champion)
    {
        EnemyKind kind = PickKind();
        if (kind == EnemyKind.Bloater || kind == EnemyKind.Runner) kind = EnemyKind.Possessed;
        EnemyAI e = SpawnAt(pos, null, kind, champion && kind != EnemyKind.Runner);
        e.dormant = true;
        e.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        return e;
    }

    // One of a given kind, for the quests: forceCult makes it one of the Order's people when that role has one.
    public EnemyAI SpawnKind(Vector3 pos, EnemyKind kind, bool champion, bool forceCult)
    {
        float keep = cultShare;
        if (forceCult) cultShare = 1f;
        EnemyAI e = SpawnAt(pos, null, kind, champion);
        cultShare = keep;
        return e;
    }

    public EnemyAI SpawnMinion(Vector3 pos) => SpawnAt(pos, null, UnityEngine.Random.value < 0.35f ? EnemyKind.Runner : EnemyKind.Possessed);

    EnemyAI SpawnAt(Vector3 pos, Color? tint = null, EnemyKind kind = EnemyKind.Possessed, bool champion = false, GameObject special = null)
    {
        EnemyProfile prof = EnemyProfile.For(kind);
        float scale = prof.scale * (champion ? 1.25f : 1f);
        Vector3 ground = pos;
        pos.y = GroundHeight.Y(pos) + scale + 0.05f;

        GameObject e = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        e.name = champion ? "Champion " + prof.name : prof.name;
        e.transform.position = pos;
        Destroy(e.GetComponent<CapsuleCollider>());
        CharacterController cc = e.AddComponent<CharacterController>();
        cc.height = 2f;
        cc.radius = 0.45f;

        Transform modelRoot = null;
        GameObject sculpt = special;
        // A member of the Order instead of a possessed, in the roles that have one.
        bool cult = !special && !tint.HasValue && cultModels != null && cultModels.TryGetValue(kind, out GameObject[] cultOptions)
                    && UnityEngine.Random.value < cultShare;
        if (cult)
        {
            sculpt = champion && cultLeader && kind == EnemyKind.Possessed ? cultLeader : cultModels[kind][UnityEngine.Random.Range(0, cultModels[kind].Length)];
            e.name = (champion ? "Champion " : "") + "Cult " + sculpt.name.Replace("Cult_", "");
        }
        bool sculpted = special || cult || (kindModels != null && kindModels.TryGetValue(kind, out sculpt) && sculpt);
        if (sculpted || (bodyModels != null && bodyModels.Length > 0))
        {
            e.GetComponent<Renderer>().enabled = false;
            GameObject body = sculpted ? sculpt : bodyModels[UnityEngine.Random.Range(0, bodyModels.Length)];
            GameObject hair = !sculpted && hairModels != null && hairModels.Length > 0 ? hairModels[UnityEngine.Random.Range(0, hairModels.Length)] : null;
            GameObject model = CharacterBuilder.Build(body, new[] { hair }, e.transform, UnityEngine.Random.Range(1.75f, 1.95f));
            // A sculpted model keeps its own colours (only a little lighter or darker, so a crowd is not identical); the plain bodies are tinted by kind.
            Color c = tint ?? (sculpted ? Color.white * UnityEngine.Random.Range(0.88f, 1.05f) : prof.tint * UnityEngine.Random.Range(0.85f, 1.1f));
            c.a = 1f;
            ModelUtil.Tint(model, c);
            if (AnimLibrary.Loaded)
            {
                // The possessed do not move like people: a hunched stance, a dragging walk, clawing instead of boxing.
                // Each kind has its own attack; the fast ones and the bosses keep the ordinary walk and run, which fit their speed.
                string idle = AnimLibrary.First("Zombie_Idle_Loop", "Idle_Loop");
                bool shuffles = !special && !cult && (kind == EnemyKind.Possessed || kind == EnemyKind.Brute || kind == EnemyKind.Bloater);
                string walk = shuffles ? AnimLibrary.First("Zombie_Walk_Fwd_Loop", "Walk_Loop") : "Walk_Loop";
                string attack = cult ? "Punch_Jab" : "Zombie_Scratch";
                float attackSpeed = 2f;
                if (special || kind == EnemyKind.Brute) { attack = "Melee_Hook"; attackSpeed = 0.75f; }
                else if (kind == EnemyKind.Spitter) { attack = "OverhandThrow"; attackSpeed = 1.7f; }
                else if (kind == EnemyKind.Howler) { attack = "Idle_Rail_Call"; attackSpeed = 2.2f; }
                if (!AnimLibrary.Get(attack)) { attack = "Punch_Jab"; attackSpeed = 1.2f; }
                CharacterAnimator ca = CharacterAnimator.Attach(e, model, idle, walk, attack, "Hit_Head", "Death01", shuffles ? 2.2f : 1.6f);
                ca.attackSpeed = attackSpeed;
                modelRoot = model.transform;
            }
            else
            {
                e.AddComponent<ProceduralAnimator>().model = model.transform;
            }
        }
        else
        {
            e.GetComponent<Renderer>().material.color = tint ?? prof.tint;
        }
        Transform extras = EnemyProfile.Decorate(e.transform, sculpted ? EnemyKind.Possessed : kind, champion);   // sculpted models need no marker shapes
        e.transform.localScale = Vector3.one * scale;

        Health h = e.AddComponent<Health>();
        int lvl = MonsterLevel;
        DifficultyTier tier = Difficulty.Tier;
        h.SetMax(enemyHealth * (1f + 0.18f * (lvl - 1)) * tier.enemyHealth * stageMultiplier * prof.health * (champion ? 3.5f : 1f));
        h.showDamageNumbers = true;

        EnemyAI ai = e.AddComponent<EnemyAI>();
        ai.target = player;
        ai.kind = kind;
        ai.mass = (kind == EnemyKind.Runner ? 0.55f : kind == EnemyKind.Brute ? 2.8f : kind == EnemyKind.Bloater ? 2.1f : kind == EnemyKind.Possessed ? 1f : 0.9f) * (champion ? 1.5f : 1f);
        ai.elite = champion;
        ai.cult = cult;
        ai.speed = UnityEngine.Random.Range(prof.speedMin, prof.speedMax);
        ai.attackCooldown = prof.cooldown;
        ai.attackRange = prof.range * (champion ? 1.15f : 1f);
        ai.keepDistance = prof.keepDistance;
        ai.noMelee = prof.noMelee;
        ai.damage = enemyDamage * (1f + 0.12f * (lvl - 1)) * tier.enemyDamage * stageMultiplier * prof.damage * (champion ? 1.4f : 1f);

        if (kind != EnemyKind.Possessed || champion)
        {
            EnemyAbility ab = e.AddComponent<EnemyAbility>();
            ab.target = player;
            ab.championGold = 12 + 4 * lvl;
        }

        // Out of the crack in the road.
        if (!tint.HasValue && !cult && riseFromRift != null && riseFromRift(ground))
        {
            var parts = new System.Collections.Generic.List<Transform> { extras };
            if (modelRoot) parts.Add(modelRoot);
            e.AddComponent<Emerge>().parts = parts.ToArray();
        }
        return ai;
    }
}
