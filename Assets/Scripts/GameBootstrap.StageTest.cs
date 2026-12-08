#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// Development aid for the stage check (StageTest.cs): measurements and pictures of the stage that is loaded. Never part of a build.
public partial class GameBootstrap
{
    public string TestStageName => stage != null ? stage.name : "";
    public Vector3 TestStartPoint => StageStart;
    public Vector3 TestExitPoint => ExitPoint;
    public Vector3 TestMidPoint => grid != null ? grid.RandomOpen() : Vector3.zero;

    // Menus away, nothing hunting the hero.
    public void TestQuiet()
    {
        if (ui) ui.SendMessage("Resume", SendMessageOptions.DontRequireReceiver);
        Time.timeScale = 1f;
        if (spawner) spawner.paused = true;
        ClearEnemies();
    }

    // Menus away and the stage live: enemies come.
    public void TestFight()
    {
        if (ui) ui.SendMessage("Resume", SendMessageOptions.DontRequireReceiver);
        Time.timeScale = 1f;
        if (spawner) spawner.paused = false;
    }

    public void TestGoto(Vector3 p)
    {
        if (!player) return;
        TeleportPlayer(SafePoint(p));
        lastSafe = player.transform.position;
        if (culler) culler.Refresh();
    }

    // Walks the whole stage the way a body would (a capsule tried on a 1 m lattice against every collider, the boundary included)
    // and reports how much can be reached, how far the farthest point is, and whether there is any way out of the stage.
    public string TestReport()
    {
        float keep = culler ? culler.radius : 0f;
        if (culler) { culler.radius = 5000f; culler.Refresh(); }      // everything solid has to be there to be measured
        Physics.SyncTransforms();
        const int L = 424;
        const float O = -212f;
        var depth = new int[L * L];
        var queue = new Queue<int>();
        var buf = new Collider[16];
        bool Blocked(int x, int z)
        {
            Vector3 p = new Vector3(O + x, 0f, O + z);
            int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.62f, p + Vector3.up * 1.5f, 0.42f, buf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!(buf[i] is CharacterController)) return true;
            return false;
        }

        int sx = Mathf.RoundToInt(StageStart.x - O), sz = Mathf.RoundToInt(StageStart.z - O);
        bool startBlocked = Blocked(sx, sz);
        int reached = 0, farthest = 0, outside = 0, deep = 0;
        depth[sz * L + sx] = 1;
        queue.Enqueue(sz * L + sx);
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            int x = i % L, z = i / L;
            reached++;
            farthest = Mathf.Max(farthest, depth[i]);
            Vector3 p = new Vector3(O + x, 0f, O + z);
            if (Mathf.Abs(p.x) > 205f || Mathf.Abs(p.z) > 205f) { outside++; continue; }
            if (!grid.Walkable(p) && grid.Far(p) >= 2) deep++;
            for (int k = 0; k < 4; k++)
            {
                int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = z + (k == 2 ? 1 : k == 3 ? -1 : 0);
                if (nx < 0 || nz < 0 || nx >= L || nz >= L) continue;
                int j = nz * L + nx;
                if (depth[j] != 0 || Blocked(nx, nz)) continue;
                depth[j] = depth[i] + 1;
                queue.Enqueue(j);
            }
        }
        int ex = Mathf.RoundToInt(ExitPoint.x - O), ez = Mathf.RoundToInt(ExitPoint.z - O);
        int exitWalk = depth[ez * L + ex];

        int lights = 0, renderers = world.GetComponentsInChildren<Renderer>(true).Length;
        foreach (Light l in world.GetComponentsInChildren<Light>(true)) lights++;
        int rifts = world.GetComponentsInChildren<Rift>(true).Length;
        int buildingCount = 0;
        foreach (Fadeable f in world.GetComponentsInChildren<Fadeable>(true)) if (f.GetComponent<BoxCollider>() && f.transform.childCount > 0) buildingCount++;

        if (culler) { culler.radius = keep; culler.Refresh(); }
        var sb = new StringBuilder();
        sb.Append($"walkable {grid.WalkableCount * 4} m2 | open {grid.NavCount * 4} m2 | reached on foot {reached} m2");
        sb.Append($" | farthest walk {farthest} m (~{farthest / 6f / 60f:0.0} min at a run) | exit {(exitWalk > 0 ? exitWalk + " m away" : "NOT REACHABLE")}");
        sb.Append($" | way out of the stage: {(outside > 0 ? "YES (" + outside + ")" : "none")} | past the boundary: {deep}");
        sb.Append($" | start {(startBlocked ? "BLOCKED" : "clear")} | boundary boxes {grid.BoundaryBoxes} | rifts {rifts} | models {buildingCount} | objects {world.childCount} | renderers {renderers} | lights {lights}");
        return sb.ToString();
    }

    public void TestSaveMap(string path) => File.WriteAllBytes(path, map.MapTexture.EncodeToPNG());

    // The whole stage from high above, everything switched on, no fog.
    public void TestOverview(string path, int size)
    {
        float keep = culler ? culler.radius : 0f;
        if (culler) { culler.radius = 5000f; culler.Refresh(); }
        bool fog = RenderSettings.fog;
        Color ambient = RenderSettings.ambientLight;
        RenderSettings.fog = false;
        RenderSettings.ambientLight = Color.Lerp(ambient, Color.white, 0.6f);
        GameObject cg = new GameObject("Overview Camera");
        Camera cam = cg.AddComponent<Camera>();
        cam.enabled = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = stage.sky;
        cam.fieldOfView = 50f;
        cam.nearClipPlane = 1f;
        cam.farClipPlane = 2500f;
        cg.transform.position = new Vector3(-235f, 430f, -235f);
        cg.transform.LookAt(new Vector3(-8f, 0f, -8f));
        Shot(cam, path, size, size);
        Destroy(cg);
        RenderSettings.fog = fog;
        RenderSettings.ambientLight = ambient;
        if (culler) { culler.radius = keep; culler.Refresh(); }
    }

    // What the player sees where the hero stands now.
    public void TestZoom(float z) { if (iso) iso.zoom = z; }

    // Dresses the hero in look 1 or 2 of every body slot (0: takes everything off), with an amulet and a ring.
    public void TestGear(int variant)
    {
        if (!Stats) return;
        int style = (int)Stats.hero.style;
        foreach (ItemSlot slot in new[] { ItemSlot.Helm, ItemSlot.Chest, ItemSlot.Gloves, ItemSlot.Boots, ItemSlot.Amulet, ItemSlot.Ring })
        {
            Item it = null;
            if (variant > 0)
                for (int tries = 0; tries < 60; tries++)
                {
                    it = ItemGenerator.Generate(style, Stats.level, 0f, slot, Rarity.Rare);
                    if (slot == ItemSlot.Amulet || slot == ItemSlot.Ring || ItemGenerator.Variant(it) == variant) break;
                }
            Stats.equipped[(int)slot] = it;
        }
        Stats.Changed();
    }

    // A close look at one of the shopkeepers of the safe zone (x: -10 healer, 0 weapons, 10 gear).
    public void TestTownView(string path, float x, float zoom)
    {
        if (!player) return;
        if (x > 5f)
        {
            var sb = new System.Text.StringBuilder();
            foreach (Vendor v in Vendor.All)
                foreach (Renderer r in v.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is MeshRenderer && r.GetComponent<TextMesh>()) continue;
                    Material m = r.sharedMaterial;
                    sb.AppendLine($"{v.displayName} | {r.GetType().Name} {r.name} on={r.enabled && r.gameObject.activeInHierarchy} bounds={r.bounds.center} size={r.bounds.size} scale={r.transform.lossyScale} shader={(m ? m.shader.name : "none")} q={(m ? m.renderQueue : 0)} tex={(m && m.mainTexture ? m.mainTexture.name : "none")}");
                }
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type != LightType.Directional && (l.transform.position - player.transform.position).magnitude < l.range + 3f)
                    sb.AppendLine($"LIGHT {l.name} parent={(l.transform.parent ? l.transform.parent.name : "-")} {l.type} col={l.color} int={l.intensity:0.00} range={l.range:0.0} dist={(l.transform.position - player.transform.position).magnitude:0.0} mode={l.renderMode} on={l.isActiveAndEnabled}");
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) sb.AppendLine($"SUN {l.name} col={l.color} int={l.intensity:0.00} on={l.isActiveAndEnabled}");
            sb.AppendLine("pixelLights " + QualitySettings.pixelLightCount + " ambient " + RenderSettings.ambientLight);
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
                if (r.gameObject.activeInHierarchy) sb.AppendLine($"HERO {r.name} mats={string.Join(",", System.Array.ConvertAll(r.sharedMaterials, m => m ? m.name + "/" + m.shader.name + "/" + (m.HasProperty("_Color") ? m.color.ToString() : "") : "null"))}");
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path), "town_debug.txt"), sb.ToString());
        }
        TeleportPlayer(TownOrigin + new Vector3(x + 2.2f, 1f, 10.5f));
        if (iso) iso.zoom = zoom;
        TestView(path, 1280, 800);
    }

    // Into the safe zone, standing at a spot given from its middle.
    public void TestTownSpot(Vector3 local)
    {
        ArriveInTown();
        TeleportPlayer(TownOrigin + local + Vector3.up);
    }

    public void TestView(string path, int w, int h)
    {
        Camera cam = Camera.main;
        if (!cam || !player) return;
        iso.Snap();
        cam.transform.LookAt(player.transform.position + Vector3.up * 0.5f);
        Shot(cam, path, w, h);
    }

    static void Shot(Camera cam, string path, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24);
        RenderTexture before = cam.targetTexture, active = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = active;
        cam.targetTexture = before;
        File.WriteAllBytes(path, tex.EncodeToJPG(82));
        Destroy(tex);
        rt.Release();
        Destroy(rt);
    }
}
#endif
