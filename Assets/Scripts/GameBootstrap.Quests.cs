using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Mini-quests (design doc: frame story > mini-quests). Optional side jobs marked on the map and by a tall beam of light,
// each ending in a named mini-boss with its own moves (BossAI). Built from templates; the first stages get one
// "rescue the hostages" and one "stop the ritual". Once Ada is free she hands them out in the safe zone (Story1.cs):
// a stage's jobs only appear after she has briefed it.
public partial class GameBootstrap
{
    public const int QuestStagesUpTo = StageDef.MainCount;

    class Quest
    {
        public string title;
        public Vector3 at;
        public bool done;
        public GameObject beacon;
        public int mark = -1;
    }

    readonly List<Quest> quests = new List<Quest>();
    int questRun;     // bumped whenever the quests are cleared, so old coroutines stop

    static readonly Color QuestBlue = new Color(0.4f, 0.8f, 1f), QuestViolet = new Color(0.75f, 0.35f, 1f), QuestGold = new Color(1f, 0.82f, 0.4f);

    void SetUpQuests()
    {
        ClearQuests();
        if (stage.side || stage.index >= QuestStagesUpTo || !spawner || !player) return;
        if (AdaHandsOutJobs && !AdaBriefed(stage.index)) return;     // they wait until Ada has given them
        Vector3 a = QuestSpot(null);
        Vector3 b = QuestSpot(a);
        StartRescue(a);
        StartRitual(b);
        if (ui)
        {
            ui.Toast("Two side jobs are marked on your map (M): S1 and S2.", QuestGold);
            ui.Guide("sidejobs", "SIDE JOBS", "Side jobs are optional. They pay well: rare or legendary gear, money and a lot of experience. They are S1 and S2 on the minimap and the map, under tall beams of light.",
                "RESCUE THE HOSTAGES (blue): townspeople held by a cult Handler and his guards. Kill the Handler first; only then can you walk up to the hostages and free them.",
                "STOP THE RITUAL (violet): chanters round a crack. When you come near, a 40-second clock starts: kill them all before it runs out. Too slow, and something comes through that you have to put down instead.",
                "The shopkeepers in the safe zone have jobs of their own too: look for a \"!\" over their heads.");
        }
    }

    void ClearQuests()
    {
        questRun++;
        foreach (Quest q in quests)
        {
            if (q.beacon) Destroy(q.beacon);
            if (map && q.mark >= 0) map.Unmark(q.mark);
        }
        quests.Clear();
    }

    Vector3 QuestSpot(Vector3? awayFrom)
    {
        for (int i = 0; i < 60; i++)
        {
            Vector3 p = RandomSidewalkPoint();
            if (Flat(p - StageStart).magnitude < 35f) continue;
            if (awayFrom.HasValue && Flat(p - awayFrom.Value).magnitude < 45f) continue;
            return p;
        }
        return RandomSidewalkPoint();
    }

    GameObject QuestBeacon(Vector3 at, Color c)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.name = "Quest Beacon";
        Destroy(g.GetComponent<Collider>());
        if (world) g.transform.SetParent(world, true);
        g.transform.position = at + Vector3.up * 9f;
        g.transform.localScale = new Vector3(0.35f, 9f, 0.35f);
        Renderer r = g.GetComponent<Renderer>();
        r.material.color = c;
        r.material.EnableKeyword("_EMISSION");
        r.material.SetColor("_EmissionColor", c * 2.5f);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    Quest NewQuest(string title, Vector3 at, Color c)
    {
        var q = new Quest { title = title, at = at, beacon = QuestBeacon(at, c) };
        if (map) q.mark = map.Mark(at, c);
        quests.Add(q);
        return q;
    }

    static Vector3 Around(Vector3 at, float radius, int i, int n)
    {
        float a = i * Mathf.PI * 2f / Mathf.Max(1, n);
        Vector3 p = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
        return GroundHeight.At(p, 0.05f);
    }

    EnemyAI MiniBoss(Vector3 at, string name, float healthMult, float scale, GameObject look)
    {
        EnemyAI boss = spawner.SpawnGuardian(at, name, healthMult, scale, look);
        BossAI ai = boss.gameObject.AddComponent<BossAI>();
        ai.target = player.transform;
        ai.actBoss = false;
        ai.spawnMinion = spawner.SpawnMinion;
        return boss;
    }

    // ---------- Template 1: rescue the hostages ----------
    // Townspeople held by a cult Handler and his guards. The hostages can't be freed (red beam) until the Handler falls.
    void StartRescue(Vector3 at)
    {
        Quest q = NewQuest("RESCUE THE HOSTAGES", at, QuestBlue);
        var hostages = new List<Civilian>();
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = Around(at, 1.6f, i, 3);
            Civilian c = townsfolk.Length > 0
                ? Civilian.Spawn(p, townsfolk[Random.Range(0, townsfolk.Length)], new GameObject[0], true)
                : Civilian.Spawn(p, maleBody, new GameObject[0]);
            c.SetLocked(true);
            hostages.Add(c);
        }
        GameObject look = cultLeader;
        if (!look) enemyModels.TryGetValue(EnemyKind.Brute, out look);
        EnemyAI handler = MiniBoss(Around(at, 5f, 0, 1), "The Handler", 3f + stage.index * 0.4f, 1.15f, look);
        handler.cult = cultLeader;
        handler.dormant = true;
        for (int i = 0; i < 3 + stage.index; i++)
        {
            EnemyAI g = spawner.SpawnKind(Around(at, 4f, i + 1, 4 + stage.index), i % 2 == 0 ? EnemyKind.Possessed : EnemyKind.Spitter, false, true);
            if (!g) continue;
            g.dormant = true;
            g.leader = handler;
        }
        int run = questRun;
        handler.GetComponent<Health>().OnDeath += _ =>
        {
            if (run != questRun || q.done) return;
            foreach (Civilian c in hostages) if (c) c.SetLocked(false);
            CompleteQuest(q, handler ? handler.transform.position : at);
            if (ui) ui.Toast("The hostages are free: go to them.", QuestBlue);
        };
    }

    // ---------- Template 2: stop the ritual ----------
    // Chanters of the Order around a crack. When the hero comes near, a clock starts: kill them all before it runs out
    // and the job is done. Too slow, and something comes through the crack: a mini-boss to put down instead.
    const float RitualSeconds = 40f;

    void StartRitual(Vector3 at)
    {
        Quest q = NewQuest("STOP THE RITUAL", at, QuestViolet);
        var chanters = new List<EnemyAI>();
        int n = 3 + stage.index / 2;
        for (int i = 0; i < n; i++)
        {
            EnemyAI c = spawner.SpawnKind(Around(at, 3f, i, n), EnemyKind.Howler, false, true);
            if (!c) continue;
            c.dormant = true;
            c.wakeRadius = 9f;
            c.ownThing = EnemyAI.OwnThing.Huddle;      // round the crack, chanting into it
            c.SetHome(at);
            chanters.Add(c);
        }
        StartCoroutine(RunRitual(q, chanters, questRun));
    }

    IEnumerator RunRitual(Quest q, List<EnemyAI> chanters, int run)
    {
        // Waiting for the hero to come close.
        while (run == questRun && !q.done && (!player || Flat(player.transform.position - q.at).magnitude > 20f))
        {
            if (Time.frameCount % 90 == 0) Effects.Ring(q.at, 3.2f, QuestViolet, 0.6f);
            yield return null;
        }
        if (run != questRun || q.done) yield break;

        float until = Time.time + RitualSeconds;
        if (ui) ui.ShowBanner("STOP THE RITUAL", $"Kill the chanters before the gate opens: {Mathf.RoundToInt(RitualSeconds)} s");
        SoundFX.Play(SoundFX.Portal, q.at, 0.8f);
        int lastCall = Mathf.CeilToInt(RitualSeconds);
        while (Time.time < until)
        {
            if (run != questRun) yield break;
            if (chanters.TrueForAll(c => !c || c.IsDead))
            {
                CompleteQuest(q, q.at);
                yield break;
            }
            int left = Mathf.CeilToInt(until - Time.time);
            if (left < lastCall && left % 10 == 0 && left > 0)
            {
                lastCall = left;
                if (ui) ui.Toast($"The ritual: {left} seconds left", QuestViolet);
                Effects.Ring(q.at, 4f, QuestViolet, 0.5f);
            }
            yield return null;
        }
        if (run != questRun || q.done) yield break;

        // Too late: the gate opens.
        foreach (EnemyAI c in chanters) if (c && !c.IsDead) c.dormant = false;
        Effects.Ring(q.at, 5f, new Color(1f, 0.3f, 0.1f), 0.7f);
        SoundFX.Play(SoundFX.Roar, q.at);
        CombatFx.Kick(0.4f);
        enemyModels.TryGetValue(EnemyKind.Brute, out GameObject look);
        EnemyAI spawn = MiniBoss(q.at, "The Gate-Spawn", 4f + stage.index * 0.5f, 1.6f, look);
        if (ui) ui.ShowBanner("TOO LATE", "Something came through the crack!");
        spawn.GetComponent<Health>().OnDeath += _ =>
        {
            if (run != questRun || q.done) return;
            CompleteQuest(q, spawn ? spawn.transform.position : q.at);
        };
    }

    // ---------- Rewards ----------
    void CompleteQuest(Quest q, Vector3 at)
    {
        if (q.done) return;
        q.done = true;
        if (q.beacon) Destroy(q.beacon);
        if (map && q.mark >= 0) { map.Unmark(q.mark); q.mark = -1; }
        if (!Stats) return;
        DifficultyTier tier = Difficulty.Tier;
        int style = (int)Stats.hero.style;
        Rarity top = Random.value < 0.35f + tier.lootLuck * 0.3f ? Rarity.Legendary : Rarity.Rare;
        LootDrop.Spawn(ItemGenerator.Generate(style, Stats.level + 1, 0.8f + tier.lootLuck, null, top), at + Vector3.right);
        LootDrop.Spawn(RandomWornItem(0.5f + tier.lootLuck), at + Vector3.left);
        for (int i = 0; i < 4; i++) GoldDrop.Spawn(Mathf.RoundToInt((15 + 4 * Stats.level) * (1f + tier.rewardBonus)), at);
        HealthOrb.Spawn(at);
        DropAmmo(at, 1f, 0.6f, 0.35f);   // the cult kept a stock
        float xp = 120f * (1f + tier.rewardBonus) * (1f + 0.1f * Stats.level);
        Stats.AddXp(xp);
        DamageText.SpawnText(at + Vector3.up, $"+{Mathf.RoundToInt(xp)} XP", new Color(0.75f, 0.55f, 1f), 0.05f);
        SoundFX.Play(SoundFX.LevelUp, at, 0.7f);
        CombatFx.Rise(at, QuestGold, 16, 0.8f);
        if (ui) ui.ShowBanner("JOB DONE", q.title);
    }
}
