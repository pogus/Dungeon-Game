using UnityEngine;

public class SkyboxController : MonoBehaviour
{
    public Material skyboxMat;

    [Header("Rotation")]
    public float rotationSpeed = 5f;

    [Header("Tint & Exposure")]
    public Color tint = Color.white;
    [Range(0, 8)] public float exposure = 1f;

    [Header("Fog")]
    public bool fogEnabled = false;
    public Color fogColor = Color.gray;
    [Range(0, 1)] public float fogDensity = 0.2f;

    [Header("Lightning")]
    [Range(0, 5)] public float lightningIntensity = 0f;

    void Start()
    {
        if (skyboxMat != null)
            RenderSettings.skybox = skyboxMat;
    }

    void Update()
    {
        if (skyboxMat == null) return;

        // Rotate skybox
        float rot = Time.time * rotationSpeed % 360f;
        skyboxMat.SetFloat("_Rotation", rot);

        // Tint + Exposure
        skyboxMat.SetColor("_Tint", tint);
        skyboxMat.SetFloat("_Exposure", exposure);

        // Fog
        skyboxMat.SetFloat("_FogEnabled", fogEnabled ? 1f : 0f);
        skyboxMat.SetColor("_FogColor", fogColor);
        skyboxMat.SetFloat("_FogDensity", fogDensity);

        // Lightning
        skyboxMat.SetFloat("_LightningIntensity", lightningIntensity);
    }

    // Example Lightning flash
    public void FlashLightning(float strength = 3f, float duration = 0.2f)
    {
        StopAllCoroutines();
        StartCoroutine(DoLightning(strength, duration));
    }

    private System.Collections.IEnumerator DoLightning(float strength, float duration)
    {
        skyboxMat.SetFloat("_LightningIntensity", strength);
        yield return new WaitForSeconds(duration);
        skyboxMat.SetFloat("_LightningIntensity", 0f);
    }
}
