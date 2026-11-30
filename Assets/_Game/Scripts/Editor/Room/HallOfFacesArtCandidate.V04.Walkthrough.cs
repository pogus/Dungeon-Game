using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static partial class HallOfFacesArtCandidateV04
{
    const float GateX = 2.75f;
    const float CasketX = 3.23f;
    const string FilmPending = "Hall.V04.Walkthrough";
    const string FilmMarker = "v04-walkthrough-path.txt";

    [InitializeOnLoadMethod]
    static void RegisterFilm()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            string folder = SessionState.GetString(FilmPending, "");
            if (folder.Length == 0) return;
            SessionState.EraseString(FilmPending);
            EditorApplication.delayCall += () => FollowFilm(folder);
        };
    }

    public static void RunRoute(bool record)
    {
        ArmLook();
        if (!record)
        {
            StudioRouteCheck.BeginFromJob(Job, Version);
            return;
        }
        var route = Path.Combine(JobFolder, "v04-walkthrough-route.json");
        File.Copy(route, "Library/RoomStudio/route-check.json", true);
        string folder = Path.Combine(JobFolder, "v04-film-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        File.WriteAllText(Path.Combine(JobFolder, FilmMarker), folder);
        StudioWalkthroughRecorder.Arm(folder);
        SessionState.SetString(FilmPending, folder);
        if (!EditorApplication.ExecuteMenuItem("Tools/Reliquary/Rooms/Check Studio Route From JSON"))
            throw new InvalidOperationException("Could not start StudioRouteCheck.");
    }

    static void FollowFilm(string folder)
    {
        Camera camera = Camera.main;
        var player = Object.FindAnyObjectByType<RoomStudioWalker>();
        var design = GameObject.Find("Studio Design").transform;
        var band = design.Find("Touch the gold band").GetComponent<TempleRoomAction>();
        var lid = design.Find("Lift the urn lid").GetComponent<TempleRoomAction>();
        var grille = design.Find("Touch the gold band motion");
        var cover = design.Find("Lift the urn lid motion");
        var face = design.Find("Kept face");
        float originalGrilleY = grille.position.y;
        Quaternion closedLid = cover.localRotation;
        float bandTime = float.PositiveInfinity, lidTime = float.PositiveInfinity;
        bool foot = false, stair = false, landing = false, barred = false, gateClear = false, crossed = false, faceVisible = false;
        Vector3 openingCamera = V(-.64f,1.88f,-14.10f);
        Vector3 eye = openingCamera, restoreEye = default;
        Quaternion aim = Quaternion.LookRotation(EntranceAim - eye), restoreAim = default;
        float restoreFov = 0f;
        bool overridden = false, grilleMoving = false, faceSettled = false;
        string log = Path.Combine(folder, "interaction_events.csv");
        Directory.CreateDirectory(folder);
        File.WriteAllText(log, "moment,time,grille_y,cover_open_degrees,kept_face_active,kept_face_y,player_x,player_y,player_z\n");
        Mark("observer start");
        File.WriteAllText(Path.Combine(folder, "time_scale.txt"), FormattableString.Invariant($"Time.timeScale={Time.timeScale:F3}\n"));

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
            Vector3 at = player.transform.position;
            if (!foot && at.z > -.6f && at.x > 1.7f) { foot = true; Mark("stair foot"); }
            if (!stair && at.z > 2.2f && at.y > .8f) { stair = true; Mark("climbing"); }
            if (!landing && at.z > 8.10f && at.y > 3.4f) { landing = true; Mark("memorial landing"); }
            if (!barred && !band.Resolved && at.z > 9.05f && at.y > 3.4f) { barred = true; Mark("grille barred"); }
            if (band.Resolved && float.IsPositiveInfinity(bandTime)) { bandTime = Time.time; Mark("gold band resolved"); }
            if (!grilleMoving && grille.position.y > originalGrilleY+.075f) { grilleMoving = true; Mark("grille rising"); }
            if (!gateClear && grille.position.y > originalGrilleY+2.52f) { gateClear = true; Mark("grille clear"); }
            if (!crossed && at.z > 9.88f && at.y > 3.25f) { crossed = true; Mark("player crossed grille"); }
            if (lid.Resolved && float.IsPositiveInfinity(lidTime)) { lidTime = Time.time; Mark("lid action resolved"); }
            if (!faceVisible && face.gameObject.activeInHierarchy && Quaternion.Angle(closedLid,cover.localRotation) > 95f)
            { faceVisible = true; Mark("kept face uncovered"); }
            if (lid.Resolved && !faceSettled && Time.time >= lidTime+.92f)
            { faceSettled = true; Mark("kept face raised"); }
            if ((!band.Resolved && barred && at.z < -3.15f) || Time.time < bandTime+1.62f && band.Resolved)
                inset.Capture();

            Vector3 position = at + V(-.50f,1.86f,-2.12f);
            position.z = Mathf.Max(-14.10f,position.z);
            Vector3 look = at + V(2.60f,2.18f,5.45f);
            if (!barred && at.z < .45f)
            {
                float targetKeeper = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-11.6f,-7.2f,at.z));
                float targetStair = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-4.24f,-.42f,at.z));
                Vector3 viewKeeper = Vector3.Lerp(EntranceAim,V(5.96f,3.97f,-5.57f),targetKeeper);
                look = Vector3.Lerp(viewKeeper,V(GateX,4.76f,9.78f),targetStair);
            }
            if (at.z > -1.15f && at.z < 9.03f && at.x > 1.57f)
            {
                float stairApproach = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-1.15f,.45f,at.z));
                position = Vector3.Lerp(position,at+V(-.51f,1.85f,-1.68f),stairApproach);
                look = Vector3.Lerp(look,V(GateX,4.87f,9.88f),stairApproach);
            }
            if (at.z > 7.1f && at.y > 2.9f && at.z < 10.87f)
            {
                float frameGate = Mathf.SmoothStep(0,1,Mathf.InverseLerp(7.1f,8.38f,at.z));
                float approachGrille = Mathf.SmoothStep(0,1,Mathf.InverseLerp(8.70f,10.25f,at.z));
                float eyeX = band.Resolved ? Mathf.Lerp(1.88f,2.28f,approachGrille) : 1.83f;
                position = Vector3.Lerp(position,V(eyeX,5.38f,Mathf.Min(at.z-.91f,9.38f)),frameGate);
                look = Vector3.Lerp(look,V(GateX,4.92f,11.69f),frameGate);
            }
            if (barred && !band.Resolved && at.z < 7.75f && at.z > -.63f)
            {
                position = at + V(-.93f,1.94f,-1.62f);
                look = at + V(.06f,1.17f,1.40f);
            }
            if (barred && at.z < -.64f)
            {
                var cuffEye = V(2.94f,2.49f,-6.36f);
                var cuffAim = V(5.92f,3.64f,-5.92f);
                float approach = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.64f,-4.8f,at.z));
                float departure = band.Resolved ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(.50f,1.62f,Time.time-bandTime)) : 0;
                position = Vector3.Lerp(position,cuffEye,approach*(1-departure));
                Vector3 next = band.Resolved ? V(GateX,4.68f,8.22f) : look;
                look = Vector3.Lerp(next,cuffAim,approach*(1-departure));
            }
            if (band.Resolved && at.z < -.35f)
            {
                float leaveKeeper = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,1.53f,Time.time-bandTime));
                var aisle = V(Mathf.Min(position.x,2.15f), Mathf.Min(position.y,2.22f), at.z-1.65f);
                position = Vector3.Lerp(position,aisle,leaveKeeper);
            }
            if (at.z > 9.20f && at.y > 3.3f && band.Resolved)
            {
                float shoulder = Mathf.SmoothStep(0,1,Mathf.InverseLerp(9.20f,11.26f,at.z));
                position = Vector3.Lerp(position,V(2.03f,5.15f,10.97f),shoulder);
                look = Vector3.Lerp(look,V(CasketX,4.60f,12.59f),shoulder);
            }
            if (lid.Resolved)
            {
                float detail = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,1.31f,Time.time-lidTime));
                position = Vector3.Lerp(position,V(2.34f,5.02f,11.24f),detail);
                look = Vector3.Lerp(look,V(CasketX,4.58f,12.49f),detail);
            }
            float initial = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.85f,1.60f,Time.time));
            position = Vector3.Lerp(openingCamera,position,initial);
            look = Vector3.Lerp(EntranceAim,look,initial);
            float follow = 1-Mathf.Exp(-Mathf.Clamp(Time.unscaledDeltaTime,.008f,.08f)*4.4f);
            eye = Vector3.Lerp(eye,position,follow);
            aim = Quaternion.Slerp(aim,Quaternion.LookRotation(look-eye),follow);
        }

        void BeginRender(ScriptableRenderContext context, Camera current)
        {
            if (current != camera || overridden || !camera.targetTexture) return;
            restoreEye = camera.transform.position;
            restoreAim = camera.transform.rotation;
            restoreFov = camera.fieldOfView;
            overridden = true;
            camera.transform.SetPositionAndRotation(eye,aim);
            camera.fieldOfView = Mathf.Lerp(62,53,Mathf.SmoothStep(0,1,Mathf.InverseLerp(9.8f,11.36f,player.transform.position.z)));
        }

        void EndRender(ScriptableRenderContext context, Camera current)
        {
            if (current != camera || !overridden) return;
            camera.transform.SetPositionAndRotation(restoreEye,restoreAim);
            camera.fieldOfView = restoreFov;
            overridden = false;
        }

        void Mark(string moment)
        {
            Vector3 at = player.transform.position;
            File.AppendAllText(log,FormattableString.Invariant(
                $"{moment},{Time.time:F4},{grille.position.y:F4},{Quaternion.Angle(closedLid,cover.localRotation):F2},{face.gameObject.activeInHierarchy},{face.position.y:F4},{at.x:F3},{at.y:F3},{at.z:F3}\n"));
        }
    }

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
            var slot = new Vector3(2.63f, 5.08f, 7.90f);
            camera.transform.SetPositionAndRotation(slot, Quaternion.LookRotation(new Vector3(GateX,5.13f,9.75f) - slot));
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
