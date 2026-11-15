using UnityEngine;

/// <summary>
/// One of the two choices in the red end room, used with the interact key (E) through <see cref="DoorInteractor"/>:
/// continue to the next level, or end the adventure and return to the hub village.
/// The request goes to <see cref="LevelSession"/>; the host decides and everyone travels together.
/// </summary>
public class LevelChoice : MonoBehaviour, IInteractable
{
    public enum Kind { Continue, Return }

    [SerializeField] private Kind kind;
    [SerializeField] private string prompt = "E - Continue";
    [SerializeField] private Vector3 interactLocalPoint;
    [SerializeField] private float interactRange = 2.6f;

    public Kind ChoiceKind => kind;
    public string Prompt => LevelFlow.IsTravelling ? "" : prompt;
    public Vector3 InteractPoint => transform.TransformPoint(interactLocalPoint);
    public float InteractRange => LevelFlow.IsTravelling ? 0f : interactRange;

    public void Configure(Kind k, string promptText, Vector3 localPoint)
    {
        kind = k; prompt = promptText; interactLocalPoint = localPoint;
    }

    void OnEnable() { DoorInteractor.Register(this); }
    void OnDisable() { DoorInteractor.Unregister(this); }

    public void Interact()
    {
        var session = LevelSession.Instance;
        if (session == null) { Debug.LogWarning("[LevelChoice] No LevelSession (hub not loaded)."); return; }
        if (kind == Kind.Continue) session.RequestContinue();
        else session.RequestReturn();
    }
}
