using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shirel.EchoRealms.Grove
{
    /// B5b-2 Forgotten Grove v02 additions:
    ///  * joined collar surround placement (CollarSurround.fbx, real metres) and the two tree atlases (Step 0);
    ///  * ApplyB5b2 (called from PostBuild): survey stone + face-conforming reveal panel, the shrine (TempleRoomAction latch,
    ///    GroveShrine slab/niche), and the room-local ambience (GroveAmbience) with their audio sources;
    ///  * LeakCheck: the ambience gain and 3D emitter attenuation at sample points in and beyond the doorways (CSV).
    public static partial class ForgottenGroveGreybox
    {
        const string B5b2Group = "B5b2 Survey and Shrine";
        const string AudioFolder = Art + "/Audio";
        const string TexFolder = Art + "/Textures";
        static readonly Vector3 StoneAt = new(-29.0f, 0, 12.75f); // B6: +0.25 m north, the wider 1.0 m block crossed the shrine-track band (validate terrain_collision_continuity)
        const float PanelZ0 = 9.3f, PanelZ1 = 12.9f, PanelY0 = 1.9f, PanelY1 = 5.4f;

        // ------------------------------------------------------------------ Step 0b: joined collar surround
        /// Places CollarSurround (modelled in metres: x across, y up, +z outward in the Blender build) at one collar.
        /// Doorway stays as modelled (|x| < 2.9 below 4.05 m). Above 4.05 m the height is scaled so the crown stays under
        /// the old cliff box tops, and every vertex is clamped into the old cliff/bridge boxes (whose colliders remain).
        static void SurroundMass(MeshBuilder mb, Func<float, float, float> H, string name, int side, float zc, float[] cliffTops,
            float bridgeTop, int seed, List<string> grounding)
        {
            var (src, tri, b) = BlenderMesh("CollarSurround");
            float zs = 0; int n = 0;
            foreach (var p in src) if (Mathf.Abs(p.x) < 2 && p.y > 6) { zs += p.z; n++; }
            float outSign = n > 0 && zs / n < 0 ? -1 : 1;
            float sx = side, sz = side * outSign;
            bool flip = sx * sz < 0;
            var (loW, _) = Footprint(H, new Vector3(-6.2f, 0, zc), 0, 6.6f, 2.5f);
            var (loE, _) = Footprint(H, new Vector3(6.2f, 0, zc), 0, 6.6f, 2.5f);
            float baseY = Mathf.Min(loW, loE) - .45f;
            var (lo, hi) = Footprint(H, new Vector3(0, 0, zc), 0, 19f, 2.5f);
            float crown = Mathf.Min(cliffTops[0], cliffTops[1]) - .03f;
            float yScale = (crown - 4.05f) / Mathf.Max(.1f, b.max.y - 4.05f);
            grounding.Add(string.Join(",", name, F(baseY), F(lo), F(hi), F(crown), F(lo - baseY)));
            var layers = new List<float> { 0 };
            for (int k = 0; layers[^1] < crown - baseY + 2; k++) layers.Add(layers[^1] + .7f + .9f * Hash1(seed * 31 + k));
            int start = mb.V.Count;
            foreach (var p in src)
            {
                float x = Mathf.Clamp(p.x * sx, -9.5f, 9.5f);
                float along = p.z * outSign;                     // + = outward
                bool overDoor = Mathf.Abs(x) < 3.1f && p.y >= 4.05f;
                along = overDoor ? Mathf.Clamp(along, -.4f, 1.2f) : Mathf.Clamp(along, -1.25f, 1.25f);
                float z = zc + side * along;
                float y = p.y < 4.05f ? p.y : 4.05f + (p.y - 4.05f) * yScale;
                float top = Mathf.Abs(x) < 3.1f ? bridgeTop : cliffTops[x < 0 ? 0 : 1];
                y = Mathf.Clamp(y, baseY, top);
                mb.V.Add(new Vector3(x, y, z) + Bake);
                float g = H(x, z), yy = y - baseY, height = crown - baseY;
                int k2 = Mathf.Max(0, layers.FindLastIndex(q => q <= yy));
                var band = Color.Lerp(new Color(.98f, .90f, .76f), new Color(.80f, .76f, .70f), Hash1(seed * 13 + k2));
                float moss = SS(1.4f, 0f, y - g) * .8f + .6f * SS(height - .9f, height, yy);
                band = Color.Lerp(band, new Color(.55f, .66f, .42f), Mathf.Clamp01(moss) * .55f);
                band = Color.Lerp(band, new Color(.58f, .62f, .40f), .5f * SS(.6f, -.2f, y - g));
                band.a = 1;
                mb.C.Add(band);
            }
            for (int i = 0; i < tri.Length; i += 3)
            {
                if (flip) mb.T.AddRange(new[] { start + tri[i], start + tri[i + 2], start + tri[i + 1] });
                else mb.T.AddRange(new[] { start + tri[i], start + tri[i + 1], start + tri[i + 2] });
            }
        }

        // ------------------------------------------------------------------ Step 0a: tree atlases
        const int LeafCell = 1024, BarkCell = 512, AtlasPad = 16;
        static string AtlasFolder => Mats + "/Atlas";

        /// Builds TreeLeavesAtlas (3x2 x 1024, look tints baked in linear space) and TreeBarkAtlas (3x2 x 512) once (delete the
        /// PNGs to rebuild) and the two shared materials Leaves_Atlas / Bark_Atlas, copied from the Deciduous look materials.
        static void EnsureTreeAtlas(Dictionary<string, Material> d)
        {
            if (!AssetDatabase.IsValidFolder(AtlasFolder)) AssetDatabase.CreateFolder(Mats, "Atlas");
            var looks = TreeLooks();
            var leaves = BuildAtlas("TreeLeavesAtlas", looks.Select(l => (FL + "/Textures/" + l.leaves, l.tint)).ToArray(), LeafCell, true);
            var bark = BuildAtlas("TreeBarkAtlas", looks.Select(l => (FL + "/Textures/" + l.bark, Color.white)).ToArray(), BarkCell, false);
            d["Leaves_Atlas"] = AtlasMaterial("Leaves_Atlas", d["Leaves_Deciduous"], leaves);
            d["Bark_Atlas"] = AtlasMaterial("Bark_Atlas", d["Bark_Deciduous"], bark);
        }

        static Material AtlasMaterial(string name, Material template, Texture2D tex)
        {
            string path = Mats + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(template) { name = name }; AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(template);
            m.shader = template.shader;
            m.enableInstancing = true;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D BuildAtlas(string name, (string path, Color tint)[] cells, int cell, bool alpha)
        {
            string png = AtlasFolder + "/" + name + ".png";
            if (!File.Exists(png))
            {
                int w = 3 * cell, h = 2 * cell, inner = cell - 2 * AtlasPad;
                var px = new Color32[w * h];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(128, 128, 128, 0);
                for (int c = 0; c < cells.Length; c++)
                {
                    var src = ReadableCopy(Load<Texture2D>(cells[c].path));
                    var tint = cells[c].tint.linear;
                    int ox = (c % 3) * cell, oy = (c / 3) * cell;
                    for (int y = 0; y < cell; y++)
                    {
                        float v = Mathf.Clamp01((y - AtlasPad + .5f) / inner);
                        for (int x = 0; x < cell; x++)
                        {
                            float u = Mathf.Clamp01((x - AtlasPad + .5f) / inner);
                            var s = src.GetPixelBilinear(u, v);
                            var lin = s.linear;
                            var o = new Color(lin.r * tint.r, lin.g * tint.g, lin.b * tint.b).gamma;
                            px[(oy + y) * w + ox + x] = new Color(o.r, o.g, o.b, s.a);
                        }
                    }
                    UnityEngine.Object.DestroyImmediate(src);
                }
                var atlas = new Texture2D(w, h, TextureFormat.RGBA32, false);
                atlas.SetPixels32(px);
                File.WriteAllBytes(png, atlas.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(atlas);
                AssetDatabase.ImportAsset(png);
            }
            var ti = (TextureImporter)AssetImporter.GetAtPath(png);
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.mipmapEnabled = true;
            ti.npotScale = TextureImporterNPOTScale.None; ti.maxTextureSize = 4096; ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = alpha; ti.mipMapsPreserveCoverage = alpha; ti.alphaTestReferenceValue = .45f;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(png);
        }

        /// GPU blit copy of a (non-readable, compressed) texture: sRGB bytes in, sRGB bytes out.
        static Texture2D ReadableCopy(Texture2D src)
        {
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, false);
            t.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        /// Remaps the tree mesh's uv0 (all within [0,1]) into its look's atlas cell: leaf submesh -> leaves atlas, others -> bark.
        static void AtlasTreeMesh(UnityEngine.Mesh mesh, string look, int leaf)
        {
            int idx = Array.FindIndex(TreeLooks(), l => l.name == look);
            var uv = new List<Vector2>(); mesh.GetUVs(0, uv);
            var leafSet = leaf >= 0 ? new HashSet<int>(mesh.GetIndices(leaf)) : new HashSet<int>();
            var barkSet = new HashSet<int>();
            for (int s = 0; s < mesh.subMeshCount; s++) if (s != leaf) foreach (var i in mesh.GetIndices(s)) barkSet.Add(i);
            int shared = leafSet.Count(barkSet.Contains);
            if (shared > 0) Debug.LogWarning($"[B5b2 atlas] {mesh.name}: {shared} vertices shared by leaf and bark submeshes (mapped as leaf)");
            for (int i = 0; i < uv.Count; i++)
            {
                bool isLeaf = leafSet.Contains(i);
                int cell = isLeaf ? LeafCell : BarkCell, inner = cell - 2 * AtlasPad;
                float ox = (idx % 3) * cell + AtlasPad, oy = (idx / 3) * cell + AtlasPad;
                uv[i] = new Vector2((ox + Mathf.Clamp01(uv[i].x) * inner) / (3f * cell), (oy + Mathf.Clamp01(uv[i].y) * inner) / (2f * cell));
            }
            mesh.SetUVs(0, uv);
            EditorUtility.SetDirty(mesh);
        }

        // ------------------------------------------------------------------ Steps 1-3: survey stone, shrine, ambience
        public static string ApplyB5b2(GameObject root, string folder)
        {
            var log = new StringBuilder("B5b2:");
            var old = root.transform.Find(B5b2Group);
            if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
            string meshFolder = folder + "/Bake/B5b2";
            if (!AssetDatabase.IsValidFolder(meshFolder)) AssetDatabase.CreateFolder(folder + "/Bake", "B5b2");
            Physics.SyncTransforms();
            var physics = root.scene.GetPhysicsScene();

            var group = new GameObject(B5b2Group).transform;
            group.SetParent(root.transform, false);

            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(Mats + "/" + n + ".mat") ?? throw new InvalidOperationException("material " + n);
            var masonry = M("Masonry"); var stoneProp = M("StoneProp"); var bars = M("IronBars");
            var record = B5b2Material("ShrineRecord", stoneProp, TexFolder + "/ShrineSurveyRecord.png", 1.15f);
            var gaugeStrip = B5b2Material("ShrineGauge", stoneProp, TexFolder + "/ShrineGaugeStrip.png", 1.15f);
            var slabMat = B5b2Material("ShrineSlab", stoneProp, TexFolder + "/ShrineSlab.png", 1.0f);
            var dressed = B5b2Material("ShrineDressed", stoneProp, TexFolder + "/ShrineDressed.png", 1.0f);
            var water = UnlitMaterial("ShrineGaugeWater", new Color(.05f, .09f, .11f));
            var reveal = RevealMaterial();

            float Ground(float x, float z)
            {
                // Terrain tiles only (the studio shell ceiling and props sit above).
                var hits = new RaycastHit[32];
                int nh = physics.Raycast(new Vector3(x, 40, z), Vector3.down, hits, 80, ~0, QueryTriggerInteraction.Ignore);
                var best = hits.Take(nh).Where(h => h.collider.name.StartsWith("Tile_")).OrderBy(h => h.distance).FirstOrDefault();
                return best.collider ? best.point.y : 0;
            }

            // ---- reveal panel: grid conforming to the rock face behind the inlet (terrain tiles only), 5 cm proud.
            int cols = 19, rows = 15;
            var verts = new Vector3[cols * rows]; var uvs = new Vector2[cols * rows];
            int misses = 0; float minX = 0, maxX = -99;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    float z = Mathf.Lerp(PanelZ0, PanelZ1, c / (cols - 1f)), y = Mathf.Lerp(PanelY0, PanelY1, r / (rows - 1f));
                    var origin = new Vector3(-28f, y, z);
                    var hits = new RaycastHit[16];
                    int nh = physics.Raycast(origin, Vector3.left, hits, 16f, ~0, QueryTriggerInteraction.Ignore);
                    var best = hits.Take(nh).Where(h => h.collider.name.StartsWith("Tile_")).OrderBy(h => h.distance).FirstOrDefault();
                    Vector3 p;
                    if (best.collider) p = best.point + best.normal * .05f;
                    else { misses++; p = new Vector3(-34f, y, z); }
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    verts[r * cols + c] = p;
                    uvs[r * cols + c] = new Vector2(z - PanelZ0, y - PanelY0);
                }
            var tris = new List<int>();
            for (int r = 0; r < rows - 1; r++)
                for (int c = 0; c < cols - 1; c++)
                {
                    int a = r * cols + c, b = a + 1, d = a + cols, e = d + 1;
                    tris.AddRange(new[] { a, d, b, b, d, e });
                }
            var panelMesh = new UnityEngine.Mesh { name = "B5b2_RevealPanel" };
            panelMesh.SetVertices(verts); panelMesh.SetUVs(0, uvs); panelMesh.SetTriangles(tris, 0);
            panelMesh.RecalculateNormals(); panelMesh.RecalculateBounds();
            panelMesh = SaveMesh(panelMesh, meshFolder + "/B5b2_RevealPanel.asset");
            log.Append($" panel misses {misses}, x {F(minX)}..{F(maxX)};");

            // ---- survey stone: four walls around a pit, a dark sighting plate that drops 0.25 m into it.
            float g = Ground(StoneAt.x, StoneAt.z);
            var stone = new GameObject("Survey stone").transform;
            stone.SetParent(group, false);
            stone.localPosition = new Vector3(StoneAt.x, g, StoneAt.z);
            stone.localRotation = Quaternion.Euler(0, 8, 0);
            var body = stone.gameObject.AddComponent<BoxCollider>();
            // B6: the bollard read as a dark bin from the follow camera; it is now a squat pale block (head 0.64 m, 1.04 m
            // square at the ground) with a moss cap. Collider follows: -0.15 .. 0.65 m, 1.0 m square.
            body.center = new Vector3(0, .25f, 0); body.size = new Vector3(1.0f, .8f, 1.0f);
            // B5b-3: the four masonry boxes became one Blender survey bollard (SurveyStone.fbx: tapered chamfered shaft,
            // chipped arrises, cut staff-gauge marks facing the path, plate pocket in the head, scree, mossy foot).
            // The plate sits 2 cm proud of the head (SURVEY_HEAD 0.64 in grove_b5b3.py).
            B5b3Piece("Survey stone body", stone, "SurveyStone", Vector3.zero, B5b3StoneMaterial(), meshFolder, StoneColour);
            // B6: pale dressed plate with a dark iron sight bar (was a dark plate: the head read as a lid).
            var plate = Box("Survey sighting plate", stone, new Vector3(0, SurveyHead - .02f, 0), new Vector3(.40f, .08f, .40f), stoneProp).transform;
            Box("Survey plate sight bar", plate, new Vector3(0, .9f, 0), new Vector3(.12f, .8f, .9f), bars);   // child: local units of the plate
            var panel = new GameObject("Survey reveal panel");
            panel.transform.SetParent(group, false);
            panel.AddComponent<MeshFilter>().sharedMesh = panelMesh;
            var pr = panel.AddComponent<MeshRenderer>(); pr.sharedMaterial = reveal;
            pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false; pr.enabled = false;
            var press = Sfx(stone, "Survey press sound", stone.localPosition + Vector3.up * SurveyHead, "survey_plate_press.wav", .9f, 10);
            var ripple = Sfx(panel.transform, "Survey ripple sound", new Vector3(-31.6f, 3.3f, 11.2f), "survey_reveal_ripple.wav", .55f, 10);
            var survey = stone.gameObject.AddComponent<GroveSurveyStone>();
            var sso = new SerializedObject(survey);
            sso.FindProperty("plate").objectReferenceValue = plate;
            sso.FindProperty("revealPanel").objectReferenceValue = pr;
            sso.FindProperty("pressSound").objectReferenceValue = press;
            sso.FindProperty("rippleSound").objectReferenceValue = ripple;
            sso.ApplyModifiedPropertiesWithoutUndo();
            reveal.SetVector("_Origin", new Vector4(StoneAt.z - PanelZ0, 0, 0, 0));
            log.Append($" stone ground {F(g)};");

            // ---- shrine (B5b-3): carved INTO the recess outcrop. ShrineRock.fbx is one rough-cut rock around a tooled alcove
            // (x -25.2..-22.8, z 14.0..15.8, floor slab 1.56) with an arched niche in its back face; ShrineArch.fbx is the
            // dressed lining (sill, jambs, voussoirs + keystone). The studio recess slabs keep their validated colliders but
            // stop rendering. Niche opening: x -24.72..-23.28, sill 2.10, springing 3.00, crown 3.72; back at z 16.56.
            var shrine = new GameObject("Grove shrine").transform;
            shrine.SetParent(group, false);
            var studio = root.transform.Find("Studio Design");
            foreach (var n in new[] { "Recess back slab", "Recess side slab west", "Recess side slab east", "Recess capstone" })
            {
                var t = studio ? studio.Find(n) : null;
                if (t && t.TryGetComponent<MeshRenderer>(out var hr)) { hr.enabled = false; log.Append($" hid {n};"); }
                else log.Append($" MISSING {n};");
            }
            var shrineOrigin = new Vector3(-24, 0, 15.6f);
            B5b3Piece("Shrine recess rock", shrine, "ShrineRock", shrineOrigin, M("RockStrata"), meshFolder, RockColour);
            B5b3Piece("Shrine arch lining", shrine, "ShrineArch", shrineOrigin, dressed, meshFolder, null);
            // Collision for the carved face around the niche (the rock mesh only ever retreats inside these and the slabs).
            ColliderBox("Shrine face sill", shrine, new Vector3(-24, 1.83f, 16.18f), new Vector3(2.4f, .54f, .76f));
            ColliderBox("Shrine face jamb west", shrine, new Vector3(-24.96f, 3.1f, 16.18f), new Vector3(.48f, 2.0f, .76f));
            ColliderBox("Shrine face jamb east", shrine, new Vector3(-23.04f, 3.1f, 16.18f), new Vector3(.48f, 2.0f, .76f));
            ColliderBox("Shrine face head", shrine, new Vector3(-24, 3.91f, 16.18f), new Vector3(1.44f, .38f, .76f));
            var niche = new List<Renderer>
            {
                Box("Shrine niche back", shrine, new Vector3(-24, 2.9f, 16.54f), new Vector3(1.5f, 1.66f, .04f), dressed),
                Box("Shrine niche floor", shrine, new Vector3(-24, 2.105f, 16.13f), new Vector3(1.44f, .02f, .84f), dressed),
            };
            // The reward reads from the follow camera: a larger record tablet, propped and tilted toward the alcove.
            var tablet = Box("Shrine survey record", shrine, new Vector3(-24.18f, 2.58f, 16.4f), new Vector3(.84f, .58f, .05f), record);
            tablet.transform.localRotation = Quaternion.Euler(-12, 0, 0);
            niche.Add(tablet);
            niche.Add(Box("Shrine water gauge rule", shrine, new Vector3(-23.5f, 2.62f, 16.44f), new Vector3(.12f, .9f, .05f), gaugeStrip));
            var column = Box("Shrine water gauge column", shrine, new Vector3(-23.38f, 2.45f, 16.42f), new Vector3(.05f, .5f, .05f), water);
            Box("Shrine water gauge glass", shrine, new Vector3(-23.38f, 2.62f, 16.42f), new Vector3(.07f, .9f, .02f), bars).transform.localPosition += new Vector3(0, 0, .04f);
            // Cover slab in front of the lining (front z 15.71): covers the opening to above the crown; sinks into the slot.
            var slab = Box("Shrine cover slab", shrine, new Vector3(-24, 2.9f, 15.62f), new Vector3(1.62f, 1.72f, .1f), slabMat, true).transform;
            Box("Shrine slab slot", shrine, new Vector3(-24, 1.565f, 15.62f), new Vector3(1.7f, .01f, .14f), bars);
            // Draw-latch (B5b-3: bigger, shoulder height, on the west edge): an iron bolt through a staple on the rock across
            // the slab edge, drawn 0.25 m west into the alcove wall; the ring grip is the press face (pulls west).
            var latchGo = new GameObject("Shrine latch");
            latchGo.transform.SetParent(shrine, false);
            latchGo.transform.localPosition = new Vector3(-24.86f, 2.95f, 15.52f);
            Box("Shrine latch staple", shrine, new Vector3(-25.06f, 2.95f, 15.55f), new Vector3(.07f, .22f, .08f), bars);
            // Unscaled pivot (the TempleRoomAction moving part) so the grip is not scaled by the bolt body.
            var bolt = new GameObject("Shrine latch bolt").transform;
            bolt.SetParent(latchGo.transform, false);
            Box("Shrine latch bolt body", bolt, Vector3.zero, new Vector3(.52f, .11f, .11f), bars);
            Box("Shrine latch bolt knob", bolt, new Vector3(.25f, 0, 0), new Vector3(.06f, .17f, .15f), bars);
            Box("Shrine latch ring top", bolt, new Vector3(-.24f, .07f, -.12f), new Vector3(.05f, .05f, .14f), bars);
            Box("Shrine latch ring bottom", bolt, new Vector3(-.24f, -.13f, -.12f), new Vector3(.05f, .05f, .14f), bars);
            var grip = Box("Shrine latch grip", bolt, new Vector3(-.24f, -.03f, -.18f), new Vector3(.1f, .24f, .05f), bars).transform;
            grip.localRotation = Quaternion.LookRotation(Vector3.left);   // forward = west: the press pulls the grip west
            var action = latchGo.AddComponent<TempleRoomAction>();
            var aso = new SerializedObject(action);
            aso.FindProperty("prompt").stringValue = "Draw the latch";
            aso.FindProperty("movingPart").objectReferenceValue = bolt;
            aso.FindProperty("travel").vector3Value = new Vector3(-.25f, 0, 0);
            var faces = aso.FindProperty("pressFaces"); faces.arraySize = 1; faces.GetArrayElementAtIndex(0).objectReferenceValue = grip;
            aso.ApplyModifiedPropertiesWithoutUndo();
            var latchSound = Sfx(latchGo.transform, "Shrine latch sound", latchGo.transform.localPosition, "shrine_latch.wav", .9f, 12);
            var slabSound = Sfx(shrine, "Shrine slab sound", new Vector3(-24, 2.4f, 15.8f), "shrine_slab_sink.wav", .9f, 14);
            var gs = shrine.gameObject.AddComponent<GroveShrine>();
            var gso = new SerializedObject(gs);
            gso.FindProperty("latch").objectReferenceValue = action;
            gso.FindProperty("slab").objectReferenceValue = slab;
            gso.FindProperty("slabDrop").floatValue = 2.16f;   // B5b-3: top (3.76) ends 4 cm above the recess floor (1.56): flush
            var ns = gso.FindProperty("nicheSurfaces"); ns.arraySize = niche.Count;
            for (int i = 0; i < niche.Count; i++) ns.GetArrayElementAtIndex(i).objectReferenceValue = niche[i];
            gso.FindProperty("gaugeColumn").objectReferenceValue = column;
            gso.FindProperty("latchSound").objectReferenceValue = latchSound;
            gso.FindProperty("slabSound").objectReferenceValue = slabSound;
            gso.ApplyModifiedPropertiesWithoutUndo();

            // One-shot SFX ranges (10-14 m) keep every source silent past the room footprint (leak check: west outside x=-42).
            // ---- ambience: 2D bed + 3D stream emitters along the stream mesh, all scaled by the room-local gain.
            var amb = new GameObject("Grove ambience").transform;
            amb.SetParent(group, false);
            var bed = amb.gameObject.AddComponent<AudioSource>();
            bed.clip = Clip("grove_wind_leaves_loop.wav"); bed.loop = true; bed.playOnAwake = false; bed.spatialBlend = 0; bed.volume = 0; bed.dopplerLevel = 0;
            var streamPts = StreamPoints(root);
            var emitters = new List<AudioSource>();
            for (int i = 0; i < streamPts.Count; i++)
            {
                var e = Sfx(amb, "Stream emitter " + (i + 1), streamPts[i], "grove_stream_loop.wav", 0, 14);
                e.loop = true; e.minDistance = 2;
                emitters.Add(e);
            }
            var ga = amb.gameObject.AddComponent<GroveAmbience>();
            var aso2 = new SerializedObject(ga);
            aso2.FindProperty("bed").objectReferenceValue = bed;
            var em = aso2.FindProperty("emitters"); em.arraySize = emitters.Count;
            for (int i = 0; i < emitters.Count; i++) em.GetArrayElementAtIndex(i).objectReferenceValue = emitters[i];
            aso2.ApplyModifiedPropertiesWithoutUndo();
            log.Append($" stream emitters {emitters.Count} at {string.Join(" ", streamPts.Select(p => $"({F(p.x)},{F(p.z)})"))}");
            return log.ToString();
        }

        /// Re-runs only the B5b2 group on an already post-built candidate (PostBuild itself expects a fresh Studio build).
        public static string ReapplyB5b2(string version)
        {
            string folder = $"Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/{version}";
            var root = PrefabUtility.LoadPrefabContents(folder + "/Studio_Room.prefab");
            try
            {
                var s = ApplyB5b2(root, folder);
                AssetDatabase.SaveAssets();
                PrefabUtility.SaveAsPrefabAsset(root, folder + "/Studio_Room.prefab");
                return s;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static List<Vector3> StreamPoints(GameObject root)
        {
            var pts = new List<Vector3>();
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!mr.sharedMaterial || mr.sharedMaterial.name != "Stream") continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                foreach (var v in mf.sharedMesh.vertices) pts.Add(root.transform.InverseTransformPoint(mr.transform.TransformPoint(v)));
            }
            if (pts.Count == 0) return new List<Vector3>();
            // Order along the stream's long axis and take three points (20/50/80 %), lifted 0.4 m above the water.
            var b = new Bounds(pts[0], Vector3.zero); foreach (var p in pts) b.Encapsulate(p);
            bool alongX = b.size.x >= b.size.z;
            var sorted = pts.OrderBy(p => alongX ? p.x : p.z).ToList();
            return new[] { .2f, .5f, .8f }.Select(q => sorted[(int)(q * (sorted.Count - 1))] + Vector3.up * .4f).ToList();
        }

        static Renderer Box(string name, Transform parent, Vector3 local, Vector3 size, Material mat, bool collider = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<UnityEngine.Mesh>("Cube.fbx");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            if (collider) go.AddComponent<BoxCollider>();
            return r;
        }

        static AudioClip Clip(string file)
        {
            string path = AudioFolder + "/" + file;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (!clip) throw new InvalidOperationException("audio missing " + path + " (run Audio/synth_grove_audio.py)");
            return clip;
        }

        static AudioSource Sfx(Transform parent, string name, Vector3 local, string file, float volume, float maxDistance)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = parent.root.TransformPoint(local);   // local = ROOM coordinates
            var a = go.AddComponent<AudioSource>();
            a.clip = Clip(file); a.playOnAwake = false; a.volume = volume; a.spatialBlend = 1; a.dopplerLevel = 0;
            a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 1; a.maxDistance = maxDistance;
            return a;
        }

        static Material B5b2Material(string name, Material template, string texPath, float brightness)
        {
            string path = Mats + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(template) { name = name }; AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(template);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetFloat("_Brightness", brightness); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Triplanar", 0);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material UnlitMaterial(string name, Color c)
        {
            string path = Mats + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (!m) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; m.SetColor("_BaseColor", c);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material RevealMaterial()
        {
            string path = Mats + "/GroveReveal.mat";
            var sh = Shader.Find("Shirel/Echo/Grove Reveal") ?? throw new InvalidOperationException("Grove Reveal shader missing");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(sh) { name = "GroveReveal" }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetVector("_Size", new Vector4(PanelZ1 - PanelZ0, PanelY1 - PanelY0, 0, 0));
            m.SetFloat("_Line", 1.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ leak check
        /// Ambience gain + 3D attenuation of every B5b2 audio source at sample points (room coordinates), as CSV.
        public static string LeakCheck(string version, string csvPath)
        {
            var path = $"Assets/_Game/Rooms/StudioDrafts/ForgottenGrove/{version}/Studio_Room.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var amb = root.GetComponentInChildren<GroveAmbience>(true);
                var sources = root.GetComponentsInChildren<AudioSource>(true);
                var pts = new (string name, Vector3 p)[]
                {
                    ("centre", new(0, 1.6f, 0)), ("survey stone", new(-28.6f, 3.1f, 11.4f)), ("shrine recess", new(-24, 3.2f, 15)),
                    ("north collar inside 6m", new(0, 1.6f, 33.4f)), ("north doorway", new(0, 1.6f, 39.4f)), ("north beyond 2m", new(0, 1.6f, 41.4f)),
                    ("north beyond 6m", new(0, 1.6f, 45.4f)), ("south doorway", new(0, 1.6f, -39.4f)), ("south beyond 2m", new(0, 1.6f, -41.4f)),
                    ("south beyond 6m", new(0, 1.6f, -45.4f)), ("west outside", new(-42, 3, 11)), ("east outside", new(42, 3, 0)),
                };
                var sb = new StringBuilder("point,x,y,z,roomGain,bed,loudestSource,loudestEffective,sumEffective\n");
                var inv = CultureInfo.InvariantCulture;
                float worstOutside = 0;
                foreach (var (name, p) in pts)
                {
                    var w = root.transform.TransformPoint(p);
                    float gain = amb ? amb.GainAt(w) : -1;
                    float sum = 0, loud = 0; string loudName = "";
                    foreach (var s in sources)
                    {
                        if (s.spatialBlend < .5f) continue;
                        float d = Vector3.Distance(s.transform.position, w);
                        float att = Mathf.Clamp01((s.maxDistance - d) / Mathf.Max(.01f, s.maxDistance - s.minDistance));
                        // Loops are scaled by the room gain; one-shot SFX play at their own volume.
                        float vol = s.loop ? (amb ? amb.EmitterVolume : 1) * gain : s.volume;
                        float eff = att * vol;
                        sum += eff;
                        if (eff > loud) { loud = eff; loudName = s.name; }
                    }
                    float bed = amb ? amb.BedVolume * gain : 0;
                    if (name.Contains("beyond") || name.Contains("outside")) worstOutside = Mathf.Max(worstOutside, bed + sum);
                    sb.Append(name).Append(',').Append(p.x.ToString("0.0", inv)).Append(',').Append(p.y.ToString("0.0", inv)).Append(',').Append(p.z.ToString("0.0", inv))
                      .Append(',').Append(gain.ToString("0.000", inv)).Append(',').Append(bed.ToString("0.000", inv)).Append(',').Append(loudName)
                      .Append(',').Append(loud.ToString("0.000", inv)).Append(',').Append(sum.ToString("0.000", inv)).Append('\n');
                }
                Directory.CreateDirectory(Path.GetDirectoryName(csvPath));
                File.WriteAllText(csvPath, sb.ToString());
                return $"leak check: {sources.Length} sources, worst outside level {worstOutside.ToString("0.000", inv)} -> {csvPath}";
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
