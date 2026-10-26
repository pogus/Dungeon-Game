using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The big local-only character view in the lobby: an off-screen stage whose camera renders the
/// selected model, playing idle, into a RawImage. Only this machine sees it; other players only
/// see your icon next to your name.
/// </summary>
public class CharacterPreviewStage : MonoBehaviour
{
    [SerializeField] private Camera previewCamera;
    [Tooltip("Turntable the model stands on; carries the Animator that plays idle.")]
    [SerializeField] private Animator pivot;
    [SerializeField] private RawImage display;
    [Tooltip("Hides the stage while this group is invisible (the lobby view fades with a CanvasGroup).")]
    [SerializeField] private CanvasGroup visibleWith;
    [SerializeField] private int textureSize = 1024;
    [SerializeField] private float spinDamping = 4f;

    private RenderTexture target;
    private float spinVelocity;
    private bool dragging;

    private void Awake()
    {
        target = new RenderTexture(textureSize, textureSize, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "CharacterPreview" };
        previewCamera.targetTexture = target;
        display.texture = target;

        var roster = CharacterRoster.Instance;
        if (roster != null) pivot.runtimeAnimatorController = roster.previewController;
    }

    private void OnDestroy()
    {
        if (previewCamera != null) previewCamera.targetTexture = null;
        if (target != null) target.Release();
    }

    private void Update()
    {
        previewCamera.enabled = visibleWith == null || visibleWith.alpha > 0.01f;

        if (!dragging && Mathf.Abs(spinVelocity) > 0.01f)
        {
            pivot.transform.Rotate(0f, spinVelocity * Time.deltaTime, 0f, Space.World);
            spinVelocity = Mathf.Lerp(spinVelocity, 0f, spinDamping * Time.deltaTime);
        }
    }

    public void Show(CharacterDefinition def)
    {
        if (def == null) return;
        var model = CharacterModel.Apply(def, pivot);
        if (model == null) return;
        CharacterModel.SetLayerRecursively(model, gameObject.layer);
        pivot.transform.localRotation = Quaternion.identity;
        spinVelocity = 0f;
    }

    /// <summary>Called by the drag handler with the horizontal drag in pixels.</summary>
    public void Spin(float deltaPixels, float degreesPerPixel)
    {
        float degrees = -deltaPixels * degreesPerPixel;
        pivot.transform.Rotate(0f, degrees, 0f, Space.World);
        if (Time.deltaTime > 0f) spinVelocity = Mathf.Lerp(spinVelocity, degrees / Time.deltaTime, 0.5f);
    }

    public void SetDragging(bool value)
    {
        dragging = value;
        if (value) spinVelocity = 0f;
    }
}
