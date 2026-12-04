using UnityEngine;
using UnityEngine.Rendering;

namespace Shirel.EchoRealms
{
    // Attach to each local view that should opt in, including dedicated capture cameras. The shipped follow camera gets
    // one from CameraFollow.Start. Outside every Echo room's cameraVolume it writes nothing: no Skybox component is added,
    // no RenderSettings value is touched.
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class EchoCameraLook : MonoBehaviour
    {
        const float MaxStep = 1f / 30f;   // a stalled frame cannot jump the blend (no flash after a hitch)
        const float SnapDistance = 15f;   // camera moved further than this in one frame = travel/teleport: snap, no fade

        Camera eye;
        Skybox sky;
        Material previousMaterial;
        bool previouslyEnabled, skyOwned;

        EchoRealmRoom blendRoom;
        float weight;
        int lastFrame = -1;
        Vector3 lastEye;

        // Globals saved for the duration of one render of this camera.
        bool applied;
        AmbientMode savedMode;
        Color savedSky, savedEquator, savedGround;
        SphericalHarmonicsL2 savedProbe;
        bool savedFog;
        FogMode savedFogMode;
        Color savedFogColor;
        float savedDensity;

        public EchoRealmRoom CurrentRoom { get; private set; }
        /// Blend toward the room look, 0 = global look, 1 = full room look (eased when applied).
        public float Weight => weight;
        public EchoRealmRoom BlendRoom => blendRoom;
        /// What the last render of this camera used ("global" when nothing was applied).
        public string LastLook { get; private set; } = "global";

        void OnEnable()
        {
            eye = GetComponent<Camera>();
            sky = GetComponent<Skybox>();
            blendRoom = null;
            weight = 0;
            lastFrame = -1;
            RenderPipelineManager.beginCameraRendering += Resolve;
            RenderPipelineManager.endCameraRendering += AfterRender;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Resolve;
            RenderPipelineManager.endCameraRendering -= AfterRender;
            RestoreGlobals();
            ReleaseSky();
            CurrentRoom = null;
            blendRoom = null;
            weight = 0;
            LastLook = "global";
        }

        void Resolve(ScriptableRenderContext context, Camera camera)
        {
            if (camera != eye) return;
            var position = eye.transform.position;
            CurrentRoom = EchoRealmRoom.AtCamera(position);
            Advance(position);

            var material = CurrentRoom ? CurrentRoom.Profile.CameraSky : null;
            if (material) UseSky(material);
            else ReleaseSky();

            ApplyLook();
        }

        // Once per frame per camera: move the blend toward the room the camera is in. Leaving one room fades its look
        // out before another room's look fades in.
        void Advance(Vector3 position)
        {
            // A jump is judged per render, so a second render of this camera from elsewhere in the same frame (a capture)
            // snaps to its own room instead of reusing this frame's blend.
            bool jumped = (position - lastEye).sqrMagnitude > SnapDistance * SnapDistance;
            if (Time.frameCount == lastFrame && Application.isPlaying && !jumped) return;
            bool first = lastFrame < 0;
            bool snap = first || !Application.isPlaying || jumped;
            lastFrame = Time.frameCount;
            lastEye = position;
            var target = CurrentRoom;
            if (snap)
            {
                blendRoom = target;
                weight = target ? 1 : 0;
                return;
            }
            if (target != blendRoom && (weight <= 0 || !blendRoom)) blendRoom = target;
            float fade = blendRoom ? blendRoom.Profile.FadeSeconds : .8f;
            float step = Mathf.Min(Time.unscaledDeltaTime, MaxStep) / fade;
            weight = Mathf.MoveTowards(weight, target && target == blendRoom ? 1 : 0, step);
            if (weight <= 0 && blendRoom != target) blendRoom = target;
        }

        void ApplyLook()
        {
            var profile = blendRoom ? blendRoom.Profile : null;
            if (!profile || weight <= 0 || !(profile.OverrideAmbient || profile.OverrideFog))
            {
                LastLook = CurrentRoom ? $"room={CurrentRoom.name} weight={weight:0.###} sky-only" : "global";
                return;
            }
            float e = Mathf.SmoothStep(0, 1, weight);
            Save();
            if (profile.OverrideAmbient)
            {
                GlobalAmbient(out var gSky, out var gEquator, out var gGround);
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = Color.Lerp(gSky, profile.AmbientSky, e);
                RenderSettings.ambientEquatorColor = Color.Lerp(gEquator, profile.AmbientEquator, e);
                RenderSettings.ambientGroundColor = Color.Lerp(gGround, profile.AmbientGround, e);
            }
            if (profile.OverrideFog)
            {
                if (savedFog && savedFogMode == profile.FogMode)
                {
                    RenderSettings.fogColor = Color.Lerp(savedFogColor, profile.FogColor, e);
                    RenderSettings.fogDensity = Mathf.Lerp(savedDensity, profile.FogDensity, e);
                }
                else
                {
                    RenderSettings.fog = true;
                    RenderSettings.fogMode = profile.FogMode;
                    RenderSettings.fogColor = profile.FogColor;
                    RenderSettings.fogDensity = profile.FogDensity * e;
                }
            }
            LastLook = FormattableLook(blendRoom.name, e);
        }

        string FormattableLook(string room, float e)
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            string Col(Color k) => $"({k.r.ToString("0.###", c)},{k.g.ToString("0.###", c)},{k.b.ToString("0.###", c)})";
            return $"room={room} eased={e.ToString("0.###", c)} ambientMode={RenderSettings.ambientMode} sky={Col(RenderSettings.ambientSkyColor)} " +
                   $"equator={Col(RenderSettings.ambientEquatorColor)} ground={Col(RenderSettings.ambientGroundColor)} " +
                   $"probeDC=({RenderSettings.ambientProbe[0, 0].ToString("0.####", c)},{RenderSettings.ambientProbe[1, 0].ToString("0.####", c)},{RenderSettings.ambientProbe[2, 0].ToString("0.####", c)}) " +
                   $"fog={RenderSettings.fog} fogMode={RenderSettings.fogMode} fogColor={Col(RenderSettings.fogColor)} fogDensity={RenderSettings.fogDensity.ToString("0.#####", c)} " +
                   $"cameraSky={(skyOwned && sky && sky.material ? sky.material.name : "none")}";
        }

        void GlobalAmbient(out Color skyColor, out Color equator, out Color ground)
        {
            switch (savedMode)
            {
                case AmbientMode.Trilight:
                    skyColor = savedSky; equator = savedEquator; ground = savedGround; return;
                case AmbientMode.Flat:
                    skyColor = equator = ground = savedSky; return;
                default:
                    // Skybox/custom ambient: approximate the probe with three directions so the blend starts from it.
                    var dirs = new[] { Vector3.up, Vector3.forward, Vector3.down };
                    var colors = new Color[3];
                    savedProbe.Evaluate(dirs, colors);
                    skyColor = colors[0]; equator = colors[1]; ground = colors[2]; return;
            }
        }

        void Save()
        {
            applied = true;
            savedMode = RenderSettings.ambientMode;
            savedSky = RenderSettings.ambientSkyColor;
            savedEquator = RenderSettings.ambientEquatorColor;
            savedGround = RenderSettings.ambientGroundColor;
            savedProbe = RenderSettings.ambientProbe;
            savedFog = RenderSettings.fog;
            savedFogMode = RenderSettings.fogMode;
            savedFogColor = RenderSettings.fogColor;
            savedDensity = RenderSettings.fogDensity;
        }

        void AfterRender(ScriptableRenderContext context, Camera camera)
        {
            if (camera == eye) RestoreGlobals();
        }

        void RestoreGlobals()
        {
            if (!applied) return;
            applied = false;
            RenderSettings.ambientMode = savedMode;
            RenderSettings.ambientSkyColor = savedSky;
            RenderSettings.ambientEquatorColor = savedEquator;
            RenderSettings.ambientGroundColor = savedGround;
            RenderSettings.ambientProbe = savedProbe;
            RenderSettings.fog = savedFog;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogDensity = savedDensity;
        }

        void UseSky(Material material)
        {
            if (!sky) sky = GetComponent<Skybox>();
            if (!sky)
            {
                sky = gameObject.AddComponent<Skybox>();
                sky.enabled = false;
            }
            if (!skyOwned)
            {
                previousMaterial = sky.material;
                previouslyEnabled = sky.enabled;
                skyOwned = true;
            }
            sky.material = material;
            sky.enabled = true;
        }

        void ReleaseSky()
        {
            if (!skyOwned) return;
            skyOwned = false;
            if (!sky) return;
            sky.material = previousMaterial;
            sky.enabled = previouslyEnabled;
        }
    }
}
