using UnityEditor;
using UnityEngine;

// The sculpted models (heroes, enemies, bosses) each have their own proportions, but all share one set of animation clips
// (ART/HeroAnims/HeroPoses.fbx). A clip must therefore only turn the joints, never move them: this strips the "joint position"
// and "joint size" tracks from those clips as they are imported. The hips keep theirs (that is how a body crouches or falls).
class RigClipImport : AssetPostprocessor
{
    void OnPostprocessAnimation(GameObject root, AnimationClip clip)
    {
        if (!assetPath.StartsWith(AnimLibrary.SculptClipsFolder)) return;
        var drop = new System.Collections.Generic.List<EditorCurveBinding>();
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            bool pos = b.propertyName.StartsWith("m_LocalPosition"), scale = b.propertyName.StartsWith("m_LocalScale");
            if (!pos && !scale) continue;
            string leaf = b.path.Substring(b.path.LastIndexOf('/') + 1);
            if (pos && (leaf == "pelvis" || leaf == "root" || leaf == "Armature")) continue;
            drop.Add(b);
        }
        AnimationUtility.SetEditorCurves(clip, drop.ToArray(), new AnimationCurve[drop.Count]);   // all at once: one by one took minutes
    }
}
