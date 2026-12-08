using System.Collections.Generic;
using UnityEngine;

// Shows the equipped weapon, off-hand and helm on the hero.
// Weapons sit in a "grip" frame inside each hand (see GripLibrary): the hands are rigid, so one fixed frame per hero
// puts a weapon correctly in the fist in every pose of every animation.
public class EquipmentVisuals : MonoBehaviour
{
    public Vector3 helmOffset = new Vector3(0f, 0.12f, 0f);

    Transform handR, handL, head, gripR, gripL, backR;
    HandGrip grip;
    readonly List<GameObject> spawned = new List<GameObject>();
    PlayerStats lastStats;

    void Awake()
    {
        handR = FindDeep(transform, "hand_r");
        handL = FindDeep(transform, "hand_l");
        Transform neck = FindDeep(transform, "neck_01");
        if (neck)
            foreach (Transform c in neck)
                if (c.name.ToLower() == "head") head = c;
    }

    // The frames the weapons hang from: one in each fist, one on the back of the right hand.
    void BuildGrips(int style)
    {
        HandGrip g = GripLibrary.For(style);
        if (g == grip && (gripR || !handR)) return;
        grip = g;
        if (gripR) Destroy(gripR.gameObject);
        if (gripL) Destroy(gripL.gameObject);
        if (backR) Destroy(backR.gameObject);
        gripR = Frame(handR, "Grip", g.pos, g.fwd, g.up, g.scale, false);
        gripL = Frame(handL, "Grip", g.pos, g.fwd, g.up, g.scale, true);
        backR = Frame(handR, "Back", g.backPos, g.fwd, g.backUp, g.backScale, false);
    }

    static Transform Frame(Transform bone, string name, Vector3 pos, Vector3 fwd, Vector3 up, float scale, bool mirror)
    {
        if (!bone) return null;
        if (mirror) { pos.x = -pos.x; fwd.x = -fwd.x; up.x = -up.x; }
        Transform t = new GameObject(name).transform;
        t.SetParent(bone, false);
        t.localPosition = pos;
        t.localRotation = Quaternion.LookRotation(fwd, up);
        Vector3 s = bone.lossyScale;   // children are sized in meters, whatever the rig's scale
        t.localScale = new Vector3(scale / Mathf.Max(Mathf.Abs(s.x), 0.0001f), scale / Mathf.Max(Mathf.Abs(s.y), 0.0001f), scale / Mathf.Max(Mathf.Abs(s.z), 0.0001f));
        return t;
    }

    // In town the weapon and off-hand item are put away (in the bag); armor pieces stay on.
    readonly List<GameObject> handItems = new List<GameObject>();
    bool holstered;

    // What the hands hold right now (HandPose closes the fingers round it).
    public int heldStyle = -1;
    public bool heldLong;
    public bool HoldsRight => !holstered && gripR && gripR.childCount > 0;
    public bool HoldsLeft => !holstered && gripL && gripL.childCount > 0;
    public bool HoldsGun => heldStyle == 1 || heldStyle == 3;
    public bool Holstered => holstered;

    public void SetHolstered(bool value)
    {
        holstered = value;
        foreach (GameObject g in handItems) if (g) g.SetActive(!holstered);
    }

    static bool IsGunStyle(int style) => style == 1 || style == 3;

    string lastKey;

    public void Refresh(PlayerStats stats)
    {
        string key = "";
        if (stats)
            foreach (Item it in stats.equipped) key += it != null ? it.name + it.itemPower : "-";
        key += helmOffset.ToString();
        if (key == lastKey && stats == lastStats) return;
        lastKey = key;
        lastStats = stats;
        Clear();
        if (!stats) return;

        int style = (int)stats.hero.style;
        Item w = stats.equipped[(int)ItemSlot.Weapon];
        Item o = stats.equipped[(int)ItemSlot.Offhand];
        Item h = stats.equipped[(int)ItemSlot.Helm];

        ShowWeapon(style, w);
        ShowOffhand(style, o, w);
        SetHolstered(holstered);
        bool headChanged = GearParts.Show(transform, stats);   // clothes that are part of the model: helmet, vest, gloves, boots
        if (h != null && head && !headChanged) Attach(BuildHelm(style, h), head, helmOffset, Vector3.zero);
        ShowTrinkets(stats);
    }

    // The small things: the amulet on the chest, the ring on the left hand. Placed in the world, then left to ride their bone.
    void ShowTrinkets(PlayerStats stats)
    {
        Item amulet = stats.equipped[(int)ItemSlot.Amulet], ring = stats.equipped[(int)ItemSlot.Ring];
        Transform chest = FindDeep(transform, "spine_03"), neck = FindDeep(transform, "neck_01");
        float size = neck && chest ? Mathf.Max(0.5f, (neck.position - chest.position).magnitude / 0.22f) : 1f;   // the hero's own scale
        if (amulet != null && chest && neck)
        {
            GameObject root = new GameObject("Amulet: " + amulet.name);
            Color c = Color.Lerp(new Color(0.85f, 0.7f, 0.3f), Item.RarityColor(amulet.rarity), 0.5f);
            string n = amulet.name.ToLower();
            bool tags = n.Contains("dog tags"), injector = n.Contains("injector"), implant = n.Contains("implant");
            if (tags) c = new Color(0.75f, 0.77f, 0.8f);
            Part(root.transform, PrimitiveType.Sphere, Vector3.zero, new Vector3(tags ? 0.035f : 0.05f, tags ? 0.06f : 0.05f, 0.015f) * size, c, implant || injector ? 1.2f : 0.35f);
            if (tags) Part(root.transform, PrimitiveType.Sphere, new Vector3(0.02f, -0.012f, 0.004f) * size, new Vector3(0.035f, 0.06f, 0.015f) * size, c * 0.9f, 0.2f);
            Part(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.06f, -0.01f) * size, new Vector3(0.006f, 0.12f, 0.006f) * size, new Color(0.3f, 0.3f, 0.32f));
            root.transform.position = Vector3.Lerp(chest.position, neck.position, 0.55f) + transform.forward * 0.17f * size;
            root.transform.rotation = transform.rotation;
            root.transform.SetParent(chest, true);
            spawned.Add(root);
        }
        if (ring != null && handL)
        {
            Transform finger = FindDeep(handL, "ring_01_l");
            if (!finger) finger = FindDeep(handL, "middle_01_l");
            GameObject root = new GameObject("Ring: " + ring.name);
            Color c = Color.Lerp(new Color(0.9f, 0.75f, 0.25f), Item.RarityColor(ring.rarity), 0.5f);
            bool brace = ring.name.ToLower().Contains("brace");
            Part(root.transform, PrimitiveType.Cylinder, Vector3.zero, (brace ? new Vector3(0.11f, 0.03f, 0.11f) : new Vector3(0.04f, 0.008f, 0.04f)) * size, brace ? new Color(0.3f, 0.32f, 0.36f) : c, brace ? 0.2f : 1.5f);
            Transform lower = handL.parent;
            Vector3 along = lower ? (handL.position - lower.position).normalized : -transform.up;
            root.transform.position = brace || !finger ? handL.position - along * (brace ? 0.05f : -0.09f) * size : finger.position + along * 0.02f * size;
            root.transform.rotation = Quaternion.FromToRotation(Vector3.up, along);
            root.transform.SetParent(handL, true);
            spawned.Add(root);
        }
    }

    public void ShowGear(int style, Item weapon, Item offhand = null)
    {
        Clear();
        ShowWeapon(style, weapon);
        ShowOffhand(style, offhand, weapon);
    }

    void Clear()
    {
        foreach (GameObject g in spawned) if (g) Destroy(g);
        spawned.Clear();
        handItems.Clear();
    }

    void ShowWeapon(int style, Item w)
    {
        heldStyle = w != null ? style : -1;
        heldLong = w != null && GunLibrary.IsLong(w);
        if (w == null || !handR) return;
        BuildGrips(style);
        if (IsGunStyle(style))
        {
            // The gun's own origin is its pistol grip (GunLibrary), so it goes straight into the fist.
            Hold(BuildWeapon(style, w), gripR, Vector3.zero, Quaternion.identity);
            if (style == 3 && gripL) Hold(BuildWeapon(style, w), gripL, Vector3.zero, Quaternion.identity);   // the Siren: a pistol in each hand
        }
        else if (style == 0)
        {
            // Hammers and axes stand upright: the handle runs through the fist, the head on the thumb side.
            Hold(BuildWeapon(style, w), gripR, new Vector3(0f, -GripLibrary.MeleeGrip, 0f), Quaternion.Euler(0f, GripLibrary.MeleeYaw, 0f));
        }
        else
        {
            Hold(BuildWeapon(style, w), backR, Vector3.zero, Quaternion.identity);   // the Doctor's gauntlet rides on the back of the hand
        }
    }

    void ShowOffhand(int style, Item o, Item weapon)
    {
        if (o == null || !handL) return;
        BuildGrips(style);
        if (style == 3) return;                                     // the Siren's left hand holds her second pistol
        if (style == 1 && GunLibrary.IsLong(weapon)) return;        // both of the Veteran's hands are on a long gun
        Hold(BuildOffhand(style, o), gripL, GripLibrary.OffhandPos, GripLibrary.OffhandRotation);
    }

    void Hold(GameObject visual, Transform frame, Vector3 pos, Quaternion rot)
    {
        if (!visual || !frame) return;
        visual.transform.SetParent(frame, false);
        visual.transform.localPosition = pos;
        visual.transform.localRotation = rot;
        visual.transform.localScale = Vector3.one;
        spawned.Add(visual);
        handItems.Add(visual);
    }

    void Attach(GameObject visual, Transform bone, Vector3 offset, Vector3 euler)
    {
        visual.transform.SetParent(bone, false);
        Vector3 s = bone.lossyScale;
        Vector3 inv = new Vector3(1f / Mathf.Max(Mathf.Abs(s.x), 0.0001f), 1f / Mathf.Max(Mathf.Abs(s.y), 0.0001f), 1f / Mathf.Max(Mathf.Abs(s.z), 0.0001f));
        visual.transform.localScale = inv;   // sizes below are in meters, whatever the rig's scale
        visual.transform.localPosition = Vector3.Scale(offset, inv);
        visual.transform.localRotation = Quaternion.Euler(euler);
        spawned.Add(visual);
    }

    static Color Metal(Item it) => Color.Lerp(new Color(0.55f, 0.57f, 0.6f), Item.RarityColor(it.rarity), 0.35f);

    static GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 size, Color color, float glow = 0f)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = size;
        Material m = g.GetComponent<Renderer>().material;
        m.color = color;
        if (glow > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * glow);
        }
        return g;
    }

    static GameObject BuildWeapon(int style, Item it)
    {
        GameObject gun = GunLibrary.Build(it);   // real gun models for the Veteran and the Siren
        if (gun) return gun;
        GameObject melee = MeleeLibrary.Build(it);   // sculpted hammers, axes and clubs for the Brute
        if (melee) return melee;
        GameObject root = new GameObject("Weapon: " + it.name);
        Color metal = Metal(it);
        Color rarity = Item.RarityColor(it.rarity);
        switch (style)
        {
            case 0: // the Brute's tools: each one has its own silhouette
            {
                Transform r = root.transform;
                Color wood = new Color(0.4f, 0.27f, 0.15f), dark = new Color(0.16f, 0.16f, 0.17f), tape = new Color(0.1f, 0.1f, 0.1f);
                string n = it.name.ToLower();
                if (n.Contains("axe"))
                {
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.38f, 0f), new Vector3(0.045f, 0.48f, 0.045f), new Color(0.7f, 0.12f, 0.1f));
                    Part(r, PrimitiveType.Cube, new Vector3(0.1f, 0.78f, 0f), new Vector3(0.22f, 0.2f, 0.035f), metal);
                    Part(r, PrimitiveType.Cube, new Vector3(0.22f, 0.78f, 0f), new Vector3(0.05f, 0.27f, 0.02f), new Color(0.85f, 0.87f, 0.9f)).transform.localRotation = Quaternion.Euler(0f, 0f, 4f);   // the edge
                    Part(r, PrimitiveType.Cube, new Vector3(-0.07f, 0.78f, 0f), new Vector3(0.1f, 0.06f, 0.04f), metal);                                                // the pick at the back
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.05f, 0.08f, 0.05f), tape);
                }
                else if (n.Contains("crowbar"))
                {
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.36f, 0f), new Vector3(0.035f, 0.42f, 0.035f), new Color(0.15f, 0.25f, 0.5f));
                    Part(r, PrimitiveType.Cube, new Vector3(0.05f, 0.8f, 0f), new Vector3(0.14f, 0.035f, 0.035f), metal).transform.localRotation = Quaternion.Euler(0f, 0f, -25f);   // the hook
                    Part(r, PrimitiveType.Cube, new Vector3(0.11f, 0.74f, 0f), new Vector3(0.03f, 0.1f, 0.04f), metal);
                    Part(r, PrimitiveType.Cube, new Vector3(0f, -0.07f, 0f), new Vector3(0.05f, 0.06f, 0.02f), metal);                                                  // flat tip
                }
                else if (n.Contains("rebar"))
                {
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.5f, 0f), new Vector3(0.03f, 0.6f, 0.03f), new Color(0.35f, 0.22f, 0.16f));
                    for (int k = 0; k < 5; k++) Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.2f + k * 0.18f, 0f), new Vector3(0.04f, 0.01f, 0.04f), dark);        // ribs
                    Part(r, PrimitiveType.Cube, new Vector3(0f, 1.05f, 0f), new Vector3(0.2f, 0.18f, 0.2f), new Color(0.55f, 0.55f, 0.52f)).transform.localRotation = Quaternion.Euler(12f, 30f, 8f);   // lump of concrete
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.045f, 0.09f, 0.045f), tape);
                }
                else if (n.Contains("maul"))
                {
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.45f, 0f), new Vector3(0.06f, 0.55f, 0.06f), dark);
                    Part(r, PrimitiveType.Cube, new Vector3(0f, 1f, 0f), new Vector3(0.46f, 0.26f, 0.26f), metal);
                    Part(r, PrimitiveType.Cube, new Vector3(0.24f, 1f, 0f), new Vector3(0.03f, 0.3f, 0.3f), dark);
                    Part(r, PrimitiveType.Cube, new Vector3(-0.24f, 1f, 0f), new Vector3(0.03f, 0.3f, 0.3f), dark);
                    for (int k = -1; k <= 1; k += 2) Part(r, PrimitiveType.Cube, new Vector3(0.27f * k, 1f, 0f), new Vector3(0.05f, 0.08f, 0.08f), new Color(0.8f, 0.8f, 0.82f)).transform.localRotation = Quaternion.Euler(45f, 0f, 0f);   // studs
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.1f, 0f), new Vector3(0.07f, 0.1f, 0.07f), tape);
                }
                else   // sledgehammer
                {
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.38f, 0f), new Vector3(0.05f, 0.48f, 0.05f), wood);
                    Part(r, PrimitiveType.Cube, new Vector3(0f, 0.84f, 0f), new Vector3(0.32f, 0.17f, 0.17f), metal);
                    Part(r, PrimitiveType.Cube, new Vector3(0.165f, 0.84f, 0f), new Vector3(0.02f, 0.19f, 0.19f), dark);
                    Part(r, PrimitiveType.Cube, new Vector3(-0.165f, 0.84f, 0f), new Vector3(0.02f, 0.19f, 0.19f), dark);
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.72f, 0f), new Vector3(0.065f, 0.03f, 0.065f), dark);
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.055f, 0.09f, 0.055f), tape);
                }
                if (it.rarity >= Rarity.Rare)
                {
                    float top = n.Contains("maul") || n.Contains("rebar") ? 1.02f : 0.82f;
                    Part(r, PrimitiveType.Cube, new Vector3(0f, top, 0f), new Vector3(0.34f, 0.03f, 0.2f), rarity, 2.5f);
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.06f, 0.012f, 0.06f), rarity, 2.5f);
                }
                break;
            }
            case 1: // rifle
                Part(root.transform, PrimitiveType.Cube, new Vector3(0f, 0f, 0.2f), new Vector3(0.07f, 0.12f, 0.6f), new Color(0.15f, 0.15f, 0.16f));
                Part(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.6f), new Vector3(0.03f, 0.03f, 0.35f), metal);
                Part(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.1f, 0.15f), new Vector3(0.05f, 0.14f, 0.07f), new Color(0.15f, 0.15f, 0.16f));
                if (it.rarity >= Rarity.Rare) Part(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.08f, 0.25f), new Vector3(0.03f, 0.03f, 0.18f), rarity, 2f);
                break;
            case 3: // pistol
                Part(root.transform, PrimitiveType.Cube, new Vector3(0f, 0f, 0.08f), new Vector3(0.05f, 0.08f, 0.24f), new Color(0.12f, 0.1f, 0.12f));
                Part(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.08f, 0f), new Vector3(0.045f, 0.12f, 0.06f), new Color(0.12f, 0.1f, 0.12f));
                if (it.rarity >= Rarity.Rare) Part(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.045f, 0.08f), new Vector3(0.02f, 0.015f, 0.2f), rarity, 2f);
                break;
            default: // the Doctor's gauntlets
            {
                Transform r = root.transform;
                Color cy = new Color(0.3f, 0.95f, 1f), dark = new Color(0.12f, 0.13f, 0.15f);
                string n = it.name.ToLower();
                Part(r, PrimitiveType.Cube, Vector3.zero, new Vector3(0.13f, 0.1f, 0.2f), metal);
                Part(r, PrimitiveType.Cube, new Vector3(0f, 0f, -0.13f), new Vector3(0.11f, 0.085f, 0.07f), dark);                 // cuff
                Part(r, PrimitiveType.Cube, new Vector3(0f, 0.055f, 0.02f), new Vector3(0.09f, 0.012f, 0.12f), cy, 2.5f);          // readout strip
                if (n.Contains("tesla"))
                {
                    for (int k = -1; k <= 1; k++)   // three coils with glowing tips
                    {
                        Part(r, PrimitiveType.Cylinder, new Vector3(0.04f * k, 0.1f, 0.04f), new Vector3(0.02f, 0.05f, 0.02f), new Color(0.75f, 0.45f, 0.2f));
                        Part(r, PrimitiveType.Sphere, new Vector3(0.04f * k, 0.16f, 0.04f), Vector3.one * 0.035f, cy, 4f);
                    }
                }
                else if (n.Contains("drone"))
                {
                    Part(r, PrimitiveType.Cylinder, new Vector3(0.03f, 0.13f, -0.05f), new Vector3(0.008f, 0.08f, 0.008f), dark);   // antenna
                    Part(r, PrimitiveType.Sphere, new Vector3(0.03f, 0.21f, -0.05f), Vector3.one * 0.025f, new Color(1f, 0.3f, 0.2f), 4f);
                    Part(r, PrimitiveType.Cylinder, new Vector3(-0.02f, 0.065f, 0.03f), new Vector3(0.05f, 0.008f, 0.05f), dark);   // thumb stick
                }
                else if (n.Contains("neural"))
                {
                    Part(r, PrimitiveType.Sphere, new Vector3(0f, 0.08f, 0f), new Vector3(0.09f, 0.06f, 0.09f), new Color(0.75f, 0.4f, 1f), 3f);
                    Part(r, PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f), new Vector3(0.12f, 0.006f, 0.12f), new Color(0.75f, 0.4f, 1f), 2f);
                }
                else Part(r, PrimitiveType.Sphere, new Vector3(0f, 0.075f, 0f), Vector3.one * 0.075f, cy, 3f);
                if (it.rarity >= Rarity.Rare) Part(r, PrimitiveType.Cube, new Vector3(0f, -0.055f, 0f), new Vector3(0.14f, 0.012f, 0.21f), rarity, 2.5f);
                break;
            }
        }
        return root;
    }

    static GameObject BuildOffhand(int style, Item it)
    {
        GameObject root = new GameObject("Offhand: " + it.name);
        Color metal = Metal(it);
        switch (style)
        {
            case 0: // riot shield
                Part(root.transform, PrimitiveType.Cube, Vector3.zero, new Vector3(0.55f, 0.8f, 0.04f), new Color(0.2f, 0.22f, 0.26f));
                Part(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.15f, 0.025f), new Vector3(0.4f, 0.12f, 0.01f), metal);
                break;
            case 1: // small ballistic shield
                Part(root.transform, PrimitiveType.Cube, Vector3.zero, new Vector3(0.4f, 0.55f, 0.04f), new Color(0.25f, 0.27f, 0.2f));
                Part(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.025f), new Vector3(0.25f, 0.06f, 0.01f), new Color(0.3f, 0.6f, 1f), 1.5f);
                break;
            case 3: // hypnotic pendant
                Part(root.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.08f, new Color(0.7f, 0.3f, 1f), 3f);
                break;
            default: // drone module
                Part(root.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.16f, metal);
                Part(root.transform, PrimitiveType.Sphere, new Vector3(0f, 0f, 0.07f), Vector3.one * 0.07f, new Color(0.3f, 0.95f, 1f), 3f);
                break;
        }
        return root;
    }

    static GameObject BuildHelm(int style, Item it)
    {
        GameObject root = new GameObject("Helm: " + it.name);
        Color metal = Metal(it);
        switch (style)
        {
            case 0: // hard hat
                Part(root.transform, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.26f, 0.16f, 0.28f), new Color(0.95f, 0.75f, 0.15f));
                Part(root.transform, PrimitiveType.Cylinder, new Vector3(0f, -0.04f, 0f), new Vector3(0.32f, 0.01f, 0.34f), new Color(0.95f, 0.75f, 0.15f));
                break;
            case 1: // tactical helmet
                Part(root.transform, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.27f, 0.18f, 0.29f), new Color(0.32f, 0.35f, 0.24f));
                Part(root.transform, PrimitiveType.Cube, new Vector3(0f, 0f, 0.13f), new Vector3(0.12f, 0.05f, 0.04f), metal);
                break;
            case 3: // mirror shades
                Part(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.05f, 0.12f), new Vector3(0.2f, 0.04f, 0.03f), new Color(0.05f, 0.05f, 0.07f));
                break;
            default: // AR visor
                Part(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.05f, 0.12f), new Vector3(0.22f, 0.05f, 0.04f), new Color(0.3f, 0.95f, 1f), 2.5f);
                break;
        }
        return root;
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name.ToLower() == name) return t;
        foreach (Transform c in t)
        {
            Transform r = FindDeep(c, name);
            if (r) return r;
        }
        return null;
    }
}
