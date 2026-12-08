using System.Collections.Generic;
using UnityEngine;

// Keeps the street lamps cheap. Every lamp that lights a surface "per pixel" makes the computer draw that surface one more
// time, so a street of lamps multiplied the work of the whole picture. Here only the few lamps nearest the hero are drawn
// that way; the rest still shine, but as the cheap kind that is worked out per corner of the model inside the normal pass.
public class LightBudget : MonoBehaviour
{
    public System.Func<Vector3> focus;
    public int fullLights = 3;
    float next;
    readonly List<Light> lamps = new List<Light>();

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.4f;
        Vector3 f = focus != null ? focus() : transform.position;
        lamps.Clear();
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Point && l.enabled) lamps.Add(l);
        lamps.Sort((a, b) => (a.transform.position - f).sqrMagnitude.CompareTo((b.transform.position - f).sqrMagnitude));
        for (int i = 0; i < lamps.Count; i++)
        {
            LightRenderMode want = i < fullLights ? LightRenderMode.Auto : LightRenderMode.ForceVertex;
            if (lamps[i].renderMode != want) lamps[i].renderMode = want;
        }
    }
}
