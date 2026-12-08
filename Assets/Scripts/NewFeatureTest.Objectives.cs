#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// The stage end missions (GameBootstrap.Objectives.cs): one stage of each kind - break (the refinery's pumps), stand on
// (Maple Court's candles), hunt (the mall's store managers) - placed, done one by one, then the boss comes.
public partial class NewFeatureTest
{
    static int[] ObjStages = { 5, 3, 4 };

    IEnumerator ObjectivesPart()
    {
        if (System.IO.File.Exists("objstages.txt")) ObjStages = System.IO.File.ReadAllText("objstages.txt").Trim().Split(',').Select(int.Parse).ToArray();
        GameObject camGo = new GameObject("ObjCam");
        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 45f;
        cam.enabled = false;
        foreach (int si in ObjStages)
        {
            boot.TestStart(1, si);
            yield return Frames(10);
            boot.TestFight();
            FindFirstObjectByType<EnemySpawner>().paused = true;
            ObjectiveDef def = ObjectiveDef.For(si);
            var list = Field<List<StageObjective>>("objectives");
            Check($"stage {si + 1}: {def.count} x {def.one} placed", list != null && list.Count == def.count && list.All(o => o), list != null ? list.Count.ToString() : "none");
            if (list == null || list.Count == 0) continue;
            Vector3 first = list[0].target ? list[0].target.transform.position : list[0].transform.position;
            boot.TestGoto(first + new Vector3(0f, 0f, -6f));
            yield return new WaitForSeconds(1f);
            cam.transform.position = first + new Vector3(5f, 4.5f, -7f);
            cam.transform.LookAt(first + Vector3.up * 1.2f);
            Snap(cam, Path.Combine(outDir, $"obj_{si + 1}_{def.look}.jpg"), 1000, 700);
            if (def.kind == ObjectiveKind.Break)
            {
                Check($"stage {si + 1}: the red bar shows the {def.one}", boot.Guardian == list[0].target, boot.Guardian ? boot.Guardian.name : "none");
                yield return Shot($"obj_{si + 1}_bar");
            }
            foreach (StageObjective o in list.ToArray())
            {
                if (!o || o.Done) continue;
                if (def.kind == ObjectiveKind.Interact)
                {
                    boot.TestGoto(o.transform.position);
                    yield return new WaitForSeconds(3.4f);
                }
                else
                {
                    o.target.GetComponent<Health>().TakeDamage(1e7f, false);
                    yield return new WaitForSeconds(0.6f);
                }
            }
            int done = list.Count(o => !o || o.Done);
            Check($"stage {si + 1}: all {def.one} done", done == def.count, $"{done}/{def.count}");
            var bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Note($"  done mask {typeof(GameBootstrap).GetField("objectivesDone", bf).GetValue(boot)}  guardianSpawned {typeof(GameBootstrap).GetField("guardianSpawned", bf).GetValue(boot)}");
            yield return new WaitForSeconds(4f);
            Note($"  after 4 s: guardianSpawned {typeof(GameBootstrap).GetField("guardianSpawned", bf).GetValue(boot)}  hero {boot.PlayerTransform.position:F0}");
            EnemyAI g = Field<EnemyAI>("guardian");
            Check($"stage {si + 1}: then the boss comes", g && !g.IsDead, g ? g.name : "none");
        }
        Destroy(camGo);
    }

    // The FEEDBACK form: the main menu shows the button, the form opens and fills in the hero line by itself.
    IEnumerator FeedbackPart()
    {
        boot.TestStart(1, 0);
        yield return Frames(10);
        GameUI ui = FindFirstObjectByType<GameUI>();
        typeof(GameUI).GetMethod("ShowMainMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(ui, null);
        yield return Frames(5);
        yield return Shot("fb_menu");
        typeof(GameUI).GetMethod("ShowFeedback", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(ui, null);
        yield return Frames(5);
        yield return Shot("fb_form");
        Check("feedback form opens", GameObject.Find("Feedback Panel"), "");
        string line = (string)typeof(GameUI).GetMethod("AutoLine", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(ui, null);
        Check("feedback fills in the hero line", line.Contains("level"), line);
    }

    // One real form through the webhook, so the team sees it land in #feedback-inbox.
    IEnumerator FeedbackSendPart()
    {
        GameUI ui = FindFirstObjectByType<GameUI>();
        bool? ok = null;
        var m = typeof(GameUI).GetMethod("SendFeedback", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        IEnumerator co = (IEnumerator)m.Invoke(ui, new object[] { "**AZAZEL FEEDBACK**  test from the build pipeline: the in-game FEEDBACK form is connected to this channel.", new System.Action<bool>(r => ok = r) });
        ui.StartCoroutine(co);
        float t = 0f;
        while (ok == null && t < 15f) { t += Time.unscaledDeltaTime; yield return null; }
        Check("feedback reaches the Discord webhook", ok == true, ok == null ? "timeout" : ok.ToString());
    }
}
#endif
