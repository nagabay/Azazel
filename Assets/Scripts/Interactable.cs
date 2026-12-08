using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

// Somebody in a safe zone the hero can talk to: a shopkeeper, Ada.
// Point at them and they light up (a warm glow round the whole figure, a turning ring at their feet and "CLICK TO TALK"
// over their head); a click anywhere on the figure sends the hero over to talk. The figure's whole body counts, not a small
// box in the middle of it, and a little air round it too, so they are easy to hit with the mouse.
public class Interactable : MonoBehaviour
{
    public static readonly List<Interactable> All = new List<Interactable>();
    public static Interactable Hovered { get; private set; }
    static Interactable clicked;
    static int clickFrame = -1, refreshedFrame = -1;

    public Func<bool> available;        // null: always
    public string prompt = "CLICK TO TALK";
    public float promptHeight = 2.9f;

    Renderer[] body;
    Bounds bounds;
    float boundsAt = -10f;
    bool lit;
    FxQuad ring;
    TextMesh label;
    readonly Dictionary<Renderer, Material[]> before = new Dictionary<Renderer, Material[]>();
    MaterialPropertyBlock block;
    static Material[] halo;
    static readonly int Tint = Shader.PropertyToID("_Color"), Lift = Shader.PropertyToID("_Lift");
    static readonly Color Glow = new Color(1f, 0.82f, 0.3f);

    void OnEnable() => All.Add(this);
    void OnDisable() { All.Remove(this); if (Hovered == this) Hovered = null; SetLit(false); }

    // True in the frame this one was clicked.
    public bool Clicked { get { Refresh(); return clicked == this && clickFrame == Time.frameCount; } }

    // The figure itself: the skinned body when there is one (a shopkeeper's stall is not part of it).
    void FindBody()
    {
        var list = new List<Renderer>();
        foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>()) list.Add(r);
        if (list.Count == 0)
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>())
                if (!r.GetComponent<TextMesh>() && !r.GetComponent<FxQuad>()) list.Add(r);
        body = list.ToArray();
    }

    Bounds Body()
    {
        if (Time.unscaledTime - boundsAt < 0.5f) return bounds;
        boundsAt = Time.unscaledTime;
        if (body == null || body.Length == 0) FindBody();
        bool any = false;
        Bounds b = new Bounds(transform.position + Vector3.up, new Vector3(1.2f, 2f, 1.2f));
        foreach (Renderer r in body)
        {
            if (!r || !r.enabled) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        // Never smaller than a person, and a little air all round.
        b.Encapsulate(new Bounds(transform.position + Vector3.up, new Vector3(1.1f, 2f, 1.1f)));
        b.Expand(0.35f);
        bounds = b;
        return b;
    }

    // Works out, once a frame, who the mouse is over and whether they were clicked. Safe to call from anywhere.
    public static void Refresh()
    {
        if (refreshedFrame == Time.frameCount) return;
        refreshedFrame = Time.frameCount;
        Interactable best = null;
        Camera cam = Camera.main;
        bool overUI = EventSystem.current && EventSystem.current.IsPointerOverGameObject();
        if (cam && !overUI && Time.timeScale != 0f)
        {
            Ray ray = RenderScale.MouseRay(cam);
            float bestD = float.MaxValue;
            foreach (Interactable it in All)
            {
                if (!it || !it.isActiveAndEnabled || (it.available != null && !it.available())) continue;
                if (it.Body().IntersectRay(ray, out float d) && d < bestD) { bestD = d; best = it; }
            }
        }
        if (best != Hovered)
        {
            if (Hovered) Hovered.SetLit(false);
            Hovered = best;
            if (Hovered) Hovered.SetLit(true);
        }
        if (Hovered && Input.GetMouseButtonDown(0)) { clicked = Hovered; clickFrame = Time.frameCount; }
    }

    void Update() => Refresh();

    void SetLit(bool on)
    {
        if (lit == on) return;
        lit = on;
        if (body == null) FindBody();
        if (on)
        {
            if (halo == null)
            {
                Shader sh = Resources.Load<Shader>("Shaders/AzazelHalo");
                if (!sh || !sh.isSupported) halo = new Material[0];
                else
                {
                    halo = new[] { new Material(sh), new Material(sh) };
                    halo[0].SetColor("_HaloColor", new Color(Glow.r, Glow.g, Glow.b, 0.42f)); halo[0].SetFloat("_HaloWidth", 0.045f);
                    halo[1].SetColor("_HaloColor", new Color(Glow.r, Glow.g, Glow.b, 0.2f)); halo[1].SetFloat("_HaloWidth", 0.12f);
                }
            }
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor(Tint, new Color(1f, 0.95f, 0.8f));
            block.SetFloat(Lift, 0.4f);
            foreach (Renderer r in body)
            {
                if (!r) continue;
                r.SetPropertyBlock(block);
                Material[] mats = r.sharedMaterials;
                if (halo.Length == 0 || mats.Length == 0 || mats.Length > 2) continue;
                before[r] = mats;
                var with = new Material[mats.Length + halo.Length];
                mats.CopyTo(with, 0);
                halo.CopyTo(with, mats.Length);
                r.sharedMaterials = with;
            }
            Vector3 p = transform.position;
            ring = Fx.Quad(Fx.RingTex, true, new Vector3(p.x, p.y + 0.12f, p.z), Quaternion.identity, Vector2.one * 2.6f, Vector2.one * 2.6f, Glow, 0f);
            ring.spin = 70f;
            ring.pulse = 0.3f;
            ring.pulseSpeed = 4f;
            if (!label && UIKit.font)
            {
                label = new GameObject("Talk Prompt").AddComponent<TextMesh>();
                label.transform.SetParent(transform, false);
                label.transform.localPosition = Vector3.up * promptHeight;
                label.font = UIKit.font;
                label.GetComponent<MeshRenderer>().material = UIKit.font.material;
                label.anchor = TextAnchor.MiddleCenter;
                label.alignment = TextAlignment.Center;
                label.fontSize = 48;
                label.characterSize = 0.045f;
                label.color = Glow;
                label.gameObject.AddComponent<FaceCamera>();
            }
            if (label) { label.text = prompt; label.gameObject.SetActive(true); }
        }
        else
        {
            foreach (var kv in before) if (kv.Key) kv.Key.sharedMaterials = kv.Value;
            before.Clear();
            if (body != null) foreach (Renderer r in body) if (r) r.SetPropertyBlock(null);
            if (ring) Destroy(ring.gameObject);
            ring = null;
            if (label) label.gameObject.SetActive(false);
        }
    }

    // A "!" (something to offer) or "?" (something to collect) floating over a head. Null text hides it.
    TextMesh mark;
    public void SetMark(string text, Color color, float height)
    {
        if (string.IsNullOrEmpty(text)) { if (mark) mark.gameObject.SetActive(false); return; }
        if (!mark)
        {
            if (!UIKit.font) return;
            mark = new GameObject("Mark").AddComponent<TextMesh>();
            mark.transform.SetParent(transform, false);
            mark.font = UIKit.font;
            mark.GetComponent<MeshRenderer>().material = UIKit.font.material;
            mark.anchor = TextAnchor.MiddleCenter;
            mark.fontSize = 90;
            mark.characterSize = 0.07f;
            mark.gameObject.AddComponent<FaceCamera>();
            mark.gameObject.AddComponent<Bob>().height = height;
        }
        mark.text = text;
        mark.color = color;
        mark.GetComponent<Bob>().height = height;
        mark.gameObject.SetActive(true);
    }
}

// Floats gently up and down at a height over its parent.
public class Bob : MonoBehaviour
{
    public float height = 3.4f;
    void Update() => transform.localPosition = Vector3.up * (height + 0.12f * Mathf.Sin(Time.time * 3f));
}
