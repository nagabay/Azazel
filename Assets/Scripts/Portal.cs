using System;
using UnityEngine;

// A standing portal: the Rift Caller's town portal, the town's way back, the stage exit and the casino door.
// Walk into it to use it. A sealed portal glows red and does nothing until it opens.
public class Portal : MonoBehaviour
{
    public static Transform player;

    public Action onEnter;
    public bool open = true;
    public string label;

    Transform ring;
    VortexFx vortex;
    FxQuad floor;
    Light glow;
    TextMesh text;
    Color openColor, sealedColor = new Color(0.9f, 0.12f, 0.08f);
    readonly System.Collections.Generic.List<Renderer> stones = new System.Collections.Generic.List<Renderer>();
    float armedAt;
    static Font font;

    public static Portal Create(Transform parent, Vector3 pos, Color color, string label, bool open, Action onEnter, float size = 1f)
    {
        GameObject root = new GameObject("Portal: " + label);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        Portal p = root.AddComponent<Portal>();
        p.openColor = color;
        p.label = label;
        p.onEnter = onEnter;
        p.armedAt = Time.time + 1f;   // don't fire on the frame it appears under the hero

        p.ring = new GameObject("Ring").transform;
        p.ring.SetParent(root.transform, false);
        p.ring.localPosition = Vector3.up * 1.4f * size;
        const int n = 26;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(p.ring, false);
            s.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 1.2f * size;
            s.transform.localScale = new Vector3(0.2f + 0.06f * (i % 3), 0.34f, 0.24f) * size;      // stones of three sizes, laid round the ring
            s.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg + (i % 2 == 0 ? 4f : -5f));
            p.stones.Add(s.GetComponent<Renderer>());
        }
        // Inside the ring: a swirl of light turning in on itself, drawing specks in from the rim.
        p.vortex = VortexFx.Create(root.transform, Vector3.up * 1.4f * size, 1.05f * size);
        p.floor = Fx.Quad(Fx.DiscTex, true, pos + Vector3.up * 0.15f, Quaternion.identity, Vector2.one * 5f * size, Vector2.one * 5f * size, Color.white, 0f, root.transform);
        p.floor.pulse = 0.4f;
        p.floor.pulseSpeed = 2.5f;

        p.glow = new GameObject("Glow").AddComponent<Light>();
        p.glow.transform.SetParent(root.transform, false);
        p.glow.transform.localPosition = Vector3.up * 1.5f;
        p.glow.type = LightType.Point;
        p.glow.range = 9f * size;
        p.glow.intensity = 2.5f;

        if (!font) font = UIKit.font ? UIKit.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GameObject t = new GameObject("Label");
        t.transform.SetParent(root.transform, false);
        t.transform.localPosition = Vector3.up * (3.2f * size + 0.3f);
        p.text = t.AddComponent<TextMesh>();
        p.text.font = font;
        t.GetComponent<MeshRenderer>().material = font.material;
        p.text.text = label;
        p.text.anchor = TextAnchor.MiddleCenter;
        p.text.alignment = TextAlignment.Center;
        p.text.fontSize = 48;
        p.text.characterSize = 0.05f;

        p.SetOpen(open);
        return p;
    }

    public void SetOpen(bool value)
    {
        open = value;
        Color c = open ? openColor : sealedColor;
        foreach (Renderer r in stones)
        {
            Material m = r.material;
            m.color = c;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 2.5f);
        }
        if (vortex) vortex.SetColor(c, open);
        if (floor) floor.SetColor(new Color(c.r, c.g, c.b, (open ? 0.3f : 0.14f) * Mathf.Lerp(0.15f, 1f, Mathf.InverseLerp(0.62f, 1f, InkEffect.StageExposure))));     // fainter on sunlit ground
        glow.color = c;
        text.color = c;
    }

    void Update()
    {
        ring.Rotate(0f, 0f, (open ? 90f : 25f) * Time.deltaTime, Space.Self);
        if (Camera.main)
        {
            Vector3 f = Camera.main.transform.forward;
            f.y = 0f;
            if (f.sqrMagnitude > 0.01f) ring.parent.rotation = Quaternion.LookRotation(f);   // always faces the camera
            text.transform.rotation = Camera.main.transform.rotation;
        }
        glow.intensity = (2.2f + Mathf.Sin(Time.time * 4f) * 0.5f) * Mathf.Lerp(0.2f, 1f, Mathf.InverseLerp(0.62f, 1f, InkEffect.StageExposure));     // by day a gate lights the ground far less

        if (!open || !player || Time.time < armedAt) return;
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.magnitude < 1.3f)
        {
            armedAt = Time.time + 1.5f;
            SoundFX.Play(SoundFX.Portal, transform.position);
            // Stepping through: the gate swallows the hero in a burst of its own light, and the screen blinks with it
            // so the arrival on the other side is one movement, not a cut.
            Color c = openColor;
            Fx.Star(player.position + Vector3.up, c, 3.5f, 0.25f);
            Fx.Sparks(player.position + Vector3.up, Color.Lerp(c, Color.white, 0.4f), 18, 9f);
            Fx.ScreenFlash(Color.Lerp(c, Color.white, 0.55f), 0.75f);
            onEnter?.Invoke();
            if (player) { Fx.Shockwave(player.position, 3f, c, 0.5f); Fx.Sparks(player.position + Vector3.up, c, 10, 6f); }
        }
    }
}
