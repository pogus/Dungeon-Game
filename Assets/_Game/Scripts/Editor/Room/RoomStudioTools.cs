using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Shirel.EchoRealms;
using Shirel.EchoRealms.Geometry;
using Shirel.EchoRealms.Validation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
internal static class RoomStudioTools
{
    internal static readonly Color RoomViewBackground = new(.19f, .23f, .29f);
    internal static readonly Color RoomViewAmbient = new(.35f, .35f, .35f);
    internal static readonly Vector3 RoomViewKey = new(48, -34, 0);
    internal static readonly Vector3 RoomViewFill = new(30, 145, 0);
    internal const string Jobs = "Library/RoomStudio";
    internal const string Drafts = "Assets/_Game/Rooms/StudioDrafts";
    private static double nextPoll;

    [Serializable] internal class Request
    {
        public string op, version, source, asset, guid, name, brief;
        public int themeLevel;
        public Plan plan;
    }

    [Serializable] internal class Plan
    {
        public string title, concept, focalFeature, gameplay;
        public string[] routes;
        public float[] elevations;
        public float width, depth, height;
        public string[] doors, hideShell, hideExisting;
        public string resizeInstruction;
        public Piece[] pieces;
        public View[] views;
        public ActionPlan[] actions;
        public RoomStudioKind roomKind;
        public RoomStudioCapabilities.ValidationMode validationMode;
        public string echoProfile, bakePlan;
        public bool clearEchoProfile, ownsRoomLights;
        public string[] layerSets, hideBaked;
        public Vector3 bakeOffset;
        public Envelope[] scatterClearance;
        public WaterOrigin[] waterOrigins;
        public Envelope placement, cameraVolume;
        public EchoValidationPlan echoChecks;
        public SurfaceBinding[] surfaces;
    }

    [Serializable] internal class WaterOrigin
    {
        public string mesh;
        public Vector3 point;
    }

    [Serializable] internal class Envelope
    {
        public Vector3 min, max;
        public Bounds Bounds => new((min + max) * .5f, max - min);
    }

    [Serializable] internal class SurfaceBinding
    {
        public string path, material;
        public int slot;
    }

    [Serializable] internal class ActionPlan
    {
        public string name, prompt, prerequisite, indicator;
        public string[] moves, sequenceIndicators;
        public Vector3 position, pivot, travel, turn;
        public bool incorrectChoice;
    }

    [Serializable] internal class Piece
    {
        public string kind, name, asset, material, glyph;
        public Vector3 position, rotation, size;
        public Color color;
        public float intensity, range;
        public bool collision;
    }

    [Serializable] internal class View
    {
        public string name;
        public Vector3 eye, target;
        public float fov;
        public string[] resolvedActions;
    }

    [Serializable] internal class Reply
    {
        public bool ok, passed;
        public string message, prefab, definition, asset, technical;
        public string[] renders;
        public float width, depth, height;
        public string[] existingObjects;
    }

    static RoomStudioTools() => EditorApplication.update += Poll;

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll || EditorApplication.isCompiling ||
            EditorApplication.isPlayingOrWillChangePlaymode || !Directory.Exists(Jobs)) return;
        nextPoll = EditorApplication.timeSinceStartup + .35;
        var path = Directory.EnumerateFiles(Jobs, "*.request.json", SearchOption.AllDirectories).FirstOrDefault();
        if (path == null) return;
        var reply = new Reply();
        var folder = Path.GetDirectoryName(path);
        var response = path.Replace(".request.json", ".reply.json");
        try
        {
            var request = JsonUtility.FromJson<Request>(File.ReadAllText(path));
            reply = Execute(Path.GetFileName(folder), folder, request);
            reply.ok = true;
        }
        catch (Exception error) { reply.message = error.Message; }
        AtomicWrite(response, JsonUtility.ToJson(reply, true));
        if (File.Exists(path)) File.Delete(path);
    }

    internal static void AtomicWrite(string path, string contents)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temp, contents);
        try
        {
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal static string CandidateFolder(string id, string version)
    {
        if (!Regex.IsMatch(version ?? "", "^v[0-9]{2,4}$"))
            throw new ArgumentException("Invalid Studio job or candidate identifier.");
        if (id == "painted_sky") return $"{Drafts}/PaintedSky/{version}"; // B8d: named Echo job (room 6)
        if (id == "echo_studio_fixture") return $"{Drafts}/EchoStudioFixture/{version}";
        if (id == "b4_traditional_replay") return $"{Drafts}/EchoStudioFixture/Traditional/{version}";
        if (id == "forgotten_grove") return $"{Drafts}/ForgottenGrove/{version}"; // B5a: named Echo job (ER-23)
        if (id == "crystal_grotto") return $"{Drafts}/CrystalGrotto/{version}"; // B7a: named Echo job (room 2)
        if (id == "eternal_autumn") return $"{Drafts}/EternalAutumn/{version}"; // B8a: named Echo job (room 3)
        if (id == "sanctuary_stag") return $"{Drafts}/SanctuaryStag/{version}"; // B8b: named Echo job (room 4)
        if (id == "sleeping_guardian") return $"{Drafts}/SleepingGuardian/{version}"; // B8c: named Echo job (room 5)
        if (!Regex.IsMatch(id ?? "", "^[a-f0-9]{32}$"))
            throw new ArgumentException("Invalid Studio job or candidate identifier.");
        return $"{Drafts}/{id}/{version}";
    }

    private static Reply Execute(string id, string output, Request request)
    {
        switch (request.op)
        {
            case "describe-room":
                var existing = LoadSource(request);
                if (!existing || !existing.RoomPrefab) throw new IOException("The selected Room Definition has no room prefab.");
                var roomRoot = existing.RoomPrefab.transform;
                return new Reply
                {
                    message = existing.RoomName, width = existing.RoomWidth, depth = existing.RoomDepth, height = existing.RoomHeight,
                    existingObjects = roomRoot.GetComponentsInChildren<Transform>(true).Skip(1)
                        .Select(child => AnimationUtility.CalculateTransformPath(child, roomRoot)).Take(350).ToArray()
                };
            case "inspect":
                return new Reply { message = string.Join("\n", Enumerable.Range(0, SceneManager.sceneCount)
                    .Select(i => SceneManager.GetSceneAt(i))
                    .Select(s => $"{s.path} | loaded {s.isLoaded} | {s.rootCount} roots")) };
            case "resolve":
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var direct = string.IsNullOrEmpty(request.guid) ? "" : AssetDatabase.GUIDToAssetPath(request.guid);
                var path = AssetDatabase.LoadAssetAtPath<GameObject>(direct) ? direct :
                    AssetDatabase.FindAssets(request.name).Select(AssetDatabase.GUIDToAssetPath)
                        .Where(p => Path.GetFileNameWithoutExtension(p).Equals(request.name, StringComparison.OrdinalIgnoreCase))
                        .Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p))
                        .OrderByDescending(p => p.EndsWith(".prefab")).FirstOrDefault();
                return new Reply { asset = path ?? "", message = path ?? "No matching Unity prefab or model." };
            case "preview":
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                return new Reply { renders = Capture(LoadModel(request.asset), new View[0], output, "asset-" + SafeName(request.name), true) };
            case "cleanup-verification":
                CandidateFolder(id, "v01");
                if (!File.Exists(Path.Combine(output, "verification-only")))
                    throw new InvalidOperationException("This is not a disposable verification job.");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var draft = $"{Drafts}/{id}";
                if (AssetDatabase.IsValidFolder(draft) && !AssetDatabase.MoveAssetToTrash(draft))
                    throw new IOException("Could not remove disposable verification assets.");
                return new Reply { message = "Disposable Unity assets removed." };
        }

        string folder = CandidateFolder(id, request.version);
        string prefab = folder + "/Studio_Room.prefab";
        string definition = folder + "/Definitions/Studio_Room_Def.asset";
        if (request.op == "build")
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var checkpoint = Path.Combine(output, request.version + "-built.json");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefab))
            {
                if (File.Exists(checkpoint) && AssetDatabase.LoadAssetAtPath<RoomDefinition>(definition))
                    return JsonUtility.FromJson<Reply>(File.ReadAllText(checkpoint));
                if (!AssetDatabase.MoveAssetToTrash(folder))
                    throw new IOException("Cannot clear incomplete candidate " + request.version);
            }
            var plan = request.plan;
            var source = LoadSource(request);
            var jobPath = Path.Combine(output, "job.json");
            var job = File.Exists(jobPath) ? JsonUtility.FromJson<RoomStudioWindow.Job>(File.ReadAllText(jobPath)) : null;
            var sourceAsset = source ? source.RoomPrefab : null;
            var saved = RoomStudioAuthoring.Read(sourceAsset);
            var selectedKind = job?.roomKind ?? RoomStudioKind.Unspecified;
            var kind = plan.roomKind != RoomStudioKind.Unspecified ? plan.roomKind :
                selectedKind != RoomStudioKind.Unspecified ? selectedKind : RoomStudioCapabilities.KindOf(sourceAsset);
            if (!Enum.IsDefined(typeof(RoomStudioKind), kind)) throw new ArgumentException("Unknown room kind: " + kind);
            var layerPaths = plan.layerSets ?? (job?.overrideLayerSets == true ? job.layerSets : null);
            bool overrideLayers = layerPaths != null;
            var sets = overrideLayers ? layerPaths.Where(path => !string.IsNullOrEmpty(path))
                .Select(RoomStudioCapabilities.Load<RoomStudioLayerSet>).ToArray() :
                saved && saved.layerSets != null ? saved.layerSets : Array.Empty<RoomStudioLayerSet>();
            var layers = RoomStudioLayerSet.Resolve(sets);
            var profilePath = string.IsNullOrEmpty(plan.echoProfile) ? job?.echoProfile : plan.echoProfile;
            var existingBinding = sourceAsset ? sourceAsset.GetComponent<EchoRealmRoom>() : null;
            var profile = string.IsNullOrEmpty(profilePath) ? (saved ? saved.profile : existingBinding?.Profile) :
                RoomStudioCapabilities.Load<EchoRealmProfile>(profilePath);
            profile = RoomStudioCapabilities.ResolveProfile(profile, layers);
            if (plan.clearEchoProfile) profile = null;
            bool autoEcho = profile || (sourceAsset && saved && plan.roomKind == RoomStudioKind.Unspecified &&
                selectedKind == RoomStudioKind.Unspecified ? saved.echoValidation : RoomStudioCapabilities.UsesEcho(kind));
            bool echo = plan.validationMode switch
            {
                RoomStudioCapabilities.ValidationMode.Architectural => false,
                RoomStudioCapabilities.ValidationMode.Echo => true,
                _ => autoEcho
            };
            bool resize = source && !string.IsNullOrWhiteSpace(plan.resizeInstruction) &&
                (request.brief ?? "").Contains(plan.resizeInstruction, StringComparison.OrdinalIgnoreCase);
            if (resize && !(plan.width >= 5 && plan.width <= 160 && plan.depth >= 5 && plan.depth <= 160 &&
                plan.height >= 4 && plan.height <= 100))
                throw new ArgumentException("Requested room dimensions fall outside Room Creator's supported range.");
            var doors = plan.doors ?? Array.Empty<string>();
            if (!source && (plan.width < 5 || plan.depth < 5 || plan.height < 4 ||
                plan.width > 160 || plan.depth > 160 || plan.height > 100 ||
                !doors.Any(d => new[] { "north", "south", "east", "west" }.Contains(d))))
                throw new ArgumentException("Room Creator requires valid shell dimensions and a cardinal door.");

            var spec = new RoomCreatorWindow.RoomSpec
            {
                name = "Studio", template = source, width = plan.width, depth = plan.depth, height = plan.height,
                north = doors.Contains("north"), south = doors.Contains("south"), east = doors.Contains("east"),
                west = doors.Contains("west"), tag = RoomTag.Puzzle, difficultyTier = 1
            };
            var active = SceneManager.GetActiveScene();
            var isolated = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            RoomDefinition room;
            try
            {
                SceneManager.SetActiveScene(isolated);
                room = RoomCreatorWindow.CreateRoomAsset(spec, folder);
            }
            finally
            {
                EditorSceneManager.CloseScene(isolated, true);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
            }
            if (!room || !room.RoomPrefab) throw new IOException("Room Creator did not save the prefab and definition.");
            var serialized = new SerializedObject(room);
            serialized.FindProperty("roomName").stringValue = plan.title;
            if (resize) SetSize(serialized, plan.width, plan.depth, plan.height);
            var inheritedEnvelope = room.TryGetPlacementFootprint(out var authored) && !resize ? authored :
                RoomStudioCapabilities.DefaultEnvelope(resize ? plan.width : room.RoomWidth,
                    resize ? plan.depth : room.RoomDepth, resize ? plan.height : room.RoomHeight);
            var envelope = plan.placement?.Bounds ?? inheritedEnvelope;
            if (echo) RoomStudioCapabilities.SetEnvelope(serialized, envelope);
            if (!echo && existingBinding) serialized.FindProperty("usePlacementFootprint").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var checks = plan.echoChecks ?? (sourceAsset ? EchoValidationPlan.Read(AssetDatabase.GetAssetPath(sourceAsset)) : null);
            var bakeSource = string.IsNullOrEmpty(plan.bakePlan) ? null : RoomStudioCapabilities.Load<EchoBakePlan>(plan.bakePlan);
            var bakePlan = RoomStudioCapabilities.ComposeBake(bakeSource,
                !source || overrideLayers || bakeSource ? layers : Array.Empty<RoomStudioLayerSet.Layer>(), folder);
            var baked = RoomStudioCapabilities.Bake(bakePlan, folder);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var root = PrefabUtility.LoadPrefabContents(prefab);
            try
            {
                if (source)
                {
                    foreach (var childPath in plan.hideExisting ?? Array.Empty<string>())
                    {
                        var matches = root.GetComponentsInChildren<Transform>(true).Where(child => child != root.transform &&
                            AnimationUtility.CalculateTransformPath(child, root.transform) == childPath).Take(2).ToArray();
                        if (matches.Length != 1 || matches[0].GetComponentInChildren<ConnectionSocket>(true) ||
                            matches[0].GetComponentInParent<ConnectionSocket>(true))
                            throw new ArgumentException($"Cannot hide '{childPath}'. Use a unique object path outside the door sockets.");
                        matches[0].gameObject.SetActive(false);
                    }
                    if (resize)
                    {
                        var children = root.transform.Cast<Transform>().ToArray();
                        var scaled = new GameObject("Resized Original Layout");
                        SceneManager.MoveGameObjectToScene(scaled, root.scene);
                        scaled.transform.SetParent(root.transform, false);
                        foreach (var child in children) child.SetParent(scaled.transform, false);
                        scaled.transform.localScale = new Vector3(plan.width / source.RoomWidth,
                            plan.height / source.RoomHeight, plan.depth / source.RoomDepth);
                    }
                }
                if (!source)
                    foreach (var child in plan.hideShell ?? Array.Empty<string>())
                    {
                        if (child != "Floor" && child != "Walls" && child != "Ceiling")
                            throw new ArgumentException("Cannot hide Room Creator node " + child);
                        root.transform.Find(child).gameObject.SetActive(false);
                    }
                var props = root.transform.Find("Studio Design");
                if (!props)
                {
                    var group = new GameObject("Studio Design");
                    SceneManager.MoveGameObjectToScene(group, root.scene);
                    group.transform.SetParent(root.transform, false);
                    props = group.transform;
                }
                foreach (var piece in plan.pieces ?? Array.Empty<Piece>()) Place(piece, props, folder);
                InstallActions(plan.actions, props);
                var theme = ThemeForLevel(request.themeLevel == 0 && !source ? 1 : request.themeLevel);
                if (theme) theme.Apply(root);
                if (!source && !echo && request.themeLevel == 0)
                    RestorePriorMaterials(root, plan, job);
                RoomStudioCapabilities.InstallBake(root, baked, plan.bakeOffset, plan.hideBaked,
                    plan.waterOrigins, plan.scatterClearance);
                if (!source || overrideLayers) RoomStudioCapabilities.InstallLayers(root, layers);
                foreach (var surface in plan.surfaces ?? Array.Empty<SurfaceBinding>())
                    RoomSurfaceTheme.ApplyBoundSurface(root, surface.path, surface.slot,
                        RoomStudioCapabilities.Load<Material>(surface.material));
                if (echo || existingBinding)
                {
                    // JsonUtility fills an absent "cameraVolume" with a zero Envelope, so a zero size means "not set":
                    // planned volume, else the existing binding's, else the room envelope (B6b; B6 shipped a zero volume).
                    static bool Sized(Bounds b) => b.size.x > 0f && b.size.y > 0f && b.size.z > 0f;
                    var inheritedVolume = existingBinding ?
                        new SerializedObject(existingBinding).FindProperty("cameraVolume").boundsValue : envelope;
                    var plannedVolume = plan.cameraVolume?.Bounds ?? default;
                    var volume = Sized(plannedVolume) ? plannedVolume : Sized(inheritedVolume) ? inheritedVolume : envelope;
                    // An Echo room owns its light rig: LevelDirector adds no generic RoomLight to it.
                    profile = RoomStudioCapabilities.Bind(root, echo ? profile : null, echo,
                        volume, plan.ownsRoomLights || echo ? true : null, folder);
                }
                PrefabUtility.SaveAsPrefabAsset(root, prefab, out bool prefabSaved);
                if (!prefabSaved) throw new IOException("Could not save candidate prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            RoomStudioCapabilities.Save(kind, sets, profile, echo, prefab);
            if (echo)
            {
                checks ??= new EchoValidationPlan();
                if (baked)
                {
                    if (string.IsNullOrEmpty(checks.ground)) checks.ground = "BakedTerrain/Ground tiles";
                    checks.bakePlan = AssetDatabase.GetAssetPath(bakePlan);
                    checks.bakeManifest = folder + "/Bake/manifest.json";
                }
                string path = Path.ChangeExtension(prefab, ".echo-validation.json");
                AtomicWrite(path, JsonUtility.ToJson(checks, true));
                AssetDatabase.ImportAsset(path);
                AssetDatabase.CreateAsset(RoomStudioCapabilities.MakePool(room), RoomStudioCapabilities.PoolPath(room.RoomPrefab));
            }
            AssetDatabase.SaveAssetIfDirty(room);
            var created = new Reply { prefab = prefab, definition = definition,
                message = "RoomCreatorWindow.CreateRoomAsset saved the candidate." };
            AtomicWrite(checkpoint, JsonUtility.ToJson(created));
            return created;
        }

        var def = AssetDatabase.LoadAssetAtPath<RoomDefinition>(definition);
        if (!def || !def.RoomPrefab) throw new IOException("Candidate prefab or definition is missing.");
        switch (request.op)
        {
            case "unresolved-route":
                return new Reply { message = UnresolvedRouteCheck.RunForJob(id, request.version),
                    passed = UnresolvedRouteCheck.IsCurrentPass(prefab, Path.Combine(output, request.version + "-unresolved-route.json")) };
            case "dressing-audit":
                return new Reply { message = DressingAudit.RunForJob(id, request.version),
                    passed = DressingAudit.IsCurrentPass(prefab, Path.Combine(output, request.version + "-dressing-audit.json")) };
            case "play-route":
                if (!File.Exists(Path.Combine(output, "route-" + request.version + ".json")))
                    throw new IOException("The candidate does not have a saved route check.");
                EditorApplication.update += StartRoute;
                return new Reply { message = "Studio player route test queued." };
            case "capture":
                return new Reply { renders = Capture(def.RoomPrefab, request.plan?.views, output, request.version, false) };
            case "validate":
                return Validate(def, Path.Combine(output, request.version + "-checks"));
            default: throw new ArgumentException("Unknown Unity operation " + request.op);
        }

        void StartRoute()
        {
            EditorApplication.update -= StartRoute;
            StudioRouteCheck.BeginFromJob(id, request.version);
        }
    }

    private static void RestorePriorMaterials(GameObject room, Plan plan, RoomStudioWindow.Job job)
    {
        var prior = job?.candidates?.FirstOrDefault(candidate => candidate.version == job.baseVersion);
        if (prior == null || string.IsNullOrEmpty(prior.prefab) || !File.Exists(prior.planPath)) return;
        var previous = AssetDatabase.LoadAssetAtPath<GameObject>(prior.prefab);
        if (!previous || EchoValidation.IsEcho(previous)) return;
        var oldPlan = JsonUtility.FromJson<Plan>(File.ReadAllText(prior.planPath));
        var unchanged = (oldPlan.pieces ?? Array.Empty<Piece>()).Where(old => (plan.pieces ?? Array.Empty<Piece>())
            .Any(next => old.name == next.name && old.kind == next.kind && old.asset == next.asset &&
                old.material == next.material && old.glyph == next.glyph)).Select(old => old.name).ToHashSet();
        foreach (var renderer in room.GetComponentsInChildren<Renderer>(true))
        {
            string path = AnimationUtility.CalculateTransformPath(renderer.transform, room.transform);
            if (path.StartsWith("Studio Design/", StringComparison.Ordinal) && !path.Split('/').Any(unchanged.Contains))
                continue;
            var old = previous.transform.Find(path);
            if (old && old.TryGetComponent<Renderer>(out var priorRenderer) &&
                renderer.GetType() == priorRenderer.GetType() &&
                renderer.sharedMaterials.Length == priorRenderer.sharedMaterials.Length)
                renderer.sharedMaterials = priorRenderer.sharedMaterials;
        }
    }

    private static void InstallActions(ActionPlan[] plans, Transform props)
    {
        if (plans == null || plans.Length == 0) return;
        var pieces = props.Cast<Transform>().GroupBy(child => child.name)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        var actions = new System.Collections.Generic.Dictionary<string, TempleRoomAction>(StringComparer.Ordinal);
        foreach (var plan in plans)
        {
            if (string.IsNullOrWhiteSpace(plan.name) || string.IsNullOrWhiteSpace(plan.prompt) ||
                actions.ContainsKey(plan.name))
                throw new ArgumentException("Actions need unique names and readable prompts.");
            var target = CreateChild(plan.name, plan.position);
            var action = target.gameObject.AddComponent<TempleRoomAction>();
            actions.Add(plan.name, action);
            var settings = new SerializedObject(action);
            settings.FindProperty("prompt").stringValue = plan.prompt;
            settings.FindProperty("incorrectChoice").boolValue = plan.incorrectChoice;
            settings.FindProperty("travel").vector3Value = plan.travel;
            settings.FindProperty("turn").vector3Value = plan.turn;
            if (!string.IsNullOrEmpty(plan.indicator))
            {
                var indicator = FindPiece(plan.indicator).gameObject;
                indicator.SetActive(false);
                settings.FindProperty("resolvedIndicator").objectReferenceValue = indicator;
            }
            if (plan.sequenceIndicators?.Length > 0)
            {
                var sequence = settings.FindProperty("sequenceIndicators");
                sequence.arraySize = plan.sequenceIndicators.Length;
                for (int i = 0; i < plan.sequenceIndicators.Length; i++)
                {
                    var indicator = FindPiece(plan.sequenceIndicators[i]).gameObject;
                    indicator.SetActive(false);
                    sequence.GetArrayElementAtIndex(i).objectReferenceValue = indicator;
                }
            }
            if (plan.moves?.Length > 0)
            {
                var motion = CreateChild(plan.name + " motion", plan.pivot);
                foreach (var item in plan.moves)
                {
                    var piece = FindPiece(item);
                    if (piece.parent != props)
                        throw new ArgumentException("An action piece can only be moved by one mechanism: " + item);
                    piece.SetParent(motion, true);
                }
                settings.FindProperty("movingPart").objectReferenceValue = motion;
            }
            if (!string.IsNullOrEmpty(plan.prerequisite))
            {
                if (plan.prerequisite == plan.name || !actions.TryGetValue(plan.prerequisite, out var prior))
                    throw new ArgumentException("Action prerequisites must refer to an earlier action: " + plan.prerequisite);
                settings.FindProperty("prerequisite").objectReferenceValue = prior;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        Transform FindPiece(string name) =>
            pieces.TryGetValue(name, out var matches) && matches.Length == 1
                ? matches[0] : throw new ArgumentException("Action needs a uniquely named piece: " + name);

        Transform CreateChild(string name, Vector3 position)
        {
            var child = new GameObject(name);
            SceneManager.MoveGameObjectToScene(child, props.gameObject.scene);
            child.transform.SetParent(props, false);
            child.transform.localPosition = position;
            return child.transform;
        }
    }

    private static RoomDefinition LoadSource(Request request)
    {
        var path = string.IsNullOrEmpty(request.source) ? AssetDatabase.GUIDToAssetPath(request.guid ?? "") : request.source;
        if (string.IsNullOrEmpty(request.source) && string.IsNullOrEmpty(request.guid)) return null;
        var definition = AssetDatabase.LoadAssetAtPath<RoomDefinition>(path);
        if (!definition || !definition.RoomPrefab) throw new IOException("Cannot load the source room definition and prefab.");
        return definition;
    }

    private static void SetSize(SerializedObject definition, float width, float depth, float height)
    {
        definition.FindProperty("roomWidth").floatValue = width;
        definition.FindProperty("roomDepth").floatValue = depth;
        definition.FindProperty("roomHeight").floatValue = height;
    }

    internal static string ApplyRevision(string id, RoomDefinition target, RoomDefinition revision)
    {
        var folder = CandidateFolder(id, "v01");
        folder = Path.GetDirectoryName(folder).Replace('\\', '/') + "/Backups";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), "Backups");
        if (!target || !target.RoomPrefab || !revision || !revision.RoomPrefab)
            throw new IOException("The target or revision room is missing its prefab.");
        var backup = AssetDatabase.GenerateUniqueAssetPath($"{folder}/Previous_Room_Def.asset");
        AssetDatabase.SaveAssetIfDirty(target);
        if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(target), backup))
            throw new IOException("Could not back up the room definition.");

        var serialized = new SerializedObject(target);
        serialized.FindProperty("roomPrefab").objectReferenceValue = revision.RoomPrefab;
        SetSize(serialized, revision.RoomWidth, revision.RoomDepth, revision.RoomHeight);
        if (revision.TryGetPlacementFootprint(out var envelope))
            RoomStudioCapabilities.SetEnvelope(serialized, envelope);
        else if (target.TryGetPlacementFootprint(out _))
            serialized.FindProperty("usePlacementFootprint").boolValue = false;
        serialized.ApplyModifiedProperties();
        AssetDatabase.SaveAssetIfDirty(target);
        return backup;
    }

    private static void Place(Piece p, Transform parent, string candidateFolder)
    {
        GameObject go;
        switch (p.kind)
        {
            case "prefab":
                go = (GameObject)PrefabUtility.InstantiatePrefab(LoadModel(p.asset), parent);
                if (p.collision)
                    foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
                        if (filter.sharedMesh && !filter.GetComponent<Collider>())
                            filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                break;
            case "block":
            case "cylinder":
            case "sphere":
                var primitive = p.kind == "block" ? PrimitiveType.Cube :
                    p.kind == "cylinder" ? PrimitiveType.Cylinder : PrimitiveType.Sphere;
                go = GameObject.CreatePrimitive(primitive);
                SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
                go.transform.SetParent(parent, false);
                break;
            case "rune":
                const string runeFolder = "Assets/_Game/Art/Hub/Runes/";
                var library = AssetDatabase.LoadAssetAtPath<RuneLibrary>(runeFolder + "RuneLibrary.asset");
                if (!library) throw new IOException("The room rune library is missing.");
                int runeIndex = library.glyphs.FindIndex(glyph => glyph.name == p.glyph);
                if (runeIndex < 0) throw new ArgumentException("Unknown room rune " + p.glyph);
                string meshPath = candidateFolder + "/Rune_" + SafeName(p.glyph) + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (!mesh)
                {
                    mesh = RuneMeshBuilder.BuildExtruded(library, runeIndex, 1f, .05f, true, p.glyph);
                    AssetDatabase.CreateAsset(mesh, meshPath);
                }
                go = new GameObject();
                SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(runeFolder + "RuneSolidGlow.mat");
                break;
            case "point":
            case "spot":
                go = new GameObject();
                SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
                go.transform.SetParent(parent, false);
                var light = go.AddComponent<Light>();
                light.type = p.kind == "spot" ? LightType.Spot : LightType.Point;
                light.color = p.color;
                light.intensity = p.intensity;
                light.range = p.range;
                light.shadows = LightShadows.Soft;
                break;
            default: throw new ArgumentException($"Unknown piece {p.kind} ({p.name}).");
        }
        go.name = p.name;
        if (!string.IsNullOrEmpty(p.material))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(p.material);
            if (!material) throw new IOException("Missing material " + p.material);
            foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
        }
        go.transform.SetLocalPositionAndRotation(p.position, Quaternion.Euler(p.rotation));
        if (p.size != Vector3.zero)
            go.transform.localScale = Vector3.Scale(go.transform.localScale, p.size);
    }

    private static GameObject LoadModel(string path)
    {
        if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/") || path.Contains(".."))
            throw new ArgumentException("A Unity asset path is required.");
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!model) throw new IOException("Missing prefab or model " + path);
        return model;
    }

    private static string SafeName(string name) => Regex.Replace(name ?? "view", "[^a-zA-Z0-9_-]", "_");

    internal static string[] Capture(GameObject asset, View[] views, string output, string prefix, bool previewAsset, RoomSurfaceTheme theme = null,
        Action<PreviewRenderUtility, GameObject> setup = null)
    {
        var utility = new PreviewRenderUtility();
        try
        {
            var instance = utility.InstantiatePrefabInScene(asset);
            if (theme) theme.Apply(instance);
            var renderers = instance.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !r.forceRenderingOff).ToArray();
            if (renderers.Length == 0) throw new InvalidOperationException("Nothing to render in " + asset.name);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            if (views == null || views.Length == 0)
            {
                var sockets = instance.GetComponentsInChildren<ConnectionSocket>();
                var socket = sockets.FirstOrDefault(s => s.Side == ConnectionSocket.WallSide.South)
                    ?? sockets.FirstOrDefault();
                if (previewAsset)
                    views = new[] { new View { name = "preview", target = bounds.center,
                        eye = bounds.center + new Vector3(.8f, .48f, -1) * Mathf.Max(bounds.size.magnitude, .25f), fov = 43 } };
                else if (socket)
                    views = new[] { new View { name = "entrance", eye = socket.WorldPosition - socket.WorldDirection * 1.25f + Vector3.up * 1.64f,
                        target = socket.WorldPosition - socket.WorldDirection * 7 + Vector3.up * 1.35f, fov = 67 } };
                else throw new InvalidOperationException("Provide a camera view for a room without a socket.");
            }
            var camera = utility.camera;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RoomViewBackground;
            camera.nearClipPlane = previewAsset ? Mathf.Clamp(bounds.size.magnitude * .01f, .001f, .045f) : .045f;
            camera.farClipPlane = previewAsset ? Mathf.Max(220, bounds.size.magnitude * 4f) : 220;
            utility.ambientColor = RoomViewAmbient;
            utility.lights[0].transform.rotation = Quaternion.Euler(RoomViewKey);
            utility.lights[1].transform.rotation = Quaternion.Euler(RoomViewFill);
            utility.lights[0].intensity = previewAsset ? 1.4f : .55f;
            utility.lights[1].intensity = .32f;
            if (instance.TryGetComponent<EchoRealmRoom>(out var echo) && echo.OwnsRoomLights)
                foreach (var light in utility.lights) light.intensity = 0;
            // Optional per-caller lighting/backdrop (e.g. a dark enclosed-room look); defaults above stay unchanged.
            setup?.Invoke(utility, instance);

            return views.Select((view, i) =>
            {
                using var state = new CaptureActionState(instance, view.resolvedActions);
                if (view.eye == view.target) throw new ArgumentException("Camera eye and target coincide.");
                camera.fieldOfView = view.fov > 0 ? Mathf.Clamp(view.fov, 20, 105) : 67;
                const int width = 960, height = 540;
                var eyes = previewAsset ? new[] {view.eye, 2 * bounds.center - view.eye,
                    bounds.center + Vector3.forward * Mathf.Max(bounds.size.magnitude * 1.5f, .25f)} : new[] {view.eye};
                foreach (var eye in eyes)
                {
                    camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(view.target - eye));
                    RoomStudioCapabilities.ApplyPreviewSky(camera, instance, eye);
                    utility.BeginStaticPreview(new Rect(0, 0, width, height));
                    if (theme) utility.Render(true);
                    utility.Render(true);
                    var pixels = utility.EndStaticPreview();
                    try
                    {
                        var samples = pixels.GetPixels32();
                        if (samples.All(sample => sample.Equals(samples[0]))) continue;
                        var path = Path.Combine(output, $"{prefix}-{i + 1:D2}-{SafeName(view.name)}.png");
                        File.WriteAllBytes(path, pixels.EncodeToPNG());
                        return Path.GetFullPath(path);
                    }
                    finally { Object.DestroyImmediate(pixels); }
                }
                throw new InvalidOperationException(previewAsset
                    ? $"No geometry was visible from the preview angles for '{asset.name}'. Check its mesh renderers and materials."
                    : $"Unity rendered an empty frame for '{view.name}'. Check the camera position and view direction.");
            }).ToArray();
        }
        finally { utility.Cleanup(); }
    }

    private sealed class CaptureActionState : IDisposable
    {
        private readonly System.Collections.Generic.List<Action> restore = new();

        internal CaptureActionState(GameObject room, string[] names)
        {
            if (names == null || names.Length == 0) return;
            var actions = room.GetComponentsInChildren<TempleRoomAction>(true);
            foreach (string name in names.Distinct())
            {
                var matches = actions.Where(action => action.name == name).ToArray();
                if (matches.Length != 1)
                    throw new ArgumentException("A solved view needs a uniquely named action: " + name);
            }
            foreach (var action in actions.Where(action => names.Contains(action.name)))
            {
                var fields = new SerializedObject(action);
                var moving = fields.FindProperty("movingPart").objectReferenceValue as Transform;
                if (moving)
                {
                    var position = moving.localPosition;
                    var rotation = moving.localRotation;
                    restore.Add(() => moving.SetLocalPositionAndRotation(position, rotation));
                    moving.SetLocalPositionAndRotation(position + fields.FindProperty("travel").vector3Value,
                        rotation * Quaternion.Euler(fields.FindProperty("turn").vector3Value));
                }
                Show(fields.FindProperty("resolvedIndicator").objectReferenceValue as GameObject);
                var sequence = fields.FindProperty("sequenceIndicators");
                for (int i = 0; i < sequence.arraySize; i++)
                    Show(sequence.GetArrayElementAtIndex(i).objectReferenceValue as GameObject);
            }
        }

        private void Show(GameObject indicator)
        {
            if (!indicator) return;
            bool wasActive = indicator.activeSelf;
            restore.Add(() => indicator.SetActive(wasActive));
            indicator.SetActive(true);
        }

        public void Dispose()
        {
            for (int i = restore.Count - 1; i >= 0; i--) restore[i]();
        }
    }

    private static Reply Validate(RoomDefinition definition, string output)
    {
        var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(definition.RoomPrefab));
        string[] problems;
        int sockets;
        try
        {
            var socketList = root.GetComponentsInChildren<ConnectionSocket>();
            sockets = socketList.Length;
            problems = root.GetComponentsInChildren<Transform>(true)
                .Where(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)
                .Select(t => "Missing script on " + t.name)
                .Concat(root.GetComponentsInChildren<MeshFilter>(true).Where(f => !f.sharedMesh).Select(f => "Missing mesh on " + f.name))
                .Concat(root.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => r.sharedMaterials.Any(m => !m || !m.shader)).Select(r => "Missing material on " + r.name))
                .Concat(socketList.Where(s => s.transform.position.y > root.transform.position.y + .5f && !s.UpperLevel) // upperLevel = opt-in branch socket
                    .Select(s => "Socket exceeds walkable height: " + s.name)).ToArray();
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        bool echo = EchoValidation.IsEcho(definition);
        var savedPool = echo ? AssetDatabase.LoadAssetAtPath<FloorConfig>(RoomStudioCapabilities.PoolPath(definition.RoomPrefab)) : null;
        var config = savedPool ? savedPool : RoomStudioCapabilities.MakePool(definition);
        try
        {
            var summary = WorldGenAuditV9.RunConfigs(new[] { config }, "studio", 3, output);
            var rows = File.ReadAllLines(Path.Combine(output, "floors_studio.csv")).Skip(1)
                .Select(row => row.Split(',')).ToArray();
            var coverage = rows.Count(row => int.Parse(row[2]) >= 3);
            bool pass = problems.Length == 0 && sockets > 0 && coverage == 3 &&
                rows.All(row => row[4] == "True" && row[5] == "True" &&
                    row[6] == "0" && row[7] == "0" && row[11] == "0" && row[12] == "0");
            if (echo)
            {
                var generated = File.ReadAllLines(Path.Combine(output, "echo_studio.csv")).Skip(1).ToArray();
                pass &= generated.Length > 0 && generated.All(row => row.Split(',')[4] == "PASS");
                var checks = EchoValidation.WithRoom(definition, room =>
                    EchoValidation.Terrain(room).Concat(EchoValidation.Dressing(room))
                        .Append(RoomStudioCapabilities.SealedSkyline(room, Path.Combine(output, "echo-mask")))
                        .Append(EchoValidation.CameraPath(room)).Append(EchoValidation.CameraVolume(room)).ToList());
                var plan = EchoValidationPlan.Read(AssetDatabase.GetAssetPath(definition.RoomPrefab));
                if (!string.IsNullOrEmpty(plan?.bakePlan)) checks.Add(EchoValidation.BakeHash(plan));
                EchoValidation.WriteChecks(Path.Combine(output, "echo-candidate.csv"), checks);
                pass &= checks.All(check => check.status == "PASS");
                summary += "\n" + string.Join("\n", checks.Select(check => $"{check.status} {check.check}: {check.detail}"));
            }
            return new Reply { passed = pass, technical = $"Sockets: {sockets}. {string.Join("\n", problems)}\n" +
                $"Candidate present in {coverage}/3 audited floors.\n{summary}\nPlayer traversal: use Play Test to record observations." };
        }
        finally { if (!savedPool) Object.DestroyImmediate(config); }
    }

    internal static void AddToPool(RoomDefinition definition, FloorConfig config)
    {
        if (EchoValidation.IsEcho(definition) &&
            AssetDatabase.GetAssetPath(config) != RoomStudioCapabilities.PoolPath(definition.RoomPrefab))
            throw new InvalidOperationException("Use the candidate's isolated Studio test pool for an Echo room.");
        var so = new SerializedObject(config);
        var pool = so.FindProperty("roomPool");
        for (int i = 0; i < pool.arraySize; i++)
            if (pool.GetArrayElementAtIndex(i).objectReferenceValue == definition) return;
        Undo.RecordObject(config, "Add Studio Room to Dungeon Pool");
        pool.GetArrayElementAtIndex(pool.arraySize++).objectReferenceValue = definition;
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssetIfDirty(config);
    }

    internal static RoomSurfaceTheme ThemeForLevel(int level)
    {
        if (level < 1 || level > 6) return null;
        var config = AssetDatabase.LoadAssetAtPath<FloorConfig>($"Assets/_Game/Levels/Level0{level}_FloorConfig.asset");
        return config ? config.SurfaceTheme : null;
    }
}

