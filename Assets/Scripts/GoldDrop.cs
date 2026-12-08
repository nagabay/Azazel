using System;
using System.Collections.Generic;
using UnityEngine;

// A pile of gold coins on the street. Walk near it and it flies to you, like in Diablo.
public class GoldDrop : MonoBehaviour
{
    public static readonly List<GoldDrop> All = new List<GoldDrop>();
    public static Transform player;
    public static event Action<GoldDrop> OnPickup;

    const float MagnetRadius = 3.2f;
    const float PickupRadius = 0.9f;

    public int amount;
    bool flying;
    float speed;

    public static void Spawn(int amount, Vector3 position)
    {
        if (amount <= 0) return;
        GameObject root = new GameObject("Gold " + amount);
        Vector2 scatter = UnityEngine.Random.insideUnitCircle * 0.8f;
        root.transform.position = new Vector3(position.x + scatter.x, GroundHeight.Y(position.x + scatter.x, position.z + scatter.y) + 0.05f, position.z + scatter.y);
        root.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);

        Color gold = new Color(1f, 0.78f, 0.2f);
        int coins = Mathf.Clamp(2 + amount / 6, 2, 7);
        for (int i = 0; i < coins; i++)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(root.transform, false);
            Vector2 o = UnityEngine.Random.insideUnitCircle * 0.18f;
            c.transform.localPosition = new Vector3(o.x, 0.02f + i * 0.035f, o.y);
            c.transform.localScale = new Vector3(0.22f, 0.015f, 0.22f);
            c.transform.localRotation = Quaternion.Euler(UnityEngine.Random.Range(-12f, 12f), 0f, UnityEngine.Random.Range(-12f, 12f));
            Material m = c.GetComponent<Renderer>().material;
            m.color = gold;
            m.SetFloat("_Metallic", 0.8f);
            m.SetFloat("_Glossiness", 0.7f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", gold * 0.6f);
            c.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        root.AddComponent<GoldDrop>().amount = amount;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update()
    {
        if (!player) return;
        Vector3 target = player.position + Vector3.up * 0.8f;
        Vector3 d = target - transform.position;
        Vector3 flat = new Vector3(d.x, 0f, d.z);
        if (!flying && flat.magnitude < MagnetRadius) flying = true;
        if (!flying) return;

        speed = Mathf.Min(speed + 30f * Time.deltaTime, 18f);
        transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
        transform.Rotate(0f, 720f * Time.deltaTime, 0f);
        if ((target - transform.position).magnitude < PickupRadius)
        {
            OnPickup?.Invoke(this);
            Destroy(gameObject);
        }
    }
}
