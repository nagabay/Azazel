using System.Collections.Generic;
using UnityEngine;

// Packs of the possessed all over the stage, so no part of it is empty. Each pack is busy with something of its own
// (EnemyAI.OwnThing): standing about, ambling round its patch, crouched in a huddle over something, or walking a beat.
// They do not know where the hero is: one that sees him calls the rest (EnemyAI.Alert), and a pack that never sees him
// can be walked round or crept up on. The cracks still send more, and those wander too.
public partial class GameBootstrap
{
    public static readonly List<List<EnemyAI>> Packs = new List<List<EnemyAI>>();
    const float PackSpacing = 24f;      // packs keep this far apart
    const float PackWake = 13f;         // they notice the hero this close

    void PlacePacks()
    {
        Packs.Clear();
        if (stage == null || InTown || grid == null) return;
        int step = stage.side ? 13 : stage.index;
        int want = Mathf.Clamp(grid.NavCount / 280, 14, 30);
        var spots = new List<Vector3>();
        float spacing = PackSpacing;
        for (int t = 0; t < 1400 && spots.Count < want; t++)
        {
            if (t == 700 && spots.Count < want / 2) spacing = PackSpacing * 0.65f;     // a small stage: packs closer together
            Vector3 p = grid.RandomOpen();
            if (!grid.Walkable(p)) continue;
            if (Flat(p - StageStart).sqrMagnitude < 26f * 26f) continue;
            bool ok = true;
            foreach (Vector3 q in spots) if (Flat(p - q).sqrMagnitude < spacing * spacing) { ok = false; break; }
            foreach (Building b in Buildings) if (b && b.lot.Contains(new Vector2(p.x, p.z))) { ok = false; break; }
            if (ok) spots.Add(p);
        }
        foreach (Vector3 c in spots)
        {
            int size = Random.Range(3, 5) + step / 6;
            var pack = new List<EnemyAI>();
            float roll = Random.value;
            EnemyAI.OwnThing thing = roll < 0.3f ? EnemyAI.OwnThing.Huddle : roll < 0.6f ? EnemyAI.OwnThing.Loiter : roll < 0.85f ? EnemyAI.OwnThing.Patrol : EnemyAI.OwnThing.Stand;
            for (int k = 0; k < size; k++)
            {
                Vector3 p = c + Quaternion.Euler(0f, k * (360f / size) + Random.Range(-20f, 20f), 0f) * Vector3.forward * Random.Range(1.2f, 3.2f);
                if (!grid.Walkable(p)) p = c;
                EnemyAI e = spawner.SpawnDormant(GroundHeight.At(p, 1f), step >= 1 && k == 0 && Random.value < 0.2f);
                if (!e) continue;
                e.wakeRadius = PackWake;
                e.ownThing = thing;
                e.roamRadius = thing == EnemyAI.OwnThing.Patrol ? 13f : 5f;
                e.SetHome(new Vector3(c.x, e.transform.position.y, c.z));
                if (thing == EnemyAI.OwnThing.Huddle)
                {
                    // Crouched round the middle of the pack's spot, facing in.
                    Vector3 inward = c - e.transform.position;
                    inward.y = 0f;
                    if (inward.sqrMagnitude > 0.05f) e.transform.rotation = Quaternion.LookRotation(inward);
                    CharacterAnimator crouch = e.GetComponent<CharacterAnimator>();
                    if (crouch && !e.cult && e.kind != EnemyKind.Brute) crouch.SetIdle(AnimLibrary.First("Crouch_Idle_Loop", "Zombie_Idle_Loop", "Idle_Loop"));
                }
                foreach (Animator a in e.GetComponentsInChildren<Animator>()) a.cullingMode = AnimatorCullingMode.CullCompletely;
                pack.Add(e);
            }
            if (pack.Count > 0) Packs.Add(pack);
        }
    }

    // Packs that are gone are forgotten. (One of a pack that sees the hero calls the others itself: EnemyAI.Alert.)
    void UpdatePacks()
    {
        for (int i = Packs.Count - 1; i >= 0; i--)
        {
            bool any = false;
            foreach (EnemyAI e in Packs[i]) if (e && !e.IsDead) { any = true; break; }
            if (!any) Packs.RemoveAt(i);
        }
    }
}
