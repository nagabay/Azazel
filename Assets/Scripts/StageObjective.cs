using System;
using UnityEngine;

// Every stage after the first ends the way stage 1 does (story, Nov 29): a few of the Order's works to break, free or shut
// first (altars, pumps, speaker towers, trucks...), and only when the last one goes does the stage's boss come. Ada briefs
// it in the safe zone (Story1.cs). Three kinds:
//   Break    - a structure the hero hits like an enemy (an EnemyAI that never moves). The red bar shows it while near.
//   Interact - a spot the hero stands on for a few seconds (put out a candle, open a hold, lock a control room).
//   Hunt     - a named enemy who carries what is needed (a stockroom key, the Advocate himself).
// The look of each is built here from simple shapes in the game's low-poly line, tinted by its def.
public enum ObjectiveKind { Break, Interact, Hunt }
public enum ObjectiveLook { Altar, Crane, Candle, Pump, Sigil, Mill, Speaker, Font, Truck, Console, Pylon, Vault, Vat, Dish, Barricade, Hold, Manager, Advocate }

public class ObjectiveDef
{
    public string one;           // "Offering Altar"
    public string task;          // objective line: "Break the offering altars"
    public int count;
    public ObjectiveKind kind;
    public ObjectiveLook look;
    public Color color;
    public string doneTitle, doneLine;   // the banner when the last one goes

    static ObjectiveDef D(string one, string task, int count, ObjectiveKind kind, ObjectiveLook look, Color c, string title, string line) =>
        new ObjectiveDef { one = one, task = task, count = count, kind = kind, look = look, color = c, doneTitle = title, doneLine = line };

    static readonly Color Violet = new Color(0.7f, 0.3f, 1f), Red = new Color(1f, 0.3f, 0.2f), Amber = new Color(1f, 0.65f, 0.2f),
        Green = new Color(0.45f, 0.95f, 0.4f), Teal = new Color(0.3f, 0.9f, 0.85f), Blue = new Color(0.35f, 0.6f, 1f), Gold = new Color(1f, 0.82f, 0.3f);

    // Stage index -> its end mission (null: stage 1 has its own story, Story1.cs). The design doc's table, as built.
    public static readonly ObjectiveDef[] ByStage =
    {
        null,
        D("Offering Altar", "Break the offering altars round the old platform", 3, ObjectiveKind.Break, ObjectiveLook.Altar, Violet, "THE OFFERINGS ARE BROKEN", "THE TUNNEL MOTHER COMES UP HUNGRY"),
        D("Crane Anchor", "Cut the crane anchors holding the first gate open", 3, ObjectiveKind.Break, ObjectiveLook.Crane, Amber, "THE CRANES FALL", "THE FIRST GATE SHUDDERS. SOMETHING IS BORN IN THE TOWER"),
        D("Sleeper Candle", "Put out the candles in the sleeper homes", 5, ObjectiveKind.Interact, ObjectiveLook.Candle, Gold, "THE STREET WAKES UP ANGRY", "THE NEIGHBOR IS COMING TO COMPLAIN"),
        D("Store Manager", "Take the stockroom keys from the store managers", 3, ObjectiveKind.Hunt, ObjectiveLook.Manager, Amber, "THE STOCKROOM IS OPEN", "THE MANAGER ON DUTY WILL SEE YOU NOW"),
        D("Pump Station", "Blow the pump stations feeding the gate", 3, ObjectiveKind.Break, ObjectiveLook.Pump, Red, "THE GATE STARVES", "WHATEVER LIVES IN THE TANKS COMES UP FOR AIR"),
        D("Roadblock", "Break the Order's roadblocks in Elm Falls", 3, ObjectiveKind.Break, ObjectiveLook.Barricade, Blue, "ELM FALLS IS OPEN", "THE SHERIFF RIDES OUT TO MAKE AN EXAMPLE OF YOU"),
        D("Crop Sigil", "Burn the crop circles plowed into the oath", 4, ObjectiveKind.Interact, ObjectiveLook.Sigil, Gold, "THE OATH IS BURNED OUT OF THE FIELDS", "THE HARVESTER COMES TO FIX HIS HANDWRITING"),
        D("Mill Head", "Jam the mill heads spreading rift ash", 3, ObjectiveKind.Break, ObjectiveLook.Mill, Teal, "THE ASH STOPS FALLING", "THE SCARECROW KING CLIMBS DOWN FROM HIS POLE"),
        D("Speaker Tower", "Silence the speaker towers preaching to the swamp", 3, ObjectiveKind.Break, ObjectiveLook.Speaker, Green, "THE SERMON STOPS", "THE GATOR WITCH RISES FROM THE RIVER"),
        D("Cargo Hold", "Open the riverboat holds and free the recruits", 3, ObjectiveKind.Interact, ObjectiveLook.Hold, Blue, "THE RECRUITS ARE FREE", "THE DROWNED CAPTAIN LEAVES HIS DECK"),
        D("Oath Font", "Break the fonts of oath water", 3, ObjectiveKind.Break, ObjectiveLook.Font, Teal, "THE OATH WATER RUNS DRY", "THE PREACHER OF THE PIT SAYS THE NAME"),
        D("Order Truck", "Stop the trucks carrying army rifles west", 3, ObjectiveKind.Break, ObjectiveLook.Truck, Amber, "THE CONVOY IS DOWN", "SOMEONE IS STANDING BY THE ROAD WITH HIS THUMB OUT"),
        D("Control Room", "Lock down the dam's control rooms", 3, ObjectiveKind.Interact, ObjectiveLook.Console, Blue, "THE FLOODGATES HOLD", "THE SPILLWAY HORROR WAKES IN THE DRY CHANNEL"),
        D("Sealing Pylon", "Raise the sealing pylons round the Dudael shaft", 3, ObjectiveKind.Interact, ObjectiveLook.Pylon, Teal, "THE SHAFT IS SEALED", "SUBJECT ONE HAS NOWHERE LEFT TO HIDE"),
        D("Blessing Vat", "Smash the blessing vats of oath wine", 3, ObjectiveKind.Break, ObjectiveLook.Vat, Red, "THE SHIPMENT IS RUINED", "THE VINTNER WALKS OUT OF HIS CELLAR"),
        D("Relay Dish", "Take down the relay dishes airing the case", 3, ObjectiveKind.Break, ObjectiveLook.Dish, Violet, "THE BROADCAST IS DEAD", "THE PRODUCER COMES DOWN TO SEE WHO PULLED THE PLUG"),
        D("The High Advocate", "Get past the High Advocate at the gate", 1, ObjectiveKind.Hunt, ObjectiveLook.Advocate, Violet, "THE ADVOCATE HAS FALLEN", "THE LAST PAGE OPENS"),
        D("Counting Room", "Break the casino's counting rooms", 3, ObjectiveKind.Break, ObjectiveLook.Vault, Gold, "THE BANK IS BROKEN", "THE HOUSE NEVER LOSES. UNTIL NOW"),
    };

    public static ObjectiveDef For(int stageIndex) => stageIndex >= 0 && stageIndex < ByStage.Length ? ByStage[stageIndex] : null;
}

public class StageObjective : MonoBehaviour
{
    public ObjectiveDef def;
    public int index;
    public Action<StageObjective> onDone;
    public bool Done { get; private set; }
    public EnemyAI target;               // Break/Hunt: the enemy to put down
    public Transform hero;
    public EnemySpawner spawner;
    Health health;
    Vector3 home;
    float nextCall = 6f, nextHum, standing;
    GameObject ring;
    TextMesh prompt;
    const float InteractTime = 2.5f, InteractReach = 2.6f;

    // A structure to break: an enemy that never moves or swings, so every weapon and skill works on it.
    public static StageObjective CreateBreak(ObjectiveDef def, int index, Vector3 at, Transform hero, EnemySpawner spawner, float guardianHealth)
    {
        GameObject g = new GameObject(def.one);
        g.transform.position = at + Vector3.up * 1.2f;
        CharacterController cc = g.AddComponent<CharacterController>();
        cc.height = 2.4f;
        cc.radius = 1.3f;
        Health h = g.AddComponent<Health>();
        float baseHp = spawner ? spawner.BaseHealth : 60f;
        h.SetMax(baseHp * Mathf.Max(4f, guardianHealth * 1.1f));
        h.armor = 60f;
        h.showDamageNumbers = true;
        EnemyAI ai = g.AddComponent<EnemyAI>();
        ai.target = hero;
        ai.speed = 0f;
        ai.noMelee = true;
        ai.damage = 0f;
        ai.mass = 50f;
        ai.boss = true;
        ai.attackRange = 0f;
        StageObjective o = g.AddComponent<StageObjective>();
        o.Setup(def, index, hero, spawner);
        o.target = ai;
        o.health = h;
        o.home = g.transform.position;
        Transform look = new GameObject("Model").transform;
        look.SetParent(g.transform, false);
        look.position = at;
        BuildLook(def.look, look, at, def.color);
        Props.PointLight(g.transform, at + Vector3.up * 2.4f, def.color, 2f, 10f);
        h.OnDeath += _ => o.Finish();
        return o;
    }

    // A spot to stand on for a few seconds.
    public static StageObjective CreateInteract(ObjectiveDef def, int index, Vector3 at, Transform hero, EnemySpawner spawner, Transform parent)
    {
        GameObject g = new GameObject(def.one);
        g.transform.SetParent(parent, true);
        g.transform.position = at;
        StageObjective o = g.AddComponent<StageObjective>();
        o.Setup(def, index, hero, spawner);
        o.home = at;
        BuildLook(def.look, g.transform, at, def.color);
        o.ring = Props.Part(g.transform, PrimitiveType.Cylinder, at + Vector3.up * 0.04f, new Vector3(InteractReach * 2f, 0.02f, InteractReach * 2f), def.color * 0.6f, false, 1.2f);
        Props.PointLight(g.transform, at + Vector3.up * 2f, def.color, 1.6f, 8f);
        o.prompt = new GameObject("Prompt").AddComponent<TextMesh>();
        o.prompt.transform.SetParent(g.transform, false);
        o.prompt.transform.position = at + Vector3.up * 3f;
        o.prompt.font = UIKit.font;
        o.prompt.GetComponent<MeshRenderer>().material = UIKit.font.material;
        o.prompt.anchor = TextAnchor.MiddleCenter;
        o.prompt.alignment = TextAlignment.Center;
        o.prompt.fontSize = 44;
        o.prompt.characterSize = 0.04f;
        o.prompt.color = def.color;
        o.prompt.text = def.one.ToUpper() + "\n<size=30>STAND HERE</size>";
        o.prompt.richText = true;
        o.prompt.gameObject.AddComponent<FaceCamera>();
        return o;
    }

    // A named enemy who carries it.
    public static StageObjective CreateHunt(ObjectiveDef def, int index, EnemyAI carrier, Transform hero, EnemySpawner spawner)
    {
        StageObjective o = carrier.gameObject.AddComponent<StageObjective>();
        o.Setup(def, index, hero, spawner);
        o.target = carrier;
        o.home = carrier.transform.position;
        Health h = carrier.GetComponent<Health>();
        o.health = h;
        if (h) h.OnDeath += _ => o.Finish();
        return o;
    }

    void Setup(ObjectiveDef d, int i, Transform h, EnemySpawner s) { def = d; index = i; hero = h; spawner = s; }

    void Finish()
    {
        if (Done) return;
        Done = true;
        onDone?.Invoke(this);
    }

    // Marks it done without the event (a save says it already was).
    public void MarkDoneSilently()
    {
        Done = true;
        if (target) Destroy(target.gameObject);
        else Destroy(gameObject);
    }

    void LateUpdate()
    {
        if (Done || !hero) return;
        float d = Vector3.Distance(hero.position, home);
        if (def.kind == ObjectiveKind.Break)
        {
            if (!health || health.IsDead) return;
            transform.position = home;
            transform.rotation = Quaternion.identity;
            if (Time.time >= nextHum) { nextHum = Time.time + 2.6f; Effects.Ring(home - Vector3.up * 1.15f, 2.6f, def.color, 0.45f); }
            // Calls a possessed or two while the hero is near, so it is never a free hit.
            if (spawner && d < 30f && Time.time >= nextCall)
            {
                float hurt = 1f - health.Current / Mathf.Max(1f, health.maxHealth);
                nextCall = Time.time + Mathf.Lerp(9f, 5f, hurt);
                if (EnemyAI.ActiveCount <= EnemySpawner.TuneMaxAlive + 2)
                {
                    Vector3 p = home + Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * 5f;
                    if (StageGrid.Active == null || StageGrid.Active.Walkable(p))
                    {
                        EnemyAI e = spawner.SpawnMinion(GroundHeight.At(p, 1f));
                        if (e) CombatFx.Rise(p, def.color, 8, 0.5f);
                    }
                }
            }
        }
        else if (def.kind == ObjectiveKind.Interact)
        {
            Vector3 flat = hero.position - home; flat.y = 0f;
            bool near = flat.magnitude < InteractReach;
            standing = near ? standing + Time.deltaTime : Mathf.Max(0f, standing - Time.deltaTime * 2f);
            float k = standing / InteractTime;
            if (ring) ring.transform.localScale = new Vector3(InteractReach * 2f * (1f - 0.6f * k), 0.02f, InteractReach * 2f * (1f - 0.6f * k));
            if (prompt) prompt.text = def.one.ToUpper() + (near ? $"\n<size=30>{Mathf.RoundToInt(k * 100f)}%</size>" : "\n<size=30>STAND HERE</size>");
            if (standing >= InteractTime)
            {
                CombatFx.Rise(home, def.color, 20, 1f);
                Effects.Ring(home, 4f, def.color, 0.6f);
                Finish();
                Destroy(gameObject, 0.1f);
            }
        }
    }

    // ---------------- Looks ----------------
    // Simple shapes in the game's low-poly line. `at` is the ground point; everything stands on it.
    static readonly Color Steel = new Color(0.28f, 0.29f, 0.32f), Dark = new Color(0.14f, 0.14f, 0.16f), Wood = new Color(0.42f, 0.3f, 0.2f),
        Stone = new Color(0.45f, 0.43f, 0.42f), Cloth = new Color(0.25f, 0.12f, 0.3f), White = new Color(0.85f, 0.84f, 0.8f);

    static void P(Transform t, PrimitiveType k, Vector3 at, Vector3 pos, Vector3 scale, Color c, float glow = 0f, Vector3 euler = default) =>
        Props.Part(t, k, at + pos, scale, c, false, glow, euler);

    public static void BuildLook(ObjectiveLook look, Transform t, Vector3 at, Color c)
    {
        var Cube = PrimitiveType.Cube; var Cyl = PrimitiveType.Cylinder; var Sph = PrimitiveType.Sphere;
        switch (look)
        {
            case ObjectiveLook.Altar:
                P(t, Cube, at, new Vector3(0f, 0.5f, 0f), new Vector3(2.2f, 1f, 1.2f), Stone);
                P(t, Cube, at, new Vector3(0f, 1.05f, 0f), new Vector3(2.4f, 0.12f, 1.4f), Cloth);
                for (int i = -1; i <= 1; i++) P(t, Cyl, at, new Vector3(i * 0.7f, 1.35f, 0f), new Vector3(0.12f, 0.2f, 0.12f), White, 0f);
                for (int i = -1; i <= 1; i++) P(t, Sph, at, new Vector3(i * 0.7f, 1.62f, 0f), Vector3.one * 0.1f, c, 4f);
                P(t, Sph, at, new Vector3(0f, 2.2f, 0f), Vector3.one * 0.5f, c, 3f);
                break;
            case ObjectiveLook.Crane:
                P(t, Cube, at, new Vector3(0f, 0.3f, 0f), new Vector3(2.4f, 0.6f, 2.4f), Stone);
                P(t, Cube, at, new Vector3(0f, 1.6f, 0f), new Vector3(0.5f, 2.2f, 0.5f), new Color(0.85f, 0.6f, 0.1f));
                P(t, Cyl, at, new Vector3(0f, 2.9f, 0f), new Vector3(0.9f, 0.25f, 0.9f), Steel, 0f, new Vector3(90f, 0f, 0f));
                P(t, Cube, at, new Vector3(0.9f, 3.5f, 0f), new Vector3(2.2f, 0.08f, 0.08f), Dark, 0f, new Vector3(0f, 0f, 35f));
                P(t, Sph, at, new Vector3(0f, 2.9f, 0.3f), Vector3.one * 0.35f, c, 3f);
                break;
            case ObjectiveLook.Candle:
                P(t, Cube, at, new Vector3(0f, 0.5f, 0f), new Vector3(0.7f, 1f, 0.7f), Wood);
                P(t, Cyl, at, new Vector3(0f, 1.25f, 0f), new Vector3(0.18f, 0.25f, 0.18f), White);
                P(t, Sph, at, new Vector3(0f, 1.6f, 0f), new Vector3(0.12f, 0.2f, 0.12f), c, 5f);
                break;
            case ObjectiveLook.Pump:
                P(t, Cube, at, new Vector3(0f, 0.25f, 0f), new Vector3(2.6f, 0.5f, 1.6f), Dark);
                P(t, Cyl, at, new Vector3(-0.5f, 1.2f, 0f), new Vector3(1.2f, 0.8f, 1.2f), new Color(0.6f, 0.15f, 0.12f));
                P(t, Cyl, at, new Vector3(0.8f, 1.6f, 0f), new Vector3(0.25f, 1.2f, 0.25f), Steel);
                P(t, Cube, at, new Vector3(0.2f, 2.7f, 0f), new Vector3(1.6f, 0.2f, 0.25f), Steel, 0f, new Vector3(0f, 0f, -12f));
                P(t, Sph, at, new Vector3(-0.5f, 2.1f, 0f), Vector3.one * 0.4f, c, 3f);
                break;
            case ObjectiveLook.Sigil:
                P(t, Cyl, at, new Vector3(0f, 0.03f, 0f), new Vector3(4.5f, 0.02f, 4.5f), new Color(0.55f, 0.45f, 0.2f));
                P(t, Cube, at, new Vector3(0f, 0.06f, 0f), new Vector3(4f, 0.03f, 0.25f), c, 1.5f, new Vector3(0f, 30f, 0f));
                P(t, Cube, at, new Vector3(0f, 0.06f, 0f), new Vector3(4f, 0.03f, 0.25f), c, 1.5f, new Vector3(0f, -30f, 0f));
                P(t, Cube, at, new Vector3(0f, 0.9f, 0f), new Vector3(0.12f, 1.8f, 0.12f), Wood);
                P(t, Sph, at, new Vector3(0f, 1.9f, 0f), Vector3.one * 0.3f, c, 3f);
                break;
            case ObjectiveLook.Mill:
                P(t, Cyl, at, new Vector3(0f, 1.2f, 0f), new Vector3(1.4f, 1.2f, 1.4f), Wood);
                P(t, Cube, at, new Vector3(0f, 2.6f, -0.8f), new Vector3(0.18f, 3.2f, 0.1f), White, 0f, new Vector3(0f, 0f, 45f));
                P(t, Cube, at, new Vector3(0f, 2.6f, -0.8f), new Vector3(0.18f, 3.2f, 0.1f), White, 0f, new Vector3(0f, 0f, -45f));
                P(t, Sph, at, new Vector3(0f, 2.6f, -0.9f), Vector3.one * 0.35f, c, 3f);
                break;
            case ObjectiveLook.Speaker:
                P(t, Cube, at, new Vector3(0f, 2f, 0f), new Vector3(0.2f, 4f, 0.2f), Steel);
                P(t, Cube, at, new Vector3(0f, 3.6f, 0.3f), new Vector3(1.1f, 0.7f, 0.6f), Dark);
                P(t, Cyl, at, new Vector3(0f, 3.6f, 0.62f), new Vector3(0.5f, 0.04f, 0.5f), c, 2.5f, new Vector3(90f, 0f, 0f));
                P(t, Cube, at, new Vector3(0f, 2.6f, 0.3f), new Vector3(1.1f, 0.7f, 0.6f), Dark);
                P(t, Cyl, at, new Vector3(0f, 2.6f, 0.62f), new Vector3(0.5f, 0.04f, 0.5f), c, 2.5f, new Vector3(90f, 0f, 0f));
                break;
            case ObjectiveLook.Font:
                P(t, Cyl, at, new Vector3(0f, 0.45f, 0f), new Vector3(0.6f, 0.45f, 0.6f), Stone);
                P(t, Cyl, at, new Vector3(0f, 1f, 0f), new Vector3(1.6f, 0.15f, 1.6f), Stone);
                P(t, Cyl, at, new Vector3(0f, 1.12f, 0f), new Vector3(1.3f, 0.04f, 1.3f), c, 2f);
                P(t, Sph, at, new Vector3(0f, 1.8f, 0f), Vector3.one * 0.35f, c, 3f);
                break;
            case ObjectiveLook.Truck:
                P(t, Cube, at, new Vector3(0f, 0.9f, -0.6f), new Vector3(2f, 1.6f, 3.2f), new Color(0.3f, 0.33f, 0.22f));
                P(t, Cube, at, new Vector3(0f, 0.75f, 1.6f), new Vector3(2f, 1.3f, 1.3f), new Color(0.25f, 0.27f, 0.18f));
                for (int i = 0; i < 4; i++)
                    P(t, Cyl, at, new Vector3(i < 2 ? -1f : 1f, 0.4f, (i % 2 == 0) ? -1.3f : 1.4f), new Vector3(0.8f, 0.15f, 0.8f), Dark, 0f, new Vector3(0f, 0f, 90f));
                P(t, Cube, at, new Vector3(0f, 1.75f, -0.6f), new Vector3(1.2f, 0.06f, 0.6f), c, 2f);
                break;
            case ObjectiveLook.Console:
                P(t, Cube, at, new Vector3(0f, 0.6f, 0f), new Vector3(1.6f, 1.2f, 0.8f), Steel);
                P(t, Cube, at, new Vector3(0f, 1.25f, 0.1f), new Vector3(1.4f, 0.1f, 0.6f), Dark, 0f, new Vector3(-25f, 0f, 0f));
                P(t, Cube, at, new Vector3(0f, 1.32f, 0.12f), new Vector3(1.1f, 0.02f, 0.4f), c, 2.5f, new Vector3(-25f, 0f, 0f));
                P(t, Cube, at, new Vector3(0f, 1.9f, -0.35f), new Vector3(1.4f, 0.8f, 0.08f), Dark);
                break;
            case ObjectiveLook.Pylon:
                P(t, Cube, at, new Vector3(0f, 0.2f, 0f), new Vector3(1.6f, 0.4f, 1.6f), Steel);
                P(t, Cube, at, new Vector3(0f, 1.8f, 0f), new Vector3(0.5f, 3f, 0.5f), Dark, 0f, new Vector3(0f, 45f, 0f));
                P(t, Cube, at, new Vector3(0f, 1.8f, 0f), new Vector3(0.56f, 2.6f, 0.12f), c, 2.5f, new Vector3(0f, 45f, 0f));
                P(t, Sph, at, new Vector3(0f, 3.5f, 0f), Vector3.one * 0.35f, c, 3f);
                break;
            case ObjectiveLook.Vault:
                P(t, Cube, at, new Vector3(0f, 1f, 0f), new Vector3(2f, 2f, 1.4f), Steel);
                P(t, Cyl, at, new Vector3(0f, 1f, 0.72f), new Vector3(1.2f, 0.05f, 1.2f), Dark, 0f, new Vector3(90f, 0f, 0f));
                P(t, Cyl, at, new Vector3(0f, 1f, 0.76f), new Vector3(0.4f, 0.05f, 0.4f), c, 3f, new Vector3(90f, 0f, 0f));
                P(t, Cube, at, new Vector3(0f, 2.1f, 0f), new Vector3(2.1f, 0.15f, 1.5f), c * 0.7f, 1f);
                break;
            case ObjectiveLook.Vat:
                P(t, Cyl, at, new Vector3(0f, 0.9f, 0f), new Vector3(1.6f, 0.9f, 1.6f), Wood);
                P(t, Cyl, at, new Vector3(0f, 0.5f, 0f), new Vector3(1.65f, 0.06f, 1.65f), Dark);
                P(t, Cyl, at, new Vector3(0f, 1.4f, 0f), new Vector3(1.65f, 0.06f, 1.65f), Dark);
                P(t, Cyl, at, new Vector3(0f, 1.82f, 0f), new Vector3(1.4f, 0.03f, 1.4f), c, 2f);
                P(t, Sph, at, new Vector3(0f, 2.4f, 0f), Vector3.one * 0.3f, c, 3f);
                break;
            case ObjectiveLook.Dish:
                P(t, Cube, at, new Vector3(0f, 1.4f, 0f), new Vector3(0.3f, 2.8f, 0.3f), Steel);
                P(t, Cyl, at, new Vector3(0f, 3f, 0.2f), new Vector3(2.4f, 0.12f, 2.4f), White, 0f, new Vector3(60f, 0f, 0f));
                P(t, Cube, at, new Vector3(0f, 3.4f, 0.8f), new Vector3(0.06f, 0.06f, 1f), Dark, 0f, new Vector3(-30f, 0f, 0f));
                P(t, Sph, at, new Vector3(0f, 3.6f, 1.2f), Vector3.one * 0.25f, c, 4f);
                break;
            case ObjectiveLook.Barricade:
                P(t, Cube, at, new Vector3(0f, 0.55f, 0f), new Vector3(3.6f, 1.1f, 0.6f), new Color(0.6f, 0.58f, 0.55f));
                P(t, Cube, at, new Vector3(0f, 1.25f, 0f), new Vector3(3.6f, 0.3f, 0.3f), White);
                for (int i = -1; i <= 1; i += 2) P(t, Cube, at, new Vector3(i * 1.4f, 1.25f, 0f), new Vector3(0.5f, 0.31f, 0.32f), c, 2f);
                for (int i = -1; i <= 1; i += 2) P(t, Cyl, at, new Vector3(i * 1.7f, 1.7f, 0f), new Vector3(0.18f, 0.12f, 0.18f), c, 4f);
                break;
            case ObjectiveLook.Hold:
                P(t, Cube, at, new Vector3(0f, 0.9f, 0f), new Vector3(2.2f, 1.8f, 1.6f), new Color(0.3f, 0.32f, 0.38f));
                P(t, Cube, at, new Vector3(0f, 0.9f, 0.82f), new Vector3(1f, 1.5f, 0.04f), Dark);
                P(t, Cube, at, new Vector3(0.3f, 0.9f, 0.86f), new Vector3(0.18f, 0.25f, 0.06f), c, 3f);
                break;
            default:
                P(t, Cube, at, new Vector3(0f, 0.8f, 0f), new Vector3(1.4f, 1.6f, 1.4f), Steel);
                P(t, Sph, at, new Vector3(0f, 2f, 0f), Vector3.one * 0.4f, c, 3f);
                break;
        }
    }
}
