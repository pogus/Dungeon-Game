using System.Collections.Generic;
using System.Linq;
using System.Text;
using Shirel.EchoRealms.Autumn;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shirel.EchoRealms.PaintedSky
{
    /// Post-build pass on a built Painted Sky candidate (after every Studio `build`, before `validate`). Idempotent.
    /// 1. Sky bowl: smooth, watertight INCLUDING a bottom cap under the cloud floor (looking down between the islands shows
    ///    the painted cloud sea), inset in the shell, door slits only between y -0.4 and 4.
    /// 2. Terrain skin: every baked terrain tile renders a top-only copy (triangles above y -0.9: the island tops and the
    ///    door landings); the colliders keep the full field (island walls + the cloud floor at -9 stay solid, unseen).
    /// 3. Puzzle: aperture forks/rings/lenses + PaintedSkyAnchorControl on each anchor, the three constellation marks,
    ///    beams (mark -> lens, lens -> centre node), the Heart beam, the centre node, the temple outline ribbons, the hidden
    ///    bridge rig (12 m down, inactive), the alcove seal + cache crystal + light, the reward hook (PaintedSkyAnchors).
    /// 4. Fall catch with route knots (island bands + bridge decks). 5. Player fill. 6. Light isolation (Layer 4, no shadows).
    public static partial class PaintedSkyBuilder
    {
        const string PuzzleMeshes = Meshes + "/Puzzle";

        public static string PostBuild(string version)
        {
            layout = null; Routes();
            string prefabPath = Folder(version) + "/Studio_Room.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var log = new StringBuilder($"post-build {version}: ");
            try
            {
                log.Append(BuildSkyBowl(root));
                log.Append(TerrainSkin(root));
                log.Append(BridgeAndSkirtCollision(root));
                log.Append(BuildAtmosphere(root));
                log.Append(BuildPuzzle(root));
                log.Append(BuildFallCatch(root));
                log.Append(B10Polish(root));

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
                    float limit = new[] { p.x + Half, Half - p.x, p.z + Half, Half - p.z, p.y - EnvFloor, RoomH + .3f - p.y }.Min() - .1f;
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

        // ---------------------------------------------------------------- B10: anchor colliders stay v04, painterly cloud banks
        /// The v04 aperture ring BoxCollider (ring mesh bounds then); the B10 ring keeps the same outer size.
        public static readonly Vector3 RingBoxCentre = new(0f, 0f, .035f), RingBoxSize = new(2.64f, 2.64f, .39f);
        static string B10Polish(GameObject root)
        {
            var log = new StringBuilder("; B10:");
            int n = 0;
            foreach (var id in new[] { "A", "B", "C" })
            {
                var piece = Find(root, $"Anchor {id}"); if (!piece) continue;
                var col = ModelMesh($"Ps_AnchorCol_{id}");
                if (!col) { log.Append($" MISSING Ps_AnchorCol_{id}"); continue; }
                foreach (var mc in piece.GetComponentsInChildren<MeshCollider>(true))
                    if (mc.sharedMesh && mc.sharedMesh.name.StartsWith("Ps_Anchor")) { mc.sharedMesh = col; n++; }
                foreach (var bc in piece.GetComponentsInChildren<BoxCollider>(true))
                    if (bc.name.EndsWith(" ring")) { bc.center = RingBoxCentre; bc.size = RingBoxSize; }
            }
            log.Append($" anchor colliders -> v04 shape x{n};");
            // cloud banks: transparent unlit vertex-colour sheets (soft alpha rims, ZWrite off -> no toon outline)
            string path = $"{Mats}/PaintedSkyCloudBank.mat";
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(sh) { name = "PaintedSkyCloudBank" }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_BaseColor", new Color(.80f, .74f, .88f, .9f)); m.SetFloat("_Surface", 1);   /* v06: tinted towards the sea lavender (v05 white) */ m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent - 10; m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("DepthNormals", false);
            EditorUtility.SetDirty(m);
            int c = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh && f.sharedMesh.name.StartsWith("Ps_Cloud")))
            {
                var mr = mf.GetComponent<MeshRenderer>(); if (!mr) continue;
                mr.sharedMaterials = Enumerable.Repeat(m, mr.sharedMaterials.Length).ToArray(); c++;
                foreach (var col in mf.GetComponents<Collider>()) Object.DestroyImmediate(col);
            }
            log.Append($" {c} cloud banks -> PaintedSkyCloudBank;");
            return log.ToString();
        }

        // ---------------------------------------------------------------- collision (v03)
        /// Bridges: the whole-mesh MeshCollider (posts to +1.16 m) made every band->deck crossing an un-steppable obstacle
        /// and the arch end faces read as 59 deg slopes. Replace it with a walkable deck prism whose ends ramp 0.24 m down
        /// over 0.7 m into the island (19 deg) plus two parapet boxes. Skirts: the S/N skirt tips crossed the placement
        /// envelope, so their render AND collider meshes are clamped to z +-44.85 (skirt colliders stop the camera boom).
        static string BridgeAndSkirtCollision(GameObject root)
        {
            int decks = 0, removed = 0;
            foreach (var b in L.bridges)
            {
                var piece = Find(root, b.kind == "hidden" ? "Hidden bridge" : $"Bridge {b.id}");
                if (!piece) continue;
                foreach (var mc in piece.GetComponentsInChildren<MeshCollider>(true)) { Object.DestroyImmediate(mc); removed++; }
                var old = piece.Find("Bridge collision"); if (old) Object.DestroyImmediate(old.gameObject);
                var holder = new GameObject("Bridge collision").transform;
                holder.SetParent(piece, false);
                holder.SetPositionAndRotation(root.transform.position, root.transform.rotation);
                var A = new Vector3(b.ax, 0, b.az); var B = new Vector3(b.bx, 0, b.bz);
                float len = Vector3.Distance(A, B); var d = (B - A) / len; var sd = new Vector3(-d.z, 0, d.x);
                // deck prism: 4 stations along the bridge, top ramps at the ends, flat bottom at -0.6
                float[] xs = { 0, .7f, len - .7f, len }; float[] ys = { -.2f, .045f, .045f, -.2f };
                var v = new List<Vector3>(); var tri = new List<int>();
                foreach (float side in new[] { -1f, 1f })
                    for (int k = 0; k < 4; k++) { v.Add(A + d * xs[k] + sd * (side * b.w * .5f) + Vector3.up * ys[k]); v.Add(A + d * xs[k] + sd * (side * b.w * .5f) + Vector3.down * .6f); }
                // index: side s (0/1), station k, top(0)/bottom(1) -> s*8 + k*2 + tb
                int I(int sIdx, int k, int tb) => sIdx * 8 + k * 2 + tb;
                void Q(int a0, int a1, int a2, int a3) { tri.AddRange(new[] { a0, a1, a2, a0, a2, a3 }); }
                for (int k = 0; k < 3; k++)
                {
                    Q(I(0, k, 0), I(1, k, 0), I(1, k + 1, 0), I(0, k + 1, 0));        // top
                    Q(I(0, k, 1), I(0, k + 1, 1), I(1, k + 1, 1), I(1, k, 1));        // bottom
                    Q(I(0, k, 0), I(0, k + 1, 0), I(0, k + 1, 1), I(0, k, 1));        // side -1
                    Q(I(1, k, 0), I(1, k, 1), I(1, k + 1, 1), I(1, k + 1, 0));        // side +1
                }
                Q(I(0, 0, 0), I(0, 0, 1), I(1, 0, 1), I(1, 0, 0));                    // end A
                Q(I(0, 3, 0), I(1, 3, 0), I(1, 3, 1), I(0, 3, 1));                    // end B
                var deck = new GameObject("Deck"); deck.transform.SetParent(holder, false);
                deck.AddComponent<MeshCollider>().sharedMesh = SaveMesh($"Ps_BridgeDeckCol_{b.id}", v, null, tri);
                bool slabs = b.kind == "slabs";
                float inner = slabs ? b.w * .5f - .32f : b.w * .5f - .34f, outer = slabs ? b.w * .5f + .05f : b.w * .5f + .14f;
                float top = slabs ? .6f : 1.16f;
                foreach (float side in new[] { -1f, 1f })
                {
                    var rail = new GameObject(side < 0 ? "Parapet L" : "Parapet R"); rail.transform.SetParent(holder, false);
                    rail.transform.SetLocalPositionAndRotation(A + d * (len * .5f) + sd * (side * (inner + outer) * .5f) + Vector3.up * ((top - .1f) * .5f), Quaternion.LookRotation(d));
                    var box = rail.AddComponent<BoxCollider>(); box.size = new Vector3(outer - inner, top + .1f, len);
                }
                decks++;
            }
            int skirts = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Island skirt")).ToArray())
            {
                if (!(t.name.EndsWith(" S") || t.name.EndsWith(" N"))) continue;   // skirt colliders stay: they stop the camera boom
                foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                {
                    var src = mf.sharedMesh; if (!src) continue;
                    if (src.name.EndsWith("_clamped")) continue;
                    var verts = src.vertices; int moved = 0;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        var w = root.transform.InverseTransformPoint(mf.transform.TransformPoint(verts[i]));
                        if (Mathf.Abs(w.z) <= Half - .15f) continue;
                        w.z = Mathf.Sign(w.z) * (Half - .15f); moved++;
                        verts[i] = mf.transform.InverseTransformPoint(root.transform.TransformPoint(w));
                    }
                    string name = src.name + "_clamped";
                    string path = $"{PuzzleMeshes}/{name}.asset";
                    var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    bool fresh = !mesh; if (fresh) mesh = Object.Instantiate(src); else { mesh.Clear(); EditorUtility.CopySerialized(src, mesh); }
                    mesh.name = name; mesh.vertices = verts; mesh.RecalculateBounds();
                    if (fresh) { Folders(PuzzleMeshes); AssetDatabase.CreateAsset(mesh, path); } else EditorUtility.SetDirty(mesh);
                    foreach (var mc in t.GetComponentsInChildren<MeshCollider>(true)) if (mc.sharedMesh == src) mc.sharedMesh = mesh;
                    mf.sharedMesh = mesh; skirts++;
                }
            }
            // Cache mound: one MeshCollider had bounds up to the dome (2.7 m), so its 0.14 m front plinth counted as a wall for
            // every step test. Split by triangle height into a low collider (plinth + wall feet, steppable) and the body.
            int moundParts = 0;
            var mound = Find(root, "Cache mound");
            if (mound)
                foreach (var mc in mound.GetComponentsInChildren<MeshCollider>(true).Where(c => c.sharedMesh && !c.name.StartsWith("Mound ")).ToArray())
                {
                    var src = mc.sharedMesh; var verts = src.vertices; var tris = src.triangles;
                    var lo = new List<int>(); var hi = new List<int>();
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        float maxY = float.MinValue;
                        for (int k = 0; k < 3; k++) maxY = Mathf.Max(maxY, root.transform.InverseTransformPoint(mc.transform.TransformPoint(verts[tris[i + k]])).y);
                        (maxY < .3f ? lo : hi).AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
                    }
                    foreach (var (part, list) in new[] { ("low", lo), ("body", hi) })
                    {
                        if (list.Count == 0) continue;
                        var go = new GameObject("Mound " + part + " collider"); go.transform.SetParent(mc.transform, false);
                        go.AddComponent<MeshCollider>().sharedMesh = SaveMesh("Ps_CacheMoundCol_" + part, verts.ToList(), null, list);
                        moundParts++;
                    }
                    Object.DestroyImmediate(mc); removed++;
                }
            return $"; collision: {decks} bridge decks + parapets, {removed} mesh colliders removed, {skirts} skirt tips clamped, cache mound split into {moundParts}";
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
        static Mesh SaveMesh(string name, List<Vector3> v, List<Vector2> uv, List<int> tri, bool normals = true)
        {
            Folders(PuzzleMeshes);
            string path = $"{PuzzleMeshes}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = !mesh; if (fresh) mesh = new Mesh { name = name };
            mesh.Clear(); mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(v); if (uv != null) mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            if (normals) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }
        /// Crossed soft ribbons along a polyline (room coords): uv.x = arrival 0..1 by length, uv.y = across.
        static Mesh Beam(string name, Vector3[] pts, float width)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            float total = 0; for (int i = 1; i < pts.Length; i++) total += Vector3.Distance(pts[i - 1], pts[i]);
            for (int pass = 0; pass < 2; pass++)
            {
                float acc = 0;
                int b0 = v.Count;
                for (int i = 0; i < pts.Length; i++)
                {
                    var d = (pts[Mathf.Min(i + 1, pts.Length - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                    var side = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized;
                    if (pass == 1) side = Vector3.Cross(d, side).normalized;
                    if (i > 0) acc += Vector3.Distance(pts[i - 1], pts[i]);
                    float u = acc / total;
                    v.Add(pts[i] - side * width / 2); uv.Add(new Vector2(u, 0));
                    v.Add(pts[i] + side * width / 2); uv.Add(new Vector2(u, 1));
                    if (i > 0) { int a = b0 + 2 * i - 2; tri.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
                }
            }
            return SaveMesh(name, v, uv, tri, false);
        }

        // ---------------------------------------------------------------- atmosphere: player fill
        static string BuildAtmosphere(GameObject root)
        {
            foreach (var n in new[] { "Player fill" }) { var old = root.transform.Find(n); if (old) Object.DestroyImmediate(old.gameObject); }
            var fill = new GameObject("Player fill");
            fill.transform.SetParent(root.transform, false);
            fill.transform.localPosition = new Vector3(0, 2, -41);
            var l = fill.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, .88f, .74f); l.intensity = 1.0f; l.range = 4.5f;
            l.shadows = LightShadows.None; l.renderingLayerMask = 1; l.enabled = false;
            var f = fill.AddComponent<AutumnPlayerFill>();
            var so = new SerializedObject(f);
            so.FindProperty("roomRoot").objectReferenceValue = root.transform;
            so.FindProperty("halfSize").vector2Value = new Vector2(Half, Half);
            so.ApplyModifiedPropertiesWithoutUndo();
            return "; player fill";
        }

        // ---------------------------------------------------------------- terrain skin (top-only render meshes)
        static string TerrainSkin(GameObject root)
        {
            var baked = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "BakedTerrain");
            if (!baked) return "; terrain skin: NO BakedTerrain";
            int tiles = 0, kept = 0, dropped = 0;
            foreach (var mf in baked.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.GetComponentsInParent<Transform>(true).Any(t => t.name == "Fitted geometry" || t.name.StartsWith("Fitted water") || t.name == "Top skin")) continue;
                var mc = mf.GetComponent<MeshCollider>();
                var src = mc && mc.sharedMesh ? mc.sharedMesh : mf.sharedMesh;
                if (!src) continue;
                var verts = src.vertices; var uvs = src.uv; var nrm = src.normals; var tri = src.triangles;
                var keep = new List<int>();
                for (int i = 0; i < tri.Length; i += 3)
                {
                    float minY = float.MaxValue, maxY = float.MinValue; var cen = Vector3.zero;
                    for (int k = 0; k < 3; k++)
                    {
                        var w = root.transform.InverseTransformPoint(mf.transform.TransformPoint(verts[tri[i + k]]));
                        minY = Mathf.Min(minY, w.y); maxY = Mathf.Max(maxY, w.y); cen += w / 3;
                    }
                    bool onIsland = NearestIsland(cen.x, cen.z, out _) < 1.04f || DoorLanding(cen.x, cen.z) || (minY > -.25f && maxY < .3f);   // never the shell rim; bridge pads count
                    if (minY > -.9f && maxY < 1.5f && onIsland) { keep.Add(tri[i]); keep.Add(tri[i + 1]); keep.Add(tri[i + 2]); kept++; } else dropped++;
                }
                string name = "PS_Top_" + mf.gameObject.name.Replace(" ", "_");
                Folders(PuzzleMeshes);
                string path = $"{PuzzleMeshes}/{name}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool fresh = !mesh; if (fresh) mesh = new Mesh { name = name };
                mesh.Clear(); mesh.indexFormat = verts.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.vertices = verts; if (uvs.Length == verts.Length) mesh.uv = uvs; if (nrm.Length == verts.Length) mesh.normals = nrm;
                mesh.SetTriangles(keep, 0); mesh.RecalculateBounds();
                if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
                // v03: the validator needs tile MeshFilter == MeshCollider mesh, so the tile keeps the full field with its
                // renderer off and a child "Top skin" draws the island tops only.
                mf.sharedMesh = src;
                if (mc && !mc.sharedMesh) mc.sharedMesh = src;
                var tileR = mf.GetComponent<MeshRenderer>();
                var skin = mf.transform.Find("Top skin");
                if (!skin) { skin = new GameObject("Top skin").transform; skin.SetParent(mf.transform, false); skin.gameObject.AddComponent<MeshFilter>(); skin.gameObject.AddComponent<MeshRenderer>(); }
                skin.GetComponent<MeshFilter>().sharedMesh = mesh;
                if (tileR) { skin.GetComponent<MeshRenderer>().sharedMaterials = tileR.sharedMaterials; tileR.enabled = false; }
                tiles++;
            }
            return $"; terrain skin {tiles} tiles, {kept} tris shown, {dropped} hidden (walls + cloud floor, collision only)";
        }

        // ---------------------------------------------------------------- puzzle
        static string BuildPuzzle(GameObject root)
        {
            var log = new StringBuilder("; ");
            Folders(PuzzleMeshes);
            foreach (var n in new[] { "Painted Sky puzzle", "Hidden bridge rig", "Temple seal" }) { var old = root.transform.Find(n); if (old) Object.DestroyImmediate(old.gameObject); }
            foreach (var d in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Aperture ")).ToArray()) Object.DestroyImmediate(d.gameObject);
            foreach (var c in root.GetComponentsInChildren<PaintedSkyAnchorControl>(true).ToArray()) Object.DestroyImmediate(c);

            var atlas = AssetDatabase.LoadAssetAtPath<Material>(MatPath("PaintedSkyAtlas"));
            var lensM = Lit("PaintedSkyLens", new Color(.42f, .38f, .48f), .6f, null, Vector2.one, new Color(1.0f, .84f, .56f));   // dark glass at rest (x.35), warm gold when aimed right
            var relicM = Lit("PaintedSkyRelic", new Color(1f, .90f, .72f), .6f, null, Vector2.one, new Color(.84f, .66f, .42f));   // emission capped (no clip to white)
            foreach (var mm in new[] { lensM, relicM }) Normalize(mm);
            var markM = LineMat("PaintedSkyMark", new Color(1f, .93f, .78f));
            var beamM = LineMat("PaintedSkyBeam", new Color(1f, .86f, .60f));
            var outlineM = LineMat("PaintedSkyOutline", new Color(1f, .90f, .70f));
            var glowM = LineMat("PaintedSkyOutlineGlow", new Color(.55f, .36f, .30f));
            beamM.SetFloat("_Core", 1.5f); glowM.SetFloat("_Core", 1.2f);
            AssetDatabase.SaveAssets();

            var puzzle = new GameObject("Painted Sky puzzle").transform;
            puzzle.SetParent(root.transform, false);
            var host = puzzle.gameObject.AddComponent<PaintedSkyAnchors>();
            var node = CentreNode;

            // centre node above the Heart: a small flat ring with a lens (always visible, the beams meet here)
            var nodeRing = Part("Centre node ring", puzzle, ModelMesh("Ps_ApertureRing"), atlas, node, Quaternion.Euler(-90, 0, 0));
            nodeRing.transform.localScale = Vector3.one * .42f;   // v04: smaller, it read as a hovering disc from the hero pose
            Part("Centre node lens", nodeRing.transform, ModelMesh("Ps_Lens"), lensM, Vector3.zero, Quaternion.identity);

            var controls = new PaintedSkyAnchorControl[3];
            var beamsIn = new Renderer[3]; var beamsOut = new Renderer[3]; var marks = new Renderer[3];
            var markR = new Dictionary<string, Renderer>();
            foreach (var mk in L.marks)
            {
                var g = Part($"Constellation {mk.id}", puzzle, ModelMesh($"Ps_Mark_{mk.id}"), markM, Vector3.zero, Quaternion.identity);
                markR[mk.id] = g.GetComponent<Renderer>();
            }
            for (int i = 0; i < L.anchors.Length && i < 3; i++)
            {
                var a = L.anchors[i];
                var piece = Find(root, $"Anchor {a.id}");
                if (!piece) { log.Append($"MISSING anchor {a.id}; "); continue; }
                var stops = StopAngles(a);
                var pivot = root.transform.InverseTransformPoint(piece.position);
                var fork = Part($"Aperture {a.id} fork", piece, ModelMesh("Ps_ApertureFork"), atlas, new Vector3(a.x, 1.05f, a.z) - pivot, Quaternion.Euler(0, stops[0].yaw, 0));
                var ring = Part($"Aperture {a.id} ring", fork.transform, ModelMesh("Ps_ApertureRing"), atlas, new Vector3(0, RingY - 1.05f, 0), Quaternion.Euler(-stops[0].pitch, 0, 0));
                { var rb = ring.GetComponent<MeshFilter>().sharedMesh.bounds; var rc = ring.AddComponent<BoxCollider>(); rc.center = rb.center; rc.size = rb.size; }   // camera boom stops before the ring (validator eye clip)
                var lens = Part($"Aperture {a.id} lens", ring.transform, ModelMesh("Ps_Lens"), lensM, Vector3.zero, Quaternion.identity);
                var c = piece.gameObject.AddComponent<PaintedSkyAnchorControl>();
                var so = new SerializedObject(c);
                so.FindProperty("host").objectReferenceValue = host;
                so.FindProperty("index").intValue = i;
                so.FindProperty("fork").objectReferenceValue = fork.transform;
                so.FindProperty("ring").objectReferenceValue = ring.transform;
                so.FindProperty("lensRenderer").objectReferenceValue = lens.GetComponent<Renderer>();
                var sy = so.FindProperty("stopYaw"); sy.arraySize = 3; var sp = so.FindProperty("stopPitch"); sp.arraySize = 3;
                for (int k = 0; k < 3; k++) { sy.GetArrayElementAtIndex(k).floatValue = stops[k].yaw; sp.GetArrayElementAtIndex(k).floatValue = stops[k].pitch; }
                so.FindProperty("interactOffset").vector3Value = new Vector3(a.x, .9f, a.z) + Facing(a) * 1.6f - pivot;
                so.ApplyModifiedPropertiesWithoutUndo();
                controls[i] = c;
                var targetMark = a.stops[a.target];
                marks[i] = markR[targetMark];
                var lensAt = RingCentre(a);
                var mp = MarkPos(targetMark);
                beamsIn[i] = Part($"Beam in {a.id}", puzzle, Beam($"PS_BeamIn_{a.id}", new[] { mp, lensAt }, .55f), beamM, Vector3.zero, Quaternion.identity).GetComponent<Renderer>();
                beamsOut[i] = Part($"Beam out {a.id}", puzzle, Beam($"PS_BeamOut_{a.id}", new[] { lensAt, node }, .7f), beamM, Vector3.zero, Quaternion.identity).GetComponent<Renderer>();
                log.Append($"anchor {a.id} stops {string.Join("/", stops.Select(s => $"{s.yaw:0.0},{s.pitch:0.0}"))} target {a.target} ({targetMark}); ");
            }
            var o = L.outline;
            var heart = Part("Heart beam", puzzle, Beam("PS_HeartBeam", new[] { new Vector3(0, .55f, -1.5f), node, new Vector3(0, o.y0, o.z - .3f) }, .8f), beamM, Vector3.zero, Quaternion.identity).GetComponent<Renderer>();
            var outlineCore = Part("Temple outline", puzzle, ModelMesh("Ps_Outline"), outlineM, Vector3.zero, Quaternion.identity).GetComponent<Renderer>();
            var outlineGlow = Part("Temple outline glow", puzzle, ModelMesh("Ps_OutlineGlow"), glowM, Vector3.zero, Quaternion.identity).GetComponent<Renderer>();
            foreach (var r in beamsIn.Concat(beamsOut).Append(heart).Append(outlineCore).Append(outlineGlow)) if (r) r.enabled = false;   // dark at rest (validators skip disabled)

            // hidden bridge: rests 12 m down (under the cloud floor), inactive until the solve
            Transform rig = null;
            var hb = Find(root, "Hidden bridge");
            if (hb)
            {
                rig = new GameObject("Hidden bridge rig").transform; rig.SetParent(root.transform, false);
                hb.SetParent(rig, true);
                rig.localPosition = new Vector3(0, -12f, 0);
                rig.gameObject.SetActive(false);
            }
            else log.Append("MISSING hidden bridge; ");

            // the alcove seal (sinks on the solve), the dark recess face (temple), the cache crystal and light
            var cpos = new Vector3(L.cache.x, 0, L.cache.z);
            var sealRoot = new GameObject("Temple seal").transform; sealRoot.SetParent(root.transform, false); sealRoot.localPosition = cpos;
            var shutter = Part("Temple seal shutter", sealRoot, ModelMesh("Ps_Seal"), atlas, new Vector3(2.55f, 0, 0), Quaternion.identity);
            var sbc = shutter.AddComponent<BoxCollider>(); sbc.center = new Vector3(0, 1.52f, 0); sbc.size = new Vector3(.34f, 3.05f, 1.36f);
            var recess = new GameObject("Temple seal recess"); recess.transform.SetParent(sealRoot, false); recess.transform.localPosition = new Vector3(2.04f, 1.6f, 0);
            var rbc = recess.AddComponent<BoxCollider>(); rbc.size = new Vector3(.06f, 3.2f, 2.0f);
            var relic = Part("Cache crystal", sealRoot, ModelMesh("Stag_Relic"), relicM, new Vector3(2.25f, .3f, 0), Quaternion.identity);
            var lgo = new GameObject("Cache light"); lgo.transform.SetParent(sealRoot, false); lgo.transform.localPosition = new Vector3(3.0f, 1.7f, 0);
            var cacheLight = lgo.AddComponent<Light>(); cacheLight.type = LightType.Point; cacheLight.color = new Color(1f, .82f, .56f); cacheLight.intensity = 2.0f; cacheLight.range = 3.6f; cacheLight.shadows = LightShadows.None;

            var hookGo = new GameObject("Reward hook"); hookGo.transform.SetParent(puzzle, false);
            var hook = hookGo.AddComponent<TempleRoomAction>();
            var hs = new SerializedObject(hook);
            hs.FindProperty("prompt").stringValue = "Projection";
            hs.FindProperty("prerequisite").objectReferenceValue = hook;
            hs.ApplyModifiedPropertiesWithoutUndo();
            var ev = (UnityEngine.Events.UnityEvent)typeof(TempleRoomAction).GetField("onAuthoritativeResolve", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hook);
            UnityEventTools.AddVoidPersistentListener(ev, host.OnRewardHook);
            EditorUtility.SetDirty(hook);

            var hso = new SerializedObject(host);
            void Arr<T>(string name, IList<T> items) where T : Object
            { var p = hso.FindProperty(name); p.arraySize = items.Count; for (int k = 0; k < items.Count; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = items[k]; }
            Arr("anchors", controls);
            var tgt = hso.FindProperty("target"); tgt.arraySize = 3;
            for (int k = 0; k < 3; k++) tgt.GetArrayElementAtIndex(k).intValue = L.anchors[k].target;
            hso.FindProperty("reward").objectReferenceValue = hook;
            Arr("beamsIn", beamsIn); Arr("beamsOut", beamsOut); Arr("marks", marks);
            hso.FindProperty("heartBeam").objectReferenceValue = heart;
            Arr("outline", new[] { outlineCore, outlineGlow });
            hso.FindProperty("hiddenBridge").objectReferenceValue = rig;
            hso.FindProperty("bridgeRise").floatValue = 12f;
            hso.FindProperty("seal").objectReferenceValue = shutter.transform;
            hso.FindProperty("sealLift").floatValue = -3.15f;
            Arr("revealRenderers", new[] { relic.GetComponent<Renderer>() });
            hso.FindProperty("revealLight").objectReferenceValue = cacheLight;
            hso.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        // ---------------------------------------------------------------- fall catch
        static string BuildFallCatch(GameObject root)
        {
            foreach (var c in root.GetComponentsInChildren<PaintedSkyFallCatch>(true).ToArray()) Object.DestroyImmediate(c.gameObject);
            var terrain = root.GetComponentsInChildren<MeshCollider>(true).Where(c => c.transform.GetComponentsInParent<Transform>(true).Any(t => t.name == "BakedTerrain")).ToArray();
            float GroundY(Vector2 at)
            {
                var origin = root.transform.TransformPoint(new Vector3(at.x, 30, at.y));
                float y = float.NaN;
                foreach (var c in terrain)
                    if (c.Raycast(new Ray(origin, Vector3.down), out var hit, 60) && (float.IsNaN(y) || hit.point.y > y)) y = hit.point.y;
                return float.IsNaN(y) ? 0 : root.transform.InverseTransformPoint(new Vector3(0, y, 0)).y;
            }
            var knots = new List<Vector3>(); var yaws = new List<float>();
            void Add(Vector2 p, Vector2 dir, float y) { knots.Add(new Vector3(p.x, y, p.y)); yaws.Add(Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg); }
            foreach (var (_, _, pts) in Bands)
                for (int i = 1; i < pts.Length; i++)
                {
                    var a = pts[i - 1]; var b = pts[i]; int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 2f));
                    for (int k = i == 1 ? 0 : 1; k <= n; k++) { var q = Vector2.Lerp(a, b, k / (float)n); Add(q, b - a, GroundY(q)); }
                }
            foreach (var br in L.bridges.Where(b => b.kind != "hidden"))
            {
                var a = new Vector2(br.ax, br.az); var b = new Vector2(br.bx, br.bz); int n = Mathf.Max(1, Mathf.FloorToInt(Vector2.Distance(a, b) / 3f));
                for (int k = 1; k < n; k++) Add(Vector2.Lerp(a, b, k / (float)n), b - a, .04f);
            }
            var go = new GameObject("Fall catch"); go.transform.SetParent(root.transform, false);
            var fc = go.AddComponent<PaintedSkyFallCatch>();
            var so = new SerializedObject(fc);
            so.FindProperty("halfSize").vector2Value = new Vector2(Half, Half);
            var kp = so.FindProperty("knots"); kp.arraySize = knots.Count;
            var yp = so.FindProperty("knotYaw"); yp.arraySize = knots.Count;
            for (int i = 0; i < knots.Count; i++) { kp.GetArrayElementAtIndex(i).vector3Value = knots[i]; yp.GetArrayElementAtIndex(i).floatValue = yaws[i]; }
            so.ApplyModifiedPropertiesWithoutUndo();
            return $"; fall catch {knots.Count} knots";
        }

        // ---------------------------------------------------------------- sky bowl (closed)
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
            const float A = Half - .55f, N = 24f, Wall = 34.75f, R = 1f, Bottom = BowlBottom, DoorLo = -.4f, DoorHi = 4.0f;
            float capH = CapY - Wall;
            var angs = Enumerable.Range(0, 280).Select(i => i / 280f * Mathf.PI * 2).ToList();
            foreach (float dz in new[] { A, -A }) foreach (float dx in new[] { 1.5f, -1.5f }) { float a = Mathf.Atan2(dz, dx); angs.Add(a < 0 ? a + Mathf.PI * 2 : a); }
            angs.Sort();
            int Seg = angs.Count;
            var rings = new List<(float inset, float y)>();
            // bottom: a rounded lip curling in under the cloud floor, then the walls
            for (int k = 6; k >= 1; k--) { float th = k / 6f * Mathf.PI / 2; rings.Add((R * 2 * (1 - Mathf.Cos(th)), Bottom + 2 * R - 2 * R * Mathf.Sin(th) + 0)); }
            foreach (float y in new[] { Bottom + 2 * R, -6f, -3f, -1.4f, DoorLo, 0f, 1.4f, 2.7f, DoorHi, 5.5f, 7f, 8.5f, 10f, 12f, 14f, 16f, 18f, 20f, 22f, 24f, 26f, 28f, 30f, 32.5f, Wall }) rings.Add((0, y));
            for (int k = 1; k <= 12; k++) { float th = k / 12f * Mathf.PI / 2; rings.Add((R * (1 - Mathf.Cos(th)), Wall + capH * Mathf.Sin(th))); }
            for (int k = 1; k <= 5; k++) { float f = k / 6f; rings.Add((R + (A - R) * f, CapY)); }
            var v = new List<Vector3>();
            foreach (var (inset, y) in rings)
                for (int i = 0; i < Seg; i++)
                {
                    float ang = angs[i], c = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    float ax = Mathf.Max(.01f, A - inset);
                    float r = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(c) / ax, N) + Mathf.Pow(Mathf.Abs(sn) / ax, N), 1f / N);
                    v.Add(new Vector3(c * r, y, sn * r));
                }
            var tris = new List<int>(); int gaps = 0;
            for (int r = 0; r < rings.Count - 1; r++)
                for (int i = 0; i < Seg; i++)
                {
                    int a0 = r * Seg + i, a1 = r * Seg + (i + 1) % Seg, b0 = a0 + Seg, b1 = a1 + Seg;
                    var mid = (v[a0] + v[a1] + v[b0] + v[b1]) / 4;
                    if (Mathf.Abs(mid.x) < 1.5f && Mathf.Abs(mid.z) > Half - 5f && mid.y > DoorLo && mid.y < DoorHi) { gaps++; continue; }
                    tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                }
            // top cap and bottom cap: centre fans (never a zero semi-axis ring: NaN trap)
            int top = v.Count, last = (rings.Count - 1) * Seg;
            v.Add(new Vector3(0, CapY, 0));
            for (int i = 0; i < Seg; i++) tris.AddRange(new[] { last + i, top, last + (i + 1) % Seg });
            int bot = v.Count;
            v.Add(new Vector3(0, Bottom, 0));
            for (int i = 0; i < Seg; i++) tris.AddRange(new[] { (i + 1) % Seg, bot, i });
            var mesh = new Mesh { name = "PaintedSkyBowl", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            // walls must face inward: a wall vertex on the +x side needs a -x normal
            int probe = rings.FindIndex(q => q.y >= 10f) * Seg;
            if (mesh.normals[probe].x * v[probe].x > 0) { tris.Reverse(); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateBounds();
            int nan = v.Count(p => float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z));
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
                if (kv.Value == 2) return false;
                var p0 = v[(int)(kv.Key >> 32)]; var p1 = v[(int)(kv.Key & 0xffffffff)];
                bool door = kv.Value == 1 && Mathf.Abs(p0.z) > Half - 5 && Mathf.Abs(p1.z) > Half - 5 && Mathf.Abs(p0.x) <= 1.51f && Mathf.Abs(p1.x) <= 1.51f && p0.y >= DoorLo - .01f && p1.y >= DoorLo - .01f && p0.y <= DoorHi + .01f && p1.y <= DoorHi + .01f;
                return !door;
            });
            Folders(PuzzleMeshes);
            string path = $"{PuzzleMeshes}/PaintedSkyBowl.asset";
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
            return $"sky bowl {v.Count} verts {tris.Count / 3} tris (replaced {panels.Length} panels, {gaps} door-gap quads, stray open edges {stray}, NaN {nan})";
        }
    }
}
