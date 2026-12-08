using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// The story shown when a new game starts: painted panels (Resources/Story/panel1..6) with a line of text each.
// Any key moves on; Esc skips the rest.
public partial class GameUI
{
    static readonly string[] StoryLines =
    {
        // Told by the Doctor, in the first person.
        "Under this city, the Order of the Gate wanted a door.\nI was the one who built it for them.",
        "I told myself it was physics. It was a sentence, older than the flood:\nbound beneath the rocks until the day of judgment. I cut the rope.",
        "Azazel. The one who taught us to forge blades, and to love the look of ourselves.\nHe did not come out angry. He came out with a case to make.",
        "Every sin was written to his name. So he is showing the court what we did with his gifts.\nThe crack ran west, and every gate is a piece of his evidence.",
        "The possessed climbed out of the roads. The news still airs. The phones still ring.\nNobody is coming.",
        "Four of us who should never have met are heading west, gate by gate.\nI am the one who opened it.",
    };

    // The story film (Assets/StreamingAssets/Story.mp4) if it is there; otherwise the painted panels.
    public void ShowStory(System.Action done)
    {
        string film = System.IO.Path.Combine(Application.streamingAssetsPath, "Story.mp4");
        if (System.IO.File.Exists(film)) StartCoroutine(StoryFilm(film, done));
        else StartCoroutine(Story(done));
    }

    IEnumerator StoryFilm(string path, System.Action done)
    {
        RectTransform black = UIKit.Stretch(canvas, "Story Film", Color.black);
        var rt = new RenderTexture(1280, 720, 0) { name = "Story Film" };
        RawImage screen = UIKit.Picture(black, rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        AspectRatioFitter fit = screen.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;   // the whole frame, so the lines of text are never cut
        fit.aspectRatio = 16f / 9f;
        UIKit.TextAt(black, "Esc: skip", new Vector2(1f, 0f), new Vector2(-200f, 34f), new Vector2(360f, 26f), 18, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0.35f));
        Music.Play("");   // the film carries its own music

        GameObject host = new GameObject("Story Video Player");
        VideoPlayer vp = host.AddComponent<VideoPlayer>();
        vp.playOnAwake = false;
        vp.source = VideoSource.Url;
        vp.url = path;
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.targetTexture = rt;
        vp.isLooping = false;
        vp.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        vp.audioOutputMode = VideoAudioOutputMode.Direct;
        vp.SetDirectAudioVolume(0, GameAudio.Film);
        bool failed = false;
        vp.errorReceived += (_, msg) => { failed = true; Debug.LogWarning("[Azazel] Story film: " + msg); };
        vp.Prepare();

        float wait = 0f;
        while (!vp.isPrepared && !failed && wait < 6f) { wait += Time.unscaledDeltaTime; yield return null; }
        if (!vp.isPrepared || failed)
        {
            Destroy(host);
            Destroy(black.gameObject);
            rt.Release();
            StartCoroutine(Story(done));   // fall back to the painted panels
            yield break;
        }

        vp.Play();
        float started = Time.unscaledTime;
        double length = vp.length > 0 ? vp.length : 40.0;
        while (Time.unscaledTime - started < length + 0.3f)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) break;
            if (Time.unscaledTime - started > 1f && !vp.isPlaying) break;
            yield return null;
        }

        float t = 0f;
        while (t < 0.5f)
        {
            t += Time.unscaledDeltaTime;
            float a = 1f - t / 0.5f;
            screen.color = new Color(a, a, a, 1f);
            vp.SetDirectAudioVolume(0, GameAudio.Film * a);
            yield return null;
        }
        vp.Stop();
        Destroy(host);
        rt.Release();
        Destroy(black.gameObject);
        done?.Invoke();
    }

    IEnumerator Story(System.Action done)
    {
        RectTransform black = UIKit.Stretch(canvas, "Story", Color.black);
        Music.Play("theme");
        bool skipped = false;
        for (int i = 0; i < StoryLines.Length && !skipped; i++)
        {
            Texture2D tex = Resources.Load<Texture2D>("Story/panel" + (i + 1));
            RectTransform slide = UIKit.Stretch(black, "Panel " + (i + 1), Color.black);
            CanvasGroup group = slide.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            if (tex)
            {
                RawImage img = UIKit.Picture(slide, tex, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
                AspectRatioFitter fit = img.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)tex.width / tex.height;
                img.gameObject.AddComponent<SlowZoom>().period = 40f;
            }
            RectTransform band = UIKit.Panel(slide, "Band", new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(1920f, 240f), new Color(0f, 0f, 0f, 0.72f));
            band.GetComponent<Image>().raycastTarget = false;
            // A panel with a narration recording (Resources/Voice/story1..6) is told by the voice, its subtitle following the words;
            // a panel without one shows its text.
            string voiceKey = "story" + (i + 1);
            bool narrated = Voice.Has(voiceKey);
            float lineLength = 0f;
            if (narrated) lineLength = Voice.Say(voiceKey, null, StoryLines[i].Replace("\n", " "));
            if (!narrated || !GameAudio.Subtitles)
                UIKit.TextAt(slide, StoryLines[i], new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(1500f, 150f), 34, TextAnchor.MiddleCenter, UIKit.Bone);
            UIKit.TextAt(slide, "Any key: next     Esc: skip", new Vector2(1f, 0f), new Vector2(-220f, 34f), new Vector2(400f, 26f), 18, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0.35f));

            float t = 0f;
            while (t < 0.6f) { t += Time.unscaledDeltaTime; group.alpha = t / 0.6f; yield return null; }
            group.alpha = 1f;
            float shown = 0f;
            while (shown < Mathf.Max(9f, lineLength + 3.4f))
            {
                shown += Time.unscaledDeltaTime;
                if (Input.GetKeyDown(KeyCode.Escape)) { skipped = true; break; }
                if (shown > 0.4f && (Input.anyKeyDown || Input.GetMouseButtonDown(0))) break;
                yield return null;
            }
            if (narrated) Voice.Stop();   // moving on cuts the narration, and its subtitle with it
            t = 0f;
            while (t < 0.35f) { t += Time.unscaledDeltaTime; group.alpha = 1f - t / 0.35f; yield return null; }
            Destroy(slide.gameObject);
        }
        Destroy(black.gameObject);
        done?.Invoke();
    }

    // An item was dragged and let go over a cell.
    public void DropItem(Item it, bool fromEquipped, bool ontoGear, ItemSlot gearSlot)
    {
        PlayerStats s = game.Stats;
        if (!s || it == null) return;
        if (ontoGear && !fromEquipped)
        {
            if (it.slot != gearSlot) { Toast($"That goes in the {Item.SlotName(it.slot)} slot.", new Color(1f, 0.6f, 0.35f)); return; }
            selected = it;
            bool on = s.Equip(it);
            if (s.equipNote != null) Toast(s.equipNote, new Color(1f, 0.6f, 0.35f));
            if (on) SoundFX.Play(SoundFX.Loot, Camera.main ? Camera.main.transform.position : Vector3.zero, 0.5f);
        }
        else if (!ontoGear && fromEquipped)
        {
            if (!s.Unequip(it.slot)) Toast("Inventory full", new Color(1f, 0.4f, 0.35f));
        }
        if (WalletOpen) return;
        if (invRoot) BuildInventory();
    }
}
