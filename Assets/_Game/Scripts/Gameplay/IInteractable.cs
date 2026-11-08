using UnityEngine;

/// <summary>
/// Something the local player can use with the interact key (E). Implementers register themselves
/// with <see cref="DoorInteractor"/> in OnEnable and unregister in OnDisable.
/// </summary>
public interface IInteractable
{
    /// <summary>Text shown on screen while this is the targeted interactable, e.g. "E - Open door".</summary>
    string Prompt { get; }

    /// <summary>World position the player's distance is measured to (stays put while a door swings).</summary>
    Vector3 InteractPoint { get; }

    /// <summary>Horizontal reach in metres.</summary>
    float InteractRange { get; }

    /// <summary>Called on the machine of the player who pressed the key.</summary>
    void Interact();
}
