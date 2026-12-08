using System;
using System.Collections.Generic;
using UnityEngine;

// An item lying on the street. Rare and better items show a light beam in their rarity color.
// Walk over it to pick it up.
public class LootDrop : MonoBehaviour
{
    public static readonly List<LootDrop> All = new List<LootDrop>();
    public static Transform player;
    public static event Action<LootDrop> OnPickup;

    public Item item;
    Transform gem;
    GameObject label;
    static Font font;
    float nextTry;

    public static void Spawn(Item item, Vector3 position)
    {
        Color c = Item.RarityColor(item.rarity);
        GameObject root = new GameObject("Loot: " + item.name);
        root.transform.position = new Vector3(position.x, GroundHeight.Y(position) + 0.4f, position.z);

        GameObject g = new GameObject("Item");
        g.transform.SetParent(root.transform, false);
        GameObject gun = GunLibrary.Build(item);
        if (gun)
        {
            gun.transform.SetParent(g.transform, false);
            gun.transform.localScale = Vector3.one * (item.name.ToLower().Contains("pistol") || item.name.ToLower().Contains("revolver") || item.name.ToLower().Contains("derringer") ? 2.2f : 1.1f);
            gun.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);   // lying on its side
            Part(g.transform, PrimitiveType.Sphere, new Vector3(0f, -0.3f, 0f), new Vector3(0.9f, 0.02f, 0.9f), Vector3.zero, c, 1.2f);   // rarity glow under it
        }
        else BuildShape(g.transform, item.slot, c);

        if (item.rarity >= Rarity.Rare)
        {
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(root.transform, false);
            float h = item.rarity >= Rarity.Legendary ? 5f : 3f;
            beam.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
            beam.transform.localScale = new Vector3(0.08f, h * 0.5f, 0.08f);
            Glow(beam, c, item.rarity >= Rarity.Legendary ? 3f : 2f);
        }

        LootDrop d = root.AddComponent<LootDrop>();
        d.item = item;
        d.gem = g.transform;

        // Name tag, shown while Alt is held (like Diablo).
        if (!font) font = UIKit.font ? UIKit.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        d.label = new GameObject("Label");
        d.label.transform.SetParent(root.transform, false);
        d.label.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        TextMesh t = d.label.AddComponent<TextMesh>();
        t.font = font;
        d.label.GetComponent<MeshRenderer>().material = font.material;
        t.text = item.name;
        t.color = c;
        t.anchor = TextAnchor.MiddleCenter;
        t.fontSize = 48;
        t.characterSize = 0.045f;
        d.label.SetActive(false);
    }

    // A rough shape so you can tell at a glance what's lying there: a weapon, armor, a ring...
    static void BuildShape(Transform parent, ItemSlot slot, Color c)
    {
        Color metal = new Color(0.55f, 0.56f, 0.6f);
        switch (slot)
        {
            case ItemSlot.Weapon:
                Part(parent, PrimitiveType.Cube, new Vector3(0f, 0f, 0.1f), new Vector3(0.1f, 0.1f, 0.75f), Vector3.zero, metal, 0.4f);
                Part(parent, PrimitiveType.Cube, new Vector3(0f, 0f, -0.32f), new Vector3(0.12f, 0.12f, 0.22f), Vector3.zero, c, 1.6f);
                break;
            case ItemSlot.Offhand:
                Part(parent, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.45f, 0.04f, 0.45f), new Vector3(70f, 0f, 0f), metal, 0.4f);
                Part(parent, PrimitiveType.Sphere, new Vector3(0f, 0f, 0.05f), Vector3.one * 0.14f, Vector3.zero, c, 1.8f);
                break;
            case ItemSlot.Helm:
                Part(parent, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.36f, 0.3f, 0.36f), Vector3.zero, c, 1.4f);
                break;
            case ItemSlot.Chest:
                Part(parent, PrimitiveType.Cube, Vector3.zero, new Vector3(0.5f, 0.42f, 0.14f), new Vector3(0f, 0f, 0f), c, 1.3f);
                break;
            case ItemSlot.Gloves:
            case ItemSlot.Boots:
                Part(parent, PrimitiveType.Cube, new Vector3(-0.12f, 0f, 0f), new Vector3(0.16f, 0.2f, 0.26f), Vector3.zero, c, 1.4f);
                Part(parent, PrimitiveType.Cube, new Vector3(0.12f, 0f, 0f), new Vector3(0.16f, 0.2f, 0.26f), Vector3.zero, c, 1.4f);
                break;
            case ItemSlot.Magazine:
                Part(parent, PrimitiveType.Cube, Vector3.zero, new Vector3(0.12f, 0.34f, 0.07f), new Vector3(0f, 0f, 12f), metal, 0.4f);
                Part(parent, PrimitiveType.Cube, new Vector3(0f, 0.19f, 0f), new Vector3(0.1f, 0.05f, 0.06f), Vector3.zero, c, 1.8f);
                break;
            default: // amulet, ring
                Part(parent, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.2f, Vector3.zero, c, 2.5f);
                break;
        }
    }

    static void Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Color c, float glow)
    {
        GameObject p = GameObject.CreatePrimitive(type);
        Destroy(p.GetComponent<Collider>());
        p.transform.SetParent(parent, false);
        p.transform.localPosition = pos;
        p.transform.localScale = scale;
        p.transform.localRotation = Quaternion.Euler(euler);
        Glow(p, c, glow);
    }

    static void Glow(GameObject g, Color c, float intensity)
    {
        Material m = g.GetComponent<Renderer>().material;
        m.color = c;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * intensity);
        g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update()
    {
        if (gem)
        {
            gem.Rotate(0f, 120f * Time.deltaTime, 0f, Space.World);
            gem.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 3f) * 0.1f, 0f);
        }
        if (label)
        {
            bool show = item.rarity >= Rarity.Rare || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (label.activeSelf != show) label.SetActive(show);
            if (show && Camera.main) label.transform.rotation = Camera.main.transform.rotation;
        }
        if (!player || Time.time < nextTry) return;
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < 1.8f * 1.8f)
        {
            nextTry = Time.time + 1.5f;   // if the bag is full, don't spam
            OnPickup?.Invoke(this);
        }
    }
}
