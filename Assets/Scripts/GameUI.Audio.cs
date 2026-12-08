using UnityEngine;
using UnityEngine.UI;

// Settings > Audio: a slider each for everything, the music, the sound effects and the voices, and the subtitle switch.
// Values live in GameAudio and are saved as they change.
public partial class GameUI
{
    void ShowAudio()
    {
        RectTransform root = NewScreen("Settings");
        Header(root, "AUDIO");

        int row = 0;
        void Volume(string label, string about, System.Func<float> get, System.Action<float> set, bool sample)
        {
            RectTransform bg = UIKit.Panel(root, label, new Vector2(0.5f, 0.5f), new Vector2(0f, 250f - row * 112f), new Vector2(1200f, 96f), UIKit.PanelDark);
            UIKit.TextAt(bg, label, new Vector2(0f, 0.5f), new Vector2(190f, 14f), new Vector2(320f, 40f), 30, TextAnchor.MiddleLeft, UIKit.TextMain);
            UIKit.TextAt(bg, about, new Vector2(0f, 0.5f), new Vector2(190f, -22f), new Vector2(320f, 28f), 15, TextAnchor.MiddleLeft, UIKit.TextMuted);
            Text value = UIKit.TextAt(bg, "", new Vector2(1f, 0.5f), new Vector2(-90f, 0f), new Vector2(140f, 44f), 30, TextAnchor.MiddleRight, UIKit.ComicYellow);
            void Show(float v) { value.text = v <= 0.001f ? "MUTE" : Mathf.RoundToInt(v * 100f) + "%"; }
            Show(get());
            UIKit.SliderAt(bg, new Vector2(0.5f, 0.5f), new Vector2(110f, 0f), new Vector2(560f, 44f), get(), v =>
            {
                v = Mathf.Round(v * 20f) / 20f;   // steps of 5%
                set(v);
                GameAudio.Save();
                Show(v);
                if (sample) SoundFX.Play(SoundFX.Click, Camera.main ? Camera.main.transform.position : Vector3.zero, 1f);
            });
            row++;
        }

        Volume("MASTER", "Everything", () => GameAudio.Master, v => GameAudio.Master = v, false);
        Volume("MUSIC", "Background music only", () => GameAudio.Music, v => GameAudio.Music = v, false);
        Volume("SOUND EFFECTS", "Shots, blows, explosions, pickups", () => GameAudio.Sfx, v => GameAudio.Sfx = v, true);
        Volume("VOICE", "Spoken lines", () => GameAudio.Voice, v => GameAudio.Voice = v, false);

        RectTransform sub = UIKit.Panel(root, "Subtitles Row", new Vector2(0.5f, 0.5f), new Vector2(0f, 250f - row * 112f), new Vector2(1200f, 72f), UIKit.PanelDark);
        UIKit.MenuEntry(sub, "SUBTITLES:   " + (GameAudio.Subtitles ? "ON  (follow the voice, word by word)" : "OFF"), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(1140f, 64f), 30, true, () =>
        {
            GameAudio.Subtitles = !GameAudio.Subtitles;
            GameAudio.Save();
            ShowAudio();
        });

        UIKit.TextAt(root, "Drag a slider, or click anywhere on it. All the way left mutes that kind of sound only.", new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1400f, 40f), 24, TextAnchor.MiddleCenter, UIKit.Dim);
        UIKit.PolyButton(root, "BACK", "ESC", new Vector2(0f, 0f), new Vector2(210f, 64f), new Vector2(320f, 58f), false, true, ShowSettings, 24);
    }
}
