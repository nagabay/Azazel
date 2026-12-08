using UnityEngine;

// Background music (Resources/Music). Every region has a fighting track and a calm track for its safe zone:
//   act0 / town0  the City         driving rock            act3 / town3  the Deep South   country
//   act1 / town1  the Suburbs      pop                     act4 / town4  the Desert       Native American flute and drums
//   act2 / town2  the Heartland    blues rock              act5 / town5  the Valley       West Coast hip-hop
//   casino / townCasino            electro swing           theme         the main menu
// One track fades out while the next fades in. A missing file simply means silence.
public class Music : MonoBehaviour
{
    public static float Volume = 0.55f;
    static Music instance;
    AudioSource a, b;
    bool useA;
    float fadeA, fadeB;     // 0..1: how far each track has faded in. The loudness on top of that is the player's music setting.
    string current;

    static Music Get()
    {
        if (instance) return instance;
        GameObject g = new GameObject("Music");
        DontDestroyOnLoad(g);
        instance = g.AddComponent<Music>();
        instance.a = instance.Make();
        instance.b = instance.Make();
        return instance;
    }

    AudioSource Make()
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.ignoreListenerPause = true;
        return s;
    }

    public static void Play(string key)
    {
        Music m = Get();
        if (m.current == key) return;
        m.current = key;
        AudioClip clip = string.IsNullOrEmpty(key) ? null : Resources.Load<AudioClip>("Music/" + key);
        m.useA = !m.useA;
        AudioSource next = m.useA ? m.a : m.b;
        next.clip = clip;
        if (clip) next.Play(); else next.Stop();
    }

    public static string StageKey(StageDef s, bool town) => s.side ? (town ? "townCasino" : "casino") : (town ? "town" : "act") + s.act;

    void Update()
    {
        float step = Time.unscaledDeltaTime * 1.1f;
        fadeA = Mathf.MoveTowards(fadeA, useA && a.clip ? 1f : 0f, step);
        fadeB = Mathf.MoveTowards(fadeB, !useA && b.clip ? 1f : 0f, step);
        // The music slider acts at once and on the music alone: effects and voices have their own.
        a.volume = fadeA * Volume * GameAudio.Music;
        b.volume = fadeB * Volume * GameAudio.Music;
        AudioSource off = useA ? b : a;
        if ((useA ? fadeB : fadeA) <= 0f && off.isPlaying) off.Stop();
    }
}
