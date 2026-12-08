using System.IO;
using UnityEditor;
using UnityEngine;

// Development aid for the weapon-grip check: when GripTest/go.txt appears next to the Assets folder,
// Unity picks up changed files and presses Play by itself. Does nothing otherwise.
[InitializeOnLoad]
static class GripTestRunner
{
    static double next;

    static GripTestRunner() { EditorApplication.update += Tick; }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../GripTest"));
        string go = Path.Combine(dir, "go.txt"), refreshed = Path.Combine(dir, "refreshed.txt");
        if (!File.Exists(go)) return;
        if (!File.Exists(refreshed))
        {
            File.WriteAllText(refreshed, "1");
            AssetDatabase.Refresh();       // pick up new scripts and models; a compile may follow, then we come back here
            return;
        }
        File.Delete(go);
        File.Delete(refreshed);
        if (File.Exists(Path.Combine(dir, "done.txt"))) File.Delete(Path.Combine(dir, "done.txt"));
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Azazel/Run Grip Test")]
    static void Run()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../GripTest"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "go.txt"), "1");
    }
}
