using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using PurrNet;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>File commands for the ParrelSync editor and matching RunCommand helpers for the host.</summary>
[InitializeOnLoad]
public static class DevCloneRemote
{
    private const string MainProject = "C:/Users/pontu/Desktop/GameDev_repo/Dungeon-Game";
    private const string RemoteSubfolder = "Library/VaultKeyMp/remote";
    private const string LobbyScene = "Assets/_Game/Scenes/Lobby_scene.unity";
    private const float PollSeconds = 0.5f;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly bool IsClone = (bool?)Type.GetType("ParrelSync.ClonesManager, ParrelSync")
        ?.GetMethod("IsClone", Type.EmptyTypes)?.Invoke(null, null) ?? false;
    private static readonly string RemoteFolder = Path.Combine(
        IsClone ? MainProject : Path.GetDirectoryName(Application.dataPath), RemoteSubfolder);
    private static readonly Regex CommandName = new Regex(@"^cmd_([0-9]+)\.(txt|running)$");
    private static readonly Regex LabelPattern = new Regex(@"\A[A-Za-z0-9_-]{1,64}\z");
    private static readonly FieldInfo TeamKeys = typeof(LevelSession).GetField("teamKeys",
        BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly Regex LogLine = new Regex(
        @"^\[(?:DevNetwork|VaultKey|TeamKeyring|LevelSession|PlayerCharacter)\]|^[\w.+]*Exception(?=[:\s]|$)");
    private static readonly Regex CommandLine = new Regex(
        @"\b(?:command[ -]?line|argv|(?:launch|process) arg(?:uments)?s?)\b|(?:^|[\s""'])--?[a-z][\w-]*(?=[\s=""':,]|$)",
        RegexOptions.IgnoreCase);
    private static readonly Regex NamedSecret = new Regex(
        @"(\b(?:[\w-]*token|access[ _-]?key|api[ _-]?key|secret|password|authorization)\b[""']?\s*[:=]\s*|\bbearer\s+)(?:(?:bearer|basic)\s+)?(?:""[^""]*""|'[^']*'|[^\s,;&]+)",
        RegexOptions.IgnoreCase);
    private static readonly Regex LongToken = new Regex(@"[A-Za-z0-9._~+/=%-]{24,}");
    private static double nextPoll;

    static DevCloneRemote()
    {
        if (IsClone) EditorApplication.update += Poll;
    }

    public static string HostDump(string label) => Dump("host", label);
    public static string HostRender(string label) => Render("host", label);
    public static string HostMove(float x, float y, float z) => Move(new Vector3(x, y, z));
    public static string HostInteract() => Interact();

    internal static void CaptureKeyFlight()
    {
        var peer = IsClone ? "clone" : "host";
        Dump(peer, "b01_flight");
        Render(peer, "b01_flight");
    }

    private static void Poll()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now < nextPoll) return;
        nextPoll = now + PollSeconds;
        if (!Directory.Exists(RemoteFolder) || EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlaying != EditorApplication.isPlayingOrWillChangePlaymode) return;

        try { ProcessNextCommand(RemoteFolder); }
        catch (IOException) { /* A file can be busy. Retry publication on the next poll. */ }
    }

    private static void ProcessNextCommand(string folder)
    {
        var next = Directory.EnumerateFiles(folder, "cmd_*")
            .Select(path => (path, match: CommandName.Match(Path.GetFileName(path))))
            .Where(entry => entry.match.Success && long.TryParse(entry.match.Groups[1].Value, out _))
            .Select(entry => (entry.path, id: entry.match.Groups[1].Value, running: entry.match.Groups[2].Value == "running"))
            .Where(entry => entry.running || !File.Exists(Path.Combine(folder, $"ack_{entry.id}.txt")))
            .OrderBy(entry => long.Parse(entry.id, Invariant)).ThenByDescending(entry => entry.running)
            .FirstOrDefault();
        if (next.path == null) return;

        string ack = Path.Combine(folder, $"ack_{next.id}.txt");
        string claim = Path.ChangeExtension(next.path, ".running");
        if (!next.running) File.Move(next.path, claim);
        if (!File.Exists(ack))
        {
            string reply = "ERROR Command was interrupted before its result could be published.";
            if (!next.running)
            {
                try { reply = "OK " + Execute(File.ReadAllText(claim)); }
                catch (Exception exception)
                {
                    var cause = exception is TargetInvocationException invocation ? invocation.InnerException ?? exception : exception;
                    string message = CommandLine.IsMatch(cause.Message) ? "[command line omitted]" : Mask(cause.Message);
                    reply = $"ERROR {cause.GetType().Name}: {message}";
                }
            }
            File.WriteAllText(ack + ".tmp", reply);
            File.Move(ack + ".tmp", ack);
        }
        File.Delete(claim);
    }

    private static string Execute(string command)
    {
        var words = command.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        switch (words.Length == 0 ? "" : words[0])
        {
            case "play" when words.Length == 1:
                if (EditorApplication.isPlaying) return "already playing";
                if (EditorUtility.scriptCompilationFailed)
                    throw new InvalidOperationException("The clone has compilation errors.");
                if (SceneManager.GetActiveScene().path != LobbyScene)
                {
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                        if (SceneManager.GetSceneAt(i).isDirty)
                            throw new InvalidOperationException("The clone has unsaved scene changes.");
                    EditorSceneManager.OpenScene(LobbyScene);
                }
                EditorApplication.isPlaying = true;
                return "Play requested";
            case "stop" when words.Length == 1:
                if (!EditorApplication.isPlaying) return "already stopped";
                EditorApplication.isPlaying = false;
                return "Stop requested";
            case "dump" when words.Length == 2:
                return Dump("clone", words[1]);
            case "render" when words.Length == 2:
                return Render("clone", words[1]);
            case "move" when words.Length == 4:
                return Move(new Vector3(ParseCoordinate(words[1]), ParseCoordinate(words[2]), ParseCoordinate(words[3])));
            case "interact" when words.Length == 1:
                return Interact();
            case "call" when words.Length == 2:
                return Call(words[1]);
            case "capturelog" when words.Length == 1:
                return CaptureLog();
            default:
                throw new ArgumentException("Unknown command or incorrect number of arguments.");
        }
    }

    private static string Dump(string peer, string label)
    {
        string output = OutputPath(peer, label, "txt");
        var state = new StringBuilder().AppendLine($"isPlaying={EditorApplication.isPlaying}");
        var network = NetworkManager.main;
        if (network)
            state.AppendLine($"network client={network.clientState} server={network.serverState} players={network.playerCount}");
        else state.AppendLine("network none");

        var player = LevelSession.LocalPlayer();
        if (player)
            state.AppendLine($"localPlayer id={player.owner} position={Position(player.transform.position)} yaw={Number(player.transform.eulerAngles.y)}");
        else state.AppendLine("localPlayer none");
        var camera = Camera.main;
        if (camera) state.AppendLine($"camera position={Position(camera.transform.position)} forward={Position(camera.transform.forward)}");

        var director = LevelDirector.Instance;
        var session = LevelSession.Instance;
        var travel = LevelFlow.Current;
        state.AppendLine($"levelSession present={session != null} travelSerial={travel.serial} generatedSerial={(director ? director.GeneratedSerial : -1)} level={travel.levelIndex} seed={travel.seed} travelling={LevelFlow.IsTravelling} dungeonLoaded={SceneManager.GetSceneByName(LevelFlow.LevelSceneName).isLoaded}");
        var keys = session ? (IEnumerable<long>)TeamKeys.GetValue(session) : Array.Empty<long>();
        state.AppendLine("teamKeys=[" + string.Join(", ", keys.Select(key => $"{key >> 32}:0x{(uint)key:x8}")) +
            $"] hasVaultKey={TeamKeyring.Has(TeamKeyring.VaultKey)}");
        var hud = Object.FindAnyObjectByType<VaultKeyHud>();
        var group = hud ? hud.GetComponent<CanvasGroup>() : null;
        state.AppendLine($"vaultKeyHud visible={VaultKeyHud.Visibility > 0} visibility={Number(VaultKeyHud.Visibility)} alpha={Number(group ? group.alpha : 0)} inFlight={VaultKeyReward.InFlight}");
        foreach (var reward in Object.FindObjectsByType<VaultKeyReward>(FindObjectsSortMode.None))
            state.AppendLine($"keyReward {reward.name} position={Position(reward.transform.position)} resolved={reward.Source != null && reward.Source.Resolved} visualStage={reward.VisualStage}");

        var doors = Object.FindObjectsByType<GeneratedRoomDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var door in doors.OrderBy(door => door.name, StringComparer.Ordinal))
        {
            var root = door.transform;
            var padlock = root.Find("Double-sided vault lock");
            state.AppendLine($"door {door.name} position={Position(root.position)} yaw={Number(root.eulerAngles.y)} requiredKey={door.RequiredKey ?? "none"} locked={door.IsLocked} open={door.IsOpen} " +
                $"leftLeafLocal={LeafPosition(root, "Left leaf")} rightLeafLocal={LeafPosition(root, "Right leaf")} padlockActive={padlock != null && padlock.gameObject.activeInHierarchy}");
        }

        var target = Object.FindAnyObjectByType<DoorInteractor>()?.Current;
        state.AppendLine(target == null ? "interactor none" : $"interactor {TargetName(target)} prompt=\"{target.Prompt}\"");
        File.WriteAllText(output, state.ToString());
        return Path.GetFileName(output);
    }

    private static string Render(string peer, string label)
    {
        string output = OutputPath(peer, label, "png");
        RequirePlayer();
        var camera = Camera.main;
        if (!camera) throw new InvalidOperationException("The local player camera is missing.");

        const int width = 1280, height = 720;
        var oldActive = RenderTexture.active;
        var oldTarget = camera.targetTexture;
        var hud = Object.FindAnyObjectByType<VaultKeyHud>();
        var canvas = hud ? hud.GetComponent<Canvas>() : null;
        var oldMode = canvas ? canvas.renderMode : RenderMode.ScreenSpaceOverlay;
        var oldCamera = canvas ? canvas.worldCamera : null;
        float oldDistance = canvas ? canvas.planeDistance : 0f;
        var target = RenderTexture.GetTemporary(width, height, 24);
        Texture2D image = null;
        try
        {
            camera.targetTexture = target;
            VaultKeyHud.UseCamera(camera);
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(output, image.EncodeToPNG());
        }
        finally
        {
            if (canvas)
            {
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldDistance;
            }
            camera.targetTexture = oldTarget;
            RenderTexture.active = oldActive;
            RenderTexture.ReleaseTemporary(target);
            if (image) Object.DestroyImmediate(image);
        }
        return Path.GetFileName(output);
    }

    private static string Move(Vector3 destination)
    {
        if (!Finite(destination.x) || !Finite(destination.y) || !Finite(destination.z))
            throw new ArgumentException("Coordinates must be finite.");
        var player = RequirePlayer();
        player.TestTeleport(destination, player.transform.eulerAngles.y);
        Physics.SyncTransforms();
        return "moved to " + Position(player.transform.position);
    }

    private static string Interact()
    {
        RequirePlayer();
        var target = Object.FindAnyObjectByType<DoorInteractor>()?.Current;
        if (target == null) throw new InvalidOperationException("No current interaction prompt.");
        string description = $"interacted with {TargetName(target)} ({target.Prompt})";
        target.Interact();
        return description;
    }

    private static string Call(string qualifiedMethod)
    {
        int separator = qualifiedMethod.LastIndexOf('.');
        if (separator <= 0 || separator == qualifiedMethod.Length - 1)
            throw new ArgumentException("Expected Type.Method.");
        string typeName = qualifiedMethod.Substring(0, separator);
        string methodName = qualifiedMethod.Substring(separator + 1);
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(typeName)).FirstOrDefault(t => t != null);
        var method = type?.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .SingleOrDefault(candidate => candidate.Name == methodName && !candidate.ContainsGenericParameters && candidate.GetParameters().Length == 0);
        if (method == null) throw new MissingMethodException("No matching public static parameterless method.");
        string value = method.Invoke(null, null)?.ToString();
        if (value == null) return "called " + qualifiedMethod;
        return CommandLine.IsMatch(value) ? "[command line omitted]" : Mask(value);
    }

    private static string CaptureLog()
    {
        const string name = "clone_log_filtered.txt";
        if (string.IsNullOrEmpty(Application.consoleLogPath))
            throw new InvalidOperationException("The clone's console log path is unavailable.");
        using var log = new FileStream(Application.consoleLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(log);
        using var output = new StreamWriter(Path.Combine(RemoteFolder, name));
        int lines = 0;
        string line;
        while ((line = reader.ReadLine()) != null)
        {
            line = line.TrimStart();
            var prefix = LogLine.Match(line);
            if (!prefix.Success || CommandLine.IsMatch(line)) continue;
            output.WriteLine(prefix.Value + Mask(line.Substring(prefix.Length)));
            lines++;
        }
        return $"{name} ({lines} lines)";
    }

    private static string Mask(string value) => LongToken.Replace(NamedSecret.Replace(value, "$1[redacted]"), "[redacted]");

    private static PlayerController RequirePlayer()
    {
        var player = EditorApplication.isPlaying ? LevelSession.LocalPlayer() : null;
        if (!player) throw new InvalidOperationException("No local owned player in Play Mode.");
        return player;
    }

    private static string OutputPath(string peer, string label, string extension)
    {
        if (label == null || !LabelPattern.IsMatch(label))
            throw new ArgumentException("Labels must be 1 to 64 letters, digits, underscores or hyphens.");
        if (!Directory.Exists(RemoteFolder)) throw new DirectoryNotFoundException("VaultKeyMp remote folder is missing.");
        return Path.Combine(RemoteFolder, $"{peer}_{label}.{extension}");
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static float ParseCoordinate(string value) => float.Parse(value, NumberStyles.Float, Invariant);
    private static string TargetName(IInteractable target) => target is Component component ? component.name : target.GetType().Name;
    private static string LeafPosition(Transform door, string name) => door.Find(name) is { } leaf ? Position(leaf.localPosition) : "none";
    private static string Number(float value) => value.ToString("0.###", Invariant);
    private static string Position(Vector3 value) => $"({Number(value.x)},{Number(value.y)},{Number(value.z)})";
}
