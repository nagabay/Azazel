using UnityEngine;

// Which map a stage is (GameBootstrap.Layouts.cs has one plan per value).
public enum Dressing
{
    City, Underpass, Construction,          // Act 1
    Lawns, StripMall, Refinery,             // Act 2
    SmallTown, CornFields, Storm,           // Act 3
    Bayou, Wharf, Chapel,                   // Act 4
    Highway, Dam, SecretBase, Casino,       // Act 5 (+ side quest)
    Vineyard, Estates, MainGate,            // Act 6
}

// One stage of the journey west. 18 stages: 6 regions x 3, plus the casino side quest.
public class StageDef
{
    public int index;
    public int act;                 // 0..5
    public string name;
    public string actName;
    public string townName;
    public Dressing dressing;
    public bool side;               // optional side quest stage
    public bool night;              // street lamps on, dark sky

    public Color ground, road, sidewalk;
    public Color sky;               // fog + camera background
    public Color ambient;
    public Color sun;
    public float sunIntensity;
    public float sunPitch = 45f;
    public float fogStart = 30f, fogEnd = 95f;

    public float buildingChance = 1f;   // chance a lot along the street gets a building
    public int maxStories = 9;
    public int cars = 14;


    public int killGoal = 20;
    public string guardian;             // the boss that comes when the kill goal is met
    public float guardianScale = 1.6f;
    public float guardianHealth = 12f;  // x a normal enemy
    public bool actBoss;                // the last stage of each act

    public int Level => side ? 27 : 1 + index * 2;  // suggested hero level, used by test mode

    public static readonly string[] Acts = { "THE CITY", "THE SUBURBS", "THE HEARTLAND", "THE DEEP SOUTH", "THE DESERT", "THE VALLEY" };
    public static readonly string[] Towns =
    {
        "Halden Tower, 14th Floor", "Lakeview Galleria Mall", "Grain Co-op", "Mama June's Bait Shop", "Coyote Flats Camp", "Mission Bell Winery",
    };

    public const int MainCount = 18;
    // The demo build (Builds/Windows-Demo, made with the AZAZEL_DEMO define) stops after the first two stages.
#if AZAZEL_DEMO
    public const bool Demo = true;
    public const int PlayableCount = 2;
#else
    public const bool Demo = false;
    public const int PlayableCount = MainCount;
#endif
    public const int CasinoIndex = 18;
    public const int CasinoAct = 4;

    public static readonly StageDef[] All = Build();

    static StageDef[] Build()
    {
        var s = new StageDef[19];
        Color nightSky = new Color(0.07f, 0.08f, 0.12f);

        // ---- Act 1: the city (night, neon, rain) ----
        s[0] = new StageDef { name = "Midtown Panic", dressing = Dressing.City, night = true, guardian = "The First Herald",
            ground = new Color(0.16f, 0.17f, 0.15f), road = new Color(0.11f, 0.11f, 0.12f), sidewalk = new Color(0.42f, 0.42f, 0.40f),
            sky = nightSky, ambient = new Color(0.22f, 0.24f, 0.32f), sun = new Color(0.6f, 0.68f, 0.95f), sunIntensity = 0.45f };
        s[1] = new StageDef { name = "Downtown Underpass", dressing = Dressing.Underpass, night = true, guardian = "Tunnel Mother", cars = 22,
            ground = new Color(0.12f, 0.12f, 0.12f), road = new Color(0.08f, 0.08f, 0.09f), sidewalk = new Color(0.3f, 0.3f, 0.3f),
            sky = new Color(0.05f, 0.06f, 0.07f), ambient = new Color(0.16f, 0.18f, 0.22f), sun = new Color(0.5f, 0.6f, 0.8f), sunIntensity = 0.3f,
            fogStart = 18f, fogEnd = 70f };
        s[2] = new StageDef { name = "The Unfinished Tower", dressing = Dressing.Construction, night = true, guardian = "The Tower-Born", actBoss = true,
            buildingChance = 0.7f, ground = new Color(0.2f, 0.18f, 0.15f), road = new Color(0.12f, 0.12f, 0.12f), sidewalk = new Color(0.45f, 0.43f, 0.38f),
            sky = new Color(0.1f, 0.07f, 0.1f), ambient = new Color(0.25f, 0.22f, 0.3f), sun = new Color(0.8f, 0.6f, 0.9f), sunIntensity = 0.45f };

        // ---- Act 2: the suburbs (dusk, fake calm) ----
        Color dusk = new Color(0.45f, 0.32f, 0.35f);
        s[3] = new StageDef { name = "Maple Court", dressing = Dressing.Lawns, guardian = "The Neighbor", buildingChance = 0.55f, maxStories = 2, cars = 10,
            ground = new Color(0.2f, 0.38f, 0.16f), road = new Color(0.2f, 0.2f, 0.21f), sidewalk = new Color(0.62f, 0.6f, 0.56f),
            sky = dusk, ambient = new Color(0.45f, 0.4f, 0.45f), sun = new Color(1f, 0.6f, 0.45f), sunIntensity = 0.8f, sunPitch = 20f, fogStart = 40f, fogEnd = 120f };
        s[4] = new StageDef { name = "Strip Mall Row", dressing = Dressing.StripMall, guardian = "Manager on Duty", buildingChance = 0.75f, maxStories = 2, cars = 26,
            ground = new Color(0.25f, 0.3f, 0.2f), road = new Color(0.17f, 0.17f, 0.18f), sidewalk = new Color(0.55f, 0.54f, 0.5f),
            sky = new Color(0.35f, 0.25f, 0.32f), ambient = new Color(0.4f, 0.35f, 0.42f), sun = new Color(1f, 0.55f, 0.4f), sunIntensity = 0.7f, sunPitch = 15f, fogStart = 40f, fogEnd = 120f };
        s[5] = new StageDef { name = "The Refinery", dressing = Dressing.Refinery, night = true, guardian = "The Thing in the Tanks", actBoss = true, buildingChance = 0.3f, maxStories = 3, cars = 8,
            ground = new Color(0.17f, 0.15f, 0.12f), road = new Color(0.12f, 0.12f, 0.12f), sidewalk = new Color(0.35f, 0.33f, 0.3f),
            sky = new Color(0.18f, 0.1f, 0.06f), ambient = new Color(0.3f, 0.22f, 0.18f), sun = new Color(1f, 0.5f, 0.25f), sunIntensity = 0.4f, fogStart = 25f, fogEnd = 85f };

        // ---- Act 3: the heartland (open skies, storms) ----
        s[6] = new StageDef { name = "Main Street, Elm Falls", dressing = Dressing.SmallTown, guardian = "The Sheriff", buildingChance = 0.7f, maxStories = 2, cars = 9,
            ground = new Color(0.4f, 0.42f, 0.22f), road = new Color(0.22f, 0.22f, 0.22f), sidewalk = new Color(0.6f, 0.57f, 0.5f),
            sky = new Color(0.62f, 0.7f, 0.78f), ambient = new Color(0.55f, 0.55f, 0.55f), sun = new Color(1f, 0.95f, 0.85f), sunIntensity = 1.1f, sunPitch = 55f, fogStart = 50f, fogEnd = 150f };
        s[7] = new StageDef { name = "The Corn Sea", dressing = Dressing.CornFields, guardian = "The Harvester", buildingChance = 0.1f, maxStories = 2, cars = 4,
            ground = new Color(0.45f, 0.4f, 0.2f), road = new Color(0.3f, 0.27f, 0.22f), sidewalk = new Color(0.5f, 0.42f, 0.28f),
            sky = new Color(0.7f, 0.68f, 0.6f), ambient = new Color(0.55f, 0.52f, 0.45f), sun = new Color(1f, 0.9f, 0.7f), sunIntensity = 1.1f, sunPitch = 50f, fogStart = 45f, fogEnd = 140f };
        s[8] = new StageDef { name = "Twister Mill", dressing = Dressing.Storm, guardian = "The Scarecrow King", actBoss = true, guardianScale = 2.2f, buildingChance = 0.35f, maxStories = 3, cars = 6,
            ground = new Color(0.25f, 0.27f, 0.2f), road = new Color(0.18f, 0.18f, 0.19f), sidewalk = new Color(0.4f, 0.4f, 0.38f),
            sky = new Color(0.22f, 0.25f, 0.24f), ambient = new Color(0.3f, 0.33f, 0.33f), sun = new Color(0.75f, 0.85f, 0.85f), sunIntensity = 0.5f, fogStart = 25f, fogEnd = 80f };

        // ---- Act 4: the deep south (heat, fog, folklore) ----
        Color swampSky = new Color(0.32f, 0.36f, 0.28f);
        s[9] = new StageDef { name = "Bayou Landing", dressing = Dressing.Bayou, guardian = "The Gator Witch", buildingChance = 0.25f, maxStories = 2, cars = 4,
            ground = new Color(0.18f, 0.22f, 0.12f), road = new Color(0.25f, 0.22f, 0.18f), sidewalk = new Color(0.35f, 0.3f, 0.22f),
            sky = swampSky, ambient = new Color(0.38f, 0.42f, 0.32f), sun = new Color(1f, 0.85f, 0.55f), sunIntensity = 0.8f, sunPitch = 35f, fogStart = 12f, fogEnd = 60f };
        s[10] = new StageDef { name = "Riverboat Wharf", dressing = Dressing.Wharf, night = true, guardian = "The Drowned Captain", buildingChance = 0.5f, maxStories = 3, cars = 6,
            ground = new Color(0.16f, 0.18f, 0.12f), road = new Color(0.2f, 0.18f, 0.16f), sidewalk = new Color(0.36f, 0.3f, 0.24f),
            sky = new Color(0.12f, 0.14f, 0.12f), ambient = new Color(0.24f, 0.28f, 0.24f), sun = new Color(0.7f, 0.8f, 0.7f), sunIntensity = 0.35f, fogStart = 15f, fogEnd = 65f };
        s[11] = new StageDef { name = "The Drowned Chapel", dressing = Dressing.Chapel, guardian = "The Preacher of the Pit", actBoss = true, buildingChance = 0.2f, maxStories = 2, cars = 3,
            ground = new Color(0.16f, 0.2f, 0.12f), road = new Color(0.24f, 0.2f, 0.16f), sidewalk = new Color(0.33f, 0.28f, 0.2f),
            sky = new Color(0.28f, 0.26f, 0.22f), ambient = new Color(0.32f, 0.32f, 0.28f), sun = new Color(1f, 0.75f, 0.5f), sunIntensity = 0.6f, sunPitch = 15f, fogStart = 12f, fogEnd = 55f };

        // ---- Act 5: the desert (scorching sun, torn skies) ----
        Color desertSky = new Color(0.85f, 0.72f, 0.55f);
        s[12] = new StageDef { name = "Lonesome Highway", dressing = Dressing.Highway, guardian = "The Hitchhiker", buildingChance = 0.12f, maxStories = 2, cars = 7,
            ground = new Color(0.78f, 0.62f, 0.42f), road = new Color(0.25f, 0.24f, 0.24f), sidewalk = new Color(0.68f, 0.55f, 0.38f),
            sky = desertSky, ambient = new Color(0.62f, 0.55f, 0.48f), sun = new Color(1f, 0.92f, 0.78f), sunIntensity = 1.35f, sunPitch = 65f, fogStart = 60f, fogEnd = 170f };
        s[13] = new StageDef { name = "Hollow Rock Dam", dressing = Dressing.Dam, guardian = "The Spillway Horror", buildingChance = 0.25f, maxStories = 3, cars = 8,
            ground = new Color(0.7f, 0.55f, 0.38f), road = new Color(0.27f, 0.26f, 0.26f), sidewalk = new Color(0.6f, 0.55f, 0.48f),
            sky = new Color(0.8f, 0.66f, 0.5f), ambient = new Color(0.58f, 0.5f, 0.44f), sun = new Color(1f, 0.88f, 0.72f), sunIntensity = 1.25f, sunPitch = 50f, fogStart = 55f, fogEnd = 160f };
        s[14] = new StageDef { name = "Area Zero", dressing = Dressing.SecretBase, night = true, guardian = "Subject One", actBoss = true, buildingChance = 0.4f, maxStories = 3, cars = 10,
            ground = new Color(0.45f, 0.38f, 0.3f), road = new Color(0.2f, 0.2f, 0.2f), sidewalk = new Color(0.45f, 0.45f, 0.45f),
            sky = new Color(0.2f, 0.08f, 0.1f), ambient = new Color(0.3f, 0.2f, 0.22f), sun = new Color(1f, 0.4f, 0.35f), sunIntensity = 0.5f, fogStart = 30f, fogEnd = 100f };

        // ---- Act 6: the valley (golden sunset, burning hills) ----
        s[15] = new StageDef { name = "Vineyard Hills", dressing = Dressing.Vineyard, guardian = "The Vintner", buildingChance = 0.15f, maxStories = 2, cars = 5,
            ground = new Color(0.5f, 0.45f, 0.25f), road = new Color(0.24f, 0.23f, 0.22f), sidewalk = new Color(0.58f, 0.5f, 0.38f),
            sky = new Color(0.95f, 0.62f, 0.4f), ambient = new Color(0.6f, 0.48f, 0.42f), sun = new Color(1f, 0.7f, 0.42f), sunIntensity = 1.1f, sunPitch = 18f, fogStart = 50f, fogEnd = 150f };
        s[16] = new StageDef { name = "Hilltop Estates", dressing = Dressing.Estates, guardian = "The Producer", buildingChance = 0.5f, maxStories = 2, cars = 14,
            ground = new Color(0.3f, 0.42f, 0.2f), road = new Color(0.22f, 0.22f, 0.23f), sidewalk = new Color(0.7f, 0.66f, 0.58f),
            sky = new Color(0.9f, 0.5f, 0.35f), ambient = new Color(0.55f, 0.42f, 0.4f), sun = new Color(1f, 0.6f, 0.38f), sunIntensity = 1f, sunPitch = 14f, fogStart = 45f, fogEnd = 140f };
        s[17] = new StageDef { name = "The Main Gate", dressing = Dressing.MainGate, guardian = "AZAZEL, LORD OF EVIL", actBoss = true, guardianScale = 3f, guardianHealth = 40f,
            buildingChance = 0.35f, maxStories = 3, cars = 8, killGoal = 30,
            ground = new Color(0.22f, 0.12f, 0.08f), road = new Color(0.12f, 0.1f, 0.1f), sidewalk = new Color(0.3f, 0.22f, 0.18f),
            sky = new Color(0.35f, 0.08f, 0.05f), ambient = new Color(0.4f, 0.2f, 0.16f), sun = new Color(1f, 0.35f, 0.15f), sunIntensity = 0.9f, sunPitch = 10f, fogStart = 25f, fogEnd = 90f };

        // ---- Side quest: the casino strip (reached from the desert town) ----
        s[18] = new StageDef { name = "Lucky Seven Strip", dressing = Dressing.Casino, side = true, night = true, guardian = "The House", actBoss = true, guardianScale = 2.2f, cars = 20, killGoal = 25,
            ground = new Color(0.12f, 0.1f, 0.12f), road = new Color(0.08f, 0.08f, 0.1f), sidewalk = new Color(0.3f, 0.26f, 0.3f),
            sky = new Color(0.12f, 0.05f, 0.16f), ambient = new Color(0.3f, 0.22f, 0.36f), sun = new Color(0.9f, 0.5f, 1f), sunIntensity = 0.35f };

        for (int i = 0; i < s.Length; i++)
        {
            s[i].index = i;
            s[i].act = i == CasinoIndex ? CasinoAct : i / 3;
            s[i].actName = Acts[s[i].act];
            s[i].townName = Towns[s[i].act];
            if (i == CasinoIndex) s[i].townName = "Lucky Seven Staff Lounge";
            // A stage is about twenty minutes: a large map to fight across, three pack leaders on the way, then the guardian.
            s[i].killGoal = i == CasinoIndex ? 200 : 120 + 6 * i;
            if (s[i].actBoss && s[i].guardianHealth == 12f) s[i].guardianHealth = 20f;
        }
        return s;
    }
}
