using System.IO;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

// Development aid for the stage check. Does nothing unless a folder StageTest sits next to the Assets folder. In it:
//   refresh.txt  -> Unity picks up changed files (and compiles them)
//   play.txt     -> Unity presses Play (StageTest.cs then runs if request.txt is there)
//   stop.txt     -> Unity leaves Play
// compile.txt holds the result of the last compile, status.txt what the editor is doing right now.
[InitializeOnLoad]
static class StageTestRunner
{
    static double next;
    static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../StageTest"));

    static StageTestRunner()
    {
        EditorApplication.update += Tick;
        CompilationPipeline.compilationStarted += _ => Write("compile.txt", "STARTED " + System.DateTime.Now.ToString("HH:mm:ss") + "\n", false);
        CompilationPipeline.assemblyCompilationFinished += OnAssembly;
        CompilationPipeline.compilationFinished += _ => Write("compile.txt", "FINISHED " + System.DateTime.Now.ToString("HH:mm:ss") + "\n", true);
    }

    static void Write(string file, string text, bool append)
    {
        try
        {
            if (!Directory.Exists(Dir)) return;
            string path = Path.Combine(Dir, file);
            if (append) File.AppendAllText(path, text);
            else File.WriteAllText(path, text);
        }
        catch (System.Exception) { }
    }

    static void OnAssembly(string assembly, CompilerMessage[] messages)
    {
        int errors = 0;
        var sb = new System.Text.StringBuilder();
        foreach (CompilerMessage m in messages)
        {
            if (m.type != CompilerMessageType.Error) continue;
            errors++;
            sb.AppendLine("ERROR " + m.message);
        }
        sb.AppendLine("ASSEMBLY " + Path.GetFileName(assembly) + " errors " + errors);
        Write("compile.txt", sb.ToString(), true);
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 1.0;
        string dir = Dir;
        if (!Directory.Exists(dir)) return;

        string state = EditorApplication.isCompiling ? "compiling" : EditorApplication.isUpdating ? "importing"
            : EditorApplication.isPlaying ? "playing" : EditorApplication.isPlayingOrWillChangePlaymode ? "starting play" : "idle";
        Write("status.txt", state + (EditorUtility.scriptCompilationFailed ? " (compile errors)" : "") + " " + System.DateTime.Now.ToString("HH:mm:ss") + "\n", false);

        string refresh = Path.Combine(dir, "refresh.txt"), play = Path.Combine(dir, "play.txt"), stop = Path.Combine(dir, "stop.txt");
        if (File.Exists(stop))
        {
            File.Delete(stop);
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (File.Exists(refresh))
        {
            File.Delete(refresh);
            AssetDatabase.Refresh();
            return;
        }
        if (File.Exists(play))
        {
            File.Delete(play);
            if (EditorUtility.scriptCompilationFailed) { Write("status.txt", "play refused: compile errors\n", false); return; }
            EditorApplication.EnterPlaymode();
        }
    }
}
