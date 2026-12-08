using System.Collections.Generic;
using UnityEngine;

// Red healing orb dropped by enemies. Walking into it heals 12% of life and refills one potion.
public class HealthOrb : MonoBehaviour
{
    public static readonly List<HealthOrb> All = new List<HealthOrb>();
    public static Transform player;

    float life = 20f;

    public static void Spawn(Vector3 position)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.name = "Health Orb";
        Destroy(g.GetComponent<Collider>());
        g.transform.position = new Vector3(position.x + Random.Range(-0.6f, 0.6f), 0f, position.z + Random.Range(-0.6f, 0.6f));
        g.transform.position += Vector3.up * (GroundHeight.Y(g.transform.position) + 0.5f);
        g.transform.localScale = Vector3.one * 0.38f;
        Renderer r = g.GetComponent<Renderer>();
        Color c = new Color(0.9f, 0.08f, 0.08f);
        r.material.color = c;
        r.material.EnableKeyword("_EMISSION");
        r.material.SetColor("_EmissionColor", c * 2.5f);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        g.AddComponent<HealthOrb>();
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Update()
    {
        life -= Time.deltaTime;
        if (life <= 0f) { Destroy(gameObject); return; }
        transform.position = new Vector3(transform.position.x, GroundHeight.Y(transform.position) + 0.5f + Mathf.Sin(Time.time * 4f) * 0.08f, transform.position.z);

        if (!player) return;
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 1.6f * 1.6f) return;

        Health h = player.GetComponent<Health>();
        PlayerStats s = player.GetComponent<PlayerStats>();
        if (h && !h.IsDead) h.Heal(h.maxHealth * 0.12f);
        if (s && s.potions < s.maxPotions) { s.potions++; s.Changed(); }
        Destroy(gameObject);
    }
}
