using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Motion and generated art for the menus: button hover, rising embers, the spinning rift ring,
// the floating hero, glows and the faint grid behind the screens. All of it runs on unscaled time,
// so it keeps moving while the game is paused under a menu.
public static class UIFx
{
    static Texture2D radial, grid, ring, ringInner;

    // Soft round glow (white center fading to clear). Tint it with RawImage.color.
    public static Texture2D Radial => radial ? radial : (radial = MakeRadial());
    public static Texture2D Grid => grid ? grid : (grid = MakeGrid());
    public static Texture2D RiftRing => ring ? ring : (ring = MakeRing(false));
    public static Texture2D RiftRingInner => ringInner ? ringInner : (ringInner = MakeRing(true));

    public static RawImage Glow(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        RawImage g = UIKit.Picture(parent, Radial, anchor, pos, size);
        g.color = color;
        return g;
    }

    // The menu background layers: colored glows, a faint grid and rising embers.
    public static void Backdrop(RectTransform root)
    {
        Glow(root, new Vector2(0.5f, 0.38f), Vector2.zero, new Vector2(2000f, 1300f), new Color(1f, 0.28f, 0.08f, 0.24f));
        Glow(root, new Vector2(0.18f, 0.75f), Vector2.zero, new Vector2(1100f, 900f), new Color(0.54f, 0.17f, 0.89f, 0.14f));
        Glow(root, new Vector2(0.82f, 0.78f), Vector2.zero, new Vector2(1100f, 900f), new Color(0f, 0.88f, 1f, 0.09f));

        RawImage g = UIKit.Picture(root, Grid, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        RectTransform rt = g.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        g.uvRect = new Rect(0f, 0f, 1920f / 48f, 1080f / 48f);
        g.color = new Color(1f, 1f, 1f, 0.025f);

        RectTransform embers = UIKit.Stretch(root, "Embers", Color.clear);
        embers.gameObject.AddComponent<EmberField>();
    }

    static Texture2D MakeRadial()
    {
        const int S = 128;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = Mathf.Pow(1f - d, 2.2f);
                px[y * S + x] = new Color(1f, 1f, 1f, a);
            }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    static Texture2D MakeGrid()
    {
        const int S = 48;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
                px[y * S + x] = x == 0 || y == 0 ? Color.white : Color.clear;
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    // A ring of rune marks, drawn once in code. The inner version is a dashed ring.
    static Texture2D MakeRing(bool inner)
    {
        const int S = 512;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[S * S];
        var rnd = new System.Random(inner ? 11 : 5);
        var runes = new List<Vector2>();   // (angle, length) of rune strokes
        for (int i = 0; i < 48; i++) runes.Add(new Vector2((float)(i / 48.0 * Mathf.PI * 2 + rnd.NextDouble() * 0.05), (float)(0.4 + rnd.NextDouble() * 0.6)));

        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                if (ang < 0f) ang += Mathf.PI * 2f;
                float a = 0f;
                if (!inner)
                {
                    a = Mathf.Max(a, Band(r, 0.955f, 0.012f));                 // outer thin ring
                    a = Mathf.Max(a, Band(r, 0.90f, 0.022f));                  // main ring
                    a = Mathf.Max(a, Band(r, 0.74f, 0.008f) * 0.7f);           // inner hairline
                    // Rune strokes in the band between the rings.
                    float sector = ang / (Mathf.PI * 2f) * 48f;
                    int k = Mathf.FloorToInt(sector);
                    float f = sector - k;
                    Vector2 rune = runes[Mathf.Clamp(k, 0, 47)];
                    if (r > 0.77f && r < 0.77f + 0.1f * rune.y && f > 0.38f && f < 0.62f) a = Mathf.Max(a, 0.9f);
                    if (Mathf.Abs(r - 0.83f) < 0.006f && f > 0.2f && f < 0.8f && k % 3 == 0) a = Mathf.Max(a, 0.8f);
                }
                else
                {
                    float dash = Mathf.Repeat(ang / (Mathf.PI * 2f) * 64f, 1f) < 0.55f ? 1f : 0f;
                    a = Mathf.Max(a, Band(r, 0.62f, 0.012f) * dash);
                    a = Mathf.Max(a, Band(r, 0.5f, 0.006f) * 0.6f);
                    // Three triangle points of a sigil.
                    for (int i = 0; i < 3; i++)
                    {
                        float pa = i * Mathf.PI * 2f / 3f + Mathf.PI / 2f;
                        Vector2 p0 = new Vector2(Mathf.Cos(pa), Mathf.Sin(pa)) * 0.5f;
                        Vector2 p1 = new Vector2(Mathf.Cos(pa + Mathf.PI * 2f / 3f), Mathf.Sin(pa + Mathf.PI * 2f / 3f)) * 0.5f;
                        a = Mathf.Max(a, Line(new Vector2(dx, dy), p0, p1, 0.006f) * 0.55f);
                    }
                }
                px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
        t.SetPixels(px);
        t.Apply(true);
        return t;
    }

    static float Band(float r, float center, float half) => Mathf.Clamp01(1f - Mathf.Abs(r - center) / half);

    static float Line(Vector2 p, Vector2 a, Vector2 b, float half)
    {
        Vector2 ab = b - a;
        float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        float d = Vector2.Distance(p, a + ab * k);
        return Mathf.Clamp01(1f - d / half);
    }
}

// Hover for PolyButton: slides 6px, ember border, warmer fill, and a light sweep across.
public class HoverFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    Image fill, line;
    bool primary, active, hovered;
    RectTransform rt, shine;
    Vector2 home;
    Color lineNormal, lineHover;
    float sweepT = 2f;

    public void Init(Image fillImage, Image outline, bool isPrimary, bool interactable)
    {
        fill = fillImage;
        line = outline;
        primary = isPrimary;
        active = interactable;
        rt = (RectTransform)transform;
        home = rt.anchoredPosition;
        lineNormal = outline.color;
        lineHover = primary ? new Color(1f, 0.76f, 0.55f) : UIKit.EmberBright;

        shine = UIKit.Stretch(rt, "Shine", new Color(1f, 1f, 1f, 0.08f));
        shine.GetComponent<Image>().raycastTarget = false;
        shine.anchorMin = new Vector2(0f, 0f);
        shine.anchorMax = new Vector2(0.3f, 1f);
        shine.gameObject.SetActive(false);
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (!active) return;
        hovered = true;
        sweepT = 0f;
        shine.gameObject.SetActive(true);
        if (!primary) UIKit.Style(fill, UIKit.HoverGradient);
        SoundFX.Play(SoundFX.Click, Camera.main ? Camera.main.transform.position : Vector3.zero, 0.25f);
    }

    public void OnPointerExit(PointerEventData e)
    {
        hovered = false;
        if (!primary) UIKit.Style(fill, UIKit.ObsidianGradient);
    }

    void Update()
    {
        if (!rt) return;
        float dt = Time.unscaledDeltaTime;
        Vector2 target = home + (hovered ? new Vector2(6f, 0f) : Vector2.zero);
        rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, target, 1f - Mathf.Exp(-18f * dt));
        line.color = Color.Lerp(line.color, hovered ? lineHover : lineNormal, 1f - Mathf.Exp(-14f * dt));

        if (sweepT < 1f)
        {
            sweepT += dt / 0.5f;
            float x = Mathf.Lerp(-0.3f, 1f, sweepT);
            shine.anchorMin = new Vector2(x, 0f);
            shine.anchorMax = new Vector2(x + 0.3f, 1f);
            shine.offsetMin = shine.offsetMax = Vector2.zero;
            if (sweepT >= 1f) shine.gameObject.SetActive(false);
        }
    }
}

// Embers drifting up across the screen.
public class EmberField : MonoBehaviour
{
    class Ember { public RectTransform rt; public Image img; public Vector2 pos, vel; public float life, max, sway, size; }
    readonly List<Ember> embers = new List<Ember>();
    RectTransform area;

    void Start()
    {
        area = (RectTransform)transform;
        for (int i = 0; i < 70; i++)
        {
            Ember e = new Ember();
            e.rt = UIKit.Panel(area, "Ember", new Vector2(0f, 0f), Vector2.zero, new Vector2(4f, 4f), UIKit.Ember);
            e.img = e.rt.GetComponent<Image>();
            e.img.raycastTarget = false;
            e.rt.localEulerAngles = new Vector3(0f, 0f, 45f);
            Respawn(e, true);
            embers.Add(e);
        }
    }

    void Respawn(Ember e, bool anywhere)
    {
        Vector2 size = area.rect.size;
        if (size.x < 10f) size = new Vector2(1920f, 1080f);
        e.pos = new Vector2(Random.Range(0f, size.x), anywhere ? Random.Range(0f, size.y) : Random.Range(-40f, 0f));
        e.vel = new Vector2(Random.Range(-12f, 12f), Random.Range(30f, 90f));
        e.max = Random.Range(5f, 11f);
        e.life = anywhere ? Random.Range(0f, e.max) : 0f;
        e.sway = Random.Range(0f, 10f);
        e.size = Random.Range(2.5f, 5.5f);
        e.rt.sizeDelta = Vector2.one * e.size;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;
        foreach (Ember e in embers)
        {
            e.life += dt;
            e.pos += new Vector2(e.vel.x + Mathf.Sin(t * 1.3f + e.sway) * 14f, e.vel.y) * dt;
            float k = e.life / e.max;
            if (k >= 1f || e.pos.y > area.rect.height + 20f) { Respawn(e, false); continue; }
            e.rt.anchoredPosition = e.pos;
            float a = Mathf.Sin(Mathf.PI * k) * 0.85f;
            Color c = Color.Lerp(UIKit.EmberBright, UIKit.Lava, k);
            c.a = a;
            e.img.color = c;
        }
    }
}

// Spins a UI element around its center (the rift ring).
public class Spin : MonoBehaviour
{
    public float degreesPerSecond = -360f / 38f;
    void Update() => transform.Rotate(0f, 0f, degreesPerSecond * Time.unscaledDeltaTime);
}

// Gentle up-and-down float (the hero on the pedestal).
public class FloatY : MonoBehaviour
{
    public float amplitude = 7f, period = 3.6f;
    RectTransform rt;
    Vector2 home;
    void Start() { rt = (RectTransform)transform; home = rt.anchoredPosition; }
    void Update()
    {
        if (rt) rt.anchoredPosition = home + new Vector2(0f, Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / period) * amplitude);
    }
}

// Breathing glow (alpha pulse) for rift glows and pedestals.
public class Pulse : MonoBehaviour
{
    public float min = 0.6f, max = 1f, period = 3f;
    Graphic g;
    float baseAlpha;
    void Start() { g = GetComponent<Graphic>(); baseAlpha = g ? g.color.a : 1f; }
    void Update()
    {
        if (!g) return;
        Color c = g.color;
        c.a = baseAlpha * Mathf.Lerp(min, max, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / period));
        g.color = c;
    }
}
