using System.Collections.Generic;
using UnityEngine;

// The comic-book look, in two parts:
//   ComicLook  swaps every ordinary (Standard, opaque) material to the Azazel/Toon shader as objects appear.
//   InkEffect  sits on a camera and draws thin colored outlines, a color push and a soft glow over the picture.
// Turn the whole thing on or off in SETTINGS > COMIC LOOK.
// It is OFF unless the player turns it on: the game shows every model the way it was sculpted and painted (plain smooth
// light on the model's own texture, no dots, no ink lines, no outline). Figures() below does the same for heroes and enemies.
public class ComicLook : MonoBehaviour
{
    public static bool Enabled
    {
        get => PlayerPrefs.GetInt("comicLook2", 0) == 1;
        set
        {
            PlayerPrefs.SetInt("comicLook2", value ? 1 : 0);
            foreach (Material m in figures) if (m) SetFigure(m);
            foreach (var kv in walls) if (kv.Key) SetWall(kv.Key, kv.Value);
            if (instance) instance.Apply();
        }
    }

    static ComicLook instance;
    static Shader toon, standard, figureToon, figureClean;
    static readonly HashSet<Material> figures = new HashSet<Material>();
    const float FigureLift = 0.2f;

    // Building walls: which pattern each of the building kit's materials gets, and how many metres one tile of it covers.
    static readonly Dictionary<Material, string> walls = new Dictionary<Material, string>();
    static Shader wallShader;
    static readonly Dictionary<string, Texture2D> wallTex = new Dictionary<string, Texture2D>();

    static string WallKind(string material)
    {
        switch (material)
        {
            case "Bricks": return "brick";
            case "Main": case "Light": case "White": return "stucco";
            case "Dark": return "concrete";
            case "Wood": case "DarkWood": case "DarkBrown": return "siding";
            default: return null;                                   // glass, windows, roof tiles: left plain
        }
    }

    public static void Walls(GameObject[] buildings)
    {
        if (buildings == null) return;
        foreach (GameObject b in buildings)
        {
            if (!b) continue;
            foreach (Renderer r in b.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials)
                {
                    if (!m || walls.ContainsKey(m)) continue;
                    string kind = WallKind(m.name.Replace(" (Instance)", ""));
                    if (kind == null || m.mainTexture) continue;
                    walls[m] = kind;
                    SetWall(m, kind);
                }
        }
    }

    static void SetWall(Material m, string kind)
    {
        if (!standard) standard = Shader.Find("Standard");
        if (!wallShader) wallShader = Resources.Load<Shader>("Shaders/AzazelWall");
        if (!wallTex.TryGetValue(kind, out Texture2D tex)) wallTex[kind] = tex = Resources.Load<Texture2D>("Walls/wall_" + kind);
        Color c = m.HasProperty("_Color") ? m.color : Color.white;
        if (Enabled || !wallShader || !wallShader.isSupported || !tex) { if (standard) m.shader = standard; m.color = c; return; }
        m.shader = wallShader;
        m.color = c;
        m.SetTexture("_DetailTex", tex);
        m.SetFloat("_Tile", kind == "brick" ? 4.5f : kind == "concrete" ? 7f : kind == "siding" ? 5f : 6f);
        m.SetFloat("_Strength", kind == "stucco" ? 1f : 0.85f);
    }

    // A sculpted figure's material (hero, enemy, boss): the clean painted look, or the comic figure shader when the comic look is on.
    public static void Figure(Material m)
    {
        if (!m) return;
        figures.Add(m);
        SetFigure(m);
    }

    static void SetFigure(Material m)
    {
        if (!figureToon) figureToon = Resources.Load<Shader>("Shaders/AzazelToonCharacter");
        if (!standard) standard = Shader.Find("Standard");
        Texture tex = m.HasProperty("_MainTex") ? m.mainTexture : null;
        if (!figureClean) figureClean = Resources.Load<Shader>("Shaders/AzazelFigure");
        if (Enabled && figureToon && figureToon.isSupported) m.shader = figureToon;
        else if (figureClean && figureClean.isSupported)
        {
            // Both sides of every surface are drawn: the sculpted models have inward-facing faces and hairline gaps.
            m.shader = figureClean;
            m.SetFloat("_Lift", FigureLift);
            m.SetFloat("_Glossiness", 0.1f);
            m.renderQueue = -1;
        }
        else if (standard)
        {
            m.shader = standard;
            m.SetFloat("_Mode", 0f);
            m.SetFloat("_Glossiness", 0.1f);
            m.SetFloat("_Metallic", 0f);
            m.SetColor("_EmissionColor", Color.black);
            m.DisableKeyword("_EMISSION");
            m.renderQueue = -1;
        }
        if (tex) m.mainTexture = tex;
        if (m.HasProperty("_Color")) m.color = Color.white;
    }
    readonly Dictionary<Material, Shader> swapped = new Dictionary<Material, Shader>();
    readonly HashSet<int> seen = new HashSet<int>();
    float nextScan;

    public static void Init()
    {
        if (instance) return;
        toon = Resources.Load<Shader>("Shaders/AzazelToon");
        standard = Shader.Find("Standard");
        if (!toon) Debug.LogWarning("[Azazel] Toon shader not found (Assets/Resources/Shaders/AzazelToon.shader). Comic look is off.");
        else if (!toon.isSupported) Debug.LogWarning("[Azazel] Toon shader failed to compile on this machine. Comic look is off.");
        instance = new GameObject("Comic Look").AddComponent<ComicLook>();
    }

    static bool ToonReady => toon && toon.isSupported && standard;

    void Apply()
    {
        if (!Enabled) Revert();
        seen.Clear();
        nextScan = 0f;
    }

    void LateUpdate()
    {
        if (!Enabled || !ToonReady || Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + 0.5f;

        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            int id = r.GetInstanceID();
            if (seen.Contains(id)) continue;
            foreach (Material m in r.sharedMaterials)
            {
                if (!m || m.shader != standard) continue;
                if (m.renderQueue >= 2450 || (m.HasProperty("_Mode") && m.GetFloat("_Mode") > 0.5f)) continue;   // see-through materials stay as they are
                if (!m.IsKeywordEnabled("_EMISSION")) m.SetColor("_EmissionColor", Color.black);
                swapped[m] = m.shader;
                m.shader = toon;
            }
            seen.Add(id);
        }
        if (seen.Count > 20000) seen.Clear();
    }

    void Revert()
    {
        foreach (var kv in swapped) if (kv.Key) kv.Key.shader = kv.Value;
        swapped.Clear();
    }

    void OnDestroy() => Revert();          // leave the project's materials as they were
    void OnApplicationQuit() => Revert();
}

[RequireComponent(typeof(Camera))]
public class InkEffect : MonoBehaviour
{
    [Header("Ink lines")]
    public Color inkColor = new Color(0.035f, 0.03f, 0.05f);   // near-black ink
    [Range(0.5f, 3f)] public float thickness = 1.1f;
    [Range(0.001f, 0.1f)] public float depthSensitivity = 0.014f;
    [Range(0.1f, 2f)] public float normalSensitivity = 0.55f;
    [Range(0f, 1f)] public float inkStrength = 0.9f;
    public bool fadeWithFog = true;

    [Header("Drawing")]
    [Range(0f, 1f)] public float hatching = 0f;
    [Range(0f, 1f)] public float halftone = 0f;             // Ben-Day print: the picture rebuilt from colored dots
    [Range(3f, 14f)] public float dotSize = 5.5f;
    [Range(0f, 3f)] public float misprint = 0.3f;             // red/blue slip toward the screen edges
    [Range(0.5f, 2f)] public float saturation = 1.18f;
    [Range(0.8f, 1.5f)] public float contrast = 1f;
    [Range(0f, 2f)] public float vignette = 0.2f;

    [Header("Glow")]
    public bool glow = true;
    [Range(0.5f, 4f)] public float glowThreshold = 1.35f;
    [Range(0f, 2f)] public float glowIntensity = 0.35f;

    // How far the stage's own light pulls the picture down: a night street keeps the player's full brightness, a desert at noon
    // is held back so sand and sky do not burn out to white. Set when a stage's lighting is built.
    public static float StageExposure = 1f;

    public static void FitExposure(float sunIntensity, Color ambient) =>
        StageExposure = Mathf.Clamp(1.25f - 0.45f * (sunIntensity + ambient.grayscale - 0.7f), 0.62f, 1f);

    // Overall picture brightness, set in SETTINGS > BRIGHTNESS.
    public static float Brightness
    {
        get => PlayerPrefs.GetFloat("brightness", 1.4f);
        set => PlayerPrefs.SetFloat("brightness", value);
    }

    // Optional "on twos" movement: poses update this many times a second, like hand-drawn animation.
    // Off by default (0 = smooth, natural movement), which is what the game uses.
    public static float AnimationFps => 0f;

    Material mat;
    Camera cam;

    void OnEnable()
    {
        cam = GetComponent<Camera>();
        cam.depthTextureMode |= DepthTextureMode.DepthNormals;
        if (!mat)
        {
            Shader s = Resources.Load<Shader>("Shaders/AzazelInk");
            if (s && s.isSupported) mat = new Material(s) { hideFlags = HideFlags.HideAndDontSave };
            else Debug.LogWarning("[Azazel] Ink shader missing or failed to compile. Outlines are off.");
        }
    }

    void OnDestroy() { if (mat) Destroy(mat); }

    // Runs before see-through things (floating text, faded buildings, danger marks), so those stay clean on top.
    [ImageEffectOpaque]
    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (!mat) { Graphics.Blit(src, dst); return; }

        // With the comic look off this pass only sets the picture's brightness and the glow of bright lights:
        // no lines, no hatching, no dots, no color push.
        bool comic = ComicLook.Enabled;
        mat.SetColor("_InkColor", inkColor);
        mat.SetFloat("_Thickness", thickness * Mathf.Max(1f, src.height / 1080f));
        mat.SetFloat("_DepthSens", depthSensitivity);
        mat.SetFloat("_NormalSens", normalSensitivity);
        mat.SetFloat("_InkStrength", comic ? inkStrength : 0f);
        bool fog = fadeWithFog && RenderSettings.fog;
        mat.SetFloat("_FadeStart", fog ? RenderSettings.fogStartDistance + (RenderSettings.fogEndDistance - RenderSettings.fogStartDistance) * 0.45f : 1e6f);
        mat.SetFloat("_FadeEnd", fog ? RenderSettings.fogEndDistance : 2e6f);
        mat.SetFloat("_Hatch", comic ? hatching : 0f);
        mat.SetFloat("_Halftone", comic ? halftone : 0f);
        mat.SetFloat("_DotSize", dotSize * Mathf.Max(1f, src.height / 1080f));
        mat.SetFloat("_Misprint", comic ? misprint : 0f);
        mat.SetFloat("_Saturation", comic ? saturation : 1f);
        mat.SetFloat("_Contrast", comic ? contrast : 1f);
        mat.SetFloat("_Vignette", comic ? vignette : 0f);
        mat.SetFloat("_Exposure", Brightness * StageExposure);

        if (!glow || glowIntensity <= 0f)
        {
            Graphics.Blit(src, dst, mat, 0);
            return;
        }

        RenderTexture inked = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
        Graphics.Blit(src, inked, mat, 0);

        int w = Mathf.Max(src.width / 4, 8), h = Mathf.Max(src.height / 4, 8);
        RenderTexture a = RenderTexture.GetTemporary(w, h, 0, src.format);
        RenderTexture b = RenderTexture.GetTemporary(w, h, 0, src.format);
        a.filterMode = b.filterMode = FilterMode.Bilinear;
        mat.SetFloat("_BloomThreshold", glowThreshold);
        Graphics.Blit(inked, a, mat, 1);
        for (int i = 0; i < 3; i++)
        {
            mat.SetFloat("_BlurStep", 0.5f + i);
            Graphics.Blit(a, b, mat, 2);
            RenderTexture t = a; a = b; b = t;
        }
        mat.SetTexture("_BloomTex", a);
        mat.SetFloat("_BloomIntensity", glowIntensity);
        Graphics.Blit(inked, dst, mat, 3);

        RenderTexture.ReleaseTemporary(a);
        RenderTexture.ReleaseTemporary(b);
        RenderTexture.ReleaseTemporary(inked);
    }
}
