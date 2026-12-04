using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-1f: hero rock meshes modelled in Blender (Art/.../Meshes/Blender/*.py, headless, FBX next to each script) placed
    /// by the tool, never by hand. Each FBX is modelled in a nominal box (x width, y height, z length after import);
    /// BlenderMass normalises it into the same oriented placement box the procedural StrataMass used (same box collider,
    /// every vertex inside it: camera clipping rule) and CONFORMS the foot to the local ground: the buried ring sits under
    /// the lowest ground, the talus/scree apron spans ground -0.3 m .. ground + rise at every vertex, so the contact line
    /// follows a cross-slope instead of meeting it as a rounded tip (ER-49).
    public static partial class ForgottenGroveGreybox
    {
        public const string BlenderMeshes = Art + "/Meshes/Blender";
        const float BlenderFoot = .12f;   // must match grove_rock_lib.FOOT

        static readonly string[] RimPieces = { "RimRock_A", "RimRock_B", "RimRock_C", "RimRock_D" };
        // B5b-3 (ER-49): the egg-shaped InletPillar_* still read as hanging; InletButtress_* only ever narrow upwards.
        static readonly string[] InletPieces = { "InletButtress_1", "InletButtress_2" };

        static readonly Dictionary<string, (Vector3[] v, int[] t, Bounds b)> blenderCache = new();

        /// Makes the Blender FBX files readable (CPU vertex access for the bake) and material-free; returns the problems.
        public static string PrepareBlenderMeshes()
        {
            blenderCache.Clear();
            var log = new System.Text.StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { BlenderMeshes }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not ModelImporter mi) continue;
                bool dirty = false;
                if (!mi.isReadable) { mi.isReadable = true; dirty = true; }
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
                if (mi.globalScale != 1 || !mi.useFileScale) { mi.globalScale = 1; mi.useFileScale = true; dirty = true; }
                if (dirty) { mi.SaveAndReimport(); log.AppendLine("reimported " + path); }
            }
            return log.ToString();
        }

        static (Vector3[] v, int[] t, Bounds b) BlenderMesh(string piece)
        {
            if (blenderCache.TryGetValue(piece, out var hit)) return hit;
            string path = $"{BlenderMeshes}/{piece}.fbx";
            UnityEngine.Mesh mesh = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is UnityEngine.Mesh m) { mesh = m; break; }
            if (!mesh) throw new InvalidOperationException("Blender mesh missing: " + path + " (run its .py in Blender)");
            // The FBX root node may carry a rotation/scale; bake it so the mesh is Y-up in metres.
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var mf = go.GetComponentInChildren<MeshFilter>();
            var m4 = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            var v = mesh.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = m4.MultiplyPoint3x4(v[i]);
            var t = mesh.triangles;
            if (m4.determinant < 0) for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            var b = new Bounds(v[0], Vector3.zero);
            foreach (var p in v) b.Encapsulate(p);
            return blenderCache[piece] = (v, t, b);
        }

        /// Places a Blender rock in the oriented box (w across, l along, base .45 m under the lowest ground, top as given).
        static void BlenderMass(MeshBuilder mb, Func<float, float, float> H, string name, string piece, bool mirror, Vector3 c, float yaw,
            float w, float l, float top, float rise, int seed, Transform parent, List<string> grounding, bool collider = true,
            float minBase = float.MinValue)
        {
            // minBase: a spanning mass (collar rock bridge) rests on its neighbours, never on the ground under it.
            if (minBase > float.MinValue) { var h0 = H; H = (x, z) => Mathf.Max(h0(x, z), minBase + .45f); }
            var (lo, hi) = Footprint(H, c, yaw, w, l);
            float baseY = lo - .45f, height = top - baseY;
            grounding.Add(string.Join(",", name, F(baseY), F(lo), F(hi), F(top), F(lo - baseY)));
            var (src, tri, b) = BlenderMesh(piece);
            var r = Quaternion.Euler(0, yaw, 0);
            var layers = new List<float> { 0 };
            for (int k = 0; layers[^1] < height + 2; k++) layers.Add(layers[^1] + .7f + .9f * Hash1(seed * 31 + k));
            int start = mb.V.Count;
            foreach (var p in src)
            {
                float nx = (p.x - b.center.x) / b.size.x, nz = (p.z - b.center.z) / b.size.z, h = (p.y - b.min.y) / b.size.y;
                if (mirror) nz = -nz;
                var off = r * new Vector3(nx * w, 0, nz * l);
                float g = H(c.x + off.x, c.z + off.z);
                float footTop = Mathf.Min(g + rise, top - .4f);
                float y;
                if (h < .02f) y = Mathf.Lerp(baseY, g - .3f, h / .02f);
                else if (h < BlenderFoot) y = Mathf.Lerp(g - .3f, footTop, (h - .02f) / (BlenderFoot - .02f));
                else y = Mathf.Lerp(footTop, top, (h - BlenderFoot) / (1 - BlenderFoot));
                y = Mathf.Clamp(y, baseY, top);
                mb.V.Add(new Vector3(c.x + off.x, y, c.z + off.z) + Bake);
                // Strata colour bands by height above the base, moss on the apron and the crown (same palette as StrataMass).
                float yy = y - baseY;
                int k2 = Mathf.Max(0, layers.FindLastIndex(q => q <= yy));
                var band = Color.Lerp(new Color(.98f, .90f, .76f), new Color(.80f, .76f, .70f), Hash1(seed * 13 + k2));
                float moss = SS(1.4f, 0f, y - g) * .8f + .6f * SS(height - .9f, height, yy);
                band = Color.Lerp(band, new Color(.55f, .66f, .42f), Mathf.Clamp01(moss) * .55f);
                // B5b-1f review: a dark "damp" contact band read as a cast shadow under a hovering rock (west inlet); the
                // contact now fades into mossy earth close to the grass value, so the foot reads as growing out of the bank.
                band = Color.Lerp(band, new Color(.58f, .62f, .40f), .5f * SS(.6f, -.2f, y - g));
                band.a = 1;
                mb.C.Add(band);
            }
            for (int i = 0; i < tri.Length; i += 3)
            {
                if (mirror) mb.T.AddRange(new[] { start + tri[i], start + tri[i + 2], start + tri[i + 1] });
                else mb.T.AddRange(new[] { start + tri[i], start + tri[i + 1], start + tri[i + 2] });
            }
            if (!collider) return;
            var col = new GameObject(name);
            col.transform.SetParent(parent, false);
            col.transform.SetLocalPositionAndRotation(new Vector3(c.x, baseY, c.z) + Bake + Vector3.up * height * .5f, r);
            col.AddComponent<BoxCollider>().size = new Vector3(w, height, l);
        }

        /// Diagnostic: the PrepareLook ground function H at room points "x,z;x,z;..." (from the saved GrovePlan).
        public static string GroundAt(string points)
        {
            var plan = AssetDatabase.LoadAssetAtPath<Shirel.EchoRealms.Geometry.EchoBakePlan>(LookSources + "/GrovePlan.asset");
            var field = new Shirel.EchoRealms.Baking.EchoBakeField(plan);
            var sb = new System.Text.StringBuilder();
            foreach (var s in points.Split(';'))
            {
                var p = Array.ConvertAll(s.Split(','), v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
                sb.Append(s).Append(" H=").Append(Height(field, p[0], p[1]).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(" | ");
            }
            return sb.ToString();
        }

        /// Inspection shot of the built candidate from any pose ("x,y,z,tx,ty,tz" in room coordinates, like LookViews).
        public static string DebugShot(string version, string name, string pose, string output) => DebugShot(version, name, pose, output, "");

        /// keep: comma tokens; when set, only renderers whose own name contains a token stay visible.
        public static string DebugShot(string version, string name, string pose, string output, string keep)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/{version}/Studio_Room.prefab");
            var p = Array.ConvertAll(pose.Split(','), s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture));
            var views = new[] { View(name, new Vector3(p[0], p[1], p[2]), new Vector3(p[3], p[4], p[5]), 60) };
            System.IO.Directory.CreateDirectory(output);
            return string.Join("\n", RoomStudioTools.Capture(prefab, views, output, "dbg", false, null, (u, inst) =>
            {
                var tokens = (keep ?? "").Split(',').Select(t => t.Trim()).Where(t => t.Length > 0).ToArray();
                if (tokens.Length == 0) return;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) r.enabled = tokens.Any(t => r.name.Contains(t));
            }) ?? new string[0]);
        }

        /// The overlook gallery parapet as a Blender mesh fitted to the old block (same box collider), saved as a prefab piece.
        static RoomStudioTools.Piece BlenderParapet(string name, Func<float, float, float> H, List<string> grounding, Vector3 c, float yaw,
            float sx, float sz, float top, string material)
        {
            var (lo, hi) = Footprint(H, c, yaw, sx, sz);
            float baseY = lo - .35f, height = top - baseY;
            grounding.Add(string.Join(",", name, F(baseY), F(lo), F(hi), F(top), F(lo - baseY)));
            var (src, tri, b) = BlenderMesh("OverlookParapet");
            var v = new Vector3[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var p = src[i];
                v[i] = new Vector3((p.x - b.center.x) / b.size.x * sx, ((p.y - b.min.y) / b.size.y - .5f) * height, (p.z - b.center.z) / b.size.z * sz);
            }
            var mesh = new UnityEngine.Mesh { name = "GalleryParapet" };
            mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, Meshes + "/GalleryParapet.asset");
            var root = new GameObject(name);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = root.AddComponent<MeshRenderer>();
            mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(material);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            root.AddComponent<BoxCollider>().size = new Vector3(sx, height, sz);
            string path = Prefabs + "/GalleryParapet.prefab";
            SavePrefab(root, path);
            return new RoomStudioTools.Piece { kind = "prefab", name = name, asset = path, position = new Vector3(c.x, (top + baseY) / 2, c.z),
                rotation = new Vector3(0, yaw, 0), size = Vector3.one };
        }
    }
}
