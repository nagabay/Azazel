using UnityEngine;

public static class CharacterBuilder
{
    // Builds a character model (body + hair pieces attached to the head bone) under a
    // CharacterController root whose center is 1m above the feet. Returns the model holder.
    // feetBelowRoot: how far under the root the feet are. 1 for a CharacterController capsule (root at its
    // center); 0 for anything whose root already sits on the ground (shopkeepers, civilians, menu heroes).
    // Comic-book proportions: every figure in the world (heroes, enemies, townspeople) is drawn this much bigger than its true
    // size next to cars, doors and lamp posts, so faces, costumes and weapons can be read from the camera's height.
    // Only the drawing grows: the body the game moves and hits stays its real size. Menu figures are not affected.
    public static float WorldScale = 1.5f;

    public static bool FlipHair = true;   // the kit's hair pieces face the opposite way to the bodies

    public static GameObject Build(GameObject body, GameObject[] extras, Transform root, float height, float feetBelowRoot = 1f, bool inWorld = true)
    {
        if (inWorld) height *= WorldScale;
        GameObject holder = ModelUtil.Spawn(body, "Model", root);
        Transform bodyInstance = holder.transform.GetChild(0);
        GearParts.Default(holder.transform);   // a model with changeable clothes starts in its own
        Transform head = FindHead(bodyInstance);

        if (extras != null)
            foreach (GameObject extra in extras)
            {
                if (!extra) continue;
                GameObject piece = Object.Instantiate(extra, holder.transform, false);
                foreach (Collider c in piece.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                foreach (Animator a in piece.GetComponentsInChildren<Animator>()) a.enabled = false;
                if (head)
                {
                    if (FlipHair) piece.transform.RotateAround(head.position, Vector3.up, 180f);
                    piece.transform.SetParent(head, true);   // follow the head when animated
                }
            }

        // The Quaternius characters face -Z; turn them to face the direction of travel (+Z).
        holder.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        ModelUtil.FitHeight(holder, height);
        ModelUtil.PlaceOnGround(holder, root.position, root.position.y - feetBelowRoot);
        return holder;
    }

    static Transform FindHead(Transform t)
    {
        Transform neck = FindDeep(t, "neck_01");
        if (neck)
            foreach (Transform child in neck)
                if (child.name.ToLower() == "head") return child;
        return FindDeep(t, "head");
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name.ToLower() == name.ToLower()) return t;
        foreach (Transform child in t)
        {
            Transform r = FindDeep(child, name);
            if (r) return r;
        }
        return null;
    }
}
