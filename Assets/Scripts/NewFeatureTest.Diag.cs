#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEngine;

public partial class NewFeatureTest
{
    // Why a painted NPC crumples: its skinning and its joints, before and while a clip plays, beside the hero's.
    IEnumerator DiagPart()
    {
        boot.TestStart(1, 0);
        yield return Frames(5);
        boot.TestQuiet();
        Transform h = boot.PlayerTransform;
        EnemySpawner sp = FindFirstObjectByType<EnemySpawner>();
        EnemyAI e = sp.SpawnKind(h.position + h.forward * 3f, EnemyKind.Spitter, false, true);
        e.speed = 0f;
        e.GetComponent<Health>().SetMax(100000f);
        yield return null;
        Dump("cult t0", e.transform);
        Dump("hero t0", h);
        CharacterAnimator ca = e.GetComponent<CharacterAnimator>();
        if (ca) foreach (AnimationClip c in ca.clips) if (c) Note($"  clip {c.name} len {c.length:0.00} sculpt {(AnimLibrary.Get(c.name.Substring(c.name.LastIndexOf('|') + 1), true) == c)} curves? legacy {c.legacy}");
        yield return new WaitForSeconds(1.2f);
        Dump("cult t1", e.transform);
        Dump("hero t1", h);
    }

    void Dump(string tag, Transform root)
    {
        SkinnedMeshRenderer[] rs = root.GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach (SkinnedMeshRenderer r in rs.Take(2))
        {
            int nulls = r.bones.Count(b => !b);
            Note($"{tag}: SMR {r.name} bones {r.bones.Length} nulls {nulls} root {(r.rootBone ? r.rootBone.name : "-")} bounds {r.bounds.size} quality {r.quality} mesh {r.sharedMesh.name} bindposes {r.sharedMesh.bindposes.Length} lossy {r.transform.lossyScale}");
        }
        foreach (string n in new[] { "Armature", "root", "pelvis", "spine_01", "spine_03", "clavicle_l", "upperarm_l", "lowerarm_l", "thigh_l", "calf_l", "head" })
        {
            Transform t = Find(root, n);
            if (t) Note($"   {n,-11} lp {t.localPosition.ToString("F3")} le {t.localEulerAngles.ToString("F1")} ls {t.localScale.ToString("F2")} wp {t.position.ToString("F2")}");
            else Note($"   {n} missing");
        }
    }

    static Transform Find(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t) { Transform f = Find(c, n); if (f) return f; }
        return null;
    }
}
#endif
