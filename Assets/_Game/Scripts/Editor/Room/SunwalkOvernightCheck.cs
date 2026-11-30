using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class SunwalkOvernightCheck
{
    private const string Job = "20261121000000000000000000000002";
    private const string Pending = "Reliquary.OvernightSunwalk";

    static SunwalkOvernightCheck()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.EraseBool(Pending);
            EditorApplication.delayCall += Check;
        };
    }

    [MenuItem("Tools/Reliquary/Rooms/Check Overnight Sunwalk")]
    private static void Begin()
    {
        const string version = "v04";
        var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(
            RoomStudioTools.CandidateFolder(Job, version) + "/Definitions/Studio_Room_Def.asset");
        if (!definition) throw new InvalidOperationException("Sunwalk v04 has not been built.");
        SessionState.SetBool(Pending, true);
        RoomStudioPlayTest.Start(definition, Job, version);
    }

    private static void Check()
    {
        bool background = Application.runInBackground;
        Application.runInBackground = true;
        double deadline = EditorApplication.timeSinceStartup + 80;
        var walker = UnityEngine.Object.FindAnyObjectByType<RoomStudioWalker>();
        var camera = Camera.main;
        var follow = camera.GetComponent<CameraFollow>();
        var points = new Vector3[]
        {
            new(3,0,-8), new(3,0,-1), new(3,0,5), new(3,0,8), new(0,0,13.4f),
            new(0,0,8), new(-3.5f,0,7), new(-3.5f,-2,1), new(-3.5f,-2,-1),
            new(-3.5f,0,-7), new(0,0,-8), new(0,0,-13.4f)
        };
        var output = new StringBuilder();
        int next = 0;
        follow.SnapBehind(0);
        EditorApplication.update += Tick;

        void Finish(string message)
        {
            PlayerController.TestMoveOverride = null;
            Application.runInBackground = background;
            EditorApplication.update -= Tick;
            output.AppendLine(message);
            File.WriteAllText(Path.Combine(RoomStudioTools.Jobs, Job, "sunwalk-play-check.txt"), output.ToString());
            EditorApplication.ExitPlaymode();
        }

        void Tick()
        {
            if (!walker || !EditorApplication.isPlaying) { Finish("Stopped before both crossings completed."); return; }
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Finish("Timed out before waypoint " + next + " at " + walker.transform.position);
                return;
            }
            Vector3 delta = points[next] - walker.transform.position;
            float heightDifference = Mathf.Abs(delta.y);
            delta.y = 0;
            if (delta.magnitude > .16f)
            {
                Vector3 heading = delta.normalized;
                Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                PlayerController.TestMoveOverride = new Vector2(Vector3.Dot(heading, right), Vector3.Dot(heading, forward));
                return;
            }
            if (heightDifference > .35f)
            {
                Finish("Unexpected elevation at waypoint " + next + " position " + walker.transform.position);
                return;
            }
            output.AppendLine("Reached " + next + " at " + walker.transform.position);
            if (++next == points.Length) Finish("PASS both socket thresholds, gallery crossing and lower recovery route.");
        }
    }
}
