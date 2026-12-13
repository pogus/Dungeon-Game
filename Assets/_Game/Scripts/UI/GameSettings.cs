using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// The player's settings, kept in PlayerPrefs and applied at start and after every scene load.
/// A setting the player never touched is left as the project ships it.
/// Screen mode and resolution are remembered by Unity itself.
/// </summary>
public static class GameSettings
{
    public const string VSync = "Set.VSync", FpsLimit = "Set.FpsLimit", ShowFps = "Set.ShowFps",
        Volume = "Vol_Master", RenderScale = "Set.RenderScale", ShadowDistance = "Set.ShadowDistance",
        Cascades = "Set.Cascades", AntiAliasing = "Set.AntiAliasing", PostEffects = "Set.PostEffects",
        LodBias = "Set.LodBias";

    public static readonly int[] FpsLimits = { 30, 60, 120, 144, -1 };

    private static UniversalRenderPipelineAsset Urp =>
        (QualitySettings.renderPipeline ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline)
        as UniversalRenderPipelineAsset;

    // What is in force now: the saved choice, else the project's own value.
    public static float Get(string key)
    {
        if (PlayerPrefs.HasKey(key)) return PlayerPrefs.GetFloat(key);
        var urp = Urp;
        switch (key)
        {
            case VSync: return QualitySettings.vSyncCount > 0 ? 1 : 0;
            case FpsLimit: return Application.targetFrameRate;
            case ShowFps: return 1;
            case Volume: return 1;
            case RenderScale: return urp ? urp.renderScale : 1;
            case ShadowDistance: return urp ? urp.shadowDistance : 100;
            case Cascades: return urp ? urp.shadowCascadeCount : 2;
            case AntiAliasing: return urp ? urp.msaaSampleCount : 1;
            case PostEffects: return 1;
            case LodBias: return QualitySettings.lodBias;
            default: return 0;
        }
    }

    public static void Set(string key, float value)
    {
        PlayerPrefs.SetFloat(key, value);
        Apply();
    }

    public static void Apply()
    {
        bool Has(string key) => PlayerPrefs.HasKey(key);
        if (Has(VSync)) QualitySettings.vSyncCount = Get(VSync) > 0 ? 1 : 0;
        if (Has(FpsLimit)) Application.targetFrameRate = (int)Get(FpsLimit);
        if (Has(Volume)) AudioListener.volume = Get(Volume);
        if (Has(LodBias)) QualitySettings.lodBias = Get(LodBias);

        var urp = Urp;
        if (urp)
        {
            if (Has(RenderScale)) urp.renderScale = Get(RenderScale);
            if (Has(ShadowDistance)) urp.shadowDistance = Get(ShadowDistance);
            if (Has(Cascades)) urp.shadowCascadeCount = (int)Get(Cascades);
            if (Has(AntiAliasing)) urp.msaaSampleCount = (int)Get(AntiAliasing);
        }

        var camera = Camera.main;
        if (Has(PostEffects) && camera && camera.TryGetComponent(out UniversalAdditionalCameraData data))
            data.renderPostProcessing = Get(PostEffects) > 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
#if UNITY_EDITOR
        KeepProjectValues();
#endif
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply();

#if UNITY_EDITOR
    // In the editor the pipeline asset is a project file: put it back when Play ends.
    private static void KeepProjectValues()
    {
        var urp = Urp;
        if (!urp) return;
        float scale = urp.renderScale, shadows = urp.shadowDistance;
        int cascades = urp.shadowCascadeCount, msaa = urp.msaaSampleCount;
        void Restore(UnityEditor.PlayModeStateChange change)
        {
            if (change != UnityEditor.PlayModeStateChange.EnteredEditMode) return;
            urp.renderScale = scale; urp.shadowDistance = shadows;
            urp.shadowCascadeCount = cascades; urp.msaaSampleCount = msaa;
            UnityEditor.EditorApplication.playModeStateChanged -= Restore;
        }
        UnityEditor.EditorApplication.playModeStateChanged += Restore;
    }
#endif
}
