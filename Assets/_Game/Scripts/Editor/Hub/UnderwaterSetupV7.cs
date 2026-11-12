#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class UnderwaterSetupV7
{
    public static string Build()
    {
        const string folder = "Assets/_Game/Art/Hub/Water/V7";
        var shader = Shader.Find("Hidden/Reliquary/UnderwaterV7");
        if (!shader || ShaderUtil.ShaderHasError(shader)) throw new System.Exception("Underwater shader is not ready");
        var material = AssetDatabase.LoadAssetAtPath<Material>(folder + "/UnderwaterV7.mat");
        if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, folder + "/UnderwaterV7.mat"); }
        foreach (var path in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (!data) continue;
            UnderwaterEffectV7 feature = null;
            foreach (var candidate in data.rendererFeatures) if (candidate is UnderwaterEffectV7 water) feature = water;
            if (!feature)
            {
                feature = ScriptableObject.CreateInstance<UnderwaterEffectV7>(); feature.name = "V7 Bounded Underwater";
                AssetDatabase.AddObjectToAsset(feature, data); data.rendererFeatures.Add(feature);
            }
            feature.passMaterial = material; feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.Depth;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            feature.SetActive(true); feature.Create(); EditorUtility.SetDirty(feature); EditorUtility.SetDirty(data);
            var serialized = new SerializedObject(data); var map = serialized.FindProperty("m_RendererFeatureMap");
            if (map != null)
            {
                if (map.arraySize < data.rendererFeatures.Count) map.arraySize = data.rendererFeatures.Count;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string guid, out long id);
                map.GetArrayElementAtIndex(data.rendererFeatures.IndexOf(feature)).longValue = id;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            data.SetDirty();
        }
        foreach (var volume in Object.FindObjectsByType<SurfaceWaterVolume>()) volume.Rebuild();
        AssetDatabase.SaveAssets();
        return "Installed camera-bounded depth fog on PC/Mobile renderers; dry cameras skip the pass; original global fog unchanged.";
    }
}
#endif
