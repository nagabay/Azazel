using UnityEngine;

public enum CombatStyle { Melee, Ranged, Summoner, Manipulator }

public class HeroDef
{
    public string name;
    public string role;
    public string[] stats;
    public Color cardColor;
    public CombatStyle style;
    public float health;
    public float moveSpeed;
    public float mass = 1f;           // how heavy the body feels: 1 = an average adult. Heavy bodies take longer to get going, to stop and to turn.
    public float height;
    public float width;
    public string[] hair;
    public string idleClip, moveClip, attackClip;
    public float attackAnimSpeed;
    public bool female;
    public string modelFile;          // Assets/ART/Heroes/<modelFile>.fbx replaces the kit body when it exists
    public Color accent;              // the hero's color in the menus
    public string classTag;           // "MELEE · RAGE"
    public string lore;
    public float[] ratings;           // 0..1: health, damage, range, control, difficulty
    public string[] showcaseClips;   // first one found in the animation library is used on the hero-select card
    public string[] suggestedNames;
    public string ownIdle, ownAttack;       // poses made for this hero's own model (ART/HeroAnims); the library clips above are the fallback
    public string longIdle, longAttack;     // the two-handed hold, used while a long gun is equipped
    public string[] attackCycle;            // melee: the swings he goes through, one per attack
    public float[] attackCycleSpeed;

    public string IdleFor(Item weapon)
    {
        if (GunLibrary.IsLong(weapon) && AnimLibrary.Get(longIdle)) return longIdle;
        return AnimLibrary.Get(ownIdle) ? ownIdle : idleClip;
    }

    public string AttackFor(Item weapon)
    {
        if (GunLibrary.IsLong(weapon) && AnimLibrary.Get(longAttack)) return longAttack;
        return AnimLibrary.Get(ownAttack) ? ownAttack : attackClip;
    }

    public static readonly HeroDef[] All =
    {
        new HeroDef
        {
            accent = new Color(1f, 0.333f, 0.102f), classTag = "MELEE  ·  RAGE", ratings = new[] { 0.95f, 0.8f, 0.15f, 0.35f, 0.25f },
            lore = "Twenty years on the oil rigs, ten in cage fights. The night the gate opened, the woman he loved did not come home. He picked up a sledgehammer and started walking west.",
            modelFile = "Brute", mass = 1.7f, name = "THE BRUTE", role = "Ex oil-rig worker. Pure strength.",
            stats = new[] { "Health: high", "Range: melee", "Smashes groups up close" },
            cardColor = new Color(0.18f, 0.28f, 0.42f), style = CombatStyle.Melee,
            health = 240f, moveSpeed = 5.6f, height = 1.95f, width = 1.15f,
            hair = new[] { "Hair_Buzzed", "Hair_Beard", "Eyebrows_Regular" },
            idleClip = "Idle_Loop", moveClip = "Jog_Fwd_Loop", attackClip = "Sword_Attack", attackAnimSpeed = 1.8f,
            // A heavy man with a heavy tool: an overhead chop with both hands and a wide sweep, feet planted. (The sword fighter's
            // lunges he used before - Sword_Regular_B, Sword_Attack - folded him over his own knees.)
            attackCycle = new[] { "TreeChopping_Loop", "Sword_Regular_A" }, attackCycleSpeed = new[] { 1.15f, 0.75f },
            showcaseClips = new[] { "Sword_Idle", "Idle_Loop" },
            suggestedNames = new[] { "Rocco", "Moose", "Butch", "Tank", "Big Sal" }
        },
        new HeroDef
        {
            accent = new Color(0.518f, 0.8f, 0.086f), classTag = "RANGED  ·  FIREARMS", ratings = new[] { 0.6f, 0.75f, 0.85f, 0.4f, 0.45f },
            lore = "Two tours, one medal he never talks about. He retired to fix boats on the Jersey shore. When the gate opened, his children were in the city. Now he hunts what came through.",
            modelFile = "Veteran", mass = 1.1f, name = "THE VETERAN", role = "Retired Marine. Calm under fire.",
            stats = new[] { "Health: medium", "Range: long", "Auto-aims the closest threat" },
            cardColor = new Color(0.33f, 0.36f, 0.22f), style = CombatStyle.Ranged,
            health = 170f, moveSpeed = 6.2f, height = 1.86f, width = 1.0f,
            hair = new[] { "Hair_SimpleParted", "Hair_Beard", "Eyebrows_Regular" },
            idleClip = "Pistol_Idle_Loop", moveClip = "Jog_Fwd_Loop", attackClip = "Pistol_Shoot", attackAnimSpeed = 2.2f,
            longIdle = "Rifle_Idle", longAttack = "Rifle_Shoot",
            showcaseClips = new[] { "Pistol_Idle_Loop", "Idle_Loop" },
            suggestedNames = new[] { "Sarge", "Walker", "Hayes", "Reyes", "Dutch" }
        },
        new HeroDef
        {
            accent = new Color(0f, 0.941f, 1f), classTag = "SUMMONER  ·  ROBOTICS", ratings = new[] { 0.35f, 0.6f, 0.7f, 0.65f, 0.8f },
            lore = "A robotics genius who can't hold a sword. He built the Rift Caller every hero carries, and he knows more about the gate than he says. He feels it is partly his fault. It is.",
            modelFile = "Doctor", mass = 0.85f, name = "THE DOCTOR", role = "Robotics genius. Can't hold a sword.",
            stats = new[] { "Health: low", "Range: drones", "Builds up to 3 attack drones" },
            cardColor = new Color(0.12f, 0.36f, 0.40f), style = CombatStyle.Summoner,
            health = 130f, moveSpeed = 5.8f, height = 1.86f, width = 0.92f,
            hair = new[] { "Hair_Long", "Eyebrows_Regular" },
            idleClip = "Spell_Simple_Idle_Loop", moveClip = "Jog_Fwd_Loop", attackClip = "Spell_Simple_Shoot", attackAnimSpeed = 1.6f,
            ownIdle = "Doctor_Idle",
            showcaseClips = new[] { "Spell_Simple_Idle_Loop", "Idle_Loop" },
            suggestedNames = new[] { "Dr. Voss", "Dr. Kessler", "Dr. Hale", "Dr. Lin", "Dr. Ortega" }
        },
        new HeroDef
        {
            accent = new Color(0.659f, 0.333f, 0.969f), classTag = "CONTROL  ·  CHARM", ratings = new[] { 0.5f, 0.6f, 0.6f, 0.95f, 0.7f },
            lore = "For years she followed the Order of the Gate, and everyone called her crazy. Now the whole country can see she was right. She came to finish the story she started.",
            modelFile = "Siren", mass = 0.75f, name = "THE SIREN", role = "Tattooed femme fatale. Turns enemies on each other.",
            stats = new[] { "Health: medium", "Range: medium", "Charms enemies, rescues civilians" },
            cardColor = new Color(0.30f, 0.12f, 0.36f), style = CombatStyle.Manipulator,
            health = 160f, moveSpeed = 6.3f, height = 1.8f, width = 0.95f, female = true,
            hair = new[] { "Hair_Long", "Eyebrows_Female" },
            idleClip = "Pistol_Idle_Loop", moveClip = "Jog_Fwd_Loop", attackClip = "Pistol_Shoot", attackAnimSpeed = 2.4f,
            ownIdle = "Siren_Idle", ownAttack = "Siren_Shoot",
            showcaseClips = new[] { "Pistol_Idle_Loop", "Idle_Loop" },
            suggestedNames = new[] { "Raven", "Scarlett", "Vesper", "Lilith", "Nyx" }
        },
    };
}
