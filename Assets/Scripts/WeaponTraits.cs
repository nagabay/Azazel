using UnityEngine;

// What makes one weapon play differently from another. Every hero has their own family of weapons,
// and inside a family each weapon changes the basic attack:
//   Brute    One hand (a shield fits): Fire Axe (hard, narrow) · Crowbar (fast) · Rebar Club (long reach) · Club Hammer (quick, solid)
//            Two hands (no shield): Sledgehammer (wide arc) · Wrecking Maul (slow, huge, throws enemies) · Lumber Axe (very hard, long chops)
//   Veteran  Assault Rifle (all-round) · Combat Shotgun (5 pellets, short range) · Service Pistol (quick, light)
//            Marksman Rifle (slow, very hard, goes through a line of enemies) · Compact SMG (very fast, light)
//   Doctor   Control Gauntlet (jumps to 2 more) · Tesla Glove (jumps to 4 more) · Drone Controller (long range, single target, hard)
//            Neural Link (briefly stuns what it hits)
//   Siren    Twin Pistols (all-round) · Silenced Pistols (long range) · Revolver Pair (slow, hard, knocks back) · Derringer Pair (very fast, short range)
public struct WeaponTraits
{
    public float rate;      // multiplies the time between basic attacks (higher = slower)
    public float damage;    // multiplies basic attack damage
    public float range;     // reach in meters
    public float arc;       // melee: half-angle of the swing
    public int pellets;     // shotgun: targets hit per shot
    public bool pierce;     // marksman rifle: hits everything in a line
    public int chains;      // doctor: extra jumps
    public float stun;      // seconds
    public float knock;     // knockback strength
    public string note;     // one line for the item tooltip

    static WeaponTraits Base(int style)
    {
        switch (style)
        {
            case 1: return new WeaponTraits { rate = 1f, damage = 1f, range = 15f, pellets = 1, knock = 2.5f };
            case 2: return new WeaponTraits { rate = 1f, damage = 1f, range = 9f, chains = 2 };
            case 3: return new WeaponTraits { rate = 1f, damage = 1f, range = 14f, pellets = 1 };
            default: return new WeaponTraits { rate = 1f, damage = 1f, range = 2.4f, arc = 70f, knock = 7f };
        }
    }

    public static WeaponTraits For(Item it, int style)
    {
        WeaponTraits t = Base(style);
        if (it == null || it.slot != ItemSlot.Weapon) return t;
        string n = it.name.ToLower();
        switch (style)
        {
            case 0:
                if (n.Contains("lumber")) { t.rate = 1.3f; t.damage = 1.75f; t.arc = 60f; t.range = 2.8f; t.knock = 9f; t.note = "Very hard, long chops."; }
                else if (n.Contains("club hammer")) { t.rate = 0.85f; t.damage = 1.1f; t.arc = 60f; t.note = "Quick, solid blows."; }
                else if (n.Contains("axe")) { t.damage = 1.3f; t.arc = 50f; t.note = "Hits hard in a narrow arc."; }
                else if (n.Contains("crowbar")) { t.rate = 0.72f; t.damage = 0.8f; t.note = "Fast swings."; }
                else if (n.Contains("rebar")) { t.range = 3.1f; t.arc = 50f; t.note = "Long reach."; }
                else if (n.Contains("maul")) { t.rate = 1.45f; t.damage = 1.7f; t.arc = 95f; t.knock = 12f; t.note = "Slow. Huge blow that throws enemies back."; }
                else { t.damage = 1.15f; t.note = "Wide arc."; }
                t.note += Item.IsTwoHandedName(n) ? " Two-handed: no shield." : " One-handed: a shield fits.";
                break;
            case 1:
                if (n.Contains("shotgun")) { t.rate = 2.2f; t.damage = 0.75f; t.range = 8.5f; t.pellets = 5; t.knock = 6f; t.note = "Hits up to 5 enemies in a cone. Short range."; }
                else if (n.Contains("marksman") || n.Contains("sniper")) { t.rate = 2.6f; t.damage = 2.8f; t.range = 22f; t.pierce = true; t.note = "Slow. Goes through every enemy in a line."; }
                else if (n.Contains("smg")) { t.rate = 0.5f; t.damage = 0.5f; t.range = 11f; t.knock = 1f; t.note = "Very fast fire."; }
                else if (n.Contains("pistol")) { t.rate = 0.85f; t.damage = 0.85f; t.range = 12f; t.note = "Quick and light."; }
                else t.note = "All-round rifle.";
                break;
            case 2:
                if (n.Contains("tesla")) { t.chains = 4; t.damage = 0.85f; t.note = "The zap jumps to 4 more enemies."; }
                else if (n.Contains("drone")) { t.chains = 0; t.damage = 1.5f; t.range = 12f; t.note = "One target, long range, hits hard."; }
                else if (n.Contains("neural")) { t.chains = 1; t.stun = 0.5f; t.note = "Briefly stuns what it hits."; }
                else t.note = "The zap jumps to 2 more enemies.";
                break;
            default:
                if (n.Contains("silenced")) { t.range = 18f; t.rate = 1.1f; t.damage = 1.15f; t.note = "Long range."; }
                else if (n.Contains("revolver")) { t.rate = 1.8f; t.damage = 2.1f; t.knock = 5f; t.note = "Slow, heavy shots that knock back."; }
                else if (n.Contains("derringer")) { t.rate = 0.65f; t.damage = 0.7f; t.range = 9f; t.note = "Very fast. Short range."; }
                else t.note = "All-round pistols.";
                break;
        }
        return t;
    }

    public static string Note(Item it)
    {
        if (it == null || it.slot != ItemSlot.Weapon) return null;
        return For(it, it.heroStyle).note;
    }
}
