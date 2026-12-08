using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// The story between the stages. At the end of every region (every third stage) a narrated film of painted panels:
// the Doctor tells what the region revealed. Between the other stages, one short piece: the Doctor's tape log, a news
// broadcast, or a recording of the Order. Pictures: Resources/Story/<key>_<n>.jpg and short<stage>.jpg;
// voices: Resources/Voice/<key>_<n>.ogg and short<stage>.ogg. Any key: next panel; Esc: skip.
public partial class GameUI
{
    class Act { public string key, title; public string[] lines; }
    class Short { public int afterStage; public string speaker, line; }

    // The opening: how it began, told by the Doctor, before the main menu.
    static readonly Act Prologue = new Act { key = "act0", title = "THE RIFT", lines = new[]
    {
        "They tell you the end of the world will be loud. It was not. It was a hum, under Manhattan, at three in the morning.",
        "Then the street opened like a wound... and something looked up at us.",
        "By dawn, half the city was walking around with someone else's eyes.",
        "Four of us were still ourselves. A brute. A soldier. A woman they all called crazy. And me... the man who drew the map.",
        "Follow the cracks west. Close every gate. And whatever you hear in the dark... do not answer it."
    } };

    public static bool SkipStory;      // the automated checks: story scenes end at once

    public void ShowPrologue(System.Action done) => StartCoroutine(PlayAct(Prologue, done));

    static readonly Act[] Acts =
    {
            new Act { key = "act1", title = "THE NUMBERS", lines = new[]
            {
                "The first night, I told the others it was a power surge. A transformer. Bad luck.",
                "I built the Rift Caller in eleven days. Nobody builds anything in eleven days... unless they had already drawn it.",
                "The things climbing out of the road do not want anything yet. They only want. Hunger, without a mouth.",
                "I got the numbers wrong. That is what I keep telling them. But when a man is handed iron... who decides what it becomes?"
            } },
            new Act { key = "act2", title = "THE NEIGHBORS", lines = new[]
            {
                "Maple Court. I mowed that lawn. I waved at that man every Sunday.",
                "They still take out the trash. They still stop at red lights. Whatever wears them has learned a routine.",
                "I was not hired by the Order. I was one of them. Fourteen years. And she knew. The one they all called crazy.",
                "Possession is easy when the house is already empty. How much of you... is only habit?"
            } },
            new Act { key = "act3", title = "THE STRAIGHT LINE", lines = new[]
            {
                "Cracks wander. Rivers wander. Lightning wanders. This one runs west, as if someone laid a ruler on the map.",
                "It is the blueprint. My blueprint. A chain of gates, each one wider than the last, all leading to one pit.",
                "In Elm Falls they have a sheriff now. He wears the badge on the wrong side. They are organizing.",
                "A road only goes where it was drawn to go. Who drew yours?"
            } },
            new Act { key = "act4", title = "NOT THE FIRST", lines = new[]
            {
                "The preacher in the drowned chapel said a name I had not heard aloud in years. Shemihaza.",
                "Two hundred came down upon Mount Hermon and bound themselves by an oath. The Order only renewed it.",
                "The gate has been opened before. And closed before. Somebody paid for the closing.",
                "Now they preach. They recruit. They offer what every voice in the dark offers: it is not your fault... Isn't it?"
            } },
            new Act { key = "act5", title = "SUBJECT ONE", lines = new[]
            {
                "Beneath Area Zero there is a hole in the desert. The oldest books call it Dudael.",
                "Raphael bound him there, under jagged rock and darkness, until the day of judgment. The government found the rocks in nineteen fifty-eight.",
                "Subject One was the first man who looked down. They gave him a number, not a funeral.",
                "Now the possessed carry rifles and fly drones. They learn from us faster than we ever learned from him. What did you think the gifts were for?"
            } },
            new Act { key = "act6", title = "THE INVITATION", lines = new[]
            {
                "He did not escape. I invited him.",
                "Enoch once carried a petition for the Watchers, and it was refused. I wrote Azazel a new one. Every gate was a page.",
                "His argument is simple. I only taught. You chose. And you sent me into the desert so you would not have to look.",
                "Four of us walked west. A fighter. A soldier. A woman everyone called beautiful. A man who knew too much. His gifts, every one of us.",
                "We put him back beneath the rocks. Not dead. Bound. And the seventy generations are almost over. So tell me... whose fault was it?"
            } }
    };

    static readonly Short[] Shorts =
    {
            new Short { afterStage = 1, speaker = "NEWS", line = "This is a special report. Officials urge residents of Midtown to stay indoors. Reports of sinkholes across the district continue to grow." },
            new Short { afterStage = 2, speaker = "THE DOCTOR", line = "Log, day two. The cracks open where the old water mains run. Or where my conduits run. I am not sure which is worse." },
            new Short { afterStage = 4, speaker = "THE ORDER", line = "Brothers and sisters, the door is open. Keep your routines. Let them see nothing." },
            new Short { afterStage = 5, speaker = "THE DOCTOR", line = "Log. She found my name in the Order's ledger. She has not told the others. Yet." },
            new Short { afterStage = 7, speaker = "NEWS", line = "Farm country west of the river reports livestock walking in straight lines... all of them heading the same way." },
            new Short { afterStage = 8, speaker = "THE DOCTOR", line = "Log. Every gate so far sits on a survey marker I placed myself. I told myself it was for calibration." },
            new Short { afterStage = 10, speaker = "THE ORDER", line = "Whoever finds the chapel: the oath is in the water. Drink, and you will never be blamed again." },
            new Short { afterStage = 11, speaker = "THE DOCTOR", line = "Log. The Veteran asked me if his children felt anything. I told him no. I do not know." },
            new Short { afterStage = 13, speaker = "NEWS", line = "This is the Emergency Broadcast System. The Nevada test range is closed. Do not approach the dam." },
            new Short { afterStage = 14, speaker = "THE DOCTOR", line = "Log. The big man has not spoken since the dam. He keeps her photograph inside his glove." },
            new Short { afterStage = 16, speaker = "THE ORDER", line = "He is not angry. He is preparing a case. Every one of us is evidence." },
            new Short { afterStage = 17, speaker = "THE DOCTOR", line = "Last log. Tomorrow we reach the first gate I ever built. If I do not come back, burn these tapes. No. Keep them. Someone should know." }
    };

    // The scene that follows a finished stage (1-based), or false when there is none.
    public bool HasInterlude(int finishedStage) =>
        finishedStage % 3 == 0 ? finishedStage / 3 - 1 < Acts.Length : System.Array.Exists(Shorts, s => s.afterStage == finishedStage);

    public void ShowInterlude(int finishedStage, System.Action done)
    {
        if (finishedStage % 3 == 0 && finishedStage / 3 - 1 < Acts.Length) { StartCoroutine(PlayAct(Acts[finishedStage / 3 - 1], done)); return; }
        Short s = System.Array.Find(Shorts, x => x.afterStage == finishedStage);
        if (s == null) { done?.Invoke(); return; }
        StartCoroutine(PlayPanels(new[] { "short" + finishedStage }, new[] { s.line }, s.speaker, null, done));
    }

    IEnumerator PlayAct(Act a, System.Action done)
    {
        var keys = new string[a.lines.Length];
        for (int i = 0; i < keys.Length; i++) keys[i] = a.key + "_" + (i + 1);
        yield return PlayPanels(keys, a.lines, "THE DOCTOR", a.title, done);
    }

    IEnumerator PlayPanels(string[] keys, string[] lines, string speaker, string title, System.Action done)
    {
        RectTransform black = UIKit.Stretch(canvas, "Interlude", Color.black);
        black.SetAsLastSibling();
        Time.timeScale = 0f;
        Music.Play("theme");
        bool skipped = SkipStory;
        if (!string.IsNullOrEmpty(title))
        {
            // The chapter card.
            Text card = UIKit.TitleAt(black, title, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 140f), 96, TextAnchor.MiddleCenter, UIKit.Gold);
            CanvasGroup cg = card.gameObject.AddComponent<CanvasGroup>();
            float t0 = 0f;
            while (t0 < 2.4f && !skipped)
            {
                t0 += Time.unscaledDeltaTime;
                cg.alpha = Mathf.Clamp01(t0 / 0.6f) * Mathf.Clamp01((2.4f - t0) / 0.5f);
                if (Input.GetKeyDown(KeyCode.Escape)) skipped = true;
                yield return null;
            }
            Destroy(card.gameObject);
        }
        for (int i = 0; i < keys.Length && !skipped; i++)
        {
            Texture2D tex = Resources.Load<Texture2D>("Story/" + keys[i]);
            RectTransform slide = UIKit.Stretch(black, "Panel " + keys[i], Color.black);
            CanvasGroup group = slide.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            if (tex)
            {
                RawImage img = UIKit.Picture(slide, tex, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
                AspectRatioFitter fit = img.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)tex.width / tex.height;
                img.gameObject.AddComponent<SlowZoom>().period = 30f + i * 7f;
            }
            RectTransform band = UIKit.Panel(slide, "Band", new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(1920f, 240f), new Color(0f, 0f, 0f, 0.7f));
            band.GetComponent<Image>().raycastTarget = false;
            bool narrated = Voice.Has(keys[i]);
            float length = narrated ? Voice.Say(keys[i], speaker, lines[i]) : 0f;
            if (!narrated || !GameAudio.Subtitles)
                UIKit.TextAt(slide, lines[i], new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(1500f, 150f), 34, TextAnchor.MiddleCenter, UIKit.Bone);
            UIKit.TextAt(slide, "Any key: next     Esc: skip", new Vector2(1f, 0f), new Vector2(-220f, 34f), new Vector2(400f, 26f), 18, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0.35f));
            float t = 0f;
            while (t < 0.6f) { t += Time.unscaledDeltaTime; group.alpha = t / 0.6f; yield return null; }
            group.alpha = 1f;
            float shown = 0f;
            while (shown < Mathf.Max(6f, length + 3.4f))
            {
                shown += Time.unscaledDeltaTime;
                if (Input.GetKeyDown(KeyCode.Escape) || SkipStory) { skipped = true; break; }
                if (shown > 0.5f && (Input.anyKeyDown || Input.GetMouseButtonDown(0))) break;
                yield return null;
            }
            if (narrated) Voice.Stop();
            t = 0f;
            while (t < 0.4f) { t += Time.unscaledDeltaTime; group.alpha = 1f - t / 0.4f; yield return null; }
            Destroy(slide.gameObject);
        }
        Destroy(black.gameObject);
        Time.timeScale = 1f;
        done?.Invoke();
    }
}
