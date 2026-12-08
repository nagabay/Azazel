using System.Collections.Generic;
using UnityEngine;

// Sculpted models for the Brute's weapons (Assets/ART/Weapons). Each file stands upright: grip at the bottom, head at the top.
// When a file is missing, the weapon is built from simple shapes instead (EquipmentVisuals).
public static class MeleeLibrary
{
    // file name, the word in the item's name that picks it, length in meters
    static readonly (string file, string word, float length)[] Table =
    {
        ("LumberAxe", "lumber", 1.3f),        // two-handed
        ("ClubHammer", "club hammer", 0.68f), // one-handed
        ("FireAxe", "axe", 0.95f),
        ("Crowbar", "crowbar", 0.85f),
        ("RebarClub", "rebar", 1.2f),
        ("WreckingMaul", "maul", 1.25f),
        ("Sledgehammer", "sledge", 1.0f),
    };

    static readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();

    public static IEnumerable<string> Files { get { foreach (var t in Table) yield return t.file; } }
    public static void Register(string file, GameObject model) { if (model) models[file] = model; }
    public static int Count => models.Count;

    public static GameObject Build(Item it)
    {
        if (it == null || it.slot != ItemSlot.Weapon || it.heroStyle != 0) return null;
        string n = it.name.ToLower();
        foreach (var t in Table)
        {
            if (!n.Contains(t.word) || !models.TryGetValue(t.file, out GameObject prefab)) continue;
            GameObject root = new GameObject("Weapon: " + it.name);
            GameObject m = Object.Instantiate(prefab, root.transform, false);
            foreach (Collider c in m.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            ModelUtil.DisableAnimators(m);
            ModelUtil.FitHeight(m, t.length);
            // The origin is the very bottom of the handle; EquipmentVisuals slides it down through the fist.
            Bounds b = ModelUtil.GetBounds(m);
            m.transform.position += root.transform.position - new Vector3(b.center.x, b.min.y, b.center.z);
            return root;
        }
        return null;
    }
}
