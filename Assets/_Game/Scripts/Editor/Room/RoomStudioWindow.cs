using System;
using Shirel.EchoRealms;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

public sealed class RoomStudioWindow : EditorWindow
{
    private const string Script = ".agents/skills/ai-room-studio/scripts/room_studio.py";
    private const string Selected = "Reliquary.RoomStudio.Selected";
    private const string ReadinessErrorLog = "readiness-stderr.log";
    private const string StartingCapabilities = "\n\n[Room Studio starting capabilities]\n";
    private static readonly string[] ToolNames = { "Room Creator", "Unity", "Asset catalog", "Blender MCP", "Codex" };
    [Serializable] internal class Job
    {
        public string brief = "", notes = "", stage = "Draft", error = "", baseVersion = "", pendingVersion = "", revisionNotes = "";
        public string agentToolCheck;
        public string sourceRoomGuid, approvedVersion, backupDefinition, originalDefinition;
        public string pendingBrief;
        public int lastVersion;
        public int themeLevel;
        public RoomStudioKind roomKind;
        public string echoProfile;
        public bool overrideLayerSets;
        public string[] layerSets = Array.Empty<string>();
        public bool verificationOnly;
        public string[] references = Array.Empty<string>();
        public int revisionBudget = 2;
        public Candidate[] candidates = Array.Empty<Candidate>();
    }
    [Serializable] internal class Candidate
    {
        public string version, prefab, definition, planPath, visual, technical, traversal;
        public string brief, revisionFeedback;
        public bool passed, needsRevision;
        public bool requiresPlayReview, playReviewed;
        public string[] playChecks;
        public string[] renders;
    }
    [Serializable] private class ToolSet { public Tool[] tools; }
    [Serializable] private class Tool { public string name, detail; public bool verified; }

    private string id;
    private Job job;
    private int selected;
    private Vector2 scroll;
    private FloorConfig pool;
    private string uiError;
    private GUIStyle wrappedTextArea;
    private readonly Dictionary<string, Texture2D> textures = new();
    private double refreshed;

    [MenuItem("Tools/Reliquary/AI Room Studio")]
    public static RoomStudioWindow Open()
    {
        var window = GetWindow<RoomStudioWindow>("AI Room Studio");
        window.minSize = new Vector2(460, 570);
        window.Show();
        return window;
    }

    public static RoomStudioWindow OpenJob(string jobId)
    {
        if (string.IsNullOrEmpty(jobId) || jobId is "." or ".." || Path.GetFileName(jobId) != jobId)
            throw new ArgumentException("Invalid Studio job identifier.", nameof(jobId));
        var window = Open();
        window.LoadJob(jobId);
        return window;
    }

    private void LoadJob(string jobId)
    {
        if (!File.Exists(Path.Combine(RoomStudioTools.Jobs, jobId, "job.json")))
            throw new FileNotFoundException("Studio job is missing: " + jobId);
        id = jobId;
        EditorPrefs.SetString(Selected, id);
        pool = null;
        scroll = Vector2.zero;
        uiError = null;
        Reload();
        selected = Mathf.Max(0, job.candidates.Length - 1);
        Repaint();
    }

    private void OnEnable()
    {
        id = EditorPrefs.GetString(Selected, "");
        if (File.Exists(JobPath))
        {
            Reload();
            selected = Mathf.Max(0, job.candidates.Length - 1);
        }
        else NewJob();
    }

    private void OnDisable()
    {
        foreach (var texture in textures.Values) DestroyImmediate(texture);
        textures.Clear();
    }

    private string Folder => Path.Combine(RoomStudioTools.Jobs, id ?? "");
    private string JobPath => Path.Combine(Folder, "job.json");

    private void NewJob()
    {
        id = Guid.NewGuid().ToString("N");
        job = new Job();
        pool = null;
        selected = 0;
        scroll = Vector2.zero;
        uiError = null;
        EditorPrefs.SetString(Selected, id);
        Save();
    }

    private void Reload()
    {
        if (File.Exists(JobPath))
        {
            job = JsonUtility.FromJson<Job>(ReadShared(JobPath));
            int metadata = job.notes?.IndexOf(StartingCapabilities, StringComparison.Ordinal) ?? -1;
            if (metadata >= 0) job.notes = job.notes.Substring(0, metadata);
        }
    }

    private static string ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private void Save()
    {
        Directory.CreateDirectory(Folder);
        string notes = job.notes;
        try
        {
            if (job.roomKind != RoomStudioKind.Unspecified || !string.IsNullOrEmpty(job.echoProfile) || job.overrideLayerSets)
                job.notes += StartingCapabilities + $"Room kind: {RoomStudioCapabilities.Labels[(int)job.roomKind]} " +
                    $"(plan roomKind value {(int)job.roomKind}). Echo profile: {job.echoProfile}. " +
                    $"Ordered layer sets: {string.Join(", ", job.layerSets ?? Array.Empty<string>())}. " +
                    "These are optional starting choices. The room brief and reference images drive the design.";
            RoomStudioTools.AtomicWrite(JobPath, JsonUtility.ToJson(job, true));
        }
        finally { job.notes = notes; }
    }

    public static int StartRunner(string id, string action, string value = "")
    {
        var python = Environment.GetEnvironmentVariable("ROOM_STUDIO_PYTHON");
        if (string.IsNullOrEmpty(python)) python = "python.exe";
        var folder = Path.Combine(RoomStudioTools.Jobs, id);
        var errorLog = Path.Combine(folder, action == "readiness" ? ReadinessErrorLog : "runner-stderr.log");
        if (action == "readiness" && File.Exists(errorLog)) File.Delete(errorLog);
        var launch = new ProcessStartInfo
        {
            FileName = python,
            Arguments = $"\"{Path.GetFullPath(Script)}\" {action} {id}" +
                (string.IsNullOrEmpty(value) ? "" : $" \"{value}\""),
            WorkingDirectory = Path.GetFullPath("."),
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardError = true
        };
        var running = Process.Start(launch);
        running.ErrorDataReceived += (_, data) =>
        {
            if (data.Data != null)
                try { File.AppendAllText(errorLog, data.Data + "\n"); }
                catch (IOException) { }
        };
        running.BeginErrorReadLine();
        File.WriteAllText(Path.Combine(folder, "pid.txt"), running.Id + "|" + running.StartTime.ToUniversalTime().Ticks);
        return running.Id;
    }

    private bool Running()
    {
        var path = Path.Combine(Folder, "pid.txt");
        if (!File.Exists(path)) return false;
        var values = File.ReadAllText(path).Split('|');
        if (values.Length != 2 || !int.TryParse(values[0], out int pid)) return false;
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited && process.StartTime.ToUniversalTime().Ticks.ToString() == values[1];
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    private void Update()
    {
        if (EditorApplication.timeSinceStartup < refreshed) return;
        refreshed = EditorApplication.timeSinceStartup + .7;
        try { Reload(); }
        catch (IOException) { }
        Repaint();
    }

    private void Launch(string action, string value = "")
    {
        try
        {
            job.error = "";
            job.stage = "Starting local runner";
            Save();
            StartRunner(id, action, value);
            uiError = null;
        }
        catch (Exception e) { uiError = e.Message; }
    }

    private void OnGUI()
    {
        if (job == null) return;
        bool running = Running();
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("Shirel · AI Room Studio", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(running))
            {
                if (GUILayout.Button("New Job", GUILayout.Width(75))) NewJob();
                if (GUILayout.Button("Open Job", GUILayout.Width(75)))
                {
                    var path = EditorUtility.OpenFilePanel("Open Room Studio job", Path.GetFullPath(RoomStudioTools.Jobs), "json");
                    if (!string.IsNullOrEmpty(path) && Path.GetFileName(path) == "job.json" &&
                        string.Equals(Path.GetFullPath(Path.GetDirectoryName(Path.GetDirectoryName(path))),
                            Path.GetFullPath(RoomStudioTools.Jobs), StringComparison.OrdinalIgnoreCase))
                    {
                        TryAction(() => LoadJob(new DirectoryInfo(Path.GetDirectoryName(path)).Name));
                    }
                }
            }
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        wrappedTextArea ??= new GUIStyle(EditorStyles.textArea) { wordWrap = true };
        using (new EditorGUI.DisabledScope(running))
        {
            EditorGUI.BeginChangeCheck();
            if (!job.verificationOnly)
            {
                EditorGUILayout.LabelField("Edit existing room (optional)");
                using (new EditorGUI.DisabledScope(job.candidates.Length > 0 || !string.IsNullOrEmpty(job.pendingVersion)))
                {
                    var source = AssetDatabase.LoadAssetAtPath<RoomDefinition>(AssetDatabase.GUIDToAssetPath(job.sourceRoomGuid ?? ""));
                    var chosen = (RoomDefinition)EditorGUILayout.ObjectField(source, typeof(RoomDefinition), false);
                    if (chosen != source)
                        job.sourceRoomGuid = chosen ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(chosen)) : "";
                }
                if (!string.IsNullOrEmpty(job.sourceRoomGuid))
                {
                    var source = AssetDatabase.LoadAssetAtPath<RoomDefinition>(AssetDatabase.GUIDToAssetPath(job.sourceRoomGuid));
                    if (source) EditorGUILayout.LabelField($"Current size: {source.RoomWidth:g} × {source.RoomDepth:g} × {source.RoomHeight:g} m");
                    EditorGUILayout.HelpBox("Studio builds a preview using the selected room. Include any resize in the brief. Approving a revision updates that room and keeps a backup.", MessageType.Info);
                }
            }
            if (!job.verificationOnly)
            {
                job.roomKind = RoomStudioCapabilities.DrawKind(job.roomKind);
                var profile = AssetDatabase.LoadAssetAtPath<EchoRealmProfile>(job.echoProfile ?? "");
                var chosenProfile = (EchoRealmProfile)EditorGUILayout.ObjectField("Echo profile (optional)",
                    profile, typeof(EchoRealmProfile), false);
                if (chosenProfile != profile) job.echoProfile = AssetDatabase.GetAssetPath(chosenProfile);
                job.overrideLayerSets = EditorGUILayout.ToggleLeft("Choose starting layer sets", job.overrideLayerSets);
                if (job.overrideLayerSets) DrawLayerSets();
                int theme = EditorGUILayout.Popup("Surface theme", Mathf.Clamp(job.themeLevel, 0, 6),
                    new[] { "Automatic", "1  Jungle Temple", "2  Stone Castle", "3  Red Mineral Cave",
                        "4  Dark Cavern", "5  Mystic Ruins", "6  Divine Sanctuary" });
                if (job.themeLevel != theme) pool = null;
                job.themeLevel = theme;
            }
            EditorGUILayout.LabelField("Room brief");
            job.brief = EditorGUILayout.TextArea(job.brief, wrappedTextArea, GUILayout.MinHeight(65));
            EditorGUILayout.LabelField("Gameplay notes (optional)");
            job.notes = EditorGUILayout.TextArea(job.notes, wrappedTextArea, GUILayout.MinHeight(42));
            EditorGUILayout.LabelField("Automatic revisions remaining");
            job.revisionBudget = EditorGUILayout.IntSlider(job.revisionBudget, 0, 4);
            if (EditorGUI.EndChangeCheck()) Save();

            for (int i = 0; i < job.references.Length; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(Path.GetFileName(job.references[i]));
                    if (GUILayout.Button("Remove", GUILayout.Width(65)))
                    {
                        job.references = job.references.Where((_, index) => index != i).ToArray();
                        Save();
                        break;
                    }
                }
            }
            if (GUILayout.Button("Attach Reference Image"))
            {
                var image = EditorUtility.OpenFilePanelWithFilters("Attach reference image", "",
                    new[] { "Images", "png,jpg,jpeg,webp" });
                if (!string.IsNullOrEmpty(image))
                {
                    job.references = job.references.Append(image).Distinct().ToArray();
                    Save();
                }
            }
        }

        var generationBlock = GenerationBlock(running);
        bool editingRoom = !string.IsNullOrEmpty(job.sourceRoomGuid);
        bool pending = !string.IsNullOrEmpty(job.pendingVersion);
        var selectedCandidate = job.candidates.Length == 0 ? null :
            job.candidates[Mathf.Clamp(selected, 0, job.candidates.Length - 1)];
        if (selectedCandidate != null)
            EditorGUILayout.HelpBox("Edit the brief to iterate. Each revision is saved as a new candidate.", MessageType.Info);
        using (new EditorGUI.DisabledScope(generationBlock != null))
        {
            if (pending && GUILayout.Button("Resume Saved Run"))
                Launch("run");
            if ((!pending || job.candidates.Length != 0) &&
                GUILayout.Button(selectedCandidate != null ? $"Revise {selectedCandidate.version} from Current Brief" :
                    editingRoom ? "Preview Room Changes" : "Generate Room"))
            {
                if (selectedCandidate != null)
                    BeginRevision(selectedCandidate);
                else Launch("run");
            }
            if (pending && job.candidates.Length == 0 && GUILayout.Button("Restart from Current Brief"))
                BeginRevision(null);
        }
        if (generationBlock != null)
            EditorGUILayout.HelpBox(generationBlock, MessageType.Info);

        EditorGUILayout.Space(9);
        EditorGUILayout.HelpBox(job.stage, MessageType.Info);
        if (!string.IsNullOrEmpty(job.error)) EditorGUILayout.HelpBox(job.error, MessageType.Error);
        if (!string.IsNullOrEmpty(uiError)) EditorGUILayout.HelpBox(uiError, MessageType.Error);
        var stderr = Path.Combine(Folder, "runner-stderr.log");
        if (!running && string.IsNullOrEmpty(job.error) && job.stage == "Starting local runner" && File.Exists(stderr))
            EditorGUILayout.HelpBox(string.Join("\n", File.ReadLines(stderr).TakeLast(4)), MessageType.Error);

        DrawTools(running);
        if (!string.IsNullOrEmpty(job.agentToolCheck))
            EditorGUILayout.HelpBox(job.agentToolCheck, MessageType.Info);
        DrawCandidates(running);
        EditorGUILayout.EndScrollView();
    }

    private void DrawLayerSets()
    {
        job.layerSets ??= Array.Empty<string>();
        for (int i = 0; i < job.layerSets.Length; i++)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var set = AssetDatabase.LoadAssetAtPath<RoomStudioLayerSet>(job.layerSets[i] ?? "");
                var choice = (RoomStudioLayerSet)EditorGUILayout.ObjectField("Layer set " + (i + 1), set, typeof(RoomStudioLayerSet), false);
                if (choice != set) job.layerSets[i] = AssetDatabase.GetAssetPath(choice);
                if (!GUILayout.Button("Remove", GUILayout.Width(65))) continue;
                job.layerSets = job.layerSets.Where((_, index) => index != i).ToArray();
                GUI.changed = true;
                break;
            }
        }
        if (GUILayout.Button("Add Layer Set"))
        {
            job.layerSets = job.layerSets.Append("").ToArray();
            GUI.changed = true;
        }
    }

    private string GenerationBlock(bool running)
    {
        if (running) return "The local runner is active. Wait for this job to finish.";
        if (job.verificationOnly) return "This job is for tool verification. Choose New Job to generate a room.";
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Stop Play Mode before starting a Studio run.";
        if (!string.IsNullOrEmpty(job.sourceRoomGuid) &&
            !AssetDatabase.LoadAssetAtPath<RoomDefinition>(AssetDatabase.GUIDToAssetPath(job.sourceRoomGuid)))
            return "The selected room definition is missing. Restore it to continue this job.";
        if (string.IsNullOrWhiteSpace(job.brief)) return "Enter a room brief to enable generation.";
        return null;
    }

    private void BeginRevision(Candidate candidate)
    {
        job.baseVersion = candidate?.version ?? "";
        job.pendingVersion = "";
        job.pendingBrief = "";
        job.revisionNotes = candidate?.revisionFeedback ?? "";
        Launch("run");
    }

    private void DrawTools(bool running)
    {
        EditorGUILayout.LabelField("Tools", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(running))
            if (GUILayout.Button("Check Tool Readiness"))
                TryAction(() => StartRunner(id, "readiness"));

        EditorGUILayout.HelpBox("Check tool availability and see any setup needed before starting a job.", MessageType.Info);
        var errorLog = Path.Combine(Folder, ReadinessErrorLog);
        if (!running && File.Exists(errorLog))
            EditorGUILayout.HelpBox("Readiness check failed. Check the Python installation and ROOM_STUDIO_PYTHON.\n" +
                string.Join("\n", File.ReadLines(errorLog).TakeLast(4)), MessageType.Error);

        var readiness = ReadTools("readiness.json");
        foreach (var name in ToolNames)
            DrawTool(name, readiness, "Not checked", "Available", "Needs attention");

        var tools = ReadTools("tools.json");
        if (tools.Length == 0) return;
        EditorGUILayout.LabelField("Workflow results for this job", EditorStyles.boldLabel);
        foreach (var name in ToolNames)
            DrawTool(name, tools, "Unverified for this job", "Verified", "Failed");
        foreach (var tool in tools.Where(t => !t.verified && !ToolNames.Contains(t.name)))
            EditorGUILayout.HelpBox($"{tool.name}: {tool.detail}", MessageType.Error);
    }

    private Tool[] ReadTools(string file)
    {
        var path = Path.Combine(Folder, file);
        return File.Exists(path) ? JsonUtility.FromJson<ToolSet>(ReadShared(path)).tools : Array.Empty<Tool>();
    }

    private static void DrawTool(string name, Tool[] tools, string uncheckedLabel, string successLabel, string failureLabel)
    {
        var tool = tools.FirstOrDefault(t => t.name == name);
        EditorGUILayout.LabelField(name, tool == null ? uncheckedLabel : tool.verified ? successLabel : failureLabel);
        if (tool != null)
        {
            EditorGUILayout.LabelField(tool.detail, EditorStyles.wordWrappedMiniLabel);
        }
    }

    private void DrawCandidates(bool running)
    {
        if (job.candidates.Length == 0) return;
        EditorGUILayout.Space(9);
        EditorGUILayout.LabelField("Candidates", EditorStyles.boldLabel);
        selected = EditorGUILayout.Popup(Mathf.Clamp(selected, 0, job.candidates.Length - 1),
            job.candidates.Select(c => c.version).ToArray());
        var candidate = job.candidates[selected];
        if (job.verificationOnly)
            EditorGUILayout.LabelField("Verification evidence from an isolated room copy");
        else
            EditorGUILayout.ObjectField("Room prefab", AssetDatabase.LoadAssetAtPath<GameObject>(candidate.prefab), typeof(GameObject), false);
        foreach (var path in candidate.renders ?? Array.Empty<string>())
        {
            if (!textures.TryGetValue(path, out var image) && File.Exists(path))
            {
                image = new Texture2D(2, 2);
                if (!image.LoadImage(File.ReadAllBytes(path))) { DestroyImmediate(image); continue; }
                textures.Add(path, image);
            }
            if (!image) continue;
            EditorGUILayout.LabelField(Path.GetFileName(path));
            var area = GUILayoutUtility.GetAspectRect((float)image.width / image.height);
            GUI.DrawTexture(area, image, ScaleMode.ScaleToFit);
        }
        EditorGUILayout.LabelField("Visual review", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(string.IsNullOrEmpty(candidate.visual) ? "Pending" : candidate.visual, MessageType.None);
        EditorGUILayout.LabelField("Technical validation", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(string.IsNullOrEmpty(candidate.technical) ? "Pending" : candidate.technical,
            string.IsNullOrEmpty(candidate.technical) ? MessageType.None : candidate.passed ? MessageType.Info : MessageType.Warning);
        var playReport = Path.Combine(Folder, candidate.version + "-traversal.txt");
        if (File.Exists(playReport)) EditorGUILayout.HelpBox(File.ReadAllText(playReport), MessageType.Info);
        var routeReport = Path.Combine(Folder, candidate.version + "-route-check.txt");
        bool hasPlayReport = File.Exists(playReport) || File.Exists(routeReport);
        if (File.Exists(routeReport)) EditorGUILayout.HelpBox(File.ReadAllText(routeReport), MessageType.Info);
        if (candidate.requiresPlayReview && candidate.playChecks?.Length > 0)
            EditorGUILayout.HelpBox(string.Join("\n", candidate.playChecks.Select(check => "• " + check)), MessageType.Info);

        var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(candidate.definition);
        bool playing = EditorApplication.isPlayingOrWillChangePlaymode;
        using (new EditorGUI.DisabledScope(running || job.verificationOnly || !definition))
        {
            using (new EditorGUI.DisabledScope(playing))
                if (GUILayout.Button("Play Test"))
                    TryAction(() => PlayCandidate(id, candidate.version));
            EditorGUILayout.HelpBox("Add changes you want and what you noticed during play. Both fields save automatically and go into the next revision of this candidate.", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.LabelField("Revision notes");
            candidate.revisionFeedback = EditorGUILayout.TextArea(candidate.revisionFeedback ?? "", wrappedTextArea, GUILayout.MinHeight(40));
            EditorGUILayout.LabelField("Traversal observations");
            candidate.traversal = EditorGUILayout.TextArea(candidate.traversal ?? "", wrappedTextArea, GUILayout.MinHeight(40));
            if (candidate.requiresPlayReview)
            {
                using (new EditorGUI.DisabledScope(!hasPlayReport || string.IsNullOrWhiteSpace(candidate.traversal)))
                    candidate.playReviewed = EditorGUILayout.ToggleLeft("Planned play checks passed", candidate.playReviewed);
            }
            if (EditorGUI.EndChangeCheck()) Save();
            using (new EditorGUI.DisabledScope(GenerationBlock(running) != null))
                if (GUILayout.Button($"Revise {candidate.version} with Feedback"))
                    BeginRevision(candidate);
            using (new EditorGUI.DisabledScope(playing))
            {
                if (EchoValidationFor(definition))
                {
                    var isolated = AssetDatabase.LoadAssetAtPath<FloorConfig>(RoomStudioCapabilities.PoolPath(definition.RoomPrefab));
                    EditorGUILayout.ObjectField("Isolated test pool", isolated, typeof(FloorConfig), false);
                    if (isolated && GUILayout.Button("Select Test Pool")) Selection.activeObject = isolated;
                    if (!string.IsNullOrEmpty(job.sourceRoomGuid)) DrawApproval(candidate, definition);
                }
                else if (string.IsNullOrEmpty(job.sourceRoomGuid))
                {
                    if (!pool && job.themeLevel >= 0 && job.themeLevel <= 6)
                        pool = AssetDatabase.LoadAssetAtPath<FloorConfig>($"Assets/_Game/Levels/Level0{Mathf.Max(1, job.themeLevel)}_FloorConfig.asset");
                    pool = (FloorConfig)EditorGUILayout.ObjectField("Dungeon pool", pool, typeof(FloorConfig), false);
                    using (new EditorGUI.DisabledScope(!pool || !ReadyToApply(candidate)))
                        if (GUILayout.Button("Add to Dungeon Pool") &&
                            EditorUtility.DisplayDialog("Add to Dungeon Pool", $"Add {definition.RoomName} to {pool.name}?", "Add Room", "Cancel"))
                            TryAction(() => RoomStudioTools.AddToPool(definition, pool));
                }
                else DrawApproval(candidate, definition);
            }
        }
    }

    private bool ReadyToApply(Candidate candidate) => candidate.passed &&
        UnresolvedRouteCheck.IsCurrentPass(candidate.prefab, Path.Combine(Folder, candidate.version + "-unresolved-route.json")) &&
        DressingAudit.IsCurrentPass(candidate.prefab, Path.Combine(Folder, candidate.version + "-dressing-audit.json")) &&
        (!candidate.requiresPlayReview || (!candidate.needsRevision && candidate.playReviewed &&
            !string.IsNullOrWhiteSpace(candidate.traversal) &&
            (File.Exists(Path.Combine(Folder, candidate.version + "-traversal.txt")) ||
             File.Exists(Path.Combine(Folder, candidate.version + "-route-check.txt")))));

    private static bool EchoValidationFor(RoomDefinition definition) =>
        Shirel.EchoRealms.Validation.EchoValidation.IsEcho(definition);

    private void DrawApproval(Candidate candidate, RoomDefinition definition)
    {
        if (!string.IsNullOrEmpty(job.backupDefinition))
            EditorGUILayout.ObjectField("Room backup", AssetDatabase.LoadAssetAtPath<RoomDefinition>(job.backupDefinition), typeof(RoomDefinition), false);
        if (!candidate.passed)
            EditorGUILayout.HelpBox("Resolve the technical validation findings before approving this revision.", MessageType.Info);
        using (new EditorGUI.DisabledScope(!ReadyToApply(candidate) || candidate.version == job.approvedVersion))
        {
            if (!GUILayout.Button(candidate.version == job.approvedVersion ? "Applied to Existing Room" : "Approve and Apply to Existing Room"))
                return;
            var target = AssetDatabase.LoadAssetAtPath<RoomDefinition>(AssetDatabase.GUIDToAssetPath(job.sourceRoomGuid));
            if (!target || !EditorUtility.DisplayDialog("Apply Room Revision",
                $"Replace {target.RoomName} with {candidate.version}? Studio will save a backup of the current room.", "Apply Revision", "Cancel"))
                return;
            TryAction(() =>
            {
                job.backupDefinition = RoomStudioTools.ApplyRevision(id, target, definition);
                if (string.IsNullOrEmpty(job.originalDefinition)) job.originalDefinition = job.backupDefinition;
                job.approvedVersion = candidate.version;
                Save();
            });
        }
    }

    private void TryAction(Action work)
    {
        try { work(); uiError = null; }
        catch (Exception e) { uiError = e.Message; Debug.LogException(e); }
    }

    public static void PlayCandidate(string id, string version)
    {
        var path = RoomStudioTools.CandidateFolder(id, version) + "/Definitions/Studio_Room_Def.asset";
        var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(path);
        if (!definition) throw new IOException("Studio candidate definition is missing.");
        RoomStudioPlayTest.Start(definition, id, version);
    }
}
