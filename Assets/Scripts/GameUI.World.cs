using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// Stage-related screens and HUD: objective, stage banners, boss bar, Rift Caller slot,
// shop window, test-mode stage select and the victory screen.
public partial class GameUI
{
    Text objTitle, objGoal, bannerTop, bannerMain;
    float bannerAt = -100f;
    RectTransform miniFrame, bossBar, bossFill;
    Text bossName;
    GameObject shopRoot;
    Vendor shopVendor;
    Item shopSelected;
    bool shopSelectedFromBag;
    static int testHero;

    public bool ShopOpen => shopRoot != null || npcRoot != null;      // the shop, or the talk window that leads to it

    // ---------------- HUD ----------------

    void BuildWorldHud(RectTransform root)
    {
        objTitle = UIKit.TextAt(root, "", new Vector2(1f, 1f), new Vector2(-330f, -100f), new Vector2(620f, 40f), 26, TextAnchor.MiddleRight, new Color(1f, 0.82f, 0.45f));
        objGoal = UIKit.TextAt(root, "", new Vector2(1f, 1f), new Vector2(-330f, -142f), new Vector2(620f, 50f), 22, TextAnchor.UpperRight, UIKit.Bone);

        bannerTop = UIKit.TextAt(root, "", new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1600f, 44f), 30, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.45f, 0f));
        bannerMain = UIKit.TextAt(root, "", new Vector2(0.5f, 0.5f), new Vector2(0f, 235f), new Vector2(1700f, 90f), 72, TextAnchor.MiddleCenter, new Color(0.9f, 0.86f, 0.78f, 0f));
        bannerMain.fontStyle = FontStyle.Bold;

        bossBar = UIKit.Framed(root, "Boss", new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(900f, 26f),
            new Color(0.5f, 0.2f, 0.55f), new Color(0.05f, 0.02f, 0.05f, 0.95f));
        bossBar.GetComponent<Image>().raycastTarget = false;
        bossFill = UIKit.Stretch(bossBar, "Fill", new Color(0.65f, 0.1f, 0.2f));
        bossFill.offsetMin = new Vector2(3f, 3f);
        bossFill.offsetMax = new Vector2(-3f, -3f);
        bossFill.GetComponent<Image>().raycastTarget = false;
        bossName = UIKit.Label(bossBar, "", 18, TextAnchor.MiddleCenter, Color.white);
        bossBar.gameObject.SetActive(false);

        // The Rift Caller, left of the potion.
        RectTransform rift = UIKit.Framed(root, "Rift Caller", new Vector2(0.5f, 0f), new Vector2(-461f, 105f), new Vector2(82f, 116f),
            new Color(0.25f, 0.45f, 0.7f), new Color(0.04f, 0.07f, 0.12f));
        rift.GetComponent<Image>().raycastTarget = false;
        UIKit.TextAt(rift, "T", new Vector2(0f, 1f), new Vector2(22f, -16f), new Vector2(40f, 26f), 18, TextAnchor.MiddleLeft, Item.RarityColor(Rarity.Rare));
        Text riftName = UIKit.Label(rift, "RIFT\nCALLER", 17, TextAnchor.LowerCenter, UIKit.Bone);
        riftName.rectTransform.offsetMin = new Vector2(1f, 8f);
        riftName.rectTransform.offsetMax = new Vector2(-1f, -4f);
        riftName.fontSize = 17;
        UIKit.Picture(rift, null, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(34f, 34f)).color = new Color(0.45f, 0.75f, 1f);

        meterText = GameBootstrap.TestMode
            ? UIKit.MetaAt(root, "", new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(1500f, 56f), 16, TextAnchor.MiddleCenter, new Color(0.4f, 1f, 1f, 0.9f))
            : null;
        if (GameBootstrap.TestMode)
            UIKit.TextAt(root, "TEST MODE   F5 open exit  ·  F6 next stage  ·  F7 +1 level  ·  F8 +1000 gold",
                new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(1200f, 30f), 20, TextAnchor.MiddleCenter, new Color(0.4f, 1f, 1f, 0.8f));
    }

    public void SetObjective(string title, string goal)
    {
        if (objTitle) objTitle.text = title;
        if (objGoal) objGoal.text = goal;
    }

    public void ShowBanner(string top, string main)
    {
        if (!bannerTop) return;
        bannerTop.text = top;
        bannerMain.text = main;
        bannerAt = Time.unscaledTime;
    }

    public void SetInTown(bool inTown, string townName)
    {
        if (inTown) Toast("SAFE ZONE: weapons away", new Color(0.6f, 1f, 0.6f));
        if (miniFrame) miniFrame.gameObject.SetActive(!inTown);
        if (exploredText) exploredText.gameObject.SetActive(!inTown);
        if (inTown) SetMap(false);
    }

    Text meterText;

    void UpdateWorldHud()
    {
        if (meterText)
            meterText.text = $"ENEMIES   alive {EnemyAI.All.Count} / {EnemySpawner.TuneMaxAlive}   ·   arriving {EnemySpawner.SpawnsPerMinute:0} per min   ·   killed {EnemySpawner.KillsPerMinute:0} per min\n" +
                             $"[ ]  group every {EnemySpawner.TuneInterval:0.0}s      - =  max alive {EnemySpawner.TuneMaxAlive}      9 0  group size {EnemySpawner.TuneGroup}";
        if (bannerTop)
        {
            float t = Time.unscaledTime - bannerAt;
            float a = t < 0.4f ? t / 0.4f : t < 3f ? 1f : Mathf.Clamp01(1f - (t - 3f) / 1f);
            Color c1 = bannerTop.color; c1.a = a; bannerTop.color = c1;
            Color c2 = bannerMain.color; c2.a = a; bannerMain.color = c2;
        }
        if (bossBar)
        {
            EnemyAI g = game.Guardian;
            bossBar.gameObject.SetActive(g);
            if (g)
            {
                Health h = g.GetComponent<Health>();
                bossFill.anchorMax = new Vector2(Mathf.Clamp01(h.Current / Mathf.Max(h.maxHealth, 1f)), 1f);
                bossName.text = g.name.ToUpper();
            }
        }
    }

    // ---------------- Shop ----------------

    public void OpenShop(Vendor v)
    {
        CloseNpc();
        shopVendor = v;
        shopSelected = null;
        BuildShop();
    }

    public void CloseShop()
    {
        if (shopRoot) Destroy(shopRoot);
        shopRoot = null;
        shopVendor = null;
        CloseNpc();
    }

    void BuildShop()
    {
        if (shopRoot) Destroy(shopRoot);
        PlayerStats s = game.Stats;
        if (!s || !shopVendor) return;
        RectTransform root = UIKit.Stretch(canvas, "Shop", new Color(0.02f, 0.01f, 0.01f, 0.88f));
        shopRoot = root.gameObject;
        toastText.transform.parent.SetAsLastSibling();

        string what = shopVendor.kind == VendorKind.Gunsmith ? "WEAPONS" : "GEAR";
        UIKit.TextAt(root, $"{shopVendor.displayName.ToUpper()}  ·  {what}", new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 70f), 52, TextAnchor.MiddleCenter, UIKit.Bone);
        UIKit.TextAt(root, Wallet.Money(s.gold), new Vector2(1f, 1f), new Vector2(-330f, -70f), new Vector2(400f, 50f), 34, TextAnchor.MiddleRight, Item.RarityColor(Rarity.Rare));
        UIKit.MakeButton(root, "X", new Vector2(1f, 1f), new Vector2(-70f, -60f), new Vector2(80f, 80f), new Color(0.3f, 0.05f, 0.05f, 0.9f), 40, CloseShop);

        UIKit.TextAt(root, "FOR SALE", new Vector2(0.5f, 0.5f), new Vector2(-470f, 390f), new Vector2(760f, 44f), 30, TextAnchor.MiddleLeft, new Color(1f, 0.82f, 0.45f));
        for (int i = 0; i < shopVendor.stock.Count; i++)
        {
            Item it = shopVendor.stock[i];
            int price = Vendor.BuyPrice(it);
            bool afford = s.gold >= price;
            RectTransform row = ItemRow(root, it, new Vector2(-470f, 330f - i * 76f), new Vector2(760f, 68f), () => { shopSelected = it; shopSelectedFromBag = false; BuildShop(); });
            UIKit.TextAt(row, $"{price} g", new Vector2(1f, 0.5f), new Vector2(-70f, 0f), new Vector2(130f, 40f), 24, TextAnchor.MiddleRight,
                afford ? Item.RarityColor(Rarity.Rare) : new Color(1f, 0.35f, 0.3f));
        }
        if (shopVendor.stock.Count == 0)
            UIKit.TextAt(root, "Sold out. New stock arrives with the next stage.", new Vector2(0.5f, 0.5f), new Vector2(-470f, 300f), new Vector2(760f, 40f), 24, TextAnchor.MiddleLeft, UIKit.Dim);

        UIKit.TextAt(root, "YOUR BAG  (click to sell)", new Vector2(0.5f, 0.5f), new Vector2(480f, 390f), new Vector2(880f, 44f), 30, TextAnchor.MiddleLeft, new Color(1f, 0.82f, 0.45f));
        for (int i = 0; i < s.inventory.Count; i++)
        {
            Item it = s.inventory[i];
            int col = i % 3, r = i / 3;
            ItemRow(root, it, new Vector2(195f + col * 292f, 330f - r * 58f), new Vector2(282f, 52f), () => { shopSelected = it; shopSelectedFromBag = true; BuildShop(); }, 18);
        }

        if (shopSelected != null) ShopDetail(root, s);
        else UIKit.TextAt(root, "Click an item to see it.", new Vector2(0.5f, 0f), new Vector2(0f, 160f), new Vector2(1100f, 40f), 24, TextAnchor.MiddleCenter, UIKit.Dim);
    }

    RectTransform ItemRow(RectTransform root, Item it, Vector2 pos, Vector2 size, System.Action onClick, int fontSize = 24)
    {
        bool selectedRow = it == shopSelected;
        RectTransform row = UIKit.Panel(root, it.name, new Vector2(0.5f, 0.5f), pos, size,
            selectedRow ? new Color(0.25f, 0.18f, 0.12f, 0.98f) : new Color(0.09f, 0.07f, 0.07f, 0.95f));
        Button b = row.gameObject.AddComponent<Button>();
        b.onClick.AddListener(() => onClick());
        RectTransform stripe = UIKit.Panel(row, "Rarity", new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(6f, size.y), Item.RarityColor(it.rarity));
        stripe.GetComponent<Image>().raycastTarget = false;
        UIKit.TextAt(row, it.name, new Vector2(0f, 0.5f), new Vector2(size.x * 0.36f + 14f, fontSize > 20 ? 10f : 0f), new Vector2(size.x * 0.7f, 30f), fontSize, TextAnchor.MiddleLeft, Item.RarityColor(it.rarity));
        if (fontSize > 20)
            UIKit.TextAt(row, $"{Item.SlotName(it.slot)}  ·  Item Power {it.itemPower}", new Vector2(0f, 0.5f), new Vector2(size.x * 0.36f + 14f, -16f), new Vector2(size.x * 0.7f, 26f), 18, TextAnchor.MiddleLeft, UIKit.Dim);
        return row;
    }

    void ShopDetail(RectTransform root, PlayerStats s)
    {
        Item it = shopSelected;
        RectTransform tip = UIKit.Framed(root, "Detail", new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1500f, 210f),
            Item.RarityColor(it.rarity), new Color(0.07f, 0.06f, 0.06f, 0.98f));
        UIKit.TextAt(tip, it.name, new Vector2(0f, 1f), new Vector2(420f, -30f), new Vector2(800f, 40f), 30, TextAnchor.MiddleLeft, Item.RarityColor(it.rarity));
        UIKit.TextAt(tip, $"{it.rarity} {Item.SlotName(it.slot)}   ·   Item Power {it.itemPower}", new Vector2(0f, 1f), new Vector2(420f, -64f), new Vector2(800f, 28f), 20, TextAnchor.MiddleLeft, UIKit.Dim);
        var lines = new List<string> { it.BaseLabel };
        if (it.FitNote(s.hero) != null) lines.Add(it.FitNote(s.hero));
        else if (WeaponTraits.Note(it) != null) lines.Add(WeaponTraits.Note(it));
        foreach (Affix a in it.affixes) lines.Add(Item.StatLabel(a.stat, a.value));
        if (LegendaryPowers.Label(it) != null) lines.Add(LegendaryPowers.Label(it));
        UIKit.TextAt(tip, string.Join("\n", lines), new Vector2(0f, 1f), new Vector2(420f, -140f), new Vector2(800f, 110f), 20, TextAnchor.UpperLeft, UIKit.Bone);

        Item worn = s.equipped[(int)it.slot];
        string compare;
        Color cc;
        if (worn == null) { compare = "Slot is empty: an upgrade."; cc = new Color(0.4f, 1f, 0.4f); }
        else
        {
            int diff = it.itemPower - worn.itemPower;
            compare = diff >= 0 ? $"+{diff} Item Power vs equipped" : $"-{-diff} Item Power vs equipped";
            cc = diff >= 0 ? new Color(0.4f, 1f, 0.4f) : new Color(1f, 0.4f, 0.35f);
        }
        CompareStrip(tip, worn == it ? null : worn, it, compare, cc, new Vector2(-600f, -102f), true);

        if (shopSelectedFromBag)
        {
            int value = s.SalvageValue(it);
            UIKit.MakeButton(tip, $"SELL  (+{value} gold)", new Vector2(1f, 0f), new Vector2(-230f, 55f), new Vector2(380f, 70f), new Color(0.35f, 0.25f, 0.06f, 1f), 28, () =>
            {
                s.Salvage(it);
                shopSelected = null;
                RefreshHud();
                BuildShop();
            });
        }
        else
        {
            int price = Vendor.BuyPrice(it);
            bool afford = s.gold >= price;
            UIKit.MakeButton(tip, afford ? $"BUY  ({price} gold)" : $"NOT ENOUGH GOLD ({price})", new Vector2(1f, 0f), new Vector2(-230f, 55f), new Vector2(380f, 70f),
                afford ? new Color(0.15f, 0.4f, 0.15f, 1f) : new Color(0.25f, 0.12f, 0.1f, 1f), 26, () =>
            {
                if (s.gold < price) { Toast("Not enough gold.", new Color(1f, 0.4f, 0.35f)); return; }
                if (!s.AddToInventory(it)) { Toast("Your bag is full. Sell something first.", new Color(1f, 0.4f, 0.35f)); return; }
                s.gold -= price;
                shopVendor.stock.Remove(it);
                shopSelected = null;
                s.Changed();
                RefreshHud();
                Toast($"Bought {it.name}", Item.RarityColor(it.rarity));
                BuildShop();
            });
        }
    }

    // ---------------- Test mode: jump to any stage ----------------

    void ShowStageSelect()
    {
        RectTransform root = NewScreen("Stage Select", 0.9f);
        Header(root, "TEST: JUMP TO STAGE");
        bool inGame = game.InGame;
        UIKit.TextAt(root, inGame ? "Your current hero jumps straight into the stage you pick (no need to beat the ones before)."
                                  : "Pick a hero, then a stage. The hero starts at the stage's suggested level with matching gear.",
            new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(1600f, 40f), 24, TextAnchor.MiddleCenter, UIKit.Dim);

        if (!inGame)
            for (int i = 0; i < HeroDef.All.Length; i++)
            {
                int idx = i;
                HeroDef h = HeroDef.All[i];
                UIKit.MakeButton(root, h.name, new Vector2(0.5f, 0.5f), new Vector2((i - 1.5f) * 310f, 290f), new Vector2(290f, 62f),
                    idx == testHero ? h.cardColor * 1.6f : new Color(0.12f, 0.1f, 0.1f, 0.95f), 26, () => { testHero = idx; ShowStageSelect(); }, UIKit.Bone);
            }

        for (int act = 0; act < 6; act++)
        {
            float x = (act - 2.5f) * 300f;
            UIKit.TextAt(root, StageDef.Acts[act], new Vector2(0.5f, 0.5f), new Vector2(x, 200f), new Vector2(290f, 40f), 24, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.45f));
            for (int k = 0; k < 3; k++)
            {
                StageDef s = StageDef.All[act * 3 + k];
                AddStageButton(root, s, new Vector2(x, 130f - k * 84f), new Color(0.12f, 0.09f, 0.09f, 0.95f));
            }
            if (act == StageDef.CasinoAct)
                AddStageButton(root, StageDef.All[StageDef.CasinoIndex], new Vector2(x, 130f - 3 * 84f), new Color(0.35f, 0.25f, 0.05f, 0.95f));
        }

        UIKit.TextAt(root, "In a test run:  F5 opens the stage exit  ·  F6 next stage  ·  F7 +1 level  ·  F8 +1000 gold  ·  T portal to town",
            new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(1600f, 40f), 24, TextAnchor.MiddleCenter, new Color(0.4f, 1f, 1f));
        Back(root);
    }

    void AddStageButton(RectTransform root, StageDef s, Vector2 pos, Color color)
    {
        string label = s.side ? $"SIDE: {s.name}\nlevel {s.Level}" : $"{s.index + 1}. {s.name}\nlevel {s.Level}";
        UIKit.MakeButton(root, label, new Vector2(0.5f, 0.5f), pos, new Vector2(290f, 76f), color, 20, () =>
        {
            Resume();
            if (game.InGame) game.TestJump(s.index);
            else game.TestStart(testHero, s.index);
        }, UIKit.Bone);
    }

    // ---------------- Opening film ----------------

    static string IntroVideoPath => System.IO.Path.Combine(Application.streamingAssetsPath, "Intro.mp4");

    IEnumerator IntroVideo(System.Action done)
    {
        RectTransform black = UIKit.Stretch(canvas, "Intro Film", Color.black);
        var rt = new RenderTexture(1280, 720, 0) { name = "Intro Film" };
        RawImage screen = UIKit.Picture(black, rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        screen.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        screen.GetComponent<AspectRatioFitter>().aspectRatio = 16f / 9f;
        Text skipHint = UIKit.TextAt(black, "Press any key to skip", new Vector2(1f, 0f), new Vector2(-200f, 40f), new Vector2(360f, 30f), 20, TextAnchor.MiddleRight, new Color(1f, 1f, 1f, 0.35f));

        GameObject host = new GameObject("Intro Video Player");
        VideoPlayer vp = host.AddComponent<VideoPlayer>();
        vp.playOnAwake = false;
        vp.source = VideoSource.Url;
        vp.url = IntroVideoPath;
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.targetTexture = rt;
        vp.isLooping = false;
        vp.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        vp.audioOutputMode = VideoAudioOutputMode.Direct;
        vp.SetDirectAudioVolume(0, GameAudio.Film);
        bool failed = false;
        vp.errorReceived += (_, msg) => { failed = true; Debug.LogWarning("[Azazel] Intro film: " + msg); };
        vp.Prepare();

        float wait = 0f;
        while (!vp.isPrepared && !failed && wait < 6f) { wait += Time.unscaledDeltaTime; yield return null; }
        if (!vp.isPrepared || failed)
        {
            Destroy(host);
            Destroy(black.gameObject);
            rt.Release();
            StartCoroutine(Intro(done));   // fall back to the logo sequence
            yield break;
        }

        vp.Play();
        float started = Time.unscaledTime;
        double length = vp.length > 0 ? vp.length : 20.0;
        while (Time.unscaledTime - started < length + 0.5f)
        {
            if (Time.unscaledTime - started > 0.5f && Input.anyKeyDown) break;
            if (Time.unscaledTime - started > 1f && !vp.isPlaying) break;
            yield return null;
        }

        // Hand over to the main menu: the menu appears under the last frame, which fades away.
        done();
        black.SetAsLastSibling();
        skipHint.gameObject.SetActive(false);
        Image bg = black.GetComponent<Image>();
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime;
            float a = 1f - Mathf.SmoothStep(0f, 1f, t);
            bg.color = new Color(0f, 0f, 0f, a);
            screen.color = new Color(1f, 1f, 1f, a);
            vp.SetDirectAudioVolume(0, GameAudio.Film * a);
            yield return null;
        }
        vp.Stop();
        Destroy(host);
        Destroy(black.gameObject);
        rt.Release();
    }

    // ---------------- The end ----------------

    // The demo's last screen, after stage 2.
    public void ShowDemoEnd()
    {
        CloseShop();
        SetPaused(true);
        RectTransform root = NewScreen("Demo End", 0.85f);
        UIKit.TextAt(root, "END OF THE DEMO", new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1600f, 120f), 96, TextAnchor.MiddleCenter, UIKit.Blood);
        UIKit.TextAt(root, $"Two gates are shut. {StageDef.MainCount - StageDef.PlayableCount} more stand between you and Azazel, in the full game.", new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1600f, 50f), 34, TextAnchor.MiddleCenter, UIKit.Bone);
        PlayerStats s = game.Stats;
        if (s)
            UIKit.TextAt(root, $"{s.DisplayName}, {s.hero.name}   ·   Level {s.level}   ·   {s.kills} possessed put down", new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1600f, 40f), 28, TextAnchor.MiddleCenter, Item.RarityColor(Rarity.Legendary));
        UIKit.TextAt(root, "Thanks for playing.", new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(1600f, 40f), 26, TextAnchor.MiddleCenter, UIKit.Dim);
        UIKit.MakeButton(root, "KEEP PLAYING", new Vector2(0.5f, 0.5f), new Vector2(-220f, -170f), new Vector2(380f, 80f), new Color(0.15f, 0.12f, 0.12f, 1f), 32, Resume, UIKit.Bone);
        UIKit.MakeButton(root, "MAIN MENU", new Vector2(0.5f, 0.5f), new Vector2(220f, -170f), new Vector2(380f, 80f), UIKit.Blood, 32, ShowMainMenu, UIKit.Bone);
    }

    public void ShowVictory()
    {
        CloseShop();
        SetPaused(true);
        RectTransform root = NewScreen("Victory", 0.85f);
        UIKit.TextAt(root, "AZAZEL HAS FALLEN", new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1600f, 120f), 96, TextAnchor.MiddleCenter, UIKit.Blood);
        UIKit.TextAt(root, "The main gate is closed. The rift is quiet... for now.", new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1600f, 50f), 34, TextAnchor.MiddleCenter, UIKit.Bone);
        PlayerStats s = game.Stats;
        if (s)
            UIKit.TextAt(root, $"{s.DisplayName}, {s.hero.name}   ·   Level {s.level}   ·   {s.kills} possessed put down", new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1600f, 40f), 28, TextAnchor.MiddleCenter, Item.RarityColor(Rarity.Legendary));
        UIKit.TextAt(root, "Thanks for playing the prototype.", new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(1600f, 40f), 26, TextAnchor.MiddleCenter, UIKit.Dim);
        UIKit.MakeButton(root, "KEEP PLAYING", new Vector2(0.5f, 0.5f), new Vector2(-220f, -170f), new Vector2(380f, 80f), new Color(0.15f, 0.12f, 0.12f, 1f), 32, Resume, UIKit.Bone);
        UIKit.MakeButton(root, "MAIN MENU", new Vector2(0.5f, 0.5f), new Vector2(220f, -170f), new Vector2(380f, 80f), UIKit.Blood, 32, ShowMainMenu, UIKit.Bone);
    }
}
