using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// The Hall of Missing Faces (Fable B3) as a Room Studio CANDIDATE (job bc218f20..., v01). Not in any pool.
/// v01 was built from Docs/Hub/RoomStories/plans/HallOfMissingFaces_plan.json by the Studio "build" op; Polish() restores
/// that plan build from its Library backup every run (idempotent) and then replaces the stand-ins:
/// procedural robed keeper statues with chiselled-flat faces, wrist cuffs with glyphs (one gold, in a steady sunbeam through a
/// roof breach over bay E -4), the same glyph on a gold band around a lathed urn behind the grille, a carved kept face,
/// a straight 8-step stair from the E 2 landing, warm steady pools and purposeful dressing (chips, mallet, votives).
/// </summary>
[InitializeOnLoad]
public static partial class HallOfFacesCandidate
{
    const string Pending = "Hall.Capture";
    // survives the Play domain reload (a static field would reset to its initialiser)
    public static string Prefix { get => SessionState.GetString("Hall.Prefix", "v1_"); set => SessionState.SetString("Hall.Prefix", value); }
    static HallOfFacesCandidate()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.EraseBool(Pending); EditorApplication.delayCall += CaptureRun;
        };
    }

    // ------------------------------------------------------------------ Play look, captures, route

    public static void ArmLook()
    {
        RoomStudioPlayTest.SceneSetup = root =>
        {
            RoomStudioPlayTest.SceneSetup = null;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = LookAmbient;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include).Where(l => l.type == LightType.Directional && l.gameObject.scene == root.scene)) l.intensity = 0;
            var camera = root.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>()).FirstOrDefault();
            if (camera) camera.backgroundColor = new Color(.03f, .035f, .04f);
            Backdrops(root);
        };
    }

    // Studio-only stand-in for the neighbour room behind each open socket (no colliders, never in the prefab).
    static void Backdrops(GameObject room)
    {
        var theme = RoomStudioTools.ThemeForLevel(1);
        foreach (var s in room.GetComponentsInChildren<ConnectionSocket>())
        {
            var f = s.WorldDirection; f.y = 0; f.Normalize(); var r = new Vector3(f.z, 0, -f.x); var o = s.transform.position;
            var stub = new GameObject("Studio socket backdrop " + s.name); stub.transform.SetParent(room.transform, true);
            void Part(Vector3 c, Vector3 size, Material m)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(p.GetComponent<Collider>());
                p.transform.SetParent(stub.transform, false); p.transform.SetPositionAndRotation(c, Quaternion.LookRotation(f)); p.transform.localScale = size; p.GetComponent<Renderer>().sharedMaterial = m;
            }
            Part(o + f * 1.6f - Vector3.up * .15f, new Vector3(4.6f, .3f, 3.2f), theme.floor);
            Part(o + f * 1.6f - r * 2.3f + Vector3.up * 2.2f, new Vector3(.3f, 4.4f, 3.2f), theme.wall);
            Part(o + f * 1.6f + r * 2.3f + Vector3.up * 2.2f, new Vector3(.3f, 4.4f, 3.2f), theme.wall);
            Part(o + f * 1.6f + Vector3.up * 4.35f, new Vector3(4.6f, .3f, 3.2f), theme.ceiling);
            Part(o + f * 3.2f + Vector3.up * 2.2f, new Vector3(4.6f, 4.4f, .3f), theme.wall);
        }
    }

    public static void Route(string version, bool record)
    {
        ArmLook();
        if (record) StudioWalkthroughRecorder.Arm(Evidence + "/frames");
        StudioRouteCheck.BeginFromJob(Job, version);
    }

    public static void Capture()
    {
        ArmLook(); SessionState.SetBool(Pending, true);
        RoomStudioPlayTest.Start(AssetDatabase.LoadAssetAtPath<RoomDefinition>(Folder + "/Definitions/Studio_Room_Def.asset"), Job, "v01");
    }

    // (name, eye, target, fov, action to resolve before this view)
    static readonly (string name, Vector3 eye, Vector3 target, float fov, string resolve)[] Views = {
        ("entrance", new Vector3(0, 1.7f, -13.6f), new Vector3(2.0f, 2.4f, 0f), 62, null),
        ("overview", new Vector3(-3f, 4.6f, -13.4f), new Vector3(3.5f, 1.6f, 4f), 66, null),
        ("clue_gold_band", new Vector3(3.0f, 1.72f, -6.4f), new Vector3(6.2f, 2.45f, -3.9f), 42, null),
        ("clue_carving_aisle", new Vector3(0.4f, 1.72f, -1.5f), new Vector3(6.5f, 7.6f, 9.5f), 40, null),
        ("clue_carving_window", new Vector3(-2.9f, 1.72f, 12.6f), new Vector3(5.3f, 4.9f, 12.6f), 40, null),
        ("clue_wrong_statue", new Vector3(-3.1f, 1.72f, 0.4f), new Vector3(-6.3f, 2.5f, 2f), 46, null),
        ("interaction", new Vector3(4.3f, 2.65f, -5.6f), new Vector3(6.2f, 2.4f, -3.9f), 55, null),
        // v2: the matched pair from the gold keeper's plinth, before/after touching the band
        ("band_before", new Vector3(6.0f, 2.9f, -4.6f), new Vector3(6.5f, 5.3f, 9.7f), 50, null),
        ("band_after", new Vector3(6.0f, 2.9f, -4.6f), new Vector3(6.5f, 5.3f, 9.7f), 50, "Touch the gold band"),
        ("grille_open", new Vector3(6.6f, 5.25f, 6.4f), new Vector3(6f, 4.9f, 12.6f), 55, null),
        // v3: statue close-up, then the reliquary before/after from the same eye (the face plate sits at y ~4.4)
        ("statue_closeup", new Vector3(-4.2f, 2.95f, 2.2f), new Vector3(-6.5f, 2.85f, 2f), 38, null),
        ("reveal_before", new Vector3(6.3f, 5.2f, 10.3f), new Vector3(5.7f, 4.4f, 12.6f), 42, null),
        ("payoff", new Vector3(6.6f, 5.25f, 8.6f), new Vector3(5.7f, 4.5f, 12.6f), 42, "Lift the urn lid"),
        ("reveal_after", new Vector3(6.3f, 5.2f, 10.3f), new Vector3(5.7f, 4.4f, 12.6f), 42, null),
        ("payoff_close", new Vector3(6.0f, 5.1f, 11.2f), new Vector3(5.7f, 4.4f, 12.6f), 40, null),
        ("payoff_wide", new Vector3(6.7f, 5.25f, 8.3f), new Vector3(5.8f, 4.6f, 12.6f), 62, null),
    };

    static void CaptureRun()
    {
        Directory.CreateDirectory(Evidence);
        bool background = Application.runInBackground; Application.runInBackground = true;
        var player = Object.FindAnyObjectByType<PlayerController>(); foreach (var r in player.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        var cam = new GameObject("Hall evidence camera").AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false;
        var actions = Object.FindObjectsByType<TempleRoomAction>().ToDictionary(a => a.name);
        int index = 0; double wait = EditorApplication.timeSinceStartup + 2; var log = new System.Text.StringBuilder();
        EditorApplication.update += Tick;
        void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying) { Done("FAIL Play stopped"); return; }
                if (EditorApplication.timeSinceStartup < wait) return;
                if (index == Views.Length) { Done("PASS real Play camera"); return; }
                var v = Views[index];
                if (v.resolve != null && !actions[v.resolve].Resolved) { actions[v.resolve].Interact(); log.AppendLine(v.resolve + " resolved=" + actions[v.resolve].Resolved); wait = EditorApplication.timeSinceStartup + 3.4; return; }
                cam.transform.SetPositionAndRotation(v.eye, Quaternion.LookRotation(v.target - v.eye)); cam.fieldOfView = v.fov;
                var rt = RenderTexture.GetTemporary(1280, 720, 24); var old = RenderTexture.active; var img = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                try { cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; img.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); img.Apply(); File.WriteAllBytes(Evidence + "/" + Prefix + v.name + ".png", img.EncodeToPNG()); }
                finally { cam.targetTexture = null; RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt); Object.Destroy(img); }
                log.AppendLine(v.name + " eye=" + v.eye + " target=" + v.target); index++; wait = EditorApplication.timeSinceStartup + .3;
            }
            catch (Exception e) { Done("FAIL " + e); }
        }
        void Done(string outcome) { EditorApplication.update -= Tick; Application.runInBackground = background; log.AppendLine(outcome); File.WriteAllText(JobDir + "/v01-play-captures-" + Prefix + "txt", log.ToString()); EditorApplication.ExitPlaymode(); }
    }
    public const string Job = "bc218f2025874358868c648f4d51414c";
    const string Folder = "Assets/_Game/Rooms/StudioDrafts/" + Job + "/v01";
    const string Prefab = Folder + "/Studio_Room.prefab";
    const string Generated = Folder + "/Generated";
    const string JobDir = "Library/RoomStudio/" + Job;
    const string Backup = JobDir + "/v01-planbuilt-Studio_Room.prefab.bak";
    public const string Evidence = "Docs/Hub/RoomStories/captures/hall";
    const string Temples = "Assets/_Game/Art/Hub/Kit/SyntyTemples/Prefabs/Props/";
    public static readonly Color LookAmbient = new Color(.17f, .165f, .16f);

    static Transform props;
    static Material stone, scar, stroke, gold, dullBronze, incised, urnStone, faceStone, wood, iron, chips, flame;

    // Statue roots: plinth top y 1.2, west face +x (yaw 90), east face -x (yaw -90).
    static readonly (string key, float x, float z, float yaw, float scale)[] Keepers = {
        ("W -10", -6.5f, -10f, 90f, 1.02f), ("W 2", -6.5f, 2f, 84f, .97f), ("W 8", -6.5f, 8f, 95f, 1.04f),
        ("E -10", 6.5f, -10f, -86f, .99f), ("E -4", 6.5f, -4f, -90f, 1.0f) };
    const string GoldKey = "E -4";

    [MenuItem("Tools/Reliquary/Rooms/Hall of Missing Faces/Polish candidate")]
    public static string Polish()
    {
        if (!File.Exists(Backup)) File.Copy(Prefab, Backup);
        File.Copy(Backup, Prefab, true);
        AssetDatabase.ImportAsset(Prefab, ImportAssetOptions.ForceUpdate);
        if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Folder, "Generated");
        CreateMaterials();
        var root = PrefabUtility.LoadPrefabContents(Prefab);
        var log = new List<string>();
        try
        {
            props = root.transform.Find("Studio Design");
            // Glyph meshes from the plan (Rune_<glyph>.asset), by bay; E 2's ring_branch moves to the gold keeper E -4,
            // E -4's own glyph goes to the toppled keeper of the empty W -4 plinth.
            var glyph = new Dictionary<string, UnityEngine.Mesh>();
            foreach (var k in new[] { "W -10", "W 2", "W 8", "E -10", "E -4", "E 2" })
                glyph[k] = Find("Band mark " + k).GetComponent<MeshFilter>().sharedMesh;
            var gm = new Dictionary<string, UnityEngine.Mesh> {
                ["W -10"] = glyph["W -10"], ["W 2"] = glyph["W 2"], ["W 8"] = glyph["W 8"], ["E -10"] = glyph["E -10"],
                ["E -4"] = glyph["E 2"], ["W -4"] = glyph["E -4"] };
            log.Add("gold glyph " + glyph["E 2"].name);

            foreach (var t in props.GetComponentsInChildren<Transform>(true).ToArray())
            {
                if (!t) continue;
                string n = t.name;
                if (n.StartsWith("Faceless keeper") || n.StartsWith("Erased face scar") || n.StartsWith("Wrist band") ||
                    n.StartsWith("Band mark") || n.StartsWith("Plinth band mark") || n == "Toppled keeper" ||
                    n == "Broken statue feet W -4" || n == "Sunbeam shaft" || n == "Theme Ceiling E bay vault" ||
                    n == "Theme Ceiling roof breach rim" || n == "Breach vines" || n == "Theme Wall balustrade E 2" ||
                    n.StartsWith("Theme Floor alcove stair ") || n == "Keeper's urn" || n == "Urn pedestal" ||
                    n.StartsWith("Urn band mark") || n == "Aisle cool fill" || n == "Aisle warm fill north" ||
                    n.StartsWith("Mason's") || n == "Chipped stone flakes" || n.StartsWith("Alcove window") ||
                    n == "Theme Wall alcove west face low" || n == "Theme Wall alcove west face high" ||
                    n == "Theme Wall alcove west face south pier" || n == "Theme Wall alcove west face north pier")
                    Object.DestroyImmediate(t.gameObject);
            }

            // ---- v2 (Fable #1): the 4.2 m deep bay dividers become 1 m pilasters behind the aisle piers, so the entrance sees the
            // statues/sunbeam/urn and the gold keeper sees the grille. The 1.6 m gaps between plinths are filled at plinth and
            // balustrade height (a continuous terrace per side, no pits to fall into behind the pilasters).
            foreach (var t in props.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Theme Wall E bay divider") || t.name.StartsWith("Theme Wall W bay divider")).ToArray())
            {
                // 1 m (Fable) still hid the whole gold keeper from the socket eye (ray hit divider 1 at x 4.27): 0.3 m backing slab
                // behind the 3.0..3.8 pier clears it (ray passes x 4.1 at z -7.54, outside the -7.3 face)
                var p = t.localPosition; p.x = Mathf.Sign(p.x) * 3.95f; t.localPosition = p;
                var s = t.localScale; s.x = .3f; t.localScale = s;
            }
            foreach (var (sx, z) in new[] { (-1f, -7f), (-1f, -1f), (-1f, 5f), (1f, -7f), (1f, -1f) })
            {
                string side = sx < 0 ? "W" : "E";
                Box("Theme Floor plinth link " + side + " " + z.ToString(System.Globalization.CultureInfo.InvariantCulture), new Vector3(sx * 6.125f, .6f, z), new Vector3(3.65f, 1.2f, 1.6f), null, props);
                Box("Theme Wall balustrade link " + side + " " + z.ToString(System.Globalization.CultureInfo.InvariantCulture), new Vector3(sx * 4.075f, .475f, z), new Vector3(.45f, .95f, 1.6f), null, props);
            }
            log.Add("v2 dividers -> 0.3 m slabs x+-3.8..4.1, 5 plinth links");

            // ---- keepers
            var keeper = SaveMesh(KeeperMesh(0f, 2.55f, true), "Hall_Keeper");
            var stump = SaveMesh(KeeperMesh(0f, .5f, false), "Hall_KeeperStump");
            var fallen = SaveMesh(KeeperMesh(.5f, 2.55f, true), "Hall_KeeperFallen");
            var scarMesh = SaveMesh(ScarMesh(new System.Random(7)), "Hall_FaceScar");
            var cuff = SaveMesh(CuffMesh(), "Hall_WristCuff");
            var hall = Group("Hall keepers", props);
            Transform goldCuff = null;
            int ki = 0;
            foreach (var k in Keepers)
            {
                var s = Statue("Keeper statue " + k.key, keeper, new Vector3(k.x, 1.2f, k.z), Quaternion.Euler(0, k.yaw, 0), k.scale, hall);
                Local(MeshGo("Chiselled face", scarMesh, scar, s, Vector3.zero, Quaternion.identity));
                ChiselStrokes(s, new System.Random(31 + ki), ki % 2 == 0);
                var c = Cuff(s, cuff, gm[k.key], k.key == GoldKey);
                if (k.key == GoldKey) goldCuff = c;
                BalustradeGlyph(k.key, gm[k.key], k.x < 0);
                // the chips lie right under the face they came from (v2 #2)
                Chips(new Vector3(k.x + (k.x < 0 ? .75f : -.75f), 1.2f, k.z), new System.Random(17 + ki), 9, hall, .45f);
                ki++;
            }
            // W -4: the keeper that was pulled down. Stump on the plinth, the rest across the aisle.
            Statue("Keeper stump W -4", stump, new Vector3(-6.5f, 1.2f, -4f), Quaternion.Euler(0, 90, 0), 1f, hall, collider: true);
            var toppled = Statue("Toppled keeper", fallen, Vector3.zero, Quaternion.Euler(0, 64, 90), 1f, hall, collider: false);
            Local(MeshGo("Chiselled face", scarMesh, scar, toppled, Vector3.zero, Quaternion.identity));
            ChiselStrokes(toppled, new System.Random(41), false);
            Cuff(toppled, cuff, gm["W -4"], false);
            var tb = Bounds(toppled.gameObject);
            toppled.position += new Vector3(-1.75f - tb.center.x, -tb.min.y + .02f, -3.6f - tb.center.z);
            var tbc = toppled.gameObject.AddComponent<BoxCollider>(); // local-space box around the lying keeper
            var lb = toppled.GetComponent<MeshFilter>().sharedMesh.bounds; tbc.center = lb.center; tbc.size = lb.size * .9f;
            BalustradeGlyph("W -4", gm["W -4"], true);
            Chips(new Vector3(-1.2f, 0, -5.2f), new System.Random(11), 14, hall);
            log.Add("toppled bounds " + Bounds(toppled.gameObject).min.ToString("F2") + Bounds(toppled.gameObject).max.ToString("F2"));

            // ---- the action moves to the gold cuff (pressable from the balustrade top and the plinth, not the aisle floor)
            var band = Find("Touch the gold band");
            var gp = goldCuff.position; gp.x = Mathf.Max(gp.x, 6.12f);
            band.localPosition = gp;
            log.Add("band action " + gp.ToString("F2") + " flat from aisle edge x3.55 = " + (gp.x - 3.55f).ToString("F2"));

            // ---- sunbeam through a roof breach over bay E -4
            Box("Theme Ceiling E bay vault south", new Vector3(5.9f, 6.4f, -10.3f), new Vector3(4.2f, .4f, 9.4f), null, props);
            Box("Theme Ceiling E bay vault north", new Vector3(5.9f, 6.4f, .55f), new Vector3(4.2f, .4f, 5.9f), null, props);
            Box("Theme Ceiling breach lip west", new Vector3(4.15f, 6.45f, -4f), new Vector3(.7f, .5f, 3.2f), null, props, rot: Quaternion.Euler(0, 0, 9));
            Box("Theme Ceiling breach lip east", new Vector3(7.65f, 6.35f, -4.1f), new Vector3(.7f, .45f, 3.2f), null, props, rot: Quaternion.Euler(0, 0, -7));
            // v2 #6: sky, not a bulb; set back above the breach lips so they frame it
            // (kept under the shell top y 10.3: every mesh counts toward the room footprint; the Synty roots were 5-6 m wide and dropped)
            var sky = MeshGo("Breach daylight", SaveMesh(Quad(new Vector3(5.9f, 10.25f, -4f), new Vector2(3.4f, 2.4f)), "Hall_BreachSky"), Mat("Hall_BreachSky", Shader.Find("Universal Render Pipeline/Unlit"), m => { m.SetColor("_BaseColor", new Color(.72f, .82f, .92f)); m.SetFloat("_Cull", 0); }), props, Vector3.zero, Quaternion.identity);
            AddSpot("Sunbeam floor pool", new Vector3(5.6f, 6f, -4f), new Vector3(5.6f, 1.2f, -4.2f), new Color(1f, .86f, .62f), 8f, 30f, 8f);
            sky.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box("Theme Ceiling breach rim", new Vector3(5.9f, 9.8f, -5.35f), new Vector3(3.2f, .4f, .4f), null, props);
            Box("Theme Ceiling breach rim north", new Vector3(5.9f, 9.8f, -2.65f), new Vector3(3.2f, .4f, .4f), null, props);
            var sun = Find("Sunbeam on the gold band").GetComponent<Light>();
            sun.transform.localPosition = new Vector3(4.7f, 9.6f, -4.7f); // in front of the keeper: a beam from straight above is shadowed by its own hood
            sun.transform.rotation = Quaternion.LookRotation(goldCuff.position + new Vector3(0, -.2f, 0) - sun.transform.position);
            sun.color = new Color(1f, .86f, .62f); sun.intensity = 120f; sun.range = 12f; sun.spotAngle = 24f; sun.innerSpotAngle = 8f; sun.shadows = LightShadows.Soft;
            var shaftMat = ShaftMaterial();
            var shaft = MeshGo("Sunbeam shaft planes", SaveMesh(Shaft3(new Vector3(4.8f, 9.9f, -4.6f), goldCuff.position + new Vector3(.25f, -1.25f, .15f), .45f, .6f), "Hall_SunShaft"), shaftMat, props, Vector3.zero, Quaternion.identity);
            shaft.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            AddLight("Sunlit plinth bounce", new Vector3(5.2f, 1.9f, -4f), new Color(1f, .8f, .55f), 1.2f, 3.2f);
            Fern(new Vector3(7.4f, 1.2f, -5.2f), 20, .8f); Fern(new Vector3(7.5f, 1.2f, -2.9f), 140, .7f);
            Solid(Clutter(Temples + "ST_Prop_Rocks_01.prefab", "Fallen breach stones", new Vector3(4.9f, 1.2f, -5.5f), 30, .45f, false));
            var vine = Clutter(Temples + "ST_Prop_Vine_Wall_01.prefab", "Breach vines", new Vector3(7.7f, 6.1f, -4.2f), -90, .8f, false);

            // ---- E 2 becomes the stair foot: three 0.3 m steps up from the aisle, then 8 steps to the alcove landing
            for (int i = 0; i < 3; i++)
            {
                float x0 = 3.0f + .45f * i;
                Box("Theme Floor E2 step " + i, new Vector3((x0 + 4.3f) / 2, .15f * (i + 1), 2f), new Vector3(4.3f - x0, .3f * (i + 1), 4.2f), null, props, collider: true);
            }
            for (int i = 0; i < 8; i++)
            {
                float z0 = 4.2f + .625f * i, top = 1.5f + .3f * i;
                Box("Theme Floor alcove stair " + i, new Vector3(6.675f, top / 2, z0 + .3125f), new Vector3(2.55f, top, .625f), null, props, collider: true);
            }
            log.Add("landing " + Find("Theme Floor alcove landing").localPosition.ToString("F2"));

            // ---- alcove window rebuilt lower and wider (sill 3.75, head 5.9, z 11.7..13.5) so the urn mark reads from the west aisle
            Box("Theme Wall alcove west face low", new Vector3(3.2f, 1.875f, 12.225f), new Vector3(.4f, 3.75f, 5.45f), null, props, collider: true);
            Box("Theme Wall alcove west face high", new Vector3(3.2f, 7.95f, 12.225f), new Vector3(.4f, 4.1f, 5.45f), null, props, collider: true);
            Box("Theme Wall alcove west face south pier", new Vector3(3.2f, 4.825f, 10.6f), new Vector3(.4f, 2.15f, 2.2f), null, props, collider: true);
            Box("Theme Wall alcove west face north pier", new Vector3(3.2f, 4.825f, 14.225f), new Vector3(.4f, 2.15f, 1.45f), null, props, collider: true);
            for (int i = 0; i < 5; i++) Box("Alcove window bar " + i, new Vector3(3.2f, 4.825f, 11.95f + .38f * i), new Vector3(.1f, 2.15f, .09f), iron, props, collider: true);
            // gilded carving of the same glyph over the grille: the match for the gold band, readable down the aisle
            var plaque = MeshGo("Gilded alcove glyph", glyph["E 2"], gold, props, new Vector3(6.525f, 7.75f, 9.47f), Quaternion.LookRotation(Vector3.back));
            plaque.transform.localScale = Vector3.one * 1.25f;
            AddLight("Gilded glyph glow", new Vector3(6.5f, 6.6f, 8.6f), new Color(1f, .78f, .5f), 2.4f, 3.4f);

            // ---- urn, pedestal, kept face
            var alc = Group("Urn alcove", props);
            var urnPos = new Vector3(5.7f, 3.6f, 12.6f);
            var ped = MeshGo("Urn pedestal", SaveMesh(Lathe(new[] { (.36f, 0f), (.36f, .1f), (.26f, .16f), (.21f, .62f), (.3f, .7f), (.33f, .8f) }, 20, true, true), "Hall_Pedestal"), stone, alc, urnPos, Quaternion.identity);
            ped.AddComponent<MeshCollider>().sharedMesh = ped.GetComponent<MeshFilter>().sharedMesh;
            var urnBase = urnPos + Vector3.up * .8f;
            var urn = MeshGo("Keeper's urn", SaveMesh(Lathe(new[] { (.16f, 0f), (.22f, .05f), (.19f, .12f), (.29f, .3f), (.35f, .5f), (.32f, .68f), (.22f, .82f), (.17f, .88f), (.21f, .93f), (.2f, .95f) }, 24, true, true), "Hall_Urn"), urnStone, alc, urnBase, Quaternion.identity);
            urn.AddComponent<MeshCollider>().sharedMesh = urn.GetComponent<MeshFilter>().sharedMesh;
            MeshGo("Urn gold band", SaveMesh(Torus(.352f, .028f, 32, 8), "Hall_UrnBand"), gold, alc, urnBase + Vector3.up * .5f, Quaternion.identity);
            foreach (var dir in new[] { Vector3.back, Vector3.left })
            {
                var g = MeshGo("Urn band mark " + (dir == Vector3.back ? "grille side" : "window side"), gm[GoldKey], gold, alc,
                    urnBase + Vector3.up * .5f + dir * .37f, Quaternion.LookRotation(dir));
                g.transform.localScale = Vector3.one * .42f;
            }
            var lid = Find("Urn lid");
            lid.GetComponent<MeshFilter>().sharedMesh = SaveMesh(Lathe(new[] { (.23f, 0f), (.23f, .035f), (.19f, .08f), (.11f, .13f), (.05f, .15f), (.065f, .19f), (0f, .21f) }, 24, true, false), "Hall_UrnLid");
            lid.GetComponent<Renderer>().sharedMaterial = urnStone;
            Object.DestroyImmediate(lid.GetComponent<Collider>());
            var lidMotion = Find("Lift the urn lid motion"); lid.SetParent(props, true);
            lidMotion.position = urnBase + Vector3.up * .95f; lid.SetParent(lidMotion, true);
            lid.localScale = Vector3.one; lid.rotation = Quaternion.identity; lid.position = urnBase + Vector3.up * .95f;
            var face = Find("Kept face");
            // v2 #4: the kept face is a keeper's own hooded head (same mesh as the statues, cut at the shoulders) with the
            // carved face still in it, seated IN the urn mouth so the hood rim and face rise just above the lip
            face.GetComponent<MeshFilter>().sharedMesh = SaveMesh(HoodMesh(), "Hall_KeptHood");
            face.GetComponent<Renderer>().sharedMaterial = faceStone;
            Object.DestroyImmediate(face.GetComponent<Collider>());
            face.localScale = Vector3.one * .65f; face.position = urnBase + new Vector3(0, .9f, -.04f); face.rotation = Quaternion.Euler(-15, 180, 0);
            var head = MeshGo("Kept face head", SaveMesh(HeadMesh(), "Hall_KeptFace"), faceStone, face, Vector3.zero, Quaternion.identity).transform;
            head.localPosition = new Vector3(0, .31f, .03f); head.localRotation = Quaternion.identity; head.localScale = Vector3.one;
            // carved features as their own pieces (a displaced ellipsoid alone reads as an egg): calm brow, nose, closed eyes, mouth
            Feature(head, "Kept face brow", new Vector3(0, .048f, .108f), new Vector3(.16f, .026f, .045f), new Vector3(-4, 0, 0), faceStone);
            Feature(head, "Kept face nose", new Vector3(0, -.012f, .122f), new Vector3(.034f, .078f, .05f), new Vector3(14, 0, 0), faceStone);
            Feature(head, "Kept face cheek L", new Vector3(-.05f, -.03f, .098f), new Vector3(.05f, .035f, .03f), new Vector3(0, -25, 0), faceStone);
            Feature(head, "Kept face cheek R", new Vector3(.05f, -.03f, .098f), new Vector3(.05f, .035f, .03f), new Vector3(0, 25, 0), faceStone);
            Feature(head, "Kept face eye L", new Vector3(-.043f, .014f, .121f), new Vector3(.05f, .008f, .012f), new Vector3(0, -18, 8), incised);
            Feature(head, "Kept face eye R", new Vector3(.043f, .014f, .121f), new Vector3(.05f, .008f, .012f), new Vector3(0, 18, -8), incised);
            Feature(head, "Kept face mouth", new Vector3(0, -.072f, .113f), new Vector3(.058f, .009f, .012f), Vector3.zero, incised);
            var faceFade = face.gameObject.AddComponent<IndicatorFade>();
            var fl = new GameObject("Kept face light").AddComponent<Light>(); fl.transform.SetParent(face, false); fl.transform.localPosition = new Vector3(.5f, .7f, .6f);
            fl.type = LightType.Point; fl.color = new Color(1f, .82f, .6f); fl.intensity = 1.6f; fl.range = 1.8f; fl.shadows = LightShadows.None;
            var so = new SerializedObject(faceFade);
            so.FindProperty("duration").floatValue = 3f;
            so.FindProperty("emission").colorValue = new Color(.09f, .065f, .04f);
            so.FindProperty("renderers").arraySize = 2; so.FindProperty("renderers").GetArrayElementAtIndex(0).objectReferenceValue = face.GetComponent<Renderer>();
            so.FindProperty("renderers").GetArrayElementAtIndex(1).objectReferenceValue = head.GetComponent<Renderer>();
            so.FindProperty("lights").arraySize = 1; so.FindProperty("lights").GetArrayElementAtIndex(0).objectReferenceValue = fl;
            so.ApplyModifiedPropertiesWithoutUndo();
            // lid action point and motion pivot follow the new urn top
            var lidAction = Find("Lift the urn lid"); lidAction.position = urnBase + new Vector3(0, .5f, -.65f);
            // the lid comes off and leans against the urn's east shoulder instead of hovering
            var lso2 = new SerializedObject(lidAction.GetComponent<TempleRoomAction>());
            lso2.FindProperty("travel").vector3Value = new Vector3(.44f, -.4f, -.05f); lso2.FindProperty("turn").vector3Value = new Vector3(0, 0, -65f);
            lso2.ApplyModifiedPropertiesWithoutUndo();
            // alcove lamp fades in (2.5 s) when the band is touched; before that a steady votive lets the urn read through the grille
            var lamp = Find("Alcove lamp"); var ll = lamp.GetComponent<Light>();
            lamp.position = new Vector3(6.3f, 5.7f, 11.2f); ll.color = new Color(1f, .78f, .5f); ll.intensity = 1.8f; ll.range = 3.2f; // lights the urn, not the back wall (a bright wall made a 23/255 camera-cut jump) ll.shadows = LightShadows.Soft;
            var lf = lamp.gameObject.AddComponent<IndicatorFade>(); var lso = new SerializedObject(lf);
            lso.FindProperty("lights").arraySize = 1; lso.FindProperty("lights").GetArrayElementAtIndex(0).objectReferenceValue = ll; lso.ApplyModifiedPropertiesWithoutUndo();
            Votive(new Vector3(6.6f, 3.6f, 11.6f), 1.5f, 3f, alc);
            Votive(new Vector3(4.9f, 3.6f, 13.6f), 0f, 0f, alc);

            // ---- grille: bronze bars with spear tips (moved with the bars)
            foreach (var t in props.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Urn grille")))
                t.GetComponent<Renderer>().sharedMaterial = iron;

            // ---- dressing with purpose
            var masons = Group("Masons' tools", props);
            Mallet(new Vector3(-.4f, 0, -5.0f), 25, masons); Chisel(new Vector3(.25f, 0, -5.3f), 70, masons); Chisel(new Vector3(5.2f, 1.2f, -9.4f), 160, masons);
            Mallet(new Vector3(-5.2f, 1.2f, 8.7f), -40, masons);
            Solid(Clutter(Temples + "ST_Prop_Statue_03.prefab", "Broken plinth fragment", new Vector3(-1.9f, 0, -6.9f), 200, .55f, false));
            foreach (var (p, lit) in new[] { (new Vector3(-4.55f, 1.2f, -10.9f), true), (new Vector3(-4.55f, 1.2f, 1.2f), false), (new Vector3(-4.55f, 1.2f, 8.9f), true), (new Vector3(4.55f, 1.2f, -10.8f), false), (new Vector3(4.6f, 1.2f, -4.9f), true) })
                Votive(p, lit ? 1.1f : 0f, 2.6f, props);
            Clutter(Temples + "ST_Prop_Vase_02.prefab", "Offering vase W -10", new Vector3(-7.4f, 1.2f, -11.6f), 30, .8f, false);
            Clutter(Temples + "ST_Prop_Vase_05.prefab", "Offering vase E -10", new Vector3(7.4f, 1.2f, -8.5f), 120, .8f, false);
            Solid(Clutter(Temples + "ST_Prop_Vase_01.prefab", "Fallen offering vase", new Vector3(2.4f, .12f, -9.5f), 0, .7f, false, new Vector3(0, 40, 85)));
            var fernGreen = Lit("Hall_FernGreen", new Color(.22f, .34f, .16f), .15f);
            fernGreen.SetFloat("_Cull", 0);
            foreach (var t in props.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Fern ")))
                foreach (var fr in t.GetComponentsInChildren<Renderer>(true)) fr.sharedMaterials = fr.sharedMaterials.Select(_ => fernGreen).ToArray();

            // ---- light: drop broad fills, warm steady torches, one cool high fill
            foreach (var l in props.GetComponentsInChildren<Light>(true).Where(l => l.name.Contains("pier light")))
            { l.color = new Color(1f, .68f, .42f); l.intensity = 1.3f; l.range = 4.5f; l.shadows = LightShadows.None; }
            // v2 #5: a cooler hall so the sunlit gold is the one warm-gold pool
            // (Fable's 3.2/3.0 at 8.8 m height measured ~0.06 at the floor (1/d^2): the hall only went darker, so x4)
            AddLight("Aisle high cool fill", new Vector3(0, 8.8f, -4), new Color(.55f, .66f, .9f), 13f, 16f);
            AddLight("Aisle high cool fill north", new Vector3(0, 8.8f, 8), new Color(.55f, .66f, .9f), 12f, 14f);
            AddLight("Aisle high cool fill entrance", new Vector3(0, 8.8f, -11), new Color(.55f, .66f, .9f), 12f, 14f);
            // decorative wall props carry no colliders (they can hang in open bays and stop the controller)
            foreach (var t in props.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("torch") || t.name.StartsWith("Fern")))
                foreach (var c in t.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in props.GetComponentsInChildren<Renderer>(true)) ConvertMaterials(r);
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) if (c.CompareTag("Climbable")) c.gameObject.tag = "Untagged";

            var theme = RoomStudioTools.ThemeForLevel(1);
            if (theme) theme.Apply(root);
            PrefabUtility.SaveAsPrefabAsset(root, Prefab, out bool ok);
            if (!ok) return "FAIL prefab save";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        var msg = "OK Hall polish\n" + string.Join("\n", log);
        File.WriteAllText(JobDir + "/v01-polish.txt", msg);
        return msg;
    }

    // ------------------------------------------------------------------ pieces

    static Transform Statue(string name, UnityEngine.Mesh mesh, Vector3 pos, Quaternion rot, float scale, Transform parent, bool collider = true)
    {
        var g = MeshGo(name, mesh, stone, parent, pos, rot);
        g.transform.localScale = Vector3.one * scale;
        if (collider)
        {
            var b = mesh.bounds; var bc = g.AddComponent<BoxCollider>();
            bc.center = b.center; bc.size = new Vector3(b.size.x * .85f, b.size.y, b.size.z * .8f);
        }
        return g.transform;
    }

    // Right forearm wrist (statue-local): the cuff sits around it with its glyph facing out and slightly up.
    static readonly Vector3 ElbowR = new Vector3(.30f, 1.17f, .10f), WristR = new Vector3(.09f, 1.29f, .34f);
    static Transform Cuff(Transform statue, UnityEngine.Mesh cuff, UnityEngine.Mesh glyphMesh, bool isGold) => Cuff(statue, cuff, glyphMesh, isGold, ElbowR, WristR, new Vector3(0f, .35f, 1f), 1f);
    static Transform Cuff(Transform statue, UnityEngine.Mesh cuff, UnityEngine.Mesh glyphMesh, bool isGold, Vector3 elbow, Vector3 wrist, Vector3 facing, float size)
    {
        var dir = (wrist - elbow).normalized;
        var at = Vector3.Lerp(elbow, wrist, .78f);
        var c = MeshGo(isGold ? "Gold wrist band" : "Wrist band", cuff, isGold ? gold : dullBronze, statue, Vector3.zero, Quaternion.identity);
        c.transform.localPosition = at; c.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir); c.transform.localScale = Vector3.one * size;
        // v2 #3: glyph faces the statue's front (down the aisle), bigger; the gold cuff gets a dark inlay plate with a gold glyph
        var outward = Vector3.ProjectOnPlane(facing, dir).normalized;
        var gl = MeshGo("Band glyph", glyphMesh, isGold ? gold : incised, statue, Vector3.zero, Quaternion.identity);
        gl.transform.localPosition = at + outward * .115f * size; gl.transform.localRotation = Quaternion.LookRotation(outward, dir);
        gl.transform.localScale = Vector3.one * .2f * size;
        if (isGold)
        {
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(plate.GetComponent<Collider>()); plate.name = "Band inlay plate";
            plate.transform.SetParent(statue, false); plate.transform.localPosition = at + outward * .104f * size; plate.transform.localRotation = Quaternion.LookRotation(outward, dir);
            plate.transform.localScale = new Vector3(.16f, .16f, .005f) * size; plate.GetComponent<Renderer>().sharedMaterial = dullBronze;
        }
        return c.transform;
    }

    static void BalustradeGlyph(string key, UnityEngine.Mesh glyphMesh, bool west)
    {
        float z = float.Parse(key.Substring(2), System.Globalization.CultureInfo.InvariantCulture);
        var n = west ? Vector3.right : Vector3.left;
        var g = MeshGo("Balustrade glyph " + key, glyphMesh, key == GoldKey ? gold : incised, props, new Vector3(west ? -3.84f : 3.84f, .72f, z), Quaternion.LookRotation(n));
        g.transform.localScale = Vector3.one * .4f;
    }

    // v2 #2: thin chisel strokes inside the face dish (+-35 deg from vertical) and, on some keepers, a stub of the old brow
    static void ChiselStrokes(Transform statue, System.Random rng, bool browStub)
    {
        int n = 8 + rng.Next(0, 3);
        for (int i = 0; i < n; i++)
        {
            float x = ((float)rng.NextDouble() - .5f) * .15f, y = 2.06f + ((float)rng.NextDouble() - .5f) * .2f, a = ((float)rng.NextDouble() * 2 - 1) * 35f;
            float rn = Mathf.Sqrt(x * x / (.13f * .13f) + (y - 2.06f) * (y - 2.06f) / (.165f * .165f));
            Feature(statue, "Chisel stroke", new Vector3(x, y, .111f + .026f * rn), new Vector3(.012f, .085f, .01f), new Vector3(0, 0, a), stroke);
        }
        if (browStub) Feature(statue, "Old brow stub", new Vector3(((float)rng.NextDouble() - .5f) * .06f, 2.19f, .14f), new Vector3(.07f, .025f, .03f), new Vector3(0, 0, ((float)rng.NextDouble() - .5f) * 16f), stone);
    }

    static void Chips(Vector3 c, System.Random rng, int n, Transform parent, float spread = 1.1f)
    {
        var g = Group("Face chips", parent);
        for (int i = 0; i < n; i++)
        {
            float s = .04f + (float)rng.NextDouble() * .07f;
            var p = c + new Vector3((float)rng.NextDouble() - .5f, 0, (float)rng.NextDouble() - .5f) * spread;
            Box("Chip", p + Vector3.up * s * .3f, new Vector3(s, s * .5f, s * .8f), chips, g, rot: Quaternion.Euler(rng.Next(0, 40), rng.Next(0, 360), rng.Next(0, 40)), collider: false);
        }
    }

    static void Mallet(Vector3 p, float yaw, Transform parent)
    {
        var g = Group("Mason's mallet", parent); g.localPosition = p; g.localRotation = Quaternion.Euler(0, yaw, 0);
        Box("Mallet head", new Vector3(0, .09f, 0), new Vector3(.16f, .16f, .26f), wood, g, local: true);
        Box("Mallet haft", new Vector3(.28f, .035f, 0), new Vector3(.42f, .045f, .045f), wood, g, local: true);
    }

    static void Chisel(Vector3 p, float yaw, Transform parent)
    {
        var g = Group("Mason's chisel", parent); g.localPosition = p; g.localRotation = Quaternion.Euler(0, yaw, 0);
        Box("Chisel blade", new Vector3(0, .015f, 0), new Vector3(.24f, .022f, .03f), iron, g, local: true);
        Box("Chisel grip", new Vector3(-.17f, .02f, 0), new Vector3(.12f, .035f, .035f), wood, g, local: true);
    }

    static void Votive(Vector3 p, float intensity, float range, Transform parent)
    {
        var g = Group("Votive", parent); g.localPosition = p;
        var a = AssetDatabase.LoadAssetAtPath<GameObject>(Temples + "ST_Prop_Candles_01.prefab");
        if (a) { var c = (GameObject)PrefabUtility.InstantiatePrefab(a, g); c.transform.localPosition = Vector3.zero; c.transform.localScale = Vector3.one * .6f; foreach (var col in c.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col); }
        if (intensity <= 0) return;
        var b = a ? Bounds(g.gameObject) : new Bounds(p + Vector3.up * .2f, Vector3.one * .2f);
        var f = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(f.GetComponent<Collider>());
        f.name = "Votive flame"; f.transform.SetParent(g, false); f.transform.position = new Vector3(b.center.x, b.max.y + .03f, b.center.z);
        f.transform.localScale = new Vector3(.035f, .06f, .035f); f.GetComponent<Renderer>().sharedMaterial = flame; f.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var l = new GameObject("Votive light").AddComponent<Light>(); l.transform.SetParent(g, false); l.transform.position = f.transform.position + Vector3.up * .12f;
        l.type = LightType.Point; l.color = new Color(1f, .66f, .34f); l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
    }

    static void Fern(Vector3 p, float yaw, float s)
    {
        { var src = props.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Fern ")); if (src) { var c = Object.Instantiate(src.gameObject, props); c.name = "Fern breach"; c.transform.localPosition = p; c.transform.localRotation = Quaternion.Euler(0, yaw, 0); c.transform.localScale = Vector3.one * s; } }
    }

    // ------------------------------------------------------------------ meshes

    class MB
    {
        public readonly List<Vector3> v = new(); public readonly List<int> t = new();
        public void Loft(List<Vector3[]> rings, bool capStart, bool capEnd)
        {
            int n = rings[0].Length, s = v.Count;
            foreach (var r in rings) v.AddRange(r);
            for (int i = 0; i + 1 < rings.Count; i++)
                for (int j = 0; j < n; j++)
                {
                    int a = s + i * n + j, a1 = s + i * n + (j + 1) % n, b = a + n, b1 = a1 + n;
                    t.AddRange(new[] { a, a1, b, a1, b1, b });
                }
            if (capStart) { var c = Centre(rings[0]); int ci = v.Count; v.Add(c); for (int j = 0; j < n; j++) t.AddRange(new[] { s + j, ci, s + (j + 1) % n }); }
            if (capEnd) { int e = s + (rings.Count - 1) * n; var c = Centre(rings[^1]); int ci = v.Count; v.Add(c); for (int j = 0; j < n; j++) t.AddRange(new[] { e + j, e + (j + 1) % n, ci }); }
        }
        static Vector3 Centre(Vector3[] r) { var c = Vector3.zero; foreach (var p in r) c += p; return c / r.Length; }
        public UnityEngine.Mesh Build(string name)
        {
            var m = new UnityEngine.Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
    }

    // ring around an axis: right-handed basis (X, axis, Z) like (x, up, z); theta 0 = +Z (front)
    static Vector3[] Ring(Vector3 c, Vector3 axis, float rx, float rz, int n, Func<float, float> mod = null)
    {
        axis.Normalize();
        var X = Vector3.Cross(axis, Vector3.forward); if (X.sqrMagnitude < 1e-4f) X = Vector3.right; X.Normalize();
        if (Vector3.Dot(X, Vector3.right) < 0 && Mathf.Abs(axis.y) > .9f) X = -X;
        var Z = Vector3.Cross(X, axis).normalized;
        var r = new Vector3[n];
        for (int j = 0; j < n; j++)
        {
            float th = j * Mathf.PI * 2 / n, k = mod?.Invoke(th) ?? 1f;
            r[j] = c + X * (Mathf.Sin(th) * rx * k) + Z * (Mathf.Cos(th) * rz * k);
        }
        return r;
    }

    const float FaceCut = .10f; // v2: face cut back deeper (was .13) so the scar dish sits recessed under the hood rim
    static UnityEngine.Mesh KeeperMesh(float y0, float y1, bool head)
    {
        var mb = new MB(); const int N = 28;
        // robe profile (y, rx, rz, zoff)
        var prof = new[] { (0f, .47f, .41f, 0f), (.08f, .48f, .42f, 0f), (.5f, .41f, .34f, .01f), (1.0f, .35f, .28f, .02f), (1.4f, .37f, .26f, .0f),
            (1.6f, .41f, .25f, -.02f), (1.72f, .32f, .22f, -.03f), (1.8f, .15f, .14f, -.02f) };
        (float rx, float rz, float zo) At(float y)
        {
            for (int i = 0; i + 1 < prof.Length; i++)
                if (y <= prof[i + 1].Item1) { float t = Mathf.InverseLerp(prof[i].Item1, prof[i + 1].Item1, y); return (Mathf.Lerp(prof[i].Item2, prof[i + 1].Item2, t), Mathf.Lerp(prof[i].Item3, prof[i + 1].Item3, t), Mathf.Lerp(prof[i].Item4, prof[i + 1].Item4, t)); }
            var l = prof[^1]; return (l.Item2, l.Item3, l.Item4);
        }
        float top = Mathf.Min(y1, 1.8f);
        var rings = new List<Vector3[]>();
        var ys = new List<float> { y0 };
        foreach (var p in prof) if (p.Item1 > y0 + .01f && p.Item1 < top - .01f) ys.Add(p.Item1);
        for (float y = y0 + .2f; y < top - .05f; y += .2f) if (!ys.Any(q => Mathf.Abs(q - y) < .06f)) ys.Add(y);
        ys.Add(top); ys.Sort();
        var rng = new System.Random(3);
        foreach (var y in ys)
        {
            var (rx, rz, zo) = At(y);
            float fold = .05f * Mathf.Clamp01(1 - y / 1.45f);
            var ring = Ring(new Vector3(0, y, zo), Vector3.up, rx, rz, N, th => 1 + fold * Mathf.Cos(7 * th) + .015f * Mathf.Cos(3 * th + 1));
            if (!head && Mathf.Abs(y - top) < .001f) for (int j = 0; j < N; j++) ring[j].y += (float)rng.NextDouble() * .12f - .04f; // broken top
            rings.Add(ring);
        }
        mb.Loft(rings, true, !head || y1 < 1.8f);
        if (!head) return mb.Build("Hall_KeeperStump");
        // hood and head, face chiselled flat at z = .13
        var hood = new[] { (1.76f, .2f, .2f), (1.86f, .245f, .245f), (2.0f, .255f, .265f), (2.16f, .245f, .255f), (2.32f, .205f, .215f), (2.44f, .14f, .155f), (2.52f, .06f, .07f) };
        var hr = new List<Vector3[]>();
        foreach (var (y, rx, rz) in hood)
        {
            var ring = Ring(new Vector3(0, y, -.03f + (y - 1.76f) * .04f), Vector3.up, rx, rz, N);
            if (y > 1.84f && y < 2.3f) for (int j = 0; j < N; j++) if (ring[j].z > FaceCut) ring[j].z = FaceCut + (float)rng.NextDouble() * .008f;
            hr.Add(ring);
        }
        mb.Loft(hr, false, true);
        // hood rim around the face opening
        var rim = new List<Vector3[]>();
        for (int i = 0; i <= 14; i++)
        {
            float a = Mathf.Lerp(-110, 110, i / 14f) * Mathf.Deg2Rad;
            var c = new Vector3(Mathf.Sin(a) * .2f, 2.05f + Mathf.Cos(a) * .25f, .125f);
            var tangent = new Vector3(Mathf.Cos(a) * .2f, -Mathf.Sin(a) * .25f, 0);
            rim.Add(Ring(c, tangent, .035f, .035f, 6));
        }
        mb.Loft(rim, true, true);
        // sleeves and forearms folded in front, hands clasped
        foreach (float sx in new[] { 1f, -1f })
        {
            var sh = new Vector3(.38f * sx, 1.58f, -.01f); var el = new Vector3(ElbowR.x * sx, ElbowR.y, ElbowR.z); var wr = new Vector3(WristR.x * sx, WristR.y, WristR.z);
            var sleeve = new List<Vector3[]> { Ring(sh, el - sh, .1f, .1f, 10), Ring(Vector3.Lerp(sh, el, .5f), el - sh, .11f, .11f, 10), Ring(el, wr - sh, .13f, .13f, 10),
                Ring(Vector3.Lerp(el, wr, .45f), wr - el, .125f, .125f, 10), Ring(Vector3.Lerp(el, wr, .62f), wr - el, .118f, .118f, 10) };
            mb.Loft(sleeve, true, true);
            var fore = new List<Vector3[]> { Ring(Vector3.Lerp(el, wr, .55f), wr - el, .07f, .07f, 8), Ring(wr, wr - el, .062f, .062f, 8), Ring(wr + (wr - el).normalized * .08f, wr - el, .055f, .05f, 8) };
            mb.Loft(fore, true, true);
        }
        var hands = new List<Vector3[]> { Ring(new Vector3(-.09f, 1.3f, .38f), Vector3.right, .07f, .075f, 8), Ring(new Vector3(0, 1.31f, .4f), Vector3.right, .085f, .085f, 8), Ring(new Vector3(.09f, 1.3f, .38f), Vector3.right, .07f, .075f, 8) };
        mb.Loft(hands, true, true);
        var m = mb.Build("Hall_Keeper");
        if (y0 > 0) { var v = m.vertices; for (int i = 0; i < v.Length; i++) if (v[i].y < y0 + .02f) v[i].y += (float)rng.NextDouble() * .1f - .03f; m.vertices = v; m.RecalculateNormals(); m.RecalculateBounds(); }
        return m;
    }

    // v2 #2: fresh chisel scar = a dish RECESSED into the face (centre z .105 behind a broken rim at ~.14; the hood face is cut
    // back to z .10 in KeeperMesh), with a jagged 9-point outline
    static UnityEngine.Mesh ScarMesh(System.Random rng)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        var c = new Vector3(0, 2.06f, .109f); v.Add(c);
        const int n = 9;
        for (int ring = 1; ring <= 2; ring++)
        {
            float k = ring == 1 ? .55f : 1f;
            for (int j = 0; j < n; j++)
            {
                float a = (j + (float)rng.NextDouble() * .4f) * Mathf.PI * 2 / n, jit = 1 + ((float)rng.NextDouble() - .5f) * (ring == 1 ? .25f : .45f);
                v.Add(new Vector3(Mathf.Cos(a) * .13f * k * jit, 2.06f + Mathf.Sin(a) * .165f * k * jit, ring == 1 ? .116f + (float)rng.NextDouble() * .006f : .136f + (float)rng.NextDouble() * .01f));
            }
        }
        for (int j = 0; j < n; j++) t.AddRange(new[] { 0, 1 + j, 1 + (j + 1) % n });
        for (int j = 0; j < n; j++) { int a = 1 + j, a1 = 1 + (j + 1) % n, b = a + n, b1 = a1 + n; t.AddRange(new[] { a, b, b1, a, b1, a1 }); }
        var m = new UnityEngine.Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static UnityEngine.Mesh CuffMesh()
    {
        var mb = new MB();
        var outer = new List<Vector3[]>();
        foreach (var (y, r) in new[] { (-.06f, .078f), (-.052f, .092f), (-.03f, .096f), (.03f, .096f), (.052f, .092f), (.06f, .078f) })
            outer.Add(Ring(new Vector3(0, y, 0), Vector3.up, r, r, 20));
        mb.Loft(outer, false, false);
        return mb.Build("Hall_WristCuff");
    }

    static UnityEngine.Mesh Lathe((float r, float y)[] prof, int n, bool capBottom, bool capTop)
    {
        var mb = new MB();
        mb.Loft(prof.Select(p => Ring(new Vector3(0, p.y, 0), Vector3.up, Mathf.Max(p.r, .001f), Mathf.Max(p.r, .001f), n)).ToList(), capBottom, capTop);
        return mb.Build("lathe");
    }

    static UnityEngine.Mesh Torus(float R, float r, int seg, int sides)
    {
        var mb = new MB(); var rings = new List<Vector3[]>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2 / seg; var c = new Vector3(Mathf.Sin(a) * R, 0, Mathf.Cos(a) * R);
            rings.Add(Ring(c, new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)), r, r, sides));
        }
        mb.Loft(rings, false, false); return mb.Build("torus");
    }

    // the one face that was kept: a small carved head (displaced ellipsoid), facing +z
    static UnityEngine.Mesh HeadMesh()
    {
        const int la = 28, lo = 36;
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= la; i++)
            for (int j = 0; j < lo; j++)
            {
                float th = Mathf.PI * i / la, ph = 2 * Mathf.PI * j / lo;
                var p = new Vector3(Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Cos(ph));
                float x = p.x, y = p.y, front = Mathf.Max(0, p.z);
                float d = 0;
                d += .3f * Mathf.Exp(-(x * x) / .012f) * Mathf.Exp(-((y + .05f) * (y + .05f)) / .04f) * front;          // nose ridge
                d += .12f * Mathf.Exp(-((y - .22f) * (y - .22f)) / .006f) * Mathf.Exp(-(x * x) / .15f) * front;              // brow
                d -= .16f * (Mathf.Exp(-((x - .32f) * (x - .32f) + (y - .1f) * (y - .1f)) / .014f) + Mathf.Exp(-((x + .32f) * (x + .32f) + (y - .1f) * (y - .1f)) / .014f)) * front; // eyes
                d += .08f * Mathf.Exp(-((y + .4f) * (y + .4f)) / .004f) * Mathf.Exp(-(x * x) / .04f) * front;             // lips
                d -= .06f * Mathf.Exp(-((y + .47f) * (y + .47f)) / .0015f) * Mathf.Exp(-(x * x) / .03f) * front;
                d += .05f * Mathf.Exp(-((y + .62f) * (y + .62f)) / .01f) * Mathf.Exp(-(x * x) / .05f) * front;              // chin
                var q = p * (1 + d);
                v.Add(new Vector3(q.x * .105f, q.y * .145f, q.z * .12f));
            }
        for (int i = 0; i < la; i++)
            for (int j = 0; j < lo; j++)
            {
                int a = i * lo + j, a1 = i * lo + (j + 1) % lo, b = a + lo, b1 = a1 + lo;
                t.AddRange(new[] { a, b, a1, a1, b, b1 });
            }
        var m = new UnityEngine.Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    // the keeper's hood and head only (triangles fully above y 1.75), shifted so the hood foot is at y 0
    static UnityEngine.Mesh HoodMesh()
    {
        var src = KeeperMesh(0f, 2.55f, true); var sv = src.vertices; var st = src.triangles;
        var map = new Dictionary<int, int>(); var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < st.Length; i += 3)
        {
            if (sv[st[i]].y <= 1.75f || sv[st[i + 1]].y <= 1.75f || sv[st[i + 2]].y <= 1.75f) continue;
            for (int k = 0; k < 3; k++)
            {
                int o = st[i + k];
                if (!map.TryGetValue(o, out int ni)) { ni = v.Count; map[o] = ni; v.Add(sv[o] - new Vector3(0, 1.75f, 0)); }
                t.Add(ni);
            }
        }
        var m = new UnityEngine.Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static UnityEngine.Mesh Quad(Vector3 c, Vector2 size)
    {
        var m = new UnityEngine.Mesh();
        float x = size.x / 2, z = size.y / 2;
        m.SetVertices(new[] { c + new Vector3(-x, 0, -z), c + new Vector3(x, 0, -z), c + new Vector3(x, 0, z), c + new Vector3(-x, 0, z) });
        m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m; // faces down
    }

    // three planes 60 degrees apart (LWO pattern), alpha fades at both ends and at the edges
    static UnityEngine.Mesh Shaft3(Vector3 from, Vector3 to, float w0, float w1)
    {
        var v = new List<Vector3>(); var c = new List<Color>(); var tr = new List<int>();
        var axis = (to - from).normalized; float[] us = { -1, -.45f, 0, .45f, 1 }, ua = { 0, .8f, .55f, .8f, 0 }, ts = { 0, .3f, .7f, 1 }, ta = { 0, .85f, .9f, .1f };
        for (int k = 0; k < 3; k++)
        {
            var side = Quaternion.AngleAxis(k * 60f, axis) * Vector3.Cross(axis, Vector3.forward).normalized; int s = v.Count;
            for (int i = 0; i < ts.Length; i++) for (int j = 0; j < us.Length; j++) { v.Add(Vector3.Lerp(from, to, ts[i]) + side * us[j] * Mathf.Lerp(w0, w1, ts[i])); c.Add(new Color(1, 1, 1, ua[j] * ta[i])); }
            for (int r = 0; r < ts.Length - 1; r++) for (int j = 0; j < us.Length - 1; j++) { int a = s + r * us.Length + j, b = a + 1, d = a + us.Length, e = d + 1; tr.AddRange(new[] { a, b, d, b, e, d, a, d, b, b, d, e }); }
        }
        var m = new UnityEngine.Mesh(); m.SetVertices(v); m.SetColors(c); m.SetTriangles(tr, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    // ------------------------------------------------------------------ assets / helpers

    static UnityEngine.Mesh SaveMesh(UnityEngine.Mesh m, string name)
    {
        string path = Generated + "/" + name + ".asset";
        var e = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (!e) { m.name = name; AssetDatabase.CreateAsset(m, path); return m; }
        e.Clear(); e.indexFormat = m.indexFormat; e.SetVertices(m.vertices); e.SetColors(m.colors); e.SetTriangles(m.triangles, 0); e.SetNormals(m.normals);
        e.RecalculateBounds(); EditorUtility.SetDirty(e); return e;
    }

    static Material Mat(string name, Shader shader, Action<Material> setup)
    {
        string path = Generated + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else if (m.shader != shader) m.shader = shader;
        setup(m); EditorUtility.SetDirty(m); return m;
    }

    static Material Lit(string name, Color c, float smooth, float metal = 0, Color? emission = null)
        => Mat(name, Shader.Find("Universal Render Pipeline/Lit"), m =>
        {
            m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
        });

    static void CreateMaterials()
    {
        stone = Lit("Hall_KeeperStone", new Color(.47f, .43f, .38f), .12f);
        scar = Lit("Hall_FreshChisel", new Color(.78f, .70f, .58f), .05f);
        stroke = Lit("Hall_ChiselStroke", new Color(.42f, .36f, .29f), .05f); // mid-dark: black strokes read as eyes at aisle distance
        gold = Lit("Hall_Gold", new Color(1f, .74f, .26f), .55f, .65f, new Color(.2f, .12f, .02f));
        dullBronze = Lit("Hall_DullBronze", new Color(.24f, .21f, .17f), .3f, .35f);
        incised = Lit("Hall_IncisedGlyph", new Color(.07f, .06f, .05f), .1f);
        urnStone = Lit("Hall_UrnStone", new Color(.3f, .26f, .23f), .25f);
        faceStone = Lit("Hall_KeptFaceStone", new Color(.55f, .53f, .49f), .2f, 0, Color.black);
        wood = Lit("Hall_MalletWood", new Color(.36f, .24f, .14f), .2f);
        iron = Lit("Hall_GrilleBronze", new Color(.28f, .22f, .15f), .35f, .55f);
        chips = Lit("Hall_StoneChips", new Color(.8f, .73f, .6f), .05f);
        flame = Mat("Hall_Flame", Shader.Find("Universal Render Pipeline/Unlit"), m => m.SetColor("_BaseColor", new Color(1f, .72f, .35f)));
    }

    static Material ShaftMaterial() => Mat("Hall_Shaft", Shader.Find("Universal Render Pipeline/Particles/Unlit"), m =>
    {
        m.SetColor("_BaseColor", new Color(1f, .86f, .6f, .08f)); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_CameraFadingEnabled", 1); m.SetFloat("_CameraNearFadeDistance", .4f); m.SetFloat("_CameraFarFadeDistance", 2.2f);
        m.SetVector("_CameraFadeParams", new Vector4(.4f, 1f / (2.2f - .4f), 0, 0)); m.EnableKeyword("_FADING_ON");
    });

    static void ConvertMaterials(Renderer r)
    {
        r.sharedMaterials = r.sharedMaterials.Select(m =>
        {
            if (!m || !m.shader.name.Contains("S_Main")) return m;
            return Mat("Converted_" + m.name, Shader.Find("Universal Render Pipeline/Lit"), n =>
            {
                if (m.HasProperty("_BaseTexture")) n.SetTexture("_BaseMap", m.GetTexture("_BaseTexture"));
                n.color = Color.white; n.SetFloat("_Smoothness", .3f); n.SetFloat("_EnvironmentReflections", 0); n.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            });
        }).ToArray();
    }

    static void Feature(Transform parent, string name, Vector3 p, Vector3 size, Vector3 euler, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(g.GetComponent<Collider>()); g.name = name;
        g.transform.SetParent(parent, false); g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(euler); g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
    }

    // aisle and plinth props a player expects to bump into: one box around the renderers (world-aligned, in the prop's local space)
    static void Solid(GameObject g)
    {
        if (!g) return;
        var b = Bounds(g); var bc = g.AddComponent<BoxCollider>();
        bc.center = g.transform.InverseTransformPoint(b.center);
        var ls = g.transform.lossyScale; var size = g.transform.InverseTransformVector(b.size);
        bc.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * .85f;
    }

    static void Local(GameObject g) { g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; g.transform.localScale = Vector3.one; }

    static Transform Find(string name) => props.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name)
        ?? throw new InvalidOperationException("Hall polish: missing piece " + name);

    static Transform Group(string name, Transform parent)
    {
        var g = new GameObject(name); g.transform.SetParent(parent, false); return g.transform;
    }

    static GameObject MeshGo(string name, UnityEngine.Mesh mesh, Material m, Transform parent, Vector3 worldPos, Quaternion worldRot)
    {
        var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(worldPos, worldRot);
        g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m; return g;
    }

    // Box with null material = theme picks it by name (Theme Wall/Floor/Ceiling prefix).
    static GameObject Box(string name, Vector3 pos, Vector3 size, Material m, Transform parent, bool collider = true, bool local = false, Quaternion? rot = null)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; g.transform.SetParent(parent, false);
        if (local) { g.transform.localPosition = pos; g.transform.localRotation = rot ?? Quaternion.identity; }
        else g.transform.SetPositionAndRotation(pos, rot ?? Quaternion.identity);
        g.transform.localScale = size;
        if (m) g.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }

    static GameObject Clutter(string path, string name, Vector3 pos, float yaw, float scale, bool collider, Vector3? euler = null)
    {
        var a = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (!a) { Debug.LogWarning("Hall polish: missing " + path); return null; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(a, props); g.name = name;
        g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(euler ?? new Vector3(0, yaw, 0)); g.transform.localScale = Vector3.one * scale;
        if (!collider) foreach (var c in g.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        return g;
    }

    static void AddSpot(string name, Vector3 p, Vector3 target, Color c, float intensity, float angle, float range)
    {
        var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(props, false); l.transform.localPosition = p;
        l.transform.rotation = Quaternion.LookRotation(target - p);
        l.type = LightType.Spot; l.color = c; l.intensity = intensity; l.spotAngle = angle; l.innerSpotAngle = angle * .5f; l.range = range; l.shadows = LightShadows.None;
    }

    static void AddLight(string name, Vector3 p, Color c, float intensity, float range)
    {
        var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(props, false); l.transform.localPosition = p;
        l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
    }

    static Bounds Bounds(GameObject g)
    {
        var rr = g.GetComponentsInChildren<Renderer>(true); var b = rr[0].bounds; foreach (var r in rr.Skip(1)) b.Encapsulate(r.bounds); return b;
    }
}
