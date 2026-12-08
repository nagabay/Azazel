using System;
using System.Collections.Generic;
using UnityEngine;

public enum ItemSlot { Weapon, Offhand, Helm, Chest, Gloves, Boots, Amulet, Ring, Magazine }   // Magazine: the gun heroes only (Veteran, Siren)
public enum Rarity { Common, Magic, Rare, Legendary, Unique }
public enum Stat { Damage, MaxHealth, Armor, AttackSpeed, MoveSpeed, CritChance, Cooldown, LifeOnKill }

[Serializable]
public class Affix
{
    public Stat stat;
    public float value;
}

[Serializable]
public class Item
{
    public string name;
    public ItemSlot slot;
    public Rarity rarity;
    public int itemPower;
    public float baseValue;     // damage for weapons, armor for everything else
    public int heroStyle;
    public List<Affix> affixes = new List<Affix>();
    public string power;        // Legendary / Unique only: a skill-tree rule this item grants one extra rank of (see LegendaryPowers)

    public bool IsWeapon => slot == ItemSlot.Weapon;

    // Weapons are not tied to one hero: anyone can pick up, carry and use any of them. But each kind was made for one hero's
    // way of fighting (heroStyle), and in other hands it is clumsy: it hits for less and is slower, and its own trick is lost.
    public const float MisfitDamage = 0.6f, MisfitSpeed = 0.8f;
    public bool FitsHero(HeroDef hero) => !IsWeapon || hero == null || heroStyle == (int)hero.style;
    // A line for the item's details when the weapon was not made for this hero (null when it fits or is not a weapon).
    public string FitNote(HeroDef hero)
    {
        if (FitsHero(hero)) return null;
        string maker = HeroDef.All[Mathf.Clamp(heroStyle, 0, HeroDef.All.Length - 1)].name;
        return $"<color=#FF8A5C>Made for {maker}. You can use it, but not well: {Mathf.RoundToInt((1f - MisfitDamage) * 100f)}% less damage, {Mathf.RoundToInt((1f - MisfitSpeed) * 100f)}% slower attacks.</color>";
    }
    public bool IsMagazine => slot == ItemSlot.Magazine;
    // The Brute's big weapons take both hands: no shield while one is held (see PlayerStats.Equip).
    public bool TwoHanded => IsWeapon && heroStyle == 0 && IsTwoHandedName(name);
    public static bool IsTwoHandedName(string n)
    {
        if (string.IsNullOrEmpty(n)) return false;
        n = n.ToLower();
        return n.Contains("sledge") || n.Contains("maul") || n.Contains("lumber axe") || n.Contains("gatebreaker");
    }
    // Only the heroes with guns load magazines.
    public static bool UsesMagazines(int heroStyle) => heroStyle == 1 || heroStyle == 3;

    public static Color RarityColor(Rarity r)
    {
        switch (r)
        {
            case Rarity.Magic: return new Color(0.4f, 0.6f, 1f);
            case Rarity.Rare: return new Color(1f, 0.9f, 0.3f);
            case Rarity.Legendary: return new Color(1f, 0.55f, 0.1f);
            case Rarity.Unique: return new Color(0.88f, 0.75f, 0.5f);
            default: return new Color(0.85f, 0.85f, 0.85f);
        }
    }

    public static string SlotName(ItemSlot s)
    {
        switch (s)
        {
            case ItemSlot.Offhand: return "Off-hand";
            case ItemSlot.Magazine: return "Magazine";
            default: return s.ToString();
        }
    }

    public string BaseLabel => IsWeapon ? $"{baseValue:0} Damage" : IsMagazine ? $"+{baseValue:0}% Magazine Size" : $"{baseValue:0} Armor";

    public static string StatLabel(Stat stat, float value)
    {
        switch (stat)
        {
            case Stat.Damage: return $"+{value:0.#}% Damage";
            case Stat.MaxHealth: return $"+{value:0} Maximum Life";
            case Stat.Armor: return $"+{value:0} Armor";
            case Stat.AttackSpeed: return $"+{value:0.#}% Attack Speed";
            case Stat.MoveSpeed: return $"+{value:0.#}% Movement Speed";
            case Stat.Cooldown: return $"Skills recharge {value:0.#}% faster";
            case Stat.LifeOnKill: return $"+{value:0} Life on every kill";
            default: return $"+{value:0.#}% Critical Strike Chance";
        }
    }
}

public static class ItemGenerator
{
    // [heroStyle][variant] — 0 Brute, 1 Veteran, 2 Doctor
    static readonly string[][] Weapons =
    {
        new[] { "Sledgehammer", "Fire Axe", "Crowbar", "Rebar Club", "Wrecking Maul", "Club Hammer", "Lumber Axe" },   // two-handed: Sledgehammer, Wrecking Maul, Lumber Axe
        new[] { "Assault Rifle", "Combat Shotgun", "Service Pistol", "Marksman Rifle", "Compact SMG" },
        new[] { "Control Gauntlet", "Tesla Glove", "Drone Controller", "Neural Link" },
        new[] { "Twin Pistols", "Silenced Pistols", "Revolver Pair", "Derringer Pair" },
    };
    static readonly string[][] Offhands =
    {
        new[] { "Riot Shield", "Car Door Shield", "Manhole Cover" },
        new[] { "Ballistic Shield", "Grenade Pouch", "Tactical Light" },
        new[] { "Drone Bay", "EMP Emitter", "Shield Generator" },
        new[] { "Hypnotic Pendant", "Smoke Compact", "Ink Charm" },
    };
    static readonly string[][] Helms =
    {
        new[] { "Hard Hat", "Welding Mask" },
        new[] { "Tactical Helmet", "Night Vision Goggles" },
        new[] { "AR Visor", "Neural Headset" },
        new[] { "Mirror Shades", "Veiled Hat" },
    };
    static readonly string[][] Chests =
    {
        new[] { "Work Vest", "Leather Jacket" },
        new[] { "Plate Carrier", "Flak Vest" },
        new[] { "Lab Coat", "Insulated Coat" },
        new[] { "Black Leather Jacket", "Silk Trench Coat" },
    };
    static readonly string[][] Gloves =
    {
        new[] { "Work Gloves", "Knuckle Wraps" },
        new[] { "Tactical Gloves", "Shooting Gloves" },
        new[] { "Insulated Gloves", "Haptic Gloves" },
        new[] { "Fingerless Gloves", "Lace Gloves" },
    };
    static readonly string[][] Boots =
    {
        new[] { "Steel-Toe Boots", "Biker Boots" },
        new[] { "Combat Boots", "Jungle Boots" },
        new[] { "Lab Shoes", "Mag Boots" },
        new[] { "Heeled Combat Boots", "Chelsea Boots" },
    };
    // [heroStyle]: magazines for the two gun heroes (none for the Brute or the Doctor).
    static readonly string[][] Magazines =
    {
        new string[0],
        new[] { "Extended Magazine", "Drum Magazine", "Speed Mag Clip", "Tactical Bandolier" },
        new string[0],
        new[] { "Extended Clips", "Speed Loader", "Garter Holster", "Bullet Belt" },
    };
    static readonly string[] Amulets = { "Neural Implant", "Dog Tags", "Stim Injector", "Saint Medallion" };
    static readonly string[] Rings = { "Signal Jammer", "Smart Ring", "Exo Brace", "Cult Signet" };

    public static string[][] AllWeapons => Weapons;
    public static string[][] AllOffhands => Offhands;

    static readonly string[] MagicPrefixes = { "Reinforced", "Sturdy", "Tuned", "Sharpened" };
    static readonly string[] RarePrefixes = { "Brutal", "Hexed", "Overclocked", "Blessed", "Feral", "Hollow", "Burning", "Silent" };
    static readonly string[] LegendarySuffixes = { "of the Gate", "of the Fallen City", "of the Last Shift", "of the Long Night" };
    static readonly string[] UniqueNames = { "Gatebreaker", "The Last Paycheck", "Saint of Route 66", "Azazel's Spite" };

    static readonly float[] RarityPower = { 1f, 1.15f, 1.35f, 1.6f, 1.8f };
    static readonly int[] RarityAffixes = { 0, 1, 2, 3, 4 };

    public static bool AnyHeroWeapons = true;     // weapons of every hero's kind turn up, whoever is playing
    static bool ownWeapon;                        // set while the starting weapon is made

    public static Item Generate(int heroStyle, int level, float luck, ItemSlot? forceSlot = null, Rarity? forceRarity = null)
    {
        Rarity rarity = forceRarity ?? RollRarity(luck);
        ItemSlot slot = forceSlot ?? (ItemSlot)UnityEngine.Random.Range(0, Item.UsesMagazines(heroStyle) ? 9 : 8);
        if (slot == ItemSlot.Magazine && !Item.UsesMagazines(heroStyle)) slot = ItemSlot.Ring;
        // Weapons found in the world come from every hero's arsenal: about half the time one made for this hero, otherwise
        // one of the others' (see Item.FitsHero). A forced slot with ownWeapon set (the starting weapon) is always the hero's own.
        int family = heroStyle;
        if (slot == ItemSlot.Weapon && AnyHeroWeapons && !ownWeapon && UnityEngine.Random.value < 0.5f)
            family = (heroStyle + UnityEngine.Random.Range(1, Weapons.Length)) % Weapons.Length;
        var item = new Item { slot = slot, rarity = rarity, heroStyle = family };
        heroStyle = family;

        item.itemPower = Mathf.Max(10, Mathf.RoundToInt((80 + level * 12 + UnityEngine.Random.Range(-8, 9)) * RarityPower[(int)rarity]));
        item.baseValue = slot == ItemSlot.Weapon ? item.itemPower * 0.3f : slot == ItemSlot.Magazine ? Mathf.Clamp(item.itemPower * 0.22f, 10f, 120f) : item.itemPower * 0.12f;

        int count = RarityAffixes[(int)rarity] + (rarity == Rarity.Rare && UnityEngine.Random.value < 0.5f ? 1 : 0);
        var pool = new List<Stat> { Stat.Damage, Stat.MaxHealth, Stat.Armor, Stat.AttackSpeed, Stat.MoveSpeed, Stat.CritChance };
        if (slot == ItemSlot.Helm || slot == ItemSlot.Amulet || slot == ItemSlot.Ring || slot == ItemSlot.Offhand) pool.Add(Stat.Cooldown);   // gear that sharpens the hero's powers
        if (slot == ItemSlot.Chest || slot == ItemSlot.Gloves || slot == ItemSlot.Amulet || slot == ItemSlot.Weapon) pool.Add(Stat.LifeOnKill);
        if (slot == ItemSlot.Magazine) { pool.Remove(Stat.MaxHealth); pool.Remove(Stat.Armor); pool.Remove(Stat.MoveSpeed); }   // a magazine sharpens the gun
        float quality = rarity >= Rarity.Legendary ? 1.3f : 1f;
        for (int i = 0; i < count && pool.Count > 0; i++)
        {
            Stat s = pool[UnityEngine.Random.Range(0, pool.Count)];
            pool.Remove(s);
            item.affixes.Add(new Affix { stat = s, value = AffixValue(s, item.itemPower) * UnityEngine.Random.Range(0.7f, 1.1f) * quality });
        }

        item.name = BuildName(heroStyle, slot, rarity);
        if (rarity >= Rarity.Legendary) item.power = LegendaryPowers.Roll(heroStyle);
        return item;
    }

    // A weapon of the hero's own kind, whatever turns up elsewhere (rewards made for him).
    public static Item OwnWeapon(int heroStyle, int level, float luck, Rarity rarity)
    {
        ownWeapon = true;
        Item w = Generate(heroStyle, level, luck, ItemSlot.Weapon, rarity);
        ownWeapon = false;
        return w;
    }

    public static Item Starter(int heroStyle)
    {
        ownWeapon = true;
        Item w = Generate(heroStyle, 1, 0f, ItemSlot.Weapon, Rarity.Common);
        ownWeapon = false;
        w.itemPower = 80;
        w.baseValue = 24f;
        return w;
    }

    static float AffixValue(Stat s, int ip)
    {
        switch (s)
        {
            case Stat.Damage: return ip * 0.06f;
            case Stat.MaxHealth: return ip * 0.5f;
            case Stat.Armor: return ip * 0.25f;
            case Stat.AttackSpeed: return ip * 0.03f;
            case Stat.MoveSpeed: return ip * 0.02f;
            case Stat.Cooldown: return ip * 0.04f;
            case Stat.LifeOnKill: return ip * 0.03f;
            default: return ip * 0.02f;
        }
    }

    static Rarity RollRarity(float luck)
    {
        float v = UnityEngine.Random.value;
        float unique = 0.01f + luck * 0.03f;
        float legendary = 0.05f + luck * 0.12f;
        float rare = 0.2f + luck * 0.15f;
        float magic = 0.45f;
        if (v < unique) return Rarity.Unique;
        if (v < unique + legendary) return Rarity.Legendary;
        if (v < unique + legendary + rare) return Rarity.Rare;
        if (v < unique + legendary + rare + magic) return Rarity.Magic;
        return Rarity.Common;
    }

    static string Pick(string[] options) => options[UnityEngine.Random.Range(0, options.Length)];

    // Which of the hero's two looks for this slot an item is: 1 or 2 (0: nothing equipped, or a slot that is not worn on the body).
    // "Reinforced Tactical Helmet of the Gate" is the Tactical Helmet; an item with a name all of its own takes one of the two.
    public static int Variant(Item it)
    {
        if (it == null || string.IsNullOrEmpty(it.name)) return 0;
        int hero = Mathf.Clamp(it.heroStyle, 0, 3);
        string[] names = it.slot == ItemSlot.Helm ? Helms[hero] : it.slot == ItemSlot.Chest ? Chests[hero]
            : it.slot == ItemSlot.Gloves ? Gloves[hero] : it.slot == ItemSlot.Boots ? Boots[hero] : null;
        if (names == null) return 0;
        string n = it.name.ToLower().Replace("-", " ");
        for (int i = 0; i < names.Length; i++)
            if (n.Contains(names[i].ToLower().Replace("-", " "))) return i + 1;
        int sum = 0;
        foreach (char c in it.name) sum += c;
        return 1 + sum % names.Length;
    }

    static string BaseName(int hero, ItemSlot slot)
    {
        hero = Mathf.Clamp(hero, 0, 3);
        switch (slot)
        {
            case ItemSlot.Weapon: return Pick(Weapons[hero]);
            case ItemSlot.Offhand: return Pick(Offhands[hero]);
            case ItemSlot.Helm: return Pick(Helms[hero]);
            case ItemSlot.Chest: return Pick(Chests[hero]);
            case ItemSlot.Gloves: return Pick(Gloves[hero]);
            case ItemSlot.Boots: return Pick(Boots[hero]);
            case ItemSlot.Amulet: return Pick(Amulets);
            case ItemSlot.Magazine: return Magazines[hero].Length > 0 ? Pick(Magazines[hero]) : Pick(Rings);
            default: return Pick(Rings);
        }
    }

    static string BuildName(int hero, ItemSlot slot, Rarity rarity)
    {
        string b = BaseName(hero, slot);
        switch (rarity)
        {
            case Rarity.Magic: return Pick(MagicPrefixes) + " " + b;
            case Rarity.Rare: return Pick(RarePrefixes) + " " + b;
            case Rarity.Legendary: return b + " " + Pick(LegendarySuffixes);
            case Rarity.Unique: return Pick(UniqueNames);
            default: return b;
        }
    }
}

// Legendary powers (design doc: legendary items change how a skill works). A Legendary or Unique item carries one
// skill-tree rule of its hero and grants one extra rank of it while worn, on top of any points spent there, so a piece of
// gear can open a rule the hero has no points in yet, or push one past its usual top rank.
public static class LegendaryPowers
{
    // [heroStyle]: the rules that change how a skill plays, not plain stats.
    static readonly string[][] Pool =
    {
        new[] { "b.aftershock", "b.unbreak", "b.rampage", "b.roar", "b.wind" },
        new[] { "v.cluster", "v.suppress", "v.medkit", "v.radius" },
        new[] { "d.swarm", "d.emp", "d.chain", "d.servo", "d.leech" },
        new[] { "s.heart", "s.mind", "s.charm", "s.haven" },
    };

    public static string Roll(int heroStyle)
    {
        string[] p = Pool[Mathf.Clamp(heroStyle, 0, Pool.Length - 1)];
        return p[UnityEngine.Random.Range(0, p.Length)];
    }

    // How many worn items carry this rule.
    public static int Worn(PlayerStats stats, string id)
    {
        if (!stats || string.IsNullOrEmpty(id)) return 0;
        int n = 0;
        foreach (Item it in stats.equipped) if (it != null && it.power == id) n++;
        return n;
    }

    public static string Label(Item it)
    {
        if (it == null || string.IsNullOrEmpty(it.power)) return null;
        TreeNode n = SkillTrees.Find((CombatStyle)Mathf.Clamp(it.heroStyle, 0, 3), it.power);
        return n == null ? null : $"LEGENDARY: +1 rank of {n.name}";
    }
}
