using UnityEngine;

/// <summary>Lifts the kept face out of the casket after the existing lid action activates it.</summary>
[DisallowMultipleComponent]
public sealed class HallKeptFaceRise : MonoBehaviour
{
    [SerializeField, Min(0)] float travel = .47f;
    [SerializeField, Min(0)] float lidClearanceDelay = .23f;
    [SerializeField, Min(.01f)] float riseDuration = .62f;

    Vector3 raisedPosition;
    float activeAt;
    bool rising;

    void Awake() => raisedPosition = transform.localPosition;

    void OnEnable()
    {
        activeAt = Time.time;
        rising = true;
        transform.localPosition = raisedPosition - Vector3.up * travel;
    }

    void Update()
    {
        if (!rising) return;
        float progress = Mathf.Clamp01((Time.time - activeAt - lidClearanceDelay) / riseDuration);
        transform.localPosition = raisedPosition - Vector3.up * (travel * (1 - Mathf.SmoothStep(0, 1, progress)));
        rising = progress < 1;
    }
}

