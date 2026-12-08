using UnityEngine;
using UnityEngine.UI;

// Subtitles for spoken lines. Voice.cs works out, from the playback position of the voice itself, which phrase is being said
// and which of its words have been spoken; this draws it: the speaker's name, the spoken words bright, the rest still dim.
public partial class GameUI
{
    RectTransform subRoot;
    Text subText;
    CanvasGroup subGroup;
    string subShown;

    // A character says something: voice (when the line has a recording) and subtitle. With subtitles switched off
    // a line that has no recording would be lost, so it is shown the old way, as a message.
    public void Say(string key, string speaker, string text, Color color)
    {
        if (!GameAudio.Subtitles && !Voice.Has(key)) { Toast(string.IsNullOrEmpty(speaker) ? text : $"{speaker}: \"{text}\"", color); return; }
        Voice.Say(key, speaker, text);
    }

    void UpdateSubtitles()
    {
        bool show = GameAudio.Subtitles && Voice.Active && Voice.Alpha > 0.001f;
        if (!show)
        {
            if (subRoot && subRoot.gameObject.activeSelf) subRoot.gameObject.SetActive(false);
            return;
        }
        if (!subRoot)
        {
            subRoot = UIKit.Panel(canvas, "Subtitles", new Vector2(0.5f, 0f), new Vector2(0f, 386f), new Vector2(1360f, 108f), new Color(0.01f, 0.01f, 0.02f, 0.78f));
            subRoot.GetComponent<Image>().raycastTarget = false;
            subGroup = subRoot.gameObject.AddComponent<CanvasGroup>();
            subGroup.blocksRaycasts = false;
            subGroup.interactable = false;
            subText = UIKit.Label(subRoot, "", 34, TextAnchor.MiddleCenter, UIKit.TextMain);
            subText.supportRichText = true;
            subText.rectTransform.offsetMin = new Vector2(24f, 6f);
            subText.rectTransform.offsetMax = new Vector2(-24f, -6f);
        }
        if (!subRoot.gameObject.activeSelf) { subRoot.gameObject.SetActive(true); subShown = null; }

        string speaker = string.IsNullOrEmpty(Voice.Speaker) ? "" : $"<color=#FFDB33>{Voice.Speaker.ToUpper()}:</color>  ";
        string line = speaker + Voice.Spoken + (Voice.Upcoming.Length > 0 ? $"<color=#7F8AA0>{Voice.Upcoming}</color>" : "");
        if (line != subShown)
        {
            subShown = line;
            subText.text = line;
            subRoot.SetAsLastSibling();
            if (toastText) toastText.transform.parent.SetAsLastSibling();
        }
        // Over the skill bar in play; right at the bottom of the screen while a window is open, so it never covers what is being read.
        bool window = InventoryOpen || ShopOpen || WalletOpen || MapOpen || TutorialOpen || (MenuOpen && game.InGame);
        float wantY = window ? 64f : 386f;
        if (Mathf.Abs(subRoot.anchoredPosition.y - wantY) > 0.5f) subRoot.anchoredPosition = new Vector2(0f, wantY);
        subGroup.alpha = Voice.Alpha;
    }
}
