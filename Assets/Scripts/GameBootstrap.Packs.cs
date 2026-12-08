using System.Collections.Generic;
using UnityEngine;

// Packs of the possessed waiting all over the stage, so no part of it is empty. They stand about, idle, until the hero
// comes within sight; then the whole pack comes at once. The cracks still send more after him as before.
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
            for (int k = 0; k < size; k++)
            {
                Vector3 p = c + Quaternion.Euler(0f, k * (360f / size) + Random.Range(-20f, 20f), 0f) * Vector3.forward * Random.Range(1.2f, 3.2f);
                if (!grid.Walkable(p)) p = c;
                EnemyAI e = spawner.SpawnDormant(GroundHeight.At(p, 1f), step >= 1 && k == 0 && Random.value < 0.2f);
                if (!e) continue;
                e.wakeRadius = PackWake;
                foreach (Animator a in e.GetComponentsInChildren<Animator>()) a.cullingMode = AnimatorCullingMode.CullCompletely;
                pack.Add(e);
            }
            if (pack.Count > 0) Packs.Add(pack);
        }
    }

    // One of a pack wakes: the rest come with it.
    void UpdatePacks()
    {
        for (int i = Packs.Count - 1; i >= 0; i--)
        {
            List<EnemyAI> pack = Packs[i];
            bool any = false, awake = false;
            foreach (EnemyAI e in pack) if (e && !e.IsDead) { any = true; if (!e.dormant) awake = true; }
            if (!any) { Packs.RemoveAt(i); continue; }
            if (awake) { foreach (EnemyAI e in pack) if (e && !e.IsDead) e.dormant = false; Packs.RemoveAt(i); }
        }
    }
}
