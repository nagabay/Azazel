using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Loads every clip from the Universal Animation Library FBX, keyed by short name ("Idle_Loop", "Sword_Attack"...).
public static class AnimLibrary
{
    static Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();

    public static bool Loaded => clips.Count > 0;
    public static IEnumerable<string> Names { get { var all = new SortedSet<string>(clips.Keys); all.UnionWith(sculpt.Keys); return all; } }

    public static void Load(string path)
    {
        clips = new Dictionary<string, AnimationClip>();
        sculpt = new Dictionary<string, AnimationClip>();
        // The second library first, so a clip that exists in both keeps the first library's version.
        Add(SecondLibraryFile, clips);
        Add(SecondSculptFile, sculpt);
        Add(path, clips);
        Add(HeroPosesFile, sculpt);
        Debug.Log($"[Azazel] Loaded {clips.Count} animation clips. Idle/pose clips: " +
                  string.Join(", ", new List<string>(clips.Keys).FindAll(k => k.Contains("Idle"))));
    }

    // The sculpted models (heroes, enemies, bosses) use the library's skeleton with every joint moved to fit their own body,
    // bound in the relaxed arms-down stance they were sculpted in. This file holds the library's clips for them, with the
    // joint-position tracks removed on import (Editor/RigClipImport.cs) so each body keeps its own proportions, plus the game's
    // own poses: the Doctor's stance, the Siren's two pistols, the Veteran's rifle hold.
    public const string HeroPosesFile = "Assets/ART/HeroAnims/HeroPoses.fbx";
    // Universal Animation Library 2 (sword swings, zombie movement, throwing, drinking...). It is built on the same skeleton.
    // HeroPoses2.fbx is a copy of it for the sculpted models: every clip file in this folder loses its joint-position tracks on import.
    public const string SculptClipsFolder = "Assets/ART/HeroAnims/";
    public const string SecondSculptFile = "Assets/ART/HeroAnims/HeroPoses2.fbx";
    public const string SecondLibraryFile = "Assets/ART/Universal Animation Library 2[Standard]/Unity/UAL2_Standard.fbx";

    // The first of these names the library has: new clips are asked for with the old one as the fallback.
    public static string First(params string[] names)
    {
        foreach (string n in names) if (Get(n)) return n;
        return names[names.Length - 1];
    }
    static Dictionary<string, AnimationClip> sculpt = new Dictionary<string, AnimationClip>();

    static void Add(string path, Dictionary<string, AnimationClip> into)
    {
        Object[] all = new Object[0];
        if (ArtCatalog.Active) all = ArtCatalog.Clips(path);
#if UNITY_EDITOR
        else all = AssetDatabase.LoadAllAssetsAtPath(path);
#endif
        foreach (Object o in all)
        {
            if (!(o is AnimationClip c) || c.name.StartsWith("__preview__")) continue;
            string key = c.name;
            int bar = key.LastIndexOf('|');
            if (bar >= 0) key = key.Substring(bar + 1);
            into[key] = c;
        }
    }

    // sculptRig: the character uses the sculpted models' skeleton, so it gets the clips made for it.
    public static AnimationClip Get(string key, bool sculptRig = false)
    {
        if (key == null) return null;
        AnimationClip c;
        if (sculptRig && sculpt.TryGetValue(key, out c)) return c;
        if (clips.TryGetValue(key, out c)) return c;
        return sculpt.TryGetValue(key, out c) ? c : null;
    }

    // The sculpted models carry a marker joint named "rig_a" in their skeleton. The cult members and the townsfolk (ART/Cult,
    // ART/Townsfolk) are built on the same skeleton fitted to their own bodies, so they need the same clips: the plain library
    // clips carry joint-position tracks that pull every joint back to the mannequin's proportions and crumple these bodies.
    public static bool IsSculptRig(Transform model) => FindDeep(model, "rig_a") || IsPaintedNpc(model);

    static bool IsPaintedNpc(Transform model)
    {
        foreach (Transform c in model)
            if (c.name.StartsWith("Cult_") || c.name.StartsWith("Civ_") || c.name.StartsWith("NPC_") || c.name.StartsWith("Boss_")) return true;
        return false;
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name.ToLower() == name) return t;
        foreach (Transform c in t) { Transform r = FindDeep(c, name); if (r) return r; }
        return null;
    }
}
