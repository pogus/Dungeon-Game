using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Hall v3 (user review 11-29 H1/H2): real keeper statues from the asset library (Remesh Games "Stylized Dungeon - Modular
/// Environment" Statue, Asset Store EULA) baked to a 2.3 m y-up mesh, defaced faces, a stone reliquary chest with a carved
/// face plate instead of the urn + egg, 0.35 s payoffs, wall-mounted pier torches. Rebuilds from v01/Studio_Room_v2backup.prefab.
/// </summary>
public static partial class HallOfFacesCandidate
{
    public const string KeeperDir = "Assets/_Game/Art/Props/HallKeepers";
    const string KeeperFbx = KeeperDir + "/KeeperStatue.fbx";
    public const float KeeperHeight = 2.3f;

    // ---------------------------------------------------------------- statue bake
    public static string BakeKeeper(float frontYaw)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(KeeperFbx);
        var mf = src.GetComponentsInChildren<MeshFilter>(true).First(m => m.name.EndsWith("LOD0"));
        var m0 = mf.sharedMesh;
        var toRoot = src.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
        var v = m0.vertices.Select(p => toRoot.MultiplyPoint3x4(p)).ToArray();
        var n = m0.normals.Select(p => toRoot.MultiplyVector(p).normalized).ToArray();
        var b = new Bounds(v[0], Vector3.zero); foreach (var p in v) b.Encapsulate(p);
        float s = KeeperHeight / b.size.y; var rot = Quaternion.Euler(0, frontYaw, 0);
        for (int i = 0; i < v.Length; i++) { var p = v[i] - new Vector3(b.center.x, b.min.y, b.center.z); v[i] = rot * (p * s); n[i] = rot * n[i]; }
        var tris = m0.triangles;
        if (toRoot.determinant < 0) for (int i = 0; i < tris.Length; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
        var mesh = new UnityEngine.Mesh { name = "Keeper_Statue" };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, m0.uv); mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        SaveFullMesh(mesh, KeeperDir + "/Keeper_Statue.asset");
        KeeperMaterial();
        return "baked " + v.Length + " v, bounds " + mesh.bounds.min.ToString("F3") + mesh.bounds.max.ToString("F3") + " det " + toRoot.determinant.ToString("F2");
    }

    static UnityEngine.Mesh SaveFullMesh(UnityEngine.Mesh m, string path)
    {
        var e = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (!e) { AssetDatabase.CreateAsset(m, path); return m; }
        e.Clear(); e.SetVertices(m.vertices); e.SetNormals(m.normals); e.SetUVs(0, m.uv); e.SetTangents(m.tangents);
        e.SetColors(m.colors); e.SetTriangles(m.triangles, 0); e.RecalculateBounds(); EditorUtility.SetDirty(e); return e;
    }

    public static Material KeeperMaterial()
    {
        string path = KeeperDir + "/Hall_KeeperStatueStone.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(KeeperDir + "/T_Keeper_StoneAlbedo.png"));
        m.SetColor("_BaseColor", new Color(1.0f, .9f, .78f));
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(KeeperDir + "/T_Statue_Normal.png")); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Smoothness", .12f); m.SetFloat("_Metallic", 0);
        m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(m); return m;
    }

    // Orthographic previews (4 sides) of a mesh at y+500, for measuring: 1 px = height/size m, centre = (0, h/2).
    public static string PreviewMesh(string meshPath, string matPath, string outPrefix, int size = 512)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(meshPath); var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        var root = new GameObject("preview") { hideFlags = HideFlags.DontSave };
        var o = new Vector3(0, 500, 0);
        var g = new GameObject("m") { hideFlags = HideFlags.DontSave }; g.transform.SetParent(root.transform); g.transform.position = o;
        g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        var lg = new GameObject("l") { hideFlags = HideFlags.DontSave }; lg.transform.SetParent(root.transform);
        var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.4f; lg.transform.rotation = Quaternion.Euler(35, 200, 0);
        var cam = new GameObject("c") { hideFlags = HideFlags.DontSave }.AddComponent<Camera>(); cam.transform.SetParent(root.transform);
        cam.orthographic = true; float h = mesh.bounds.size.y; cam.orthographicSize = h * .55f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.2f, .25f, .3f);
        cam.nearClipPlane = .1f; cam.farClipPlane = 50; cam.enabled = false;
        var oldAmb = RenderSettings.ambientLight; var oldMode = RenderSettings.ambientMode; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.45f, .45f, .45f);
        var rt = new RenderTexture(size, size, 24) { hideFlags = HideFlags.DontSave }; var img = new Texture2D(size, size, TextureFormat.RGB24, false);
        var c = o + new Vector3(0, h / 2, 0); string log = "";
        try
        {
            foreach (var (name, dir) in new[] { ("front", Vector3.forward), ("right", Vector3.right), ("back", Vector3.back), ("left", Vector3.left), ("top", Vector3.up) })
            {
                cam.transform.position = c + dir * 10; cam.transform.rotation = Quaternion.LookRotation(-dir, dir == Vector3.up ? Vector3.forward : Vector3.up);
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; img.ReadPixels(new Rect(0, 0, size, size), 0, 0); img.Apply(); RenderTexture.active = null;
                File.WriteAllBytes(outPrefix + name + ".png", img.EncodeToPNG());
            }
            log = "ortho half-height " + (h * .55f).ToString("F3") + " centre y " + (h / 2).ToString("F3");
        }
        finally { cam.targetTexture = null; RenderSettings.ambientLight = oldAmb; RenderSettings.ambientMode = oldMode; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(img); Object.DestroyImmediate(root); }
        return log;
    }

    // ---------------------------------------------------------------- v3 build (rerunnable: always starts from the v2 backup)
    const string V2Backup = Folder + "/Studio_Room_v2backup.prefab";
    // statue-local measurements on Keeper_Statue (front +Z): flat face block in the hood y 1.66-1.82, z ~.10-.15
    static readonly Vector3 FaceAnchorPos = new Vector3(0, .175f, .03f), FaceAnchorScale = new Vector3(1.35f, .75f, 1f);
    static readonly Vector3 KElbow = new Vector3(-.36f, 1.22f, .24f), KWrist = new Vector3(-.2f, 1.1f, .56f);

    [MenuItem("Tools/Reliquary/Rooms/Hall of Missing Faces/Polish v3")]
    public static string PolishV3()
    {
        File.Copy(V2Backup, Prefab, true);
        AssetDatabase.ImportAsset(Prefab, ImportAssetOptions.ForceUpdate);
        CreateMaterials();
        var keeperMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(KeeperDir + "/Keeper_Statue.asset");
        var keeperMat = KeeperMaterial();
        var plateMat = Lit("Hall_KeptFacePlate", new Color(.47f, .42f, .36f), .1f);
        var stumpMesh = SaveFullMesh(Clip(keeperMesh, .55f), KeeperDir + "/Keeper_Stump.asset");
        var reliefMesh = SaveFullMesh(FaceRelief(), Generated + "/Hall_KeptFaceRelief.asset");
        var cuffMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(Generated + "/Hall_WristCuff.asset");
        var scarMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(Generated + "/Hall_FaceScar.asset");
        var root = PrefabUtility.LoadPrefabContents(Prefab);
        var log = new List<string>();
        try
        {
            props = root.transform.Find("Studio Design");
            // ---- H1: real keeper statues, every face chiselled away, cuff on the measured left wrist
            int ki = 0; Transform goldCuff = null; UnityEngine.Mesh goldGlyph = null;
            foreach (var k in Keepers)
            {
                var s = Find("Keeper statue " + k.key);
                var glyphMesh = s.GetComponentsInChildren<Transform>(true).First(t => t.name == "Band glyph").GetComponent<MeshFilter>().sharedMesh;
                if (k.key == GoldKey) goldGlyph = glyphMesh;
                Reskin(s, keeperMesh, keeperMat, true);
                Deface(s, scarMesh, new System.Random(31 + ki), ki % 2 == 0);
                var c = Cuff(s, cuffMesh, glyphMesh, k.key == GoldKey, KElbow, KWrist, new Vector3(-.2f, .45f, 1f), .82f);
                if (k.key == GoldKey) goldCuff = c;
                ki++;
            }
            // a cool low fill per keeper outside the sunbeam: the hand-painted stone read near-black under ambient alone
            foreach (var k in Keepers.Where(k => k.key != GoldKey))
            {
                var fl0 = new GameObject("Keeper fill " + k.key).AddComponent<Light>(); fl0.transform.SetParent(Find("Hall keepers"), false);
                fl0.transform.position = new Vector3(k.x + (k.x < 0 ? 1.6f : -1.6f), 3.4f, k.z + .3f);
                fl0.type = LightType.Point; fl0.color = new Color(.78f, .8f, .88f); fl0.intensity = 1.6f; fl0.range = 3.4f; fl0.shadows = LightShadows.None;
            }
            var stump = Find("Keeper stump W -4"); Reskin(stump, stumpMesh, keeperMat, true);
            var toppled = Find("Toppled keeper");
            var tGlyph = toppled.GetComponentsInChildren<Transform>(true).First(t => t.name == "Band glyph").GetComponent<MeshFilter>().sharedMesh;
            Reskin(toppled, keeperMesh, keeperMat, false);
            toppled.rotation = Quaternion.Euler(-90, 64, 0); toppled.localScale = Vector3.one * .92f; toppled.position = Vector3.zero;
            Deface(toppled, scarMesh, new System.Random(41), false);
            Cuff(toppled, cuffMesh, tGlyph, false, KElbow, KWrist, new Vector3(-.2f, .45f, 1f), .82f);
            var tb = Bounds(toppled.gameObject);
            toppled.position += new Vector3(-1.75f - tb.center.x, -tb.min.y, -3.6f - tb.center.z);
            var tbc = toppled.gameObject.AddComponent<BoxCollider>(); var lb = keeperMesh.bounds; tbc.center = lb.center; tbc.size = Vector3.Scale(lb.size, new Vector3(.8f, .95f, .75f));
            tb = Bounds(toppled.gameObject);
            log.Add("toppled bounds " + tb.min.ToString("F2") + tb.max.ToString("F2"));

            var band = Find("Touch the gold band");
            var gp = goldCuff.position; gp.x = Mathf.Max(gp.x, 6.12f); band.position = gp;
            log.Add("gold cuff " + goldCuff.position.ToString("F2") + " band action " + gp.ToString("F2"));
            var sun = Find("Sunbeam on the gold band");
            sun.rotation = Quaternion.LookRotation(goldCuff.position + new Vector3(0, -.2f, 0) - sun.position);

            // ---- H2: stone reliquary with a hinged cover; the kept face is a carved plate standing inside
            var alc = Find("Urn alcove");
            foreach (var n in new[] { "Urn pedestal", "Keeper's urn", "Urn gold band", "Urn band mark grille side", "Urn band mark window side" })
            { var t = Find(n); if (t) Object.DestroyImmediate(t.gameObject); }
            var c0 = new Vector3(5.7f, 3.6f, 12.6f);
            Box("Reliquary plinth", c0 + new Vector3(0, .09f, 0), new Vector3(1.0f, .18f, .8f), stone, alc);
            Box("Reliquary base", c0 + new Vector3(0, .18f + .2f, 0), new Vector3(.8f, .4f, .6f), stone, alc);
            Box("Reliquary gold band", c0 + new Vector3(0, .5f, 0), new Vector3(.812f, .05f, .612f), gold, alc, collider: false);
            float baseTop = 3.6f + .58f;
            foreach (var (dir, nm) in new[] { (Vector3.back, "grille side"), (Vector3.left, "window side") })
            {
                var off = dir == Vector3.back ? new Vector3(0, 0, -.306f) : new Vector3(-.406f, 0, 0);
                var g = MeshGo("Urn band mark " + nm, goldGlyph, gold, alc, c0 + new Vector3(0, .34f, 0) + off, Quaternion.LookRotation(dir));
                g.transform.localScale = Vector3.one * .3f;
            }
            // hinged cover (moving part): pivot at the back bottom edge, opens 100 deg over the back
            var lidMotion = Find("Lift the urn lid motion"); var lid = Find("Urn lid");
            lid.SetParent(alc, true); lidMotion.SetPositionAndRotation(new Vector3(5.7f, baseTop, 12.85f), Quaternion.identity);
            lid.SetParent(lidMotion, false); lid.localPosition = Vector3.zero; lid.localRotation = Quaternion.identity; lid.localScale = Vector3.one;
            Object.DestroyImmediate(lid.GetComponent<Collider>()); Object.DestroyImmediate(lid.GetComponent<MeshRenderer>()); Object.DestroyImmediate(lid.GetComponent<MeshFilter>());
            foreach (Transform ch in lid.Cast<Transform>().ToArray()) Object.DestroyImmediate(ch.gameObject);
            const float cw = .62f, ch2 = .46f, cd = .5f, th = .04f;
            void CoverPart(string name, Vector3 size, Vector3 local, Material m)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(p.GetComponent<Collider>()); p.name = name;
                p.transform.SetParent(lid, false); p.transform.localPosition = local; p.transform.localScale = size; p.GetComponent<Renderer>().sharedMaterial = m;
            }
            CoverPart("Cover top", new Vector3(cw, th, cd), new Vector3(0, ch2 - th / 2, -cd / 2), stone);
            CoverPart("Cover face", new Vector3(cw, ch2 - th, th), new Vector3(0, (ch2 - th) / 2, -cd + th / 2), stone);
            CoverPart("Cover back", new Vector3(cw, ch2 - th, th), new Vector3(0, (ch2 - th) / 2, -th / 2), stone);
            CoverPart("Cover side W", new Vector3(th, ch2 - th, cd - 2 * th), new Vector3(-cw / 2 + th / 2, (ch2 - th) / 2, -cd / 2), stone);
            CoverPart("Cover side E", new Vector3(th, ch2 - th, cd - 2 * th), new Vector3(cw / 2 - th / 2, (ch2 - th) / 2, -cd / 2), stone);
            CoverPart("Cover gold rim", new Vector3(cw + .012f, .035f, cd + .012f), new Vector3(0, ch2 - th - .03f, -cd / 2), gold);
            foreach (var hx in new[] { -.2f, .2f }) Box("Cover hinge", new Vector3(5.7f + hx, baseTop + .015f, 12.865f), new Vector3(.08f, .03f, .03f), dullBronze, alc, collider: false);
            var la = new SerializedObject(Find("Lift the urn lid").GetComponent<TempleRoomAction>());
            la.FindProperty("travel").vector3Value = Vector3.zero; la.FindProperty("turn").vector3Value = new Vector3(100f, 0, 0);
            la.ApplyModifiedPropertiesWithoutUndo();

            var face = Find("Kept face");
            foreach (Transform ch in face.Cast<Transform>().ToArray()) Object.DestroyImmediate(ch.gameObject);
            face.SetPositionAndRotation(new Vector3(5.7f, baseTop + .2f, 12.63f), Quaternion.Euler(-10, 180, 0)); face.localScale = Vector3.one;
            face.GetComponent<MeshFilter>().sharedMesh = reliefMesh; face.GetComponent<Renderer>().sharedMaterial = plateMat;
            var col = face.GetComponent<Collider>(); if (col) Object.DestroyImmediate(col);
            var tablet = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(tablet.GetComponent<Collider>()); tablet.name = "Kept face tablet";
            tablet.transform.SetParent(face, false); tablet.transform.localPosition = new Vector3(0, 0, -.0215f); tablet.transform.localScale = new Vector3(.3f, .4f, .04f);
            tablet.GetComponent<Renderer>().sharedMaterial = plateMat;
            Box("Kept face stand", new Vector3(5.7f, baseTop + .015f, 12.66f), new Vector3(.26f, .03f, .12f), stone, alc, collider: false);
            var fl = new GameObject("Kept face light").AddComponent<Light>(); fl.transform.SetParent(face, false); fl.transform.localPosition = new Vector3(-.22f, .38f, .3f);
            fl.type = LightType.Point; fl.color = new Color(1f, .84f, .64f); fl.intensity = 1.1f; fl.range = 1.2f; fl.shadows = LightShadows.Soft;
            var so = new SerializedObject(face.GetComponent<IndicatorFade>());
            so.FindProperty("duration").floatValue = .35f;
            so.FindProperty("emission").colorValue = new Color(.03f, .024f, .016f);
            so.FindProperty("renderers").arraySize = 2;
            so.FindProperty("renderers").GetArrayElementAtIndex(0).objectReferenceValue = face.GetComponent<Renderer>();
            so.FindProperty("renderers").GetArrayElementAtIndex(1).objectReferenceValue = tablet.GetComponent<Renderer>();
            so.FindProperty("lights").arraySize = 1; so.FindProperty("lights").GetArrayElementAtIndex(0).objectReferenceValue = fl;
            so.ApplyModifiedPropertiesWithoutUndo();
            var lamp = new SerializedObject(Find("Alcove lamp").GetComponent<IndicatorFade>());
            lamp.FindProperty("duration").floatValue = .35f; lamp.ApplyModifiedPropertiesWithoutUndo();
            // dimmer, shorter lamp: at 1.8/3.2 it lit the back wall and the urn-stop camera cut jumped +29/-25 luma (v3 walkthrough 1)
            var al = Find("Alcove lamp").GetComponent<Light>(); al.intensity = 1.0f; al.range = 2.2f;

            // ---- torches flush on the pier faces (they stood 5 cm proud: "floating")
            foreach (var t in props.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("W pier torch ") || t.name.StartsWith("E pier torch ")).ToArray())
            {
                bool west = t.name.StartsWith("W"); var b = Bounds(t.gameObject);
                float target = west ? -3.0f + .01f : 3.0f - .01f, edge = west ? b.min.x : b.max.x;
                t.position += new Vector3(target - edge, 0, 0);
            }

            var theme = RoomStudioTools.ThemeForLevel(1);
            if (theme) theme.Apply(root);
            PrefabUtility.SaveAsPrefabAsset(root, Prefab, out bool ok);
            if (!ok) return "FAIL prefab save";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        var msg = "OK Hall polish v3\n" + string.Join("\n", log);
        File.WriteAllText(JobDir + "/v01-polish-v3.txt", msg);
        return msg;
    }

    static void Reskin(Transform s, UnityEngine.Mesh mesh, Material mat, bool collider)
    {
        foreach (Transform ch in s.Cast<Transform>().ToArray()) Object.DestroyImmediate(ch.gameObject);
        s.GetComponent<MeshFilter>().sharedMesh = mesh; s.GetComponent<Renderer>().sharedMaterial = mat;
        foreach (var c in s.GetComponents<Collider>()) Object.DestroyImmediate(c);
        if (!collider) return;
        var b = mesh.bounds; var bc = s.gameObject.AddComponent<BoxCollider>();
        bc.center = b.center; bc.size = new Vector3(b.size.x * .8f, b.size.y, b.size.z * .75f);
    }

    static void Deface(Transform s, UnityEngine.Mesh scarMesh, System.Random rng, bool browStub)
    {
        var a = new GameObject("Face anchor").transform; a.SetParent(s, false); a.localPosition = FaceAnchorPos; a.localScale = FaceAnchorScale;
        Local(MeshGo("Chiselled face", scarMesh, scar, a, Vector3.zero, Quaternion.identity));
        ChiselStrokes(a, rng, browStub);
    }

    // everything above y is pressed down onto the cut: a stump with a flat broken top
    static UnityEngine.Mesh Clip(UnityEngine.Mesh src, float y)
    {
        var m = Object.Instantiate(src); var v = m.vertices; var n = m.normals;
        for (int i = 0; i < v.Length; i++) if (v[i].y > y) { v[i].y = y; n[i] = Vector3.up; }
        m.vertices = v; m.normals = n; m.RecalculateBounds(); m.RecalculateTangents(); m.name = "Keeper_Stump"; return m;
    }


    const float FaceW = .26f, FaceH = .36f;
    static float G(float x, float y, float cx, float cy, float sx, float sy) => Mathf.Exp(-((x - cx) * (x - cx) / (sx * sx) + (y - cy) * (y - cy) / (sy * sy)));
    // relief height (m) at plate coords u,w in -1..1
    static float FaceZ(float u, float w)
    {
        float e = u * u / (.78f * .78f) + w * w / (.92f * .92f), z = 0;
        if (e >= 1) return 0;
        z = .016f * Mathf.Sqrt(1 - e) + .003f;
        z += .007f * G(u, w, 0, .27f, .55f, .07f);                                                   // brow
        z -= .008f * (G(u, w, -.3f, .1f, .17f, .08f) + G(u, w, .3f, .1f, .17f, .08f));               // eye hollows
        z += .003f * (G(u, w, -.3f, .07f, .14f, .045f) + G(u, w, .3f, .07f, .14f, .045f));           // closed lids
        z -= .004f * (G(u, w, -.3f, .095f, .13f, .016f) + G(u, w, .3f, .095f, .13f, .016f));         // lid crease
        z += .02f * G(u, 0, 0, 0, .09f, 1) * Mathf.Clamp01((.24f - w) / .45f) * (w > -.3f ? 1 : G(u, w, 0, -.3f, .16f, .05f)); // nose
        z -= .004f * (G(u, w, -.07f, -.33f, .035f, .02f) + G(u, w, .07f, -.33f, .035f, .02f));      // nostrils
        z += .006f * G(u, w, 0, -.46f, .22f, .04f) + .005f * G(u, w, 0, -.56f, .18f, .04f);          // lips
        z -= .005f * G(u, w, 0, -.51f, .22f, .016f);                                                 // mouth line
        z += .007f * G(u, w, 0, -.78f, .2f, .09f);                                                   // chin
        z -= .004f * (G(u, w, -.42f, -.2f, .14f, .14f) + G(u, w, .42f, -.2f, .14f, .14f));            // under the cheekbones
        return z * Mathf.Clamp01((1 - e) * 6) * 3.2f;
    }
    // carved face relief, 0.26 x 0.36 m, front +Z, flat back at z 0: oval dome, brow, closed eyes, nose, lips, chin
    static UnityEngine.Mesh FaceRelief()
    {
        const int nx = 80, ny = 112; const float W = FaceW, H = FaceH;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                float u = i / (float)nx * 2 - 1, w = j / (float)ny * 2 - 1, z = FaceZ(u, w);
                v.Add(new Vector3(u * W / 2, w * H / 2, z)); uv.Add(new Vector2(i / (float)nx, j / (float)ny));
            }
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                t.AddRange(new[] { a, b, d, a, d, c }); // front faces +Z (a viewer on +Z sees x mirrored)
            }
        var m = new UnityEngine.Mesh { name = "Hall_KeptFaceRelief" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
        return m;
    }
}
