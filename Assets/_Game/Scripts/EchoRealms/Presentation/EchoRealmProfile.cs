using UnityEngine;

namespace Shirel.EchoRealms
{
    [CreateAssetMenu(menuName = "Reliquary/Echo Realm Profile")]
    public sealed class EchoRealmProfile : ScriptableObject
    {
        public const int CurrentSchema = 1;
        [SerializeField] int schemaVersion = CurrentSchema;
        [SerializeField] Material cameraSky;

        // B6b: optional camera-scoped ambient and fog. EchoCameraLook applies them only while its own camera renders
        // from inside the room's cameraVolume, blends them over fadeSeconds and restores the globals after that render.
        // Both are off by default, so older profiles keep the sky-only behaviour.
        [SerializeField] bool overrideAmbient;
        [SerializeField] Color ambientSky = new(.5f, .64f, .68f);
        [SerializeField] Color ambientEquator = new(.38f, .48f, .36f);
        [SerializeField] Color ambientGround = new(.2f, .24f, .15f);
        [SerializeField] bool overrideFog;
        [SerializeField] FogMode fogMode = FogMode.ExponentialSquared;
        [SerializeField] Color fogColor = new(.6f, .7f, .62f);
        [SerializeField, Min(0)] float fogDensity = .008f;
        [SerializeField, Min(.5f)] float fadeSeconds = .8f;

        public int SchemaVersion => schemaVersion;
        public Material CameraSky => cameraSky;
        public bool OverrideAmbient => overrideAmbient;
        public Color AmbientSky => ambientSky;
        public Color AmbientEquator => ambientEquator;
        public Color AmbientGround => ambientGround;
        public bool OverrideFog => overrideFog;
        public FogMode FogMode => fogMode;
        public Color FogColor => fogColor;
        public float FogDensity => fogDensity;
        public float FadeSeconds => Mathf.Max(.5f, fadeSeconds);
    }
}
