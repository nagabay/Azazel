using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Talking to the people of the safe zone, and the short guides that explain a thing the first time it comes up.
//   The talk window: what this person does for the hero (heal and sell potions, trade weapons, trade gear) and the side
//   job they have on this stage (GameBootstrap.Jobs.cs): take it, see how far along it is, collect the pay.
//   Guides: a small card, shown once, the first time the player meets something new (each shopkeeper, Ada, side jobs,
//   a level-up, a weapon made for another hero, sneaking). The game waits while one is up. REPLAY THE TUTORIAL shows them again.
public partial class GameUI
{
    GameObject npcRoot;
    Vendor npcVendor;

    public bool NpcOpen => npcRoot != null;

    public void OpenNpc(Vendor v)
    {
        if (!v || !game.Stats) return;
        CloseShop();
        npcVendor = v;
        BuildNpc();
        switch (v.kind)
        {
            case VendorKind.Healer:
                Guide("healer", "THE HEALER", "Talking to the healer heals you completely. That is always free.",
                    "Potions (Q) are what you carry out with you. They cost money: buy them here before you leave.",
                    "Like everyone in a safe zone, the healer has a side job for you on every stage. A \"!\" over a head means a job is on offer; a \"?\" means one is done and waiting to be paid.");
                break;
            case VendorKind.Gunsmith:
                Guide("gunsmith", "THE WEAPONS DEALER", "TRADE opens the shop: buy weapons and off-hand gear, and sell what you don't need from your bag.",
                    "Any hero can use any weapon. A weapon made for another hero works, but badly: less damage and slower. The item's details say who it was made for.",
                    "The dealer's side job pays with a rare weapon made for your hero.");
                break;
            default:
                Guide("outfitter", "THE OUTFITTER", "TRADE opens the shop: helmets, vests, gloves, boots, amulets and rings. What you wear shows on your hero.",
                    "Sell what you don't need here: it pays the same as salvaging it, and frees room in your bag.",
                    "The outfitter's side job pays with a rare piece of gear.");
                break;
        }
    }

    void CloseNpc()
    {
        if (npcRoot) Destroy(npcRoot);
        npcRoot = null;
        npcVendor = null;
    }

    void BuildNpc()
    {
        if (npcRoot) Destroy(npcRoot);
        PlayerStats s = game.Stats;
        Vendor v = npcVendor;
        if (!s || !v) { npcRoot = null; return; }
        RectTransform root = UIKit.Stretch(canvas, "Talk", new Color(0.02f, 0.01f, 0.01f, 0.78f));
        npcRoot = root.gameObject;
        toastText.transform.parent.SetAsLastSibling();

        Vector2 mid = new Vector2(0.5f, 0.5f), top = new Vector2(0.5f, 1f);
        Color accent = v.kind == VendorKind.Healer ? new Color(0.6f, 1f, 0.7f) : v.kind == VendorKind.Gunsmith ? new Color(1f, 0.6f, 0.45f) : new Color(0.6f, 0.8f, 1f);
        const float W = 1180f, H = 760f;
        RectTransform card = UIKit.Card(root, "Talk Card", mid, new Vector2(0f, 20f), new Vector2(W, H), new Color(0.043f, 0.055f, 0.082f, 0.97f), new Color(accent.r, accent.g, accent.b, 0.7f));
        string role = v.kind == VendorKind.Healer ? "HEALER" : v.kind == VendorKind.Gunsmith ? "WEAPONS" : "GEAR";
        UIKit.TitleAt(card, v.displayName.ToUpper(), top, new Vector2(0f, -62f), new Vector2(W - 200f, 60f), 50, TextAnchor.MiddleLeft, Color.white);
        UIKit.MetaAt(card, role, top, new Vector2(0f, -110f), new Vector2(W - 200f, 30f), 22, TextAnchor.MiddleLeft, accent);
        UIKit.TextAt(card, Wallet.Money(s.gold), top, new Vector2(0f, -62f), new Vector2(W - 240f, 50f), 34, TextAnchor.MiddleRight, Item.RarityColor(Rarity.Rare));
        UIKit.MakeButton(card, "X", new Vector2(1f, 1f), new Vector2(-55f, -55f), new Vector2(70f, 70f), new Color(0.3f, 0.05f, 0.05f, 0.9f), 36, CloseShop);

        // ---- What they do for the hero ----
        float y = -190f;
        if (v.kind == VendorKind.Healer)
        {
            UIKit.TextAt(card, "You are healed. That is always free here.", top, new Vector2(0f, y), new Vector2(W - 120f, 36f), 26, TextAnchor.MiddleLeft, UIKit.TextMain);
            y -= 52f;
            int price = game.PotionPrice, missing = s.maxPotions - s.potions;
            UIKit.TextAt(card, $"Healing potions:  {s.potions} / {s.maxPotions}     ·     {Wallet.Money(price)} each", top, new Vector2(0f, y), new Vector2(W - 120f, 36f), 26, TextAnchor.MiddleLeft, UIKit.TextMuted);
            y -= 66f;
            bool one = missing > 0 && s.gold >= price;
            UIKit.PolyButton(card, missing <= 0 ? "POTIONS ARE FULL" : "BUY A POTION", missing <= 0 ? "" : Wallet.Money(price), top, new Vector2(-270f, y), new Vector2(500f, 62f), true, one,
                () => { if (game.BuyPotion()) { RefreshHud(); BuildNpc(); } }, 26);
            int can = price > 0 ? Mathf.Min(missing, s.gold / price) : 0;
            UIKit.PolyButton(card, "FILL UP", can > 0 ? $"{can} FOR {Wallet.Money(can * price)}" : "", top, new Vector2(270f, y), new Vector2(500f, 62f), false, can > 1,
                () => { for (int i = 0; i < can; i++) if (!game.BuyPotion()) break; RefreshHud(); BuildNpc(); }, 26);
        }
        else
        {
            UIKit.TextAt(card, v.kind == VendorKind.Gunsmith ? "Weapons and off-hand gear. I buy what you don't need." : "Helmets, vests, gloves, boots, amulets and rings. I buy what you don't need.",
                top, new Vector2(0f, y), new Vector2(W - 120f, 36f), 26, TextAnchor.MiddleLeft, UIKit.TextMain);
            y -= 80f;
            UIKit.PolyButton(card, "TRADE", "BUY AND SELL", top, new Vector2(0f, y), new Vector2(W - 120f, 68f), true, true, () => { Vendor keep = npcVendor; CloseNpc(); OpenShop(keep); }, 30);
            y -= 38f;
        }

        // ---- Their side job ----
        y -= 70f;
        RectTransform line = UIKit.Panel(card, "Line", top, new Vector2(0f, y + 34f), new Vector2(W - 120f, 2f), new Color(1f, 1f, 1f, 0.14f));
        line.GetComponent<Image>().raycastTarget = false;
        NpcJob j = game.JobOf(v.kind);
        if (j == null)
            UIKit.TextAt(card, "No job for you right now.", top, new Vector2(0f, y - 20f), new Vector2(W - 120f, 36f), 24, TextAnchor.MiddleLeft, UIKit.TextMuted);
        else
        {
            string tag = j.state == NpcJob.Offered ? "SIDE JOB ON OFFER" : j.state == NpcJob.Active ? "SIDE JOB  ·  IN PROGRESS" : j.state == NpcJob.Ready ? "SIDE JOB  ·  DONE: COLLECT YOUR PAY" : "SIDE JOB  ·  DONE AND PAID";
            UIKit.MetaAt(card, tag, top, new Vector2(0f, y), new Vector2(W - 120f, 30f), 20, TextAnchor.MiddleLeft, j.state == NpcJob.Done ? UIKit.TextMuted : NpcJob.Tint);
            UIKit.TitleAt(card, j.title, top, new Vector2(0f, y - 44f), new Vector2(W - 120f, 44f), 34, TextAnchor.MiddleLeft, j.state == NpcJob.Done ? UIKit.TextMuted : UIKit.Gold);
            if (j.state == NpcJob.Active)
                UIKit.TextAt(card, j.Progress, top, new Vector2(0f, y - 44f), new Vector2(W - 120f, 44f), 34, TextAnchor.MiddleRight, NpcJob.Tint);
            string body = j.state == NpcJob.Offered ? $"\"{j.pitch}\"" : j.state == NpcJob.Active ? j.how : j.state == NpcJob.Ready ? $"\"{j.thanks}\"" : "Nothing more for you on this stage. There will be another job at the next one.";
            UIKit.TextAt(card, body, top, new Vector2(0f, y - 132f), new Vector2(W - 120f, 110f), 24, TextAnchor.UpperLeft, UIKit.TextMain);
            if (j.state != NpcJob.Done)
                UIKit.TextAt(card, "Pays:  " + j.reward, top, new Vector2(0f, y - 212f), new Vector2(W - 120f, 34f), 22, TextAnchor.MiddleLeft, UIKit.TextMuted);
            if (j.state == NpcJob.Offered)
                UIKit.PolyButton(card, "TAKE THE JOB", "ENTER", new Vector2(0.5f, 0f), new Vector2(-180f, 62f), new Vector2(460f, 66f), true, true, () => { game.AcceptJob(j); BuildNpc(); }, 28);
            else if (j.state == NpcJob.Ready)
                UIKit.PolyButton(card, "COLLECT YOUR PAY", "ENTER", new Vector2(0.5f, 0f), new Vector2(-180f, 62f), new Vector2(460f, 66f), true, true, () => { game.ClaimJob(j); BuildNpc(); }, 28);
        }
        UIKit.PolyButton(card, "LEAVE", "ESC", new Vector2(0.5f, 0f), new Vector2(330f, 62f), new Vector2(360f, 58f), false, true, CloseShop, 24);
        KeyAction enter = root.gameObject.AddComponent<KeyAction>();
        enter.Init(KeyCode.Return, () =>
        {
            NpcJob job = npcVendor ? game.JobOf(npcVendor.kind) : null;
            if (job == null || TutorialOpen || Time.frameCount == guideClosedFrame) return;
            if (job.state == NpcJob.Offered) { game.AcceptJob(job); BuildNpc(); }
            else if (job.state == NpcJob.Ready) { game.ClaimJob(job); BuildNpc(); }
        });
    }

    // ---------------- Guides: shown once, the first time something comes up ----------------

    class GuideCard { public string id, title; public string[] lines; }
    readonly Queue<GuideCard> guideQueue = new Queue<GuideCard>();
    GameObject guideRoot;
    static readonly string[] GuideIds = { "healer", "gunsmith", "outfitter", "ada", "sidejobs", "levelup", "misfit", "sneak", "waypoints" };

    public static bool NoGuides;        // the automated checks: no guide cards (they pause the game)

    static bool GuideSeen(string id) => PlayerPrefs.GetInt("guide_" + id, 0) == 1;

    static void ResetGuides()
    {
        foreach (string id in GuideIds) PlayerPrefs.DeleteKey("guide_" + id);
        PlayerPrefs.Save();
    }

    // Shows a guide if the player has not seen it yet (after whatever is on screen now).
    public void Guide(string id, string title, params string[] lines)
    {
        if (NoGuides || GuideSeen(id)) return;
        foreach (GuideCard g in guideQueue) if (g.id == id) return;
        PlayerPrefs.SetInt("guide_" + id, 1);
        PlayerPrefs.Save();
        guideQueue.Enqueue(new GuideCard { id = id, title = title, lines = lines });
    }

    // Called every frame: the next waiting guide comes up when nothing else holds the screen.
    void UpdateGuides()
    {
        if (guideRoot || tutorialRoot || controlsRoot || guideQueue.Count == 0 || !game.InGame || MenuOpen) return;
        GuideCard g = guideQueue.Dequeue();
        RectTransform root = UIKit.Stretch(canvas, "Guide", new Color(0.01f, 0.01f, 0.03f, 0.55f));
        guideRoot = root.gameObject;
        const float width = 1060f;
        float height = 230f;
        var heights = new float[g.lines.Length];
        for (int i = 0; i < g.lines.Length; i++)
        {
            heights[i] = Mathf.Max(1, Mathf.CeilToInt(g.lines[i].Length * 12.4f / (width - 150f))) * 31f + 20f;
            height += heights[i];
        }
        RectTransform card = UIKit.Card(root, "Guide Card", new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(width, height),
            new Color(0.043f, 0.055f, 0.082f, 0.98f), new Color(1f, 0.86f, 0.2f, 0.75f));
        Vector2 topLeft = new Vector2(0f, 1f);
        UIKit.Chip(card, "GOOD TO KNOW", topLeft, new Vector2(140f, -40f), 200f, UIKit.EmberBright);
        UIKit.TitleAt(card, g.title, topLeft, new Vector2(width * 0.5f, -100f), new Vector2(width - 80f, 60f), 44, TextAnchor.MiddleLeft);
        float y = -150f;
        for (int i = 0; i < g.lines.Length; i++)
        {
            RectTransform dot = UIKit.Panel(card, "Dot", topLeft, new Vector2(58f, y - 18f), new Vector2(12f, 12f), UIKit.ComicYellow);
            dot.localEulerAngles = new Vector3(0f, 0f, 45f);
            dot.GetComponent<Image>().raycastTarget = false;
            UIKit.TextAt(card, g.lines[i], topLeft, new Vector2(width * 0.5f + 30f, y - heights[i] * 0.5f), new Vector2(width - 150f, heights[i]), 26, TextAnchor.UpperLeft, UIKit.TextMain);
            y -= heights[i];
        }
        UIKit.PolyButton(card, "GOT IT", "ENTER", new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(380f, 62f), true, true, CloseGuide, 28);
        toastText.transform.parent.SetAsLastSibling();
        SetPaused(true);
    }

    int guideClosedFrame = -1;

    void CloseGuide()
    {
        if (guideRoot) Destroy(guideRoot);
        guideRoot = null;
        guideClosedFrame = Time.frameCount;
        RefreshPause();
    }
}
