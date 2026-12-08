using UnityEngine;
using UnityEngine.EventSystems;

public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public RectTransform background;
    public RectTransform handle;
    public float radius = 120f;

    public Vector2 Value { get; private set; }

    public void OnPointerDown(PointerEventData e) => OnDrag(e);

    public void OnDrag(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(background, e.position, e.pressEventCamera, out Vector2 local);
        Value = Vector2.ClampMagnitude(local / radius, 1f);
        handle.anchoredPosition = Value * radius;
    }

    public void OnPointerUp(PointerEventData e)
    {
        Value = Vector2.zero;
        handle.anchoredPosition = Vector2.zero;
    }
}
