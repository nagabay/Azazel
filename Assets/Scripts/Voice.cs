using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Spoken lines and the timing of their subtitles.
//     Voice.Say("healer_heal", "Doc", "There. Good as new.");
// The recording is Resources/Voice/<key> (any sound file Unity reads). Next to it there may be a cue sheet,
// Resources/Voice/<key>_cues.txt, one phrase per line:     start  end  text      (seconds:  0.00 1.85 There.)
// With a cue sheet every phrase appears exactly when it is spoken. Without one the line is cut into phrases and the
// recording's length is shared out between them by how long they are. Inside a phrase the words light up as they are said.
// The subtitle is read off the playback position of the sound itself, not off a timer: if the sound starts late or the
// frame rate drops, the text stays with the voice, and it is gone the moment the voice ends.
// A line with no recording yet is shown at reading speed, without sound. GameUI.Subtitles.cs draws what this class reports.
public class Voice : MonoBehaviour
{
    public class Cue
    {
        public float start, end;
        public string[] words;
        public float[] wordAt;      // when each word is spoken
    }

    class Line
    {
        public string speaker;
        public AudioClip clip;
        public List<Cue> cues;
        public float length;
    }

    const float ReadingSpeed = 15f;     // characters per second, for lines with no recording
    const float FadeIn = 0.1f, FadeOut = 0.08f;

    static Voice instance;
    AudioSource source;
    readonly Queue<Line> queue = new Queue<Line>();
    Line current;
    float silentClock;

    // What the subtitle shows right now.
    public static bool Active { get; private set; }
    public static string Speaker { get; private set; }
    public static string Spoken { get; private set; }      // the words of the phrase already said
    public static string Upcoming { get; private set; }    // the rest of the phrase
    public static float Alpha { get; private set; }
    public static float Position { get; private set; }     // seconds into the line, from the sound itself
    public static bool Speaking => instance && (instance.current != null || instance.queue.Count > 0);

    static Voice Get()
    {
        if (instance) return instance;
        GameObject g = new GameObject("Voice");
        DontDestroyOnLoad(g);
        instance = g.AddComponent<Voice>();
        instance.source = g.AddComponent<AudioSource>();
        instance.source.playOnAwake = false;
        instance.source.loop = false;
        instance.source.spatialBlend = 0f;
        instance.source.ignoreListenerPause = true;
        return instance;
    }

    public static bool Has(string key) => !string.IsNullOrEmpty(key) && Resources.Load<AudioClip>("Voice/" + key);

    // Says a line (after any line already being said) and returns how long it takes.
    public static float Say(string key, string speaker, string text)
    {
        AudioClip clip = string.IsNullOrEmpty(key) ? null : Resources.Load<AudioClip>("Voice/" + key);
        TextAsset sheet = clip ? Resources.Load<TextAsset>("Voice/" + key + "_cues") : null;
        return Say(clip, speaker, text, sheet ? sheet.text : null);
    }

    public static float Say(AudioClip clip, string speaker, string text, string cueSheet = null)
    {
        if (string.IsNullOrEmpty(text) && string.IsNullOrEmpty(cueSheet)) return 0f;
        var line = new Line { speaker = speaker, clip = clip };
        line.length = clip ? clip.length : Mathf.Max(1.6f, (text ?? "").Length / ReadingSpeed);
        line.cues = string.IsNullOrEmpty(cueSheet) ? AutoCues(text, line.length) : ParseCues(cueSheet, line.length);
        if (line.cues.Count == 0) line.cues = AutoCues(text, line.length);
        Get().queue.Enqueue(line);
        return line.length;
    }

    // Cuts off whatever is being said, and anything waiting.
    public static void Stop()
    {
        if (!instance) return;
        instance.queue.Clear();
        instance.source.Stop();
        instance.current = null;
        Clear();
    }

    static void Clear()
    {
        Active = false;
        Speaker = Spoken = Upcoming = "";
        Alpha = 0f;
        Position = 0f;
    }

    void Update()
    {
        source.volume = GameAudio.Voice;
        if (current == null)
        {
            if (queue.Count == 0) { if (Active) Clear(); return; }
            current = queue.Dequeue();
            silentClock = 0f;
            if (current.clip)
            {
                source.clip = current.clip;
                source.time = 0f;
                source.Play();
            }
        }

        float t;
        bool ended;
        if (current.clip)
        {
            // The position of the sound that is really coming out of the speakers.
            t = (float)source.timeSamples / current.clip.frequency;
            ended = !source.isPlaying;
        }
        else
        {
            silentClock += Time.unscaledDeltaTime;
            t = silentClock;
            ended = t >= current.length;
        }
        if (ended) { current = null; Clear(); return; }
        Show(current, t);
    }

    static void Show(Line line, float t)
    {
        Position = t;
        Cue cue = null;
        Cue next = null;
        for (int i = 0; i < line.cues.Count; i++)
        {
            if (line.cues[i].start <= t) cue = line.cues[i];
            else { next = line.cues[i]; break; }
        }
        // Not yet at the first phrase, or in a silence between two phrases.
        if (cue == null || (t > cue.end + FadeOut && (next == null || next.start - cue.end > 0.6f)))
        {
            Active = false;
            Alpha = 0f;
            return;
        }

        var said = new System.Text.StringBuilder();
        var rest = new System.Text.StringBuilder();
        for (int i = 0; i < cue.words.Length; i++)
            (cue.wordAt[i] <= t ? said : rest).Append(i == 0 ? "" : " ").Append(cue.words[i]);
        Active = true;
        Speaker = line.speaker ?? "";
        Spoken = said.ToString();
        Upcoming = rest.ToString();

        float a = Mathf.Clamp01((t - cue.start) / FadeIn);
        bool pauseAfter = next == null || next.start - cue.end > 0.6f;
        if (pauseAfter && t > cue.end) a = Mathf.Min(a, 1f - Mathf.Clamp01((t - cue.end) / FadeOut));
        // The last phrase fades as the voice ends, so nothing is left on screen afterwards.
        if (next == null) a = Mathf.Min(a, Mathf.Clamp01((line.length - t) / FadeOut));
        Alpha = a;
    }

    // ---------------- Timing ----------------

    static float Weight(string word)
    {
        float w = Mathf.Max(1, word.Length);
        char last = word[word.Length - 1];
        if (last == '.' || last == '!' || last == '?') w += 5f;       // the breath after a sentence
        else if (last == ',' || last == ';' || last == ':') w += 2.5f;
        return w;
    }

    static Cue MakeCue(List<string> words, float start, float end)
    {
        var c = new Cue { start = start, end = end, words = words.ToArray(), wordAt = new float[words.Count] };
        float total = 0f, run = 0f;
        foreach (string w in words) total += Weight(w);
        for (int i = 0; i < words.Count; i++)
        {
            c.wordAt[i] = start + (end - start) * (total > 0f ? run / total : 0f);
            run += Weight(words[i]);
        }
        return c;
    }

    // No cue sheet: phrases of a comfortable length, each given a share of the time by its length.
    public static List<Cue> AutoCues(string text, float length)
    {
        var cues = new List<Cue>();
        if (string.IsNullOrEmpty(text)) return cues;
        string[] words = text.Replace("\n", " ").Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        var phrases = new List<List<string>>();
        var phrase = new List<string>();
        int chars = 0;
        foreach (string w in words)
        {
            if (phrase.Count > 0 && chars + 1 + w.Length > 46) { phrases.Add(phrase); phrase = new List<string>(); chars = 0; }
            phrase.Add(w);
            chars += (chars > 0 ? 1 : 0) + w.Length;
            char last = w[w.Length - 1];
            bool sentence = last == '.' || last == '!' || last == '?';
            bool comma = last == ',' || last == ';' || last == ':';
            if ((sentence && chars >= 12) || (comma && chars >= 30)) { phrases.Add(phrase); phrase = new List<string>(); chars = 0; }
        }
        if (phrase.Count > 0) phrases.Add(phrase);

        float total = 0f;
        var weights = new float[phrases.Count];
        for (int i = 0; i < phrases.Count; i++) { foreach (string w in phrases[i]) weights[i] += Weight(w); total += weights[i]; }
        float at = 0f;
        for (int i = 0; i < phrases.Count; i++)
        {
            float span = length * weights[i] / Mathf.Max(total, 0.001f);
            cues.Add(MakeCue(phrases[i], at, at + span));
            at += span;
        }
        return cues;
    }

    // A cue sheet:  start  end  text
    public static List<Cue> ParseCues(string sheet, float length)
    {
        var cues = new List<Cue>();
        foreach (string raw in sheet.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            string[] parts = line.Split(new[] { ' ', '\t' }, 3, System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) continue;
            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float start)) continue;
            if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float end)) continue;
            var words = new List<string>(parts[2].Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
            if (words.Count == 0 || end <= start) continue;
            cues.Add(MakeCue(words, start, Mathf.Min(end, length > 0f ? length : end)));
        }
        cues.Sort((a, b) => a.start.CompareTo(b.start));
        return cues;
    }
}
