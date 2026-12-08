using UnityEngine;

// The Order's Rift Engine (stage 1): the machine that holds the first rift open. It is an enemy the hero can mark and hit like
// any other (an EnemyAI that never moves or swings), so every weapon, skill, drone, turret and robot works on it. While it
// runs, its ring spins, its core throbs, and every few seconds it calls possessed up out of the ground round it, faster as it
// gets hurt. It is made of the model Assets/ART/Story/RiftEngine.fbx (parts Base, Ring, Core); simple shapes without it.
public class RiftEngine : MonoBehaviour
{
    static readonly Color Violet = new Color(0.7f, 0.3f, 1f);
    public EnemySpawner spawner;
    public Transform hero;
    Transform ring, core;
    Health health;
    Vector3 home;
    float nextCall = 4f, nextHum;
    int called;

    public static EnemyAI Create(Vector3 at, GameObject model, Transform hero, PlayerStats stats, EnemySpawner spawner, float guardianHealth)
    {
        GameObject g = new GameObject("The Order's Rift Engine");
        g.transform.position = at + Vector3.up * 1.6f;
        CharacterController cc = g.AddComponent<CharacterController>();
        cc.height = 3.2f;
        cc.radius = 1.7f;
        Health h = g.AddComponent<Health>();
        float baseHp = spawner ? spawner.BaseHealth : 60f;
        h.SetMax(baseHp * Mathf.Max(8f, guardianHealth * 2.2f));
        h.armor = 120f;
        h.showDamageNumbers = true;
        EnemyAI ai = g.AddComponent<EnemyAI>();
        ai.target = hero;
        ai.speed = 0f;
        ai.noMelee = true;
        ai.damage = 0f;
        ai.mass = 50f;
        ai.boss = true;
        ai.attackRange = 0f;

        RiftEngine re = g.AddComponent<RiftEngine>();
        re.spawner = spawner;
        re.hero = hero;
        re.home = g.transform.position;
        re.health = h;

        Transform look;
        if (model)
        {
            GameObject m = ModelUtil.Spawn(model, "Model", g.transform);
            ModelUtil.FitHeight(m, 3.6f);
            ModelUtil.PlaceOnGround(m, at, at.y);
            look = m.transform;
            foreach (Transform t in m.GetComponentsInChildren<Transform>())
            {
                if (t.name.StartsWith("Ring")) re.ring = t;
                else if (t.name.StartsWith("Core")) re.core = t;
            }
            foreach (Renderer r in m.GetComponentsInChildren<Renderer>())
                foreach (Material mat in r.materials)
                    if (mat.name.Contains("Glow")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", mat.color * 3f); }
        }
        else
        {
            look = new GameObject("Model").transform;
            look.SetParent(g.transform, false);
            look.position = at;
            Props.Part(look, PrimitiveType.Cylinder, at + Vector3.up * 0.25f, new Vector3(3.6f, 0.25f, 3.6f), new Color(0.15f, 0.15f, 0.17f));
            GameObject rg = Props.Part(look, PrimitiveType.Cylinder, at + Vector3.up * 2.1f, new Vector3(2f, 0.08f, 2f), new Color(0.62f, 0.45f, 0.18f), false, 0.3f, new Vector3(90f, 0f, 0f));
            re.ring = rg.transform;
            re.core = Props.Part(look, PrimitiveType.Sphere, at + Vector3.up * 2.1f, Vector3.one * 0.7f, Violet, false, 3f).transform;
        }
        Props.PointLight(g.transform, at + Vector3.up * 2.2f, Violet, 2.4f, 12f);
        return ai;
    }

    void LateUpdate()
    {
        if (!health || health.IsDead) return;
        transform.position = home;                 // nothing shoves it off its base
        transform.rotation = Quaternion.identity;
        float hurt = 1f - health.Current / Mathf.Max(1f, health.maxHealth);
        if (ring) ring.Rotate(Vector3.forward, (60f + 160f * hurt) * Time.deltaTime, Space.Self);
        if (core) core.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.time * (4f + 6f * hurt)));
        if (Time.time >= nextHum) { nextHum = Time.time + 2.2f; Effects.Ring(home - Vector3.up * 1.55f, 3.2f, Violet, 0.5f); }

        // Calls possessed up out of the ground round it while the hero is near: faster the more it is hurt.
        if (!hero || !spawner) return;
        float d = Vector3.Distance(hero.position, home);
        if (d > 48f || Time.time < nextCall) return;
        nextCall = Time.time + Mathf.Lerp(7f, 3.5f, hurt);
        if (EnemyAI.ActiveCount > EnemySpawner.TuneMaxAlive + 4) return;
        int n = hurt > 0.5f ? 3 : 2;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = home + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(4f, 7f);
            if (StageGrid.Active != null && !StageGrid.Active.Walkable(p)) continue;
            EnemyAI e = spawner.SpawnMinion(GroundHeight.At(p, 1f));
            if (e) { CombatFx.Rise(p, Violet, 8, 0.5f); called++; }
        }
        if (called > 0 && called % 6 == 0) DamageText.SpawnText(home + Vector3.up * 2.5f, "THE ENGINE CALLS", Violet, 0.045f);
    }

    void OnDestroy() { }

    // Its end: a long violet blast and the ring falls.
    public static void Blast(Vector3 at)
    {
        CombatFx.Explosion(at, 6f, Violet);
        Effects.Ring(at, 9f, new Color(0.85f, 0.6f, 1f), 0.6f);
        CombatFx.Debris(at, 24, 10f, new Color(0.25f, 0.22f, 0.3f));
        CombatFx.Kick(0.8f);
        SoundFX.Play(SoundFX.Explosion, at, 1f);
    }
}
