using UnityEngine;

// The drawn effects of the game: fire, smoke, sparks, flashes, comic impact stars, shock rings, glowing ground, portal swirls.
// Everything here is painted in code (no art files) in the game's comic style: hard-edged shapes in two tones, not soft realistic fog.
// Particles of one kind all live in one shared pool, so a firefight costs a handful of draw calls instead of hundreds of objects.
//   Fx.Flash / Sparks / Smoke / Flames / Star / Embers   one-off bursts
//   Fx.Quad                                              a flat picture in the world: a shock ring, a sword arc, light spilling on the road
//   FireFx, SmolderFx, VortexFx (components)             things that keep burning, smouldering or swirling
public static class Fx
{
    const int Size = 128;
    static Texture2D glowTex, puffTex, flameTex, starTex, ringTex, swirlTex, slashTex, discTex;
    static ParticleSystem glow, sparks, smoke, flames, stars;
    static Shader shader;
    static Mesh quad;

    // ---------------- Pictures ----------------

    static Texture2D Paint(string name, System.Func<float, float, Color> f)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                px[y * Size + x] = f((x + 0.5f) / Size, (y + 0.5f) / Size);
        tex.SetPixels(px);
        tex.Apply(true, true);
        return tex;
    }

    static float Edge(float d, float width = 0.012f) => Mathf.Clamp01(0.5f - d / width);   // 1 inside (d < 0), 0 outside, a pixel of softness

    public static Texture2D GlowTex => glowTex ? glowTex : glowTex = Paint("Fx Glow", (u, v) =>
    {
        float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
        float a = Mathf.Clamp01(1f - r);
        return new Color(1f, 1f, 1f, a * a);
    });

    // A solid disc with a soft rim: light lying on the ground.
    public static Texture2D DiscTex => discTex ? discTex : discTex = Paint("Fx Disc", (u, v) =>
    {
        float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
        return new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.25f, 1f, r)));
    });

    // A comic cloud: a clump of circles, lit from the upper left, with an inked edge.
    public static Texture2D PuffTex => puffTex ? puffTex : puffTex = Paint("Fx Puff", (u, v) =>
    {
        float[] c = { 0.5f, 0.5f, 0.27f, 0.33f, 0.6f, 0.19f, 0.68f, 0.58f, 0.2f, 0.42f, 0.33f, 0.2f, 0.64f, 0.36f, 0.19f, 0.36f, 0.68f, 0.15f };
        float d = 1f;
        for (int i = 0; i < c.Length; i += 3)
            d = Mathf.Min(d, Mathf.Sqrt((u - c[i]) * (u - c[i]) + (v - c[i + 1]) * (v - c[i + 1])) - c[i + 2]);
        float a = Edge(d);
        float tone = d > -0.035f ? 0.3f : (v - u * 0.6f) > 0.12f ? 1f : 0.74f;
        return new Color(tone, tone, tone, a);
    });

    // A tongue of flame: a teardrop with a brighter heart.
    public static Texture2D FlameTex => flameTex ? flameTex : flameTex = Paint("Fx Flame", (u, v) =>
    {
        float Drop(float scale)
        {
            float t = Mathf.Clamp01((v - 0.3f) / 0.66f);
            float bend = Mathf.Sin(t * 3.1f) * 0.05f;
            float r = 0.26f * scale * (1f - t * t);
            float dx = u - 0.5f - bend, dy = v - Mathf.Lerp(0.3f, 0.96f, t);
            if (v < 0.3f) return Mathf.Sqrt(dx * dx + (v - 0.3f) * (v - 0.3f)) - 0.26f * scale;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }
        float a = Edge(Drop(1f));
        float tone = Drop(0.55f) < 0f ? 1f : 0.72f;
        return new Color(tone, tone, tone, a);
    });

    // The spiky burst a comic draws where something hits.
    public static Texture2D StarTex => starTex ? starTex : starTex = Paint("Fx Star", (u, v) =>
    {
        float x = u - 0.5f, y = v - 0.5f;
        float r = Mathf.Sqrt(x * x + y * y), ang = Mathf.Atan2(y, x);
        float k = ang / (Mathf.PI * 2f) * 9f;
        float tri = Mathf.Abs(k - Mathf.Floor(k) - 0.5f) * 2f;                       // 1 between the points, 0 on a point
        float reach = Mathf.Lerp(0.47f, 0.2f, tri) * (0.82f + 0.18f * Mathf.Sin(Mathf.Floor(k) * 2.4f));
        return new Color(1f, 1f, 1f, Edge(r - reach) * Mathf.Lerp(1f, 0.82f, Mathf.InverseLerp(0.1f, 0.3f, r)));
    });

    // A shock ring: a hard leading edge with a wake fading inward.
    public static Texture2D RingTex => ringTex ? ringTex : ringTex = Paint("Fx Ring", (u, v) =>
    {
        float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
        float lead = Edge(r - 0.96f, 0.02f) * Edge(0.86f - r, 0.02f);
        float wake = r < 0.86f ? Mathf.Pow(Mathf.Clamp01((r - 0.45f) / 0.41f), 2.2f) * 0.45f : 0f;
        return new Color(1f, 1f, 1f, Mathf.Max(lead, wake));
    });

    // Three arms winding into a bright middle: the inside of a gate.
    public static Texture2D SwirlTex => swirlTex ? swirlTex : swirlTex = Paint("Fx Swirl", (u, v) =>
    {
        float x = u - 0.5f, y = v - 0.5f;
        float r = Mathf.Sqrt(x * x + y * y) * 2f, ang = Mathf.Atan2(y, x);
        float arm = 0.5f + 0.5f * Mathf.Sin(ang * 3f + r * 9f);
        arm = Mathf.SmoothStep(0.35f, 0.75f, arm);
        float rim = Mathf.Clamp01((1f - r) * 5f);
        float heart = Mathf.Clamp01(1f - r * 2.6f);
        return new Color(1f, 1f, 1f, Mathf.Clamp01(arm * (0.25f + 0.75f * (1f - r)) + heart * heart) * rim);
    });

    // The sweep of a blade or a hammer: a crescent, thick in the middle, pointed at both ends. It opens toward +v.
    public static Texture2D SlashTex => slashTex ? slashTex : slashTex = Paint("Fx Slash", (u, v) =>
    {
        float x = u - 0.5f, y = v - 0.02f;                                         // the swing's centre sits at the bottom edge
        float r = Mathf.Sqrt(x * x + y * y), ang = Mathf.Atan2(x, y);              // 0 = straight ahead
        float side = Mathf.Clamp01(1f - Mathf.Abs(ang) / 1.25f);
        float outer = 0.49f, inner = outer - 0.17f * side;
        float a = Edge(r - outer, 0.02f) * Mathf.Clamp01((r - inner) / (outer - inner + 0.001f));
        return new Color(1f, 1f, 1f, a * a * (side > 0f ? 1f : 0f));
    });

    // ---------------- Materials ----------------

    static Shader FxShader
    {
        get
        {
            if (!shader) shader = Resources.Load<Shader>("Shaders/AzazelFx");
            if (!shader || !shader.isSupported) shader = Shader.Find("Sprites/Default");
            return shader;
        }
    }

    public static Material Mat(Texture2D tex, bool additive, float boost = 1f)
    {
        Material m = new Material(FxShader) { name = tex.name + (additive ? " (light)" : " (paint)"), mainTexture = tex };
        if (m.HasProperty("_Src"))
        {
            m.SetFloat("_Src", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_Dst", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_Boost", boost);
        }
        m.enableInstancing = true;
        m.renderQueue = additive ? 3100 : 3050;
        return m;
    }

    // ---------------- Particle pools ----------------

    static Gradient Fade(params (float t, Color c)[] keys)
    {
        var g = new Gradient();
        var ck = new GradientColorKey[keys.Length];
        var ak = new GradientAlphaKey[keys.Length];
        for (int i = 0; i < keys.Length; i++) { ck[i] = new GradientColorKey(keys[i].c, keys[i].t); ak[i] = new GradientAlphaKey(keys[i].c.a, keys[i].t); }
        g.SetKeys(ck, ak);
        return g;
    }

    static ParticleSystem Pool(string name, Texture2D tex, bool additive, float gravity, AnimationCurve size, Gradient color, float stretch = 0f, float boost = 1f)
    {
        GameObject go = new GameObject("Fx " + name);
        Object.DontDestroyOnLoad(go);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 3000;
        main.gravityModifier = gravity;
        main.startSpeed = 0f;
        var em = ps.emission; em.enabled = false;
        var sh = ps.shape; sh.enabled = false;
        var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, size);
        var col = ps.colorOverLifetime; col.enabled = true; col.color = color;
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Mat(tex, additive, boost);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (stretch > 0f) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = stretch; r.lengthScale = 1f; }
        ps.Play();
        return ps;
    }

    static void Ready()
    {
        if (glow) return;
        Color w = Color.white, clear = new Color(1f, 1f, 1f, 0f);
        glow = Pool("Glow", GlowTex, true, 0f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f), Fade((0f, w), (1f, clear)), 0f, 1.6f);
        sparks = Pool("Sparks", GlowTex, true, 1.6f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f), Fade((0f, w), (0.7f, w), (1f, clear)), 0.09f, 2.2f);
        smoke = Pool("Smoke", PuffTex, false, -0.05f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.25f, 0.85f), new Keyframe(1f, 1.25f)),
            Fade((0f, new Color(1f, 1f, 1f, 0.95f)), (0.55f, new Color(1f, 1f, 1f, 0.85f)), (1f, clear)));
        // A flame is born nearly white, burns through yellow and orange and dies dark red.
        flames = Pool("Flames", FlameTex, false, -0.25f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.15f)),
            Fade((0f, new Color(1f, 0.97f, 0.75f, 1f)), (0.3f, new Color(1f, 0.78f, 0.25f, 1f)), (0.7f, new Color(1f, 0.42f, 0.1f, 0.95f)), (1f, new Color(0.7f, 0.12f, 0.05f, 0f))), 0f, 1.5f);
        stars = Pool("Stars", StarTex, true, 0f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.8f)), Fade((0f, w), (0.5f, w), (1f, clear)), 0f, 1.5f);
    }

    static void Emit(ParticleSystem ps, Vector3 pos, Vector3 velocity, float size, float life, Color color, float rotation = 0f, float spin = 0f)
    {
        var p = new ParticleSystem.EmitParams { position = pos, velocity = velocity, startSize = size, startLifetime = life, startColor = color, rotation = rotation, angularVelocity = spin };
        ps.Emit(p, 1);
    }

    // ---------------- One-off bursts ----------------

    // A blink of light.
    public static void Flash(Vector3 pos, Color color, float size, float life = 0.12f)
    {
        Ready();
        Emit(glow, pos, Vector3.zero, size, life, color);
    }

    // Bright streaks thrown out from a point. `along` pushes them one way (zero: every way, upward).
    public static void Sparks(Vector3 pos, Color color, int count, float speed, Vector3 along = default, float size = 0.09f)
    {
        Ready();
        for (int i = 0; i < count; i++)
        {
            Vector3 v = Random.onUnitSphere;
            v.y = Mathf.Abs(v.y);
            v = (v + along * 1.5f).normalized * Random.Range(speed * 0.45f, speed);
            Emit(sparks, pos, v, size * Random.Range(0.7f, 1.3f), Random.Range(0.18f, 0.42f), color);
        }
    }

    // Clouds that swell and thin out. `drift` is where they go (they also rise a little by themselves).
    public static void Smoke(Vector3 pos, int count, float size, Color color, float spread = 0.4f, Vector3 drift = default, float life = 0.9f)
    {
        Ready();
        for (int i = 0; i < count; i++)
        {
            Vector3 off = Random.insideUnitSphere * spread;
            Vector3 v = drift + new Vector3(off.x, Mathf.Abs(off.y) + 0.3f, off.z) * 1.4f;
            Emit(smoke, pos + off, v, size * Random.Range(0.7f, 1.25f), life * Random.Range(0.7f, 1.2f), color,
                Random.Range(0f, 360f), Random.Range(-40f, 40f));
        }
    }

    // Tongues of fire. `outward` > 0 throws them away from the middle (a blast); 0 lets them rise (a fire).
    public static void Flames(Vector3 pos, int count, float size, float spread, float outward = 0f, float life = 0.55f, Color? tint = null)
    {
        Ready();
        Color c = tint ?? Color.white;
        for (int i = 0; i < count; i++)
        {
            Vector2 d = Random.insideUnitCircle;
            Vector3 off = new Vector3(d.x, 0f, d.y) * spread;
            Vector3 v = new Vector3(d.x, 0f, d.y) * outward + Vector3.up * Random.Range(0.9f, 1.9f) * (outward > 0f ? 1.6f : 1f);
            Emit(flames, pos + off, v, size * Random.Range(0.65f, 1.2f), life * Random.Range(0.7f, 1.25f), c, Random.Range(-14f, 14f));
        }
    }

    // The comic burst where something lands.
    public static void Star(Vector3 pos, Color color, float size, float life = 0.14f)
    {
        Ready();
        Emit(stars, pos, Vector3.zero, size, life, color, Random.Range(0f, 360f), Random.Range(-120f, 120f));
        Emit(stars, pos, Vector3.zero, size * 0.55f, life * 0.8f, Color.white, Random.Range(0f, 360f));
    }

    // Slow glowing motes that float up: from fires, cracks, gates.
    public static void Embers(Vector3 pos, Color color, int count, float spread, float rise = 1.4f)
    {
        Ready();
        for (int i = 0; i < count; i++)
        {
            Vector2 d = Random.insideUnitCircle * spread;
            Vector3 v = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(rise * 0.6f, rise * 1.3f), Random.Range(-0.4f, 0.4f));
            Emit(glow, pos + new Vector3(d.x, 0f, d.y), v, Random.Range(0.07f, 0.14f), Random.Range(0.9f, 1.8f), color);
        }
    }

    // A mote flying a set course (the specks a gate draws in).
    public static void Mote(Vector3 pos, Vector3 velocity, Color color, float size, float life)
    {
        Ready();
        Emit(glow, pos, velocity, size, life, color);
    }

    // ---------------- Flat pictures in the world ----------------

    static Mesh QuadMesh
    {
        get
        {
            if (quad) return quad;
            quad = new Mesh { name = "Fx Quad" };
            quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            quad.RecalculateBounds();
            return quad;
        }
    }

    static readonly System.Collections.Generic.Dictionary<(Texture2D, bool), Material> quadMats = new System.Collections.Generic.Dictionary<(Texture2D, bool), Material>();

    static Material QuadMat(Texture2D tex, bool additive)
    {
        if (quadMats.TryGetValue((tex, additive), out Material m) && m) return m;
        m = Mat(tex, additive, additive ? 1.5f : 1f);
        quadMats[(tex, additive)] = m;
        return m;
    }

    // A picture lying flat on the ground (texture "up" = the object's forward), or standing if `rotation` tips it.
    // With life > 0 it grows from sizeFrom to sizeTo while fading, then removes itself. With life <= 0 it stays (see FxQuad to animate it).
    public static FxQuad Quad(Texture2D tex, bool additive, Vector3 pos, Quaternion rotation, Vector2 sizeFrom, Vector2 sizeTo, Color color, float life, Transform parent = null)
    {
        GameObject g = new GameObject("Fx " + tex.name);
        if (parent) g.transform.SetParent(parent, false);
        g.transform.position = pos;
        g.transform.rotation = rotation;
        g.AddComponent<MeshFilter>().sharedMesh = QuadMesh;
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = QuadMat(tex, additive);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        FxQuad q = g.AddComponent<FxQuad>();
        q.Init(r, sizeFrom, sizeTo, color, life);
        return q;
    }

    // A ring racing outward over the ground.
    public static void Shockwave(Vector3 center, float radius, Color color, float life = 0.3f)
    {
        Vector3 p = new Vector3(center.x, GroundHeight.Y(center) + 0.16f, center.z);     // above the pavement as well as the road
        Quad(RingTex, true, p, Quaternion.identity, Vector2.one * Mathf.Min(0.6f, radius), Vector2.one * radius * 2f, color, life);
        Quad(DiscTex, true, p, Quaternion.identity, Vector2.one * radius * 1.2f, Vector2.one * radius * 1.9f, new Color(color.r, color.g, color.b, 0.3f), life * 0.7f);
    }

    // ---------------- A blink over the whole screen (stepping through a gate) ----------------

    public static void ScreenFlash(Color color, float seconds = 0.7f) => FxScreen.Flash(color, seconds);
}

// One flat effect picture: grows, fades, spins, pulses.
public class FxQuad : MonoBehaviour
{
    public float spin;              // degrees a second around its own up
    public float pulse, pulseSpeed = 3f;   // brightness wobble for things that stay
    MeshRenderer r;
    MaterialPropertyBlock block;
    Vector2 from, to;
    Color color;
    float life, age, seed;
    static readonly int ColorId = Shader.PropertyToID("_Color");

    public void Init(MeshRenderer renderer, Vector2 sizeFrom, Vector2 sizeTo, Color c, float seconds)
    {
        r = renderer;
        from = sizeFrom; to = sizeTo; color = c; life = seconds;
        seed = Random.value * 10f;
        block = new MaterialPropertyBlock();
        Apply(0f);
    }

    public void SetColor(Color c) { color = c; Apply(life > 0f ? age / life : 0f); }

    void Apply(float k)
    {
        Vector2 s = Vector2.Lerp(from, to, 1f - (1f - k) * (1f - k));
        transform.localScale = new Vector3(s.x, 1f, s.y);
        Color c = color;
        if (life > 0f) c.a *= 1f - k * k;
        else if (pulse > 0f) c.a *= Mathf.Lerp(1f - pulse, 1f, Mathf.PerlinNoise(Time.time * pulseSpeed, seed));
        block.SetColor(ColorId, c);
        r.SetPropertyBlock(block);
    }

    void Update()
    {
        if (spin != 0f) transform.Rotate(0f, spin * Time.deltaTime, 0f, Space.Self);
        if (life > 0f)
        {
            age += Time.deltaTime;
            if (age >= life) { Destroy(gameObject); return; }
            Apply(age / life);
        }
        else if (pulse > 0f) Apply(0f);
    }
}

// A fire that keeps burning: tongues of flame, embers drifting up, a little smoke, light flickering on the ground.
public class FireFx : MonoBehaviour
{
    public float size = 1f;
    public bool smoke = true;
    public Light lamp;
    public float aboveGround;       // how high over the ground the flames start (a barrel's rim, a fire pit's stones)
    float flameDue, emberDue, smokeDue, baseIntensity;
    FxQuad pool;

    void Start()
    {
        // By day a fire lights little: under a high sun its glow on the ground and its lamp are held back, at night they are full.
        float dark = Mathf.Lerp(0.1f, 1f, Mathf.InverseLerp(0.62f, 1f, InkEffect.StageExposure));
        if (lamp) baseIntensity = lamp.intensity;      // (the safe zone has already turned its lamps down for the day)
        Vector3 p = transform.position;
        pool = Fx.Quad(Fx.DiscTex, true, new Vector3(p.x, p.y - aboveGround + 0.06f, p.z), Quaternion.identity,
            Vector2.one * 5f * size, Vector2.one * 5f * size, new Color(1f, 0.5f, 0.15f, 0.22f * dark), 0f, transform);
        pool.pulse = 0.45f;
        pool.pulseSpeed = 6f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 p = transform.position;
        flameDue -= dt;
        while (flameDue <= 0f) { flameDue += 0.045f; Fx.Flames(p, 1, 0.75f * size, 0.22f * size, 0f, 0.6f); }
        emberDue -= dt;
        if (emberDue <= 0f) { emberDue = Random.Range(0.08f, 0.25f); Fx.Embers(p + Vector3.up * 0.4f * size, new Color(1f, 0.6f, 0.2f), 1, 0.25f * size, 1.8f); }
        smokeDue -= dt;
        if (smoke && smokeDue <= 0f) { smokeDue = Random.Range(0.25f, 0.45f); Fx.Smoke(p + Vector3.up * 1.1f * size, 1, 0.7f * size, new Color(0.2f, 0.19f, 0.2f, 0.55f), 0.12f, Vector3.up * 0.9f, 1.8f); }
        if (lamp) lamp.intensity = baseIntensity * (0.75f + 0.5f * Mathf.PerlinNoise(Time.time * 7f, p.x));
    }
}

// A crack in the road that is alive: embers climb out of it, heat shimmers over it, now and then a breath of smoke.
public class SmolderFx : MonoBehaviour
{
    public float length = 6f, yaw;
    public Color color = new Color(1f, 0.45f, 0.1f);
    float emberDue, smokeDue;

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        emberDue -= dt;
        if (emberDue <= 0f)
        {
            emberDue = Random.Range(0.12f, 0.4f);
            Vector3 along = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * Random.Range(-length * 0.5f, length * 0.5f);
            Fx.Embers(transform.position + along + Vector3.up * 0.1f, color, 1, 0.3f, 1.1f);
        }
        smokeDue -= dt;
        if (smokeDue <= 0f)
        {
            smokeDue = Random.Range(1.2f, 3f);
            Vector3 along = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * Random.Range(-length * 0.4f, length * 0.4f);
            Fx.Smoke(transform.position + along + Vector3.up * 0.2f, 1, 0.8f, new Color(0.12f, 0.1f, 0.1f, 0.4f), 0.15f, Vector3.up * 0.7f, 2.2f);
        }
    }
}

// The inside of a gate: two swirls turning against each other, specks of light drawn into the middle.
public class VortexFx : MonoBehaviour
{
    public float radius = 1.1f;
    FxQuad front, back, halo;
    Color color = Color.white;
    float moteDue;

    public static VortexFx Create(Transform parent, Vector3 localPos, float radius)
    {
        GameObject g = new GameObject("Vortex");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        VortexFx v = g.AddComponent<VortexFx>();
        v.radius = radius;
        Quaternion stand = Quaternion.Euler(90f, 0f, 0f);       // the flat picture stood up, facing along the parent's forward
        Vector2 s = Vector2.one * radius * 2.1f;
        v.back = Fx.Quad(Fx.DiscTex, false, Vector3.zero, Quaternion.identity, s * 0.98f, s * 0.98f, new Color(0.02f, 0.01f, 0.04f, 0.92f), 0f, g.transform);
        v.front = Fx.Quad(Fx.SwirlTex, true, Vector3.zero, Quaternion.identity, s, s, Color.white, 0f, g.transform);
        v.halo = Fx.Quad(Fx.SwirlTex, true, Vector3.zero, Quaternion.identity, s * 1.25f, s * 1.25f, Color.white, 0f, g.transform);
        foreach (FxQuad q in new[] { v.back, v.front, v.halo }) { q.transform.localPosition = Vector3.zero; q.transform.localRotation = stand; }
        v.back.transform.localPosition = new Vector3(0f, 0f, 0.02f);
        v.front.spin = 140f;
        v.halo.spin = -55f;
        return v;
    }

    public void SetColor(Color c, bool open)
    {
        color = c;
        if (front) front.SetColor(new Color(c.r, c.g, c.b, open ? 1f : 0.55f));
        if (halo) halo.SetColor(new Color(c.r, c.g, c.b, open ? 0.45f : 0.2f));
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        moteDue -= dt;
        if (moteDue > 0f) return;
        moteDue = 0.05f;
        // A speck starts on the rim and is pulled to the middle along a curve.
        float a = Random.Range(0f, Mathf.PI * 2f);
        Vector3 rim = transform.TransformPoint(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius * 1.25f);
        Vector3 inward = transform.position - rim;
        Vector3 swirl = Vector3.Cross(inward, transform.forward).normalized * inward.magnitude * 0.9f;
        Fx.Mote(rim, (inward + swirl) * 1.3f, color, Random.Range(0.08f, 0.16f), 0.7f);
    }
}

// A colour over the whole screen that fades away: the blink of stepping through a gate.
public class FxScreen : MonoBehaviour
{
    static FxScreen instance;
    static Texture2D white;
    Color color;
    float life = 1f, age = 10f;

    public static void Flash(Color c, float seconds)
    {
        if (!instance)
        {
            GameObject g = new GameObject("Fx Screen");
            DontDestroyOnLoad(g);
            instance = g.AddComponent<FxScreen>();
        }
        instance.color = c;
        instance.life = Mathf.Max(0.05f, seconds);
        instance.age = 0f;
    }

    void Update() => age += Time.unscaledDeltaTime;

    void OnGUI()
    {
        if (age >= life || Event.current.type != EventType.Repaint) return;
        if (!white) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
        float k = age / life;
        Color c = color;
        c.a *= (1f - k) * (1f - k);
        GUI.depth = -1000;
        Color keep = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), white);
        GUI.color = keep;
    }
}

// Something climbing out of a crack in the road: it comes up out of the ground, thin and stretched at first,
// with fire and cinders around its feet, and reaches its full size in under half a second.
public class ClimbOut : MonoBehaviour
{
    Vector3 full;
    float t;

    void Start()
    {
        full = transform.localScale;
        transform.localScale = new Vector3(full.x * 0.5f, full.y * 0.1f, full.z * 0.5f);
        Vector3 p = transform.position;
        Fx.Flames(new Vector3(p.x, GroundHeight.Y(p) + 0.15f, p.z), 5, 0.6f, 0.4f, 0.8f, 0.45f);
        Fx.Smoke(new Vector3(p.x, GroundHeight.Y(p) + 0.4f, p.z), 2, 0.7f, new Color(0.12f, 0.09f, 0.09f, 0.75f), 0.3f, Vector3.up * 0.8f, 0.9f);
    }

    void Update()
    {
        t += Time.deltaTime / 0.42f;
        float k = Mathf.Clamp01(t);
        float rise = 1f - (1f - k) * (1f - k);
        float overshoot = 1f + 0.12f * Mathf.Sin(k * Mathf.PI);        // a stretch as it pulls free
        transform.localScale = new Vector3(full.x * Mathf.Lerp(0.5f, 1f, rise), full.y * Mathf.Lerp(0.1f, 1f, rise) * overshoot, full.z * Mathf.Lerp(0.5f, 1f, rise));
        if (k < 1f) return;
        transform.localScale = full;
        Destroy(this);
    }
}
