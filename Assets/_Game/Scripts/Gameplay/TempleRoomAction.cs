using UnityEngine;

/// <summary>A one-way mechanism in a generated room. Its state belongs to the current floor.</summary>
public sealed class TempleRoomAction : MonoBehaviour, IInteractable
{
    private static readonly int RuneColor = Shader.PropertyToID("_Color");
    [SerializeField] private string prompt = "Release";
    [SerializeField] private Transform movingPart;
    [SerializeField] private Vector3 travel;
    [SerializeField] private Vector3 turn;
    [SerializeField] private TempleRoomAction prerequisite;
    [SerializeField] private GameObject resolvedIndicator;
    [SerializeField] private GameObject[] sequenceIndicators;
    [SerializeField] private bool incorrectChoice;
    [SerializeField] private Transform[] pressFaces;
    [Tooltip("Optional reward hook. Invoked once on the server, or locally in standalone play.")]
    [SerializeField] private UnityEngine.Events.UnityEvent onAuthoritativeResolve;

    private Vector3 startPosition;
    private Quaternion startRotation;
    private float progress;
    private float retryUntil;
    private int roomIndex = -1;
    private int actionIndex;
    private float resolvedAt;
    private int nextIndicator;
    private Vector3[] restingFaces;
    private Renderer[] pressRunes;
    private Color[] restingRuneColors;
    private MaterialPropertyBlock pressProperties;
    private float lastPressDepth, lastPressTint;
    private float pressedAt = float.NegativeInfinity;

    public bool Resolved { get; private set; }
    public bool CanResolve => isActiveAndEnabled && !Resolved && !incorrectChoice &&
        (!prerequisite || prerequisite.Resolved);
    public string Prompt => Time.time < retryUntil ? "Seal rejected. Try another." : "E - " + prompt;
    public Vector3 InteractPoint => transform.position;
    public float InteractRange => !Resolved && (!prerequisite || prerequisite.Resolved) ? 2.5f : -1f;

    private void Awake()
    {
        if (movingPart)
        {
            startPosition = movingPart.localPosition;
            startRotation = movingPart.localRotation;
        }
        if (resolvedIndicator) resolvedIndicator.SetActive(false);
        if (pressFaces != null && pressFaces.Length > 0)
        {
            restingFaces = new Vector3[pressFaces.Length];
            pressRunes = new Renderer[pressFaces.Length];
            restingRuneColors = new Color[pressFaces.Length];
            pressProperties = new MaterialPropertyBlock();
            for (int i = 0; i < pressFaces.Length; i++)
            {
                var face = pressFaces[i];
                if (!face) continue;
                restingFaces[i] = face.localPosition;
                foreach (var renderer in face.GetComponentsInChildren<Renderer>())
                {
                    var material = renderer.sharedMaterial;
                    if (!material || !material.HasProperty("_Glow") || !material.HasProperty(RuneColor)) continue;
                    pressRunes[i] = renderer;
                    restingRuneColors[i] = material.GetColor(RuneColor);
                    break;
                }
            }
        }
        if (sequenceIndicators != null)
            foreach (var indicator in sequenceIndicators)
                if (indicator) indicator.SetActive(false);
    }

    private void OnEnable() => DoorInteractor.Register(this);
    private void OnDisable() => DoorInteractor.Unregister(this);

    internal void Bind(int room, int index)
    {
        roomIndex = room;
        actionIndex = index;
    }

    public void Interact()
    {
        if (InteractRange < 0) return;
        pressedAt = Time.time;
        if (incorrectChoice)
        {
            retryUntil = Time.time + 2f;
            return;
        }
        if (roomIndex >= 0 && LevelSession.Instance)
            LevelSession.Instance.RequestRoomAction(roomIndex, actionIndex);
        else
            Resolve(authoritative: true);
    }

    internal void Resolve(bool authoritative = false)
    {
        if (Resolved) return;
        Resolved = true;
        resolvedAt = Time.time;
        if (float.IsNegativeInfinity(pressedAt)) pressedAt = Time.time;
        if (resolvedIndicator) resolvedIndicator.SetActive(true);
        if (authoritative) onAuthoritativeResolve?.Invoke();
    }

    private void Update()
    {
        if (!Resolved && roomIndex >= 0 && LevelSession.Instance &&
            LevelSession.Instance.IsRoomActionResolved(roomIndex, actionIndex))
            Resolve();
        UpdatePressFaces();
        if (!Resolved) return;
        if (sequenceIndicators != null && nextIndicator < sequenceIndicators.Length &&
            Time.time >= resolvedAt + nextIndicator * .38f)
        {
            var indicator = sequenceIndicators[nextIndicator++];
            if (indicator) indicator.SetActive(true);
        }
        if (!movingPart || progress >= 1f) return;
        progress = Mathf.MoveTowards(progress, 1f, Time.deltaTime / 0.65f);
        float ease = Mathf.SmoothStep(0f, 1f, progress);
        movingPart.SetLocalPositionAndRotation(startPosition + travel * ease,
            startRotation * Quaternion.Euler(turn * ease));
    }

    private void UpdatePressFaces()
    {
        if (restingFaces == null) return;
        float elapsed = Time.time - pressedAt;
        float depth = Mathf.Min(Mathf.Clamp01(elapsed / .09f), Mathf.Clamp01((.36f - elapsed) / .18f));
        float tint = Mathf.Min(Mathf.Clamp01(elapsed / .12f), Mathf.Clamp01((.95f - elapsed) / .3f));
        if (depth == lastPressDepth && tint == lastPressTint) return;
        lastPressDepth = depth;
        lastPressTint = tint;
        Color response = incorrectChoice ? new Color(1.5f, .53f, .11f) : new Color(.55f, 1.45f, .24f);
        for (int i = 0; i < pressFaces.Length; i++)
        {
            var face = pressFaces[i];
            if (face) face.localPosition = restingFaces[i] + face.localRotation * Vector3.forward * (.09f * depth);
            var rune = pressRunes[i];
            if (!rune) continue;
            rune.GetPropertyBlock(pressProperties);
            pressProperties.SetColor(RuneColor, Color.Lerp(restingRuneColors[i], response, tint));
            rune.SetPropertyBlock(pressProperties);
        }
    }
}
