using UnityEngine;

// Animator-based door (dungeon doors). Village houses use HouseDoor, which is networked; this one is
// still local-only. Both work with the E key through IInteractable / DoorInteractor.
public class Door : MonoBehaviour, IInteractable
{
    private Animator animator;
    private bool isOpen = false;

    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
    }

    void OnEnable() { DoorInteractor.Register(this); }
    void OnDisable() { DoorInteractor.Unregister(this); }

    public string Prompt => isOpen ? "E - Close door" : "E - Open door";
    public Vector3 InteractPoint => transform.position;
    public float InteractRange => 2.5f;
    public void Interact() { RequestToggle(); }

    public void RequestToggle()
    {
        ToggleDoor(); // replace with RPC later
    }

    private bool isAnimating = false;

    public void ToggleDoor()
    {
        if (isAnimating || animator == null) return;

        isOpen = !isOpen;
        isAnimating = true;

        if (isOpen)
        {
            animator.SetFloat("Speed", 1f);
            animator.Play("DoorOpen", 0, 0f);
        }
        else
        {
            animator.SetFloat("Speed", -1f);
            animator.Play("DoorOpen", 0, 1f);
        }

        Invoke(nameof(ResetAnimation), 1f); // match animation length
    }

    void ResetAnimation()
    {
        isAnimating = false;
    }
}
