using System.Collections.Generic;
using UnityEngine;

public class MushroomBounce : MonoBehaviour
{
    public float jumpBoostForce = 15f;
    public string playerTag = "Player";
    public Transform mushroomTop; // Assign the top part of the mushroom that animates

    [Tooltip("How much the player follows the mushroom downward during the compress phase. " +
             "0 = player stays in place (prevents sinking into mesh), 1 = full follow.")]
    [SerializeField, Range(0f, 1f)] private float downwardFollowScale = 0f;

    private Animator animator;
    private List<PlayerController> activePlayers = new List<PlayerController>();
    private Vector3 lastMushroomPosition;
    private bool isBouncing = false;

    void Start()
    {
        animator = GetComponent<Animator>();
        
        // If no mushroom top is assigned, use this transform
        if (mushroomTop == null)
            mushroomTop = transform;
            
        lastMushroomPosition = mushroomTop.position;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(playerTag))
        {
            PlayerController controller = other.GetComponent<PlayerController>();
            if (controller != null && !activePlayers.Contains(controller))
            {
                // Add player to active list to follow mushroom movement
                activePlayers.Add(controller);
                
                // Tell player to prepare for bounce (disable gravity temporarily)
                // This resets the jump animation state
                controller.StartMushroomBounce();

                // Trigger animation
                if (animator != null)
                {
                    animator.SetTrigger("DoBounce");
                    isBouncing = true;
                }
            }
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(playerTag))
        {
            PlayerController controller = other.GetComponent<PlayerController>();
            if (controller != null && activePlayers.Contains(controller))
            {
                activePlayers.Remove(controller);
            }
        }
    }

    void LateUpdate()
    {
        // Make players follow the mushroom's vertical movement during animation
        if (activePlayers.Count > 0 && isBouncing)
        {
            Vector3 mushroomDelta = mushroomTop.position - lastMushroomPosition;
            
            // Only apply vertical movement to players
            if (Mathf.Abs(mushroomDelta.y) > 0.001f)
            {
                foreach (PlayerController player in activePlayers)
                {
                    if (player != null)
                    {
                        bool isMovingUp = mushroomDelta.y > 0.001f;

                        // Scale downward movement to prevent the player sinking into the mushroom mesh.
                        // Upward movement is always applied at full strength for a responsive launch feel.
                        float effectiveDelta = isMovingUp
                            ? mushroomDelta.y
                            : mushroomDelta.y * downwardFollowScale;

                        player.ApplyMushroomMovement(effectiveDelta, isMovingUp);
                    }
                }
            }
        }
        
        lastMushroomPosition = mushroomTop.position;
    }

    // This is called by an Animation Event when the mushroom launches the player
    public void LaunchPlayer()
    {
        for (int i = activePlayers.Count - 1; i >= 0; i--)
        {
            PlayerController player = activePlayers[i];
            if (player != null)
            {
                player.SetBounceVelocity(jumpBoostForce);
            }
        }
        
        // Clear the list and reset bounce state
        activePlayers.Clear();
        isBouncing = false;
    }

    // Optional: Call this at the end of the animation to ensure cleanup
    public void EndBounce()
    {
        isBouncing = false;
        activePlayers.Clear();
    }
}