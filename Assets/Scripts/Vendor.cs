using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public enum VendorKind { Healer, Gunsmith, Outfitter }

// A shopkeeper in town. Click them and the hero walks over; when close, their window opens.
public class Vendor : MonoBehaviour
{
    public static readonly List<Vendor> All = new List<Vendor>();
    public static Transform player;
    public static event Action<Vendor> OnTalk;

    public VendorKind kind;
    public string displayName;
    public List<Item> stock = new List<Item>();

    bool walkingHere;
    Collider hitbox;
    TextMesh label;
    public Interactable Interact { get; private set; }
    float markHeight;
    static Font font;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public static Vendor Create(Transform parent, Vector3 pos, float yaw, VendorKind kind, string name, string title,
        GameObject body, GameObject[] extras, Color tint, Color stall, GameObject sculpt = null)
    {
        GameObject root = new GameObject("Vendor: " + name);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        if (sculpt)
        {
            // A shopkeeper with a sculpted model of their own (ART/NPCs): shown as painted, no kit clothes or props on top.
            GameObject model = CharacterBuilder.Build(sculpt, null, root.transform, kind == VendorKind.Outfitter ? 1.95f : 1.8f, 0f);
            if (AnimLibrary.Loaded) CharacterAnimator.Attach(root, model, "Idle_Loop", "Walk_Loop", "Idle_Loop", "Hit_Chest", "Death01", 1.6f);
        }
        else if (body)
        {
            GameObject model = CharacterBuilder.Build(body, extras, root.transform, 1.8f, 0f);
            ModelUtil.Tint(model, tint * UnityEngine.Random.Range(0.85f, 1.05f));
            NpcLook.Build(model.transform);
            NpcLook.Vendor(root.transform, kind);
            if (AnimLibrary.Loaded) CharacterAnimator.Attach(root, model,
                kind == VendorKind.Gunsmith || UnityEngine.Random.value < 0.4f ? AnimLibrary.First("Idle_FoldArms_Loop", "Idle_Loop") : "Idle_Loop",
                "Walk_Loop", "Idle_Loop", "Hit_Chest", "Death01", 1.6f);
        }
        else
        {
            Props.Part(root.transform, PrimitiveType.Capsule, pos + Vector3.up, Vector3.one, tint);
        }

        // Stall behind them: a counter and an awning.
        Vector3 back = root.transform.forward * -1.4f;
        Props.Part(root.transform, PrimitiveType.Cube, pos + back + Vector3.up * 0.55f, new Vector3(3.2f, 1.1f, 1f), new Color(0.35f, 0.25f, 0.18f), euler: new Vector3(0f, yaw, 0f));
        Props.Part(root.transform, PrimitiveType.Cube, pos + back * 1.3f + Vector3.up * 3f, new Vector3(3.8f, 0.12f, 2.6f), stall, euler: new Vector3(-12f, yaw, 0f));
        Props.Part(root.transform, PrimitiveType.Cube, pos + back * 1.9f + Vector3.up * 1.5f + root.transform.right * 1.8f, new Vector3(0.15f, 3f, 0.15f), new Color(0.3f, 0.3f, 0.3f));
        Props.Part(root.transform, PrimitiveType.Cube, pos + back * 1.9f + Vector3.up * 1.5f - root.transform.right * 1.8f, new Vector3(0.15f, 3f, 0.15f), new Color(0.3f, 0.3f, 0.3f));
        Props.PointLight(root.transform, pos + Vector3.up * 2.6f + root.transform.forward * 0.5f, new Color(1f, 0.8f, 0.55f), 1.6f, 6f);

        Vendor v = root.AddComponent<Vendor>();
        v.kind = kind;
        v.displayName = name;
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 1f, 0f);
        box.size = new Vector3(1.2f, 2f, 1.2f);
        v.hitbox = box;
        // Point at them and they light up; a click anywhere on the figure walks the hero over (see Interactable).
        v.Interact = root.AddComponent<Interactable>();
        v.Interact.promptHeight = sculpt ? 4.3f : 3.4f;
        v.markHeight = sculpt ? 5.05f : 4.1f;

        if (!font) font = UIKit.font ? UIKit.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");   // the game's own lettering, large enough to read
        GameObject t = new GameObject("Label");
        t.transform.SetParent(root.transform, false);
        t.transform.localPosition = Vector3.up * (sculpt ? 3.4f : 2.5f);
        v.label = t.AddComponent<TextMesh>();
        v.label.font = font;
        t.GetComponent<MeshRenderer>().material = font.material;
        v.label.text = name.ToUpper() + "\n<size=36>" + title + "</size>";
        v.label.richText = true;
        v.label.anchor = TextAnchor.MiddleCenter;
        v.label.alignment = TextAlignment.Center;
        v.label.fontSize = 48;
        v.label.characterSize = 0.05f;
        v.label.color = new Color(1f, 0.85f, 0.5f);
        return v;
    }

    void Update()
    {
        if (Camera.main) label.transform.rotation = Camera.main.transform.rotation;
        if (!player || Time.timeScale == 0f) return;

        if (Input.GetMouseButtonDown(0))
        {
            walkingHere = Interact && Interact.Clicked;
            if (walkingHere)
            {
                PlayerController pc = player.GetComponent<PlayerController>();
                if (pc) pc.MoveTo(transform.position + transform.forward * 1.6f);
            }
        }

        if (walkingHere)
        {
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            if (d.magnitude < 2.6f)
            {
                walkingHere = false;
                PlayerController pc = player.GetComponent<PlayerController>();
                if (pc) pc.Stop();
                OnTalk?.Invoke(this);
            }
        }
    }

    // "!": a side job to offer.  "?": a finished one to collect on.  Nothing: no news.
    public void SetMark(int state)
    {
        if (!Interact) return;
        Interact.SetMark(state == 1 ? "!" : state == 2 ? "?" : null, state == 2 ? new Color(0.5f, 1f, 0.55f) : new Color(1f, 0.82f, 0.3f), markHeight);
    }

    // Prices: what the vendor asks, and what they pay for your items.
    public static int BuyPrice(Item it)
    {
        float mult = it.rarity == Rarity.Common ? 1f : it.rarity == Rarity.Magic ? 2f : it.rarity == Rarity.Rare ? 4f : 10f;
        return Mathf.Max(10, Mathf.RoundToInt(it.itemPower * 0.8f * mult));
    }
}
