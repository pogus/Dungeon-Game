using UnityEngine;

/// <summary>Surface-only swimming; existing ledge traversal has priority. Simulated by PlayerController.</summary>
public sealed class PlayerSwimMotor : MonoBehaviour
{
    public float speed = 2.8f, immersion = .9f;
    CharacterController capsule;
    Animator animator;
    public bool IsActive { get; private set; }
    static readonly int Swimming = Animator.StringToHash("IsSwimming");
    public void Initialize(CharacterController c, Animator a) { capsule = c; animator = a; }
    public void Release() { IsActive = false; if (animator) animator.SetBool(Swimming, false); }
    public bool Tick(Vector3 direction)
    {
        var p = transform.position;
        if (!SurfaceWaterVolume.Find(p, out float h) || p.y > h + .2f) { Release(); return false; }
        // A shore shallow enough to stand in hands control back to normal walking.
        var hits = Physics.RaycastAll(new Vector3(p.x, h + .1f, p.z), Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits) if (hit.collider != capsule && !hit.collider.transform.IsChildOf(transform)) { Release(); return false; }
        IsActive = true;
        direction.y = 0; direction = Vector3.ClampMagnitude(direction, 1f);
        var delta = direction * (speed * Time.fixedDeltaTime);
        // Stay on the current surface until the next fixed step samples the new point.
        delta.y = Mathf.Clamp(h - immersion - p.y, -4f * Time.fixedDeltaTime, 4f * Time.fixedDeltaTime);
        capsule.Move(delta);
        if (direction.sqrMagnitude > .01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 10f * Time.fixedDeltaTime);
        if (animator) animator.SetBool(Swimming, true);
        return true;
    }
}
