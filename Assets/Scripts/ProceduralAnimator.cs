using UnityEngine;

// Fake animation until we have real clips: bob and lean while moving, twist on attack.
public class ProceduralAnimator : MonoBehaviour
{
    public Transform model;
    public float bobHeight = 0.08f;
    public float stepSpeed = 11f;
    public float leanAngle = 8f;
    public float fullSpeed = 5f;

    Vector3 lastPos;
    Vector3 baseLocalPos;
    Quaternion baseLocalRot;
    float phase;
    float attackTime = -1f;

    void Start()
    {
        if (!model) { enabled = false; return; }
        baseLocalPos = model.localPosition;
        baseLocalRot = model.localRotation;
        lastPos = transform.position;
    }

    public void PlayAttack() => attackTime = 0f;

    void LateUpdate()
    {
        Vector3 v = (transform.position - lastPos) / Mathf.Max(Time.deltaTime, 0.0001f);
        lastPos = transform.position;
        v.y = 0f;
        float moving = Mathf.Clamp01(v.magnitude / fullSpeed);

        phase += Time.deltaTime * stepSpeed * (0.25f + moving);
        float bob = Mathf.Abs(Mathf.Sin(phase)) * bobHeight * moving;
        float sway = Mathf.Sin(phase) * 5f * moving;
        Quaternion rot = baseLocalRot * Quaternion.Euler(leanAngle * moving, 0f, sway);

        if (attackTime >= 0f)
        {
            attackTime += Time.deltaTime;
            float k = attackTime / 0.25f;
            if (k >= 1f) attackTime = -1f;
            else
            {
                float s = Mathf.Sin(k * Mathf.PI);
                rot *= Quaternion.Euler(20f * s, Mathf.Lerp(-55f, 55f, k) * s, 0f);
            }
        }

        model.localPosition = baseLocalPos + Vector3.up * bob;
        model.localRotation = rot;
    }
}
