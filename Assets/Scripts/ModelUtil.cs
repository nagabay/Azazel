using UnityEngine;

// Helpers for placing imported FBX models: every model is wrapped in an empty holder,
// so we can scale, rotate and add colliders without fighting the FBX's own root transform.
public static class ModelUtil
{
    public static GameObject Spawn(GameObject prefab, string name, Transform parent = null)
    {
        GameObject holder = new GameObject(name);
        if (parent) holder.transform.SetParent(parent, false);
        GameObject model = Object.Instantiate(prefab, holder.transform, false);
        foreach (Collider c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        return holder;
    }

    public static Bounds GetBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    public static void FitHeight(GameObject go, float height)
    {
        Bounds b = GetBounds(go);
        if (b.size.y > 0.0001f) go.transform.localScale *= height / b.size.y;
    }

    public static void FitLength(GameObject go, float length)
    {
        Bounds b = GetBounds(go);
        float m = Mathf.Max(b.size.x, b.size.z);
        if (m > 0.0001f) go.transform.localScale *= length / m;
    }

    // Call while the holder still has identity rotation.
    public static void AddBoxCollider(GameObject holder)
    {
        Bounds b = GetBounds(holder);
        BoxCollider bc = holder.AddComponent<BoxCollider>();
        Vector3 s = holder.transform.lossyScale;
        bc.center = holder.transform.InverseTransformPoint(b.center);
        bc.size = new Vector3(b.size.x / Mathf.Abs(s.x), b.size.y / Mathf.Abs(s.y), b.size.z / Mathf.Abs(s.z));
    }

    // Moves the object so its visual center sits on target (x,z) and its lowest point on groundY.
    public static void PlaceOnGround(GameObject go, Vector3 target, float groundY)
    {
        Bounds b = GetBounds(go);
        go.transform.position += new Vector3(target.x - b.center.x, groundY - b.min.y, target.z - b.center.z);
    }

    public static void Tint(GameObject go, Color tint)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            foreach (Material m in r.materials)
                if (m.HasProperty("_Color") || m.HasProperty("_BaseColor"))
                    m.color *= tint;
    }

    public static void DisableAnimators(GameObject go)
    {
        foreach (Animator a in go.GetComponentsInChildren<Animator>()) a.enabled = false;
    }
}
