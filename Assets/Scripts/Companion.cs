using System;
using UnityEngine;
using UnityEngine.EventSystems;

// Ada Thorne, who ran from the Order of the Gate (story, Nov 28). First found in the safe zone under the Order's binding seal:
// the hero stands close for a few seconds to break it. After that she keeps her post in the safe zone of every stage, like
// the shopkeepers: click her and the hero walks over and talks to her. She briefs the stage and hands out its side jobs.
// A "!" over her head means she has something new. Model: Assets/ART/Story/NPC_Ada.fbx (a capsule without it).
public class Companion : MonoBehaviour
{
    public static readonly Color LineColor = new Color(0.65f, 0.9f, 1f);
    public const float BreakTime = 3f, BreakReach = 3.2f;

    public bool Freed { get; private set; }
    public static event Action<Companion> OnTalk;
    public bool HasNews { get => news; set { news = value; if (marker) marker.gameObject.SetActive(value); } }
    bool news, walkingHere;
    Interactable interact;
    Collider hitbox;
    TextMesh label, marker;
    Quaternion postFacing;
    Transform hero;
    CharacterAnimator anim;
    Action onFreed;
    float breaking;
    GameObject seal, sealRing;
    Vector3 lastPos;
    TextMesh prompt;

    public static Companion Create(GameObject model, Vector3 at, Transform hero, Transform parent)
    {
        GameObject root = new GameObject("Companion: Ada");
        if (parent) root.transform.SetParent(parent, true);
        root.transform.position = GroundHeight.At(at, 0f);
        Companion c = root.AddComponent<Companion>();
        c.hero = hero;
        if (model)
        {
            GameObject m = CharacterBuilder.Build(model, new GameObject[0], root.transform, 1.78f, 0f);
            if (AnimLibrary.Loaded)
                c.anim = CharacterAnimator.Attach(root, m, "Idle_Loop", "Walk_Loop", "Idle_Loop", "Hit_Chest", "Death01", 1.6f);
        }
        else
        {
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = Vector3.up;
            cap.GetComponent<Renderer>().material.color = new Color(0.35f, 0.42f, 0.3f);
        }
        c.lastPos = root.transform.position;
        return c;
    }

    // Under the seal: down on one knee in a ring of violet light, waiting for the hero.
    public void Bind(Action freed)
    {
        Freed = false;
        onFreed = freed;
        if (anim) anim.SetIdle(AnimLibrary.Get("Crouch_Idle_Loop") ? "Crouch_Idle_Loop" : "Idle_Loop");
        Vector3 p = transform.position;
        seal = Props.Part(transform, PrimitiveType.Cylinder, p + Vector3.up * 0.03f, new Vector3(2.4f, 0.01f, 2.4f), new Color(0.6f, 0.25f, 1f), false, 2.4f);
        sealRing = Props.Part(transform, PrimitiveType.Cylinder, p + Vector3.up * 1.2f, new Vector3(1.6f, 0.02f, 1.6f), new Color(0.75f, 0.45f, 1f), false, 3f);
        prompt = new GameObject("Prompt").AddComponent<TextMesh>();
        prompt.transform.SetParent(transform, false);
        prompt.transform.localPosition = Vector3.up * 3.1f;
        prompt.font = UIKit.font;
        prompt.GetComponent<MeshRenderer>().material = UIKit.font.material;
        prompt.anchor = TextAnchor.MiddleCenter;
        prompt.fontSize = 48;
        prompt.characterSize = 0.06f;
        prompt.color = new Color(0.85f, 0.7f, 1f);
        prompt.text = "STAND CLOSE TO BREAK THE SEAL";
        prompt.gameObject.AddComponent<FaceCamera>();
    }

    public void Free(bool announce)
    {
        Freed = true;
        if (seal) Destroy(seal);
        if (sealRing) Destroy(sealRing);
        if (prompt) Destroy(prompt.gameObject);
        if (anim) anim.SetIdle("Idle_Loop");
        Station();
        if (announce)
        {
            CombatFx.Rise(transform.position, new Color(0.8f, 0.6f, 1f), 30, 1.2f);
            Effects.Ring(transform.position, 3.5f, new Color(0.8f, 0.6f, 1f), 0.5f);
            SoundFX.Play(SoundFX.Zap, transform.position, 0.8f);
        }
    }

    // At her post: a name over her head, a "!" when she has news, and a body to click on.
    void Station()
    {
        postFacing = transform.rotation;
        if (!hitbox)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1f, 0f);
            box.size = new Vector3(1.2f, 2f, 1.2f);
            hitbox = box;
        }
        if (!label)
        {
            label = Text("Label", 2.55f, "ADA THORNE\n<size=34>THE DEFECTOR</size>", 48, 0.04f, LineColor);
            marker = Text("News", 3.35f, "!", 90, 0.06f, new Color(1f, 0.82f, 0.3f));
            marker.gameObject.SetActive(news);
        }
        if (!interact)
        {
            interact = gameObject.AddComponent<Interactable>();
            interact.promptHeight = 4.05f;
            interact.available = () => Freed;
        }
    }

    TextMesh Text(string name, float height, string text, int size, float charSize, Color color)
    {
        TextMesh t = new GameObject(name).AddComponent<TextMesh>();
        t.transform.SetParent(transform, false);
        t.transform.localPosition = Vector3.up * height;
        t.font = UIKit.font;
        t.GetComponent<MeshRenderer>().material = UIKit.font.material;
        t.richText = true;
        t.anchor = TextAnchor.MiddleCenter;
        t.alignment = TextAlignment.Center;
        t.fontSize = size;
        t.characterSize = charSize;
        t.color = color;
        t.text = text;
        t.gameObject.AddComponent<FaceCamera>();
        return t;
    }

    void Update()
    {
        if (!hero) return;
        Vector3 me = transform.position, h = hero.position;
        Vector3 to = h - me;
        to.y = 0f;
        float d = to.magnitude;

        if (!Freed)
        {
            // Breaking the seal: the hero has to stay close for a few seconds.
            if (sealRing) sealRing.transform.Rotate(Vector3.up, 90f * Time.deltaTime, Space.World);
            if (d < BreakReach)
            {
                breaking += Time.deltaTime;
                if (prompt) prompt.text = $"BREAKING THE SEAL  {Mathf.RoundToInt(100f * breaking / BreakTime)}%";
                if (sealRing) sealRing.transform.localScale = new Vector3(1.6f * (1f - 0.6f * breaking / BreakTime), 0.02f, 1.6f * (1f - 0.6f * breaking / BreakTime));
                if (Mathf.Repeat(breaking, 0.5f) < Time.deltaTime) CombatFx.Lightning(this, h + Vector3.up * 1.2f, me + Vector3.up * 1.1f, new Color(0.8f, 0.6f, 1f), 0.05f);
                if (breaking >= BreakTime) { Free(true); onFreed?.Invoke(); }
            }
            else if (breaking > 0f)
            {
                breaking = Mathf.Max(0f, breaking - Time.deltaTime * 0.5f);
                if (prompt) prompt.text = breaking > 0f ? $"BREAKING THE SEAL  {Mathf.RoundToInt(100f * breaking / BreakTime)}%" : "STAND CLOSE TO BREAK THE SEAL";
            }
            return;
        }

        // At her post: she turns to the hero when he comes close, and back to her post when he leaves.
        Quaternion want = d < 7f && to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to) : postFacing;
        transform.rotation = Quaternion.Slerp(transform.rotation, want, 3f * Time.deltaTime);
        if (marker) marker.transform.localPosition = Vector3.up * (3.35f + 0.12f * Mathf.Sin(Time.time * 3f));
        if (Time.timeScale == 0f || !hitbox) return;

        // Clicked: the hero walks over, and when he is close they talk (as with the shopkeepers).
        if (Input.GetMouseButtonDown(0))
        {
            walkingHere = interact && interact.Clicked;
            if (walkingHere) { PlayerController pc = hero.GetComponent<PlayerController>(); if (pc) pc.MoveTo(me + transform.forward * 1.6f); }
        }
        if (walkingHere && d < 2.6f)
        {
            walkingHere = false;
            PlayerController pc = hero.GetComponent<PlayerController>();
            if (pc) pc.Stop();
            OnTalk?.Invoke(this);
        }
    }

    // Lets a test (or a key press) talk to her without walking.
    public void Talk() => OnTalk?.Invoke(this);
}
