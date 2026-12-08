using System;
using System.Collections.Generic;
using UnityEngine;

// Things people left behind when they ran: a duffel bag, a backpack, a locker, a supply crate, a suitcase.
// Walk up to one and it opens, spilling clothing, accessories and some money.
public class Stash : MonoBehaviour
{
    public static readonly List<Stash> All = new List<Stash>();
    public static Transform player;
    public static event Action<Stash> OnOpen;

    public bool opened;
    public bool rare;        // a strongbox inside a building: better loot
    Transform lid;
    Light beacon;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    static GameObject P(Transform parent, PrimitiveType type, Vector3 local, Vector3 scale, Color color, Vector3 euler = default, float glow = 0f)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = local;
        g.transform.localScale = scale;
        g.transform.localRotation = Quaternion.Euler(euler);
        Material m = g.GetComponent<Renderer>().material;
        m.color = color;
        if (glow > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", color * glow); }
        return g;
    }

    public static Stash Create(Transform parent, Vector3 pos)
    {
        GameObject root = new GameObject("Stash");
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(pos.x, GroundHeight.Y(pos) + 0.15f, pos.z);
        root.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        Stash s = root.AddComponent<Stash>();
        Transform r = root.transform;
        Color strap = new Color(0.1f, 0.1f, 0.1f);

        switch (UnityEngine.Random.Range(0, 5))
        {
            case 0:   // duffel bag
            {
                Color c = new Color(0.2f, 0.3f, 0.2f);
                P(r, PrimitiveType.Capsule, new Vector3(0f, 0.22f, 0f), new Vector3(0.45f, 0.5f, 0.45f), c, new Vector3(0f, 0f, 90f));
                P(r, PrimitiveType.Cube, new Vector3(0.25f, 0.22f, 0f), new Vector3(0.05f, 0.46f, 0.47f), strap);
                P(r, PrimitiveType.Cube, new Vector3(-0.25f, 0.22f, 0f), new Vector3(0.05f, 0.46f, 0.47f), strap);
                s.lid = P(r, PrimitiveType.Cube, new Vector3(0f, 0.45f, 0f), new Vector3(0.8f, 0.03f, 0.06f), new Color(0.75f, 0.7f, 0.3f)).transform;   // zipper
                break;
            }
            case 1:   // hiking backpack
            {
                Color c = new Color(0.65f, 0.25f, 0.15f);
                P(r, PrimitiveType.Cube, new Vector3(0f, 0.35f, 0f), new Vector3(0.45f, 0.7f, 0.3f), c, new Vector3(-10f, 0f, 0f));
                P(r, PrimitiveType.Cube, new Vector3(0f, 0.25f, 0.18f), new Vector3(0.32f, 0.3f, 0.1f), c * 0.8f, new Vector3(-10f, 0f, 0f));
                P(r, PrimitiveType.Capsule, new Vector3(0f, 0.78f, -0.05f), new Vector3(0.2f, 0.24f, 0.2f), new Color(0.2f, 0.35f, 0.55f), new Vector3(0f, 0f, 90f));   // bedroll
                s.lid = P(r, PrimitiveType.Cube, new Vector3(0f, 0.68f, 0.03f), new Vector3(0.47f, 0.08f, 0.32f), c * 0.7f, new Vector3(-10f, 0f, 0f)).transform;
                break;
            }
            case 2:   // metal locker lying on its back
            {
                Color c = new Color(0.35f, 0.45f, 0.5f);
                P(r, PrimitiveType.Cube, new Vector3(0f, 0.2f, 0f), new Vector3(0.6f, 0.4f, 1.5f), c);
                for (int k = -1; k <= 1; k++) P(r, PrimitiveType.Cube, new Vector3(0f, 0.405f, 0.45f + k * 0.07f), new Vector3(0.3f, 0.005f, 0.03f), strap);   // vents
                s.lid = P(r, PrimitiveType.Cube, new Vector3(0f, 0.41f, 0f), new Vector3(0.58f, 0.02f, 1.46f), c * 1.15f).transform;
                P(r, PrimitiveType.Cube, new Vector3(0.22f, 0.43f, 0f), new Vector3(0.04f, 0.03f, 0.12f), new Color(0.8f, 0.8f, 0.82f));
                break;
            }
            case 3:   // supply crate
            {
                Color c = new Color(0.3f, 0.35f, 0.22f);
                P(r, PrimitiveType.Cube, new Vector3(0f, 0.3f, 0f), new Vector3(0.9f, 0.6f, 0.6f), c);
                P(r, PrimitiveType.Cube, new Vector3(0f, 0.3f, 0.305f), new Vector3(0.5f, 0.2f, 0.005f), new Color(0.85f, 0.8f, 0.6f));   // stencil plate
                foreach (float x in new[] { -0.35f, 0.35f }) P(r, PrimitiveType.Cube, new Vector3(x, 0.3f, 0f), new Vector3(0.06f, 0.62f, 0.62f), strap);
                s.lid = P(r, PrimitiveType.Cube, new Vector3(0f, 0.62f, 0f), new Vector3(0.94f, 0.05f, 0.64f), c * 0.85f).transform;
                break;
            }
            default:  // suitcase
            {
                Color c = new[] { new Color(0.5f, 0.15f, 0.2f), new Color(0.15f, 0.25f, 0.45f), new Color(0.45f, 0.35f, 0.2f) }[UnityEngine.Random.Range(0, 3)];
                P(r, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.75f, 0.24f, 0.5f), c);
                P(r, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.27f), new Vector3(0.2f, 0.04f, 0.05f), strap);
                s.lid = P(r, PrimitiveType.Cube, new Vector3(0f, 0.26f, 0f), new Vector3(0.75f, 0.04f, 0.5f), c * 1.1f).transform;
                P(r, PrimitiveType.Cube, new Vector3(0.3f, 0.02f, 0.5f), new Vector3(0.3f, 0.02f, 0.35f), new Color(0.85f, 0.85f, 0.9f), new Vector3(0f, 25f, 0f));   // a shirt that fell out
                break;
            }
        }

        // A soft light so it can be found in the dark.
        s.beacon = new GameObject("Beacon").AddComponent<Light>();
        s.beacon.transform.SetParent(r, false);
        s.beacon.transform.localPosition = Vector3.up * 0.9f;
        s.beacon.type = LightType.Point;
        s.beacon.color = new Color(1f, 0.85f, 0.45f);
        s.beacon.intensity = 1.1f;
        s.beacon.range = 3.5f;
        return s;
    }

    void Update()
    {
        if (opened)
        {
            if (lid) lid.localRotation = Quaternion.Slerp(lid.localRotation, Quaternion.Euler(0f, 0f, 75f), 6f * Time.deltaTime);
            if (beacon) beacon.intensity = Mathf.MoveTowards(beacon.intensity, 0f, Time.deltaTime * 2f);
            return;
        }
        if (beacon) beacon.intensity = 0.9f + 0.4f * Mathf.Sin(Time.time * 3f + transform.position.x);
        if (!player) return;
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 1.7f * 1.7f) return;
        opened = true;
        if (lid) lid.localPosition += new Vector3(-0.2f, 0.12f, 0f);
        OnOpen?.Invoke(this);
    }
}
