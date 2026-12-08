using UnityEngine;
using UnityEngine.UI;

// The wallet screen (B): dollars, the three coins, their prices, and buy / sell buttons.
public partial class GameUI
{
    GameObject walletRoot;
    bool walletHooked;
    public bool WalletOpen => walletRoot != null;

    public void ToggleWallet()
    {
        if (WalletOpen) CloseWallet();
        else if (game.InGame && !MenuOpen) BuildWallet();
    }

    public void CloseWallet()
    {
        if (walletRoot) Destroy(walletRoot);
        walletRoot = null;
    }

    void BuildWallet()
    {
        if (!walletHooked) { walletHooked = true; Wallet.Changed += () => { if (WalletOpen) BuildWallet(); RefreshHud(); }; }
        if (walletRoot) Destroy(walletRoot);
        PlayerStats s = game.Stats;
        if (!s) return;

        RectTransform root = UIKit.Stretch(canvas, "Wallet", new Color(0.02f, 0.02f, 0.04f, 0.8f));
        walletRoot = root.gameObject;
        Vector2 mid = new Vector2(0.5f, 0.5f);
        UIKit.Card(root, "Wallet Card", mid, Vector2.zero, new Vector2(1320f, 760f));
        UIKit.TitleAt(root, "WALLET", mid, new Vector2(-420f, 320f), new Vector2(400f, 70f), 48, TextAnchor.MiddleLeft);
        UIKit.MetaAt(root, "RIFTPAY  ·  SECURE LINK", mid, new Vector2(-420f, 272f), new Vector2(400f, 30f), 16, TextAnchor.MiddleLeft, UIKit.Cyber);
        UIKit.MakeButton(root, "X", mid, new Vector2(600f, 320f), new Vector2(70f, 70f), new Color(0.3f, 0.05f, 0.05f, 0.9f), 34, CloseWallet);

        float coins = Wallet.CoinValue;
        UIKit.TextAt(root, "DOLLARS", mid, new Vector2(130f, 335f), new Vector2(300f, 28f), 18, TextAnchor.MiddleRight, UIKit.TextMuted);
        UIKit.TextAt(root, Wallet.Money(s.gold), mid, new Vector2(130f, 295f), new Vector2(300f, 50f), 40, TextAnchor.MiddleRight, UIKit.Gold);
        UIKit.TextAt(root, "IN COINS", mid, new Vector2(400f, 335f), new Vector2(240f, 28f), 18, TextAnchor.MiddleRight, UIKit.TextMuted);
        UIKit.TextAt(root, Wallet.Money(coins), mid, new Vector2(400f, 295f), new Vector2(240f, 50f), 40, TextAnchor.MiddleRight, UIKit.Cyber);

        for (int i = 0; i < Wallet.Coins.Length; i++)
        {
            int idx = i;
            Wallet.Coin c = Wallet.Coins[i];
            float y = 150f - i * 150f;
            UIKit.Card(root, c.ticker, mid, new Vector2(0f, y), new Vector2(1240f, 130f), new Color(0.07f, 0.085f, 0.12f, 0.95f));
            UIKit.TitleAt(root, c.ticker, mid, new Vector2(-520f, y + 18f), new Vector2(160f, 50f), 34, TextAnchor.MiddleLeft, c.color);
            UIKit.TextAt(root, c.name, mid, new Vector2(-500f, y - 22f), new Vector2(200f, 28f), 18, TextAnchor.MiddleLeft, UIKit.TextMain);
            UIKit.TextAt(root, c.blurb, mid, new Vector2(-470f, y - 46f), new Vector2(260f, 24f), 14, TextAnchor.MiddleLeft, UIKit.TextMuted);

            float price = Wallet.Price[i], prev = Mathf.Max(Wallet.Prev[i], 1e-4f);
            float change = (price / prev - 1f) * 100f;
            Color trend = change >= 0f ? UIKit.Tactical : UIKit.Lava;
            UIKit.TextAt(root, "$" + price.ToString(price < 10f ? "0.000" : "0.00"), mid, new Vector2(-230f, y + 16f), new Vector2(220f, 40f), 30, TextAnchor.MiddleRight, UIKit.TextMain);
            UIKit.TextAt(root, (change >= 0f ? "+" : "") + change.ToString("0.0") + "%", mid, new Vector2(-230f, y - 24f), new Vector2(220f, 28f), 20, TextAnchor.MiddleRight, trend);

            float value = Wallet.Held[i] * price, paid = Wallet.Paid[i];
            UIKit.TextAt(root, Wallet.Held[i] > 0f ? Wallet.Held[i].ToString("0.###") + " " + c.ticker : "none held", mid, new Vector2(20f, y + 16f), new Vector2(230f, 34f), 22, TextAnchor.MiddleRight, UIKit.TextMain);
            if (Wallet.Held[i] > 0f)
            {
                float pl = value - paid;
                UIKit.TextAt(root, $"{Wallet.Money(value)}  ({(pl >= 0f ? "+" : "-")}{Wallet.Money(Mathf.Abs(pl))})", mid, new Vector2(20f, y - 24f), new Vector2(260f, 28f), 18, TextAnchor.MiddleRight, pl >= 0f ? UIKit.Tactical : UIKit.Lava);
            }

            Color buy = new Color(0.1f, 0.25f, 0.12f, 1f), sell = new Color(0.35f, 0.1f, 0.08f, 1f), off = new Color(0.1f, 0.1f, 0.12f, 1f);
            bool canBuy = s.gold > 0, canSell = Wallet.Held[i] > 0f;
            UIKit.MakeButton(root, "BUY 25%", mid, new Vector2(250f, y), new Vector2(140f, 64f), canBuy ? buy : off, 20, () => Trade(Wallet.Buy(idx, s, Mathf.CeilToInt(s.gold * 0.25f)), c, true));
            UIKit.MakeButton(root, "BUY ALL", mid, new Vector2(400f, y), new Vector2(140f, 64f), canBuy ? buy : off, 20, () => Trade(Wallet.Buy(idx, s, s.gold), c, true));
            UIKit.MakeButton(root, "SELL ALL", mid, new Vector2(550f, y), new Vector2(140f, 64f), canSell ? sell : off, 20, () => Trade(Wallet.Sell(idx, s, 1f), c, false));
        }

        UIKit.TextAt(root, "Shops take dollars only. Prices move every few seconds while you play. Every conversion costs a 2% fee. Coins can lose value.",
            mid, new Vector2(0f, -330f), new Vector2(1240f, 30f), 17, TextAnchor.MiddleCenter, UIKit.TextMuted);
        if (toastText) toastText.transform.parent.SetAsLastSibling();
    }

    void Trade(int dollars, Wallet.Coin c, bool bought)
    {
        if (dollars <= 0) { Toast(bought ? "No dollars to convert." : "Nothing to sell.", UIKit.Dim); return; }
        SoundFX.Play(SoundFX.Coin, Camera.main ? Camera.main.transform.position : Vector3.zero, 0.5f);
        Toast(bought ? $"Converted {Wallet.Money(dollars)} to {c.ticker}" : $"Sold {c.ticker} for {Wallet.Money(dollars)}", c.color);
    }
}
