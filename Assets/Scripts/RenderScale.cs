using UnityEngine;

// Decides how many pixels the 3D picture is drawn with. The heroes and enemies are small on screen, so they need every
// pixel the screen has: the default ("sharp") draws the world at the screen's full size. Smooth-edge sampling is left off
// there (the ink lines already cover stair-steps, and on a Retina screen it cost almost half of every frame).
// SETTINGS can switch to "fast": half the screen's size on very dense screens, for weak graphics chips.
[RequireComponent(typeof(Camera))]
public class RenderScale : MonoBehaviour
{
    Camera cam, screenCam;
    RenderTexture rt;
    int forW, forH;

    // The ray under the mouse. Use this instead of cam.ScreenPointToRay: it is right at any drawing size.
    public static Ray MouseRay(Camera c)
    {
        Vector3 m = Input.mousePosition;
        return c.ViewportPointToRay(new Vector3(m.x / Mathf.Max(Screen.width, 1), m.y / Mathf.Max(Screen.height, 1), 0f));
    }

    public static bool Fast
    {
        get => PlayerPrefs.GetInt("fastPicture", 0) == 1;
        set { PlayerPrefs.SetInt("fastPicture", value ? 1 : 0); changed = true; }
    }
    static bool changed;
    public int Lines => rt ? rt.height : Screen.height;

    int TargetHeight()
    {
        int h = Screen.height;
        if (!Fast || h <= 1200) return h;
        return Mathf.Max(h / 2, 900);
    }

    void OnEnable() { cam = GetComponent<Camera>(); }

    void LateUpdate()
    {
        if (Screen.width == forW && Screen.height == forH && !changed) return;
        changed = false;
        forW = Screen.width; forH = Screen.height;
        int h = TargetHeight();
        Release();
        int w = Mathf.Max(16, Mathf.RoundToInt(Screen.width * (h / (float)Screen.height)));
        RenderTextureFormat fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float) ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.DefaultHDR;
        rt = new RenderTexture(w, h, 24, fmt) { name = "World picture", filterMode = FilterMode.Bilinear, antiAliasing = 1 };
        cam.targetTexture = rt;
        if (!screenCam)
        {
            GameObject g = new GameObject("Screen Camera");
            screenCam = g.AddComponent<Camera>();
            screenCam.cullingMask = 0;
            screenCam.clearFlags = CameraClearFlags.SolidColor;
            screenCam.backgroundColor = Color.black;
            screenCam.depth = cam.depth + 10f;
            screenCam.allowHDR = false;
            screenCam.allowMSAA = false;
            screenCam.useOcclusionCulling = false;
            g.AddComponent<ScreenBlit>();
        }
        screenCam.GetComponent<ScreenBlit>().source = rt;
        screenCam.enabled = true;
    }

    void Release()
    {
        if (cam) cam.targetTexture = null;
        if (rt) { rt.Release(); Destroy(rt); rt = null; }
        if (screenCam) screenCam.enabled = false;
    }

    void OnDisable() { Release(); forW = forH = 0; }
    void OnDestroy() { if (screenCam) Destroy(screenCam.gameObject); }
}

public class ScreenBlit : MonoBehaviour
{
    public RenderTexture source;
    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (source) Graphics.Blit(source, dst);
        else Graphics.Blit(src, dst);
    }
}
