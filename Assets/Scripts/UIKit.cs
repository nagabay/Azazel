using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Helpers for building the UI in code, in the game's look:
// obsidian panels with cut corners, steel borders, ember/lava highlights,
// Cinzel for titles, Heebo for text, Orbitron for numbers and small tags.
public static class UIKit
{
    // ---------------- Palette ----------------
    public static readonly Color Void = new Color(0.027f, 0.031f, 0.043f);
    public static readonly Color Obsidian = new Color(0.055f, 0.067f, 0.09f);
    public static readonly Color Slate = new Color(0.086f, 0.106f, 0.141f);
    public static readonly Color PanelBg = new Color(0.055f, 0.067f, 0.094f, 0.9f);
    public static readonly Color BorderDim = new Color(0.153f, 0.188f, 0.251f);
    public static readonly Color BorderSteel = new Color(0.275f, 0.325f, 0.412f);
    public static readonly Color Ember = new Color(1f, 0.333f, 0.102f);
    public static readonly Color EmberBright = new Color(1f, 0.549f, 0.231f);
    public static readonly Color Lava = new Color(0.788f, 0.165f, 0.055f);
    public static readonly Color Arcane = new Color(0.659f, 0.333f, 0.969f);
    public static readonly Color Cyber = new Color(0f, 0.941f, 1f);
    public static readonly Color Tactical = new Color(0.518f, 0.8f, 0.086f);
    public static readonly Color TextMain = new Color(0.933f, 0.949f, 0.969f);
    public static readonly Color TextMuted = new Color(0.545f, 0.596f, 0.678f);
    public static readonly Color Gold = new Color(1f, 0.82f, 0.25f);          // comic yellow, for titles
    public static readonly Color ComicYellow = new Color(1f, 0.86f, 0.2f);

    // Older names, kept so every screen picks up the new palette.
    public static readonly Color Blood = Lava;
    public static readonly Color Bone = TextMain;
    public static readonly Color Dim = new Color(0.545f, 0.596f, 0.678f, 0.95f);
    public static readonly Color PanelDark = PanelBg;

    // ---------------- Fonts ----------------
    public static Font font, TitleFont, MetaFont;
    // Nothing on screen is lettered smaller than this (on the 1920 x 1080 canvas): small print could not be read on a laptop.
    public const int MinFont = 20;
    static Font Comic;   // set when the comic face is installed: lettering then gets its ink outline and drop shadow

    // Comic lettering: a black ink outline and a hard shadow down and to the right, like a caption in a comic panel.
    static void Ink(Graphic g, float size)
    {
        if (!Comic || !g) return;
        Outline o = g.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.03f, 0.02f, 0.03f, 0.95f);
        float w = size >= 30f ? 2f : size >= 20f ? 1.5f : 1f;
        o.effectDistance = new Vector2(w, -w);
        if (size >= 24f)
        {
            Shadow s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.85f);
            s.effectDistance = new Vector2(size >= 40f ? 4f : 3f, size >= 40f ? -4f : -3f);
        }
    }

    public static void LoadFonts()
    {
        Font legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        // One comic lettering face for the whole game: Luckiest Guy (Resources/Fonts/LuckiestGuy-Regular.ttf).
        Font comic = Resources.Load<Font>("Fonts/LuckiestGuy-Regular");
        Comic = comic;
        font = comic ? comic : Resources.Load<Font>("Fonts/Heebo-Bold");
        if (!font) font = legacy;
        TitleFont = comic ? comic : Resources.Load<Font>("Fonts/Cinzel-Black");
        if (!TitleFont) TitleFont = font;
        MetaFont = comic ? comic : Resources.Load<Font>("Fonts/Orbitron-Bold");
        if (!MetaFont) MetaFont = font;
    }

    // ---------------- Cut-corner sprites ----------------
    const int SpriteSize = 64;
    const float CutSize = 13f;
    const float SliceBorder = 20f;

    static Sprite cut, cut4, cutLine, cutLine4;
    static readonly Dictionary<string, Sprite> gradients = new Dictionary<string, Sprite>();

    public static Sprite Cut => cut ? cut : (cut = MakeCut(false, false, null));           // top-left + bottom-right corners cut
    public static Sprite Cut4 => cut4 ? cut4 : (cut4 = MakeCut(true, false, null));        // all four corners cut
    public static Sprite CutLine => cutLine ? cutLine : (cutLine = MakeCut(false, true, null));
    public static Sprite CutLine4 => cutLine4 ? cutLine4 : (cutLine4 = MakeCut(true, true, null));

    // A cut-corner sprite filled with a diagonal gradient (top-left to bottom-right), like the CSS 135deg gradients.
    public static Sprite Gradient(Color a, Color b, Color? c = null, bool four = false)
    {
        string key = $"{a}{b}{c}{four}";
        if (gradients.TryGetValue(key, out Sprite s) && s) return s;
        s = MakeCut(four, false, c.HasValue ? new[] { a, b, c.Value } : new[] { a, b });
        gradients[key] = s;
        return s;
    }

    public static Sprite ObsidianGradient => Gradient(new Color(0.086f, 0.106f, 0.149f, 0.96f), new Color(0.047f, 0.059f, 0.086f, 0.98f));
    public static Sprite MoltenGradient => Gradient(new Color(0.851f, 0.22f, 0.078f), new Color(0.541f, 0.086f, 0.031f), new Color(0.29f, 0.043f, 0.024f));
    public static Sprite HoverGradient => Gradient(new Color(0.165f, 0.094f, 0.086f, 0.97f), new Color(0.07f, 0.055f, 0.07f, 0.98f));
    public static Sprite LifeGradient => Gradient(new Color(0.6f, 0.106f, 0.106f), new Color(0.937f, 0.267f, 0.267f), new Color(0.976f, 0.451f, 0.086f));
    public static Sprite ArcaneGradient => Gradient(new Color(0.345f, 0.11f, 0.529f), new Color(0.659f, 0.333f, 0.969f), new Color(0.024f, 0.714f, 0.831f));

    static Sprite MakeCut(bool four, bool outline, Color[] grad)
    {
        const int S = SpriteSize;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[S * S];
        const float inv = 0.70710678f;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;   // fy counts from the bottom
                float d = Mathf.Min(Mathf.Min(fx, fy), Mathf.Min(S - fx, S - fy));
                d = Mathf.Min(d, (fx + (S - fy) - CutSize) * inv);          // top-left corner
                d = Mathf.Min(d, ((S - fx) + fy - CutSize) * inv);          // bottom-right corner
                if (four)
                {
                    d = Mathf.Min(d, ((S - fx) + (S - fy) - CutSize) * inv); // top-right
                    d = Mathf.Min(d, (fx + fy - CutSize) * inv);             // bottom-left
                }
                float a = Mathf.Clamp01(d + 0.25f);
                if (outline) a *= 1f - Mathf.Clamp01(d - 1.6f);

                Color c = Color.white;
                if (grad != null)
                {
                    float t = Mathf.Clamp01((fx / S + (1f - fy / S)) * 0.5f);
                    c = grad.Length == 2 ? Color.Lerp(grad[0], grad[1], t)
                        : t < 0.5f ? Color.Lerp(grad[0], grad[1], t * 2f) : Color.Lerp(grad[1], grad[2], (t - 0.5f) * 2f);
                }
                c.a *= a;
                px[y * S + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(SliceBorder, SliceBorder, SliceBorder, SliceBorder));
    }

    public static void Style(Image img, Sprite sprite)
    {
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f;
    }

    // A thin border in the panel's shape, drawn over it.
    public static Image AddOutline(RectTransform rt, Color color, bool four = false)
    {
        RectTransform line = Panel(rt, "Outline", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, color);
        line.anchorMin = Vector2.zero;
        line.anchorMax = Vector2.one;
        line.offsetMin = line.offsetMax = Vector2.zero;
        Image img = line.GetComponent<Image>();
        Style(img, four ? CutLine4 : CutLine);
        img.raycastTarget = false;
        return img;
    }

    // ---------------- Building blocks ----------------

    public static RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = color.a > 0f;
        if (color.a > 0f && size.x >= 24f && size.y >= 24f) Style(img, Cut);   // visible boxes get the cut corners
        return rt;
    }

    // A bigger panel with all four corners cut and a dim border, like the design's side panels.
    public static RectTransform Card(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color? fill = null, Color? border = null)
    {
        RectTransform rt = Panel(parent, name, anchor, pos, size, fill ?? PanelBg);
        Style(rt.GetComponent<Image>(), Cut4);
        AddOutline(rt, border ?? BorderDim, true);
        return rt;
    }

    public static RectTransform Stretch(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = color.a > 0f;
        return rt;
    }

    public static Text Label(RectTransform parent, string text, int size, TextAnchor align, Color? color = null)
    {
        GameObject go = new GameObject("Label", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(8f, 4f);
        rt.offsetMax = new Vector2(-8f, -4f);
        Text t = go.GetComponent<Text>();
        t.font = font;
        t.text = text;
        if (Comic) size = Mathf.RoundToInt(size * 0.88f);   // the comic face is wider than the old one
        size = Mathf.Max(MinFont, size);
        t.fontSize = size;
        t.alignment = align;
        t.color = color ?? TextMain;
        Ink(t, size);
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    // A text label placed at a position, with no background.
    public static Text TextAt(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color? color = null)
    {
        RectTransform rt = Panel(parent, "Text", anchor, pos, size, Color.clear);
        return Label(rt, text, fontSize, align, color);
    }

    // Title text in Cinzel, warm gold with an ember glow.
    public static Text TitleAt(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color? color = null)
    {
        Text t = TextAt(parent, text, anchor, pos, size, fontSize, align, color ?? Gold);
        t.font = TitleFont;
        if (Comic) t.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 1.5f);   // titles sit a little crooked, like hand lettering
        Shadow glow = t.gameObject.AddComponent<Shadow>();
        glow.effectColor = new Color(1f, 0.28f, 0.06f, 0.45f);
        glow.effectDistance = new Vector2(0f, -4f);
        return t;
    }

    // Small tag / number text in Orbitron.
    public static Text MetaAt(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color? color = null)
    {
        Text t = TextAt(parent, text, anchor, pos, size, fontSize, align, color ?? TextMuted);
        t.font = MetaFont;
        return t;
    }

    // A small cut-corner chip: "WONDER GAMES", "LV 12", "NORMAL"...
    public static RectTransform Chip(Transform parent, string text, Vector2 anchor, Vector2 pos, float width, Color accent, bool diamond = false, int fontSize = 15)
    {
        width = Mathf.Max(width, 44f + text.Length * MinFont * 0.62f + (diamond ? 26f : 0f));   // wide enough for its lettering
        RectTransform rt = Panel(parent, "Chip", anchor, pos, new Vector2(width, 38f), new Color(accent.r * 0.12f, accent.g * 0.12f, accent.b * 0.12f, 0.9f));
        rt.GetComponent<Image>().raycastTarget = false;
        AddOutline(rt, new Color(accent.r, accent.g, accent.b, 0.55f));
        Text t = Label(rt, text, fontSize, TextAnchor.MiddleCenter, accent);
        t.font = MetaFont;
        if (diamond)
        {
            t.alignment = TextAnchor.MiddleLeft;
            t.rectTransform.offsetMin = new Vector2(30f, 4f);
            RectTransform d = Panel(rt, "Diamond", new Vector2(0f, 0.5f), new Vector2(17f, 0f), new Vector2(9f, 9f), accent);
            d.localEulerAngles = new Vector3(0f, 0f, 45f);
            d.GetComponent<Image>().raycastTarget = false;
        }
        return rt;
    }

    // A slim bar: dark track and a gradient fill (0..1).
    public static RectTransform Bar(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float fill, Sprite fillSprite)
    {
        RectTransform track = Panel(parent, "Bar", anchor, pos, size, new Color(0.04f, 0.05f, 0.07f, 1f));
        Style(track.GetComponent<Image>(), Cut);
        track.GetComponent<Image>().raycastTarget = false;
        AddOutline(track, BorderDim);
        RectTransform f = Stretch(track, "Fill", Color.white);
        f.anchorMax = new Vector2(Mathf.Clamp01(fill), 1f);
        f.offsetMin = new Vector2(2f, 2f);
        f.offsetMax = new Vector2(-2f, -2f);
        Image fi = f.GetComponent<Image>();
        Style(fi, fillSprite);
        fi.raycastTarget = false;
        return track;
    }

    public static Button MakeButton(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, int fontSize, Action onClick, Color? textColor = null)
    {
        RectTransform rt = Panel(parent, text, anchor, pos, size, bg);
        Button b = rt.gameObject.AddComponent<Button>();
        b.onClick.AddListener(() => onClick());
        Label(rt, text, fontSize, TextAnchor.MiddleCenter, textColor);
        AddOutline(rt, Comic ? new Color(0.03f, 0.02f, 0.03f, 1f) : new Color(1f, 1f, 1f, 0.18f));
        if (Comic)
        {
            // A comic button: a solid block with a hard black shadow thrown down and to the right.
            Shadow drop = rt.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0f, 0f, 0.9f);
            drop.effectDistance = new Vector2(5f, -5f);
        }
        ColorBlock cb = b.colors;
        cb.highlightedColor = Comic ? new Color(1f, 0.9f, 0.45f) : new Color(1f, 0.82f, 0.7f);
        cb.pressedColor = Comic ? new Color(1f, 0.6f, 0.2f) : new Color(0.75f, 0.55f, 0.5f);
        cb.selectedColor = Color.white;
        b.colors = cb;
        return b;
    }

    // The design's main button: cut corners, gradient fill, steel border, label left, small tag right.
    // On hover it slides 6px, the border turns ember and a light sweep runs across it.
    public static Button PolyButton(Transform parent, string text, string meta, Vector2 anchor, Vector2 pos, Vector2 size,
        bool primary, bool interactable, Action onClick, int fontSize = 28)
    {
        RectTransform rt = Panel(parent, text, anchor, pos, size, Color.white);
        Image img = rt.GetComponent<Image>();
        Style(img, primary ? MoltenGradient : ObsidianGradient);
        rt.gameObject.AddComponent<RectMask2D>();
        Image line = AddOutline(rt, primary ? new Color(1f, 0.58f, 0.3f) : BorderSteel);

        Text t = Label(rt, text, fontSize, TextAnchor.MiddleLeft, TextMain);
        t.rectTransform.offsetMin = new Vector2(26f, 4f);
        if (!string.IsNullOrEmpty(meta))
        {
            Text m = Label(rt, meta, 15, TextAnchor.MiddleRight, primary ? new Color(1f, 0.83f, 0.72f) : TextMuted);
            m.font = MetaFont;
            m.rectTransform.offsetMax = new Vector2(-24f, -4f);
        }

        Button b = rt.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.interactable = interactable;
        b.onClick.AddListener(() => onClick());
        if (!interactable) rt.gameObject.AddComponent<CanvasGroup>().alpha = 0.38f;
        rt.gameObject.AddComponent<HoverFx>().Init(img, line, primary, interactable);
        return b;
    }

    // A text box the player types into (used for naming the hero).
    public static InputField InputBox(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, string placeholder, int limit)
    {
        RectTransform bg = Panel(parent, "Input", anchor, pos, size, new Color(0.035f, 0.043f, 0.063f, 0.95f));
        AddOutline(bg, BorderSteel);
        Text ph = Label(bg, placeholder, fontSize, TextAnchor.MiddleCenter, Dim);
        ph.fontStyle = FontStyle.Italic;
        Text txt = Label(bg, "", fontSize, TextAnchor.MiddleCenter, Bone);
        txt.supportRichText = false;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        InputField f = bg.gameObject.AddComponent<InputField>();
        f.targetGraphic = bg.GetComponent<Image>();
        f.textComponent = txt;
        f.placeholder = ph;
        f.characterLimit = limit;
        f.caretWidth = 3;
        f.customCaretColor = true;
        f.caretColor = EmberBright;
        return f;
    }

    public static RawImage Picture(Transform parent, Texture tex, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject("Picture", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        RawImage img = go.GetComponent<RawImage>();
        img.texture = tex;
        img.raycastTarget = false;
        return img;
    }

    // Plain text entry (used inside rows): turns ember on hover.
    public static Button MenuEntry(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, bool interactable, Action onClick, TextAnchor align = TextAnchor.MiddleLeft)
    {
        RectTransform rt = Panel(parent, text, anchor, pos, size, new Color(0f, 0f, 0f, 0.01f));
        rt.GetComponent<Image>().sprite = null;
        if (align == TextAnchor.MiddleLeft) { rt.pivot = new Vector2(0f, 0.5f); rt.anchoredPosition = pos; }
        Text t = Label(rt, text, fontSize, align, Color.white);
        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = t;
        ColorBlock cb = b.colors;
        cb.normalColor = TextMain;
        cb.highlightedColor = Comic ? ComicYellow : EmberBright;
        cb.pressedColor = Lava;
        cb.selectedColor = TextMain;
        cb.disabledColor = new Color(0.4f, 0.42f, 0.46f, 0.8f);
        cb.fadeDuration = 0.08f;
        b.colors = cb;
        b.interactable = interactable;
        b.onClick.AddListener(() => onClick());
        return b;
    }

    // A slider (0..1) in the game's look: dark cut-corner track, molten fill, a bright handle. Drag it or click on the track.
    public static Slider SliderAt(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float value, Action<float> onChange)
    {
        RectTransform rt = Panel(parent, "Slider", anchor, pos, size, new Color(0f, 0f, 0f, 0.01f));
        rt.GetComponent<Image>().sprite = null;

        RectTransform track = Stretch(rt, "Track", new Color(0.04f, 0.05f, 0.07f, 1f));
        track.anchorMin = new Vector2(0f, 0.5f);
        track.anchorMax = new Vector2(1f, 0.5f);
        track.offsetMin = new Vector2(0f, -9f);
        track.offsetMax = new Vector2(0f, 9f);
        Style(track.GetComponent<Image>(), Cut);
        track.GetComponent<Image>().raycastTarget = false;
        AddOutline(track, BorderSteel);

        RectTransform fillArea = Stretch(rt, "Fill Area", Color.clear);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.offsetMin = new Vector2(2f, -7f);
        fillArea.offsetMax = new Vector2(-2f, 7f);
        RectTransform fill = Stretch(fillArea, "Fill", Color.white);
        Style(fill.GetComponent<Image>(), MoltenGradient);
        fill.GetComponent<Image>().raycastTarget = false;

        RectTransform handleArea = Stretch(rt, "Handle Area", Color.clear);
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);
        RectTransform handle = Stretch(handleArea, "Handle", Comic ? ComicYellow : EmberBright);
        handle.sizeDelta = new Vector2(24f, 0f);
        Style(handle.GetComponent<Image>(), Cut4);
        AddOutline(handle, new Color(0.03f, 0.02f, 0.03f, 1f), true);

        Slider s = rt.gameObject.AddComponent<Slider>();
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = handle.GetComponent<Image>();
        s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        s.minValue = 0f;
        s.maxValue = 1f;
        s.value = Mathf.Clamp01(value);
        s.onValueChanged.AddListener(v => onChange(v));
        return s;
    }

    // True while the player is typing into a text box: game keys (WASD, I, M...) must not fire then.
    public static bool Typing
    {
        get
        {
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            GameObject sel = es ? es.currentSelectedGameObject : null;
            InputField f = sel ? sel.GetComponent<InputField>() : null;
            return f && f.isFocused;
        }
    }

    // A box with a colored frame (used for item slots).
    public static RectTransform Framed(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color frame, Color fill)
    {
        RectTransform outer = Panel(parent, name, anchor, pos, size, frame);
        RectTransform inner = Stretch(outer, "Fill", fill);
        inner.offsetMin = new Vector2(3f, 3f);
        inner.offsetMax = new Vector2(-3f, -3f);
        Image ii = inner.GetComponent<Image>();
        if (size.x >= 24f && size.y >= 24f) Style(ii, Cut);
        ii.raycastTarget = false;
        return outer;
    }
}
