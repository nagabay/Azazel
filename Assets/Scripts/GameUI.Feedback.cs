using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// FEEDBACK in the main menu (marketing plan, Dec 1): the plan's short form, inside the game, under two minutes. Hero, stage,
// level and build are filled in by themselves. SEND posts it to the team's Discord through a webhook when one is set in
// Resources/FeedbackConfig.txt (first line: the webhook address); without one, or if sending fails, the form is saved to a
// file in the save folder and the player's mail app opens with it ready to send. Every form is also kept in that folder.
public partial class GameUI
{
    const string FeedbackMail = "nadav@wonderfig.co.il";

    void ShowFeedback()
    {
        RectTransform root = NewScreen("Feedback", 0.9f);
        RectTransform panel = UIKit.Card(root, "Feedback Panel", new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1180f, 860f));
        UIKit.TitleAt(panel, "FEEDBACK", new Vector2(0.5f, 1f), new Vector2(0f, -55f), new Vector2(1100f, 70f), 52, TextAnchor.MiddleCenter, Color.white);
        string auto = AutoLine();
        UIKit.TextAt(panel, auto, new Vector2(0.5f, 1f), new Vector2(0f, -105f), new Vector2(1100f, 30f), 18, TextAnchor.MiddleCenter, UIKit.TextMuted);

        float y = -165f;
        InputField Ask(string question, string placeholder, float height)
        {
            UIKit.MetaAt(panel, question, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1040f, 28f), 16, TextAnchor.MiddleLeft, UIKit.EmberBright);
            y -= 18f + height * 0.5f;
            InputField f = UIKit.InputBox(panel, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1040f, height), 20, placeholder, 600);
            f.lineType = InputField.LineType.MultiLineNewline;
            f.textComponent.alignment = TextAnchor.UpperLeft;
            f.textComponent.horizontalOverflow = HorizontalWrapMode.Wrap;
            if (f.placeholder is Text ph) ph.alignment = TextAnchor.UpperLeft;
            y -= height * 0.5f + 22f;
            return f;
        }

        InputField quit = Ask("WHEN DID YOU WANT TO STOP PLAYING, IF EVER?", "e.g. the second stage felt long...", 70f);
        InputField best = Ask("WHAT WAS THE BEST MOMENT?", "Anything you'd tell a friend about", 70f);
        InputField confused = Ask("WHAT CONFUSED YOU?", "Controls, the map, where to go...", 70f);

        // 1-10: how likely to recommend it.
        UIKit.MetaAt(panel, "HOW LIKELY ARE YOU TO RECOMMEND IT TO A FRIEND? (1-10)", new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1040f, 28f), 16, TextAnchor.MiddleLeft, UIKit.EmberBright);
        y -= 50f;
        int score = 0;
        var scoreButtons = new Image[10];
        for (int i = 0; i < 10; i++)
        {
            int n = i + 1;
            Button b = UIKit.PolyButton(panel, n.ToString(), "", new Vector2(0.5f, 1f), new Vector2(-468f + i * 104f, y), new Vector2(92f, 50f), false, true, () =>
            {
                score = n;
                for (int k = 0; k < 10; k++) if (scoreButtons[k]) scoreButtons[k].color = k < n ? new Color(0.85f, 0.35f, 0.1f, 1f) : new Color(0.1f, 0.11f, 0.14f, 1f);
            }, 22);
            scoreButtons[i] = b.GetComponent<Image>();
        }
        y -= 52f;
        InputField arpg = Ask("WHICH ARPG DO YOU USUALLY PLAY?", "Diablo IV, Path of Exile, Last Epoch...", 46f);
        InputField contact = Ask("YOUR DISCORD NAME OR EMAIL (OPTIONAL, IF WE MAY ASK MORE)", "", 46f);

        Text status = UIKit.TextAt(panel, "", new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(1100f, 30f), 18, TextAnchor.MiddleCenter, UIKit.TextMuted);
        bool sending = false;
        void Send()
        {
            if (sending) return;
            if (string.IsNullOrWhiteSpace(quit.text + best.text + confused.text + arpg.text) && score == 0) { status.text = "Write at least one answer first."; return; }
            sending = true;
            status.text = "Sending...";
            var sb = new StringBuilder();
            sb.AppendLine("**AZAZEL FEEDBACK**  " + auto);
            sb.AppendLine("**Wanted to stop:** " + Clean(quit.text));
            sb.AppendLine("**Best moment:** " + Clean(best.text));
            sb.AppendLine("**Confusing:** " + Clean(confused.text));
            sb.AppendLine("**Recommend (1-10):** " + (score > 0 ? score.ToString() : "-"));
            sb.AppendLine("**Usually plays:** " + Clean(arpg.text));
            sb.AppendLine("**Contact:** " + Clean(contact.text));
            StartCoroutine(SendFeedback(sb.ToString(), ok =>
            {
                sending = false;
                if (ok) { Toast("Thank you! Your feedback reached the team.", UIKit.EmberBright); ShowMainMenu(); }
                else status.text = "Saved. Your mail app should open with it: just press send.";
            }));
        }

        UIKit.PolyButton(panel, "SEND", "", new Vector2(0.5f, 0f), new Vector2(160f, 45f), new Vector2(300f, 64f), true, true, Send, 28);
        UIKit.PolyButton(panel, "BACK", "ESC", new Vector2(0.5f, 0f), new Vector2(-160f, 45f), new Vector2(300f, 64f), false, true, ShowMainMenu, 24);
        quit.ActivateInputField();
    }

    string AutoLine()
    {
        PlayerStats s = game.InGame ? game.Stats : null;
        string where = s ? $"{s.hero.name} · level {s.level} · stage {s.stage + 1} · {s.kills} kills" : "no game in progress";
        return $"{where} · {Difficulty.Tier.name} · {(StageDef.Demo ? "demo" : "full")} v{Application.version} · {SystemInfo.operatingSystem}";
    }

    static string Clean(string t) => string.IsNullOrWhiteSpace(t) ? "-" : t.Trim().Replace("@", "(at)");

    // Discord's webhook takes up to 2000 characters of text; longer forms are cut (the saved copy keeps all of it).
    IEnumerator SendFeedback(string text, System.Action<bool> done)
    {
        string file = SaveFeedbackCopy(text);
        TextAsset cfg = Resources.Load<TextAsset>("FeedbackConfig");
        string hook = cfg ? cfg.text.Split('\n')[0].Trim() : "";
        if (hook.StartsWith("https://"))
        {
            string body = text.Length > 1900 ? text.Substring(0, 1900) + "..." : text;
            string json = "{\"username\":\"Azazel Feedback\",\"content\":" + JsonString(body) + "}";
            using (UnityWebRequest req = new UnityWebRequest(hook, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 12;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) { done(true); yield break; }
                Debug.LogWarning("[Azazel] Feedback did not send: " + req.error);
            }
        }
        // No webhook, or it failed: the mail app opens with the form in it.
        string mail = "mailto:" + FeedbackMail + "?subject=" + UnityWebRequest.EscapeURL("Azazel feedback").Replace("+", "%20") +
                      "&body=" + UnityWebRequest.EscapeURL(text.Replace("**", "")).Replace("+", "%20");
        Application.OpenURL(mail);
        Debug.Log("[Azazel] Feedback saved to " + file);
        done(false);
    }

    static string SaveFeedbackCopy(string text)
    {
        try
        {
            string dir = Path.Combine(Application.persistentDataPath, "feedback");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "feedback_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
            File.WriteAllText(file, text);
            return file;
        }
        catch (System.Exception) { return ""; }
    }

    static string JsonString(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': break;
                case '\t': sb.Append("\\t"); break;
                default: if (c < 32) sb.Append(' '); else sb.Append(c); break;
            }
        }
        return sb.Append('"').ToString();
    }
}
