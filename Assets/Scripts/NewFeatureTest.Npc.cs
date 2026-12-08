#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

// The cult members and the townsfolk up close: a few of each stood round the hero, photographed from the side at eye level
// while they idle and walk, to judge their bodies and their animation.
public partial class NewFeatureTest
{
    IEnumerator NpcPart()
    {
        boot.TestStart(1, 0);
        yield return Frames(5);
        boot.TestQuiet();
        yield return new WaitForSeconds(0.5f);
        Transform h = boot.PlayerTransform;
        EnemySpawner sp = FindFirstObjectByType<EnemySpawner>();
        var who = new List<Transform>();
        EnemyKind[] kinds = { EnemyKind.Possessed, EnemyKind.Spitter, EnemyKind.Howler, EnemyKind.Brute };
        for (int i = 0; i < kinds.Length; i++)
        {
            EnemyAI e = sp.SpawnKind(h.position + h.forward * 3f + h.right * (i - 1.5f) * 1.6f, kinds[i], i == 0, true);
            if (!e) { Note("no cult " + kinds[i]); continue; }
            e.speed = i % 2 == 0 ? 0f : e.speed * 0.3f;
            e.dormant = false;
            e.GetComponent<Health>().SetMax(100000f);
            who.Add(e.transform);
            Note($"cult {kinds[i]}: {e.name}  sculptRig {(e.GetComponent<CharacterAnimator>() ? e.GetComponent<CharacterAnimator>().sculptRig : false)}");
        }
        GameObject[] folk = (GameObject[])typeof(GameBootstrap).GetField("townsfolk", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(boot);
        for (int i = 0; i < folk.Length && i < 4; i++)
        {
            Civilian c = Civilian.Spawn(h.position - h.forward * 3f + h.right * (i - 1.5f) * 1.6f, folk[i], new GameObject[0], true);
            if (c) { who.Add(c.transform); CharacterAnimator ca = c.GetComponent<CharacterAnimator>(); Note($"folk {folk[i].name}: sculptRig {(ca ? ca.sculptRig : false)}"); }
        }
        GameObject camGo = new GameObject("NpcCam");
        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 35f;
        string[] names = { "front", "back" };
        for (int t = 0; t < 3; t++)
        {
            yield return new WaitForSeconds(1.2f);
            for (int s = 0; s < 2; s++)
            {
                Vector3 centre = h.position + (s == 0 ? h.forward : -h.forward) * 3f;
                Vector3 side = s == 0 ? h.forward : -h.forward;
                cam.transform.position = centre + side * 7f + Vector3.up * 1.6f;
                cam.transform.LookAt(centre + Vector3.up * 1.3f);
                Snap(cam, Path.Combine(outDir, $"npc_{names[s]}_{t}.jpg"), 1400, 800);
            }
        }
        // One close look at each, alone against a plain backdrop (only its own layer drawn), at three moments.
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.45f, 0.47f, 0.5f);
        cam.cullingMask = 1 << 31;
        foreach (Transform w in who) if (w) SetLayer(w, 31);
        for (int t = 0; t < 2; t++)
        {
            for (int i = 0; i < who.Count; i++)
            {
                if (!who[i]) continue;
                Vector3 p = who[i].position;
                Vector3 f = who[i].forward;
                cam.transform.position = p + (f * 0.8f + who[i].right * 0.6f).normalized * 4.2f + Vector3.up * 1.4f;
                cam.transform.LookAt(p + Vector3.up * 1.2f);
                Snap(cam, Path.Combine(outDir, $"npc_close_{i}_{t}.jpg"), 500, 700);
            }
            yield return new WaitForSeconds(0.7f);
        }
        Destroy(camGo);
    }

    static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform c in t) SetLayer(c, layer);
    }

    static void Snap(Camera cam, string path, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        File.WriteAllBytes(path, tex.EncodeToJPG(85));
        Object.Destroy(tex);
        rt.Release();
    }
}
#endif
