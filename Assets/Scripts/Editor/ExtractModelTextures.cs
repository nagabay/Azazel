#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// Menu: Azazel > Extract Model Textures.
// The hero, enemy and weapon models carry their textures inside the FBX file. Unity normally shows them as they are.
// If a model ever shows up grey, run this once: it writes each model's textures into a folder next to it and reconnects them.
public static class ExtractModelTextures
{
    [MenuItem("Azazel/Extract Model Textures")]
    static void Run()
    {
        int done = 0;
        foreach (string folder in new[] { "Assets/ART/Heroes", "Assets/ART/Enemies", "Assets/ART/Weapons" })
        {
            if (!AssetDatabase.IsValidFolder(folder)) continue;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                if (!AssetDatabase.IsValidFolder(folder + "/Textures")) AssetDatabase.CreateFolder(folder, "Textures");
                string dir = folder + "/Textures/" + name;      // one folder per model: the embedded textures all share the same file names
                if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(folder + "/Textures", name);
                if (imp.ExtractTextures(dir)) done++;
                imp.SaveAndReimport();
            }
        }
        AssetDatabase.Refresh();
        Debug.Log($"[Azazel] Extracted textures for {done} models.");
    }
}
#endif
