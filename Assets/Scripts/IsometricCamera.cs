using UnityEngine;
using UnityEngine.EventSystems;

public class IsometricCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(-10f, 14f, -10f);
    public float smoothing = 8f;
    public float zoom = 0.8f;       // mouse wheel: 0.55 (close) to 1.4 (far). Starts a little closer, so the figures read well.

    public void Snap()
    {
        if (target) transform.position = target.position + offset * zoom;
    }

    void LateUpdate()
    {
        if (!target) return;
        if (shakeOffset != Vector3.zero) { transform.position -= shakeOffset; shakeOffset = Vector3.zero; }
        bool overUI = EventSystem.current && EventSystem.current.IsPointerOverGameObject();
        if (!overUI && Time.timeScale > 0f && !PlayerController.Aiming)   // while a grenade is aimed the wheel picks its type
            zoom = Mathf.Clamp(zoom - Input.mouseScrollDelta.y * 0.08f, 0.55f, 1.4f);

        transform.position = Vector3.Lerp(transform.position, target.position + offset * zoom, smoothing * Time.unscaledDeltaTime);
        transform.LookAt(target.position + Vector3.up * 0.5f);

        // Explosions and heavy blows shake the view for a moment (the shake is not kept in the follow position).
        if (CombatFx.Shake > 0.01f && Time.timeScale > 0f)
        {
            shakeOffset = Random.insideUnitSphere * CombatFx.Shake;
            transform.position += shakeOffset;
            CombatFx.Shake = Mathf.MoveTowards(CombatFx.Shake, 0f, Time.unscaledDeltaTime * 2.2f);
        }
        else CombatFx.Shake = 0f;
    }

    Vector3 shakeOffset;
}
