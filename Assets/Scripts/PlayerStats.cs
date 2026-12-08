using System;
using System.Collections.Generic;
using UnityEngine;

// Hero progression and gear: level, XP, gold, 9 equipment slots (the 9th, the magazine, for the gun heroes) and a 30-slot bag.
public class PlayerStats : MonoBehaviour
{
    public const int InventorySize = 30;
    public const int MaxLevel = 40;
    public const int SlotCount = 9;

    public HeroDef hero;
    public int heroIndex;
    public string heroName;
    public int stage, unlockedStage;   // where the hero is on the journey
    public int storySeen;              // bit n: the story scene before stage n has been shown
    public string DisplayName => string.IsNullOrEmpty(heroName) ? hero.name : heroName;
    public int level = 1;
    public float xp;
    public int gold;
    public int kills;
    public int potions = 4;
    public int maxPotions = 4;
    public Item[] equipped = new Item[SlotCount];
    // Ammunition carried between stages (see PlayerCombat.Arsenal). -1: not handed out yet.
    public int ammo = -1;                         // spare rounds, not counting the ones in the gun
    public int[] grenades = { -1, -1, -1 };       // the Veteran's frag, smoke and flash grenades
    public int rockets = -1;                      // the Veteran's bazooka
    public int grenadeType;
    public int story;                             // story steps done: the Rift Engine, the First Herald, Ada freed
    public int adaBrief;                          // bit n: Ada has briefed stage n and handed out its side jobs
    public long npcJobs;                          // bit (stage * 3 + shopkeeper): that shopkeeper's side job on that stage is done and paid
    public List<Item> inventory = new List<Item>();

    public event Action OnChanged;
    public event Action<int> OnLevelUp;

    public float XpToNext => 100f * Mathf.Pow(level, 1.5f);

    SkillTree tree;
    public SkillTree Tree => tree ? tree : (tree = GetComponent<SkillTree>());

    public float Total(Stat s)
    {
        float t = s != Stat.MaxHealth && Tree ? Tree.StatBonus(s) : 0f;   // the skill tree's plain stats (max life is a percent there: see MaxHealth)
        foreach (Item it in equipped)
            if (it != null)
                foreach (Affix a in it.affixes)
                    if (a.stat == s) t += a.value;
        return t;
    }

    // A weapon made for another hero's way of fighting is clumsy in these hands (Item.FitsHero).
    public bool WeaponFits => equipped[(int)ItemSlot.Weapon] == null || equipped[(int)ItemSlot.Weapon].FitsHero(hero);
    public float WeaponDamage => equipped[(int)ItemSlot.Weapon] != null ? equipped[(int)ItemSlot.Weapon].baseValue * (WeaponFits ? 1f : Item.MisfitDamage) : 15f;
    public float DamageMultiplier => (1f + Total(Stat.Damage) / 100f) * (1f + (level - 1) * 0.05f);
    public float MaxHealth => hero.health * (1f + (level - 1) * 0.08f) * (1f + (Tree ? Tree.StatBonus(Stat.MaxHealth) : 0f) / 100f) + Total(Stat.MaxHealth);
    public float AttackSpeedMultiplier => (1f + Total(Stat.AttackSpeed) / 100f) * (WeaponFits ? 1f : Item.MisfitSpeed);
    public float MoveSpeed => hero.moveSpeed * (1f + Total(Stat.MoveSpeed) / 100f);
    public float CritChance => Mathf.Clamp01(0.05f + Total(Stat.CritChance) / 100f);

    public float Armor
    {
        get
        {
            float a = Total(Stat.Armor);
            foreach (Item it in equipped)
                if (it != null && !it.IsWeapon && !it.IsMagazine) a += it.baseValue;
            return a;
        }
    }

    public float DamageReduction => Armor / (Armor + 300f);

    // A single "power" number for the hero: level plus the average Item Power of worn gear.
    public int Power
    {
        get
        {
            int sum = 0;
            foreach (Item it in equipped) if (it != null) sum += it.itemPower;
            return level * 10 + sum / (Item.UsesMagazines(hero != null ? (int)hero.style : 0) ? 9 : 8);
        }
    }

    public float RollDamage(float scale, out bool crit)
    {
        crit = UnityEngine.Random.value < CritChance;
        return WeaponDamage * DamageMultiplier * scale * (crit ? 1.5f : 1f);
    }

    public void AddXp(float amount)
    {
        xp += amount;
        while (level < MaxLevel && xp >= XpToNext)
        {
            xp -= XpToNext;
            level++;
            OnLevelUp?.Invoke(level);
        }
        if (level >= MaxLevel) xp = 0f;
        Changed();
    }

    public bool AddToInventory(Item it)
    {
        if (inventory.Count >= InventorySize) return false;
        inventory.Add(it);
        Changed();
        return true;
    }

    // Why the last Equip did something more than the swap, or refused: for the inventory screen to show. Null when nothing to say.
    public string equipNote;

    public bool Equip(Item it)
    {
        equipNote = null;
        int s = (int)it.slot;
        Item weapon = equipped[(int)ItemSlot.Weapon];
        // A two-handed weapon leaves no hand for a shield.
        if (it.slot == ItemSlot.Offhand && weapon != null && weapon.TwoHanded)
        {
            equipNote = $"Two hands on the {weapon.name}: no room for a shield.";
            return false;
        }
        if (it.slot == ItemSlot.Magazine && hero != null && !Item.UsesMagazines((int)hero.style)) { equipNote = "Only the gun heroes load magazines."; return false; }
        inventory.Remove(it);
        if (equipped[s] != null) inventory.Add(equipped[s]);
        equipped[s] = it;
        if (it.IsWeapon && !it.FitsHero(hero))
            equipNote = $"The {it.name} was made for {HeroDef.All[Mathf.Clamp(it.heroStyle, 0, HeroDef.All.Length - 1)].name}: you hit for less and slower with it.";
        if (it.TwoHanded && equipped[(int)ItemSlot.Offhand] != null)
        {
            inventory.Add(equipped[(int)ItemSlot.Offhand]);
            equipNote = $"Two-handed: the {equipped[(int)ItemSlot.Offhand].name} goes back in the bag.";
            equipped[(int)ItemSlot.Offhand] = null;
        }
        Changed();
        return true;
    }

    public bool Unequip(ItemSlot slot)
    {
        int s = (int)slot;
        if (equipped[s] == null || inventory.Count >= InventorySize) return false;
        inventory.Add(equipped[s]);
        equipped[s] = null;
        Changed();
        return true;
    }

    public int SalvageValue(Item it) => Mathf.RoundToInt(it.itemPower * (0.3f + (int)it.rarity * 0.3f));

    public void Salvage(Item it)
    {
        if (!inventory.Remove(it)) return;
        gold += SalvageValue(it);
        Changed();
    }

    public void Changed() => OnChanged?.Invoke();
}
