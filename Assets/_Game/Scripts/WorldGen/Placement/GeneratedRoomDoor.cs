using UnityEngine;

/// <summary>A single shared doorway owned by a generated floor edge.</summary>
public sealed class GeneratedRoomDoor : MonoBehaviour, IInteractable
{
    public const float Width = 3f;
    public const float Height = 4f;
    public const float Range = 2.5f;
    [SerializeField, Tooltip("Editor Play Mode only. Enable on the host to try this door without a key.")]
    private bool testUnlock;
    private FloorManager floor;
    private int edgeIndex;
    private BoxCollider blocker;
    private Transform left, right, lockVisual;
    private bool unlocked;
    private float openness;
    private float lockShown = 1f;

    public bool IsOpen { get; private set; }
    public bool IsLocked => !unlocked && !string.IsNullOrEmpty(RequiredKey);
    public string RequiredKey { get; private set; }
    internal bool CanTestUnlock => Application.isEditor && (testUnlock || floor.ActiveConfig.TestUnlockDoors);
    public Vector3 InteractPoint => transform.position + Vector3.up;
    public float InteractRange => IsOpen ? -1f : Range; // open doors stay open: no prompt
    public string Prompt => IsLocked
        ? (CanTestUnlock ? "E - Test unlock" : TeamKeyring.Has(RequiredKey) ? "E - Unlock with the vault key" : "Locked - needs the vault key")
        : "E - Open door";

    private void OnEnable() { if (Application.isPlaying) DoorInteractor.Register(this); }
    private void OnDisable() => DoorInteractor.Unregister(this);

    internal void Build(FloorManager owner, int index, RoomSurfaceTheme theme, string key)
    {
        floor = owner;
        edgeIndex = index;
        RequiredKey = key;
        blocker = gameObject.AddComponent<BoxCollider>();
        blocker.center = Vector3.up * (Height * .5f);
        blocker.size = new Vector3(Width - .025f, Height - .035f, .22f);
        left = MakeLeaf("Left leaf", theme);
        right = MakeLeaf("Right leaf", theme);
        right.localRotation = Quaternion.Euler(0, 180, 0);
        foreach (float side in new[] { -1f, 1f })
            Detail(transform, "Guide rail", new Vector3(side * 1.49f, 2f, 0),
                new Vector3(.055f, 3.94f, .39f), theme ? theme.connectedDoorTrim : null);
        if (IsLocked)
        {
            lockVisual = new GameObject("Double-sided vault lock").transform;
            lockVisual.SetParent(transform, false);
            foreach (float side in new[] { -1f, 1f })
            {
                var metal = theme ? theme.connectedDoorLock : null;
                Detail(lockVisual, "Lock body", new Vector3(0, 1.63f, side * .27f),
                    new Vector3(.54f, .46f, .18f), metal);
                Detail(lockVisual, "Shackle left", new Vector3(-.17f, 1.94f, side * .27f),
                    new Vector3(.08f, .27f, .11f), metal);
                Detail(lockVisual, "Shackle right", new Vector3(.17f, 1.94f, side * .27f),
                    new Vector3(.08f, .27f, .11f), metal);
                Detail(lockVisual, "Shackle crown", new Vector3(0, 2.074f, side * .27f),
                    new Vector3(.40f, .08f, .11f), metal);
                Detail(lockVisual, "Keyhole", new Vector3(0, 1.65f, side * .366f),
                    new Vector3(.078f, .14f, .02f), theme ? theme.ceiling : null);
            }
        }
        PaintPose();
    }

    private Transform MakeLeaf(string label, RoomSurfaceTheme theme)
    {
        var leaf = new GameObject(label).transform;
        leaf.SetParent(transform, false);
        var body = theme ? (theme.connectedDoorBody ? theme.connectedDoorBody : theme.wall) : null;
        if (theme && theme.connectedDoorLeaf)
        {
            var mesh = theme.connectedDoorLeaf;
            leaf.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = leaf.gameObject.AddComponent<MeshRenderer>();
            var materials = new Material[mesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = i > 0 && theme.connectedDoorTrim ? theme.connectedDoorTrim : body;
            renderer.sharedMaterials = materials;
        }
        else Detail(leaf, "Stone leaf", Vector3.zero, new Vector3(Width * .5f, Height - .03f, .24f), body);
        return leaf;
    }

    private static void Detail(Transform parent, string label, Vector3 position, Vector3 size, Material material)
    {
        // Only the continuous doorway blocker participates in physics.
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = label;
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        if (Application.isPlaying) Destroy(collider);
        else DestroyImmediate(collider);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        if (material) part.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    public void Interact()
    {
        var session = LevelSession.Instance;
        bool networked = session && session.UsesDoorNetwork(this, edgeIndex);
        if (IsLocked && !CanTestUnlock)
        {
            // Without the team key a locked vault stays shut (the prompt says why). With it, E unlocks and opens;
            // the key is not consumed, so every locked vault on the floor opens the same way.
            if (!TeamKeyring.Has(RequiredKey)) return;
            if (networked) session.RequestDoorUnlock(edgeIndex);
            else if (TryUnlockWithKey(RequiredKey)) SetState(true, true);
            return;
        }
        if (networked) session.RequestDoorToggle(edgeIndex, IsOpen);
        else TryToggle(IsOpen);
    }

    internal bool CanReach(Vector3 playerPosition)
    {
        Vector3 local = transform.InverseTransformPoint(playerPosition);
        return Mathf.Abs(local.x) <= Width * .5f + .35f && local.y >= -.55f && local.y <= 2f &&
            local.x * local.x + local.z * local.z <= Range * Range;
    }

    // Called by trusted inventory/gameplay code on the host or in standalone play.
    public bool TryUnlockWithKey(string keyId)
    {
        if (!IsLocked || !string.Equals(RequiredKey, keyId, System.StringComparison.Ordinal)) return false;
        var session = LevelSession.Instance;
        if (session && session.UsesDoorNetwork(this, edgeIndex))
            return session.UnlockGeneratedDoor(edgeIndex);
        SetState(IsOpen, true);
        return true;
    }

    internal bool TryToggle(bool expectedOpen)
    {
        if (IsOpen != expectedOpen || (IsLocked && !CanTestUnlock) || (IsOpen && OpeningOccupied())) return false;
        SetState(!IsOpen, true);
        return true;
    }

    private bool OpeningOccupied()
    {
        foreach (var player in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
        {
            var capsule = player.GetComponent<CharacterController>();
            if (!capsule || !capsule.enabled) continue;
            Vector3 local = transform.InverseTransformPoint(capsule.bounds.center);
            Vector3 extent = capsule.bounds.extents;
            if (Mathf.Abs(local.x) < Width * .5f + capsule.radius &&
                Mathf.Abs(local.z) < .32f + capsule.radius && local.y + extent.y > 0 &&
                local.y - extent.y < Height) return true;
        }
        return false;
    }

    internal void SetState(bool open, bool isUnlocked)
    {
        IsOpen = open;
        unlocked = isUnlocked;
        if (!open) blocker.enabled = true;
    }

    private void Update()
    {
        var session = LevelSession.Instance;
        if (session && session.UsesDoorNetwork(this, edgeIndex))
        {
            session.ReadGeneratedDoor(edgeIndex, out bool open, out bool isUnlocked);
            if (open != IsOpen || isUnlocked != unlocked) SetState(open, isUnlocked);
        }
        Animate();
    }

#if UNITY_EDITOR
    public void SetAuditOpen()
    {
        openness = 1f;
        PaintPose();
    }
#endif

    private void Animate()
    {
        if (lockVisual)
        {
            // Unlock: the padlocks shrink away over 0.4 s while the leaves start to slide (no pop, no flash).
            float shownNext = Mathf.MoveTowards(lockShown, IsLocked ? 1f : 0f, Time.deltaTime / .4f);
            if (shownNext != lockShown)
            {
                lockShown = shownNext;
                lockVisual.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, lockShown);
                lockVisual.gameObject.SetActive(lockShown > 0f);
            }
        }
        float next = Mathf.MoveTowards(openness, IsOpen ? 1f : 0f, Time.deltaTime / .65f);
        if (next == openness) return;
        openness = next;
        PaintPose();
    }

    private void PaintPose()
    {
        float visible = 1f - Mathf.SmoothStep(0, 1, openness);
        float center = Width * .5f - Width * .25f * visible;
        left.localPosition = new Vector3(-center, Height * .5f, 0);
        right.localPosition = new Vector3(center, Height * .5f, 0);
        left.localScale = right.localScale = new Vector3(Mathf.Max(.001f, visible), 1, 1);
        left.gameObject.SetActive(openness < 1f);
        right.gameObject.SetActive(openness < 1f);
        blocker.enabled = openness < 1f;
    }
}
