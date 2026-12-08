using System.Collections.Generic;
using UnityEngine;

// Skill trees: one point every time the hero levels up, spent in three branches that fit who the hero is.
// A branch opens tier by tier: tier 2 needs 2 points already in that branch, tier 3 needs 5, tier 4 needs 8.
// What a node does is read by the systems it touches (PlayerStats for plain stats, PlayerCombat for the skills).
public enum TreeEffect
{
    StatPct,          // a plain stat: value per rank, in the stat's own units (percent for most)
    SkillDamage,      // skill 'skill' hits harder: percent per rank
    SkillCooldown,    // skill 'skill' comes back sooner: percent per rank
    FinisherDamage,   // the last blow of a combo: percent per rank
    ComboDamage,      // every blow of a combo after the first: percent per rank
    ComboWindow,      // seconds per rank to keep a combo going
    Special,          // a rule of its own, read by key
}

public class TreeNode
{
    public string id, name, description;
    public int tier, maxRank = 1;
    public TreeEffect effect;
    public Stat stat;
    public int skill;
    public float perRank;
}

public class TreeBranch
{
    public string name, motto;
    public Color color;
    public TreeNode[] nodes;
}

public static class SkillTrees
{
    public static readonly int[] TierNeeds = { 0, 2, 5, 8 };

    static TreeNode N(string id, int tier, int max, string name, string desc, TreeEffect e, float per, Stat stat = Stat.Damage, int skill = 0) =>
        new TreeNode { id = id, tier = tier, maxRank = max, name = name, description = desc, effect = e, perRank = per, stat = stat, skill = skill };

    static readonly Color Red = new Color(1f, 0.36f, 0.2f), Steel = new Color(0.62f, 0.72f, 0.85f), Gold = new Color(1f, 0.78f, 0.3f),
        Green = new Color(0.55f, 0.85f, 0.3f), Cyan = new Color(0.3f, 0.92f, 1f), Violet = new Color(0.78f, 0.45f, 1f), Pink = new Color(1f, 0.55f, 0.75f);

    static readonly TreeBranch[] Brute =
    {
        new TreeBranch { name = "DEMOLITION", motto = "Everything breaks.", color = Red, nodes = new[]
        {
            N("b.heavy", 0, 3, "Heavy Hands", "+8% damage per rank.", TreeEffect.StatPct, 8f, Stat.Damage),
            N("b.follow", 1, 2, "Follow Through", "The last swing of a combo hits 25% harder per rank.", TreeEffect.FinisherDamage, 25f),
            N("b.aftershock", 2, 1, "Aftershock", "Ground Slam cracks the street: a second shockwave follows half a second later.", TreeEffect.Special, 1f),
            N("b.wrecking", 3, 3, "Wrecking Ball", "Shoulder Charge hits 20% harder and comes back 10% sooner per rank.", TreeEffect.SkillDamage, 20f, skill: 2),
        }},
        new TreeBranch { name = "IRON HIDE", motto = "Twenty years on the rigs.", color = Steel, nodes = new[]
        {
            N("b.skull", 0, 3, "Thick Skull", "+10% maximum life per rank.", TreeEffect.StatPct, 10f, Stat.MaxHealth),
            N("b.scar", 1, 3, "Scar Tissue", "+35 armor per rank.", TreeEffect.StatPct, 35f, Stat.Armor),
            N("b.wind", 2, 2, "Second Wind", "Every kill heals 2% of your life per rank.", TreeEffect.Special, 2f),
            N("b.unbreak", 3, 1, "Unbreakable", "War Cry also heals 20% of your life and cuts damage taken in half.", TreeEffect.Special, 1f),
        }},
        new TreeBranch { name = "BERSERKER", motto = "Ten years in the cage.", color = Gold, nodes = new[]
        {
            N("b.blood", 0, 3, "Bloodlust", "+6% attack speed per rank.", TreeEffect.StatPct, 6f, Stat.AttackSpeed),
            N("b.momentum", 1, 2, "Momentum", "Keep combos going 0.25 s longer, and every swing after the first hits 10% harder, per rank.", TreeEffect.ComboWindow, 0.25f),
            N("b.roar", 2, 2, "Roar", "War Cry lasts 2 seconds longer per rank.", TreeEffect.Special, 2f),
            N("b.rampage", 3, 1, "Rampage", "Every kill during War Cry takes 1 second off all your cooldowns.", TreeEffect.Special, 1f),
        }},
    };

    static readonly TreeBranch[] Veteran =
    {
        new TreeBranch { name = "MARKSMAN", motto = "One shot, one kill.", color = Green, nodes = new[]
        {
            N("v.steady", 0, 3, "Steady Aim", "+4% critical strike chance per rank.", TreeEffect.StatPct, 4f, Stat.CritChance),
            N("v.double", 1, 2, "Double Tap", "The last shot of a combo hits 30% harder per rank.", TreeEffect.FinisherDamage, 30f),
            N("v.hollow", 2, 3, "Hollow Points", "Shoot hits 10% harder per rank.", TreeEffect.SkillDamage, 10f, skill: 0),
            N("v.suppress", 3, 1, "Belt Feed", "Suppressive Fire fires 8 more shots.", TreeEffect.Special, 8f),
        }},
        new TreeBranch { name = "DEMOLITIONS", motto = "Fire in the hole.", color = Gold, nodes = new[]
        {
            N("v.frag", 0, 3, "Frag Mix", "Grenades hit 15% harder per rank.", TreeEffect.SkillDamage, 15f, skill: 1),
            N("v.radius", 1, 2, "Bigger Boom", "Grenades blast 0.75 m wider per rank.", TreeEffect.Special, 0.75f),
            N("v.quick", 2, 2, "Quick Pin", "Grenades come back 15% sooner per rank.", TreeEffect.SkillCooldown, 15f, skill: 1),
            N("v.cluster", 3, 1, "Cluster Charge", "Every grenade drops three small charges around the blast.", TreeEffect.Special, 1f),
        }},
        new TreeBranch { name = "FIELD CRAFT", motto = "Stay alive. Stay moving.", color = Steel, nodes = new[]
        {
            N("v.tough", 0, 3, "Hard Target", "+8% maximum life per rank.", TreeEffect.StatPct, 8f, Stat.MaxHealth),
            N("v.boots", 1, 2, "Light Boots", "+5% movement speed per rank.", TreeEffect.StatPct, 5f, Stat.MoveSpeed),
            N("v.roll", 2, 2, "Tuck and Roll", "Combat Roll comes back 20% sooner per rank.", TreeEffect.SkillCooldown, 20f, skill: 2),
            N("v.medkit", 3, 1, "Field Medic", "Combat Roll heals 8% of your life.", TreeEffect.Special, 8f),
        }},
    };

    static readonly TreeBranch[] Doctor =
    {
        new TreeBranch { name = "ROBOTICS", motto = "Let the machines work.", color = Cyan, nodes = new[]
        {
            N("d.servo", 0, 3, "Better Servos", "Drones and the turret hit 12% harder per rank.", TreeEffect.Special, 12f),
            N("d.swarm", 1, 1, "Fourth Drone", "One more drone can fly with you.", TreeEffect.Special, 1f),
            N("d.assembly", 2, 2, "Fast Assembly", "Drones are built 25% faster per rank.", TreeEffect.Special, 25f),
            N("d.overclock", 3, 2, "Hot Chips", "Overclock comes back 20% sooner per rank.", TreeEffect.SkillCooldown, 20f, skill: 3),
        }},
        new TreeBranch { name = "ELECTRICAL", motto = "It's all just current.", color = Violet, nodes = new[]
        {
            N("d.coil", 0, 3, "Bigger Coil", "Arc Zap hits 10% harder per rank.", TreeEffect.SkillDamage, 10f, skill: 0),
            N("d.chain", 1, 2, "Chain Reaction", "Arc Zap jumps to one more enemy per rank.", TreeEffect.Special, 1f),
            N("d.overload", 2, 2, "Overload", "The last zap of a combo hits 30% harder per rank.", TreeEffect.FinisherDamage, 30f),
            N("d.emp", 3, 1, "Wide Pulse", "EMP Pulse reaches twice as far and stuns a second longer.", TreeEffect.Special, 1f),
        }},
        new TreeBranch { name = "BIOTECH", motto = "Keep the body running.", color = Green, nodes = new[]
        {
            N("d.vital", 0, 3, "Vital Monitor", "+10% maximum life per rank.", TreeEffect.StatPct, 10f, Stat.MaxHealth),
            N("d.plating", 1, 3, "Lab Plating", "+30 armor per rank.", TreeEffect.StatPct, 30f, Stat.Armor),
            N("d.leech", 2, 2, "Bio Leech", "Every kill heals 2% of your life per rank.", TreeEffect.Special, 2f),
            N("d.cooldown", 3, 2, "Clear Head", "All skills come back 8% sooner per rank.", TreeEffect.StatPct, 8f, Stat.Cooldown),
        }},
    };

    static readonly TreeBranch[] Siren =
    {
        new TreeBranch { name = "GUNPLAY", motto = "Two hands, no mercy.", color = Pink, nodes = new[]
        {
            N("s.quick", 0, 3, "Quick Draw", "+6% attack speed per rank.", TreeEffect.StatPct, 6f, Stat.AttackSpeed),
            N("s.ballet", 1, 2, "Bullet Ballet", "The spinning finish of a combo hits 30% harder per rank.", TreeEffect.FinisherDamage, 30f),
            N("s.lead", 2, 3, "Hot Lead", "Twin Shot hits 10% harder per rank.", TreeEffect.SkillDamage, 10f, skill: 0),
            N("s.dance", 3, 2, "Dancer", "Keep combos going 0.3 s longer, and every shot after the first hits 10% harder, per rank.", TreeEffect.ComboWindow, 0.3f),
        }},
        new TreeBranch { name = "SEDUCTION", motto = "They all fall for it.", color = Violet, nodes = new[]
        {
            N("s.charm", 0, 2, "Sweet Talk", "Charm lasts 2 seconds longer per rank.", TreeEffect.Special, 2f),
            N("s.again", 1, 2, "Come Here", "Charm comes back 20% sooner per rank.", TreeEffect.SkillCooldown, 20f, skill: 1),
            N("s.mind", 2, 2, "Deep Roots", "Mind Break lasts 1.5 seconds longer and reaches 2 m further per rank.", TreeEffect.Special, 1f),
            N("s.heart", 3, 1, "Heartbreaker", "A charmed enemy explodes when the charm ends, hurting everything around it.", TreeEffect.Special, 1f),
        }},
        new TreeBranch { name = "SANCTUARY", motto = "Nobody gets left behind.", color = Gold, nodes = new[]
        {
            N("s.grace", 0, 3, "Grace", "+8% maximum life per rank.", TreeEffect.StatPct, 8f, Stat.MaxHealth),
            N("s.light", 1, 2, "Light Feet", "+5% movement speed per rank.", TreeEffect.StatPct, 5f, Stat.MoveSpeed),
            N("s.haven", 2, 2, "Haven", "Sanctuary heals 10% more of your life per rank.", TreeEffect.Special, 10f),
            N("s.saint", 3, 1, "Saint", "Sanctuary comes back 30% sooner, and every rescued civilian heals you 10%.", TreeEffect.SkillCooldown, 30f, skill: 3),
        }},
    };

    public static TreeBranch[] For(CombatStyle style)
    {
        switch (style)
        {
            case CombatStyle.Ranged: return Veteran;
            case CombatStyle.Summoner: return Doctor;
            case CombatStyle.Manipulator: return Siren;
            default: return Brute;
        }
    }

    public static TreeNode Find(CombatStyle style, string id)
    {
        foreach (TreeBranch b in For(style))
            foreach (TreeNode n in b.nodes)
                if (n.id == id) return n;
        return null;
    }
}

// The points one hero has spent. Lives on the hero next to PlayerStats, and goes into the save file.
public class SkillTree : MonoBehaviour
{
    PlayerStats stats;
    PlayerStats Stats => stats ? stats : (stats = GetComponent<PlayerStats>());
    readonly Dictionary<string, int> ranks = new Dictionary<string, int>();

    public static event System.Action OnChanged;

    CombatStyle Style => Stats && Stats.hero != null ? Stats.hero.style : CombatStyle.Melee;
    public TreeBranch[] Branches => SkillTrees.For(Style);

    public int Rank(string id) => ranks.TryGetValue(id, out int r) ? r : 0;
    public int Spent { get { int s = 0; foreach (int r in ranks.Values) s += r; return s; } }
    public int Earned => Stats ? Mathf.Max(0, Stats.level - 1) : 0;     // one point for every level after the first
    public int Unspent => Mathf.Max(0, Earned - Spent);

    public int SpentIn(TreeBranch b)
    {
        int s = 0;
        foreach (TreeNode n in b.nodes) s += Rank(n.id);
        return s;
    }

    public bool Unlocked(TreeBranch b, TreeNode n) => SpentIn(b) >= SkillTrees.TierNeeds[Mathf.Clamp(n.tier, 0, SkillTrees.TierNeeds.Length - 1)];

    public bool CanSpend(TreeBranch b, TreeNode n) => Unspent > 0 && Rank(n.id) < n.maxRank && Unlocked(b, n);

    public bool Spend(TreeBranch b, TreeNode n)
    {
        if (!CanSpend(b, n)) return false;
        ranks[n.id] = Rank(n.id) + 1;
        Changed();
        return true;
    }

    public void ResetAll()
    {
        ranks.Clear();
        Changed();
    }

    void Changed()
    {
        if (Stats) Stats.Changed();
        OnChanged?.Invoke();
    }

    // ---- What the spent points add up to ----

    public float StatBonus(Stat s)
    {
        float t = 0f;
        foreach (TreeBranch b in Branches)
            foreach (TreeNode n in b.nodes)
                if (n.effect == TreeEffect.StatPct && n.stat == s) t += Rank(n.id) * n.perRank;
        return t;
    }

    float Sum(TreeEffect e, int skill = -1)
    {
        float t = 0f;
        foreach (TreeBranch b in Branches)
            foreach (TreeNode n in b.nodes)
                if (n.effect == e && (skill < 0 || n.skill == skill)) t += Rank(n.id) * n.perRank;
        return t;
    }

    public float SkillDamage(int skill) => 1f + Sum(TreeEffect.SkillDamage, skill) / 100f;
    public float SkillCooldown(int skill) => Mathf.Max(0.3f, 1f - Sum(TreeEffect.SkillCooldown, skill) / 100f);
    public float FinisherDamage => 1f + Sum(TreeEffect.FinisherDamage) / 100f;
    public float ComboWindow => Sum(TreeEffect.ComboWindow);
    // Every rank of a "combo window" node also makes the middle of a combo hit 10% harder.
    public float ComboDamage
    {
        get
        {
            float r = 0f;
            foreach (TreeBranch b in Branches)
                foreach (TreeNode n in b.nodes)
                    if (n.effect == TreeEffect.ComboWindow) r += Rank(n.id);
            return 1f + 0.1f * r;
        }
    }

    // A special rule: its rank times its per-rank value (0 when not taken).
    public float Special(string id)
    {
        TreeNode n = SkillTrees.Find(Style, id);
        return n == null ? 0f : (Rank(id) + LegendaryPowers.Worn(Stats, id)) * n.perRank;
    }

    // Taken in the tree, or granted by a worn Legendary.
    public bool Has(string id) => Rank(id) + LegendaryPowers.Worn(Stats, id) > 0;

    // ---- Saving ----

    public string[] SaveIds()
    {
        var list = new List<string>();
        foreach (KeyValuePair<string, int> kv in ranks) if (kv.Value > 0) list.Add(kv.Key + "=" + kv.Value);
        return list.ToArray();
    }

    public void LoadIds(string[] ids)
    {
        ranks.Clear();
        if (ids != null)
            foreach (string s in ids)
            {
                int eq = s.IndexOf('=');
                if (eq <= 0 || !int.TryParse(s.Substring(eq + 1), out int r)) continue;
                string id = s.Substring(0, eq);
                TreeNode n = SkillTrees.Find(Style, id);
                if (n != null) ranks[id] = Mathf.Clamp(r, 0, n.maxRank);
            }
        // An old save from before the trees: nothing to read, every point is free to spend.
        while (Spent > Earned && ranks.Count > 0)
        {
            string any = null;
            foreach (string k in ranks.Keys) { any = k; break; }
            ranks[any]--;
            if (ranks[any] <= 0) ranks.Remove(any);
        }
        Changed();
    }
}
