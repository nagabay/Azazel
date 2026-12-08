using UnityEngine;

public partial class GameBootstrap
{
    // A bare hero model standing at a point, with no controls: used by the weapon-grip check (GripTest).
    public GameObject BuildPoseDummy(HeroDef h, Vector3 at)
    {
        GameObject body = HeroModel(h);
        if (!body) return null;
        GameObject root = new GameObject("Dummy " + h.name);
        root.transform.position = at;
        CharacterBuilder.Build(body, null, root.transform, h.height, 0f, false);
        return root;
    }
}
