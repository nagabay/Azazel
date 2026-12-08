#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class NewFeatureTest
{
    IEnumerator MoreParts()
    {
        if (parts.Contains("terrain")) yield return Terrain(args.TryGetValue("terrain", out string t) ? t : "0,4,15");
        if (parts.Contains("buildings")) yield return BuildingsPart(args.TryGetValue("buildings", out string b) ? b : "1");
        if (parts.Contains("ai")) yield return Ai();
        if (parts.Contains("hands")) yield return Hands();
        if (parts.Contains("interlude")) yield return InterludePart();
        if (parts.Contains("kerb")) yield return KerbPart(args.TryGetValue("kerb", out string kb) ? kb : "0");
        if (parts.Contains("spot")) yield return SpotPart(args["spot"]);
        if (parts.Contains("packs")) yield return PacksPart(args.TryGetValue("packs", out string pk) ? pk : "1");
        if (parts.Contains("props")) yield return PropsPart(args.TryGetValue("props", out string pr) ? pr : "1");
        if (parts.Contains("npcs")) yield return NpcPart();
        if (parts.Contains("diag")) yield return DiagPart();
        if (parts.Contains("story")) yield return StoryPart();
        if (parts.Contains("objectives")) yield return ObjectivesPart();
        if (parts.Contains("feedback")) yield return FeedbackPart();
        if (parts.Contains("fbsend")) yield return FeedbackSendPart();
        if (parts.Contains("dec8")) yield return Dec8Part();
    }

    // The sculpted props in place: go stand among the thickest cluster of them and look.
    IEnumerator PropsPart(string list)
    {
        foreach (int idx in Ints(list))
        {
            boot.TestStart(0, idx);
            yield return Frames(5);
            boot.TestQuiet();
            yield return new WaitForSeconds(0.8f);
            var found = new List<Transform>();
            var names = new HashSet<string>(Props.ModelNames);
            foreach (Fadeable f in Fadeable.All) if (f && names.Contains(f.name)) found.Add(f.transform);
            var counts = new Dictionary<string, int>();
            foreach (Transform t in found) counts[t.name] = counts.TryGetValue(t.name, out int c) ? c + 1 : 1;
            string summary = "";
            foreach (var kv in counts) summary += $"{kv.Key} {kv.Value}  ";
            Note($"stage {idx} {boot.TestStageName}: sculpted props {found.Count}: {summary}");
            Check($"stage {idx}: sculpted props are placed", found.Count > 0, $"{found.Count}");
            for (int shot = 0; shot < 2 && found.Count > 0; shot++)
            {
                Transform best = found[0]; int bestN = -1;
                for (int k = 0; k < 60; k++)
                {
                    Transform t = found[Random.Range(0, found.Count)];
                    int n = 0;
                    foreach (Transform u in found) if ((u.position - t.position).sqrMagnitude < 14f * 14f) n++;
                    if (n > bestN) { bestN = n; best = t; }
                }
                boot.TestGoto(best.position + new Vector3(3f, 0f, -3f));
                yield return new WaitForSeconds(1.2f);
                Transform h = boot.PlayerTransform;
                float sunk = 0f;
                foreach (Transform u in found)
                    if ((u.position - h.position).sqrMagnitude < 20f * 20f)
                        sunk = Mathf.Max(sunk, GroundHeight.Y(u.position) - ModelUtil.GetBounds(u.gameObject).min.y);
                Note($"   cluster of {bestN} near {best.name}; deepest sunk {sunk:0.00} m");
                yield return Shot($"pr_{idx}_{shot}");
                found.Remove(best);
            }
        }
    }

    // Packs everywhere: from almost any open spot of the stage, possessed are waiting within reach.
    IEnumerator PacksPart(string list)
    {
        foreach (int idx in Ints(list))
        {
            boot.TestStart(0, idx);
            yield return Frames(5);
            int packs = GameBootstrap.Packs.Count, members = 0;
            foreach (var pk in GameBootstrap.Packs) members += pk.Count;
            int near = 0, samples = 0;
            for (int k = 0; k < 400; k++)
            {
                Vector3 p = StageGrid.Active.RandomOpen();
                samples++;
                float best = 1e9f;
                foreach (EnemyAI e in EnemyAI.All) if (e) best = Mathf.Min(best, (e.transform.position - p).sqrMagnitude);
                if (best < 30f * 30f) near++;
            }
            float cover = near / (float)samples;
            Check($"stage {idx}: packs spread over the stage", packs >= 6 && cover > 0.8f, $"{packs} packs, {members} possessed, {cover:P0} of open ground within 30 m of one");
            // Walk into one: the whole pack wakes together.
            if (packs > 0)
            {
                var pk = GameBootstrap.Packs[0];
                Vector3 c = pk[0].transform.position;
                boot.TestGoto(c + new Vector3(9f, 0f, 0f));
                yield return new WaitForSeconds(1.5f);
                int awake = 0;
                foreach (EnemyAI e in pk) if (e && !e.dormant) awake++;
                Check($"stage {idx}: a pack wakes together", awake == pk.Count, $"{awake}/{pk.Count}");
                yield return Shot($"pk_{idx}");
            }
        }
    }

    // Street furniture where it belongs: benches, hydrants, mailboxes on the pavement (benches along the kerb),
    // food trucks in the road against the kerb and lined up with it.
    IEnumerator KerbPart(string list)
    {
        foreach (int idx in Ints(list))
        {
            boot.TestStart(0, idx);
            yield return Frames(5);
            StageGrid g = StageGrid.Active;
            int onWalk = 0, offWalk = 0, alignedB = 0, benches = 0, trucksOk = 0, trucks = 0;
            Transform firstTruck = null, firstBench = null;
            foreach (Fadeable f in Object.FindObjectsByType<Fadeable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string n = f.name; Vector3 p = f.transform.position;
                float yaw = f.transform.eulerAngles.y;
                bool alongX = Mathf.Abs(Mathf.DeltaAngle(yaw, 90f)) < 10f || Mathf.Abs(Mathf.DeltaAngle(yaw, 270f)) < 10f;
                bool alongZ = Mathf.Abs(Mathf.DeltaAngle(yaw, 0f)) < 10f || Mathf.Abs(Mathf.DeltaAngle(yaw, 180f)) < 10f;
                if (n == "Bench" || n == "Hydrant" || n == "Mailbox" || n == "NewsBox")
                {
                    if (g.At(p) == Cell.Walk) onWalk++; else offWalk++;
                    if (n == "Bench")
                    {
                        benches++;
                        bool roadX = g.At(p + Vector3.right * 2f) == Cell.Road || g.At(p + Vector3.left * 2f) == Cell.Road;
                        bool roadZ = g.At(p + Vector3.forward * 2f) == Cell.Road || g.At(p + Vector3.back * 2f) == Cell.Road;
                        if ((roadX && alongZ) || (roadZ && alongX)) { alignedB++; if (!firstBench) firstBench = f.transform; }
                    }
                }
                if (n == "HotDogTruck" || n == "TacoTruck")
                {
                    trucks++;
                    bool roadHere = g.At(p) == Cell.Road;
                    bool kerbX = g.At(p + Vector3.right * 2f) == Cell.Walk || g.At(p + Vector3.left * 2f) == Cell.Walk;
                    bool kerbZ = g.At(p + Vector3.forward * 2f) == Cell.Walk || g.At(p + Vector3.back * 2f) == Cell.Walk;
                    if (roadHere && ((kerbX && alongZ) || (kerbZ && alongX))) { trucksOk++; if (!firstTruck) firstTruck = f.transform; }
                }
            }
            Check($"stage {idx}: benches, hydrants, mailboxes on the pavement", offWalk == 0 && onWalk > 0, $"{onWalk} on, {offWalk} off");
            Check($"stage {idx}: benches lined up with the kerb", benches > 0 && alignedB >= benches - 5, $"{alignedB}/{benches} (the square's own row of 5 faces the fountain)");
            if (trucks > 0) Check($"stage {idx}: food trucks parked against the kerb", trucksOk == trucks, $"{trucksOk}/{trucks}");
            boot.TestQuiet();
            foreach (Transform t in new[] { firstBench, firstTruck })
            {
                if (!t) continue;
                boot.TestGoto(t.position + new Vector3(-4f, 0f, -4f));
                yield return new WaitForSeconds(1.2f);
                yield return Shot($"kb_{idx}_{t.name}");
            }
        }
    }

    // A look at one place: "stage:x:z|stage:x:z".
    IEnumerator SpotPart(string list)
    {
        foreach (string one in list.Split('|'))
        {
            string[] f = one.Split(':');
            int idx = int.Parse(f[0]);
            boot.TestStart(0, idx);
            yield return Frames(5);
            boot.TestQuiet();
            if (f[1] == "t") boot.TestTownSpot(new Vector3(float.Parse(f[2]), 0f, float.Parse(f[3])));
            else boot.TestGoto(new Vector3(float.Parse(f[1]), 0f, float.Parse(f[2])));
            yield return new WaitForSeconds(1.5f);
            yield return Shot($"sp_{idx}_{string.Join("_", f, 1, f.Length - 1)}");
        }
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (!t) return null;
        if (t.name == name) return t;
        foreach (Transform c in t) { Transform r = FindDeep(c, name); if (r) return r; }
        return null;
    }

    // The new hands: a close-up of each hero's hands while holding a weapon and while clenching.
    IEnumerator Hands()
    {
        for (int hero = 0; hero < 4; hero++)
        {
            boot.TestStart(hero, 2);
            yield return Frames(5);
            boot.TestQuiet();
            yield return new WaitForSeconds(0.8f);
            Transform h = boot.PlayerTransform;
            HandPose hp = h.GetComponentInChildren<HandPose>();
            Transform hr = FindDeep(h, "hand_r"), hl = FindDeep(h, "hand_l");
            Transform idx = FindDeep(h, "middle_01_r");
            Check($"hero {hero}: articulated hands driven", hp && hr && hl && idx, $"pose {(bool)hp} hand {(bool)hr} finger {(bool)idx}");
            if (!hr) continue;
            var go = new GameObject("HandCam");
            Camera cam = go.AddComponent<Camera>();
            cam.depth = 50; cam.fieldOfView = 30f; cam.nearClipPlane = 0.02f;
            if (Camera.main) { cam.cullingMask = Camera.main.cullingMask; cam.clearFlags = Camera.main.clearFlags; cam.backgroundColor = Camera.main.backgroundColor; }
            Note($"hero {hero}: body {h.position} hand_r {hr.position} hand_l {hl.position} ground {GroundHeight.Y(h.position):0.00} scale {h.lossyScale.y:0.00}");
            for (int view = 0; view < 2; view++)
            {
                Transform target = view == 0 ? hr : hl;
                for (int k = 0; k < 20; k++)
                {
                    Vector3 c = target.position;
                    Vector3 dir = (h.forward * 1f + (view == 0 ? h.right : -h.right) * 0.6f + Vector3.up * 0.35f).normalized;
                    go.transform.position = c + dir * 1.1f * Mathf.Max(1f, h.lossyScale.y);
                    go.transform.LookAt(c);
                    yield return null;
                }
                yield return Shot($"hd_{hero}_{(view == 0 ? "right" : "left")}_hold");
                if (hp && view == 0) Note($"hero {hero} hands: {hp.Report()}");
            }
            Quaternion before = idx.localRotation;
            if (hp) hp.Clench(3f);
            yield return new WaitForSeconds(0.5f);
            for (int k = 0; k < 10; k++)
            {
                Vector3 c = hl.position;
                go.transform.position = c + (h.forward * 1f - h.right * 0.6f + Vector3.up * 0.35f).normalized * 1.1f * Mathf.Max(1f, h.lossyScale.y);
                go.transform.LookAt(c);
                yield return null;
            }
            yield return Shot($"hd_{hero}_left_fist");
            if (hp) Note($"hero {hero} clenched: {hp.Report()}");
            Note($"hero {hero}: middle finger moved {Quaternion.Angle(before, idx.localRotation):0} deg on clench");
            Object.Destroy(go);
        }
    }

    // The scenes between stages: pictures and voices are there, and an act plays through.
    IEnumerator InterludePart()
    {
        int pics = 0, voices = 0;
        string[] keys = { "act1_1", "act1_2", "act1_3", "act1_4", "act2_1", "act3_1", "act4_1", "act5_1", "act6_1", "act6_5", "short1", "short17" };
        foreach (string k in keys) { if (Resources.Load<Texture2D>("Story/" + k)) pics++; if (Voice.Has(k)) voices++; }
        Check("story pictures load", pics == keys.Length, $"{pics}/{keys.Length}");
        Check("story voices load", voices == keys.Length, $"{voices}/{keys.Length}");
        Check("stage 3 has an act, stage 1 a short", ui.HasInterlude(3) && ui.HasInterlude(1), "");
        bool done = false;
        GameUI.SkipStory = false;
        ui.ShowInterlude(3, () => done = true);
        yield return new WaitForSecondsRealtime(1.2f);
        yield return Shot("il_0_title");
        yield return new WaitForSecondsRealtime(3.5f);
        yield return Shot("il_1_panel");
        float w = 0f;
        while (!done && w < 90f) { w += Time.unscaledDeltaTime; yield return null; }
        Check("act plays through and gives control back", done && Time.timeScale > 0.5f, $"after {w:0}s");
        done = false;
        ui.ShowInterlude(1, () => done = true);
        yield return new WaitForSecondsRealtime(2.5f);
        yield return Shot("il_2_short");
        w = 0f;
        while (!done && w < 30f) { w += Time.unscaledDeltaTime; yield return null; }
        Check("short plays through", done, $"after {w:0}s");
        done = false;
        Check("the opening story has its pictures and voice", Resources.Load<Texture2D>("Story/act0_1") && Voice.Has("act0_5"), "");
        ui.ShowPrologue(() => done = true);
        yield return new WaitForSecondsRealtime(4.5f);
        yield return Shot("il_3_prologue");
        GameUI.SkipStory = true;
        w = 0f;
        while (!done && w < 10f) { w += Time.unscaledDeltaTime; yield return null; }
    }

    static int[] Ints(string s) => System.Array.ConvertAll(s.Split(','), x => int.Parse(x.Trim()));

    IEnumerator Terrain(string list)
    {
        Note($"sculpted props loaded: {Props.Models.Count}/{Props.ModelNames.Length}");
        foreach (int idx in Ints(list))
        {
            boot.TestStart(0, idx);
            yield return Frames(5);
            boot.TestQuiet();
            yield return new WaitForSeconds(1f);
            Transform h = boot.PlayerTransform;
            float g = GroundHeight.Y(h.position);
            Note($"stage {idx} {boot.TestStageName}: ground {GroundHeight.Lowest:0.0}..  hero y {h.position.y:0.00} ground under {g:0.00}");
            yield return Shot($"tr_{idx}_start");
            // Walk somewhere hilly and see that the hero stands on the slope (not floating, not sunk).
            float worst = 0f;
            for (int k = 0; k < 3; k++)
            {
                Vector3 best = boot.TestMidPoint;
                float bestH = -1f;
                for (int tries = 0; tries < 30; tries++)
                {
                    Vector3 p = boot.TestMidPoint;
                    float slope = Mathf.Abs(GroundHeight.Y(p + Vector3.right * 3f) - GroundHeight.Y(p - Vector3.right * 3f)) + Mathf.Abs(GroundHeight.Y(p));
                    if (slope > bestH) { bestH = slope; best = p; }
                }
                boot.TestGoto(best);
                yield return new WaitForSeconds(0.8f);
                PlayerController.TestKeys = new Vector2(0.7f, 0.7f);
                yield return new WaitForSeconds(1.2f);
                PlayerController.TestKeys = null;
                yield return new WaitForSeconds(0.4f);
                float gap = h.position.y - GroundHeight.Y(h.position);
                worst = Mathf.Max(worst, Mathf.Abs(gap - 1f));
                Note($"   at {h.position.x:0},{h.position.z:0}: ground {GroundHeight.Y(h.position):0.00} hero {h.position.y:0.00} (gap {gap:0.00})");
                yield return Shot($"tr_{idx}_hill{k}");
            }
            Check($"stage {idx}: hero stays on the rolling ground", worst < 0.6f, $"worst {worst:0.00}");
        }
    }

    IEnumerator BuildingsPart(string list)
    {
        foreach (int idx in Ints(list))
        {
            boot.TestStart(1, idx);
            yield return Frames(5);
            FindFirstObjectByType<EnemySpawner>().paused = true;       // not TestQuiet: that clears the lurkers too
            ui.SendMessage("Resume", SendMessageOptions.DontRequireReceiver);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.8f);
            int n = GameBootstrap.Buildings.Count;
            Check($"stage {idx}: buildings you can enter", n >= 2, $"{n}");
            if (n == 0) continue;
            Building b = GameBootstrap.Buildings[0];
            Note($"   building at {b.lot.center} size {b.lot.width}x{b.lot.height} door {b.door} lurkers {b.lurkers.Count} box {(b.box ? "yes" : "no")}");
            {
                StageGrid g = StageGrid.Active;
                Vector3 c0 = new Vector3(b.lot.center.x, 0f, b.lot.center.y);
                Vector3 dc = c0 + new Vector3(b.door.x * (b.lot.width * 0.5f - 1f), 0f, b.door.y * (b.lot.height * 0.5f - 1f));
                Vector3 oc = c0 + new Vector3(b.door.x * (b.lot.width * 0.5f + 1f), 0f, b.door.y * (b.lot.height * 0.5f + 1f));
                Note($"   nav centre {g.Nav(c0)} {g.At(c0)} | door {g.Nav(dc)} {g.At(dc)} | outside {g.Nav(oc)} {g.At(oc)}");
                foreach (Collider col in Physics.OverlapBox(dc + Vector3.up * 1f, new Vector3(1f, 0.8f, 1f)))
                    Note($"   at the door: {col.name} (parent {(col.transform.parent ? col.transform.parent.name : "-")}) layer {col.gameObject.layer}");
            }
            Vector3 outside = new Vector3(b.lot.center.x + b.door.x * (b.lot.width * 0.5f + 4f), 0f, b.lot.center.y + b.door.y * (b.lot.height * 0.5f + 4f));
            boot.TestGoto(outside);
            yield return new WaitForSeconds(1f);
            int asleep = 0;
            foreach (EnemyAI e in b.lurkers) if (e && e.dormant) asleep++;
            Check("   lurkers wait while the hero is outside", asleep == b.lurkers.Count, $"{asleep}/{b.lurkers.Count}");
            yield return Shot($"bd_{idx}_outside");
            // Walk in through the door.
            Transform h = boot.PlayerTransform;
            Vector3 inside = new Vector3(b.lot.center.x, 0f, b.lot.center.y);
            PlayerController.TestKeys = null;
            boot.Controller.SendMessage("MoveTo", GroundHeight.At(inside), SendMessageOptions.DontRequireReceiver);
            float wait = 0f;
            while (!b.HeroInside && wait < 6f) { wait += Time.deltaTime; yield return null; }
            if (!b.HeroInside) { Note("   walking did not get in (no MoveTo?), teleporting"); boot.TestGoto(inside); yield return new WaitForSeconds(0.5f); }
            yield return new WaitForSeconds(0.6f);
            int awake = 0;
            foreach (EnemyAI e in b.lurkers) if (e && !e.dormant) awake++;
            Check("   inside: the roof lifts and the lurkers wake", b.HeroInside && awake == b.lurkers.Count, $"inside {b.HeroInside} awake {awake}/{b.lurkers.Count}");
            yield return Shot($"bd_{idx}_inside");
            Check("   the strongbox is inside the walls", b.box && b.lot.Contains(new Vector2(b.box.transform.position.x, b.box.transform.position.z)), "");
            boot.TestQuiet();
            Check($"stage {idx}: the lot is level", Mathf.Abs(GroundHeight.Y(new Vector3(b.lot.center.x, 0f, b.lot.center.y))) < 0.05f, "");
        }
    }

    IEnumerator Ai()
    {
        boot.TestStart(0, 3);
        yield return Frames(5);
        boot.TestQuiet();
        Transform h = boot.PlayerTransform;
        Health hp = h.GetComponent<Health>();
        hp.SetMax(1e7f);
        EnemySpawner sp = FindFirstObjectByType<EnemySpawner>();
        var crowd = new List<EnemyAI>();
        for (int i = 0; i < 9; i++)
        {
            Vector3 p = h.position + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * (9f + i * 0.4f);
            crowd.Add(sp.SpawnMinion(GroundHeight.At(boot.TestMidPoint * 0f + p, 1f)));
        }
        int maxClose = 0;
        float spreadSum = 0f; int samples = 0;
        for (float t = 0f; t < 10f; t += 0.25f)
        {
            yield return new WaitForSeconds(0.25f);
            int close = 0;
            var angles = new List<float>();
            foreach (EnemyAI e in crowd)
            {
                if (!e || e.IsDead) continue;
                Vector3 d = e.transform.position - h.position; d.y = 0f;
                if (d.magnitude < 2.2f) close++;
                if (d.magnitude < 7f) angles.Add(Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg);
            }
            maxClose = Mathf.Max(maxClose, close);
            if (angles.Count >= 4 && t > 4f)
            {
                // How much of the circle round the hero is covered: the largest empty arc, the smaller the better.
                angles.Sort();
                float gap = 360f - (angles[angles.Count - 1] - angles[0]);
                for (int i = 1; i < angles.Count; i++) gap = Mathf.Max(gap, angles[i] - angles[i - 1]);
                spreadSum += gap; samples++;
            }
            if (Mathf.Abs(t - 6f) < 0.01f) yield return Shot("ai_ring");
        }
        Check("only a few possessed at the hero's throat at once", maxClose <= EnemyAI.MaxAttackers + 1, $"max close {maxClose}, slots {EnemyAI.MaxAttackers}");
        Check("they spread round the hero instead of one line", samples > 0 && spreadSum / samples < 170f, samples > 0 ? $"largest empty arc {spreadSum / samples:0} deg" : "no samples");
        Check("the hero took hits (swings land)", hp.Current < hp.maxHealth, $"{hp.maxHealth - hp.Current:0} damage");
        // An ambush on a live stage.
        foreach (EnemyAI e in crowd) if (e) Destroy(e.gameObject);
        yield return null;
        boot.TestFight();
        int before = EnemySpawner.Ambushes;
        EnemySpawner.TuneInterval = 0.5f;
        sp = FindFirstObjectByType<EnemySpawner>();
        if (sp) sp.nextAmbush = 0f;
        float w = 0f;
        while (EnemySpawner.Ambushes == before && w < 25f) { w += Time.deltaTime; yield return null; }
        Check("an ambush springs from cracks round the hero", EnemySpawner.Ambushes > before, $"after {w:0.0} s");
        yield return new WaitForSeconds(1.2f);
        yield return Shot("ai_ambush");
        boot.TestQuiet();
    }
}
#endif
