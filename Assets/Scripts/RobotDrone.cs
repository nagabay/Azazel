using System.Collections.Generic;
using UnityEngine;

// The Doctor's attack drones. He always has up to three: they assemble by themselves, stay until the fight is over and
// circle him, zapping the nearest enemy. Right-click an enemy and all of them leave him to swarm that one target
// (RobotDrone.Focus) until it is dead; then they come home.
public class RobotDrone : MonoBehaviour
{
    public static readonly List<RobotDrone> All = new List<RobotDrone>();
    static readonly Color Cyan = new Color(0.3f, 0.95f, 1f);
    static readonly Color Order = new Color(1f, 0.55f, 0.15f);
    public const int Max = 3;
    public const float BuildEvery = 5f, Leash = 24f;

    // The enemy the Doctor has pointed at. Drones and the turret go for it first.
    public static EnemyAI Focus;
    static float nextMark;
    public static void Command(EnemyAI target)
    {
        Focus = target;
        nextMark = 0f;
    }

    public Transform owner;
    public PlayerStats stats;
    public float overclockUntil;
    public float damage = 16f;
    public float interval = 0.7f;
    public float range = 9f;

    float angle;
    float nextZap;

    public static int CountFor(Transform owner)
    {
        int n = 0;
        foreach (RobotDrone d in All) if (d && d.owner == owner) n++;
        return n;
    }

    Transform[] props;
    Vector3 lastPos;

    public static RobotDrone Create(Transform owner)
    {
        // The sculpted drone (Assets/ART/Weapons/Drone.fbx): a ducted quadcopter whose four propellers (Prop_1..Prop_4) spin.
        GameObject model = KitModels.Make("Drone", 0.62f * CharacterBuilder.WorldScale, true);
        if (model)
        {
            GameObject root = new GameObject("Robot Drone");
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.down * 0.1f;
            model.transform.localRotation = Quaternion.Euler(0f, KitModels.DroneYaw, 0f);
            RobotDrone rd = root.AddComponent<RobotDrone>();
            var found = new List<Transform>();
            foreach (Transform t in model.GetComponentsInChildren<Transform>())
                if (t.name.StartsWith("Prop_")) found.Add(t);
            rd.props = found.ToArray();
            // A faint blur where each blade spins, so it reads as flying even when the blades are a smear.
            foreach (Transform p in rd.props)
            {
                GameObject blur = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(blur.GetComponent<Collider>());
                blur.transform.SetParent(p, false);
                blur.transform.position = ModelUtil.GetBounds(p.gameObject).center;
                blur.transform.rotation = root.transform.rotation;
                Vector3 size = ModelUtil.GetBounds(p.gameObject).size;
                blur.transform.localScale = Vector3.one;
                Vector3 ls = p.lossyScale;
                float across = Mathf.Max(size.x, size.z);
                blur.transform.localScale = new Vector3(across / Mathf.Max(0.0001f, ls.x), 0.004f / Mathf.Max(0.0001f, ls.y), across / Mathf.Max(0.0001f, ls.z));
                Renderer br = blur.GetComponent<Renderer>();
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Material fade = new Material(Shader.Find("Standard"));
                fade.SetFloat("_Mode", 2f);
                fade.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                fade.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                fade.SetInt("_ZWrite", 0);
                fade.EnableKeyword("_ALPHABLEND_ON");
                fade.renderQueue = 3000;
                fade.color = new Color(0.7f, 0.75f, 0.8f, 0.18f);
                br.material = fade;
            }
            rd.owner = owner;
            rd.angle = All.Count * 120f;
            root.transform.position = owner.position + Vector3.up * 2f;
            rd.lastPos = root.transform.position;
            return rd;
        }

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        body.name = "Robot Drone";
        Object.Destroy(body.GetComponent<Collider>());
        body.transform.localScale = new Vector3(0.45f, 0.3f, 0.45f) * CharacterBuilder.WorldScale;
        body.GetComponent<Renderer>().material.color = new Color(0.3f, 0.33f, 0.4f);

        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);      // the rotor ring: reads as a machine, not a ball
        Object.Destroy(ring.GetComponent<Collider>());
        ring.transform.SetParent(body.transform, false);
        ring.transform.localScale = new Vector3(1.5f, 0.07f, 1.5f);
        ring.GetComponent<Renderer>().material.color = new Color(0.12f, 0.13f, 0.16f);

        GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.Destroy(eye.GetComponent<Collider>());
        eye.transform.SetParent(body.transform, false);
        eye.transform.localPosition = new Vector3(0f, 0f, 0.45f);
        eye.transform.localScale = Vector3.one * 0.45f;
        Material m = eye.GetComponent<Renderer>().material;
        m.color = Cyan;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", Cyan * 2f);

        RobotDrone d = body.AddComponent<RobotDrone>();
        d.owner = owner;
        d.angle = All.Count * 120f;
        body.transform.position = owner.position + Vector3.up * 2f;
        return d;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    // True while the pointed-at enemy is still worth chasing: alive, and not so far that the drones would leave the Doctor alone.
    public static bool FocusValid(Transform owner)
    {
        if (!Focus || Focus.IsDead) { Focus = null; return false; }
        if (owner && (Focus.transform.position - owner.position).sqrMagnitude > Leash * Leash) { Focus = null; return false; }
        return true;
    }

    void Update()
    {
        if (!owner) { Destroy(gameObject); return; }

        bool hunting = FocusValid(owner);
        if (hunting && Time.time >= nextMark)
        {
            nextMark = Time.time + 0.7f;      // a ring on the ground keeps showing which enemy was ordered
            Effects.Ring(Focus.transform.position, 1.3f, Order, 0.5f);
        }

        angle += (hunting ? 190f : 110f) * Time.deltaTime;
        float rad = angle * Mathf.Deg2Rad;
        Vector3 centre = hunting ? Focus.transform.position : owner.position;
        float radius = hunting ? 2.3f : 1.7f * CharacterBuilder.WorldScale;
        Vector3 target = centre + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * radius
                         + Vector3.up * ((hunting ? 1.9f : 1.3f * CharacterBuilder.WorldScale) + Mathf.Sin(Time.time * 3f + rad) * 0.15f);
        transform.position = Vector3.Lerp(transform.position, target, (hunting ? 5f : 10f) * Time.deltaTime);
        if (props != null)
        {
            foreach (Transform p in props) if (p) p.Rotate(transform.up, 2400f * Time.deltaTime, Space.World);
            lastPos = transform.position;
        }

        EnemyAI e = hunting && (Focus.transform.position - transform.position).sqrMagnitude < range * range ? Focus : Tracer.Nearest(transform.position, range);
        if (e)
        {
            Vector3 aim = e.transform.position + Vector3.up * 0.3f;
            // A quadcopter turns flat and dips its nose toward what it shoots; it does not point its belly at it.
            Vector3 look = aim - transform.position;
            if (props != null) { look.y = Mathf.Clamp(look.y, -0.25f * look.magnitude, 0.1f * look.magnitude); }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 10f * Time.deltaTime);
            if (Time.time >= nextZap)
            {
                nextZap = Time.time + (Time.time < overclockUntil ? interval * 0.5f : interval);
                bool crit = false;
                float dmg = stats ? stats.RollDamage(0.4f * (stats.Tree ? 1f + stats.Tree.Special("d.servo") / 100f : 1f), out crit) : damage;
                if (e == Focus) dmg *= 1.25f;      // an order is worth following: the swarm hits its chosen target harder
                e.GetComponent<Health>().TakeDamage(dmg, crit);
                Tracer.Draw(this, transform.position, aim, e == Focus ? Order : Cyan, 0.05f);
            }
        }
    }
}

// The Doctor's turret: a gun he plants on the ground (right-click on open ground). It holds that spot, shooting whatever
// comes within reach, so he can pick where the fight happens and stand back from it. One at a time: planting a new one
// packs up the old one.
public class DoctorTurret : MonoBehaviour
{
    static readonly Color Cyan = new Color(0.3f, 0.95f, 1f);
    public static DoctorTurret Current;
    public const float PlaceRange = 12f, Range = 11f, Relocate = 4f;

    public Transform owner;
    public PlayerStats stats;
    public float overclockUntil;
    Transform head;
    float nextShot;

    public static DoctorTurret Place(Transform owner, PlayerStats stats, Vector3 ground)
    {
        if (Current) Destroy(Current.gameObject);
        float k = CharacterBuilder.WorldScale;
        GameObject root = new GameObject("Doctor Turret");
        root.transform.position = new Vector3(ground.x, GroundHeight.Y(ground), ground.z);

        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.08f, 0f) * k, new Vector3(0.9f, 0.08f, 0.9f) * k, new Color(0.12f, 0.13f, 0.16f));
        Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.45f, 0f) * k, new Vector3(0.22f, 0.4f, 0.22f) * k, new Color(0.22f, 0.24f, 0.3f));
        Transform head = new GameObject("Head").transform;
        head.SetParent(root.transform, false);
        head.localPosition = new Vector3(0f, 0.95f, 0f) * k;
        Part(PrimitiveType.Sphere, head, Vector3.zero, new Vector3(0.5f, 0.42f, 0.5f) * k, new Color(0.3f, 0.33f, 0.4f));
        Part(PrimitiveType.Cylinder, head, new Vector3(0f, 0f, 0.42f) * k, new Vector3(0.11f, 0.3f, 0.11f) * k, new Color(0.1f, 0.11f, 0.13f)).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        GameObject eye = Part(PrimitiveType.Sphere, head, new Vector3(0f, 0.16f, 0.14f) * k, Vector3.one * 0.16f * k, Cyan);
        Material m = eye.GetComponent<Renderer>().material;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", Cyan * 2.5f);

        DoctorTurret t = root.AddComponent<DoctorTurret>();
        t.owner = owner;
        t.stats = stats;
        t.head = head;
        Current = t;
        Effects.Ring(root.transform.position, Range, Cyan, 0.5f);      // shows how far it reaches
        Effects.Ring(root.transform.position, 1.2f, Color.white, 0.25f);
        return t;
    }

    static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color color)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().material.color = color;
        return g;
    }

    void Update()
    {
        PlayerCombat pc = owner ? owner.GetComponent<PlayerCombat>() : null;
        if (!owner || !pc || pc.peaceful || (owner.position - transform.position).sqrMagnitude > 45f * 45f) { Destroy(gameObject); return; }

        Vector3 muzzle = head.position;
        EnemyAI e = RobotDrone.FocusValid(owner) && (RobotDrone.Focus.transform.position - transform.position).sqrMagnitude < Range * Range
            ? RobotDrone.Focus : Tracer.Nearest(transform.position, Range);
        if (!e)
        {
            head.Rotate(0f, 40f * Time.deltaTime, 0f);      // nothing in reach: it keeps watch
            return;
        }
        Vector3 aim = e.transform.position + Vector3.up * 0.3f;
        Vector3 flat = aim - muzzle;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.01f) head.rotation = Quaternion.Slerp(head.rotation, Quaternion.LookRotation(flat), 12f * Time.deltaTime);
        if (Time.time < nextShot) return;
        nextShot = Time.time + (Time.time < overclockUntil ? 0.2f : 0.4f);
        bool crit = false;
        float dmg = stats ? stats.RollDamage(0.45f * (stats.Tree ? 1f + stats.Tree.Special("d.servo") / 100f : 1f), out crit) : 18f;
        e.GetComponent<Health>().TakeDamage(dmg, crit);
        Tracer.Draw(this, muzzle + head.forward * 0.6f, aim, Cyan, 0.07f);
        CombatFx.Muzzle(muzzle + head.forward * 0.6f, head.forward, Cyan, 0.5f);
    }

    void OnDestroy() { if (Current == this) Current = null; }
}
