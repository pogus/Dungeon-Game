using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor-only Play-mode test driver for the level flow. RunCommand cannot compile against NetworkBehaviour types, so
/// these static methods are called by reflection: Type.GetType("LevelFlowPlayTest, Assembly-CSharp-Editor").
/// Movement goes through PlayerController.TestMoveOverride (the same input path as the keyboard); interacting uses
/// DoorInteractor.Current.Interact() (exactly what pressing E calls).
/// </summary>
public static class LevelFlowPlayTest
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string V(Vector3 v) => v.x.ToString("F1", Inv) + "/" + v.y.ToString("F1", Inv) + "/" + v.z.ToString("F1", Inv);

    static double walkUntil;
    static System.Func<bool> walkStop;

    public static string Status()
    {
        var sb = new StringBuilder();
        sb.Append("playing=").Append(EditorApplication.isPlaying).Append(" t=").Append(Time.time.ToString("F1", Inv)).AppendLine();
        foreach (var pc in Object.FindObjectsByType<PlayerController>())
            sb.Append("player ").Append(pc.name).Append(" owner=").Append(pc.isOwner).Append(" pos=").Append(V(pc.transform.position)).AppendLine();
        var cur = LevelFlow.Current;
        sb.Append("flow travelling=").Append(LevelFlow.IsTravelling).Append(" covered=").Append(LevelFlow.ScreenCovered)
          .Append(" serial=").Append(cur.serial).Append(" kind=").Append(cur.kind).Append(" level=").Append(cur.levelIndex)
          .Append(" active=").Append(LevelFlow.ActiveLevel).Append(" completed=");
        for (int i = 0; i < LevelFlow.LevelCount; i++) if (LevelFlow.IsCompleted(i)) sb.Append(i).Append(',');
        sb.AppendLine();
        var lvl = SceneManager.GetSceneByName(LevelFlow.LevelSceneName);
        sb.Append("levelScene loaded=").Append(lvl.isLoaded).AppendLine();
        var d = LevelDirector.Instance;
        if (d != null)
        {
            sb.Append("director serial=").Append(d.GeneratedSerial).Append(" level=").Append(d.LevelIndex)
              .Append(" arrival=").Append(V(d.ArrivalPosition)).Append(" hasEnd=").Append(d.HasEndRoom)
              .Append(" endZone=").Append(V(d.EndZone.center)).Append(" size ").Append(V(d.EndZone.size)).AppendLine();
            var fm = d.Floor;
            if (fm != null)
            {
                sb.Append("floor seed=").Append(fm.LastUsedSeed)
                  .Append(" start=").Append(fm.StartRoomInstance != null ? fm.StartRoomInstance.name + "@" + V(fm.StartRoomInstance.transform.position) : "null")
                  .Append(" end=").Append(fm.EndRoomInstance != null ? fm.EndRoomInstance.name + "@" + V(fm.EndRoomInstance.transform.position) : "null").AppendLine();
                int rooms = 0;
                var root = fm.transform.parent != null ? fm.transform.parent : fm.transform;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Room_")) rooms++;
                sb.Append("roomObjects=").Append(rooms).AppendLine();
            }
        }
        var ov = GameObject.Find("TravelOverlay");
        if (ov != null) sb.Append("overlay coverage=").Append(ov.GetComponent<TravelOverlay>().Coverage.ToString("F2", Inv)).AppendLine();
        var di = Object.FindAnyObjectByType<DoorInteractor>();
        if (di != null) sb.Append("interact current=").Append(di.Current != null ? ((Component)di.Current).name + " '" + di.Current.Prompt + "'" : "none").AppendLine();
        return sb.ToString();
    }

    static PlayerController Me() => LevelSession.LocalPlayer();

    /// <summary>Stand out in the court 13 m in front of the hub portal facing it (the entrance's +Z points out of the
    /// portal), then walk forward through the clearance until travel starts (max 14 s).</summary>
    public static string WalkIntoPortal()
    {
        var me = Me(); if (me == null) return "no local player";
        var ent = Object.FindAnyObjectByType<HubPortalEntrance>(); if (ent == null) return "no HubPortalEntrance";
        Vector3 fwd = ent.transform.forward; fwd.y = 0; fwd.Normalize();
        Vector3 start = ent.transform.position + fwd * 13f + Vector3.up * 0.3f;
        float yaw = Quaternion.LookRotation(-fwd).eulerAngles.y;
        me.TestTeleport(start, yaw);
        LevelSession.SnapCamera(yaw);
        StartWalk(14.0, () => LevelFlow.IsTravelling);
        return "walking from " + V(start) + " yaw " + yaw.ToString("F0", Inv);
    }

    /// <summary>Teleport into the corridor in front of the end room's door and walk in until completion (max 8 s).</summary>
    public static string WalkIntoEndRoom()
    {
        var me = Me(); var d = LevelDirector.Instance;
        if (me == null || d == null || !d.HasEndRoom) return "no player / director / end room";
        var endRoom = d.Floor.EndRoomInstance;
        // Door is on the end room's socket; walk from 3 m outside it toward the room centre.
        Vector3 c = d.EndZone.center;
        var sock = endRoom.GetComponentInChildren<ConnectionSocket>(true);
        Vector3 door = sock != null ? sock.transform.position : c;
        Vector3 inDir = c - door; inDir.y = 0; inDir.Normalize();
        Vector3 start = door - inDir * 3f; start.y = endRoom.transform.position.y + 0.2f;
        float yaw = Quaternion.LookRotation(inDir).eulerAngles.y;
        me.TestTeleport(start, yaw);
        LevelSession.SnapCamera(yaw);
        int lvl = d.LevelIndex;
        StartWalk(8.0, () => LevelFlow.IsCompleted(lvl));
        return "walking into end room from " + V(start) + " door " + V(door);
    }

    /// <summary>Walk from the end-room door toward a choice portal until the E prompt points at it (max 8 s).</summary>
    public static string WalkToChoice(string kind)
    {
        var me = Me(); if (me == null) return "no local player";
        LevelChoice target = null;
        foreach (var lc in Object.FindObjectsByType<LevelChoice>()) if (lc.ChoiceKind.ToString() == kind) target = lc;
        if (target == null) return "no choice " + kind;
        Vector3 to = target.InteractPoint - me.transform.position; to.y = 0;
        float yaw = Quaternion.LookRotation(to.normalized).eulerAngles.y;
        me.TestTeleport(me.transform.position, yaw);
        LevelSession.SnapCamera(yaw);
        var di = Object.FindAnyObjectByType<DoorInteractor>();
        StartWalk(8.0, () => di != null && di.Current != null && (Object)di.Current == target);
        return "walking to " + target.name + " at " + V(target.InteractPoint) + " dist " + to.magnitude.ToString("F1", Inv);
    }

    static HouseDoor testDoor;
    static Vector3 doorWalkStart;

    /// <summary>Regression check that hub house doors still work: stand 1.6 m outside the HouseDoor nearest the
    /// court, facing it, and report whether its E prompt is the current one. Call DoorOpenAndWalk next.</summary>
    public static string DoorApproach(int index)
    {
        var me = Me(); if (me == null) return "no local player";
        var doors = Object.FindObjectsByType<HouseDoor>();
        if (doors.Length == 0) return "no HouseDoor";
        System.Array.Sort(doors, (a, b) => (a.InteractPoint - me.transform.position).sqrMagnitude.CompareTo((b.InteractPoint - me.transform.position).sqrMagnitude));
        testDoor = doors[Mathf.Clamp(index, 0, doors.Length - 1)];
        Vector3 p = testDoor.InteractPoint;
        Vector3 f = testDoor.transform.forward; f.y = 0; f.Normalize();
        // Pick the side of the door that has floor and no wall right behind it.
        foreach (float s in new[] { 1f, -1f })
        {
            Vector3 stand = p + f * s * 1.6f;
            if (!Physics.Raycast(stand + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;
            stand.y = hit.point.y + 0.1f;
            float yaw = Quaternion.LookRotation(-f * s).eulerAngles.y;
            me.TestTeleport(stand, yaw);
            LevelSession.SnapCamera(yaw);
            doorWalkStart = stand;
            return "door " + testDoor.name + " of " + doors.Length + " open=" + testDoor.IsOpen + " stand " + V(stand);
        }
        return "no floor beside " + testDoor.name;
    }

    /// <summary>Press E on the prompted door, then walk forward 4 s; reports how far the player got.</summary>
    public static string DoorOpenAndWalk()
    {
        var di = Object.FindAnyObjectByType<DoorInteractor>();
        string prompt = di != null && di.Current != null ? ((Component)di.Current).name + " '" + di.Current.Prompt + "'" : "none";
        if (di == null || di.Current == null || (Object)di.Current != testDoor) return "door prompt not current (current " + prompt + ")";
        if (!testDoor.IsOpen) di.Current.Interact();
        StartWalk(4.0, null);
        return "prompt " + prompt + " -> open=" + testDoor.IsOpen + ", walking through";
    }

    public static string DoorResult()
    {
        var me = Me(); if (me == null || testDoor == null) return "n/a";
        Vector3 f = testDoor.InteractPoint - doorWalkStart; f.y = 0;
        Vector3 moved = me.transform.position - doorWalkStart; moved.y = 0;
        float along = Vector3.Dot(moved, f.normalized);
        return "door " + testDoor.name + " open=" + testDoor.IsOpen + " walked " + along.ToString("F1", Inv) + " m past start (door at " + f.magnitude.ToString("F1", Inv) + " m) -> " + (along > f.magnitude + 1f ? "ENTERED" : "BLOCKED");
    }

    /// <summary>Same call pressing E makes on the currently prompted interactable.</summary>
    public static string PressE()
    {
        var di = Object.FindAnyObjectByType<DoorInteractor>();
        if (di == null || di.Current == null) return "nothing prompted";
        string n = ((Component)di.Current).name;
        di.Current.Interact();
        return "interacted with " + n;
    }

    static void StartWalk(double seconds, System.Func<bool> stop)
    {
        StopWalk();
        walkUntil = EditorApplication.timeSinceStartup + seconds;
        walkStop = stop;
        EditorApplication.update += WalkTick;
    }

    static void WalkTick()
    {
        if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup > walkUntil || (walkStop != null && walkStop()))
        { StopWalk(); return; }
        PlayerController.TestMoveOverride = new Vector2(0f, 1f);
    }

    public static string StopWalk()
    {
        EditorApplication.update -= WalkTick;
        PlayerController.TestMoveOverride = null;
        return "stopped";
    }

    public static bool Walking() => PlayerController.TestMoveOverride.HasValue;

    /// <summary>Render the main camera (with the travel overlay, if showing) to a PNG.</summary>
    public static string Shoot(string path, int w, int h)
    {
        var cam = Camera.main; if (cam == null) return "no camera";
        Canvas overlay = null; RenderMode oldMode = RenderMode.ScreenSpaceOverlay;
        var ov = GameObject.Find("TravelOverlay");
        if (ov != null && ov.GetComponent<TravelOverlay>().Coverage > 0.001f)
        {
            overlay = ov.GetComponent<Canvas>(); oldMode = overlay.renderMode;
            overlay.renderMode = RenderMode.ScreenSpaceCamera; overlay.worldCamera = cam; overlay.planeDistance = cam.nearClipPlane + 0.05f;
            Canvas.ForceUpdateCanvases();
        }
        var rt = new RenderTexture(w, h, 24);
        var prev = cam.targetTexture;
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
        if (overlay != null) { overlay.renderMode = oldMode; overlay.worldCamera = null; }
        Save(rt, path, w, h);
        return "shot " + path;
    }

    /// <summary>Render from a free camera pose (for overview shots of generated rooms).</summary>
    public static string ShootFrom(string path, Vector3 pos, Vector3 lookAt, float fov, int w, int h)
    {
        var go = new GameObject("_ShotCam");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = fov; cam.nearClipPlane = 0.1f; cam.farClipPlane = 600f;
        go.transform.position = pos; go.transform.LookAt(lookAt);
        if (Camera.main != null) { cam.clearFlags = Camera.main.clearFlags; cam.backgroundColor = Camera.main.backgroundColor; }
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
        Save(rt, path, w, h);
        Object.DestroyImmediate(go);
        return "shot " + path;
    }

    static void Save(RenderTexture rt, string path, int w, int h)
    {
        var prevActive = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = prevActive;
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release(); Object.DestroyImmediate(rt);
    }
}
