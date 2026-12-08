using System.Collections.Generic;
using UnityEngine;

// Where to go. Everything the player has been asked to do on a stage is a waypoint with a label:
//   1, 2, 3 ...   the stage's own mission, in the order it lies along the way (stage 1: the Rift Engine, then the lodge)
//   BOSS          the stage's boss, once it has come
//   EXIT          the way out, once it is open
//   S1, S2        Ada's side jobs
//   J1, J2 ...    jobs taken from the shopkeepers that send the hero to a place
// GameUI draws them on the full map and the minimap, lists them beside the full map, and points an arrow on the minimap
// at the next one (Next), so the player always knows the general way to walk without opening the map.
public class Waypoint
{
    public string label, title;
    public Vector3 at;
    public Color color;
    public bool main;       // part of the stage's own mission
}

public partial class GameBootstrap
{
    readonly List<Waypoint> waypoints = new List<Waypoint>();
    float waypointsAt = -10f;
    Waypoint nextWaypoint;

    static readonly Color WayMain = new Color(1f, 0.82f, 0.3f), WayExit = new Color(0.45f, 0.9f, 1f), WayBoss = new Color(1f, 0.3f, 0.25f);

    public IReadOnlyList<Waypoint> Waypoints { get { RefreshWaypoints(); return waypoints; } }
    // The one the minimap's arrow points at: the first of the mission still to do, else the boss, else the way out.
    public Waypoint NextWaypoint { get { RefreshWaypoints(); return nextWaypoint; } }

    void RefreshWaypoints()
    {
        if (Time.unscaledTime - waypointsAt < 0.25f) return;
        waypointsAt = Time.unscaledTime;
        waypoints.Clear();
        nextWaypoint = null;
        if (!player || stage == null || InTown) return;

        void Add(string label, string title, Vector3 at, Color color, bool main) =>
            waypoints.Add(new Waypoint { label = label, title = title, at = at, color = color, main = main });

        if (StoryStage)
        {
            if (riftEngine && !riftEngine.IsDead) Add("1", "Destroy the Rift Engine", riftEngine.transform.position, WayMain, true);
            if (!StoryDone(StoryHeraldDown))
            {
                Vector3 at = lodge ? new Vector3(lodge.lot.center.x, 0f, lodge.lot.center.y) : herald ? herald.transform.position : ExitPoint;
                Add("2", riftEngine && !riftEngine.IsDead ? "The Order's lodge (sealed until the engine falls)" : "The Order's lodge: the First Herald", at, WayMain, true);
            }
        }
        else if (UsesObjectives && !guardianSpawned && !exitOpen)
        {
            for (int i = 0; i < objectiveSpots.Count; i++)
            {
                if ((objectivesDone & (1 << i)) != 0) continue;
                StageObjective o = i < objectives.Count ? objectives[i] : null;
                Vector3 at = o && o.target && !o.target.IsDead ? o.target.transform.position : objectiveSpots[i];   // a hunted man moves
                Add((i + 1).ToString(), objDef.one, at, WayMain, true);
            }
        }
        if (guardian && !guardian.IsDead) Add("BOSS", stage.guardian, guardian.transform.position, WayBoss, true);
        if (exitOpen && exitPortal) Add("EXIT", stage.side ? "The way out" : "The portal onward", exitPortal.transform.position, WayExit, true);

        int side = 0;
        foreach (Quest q in quests)
        {
            side++;
            if (!q.done) Add("S" + side, Title(q.title), q.at, QuestBlue, false);
        }
        int job = 0;
        foreach (NpcJob j in npcJobs)
        {
            if (j == null) continue;
            job++;
            if (j.state == NpcJob.Active && j.hasPlace) Add("J" + job, j.title, j.at, NpcJob.Tint, false);
        }

        foreach (Waypoint w in waypoints) if (w.main) { nextWaypoint = w; break; }
        if (nextWaypoint == null && waypoints.Count > 0) nextWaypoint = waypoints[0];
    }

    static string Title(string caps) => string.IsNullOrEmpty(caps) ? "" : char.ToUpper(caps[0]) + caps.Substring(1).ToLower();
}
