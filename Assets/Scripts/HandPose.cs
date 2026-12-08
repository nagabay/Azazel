using UnityEngine;

// The heroes' hands: four fingers and a thumb that bend, driven here and not by the animation clips (which were made for
// the old sculpted fists). Every frame, after the animation, each finger is set from its open rest pose and curled toward
// the palm by the amount the moment calls for:
//   holding a weapon  - closed round the handle; with a gun the index finger stays out on the trigger
//   fighting bare-handed (the Brute's free hand, a punch) - a fist
//   in town, idle      - relaxed, slightly curled, each finger a little different, breathing
// The curl axis is worked out from the hand itself (from the knuckles and the thumb), so it does not depend on how the
// bones were exported.
public class HandPose : MonoBehaviour
{
    static readonly string[] Fingers = { "thumb", "index", "middle", "ring", "pinky" };

    class Hand
    {
        public Transform hand;
        public Transform[][] bones = new Transform[5][];    // per finger: 01, 02, 03, leaf
        public Quaternion[][] rest = new Quaternion[5][];
        public float[] curl = new float[5];                  // smoothed, 0 open .. 1 closed
        public Vector3 lastPos;                              // to feel how fast the hand is swinging
        public float swing;                                  // smoothed hand speed, m/s
        public bool ok;
    }

    readonly Hand[] hands = new Hand[2];     // 0 left, 1 right
    EquipmentVisuals gear;
    PlayerCombat combat;
    float punchUntil;
    float seed;

    void Awake()
    {
        seed = Random.value * 10f;
        for (int h = 0; h < 2; h++)
        {
            string s = h == 0 ? "_l" : "_r";
            Hand hd = new Hand { hand = Find(transform, "hand" + s) };
            hd.ok = hd.hand;
            if (hd.hand) hd.lastPos = hd.hand.position;
            for (int f = 0; f < 5 && hd.ok; f++)
            {
                hd.bones[f] = new Transform[4];
                hd.rest[f] = new Quaternion[3];
                for (int i = 0; i < 4; i++)
                {
                    hd.bones[f][i] = Find(hd.hand, i < 3 ? $"{Fingers[f]}_0{i + 1}{s}" : $"{Fingers[f]}_04_leaf{s}");
                    if (!hd.bones[f][i]) { hd.ok = false; break; }
                    if (i < 3) hd.rest[f][i] = hd.bones[f][i].localRotation;
                }
                hd.curl[f] = 0.25f;
            }
            hands[h] = hd;
        }
    }

    static Transform Find(Transform t, string name)
    {
        if (!t) return null;
        if (t.name == name) return t;
        foreach (Transform c in t) { Transform r = Find(c, name); if (r) return r; }
        return null;
    }

    void Start()
    {
        gear = GetComponentInParent<EquipmentVisuals>();
        combat = GetComponentInParent<PlayerCombat>();
    }

    public string Report()
    {
        string r = "";
        for (int h = 0; h < 2; h++)
        {
            Hand hd = hands[h];
            if (hd == null || !hd.ok) { r += (h == 0 ? "L" : "R") + ":broken "; continue; }
            r += (h == 0 ? "L" : "R") + $":curl {hd.curl[1]:0.00}/{hd.curl[2]:0.00} bend {Quaternion.Angle(hd.rest[2][1], hd.bones[2][1].localRotation):0} ";
        }
        return r + $" holdsL {(gear && gear.HoldsLeft)} holdsR {(gear && gear.HoldsRight)}";
    }

    // A punch or a slam: the free hand clenches for a moment.
    public void Clench(float seconds = 0.6f) => punchUntil = Time.time + seconds;

    // How closed each finger wants to be, for one hand.
    void Targets(int h, float[] t)
    {
        bool right = h == 1;
        bool holds = gear && (right ? gear.HoldsRight : gear.HoldsLeft);
        bool longGun = gear && gear.heldLong && gear.HoldsRight && !right;     // the left hand on the fore-grip of a long gun
        bool gun = gear && gear.HoldsGun;
        bool peaceful = (combat && combat.peaceful) || (gear && gear.Holstered);
        bool fighting = combat && !peaceful && (Time.time < punchUntil || (combat.ComboLive && !holds));
        // Each finger lives on its own: slow independent drift, big when the hand is free, tiny round a grip.
        float amp = holds ? 0.035f : longGun ? 0.05f : 0.14f;
        if (holds)
        {
            // Round the handle. A gun: the index finger lies along the trigger guard, half bent.
            t[0] = 0.7f; t[1] = gun ? 0.42f : 0.85f; t[2] = 0.88f; t[3] = 0.9f; t[4] = 0.92f;
        }
        else if (longGun)
        {
            t[0] = 0.45f; t[1] = 0.6f; t[2] = 0.68f; t[3] = 0.72f; t[4] = 0.75f;
        }
        else if (fighting || (combat && combat.style == CombatStyle.Melee && !peaceful))
        {
            t[0] = 0.85f; t[1] = 1f; t[2] = 1f; t[3] = 1f; t[4] = 1f;        // a fist
        }
        else if (combat && combat.style == CombatStyle.Summoner && !peaceful)
        {
            // The Doctor works his machines with an open, ready hand.
            t[0] = 0.15f; t[1] = 0.12f; t[2] = 0.18f; t[3] = 0.24f; t[4] = 0.3f;
        }
        else
        {
            t[0] = 0.22f; t[1] = 0.22f; t[2] = 0.28f; t[3] = 0.34f; t[4] = 0.4f;   // relaxed: each finger a little more curled than the last
        }
        bool free = !holds && !longGun && !fighting && !(combat && combat.style == CombatStyle.Melee && !peaceful);
        float loosen = free ? Mathf.Clamp(hands[h].swing * 0.025f, 0f, 0.15f) : 0f;      // a swinging free hand opens a little
        float squeeze = holds && combat && combat.ComboLive ? 0.07f : 0f;                   // the grip tightens while attacking
        for (int f = 0; f < 5; f++)
        {
            float n = (Mathf.PerlinNoise(Time.time * (0.45f + 0.08f * f) + seed + f * 1.7f, h * 3.1f + f) - 0.5f) * 2f * amp;
            t[f] = Mathf.Clamp01(t[f] + n * (f == 0 ? 0.6f : 1f) - loosen * (0.6f + 0.1f * f) + squeeze);
        }
    }

    readonly float[] target = new float[5];
    // How far each joint of a finger turns at a full curl (degrees). The thumb folds less, and across the palm.
    static readonly float[] Bend = { 78f, 100f, 72f };
    static readonly float[] ThumbBend = { 28f, 38f, 42f };
    static readonly float[] Lag = { 0.9f, 1.25f, 1f, 0.82f, 0.68f };
    // How far each finger fans out sideways when the hand is open (degrees); it closes up as the finger curls.
    static readonly float[] Splay = { 0f, 7f, 0f, 5f, 11f };

    void LateUpdate()
    {
        for (int h = 0; h < 2; h++)
        {
            Hand hd = hands[h];
            if (hd == null || !hd.ok) continue;
            Targets(h, target);
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float speed = (hd.hand.position - hd.lastPos).magnitude / dt;
            hd.lastPos = hd.hand.position;
            hd.swing = Mathf.Lerp(hd.swing, Mathf.Min(speed, 8f), 1f - Mathf.Exp(-dt * 6f));
            // Damped follow, each finger at its own pace (index quickest, little finger trailing), so a hand closes in a ripple.
            for (int f = 0; f < 5; f++) hd.curl[f] = Mathf.Lerp(hd.curl[f], target[f], 1f - Mathf.Exp(-dt * 11f * Lag[f]));

            // Back to the open hand, then measure it: the knuckle line, the palm side (the thumb sits on it).
            for (int f = 0; f < 5; f++) for (int i = 0; i < 3; i++) hd.bones[f][i].localRotation = hd.rest[f][i];
            Vector3 wrist = hd.hand.position;
            Vector3 fwd = (hd.bones[2][0].position - wrist).normalized;
            Vector3 side = hd.bones[1][0].position - hd.bones[4][0].position;
            Vector3 palm = Vector3.Cross(side, fwd).normalized;
            if (Vector3.Dot(hd.bones[0][2].position - wrist, palm) < 0f) palm = -palm;

            for (int f = 0; f < 5; f++)
            {
                float c = hd.curl[f];
                for (int i = 0; i < 3; i++)
                {
                    Transform b = hd.bones[f][i];
                    Vector3 d = (hd.bones[f][i + 1].position - b.position).normalized;
                    Vector3 toward = f == 0 ? (palm * 0.6f + (hd.bones[2][0].position - b.position).normalized * 0.8f).normalized : palm;
                    Vector3 axis = Vector3.Cross(d, toward);
                    if (axis.sqrMagnitude < 1e-6f) continue;
                    float a = (f == 0 ? ThumbBend[i] : Bend[i]) * c;
                    b.rotation = Quaternion.AngleAxis(a, axis.normalized) * b.rotation;
                }
                // Fan the open fingers apart a little: index toward the thumb side, ring and little finger the other way.
                if (Splay[f] > 0f)
                {
                    Transform k = hd.bones[f][0];
                    Vector3 d0 = (hd.bones[f][1].position - k.position).normalized;
                    Vector3 lateral = (f == 1 ? side : -side).normalized;
                    Vector3 sAxis = Vector3.Cross(d0, lateral);
                    if (sAxis.sqrMagnitude > 1e-6f) k.rotation = Quaternion.AngleAxis(Splay[f] * (1f - c), sAxis.normalized) * k.rotation;
                }
            }
        }
    }
}
