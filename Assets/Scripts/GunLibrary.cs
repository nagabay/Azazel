using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// The gun models from ART/Guns. Picks the right model for a weapon item and builds it pointing the standard way:
// barrel along +Z, top along +Y, held near the rear (the same layout as the old box-shaped guns).
public static class GunLibrary
{
    static readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
    static readonly Dictionary<string, Quaternion> orientation = new Dictionary<string, Quaternion>();

    static readonly string[] Names = { "Rifle", "Pistol", "SniperRifle", "P90", "Shotgun", "Revolver" };

    // Real-world length of each gun, in meters.
    static float Length(string model)
    {
        switch (model)
        {
            case "SniperRifle": return 1.15f;
            case "Rifle": return 0.95f;
            case "Shotgun": return 1.0f;
            case "P90": return 0.55f;
            case "Revolver": return 0.32f;
            default: return 0.24f;   // pistol
        }
    }

    public static bool Loaded => models.Count > 0;

    public static void Load(string folder)
    {
        models.Clear();
        orientation.Clear();
        foreach (string n in Names)
        {
            string path = folder + "/" + n + ".fbx";
            GameObject g = null;
            if (ArtCatalog.Active) g = ArtCatalog.Model(path);
#if UNITY_EDITOR
            else g = AssetDatabase.LoadAssetAtPath<GameObject>(path);
#endif
            if (g) models[n] = g;
        }
        Debug.Log($"[Azazel] Loaded {models.Count} gun models.");
    }

    // Which model fits this item (only guns: the Veteran's weapons and the Siren's pistols).
    public static string ModelFor(Item it)
    {
        if (it == null || it.slot != ItemSlot.Weapon) return null;
        string n = it.name.ToLower();
        if (n.Contains("shotgun")) return "Shotgun";
        if (n.Contains("marksman") || n.Contains("sniper")) return "SniperRifle";
        if (n.Contains("smg") || n.Contains("p90") || n.Contains("submachine")) return "P90";
        if (n.Contains("revolver")) return "Revolver";
        if (n.Contains("pistol") || n.Contains("derringer")) return "Pistol";
        if (n.Contains("rifle")) return "Rifle";
        return null;
    }

    // Long guns are held with both hands.
    public static bool IsLong(Item it)
    {
        string m = ModelFor(it);
        return m == "Rifle" || m == "Shotgun" || m == "SniperRifle";
    }

    public static GameObject Build(Item it)
    {
        string model = ModelFor(it);
        if (model == null || !models.TryGetValue(model, out GameObject prefab)) return null;

        GameObject holder = new GameObject("Gun: " + it.name);
        GameObject inst = Object.Instantiate(prefab, holder.transform);
        inst.name = model;
        foreach (Collider c in inst.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        foreach (Animator a in inst.GetComponentsInChildren<Animator>()) a.enabled = false;

        inst.transform.localPosition = Vector3.zero;
        // A model whose skinning squashes it flat (the revolver) is shown as a plain mesh instead.
        foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            Vector3 sz = smr.bounds.size;
            float big = Mathf.Max(sz.x, sz.y, sz.z), small = Mathf.Min(sz.x, sz.y, sz.z);
            if (big <= 0f || small / big > 0.02f || !smr.sharedMesh) continue;
            GameObject g = smr.gameObject;
            Mesh mesh = smr.sharedMesh;
            Material[] mats = smr.sharedMaterials;
            Object.DestroyImmediate(smr);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }
        GunGrip gg = GripLibrary.Gun(model);
        inst.transform.localRotation = Quaternion.Euler(0f, gg.flipYaw ? 180f : 0f, gg.flipRoll ? 180f : 0f) * Orientation(model, inst);
        inst.transform.localScale = Vector3.one;

        // Scale to real size, then put the pistol grip at the holder's origin: that point goes into the hero's fist.
        Bounds b = LocalBounds(holder.transform, inst);
        float len = Mathf.Max(b.size.z, 0.001f);
        inst.transform.localScale = Vector3.one * (Length(model) / len);
        b = LocalBounds(holder.transform, inst);
        inst.transform.localPosition -= new Vector3(b.center.x, b.center.y + gg.handleY, b.center.z + gg.handleZ);

        if (it.rarity >= Rarity.Rare)
        {
            Color c = Item.RarityColor(it.rarity);
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
                foreach (Material m in r.materials)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", c * 0.25f);
                }
        }
        return holder;
    }

    // The corners of the model's renderer boxes, in world space.
    static List<Vector3> WorldPoints(GameObject inst)
    {
        var points = new List<Vector3>();
        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
        {
            Bounds b = r.bounds;
            for (int i = 0; i < 8; i++)
                points.Add(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z));
        }
        if (points.Count == 0) { points.Add(inst.transform.position); points.Add(inst.transform.position + Vector3.one * 0.1f); }
        return points;
    }

    // Turns the model so its longest side runs along +Z (barrel forward) and its second longest along +Y (top up).
    // Which end is which was checked against each model in the game; GripLibrary can flip a model that loads the other way.
    static Quaternion Orientation(string model, GameObject inst)
    {
        if (orientation.TryGetValue(model, out Quaternion q)) return q;

        Transform t = inst.transform;
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        foreach (Vector3 w in WorldPoints(inst))
        {
            Vector3 p = t.InverseTransformPoint(w);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        Vector3 size = max - min;

        int longAxis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
        int upAxis = -1;
        for (int i = 0; i < 3; i++)
            if (i != longAxis && (upAxis < 0 || size[i] > size[upAxis])) upAxis = i;

        Vector3 Axis(int i) { Vector3 a = Vector3.zero; a[i] = 1f; return a; }
        q = Quaternion.Inverse(Quaternion.LookRotation(-Axis(longAxis), Axis(upAxis)));
        orientation[model] = q;
        return q;
    }

    static Bounds LocalBounds(Transform holder, GameObject inst)
    {
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        foreach (Vector3 w in WorldPoints(inst))
        {
            Vector3 p = holder.InverseTransformPoint(w);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        return new Bounds((min + max) * 0.5f, max - min);
    }
}
