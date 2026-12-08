using UnityEngine;

public class DifficultyTier
{
    public string name;
    public string blurb;
    public float enemyHealth;   // multiplier
    public float enemyDamage;   // multiplier
    public float rewardBonus;   // +XP and +gold, 0.75 = +75%
    public float lootLuck;      // shifts drops toward Legendary / Unique
    public int unlockLevel;     // hero level needed
}

// Eight tiers, modeled on Diablo IV: four standard difficulties, then four Torment tiers.
public static class Difficulty
{
    public static readonly DifficultyTier[] Tiers =
    {
        new DifficultyTier { name = "NORMAL",      blurb = "The standard experience.",                         enemyHealth = 1f,   enemyDamage = 1f,   rewardBonus = 0f,    lootLuck = 0f,    unlockLevel = 1 },
        new DifficultyTier { name = "HARD",        blurb = "Tougher monsters. +75% XP and gold.",               enemyHealth = 1.5f, enemyDamage = 1.3f, rewardBonus = 0.75f, lootLuck = 0.05f, unlockLevel = 1 },
        new DifficultyTier { name = "EXPERT",      blurb = "+125% XP and gold.",                                enemyHealth = 2.2f, enemyDamage = 1.7f, rewardBonus = 1.25f, lootLuck = 0.1f,  unlockLevel = 5 },
        new DifficultyTier { name = "PENITENT",    blurb = "+175% XP and gold. Prepare for Torment.",           enemyHealth = 3.2f, enemyDamage = 2.2f, rewardBonus = 1.75f, lootLuck = 0.15f, unlockLevel = 10 },
        new DifficultyTier { name = "TORMENT I",   blurb = "+300% XP and gold. More Legendary and Unique items.", enemyHealth = 5f,   enemyDamage = 2.8f, rewardBonus = 3f,    lootLuck = 0.3f,  unlockLevel = 15 },
        new DifficultyTier { name = "TORMENT II",  blurb = "+400% XP and gold.",                                enemyHealth = 8f,   enemyDamage = 3.5f, rewardBonus = 4f,    lootLuck = 0.45f, unlockLevel = 20 },
        new DifficultyTier { name = "TORMENT III", blurb = "+500% XP and gold.",                                enemyHealth = 12f,  enemyDamage = 4.3f, rewardBonus = 5f,    lootLuck = 0.6f,  unlockLevel = 25 },
        new DifficultyTier { name = "TORMENT IV",  blurb = "+600% XP and gold. Only the best-geared survive.",  enemyHealth = 18f,  enemyDamage = 5.2f, rewardBonus = 6f,    lootLuck = 0.8f,  unlockLevel = 30 },
    };

    public static int Current;

    public static DifficultyTier Tier => Tiers[Mathf.Clamp(Current, 0, Tiers.Length - 1)];
}
