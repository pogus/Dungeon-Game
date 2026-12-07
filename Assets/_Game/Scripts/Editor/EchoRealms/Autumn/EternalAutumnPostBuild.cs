using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shirel.EchoRealms.Autumn
{
    /// Post-build pass on a built Autumn candidate (run after every Studio `build`, before `validate`). Idempotent.
    /// 1. Puzzle (braziers + shutters, stele, cache slab, relic, rune, reward hook), falling leaves, sky reflection probe,
    ///    player fill: all rebuilt here so a Studio rebuild keeps them.
    /// 2. Trunk colliders (CapsuleCollider) on every tree; crowns stay collider-free (overhead, camera-safe).
    /// 3. Light isolation: every room renderer on Light Layer 4 only, no shadows (the low sun is baked into the atlas and
    ///    the ground paint; the Lobby sun and neighbour RoomLights cannot light the valley). Room lights: no shadows, mask
    ///    Default + Layer 4, range clamped so the whole sphere stays inside the footprint.
    public static partial class EternalAutumnBuilder
    {
        const string PuzzleMeshes = Meshes + "/Puzzle";

        public static string PostBuild(string version)
        {
            string prefabPath = Folder(version) + "/Studio_Room.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var log = new StringBuilder($"post-build {version}: ");
            try
            {
                log.Append(BuildPuzzle(root));
                log.Append(BuildAtmosphere(root));
                log.Append(BuildSkyBowl(root));
                log.Append(HideAshlarRenderers(root));
                log.Append(BuildPondSurface(root));
                int trunks = 0;
                foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Tree valley") || t.name.StartsWith("Tree rim")))
                {
                    var old = t.GetComponent<CapsuleCollider>();
                    var cc = old ? old : t.gameObject.AddComponent<CapsuleCollider>();
                    cc.direction = 1; cc.radius = .34f; cc.height = 5f; cc.center = new Vector3(0, 2.1f, 0);
                    foreach (var mc in t.GetComponentsInChildren<MeshCollider>(true)) Object.DestroyImmediate(mc);
                    trunks++;
                }
                log.Append($"{trunks} trunk capsules; ");

                int room = 0;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    r.renderingLayerMask = RoomLayer;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    room++;
                }
                log.Append($"{room} renderers on Light Layer 4; ");
                var lights = root.GetComponentsInChildren<Light>(true);
                var clamps = new StringBuilder();
                foreach (var l in lights)
                {
                    if (l.GetComponent<AutumnPlayerFill>()) continue;
                    l.shadows = LightShadows.None;
                    l.renderingLayerMask = (int)(1u | RoomLayer);
                    var p = root.transform.InverseTransformPoint(l.transform.position);
                    float limit = new[] { p.x + HalfW, HalfW - p.x, p.z + HalfD, HalfD - p.z, p.y + 3f, 25.3f - p.y }.Min() - .1f;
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

        // ---------------------------------------------------------------- atmosphere: leaves, sky probe, player fill
        static string BuildAtmosphere(GameObject root)
        {
            foreach (var n in new[] { "Falling leaves", "Sky reflection", "Player fill" })
            { var old = root.transform.Find(n); if (old) Object.DestroyImmediate(old.gameObject); }
            var log = new StringBuilder();

            // Falling leaves: two slow layers (valley-wide small leaves, route-side larger ones). Billboards with a slow 2D
            // spin (no flipping cards), alpha-blended (no alpha-clip shimmer), fade in/out over life, camera near fade,
            // min on-screen size so distant leaves do not twinkle. Fixed seeds.
            var leafMat = LeafMaterial();
            var leaves = new GameObject("Falling leaves").transform; leaves.SetParent(root.transform, false);
            Leaves(leaves, "Leaves valley", leafMat, new Vector3(4, 13.5f, 0), new Vector3(66, 1, 54), 9f, 34f, .17f, .26f, .34f, .46f, 1101);
            Leaves(leaves, "Leaves route", leafMat, new Vector3(-1, 8.5f, 0), new Vector3(18, 1, 58), 4f, 26f, .22f, .32f, .3f, .4f, 1102);
            log.Append("leaves 2 layers; ");

            // Sky reflection probe: a generated golden-hour cubemap, so the still pond mirrors the orange sky, not the Lobby's.
            var cube = SkyCubemap();
            var pr = new GameObject("Sky reflection"); pr.transform.SetParent(root.transform, false); pr.transform.localPosition = new Vector3(0, 8, 0);
            var probe = pr.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom; probe.customBakedTexture = cube;
            probe.size = new Vector3(2 * HalfW - .2f, 22f, 2 * HalfD - .2f); probe.center = Vector3.zero;
            probe.importance = 5; probe.boxProjection = false; probe.intensity = .75f; probe.blendDistance = 0;
            log.Append("sky probe; ");

            var fill = new GameObject("Player fill");
            fill.transform.SetParent(root.transform, false);
            fill.transform.localPosition = new Vector3(0, 2, -31);
            var l = fill.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, .8f, .6f); l.intensity = 1.3f; l.range = 4.5f;
            l.shadows = LightShadows.None; l.renderingLayerMask = 1; l.enabled = false;
            var f = fill.AddComponent<AutumnPlayerFill>();
            var so = new SerializedObject(f); so.FindProperty("roomRoot").objectReferenceValue = root.transform; so.ApplyModifiedPropertiesWithoutUndo();
            return log.ToString();
        }

        static void Leaves(Transform parent, string name, Material mat, Vector3 at, Vector3 box, float rate, float life, float size0, float size1, float fall0, float fall1, uint seed)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false; ps.randomSeed = seed;
            var main = ps.main;
            main.duration = 10; main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .85f, life);
            main.startSpeed = 0; main.startSize = new ParticleSystem.MinMaxCurve(size0, size1);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 2 * Mathf.PI);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = Mathf.CeilToInt(rate * life * 1.1f);
            main.gravityModifier = 0;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(new Color(1f, .55f, .2f), 0), new GradientColorKey(new Color(.9f, .24f, .14f), .5f), new GradientColorKey(new Color(1f, .78f, .3f), 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(.08f, .22f); vel.y = new ParticleSystem.MinMaxCurve(-fall1, -fall0); vel.z = new ParticleSystem.MinMaxCurve(-.06f, .1f);
            var noise = ps.noise; noise.enabled = true; noise.strength = .22f; noise.frequency = .12f; noise.scrollSpeed = .04f; noise.damping = true; noise.quality = ParticleSystemNoiseQuality.Low;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-.6f, .6f);   // rad/s: <= 35 deg/s
            var col = ps.colorOverLifetime; col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .08f), new GradientAlphaKey(1, .86f), new GradientAlphaKey(0, 1) });
            col.color = fade;
            var tsa = ps.textureSheetAnimation; tsa.enabled = true; tsa.numTilesX = 2; tsa.numTilesY = 2;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0); tsa.startFrame = new ParticleSystem.MinMaxCurve(0, 3.999f); tsa.cycleCount = 1;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.minParticleSize = .0035f; r.maxParticleSize = .04f; r.sortMode = ParticleSystemSortMode.None;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        static Material LeafMaterial()
        {
            const int S = 128;
            string texPath = $"{Tex}/AutumnLeaf.png";
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int cell = (x < S / 2 ? 0 : 1) + (y < S / 2 ? 0 : 2);
                    float u = ((x % (S / 2)) + .5f) / (S / 2) * 2 - 1, v = ((y % (S / 2)) + .5f) / (S / 2) * 2 - 1;
                    float a;
                    if (cell == 0 || cell == 3)
                    {   // oval leaf with a midrib, tilted
                        float c = Mathf.Cos(.5f + cell), s = Mathf.Sin(.5f + cell);
                        float ru = c * u - s * v, rv = s * u + c * v;
                        float d = Mathf.Sqrt(ru * ru / .16f + rv * rv / .72f);
                        a = 1 - SS(.82f, 1f, d);
                        if (Mathf.Abs(ru) < .035f && Mathf.Abs(rv) < .75f) a *= .55f;
                    }
                    else
                    {   // five-lobed maple-like leaf
                        float ang = Mathf.Atan2(v, u) - (cell == 1 ? 1.57f : 1.2f), rad = Mathf.Sqrt(u * u + v * v);
                        float lobe = .52f + .3f * Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 2.5f)), 1.5f);
                        a = 1 - SS(lobe * .9f, lobe, rad);
                    }
                    px[y * S + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px); t.Apply();
            File.WriteAllBytes(texPath, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(texPath) is TextureImporter ti && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp))
            { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            string path = $"{Mats}/AutumnLeafFall.mat";
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(sh) { name = "AutumnLeafFall" }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(.95f, .9f, .85f, 1));
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_ColorMode", 0);
            m.SetFloat("_CameraFadingEnabled", 1); m.SetFloat("_CameraNearFadeDistance", 1.2f); m.SetFloat("_CameraFarFadeDistance", 3.5f);
            m.SetVector("_CameraFadeParams", new Vector4(1.2f, 1f / (3.5f - 1.2f), 0, 0)); m.EnableKeyword("_FADING_ON");
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        /// Golden-hour cubemap for the pond reflection (same palette as the AutumnSky material, static).
        static Cubemap SkyCubemap()
        {
            const int S = 128;
            string path = Sources + "/AutumnSkyProbe.asset";
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (!cube) { cube = new Cubemap(S, TextureFormat.RGBA32, true) { name = "AutumnSkyProbe" }; AssetDatabase.CreateAsset(cube, path); }
            Color zen = new(.33f, .36f, .58f), mid = new(.93f, .63f, .47f), hor = new(1f, .74f, .46f), sunC = new(1f, .72f, .36f);
            Color hillNear = new(.7f, .42f, .34f), ground = new(.2f, .12f, .1f);
            foreach (CubemapFace face in System.Enum.GetValues(typeof(CubemapFace)))
            {
                if (face == CubemapFace.Unknown) continue;
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = (x + .5f) / S * 2 - 1, v = (y + .5f) / S * 2 - 1;
                        Vector3 d = face switch
                        {
                            CubemapFace.PositiveX => new Vector3(1, -v, -u), CubemapFace.NegativeX => new Vector3(-1, -v, u),
                            CubemapFace.PositiveY => new Vector3(u, 1, v), CubemapFace.NegativeY => new Vector3(u, -1, -v),
                            CubemapFace.PositiveZ => new Vector3(u, -v, 1), _ => new Vector3(-u, -v, -1),
                        };
                        d.Normalize();
                        var c = Color.Lerp(hor, mid, SS(-.02f, .28f, d.y));
                        c = Color.Lerp(c, zen, SS(.25f, .95f, d.y));
                        float mu = Mathf.Max(0, Vector3.Dot(d, SunDir));
                        c += sunC * (.25f * Mathf.Pow(mu, 6) + .5f * Mathf.Pow(mu, 90) + .9f * SS(.9966f, .9984f, mu));
                        float az = Mathf.Atan2(d.z, d.x);
                        float ridge = .17f + .05f * Mathf.Sin(az * 3 + 1) + .03f * Mathf.Sin(az * 7 + 2) + .02f * Mathf.Sin(az * 13);
                        if (d.y < ridge) c = Color.Lerp(hillNear, hor, .25f + .5f * SS(-.05f, ridge, d.y) * .4f);
                        // B8a2: the valley's own copper/crimson crowns around the shore, so the pond mirrors trees, not only sky
                        float crowns = .2f + .07f * Mathf.Sin(az * 5 + .7f) + .05f * Mathf.Sin(az * 11 + 2.1f) + .035f * Mathf.Abs(Mathf.Sin(az * 23 + .3f));
                        if (d.y < crowns && d.y > -.02f)
                        {
                            float tone = .5f + .5f * Mathf.Sin(az * 9 + 1.3f);
                            var crown = Color.Lerp(new Color(.46f, .17f, .1f), new Color(.66f, .34f, .13f), tone);
                            crown = Color.Lerp(crown, new Color(.28f, .12f, .1f), SS(crowns * .5f, -.02f, d.y));   // darker trunks/shade low down
                            c = Color.Lerp(c, crown, .85f);
                        }
                        if (d.y < -.02f) c = Color.Lerp(c, ground, SS(-.02f, -.3f, d.y));
                        c.a = 1;
                        px[y * S + x] = c;
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply(true);
            EditorUtility.SetDirty(cube);
            AssetDatabase.SaveAssets();
            return cube;
        }

        // ---------------------------------------------------------------- puzzle
        static string BuildPuzzle(GameObject root)
        {
            var log = new StringBuilder();
            Folders(PuzzleMeshes);
            var old = root.transform.Find("Brazier puzzle");
            if (old) Object.DestroyImmediate(old.gameObject);

            var terrain = root.GetComponentsInChildren<MeshCollider>(true).Where(c => c.transform.GetComponentsInParent<Transform>(true).Any(t => t.name == "BakedTerrain")
                && !c.transform.GetComponentsInParent<Transform>(true).Any(t => t.name == "Fitted geometry")).ToArray();
            float GroundY(Vector2 at)
            {
                var origin = root.transform.TransformPoint(new Vector3(at.x, 40, at.y));
                float y = float.NaN;
                foreach (var c in terrain)
                    if (c.Raycast(new Ray(origin, Vector3.down), out var hit, 80) && (float.IsNaN(y) || hit.point.y > y)) y = hit.point.y;
                return float.IsNaN(y) ? 0 : root.transform.InverseTransformPoint(new Vector3(0, y, 0)).y;
            }

            var atlas = AssetDatabase.LoadAssetAtPath<Material>(MatPath("AutumnAtlas"));
            var ashlar = AssetDatabase.LoadAssetAtPath<Material>(MatPath("AutumnAshlar"));
            var bronze = Lit("AutumnBronze", new Color(.5f, .32f, .18f), .3f, null, Vector2.one, new Color(.12f, .06f, .03f));
            var glyphM = Lit("AutumnGlyph", new Color(1f, .78f, .4f), .3f, null, Vector2.one, new Color(1f, .66f, .28f));
            var markM = Lit("AutumnMark", new Color(.95f, .86f, .7f), .2f, null, Vector2.one, new Color(.45f, .36f, .24f));
            var relicM = Lit("AutumnRelic", new Color(1f, .7f, .3f), .5f, null, Vector2.one, new Color(1f, .62f, .24f));
            var runeM = Lit("AutumnRune", new Color(.42f, .3f, .22f), .2f, null, Vector2.one, new Color(1f, .58f, .22f));
            var flameM = AtlasMat("AutumnFlame", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/AutumnAtlas.png"), AssetDatabase.LoadAssetAtPath<Texture2D>($"{Tex}/AutumnAtlasGlow.png"));
            foreach (var m in new[] { bronze, glyphM, markM, relicM, runeM, flameM }) Normalize(m);
            AssetDatabase.SaveAssets();

            var baseMesh = ModelMesh("Brazier_Base"); var flameMesh = ModelMesh("Brazier_Flame"); var steleMesh = ModelMesh("Glyph_Stele");
            var panel = SavePuzzleMesh("Shutter_Panel", Slab(new MeshB(), new[] { new Vector2(-.27f, -.33f), new Vector2(.27f, -.33f), new Vector2(.27f, .33f), new Vector2(-.27f, .33f) }, .06f));
            var ring = SavePuzzleMesh("Shutter_Ring", Frustum(new MeshB(), 12, .7f, .7f, 0, .07f));
            var dot = SavePuzzleMesh("Mark_Stud", Slab(new MeshB(), Poly(8, .055f), .06f));
            var bar = SavePuzzleMesh("Mark_Bar", Slab(new MeshB(), new[] { new Vector2(-.1f, -.02f), new Vector2(.1f, -.02f), new Vector2(.1f, .02f), new Vector2(-.1f, .02f) }, .04f));
            var glyphs = new[] { SavePuzzleMesh("Glyph_Leaf", GlyphLeaf()), SavePuzzleMesh("Glyph_Sun", GlyphSun()), SavePuzzleMesh("Glyph_Wave", GlyphWave()) };
            var slabMesh = SavePuzzleMesh("Cache_Slab", Box(new MeshB(), new Vector3(1.46f, 1.6f, .25f)));
            var plinthMesh = SavePuzzleMesh("Relic_Plinth", Frustum(new MeshB(), 8, .16f, .13f, 0, .35f));

            var puzzle = new GameObject("Brazier puzzle").transform;
            puzzle.SetParent(root.transform, false);
            var host = puzzle.gameObject.AddComponent<AutumnBraziers>();

            GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, bool collide = false)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.SetLocalPositionAndRotation(pos, rot);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                if (collide) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                return go;
            }

            // Braziers
            var spots = new[] { BrazierA, BrazierB, BrazierC };
            var from = new[] { SpurA[^1], SpurB[^1], SpurC[^1] };
            var controls = new AutumnBrazierControl[3];
            for (int i = 0; i < 3; i++)
            {
                var at = spots[i];
                float gy = GroundY(at);
                var t = new GameObject($"Brazier {"ABC"[i]}").transform;
                t.SetParent(puzzle, false);
                t.localPosition = new Vector3(at.x, gy, at.y);
                t.localRotation = Quaternion.LookRotation(new Vector3(from[i].x - at.x, 0, from[i].y - at.y).normalized);
                Part("Pedestal", t, baseMesh, atlas, Vector3.zero, Quaternion.Euler(0, 22.5f, 0), true);   // a flat octagon face to the front (marks sit flush)
                Part("Fire", t, flameMesh, flameM, new Vector3(0, 1.22f, 0), Quaternion.identity);
                for (int k = 0; k <= i; k++)
                    Part($"Mark {k + 1}", t, dot, markM, new Vector3((k - i * .5f) * .2f, .62f, .53f), Quaternion.identity).transform.localScale = Vector3.one * 1.5f;
                var drum = new GameObject("Shutter drum").transform;
                drum.SetParent(t, false); drum.localPosition = new Vector3(0, 1.42f, 0);
                Part("Ring low", drum, ring, bronze, Vector3.zero, Quaternion.identity);
                Part("Ring high", drum, ring, bronze, new Vector3(0, .7f, 0), Quaternion.identity);
                for (int g = 0; g < 3; g++)
                {
                    var rot = Quaternion.Euler(0, 120f * g, 0);
                    var pan = Part($"Panel {AutumnBraziers.GlyphNames[g]}", drum, panel, bronze, rot * new Vector3(0, .38f, .66f), rot);
                    Part("Glyph", pan.transform, glyphs[g], glyphM, new Vector3(0, 0, .045f), Quaternion.identity).transform.localScale = Vector3.one * .78f;
                }
                drum.localRotation = Quaternion.Euler(0, AutumnBrazierControl.YawFor(0), 0);
                var lgo = new GameObject("Fire light"); lgo.transform.SetParent(t, false); lgo.transform.localPosition = new Vector3(0, 3.3f, 0);   // raised: the footprint clamp includes the y -3 floor
                var light = lgo.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(1f, .58f, .24f); light.intensity = 3.2f; light.range = 8f; light.shadows = LightShadows.None;
                var c = t.gameObject.AddComponent<AutumnBrazierControl>();
                var so = new SerializedObject(c);
                so.FindProperty("host").objectReferenceValue = host;
                so.FindProperty("index").intValue = i;
                so.FindProperty("drum").objectReferenceValue = drum;
                so.FindProperty("flame").objectReferenceValue = t.Find("Fire").GetComponent<Renderer>();
                so.FindProperty("fireLight").objectReferenceValue = light;
                so.ApplyModifiedPropertiesWithoutUndo();
                controls[i] = c;
                log.Append($"brazier {"ABC"[i]} at {at.x:0.##},{gy:0.##},{at.y:0.##}; ");
            }

            // Glyph stele: three rows "studs -> glyph", inlays on the +Z face (towards the stele spur end).
            {
                float gy = GroundY(SteleAt);
                var t = new GameObject("Glyph stele").transform;
                t.SetParent(puzzle, false);
                t.localPosition = new Vector3(SteleAt.x, gy, SteleAt.y);
                Part("Stone", t, steleMesh, atlas, Vector3.zero, Quaternion.identity, true);
                float face = .19f;
                for (int row = 0; row < 3; row++)
                {
                    float y = 1.78f - row * .5f;
                    // viewer faces -Z: local +X is the viewer's LEFT, so the studs go at +X and the glyph at -X.
                    for (int k = 0; k <= row; k++)
                        Part($"Row {row + 1} stud {k + 1}", t, dot, markM, new Vector3(.52f - k * .13f, y, face), Quaternion.identity);
                    Part($"Row {row + 1} bar", t, bar, markM, new Vector3(.08f, y, face), Quaternion.identity);
                    int g = BrazierTarget[row];
                    Part($"Row {row + 1} glyph {AutumnBraziers.GlyphNames[g]}", t, glyphs[g], glyphM, new Vector3(-.36f, y, face - .005f), Quaternion.identity).transform.localScale = Vector3.one * .62f;
                }
                log.Append($"stele at {SteleAt.x:0.##},{gy:0.##},{SteleAt.y:0.##} rows {string.Join("/", BrazierTarget.Select(k => AutumnBraziers.GlyphNames[k]))}; ");
            }

            // Cache in the temple niche: slab (sinks into the sill), relic on a plinth, rune over the niche, niche light.
            Transform slab;
            Renderer[] reveal;
            Light nicheLight;
            {
                var sill = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Temple ashlar sill");
                var lintel = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Temple ashlar head course");
                Physics.SyncTransforms();   // B8a2: read the hidden ashlar COLLIDERS (their renderers are switched off below)
                float sillTop = sill ? root.transform.InverseTransformPoint(sill.GetComponentInChildren<Collider>().bounds.max).y : 0;
                float lintelBottom = lintel ? root.transform.InverseTransformPoint(lintel.GetComponentInChildren<Collider>().bounds.min).y : sillTop + 1.6f;
                var cache = new GameObject("Cache").transform; cache.SetParent(puzzle, false);
                cache.localPosition = new Vector3(NicheX, sillTop, RuinZ);
                slab = Part("Cache slab", cache, slabMesh, ashlar, new Vector3(0, .8f, .27f), Quaternion.identity, true).transform;
                Part("Relic plinth", cache, plinthMesh, ashlar, new Vector3(0, 0, -.02f), Quaternion.identity);
                var relic = Part("Relic leaf", cache, glyphs[0], relicM, new Vector3(0, .66f, -.02f), Quaternion.identity);
                relic.transform.localScale = Vector3.one * 1.05f;
                var rune = Part("Rune leaf", cache, glyphs[0], runeM, new Vector3(0, lintelBottom - sillTop + .28f, .64f), Quaternion.identity);
                rune.transform.localScale = Vector3.one * .7f;
                reveal = new[] { relic.GetComponent<Renderer>(), rune.GetComponent<Renderer>() };
                var lgo = new GameObject("Niche light"); lgo.transform.SetParent(cache, false); lgo.transform.localPosition = new Vector3(0, 1.1f, .9f);
                nicheLight = lgo.AddComponent<Light>(); nicheLight.type = LightType.Point; nicheLight.color = new Color(1f, .66f, .3f); nicheLight.intensity = 2.4f; nicheLight.range = 3.5f; nicheLight.shadows = LightShadows.None;
                log.Append($"cache sill {sillTop:0.##} lintel {lintelBottom:0.##}; ");

                var hookGo = new GameObject("Reward hook"); hookGo.transform.SetParent(cache, false);
                var hook = hookGo.AddComponent<TempleRoomAction>();
                var hs = new SerializedObject(hook);
                hs.FindProperty("prompt").stringValue = "Cache";
                hs.FindProperty("prerequisite").objectReferenceValue = hook;
                hs.ApplyModifiedPropertiesWithoutUndo();
                var ev = (UnityEngine.Events.UnityEvent)typeof(TempleRoomAction).GetField("onAuthoritativeResolve", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hook);
                UnityEventTools.AddVoidPersistentListener(ev, host.OnRewardHook);
                EditorUtility.SetDirty(hook);

                var hso = new SerializedObject(host);
                var bp = hso.FindProperty("braziers"); bp.arraySize = 3;
                for (int k = 0; k < 3; k++) bp.GetArrayElementAtIndex(k).objectReferenceValue = controls[k];
                var tp = hso.FindProperty("target"); tp.arraySize = 3;
                for (int k = 0; k < 3; k++) tp.GetArrayElementAtIndex(k).intValue = BrazierTarget[k];
                hso.FindProperty("reward").objectReferenceValue = hook;
                hso.FindProperty("cacheSlab").objectReferenceValue = slab;
                var rr = hso.FindProperty("revealRenderers"); rr.arraySize = reveal.Length;
                for (int k = 0; k < reveal.Length; k++) rr.GetArrayElementAtIndex(k).objectReferenceValue = reveal[k];
                hso.FindProperty("revealLight").objectReferenceValue = nicheLight;
                hso.ApplyModifiedPropertiesWithoutUndo();
            }
            return log.ToString();
        }

        /// Target glyph per brazier (A, B, C): sun, wave, leaf.
        public static readonly int[] BrazierTarget = { 1, 2, 0 };

        static Mesh ModelMesh(string model)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Model(model));
            return go ? go.GetComponentInChildren<MeshFilter>().sharedMesh : null;
        }

        // ---------------------------------------------------------------- glyph meshes (xy, front +Z)
        static MeshB GlyphLeaf()
        {
            var b = new MeshB();
            var lens = new List<Vector2>();
            for (int i = 0; i < 14; i++) { float a = i / 14f * 2 * Mathf.PI; lens.Add(new Vector2(Mathf.Sin(a) * .15f * Mathf.Abs(Mathf.Cos(a * .5f)) + Mathf.Sin(a) * .03f, Mathf.Cos(a) * .27f + .03f)); }
            Slab(b, Hull(lens), .05f);
            Slab(b, new[] { new Vector2(-.02f, -.3f), new Vector2(.02f, -.3f), new Vector2(.02f, -.18f), new Vector2(-.02f, -.18f) }, .05f);
            return b;
        }
        static MeshB GlyphSun()
        {
            var b = new MeshB();
            Slab(b, Poly(10, .12f), .05f);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * 2 * Mathf.PI; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var s = new Vector2(-d.y, d.x);
                Slab(b, new[] { d * .16f + s * .035f, d * .27f, d * .16f - s * .035f }, .05f);
            }
            return b;
        }
        static MeshB GlyphWave()
        {
            var b = new MeshB();
            for (int row = 0; row < 2; row++)
            {
                float y0 = .08f - row * .17f;
                for (int k = 0; k < 4; k++)
                {
                    float x0 = -.24f + k * .12f, x1 = x0 + .12f;
                    float ya = y0 + (k % 2 == 0 ? -.05f : .05f), yb = y0 + (k % 2 == 0 ? .05f : -.05f);
                    Slab(b, new[] { new Vector2(x0, ya - .03f), new Vector2(x1, yb - .03f), new Vector2(x1, yb + .03f), new Vector2(x0, ya + .03f) }, .05f);
                }
            }
            return b;
        }
        static Vector2[] Hull(List<Vector2> pts)
        {
            var p = pts.OrderBy(v => v.x).ThenBy(v => v.y).ToList();
            var h = new List<Vector2>();
            float Cross(Vector2 o, Vector2 a, Vector2 c) => (a.x - o.x) * (c.y - o.y) - (a.y - o.y) * (c.x - o.x);
            foreach (var v in p) { while (h.Count >= 2 && Cross(h[^2], h[^1], v) <= 0) h.RemoveAt(h.Count - 1); h.Add(v); }
            int lower = h.Count + 1;
            for (int i = p.Count - 2; i >= 0; i--) { var v = p[i]; while (h.Count >= lower && Cross(h[^2], h[^1], v) <= 0) h.RemoveAt(h.Count - 1); h.Add(v); }
            h.RemoveAt(h.Count - 1);
            return h.ToArray();
        }

        // ---------------------------------------------------------------- small mesh builder (as the Grotto's)
        sealed class MeshB { public readonly List<Vector3> v = new(); public readonly List<int> t = new(); }
        static void Tri(MeshB b, Vector3 a, Vector3 c, Vector3 d, Vector3 inside)
        {
            var n = Vector3.Cross(c - a, d - a);
            if (Vector3.Dot(n, (a + c + d) / 3 - inside) < 0) (c, d) = (d, c);
            int i = b.v.Count; b.v.Add(a); b.v.Add(c); b.v.Add(d); b.t.Add(i); b.t.Add(i + 1); b.t.Add(i + 2);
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
        static MeshB Box(MeshB b, Vector3 size)
        {
            var h = size * .5f;
            var c = new[] { new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z),
                            new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z) };
            int[][] f = { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 5, 4 }, new[] { 3, 2, 6, 7 }, new[] { 0, 3, 7, 4 }, new[] { 1, 2, 6, 5 } };
            foreach (var q in f) { Tri(b, c[q[0]], c[q[1]], c[q[2]], Vector3.zero); Tri(b, c[q[0]], c[q[2]], c[q[3]], Vector3.zero); }
            return b;
        }
        static Vector2[] Poly(int n, float r) => Enumerable.Range(0, n).Select(i => new Vector2(Mathf.Cos(i * 2 * Mathf.PI / n), Mathf.Sin(i * 2 * Mathf.PI / n)) * r).ToArray();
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
        /// v02: the flat Studio sky panels meet the cap at a hard crease that the screen-space outline draws as a black line
        /// across the sky (the room reads as a box). Replace their renderers with one smooth bowl: superellipse plan (n 5,
        /// inside +-42.3 / +-34.8), vertical wall from PanelBottom, a 12 m quarter-ellipse fillet into the cap, smooth normals,
        /// faces inward, door gaps |x| < 9 below 12 m at both ends (the gate stones cover them). Same Grove Sky projection
        /// material, so the sky looks identical, without seams. No collider (the panels had none).
        static string BuildSkyBowl(GameObject root)
        {
            var panels = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Sky projection")).ToArray();
            var prior = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Sky bowl");
            if (panels.Length == 0 && !prior) return "; sky bowl: no panels";
            var src = panels.Length > 0 ? panels[0] : prior;   // re-running PostBuild on a built candidate rebuilds the bowl
            var mat = src.GetComponentInChildren<Renderer>(true)?.sharedMaterial;
            var parent = src.parent;
            foreach (var p in panels) Object.DestroyImmediate(p.gameObject);
            foreach (var old in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Sky bowl").ToArray()) Object.DestroyImmediate(old.gameObject);
            const float A = HalfW - .55f, B = HalfD - .55f, N = 5f, Wall = 13.5f, R = 12f, Bottom = -1.5f;   // v05: inside the shell walls' inner faces (+-42.05 / +-34.55), which still render in Play; bottom below the rim crest
            float capH = CapY - Wall;
            // v10: angles = 240 even steps + the exact doorway edges (x = +-1.5 on both end walls), so the gap is the doorway only
            var angs = Enumerable.Range(0, 240).Select(i => i / 240f * Mathf.PI * 2).ToList();
            foreach (float dz in new[] { B, -B }) foreach (float dx in new[] { 1.5f, -1.5f }) { float a = Mathf.Atan2(dz, dx); angs.Add(a < 0 ? a + Mathf.PI * 2 : a); }
            angs.Sort();
            int Seg = angs.Count;
            var rings = new List<(float inset, float y)>();
            foreach (float y in new[] { Bottom, 0f, 1.4f, 2.7f, 4.0f, 5.5f, 7f, 8.5f, 10f, 11.75f, Wall }) rings.Add((0, y));   // a ring at 4.0 m = the doorway head
            for (int k = 1; k <= 12; k++) { float th = k / 12f * Mathf.PI / 2; rings.Add((R * (1 - Mathf.Cos(th)), Wall + capH * Mathf.Sin(th))); }
            for (int k = 1; k <= 5; k++) { float f = k / 6f; rings.Add((R + (B - R) * f, CapY)); }   // v11: the cap ends in a centre fan (a ring collapsed to a line left 1-19 px cracks in the backdrop ID sweep)
            var v = new List<Vector3>();
            foreach (var (inset, y) in rings)
                for (int i = 0; i < Seg; i++)
                {
                    float ang = angs[i], c = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    // radial superellipse: even angular spacing (the cos^(2/n) form left ~10 m gaps at the axes, so no door gap)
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
                    if (Mathf.Abs(mid.x) < 1.5f && Mathf.Abs(mid.z) > 30f && mid.y < 4.0f) { gaps++; continue; }   // only the 3 x 4 m doorway (v01-07: a 19 m gap showed the shell walls)
                    tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                }
            int centre = v.Count, last = (rings.Count - 1) * Seg;
            v.Add(new Vector3(0, CapY, 0));
            for (int i = 0; i < Seg; i++) tris.AddRange(new[] { last + i, centre, last + (i + 1) % Seg });
            var mesh = new Mesh { name = "AutumnSkyBowl", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            // faces must look inward: the wall normal at +X has to point to -X
            if (mesh.normals[0].x > 0) { tris.Reverse(); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
            mesh.RecalculateBounds();
            // watertight check: every open edge must lie on the bottom ring or on the doorway gap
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
                bool door = Mathf.Abs(p0.z) > 30 && Mathf.Abs(p1.z) > 30 && Mathf.Abs(p0.x) <= 1.51f && Mathf.Abs(p1.x) <= 1.51f && p0.y <= 4.01f && p1.y <= 4.01f;
                return !bottom && !door;
            });
            string path = $"{PuzzleMeshes}/AutumnSkyBowl.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved) { EditorUtility.CopySerialized(mesh, saved); EditorUtility.SetDirty(saved); mesh = saved; } else AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject("Sky bowl");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            return $"; sky bowl {v.Count} verts {tris.Count / 3} tris (replaced {panels.Length} flat panels, {gaps} door-gap quads, stray open edges {stray}) bounds {mesh.bounds.size.ToString("F1")}";
        }

        // ---------------------------------------------------------------- B8a2: ruin colliders, pond surface
        /// The "Temple ashlar" boxes stay as colliders and temple-sweep targets; the Blender Ruin_Facade is what you see.
        static string HideAshlarRenderers(GameObject root)
        {
            int n = 0;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.StartsWith("Temple ashlar")) { r.enabled = false; n++; }
            return $"; {n} ashlar renderers hidden (colliders kept)";
        }

        /// Still pond: an opaque URP Lit sheet at the water level over the pond dish (the bank terrain cuts its edge), coloured
        /// by the baked water depth (amber shallows -> near-black plum centre) and reflecting the room's sky probe (orange sky
        /// and the crown band). It hides the Studio's transparent Water_00 below it, which stays for the water contract.
        static string BuildPondSurface(GameObject root)
        {
            var old = root.transform.Find("Pond surface"); if (old) Object.DestroyImmediate(old.gameObject);
            Physics.SyncTransforms();
            var ph = root.scene.GetPhysicsScene(); var hits = new RaycastHit[32];
            float Ground(float x, float z)
            {
                var o = root.transform.TransformPoint(new Vector3(x, 30, z));
                int n = ph.Raycast(o, Vector3.down, hits, 60); float best = float.NegativeInfinity;
                for (int i = 0; i < n; i++) if (hits[i].collider.name.StartsWith("Tile_") && hits[i].point.y > best) best = hits[i].point.y;
                return float.IsNegativeInfinity(best) ? 5 : root.transform.InverseTransformPoint(new Vector3(0, best, 0)).y;
            }
            const float RX = 9.5f, RZ = 7.5f; const int T = 128, N = 40;
            float x0 = PondCentre.x - RX, z0 = PondCentre.y - RZ;
            var px = new Color[T * T]; float deepest = 0;
            for (int j = 0; j < T; j++)
                for (int i = 0; i < T; i++)
                {
                    float x = x0 + (i + .5f) / T * 2 * RX, z = z0 + (j + .5f) / T * 2 * RZ;
                    float depth = Mathf.Max(0, PondLevel - Ground(x, z)); deepest = Mathf.Max(deepest, depth);
                    float n = Fbm(i / (float)T * 2, j / (float)T * 2, 77);
                    var shallow = new Color(.42f, .25f, .13f); var mid = new Color(.17f, .095f, .075f); var deep = new Color(.055f, .035f, .05f);
                    var c = Color.Lerp(shallow, mid, SS(0f, .11f, depth));
                    c = Color.Lerp(c, deep, SS(.08f, .24f, depth));
                    c *= .92f + .16f * n; c.a = 1;
                    px[j * T + i] = c;
                }
            string texPath = $"{Tex}/AutumnPondDepth.png";
            var t = new Texture2D(T, T, TextureFormat.RGBA32, false); t.SetPixels(px); t.Apply();
            File.WriteAllBytes(texPath, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(texPath) is TextureImporter ti && ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            string matPath = $"{Mats}/AutumnPondSurface.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!m) { m = new Material(lit) { name = "AutumnPondSurface" }; AssetDatabase.CreateAsset(m, matPath); }
            m.shader = lit;
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", .93f); m.SetFloat("_Metallic", 0);
            m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 1); m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissionColor", new Color(.3f, .3f, .3f)); m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // never None (URP strips _EMISSION)
            m.SetShaderPassEnabled("ShadowCaster", false);
            Normalize(m);
            EditorUtility.SetDirty(m);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            var gh = new float[N + 1, N + 1];
            for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++) gh[i, j] = Ground(x0 + i * 2 * RX / N, z0 + j * 2 * RZ / N);
            var index = new Dictionary<int, int>();
            int Vert(int i, int j)
            {
                int key = j * (N + 1) + i;
                if (index.TryGetValue(key, out int k)) return k;
                k = v.Count; index[key] = k;
                v.Add(new Vector3(x0 + i * 2 * RX / N, PondLevel + .004f, z0 + j * 2 * RZ / N));
                uv.Add(new Vector2(i / (float)N, j / (float)N));
                return k;
            }
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float lo = Mathf.Min(Mathf.Min(gh[i, j], gh[i + 1, j]), Mathf.Min(gh[i, j + 1], gh[i + 1, j + 1]));
                    if (lo > PondLevel + .02f) continue;
                    int a = Vert(i, j), b = Vert(i + 1, j), c = Vert(i + 1, j + 1), d = Vert(i, j + 1);
                    tri.AddRange(new[] { a, d, c, a, c, b });   // faces +Y
                }
            string meshPath = $"{PuzzleMeshes}/Pond_Surface.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool fresh = !mesh; if (fresh) mesh = new Mesh { name = "Pond_Surface" };
            mesh.Clear(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.SetNormals(Enumerable.Repeat(Vector3.up, v.Count).ToList()); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            if (fresh) AssetDatabase.CreateAsset(mesh, meshPath); else EditorUtility.SetDirty(mesh);
            var go = new GameObject("Pond surface"); go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
            mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            AssetDatabase.SaveAssets();
            return $"; pond surface {tri.Count / 3} tris, deepest {deepest:0.00} m";
        }

        static Mesh SavePuzzleMesh(string name, MeshB b)
        {
            string path = $"{PuzzleMeshes}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = !mesh;
            if (fresh) mesh = new Mesh { name = name };
            mesh.Clear();
            mesh.SetVertices(b.v); mesh.SetTriangles(b.t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
