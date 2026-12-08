using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// The animation libraries, imported a second time as "human" motion: movement described by what the body does (how far
// the knee bends, where the foot lands) instead of raw joint angles, so it can be fitted to every character's own build
// (HumanRig.cs). The copies live in ART/HumanAnims; the originals are left as they were.
// Runs when StageTest/humansetup.txt appears and writes what it did to StageTest/humansetup_out.txt.
[InitializeOnLoad]
static class HumanAnimSetup
{
    public const string Folder = "Assets/ART/HumanAnims";
    static readonly string[] Sources =
    {
        "Assets/ART/Animation Library/Unity/UAL1_Standard.fbx",
        "Assets/ART/Universal Animation Library 2[Standard]/Unity/UAL2_Standard.fbx",
    };
    public static readonly string[] Files = { Folder + "/UAL1_Human.fbx", Folder + "/UAL2_Human.fbx" };

    static double next;
    static HumanAnimSetup() { EditorApplication.update += Tick; }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../StageTest"));
        string req = Path.Combine(dir, "humansetup.txt");
        if (!File.Exists(req)) return;
        File.Delete(req);
        var sb = new StringBuilder();
        try { Run(sb); } catch (System.Exception e) { sb.AppendLine("ERROR " + e); }
        File.WriteAllText(Path.Combine(dir, "humansetup_out.txt"), sb.ToString());
    }

    [MenuItem("Azazel/Set Up Human Animations")]
    static void Menu() { var sb = new StringBuilder(); Run(sb); Debug.Log(sb.ToString()); }

    static void Run(StringBuilder sb)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/ART", "HumanAnims");
        for (int i = 0; i < Sources.Length; i++)
        {
            if (!File.Exists(Files[i]) && !AssetDatabase.CopyAsset(Sources[i], Files[i])) { sb.AppendLine("could not copy " + Sources[i]); continue; }
            ModelImporter imp = (ModelImporter)AssetImporter.GetAtPath(Files[i]);
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.SaveAndReimport();
            imp = (ModelImporter)AssetImporter.GetAtPath(Files[i]);
            ModelImporterClipAnimation[] clips = imp.defaultClipAnimations;
            foreach (ModelImporterClipAnimation c in clips)
            {
                c.loopTime = c.name.Contains("Loop");
                // The body keeps the place, height and facing the clip gave it (a roll still travels, a fall still drops).
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                c.lockRootHeightY = true; c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();

            int human = 0, all = 0; Avatar av = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Files[i]))
            {
                if (o is Avatar a) av = a;
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) { all++; if (c.humanMotion) human++; }
            }
            sb.AppendLine($"{Files[i]}: avatar {(av ? "valid " + av.isValid + " human " + av.isHuman : "none")} clips {all} human {human}");
            imp = (ModelImporter)AssetImporter.GetAtPath(Files[i]);
            var line = new StringBuilder("   joints:");
            foreach (HumanBone hb in imp.humanDescription.human) line.Append(" " + hb.humanName + "=" + hb.boneName);
            sb.AppendLine(line.ToString());
        }
    }
}
