using UnityEngine;

// Floating damage numbers: white for normal hits, larger yellow for critical strikes, red when the hero is hurt.
public class DamageText : MonoBehaviour
{
    static Font font;

    TextMesh text;
    float age;
    Color color;

    public static void Spawn(Vector3 position, float amount, bool crit, bool hurtPlayer = false)
    {
        if (!font) font = UIKit.font ? UIKit.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GameObject go = new GameObject("Damage");
        go.transform.position = position + Vector3.up * 2.2f + Random.insideUnitSphere * 0.3f;
        TextMesh t = go.AddComponent<TextMesh>();
        t.font = font;
        go.GetComponent<MeshRenderer>().material = font.material;
        t.text = Mathf.RoundToInt(amount).ToString();
        t.anchor = TextAnchor.MiddleCenter;
        t.alignment = TextAlignment.Center;
        t.fontSize = 64;
        t.characterSize = crit ? 0.07f : 0.05f;
        t.fontStyle = crit ? FontStyle.Bold : FontStyle.Normal;
        DamageText d = go.AddComponent<DamageText>();
        d.text = t;
        d.color = hurtPlayer ? new Color(1f, 0.3f, 0.25f) : crit ? new Color(1f, 0.85f, 0.2f) : Color.white;
        t.color = d.color;
    }

    public static void SpawnText(Vector3 position, string message, Color color, float size = 0.045f)
    {
        if (!font) font = UIKit.font ? UIKit.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GameObject go = new GameObject("Float Text");
        go.transform.position = position + Vector3.up * 2.4f + UnityEngine.Random.insideUnitSphere * 0.2f;
        TextMesh t = go.AddComponent<TextMesh>();
        t.font = font;
        go.GetComponent<MeshRenderer>().material = font.material;
        t.text = message;
        t.anchor = TextAnchor.MiddleCenter;
        t.alignment = TextAlignment.Center;
        t.fontSize = 64;
        t.characterSize = size;
        t.fontStyle = FontStyle.Bold;
        DamageText d = go.AddComponent<DamageText>();
        d.text = t;
        d.color = color;
        t.color = color;
    }

    void Update()
    {
        age += Time.deltaTime;
        transform.position += Vector3.up * Time.deltaTime * 1.5f;
        if (Camera.main) transform.rotation = Camera.main.transform.rotation;
        Color c = color;
        c.a = Mathf.Clamp01(1f - (age - 0.4f) / 0.4f);
        text.color = c;
        if (age > 0.8f) Destroy(gameObject);
    }
}
