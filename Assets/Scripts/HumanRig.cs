using System.Collections.Generic;
using UnityEngine;

// Fits the shared animations to one body. Every sculpted character has the same joints as the animation library but its own
// proportions; this describes the character to Unity as a human figure (which joint is the hip, the knee, the wrist...),
// so a clip is no longer copied joint angle by joint angle: the stride follows the length of the legs, the feet hold the
// ground and the hands end up where the clip meant them to be.
public static class HumanRig
{
    public static float TestSpacing = -1f;   // the pose test tries values with this

    static readonly string[] Map =
    {
        "Hips", "pelvis", "Spine", "spine_01", "Chest", "spine_02", "UpperChest", "spine_03", "Neck", "neck_01", "Head", "head",
        "LeftShoulder", "clavicle_l", "LeftUpperArm", "upperarm_l", "LeftLowerArm", "lowerarm_l", "LeftHand", "hand_l",
        "RightShoulder", "clavicle_r", "RightUpperArm", "upperarm_r", "RightLowerArm", "lowerarm_r", "RightHand", "hand_r",
        "LeftUpperLeg", "thigh_l", "LeftLowerLeg", "calf_l", "LeftFoot", "foot_l", "LeftToes", "ball_l",
        "RightUpperLeg", "thigh_r", "RightLowerLeg", "calf_r", "RightFoot", "foot_r", "RightToes", "ball_r",
        "Left Thumb Proximal", "thumb_01_l", "Left Thumb Intermediate", "thumb_02_l", "Left Thumb Distal", "thumb_03_l",
        "Left Index Proximal", "index_01_l", "Left Index Intermediate", "index_02_l", "Left Index Distal", "index_03_l",
        "Left Middle Proximal", "middle_01_l", "Left Middle Intermediate", "middle_02_l", "Left Middle Distal", "middle_03_l",
        "Left Ring Proximal", "ring_01_l", "Left Ring Intermediate", "ring_02_l", "Left Ring Distal", "ring_03_l",
        "Left Little Proximal", "pinky_01_l", "Left Little Intermediate", "pinky_02_l", "Left Little Distal", "pinky_03_l",
        "Right Thumb Proximal", "thumb_01_r", "Right Thumb Intermediate", "thumb_02_r", "Right Thumb Distal", "thumb_03_r",
        "Right Index Proximal", "index_01_r", "Right Index Intermediate", "index_02_r", "Right Index Distal", "index_03_r",
        "Right Middle Proximal", "middle_01_r", "Right Middle Intermediate", "middle_02_r", "Right Middle Distal", "middle_03_r",
        "Right Ring Proximal", "ring_01_r", "Right Ring Intermediate", "ring_02_r", "Right Ring Distal", "ring_03_r",
        "Right Little Proximal", "pinky_01_r", "Right Little Intermediate", "pinky_02_r", "Right Little Distal", "pinky_03_r",
    };

    // model: the object that carries the Animator (the imported model's own root). Returns null when the body is not a human figure.
    public static Avatar Build(GameObject model, out string report, bool fingers = false, bool shoulders = false)
    {
        Transform[] all = model.GetComponentsInChildren<Transform>(true);
        var byName = new Dictionary<string, Transform>();
        var count = new Dictionary<string, int>();
        foreach (Transform t in all)
        {
            string k = t.name.ToLower();
            if (!byName.ContainsKey(k)) byName[k] = t;
            count.TryGetValue(t.name, out int c); count[t.name] = c + 1;
        }
        Transform J(string n) => byName.TryGetValue(n, out Transform t) ? t : null;

        var keep = new Quaternion[all.Length];
        for (int i = 0; i < all.Length; i++) keep[i] = all[i].localRotation;

        // The reference stance Unity measures a human figure in: arms straight out to the sides, legs straight down.
        Transform ul = J("upperarm_l"), ur = J("upperarm_r");
        if (!ul || !ur || !J("pelvis")) { report = "not a human skeleton"; return null; }
        // Left and right are read off the hips: shoulders can be lopsided (the Doctor carries a machine on one).
        Transform tl = J("thigh_l"), tr = J("thigh_r");
        Vector3 left = tl && tr ? tl.position - tr.position : ul.position - ur.position; left.y = 0f; left.Normalize();
        Vector3 fwd = Vector3.Cross(-left, Vector3.up).normalized;
        foreach (string s in new[] { "_l", "_r" })
        {
            Vector3 side = s == "_l" ? left : -left;
            Aim(J("upperarm" + s), J("lowerarm" + s), side);
            Aim(J("lowerarm" + s), J("hand" + s), side);
            Aim(J("hand" + s), J("middle_01" + s), side);
            foreach (string f in new[] { "index", "middle", "ring", "pinky" })
            {
                Aim(J(f + "_01" + s), J(f + "_02" + s), side);
                Aim(J(f + "_02" + s), J(f + "_03" + s), side);
            }
            Vector3 thumb = (side + fwd).normalized;
            Aim(J("thumb_01" + s), J("thumb_02" + s), thumb);
            Aim(J("thumb_02" + s), J("thumb_03" + s), thumb);
            Aim(J("thigh" + s), J("calf" + s), Vector3.down);
            Aim(J("calf" + s), J("foot" + s), Vector3.down);
        }

        // Unity reads a human figure as facing "forward" inside its own model. The sculpts face the other way in theirs, which
        // turned them round and mirrored every limb (arms up for arms down). So the figure is described turned to face
        // forward: only the top of its skeleton is described differently, the real model is not touched.
        Vector3 localFwd = model.transform.InverseTransformDirection(fwd); localFwd.y = 0f;
        Quaternion turn = localFwd.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation(localFwd.normalized, Vector3.forward) : Quaternion.identity;
        // Models face straight along one of their axes: the small skew of an uneven body is not a turn.
        float yaw = Mathf.Round(Vector3.SignedAngle(localFwd.normalized, Vector3.forward, Vector3.up) / 90f) * 90f;
        turn = Quaternion.AngleAxis(yaw, Vector3.up);
        Transform top = J("pelvis");
        while (top.parent && top.parent != model.transform) top = top.parent;

        string check = "";
        foreach (string sd in new[] { "_l", "_r" })
        {
            Transform ua = J("upperarm" + sd), la = J("lowerarm" + sd), ha = J("hand" + sd), cl = J("clavicle" + sd);
            Vector3 side = sd == "_l" ? left : -left;
            if (ua && la && ha) check += $" arm{sd} {Vector3.Angle(la.position - ua.position, side):0}/{Vector3.Angle(ha.position - la.position, side):0} parent {ua.parent.name}>{la.parent.name}>{ha.parent.name}" + (cl ? $" clav {Vector3.Angle(ua.position - cl.position, side):0}" : "");
        }

        // How far apart the feet must stay. The clips were made on a slim figure whose feet pass close to each other; a body
        // with heavy thighs needs room between them or the legs run through one another.
        float spacing = TestSpacing >= 0f ? TestSpacing : 0f;
        Transform tl2 = J("thigh_l"), tr2 = J("thigh_r"), fl2 = J("foot_l");
        if (tl2 && tr2 && fl2) check += $" hips {(tl2.position - tr2.position).magnitude / Mathf.Max(0.01f, (tl2.position - fl2.position).magnitude):0.00}";

        var skeleton = new List<SkeletonBone>();
        foreach (Transform t in all)
        {
            if (count[t.name] > 1 && t != byName[t.name.ToLower()]) continue;
            bool isTop = t == top && t != model.transform;
            skeleton.Add(new SkeletonBone { name = t.name, position = isTop ? turn * t.localPosition : t.localPosition,
                rotation = isTop ? turn * t.localRotation : t.localRotation, scale = t.localScale });
        }
        var human = new List<HumanBone>();
        int missing = 0;
        for (int i = 0; i < Map.Length; i += 2)
        {
            // Fingers are left out: the sculpted hands are modelled half closed, with the fingers partly grown together, and a
            // clip's finger motion on top of that crumples them. They keep their sculpted shape; HandPose closes them on a grip.
            if (!fingers && (Map[i].StartsWith("Left ") || Map[i].StartsWith("Right "))) continue;
            if (!shoulders && Map[i].EndsWith("Shoulder")) continue;
            Transform t = J(Map[i + 1]);
            if (!t) { missing++; continue; }
            HumanBone hb = new HumanBone { humanName = Map[i], boneName = t.name };
            hb.limit.useDefaultValues = true;
            human.Add(hb);
        }
        HumanDescription d = new HumanDescription
        {
            human = human.ToArray(), skeleton = skeleton.ToArray(),
            upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
            armStretch = 0.05f, legStretch = 0.05f, feetSpacing = spacing, hasTranslationDoF = false
        };
        Avatar a = AvatarBuilder.BuildHumanAvatar(model, d);
        for (int i = 0; i < all.Length; i++) all[i].localRotation = keep[i];
        report = $"facing {localFwd.normalized.ToString("F2")} top {top.name} joints {human.Count} missing {missing} valid {(a ? a.isValid : false)} human {(a ? a.isHuman : false)}{check}";
        if (!a || !a.isValid || !a.isHuman) return null;
        a.name = model.name + " human";
        return a;
    }

    static void Aim(Transform joint, Transform child, Vector3 dir)
    {
        if (!joint || !child) return;
        Vector3 now = child.position - joint.position;
        if (now.sqrMagnitude < 1e-10f) return;
        joint.rotation = Quaternion.FromToRotation(now, dir) * joint.rotation;
    }
}
