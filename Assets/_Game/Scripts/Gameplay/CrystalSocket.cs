using UnityEngine;

/// <summary>
/// Sits on OrbSocket_1..3 (P1_Platform). E next to an EMPTY socket while carrying a crystal places it
/// (OrbAltar.SetFilled(index, true)); E next to a FILLED socket while carrying nothing takes the crystal back
/// (SetFilled(index, false)). Registered with DoorInteractor like HouseDoor, so the E key, the facing test and the
/// local pause gate are shared. In a network game E asks the server (LevelSession.Hub).
/// </summary>
public sealed class CrystalSocket : MonoBehaviour, IInteractable
{
    public OrbAltar altar;
    [Range(0, 2)] public int index;
    [SerializeField] private float interactRange = 2.2f;
    [Tooltip("Where a placed crystal snaps to. Empty = altar.diamonds[index].")]
    [SerializeField] private Transform centre;

    private CrystalPickup occupant;
    public CrystalPickup Occupant => occupant;
    public bool IsEmpty => occupant == null;
    public Vector3 Centre => centre != null ? centre.position : (altar != null && altar.diamonds[index] != null ? altar.diamonds[index].transform.position : transform.position + Vector3.up * 3f);

    public string Prompt => occupant == null ? "E - Place crystal" : "E - Take crystal";
    public Vector3 InteractPoint => transform.position;
    public float InteractRange
    {
        get
        {
            bool carrying = CrystalPickup.LocalCarried != null;
            return (occupant == null && carrying) || (occupant != null && !carrying) ? interactRange : -1f;
        }
    }

    private void OnEnable() { DoorInteractor.Register(this); }
    private void OnDisable() { DoorInteractor.Unregister(this); }

    public void Interact()
    {
        var session = LevelSession.Instance;
        if (session && session.IsNetworked) session.RequestSocket(this, occupant == null);
        else if (occupant == null) TryPlace(CrystalPickup.LocalCarried); else TryTake();
    }

    /// <summary>Synced state: the crystal now sits here.</summary>
    internal void ApplyPlaced(CrystalPickup crystal)
    {
        if (altar == null) return;
        occupant = crystal;
        crystal.SetPlaced(Centre, index);
        altar.SetFilled(index, true);
    }

    /// <summary>Synced state: the crystal left this pedestal.</summary>
    internal void ApplyEmpty()
    {
        if (occupant == null) return;
        occupant = null;
        if (altar != null) altar.SetFilled(index, false);
    }

    public bool TryPlace(CrystalPickup crystal)
    {
        if (crystal == null || occupant != null || !crystal.IsCarried || altar == null) return false;
        occupant = crystal;
        crystal.SetPlaced(Centre, index);
        altar.SetFilled(index, true);
        return true;
    }

    public bool TryTake()
    {
        if (occupant == null || CrystalPickup.LocalCarried != null) return false;
        var c = occupant; occupant = null;
        altar.SetFilled(index, false);
        c.SetTaken(0);
        return true;
    }

    /// <summary>Editor/test hook: forget the occupant without touching the altar (used when resetting a scene).</summary>
    public void ClearOccupant() { occupant = null; }
}
