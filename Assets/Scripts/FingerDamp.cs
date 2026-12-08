using UnityEngine;

// The heroes' hands are sculpted in a relaxed, half-closed pose, and their finger bones rest in the clips' average grip.
// The clips still turn every finger joint to their own angle; this pulls each finger part of the way back to the sculpted
// pose after the animation, so a fist or a spread hand reads clearly without folding the sculpted fingers into the palm.
public class FingerDamp : MonoBehaviour
{
    [Range(0f, 1f)] public float follow = 0.65f;   // 1 = exactly as the clip, 0 = always the sculpted pose
    Transform[] bones;
    Quaternion[] rest;

    static readonly string[] Names = { "thumb_0", "index_0", "middle_0", "ring_0", "pinky_0" };

    void Awake()
    {
        var list = new System.Collections.Generic.List<Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (n.Contains("leaf")) continue;
            foreach (string k in Names) if (n.StartsWith(k)) { list.Add(t); break; }
        }
        bones = list.ToArray();
        rest = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++) rest[i] = bones[i].localRotation;
    }

    void LateUpdate()
    {
        for (int i = 0; i < bones.Length; i++)
            if (bones[i]) bones[i].localRotation = Quaternion.Slerp(rest[i], bones[i].localRotation, follow);
    }
}
