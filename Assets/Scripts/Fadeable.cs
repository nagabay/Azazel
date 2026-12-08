using System.Collections.Generic;
using UnityEngine;

// A building, car or lamp that turns see-through while it hides the hero from the camera (Diablo-style).
// OcclusionFader calls MarkHiding() every frame the object is in the way; when it stops, it fades back.
public class Fadeable : MonoBehaviour
{
    public const float HiddenAlpha = 0.24f;
    const float FadeSpeed = 4f;   // alpha per second

    public readonly List<Renderer> extra = new List<Renderer>();   // renderers that aren't children (e.g. lamp head)

    Renderer[] renderers;
    Material[][] originals;
    Material[][] faded;
    UnityEngine.Rendering.ShadowCastingMode[] shadowModes;
    float alpha = 1f;

    public float Alpha => alpha;
    // Counted in frames, not seconds: at a low frame rate a short timer ran out before the next frame even started,
    // and the object never faded at all.
    public void MarkHiding() => hidingFrame = Time.frameCount;
    int hidingFrame = -100;

    // Every Fadeable in the scene, and the box around all of its parts (used to find the ones that have no collider).
    public static readonly List<Fadeable> All = new List<Fadeable>();
    Bounds worldBounds;
    float boundsUntil = -1f;

    public Bounds WorldBounds
    {
        get
        {
            if (Time.unscaledTime < boundsUntil) return worldBounds;
            boundsUntil = Time.unscaledTime + 2f;
            bool any = false;
            worldBounds = new Bounds(transform.position, Vector3.zero);
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!any) { worldBounds = r.bounds; any = true; }
                else worldBounds.Encapsulate(r.bounds);
            }
            return worldBounds;
        }
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update()
    {
        float target = Time.frameCount - hidingFrame <= 2 ? HiddenAlpha : 1f;
        if (Mathf.Approximately(alpha, target)) return;

        if (faded == null) MakeFadeMaterials();
        alpha = Mathf.MoveTowards(alpha, target, FadeSpeed * Mathf.Min(Time.unscaledDeltaTime, 0.1f));

        if (alpha >= 1f)
        {
            Restore();
            return;
        }
        foreach (Material[] set in faded)
            foreach (Material m in set)
            {
                if (m.HasProperty("_Fade")) { m.SetFloat("_Fade", alpha); continue; }
                Color c = m.color;
                c.a = alpha;
                m.color = c;
            }
    }

    void MakeFadeMaterials()
    {
        var list = new List<Renderer>(GetComponentsInChildren<Renderer>());
        foreach (Renderer r in extra) if (r && !list.Contains(r)) list.Add(r);
        renderers = list.ToArray();
        originals = new Material[renderers.Length][];
        faded = new Material[renderers.Length][];
        shadowModes = new UnityEngine.Rendering.ShadowCastingMode[renderers.Length];

        for (int i = 0; i < renderers.Length; i++)
        {
            originals[i] = renderers[i].sharedMaterials;
            faded[i] = new Material[originals[i].Length];
            for (int j = 0; j < originals[i].Length; j++)
                faded[i][j] = ToFade(originals[i][j]);
            renderers[i].sharedMaterials = faded[i];
            shadowModes[i] = renderers[i].shadowCastingMode;
            // A see-through surface throws a speckled shadow, so while it is see-through it throws none. The comic look's
            // punched surface is solid to the renderer and keeps its shadow.
            renderers[i].shadowCastingMode = ComicLook.Enabled ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    static Shader holes;

    // A transparent copy of the material, using the Standard shader's Fade mode.
    static Material ToFade(Material src)
    {
        Material m;
        // First choice: the toon surface punched with round holes. It stays an ordinary solid surface for the renderer,
        // so it works with every camera setting; the old see-through Standard copy is only the fallback.
        // That is the comic look's way. Without it the object simply turns half see-through.
        if (!holes) holes = Resources.Load<Shader>("Shaders/AzazelToonFade");
        if (ComicLook.Enabled && holes && holes.isSupported)
        {
            m = new Material(holes);
            if (src)
            {
                if (src.HasProperty("_MainTex")) m.mainTexture = src.mainTexture;
                if (src.HasProperty("_Color")) m.color = src.color;
                if (src.HasProperty("_EmissionColor") && src.IsKeywordEnabled("_EMISSION")) m.SetColor("_EmissionColor", src.GetColor("_EmissionColor"));
            }
            m.SetFloat("_Fade", 1f);
            return m;
        }
        if (src && src.shader && src.shader.name == "Standard")
        {
            m = new Material(src);
        }
        else
        {
            m = new Material(Shader.Find("Standard"));
            if (src)
            {
                if (src.HasProperty("_MainTex")) m.mainTexture = src.mainTexture;
                if (src.HasProperty("_Color")) m.color = src.color;
                else if (src.HasProperty("_BaseColor")) m.color = src.GetColor("_BaseColor");
            }
        }
        m.SetFloat("_Mode", 2f);
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_ALPHABLEND_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        // See-through things are drawn after the picture's brightness is set, so they bring their own.
        if (m.HasProperty("_Color"))
        {
            float lift = InkEffect.Brightness * InkEffect.StageExposure;
            Color c = m.color;
            m.color = new Color(c.r * lift, c.g * lift, c.b * lift, c.a);
        }
        m.SetOverrideTag("RenderType", "Transparent");   // no ink lines on a see-through building, so the hero behind it stays clear
        return m;
    }

    void Restore()
    {
        alpha = 1f;
        if (faded == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i])
            {
                renderers[i].sharedMaterials = originals[i];
                if (!ComicLook.Enabled && shadowModes != null) renderers[i].shadowCastingMode = shadowModes[i];
            }
            foreach (Material m in faded[i]) if (m) Destroy(m);
        }
        faded = null;
        originals = null;
        renderers = null;
        shadowModes = null;
    }

    void OnDestroy() => Restore();
}
