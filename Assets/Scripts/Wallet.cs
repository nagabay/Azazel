using System;
using UnityEngine;

// The hero's digital wallet. Money picked up on the street lands here as dollars.
// Dollars can be moved into three made-up coins whose prices move while you play:
//   EMB  Ember Dollar   steady. Barely moves, creeps upward. The safe choice.
//   RFT  RiftCoin       swings. Jumps when a Rift Guardian falls (the world believes it can win).
//   HEX  HexToken       wild. Can double, can crash.
// Shops only take dollars, so you sell coins back before spending. Every conversion costs a 2% fee.
// It is a risk-and-reward side game: hold through a stage and you may come back richer, or poorer.
public static class Wallet
{
    public struct Coin
    {
        public string name, ticker, blurb;
        public float basePrice, drift, swing;
        public Color color;
    }

    public static readonly Coin[] Coins =
    {
        new Coin { name = "Ember Dollar", ticker = "EMB", blurb = "Steady. Slow, safe growth.",          basePrice = 1f,   drift = 0.004f, swing = 0.006f, color = new Color(1f, 0.6f, 0.25f) },
        new Coin { name = "RiftCoin",     ticker = "RFT", blurb = "Swings. Surges when Guardians fall.", basePrice = 25f,  drift = 0.006f, swing = 0.07f,  color = new Color(0.3f, 0.85f, 1f) },
        new Coin { name = "HexToken",     ticker = "HEX", blurb = "Wild. Big wins, big crashes.",        basePrice = 140f, drift = 0.004f, swing = 0.17f,  color = new Color(0.75f, 0.4f, 1f) },
    };

    public const float Fee = 0.02f;
    public const float TickSeconds = 25f;

    public static float[] Held = new float[3];
    public static float[] Price = { 1f, 25f, 140f };
    public static float[] Prev = { 1f, 25f, 140f };
    public static float[] Paid = new float[3];     // dollars put into what is held now, to show profit or loss
    public static event Action Changed;

    static float timer;

    public static string Money(float dollars) => "$" + Mathf.FloorToInt(dollars).ToString("N0");

    public static float CoinValue
    {
        get
        {
            float v = 0f;
            for (int i = 0; i < 3; i++) v += Held[i] * Price[i];
            return v;
        }
    }

    public static void Load(SaveData d)
    {
        for (int i = 0; i < 3; i++)
        {
            Held[i] = d.coinHeld != null && d.coinHeld.Length == 3 ? Mathf.Max(0f, d.coinHeld[i]) : 0f;
            Paid[i] = d.coinPaid != null && d.coinPaid.Length == 3 ? Mathf.Max(0f, d.coinPaid[i]) : 0f;
            float p = d.coinPrice != null && d.coinPrice.Length == 3 ? d.coinPrice[i] : 0f;
            Price[i] = p > 0f ? p : Coins[i].basePrice;
            Prev[i] = Price[i];
        }
        timer = 0f;
        Changed?.Invoke();
    }

    public static void Save(SaveData d)
    {
        d.coinHeld = (float[])Held.Clone();
        d.coinPaid = (float[])Paid.Clone();
        d.coinPrice = (float[])Price.Clone();
    }

    // Called every frame while a hero is in play. Prices move only while the game is running.
    public static void Update(float dt)
    {
        timer += dt;
        if (timer < TickSeconds) return;
        timer = 0f;
        Tick();
    }

    static float Gauss()
    {
        float u = Mathf.Max(1e-4f, UnityEngine.Random.value), v = UnityEngine.Random.value;
        return Mathf.Sqrt(-2f * Mathf.Log(u)) * Mathf.Cos(2f * Mathf.PI * v);
    }

    static void Tick()
    {
        for (int i = 0; i < 3; i++)
        {
            Coin c = Coins[i];
            Prev[i] = Price[i];
            float pull = -0.01f * Mathf.Log(Price[i] / c.basePrice);     // far above the base price it gets heavier, far below it gets lighter
            Price[i] = Mathf.Clamp(Price[i] * Mathf.Exp(c.drift + pull + c.swing * Gauss()), c.basePrice * 0.1f, c.basePrice * 15f);
        }
        Changed?.Invoke();
    }

    // News that moves the market. Returns a line to show the player.
    public static string MarketEvent(bool actBoss)
    {
        float up = UnityEngine.Random.Range(0.08f, 0.2f) * (actBoss ? 2f : 1f);
        Prev[1] = Price[1];
        Price[1] *= 1f + up;
        Prev[2] = Price[2];
        bool hexUp = UnityEngine.Random.value < 0.5f;
        Price[2] *= hexUp ? 1f + up * 1.5f : 1f - up * 0.8f;
        Changed?.Invoke();
        return $"MARKET NEWS: Guardian down. RFT +{Mathf.RoundToInt(up * 100f)}%, HEX {(hexUp ? "soars" : "dumps")}.  [B] wallet";
    }

    // Dollars -> coin. Returns the dollars actually spent.
    public static int Buy(int coin, PlayerStats s, int dollars)
    {
        dollars = Mathf.Clamp(dollars, 0, s.gold);
        if (dollars <= 0) return 0;
        s.gold -= dollars;
        Held[coin] += dollars * (1f - Fee) / Price[coin];
        Paid[coin] += dollars;
        Changed?.Invoke();
        return dollars;
    }

    // Coin -> dollars. Returns the dollars received.
    public static int Sell(int coin, PlayerStats s, float fraction)
    {
        fraction = Mathf.Clamp01(fraction);
        float units = Held[coin] * fraction;
        if (units <= 0f) return 0;
        int dollars = Mathf.FloorToInt(units * Price[coin] * (1f - Fee));
        Held[coin] -= units;
        Paid[coin] *= 1f - fraction;
        if (Held[coin] < 1e-5f) { Held[coin] = 0f; Paid[coin] = 0f; }
        s.gold += dollars;
        Changed?.Invoke();
        return dollars;
    }
}
