using System;
using System.Collections;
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
    [SerializeField] private Material portalSwirl;
    [SerializeField] private Light rarityLight;
    [SerializeField] private ParticleSystem rarityMotes;

    public event Action<CharacterDefinition> CharacterShown;
    private static readonly int Hop = Animator.StringToHash("Base Layer.Portal Hop");
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Open = Shader.PropertyToID("_Open");
    private static readonly int Phase = Shader.PropertyToID("_Phase");
    private static readonly int Alpha = Shader.PropertyToID("_Alpha");

    private RenderTexture target;
    private Renderer portal;
    private MaterialPropertyBlock portalProperties;
    private Vector3 standPosition;
    private GameObject model;
    private CharacterDefinition shown;
    private CharacterDefinition requested;
    private int requestedDirection;
    private Coroutine transition;
    private float spinVelocity;
    private bool dragging;

    private void Awake()
    {
        target = new RenderTexture(textureSize, textureSize, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "CharacterPreview" };
        previewCamera.targetTexture = target;
        display.texture = target;

        var roster = CharacterRoster.Instance;
        if (roster != null) pivot.runtimeAnimatorController = roster.previewController;
        standPosition = pivot.transform.position;

        if (rarityMotes != null)
        {
            // Use the portal mote shape with neutral material colors so vertex tint controls rarity.
            var materialColors = new MaterialPropertyBlock();
            materialColors.SetColor("_ColorDeep", Color.white);
            materialColors.SetColor("_ColorArm", Color.white);
            materialColors.SetColor("_ColorRim", Color.white);
            materialColors.SetFloat("_Intensity", 0.9f);
            rarityMotes.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(materialColors);
        }

        if (portalSwirl != null)
        {
            var disk = ArrivalPortal.MakeDisk("Character Portal", transform, portalSwirl, 1.28f);
            disk.layer = gameObject.layer;
            portal = disk.GetComponent<Renderer>();
            portalProperties = new MaterialPropertyBlock();
            portal.enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (previewCamera != null) previewCamera.targetTexture = null;
        if (target != null)
        {
            target.Release();
            Destroy(target);
        }
    }

    private void Update()
    {
        previewCamera.enabled = visibleWith == null || visibleWith.alpha > 0.01f;

        if (transition == null && !dragging && Mathf.Abs(spinVelocity) > 0.01f)
        {
            pivot.transform.Rotate(0f, spinVelocity * Time.deltaTime, 0f, Space.World);
            spinVelocity = Mathf.Lerp(spinVelocity, 0f, spinDamping * Time.deltaTime);
        }
    }

    public void Show(CharacterDefinition def, int direction = 0)
    {
        if (def == null) return;
        requested = def;
        requestedDirection = direction;
        if (transition != null || def == shown) return;
        if (model == null || direction == 0 || portal == null || !previewCamera.enabled)
        {
            ShowModel(def);
            return;
        }
        transition = StartCoroutine(Travel());
    }

    private void ShowModel(CharacterDefinition def)
    {
        model = CharacterModel.Apply(def, pivot);
        if (model == null) return;
        shown = def;
        CharacterModel.SetLayerRecursively(model, gameObject.layer);
        pivot.transform.localRotation = Quaternion.identity;
        spinVelocity = 0f;
        CharacterShown?.Invoke(def);
    }

    public void SetRarityLight(Color color, float intensity)
    {
        if (rarityLight != null)
        {
            rarityLight.color = color;
            rarityLight.intensity = intensity;
            rarityLight.enabled = intensity > 0f;
        }
        if (rarityMotes != null)
        {
            rarityMotes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (intensity <= 0f) return;

            var main = rarityMotes.main;
            main.startColor = Color.Lerp(color, Color.white, 0.18f);
            var emission = rarityMotes.emission;
            emission.rateOverTime = 1.5f + intensity * 2f;
            rarityMotes.Play();
        }
    }

    private IEnumerator Travel()
    {
        while (shown != requested)
        {
            Vector3 side = previewCamera.transform.right * Mathf.Sign(requestedDirection);
            Vector3 behind = previewCamera.transform.forward * 0.65f;
            Vector3 center = standPosition + behind + Vector3.up * 0.47f;
            Vector3 exit = center + side * 0.72f;
            Vector3 entrance = center - side * 0.72f;
            portal.transform.SetPositionAndRotation(exit, previewCamera.transform.rotation);
            portal.enabled = true;
            spinVelocity = 0f;
            yield return AnimatePortal(0.22f, true);
            yield return Jump(exit, true);
            yield return AnimatePortal(0.16f, false);
            ShowModel(requested);
            if (model == null) break;
            pivot.transform.position = entrance;
            Vector3 modelScale = model.transform.localScale;
            model.transform.localScale = Vector3.zero;
            portal.transform.position = entrance;
            yield return AnimatePortal(0.18f, true);
            model.transform.localScale = modelScale;
            yield return Jump(entrance, false);
            yield return AnimatePortal(0.25f, false);
        }
        portal.enabled = false;
        pivot.transform.position = standPosition;
        transition = null;
    }

    private IEnumerator AnimatePortal(float duration, bool opening)
    {
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            SetPortal(Mathf.SmoothStep(opening ? 0f : 1f, opening ? 1f : 0f, elapsed / duration));
            yield return null;
        }
        SetPortal(opening ? 1f : 0f);
    }

    private IEnumerator Jump(Vector3 threshold, bool leaving)
    {
        Vector3 normalScale = model.transform.localScale;
        Vector3 start = leaving ? standPosition : threshold;
        Vector3 end = leaving ? threshold : standPosition;
        Vector3 facing = end - start;
        facing.y = 0f;
        pivot.transform.rotation = Quaternion.LookRotation(facing);
        if (pivot.HasState(0, Hop)) pivot.CrossFadeInFixedTime(Hop, 0.07f);
        const float duration = 0.38f;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = elapsed / duration;
            float arc = Mathf.Sin(Mathf.PI * t) * 0.23f;
            t = Mathf.SmoothStep(0f, 1f, t);
            pivot.transform.position = Vector3.Lerp(start, end, t) + Vector3.up * arc;
            model.transform.localScale = normalScale * (leaving ? 1f - t : t);
            SetPortal(1f);
            yield return null;
        }
        pivot.transform.position = end;
        model.transform.localScale = leaving ? Vector3.zero : normalScale;
        if (!leaving)
        {
            pivot.transform.localRotation = Quaternion.identity;
            pivot.CrossFadeInFixedTime(Idle, 0.12f);
        }
    }

    private void SetPortal(float amount)
    {
        portalProperties.SetFloat(Open, 0.95f * amount);
        portalProperties.SetFloat(Alpha, amount);
        portalProperties.SetFloat(Phase, Time.unscaledTime * 0.9f);
        portal.SetPropertyBlock(portalProperties);
    }

    /// <summary>Called by the drag handler with the horizontal drag in pixels.</summary>
    public void Spin(float deltaPixels, float degreesPerPixel)
    {
        if (transition != null) return;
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
