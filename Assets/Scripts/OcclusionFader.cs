using System.Collections.Generic;
using UnityEngine;

// On the game camera: every frame, finds what stands between the camera and the hero and fades it.
// Three ways of finding it, so nothing is missed:
//  1. a sphere cast against colliders (exact, for buildings and cars);
//  2. the bounds of every Fadeable (for things that have no collider);
//  3. twice a second, a sweep over the scenery for tall objects in the way that were never marked as Fadeable:
//     they become Fadeable on the spot.
public class OcclusionFader : MonoBehaviour
{
    public Transform target;
    public float radius = 0.7f;
    readonly RaycastHit[] hits = new RaycastHit[64];
    const float Back = 45f;
    const float MinHeight = 1.5f;      // lower things cannot hide the hero
    float nextSweep, sweepMs;

    static readonly Vector3[] Points = { Vector3.up * 0.3f, Vector3.up * 1.0f, Vector3.up * 1.8f };   // feet, chest, head

    void LateUpdate()
    {
        if (!target) return;
        Vector3 from = transform.position;
        foreach (Vector3 p in Points)
        {
            Vector3 to = target.position + p;
            Vector3 dir = to - from;
            float dist = dir.magnitude - radius;
            if (dist <= 0f) continue;
            // Start well behind the camera: a tall building the camera itself is standing inside would otherwise be missed.
            Vector3 d = dir.normalized;
            int n = Physics.SphereCastNonAlloc(from - d * Back, radius, d, hits, dist + Back, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider col = hits[i].collider;
                Fadeable f = col.GetComponentInParent<Fadeable>();
                if (!f && col.bounds.size.y >= MinHeight && !IsCharacter(col.transform)) f = col.gameObject.AddComponent<Fadeable>();
                if (f) f.MarkHiding();
            }
        }

        // Things without a collider: test the line of sight to the hero's chest against each Fadeable's bounds.
        Vector3 chest = target.position + Vector3.up;
        Vector3 line = chest - from;
        float length = line.magnitude;
        if (length < 0.01f) return;
        Ray ray = new Ray(from, line / length);
        foreach (Fadeable f in Fadeable.All)
            if (f && f.isActiveAndEnabled && Blocks(f.WorldBounds, ray, length)) f.MarkHiding();

        if (Time.unscaledTime >= nextSweep)
        {
            nextSweep = Time.unscaledTime + 1f;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (!System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "../GripTest/no_sweep.txt"))) Sweep(ray, length);
            sweepMs = (float)sw.Elapsed.TotalMilliseconds;
#if UNITY_EDITOR
            DebugDump(ray, length);
#endif
        }
    }

#if UNITY_EDITOR
    // Development aid: when GripTest/fade_debug_on.txt exists, writes what the fader sees twice a second.
    void DebugDump(Ray ray, float length)
    {
        string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../GripTest"));
        if (!System.IO.File.Exists(System.IO.Path.Combine(dir, "fade_debug_on.txt"))) return;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("t " + Time.unscaledTime.ToString("F1") + " cam " + transform.position.ToString("F1") + " hero " + target.position.ToString("F1") + " len " + length.ToString("F1") + " fadeables " + Fadeable.All.Count + " camera " + name + " ortho " + GetComponent<Camera>().orthographic);
        PlayerController pc = target.GetComponent<PlayerController>();
        sb.AppendLine("sweepMs " + sweepMs.ToString("F1") + " dt " + Time.unscaledDeltaTime.ToString("F3") + " renderers " + FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length + " lights " + FindObjectsByType<Light>(FindObjectsSortMode.None).Length + " cams " + Camera.allCamerasCount + " screen " + Screen.width + "x" + Screen.height);
        sb.AppendLine("fps " + (1f / Mathf.Max(Time.smoothDeltaTime, 0.0001f)).ToString("F0") + " frame " + Time.frameCount + (pc ? " player: " + pc.DebugState : ""));
        Vector3 d = ray.direction;
        int n = Physics.SphereCastNonAlloc(ray.origin - d * Back, radius, d, hits, length - radius + Back, ~0, QueryTriggerInteraction.Ignore);
        sb.AppendLine("cast hits " + n);
        for (int i = 0; i < n; i++)
        {
            Fadeable f = hits[i].collider.GetComponentInParent<Fadeable>();
            sb.AppendLine("  hit " + hits[i].collider.name + " size " + hits[i].collider.bounds.size.ToString("F1") + " fadeable " + (f ? f.name + " alpha " + f.Alpha.ToString("F2") : "none"));
        }
        foreach (Fadeable f in Fadeable.All)
        {
            if (!f) continue;
            Bounds b = f.WorldBounds;
            bool hit = b.IntersectRay(ray, out float dist);
            if (hit && dist < length) sb.AppendLine("  bounds-in-line " + f.name + " c " + b.center.ToString("F1") + " size " + b.size.ToString("F1") + " dist " + dist.ToString("F1") + " blocks " + Blocks(b, ray, length) + " alpha " + f.Alpha.ToString("F2") + " containsHero " + b.Contains(target.position + Vector3.up));
        }
        System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "fade_debug.txt"), sb.ToString());
    }
#endif

    bool Blocks(Bounds b, Ray ray, float length)
    {
        if (b.size.y < MinHeight) return false;
        b.Expand(radius);
        if (b.Contains(target.position + Vector3.up)) return false;   // the hero is inside it (a doorway, a canopy): leave it alone
        return b.IntersectRay(ray, out float d) && d < length - radius;
    }

    // Scenery that hides the hero but was never set up to fade.
    void Sweep(Ray ray, float length)
    {
        foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !Blocks(r.bounds, ray, length)) continue;
            Bounds b = r.bounds;
            if (b.size.x > 120f || b.size.z > 120f) continue;                       // the ground, the sky, the stage walls
            if (r.GetComponentInParent<Fadeable>() || IsCharacter(r.transform)) continue;
            // Fade the whole object the part belongs to: climb while the parent is still one small thing, not a container.
            Transform t = r.transform;
            while (t.parent && !t.parent.GetComponent<GameBootstrap>() && !t.parent.GetComponent<Camera>()
                   && t.parent.GetComponentsInChildren<Renderer>().Length <= 24)
                t = t.parent;
            if (t.GetComponentInChildren<Fadeable>() || IsCharacter(t)) t = r.transform;
            t.gameObject.AddComponent<Fadeable>().MarkHiding();
        }
    }

    static bool IsCharacter(Transform t) =>
        t.GetComponentInParent<CharacterController>() || t.GetComponentInParent<Health>() || t.GetComponentInParent<Animator>()
        || t.GetComponentInParent<LootDrop>() || t.GetComponentInParent<Canvas>();
}
