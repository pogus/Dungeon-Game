using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PurrLobby
{
    public sealed class TempleLoadingCurtain : MonoBehaviour
    {
        private const float SpawnTimeout = 30f;
        private static TempleLoadingCurtain active;
        private Image darkness;
        private TempleStoneGraphic stone;
        private TempleStoneGraphic seams;
        private string destination;
        private bool localPlayerReady;

        public static bool LoadGame(Texture2D texture, string scene)
        {
            if (active != null) return true;

            var root = new GameObject("Temple Loading Curtain", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(TempleLoadingCurtain));
            DontDestroyOnLoad(root);
            active = root.GetComponent<TempleLoadingCurtain>();
            active.destination = scene;
            active.Build(texture);
            active.StartCoroutine(active.Run());
            return true;
        }

        public static bool IsWaitingForPlayer(Scene scene)
        {
            return active != null && !active.localPlayerReady && scene.name == active.destination;
        }

        public static void LocalPlayerReady(Scene scene)
        {
            if (IsWaitingForPlayer(scene)) active.localPlayerReady = true;
        }

        private void OnDestroy()
        {
            if (active == this) active = null;
        }

        private IEnumerator Run()
        {
            float elapsed = 0f;
            while (elapsed < 0.55f)
            {
                float close = Mathf.Clamp01(elapsed / 0.55f);
                SetGatePose(close, 0f);
                darkness.color = new Color(0.023f, 0.028f, 0.032f, Mathf.SmoothStep(0f, 1f, close));
                elapsed += FrameStep();
                yield return null;
            }
            SetGatePose(1f, 0f);
            darkness.color = new Color(0.023f, 0.028f, 0.032f);
            yield return null;

            elapsed = 0f;
            float charge = 0f;
            const float sweepSpeed = 0.30f;
            float speed = sweepSpeed;
            var load = SceneManager.LoadSceneAsync(destination);
            load.allowSceneActivation = false;
            float timeout = float.PositiveInfinity;
            while (true)
            {
                seams.SetCharge(charge, 1f, elapsed);
                // Show the climbing rune before the main-thread scene activation. Cap frame advances
                // so the sweep cannot leap ahead when the editor returns from a long activation frame.
                if (charge >= 0.35f && !load.allowSceneActivation) load.allowSceneActivation = true;
                if (load.isDone && float.IsPositiveInfinity(timeout)) timeout = Time.unscaledTime + SpawnTimeout;
                bool canOpen = load.isDone && (localPlayerReady || Time.unscaledTime >= timeout);
                if (charge >= 1f && canOpen) break;

                float step = FrameStep();
                float waitingSpeed = sweepSpeed * Mathf.Clamp01((0.99f - charge) / 0.17f);
                speed = canOpen ? Mathf.MoveTowards(speed, sweepSpeed, step * 0.24f) : waitingSpeed;
                charge = Mathf.Min(1f, charge + step * speed);
                elapsed += step;
                yield return null;
            }

            if (!localPlayerReady)
                Debug.LogWarning($"Temple reveal timed out waiting for the local player in {destination}.");

            float fullyChargedAt = elapsed;
            while (elapsed - fullyChargedAt < 0.38f)
            {
                float fade = Mathf.SmoothStep(0f, 1f, (elapsed - fullyChargedAt - 0.14f) / 0.24f);
                seams.SetCharge(1f, 1f, elapsed, 1f - fade);
                elapsed += FrameStep();
                yield return null;
            }

            float chargedFor = elapsed;
            elapsed = 0f;
            while (elapsed < 1.08f)
            {
                float release = Mathf.Clamp01(elapsed / 1.08f);
                SetGatePose(1f, release);
                seams.SetCharge(1f, 1f - Mathf.SmoothStep(0f, 1f, release), chargedFor + elapsed, 0f);
                darkness.color = new Color(0.023f, 0.028f, 0.032f,
                    1f - Mathf.SmoothStep(0f, 1f, release * 5f));
                elapsed += FrameStep();
                yield return null;
            }

            Destroy(gameObject);
        }

        private void SetGatePose(float close, float release)
        {
            stone.SetPose(close, release);
            seams.SetPose(close, release);
        }

        private static float FrameStep() => Mathf.Min(0.10f, Time.unscaledDeltaTime);

        private void Build(Texture2D texture)
        {
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 0.5f;

            darkness = Layer<Image>("Curtain Backing");
            darkness.color = Color.clear;
            stone = Layer<TempleStoneGraphic>("Sandstone Masonry");
            stone.Initialize(texture);
            seams = Layer<TempleStoneGraphic>("Light in the Joints");
            seams.Initialize(null);
        }

        private T Layer<T>(string label) where T : Graphic
        {
            var rect = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect.gameObject.AddComponent<T>();
        }
    }
}
