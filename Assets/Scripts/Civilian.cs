using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A helpless civilian trapped in the streets. Walk up to them (any hero) or use the Siren's Sanctuary to rescue them.
public class Civilian : MonoBehaviour
{
    public static readonly List<Civilian> All = new List<Civilian>();
    public static event Action<Civilian> OnRescued;
    public static Transform player;
    public bool locked;      // a hostage: can't be freed until the quest's mini-boss is down

    public bool Rescued { get; private set; }

    const float RescueRadius = 2f;
    GameObject beacon;
    Vector3 fleeDir;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    // sculpted: a painted townsperson model (ART/Townsfolk) that keeps its own clothes and face.
    public static Civilian Spawn(Vector3 pos, GameObject body, GameObject[] extras, bool sculpted = false)
    {
        GameObject root = new GameObject("Civilian");
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);

        if (body)
        {
            GameObject model = CharacterBuilder.Build(body, extras, root.transform, sculpted ? UnityEngine.Random.Range(1.75f, 1.9f) : UnityEngine.Random.Range(1.65f, 1.85f), 0f);
            if (!sculpted)
            {
                ModelUtil.Tint(model, NpcLook.RandomClothes());
                NpcLook.Build(model.transform);
            }
            NpcLook.Civilian(root.transform);
            if (AnimLibrary.Loaded)
            {
                string idle = AnimLibrary.Get("Crouch_Idle_Loop") ? "Crouch_Idle_Loop" : "Idle_Loop";
                CharacterAnimator.Attach(root, model, idle, "Walk_Loop", "Idle_Loop", "Hit_Chest", "Death01", 1.6f);
            }
        }
        else
        {
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = Vector3.up;
            cap.GetComponent<Renderer>().material.color = new Color(0.6f, 0.8f, 1f);
        }

        Civilian c = root.AddComponent<Civilian>();
        c.beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        c.beacon.name = "Beacon";
        Destroy(c.beacon.GetComponent<Collider>());
        c.beacon.transform.SetParent(root.transform, false);
        c.beacon.transform.localPosition = Vector3.up * 3.5f;
        c.beacon.transform.localScale = new Vector3(0.12f, 1.2f, 0.12f);
        Renderer r = c.beacon.GetComponent<Renderer>();
        Color blue = new Color(0.4f, 0.8f, 1f);
        r.material.color = blue;
        r.material.EnableKeyword("_EMISSION");
        r.material.SetColor("_EmissionColor", blue * 2f);
        return c;
    }

    void Update()
    {
        if (Rescued)
        {
            transform.position += fleeDir * 3f * Time.deltaTime;
            return;
        }
        if (beacon) beacon.transform.localScale = new Vector3(0.12f, 1.2f + Mathf.Sin(Time.time * 4f) * 0.15f, 0.12f);
        if (player)
        {
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            if (d.magnitude <= RescueRadius && !locked) Rescue();
        }
    }

    public void Rescue()
    {
        if (Rescued || locked) return;
        Rescued = true;
        if (beacon) beacon.SetActive(false);
        Vector3 away = player ? transform.position - player.position : transform.forward;
        away.y = 0f;
        fleeDir = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
        transform.rotation = Quaternion.LookRotation(fleeDir);
        Effects.Ring(transform.position, 1.5f, new Color(0.5f, 0.85f, 1f), 0.5f);
        OnRescued?.Invoke(this);
        StartCoroutine(Leave());
    }

    public void SetLocked(bool on)
    {
        locked = on;
        if (beacon)
        {
            Color c = on ? new Color(1f, 0.3f, 0.2f) : new Color(0.4f, 0.8f, 1f);
            Renderer r = beacon.GetComponent<Renderer>();
            r.material.color = c;
            r.material.SetColor("_EmissionColor", c * 2f);
        }
    }

    IEnumerator Leave()
    {
        yield return new WaitForSeconds(3f);
        Destroy(gameObject);
    }
}
