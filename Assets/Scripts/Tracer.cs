using System.Collections;
using UnityEngine;

// Short-lived line for gunshots and drone zaps.
public static class Tracer
{
    static Material material;

    public static void Draw(MonoBehaviour host, Vector3 from, Vector3 to, Color color, float width = 0.06f, float duration = 0.07f)
    {
        if (!material) material = Fx.Mat(Fx.DiscTex, true, 1.8f);
        GameObject go = new GameObject("Tracer");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = material;
        lr.textureMode = LineTextureMode.Stretch;
        lr.startColor = new Color(color.r, color.g, color.b, color.a * 0.15f);   // thin and faint at the gun
        lr.endColor = color;                                                     // full where it strikes
        lr.startWidth = width * 0.6f;
        lr.endWidth = width * 1.4f;
        lr.numCapVertices = 2;
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Object.Destroy(go, duration);
    }

    public static EnemyAI Nearest(Vector3 from, float range)
    {
        EnemyAI best = null;
        float bestDist = range * range;
        foreach (EnemyAI e in EnemyAI.All)
        {
            if (!e || e.IsDead) continue;
            float d = (e.transform.position - from).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = e; }
        }
        return best;
    }
}
