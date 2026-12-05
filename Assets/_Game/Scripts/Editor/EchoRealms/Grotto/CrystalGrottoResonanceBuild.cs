using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;

namespace Shirel.EchoRealms.Grotto
{
    /// B7b: builds the resonance puzzle into the candidate prefab (called by PostBuild, so every rebuild keeps it).
    /// Three resonators just past the reserve pads A/B/C (off the route bands), one commit stone on the east pool shore,
    /// the tuning stele with the target symbols on the pool's east shore, the reward hook and the player fill light.
    public static partial class CrystalGrottoBuilder
    {
        // Grotto coords. A and C sit 2.2 m past their spur ends, B 2.3 m north of the reveal path (it runs through reserve B).
        public static readonly Vector2 ResonatorA = new(13.5f, -13.45f), ResonatorB = new(-8f, 18f), ResonatorC = new(8.06f, 22.76f);
        public static readonly Vector2 CommitStone = new(6.2f, 1f), Stele = new(.8f, 8.5f), SteleFaces = new(4.2f, 7.4f);
        public static readonly int[] ResonanceTarget = { 1, 2, 0 };   // A diamond, B fork, C spire
        const string ResMeshes = Meshes + "/Resonance";

        static string BuildResonance(GameObject root)
        {
            var log = new StringBuilder();
            Folders(ResMeshes);
            var old = root.transform.Find("Resonance");
            if (old) Object.DestroyImmediate(old.gameObject);
            var oldFill = root.transform.Find("Player fill");
            if (oldFill) Object.DestroyImmediate(oldFill.gameObject);

            var terrain = root.GetComponentsInChildren<MeshCollider>(true).Where(c => c.transform.GetComponentsInParent<Transform>(true).Any(t => t.name == "BakedTerrain")
                && !c.transform.GetComponentsInParent<Transform>(true).Any(t => t.name == "Fitted geometry")).ToArray();
            float GroundY(Vector2 at)
            {
                var origin = root.transform.TransformPoint(new Vector3(at.x, 30, at.y));
                float y = float.NaN;
                foreach (var c in terrain)
                    if (c.Raycast(new Ray(origin, Vector3.down), out var hit, 60) && (float.IsNaN(y) || hit.point.y > y)) y = hit.point.y;
                return float.IsNaN(y) ? 0 : root.transform.InverseTransformPoint(new Vector3(0, y, 0)).y;
            }

            // Materials
            var stone = AssetDatabase.LoadAssetAtPath<Material>(MatPath("GrottoRock"));
            var toneMats = new Material[3];
            for (int i = 0; i < 3; i++)
            {
                var c = GrottoResonance.ToneColors[i];
                toneMats[i] = Lit($"GrottoTone{i}_{GrottoResonance.ToneNames[i]}", c * .85f + new Color(.1f, .1f, .1f), .9f, null, Vector2.one, c);
            }
            var collarMat = Lit("GrottoResonanceCollar", new Color(.6f, .8f, .9f), .85f, null, Vector2.one, new Color(.6f, .85f, 1f));
            var markMat = Lit("GrottoResonanceMark", new Color(.82f, .9f, .95f), .6f, null, Vector2.one, new Color(.62f, .74f, .82f));
            foreach (var m in toneMats.Append(collarMat).Append(markMat))
            {
                BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords, null);
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();

            // Meshes (flat shaded, outward winding checked per triangle)
            var spire = SaveResMesh("Res_Spire", Prism(new MeshB(), Vector3.zero, Quaternion.identity, 6, .15f, .62f, .28f));
            var diamond = SaveResMesh("Res_Diamond", Bipyramid(new MeshB(), 6, .3f, .4f, .42f));
            var forkB = new MeshB();
            Prism(forkB, Vector3.zero, Quaternion.identity, 6, .11f, .5f, .24f);
            Prism(forkB, new Vector3(-.2f, 0, 0), Quaternion.Euler(0, 0, 20), 6, .085f, .36f, .19f);
            Prism(forkB, new Vector3(.2f, 0, 0), Quaternion.Euler(0, 0, -20), 6, .085f, .36f, .19f);
            var fork = SaveResMesh("Res_Fork", forkB);
            // B7c: taller, broader plinth (1.42 m) and a x1.9 tone holder, so the tone shape reads from the follow camera at ~6 m.
            var pedestal = SaveResMesh("Res_Pedestal", Frustum(new MeshB(), 8, .58f, .42f, 0, 1.42f));
            var collar = SaveResMesh("Res_Collar", Frustum(new MeshB(), 8, .47f, .46f, 1.3f, 1.46f));
            var commitMesh = SaveResMesh("Res_CommitStone", Frustum(new MeshB(), 8, .85f, .68f, 0, .5f));
            var commitRing = SaveResMesh("Res_CommitRing", Frustum(new MeshB(), 8, .5f, .46f, .47f, .54f));
            var dot = SaveResMesh("Res_Dot", Slab(new MeshB(), Poly(8, .05f), .05f));
            var bar = SaveResMesh("Res_Bar", Slab(new MeshB(), new[] { new Vector2(-.08f, -.015f), new Vector2(.08f, -.015f), new Vector2(.08f, .015f), new Vector2(-.08f, .015f) }, .035f));
            var gSpire = SaveResMesh("Res_GlyphSpire", Slab(new MeshB(), new[] { new Vector2(-.075f, -.28f), new Vector2(.075f, -.28f), new Vector2(.075f, .14f), new Vector2(0, .3f), new Vector2(-.075f, .14f) }, .05f));
            var gDiamond = SaveResMesh("Res_GlyphDiamond", Slab(new MeshB(), new[] { new Vector2(0, -.29f), new Vector2(.19f, 0), new Vector2(0, .29f), new Vector2(-.19f, 0) }, .05f));
            var gForkB = new MeshB();
            Slab(gForkB, new[] { new Vector2(-.2f, -.29f), new Vector2(.2f, -.29f), new Vector2(.2f, -.2f), new Vector2(-.2f, -.2f) }, .06f);
            foreach (float x in new[] { -.16f, 0f, .16f })
            {
                float top = x == 0 ? .3f : .18f;
                Slab(gForkB, new[] { new Vector2(x - .04f, -.22f), new Vector2(x + .04f, -.22f), new Vector2(x + .04f, top - .08f), new Vector2(x, top), new Vector2(x - .04f, top - .08f) }, .05f);
            }
            var gFork = SaveResMesh("Res_GlyphFork", gForkB);
            var toneMeshes = new[] { spire, diamond, fork };
            var glyphMeshes = new[] { gSpire, gDiamond, gFork };

            var res = new GameObject("Resonance").transform;
            res.SetParent(root.transform, false);
            var host = res.gameObject.AddComponent<GrottoResonance>();

            GameObject Part(string name, Transform parent, UnityEngine.Mesh mesh, Material mat, Vector3 pos, Quaternion rot, bool collide = false)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.SetLocalPositionAndRotation(pos, rot);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                if (collide) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                return go;
            }
            Light AddLight(Transform parent, Vector3 pos, Color c, float intensity, float range)
            {
                var go = new GameObject("Glow light"); go.transform.SetParent(parent, false); go.transform.localPosition = pos;
                var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
                return l;
            }

            // Resonators
            var spots = new[] { ResonatorA, ResonatorB, ResonatorC };
            var controls = new GrottoResonanceControl[3];
            for (int i = 0; i < 3; i++)
            {
                var at = spots[i];
                float gy = GroundY(at);
                var t = new GameObject($"Resonator {"ABC"[i]}").transform;
                t.SetParent(res, false);
                t.localPosition = new Vector3(at.x, gy, at.y);
                // face the approach (the spur end / the reveal path)
                var from = i == 0 ? new Vector2(11.5f, -12.5f) : i == 1 ? new Vector2(-9f, 15.9f) : new Vector2(6.5f, 21.2f);
                var face = new Vector3(from.x - at.x, 0, from.y - at.y).normalized;
                t.localRotation = Quaternion.LookRotation(face);
                Part("Pedestal", t, pedestal, stone, new Vector3(0, -.12f, 0), Quaternion.identity, true);
                var col = Part("Collar", t, collar, collarMat, new Vector3(0, -.12f, 0), Quaternion.identity);
                // identification marks: 1/2/3 glowing studs on the face towards the approach (same marks as the stele rows)
                for (int k = 0; k <= i; k++)
                    Part($"Mark {k + 1}", t, dot, markMat, new Vector3((k - i * .5f) * .22f, .7f, .505f), Quaternion.identity).transform.localScale = Vector3.one * 1.7f;
                var holder = new GameObject("Tone holder").transform;
                holder.SetParent(t, false); holder.localPosition = new Vector3(0, 1.4f, 0); holder.localScale = Vector3.one * 1.9f;
                var shapes = new Transform[3];
                for (int k = 0; k < 3; k++)
                {
                    var s = Part($"Tone {GrottoResonance.ToneNames[k]}", holder, toneMeshes[k], toneMats[k], Vector3.zero, Quaternion.identity);
                    s.SetActive(k == 0);
                    shapes[k] = s.transform;
                }
                var light = AddLight(t, new Vector3(0, 2.9f, .55f), GrottoResonance.ToneColors[0], 2.6f, 4f);
                var c = t.gameObject.AddComponent<GrottoResonanceControl>();
                var so = new SerializedObject(c);
                so.FindProperty("host").objectReferenceValue = host;
                so.FindProperty("index").intValue = i;
                var sp = so.FindProperty("shapes"); sp.arraySize = 3;
                for (int k = 0; k < 3; k++) sp.GetArrayElementAtIndex(k).objectReferenceValue = shapes[k];
                var gp = so.FindProperty("glow"); gp.arraySize = 1; gp.GetArrayElementAtIndex(0).objectReferenceValue = col.GetComponent<Renderer>();
                so.FindProperty("glowLight").objectReferenceValue = light;
                so.FindProperty("pressPart").objectReferenceValue = holder;
                so.ApplyModifiedPropertiesWithoutUndo();
                controls[i] = c;
                log.Append($"resonator {"ABC"[i]} at {at.x:0.##},{gy:0.##},{at.y:0.##}; ");
            }

            // Commit stone
            {
                float gy = GroundY(CommitStone);
                var t = new GameObject("Commit stone").transform;
                t.SetParent(res, false);
                t.localPosition = new Vector3(CommitStone.x, gy, CommitStone.y);
                Part("Stone", t, commitMesh, stone, new Vector3(0, -.12f, 0), Quaternion.identity, true);
                var top = new GameObject("Top").transform; top.SetParent(t, false);
                var ring = Part("Ring", top, commitRing, collarMat, new Vector3(0, -.12f, 0), Quaternion.identity);
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 120f * Mathf.Deg2Rad;
                    Part($"Stud {k + 1}", top, dot, markMat, new Vector3(Mathf.Sin(a) * .26f, .41f, Mathf.Cos(a) * .26f), Quaternion.Euler(90, 0, 0));
                }
                var light = AddLight(t, new Vector3(0, 1.4f, 0), new Color(.7f, .88f, 1f), 1.8f, 3f);
                var c = t.gameObject.AddComponent<GrottoResonanceControl>();
                var so = new SerializedObject(c);
                so.FindProperty("host").objectReferenceValue = host;
                so.FindProperty("index").intValue = GrottoResonance.CommitControl;
                var gp = so.FindProperty("glow"); gp.arraySize = 1; gp.GetArrayElementAtIndex(0).objectReferenceValue = ring.GetComponent<Renderer>();
                so.FindProperty("glowLight").objectReferenceValue = light;
                so.FindProperty("pressPart").objectReferenceValue = top;
                so.ApplyModifiedPropertiesWithoutUndo();
                log.Append($"commit stone at {CommitStone.x:0.##},{gy:0.##},{CommitStone.y:0.##}; ");

                // Reward hook: a TempleRoomAction nobody can press (prerequisite = itself); resolved by the server on a match.
                var hookGo = new GameObject("Reward hook"); hookGo.transform.SetParent(t, false);
                var hook = hookGo.AddComponent<TempleRoomAction>();
                var hs = new SerializedObject(hook);
                hs.FindProperty("prompt").stringValue = "Resonance";
                hs.FindProperty("prerequisite").objectReferenceValue = hook;
                hs.ApplyModifiedPropertiesWithoutUndo();
                var ev = (UnityEngine.Events.UnityEvent)typeof(TempleRoomAction).GetField("onAuthoritativeResolve", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hook);
                UnityEventTools.AddVoidPersistentListener(ev, host.OnRewardHook);
                EditorUtility.SetDirty(hook);

                var hso = new SerializedObject(host);
                var rp = hso.FindProperty("resonators"); rp.arraySize = 3;
                for (int k = 0; k < 3; k++) rp.GetArrayElementAtIndex(k).objectReferenceValue = controls[k];
                hso.FindProperty("commit").objectReferenceValue = c;
                var tp = hso.FindProperty("target"); tp.arraySize = 3;
                for (int k = 0; k < 3; k++) tp.GetArrayElementAtIndex(k).intValue = ResonanceTarget[k];
                hso.FindProperty("reward").objectReferenceValue = hook;
                // Brighten on solve: the hero formation, the submerged crystals, the water and their lights.
                var renderers = root.GetComponentsInChildren<Renderer>(true).Where(r => !r.transform.IsChildOf(res) &&
                    (r.transform.GetComponentsInParent<Transform>(true).Any(p => p.name.StartsWith("Crystal hero") || p.name.StartsWith("Crystal submerged"))
                     || (r.sharedMaterial && r.sharedMaterial.name == "GrottoWater"))).ToArray();
                var lights = root.GetComponentsInChildren<Light>(true).Where(l => l.name.StartsWith("Crystal glow hero") || l.name.StartsWith("Pool glow")).ToArray();
                var br = hso.FindProperty("brightenRenderers"); br.arraySize = renderers.Length;
                for (int k = 0; k < renderers.Length; k++) br.GetArrayElementAtIndex(k).objectReferenceValue = renderers[k];
                var bl = hso.FindProperty("brightenLights"); bl.arraySize = lights.Length;
                for (int k = 0; k < lights.Length; k++) bl.GetArrayElementAtIndex(k).objectReferenceValue = lights[k];
                hso.ApplyModifiedPropertiesWithoutUndo();
                log.Append($"brighten {renderers.Length} renderers + {lights.Length} lights; ");
            }

            // Tuning stele: three rows "marks -> target shape", carved inlays on the face towards the main route.
            {
                float gy = GroundY(Stele);
                var t = new GameObject("Tuning stele").transform;
                t.SetParent(res, false);
                t.localPosition = new Vector3(Stele.x, gy, Stele.y);
                t.localRotation = Quaternion.LookRotation(new Vector3(SteleFaces.x - Stele.x, 0, SteleFaces.y - Stele.y));
                var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.name = "Slab"; slab.transform.SetParent(t, false);
                slab.transform.localPosition = new Vector3(0, .9f, 0); slab.transform.localScale = new Vector3(1.5f, 2.1f, .32f);
                slab.GetComponent<Renderer>().sharedMaterial = stone;
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.name = "Cap"; cap.transform.SetParent(t, false);
                cap.transform.localPosition = new Vector3(0, 2.02f, 0); cap.transform.localScale = new Vector3(1.66f, .16f, .42f);
                cap.GetComponent<Renderer>().sharedMaterial = stone;
                Object.DestroyImmediate(cap.GetComponent<Collider>());
                float face = .16f + .02f;
                for (int row = 0; row < 3; row++)
                {
                    float y = 1.62f - row * .5f;
                    // viewer faces local -Z looking at +Z face: local +X is the viewer's LEFT, so marks go at +X.
                    for (int k = 0; k <= row; k++)
                        Part($"Row {row + 1} mark {k + 1}", t, dot, markMat, new Vector3(.5f - k * .12f + row * .0f, y, face), Quaternion.identity);
                    Part($"Row {row + 1} bar", t, bar, markMat, new Vector3(.12f, y, face), Quaternion.identity);
                    int tone = ResonanceTarget[row];
                    Part($"Row {row + 1} glyph {GrottoResonance.ToneNames[tone]}", t, glyphMeshes[tone], toneMats[tone], new Vector3(-.3f, y, face + .005f), Quaternion.identity);
                }
                log.Append($"stele at {Stele.x:0.##},{gy:0.##},{Stele.y:0.##} rows {string.Join("/", ResonanceTarget.Select(k => GrottoResonance.ToneNames[k]))}; ");
            }

            // Player fill (Default layer only, follows this machine's player inside the footprint).
            {
                var go = new GameObject("Player fill");
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(0, 2, -28);
                var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(.78f, .82f, 1f); l.intensity = 1.6f; l.range = 4.5f;
                l.shadows = LightShadows.None; l.renderingLayerMask = 1; l.enabled = false;
                var f = go.AddComponent<GrottoPlayerFill>();
                var so = new SerializedObject(f); so.FindProperty("roomRoot").objectReferenceValue = root.transform; so.ApplyModifiedPropertiesWithoutUndo();
            }
            return log.ToString();
        }

        // ---------------------------------------------------------------- small mesh builder
        sealed class MeshB { public readonly List<Vector3> v = new(); public readonly List<int> t = new(); }

        /// Adds a flat triangle wound so its normal points away from `inside`.
        static void Tri(MeshB b, Vector3 a, Vector3 c, Vector3 d, Vector3 inside)
        {
            var n = Vector3.Cross(c - a, d - a);
            if (Vector3.Dot(n, (a + c + d) / 3 - inside) < 0) (c, d) = (d, c);
            int i = b.v.Count; b.v.Add(a); b.v.Add(c); b.v.Add(d); b.t.Add(i); b.t.Add(i + 1); b.t.Add(i + 2);
        }

        static MeshB Prism(MeshB b, Vector3 at, Quaternion rot, int sides, float r, float h, float tip)
        {
            Vector3 P(float x, float y, float z) => at + rot * new Vector3(x, y, z);
            var inside = P(0, h * .5f, 0);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * 2 * Mathf.PI / sides, a1 = (i + 1) * 2 * Mathf.PI / sides;
                Vector3 b0 = P(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r), b1 = P(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                Vector3 t0 = P(Mathf.Cos(a0) * r, h, Mathf.Sin(a0) * r), t1 = P(Mathf.Cos(a1) * r, h, Mathf.Sin(a1) * r);
                Tri(b, b0, b1, t1, inside); Tri(b, b0, t1, t0, inside);
                Tri(b, t0, t1, P(0, h + tip, 0), inside);
                Tri(b, b0, b1, P(0, 0, 0), inside);
            }
            return b;
        }

        static MeshB Bipyramid(MeshB b, int sides, float r, float mid, float half)
        {
            var inside = new Vector3(0, mid, 0);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * 2 * Mathf.PI / sides, a1 = (i + 1) * 2 * Mathf.PI / sides;
                Vector3 p0 = new(Mathf.Cos(a0) * r, mid, Mathf.Sin(a0) * r), p1 = new(Mathf.Cos(a1) * r, mid, Mathf.Sin(a1) * r);
                Tri(b, p0, p1, new Vector3(0, mid + half, 0), inside);
                Tri(b, p0, p1, new Vector3(0, mid - half, 0), inside);
            }
            return b;
        }

        static MeshB Frustum(MeshB b, int sides, float r0, float r1, float y0, float y1)
        {
            var inside = new Vector3(0, (y0 + y1) * .5f, 0);
            float off = Mathf.PI / sides;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * 2 * Mathf.PI / sides + off, a1 = (i + 1) * 2 * Mathf.PI / sides + off;
                Vector3 b0 = new(Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0), b1 = new(Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0);
                Vector3 t0 = new(Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1), t1 = new(Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1);
                Tri(b, b0, b1, t1, inside); Tri(b, b0, t1, t0, inside);
                Tri(b, t0, t1, new Vector3(0, y1, 0), inside);
                Tri(b, b0, b1, new Vector3(0, y0, 0), inside);
            }
            return b;
        }

        static Vector2[] Poly(int n, float r) => Enumerable.Range(0, n).Select(i => new Vector2(Mathf.Cos(i * 2 * Mathf.PI / n), Mathf.Sin(i * 2 * Mathf.PI / n)) * r).ToArray();

        /// Convex polygon in xy extruded along z from -depth/2 to +depth/2 (front +Z, back -Z, sides).
        static MeshB Slab(MeshB b, Vector2[] poly, float depth)
        {
            var c2 = poly.Aggregate(Vector2.zero, (s, p) => s + p) / poly.Length;
            var inside = new Vector3(c2.x, c2.y, 0);
            float zf = depth * .5f, zb = -depth * .5f;
            for (int i = 0; i < poly.Length; i++)
            {
                var p0 = poly[i]; var p1 = poly[(i + 1) % poly.Length];
                Tri(b, new Vector3(c2.x, c2.y, zf), new Vector3(p0.x, p0.y, zf), new Vector3(p1.x, p1.y, zf), inside);
                Tri(b, new Vector3(c2.x, c2.y, zb), new Vector3(p0.x, p0.y, zb), new Vector3(p1.x, p1.y, zb), inside);
                Tri(b, new Vector3(p0.x, p0.y, zb), new Vector3(p1.x, p1.y, zb), new Vector3(p1.x, p1.y, zf), inside);
                Tri(b, new Vector3(p0.x, p0.y, zb), new Vector3(p1.x, p1.y, zf), new Vector3(p0.x, p0.y, zf), inside);
            }
            return b;
        }

        static UnityEngine.Mesh SaveResMesh(string name, MeshB b)
        {
            var m = new UnityEngine.Mesh { name = name };
            m.SetVertices(b.v); m.SetTriangles(b.t, 0);
            m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            string path = $"{ResMeshes}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
            if (existing) { existing.Clear(); EditorUtility.CopySerialized(m, existing); Object.DestroyImmediate(m); EditorUtility.SetDirty(existing); return existing; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
