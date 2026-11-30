using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// v03 stills rendered by a real camera inside the isolated Studio play-test scene (same renderer features, art style and lights
// as the game), instead of PreviewRenderUtility, which drops point lights and textures on URP Lit props. Actions are solved in
// play through Interact() so doors, grille and chest are in their real resolved poses. The player's renderers are hidden.
[InitializeOnLoad]
internal static class KeepersCachePlayCapture
{
    private const string Pending = "Reliquary.KeepersCachePlayCapture";
    private const string Output = "Docs/Hub/RoomStories/captures/cache";

    private struct Shot { public string name; public Vector3 eye, target; public float fov; public string[] solved; }

    private static readonly Shot[] Shots =
    {
        // Actions stay solved for the rest of the run, so the unsolved lever shot must come first.
        new() { name = "lever", eye = new(-5.6f, 1.7f, -5.6f), target = new(-8.45f, 1.45f, -4f), fov = 50, solved = new string[0] },
        new() { name = "entrance", eye = new(0, 1.65f, -7f), target = new(.8f, 1.7f, 3f), fov = 72, solved = new string[0] },
        new() { name = "entrance_focal", eye = new(0, 1.6f, -7f), target = new(2f, 1.5f, 3f), fov = 68, solved = new string[0] },
        new() { name = "emblem", eye = new(.2f, 1.6f, 3.0f), target = new(3.99f, 4.6f, 3.5f), fov = 55, solved = new[] { "Rope ring ward", "Sealed jar ward" } },
        new() { name = "interaction", eye = new(-2.2f, 3.9f, -2.6f), target = new(-7.6f, 3.4f, 1.0f), fov = 64, solved = new[] { "Rope ring ward", "Sealed jar ward" } },
        new() { name = "door", eye = new(-2.6f, 1.65f, 6.0f), target = new(-8.0f, .9f, 5.9f), fov = 64, solved = new[] { "Rope ring ward", "Sealed jar ward", "Floor seal ward" } },
        // v04: the root lever (C1) before and after the pull, so the moved-and-stays result is on record.
        new() { name = "lever_pulled", eye = new(-5.6f, 1.7f, -5.6f), target = new(-8.45f, 1.45f, -4f), fov = 50, solved = new[] { "Rope ring ward" } },
        new() { name = "payoff", eye = new(.4f, 1.8f, 3.1f), target = new(7.3f, 1.0f, 3.5f), fov = 64, solved = new[] { "Rope ring ward", "Sealed jar ward", "Floor seal ward", "Open chest" } },
    };

    // SessionState, not a static field: the Play domain reload resets statics and the v04 run would overwrite v03 stills.
    internal static string Prefix
    {
        get => SessionState.GetString("Reliquary.KeepersCachePlayCapture.Prefix", "v03");
        set => SessionState.SetString("Reliquary.KeepersCachePlayCapture.Prefix", value);
    }

    [MenuItem("Tools/Reliquary/Rooms/Capture Keepers Cache v04 (Play)")]
    static void MenuV04() => Begin("v04");

    static KeepersCachePlayCapture()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.EraseBool(Pending);
            EditorApplication.delayCall += Run;
        };
    }

    internal static void Begin(string version = "v03")
    {
        var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(
            $"Assets/_Game/Rooms/StudioDrafts/{KeepersCacheCandidateBuilder.Job}/{version}/Definitions/Studio_Room_Def.asset");
        if (!definition) throw new IOException("Missing definition for " + version);
        Prefix = version;
        KeepersCacheCandidateBuilder.ArmV3PlayLook();
        SessionState.SetBool(Pending, true);
        RoomStudioPlayTest.Start(definition, KeepersCacheCandidateBuilder.Job, version);
    }

    private static void Run()
    {
        Directory.CreateDirectory(Output);
        bool background = Application.runInBackground;
        Application.runInBackground = true;
        var actions = Object.FindObjectsByType<TempleRoomAction>().ToDictionary(a => a.name);
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (player) foreach (var r in player.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        var main = Camera.main;
        var go = new GameObject("v03 capture camera");
        var cam = go.AddComponent<Camera>();
        if (main) cam.CopyFrom(main);
        cam.enabled = false;
        var log = new System.Text.StringBuilder();
        int index = 0;
        double waitUntil = EditorApplication.timeSinceStartup + 1.5;
        EditorApplication.update += Tick;

        void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying) { Done("FAIL left play"); return; }
                if (EditorApplication.timeSinceStartup < waitUntil) return;
                if (index >= Shots.Length) { Done("PASS"); return; }
                var shot = Shots[index];
                // Solve whatever this view still needs (in order); give doors and lids time to finish moving.
                foreach (var name in shot.solved)
                {
                    var a = actions[name];
                    if (a.Resolved) continue;
                    a.Interact();
                    log.AppendLine($"solved {name}: {a.Resolved}");
                    waitUntil = EditorApplication.timeSinceStartup + 2.5;
                    return;
                }
                cam.fieldOfView = shot.fov;
                cam.transform.SetPositionAndRotation(shot.eye, Quaternion.LookRotation(shot.target - shot.eye));
                var rt = RenderTexture.GetTemporary(1280, 720, 24);
                var previous = RenderTexture.active;
                var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                try
                {
                    cam.targetTexture = rt; cam.Render();
                    RenderTexture.active = rt;
                    image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
                    var path = Path.Combine(Output, $"{Prefix}_{shot.name}.png");
                    File.WriteAllBytes(path, image.EncodeToPNG());
                    log.AppendLine(Path.GetFullPath(path));
                }
                finally
                {
                    cam.targetTexture = null; RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(rt); Object.Destroy(image);
                }
                index++;
                waitUntil = EditorApplication.timeSinceStartup + .3;
            }
            catch (System.Exception e) { Done("FAIL " + e); }
        }

        void Done(string outcome)
        {
            EditorApplication.update -= Tick;
            Application.runInBackground = background;
            log.AppendLine(outcome);
            File.WriteAllText(Path.Combine(RoomStudioTools.Jobs, KeepersCacheCandidateBuilder.Job, Prefix + "-play-captures.txt"), log.ToString());
            EditorApplication.ExitPlaymode();
        }
    }
}
