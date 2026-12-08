using UnityEngine;
using UnityEngine.EventSystems;

// The live hero in the CHARACTER screen: a small camera films the real hero (with whatever is equipped right now)
// into a picture the screen shows between the gear slots. Drag the picture to turn the hero.
public class HeroPreview : MonoBehaviour
{
    static HeroPreview instance;
    public static int Users;          // how many open screens are showing the picture

    Transform target;
    Camera cam;
    Light key, rim;
    RenderTexture rt;
    float yaw = 20f;
    int homeLayer;
    bool live;

    public static RenderTexture Show(Transform hero)
    {
        if (!hero) return null;
        if (!instance)
        {
            instance = new GameObject("Hero Preview").AddComponent<HeroPreview>();
            instance.Build();
        }
        if (instance.target != hero)
        {
            if (instance.live) instance.Stop();
            instance.target = hero;
            instance.head = instance.foot = null;
            instance.yaw = 20f;
        }
        return instance.rt;
    }

    public static void Turn(float degrees) { if (instance) instance.yaw += degrees; }

    void Build()
    {
        rt = new RenderTexture(600, 710, 24) { antiAliasing = 4, name = "Hero Preview" };
        cam = new GameObject("Hero Preview Cam").AddComponent<Camera>();
        cam.transform.SetParent(transform, false);
        cam.fieldOfView = 28f;
        cam.cullingMask = 1 << HeroShowcase.Layer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.085f, 0.085f, 1f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 15f;
        cam.targetTexture = rt;
        cam.enabled = false;
        InkEffect ink = cam.gameObject.AddComponent<InkEffect>();
        ink.fadeWithFog = false;
        ink.vignette = 0f;
        ink.glow = false;
        ink.halftone = 0.3f;
        ink.misprint = 0f;

        key = MakeLight(new Color(1f, 0.93f, 0.85f), 1.5f);
        rim = MakeLight(new Color(0.6f, 0.75f, 1f), 1.6f);
    }

    Light MakeLight(Color c, float intensity)
    {
        Light l = new GameObject("Hero Preview Light").AddComponent<Light>();
        l.transform.SetParent(transform, false);
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = 8f;
        l.cullingMask = 1 << HeroShowcase.Layer;
        l.enabled = false;
        return l;
    }

    void LateUpdate()
    {
        if (Users <= 0 || !target)
        {
            if (live) Stop();
            return;
        }
        if (!live)
        {
            homeLayer = target.gameObject.layer;
            live = true;
            cam.enabled = key.enabled = rim.enabled = true;
        }
        // Every frame, so gear put on while the screen is open is filmed too.
        HeroShowcase.SetLayer(target.gameObject, HeroShowcase.Layer);

        // Measured from the skeleton (feet to the top of the head), which is right for every model.
        if (!head) head = Find(target, "head");
        if (!foot) foot = Find(target, "foot_l");
        Vector3 feet = target.position;
        if (foot) feet.y = Mathf.Min(feet.y, foot.position.y - 0.1f);
        float height = head ? Mathf.Clamp(head.position.y + 0.3f - feet.y, 1.2f, 3.2f) : 2f;

        Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * target.forward;
        Vector3 look = feet + Vector3.up * (height * 0.5f);
        cam.transform.position = look + dir * (height * 2.5f) + Vector3.up * 0.15f;
        cam.transform.LookAt(look);
        key.transform.position = look + dir * 2.6f + cam.transform.right * -1.6f + Vector3.up * 1.6f;
        rim.transform.position = look - dir * 2f + cam.transform.right * 1.4f + Vector3.up * 1.2f;
    }

    Transform head, foot;

    static Transform Find(Transform t, string name)
    {
        if (t.name.ToLower() == name) return t;
        foreach (Transform c in t) { Transform r = Find(c, name); if (r) return r; }
        return null;
    }

    void Stop()
    {
        live = false;
        if (cam) cam.enabled = false;
        if (key) key.enabled = false;
        if (rim) rim.enabled = false;
        if (target) HeroShowcase.SetLayer(target.gameObject, homeLayer);
    }

    void OnDestroy()
    {
        if (live) Stop();
        if (rt) rt.Release();
    }
}

// Sits on the picture in the CHARACTER screen: keeps the preview running while it exists, and turns the hero when dragged.
public class HeroPreviewView : MonoBehaviour, IDragHandler
{
    void Awake() => HeroPreview.Users++;
    void OnDestroy() => HeroPreview.Users--;
    public void OnDrag(PointerEventData e) => HeroPreview.Turn(-e.delta.x * 0.6f);
}
