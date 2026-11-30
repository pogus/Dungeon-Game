using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

[InitializeOnLoad]
internal static class HallOfFacesArtWalkthrough
{
    const string Pending = "HallArt.Walkthrough";

    [Serializable]
    sealed class Route
    {
        public string job, version;
        public bool startFromNorth;
        public Stop[] stops;
    }

    [Serializable]
    sealed class Stop
    {
        public Vector3 point;
        public string invoke, capture;
        public bool jump, shouldResolve = true;
        public float settleBeforeJump;
    }

    static HallOfFacesArtWalkthrough()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            string log = SessionState.GetString(Pending, "");
            if (log.Length == 0) return;
            SessionState.EraseString(Pending);
            EditorApplication.delayCall += () => Follow(log);
        };
    }

    internal static void Start(string job, string version, string folder)
    {
        var path = Path.Combine(folder, "route-" + version + ".json");
        var route = JsonUtility.FromJson<Route>(File.ReadAllText(path));
        if (route.job != job || route.version != version || route.stops.Length != 23)
            throw new IOException("The Hall full route must contain its 23 baseline stops.");
        // Film the discovery in one continuous walk. The full check still runs all 23 stops.
        route.stops = new[] { 0, 1, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }.Select(i => route.stops[i]).ToArray();
        foreach (var stop in route.stops.Where(s => !string.IsNullOrEmpty(s.invoke))) stop.shouldResolve = true;
        string film = JsonUtility.ToJson(route, true);
        RoomStudioTools.AtomicWrite(Path.Combine(folder, "v02-walkthrough-route.json"), film);
        RoomStudioTools.AtomicWrite("Library/RoomStudio/route-check.json", film);
        string captureFolder = Path.Combine(folder, "v02-film-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        File.WriteAllText(Path.Combine(folder, "v02-walkthrough-path.txt"), captureFolder);
        StudioWalkthroughRecorder.Arm(captureFolder);
        SessionState.SetString(Pending, Path.Combine(captureFolder, "interaction_events.csv"));
        if (!EditorApplication.ExecuteMenuItem("Tools/Reliquary/Rooms/Check Studio Route From JSON"))
            throw new InvalidOperationException("Studio route menu could not be opened.");
    }

    static void Follow(string log)
    {
        var camera = Camera.main;
        var player = Object.FindAnyObjectByType<RoomStudioWalker>();
        var actions = Object.FindObjectsByType<TempleRoomAction>().ToDictionary(a => a.name);
        var band = actions["Touch the gold band"];
        var lid = actions["Lift the urn lid"];
        var parts = GameObject.Find("Studio Design").transform;
        var grille = parts.Find("Touch the gold band motion");
        var cover = parts.Find("Lift the urn lid motion");
        var face = parts.Find("Kept face");
        var grilleOrigin = grille.position.y;
        float openedAt = float.PositiveInfinity, shownAt = float.PositiveInfinity;
        bool grateMoving = false, lidMoving = false, crossed = false;
        var eye = new Vector3(0, 2.03f, -14.28f);
        var aim = Quaternion.LookRotation(new Vector3(2, 2.6f, 0) - eye);
        Vector3 restoreEye = default;
        Quaternion restoreAim = default;
        bool overridden = false;
        string folder = Path.GetDirectoryName(log);
        Directory.CreateDirectory(folder);
        File.WriteAllText(log, "moment,time,grille_y,cover_x,kept_face_active\n");
        Mark("observer start");
        var inset = new GrilleInset(camera, folder);
        RenderPipelineManager.beginCameraRendering += BeginRender;
        RenderPipelineManager.endCameraRendering += EndRender;
        EditorApplication.update += Tick;

        void Tick()
        {
            if (!EditorApplication.isPlaying || !player || !camera)
            {
                EditorApplication.update -= Tick;
                RenderPipelineManager.beginCameraRendering -= BeginRender;
                RenderPipelineManager.endCameraRendering -= EndRender;
                inset.Dispose();
                return;
            }
            var at = player.transform.position;
            if (band.Resolved && float.IsPositiveInfinity(openedAt))
            {
                openedAt = Time.time;
                Mark("gold band resolved");
            }
            if (!grateMoving && grille.position.y > grilleOrigin + .07f)
            {
                grateMoving = true;
                Mark("grille rising");
            }
            if (!crossed && at.z > 9.82f && at.x > 5.3f)
            {
                crossed = true;
                Mark("player crossed grille");
            }
            if (lid.Resolved && float.IsPositiveInfinity(shownAt))
            {
                shownAt = Time.time;
                Mark("lid action resolved");
            }
            if (!lidMoving && cover.localEulerAngles.x > 12f)
            {
                lidMoving = true;
                Mark("lid moving");
            }
            if ((!band.Resolved && at.x > 3.6f && at.z < -3.6f) ||
                Time.time - openedAt <= 1.8f && band.Resolved)
                inset.Capture();

            var position = at + new Vector3(-.65f, 2.05f, -2.30f);
            position.z = Mathf.Max(-14.34f, position.z);
            var look = at + new Vector3(1.02f, 1.86f, 4.9f);
            float approach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.73f, 3.31f, at.x));
            if (at.z < -2.7f && !band.Resolved)
            {
                position = Vector3.Lerp(position, new Vector3(2.58f, 2.50f, -5.96f), approach);
                look = Vector3.Lerp(look, new Vector3(5.80f, 3.01f, -4.03f), approach);
            }
            if (band.Resolved)
            {
                float turn = Mathf.SmoothStep(0, 1, (Time.time - openedAt - .53f) / 1.38f);
                look = Vector3.Lerp(new Vector3(5.80f, 3.01f, -4.03f),
                    new Vector3(6.02f, 4.92f, 10.1f), turn);
                position = Vector3.Lerp(new Vector3(2.58f, 2.50f, -5.96f), position, turn);
            }
            if (at.z >= 2.45f && at.x > 4.49f)
            {
                float stairs = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4.49f, 6.24f, at.x));
                var follow = new Vector3(6.24f, at.y + 1.73f, at.z - 1.88f);
                position = Vector3.Lerp(position, follow, stairs);
                look = Vector3.Lerp(look, new Vector3(6.37f, 4.91f, 10.18f), stairs);
            }
            if (at.z >= 9.13f && at.x > 5.39f)
            {
                float shoulder = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9.13f, 11.11f, at.z));
                position = Vector3.Lerp(position, new Vector3(6.99f, 5.39f, 11.08f), shoulder);
                look = Vector3.Lerp(look, new Vector3(5.72f, 4.54f, 12.64f), shoulder);
            }
            float blend = 1f - Mathf.Exp(-Mathf.Clamp(Time.unscaledDeltaTime, .01f, .08f) * 5.1f);
            eye = Vector3.Lerp(eye, position, blend);
            aim = Quaternion.Slerp(aim, Quaternion.LookRotation(look - eye), blend);
        }

        void BeginRender(ScriptableRenderContext context, Camera current)
        {
            if (current != camera || overridden || !camera.targetTexture) return;
            restoreEye = camera.transform.position;
            restoreAim = camera.transform.rotation;
            overridden = true;
            camera.transform.SetPositionAndRotation(eye, aim);
        }

        void EndRender(ScriptableRenderContext context, Camera current)
        {
            if (current != camera || !overridden) return;
            camera.transform.SetPositionAndRotation(restoreEye, restoreAim);
            overridden = false;
        }

        void Mark(string moment) => File.AppendAllText(log, FormattableString.Invariant(
            $"{moment},{Time.time:F4},{grille.position.y:F4},{cover.localEulerAngles.x:F2},{face.gameObject.activeInHierarchy}\n"));
    }

    // The moving grille is around the bend from the cuff. Capture it concurrently in the same Play session.
    sealed class GrilleInset : IDisposable
    {
        const int Width = 480;
        const int Height = 270;
        readonly Camera camera;
        readonly RenderTexture target;
        readonly Texture2D image;
        readonly string folder, timings;
        float nextTime;
        int frame;

        internal GrilleInset(Camera source, string output)
        {
            folder = Path.Combine(output, "grille-inset");
            timings = Path.Combine(output, "grille_frames.csv");
            Directory.CreateDirectory(folder);
            File.WriteAllText(timings, "frame,time\n");
            camera = new GameObject("Hall walkway simultaneous grille view").AddComponent<Camera>();
            camera.CopyFrom(source);
            camera.enabled = false;
            var slot = new Vector3(6.60f, 5.23f, 8.00f);
            camera.transform.SetPositionAndRotation(slot, Quaternion.LookRotation(new Vector3(6.60f,5.18f,9.75f) - slot));
            camera.fieldOfView = 55;
            target = new RenderTexture(Width, Height, 24) { hideFlags = HideFlags.DontSave };
            image = new Texture2D(Width, Height, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
        }

        internal void Capture()
        {
            if (Time.time < nextTime) return;
            nextTime = Time.time + 1f / 24f;
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                var name = $"g{frame++:D4}.png";
                File.WriteAllBytes(Path.Combine(folder, name), image.EncodeToPNG());
                File.AppendAllText(timings, FormattableString.Invariant($"{name},{Time.time:F4}\n"));
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
            }
        }

        public void Dispose()
        {
            if (camera) Object.DestroyImmediate(camera.gameObject);
            if (target) { target.Release(); Object.DestroyImmediate(target); }
            if (image) Object.DestroyImmediate(image);
        }
    }
}
