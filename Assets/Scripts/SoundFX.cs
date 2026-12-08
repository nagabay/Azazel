using System.Collections.Generic;
using UnityEngine;

// Placeholder sound effects, synthesized in code at startup (no audio files needed yet).
// Swap any of them for a real recording later: assign an AudioClip to the same field.
public static class SoundFX
{
    public static AudioClip Rifle, Pistol, Swing, Hit, Die, Explosion, Zap, Coin, Loot, Portal, LevelUp, Roar, Hurt, Potion, Charm, Click;

    const int Rate = 44100;
    static readonly List<AudioSource> pool = new List<AudioSource>();
    static readonly Dictionary<AudioClip, float> lastPlayed = new Dictionary<AudioClip, float>();
    static GameObject host;
    static System.Random rng = new System.Random(7);

    public static void Init()
    {
        if (host) return;
        host = new GameObject("Sound FX");
        Object.DontDestroyOnLoad(host);
        if (!Object.FindFirstObjectByType<AudioListener>() && Camera.main) Camera.main.gameObject.AddComponent<AudioListener>();
        for (int i = 0; i < 16; i++)
        {
            AudioSource s = host.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            pool.Add(s);
        }

        Rifle = Make("Rifle", 0.18f, (t, n) => (Noise() * 0.8f + Sin(90f, t) * 0.6f) * Env(t, 0.002f, 0.16f));
        Pistol = Make("Pistol", 0.12f, (t, n) => (Noise() * 0.7f + Sin(160f, t) * 0.4f) * Env(t, 0.001f, 0.1f));
        Swing = Make("Swing", 0.25f, (t, n) => Noise() * 0.5f * Mathf.Sin(Mathf.PI * t / 0.25f) * Mathf.Sin(Mathf.PI * t / 0.25f));
        Hit = Make("Hit", 0.12f, (t, n) => (Sin(110f - t * 400f, t) * 0.9f + Noise() * 0.3f) * Env(t, 0.001f, 0.1f));
        Die = Make("Die", 0.35f, (t, n) => (Saw(140f - t * 250f, t) * 0.5f + Noise() * 0.2f) * Env(t, 0.01f, 0.3f));
        Explosion = Make("Explosion", 0.9f, (t, n) => (LowNoise(t) * 1f + Sin(50f, t) * 0.5f) * Env(t, 0.005f, 0.85f));
        Zap = Make("Zap", 0.22f, (t, n) => Square(900f + 600f * Mathf.Sin(t * 120f), t) * 0.35f * Env(t, 0.001f, 0.2f));
        Coin = Make("Coin", 0.25f, (t, n) => (Sin(t < 0.07f ? 1320f : 1760f, t)) * 0.4f * Env(t, 0.001f, 0.24f));
        Loot = Make("Loot", 0.5f, (t, n) => (Sin(880f, t) + Sin(1320f, t) * (t > 0.12f ? 1f : 0f) + Sin(1760f, t) * (t > 0.24f ? 1f : 0f)) * 0.22f * Env(t, 0.001f, 0.48f));
        Portal = Make("Portal", 0.8f, (t, n) => (Sin(200f + t * 900f, t) * 0.4f + Sin(203f + t * 905f, t) * 0.3f) * Mathf.Sin(Mathf.PI * t / 0.8f));
        LevelUp = Make("LevelUp", 0.9f, (t, n) =>
        {
            float[] notes = { 523f, 659f, 784f, 1047f };
            int k = Mathf.Min(3, (int)(t / 0.15f));
            return (Sin(notes[k], t) * 0.4f + Sin(notes[k] * 2f, t) * 0.1f) * Env(t, 0.005f, 0.88f);
        });
        Roar = Make("Roar", 1.1f, (t, n) => (Saw(70f + 8f * Mathf.Sin(t * 30f), t) * 0.5f + LowNoise(t) * 0.5f) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t / 1.1f)));
        Hurt = Make("Hurt", 0.15f, (t, n) => (Sin(220f - t * 600f, t) * 0.6f + Noise() * 0.15f) * Env(t, 0.002f, 0.14f));
        Potion = Make("Potion", 0.4f, (t, n) => Sin(400f + 300f * Mathf.Abs(Mathf.Sin(t * 40f)), t) * 0.3f * Env(t, 0.01f, 0.38f));
        Charm = Make("Charm", 0.6f, (t, n) => (Sin(1200f + 200f * Mathf.Sin(t * 25f), t) * 0.2f + Sin(1800f, t) * 0.1f) * Env(t, 0.02f, 0.58f));
        Click = Make("Click", 0.05f, (t, n) => Sin(1500f, t) * 0.25f * Env(t, 0.001f, 0.04f));

        // A recording in Resources/Sfx/<Name> replaces the synthesized placeholder of the same name. Take the file away and the placeholder is back.
        Recorded(ref Rifle, "Rifle"); Recorded(ref Pistol, "Pistol"); Recorded(ref Swing, "Swing"); Recorded(ref Hit, "Hit"); Recorded(ref Die, "Die");
        Recorded(ref Explosion, "Explosion"); Recorded(ref Zap, "Zap"); Recorded(ref Coin, "Coin"); Recorded(ref Loot, "Loot"); Recorded(ref Portal, "Portal");
        Recorded(ref LevelUp, "LevelUp"); Recorded(ref Roar, "Roar"); Recorded(ref Hurt, "Hurt"); Recorded(ref Potion, "Potion"); Recorded(ref Charm, "Charm");
        Recorded(ref Click, "Click");
    }

    static void Recorded(ref AudioClip clip, string name)
    {
        AudioClip real = Resources.Load<AudioClip>("Sfx/" + name);
        if (real) clip = real;
    }

    public static void Play(AudioClip clip, Vector3 where, float volume = 1f)
    {
        if (!clip || !host) return;
        if (lastPlayed.TryGetValue(clip, out float last) && Time.unscaledTime - last < 0.045f) return;   // no machine-gun stacking
        lastPlayed[clip] = Time.unscaledTime;

        // Quieter the further it is from the camera's target.
        float v = volume * GameAudio.Sfx;   // the player's sound-effects setting
        if (Camera.main)
        {
            float d = Vector3.Distance(Camera.main.transform.position, where);
            v *= Mathf.Clamp01(1.4f - d / 60f);
        }
        if (v <= 0.01f) return;

        AudioSource src = null;
        foreach (AudioSource s in pool) if (!s.isPlaying) { src = s; break; }
        if (!src) src = pool[0];
        src.pitch = 0.94f + (float)rng.NextDouble() * 0.12f;
        src.PlayOneShot(clip, v);
    }

    // The sound of each hero's skill.
    public static void PlaySkill(CombatStyle style, int skill, Vector3 where)
    {
        switch (style)
        {
            case CombatStyle.Melee: Play(skill == 3 ? Roar : Swing, where, skill == 3 ? 0.6f : 0.8f); break;
            case CombatStyle.Ranged: Play(skill == 1 ? Swing : skill == 2 ? Swing : Rifle, where, 0.7f); break;
            case CombatStyle.Summoner: Play(skill == 1 ? Click : Zap, where, 0.7f); break;
            case CombatStyle.Manipulator: Play(skill == 0 ? Pistol : skill == 3 ? LevelUp : Charm, where, skill == 3 ? 0.5f : 0.7f); break;
        }
    }

    // ---------------- Synthesis ----------------

    delegate float Wave(float t, int n);

    static AudioClip Make(string name, float seconds, Wave f)
    {
        int count = Mathf.CeilToInt(seconds * Rate);
        var data = new float[count];
        for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(f(i / (float)Rate, i), -1f, 1f);
        AudioClip clip = AudioClip.Create(name, count, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float Sin(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);
    static float Saw(float hz, float t) => 2f * (t * hz - Mathf.Floor(0.5f + t * hz));
    static float Square(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t) >= 0f ? 1f : -1f;
    static float Noise() => (float)rng.NextDouble() * 2f - 1f;

    static float lowState;
    static float LowNoise(float t)
    {
        lowState = Mathf.Lerp(lowState, Noise(), 0.08f);
        return lowState * 3f;
    }

    // Quick attack, then an exponential-ish fade over `decay` seconds.
    static float Env(float t, float attack, float decay)
    {
        if (t < attack) return t / attack;
        float k = (t - attack) / Mathf.Max(decay, 0.001f);
        return k >= 1f ? 0f : (1f - k) * (1f - k);
    }
}
