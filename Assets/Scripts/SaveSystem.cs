using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class SaveData
{
    public int heroIndex;
    public string heroName;
    public int stage, unlockedStage;
    public int storySeen;                   // bit n: the story scene before stage n has been shown
    [System.NonSerialized] public bool startInField;   // test mode: skip the town
    public int level = 1;
    public float xp;
    public int gold;
    public float[] coinHeld, coinPaid, coinPrice;   // the wallet's coins
    public int kills;
    public int potions = 4;
    public int difficulty;
    public string savedAt;
    public List<Item> equipped = new List<Item>();
    public List<Item> inventory = new List<Item>();
    // Where the game was saved, so loading goes back there and not to the start of the stage.
    public bool hasSpot, inTown, exitOpen;
    public float px, py, pz;
    public int stageKills;
    public int objDone;                     // bit n: the stage's objective n is done (GameBootstrap.Objectives.cs)
    public string[] skills;                 // the skill tree: "id=rank"
    public int ammo = -1, rockets = -1, grenadeType;   // ammunition (-1: a save from before ammo; the starting load is handed out)
    public int[] grenades;
    public int story;                       // the story's steps done (GameBootstrap.Story1.cs)
    public int adaBrief;                    // bit n: Ada has briefed stage n
    public long npcJobs;                    // the shopkeepers' side jobs done (GameBootstrap.Jobs.cs)
}

// Three save slots, stored as JSON files in the game's persistent data folder.
public static class SaveSystem
{
    public const int Slots = 3;

    static string PathFor(int slot) => Path.Combine(Application.persistentDataPath, $"azazel_slot{slot + 1}.json");

    public static void Save(int slot, PlayerStats st, System.Action<SaveData> more = null)
    {
        var d = new SaveData
        {
            heroIndex = st.heroIndex,
            heroName = st.heroName,
            stage = st.stage,
            unlockedStage = st.unlockedStage,
            storySeen = st.storySeen,
            level = st.level,
            xp = st.xp,
            gold = st.gold,
            kills = st.kills,
            potions = st.potions,
            ammo = st.ammo,
            rockets = st.rockets,
            grenades = (int[])st.grenades.Clone(),
            grenadeType = st.grenadeType,
            story = st.story,
            adaBrief = st.adaBrief,
            npcJobs = st.npcJobs,
            difficulty = Difficulty.Current,
            savedAt = DateTime.Now.ToString("dd/MM/yyyy HH:mm"),
        };
        Wallet.Save(d);
        SkillTree tree = st.GetComponent<SkillTree>();
        if (tree) d.skills = tree.SaveIds();
        foreach (Item it in st.equipped) if (it != null) d.equipped.Add(it);
        d.inventory.AddRange(st.inventory);
        more?.Invoke(d);
        File.WriteAllText(PathFor(slot), JsonUtility.ToJson(d, true));
    }

    public static SaveData Load(int slot)
    {
        string p = PathFor(slot);
        if (!File.Exists(p)) return null;
        try { return JsonUtility.FromJson<SaveData>(File.ReadAllText(p)); }
        catch (Exception e) { Debug.LogWarning("[Azazel] Could not read save: " + e.Message); return null; }
    }

    public static int HighestLevel()
    {
        int best = 1;
        for (int i = 0; i < Slots; i++)
        {
            SaveData d = Load(i);
            if (d != null && d.level > best) best = d.level;
        }
        return best;
    }
}
