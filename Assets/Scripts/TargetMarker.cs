using UnityEngine;

// Shows which enemy the mouse is pointing at: a red ring turning on the ground under it, and the enemy itself turned red
// (its drawn outline in the comic look, its whole figure in the clean look).
// That enemy is the one a click attacks (see PlayerController): left click goes for it, right click sends the skill at it.
public class TargetMarker : MonoBehaviour
{
    static TargetMarker instance;
    static readonly int OutlineColor = Shader.PropertyToID("_OutlineColor"), OutlineWidth = Shader.PropertyToID("_OutlineWidth");
    static readonly Color Mark = new Color(1f, 0.16f, 0.1f);
    static readonly int Tint = Shader.PropertyToID("_Color"), Lift = Shader.PropertyToID("_Lift");

    EnemyAI target;
    Renderer[] marked;
    MaterialPropertyBlock block;
    FxQuad ring, glow;

    public static EnemyAI Target => instance ? instance.target : null;

    public static void Show(EnemyAI enemy)
    {
        if (!instance)
        {
            if (!enemy) return;
            instance = new GameObject("Target Marker").AddComponent<TargetMarker>();
            instance.block = new MaterialPropertyBlock();
        }
        instance.Set(enemy);
    }

    void Set(EnemyAI enemy)
    {
        if (enemy && enemy.IsDead) enemy = null;
        if (enemy == target) return;
        Clear();
        target = enemy;
        if (!target) return;

        marked = target.GetComponentsInChildren<Renderer>();
        AddHalo();
        block.SetColor(OutlineColor, Mark);
        block.SetFloat(OutlineWidth, 3.2f);
        if (!ComicLook.Enabled)
        {
            // The clean look has no drawn outline to turn red: the enemy itself is lit red instead.
            block.SetColor(Tint, new Color(1f, 0.62f, 0.56f));
            block.SetFloat(Lift, 0.5f);
        }
        foreach (Renderer r in marked) if (r && !(r is ParticleSystemRenderer) && !(r is LineRenderer)) r.SetPropertyBlock(block);

        CharacterController body = target.GetComponent<CharacterController>();
        float size = Mathf.Clamp((body ? body.radius : 0.5f) * target.transform.lossyScale.x * 4.4f, 1.7f, 6f);
        ring = Fx.Quad(Fx.RingTex, true, Vector3.zero, Quaternion.identity, Vector2.one * size, Vector2.one * size, Mark, 0f, transform);
        ring.spin = 110f;
        ring.pulse = 0.35f;
        ring.pulseSpeed = 5f;
        glow = Fx.Quad(Fx.DiscTex, true, Vector3.zero, Quaternion.identity, Vector2.one * size * 0.9f, Vector2.one * size * 0.9f, new Color(Mark.r, Mark.g, Mark.b, 0.28f), 0f, transform);
        Follow();
    }

    // The halo: two see-through red shells around the figure, a tight bright one and a wide faint one.
    static Material[] halo;
    readonly System.Collections.Generic.Dictionary<Renderer, Material[]> before = new System.Collections.Generic.Dictionary<Renderer, Material[]>();

    void AddHalo()
    {
        if (halo == null)
        {
            Shader sh = Resources.Load<Shader>("Shaders/AzazelHalo");
            if (!sh || !sh.isSupported) { halo = new Material[0]; }
            else
            {
                halo = new[] { new Material(sh), new Material(sh) };
                halo[0].SetColor("_HaloColor", new Color(1f, 0.22f, 0.12f, 0.34f)); halo[0].SetFloat("_HaloWidth", 0.05f);
                halo[1].SetColor("_HaloColor", new Color(1f, 0.16f, 0.1f, 0.16f)); halo[1].SetFloat("_HaloWidth", 0.13f);
            }
        }
        if (halo.Length == 0) return;
        foreach (Renderer r in marked)
        {
            if (!r || !(r is SkinnedMeshRenderer || r is MeshRenderer) || r.GetComponent<TextMesh>()) continue;
            Material[] mats = r.sharedMaterials;
            if (mats.Length == 0 || mats.Length > 2) continue;
            before[r] = mats;
            var with = new Material[mats.Length + halo.Length];
            mats.CopyTo(with, 0);
            halo.CopyTo(with, mats.Length);
            r.sharedMaterials = with;
        }
    }

    void Clear()
    {
        foreach (var kv in before) if (kv.Key) kv.Key.sharedMaterials = kv.Value;
        before.Clear();
        if (marked != null) foreach (Renderer r in marked) if (r) r.SetPropertyBlock(null);
        marked = null;
        if (ring) Destroy(ring.gameObject);
        if (glow) Destroy(glow.gameObject);
        target = null;
    }

    void Follow()
    {
        Vector3 p = target.transform.position;
        transform.position = new Vector3(p.x, Mathf.Max(0.17f, p.y - 0.9f), p.z);
    }

    void LateUpdate()
    {
        if (!target || target.IsDead) { Clear(); return; }
        Follow();
    }
}
