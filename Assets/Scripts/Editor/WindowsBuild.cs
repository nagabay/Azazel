using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Makes the Windows game: menu Azazel > Build Windows Game. The result is Builds/Windows/Azazel/Azazel.exe (next to the
// Assets folder); the whole Azazel folder is what gets sent to a player.
// Steps: save the open scene, write the art catalog the built game loads its models from (see ArtCatalog.cs), build.
// It can also be started without the menu, by putting a file in the Builds folder:
//   build.txt   -> the full build          catalog.txt -> only rewrite the art catalog
// build_log.txt there says how it went.
[InitializeOnLoad]
public static class WindowsBuild
{
    const string CatalogPath = "Assets/Resources/ArtCatalog.asset";
    const string NewScenePath = "Assets/Scenes/Main.unity";
    const string ExePath = "Builds/Windows/Azazel/Azazel.exe";

    static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds"));
    static double next;

    static WindowsBuild() { EditorApplication.update += Tick; }

    static void Log(string line)
    {
        Debug.Log("[Azazel build] " + line);
        try { Directory.CreateDirectory(Dir); File.AppendAllText(Path.Combine(Dir, "build_log.txt"), System.DateTime.Now.ToString("HH:mm:ss") + " " + line + "\n"); }
        catch (System.Exception) { }
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 1.0;
        string build = Path.Combine(Dir, "build.txt"), catalog = Path.Combine(Dir, "catalog.txt");
        string buildMac = Path.Combine(Dir, "build_mac.txt"), buildAll = Path.Combine(Dir, "build_all.txt"), buildDemo = Path.Combine(Dir, "build_demo.txt");
        bool wantMac = File.Exists(buildMac), wantAll = File.Exists(buildAll), wantDemo = File.Exists(buildDemo);
        bool wantBuild = File.Exists(build), wantCatalog = File.Exists(catalog);
        if (!wantBuild && !wantCatalog && !wantMac && !wantAll && !wantDemo) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (wantCatalog)
        {
            File.Delete(catalog);
            try { RebuildCatalog(); }
            catch (System.Exception e) { Log("FAILED: " + e); }
            return;
        }
        if (wantAll) { File.Delete(buildAll); BuildAll(); return; }
        if (wantDemo) { File.Delete(buildDemo); BuildDemoZip(); return; }
        if (wantMac) { File.Delete(buildMac); BuildMac(); return; }
        File.Delete(build);
        Build();
    }

    [MenuItem("Azazel/Build Windows Game")]
    public static void Build() => BuildFor(BuildTarget.StandaloneWindows64, ExePath);

    // The Mac game: Builds/Mac/Azazel.app, for Intel and Apple-chip Macs alike. Also started by a file Builds/build_mac.txt.
    const string MacPath = "Builds/Mac/Azazel.app";
    [MenuItem("Azazel/Build Mac Game")]
    public static void BuildMac()
    {
        UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
        BuildFor(BuildTarget.StandaloneOSX, MacPath);
    }

    // All three in one go (Builds/build_all.txt): the Windows demo (stages 1-2, AZAZEL_DEMO), the full Windows game, the full Mac game.
    const string DemoPath = "Builds/Windows-Demo/Azazel/Azazel.exe";
    [MenuItem("Azazel/Build All (Windows demo, Windows, Mac)")]
    public static void BuildAll()
    {
        try { File.WriteAllText(Path.Combine(Dir, "build_log.txt"), ""); } catch (System.Exception) { }
        BuildTarget original = EditorUserBuildSettings.activeBuildTarget;
        BuildFor(BuildTarget.StandaloneWindows64, DemoPath, true, false, false);
        BuildFor(BuildTarget.StandaloneWindows64, ExePath, false, false, false);
        UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
        BuildFor(BuildTarget.StandaloneOSX, MacPath, false, false, false);
        if (EditorUserBuildSettings.activeBuildTarget != original)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(original), original);
        Log("ALL DONE");
    }

    // The Windows demo alone, then zipped next to it for itch.io and testers (Builds/build_demo.txt):
    // Builds/Azazel-Windows-Demo-<date>.zip, holding the Azazel folder.
    [MenuItem("Azazel/Build Windows Demo + Zip")]
    public static void BuildDemoZip()
    {
        BuildTarget original = EditorUserBuildSettings.activeBuildTarget;
        BuildFor(BuildTarget.StandaloneWindows64, DemoPath, true, true, false);
        try
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(Application.dataPath, "..", DemoPath)));
            if (File.Exists(Path.Combine(folder, "Azazel.exe")))
            {
                string zip = Path.Combine(Dir, "Azazel-Windows-Demo-" + System.DateTime.Now.ToString("dd-MM-HHmm") + ".zip");
                Log("zipping...");
                System.IO.Compression.ZipFile.CreateFromDirectory(folder, zip, System.IO.Compression.CompressionLevel.Optimal, true);
                Log($"ZIP {zip} | {new FileInfo(zip).Length / (1024 * 1024)} MB");
            }
            else Log("ZIP skipped: no exe");
        }
        catch (System.Exception e) { Log("ZIP FAILED: " + e.Message); }
        if (EditorUserBuildSettings.activeBuildTarget != original)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(original), original);
        Log("DEMO DONE");
    }

    static void BuildFor(BuildTarget target, string ExePath, bool demo = false, bool clearLog = true, bool restoreTarget = true)
    {
        if (clearLog) try { File.WriteAllText(Path.Combine(Dir, "build_log.txt"), ""); } catch (System.Exception) { }
        Log("STARTED " + target + (demo ? " DEMO" : ""));
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Log("FAILED: stop Play first."); return; }
        if (EditorUtility.scriptCompilationFailed) { Log("FAILED: the scripts have compile errors."); return; }
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
        {
            Log("FAILED: build support for " + target + " is not installed for this Unity version (Unity Hub > Installs > Add modules).");
            return;
        }

        string product = PlayerSettings.productName, company = PlayerSettings.companyName;
        BuildTarget before = EditorUserBuildSettings.activeBuildTarget;
        try
        {
            string scene = SaveScene();
            Log("scene saved: " + scene);
            RebuildCatalog();
            KeepFog();

            // The player's name for the game: window title and save folder. Only for the build; the project keeps its own.
            PlayerSettings.productName = demo ? "Azazel - Lord of Evil Demo" : "Azazel - Lord of Evil";
            PlayerSettings.companyName = "WonderGames";

            string exe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ExePath));
            string folder = Path.GetDirectoryName(exe);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = exe,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
                extraScriptingDefines = demo ? new[] { "AZAZEL_DEMO" } : null,
            });
            foreach (BuildStep step in report.steps)
                foreach (BuildStepMessage m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception) Log("ERROR " + m.content);
            BuildSummary s = report.summary;
            Log($"RESULT {s.result} | errors {s.totalErrors} | warnings {s.totalWarnings} | size {s.totalSize / (1024 * 1024)} MB | time {s.totalTime.TotalSeconds:0} s | {ExePath}");
        }
        catch (System.Exception e) { Log("FAILED: " + e); }
        finally
        {
            PlayerSettings.productName = product;
            PlayerSettings.companyName = company;
            AssetDatabase.SaveAssets();
            if (restoreTarget && EditorUserBuildSettings.activeBuildTarget != before)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(before), before);
            Log("DONE");
        }
    }

    // The game builds its whole world in code, so the scene only carries what the editor's scene had when Play was pressed.
    static string SaveScene()
    {
        Scene s = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(s.path))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!EditorSceneManager.SaveScene(s, NewScenePath)) throw new System.Exception("the scene could not be saved to " + NewScenePath);
        }
        else if (!EditorSceneManager.SaveScene(s)) throw new System.Exception("the scene could not be saved: " + s.path);
        string path = SceneManager.GetActiveScene().path;
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
        return path;
    }

    // A build drops the fog code from every shader unless a saved scene has fog on. The game turns fog on while running.
    static void KeepFog()
    {
        var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        gs.FindProperty("m_FogStripping").intValue = 1;   // custom: keep the kinds listed below
        gs.FindProperty("m_FogKeepLinear").boolValue = true;
        gs.FindProperty("m_FogKeepExp").boolValue = true;
        gs.FindProperty("m_FogKeepExp2").boolValue = true;
        gs.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Azazel/Rewrite Art Catalog")]
    public static void RebuildCatalog()
    {
        AssetDatabase.DeleteAsset(CatalogPath);
        ArtCatalog cat = ScriptableObject.CreateInstance<ArtCatalog>();

        var paths = new List<string>();
        foreach (string folder in ArtCatalog.ModelFolders)
        {
            if (!AssetDatabase.IsValidFolder(folder)) continue;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!paths.Contains(p)) paths.Add(p);
            }
        }
        foreach (string file in ArtCatalog.ModelFiles) if (!paths.Contains(file)) paths.Add(file);

        foreach (string path in paths)
        {
            GameObject g = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!g) continue;
            cat.models.Add(new ArtCatalog.ModelEntry { path = path, model = g });
            if (path.EndsWith(".fbx"))
            {
                string texPath = path.Substring(0, path.Length - 4) + "_tex.png";
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (tex) cat.textures.Add(new ArtCatalog.TextureEntry { path = texPath, texture = tex });
                string tex2Path = path.Substring(0, path.Length - 4) + "_tex2.png";   // a second picture: gear painted onto the sculpt (GearParts)
                Texture2D tex2 = AssetDatabase.LoadAssetAtPath<Texture2D>(tex2Path);
                if (tex2) cat.textures.Add(new ArtCatalog.TextureEntry { path = tex2Path, texture = tex2 });
            }
            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            if (clips.Length > 0) cat.clips.Add(new ArtCatalog.ClipEntry { path = path, clips = clips });
        }

        foreach (string folder in ArtCatalog.WholeFolders)
        {
            var list = new List<GameObject>();
            if (AssetDatabase.IsValidFolder(folder))
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
                {
                    GameObject g = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    if (g) list.Add(g);
                }
            cat.folders.Add(new ArtCatalog.FolderEntry { folder = folder, models = list.ToArray() });
        }

        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        AssetDatabase.CreateAsset(cat, CatalogPath);
        cat.shaderVariants = StandardVariants(cat);
        EditorUtility.SetDirty(cat);
        AssetDatabase.SaveAssets();
        Log($"catalog written: {cat.models.Count} models, {cat.textures.Count} painted textures, {cat.clips.Sum(c => c.clips.Length)} animation clips, " +
            string.Join(", ", cat.folders.Select(f => Path.GetFileName(f.folder) + " " + f.models.Length)) + $", {cat.shaderVariants.Length} shader versions");
    }

    // One stored material for every mix of the Standard shader's switches the game (or a model's own material) can end up
    // with: glow, the see-through kinds, bump map, metal map, gloss from the picture's alpha. Each is set up the way the
    // Standard shader's own inspector would, so the editor keeps the switches as they are.
    static Material[] StandardVariants(ArtCatalog cat)
    {
        Shader standard = Shader.Find("Standard");
        string[] blends = { null, "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON" };   // index = the shader's _Mode
        var list = new List<Material>();
        for (int mode = 0; mode < blends.Length; mode++)
            for (int bits = 0; bits < 16; bits++)
            {
                bool glow = (bits & 1) != 0, bump = (bits & 2) != 0, metal = (bits & 4) != 0, alphaGloss = (bits & 8) != 0;
                var m = new Material(standard) { name = $"Standard mode{mode}" + (glow ? " glow" : "") + (bump ? " bump" : "") + (metal ? " metal" : "") + (alphaGloss ? " alphagloss" : "") };
                m.SetFloat("_Mode", mode);
                if (blends[mode] != null) m.EnableKeyword(blends[mode]);
                if (mode >= 2)
                {
                    m.SetInt("_SrcBlend", (int)(mode == 2 ? UnityEngine.Rendering.BlendMode.SrcAlpha : UnityEngine.Rendering.BlendMode.One));
                    m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetInt("_ZWrite", 0);
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                else if (mode == 1) m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                if (glow)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.white);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                else m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                if (bump) { m.EnableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", Texture2D.whiteTexture); }
                if (metal) { m.EnableKeyword("_METALLICGLOSSMAP"); m.SetTexture("_MetallicGlossMap", Texture2D.whiteTexture); }
                if (alphaGloss) { m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"); m.SetFloat("_SmoothnessTextureChannel", 1f); }
                AssetDatabase.AddObjectToAsset(m, cat);
                list.Add(m);
            }
        return list.ToArray();
    }
}
