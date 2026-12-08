using UnityEngine;

// A small "photo studio" far outside the map: each hero stands on a podium, breathing in a 3/4 heroic pose,
// filmed by their own camera into a RenderTexture that the hero-select screen shows on the cards.
public class HeroShowcase : MonoBehaviour
{
    public const int Layer = 31;   // only the showcase cameras see this layer
    static readonly Vector3 Origin = new Vector3(1000f, 0f, 1000f);

    public RenderTexture[] textures;
    Camera[] cams;
    Transform[] pivots;
    float[] phase;
    float[] turned;      // how far the player has dragged each hero around
    public void Turn(int i, float degrees) { if (turned != null && i >= 0 && i < turned.Length) turned[i] += degrees; }

    // ---- The line-up: all four heroes side by side on one stage, filmed by one camera, for the hero-select screen ----
    static readonly Vector3 LineupOrigin = new Vector3(1000f, 0f, 940f);
    public const float LineupSpacing = 1.75f;
    public RenderTexture lineupTexture;
    public Camera lineupCam;
    public bool Lineup { get; private set; }
    public int selected = -1, hovered = -1;
    Vector3[] homes;
    Light[] spots;
    Transform[] plinths;
    Light lineupKey;
    float[] lift;          // how far each hero has stepped forward (eased)
    GameObject lineupStage;

    // The camera looks down -z, so the first hero stands at +x to come out on the left of the picture.
    // Not a row on display: a loose group standing in the room, a little forward and back of each other.
    static readonly float[] Depth = { 0.15f, -0.35f, 0.25f, -0.2f, 0f, 0f };
    public static Vector3 LineupSpot(int i, int n) => LineupOrigin + new Vector3(((n - 1) * 0.5f - i) * LineupSpacing, 0f, Depth[i % Depth.Length]);

    void BuildLineup()
    {
        int n = pivots.Length;
        homes = new Vector3[n];
        spots = new Light[n];
        plinths = new Transform[n];
        lift = new float[n];
        for (int i = 0; i < n; i++) homes[i] = pivots[i].position;

        lineupStage = new GameObject("Lineup Stage");
        lineupStage.transform.SetParent(transform, false);
        BuildOffice(lineupStage.transform);

        for (int i = 0; i < n; i++)
        {
            HeroDef h = HeroDef.All[i];
            Vector3 p = LineupSpot(i, n);
            // A pool of light where each hero stands: soft, from the ceiling tubes; brighter on the one who is chosen.
            Light s = new GameObject("Lineup Spot " + h.name).AddComponent<Light>();
            s.transform.SetParent(lineupStage.transform, false);
            s.type = LightType.Spot;
            s.transform.position = p + new Vector3(0f, 3.4f, 1.8f);
            s.transform.LookAt(p + Vector3.up * 0.9f);
            s.spotAngle = 44f;
            s.range = 8f;
            s.color = Color.Lerp(new Color(1f, 0.92f, 0.82f), h.accent, 0.18f);
            s.intensity = 4f;
            s.cullingMask = 1 << Layer;
            spots[i] = s;

            // Something to click: the hero's body, on the showcase layer only.
            CapsuleCollider cap = pivots[i].gameObject.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 1f, 0f);
            cap.height = 2.1f;
            cap.radius = 0.55f;
        }
        lineupKey = new GameObject("Lineup Key").AddComponent<Light>();
        lineupKey.transform.SetParent(lineupStage.transform, false);
        lineupKey.type = LightType.Point;
        lineupKey.transform.position = LineupOrigin + new Vector3(-2f, 3.2f, 5f);
        lineupKey.color = new Color(0.75f, 0.82f, 1f);     // cold fill: the dead office
        lineupKey.intensity = 0.7f;
        lineupKey.range = 14f;
        lineupKey.cullingMask = 1 << Layer;

        lineupCam = new GameObject("Lineup Cam").AddComponent<Camera>();
        lineupCam.transform.SetParent(transform, false);
        lineupCam.transform.position = LineupOrigin + new Vector3(0f, 1.15f, 8.6f);
        lineupCam.transform.LookAt(LineupOrigin + new Vector3(0f, 1.0f, 0f));
        lineupCam.fieldOfView = 30f;
        lineupCam.cullingMask = 1 << Layer;
        lineupCam.clearFlags = CameraClearFlags.SolidColor;
        lineupCam.backgroundColor = new Color(0.02f, 0.02f, 0.03f, 1f);
        lineupCam.nearClipPlane = 0.3f;
        lineupCam.farClipPlane = 30f;
        lineupTexture = new RenderTexture(1920, 1080, 24) { antiAliasing = 4, name = "Hero Lineup" };
        lineupCam.targetTexture = lineupTexture;
        InkEffect ink = lineupCam.gameObject.AddComponent<InkEffect>();
        ink.fadeWithFog = false;
        ink.vignette = 0.25f;
        ink.glow = false;
        ink.halftone = 0.3f;
        ink.misprint = 0f;
        lineupCam.enabled = false;
        SetLayer(lineupStage, Layer);
        lineupStage.SetActive(false);
    }

    // The room the four meet in before they go out: a floor of an abandoned office tower, at night, the city burning
    // beyond the windows. Desks shoved aside to make room, the rift map on the whiteboard, a crate of guns, a lantern.
    void BuildOffice(Transform root)
    {
        Vector3 o = LineupOrigin;
        Color carpet = new Color(0.07f, 0.08f, 0.1f), wall = new Color(0.16f, 0.16f, 0.19f), desk = new Color(0.42f, 0.35f, 0.27f),
            metal = new Color(0.32f, 0.33f, 0.36f), panel = new Color(0.36f, 0.38f, 0.42f);
        GameObject B(Vector3 p, Vector3 size, Color c, float glow = 0f, Vector3 euler = default) =>
            Props.Part(root, PrimitiveType.Cube, o + p, size, c, false, glow, euler);
        var rnd = new System.Random(7);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        B(new Vector3(0f, -0.03f, 0.5f), new Vector3(16f, 0.06f, 9f), carpet);                 // carpet tiles
        for (int i = 0; i < 9; i++)                                                              // stains and worn patches
            B(new Vector3(R(-7f, 7f), 0.005f, R(-2.5f, 4f)), new Vector3(R(0.6f, 1.6f), 0.01f, R(0.5f, 1.3f)), carpet * 0.7f, 0f, new Vector3(0f, R(0f, 90f), 0f));
        B(new Vector3(0f, 3.7f, 0.5f), new Vector3(16f, 0.1f, 9f), new Color(0.16f, 0.16f, 0.18f));   // ceiling

        // The back wall: floor-to-ceiling windows, the burning city behind the glass.
        B(new Vector3(0f, 0.35f, -3.2f), new Vector3(16f, 0.7f, 0.3f), wall);
        B(new Vector3(0f, 3.4f, -3.2f), new Vector3(16f, 0.6f, 0.3f), wall);
        for (int i = -4; i <= 4; i++)
        {
            float x = i * 1.9f;
            B(new Vector3(x, 1.85f, -3.35f), new Vector3(1.8f, 2.3f, 0.04f), new Color(0.05f, 0.06f, 0.13f), 0.35f);    // night sky
            B(new Vector3(x + 0.95f, 1.9f, -3.2f), new Vector3(0.14f, 2.6f, 0.32f), wall);                              // mullion
            // Towers far off, some with fire in the windows.
            B(new Vector3(x + R(-0.5f, 0.5f), R(1.0f, 1.6f), -3.4f), new Vector3(R(0.4f, 0.8f), R(0.8f, 1.9f), 0.02f), new Color(0.03f, 0.03f, 0.06f));
            if (rnd.NextDouble() < 0.55) B(new Vector3(x + R(-0.6f, 0.6f), R(0.8f, 1.4f), -3.42f), new Vector3(R(0.2f, 0.5f), R(0.15f, 0.4f), 0.02f), new Color(1f, 0.38f, 0.08f), 3.5f);
        }
        for (int k = 0; k < 3; k++)   // a crack running across one pane
            B(new Vector3(-3.2f + k * 0.25f, 2.2f - k * 0.3f, -3.32f), new Vector3(0.5f, 0.015f, 0.01f), Color.white * 0.8f, 0.4f, new Vector3(0f, 0f, R(-50f, 50f)));
        Light fire = Props.PointLight(root, o + new Vector3(0f, 1.6f, -4.5f), new Color(1f, 0.45f, 0.15f), 2.2f, 10f);
        fire.cullingMask = 1 << Layer;
        fire.gameObject.AddComponent<Flicker>().target = fire;

        // Side walls.
        B(new Vector3(-8f, 1.85f, 0.5f), new Vector3(0.3f, 3.7f, 9f), wall);
        B(new Vector3(8f, 1.85f, 0.5f), new Vector3(0.3f, 3.7f, 9f), wall);

        // Left: the whiteboard with the map of the rifts, string and pins from coast to coast.
        B(new Vector3(-4.4f, 1.75f, -3f), new Vector3(2.6f, 1.5f, 0.06f), new Color(0.55f, 0.55f, 0.53f));
        B(new Vector3(-4.4f, 1.75f, -2.96f), new Vector3(2.2f, 1.1f, 0.01f), new Color(0.45f, 0.42f, 0.36f));            // the map
        for (int k = 0; k < 6; k++)
            B(new Vector3(-5.3f + k * 0.36f, 1.55f + Mathf.Sin(k * 1.7f) * 0.25f, -2.94f), new Vector3(0.06f, 0.06f, 0.02f), new Color(0.9f, 0.1f, 0.1f), 1.5f);
        B(new Vector3(-4.4f, 1.6f, -2.935f), new Vector3(1.9f, 0.012f, 0.005f), new Color(0.8f, 0.05f, 0.05f), 0f, new Vector3(0f, 0f, -6f));
        // Desks shoved against the walls, a chair on its back, filing cabinets, a copier.
        B(new Vector3(-4.9f, 0.74f, -1.9f), new Vector3(1.8f, 0.07f, 0.9f), desk, 0f, new Vector3(0f, 8f, 0f));
        B(new Vector3(-4.9f, 0.37f, -1.9f), new Vector3(1.7f, 0.72f, 0.8f), desk * 0.7f, 0f, new Vector3(0f, 8f, 0f));
        B(new Vector3(-4.7f, 1.0f, -2.0f), new Vector3(0.55f, 0.38f, 0.05f), new Color(0.3f, 0.8f, 1f), 1.6f, new Vector3(0f, 8f, 0f));   // a monitor still on
        B(new Vector3(4.8f, 0.74f, -1.8f), new Vector3(1.8f, 0.07f, 0.9f), desk, 0f, new Vector3(0f, 0f, 9f));                          // tipped desk
        B(new Vector3(4.8f, 0.37f, -1.8f), new Vector3(1.7f, 0.72f, 0.8f), desk * 0.7f, 0f, new Vector3(0f, 0f, 9f));
        B(new Vector3(3.9f, 0.25f, 1.9f), new Vector3(0.5f, 0.5f, 0.55f), new Color(0.1f, 0.1f, 0.12f), 0f, new Vector3(80f, 30f, 0f)); // chair on its back
        for (int k = 0; k < 2; k++) B(new Vector3(5.6f, 0.65f, -2.4f + k * 0.62f), new Vector3(0.6f, 1.3f, 0.58f), metal);
        B(new Vector3(-4.6f, 0.6f, 1.3f), new Vector3(1.0f, 1.2f, 0.8f), new Color(0.75f, 0.75f, 0.72f));                                // copier
        // A crate of guns and ammo at the side, a lantern on an upturned bin, sleeping bags in a corner.
        B(new Vector3(3.2f, 0.3f, -2.5f), new Vector3(1.2f, 0.6f, 0.7f), new Color(0.27f, 0.3f, 0.18f));
        B(new Vector3(3.2f, 0.62f, -2.5f), new Vector3(1.1f, 0.04f, 0.6f), new Color(0.2f, 0.2f, 0.2f), 0f, new Vector3(-25f, 0f, 0f));
        B(new Vector3(-3.1f, 0.3f, -2.6f), new Vector3(0.5f, 0.6f, 0.5f), metal);
        GameObject lantern = Props.Part(root, PrimitiveType.Cylinder, o + new Vector3(-3.1f, 0.75f, -2.6f), new Vector3(0.18f, 0.14f, 0.18f), new Color(1f, 0.85f, 0.55f), false, 3f);
        Light glow = Props.PointLight(root, o + new Vector3(-3.1f, 1.2f, -2.4f), new Color(1f, 0.78f, 0.5f), 1.8f, 7f);
        glow.cullingMask = 1 << Layer;
        lantern.AddComponent<Flicker>().target = glow;
        for (int k = 0; k < 2; k++)
            Props.Part(root, PrimitiveType.Capsule, o + new Vector3(-4.6f + k * 0.8f, 0.12f, -1.0f), new Vector3(0.55f, 0.9f, 0.2f), k == 0 ? new Color(0.12f, 0.2f, 0.14f) : new Color(0.25f, 0.1f, 0.1f), false, 0f, new Vector3(90f, 15f * k, 0f));
        for (int k = 0; k < 40; k++)   // paper all over the floor
            B(new Vector3(R(-7.5f, 7.5f), 0.01f, R(-2.8f, 4.5f)), new Vector3(0.22f, 0.004f, 0.3f), new Color(0.6f, 0.6f, 0.56f), 0f, new Vector3(0f, R(0f, 180f), 0f));
        // Ceiling tubes: most dead, one still on, one flickering.
        for (int k = -2; k <= 2; k++)
        {
            bool live = k == -1 || k == 1;
            GameObject tube = B(new Vector3(k * 3f, 3.6f, 0.4f), new Vector3(1.4f, 0.06f, 0.25f), live ? new Color(0.85f, 0.95f, 1f) : new Color(0.4f, 0.42f, 0.45f), live ? 2.2f : 0f);
            if (k == 1)
            {
                Light flick = Props.PointLight(root, o + new Vector3(k * 3f, 3.2f, 0.4f), new Color(0.85f, 0.95f, 1f), 1.6f, 7f);
                flick.cullingMask = 1 << Layer;
                tube.AddComponent<Flicker>().target = flick;
            }
        }
        // A dangling ceiling panel.
        B(new Vector3(-1.6f, 3.3f, 1.2f), new Vector3(1.2f, 0.04f, 0.6f), panel, 0f, new Vector3(28f, 10f, 0f));
    }

    // On: the heroes walk onto the shared stage and the line-up camera films them. Off: back to their own podiums.
    public void SetLineup(bool on)
    {
        if (pivots == null) return;
        if (homes == null) BuildLineup();
        Lineup = on;
        lineupStage.SetActive(on);
        lineupCam.enabled = on;
        int n = pivots.Length;
        for (int i = 0; i < n; i++)
        {
            pivots[i].position = on ? LineupSpot(i, n) : homes[i];
            if (cams[i]) cams[i].enabled = !on && cams[i].enabled;

        }
        if (on) foreach (Camera c in cams) if (c) c.enabled = false;
    }

    // Which hero is under a point of the line-up picture (0..1 across and up), or -1.
    public int HeroAt(Vector2 viewport)
    {
        if (!Lineup || !lineupCam) return -1;
        Ray ray = lineupCam.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f));
        if (Physics.Raycast(ray, out RaycastHit hit, 40f, 1 << Layer, QueryTriggerInteraction.Collide))
            for (int i = 0; i < pivots.Length; i++)
                if (hit.collider.transform == pivots[i]) return i;
        return -1;
    }

    // Where a hero's feet are in the line-up picture (0..1), for the name plates under them.
    public Vector2 FeetOnPicture(int i)
    {
        if (!lineupCam || pivots == null || i < 0 || i >= pivots.Length) return Vector2.zero;
        Vector3 v = lineupCam.WorldToViewportPoint(LineupSpot(i, pivots.Length));
        return new Vector2(v.x, v.y);
    }

    public static HeroShowcase Create(GameBootstrap game)
    {
        HeroShowcase s = new GameObject("Hero Showcase").AddComponent<HeroShowcase>();
        int n = HeroDef.All.Length;
        s.textures = new RenderTexture[n];
        s.cams = new Camera[n];
        s.pivots = new Transform[n];
        s.phase = new float[n];
        s.turned = new float[n];

        for (int i = 0; i < n; i++)
        {
            HeroDef h = HeroDef.All[i];
            Vector3 basePos = Origin + new Vector3(i * 40f, 0f, 0f);

            // Podium
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(s.transform, false);
            disc.transform.position = basePos + Vector3.down * 0.05f;
            disc.transform.localScale = new Vector3(1.8f, 0.05f, 1.8f);
            disc.GetComponent<Renderer>().material.color = new Color(0.08f, 0.07f, 0.07f);

            // Hero
            Transform pivot = new GameObject("Pivot " + h.name).transform;
            pivot.SetParent(s.transform, false);
            pivot.position = basePos;
            GameObject hero = game.BuildShowcaseHero(h, pivot);
            hero.transform.localPosition = Vector3.zero;
            s.pivots[i] = pivot;
            s.phase[i] = i * 1.3f;

            // Lights: warm key from the front-left, rim in the hero's color from behind
            AddLight(s.transform, basePos + new Vector3(-1.8f, 2.6f, 2.4f), new Color(1f, 0.92f, 0.85f), 3.2f, 7f);
            AddLight(s.transform, basePos + new Vector3(1.2f, 2.2f, -1.8f), Color.Lerp(h.cardColor, Color.white, 0.35f) * 1.6f, 4f, 6f);

            // Camera: slightly low, looking up a little, so the hero feels big
            Camera cam = new GameObject("Showcase Cam " + h.name).AddComponent<Camera>();
            cam.transform.SetParent(s.transform, false);
            cam.transform.position = basePos + new Vector3(0f, 0.85f, 4.1f);
            cam.transform.LookAt(basePos + Vector3.up * (h.height * 0.55f));
            cam.fieldOfView = 30f;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            Color bg = h.cardColor * 0.45f;
            bg.a = 1f;
            cam.backgroundColor = bg;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 20f;
            var rt = new RenderTexture(512, 640, 24) { antiAliasing = 4, name = "Showcase " + h.name };
            cam.targetTexture = rt;
            InkEffect ink = cam.gameObject.AddComponent<InkEffect>();
            ink.fadeWithFog = false;
            ink.vignette = 0f;
            ink.glow = false;
            ink.halftone = 0.3f;
            ink.misprint = 0f;
            cam.enabled = false;
            s.textures[i] = rt;
            s.cams[i] = cam;
        }

        SetLayer(s.gameObject, Layer);
        return s;
    }

    static void AddLight(Transform parent, Vector3 pos, Color color, float intensity, float range)
    {
        Light l = new GameObject("Showcase Light").AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.position = pos;
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.cullingMask = 1 << Layer;
    }

    public static void SetLayer(GameObject g, int layer)
    {
        g.layer = layer;
        foreach (Transform t in g.transform) SetLayer(t.gameObject, layer);
    }

    public void SetActive(bool on)
    {
        if (cams == null) return;
        if (on && Lineup) SetLineup(false);
        foreach (Camera c in cams) if (c) c.enabled = on;
        if (!on && lineupCam) { lineupCam.enabled = false; Lineup = false; if (lineupStage) lineupStage.SetActive(false); if (homes != null) for (int i = 0; i < pivots.Length; i++) pivots[i].position = homes[i]; }
    }

    void Update()
    {
        if (pivots == null) return;
        float t = Time.unscaledTime;
        if (Lineup)
        {
            int n = pivots.Length;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < n; i++)
            {
                if (!pivots[i]) continue;
                bool sel = i == selected, hov = i == hovered && !sel;
                // The chosen hero steps forward into the light and faces the camera; the others turn a little toward him.
                lift[i] = Mathf.MoveTowards(lift[i], sel ? 1f : hov ? 0.3f : 0f, dt * 3f);
                float ease = lift[i] * lift[i] * (3f - 2f * lift[i]);
                pivots[i].position = LineupSpot(i, n) + new Vector3(0f, 0f, 0.9f * ease);
                float toward = selected >= 0 && !sel ? Mathf.Sign(i - selected) * 14f : 0f;
                float yaw = Mathf.Lerp(toward + Mathf.Sin(t * 0.4f + phase[i]) * 4f, Mathf.Sin(t * 0.45f + phase[i]) * 6f, ease) + turned[i] * ease;
                pivots[i].rotation = Quaternion.Euler(0f, yaw, 0f);
                if (spots != null && spots[i]) spots[i].intensity = Mathf.MoveTowards(spots[i].intensity, sel ? 9f : hov ? 6f : selected >= 0 ? 2.5f : 4f, dt * 20f);
                if (plinths != null && plinths[i])
                {
                    Material m = plinths[i].GetComponent<Renderer>().material;
                    m.SetColor("_EmissionColor", HeroDef.All[i].accent * (sel ? 1.6f : hov ? 0.8f : 0.2f));
                }
            }
            return;
        }
        for (int i = 0; i < pivots.Length; i++)
        {
            if (!pivots[i]) continue;
            // A slow turn around a 3/4 angle toward the camera.
            float yaw = 22f + Mathf.Sin(t * 0.45f + phase[i]) * 9f + turned[i];
            pivots[i].rotation = Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
