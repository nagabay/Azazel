using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The end mission of every stage after the first (story, Nov 29; StageObjective.cs has the list): a few of the Order's works
// spread across the stage, each marked on the map and guarded. When the last one is broken, freed or shut, the stage's boss
// comes, near where it fell. The kill count no longer calls the boss on these stages; pack leaders still come with it.
// After a death the works that were still standing are put back (a frame later, once the clearing is really done); a save
// remembers which ones are done.
public partial class GameBootstrap
{
    ObjectiveDef objDef;
    readonly List<StageObjective> objectives = new List<StageObjective>();
    readonly List<Vector3> objectiveSpots = new List<Vector3>();
    readonly List<int> objectiveMarks = new List<int>();
    int objectivesDone;                   // bit n: objective n is done

    bool UsesObjectives => objDef != null && !StoryStage;
    int ObjectivesLeft { get { int n = 0; for (int i = 0; i < objectiveSpots.Count; i++) if ((objectivesDone & (1 << i)) == 0) n++; return n; } }

    void SetUpObjectives()
    {
        objectives.Clear();
        objectiveSpots.Clear();
        objectiveMarks.Clear();
        objectivesDone = 0;
        objDef = stage != null && !StoryStage ? ObjectiveDef.For(stage.index) : null;
        if (objDef == null || !spawner || !player || grid == null) return;

        // Spread along the way from the start to the exit, apart from each other and off the start.
        Vector3 s = StageStart, x = ExitPoint;
        for (int i = 0; i < objDef.count; i++)
        {
            Vector3 best = Vector3.zero;
            float bestScore = float.MaxValue;
            float want = (i + 1f) / (objDef.count + 1f);      // their places along the road, start to exit
            for (int t = 0; t < 300; t++)
            {
                Vector3 p = grid.RandomOpen();
                if (Flat(p - s).sqrMagnitude < 28f * 28f) continue;
                bool room = true;
                for (int k = 0; k < 8 && room; k++) room = grid.Walkable(p + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 2.8f);
                if (!room) continue;
                float apart = float.MaxValue;
                foreach (Vector3 o in objectiveSpots) apart = Mathf.Min(apart, Flat(p - o).magnitude);
                if (apart < 22f) continue;
                float ds = Flat(p - s).magnitude, dx = Flat(p - x).magnitude;
                float along = ds / Mathf.Max(1f, ds + dx);
                float score = Mathf.Abs(along - want) + Random.value * 0.1f;
                if (score < bestScore) { bestScore = score; best = p; }
            }
            if (best == Vector3.zero) best = grid.RandomOpen();
            objectiveSpots.Add(best);
            objectiveMarks.Add(-1);
        }
        for (int i = 0; i < objectiveSpots.Count; i++) SpawnObjective(i);
    }

    void SpawnObjective(int i)
    {
        Vector3 at = GroundHeight.At(objectiveSpots[i], 0f);
        StageObjective o;
        if (objDef.kind == ObjectiveKind.Break)
            o = StageObjective.CreateBreak(objDef, i, at, player.transform, spawner, stage.guardianHealth);
        else if (objDef.kind == ObjectiveKind.Interact)
            o = StageObjective.CreateInteract(objDef, i, at, player.transform, spawner, world);
        else
        {
            GameObject look = objDef.look == ObjectiveLook.Advocate ? heraldModel : null;
            if (!look) enemyModels.TryGetValue(EnemyKind.Brute, out look);
            bool advocate = objDef.look == ObjectiveLook.Advocate;
            EnemyAI carrier = spawner.SpawnGuardian(GroundHeight.At(at, 1f), objDef.one, advocate ? stage.guardianHealth * 0.5f : 3f + stage.index * 0.25f, advocate ? 1.45f : 1.2f, look);
            carrier.dormant = true;
            carrier.wakeRadius = 16f;
            if (advocate)
            {
                BossAI boss = carrier.gameObject.AddComponent<BossAI>();
                boss.target = player.transform;
                EnemySpawner sp = spawner;
                boss.spawnMinion = p => sp ? sp.SpawnKind(p, EnemyKind.Possessed, false, true) : null;
            }
            o = StageObjective.CreateHunt(objDef, i, carrier, player.transform, spawner);
        }
        o.onDone = OnObjectiveDone;
        while (objectives.Count <= i) objectives.Add(null);
        objectives[i] = o;
        if (objectiveMarks[i] >= 0) map.Unmark(objectiveMarks[i]);
        objectiveMarks[i] = map.Mark(objectiveSpots[i], objDef.color);
        // Two of the Order's people stand guard, still until the hero comes close.
        for (int k = 0; k < 2; k++)
        {
            Vector3 p = objectiveSpots[i] + Quaternion.Euler(0f, k * 180f + 60f, 0f) * Vector3.forward * 4.5f;
            if (!grid.Walkable(p)) continue;
            EnemyAI g = spawner.SpawnKind(GroundHeight.At(p, 1f), k == 0 ? EnemyKind.Possessed : EnemyKind.Spitter, false, true);
            if (!g) continue;
            g.dormant = true;
            g.wakeRadius = 13f;
        }
    }

    void OnObjectiveDone(StageObjective o)
    {
        if (!Stats || objDef == null || (objectivesDone & (1 << o.index)) != 0) return;
        objectivesDone |= 1 << o.index;
        Vector3 at = o.target ? o.target.transform.position : o.transform.position;
        if (objectiveMarks[o.index] >= 0) { map.Unmark(objectiveMarks[o.index]); objectiveMarks[o.index] = -1; }
        if (objDef.kind == ObjectiveKind.Break)
        {
            CombatFx.Explosion(at, 4f, objDef.color);
            CombatFx.Debris(at, 16, 8f, new Color(0.25f, 0.24f, 0.26f));
            CombatFx.Kick(0.5f);
            SoundFX.Play(SoundFX.Explosion, at, 0.9f);
        }
        if (objDef.kind == ObjectiveKind.Hunt && objDef.look == ObjectiveLook.Manager)
            DamageText.SpawnText(at + Vector3.up * 2f, "STOCKROOM KEY", objDef.color, 0.06f);
        // A small reward each time: a little gold, some XP, a chance at gear.
        for (int i = 0; i < 3; i++) GoldDrop.Spawn(Mathf.RoundToInt((10 + 3 * Stats.level) * (1f + Difficulty.Tier.rewardBonus)), at);
        Stats.AddXp(40f * (1f + 0.1f * Stats.level));
        if (Random.value < 0.5f) LootDrop.Spawn(RandomWornItem(0.4f + Difficulty.Tier.lootLuck), at);

        int left = ObjectivesLeft, total = objectiveSpots.Count;
        if (left > 0)
        {
            ui.Toast($"{objDef.one.ToUpper()} {(objDef.kind == ObjectiveKind.Interact ? "DONE" : "DOWN")}  ·  {total - left} / {total}", objDef.color);
        }
        else
        {
            ui.ShowBanner(objDef.doneTitle, objDef.doneLine);
            StartCoroutine(GuardianAfterObjectives(at));
        }
        UpdateObjective();
    }

    IEnumerator GuardianAfterObjectives(Vector3 near)
    {
        yield return new WaitForSeconds(3f);
        if (!UsesObjectives || guardianSpawned || exitOpen) yield break;
        SpawnGuardian(near);
    }

    // The red bar at the top: the nearest work still standing while the hero is close to it.
    EnemyAI ObjectiveTarget
    {
        get
        {
            if (!UsesObjectives || !player || InTown || objDef.kind == ObjectiveKind.Interact) return null;
            EnemyAI best = null;
            float bestD = 32f * 32f;
            foreach (StageObjective o in objectives)
            {
                if (!o || o.Done || !o.target || o.target.IsDead) continue;
                float d = (o.target.transform.position - player.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = o.target; }
            }
            return best;
        }
    }

    string ObjectiveGoal()
    {
        if (!UsesObjectives || guardianSpawned || exitOpen || InTown) return null;
        int total = objectiveSpots.Count;
        return $"{objDef.task}: {total - ObjectivesLeft} / {total} (marked on your map, M).";
    }

    // After a death: the works still standing come back where they stood (a frame later: the clearing finishes first).
    void RestoreObjectives() => StartCoroutine(RestoreObjectivesNextFrame());

    IEnumerator RestoreObjectivesNextFrame()
    {
        yield return null;
        if (!UsesObjectives || guardianSpawned || exitOpen) yield break;
        for (int i = 0; i < objectiveSpots.Count; i++)
        {
            if ((objectivesDone & (1 << i)) != 0) continue;
            StageObjective o = i < objectives.Count ? objectives[i] : null;
            if (o && !o.Done) continue;          // still there (a spot on the ground survives the clearing)
            SpawnObjective(i);
        }
    }

    // A save says which were done: take those away again.
    void ApplySavedObjectives(int done)
    {
        if (!UsesObjectives) return;
        for (int i = 0; i < objectives.Count; i++)
        {
            if ((done & (1 << i)) == 0 || !objectives[i]) continue;
            objectivesDone |= 1 << i;
            objectives[i].MarkDoneSilently();
            if (objectiveMarks[i] >= 0) { map.Unmark(objectiveMarks[i]); objectiveMarks[i] = -1; }
        }
        if (ObjectivesLeft == 0 && !guardianSpawned && !exitOpen) SpawnGuardian();
    }
}
