using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Shirel.EchoRealms.Autumn;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shirel.EchoRealms.Guardian
{
    /// Post-build pass on a built Guardian candidate (run after every Studio `build`, before `validate`). Idempotent.
    /// 1. Sky bowl (smooth, watertight, inset in the shell), player fill. 2. The machine: gate slab, counterweights + ropes,
    /// lever arms + GuardianLeverControl, the niche shutter + cache crystal + niche light, the reward hook (GuardianLevers).
    /// 3. Water: the waterfall ribbon, the header trough (always full), the spill, basin and channel fills (rise on solve),
    /// GuardianFlow scrolling. 4. Light shafts (additive, camera-faded). 5. Light isolation: every room renderer on Light
    /// Layer 4, no shadows; room lights Default + L4, inside the footprint.
    public static partial class SleepingGuardianBuilder
    {
        const string PuzzleMeshes = Meshes + "/Puzzle";

        public static string PostBuild(string version)
        {
            string prefabPath = Folder(version) + "/Studio_Room.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var log = new StringBuilder($"post-build {version}: ");
            try
            {
                log.Append(BuildSkyBowl(root));
                log.Append(BuildAtmosphere(root));
                log.Append(BuildPuzzle(root));
                log.Append(BuildShafts(root));
                log.Append(BuildKeyLight(root));
                log.Append(LeverColliders(root));
                // Studio re-skins any piece whose MESH name contains "Floor" with the theme's Floor material: put the atlas back
                var atlasMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Environment/EchoRealms/SleepingGuardian/Materials/GuardianAtlas.mat");
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh && f.sharedMesh.name == "Gd_BasinFloor"))
                {
                    var mr = mf.GetComponent<MeshRenderer>(); mr.sharedMaterials = Enumerable.Repeat(atlasMat, mr.sharedMaterials.Length).ToArray();
                    log.Append("; paving re-skinned to atlas");
                }
                // the free-standing ridge: a hidden core box inside the rock (its tapered east end let orbit cameras slip into the mesh)
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh && f.sharedMesh.name == "Gd_CliffRidge"))
                {
                    var old = mf.GetComponents<BoxCollider>(); foreach (var o in old) Object.DestroyImmediate(o);
                    var b = mf.sharedMesh.bounds; var core = mf.gameObject.AddComponent<BoxCollider>();
                    core.center = new Vector3(b.center.x, b.center.y, -1.94f); core.size = new Vector3(b.size.x - 1.2f, b.size.y * .9f, .1f);   // z -1.99..-1.89: between the leaned front (>= -1.85) and the back (<= -2)
                    var tip = mf.gameObject.AddComponent<BoxCollider>();   // the thin east tip: orbit cameras slid into its crevices
                    tip.center = new Vector3(b.max.x - 1.4f, b.center.y, b.center.z); tip.size = new Vector3(2.6f, b.size.y * .9f, b.size.z * .6f);
                    log.Append("; ridge core box " + core.size);
                }

                int room = 0;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    r.renderingLayerMask = RoomLayer;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    room++;
                }
                log.Append($"; {room} renderers on Light Layer 4; ");
                var lights = root.GetComponentsInChildren<Light>(true);
                var clamps = new StringBuilder();
                foreach (var l in lights)
                {
                    if (l.GetComponent<AutumnPlayerFill>()) continue;
                    l.shadows = LightShadows.None;
                    l.renderingLayerMask = (int)(1u | RoomLayer);
                    var p = root.transform.InverseTransformPoint(l.transform.position);
                    float limit = new[] { p.x + HalfW, HalfW - p.x, p.z + HalfD, HalfD - p.z, p.y + 3f, RoomH + .3f - p.y }.Min() - .1f;
                    if (l.range > limit) { clamps.Append($" {l.name} {l.range:0.##}->{limit:0.##}"); l.range = limit; }
                }
                log.Append($"{lights.Length} lights (shadows off, mask Default+L4); clamped:{(clamps.Length == 0 ? " none" : clamps.ToString())}; ");
                var echo = root.GetComponentInChildren<EchoRealmRoom>(true);
                if (echo)
                {
                    var so = new SerializedObject(echo);
                    log.Append($"EchoRealmRoom ownsRoomLights={echo.OwnsRoomLights} cameraVolume={so.FindProperty("cameraVolume").boundsValue}");
                }
                else log.Append("EchoRealmRoom MISSING");
                AssetDatabase.SaveAssets();
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return log.ToString();
        }

        // ---------------------------------------------------------------- helpers
        static Mesh ModelMesh(string model)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Model(model));
            return go ? go.GetComponentInChildren<MeshFilter>().sharedMesh : null;
        }
        static Transform Find(GameObject root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
        static Mesh SaveMesh(string name, List<Vector3> v, List<Vector2> uv, List<int> tri)
        {
            Folders(PuzzleMeshes);
            string path = $"{PuzzleMeshes}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = !mesh; if (fresh) mesh = new Mesh { name = name };
            mesh.Clear(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }
        /// A flat water strip along a polyline (room xz) at height y, width w; uv v = metres along / 3.
        static Mesh Strip(string name, Vector2[] line, float y, float w)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            float along = 0;
            for (int i = 0; i < line.Length; i++)
            {
                var d = (line[Mathf.Min(i + 1, line.Length - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
                var nrm = new Vector2(-d.y, d.x) * (w / 2);
                if (i > 0) along += Vector2.Distance(line[i - 1], line[i]);
                v.Add(new Vector3(line[i].x - nrm.x, y, line[i].y - nrm.y)); uv.Add(new Vector2(0, along / 3));
                v.Add(new Vector3(line[i].x + nrm.x, y, line[i].y + nrm.y)); uv.Add(new Vector2(1, along / 3));
                if (i > 0) { int a = 2 * i - 2; tri.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            }
            var m = SaveMesh(name, v, uv, tri);
            if (m.normals.Length > 0 && m.normals[0].y < 0) { tri.Reverse(); m = SaveMesh(name, v, uv, tri); }
            return m;
        }

        // ---------------------------------------------------------------- atmosphere: player fill
        static string BuildAtmosphere(GameObject root)
        {
            foreach (var n in new[] { "Player fill" }) { var old = root.transform.Find(n); if (old) Object.DestroyImmediate(old.gameObject); }
            var fill = new GameObject("Player fill");
            fill.transform.SetParent(root.transform, false);
            fill.transform.localPosition = new Vector3(0, 2, -31);
            var l = fill.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(.92f, .97f, .95f); l.intensity = 1.1f; l.range = 4.5f;
            l.shadows = LightShadows.None; l.renderingLayerMask = 1; l.enabled = false;
            var f = fill.AddComponent<AutumnPlayerFill>();   // shared B8a component (room-agnostic)
            var so = new SerializedObject(f);
            so.FindProperty("roomRoot").objectReferenceValue = root.transform;
            so.FindProperty("halfSize").vector2Value = new Vector2(HalfW, HalfD);
            so.ApplyModifiedPropertiesWithoutUndo();
            return "; player fill";
        }

        // ---------------------------------------------------------------- light shafts
        static string BuildShafts(GameObject root)
        {
            var old = root.transform.Find("Light shafts"); if (old) Object.DestroyImmediate(old.gameObject);
            string texPath = $"{Tex}/GuardianShaft.png";
            const int W = 64, Hh = 256;
            var px = new Color[W * Hh];
            for (int y = 0; y < Hh; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W, vv = (y + .5f) / Hh;
                    float side = Mathf.Sin(u * Mathf.PI); side *= side;
                    float ends = SS(0f, .25f, vv) * (1 - SS(.7f, 1f, vv));
                    float a = side * ends * (.85f + .15f * Mathf.Sin(u * 19f + 1.3f));
                    px[y * W + x] = new Color(1, 1, 1, a);
                }
            var t = new Texture2D(W, Hh, TextureFormat.RGBA32, false); t.SetPixels(px); t.Apply();
            File.WriteAllBytes(texPath, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(texPath) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Clamp || !ti.alphaIsTransparency))
            { ti.wrapMode = TextureWrapMode.Clamp; ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            string path = $"{Mats}/GuardianShaft.mat";
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(sh) { name = "GuardianShaft" }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(.60f, .57f, .44f, .8f)); m.SetFloat("_Surface", 1);   /* v14: brighter static shafts + mist */ m.SetFloat("_Blend", 2);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_CameraFadingEnabled", 1); m.SetFloat("_CameraNearFadeDistance", 2.5f); m.SetFloat("_CameraFarFadeDistance", 8f);
            m.SetVector("_CameraFadeParams", new Vector4(2.5f, 1f / (8f - 2.5f), 0, 0)); m.EnableKeyword("_FADING_ON");
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);

            // one crossed-quad shaft mesh, 1 m wide x 1 m long along +y (scaled per shaft), centred on x/z
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            foreach (var axis in new[] { Vector3.right, Vector3.forward })
            {
                int b = v.Count;
                v.Add(-axis * .5f); v.Add(axis * .5f); v.Add(axis * .5f + Vector3.up); v.Add(-axis * .5f + Vector3.up);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                tri.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            var mesh = SaveMesh("GuardianShaft", v, uv, tri);
            var parent = new GameObject("Light shafts").transform; parent.SetParent(root.transform, false);
            var shafts = new (Vector3 foot, float width, float len, Vector3 dir)[] { // v10: the basin shaft removed (basin orbit cameras rise above any start height)
                (new Vector3(-8.5f, PoolLevel, 22.5f), 3.2f, 26f, SunDir), (new Vector3(19.6f, 0f, -9.5f), 3.0f, 26f, SunDir),
                // B10: the sun break onto the gate face (same direction as the key spot), two strands
                (new Vector3(-1.2f, 2f, 8.2f), 3.0f, 36f, GateShaftDir), (new Vector3(1.8f, 2f, 8.0f), 2.0f, 32f, GateShaftDir) };
            int k = 0;
            foreach (var s in shafts)
            {
                // v10: shafts start at y 14 (orbit cameras never reach them; route_camera_clipping)
                float y0 = s.dir == SunDir ? 14f : 17.5f;   // B10: the gate sun-break shafts (west of the gate; v15 east ones at y 14 hit an orbit eye at y 15.2 on the east terrace, v17 at y 10.5 one over the lever terrace)
                var go = Part($"Shaft {++k}", parent, mesh, m, s.foot + s.dir * ((y0 - s.foot.y) / s.dir.y), Quaternion.FromToRotation(Vector3.up, s.dir));
                go.transform.localScale = new Vector3(s.width, s.len - (y0 - s.foot.y) / s.dir.y, s.width);
            }
            return $"; {k} light shafts";
        }

        // ---------------------------------------------------------------- B10 key light: a warm sun break onto the gate face
        /// Direction TOWARDS the key spot (room space): from high in the south-west gorge gap down onto the gate's south face.
        public static readonly Vector3 KeyPos = new(-5.5f, 9.5f, 2.5f), KeyTarget = new(0f, 3.2f, 8.4f);   // v16: from the SW gorge gap (v15 SE spot read flat, its shafts pointed at the viewer); v17: 9 m from the gate (the light-footprint clamp cut v16's range to 14.9 m = 0 at a 14.6 m target)
        public static Vector3 KeyDir => (KeyPos - KeyTarget).normalized;
        /// The visible gate shafts: the key direction steepened (orbit eyes reach y 15.2 over the lever terrace, so they start at y 17.5 and must stay in the door view).
        public static Vector3 GateShaftDir => (KeyDir + Vector3.up * .8f).normalized;
        static string BuildKeyLight(GameObject root)
        {
            var old = root.transform.Find("Key sun break"); if (old) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("Key sun break"); go.transform.SetParent(root.transform, false);
            go.transform.localPosition = KeyPos; go.transform.localRotation = Quaternion.LookRotation(KeyTarget - KeyPos);
            var l = go.AddComponent<Light>(); l.type = LightType.Spot; l.color = new Color(1f, .84f, .62f);
            l.range = 13f; l.spotAngle = 58f; l.innerSpotAngle = 24f; l.intensity = KeyIntensity; l.shadows = LightShadows.None;   // static: no animation, no flicker
            return $"; key sun break spot (range {l.range}, intensity {l.intensity})";
        }
        public static float KeyIntensity = 240f;

        /// B10: the lever stands got a carved Blender mesh; their MeshColliders keep the v14 shape (Gd_LeverBaseCol = the v14 FBX).
        static string LeverColliders(GameObject root)
        {
            var col = ModelMesh("Gd_LeverBaseCol"); int n = 0;
            if (!col) return "; MISSING Gd_LeverBaseCol";
            foreach (var i in new[] { "A", "B", "C" })
            {
                var stand = Find(root, $"Lever {i}"); if (!stand) continue;
                foreach (var mc in stand.GetComponentsInChildren<MeshCollider>(true))
                    if (mc.sharedMesh && mc.sharedMesh.name == "Gd_LeverBase") { mc.sharedMesh = col; n++; }
            }
            return $"; lever colliders -> v14 shape x{n}";
        }

        // ---------------------------------------------------------------- puzzle + machine + water
        static string BuildPuzzle(GameObject root)
        {
            var log = new StringBuilder("; ");
            Folders(PuzzleMeshes);
            foreach (var n in new[] { "Guardian puzzle", "Water" }) { var old = root.transform.Find(n); if (old) Object.DestroyImmediate(old.gameObject); }
            foreach (var d in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Lever arm" || t.name == "Gate slab" || t.name == "Temple seal shutter").ToArray()) Object.DestroyImmediate(d.gameObject);
            foreach (var c in root.GetComponentsInChildren<GuardianLeverControl>(true).ToArray()) Object.DestroyImmediate(c);

            var atlas = AssetDatabase.LoadAssetAtPath<Material>(MatPath("GuardianAtlas"));
            var flow = AssetDatabase.LoadAssetAtPath<Material>(MatPath("GuardianFlow"));
            var relicM = Lit("GuardianRelic", new Color(.80f, .92f, .90f), .6f, null, Vector2.one, new Color(.50f, .72f, .66f));   // emission capped
            var basinWater = Lit("GuardianBasinWater", new Color(.20f, .30f, .28f), .9f, null, Vector2.one, new Color(.06f, .10f, .09f));
            foreach (var mm in new[] { relicM, basinWater }) Normalize(mm);
            AssetDatabase.SaveAssets();

            var puzzle = new GameObject("Guardian puzzle").transform;
            puzzle.SetParent(root.transform, false);
            var host = puzzle.gameObject.AddComponent<GuardianLevers>();

            // levers
            var armMesh = ModelMesh("Gd_LeverArm");
            var controls = new GuardianLeverControl[3];
            for (int i = 0; i < 3; i++)
            {
                var stand = Find(root, $"Lever {"ABC"[i]}");
                if (!stand) { log.Append($"MISSING lever {"ABC"[i]}; "); continue; }
                var arm = Part("Lever arm", stand, armMesh, atlas, new Vector3(0, 1.5f, 0), Quaternion.Euler(GuardianLeverControl.AngleFor(0), 0, 0));
                var c = stand.gameObject.AddComponent<GuardianLeverControl>();
                var so = new SerializedObject(c);
                so.FindProperty("host").objectReferenceValue = host;
                so.FindProperty("index").intValue = i;
                so.FindProperty("arm").objectReferenceValue = arm.transform;
                so.FindProperty("armRenderer").objectReferenceValue = arm.GetComponent<Renderer>();
                so.FindProperty("interactOffset").vector3Value = new Vector3(1.3f, 0, 0);
                so.ApplyModifiedPropertiesWithoutUndo();
                controls[i] = c;
                var p = root.transform.InverseTransformPoint(stand.position);
                log.Append($"lever {"ABC"[i]} at {p.x:0.##},{p.y:0.##},{p.z:0.##}; ");
            }

            // the regulator's moving parts
            var frame = Find(root, "Regulator frame");
            Transform slab = null; var weights = new List<Transform>(); var ropes = new List<Transform>();
            if (frame)
            {
                var sg = Part("Gate slab", frame, ModelMesh("Gd_GateSlab"), atlas, new Vector3(0, -.45f, 0), Quaternion.identity);
                var bc = sg.AddComponent<BoxCollider>(); bc.size = new Vector3(6.2f, 5.5f, .6f); bc.center = new Vector3(0, 2.75f, 0);
                slab = sg.transform;
                foreach (int s in new[] { -1, 1 })
                {
                    var rp = new GameObject($"Rope {(s < 0 ? "W" : "E")}").transform; rp.SetParent(frame, false);
                    rp.localPosition = new Vector3(s * 7.0f, 7.9f, 0); rp.localScale = new Vector3(1, 1.2f, 1);
                    Part("Rope mesh", rp, ModelMesh("Gd_Rope"), atlas, Vector3.zero, Quaternion.identity);
                    var w = Part($"Counterweight {(s < 0 ? "W" : "E")}", frame, ModelMesh("Gd_Counterweight"), atlas, new Vector3(s * 7.0f, 7.9f - 1.2f, 0), Quaternion.identity);
                    var wc = w.AddComponent<BoxCollider>(); wc.center = new Vector3(0, -1f, 0); wc.size = new Vector3(1.5f, 2f, 1.5f);   // camera stops at it (route_camera_clipping); hangs above head height
                    ropes.Add(rp); weights.Add(w.transform);
                }
            }
            else log.Append("MISSING regulator frame; ");

            // the hidden temple: shutter + cache crystal + niche light (names start with "Temple seal" for the sweep)
            var surround = Find(root, "Temple seal surround");
            Transform shutter = null; GameObject relic = null; Light nicheLight = null;
            if (surround)
            {
                var sh = Part("Temple seal shutter", surround, ModelMesh("Gd_Shutter"), atlas, new Vector3(0, 0, .23f), Quaternion.identity);
                var bc = sh.AddComponent<BoxCollider>(); bc.size = new Vector3(2.9f, 3.45f, .36f); bc.center = new Vector3(0, 1.72f, 0);
                shutter = sh.transform;
                relic = Part("Cache crystal", surround, ModelMesh("Stag_Relic"), relicM, new Vector3(0, .85f, 1.85f), Quaternion.identity);
                relic.transform.localScale = Vector3.one * 1.6f;
                var lgo = new GameObject("Niche light"); lgo.transform.SetParent(surround, false); lgo.transform.localPosition = new Vector3(0, 2.3f, 1.3f);
                nicheLight = lgo.AddComponent<Light>(); nicheLight.type = LightType.Point; nicheLight.color = new Color(.78f, .95f, .9f); nicheLight.intensity = 2.2f; nicheLight.range = 3.6f; nicheLight.shadows = LightShadows.None;
            }
            else log.Append("MISSING niche; ");

            // water
            var water = new GameObject("Water").transform; water.SetParent(root.transform, false);
            var flowRenderers = new List<Renderer>();
            var fall = Part("Waterfall", water, ModelMesh("Gd_Waterfall"), flow, FallTop, Quaternion.identity);
            flowRenderers.Add(fall.GetComponent<Renderer>());
            // v08: a thinner second strand split off the lip (a single ribbon read as a blue strip painted on the cliff)
            var fall2 = Part("Waterfall strand", water, ModelMesh("Gd_Waterfall"), flow, FallTop + new Vector3(1.05f, -1.4f, .02f), Quaternion.identity);   // flush with the main ribbon (a yawed strand stuck out into orbit eyes)
            fall2.transform.localScale = new Vector3(.8f, .93f, 1f);
            flowRenderers.Add(fall2.GetComponent<Renderer>());
            // B8c2: a wider fall (main ribbon x2) with a third strand, and a soft mist pool at its foot (static, camera-faded)
            fall.transform.localScale = new Vector3(2f, 1f, 1f);
            var fall3 = Part("Waterfall strand W", water, ModelMesh("Gd_Waterfall"), flow, FallTop + new Vector3(-1.5f, -2.6f, .03f), Quaternion.identity);
            fall3.transform.localScale = new Vector3(.6f, .87f, 1f);
            flowRenderers.Add(fall3.GetComponent<Renderer>());
            {
                var shaftMat = AssetDatabase.LoadAssetAtPath<Material>($"{Mats}/GuardianShaft.mat");
                var mistMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{PuzzleMeshes}/GuardianShaft.asset");
                if (shaftMat && mistMesh)
                {
                    var mist = new GameObject("Waterfall mist").transform; mist.SetParent(water, false);
                    var spots = new[] { new Vector3(FallTop.x - 1.0f, PoolLevel - .2f, FallTop.z - .5f), new Vector3(FallTop.x - 2.4f, PoolLevel - .2f, FallTop.z - .7f), new Vector3(FallTop.x - 3.8f, PoolLevel - .2f, FallTop.z - .9f) };   // v14: kept west of the north-gate camera path (route_camera_clipping)
                    for (int i = 0; i < spots.Length; i++)
                    {
                        var mgo = Part($"Mist {i + 1}", mist, mistMesh, shaftMat, spots[i], Quaternion.Euler(0, 30 * i, 0));
                        mgo.transform.localScale = new Vector3(2.4f - .3f * i, 3.0f - .5f * i, 1.2f);
                    }
                }
            }
            var header = Part("Header trough water", water, Strip("Guardian_HeaderWater", Trough, .18f, 1.65f), flow, Vector3.zero, Quaternion.identity);
            flowRenderers.Add(header.GetComponent<Renderer>());
            // spill through the opened gate: a curved sheet from the sill lip down to the basin floor; pivot at the top
            var spillRoot = new GameObject("Gate spill").transform; spillRoot.SetParent(water, false); spillRoot.localPosition = new Vector3(0, -.42f, 7.62f);
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                const int R = 8;
                for (int j = 0; j <= R; j++)
                {
                    float tt = j / (float)R; float y = -tt * 1.15f, z = -.55f * Mathf.Sin(tt * Mathf.PI * .5f);
                    v.Add(new Vector3(-2.9f, y, z)); v.Add(new Vector3(2.9f, y, z)); uv.Add(new Vector2(0, tt * .6f)); uv.Add(new Vector2(1, tt * .6f));
                    if (j > 0) { int a = 2 * j - 2; tri.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); }
                }
                var sp = Part("Spill sheet", spillRoot, SaveMesh("Guardian_Spill", v, uv, tri), flow, Vector3.zero, Quaternion.identity);
                flowRenderers.Add(sp.GetComponent<Renderer>());
            }
            spillRoot.gameObject.SetActive(false);
            var fills = new List<Transform>(); var rise = new List<float>(); var start = new List<float>();
            {
                var basinMesh = Strip("Guardian_BasinWater", new[] { new Vector2(0, -11.5f), new Vector2(0, 7.55f) }, 0, 15.9f);
                var bw = Part("Basin fill", water, basinMesh, basinWater, new Vector3(0, BasinFloor - .1f, 0), Quaternion.identity);
                fills.Add(bw.transform); rise.Add(.72f); start.Add(1.6f);
                for (int i = 0; i < 3; i++)
                {
                    var cm = Strip($"Guardian_ChannelWater_{"ABC"[i]}", new[] { new Vector2(-13.6f, ChannelZ[i]), new Vector2(-22.3f, ChannelZ[i]) }, 0, 1.28f);
                    var stand = Find(root, $"Channel {"ABC"[i]}");
                    float bed = stand ? root.transform.InverseTransformPoint(stand.position).y - .65f : -.65f;
                    var cw = Part($"Channel fill {"ABC"[i]}", water, cm, flow, new Vector3(0, bed - .12f, 0), Quaternion.identity);
                    fills.Add(cw.transform); rise.Add(.62f); start.Add(2.6f + .35f * i);
                    flowRenderers.Add(cw.GetComponent<Renderer>());
                }
                foreach (var f in fills) f.gameObject.SetActive(false);
            }
            var fl = water.gameObject.AddComponent<GuardianFlow>();
            var fso = new SerializedObject(fl);
            var tp = fso.FindProperty("targets"); tp.arraySize = flowRenderers.Count;
            for (int i = 0; i < flowRenderers.Count; i++) tp.GetArrayElementAtIndex(i).objectReferenceValue = flowRenderers[i];
            fso.FindProperty("speed").vector2Value = new Vector2(0, -.45f);
            fso.ApplyModifiedPropertiesWithoutUndo();

            // reward hook
            var hookGo = new GameObject("Reward hook"); hookGo.transform.SetParent(puzzle, false);
            var hook = hookGo.AddComponent<TempleRoomAction>();
            var hs = new SerializedObject(hook);
            hs.FindProperty("prompt").stringValue = "Regulator";
            hs.FindProperty("prerequisite").objectReferenceValue = hook;
            hs.ApplyModifiedPropertiesWithoutUndo();
            var ev = (UnityEngine.Events.UnityEvent)typeof(TempleRoomAction).GetField("onAuthoritativeResolve", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hook);
            UnityEventTools.AddVoidPersistentListener(ev, host.OnRewardHook);
            EditorUtility.SetDirty(hook);

            var hso = new SerializedObject(host);
            void Arr<T>(string name, IList<T> items) where T : Object
            { var p = hso.FindProperty(name); p.arraySize = items.Count; for (int k = 0; k < items.Count; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = items[k]; }
            Arr("levers", controls);
            var tgt = hso.FindProperty("target"); tgt.arraySize = 3;
            for (int k = 0; k < 3; k++) tgt.GetArrayElementAtIndex(k).intValue = LeverTarget[k];
            hso.FindProperty("reward").objectReferenceValue = hook;
            hso.FindProperty("gateSlab").objectReferenceValue = slab;
            hso.FindProperty("gateLift").floatValue = 4.0f;
            Arr("weights", weights); Arr("ropes", ropes);
            hso.FindProperty("weightDrop").floatValue = 3.95f;
            hso.FindProperty("spill").objectReferenceValue = spillRoot;
            Arr("fills", fills);
            var rp2 = hso.FindProperty("fillRise"); rp2.arraySize = rise.Count; for (int k = 0; k < rise.Count; k++) rp2.GetArrayElementAtIndex(k).floatValue = rise[k];
            var sp2 = hso.FindProperty("fillStart"); sp2.arraySize = start.Count; for (int k = 0; k < start.Count; k++) sp2.GetArrayElementAtIndex(k).floatValue = start[k];
            hso.FindProperty("shutter").objectReferenceValue = shutter;
            var rr = hso.FindProperty("revealRenderers"); rr.arraySize = relic ? 1 : 0;
            if (relic) rr.GetArrayElementAtIndex(0).objectReferenceValue = relic.GetComponent<Renderer>();
            hso.FindProperty("revealLight").objectReferenceValue = nicheLight;
            hso.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        /// Autumn/Stag method: one smooth watertight superellipse bowl replaces the flat Studio sky panels (no crease line),
        /// inset inside the shell walls' inner faces, door gap = the 3 x 4 m doorway only, cap closed with a centre fan.
        static string BuildSkyBowl(GameObject root)
        {
            var panels = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Sky projection")).ToArray();
            var prior = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Sky bowl");
            if (panels.Length == 0 && !prior) return "sky bowl: no panels";
            var src = panels.Length > 0 ? panels[0] : prior;
            var mat = src.GetComponentInChildren<Renderer>(true)?.sharedMaterial;
            var parent = src.parent;
            foreach (var p in panels) Object.DestroyImmediate(p.gameObject);
            foreach (var o in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Sky bowl").ToArray()) Object.DestroyImmediate(o.gameObject);
            const float A = HalfW - .55f, B = HalfD - .55f, N = 24f, Wall = 29f, R = 1f, Bottom = -1.5f;   // v10: near-vertical to 29 m, 1 m cap roll (orbit eyes over the cliff tops reach y 29.5 at |x| 29.1; walls inner face 29.5)   // v10: tighter cap (roof sweep orbit eyes over the cliff tops)
            float capH = CapY - Wall;
            var angs = Enumerable.Range(0, 240).Select(i => i / 240f * Mathf.PI * 2).ToList();
            foreach (float dz in new[] { B, -B }) foreach (float dx in new[] { 1.5f, -1.5f }) { float a = Mathf.Atan2(dz, dx); angs.Add(a < 0 ? a + Mathf.PI * 2 : a); }
            angs.Sort();
            int Seg = angs.Count;
            var rings = new List<(float inset, float y)>();
            foreach (float y in new[] { Bottom, 0f, 1.4f, 2.7f, 4.0f, 5.5f, 7f, 8.5f, 10f, 12f, 14f, 16f, 18f, 20f, 22f, 24f, 26.5f, 28f, Wall }) rings.Add((0, y));
            for (int k = 1; k <= 12; k++) { float th = k / 12f * Mathf.PI / 2; rings.Add((R * (1 - Mathf.Cos(th)), Wall + capH * Mathf.Sin(th))); }
            for (int k = 1; k <= 5; k++) { float f = k / 6f; rings.Add((R + (A - R) * f, CapY)); }
            var v = new List<Vector3>();
            foreach (var (inset, y) in rings)
                for (int i = 0; i < Seg; i++)
                {
                    float ang = angs[i], c = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    float ax = Mathf.Max(.01f, A - inset), az = Mathf.Max(.01f, B - inset);
                    float r = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(c) / ax, N) + Mathf.Pow(Mathf.Abs(sn) / az, N), 1f / N);
                    v.Add(new Vector3(c * r, y, sn * r));
                }
            var tris = new List<int>(); int gaps = 0;
            for (int r = 0; r < rings.Count - 1; r++)
                for (int i = 0; i < Seg; i++)
                {
                    int a0 = r * Seg + i, a1 = r * Seg + (i + 1) % Seg, b0 = a0 + Seg, b1 = a1 + Seg;
                    var mid = (v[a0] + v[a1] + v[b0] + v[b1]) / 4;
                    if (Mathf.Abs(mid.x) < 1.5f && Mathf.Abs(mid.z) > HalfD - 5f && mid.y < 4.0f) { gaps++; continue; }
                    tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                }
            int centre = v.Count, last = (rings.Count - 1) * Seg;
            v.Add(new Vector3(0, CapY, 0));
            for (int i = 0; i < Seg; i++) tris.AddRange(new[] { last + i, centre, last + (i + 1) % Seg });
            var mesh = new Mesh { name = "GuardianSkyBowl", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            if (mesh.normals[0].x > 0) { tris.Reverse(); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateBounds();
            var edgeUse = new Dictionary<long, int>();
            for (int i = 0; i < tris.Count; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    int p0 = tris[i + e], p1 = tris[i + (e + 1) % 3];
                    long key = (long)Mathf.Min(p0, p1) << 32 | (uint)Mathf.Max(p0, p1);
                    edgeUse[key] = edgeUse.GetValueOrDefault(key) + 1;
                }
            int stray = edgeUse.Count(kv =>
            {
                if (kv.Value != 1) return false;
                var p0 = v[(int)(kv.Key >> 32)]; var p1 = v[(int)(kv.Key & 0xffffffff)];
                bool bottom = p0.y <= Bottom + .01f && p1.y <= Bottom + .01f;
                bool door = Mathf.Abs(p0.z) > HalfD - 5 && Mathf.Abs(p1.z) > HalfD - 5 && Mathf.Abs(p0.x) <= 1.51f && Mathf.Abs(p1.x) <= 1.51f && p0.y <= 4.01f && p1.y <= 4.01f;
                return !bottom && !door;
            });
            Folders(PuzzleMeshes);
            string path = $"{PuzzleMeshes}/GuardianSkyBowl.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved)
            {
                saved.Clear(); saved.indexFormat = IndexFormat.UInt32; saved.SetVertices(v); saved.SetTriangles(tris, 0); saved.RecalculateNormals(); saved.RecalculateBounds();
                EditorUtility.SetDirty(saved); mesh = saved;
            }
            else AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject("Sky bowl");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            return $"sky bowl {v.Count} verts {tris.Count / 3} tris (replaced {panels.Length} panels, {gaps} door-gap quads, stray open edges {stray})";
        }
    }
}
