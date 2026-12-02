using UnityEngine;
using UnityEngine.Rendering;

namespace Shirel.EchoRealms
{
    // Attach to each local view that should opt in, including dedicated capture cameras.
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class EchoCameraLook : MonoBehaviour
    {
        Camera eye;
        Skybox sky;
        Material previousMaterial;
        bool previouslyEnabled;
        bool createdSky;

        public EchoRealmRoom CurrentRoom { get; private set; }

        void OnEnable()
        {
            eye = GetComponent<Camera>();
            sky = GetComponent<Skybox>();
            if (!sky)
            {
                sky = gameObject.AddComponent<Skybox>();
                createdSky = true;
            }
            previousMaterial = sky.material;
            previouslyEnabled = !createdSky && sky.enabled;
            RestoreSky();
            RenderPipelineManager.beginCameraRendering += Resolve;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Resolve;
            CurrentRoom = null;
            if (sky)
            {
                RestoreSky();
                // Reuse the disabled camera component on a subsequent enable.
            }
            createdSky = false;
        }

        void Resolve(ScriptableRenderContext context, Camera camera)
        {
            if (camera != eye) return;
            CurrentRoom = EchoRealmRoom.AtCamera(eye.transform.position);
            var material = CurrentRoom ? CurrentRoom.Profile.CameraSky : null;
            if (!material)
            {
                RestoreSky();
                return;
            }
            sky.material = material;
            sky.enabled = true;
        }

        void RestoreSky()
        {
            sky.material = previousMaterial;
            sky.enabled = previouslyEnabled;
        }
    }
}
