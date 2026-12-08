using UnityEngine;

// Clothes that change with the gear. A hero model may carry several versions of a body part, each its own mesh:
//     Head_0, Head_1, Head_2     Chest_0 ...     Hands_0 ...     Feet_0 ...
// _0 is the hero as sculpted (nothing equipped in that slot); _1 and _2 are the two items the hero can wear there
// (ItemGenerator.Variant: the Veteran's Head_1 is the Tactical Helmet, Head_2 the Night Vision Goggles).
// Exactly one version of each part is shown. A model without these meshes is left as it is.
public static class GearParts
{
    static readonly string[] Parts = { "Head", "Chest", "Hands", "Feet" };
    static readonly ItemSlot[] Slots = { ItemSlot.Helm, ItemSlot.Chest, ItemSlot.Gloves, ItemSlot.Boots };

    public static void Default(Transform model)
    {
        foreach (string p in Parts) Set(model, p, 0);
        ShareLighting(model);
        // The sculpted hands, softened by FingerDamp. (A set of hand poses made for these hands is on its way; HandPose is off.)
        if (!model.GetComponent<FingerDamp>()) model.gameObject.AddComponent<FingerDamp>();
    }

    // The parts are separate renderers, and Unity picks the lights for each renderer by its own box: next to a coloured lamp
    // a jacket and the arms coming out of it could be lit differently. Giving every part the same box (and the same anchor
    // for light probes) makes the whole figure take the same lights.
    public static void ShareLighting(Transform model)
    {
        SkinnedMeshRenderer[] rs = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (rs.Length < 2) return;
        Transform root = rs[0].rootBone ? rs[0].rootBone : rs[0].transform;
        Matrix4x4 toRoot = root.worldToLocalMatrix;
        bool any = false;
        Bounds box = new Bounds();
        foreach (SkinnedMeshRenderer r in rs)
        {
            if (!r.sharedMesh) continue;
            Bounds mb = r.sharedMesh.bounds;
            Matrix4x4 m = toRoot * r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(c);
                if (!any) { box = new Bounds(p, Vector3.zero); any = true; } else box.Encapsulate(p);
            }
        }
        if (!any) return;
        foreach (SkinnedMeshRenderer r in rs)
        {
            r.rootBone = root;
            r.localBounds = box;
            r.probeAnchor = root;
        }
    }

    // Dresses the model for what is equipped. True when the head itself was changed (the helm is part of the model).
    public static bool Show(Transform model, PlayerStats stats)
    {
        bool head = false;
        for (int i = 0; i < Parts.Length; i++)
        {
            Item it = stats ? stats.equipped[(int)Slots[i]] : null;
            bool shown = Set(model, Parts[i], ItemGenerator.Variant(it));
            if (i == 0) head = shown && it != null;
        }
        return head;
    }

    // Shows version `variant` of a part and hides the others. False when the model has no such version (then _0 stays).
    static bool Set(Transform model, string part, int variant)
    {
        // A long coat is called Chest_2_long: it reaches below the waist, so the hips of the sculpt (Hips_0) are put away under it.
        Transform wanted = Version(model, part, variant, out bool isLong);
        if (!wanted) { variant = 0; wanted = Version(model, part, 0, out isLong); }
        if (!wanted) return false;
        for (int v = 0; v < 6; v++)
        {
            Transform t = Version(model, part, v, out _);
            if (t) t.gameObject.SetActive(v == variant);
        }
        if (part == "Chest")
        {
            Transform hips = Find(model, "Hips_0");
            if (hips) hips.gameObject.SetActive(!isLong);
        }
        return variant != 0;
    }

    static Transform Version(Transform model, string part, int v, out bool isLong)
    {
        Transform t = Find(model, part + "_" + v + "_long");
        isLong = t;
        return t ? t : Find(model, part + "_" + v);
    }

    static Transform Find(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            Transform r = Find(t.GetChild(i), name);
            if (r) return r;
        }
        return null;
    }
}
