#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.IO;
using System.Reflection;
using UnityEngine;

// Stage 1's story mission end to end: the Rift Engine, the lodge and the First Herald, the safe zone and Ada.
public partial class NewFeatureTest
{
    T Field<T>(string name) where T : class =>
        typeof(GameBootstrap).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(boot) as T;

    IEnumerator StoryPart()
    {
        boot.TestStart(1, 0);
        yield return Frames(5);
        boot.Stats.story = 0;
        boot.TestStart(1, 0);
        yield return Frames(8);
        boot.TestFight();
        FindFirstObjectByType<EnemySpawner>().paused = true;     // quiet, but the mission's own pieces stay
        Transform h = boot.PlayerTransform;
        EnemyAI engine = Field<EnemyAI>("riftEngine");
        Building lodge = Field<Building>("lodge");
        EnemyAI herald = Field<EnemyAI>("herald");
        Check("engine stands", engine, engine ? engine.transform.position.ToString("F0") : "none");
        Check("lodge built", lodge, lodge ? lodge.lot.ToString() : "none");
        Check("herald waits in the lodge", herald && herald.dormant, herald ? herald.name : "none");
        Note("start " + h.position.ToString("F0") + "  exit " + boot.TestExitPoint.ToString("F0"));
        GameObject camGo = new GameObject("StoryCam");
        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 45f;
        if (engine)
        {
            boot.TestGoto(engine.transform.position + new Vector3(0f, 0f, -9f));
            yield return new WaitForSeconds(1.5f);
            Vector3 e = engine.transform.position;
            cam.transform.position = e + new Vector3(7f, 6f, -9f);
            cam.transform.LookAt(e);
            Snap(cam, Path.Combine(outDir, "story_1_engine.jpg"), 1200, 800);
            yield return new WaitForSeconds(5f);
            Note("enemies near the engine after 6 s: " + Near(e, 12f));
            Snap(cam, Path.Combine(outDir, "story_2_engine_calls.jpg"), 1200, 800);
            Check("engine shows in the red bar at the top", boot.Guardian == engine, boot.Guardian ? boot.Guardian.name : "none");
            // A death clears the streets: the engine must be back at its post afterwards.
            typeof(GameBootstrap).GetMethod("ClearEnemies", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(boot, null);
            typeof(GameBootstrap).GetMethod("RestoreStory", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(boot, null);
            yield return Frames(3);
            engine = Field<EnemyAI>("riftEngine");
            herald = Field<EnemyAI>("herald");
            Check("after a death the engine is back", engine && !engine.IsDead, engine ? engine.transform.position.ToString("F0") : "none");
            Check("after a death the Herald is back", herald && herald.dormant, "");
            boot.TestGoto(engine.transform.position + new Vector3(0f, 0f, -9f));
            yield return new WaitForSeconds(0.5f);
            engine.GetComponent<Health>().TakeDamage(engine.GetComponent<Health>().maxHealth * 0.4f, false);
            yield return null;
            cam.enabled = false; yield return Shot("story_2b_engine_bar"); cam.enabled = true;
            engine.GetComponent<Health>().TakeDamage(1e7f, false);
            yield return new WaitForSecondsRealtime(2.7f);
            cam.enabled = false; yield return Shot("story_3b_moment_door"); cam.enabled = true;
            yield return new WaitForSecondsRealtime(1.2f);
            cam.enabled = false; yield return Shot("story_3c_moment_light"); cam.enabled = true;
            yield return new WaitForSecondsRealtime(3f);
            Check("a beacon of light stands over the lodge", Field<GameObject>("lodgeBeacon"), "");
            Check("the lodge seal is gone", !Field<GameObject>("lodgeSeal"), "");
            Check("engine down marks the story", (boot.Stats.story & GameBootstrap.StoryEngineDown) != 0, "story " + boot.Stats.story);
            Snap(cam, Path.Combine(outDir, "story_3_engine_down.jpg"), 1200, 800);
            foreach (EnemyAI x in EnemyAI.All.ToArray()) if (x && x != herald && !x.dormant) Destroy(x.gameObject);
        }
        if (lodge)
        {
            Vector3 c = new Vector3(lodge.lot.center.x, 0f, lodge.lot.center.y);
            Vector3 door = c + new Vector3(lodge.door.x * (lodge.lot.width * 0.5f + 3f), 0f, lodge.door.y * (lodge.lot.height * 0.5f + 3f));
            boot.TestGoto(door);
            yield return new WaitForSeconds(1f);
            cam.transform.position = door + new Vector3(lodge.door.x, 0f, lodge.door.y) * 9f + Vector3.up * 7f;
            cam.transform.LookAt(c);
            Snap(cam, Path.Combine(outDir, "story_4_lodge_outside.jpg"), 1200, 800);
            Vector3 inPt = c + new Vector3(lodge.door.x, 0f, lodge.door.y) * 2f;
            StageGrid g = Field<StageGrid>("grid");
            Note("  lodge inside point walkable " + (g != null && g.Walkable(inPt)) + " nav " + (g != null && g.Nav(inPt)) + "  door cell nav " + (g != null && g.Nav(door - new Vector3(lodge.door.x, 0f, lodge.door.y) * 3f)));
            for (float k = -4f; k <= 4.1f; k += 2f)
            {
                Vector3 q = door - new Vector3(lodge.door.x, 0f, lodge.door.y) * k;
                q.y = GroundHeight.Y(q);
                string hit = "";
                foreach (Collider cl in Physics.OverlapBox(q + Vector3.up * 0.85f, new Vector3(0.78f, 0.6f, 0.78f), Quaternion.identity, ~(1 << StageGrid.BoundaryLayer), QueryTriggerInteraction.Ignore))
                    hit += cl.name + "<" + (cl.transform.parent ? cl.transform.parent.name : "") + "> ";
                Note("   cell " + (3f - k) + " m from door line  walk " + g.Walkable(q) + " nav " + g.Nav(q) + "  " + hit);
            }
            // A map of the walking plan round the lodge: # nav, . walkable but cut off, space blocked, L lodge lot, X exit.
            for (int zz = 24; zz >= -24; zz -= 2)
            {
                var row = new System.Text.StringBuilder("   ");
                for (int xx = -40; xx <= 40; xx += 2)
                {
                    Vector3 q = c + new Vector3(xx, 0f, zz);
                    char ch = g.Nav(q) ? '#' : g.Walkable(q) ? '.' : ' ';
                    if ((q - boot.TestExitPoint).sqrMagnitude < 4f) ch = 'X';
                    else if (lodge.lot.Contains(new Vector2(q.x, q.z)) && ch == ' ') ch = 'L';
                    row.Append(ch);
                }
                Note(row.ToString());
            }
            boot.TestGoto(inPt);
            yield return new WaitForSeconds(2.5f);
            Note("  hero after going in " + h.position.ToString("F0") + " inside " + lodge.HeroInside);
            Check("herald woke when the hero came in", herald && !herald.dormant, "");
            cam.transform.position = c + new Vector3(lodge.door.x, 0f, lodge.door.y) * 9f + Vector3.up * 10f;
            cam.transform.LookAt(c);
            Snap(cam, Path.Combine(outDir, "story_5_lodge_inside.jpg"), 1200, 800);
            if (herald) herald.GetComponent<Health>().TakeDamage(1e8f, false);
            yield return new WaitForSeconds(2f);
            Check("herald down marks the story", (boot.Stats.story & GameBootstrap.StoryHeraldDown) != 0, "story " + boot.Stats.story);
            foreach (LootDrop l in LootDrop.All) if (l) Note("  drop: " + l.name);
            Snap(cam, Path.Combine(outDir, "story_6_herald_down.jpg"), 1200, 800);
            typeof(GameBootstrap).GetMethod("OnExitStage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(boot, null);
            yield return new WaitForSeconds(2f);
            Companion ada = Field<Companion>("companion");
            Check("Ada waits in the safe zone under the seal", ada && !ada.Freed, ada ? ada.transform.position.ToString("F0") : "none");
            if (ada)
            {
                cam.transform.position = ada.transform.position + new Vector3(4f, 3f, 5f);
                cam.transform.LookAt(ada.transform.position + Vector3.up);
                Snap(cam, Path.Combine(outDir, "story_7_ada_sealed.jpg"), 1000, 800);
                Jump(ada.transform.position + new Vector3(1.2f, 0f, 0f));
                yield return new WaitForSeconds(4f);
                Note("  hero by Ada " + h.position.ToString("F0") + "  Ada " + ada.transform.position.ToString("F0"));
                Check("standing close breaks the seal", ada.Freed, "");
                yield return new WaitForSeconds(24f);
                Check("the next-stage portal opens", Field<Portal>("storyPortal"), "");
                Snap(cam, Path.Combine(outDir, "story_8_ada_free.jpg"), 1000, 800);
                Check("story saved bits", boot.Stats.story == 7, "story " + boot.Stats.story);
            }
        }
        // Stage 2 begins in its safe zone, where Ada keeps her post and hands out the stage's side jobs.
        boot.Stats.story = 7;
        boot.Stats.adaBrief = 1;
        typeof(GameBootstrap).GetMethod("LoadStage").Invoke(boot, new object[] { 1, true });
        yield return Frames(10);
        Companion c2 = Field<Companion>("companion");
        System.Collections.IList qs = typeof(GameBootstrap).GetField("quests", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(boot) as System.Collections.IList;
        Check("stage 2: Ada at her post in the safe zone with news", c2 && c2.Freed && c2.HasNews, c2 ? c2.transform.position.ToString("F0") : "none");
        Check("stage 2: no side jobs before talking to her", qs != null && qs.Count == 0, qs != null ? qs.Count.ToString() : "?");
        if (c2)
        {
            cam.transform.position = c2.transform.position + new Vector3(-5f, 3.5f, -4f);
            cam.transform.LookAt(c2.transform.position + Vector3.up * 1.4f);
            Snap(cam, Path.Combine(outDir, "story_9_ada_post.jpg"), 1000, 800);
            Jump(c2.transform.position + c2.transform.forward * 1.6f);
            yield return new WaitForSeconds(0.5f);
            cam.enabled = false; yield return Shot("story_9b_town"); cam.enabled = true;
            c2.Talk();
            yield return new WaitForSeconds(19f);
            Check("stage 2: talking to Ada hands out the side jobs", qs.Count == 2 && (boot.Stats.adaBrief & 2) != 0, "jobs " + qs.Count + " brief " + boot.Stats.adaBrief);
            Check("stage 2: her news mark is gone", !c2.HasNews, "");
            typeof(GameBootstrap).GetMethod("LeaveTown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(boot, null);
            yield return new WaitForSeconds(2f);
            Check("on the streets Ada stays behind in the safe zone", c2 && (c2.transform.position - h.position).magnitude > 60f, c2 ? (c2.transform.position - h.position).magnitude.ToString("F0") + " m" : "");
        }
        Destroy(camGo);
    }

    void Jump(Vector3 p) => typeof(GameBootstrap).GetMethod("TeleportPlayer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(boot, new object[] { p });

    static int Near(Vector3 p, float r)
    {
        int n = 0;
        foreach (EnemyAI e in EnemyAI.All) if (e && !e.IsDead && (e.transform.position - p).sqrMagnitude < r * r) n++;
        return n;
    }
}
#endif
