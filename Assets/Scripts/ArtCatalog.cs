using System.Collections.Generic;
using UnityEngine;

// The list of art the game loads by file path: models, their painted textures, animation clips.
// In the editor the game reads these straight from Assets/ART. A built game has no Assets folder, so the build step
// (Editor/WindowsBuild.cs) writes this list to Resources/ArtCatalog.asset and the built game reads from it.
public class ArtCatalog : ScriptableObject
{
    [System.Serializable] public class ModelEntry { public string path; public GameObject model; }
    [System.Serializable] public class TextureEntry { public string path; public Texture2D texture; }
    [System.Serializable] public class ClipEntry { public string path; public AnimationClip[] clips; }
    [System.Serializable] public class FolderEntry { public string folder; public GameObject[] models; }

    // Folders whose models the game loads one by one, by name.
    public static readonly string[] ModelFolders =
    {
        "Assets/ART/Heroes", "Assets/ART/Enemies", "Assets/ART/Weapons", "Assets/ART/Guns", "Assets/ART/Landmarks",
        "Assets/ART/Vehicles", "Assets/ART/Props", "Assets/ART/NPCs", "Assets/ART/HeroAnims", "Assets/ART/humans/Base Characters/Unity",
        "Assets/ART/humans/Hairstyles/Origin at 0/FBX (Unity)", "Assets/ART/Cult", "Assets/ART/Townsfolk", "Assets/ART/Story",
    };
    // Single files outside those folders.
    public static readonly string[] ModelFiles =
    {
        "Assets/ART/Animation Library/Unity/UAL1_Standard.fbx",
        "Assets/ART/Universal Animation Library 2[Standard]/Unity/UAL2_Standard.fbx",
    };
    // Folders the game loads whole. Kept in the editor's own order, so every stage places the same buildings and cars.
    public static readonly string[] WholeFolders = { "Assets/ART/buildings", "Assets/ART/cars" };

    public List<ModelEntry> models = new List<ModelEntry>();
    public List<TextureEntry> textures = new List<TextureEntry>();
    public List<ClipEntry> clips = new List<ClipEntry>();
    public List<FolderEntry> folders = new List<FolderEntry>();
    // Keeps the Standard shader's glow and see-through versions in the build: the game switches them on while running,
    // and a build only carries the versions some stored material uses.
    public Material[] shaderVariants = new Material[0];

    // True when the game must read from the catalog: always in a built game. In the editor only while a file
    // Builds/use_catalog.txt sits next to the Assets folder (a way to check the catalog without making a build).
    public static bool Active
    {
        get
        {
#if UNITY_EDITOR
            return System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "../Builds/use_catalog.txt"));
#else
            return true;
#endif
        }
    }

    static ArtCatalog instance;
    static ArtCatalog Instance
    {
        get
        {
            if (!instance)
            {
                instance = Resources.Load<ArtCatalog>("ArtCatalog");
                if (!instance)
                {
                    Debug.LogError("[Azazel] Resources/ArtCatalog.asset is missing: no models can be loaded. Build the game with Azazel > Build Windows Game.");
                    instance = CreateInstance<ArtCatalog>();
                }
            }
            return instance;
        }
    }

    public static GameObject Model(string path)
    {
        foreach (ModelEntry e in Instance.models) if (e.path == path) return e.model;
        return null;
    }

    public static Texture2D Texture(string path)
    {
        foreach (TextureEntry e in Instance.textures) if (e.path == path) return e.texture;
        return null;
    }

    public static AnimationClip[] Clips(string path)
    {
        foreach (ClipEntry e in Instance.clips) if (e.path == path) return e.clips;
        return new AnimationClip[0];
    }

    public static GameObject[] Folder(string folder)
    {
        foreach (FolderEntry e in Instance.folders) if (e.folder == folder) return e.models;
        return new GameObject[0];
    }
}
