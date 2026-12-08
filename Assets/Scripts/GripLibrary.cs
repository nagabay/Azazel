using System.IO;
using UnityEngine;

// How each hero's hand holds things. The hands are rigid, so one fixed "grip" frame inside the hand is all a weapon needs:
// the weapon is parented to that frame and then sits right in every pose of every animation.
// All values are in the RIGHT hand bone's own space; the left hand is the mirror image.
[System.Serializable]
public class HandGrip
{
    public string hero;                        // the model file name: Brute, Veteran, Doctor, Siren
    public Vector3 pos;                        // middle of the closed fist: where a handle passes through
    public Vector3 fwd = Vector3.up;           // the way a gun's barrel points
    public Vector3 up = Vector3.forward;       // the thumb side: a gun's top, a hammer's head
    public float scale = 1f;                   // weapons are drawn this much bigger, to fit the hero's stylized hands
    public Vector3 backPos;                    // the back of the hand, where the Doctor's gauntlet sits
    public Vector3 backUp = Vector3.left;
    public float backScale = 1f;
}

[System.Serializable]
public class GunGrip
{
    public string model;
    public float handleY, handleZ;             // the pistol grip, in meters from the middle of the gun (Z along the barrel, Y up)
    public bool flipYaw, flipRoll;             // corrections for models that load back to front or upside down
}

[System.Serializable]
public class GripFile
{
    public HandGrip[] hands;
    public GunGrip[] guns;
    public float meleeGrip = 0.13f;             // a hammer is held this far above the bottom of its handle (meters)
    public float meleeYaw = 90f;
    // A shield is strapped along the forearm, facing out from the back of the left hand (values in the left fist's own frame).
    public Vector3 offhandPos = new Vector3(-0.07f, 0f, -0.18f);
    public Vector3 offhandFwd = Vector3.left;
    public Vector3 offhandUp = Vector3.forward;
}

public static class GripLibrary
{
    static GripFile data;
    static GripFile Data { get { if (data == null) Load(); return data; } }

    public static void Reload() => data = null;

    static void Load()
    {
        data = Defaults();
#if UNITY_EDITOR
        // Tuning aid: a GripTuning.json next to the Assets folder overrides the built-in values.
        string p = Path.Combine(Application.dataPath, "../GripTuning.json");
        if (File.Exists(p))
        {
            try { JsonUtility.FromJsonOverwrite(File.ReadAllText(p), data); Debug.Log("[Azazel] Grip values read from GripTuning.json"); }
            catch (System.Exception e) { Debug.LogWarning("[Azazel] GripTuning.json could not be read: " + e.Message); }
        }
#endif
    }

    static readonly string[] StyleModel = { "Brute", "Veteran", "Doctor", "Siren" };

    public static HandGrip For(int style)
    {
        string name = style >= 0 && style < StyleModel.Length ? StyleModel[style] : "";
        foreach (HandGrip g in Data.hands) if (g.hero == name) return g;
        return Data.hands[0];
    }

    public static GunGrip Gun(string model)
    {
        foreach (GunGrip g in Data.guns) if (g.model == model) return g;
        return new GunGrip { model = model };
    }

    public static float MeleeGrip => Data.meleeGrip;
    public static float MeleeYaw => Data.meleeYaw;
    public static Vector3 OffhandPos => Data.offhandPos;
    public static Quaternion OffhandRotation => Quaternion.LookRotation(Data.offhandFwd, Data.offhandUp);

    static GripFile Defaults() => new GripFile
    {
        hands = new[]
        {
            // Measured on the models rebuilt on their original arms-down stance (hand bones follow the forearm).
            new HandGrip { hero = "Brute", pos = new Vector3(-0.023f, 0.022f, -0.023f), fwd = new Vector3(0.153f, 0.956f, -0.252f), up = new Vector3(-0.171f, 0.277f, 0.946f), scale = 1.5f, backPos = new Vector3(-0.227f, 0.011f, -0.056f), backUp = new Vector3(-0.973f, 0.102f, -0.206f), backScale = 1f },
            new HandGrip { hero = "Veteran", pos = new Vector3(0.034f, 0.006f, 0.008f), fwd = new Vector3(0.153f, 0.956f, -0.252f), up = new Vector3(-0.171f, 0.277f, 0.946f), scale = 1.2f, backPos = new Vector3(-0.076f, -0.004f, -0.009f), backUp = new Vector3(-0.973f, 0.102f, -0.206f), backScale = 1f },
            new HandGrip { hero = "Doctor", pos = new Vector3(-0.003f, 0.029f, -0.015f), fwd = new Vector3(0.136f, 0.969f, -0.205f), up = new Vector3(-0.150f, 0.225f, 0.963f), scale = 1f, backPos = new Vector3(-0.101f, -0.010f, -0.021f), backUp = new Vector3(-0.979f, 0.100f, -0.176f), backScale = 0.7f },
            new HandGrip { hero = "Siren", pos = new Vector3(0.006f, 0.054f, -0.001f), fwd = new Vector3(0.152f, 0.987f, -0.058f), up = new Vector3(-0.053f, 0.067f, 0.996f), scale = 1.00f, backPos = new Vector3(-0.054f, 0.053f, -0.004f), backUp = new Vector3(-0.987f, 0.148f, -0.062f), backScale = 0.80f },
        },
        guns = new[]
        {
            new GunGrip { model = "Pistol", handleY = -0.03f, handleZ = -0.08f },
            new GunGrip { model = "Revolver", handleY = -0.03f, handleZ = -0.125f },
            new GunGrip { model = "P90", handleY = -0.035f, handleZ = -0.04f },
            new GunGrip { model = "Rifle", handleY = -0.015f, handleZ = -0.23f },
            new GunGrip { model = "Shotgun", handleY = 0.01f, handleZ = -0.18f },
            new GunGrip { model = "SniperRifle", handleY = -0.045f, handleZ = -0.31f },
        },
    };
}
