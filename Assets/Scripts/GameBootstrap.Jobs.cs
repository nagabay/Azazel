using System.Collections.Generic;
using UnityEngine;

// Side jobs from the people of the safe zone (design change, Dec 8): every shopkeeper has one small job of their own on
// every stage, besides the two Ada hands out. A "!" floats over a shopkeeper with a job to offer; click them, read it,
// take it. When it is done a "?" floats over them: come back and collect.
//   The healer       THE MEDICINE CASE   a case of medicine lies somewhere on the stage (marked J on the map): bring it back.
//   The gunsmith     FIELD TEST          put down a number of the possessed and report.
//   The outfitter    BRING THEM HOME     get three trapped townspeople out.
// Rewards: money, experience, and a rare piece of what that shopkeeper deals in.
// A stage's finished jobs are remembered in the save (PlayerStats.npcJobs); one taken but not finished starts over when
// the game is loaded.
public class NpcJob
{
    public const int Offered = 0, Active = 1, Ready = 2, Done = 3;
    public static readonly Color Tint = new Color(0.55f, 1f, 0.6f);

    public VendorKind giver;
    public string title, pitch, how, thanks, reward;
    public int need = 1, have, state;
    public bool hasPlace;           // sends the hero to a spot (drawn on the map)
    public Vector3 at;
    public GameObject prop, beacon;
    public int mark = -1;

    public string Progress => state == Ready || state == Done ? "DONE" : $"{Mathf.Min(have, need)} / {need}";
}

public partial class GameBootstrap
{
    readonly NpcJob[] npcJobs = new NpcJob[3];

    public NpcJob JobOf(VendorKind k) => npcJobs[(int)k];
    int JobBit(VendorKind k) => (stage.side ? 18 : stage.index) * 3 + (int)k;
    bool JobDoneBefore(VendorKind k) => Stats && (Stats.npcJobs & (1L << JobBit(k))) != 0;

    public int PotionPrice => 20 + 6 * (Stats ? Stats.level : 1);

    void SetUpNpcJobs()
    {
        for (int i = 0; i < npcJobs.Length; i++) { ClearJobProps(npcJobs[i]); npcJobs[i] = null; }
        if (!Stats || stage == null) return;
        int step = stage.side ? 13 : stage.index;
        int lvl = Stats.level;
        int pay = 40 + 14 * lvl;

        npcJobs[(int)VendorKind.Healer] = new NpcJob
        {
            giver = VendorKind.Healer, title = "THE MEDICINE CASE", hasPlace = true,
            pitch = "We are almost out of medicine. A runner was bringing a case of it and never made it here. It is still out there somewhere, and the possessed are all over it.",
            how = "Find the medicine case (J on your map, under the green light) and walk up to it to take it. Then bring it back to me.",
            thanks = "You found it. That is a week of lives, right there.",
            reward = $"${pay}, experience, a rare amulet, and your potions filled for free",
        };
        npcJobs[(int)VendorKind.Gunsmith] = new NpcJob
        {
            giver = VendorKind.Gunsmith, title = "FIELD TEST", need = Mathf.Clamp(10 + 2 * step, 10, 30),
            pitch = "I sell what stops them. I need to know it still does. Go out there, put some of them down, and come back and tell me what it took.",
            how = "Put down the possessed on this stage. Every kill counts, whatever you use. Then come back to me.",
            thanks = "That many? Good. Then I am still selling the right things.",
            reward = $"${pay}, experience, and a rare weapon made for you",
        };
        npcJobs[(int)VendorKind.Outfitter] = new NpcJob
        {
            giver = VendorKind.Outfitter, title = "BRING THEM HOME", need = 3,
            pitch = "Half the people I used to dress are still out on those streets, hiding. Every one you bring in is one less the Order gets.",
            how = "Rescue trapped townspeople on this stage: walk up to one (they crouch under a light) and they run for safety. Then come back to me.",
            thanks = "They made it in. They told me who walked them out.",
            reward = $"${pay}, experience, and a rare piece of gear",
        };
        foreach (NpcJob j in npcJobs) if (j != null && JobDoneBefore(j.giver)) j.state = NpcJob.Done;
        RefreshNpcMarks();
    }

    void ClearJobProps(NpcJob j)
    {
        if (j == null) return;
        if (j.prop) Destroy(j.prop);
        if (j.beacon) Destroy(j.beacon);
        if (map && j.mark >= 0) map.Unmark(j.mark);
        j.mark = -1;
    }

    // The marks over the shopkeepers' heads: "!" a job to offer, "?" a job to collect on.
    void RefreshNpcMarks()
    {
        foreach (Vendor v in Vendor.All)
        {
            if (!v) continue;
            NpcJob j = JobOf(v.kind);
            v.SetMark(j == null ? 0 : j.state == NpcJob.Offered ? 1 : j.state == NpcJob.Ready ? 2 : 0);
        }
    }

    public void AcceptJob(NpcJob j)
    {
        if (j == null || j.state != NpcJob.Offered || !Stats) return;
        j.state = NpcJob.Active;
        j.have = 0;
        if (j.hasPlace) PlaceJobCase(j);
        SoundFX.Play(SoundFX.Click, player.transform.position, 0.6f);
        ui.Toast($"JOB TAKEN: {j.title}", NpcJob.Tint);
        RefreshNpcMarks();
        waypointsAt = -10f;
    }

    // The healer's case: somewhere well away from the start, under a green light, with a few of the possessed round it.
    void PlaceJobCase(NpcJob j)
    {
        Vector3 at = RandomSidewalkPoint();
        for (int t = 0; t < 40; t++)
        {
            Vector3 p = RandomSidewalkPoint();
            if (Flat(p - StageStart).magnitude < 45f) continue;
            bool clear = true;
            foreach (Quest q in quests) if (Flat(p - q.at).magnitude < 25f) { clear = false; break; }
            foreach (Vector3 o in objectiveSpots) if (Flat(p - o).magnitude < 18f) { clear = false; break; }
            if (!clear) continue;
            at = p;
            break;
        }
        j.at = at;
        GameObject g = new GameObject("Job: Medicine Case");
        if (world) g.transform.SetParent(world, true);
        g.transform.position = GroundHeight.At(at, 0f);
        Vector3 o0 = g.transform.position;
        Props.Part(g.transform, PrimitiveType.Cube, o0 + Vector3.up * 0.22f, new Vector3(0.75f, 0.42f, 0.5f), new Color(0.9f, 0.92f, 0.95f));
        Props.Part(g.transform, PrimitiveType.Cube, o0 + Vector3.up * 0.44f, new Vector3(0.3f, 0.03f, 0.09f), new Color(0.9f, 0.15f, 0.15f), false, 1.5f);
        Props.Part(g.transform, PrimitiveType.Cube, o0 + Vector3.up * 0.44f, new Vector3(0.09f, 0.03f, 0.3f), new Color(0.9f, 0.15f, 0.15f), false, 1.5f);
        Props.Part(g.transform, PrimitiveType.Cube, o0 + Vector3.up * 0.47f, new Vector3(0.22f, 0.05f, 0.05f), new Color(0.25f, 0.25f, 0.28f));
        j.prop = g;
        j.beacon = QuestBeacon(at, NpcJob.Tint);
        if (map) j.mark = map.Mark(at, NpcJob.Tint);
        // The ones that got the runner are still crouched over what he dropped.
        if (spawner)
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = at + Quaternion.Euler(0f, i * 120f + 40f, 0f) * Vector3.forward * 2.4f;
                if (grid != null && !grid.Walkable(p)) continue;
                EnemyAI e = spawner.SpawnDormant(GroundHeight.At(p, 1f), false);
                if (!e) continue;
                e.wakeRadius = 11f;
                e.ownThing = EnemyAI.OwnThing.Huddle;
                e.SetHome(at);
            }
    }

    void JobCount(VendorKind giver, int by = 1)
    {
        NpcJob j = JobOf(giver);
        if (j == null || j.state != NpcJob.Active) return;
        j.have += by;
        if (j.have < j.need)
        {
            if (j.need > 4 && j.have % 5 != 0) return;      // the long ones report every fifth
            ui.Toast($"{j.title}: {j.have} / {j.need}", NpcJob.Tint);
            return;
        }
        j.state = NpcJob.Ready;
        ClearJobProps(j);
        j.prop = j.beacon = null;
        ui.ShowBanner("JOB DONE", $"{j.title}: GO BACK TO THE SAFE ZONE TO COLLECT (T)");
        SoundFX.Play(SoundFX.LevelUp, player.transform.position, 0.6f);
        RefreshNpcMarks();
        waypointsAt = -10f;
    }

    // Every frame on the streets: is the hero at the case?
    void JobTick()
    {
        NpcJob j = npcJobs[(int)VendorKind.Healer];
        if (j == null || j.state != NpcJob.Active || !j.prop || InTown || !player) return;
        if (Flat(player.transform.position - j.at).sqrMagnitude > 2.2f * 2.2f) return;
        CombatFx.Rise(j.at, NpcJob.Tint, 14, 0.7f);
        DamageText.SpawnText(j.at + Vector3.up * 1.5f, "MEDICINE CASE", NpcJob.Tint, 0.05f);
        JobCount(VendorKind.Healer);
    }

    // Back at the shopkeeper: the pay.
    public void ClaimJob(NpcJob j)
    {
        if (j == null || j.state != NpcJob.Ready || !Stats) return;
        j.state = NpcJob.Done;
        Stats.npcJobs |= 1L << JobBit(j.giver);
        int lvl = Stats.level;
        int pay = Mathf.RoundToInt((40 + 14 * lvl) * (1f + Difficulty.Tier.rewardBonus));
        Stats.gold += pay;
        int style = (int)Stats.hero.style;
        Item gift;
        if (j.giver == VendorKind.Gunsmith) gift = ItemGenerator.OwnWeapon(style, lvl + 1, 0.6f, Rarity.Rare);
        else if (j.giver == VendorKind.Healer) { gift = ItemGenerator.Generate(style, lvl + 1, 0.6f, ItemSlot.Amulet, Rarity.Rare); Stats.potions = Stats.maxPotions; }
        else gift = ItemGenerator.Generate(style, lvl + 1, 0.6f, Random.value < 0.5f ? ItemSlot.Chest : ItemSlot.Helm, Rarity.Rare);
        if (!Stats.AddToInventory(gift)) LootDrop.Spawn(gift, player.transform.position + player.transform.forward * 1.2f);
        float xp = 90f * (1f + Difficulty.Tier.rewardBonus) * (1f + 0.1f * lvl);
        Stats.AddXp(xp);
        DamageText.SpawnText(player.transform.position + Vector3.up, $"+{Mathf.RoundToInt(xp)} XP", new Color(0.75f, 0.55f, 1f), 0.05f);
        SoundFX.Play(SoundFX.Coin, player.transform.position, 0.7f);
        CombatFx.Rise(player.transform.position, QuestGold, 16, 0.8f);
        ui.Toast($"+${pay}   ·   {gift.name}", Item.RarityColor(gift.rarity));
        ui.RefreshHud();
        RefreshNpcMarks();
    }

    // Buying a potion from the healer. Healing itself is free; potions to carry out cost money.
    public bool BuyPotion()
    {
        if (!Stats) return false;
        if (Stats.potions >= Stats.maxPotions) { ui.Toast("You can't carry any more potions.", UIKit.Dim); return false; }
        if (Stats.gold < PotionPrice) { ui.Toast("Not enough money.", new Color(1f, 0.4f, 0.35f)); return false; }
        Stats.gold -= PotionPrice;
        Stats.potions++;
        SoundFX.Play(SoundFX.Potion, player.transform.position, 0.6f);
        Stats.Changed();
        return true;
    }
}
