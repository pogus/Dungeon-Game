using UnityEngine;

public class Door : MonoBehaviour
{
    private Animator animator;
    private bool isOpen = false;

    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
    }

    public void RequestToggle()
    {
        ToggleDoor(); // replace with RPC later
    }

    private bool isAnimating = false;

    public void ToggleDoor()
    {
        if (isAnimating) return;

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