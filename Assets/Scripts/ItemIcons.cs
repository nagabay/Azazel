using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A painted picture for every item (Resources/ItemIcons/<Name>.png, the name without spaces: "FireAxe", "HardHat").
// An item called "Brutal Fire Axe of the Gate" finds "FireAxe"; anything with no picture of its own shows the crate.
public static class ItemIcons
{
    static Dictionary<string, Texture2D> icons;

    static void Load()
    {
        icons = new Dictionary<string, Texture2D>();
        foreach (Texture2D t in Resources.LoadAll<Texture2D>("ItemIcons")) icons[t.name.ToLower()] = t;
    }

    static string Squash(string s) => s.ToLower().Replace(" ", "").Replace("-", "").Replace("'", "");

    public static Texture2D For(Item it)
    {
        if (it == null) return null;
        if (icons == null) Load();
        string n = Squash(it.name);
        Texture2D best = null;
        int bestLength = 0;
        foreach (var kv in icons)
            if (kv.Key.Length > bestLength && n.Contains(kv.Key)) { best = kv.Value; bestLength = kv.Key.Length; }
        if (best) return best;
        icons.TryGetValue("crate", out best);
        return best;
    }
}

// Drag an item out of its cell. A copy of its picture follows the mouse; where it is dropped decides what happens.
public class ItemDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public GameUI ui;
    public Item item;
    public Texture2D icon;
    public bool fromEquipped;
    public static ItemDrag Current;
    RectTransform ghost;

    public void OnBeginDrag(PointerEventData e)
    {
        Current = this;
        Canvas canvas = GetComponentInParent<Canvas>();
        GameObject g = new GameObject("Dragged Item", typeof(RectTransform));
        g.transform.SetParent(canvas.transform, false);
        ghost = g.GetComponent<RectTransform>();
        ghost.sizeDelta = new Vector2(96f, 96f);
        RawImage img = g.AddComponent<RawImage>();
        img.texture = icon;
        img.color = icon ? new Color(1f, 1f, 1f, 0.9f) : new Color(1f, 1f, 1f, 0.35f);
        img.raycastTarget = false;
        ghost.position = e.position;
    }

    public void OnDrag(PointerEventData e) { if (ghost) ghost.position = e.position; }

    public void OnEndDrag(PointerEventData e)
    {
        if (ghost) Destroy(ghost.gameObject);
        if (Current == this) Current = null;
    }

    void OnDisable() { if (ghost) Destroy(ghost.gameObject); }
}

// A cell that accepts a dragged item: a gear slot around the hero, or a place in the bag.
public class ItemDrop : MonoBehaviour, IDropHandler
{
    public GameUI ui;
    public bool gearSlot;
    public ItemSlot slot;

    public void OnDrop(PointerEventData e)
    {
        ItemDrag d = ItemDrag.Current;
        if (!d || d.item == null || !ui) return;
        ui.DropItem(d.item, d.fromEquipped, gearSlot, slot);
    }
}

// Drag across the hero's picture to turn the hero around.
public class DragRotate : MonoBehaviour, IDragHandler
{
    public HeroShowcase showcase;
    public int index;
    public void OnDrag(PointerEventData e) { if (showcase) showcase.Turn(index, -e.delta.x * 0.6f); }
}

// A very slow push-in and drift on a still picture, so a painted background feels alive.
public class SlowZoom : MonoBehaviour
{
    public float amount = 0.06f, period = 26f;
    RectTransform rt;
    void Awake() => rt = GetComponent<RectTransform>();
    void Update()
    {
        float t = Time.unscaledTime / period * Mathf.PI * 2f;
        rt.localScale = Vector3.one * (1.04f + amount * 0.5f * (1f + Mathf.Sin(t)));
        rt.anchoredPosition = new Vector2(Mathf.Sin(t * 0.7f) * 14f, Mathf.Cos(t * 0.5f) * 8f);
    }
}
