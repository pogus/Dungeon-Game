using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;
using Object = UnityEngine.Object;

// Candidate-only finishing and Play evidence. The shell and mechanisms are authored by Room Studio.
[InitializeOnLoad]
public static class LastWayOutCandidate
{
    internal const string Job = "96c6f18e52d94b049c1a2b381bee41ce";
    internal const string Folder = "Assets/_Game/Rooms/StudioDrafts/" + Job + "/v01";
    internal const string Evidence = "Docs/Hub/RoomStories/captures/lwo";
    const string Pending = "LWO.Capture";
    static Transform props;
    static Material bronze, wood, rope, stone;

    static LastWayOutCandidate()
    {
        EditorApplication.playModeStateChanged += s => {
            if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending,false)) return;
            SessionState.EraseBool(Pending); EditorApplication.delayCall += CaptureRun;
        };
    }

    public static void FinishCandidate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
        Directory.CreateDirectory(Folder + "/Generated");
        var root = PrefabUtility.LoadPrefabContents(Folder + "/Studio_Room.prefab");
        try
        {
            props = root.transform.Find("Studio Design");
            bronze = Material("Bronze", new Color(.22f,.15f,.065f), .5f);
            wood = Material("Oak", new Color(.28f,.13f,.055f));
            rope = Material("Rope", new Color(.54f,.35f,.16f));
            stone = Find("Theme Wall gate jamb east").GetComponent<Renderer>().sharedMaterial;
            var plan=JsonUtility.FromJson<RoomStudioTools.Plan>(File.ReadAllText("Library/RoomStudio/"+Job+"/v01-plan.json"));
            foreach(var p in plan.pieces.Where(p=>p.kind=="prefab" && p.asset.Contains("/Models/lwo-")))
            {
                var t=Find(p.name);if(!t)continue;
                t.localRotation=Quaternion.Euler(p.rotation)*Quaternion.Euler(-90,0,0);
                t.localScale=new Vector3(p.size.x,p.size.z,p.size.y)*100;
            }
            var balustrade=Find("Theme Wall stair balustrade");
            balustrade.localPosition=new Vector3(-7.35f,.45f,7);balustrade.localScale=new Vector3(.3f,.9f,8);
            // Visual traces and effects must never become movement obstacles.
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                t.tag = "Untagged";
                if (t.name.StartsWith("Footprint") || t.name.StartsWith("Daylight shaft") || t.name == "Daylight beyond" ||
                    t.name.StartsWith("Rope to") || t.name.StartsWith("Rope coil") || t.name == "Canal water" ||
                    t.name.StartsWith("Trailing ivy") || t.name.StartsWith("Fern"))
                    foreach(var c in t.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
            var door = Find("Gate leaf");
            if (door && door.GetComponent<MeshRenderer>())
            {
                var g=Fit("Assets/_Game/Art/Hub/Kit/SlavicHut/FantasySlavicHut/Prefabs/SM_Door.prefab",door.parent,
                    new Vector3(-1.98f,2.475f,-2.6f),new Vector3(.4f,4.85f,3.5f),90);
                g.name="Gate leaf fitted oak"; Object.DestroyImmediate(door.gameObject);
            }
            foreach(var t in props.Cast<Transform>().Where(t=>t.name.StartsWith("Gate leaf band")).ToArray())Object.DestroyImmediate(t.gameObject);
            foreach(var r in Find("Gate leaf fitted oak").GetComponentsInChildren<Renderer>()) ConvertMaterials(r);
            var oakSurface=Material("CarvedOakSurface",Color.white);
            oakSurface.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/Hub/Kit/SlavicHut/FantasySlavicHut/Textures/T_Door_B.png"));
            AssetDatabase.SaveAssetIfDirty(oakSurface);
            foreach(var r in Find("Gate leaf fitted oak").GetComponentsInChildren<Renderer>())r.sharedMaterial=oakSurface;
            foreach(var t in props.Cast<Transform>().Where(t=>t.name.StartsWith("Gate leaf tree")))
                t.GetComponent<Renderer>().sharedMaterial=wood;
            var dropped=Find("Dropped lantern frame");
            if (dropped && dropped.GetComponent<MeshRenderer>())
            {
                var path=AssetDatabase.FindAssets("SM_Lantern01 t:Prefab").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
                if(string.IsNullOrEmpty(path))throw new IOException("Catalog lantern not imported yet.");
                var holder=new GameObject("Dropped lantern fitted").transform;holder.SetParent(dropped.parent,false);
                holder.localPosition=Vector3.zero;
                var g=Fit(path,holder,new Vector3(2.65f,.25f,-2.4f),new Vector3(.42f,.65f,.38f),0);
                g.transform.RotateAround(new Vector3(2.65f,.25f,-2.4f),Vector3.forward,88);
                foreach(var r in g.GetComponentsInChildren<Renderer>())ConvertMaterials(r);
                Object.DestroyImmediate(dropped.gameObject);
            }
            var glow=Find("Hung lantern glow");glow.position=new Vector3(2.65f,2.1f,-1.45f);
            foreach(var t in Find("Hang the lantern motion").GetComponentsInChildren<Transform>(true))GameObjectUtility.SetStaticEditorFlags(t.gameObject,0);
            var light=glow.GetComponent<Light>();light.intensity=3.6f;light.range=5;
            var fade=glow.GetComponent<IndicatorFade>() ?? glow.gameObject.AddComponent<IndicatorFade>();
            var fs=new SerializedObject(fade);fs.FindProperty("lights").arraySize=1;fs.FindProperty("lights").GetArrayElementAtIndex(0).objectReferenceValue=light;fs.ApplyModifiedPropertiesWithoutUndo();
            Find("Rope to bollard").GetComponentInChildren<Renderer>().sharedMaterial=rope;
            Find("Lantern hook bracket").GetComponentInChildren<Renderer>().sharedMaterial=bronze;
            Find("Oak wedge").GetComponentInChildren<Renderer>().sharedMaterial=wood;
            var coil=Find("Rope coil at bollard");
            if(coil && coil.GetComponent<MeshRenderer>())
            {
                var g=Fit("Assets/_Game/Art/Hub/Kit/NordicH2/NordicVillage/Art/Prefabs/SM_Rope01.prefab",props,new Vector3(-6,.09f,-6.9f),new Vector3(.7f,.16f,.7f),0);
                g.name="Abandoned rope coil";foreach(var r in g.GetComponentsInChildren<Renderer>())r.sharedMaterial=rope;
                foreach(var c in g.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
                Object.DestroyImmediate(coil.gameObject);
            }
            var bollard=Find("Rope bollard");
            if(bollard.GetComponent<BoxCollider>())
            {
                Object.DestroyImmediate(bollard.gameObject);
                var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);g.name="Rope bollard";g.transform.SetParent(props,false);
                g.transform.position=new Vector3(-6,.55f,-6);g.transform.localScale=new Vector3(.8f,.55f,.8f);
                Object.DestroyImmediate(g.GetComponent<Collider>());g.AddComponent<MeshCollider>().sharedMesh=g.GetComponent<MeshFilter>().sharedMesh;
                g.GetComponent<Renderer>().sharedMaterial=stone;
            }
            // Actual words accompany the established symbolic marks; all scales remain positive.
            foreach(var t in props.Cast<Transform>().Where(t=>t.name.StartsWith("Inscription ")).ToArray())Object.DestroyImmediate(t.gameObject);
            Text("Kiva? 1","Kiva?",new Vector3(-3.5f,1.9f,.786f),180,7);
            Text("Kiva? 2","Kiva?",new Vector3(-5.5f,2.65f,.786f),180,5);
            Text("Kiva? 3","Kiva?",new Vector3(3.4f,2.1f,.786f),180,6);
            Text("Ro.","Ro.",new Vector3(3.65f,1.8f,-.786f),0,8);
            // Remove coincident glyphs behind the legible words; retain her signature below the answer.
            foreach(var t in props.Cast<Transform>().Where(t=>t.name.StartsWith("Kiva call") || t.name=="Ro answer").ToArray())Object.DestroyImmediate(t.gameObject);
            var mark=Find("Her mark under the answer");mark.position=new Vector3(3.65f,.95f,-.79f);
            mark.localScale=Vector3.one*.42f;
            // Repeat the canopy silhouette in the canal aisle and keep the texture atlas on foliage.
            var vine=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_Vine.mat");
            if(!vine)vine=AssetDatabase.FindAssets("Hub_Vine t:Material").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).FirstOrDefault();
            foreach(var t in props.Cast<Transform>().Where(t=>t.name.StartsWith("Trailing ivy")))
                if(vine)foreach(var r in t.GetComponentsInChildren<Renderer>())r.sharedMaterial=vine;
            foreach(var r in root.GetComponentsInChildren<Renderer>(true))ConvertMaterials(r);
            var traces=Material("DustFootprints",new Color(.23f,.14f,.065f));
            foreach(var t in props.Cast<Transform>().Where(t=>t.name.StartsWith("Footprint")))foreach(var r in t.GetComponentsInChildren<Renderer>())r.sharedMaterial=traces;
            foreach(var t in props.Cast<Transform>().Where(t=>t.name.StartsWith("LWO light")))Object.DestroyImmediate(t.gameObject);
            AddLight("LWO light door",new Vector3(-.5f,3,-5.8f),new Color(1,.88f,.65f),3.5f,9);
            AddLight("LWO light canal",new Vector3(7.8f,2,-7),new Color(.45f,.72f,.8f),2.6f,12);
            AddLight("LWO light daylight",new Vector3(-7.6f,9,11),new Color(.76f,.86f,1),7,16);
            var leaf=Material("LeafCarving",new Color(.6f,.36f,.15f));
            foreach(var t in props.Cast<Transform>().Where(t=>t.name.StartsWith("Gate leaf tree")))t.GetComponent<Renderer>().sharedMaterial=leaf;
            var fernSurface=Material("FernLeaves",new Color(.32f,.46f,.12f));
            foreach(var t in props.Cast<Transform>().Where(t=>t.name.StartsWith("Fern")))foreach(var r in t.GetComponentsInChildren<Renderer>())r.sharedMaterial=fernSurface;
            foreach(var name in new[]{"Fallen arch stone","Daylight roots"})
            {
                var t=Find(name);var b=Bounds(t.gameObject);float ratio=2.5f/Mathf.Max(b.size.x,b.size.y,b.size.z);t.localScale*=ratio;
                b=Bounds(t.gameObject);t.position+=new Vector3(-9.7f,6.9f,name=="Fallen arch stone"?13.3f:11.9f)-b.center;
            }
            // Clamp only decorative imported meshes into the footprint, never the socket shell.
            foreach(var t in props.Cast<Transform>().Where(t=>t.name.StartsWith("Trailing ivy")||t.name.StartsWith("Fern")||t.name.StartsWith("Fallen")||t.name.StartsWith("Daylight roots")||t.name.StartsWith("Steady sconce")))
            {
                if(t.GetComponentsInChildren<Renderer>(true).Length==0)continue; var b=Bounds(t.gameObject);var d=Vector3.zero;
                if(b.min.x < -10.7f)d.x=-10.7f-b.min.x;if(b.max.x>10.7f)d.x=10.7f-b.max.x;
                if(b.min.z < -14.7f)d.z=-14.7f-b.min.z;if(b.max.z>14.7f)d.z=14.7f-b.max.z;t.position+=d;
            }
            foreach(var l in root.GetComponentsInChildren<Light>(true)){l.lightmapBakeType=LightmapBakeType.Realtime; l.shadows=LightShadows.None;}
            foreach(var t in props.Cast<Transform>().Where(t=>t.name.StartsWith("Steady sconce") && !t.name.Contains("light")))
                foreach(var f in t.GetComponentsInChildren<MeshFilter>())if(!f.GetComponent<Collider>())f.gameObject.AddComponent<MeshCollider>().sharedMesh=f.sharedMesh;
            PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Studio_Room.prefab");
            Debug.Log("LWO finishing saved candidate only.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Second pass (Claude, 2026-11-29): light + composition + legible lit scratches, on top of Astra's FinishCandidate.
    // Idempotent: removes its own "LWO2" objects first. No mechanic, route or collider change on the walk/stair geometry.
    // ---------------------------------------------------------------------------------------------------------------
    internal static readonly Color LookAmbient = new Color(.2f,.19f,.175f);
    const string Kit = "Assets/_Game/Art/Hub/Kit/";

    public static void PolishV2()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
        var root = PrefabUtility.LoadPrefabContents(Folder + "/Studio_Room.prefab");
        try
        {
            props = root.transform.Find("Studio Design");
            foreach (var t in props.Cast<Transform>().Where(t => t.name.StartsWith("LWO2 ") || t.name.StartsWith("Inscription ")).ToArray()) Object.DestroyImmediate(t.gameObject);
            // 1. Light: drop the flat fills, keep warm steady pools, one cool daylight source on the landing.
            foreach (var n in new[]{"Inner side cool fill","Outer side warm fill","LWO light door","LWO light canal","LWO light daylight","Daylight shaft 0","Daylight shaft 1"})
            { var t = Find(n); if (t) Object.DestroyImmediate(t.gameObject); }
            foreach (var l in props.GetComponentsInChildren<Light>(true))
            {
                l.lightmapBakeType = LightmapBakeType.Realtime;
                if (l.name.StartsWith("Steady sconce light")) { l.color = new Color(1f,.6f,.3f); l.intensity = 5f; l.range = 6.5f; }
                else if (l.name.StartsWith("Canal lamp")) { l.color = new Color(.5f,.72f,.78f); l.intensity = 1.1f; l.range = 4.5f; }
                else if (l.name == "Daylight spill") { l.color = new Color(.72f,.84f,1f); l.intensity = 130f; l.range = 26f; l.spotAngle = 34; l.innerSpotAngle = 16; l.shadows = LightShadows.Soft;
                    l.transform.rotation = Quaternion.LookRotation(new Vector3(.3f,0,-1.2f) - l.transform.position); }
                else if (l.name == "Daylight landing fill") { l.color = new Color(.66f,.78f,.95f); l.intensity = 2.5f; l.range = 9f; }
                else if (l.name == "Hung lantern glow") { l.color = new Color(1f,.64f,.33f); l.intensity = 4.5f; l.range = 5.5f; }
            }
            // Sconce 3 hung in the open arcade gap (z 9) at head height and its collider stopped the controller (recovery route FAIL):
            // mount it on pier 3's west face instead. Wall sconces sit above 1.5 m: decorative, no colliders (no snag, no foothold).
            var s3 = Find("Steady sconce 3"); if (s3) s3.position = new Vector3(6.1f, 2.3f, 11.5f);
            var l3 = Find("Steady sconce light 3"); if (l3) l3.position = new Vector3(5.3f, 2.9f, 11.5f);
            foreach (var t in props.Cast<Transform>().Where(t => t.name.StartsWith("Steady sconce")))
                foreach (var c in t.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            AddLight("LWO2 light daylight bounce outer side", new Vector3(-1f,4.5f,5.5f), new Color(.62f,.74f,.92f), 3.2f, 12f);
            Clutter(Kit + "SyntyTemples/Prefabs/Props/ST_Prop_Candles_01.prefab", "LWO2 candles left by the wedge", new Vector3(-2.7f,0,-4.9f), 20, .8f, false);
            AddLight("LWO2 light candles", new Vector3(-2.5f,.9f,-4.5f), new Color(1f,.62f,.3f), 2.6f, 4.8f);
            var torchPath = Kit + "SyntyTemples/Prefabs/Props/ST_Prop_Torch_01.prefab";
            var torch = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(torchPath), props);
            torch.name = "LWO2 steady sconce gate outer"; torch.transform.position = new Vector3(-6.1f,2.3f,.80f); torch.transform.rotation = Quaternion.identity;
            foreach (var c in torch.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            AddLight("LWO2 light gate outer sconce", new Vector3(-6.1f,3.4f,1.45f), new Color(1f,.6f,.3f), 3.2f, 6.5f);
            // 2. One cool daylight shaft: light from the broken daylight arch falls through the gate opening onto the inner floor (static, additive, faint).
            var shaftMat = Mat("LWO2_Shaft", Shader.Find("Universal Render Pipeline/Particles/Unlit"), m => {
                m.SetColor("_BaseColor", new Color(.55f,.68f,.9f,.035f)); m.SetFloat("_Surface",1); m.SetFloat("_Blend",2);
                m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend",(float)BlendMode.One); m.SetFloat("_ZWrite",0); m.SetFloat("_Cull",0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue=(int)RenderQueue.Transparent; m.SetOverrideTag("RenderType","Transparent");
                // Fade out near the camera: the follow camera walks through this shaft, and full-screen additive layers washed the view.
                m.SetFloat("_CameraFadingEnabled",1); m.SetFloat("_CameraNearFadeDistance",1.5f); m.SetFloat("_CameraFarFadeDistance",5f);
                m.SetVector("_CameraFadeParams", new Vector4(1.5f, 1f/(5f-1.5f), 0, 0)); m.EnableKeyword("_FADING_ON"); });
            var shaft = MeshGo("LWO2 daylight shaft", Shaft(new Vector3(-6.2f,7.35f,10.6f), new Vector3(.75f,.02f,-1.9f), .35f, .95f), shaftMat, "Shaft");
            shaft.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // 3. Water and ivy read as water and leaves.
            var water = Find("Canal water");
            if (water) { var wr = water.GetComponentInChildren<Renderer>(); var src = wr.sharedMaterial;
                if (!src.name.StartsWith("LWO2")) wr.sharedMaterial = Mat("LWO2_CanalWater", src.shader, m => { m.CopyPropertiesFromMaterial(src); m.SetColor("_BaseColor", new Color(.05f,.11f,.11f,1)); m.SetFloat("_Smoothness",.93f); m.SetFloat("_Metallic",.1f); }); }
            var vine = AssetDatabase.FindAssets("Hub_Vine t:Material").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Material>).FirstOrDefault();
            if (vine) { var iv = Mat("LWO2_Ivy", vine.shader, m => { m.CopyPropertiesFromMaterial(vine); m.SetColor("_BaseColor", new Color(.55f,.82f,.4f)); });
                foreach (var t in props.Cast<Transform>().Where(t => t.name.StartsWith("Trailing ivy"))) foreach (var r in t.GetComponentsInChildren<Renderer>()) r.sharedMaterial = iv; }
            // 4. Scratched words, lit by the room (baked TMP meshes on an alpha-clipped URP Lit material, so the lantern reveals them).
            var rng = new System.Random(14);
            var spots = new[]{ new Vector2(-9.2f,1.1f), new Vector2(-8.3f,2.9f), new Vector2(-7.6f,1.5f), new Vector2(-8.9f,4.1f), new Vector2(-7.2f,3.7f),
                new Vector2(-4.8f,1.0f), new Vector2(-4.3f,2.6f), new Vector2(-3.2f,1.7f), new Vector2(-5.2f,3.9f), new Vector2(-3.0f,3.4f),
                new Vector2(3.0f,1.2f), new Vector2(4.4f,2.3f), new Vector2(3.3f,3.5f), new Vector2(5.4f,1.0f) };
            var texts = new System.Collections.Generic.List<TextMeshPro>();
            for (int i = 0; i < spots.Length; i++)
                texts.Add(Text3("Kiva? " + i, "Kiva?", new Vector3(spots[i].x, spots[i].y, .80f), 180, (float)rng.NextDouble()*14-7, 3.2f + (float)rng.NextDouble()*3.2f));
            texts.Add(Text3("Ro.", "Ro.", new Vector3(3.6f,1.95f,-.80f), 0, -2, 7.5f));
            var mark = Find("Her mark under the answer"); if (mark) mark.position = new Vector3(3.6f,1.05f,-.79f);
            var scratch = ScratchMaterial(texts[0].font);
            foreach (var t in texts)
            {
                var mesh = new UnityEngine.Mesh { name = "LWO2_" + t.gameObject.name.Replace("?","Q").Replace(".","").Replace(" ","_") };
                var src = t.mesh; mesh.vertices = src.vertices; mesh.triangles = src.triangles;
                var uv = new System.Collections.Generic.List<Vector4>(); src.GetUVs(0, uv); mesh.SetUVs(0, uv.Select(u => new Vector2(u.x,u.y)).ToList());
                mesh.normals = src.vertices.Select(_ => Vector3.back).ToArray(); mesh.RecalculateBounds();
                var go = t.gameObject; Object.DestroyImmediate(t); Object.DestroyImmediate(go.GetComponent<MeshRenderer>()); Object.DestroyImmediate(go.GetComponent<MeshFilter>());
                go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh);
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = scratch; mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            // 5. Purposeful clutter: what the escape left behind. Small loose items have no colliders (never a snag or a step).
            string N = Kit + "NordicH2/NordicVillage/Art/Prefabs/", T = Kit + "SyntyTemples/Prefabs/Props/";
            Clutter(N+"SM_Sack03.prefab", "LWO2 dropped sack", new Vector3(-9.9f,0,-1.6f), 35, .9f, true);
            Clutter(N+"SM_Sack03.prefab", "LWO2 dropped sack 2", new Vector3(-9.2f,0,-.9f), 110, .8f, true);
            Clutter(N+"SM_Bucket.prefab", "LWO2 tipped bucket", new Vector3(3.6f,.18f,-7.6f), 0, 1f, false, new Vector3(0,40,90));
            Clutter(N+"SM_Bowl01.prefab", "LWO2 dropped bowl", new Vector3(-2.6f,0,-6.8f), 60, 1f, false);
            Clutter(N+"SM_Bowl02.prefab", "LWO2 dropped bowl 2", new Vector3(5.3f,0,-1.6f), 200, 1f, false);
            Clutter(T+"ST_Prop_Vase_04.prefab", "LWO2 fallen jar", new Vector3(5.4f,.22f,-2.6f), 0, .8f, false, new Vector3(0,70,88));
            Clutter(N+"SM_Sack03.prefab", "LWO2 sack left at the stair", new Vector3(3.7f,0,2.0f), 250, .85f, true);
            Clutter(N+"SM_Plank01.prefab", "LWO2 dropped plank", new Vector3(3.2f,.05f,3.1f), 20, 1f, false, new Vector3(0,20,0));
            Clutter(T+"ST_Prop_Rocks_01.prefab", "LWO2 rubble below the arch", new Vector3(-7.2f,6.0f,13.9f), 30, .6f, false);
            Clutter(T+"ST_Prop_Rocks_01.prefab", "LWO2 rubble corner", new Vector3(-10.2f,0,-13.8f), 120, .7f, false);
            foreach (var r in props.GetComponentsInChildren<Renderer>(true)) ConvertMaterials(r);
            PrefabUtility.SaveAsPrefabAsset(root, Folder + "/Studio_Room.prefab");
            Debug.Log("LWO PolishV2 saved candidate only.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Third pass (Claude, 2026-11-29, Fable review of v2): words as carved strokes (dark groove + light lip), "Ro." only lit
    // by the hung lantern (rendering layer 2), a lit gate leaf, a warm narrow daylight shaft, foot-shaped prints, greenery,
    // a steady torch flame, teal canal. Idempotent: removes its own "LWO3 " objects and the v2 font words / shaft.
    // No change to walk, stair or gate colliders (the oak wedge collider stays under the 0.35 m step offset).
    // ---------------------------------------------------------------------------------------------------------------
    const uint RoLayer = 1u << 2;   // "Light Layer 2": only the hung lantern lights her answer.
    static readonly System.Collections.Generic.Dictionary<char, Vector2[][]> Glyphs = new System.Collections.Generic.Dictionary<char, Vector2[][]> {
        {'K', new[]{ P(0,0, 0,1), P(.5f,1, .05f,.48f, .5f,0) }},
        {'i', new[]{ P(.08f,0, .08f,.6f), P(.08f,.8f, .1f,.9f) }},
        {'v', new[]{ P(0,.6f, .24f,0, .48f,.62f) }},
        {'a', new[]{ P(.44f,.6f, .44f,0), P(.44f,.44f, .18f,.58f, 0,.32f, .14f,.02f, .44f,.16f) }},
        {'?', new[]{ P(0,.78f, .14f,1, .38f,1, .48f,.8f, .24f,.55f, .24f,.32f), P(.24f,.12f, .25f,0) }},
        {'R', new[]{ P(0,0, 0,1, .38f,1, .5f,.85f, .4f,.56f, 0,.54f), P(.16f,.55f, .52f,0) }},
        {'o', new[]{ P(.25f,.6f, 0,.44f, 0,.15f, .25f,0, .5f,.15f, .5f,.44f, .25f,.6f) }},
        {'.', new[]{ P(.05f,.09f, .06f,0) }},
    };
    static readonly System.Collections.Generic.Dictionary<char, float> Advance = new System.Collections.Generic.Dictionary<char, float>{{'K',.62f},{'i',.28f},{'v',.6f},{'a',.6f},{'?',.55f},{'R',.62f},{'o',.62f},{'.',.2f}};
    static Vector2[] P(params float[] xy){ var r = new Vector2[xy.Length/2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(xy[2*i], xy[2*i+1]); return r; }

    class Strokes { public readonly System.Collections.Generic.List<Vector3> v = new System.Collections.Generic.List<Vector3>(), n = new System.Collections.Generic.List<Vector3>(); public readonly System.Collections.Generic.List<int> t = new System.Collections.Generic.List<int>(); }

    // One word on a wall plane. centre on the wall face; normal = wall normal; right = reading direction.
    static void Carve(Strokes groove, Strokes lip, System.Random rng, string word, Vector3 centre, Vector3 normal, float height, float tilt, float width, float letterJitter, float slip = 0)
    {
        var right = Vector3.Cross(Vector3.up, -normal).normalized;   // the reader's right, facing the wall
        float total = word.Sum(c => Advance[c]) * height; float x = -total / 2;
        var rot = Quaternion.AngleAxis(tilt, normal);
        float J() => ((float)rng.NextDouble() * 2 - 1);
        Vector2 last = Vector2.zero;
        foreach (var c in word)
        {
            float a = J() * letterJitter * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a), half = Advance[c] * height * .5f;
            foreach (var line in Glyphs[c])
            {
                var pts = line.Select(p => { var q = new Vector2(p.x * height - half * .8f, (p.y - .5f) * height); q = new Vector2(q.x*ca - q.y*sa, q.x*sa + q.y*ca);
                    return new Vector2(x + half + q.x + J() * .015f, q.y + J() * .015f); }).ToArray();
                for (int i = 0; i < pts.Length - 1; i++) Segment(groove, lip, centre, normal, right, rot, pts[i], pts[i+1], width * (.85f + .3f * (float)rng.NextDouble()));
                last = pts[pts.Length-1];
            }
            x += Advance[c] * height;
        }
        if (slip > 0) Segment(groove, lip, centre, normal, right, rot, last, last + new Vector2(slip, -slip * .55f), width * .7f);
    }

    static void Segment(Strokes groove, Strokes lip, Vector3 centre, Vector3 normal, Vector3 right, Quaternion rot, Vector2 a, Vector2 b, float w)
    {
        Vector3 W(Vector2 p) => centre + rot * (right * p.x + Vector3.up * p.y);
        var pa = W(a); var pb = W(b); var dir = (pb - pa); if (dir.sqrMagnitude < 1e-6f) dir = Vector3.up * .01f;
        var d = dir.normalized; var side = Vector3.Cross(normal, d).normalized;
        pa -= d * w * .5f; pb += d * w * .5f;
        void Quad(Strokes s, Vector3 off, float half)
        {
            int k = s.v.Count;
            s.v.Add(pa - side*half + off); s.v.Add(pa + side*half + off); s.v.Add(pb + side*half + off); s.v.Add(pb - side*half + off);
            for (int i = 0; i < 4; i++) s.n.Add(normal);
            s.t.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
        }
        Quad(groove, normal * .007f, w * .5f);
        Quad(lip, normal * .004f - Vector3.up * .012f, w * .5f);   // the lit lower edge of the cut
    }

    static UnityEngine.Mesh Build(Strokes s, string name)
    {
        var m = new UnityEngine.Mesh { name = name }; m.SetVertices(s.v); m.SetNormals(s.n); m.SetTriangles(s.t, 0); m.RecalculateBounds(); return m;
    }

    static float FloorTop(Vector3 p)
    {
        float best = 0; bool any = false;
        foreach (var r in props.GetComponentsInChildren<Renderer>())
        {
            if (!r.name.StartsWith("Theme Floor")) continue; var b = r.bounds;
            if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) continue;
            if (b.max.y > p.y + 1.2f) continue; // stair treads above the print's level
            if (!any || b.max.y > best) { best = b.max.y; any = true; }
        }
        return any ? best : 0;
    }

    // Left/right foot pairs along a polyline: 0.27 x 0.10 m soles, heel narrower, yawed along the path.
    static void Prints(Strokes s, Vector3[] path, float stride, float lateral, float phase, System.Random rng)
    {
        float along = phase; int foot = 0;
        for (int i = 0; i < path.Length - 1; i++)
        {
            var a = path[i]; var b = path[i+1]; float len = Vector3.Distance(new Vector3(a.x,0,a.z), new Vector3(b.x,0,b.z));
            var dir = new Vector3(b.x-a.x, 0, b.z-a.z).normalized; var side = new Vector3(dir.z, 0, -dir.x);
            for (; along < len; along += stride, foot++)
            {
                var c = Vector3.Lerp(a, b, along/len) + side * (foot % 2 == 0 ? lateral : -lateral);
                bool stair = c.x < -8.55f && c.z > 3.0f && c.z < 10.95f;
                if (stair) c.z = 3.2f + .4f * Mathf.Round((c.z - 3.2f) / .4f);
                c.y = stair ? .3f + .15f * Mathf.Round((c.z - 3.2f) / .4f) + .2f : c.y + .2f;
                c.y = FloorTop(c) + .006f;
                var f = Quaternion.AngleAxis(((float)rng.NextDouble()*2-1) * 9, Vector3.up) * dir; var sd = new Vector3(f.z, 0, -f.x);
                if (stair) { f = Vector3.forward; sd = Vector3.right; }
                // 6-point sole: toe wide, heel narrow.
                var o = new[]{ new Vector2(-.04f,-.135f), new Vector2(.04f,-.135f), new Vector2(.05f,.02f), new Vector2(.045f,.12f), new Vector2(-.045f,.13f), new Vector2(-.05f,.02f) };
                int k = s.v.Count;
                foreach (var q in o) { s.v.Add(c + sd * q.x + f * q.y); s.n.Add(Vector3.up); }
                s.t.AddRange(new[]{ k,k+2,k+1, k,k+5,k+2, k+5,k+3,k+2, k+5,k+4,k+3 });
            }
            along -= len;
        }
    }

    public static void PolishV3()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
        var root = PrefabUtility.LoadPrefabContents(Folder + "/Studio_Room.prefab");
        try
        {
            props = root.transform.Find("Studio Design");
            foreach (var t in props.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("LWO3 ") || t.name.StartsWith("LWO2 scratched") || t.name == "LWO2 daylight shaft").ToArray()) if (t) Object.DestroyImmediate(t.gameObject);
            var rng = new System.Random(31);
            Material Solid(string n, Color c, float smooth, bool twoSided = true) => Mat(n, Shader.Find("Universal Render Pipeline/Lit"), m => {
                m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0); if (twoSided) m.SetFloat("_Cull", 0); NoSky(m); });
            // 1. Carved words. Groove = stone x .45 (matte), lip = stone x 1.25 (the cut catches light on its lower edge).
            var stoneTone = new Color(.42f,.35f,.27f);
            var grooveMat = Solid("LWO3_Groove", stoneTone * .45f, .05f); var lipMat = Solid("LWO3_GrooveLip", stoneTone * 1.25f, .15f);
            var kg = new Strokes(); var kl = new Strokes(); var outer = Vector3.forward; const float of = .75f;
            // (x, y, height, tilt, word) : crowded round the opening at hand height, 3 large frantic, 2 overlapping, one unfinished, 3 high.
            var calls = new (float x, float y, float h, float tilt, string w, float slip)[]{
                (-3.2f,1.6f,.6f,12,"Kiva?",0), (3.3f,1.9f,.6f,-14,"Kiva?",0), (-4.4f,2.15f,.55f,-10,"Kiva?",0),
                (-2.95f,1.2f,.36f,8,"Kiva?",0), (3.75f,1.38f,.34f,6,"Kiva?",0), (2.75f,1.0f,.4f,-5,"Kiv",.6f),
                (-3.6f,2.95f,.3f,4,"Kiva?",0), (4.3f,2.85f,.32f,-7,"Kiva?",0), (-5.4f,2.7f,.3f,9,"Kiva?",0),
                (-2.65f,2.3f,.28f,-6,"Kiva?",0), (2.65f,2.35f,.28f,5,"Kiva?",0), (-5.3f,1.3f,.3f,-4,"Kiva?",0),
                (4.85f,1.9f,.3f,3,"Kiva?",0), (-6.25f,1.75f,.26f,6,"Kiva?",0) };
            foreach (var c in calls) Carve(kg, kl, rng, c.w, new Vector3(c.x, c.y, of), outer, c.h, c.tilt, Mathf.Lerp(.025f, .04f, (c.h - .26f) / .34f), 8, c.slip);
            var kGo = MeshGo("LWO3 carved calls Kiva", Build(kg, "x"), grooveMat, "CallsGroove"); kGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var kLip = MeshGo("LWO3 carved calls Kiva lip", Build(kl, "x"), lipMat, "CallsLip"); kLip.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // Her answer: even, careful, wider cut, on its own rendering layer.
            var rg = new Strokes(); var rl = new Strokes(); var answer = new System.Collections.Generic.List<GameObject>();
            Carve(rg, rl, rng, "Ro.", new Vector3(3.6f, 1.85f, -of), Vector3.back, .45f, -1.5f, .05f, 2);
            foreach (var go in new[]{ MeshGo("LWO3 carved answer Ro", Build(rg, "x"), grooveMat, "AnswerGroove"), MeshGo("LWO3 carved answer Ro lip", Build(rl, "x"), lipMat, "AnswerLip") })
            { var r = go.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.renderingLayerMask = RoLayer; answer.Add(go); }
            var mark = Find("Her mark under the answer");
            if (mark) { mark.position = new Vector3(3.6f, 1.1f, -.79f); mark.localScale = Vector3.one * .51f; foreach (var r in mark.GetComponentsInChildren<Renderer>()) r.renderingLayerMask = RoLayer; }
            var glow = Find("Hung lantern glow");
            if (glow) { glow.position = new Vector3(2.65f, 2.0f, -1.05f); var gl = glow.GetComponent<Light>(); gl.renderingLayerMask = (int)(1u | RoLayer); foreach (var a in answer) a.transform.SetParent(glow, true); }
            // 3. The gate leaf: warm spot on its open face, lighter raised emblem, a bigger fresh-cut wedge.
            var spot = new GameObject("LWO3 light gate leaf spot"); spot.transform.SetParent(props, false); spot.transform.position = new Vector3(1.2f, 3.4f, -5.5f);
            spot.transform.rotation = Quaternion.LookRotation(new Vector3(-1.66f, 2.5f, -2.6f) - spot.transform.position);
            var sl = spot.AddComponent<Light>(); sl.type = LightType.Spot; sl.color = new Color(1f,.7f,.45f); sl.intensity = 6f; sl.range = 6.5f; sl.spotAngle = 40; sl.innerSpotAngle = 22; sl.shadows = LightShadows.None;
            var emblemMat = Solid("LWO3_EmblemWood", new Color(.78f,.55f,.32f), .25f);
            foreach (var t in props.Cast<Transform>().Where(t => t.name.StartsWith("Gate leaf tree emblem"))) { foreach (var r in t.GetComponentsInChildren<Renderer>()) r.sharedMaterial = emblemMat; }
            var em = Find("Gate leaf tree emblem outer"); if (em) em.position = new Vector3(-1.62f, em.position.y, em.position.z);
            var wedge = Find("Oak wedge");
            if (wedge) { var wm = Solid("LWO3_FreshWood", new Color(.8f,.64f,.42f), .2f);
                foreach (var r in wedge.GetComponentsInChildren<Renderer>()) r.sharedMaterial = wm;
                wedge.localScale = Vector3.Scale(V3WedgeBase(wedge), new Vector3(1.5f, 1.2f, 1.5f)); }
            // 4. Daylight: warm gold, narrow, three planes; cool moves to the canal.
            var shaftMat = Mat("LWO3_Shaft", Shader.Find("Universal Render Pipeline/Particles/Unlit"), m => {
                m.SetColor("_BaseColor", new Color(1f,.84f,.55f,.05f)); m.SetFloat("_Surface",1); m.SetFloat("_Blend",2);
                m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend",(float)BlendMode.One); m.SetFloat("_ZWrite",0); m.SetFloat("_Cull",0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue=(int)RenderQueue.Transparent; m.SetOverrideTag("RenderType","Transparent");
                m.SetFloat("_CameraFadingEnabled",1); m.SetFloat("_CameraNearFadeDistance",1.5f); m.SetFloat("_CameraFarFadeDistance",5f);
                m.SetVector("_CameraFadeParams", new Vector4(1.5f, 1f/(5f-1.5f), 0, 0)); m.EnableKeyword("_FADING_ON"); });
            var shaft = MeshGo("LWO3 daylight shaft", Shaft3(new Vector3(-6.2f,7.35f,10.6f), new Vector3(.75f,.02f,-1.9f), .18f, .25f), shaftMat, "Shaft3");
            shaft.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            foreach (var l in props.GetComponentsInChildren<Light>(true))
            {
                if (l.name == "Daylight spill") { l.color = new Color(1f,.88f,.62f); l.spotAngle = 26; l.innerSpotAngle = 12; }
                else if (l.name == "Daylight landing fill") l.color = new Color(1f,.86f,.64f);
                else if (l.name == "LWO2 light daylight bounce outer side") { l.color = new Color(.95f,.82f,.62f); l.intensity = 2.6f; }
                else if (l.name.StartsWith("Canal lamp")) { l.color = new Color(.35f,.75f,.75f); l.intensity = 3.5f; l.range = 6f; }
            }
            // 6. Dressing: green ivy, ferns at the gate wall and the kerb, a steady flame on the torch, teal water.
            var ivy = Solid("LWO3_IvyGreen", new Color(.32f,.52f,.18f), .1f);
            foreach (var t in props.Cast<Transform>().Where(t => t.name.StartsWith("Trailing ivy"))) foreach (var r in t.GetComponentsInChildren<Renderer>()) r.sharedMaterial = ivy;
            var fernSrc = Find("Fern 0"); var fernMat = Solid("LWO3_FernGreen", new Color(.24f,.42f,.12f), .25f);
            if (fernSrc)
            {
                var spots = new[]{ new Vector3(-5f,0,1.25f), new Vector3(-3.1f,0,1.2f), new Vector3(3.1f,0,1.25f), new Vector3(5f,0,1.2f), new Vector3(-4.6f,0,-1.25f), new Vector3(5.6f,0,-4.2f) };
                for (int i = 0; i < spots.Length; i++)
                {
                    var g = Object.Instantiate(fernSrc.gameObject, props); g.name = "LWO3 fern " + i;
                    foreach (var c in g.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    g.transform.localScale = fernSrc.localScale * (.45f + .15f * (float)rng.NextDouble()); g.transform.rotation = Quaternion.Euler(0, i * 67, 0);
                    var b = Bounds(g); g.transform.position += new Vector3(spots[i].x - b.center.x, FloorTop(spots[i]) - b.min.y, spots[i].z - b.center.z);
                    foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterial = fernMat;
                }
            }
            var torch = Find("LWO2 steady sconce gate outer");
            if (torch)
            {
                var top = new Vector3(0, -99, 0);
                foreach (var mf in torch.GetComponentsInChildren<MeshFilter>()) foreach (var v in mf.sharedMesh.vertices) { var w = mf.transform.TransformPoint(v); if (w.y > top.y) top = w; }
                var flameMat = Mat("LWO3_Flame", Shader.Find("Universal Render Pipeline/Unlit"), m => m.SetColor("_BaseColor", new Color(1f,.62f,.22f)));
                for (int i = 0; i < 2; i++)
                {
                    var f = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(f.GetComponent<Collider>());
                    f.name = "LWO3 steady torch flame " + i; f.transform.SetParent(props, false);
                    f.transform.position = top + Vector3.up * (i == 0 ? .14f : .1f); f.transform.localScale = i == 0 ? new Vector3(.13f,.28f,.13f) : new Vector3(.2f,.2f,.2f);
                    var r = f.GetComponent<Renderer>(); r.sharedMaterial = i == 0 ? flameMat : Mat("LWO3_FlameCore", Shader.Find("Universal Render Pipeline/Unlit"), m => m.SetColor("_BaseColor", new Color(1f,.85f,.5f)));
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                var tl = Find("LWO2 light gate outer sconce"); if (tl) tl.position = top + new Vector3(0, .35f, .35f);
            }
            var water = Find("Canal water");
            if (water) { var wr = water.GetComponentInChildren<Renderer>(); var src = wr.sharedMaterial;
                wr.sharedMaterial = Mat("LWO3_CanalWater", src.shader, m => { m.CopyPropertiesFromMaterial(src); m.SetColor("_BaseColor", new Color(.05f,.18f,.2f,1)); m.SetFloat("_Smoothness",.9f); m.SetFloat("_Metallic",.05f); NoSky(m); }); }
            // 5. Footprints: the crowd out through the gate and up the stair; one set coming back in along the kerb to her answer.
            foreach (var t in props.Cast<Transform>().Where(t => t.name.StartsWith("Footprint"))) foreach (var r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var fp = new Strokes(); var one = new Strokes();
            var crowd = new[]{ new Vector3(0,0,-6), new Vector3(0,0,-1.2f), new Vector3(0,0,1.2f), new Vector3(-3.5f,0,2.4f), new Vector3(-7.4f,0,2.6f), new Vector3(-9.0f,0,3.0f), new Vector3(-9.1f,3,10.8f), new Vector3(-8.4f,3,12.2f) };
            float[] lat = { -.4f, .05f, .45f };
            for (int i = 0; i < 3; i++)
            {
                var path = crowd.Select((p, k) => k == 0 || k == crowd.Length - 1 ? p + new Vector3(lat[i], 0, 0) : p + new Vector3(lat[i] * (k > 4 ? .5f : 1f), 0, k > 4 ? 0 : lat[i] * .4f)).ToArray();
                Prints(fp, path, .65f, .12f, .15f * i, rng);
            }
            Prints(one, new[]{ new Vector3(5.6f,0,12), new Vector3(5.6f,0,2.2f), new Vector3(1.2f,0,1.3f), new Vector3(.9f,0,-.9f), new Vector3(3.1f,0,-1.5f) }, .65f, .11f, 0, rng);
            var damp = Solid("LWO3_DampPrints", new Color(.05f,.045f,.04f), .45f, false);
            MeshGo("LWO3 prints of the crowd", Build(fp, "x"), damp, "PrintsCrowd").GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            MeshGo("LWO3 prints coming back in", Build(one, "x"), damp, "PrintsReturn").GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            PrefabUtility.SaveAsPrefabAsset(root, Folder + "/Studio_Room.prefab");
            Debug.Log("LWO PolishV3 saved candidate only: " + kg.v.Count/4 + " call strokes, " + rg.v.Count/4 + " answer strokes, " + fp.v.Count/6 + "+" + one.v.Count/6 + " prints.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ───────────────────────────── v4 (user review 11-29: L1 gate, L2 upper door, L3 resting, L4 lantern) ─────────────────────────────
    internal const string V3Backup = Folder + "/Studio_Room_v3backup.prefab";
    const string DoorLeaf = "Assets/_Game/Art/Hub/Kit/SlavicHut/FantasySlavicHut/Prefabs/SM_Door.prefab";
    internal static readonly Vector3 UpperSocket = new Vector3(-11f, 6f, 12.9f);

    /// <summary>Rebuilds v4 from the v3 backup every run (idempotent) and saves it over v01/Studio_Room.prefab.</summary>
    public static string PolishV4()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
        string path = Folder + "/Studio_Room.prefab";
        if (!File.Exists(V3Backup) && !AssetDatabase.CopyAsset(path, V3Backup)) throw new IOException("v3 backup failed");
        var log = new System.Text.StringBuilder();
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        string V(Vector3 v) => string.Format(ci, "({0:F2},{1:F2},{2:F2})", v.x, v.y, v.z);
        var root = PrefabUtility.LoadPrefabContents(V3Backup);
        try
        {
            props = root.transform.Find("Studio Design");
            var rng = new System.Random(41);
            Material Solid(string n, Color c, float smooth, bool twoSided = true) => Mat(n, Shader.Find("Universal Render Pipeline/Lit"), m => {
                m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0); if (twoSided) m.SetFloat("_Cull", 0); NoSky(m); });
            void Kill(string n) { for (var t = Find(n); t; t = Find(n)) { Object.DestroyImmediate(t.gameObject); log.Append("removed '").Append(n).Append("'; "); } }
            void Shift(Transform t, Vector3 d) { if (t) t.position += d; }

            // ---- L1: two leaves hinged at the jambs, standing open ~100 deg against the inner (south) wall.
            var oldLeaf = Find("Gate leaf fitted oak");
            var oak = oldLeaf ? oldLeaf.GetComponentInChildren<Renderer>().sharedMaterial : null;
            foreach (var n in new[] { "Gate leaf fitted oak", "Gate leaf tree emblem outer", "Gate leaf tree emblem inner", "Gate leaf ring", "Rope to bollard" }) Kill(n);
            float yaw; { var probe = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DoorLeaf)); var pb = Bounds(probe); yaw = pb.size.x >= pb.size.z ? 0 : 90; Object.DestroyImmediate(probe); }
            const float LW = 1.80f, LH = 4.9f, LT = .16f, Open = 100f;
            Transform Leaf(string side, float sx)
            {
                var pivot = new GameObject("LWO4 gate leaf " + side).transform; pivot.SetParent(props, false);
                var hinge = new Vector3(sx * 1.80f, 0f, -.93f); pivot.position = hinge;
                var holder = Fit(DoorLeaf, pivot, hinge + new Vector3(-sx * LW / 2, .03f + LH / 2, -LT / 2), new Vector3(LW, LH, LT), yaw);
                foreach (var r in holder.GetComponentsInChildren<Renderer>(true)) if (oak) r.sharedMaterial = oak;
                foreach (var mc in holder.GetComponentsInChildren<MeshCollider>(true)) if (!mc.name.Contains("LOD0")) Object.DestroyImmediate(mc);
                foreach (var t in holder.GetComponentsInChildren<Transform>(true)) { t.tag = "Untagged"; GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); }
                pivot.rotation = Quaternion.Euler(0, sx < 0 ? Open : -Open, 0);
                log.Append("leaf ").Append(side).Append(' ').Append(V(Bounds(pivot.gameObject).min)).Append('-').Append(V(Bounds(pivot.gameObject).max))
                   .Append(" colliders ").Append(holder.GetComponentsInChildren<Collider>(true).Length).Append("; ");
                return pivot;
            }
            var west = Leaf("west", -1); Leaf("east", 1);
            // Wedge on the closing side of the west leaf, near its free end.
            var wedge = Find("Oak wedge");
            if (wedge)
            {
                var along = Quaternion.Euler(0, Open, 0) * Vector3.right; var closing = Quaternion.Euler(0, Open, 0) * Vector3.forward;
                wedge.rotation = Quaternion.Euler(0, Open - 90f, 0) * wedge.rotation;
                var foot = west.position + along * 1.55f; var wb = Bounds(wedge.gameObject);
                var c = foot + closing * (wb.extents.x + .015f);
                wedge.position += new Vector3(c.x - wb.center.x, FloorTop(c) + .005f - wb.min.y, c.z - wb.center.z);
                log.Append("wedge ").Append(V(Bounds(wedge.gameObject).center)).Append("; ");
            }
            var spot = Find("LWO3 light gate leaf spot");
            if (spot) spot.rotation = Quaternion.LookRotation(west.position + Quaternion.Euler(0, Open, 0) * Vector3.right * .9f + Vector3.up * 2.5f - spot.position);

            // ---- L2: a real upper door at the landing: socket, 3 x 4 m hole in Wall_West, a frame that leaves the 3 m clear.
            foreach (var n in new[] { "Fallen arch stone", "Daylight roots", "Trailing ivy 1", "Daylight beyond" }) Kill(n);
            var wall = root.transform.Find("Walls/Wall_West");
            if (wall)
            {
                Vector3 wc = wall.localPosition, ws = wall.localScale;
                float z0 = wc.z - ws.z / 2, z1 = wc.z + ws.z / 2, y0 = wc.y - ws.y / 2, y1 = wc.y + ws.y / 2;
                float hz0 = UpperSocket.z - 1.5f, hz1 = UpperSocket.z + 1.5f, hy0 = UpperSocket.y, hy1 = UpperSocket.y + 4f;
                void Piece(string name, float a0, float a1, float b0, float b1)
                {
                    if (a1 - a0 < .01f || b1 - b0 < .01f) return;
                    var p = Object.Instantiate(wall.gameObject, wall.parent); p.name = name;
                    p.transform.localPosition = new Vector3(wc.x, (b0 + b1) / 2, (a0 + a1) / 2); p.transform.localScale = new Vector3(ws.x, b1 - b0, a1 - a0);
                }
                Piece("Wall_West_South", z0, hz0, y0, y1); Piece("Wall_West_North", hz1, z1, y0, y1);
                Piece("Wall_West_UnderUpperDoor", hz0, hz1, y0, hy0); Piece("Wall_West_OverUpperDoor", hz0, hz1, hy1, y1);
                Object.DestroyImmediate(wall.gameObject);
                log.Append("Wall_West cut z ").Append(hz0.ToString(ci)).Append("..").Append(hz1.ToString(ci)).Append(" y 6..10; ");
            }
            // Frame: pilasters outside the 3 m, a head above 4 m; 0.2 m proud of the wall so a sealed door reads as a walled-up arch.
            void Frame(string n, Vector3 c, Vector3 s) { var t = Find(n); if (!t) return; t.position = c; t.localScale = s; }
            Frame("Theme Wall daylight arch jamb south", new Vector3(-10.4f, 8.25f, (UpperSocket.z - 1.5f) - .15f), new Vector3(.2f, 4.5f, .3f));
            Frame("Theme Wall daylight arch jamb north", new Vector3(-10.4f, 8.25f, (UpperSocket.z + 1.5f + 14.5f) / 2), new Vector3(.2f, 4.5f, 14.5f - (UpperSocket.z + 1.5f)));
            Frame("Theme Wall daylight arch head", new Vector3(-10.4f, 10.25f, (UpperSocket.z - 1.65f + 14.5f) / 2), new Vector3(.2f, .5f, 14.5f - (UpperSocket.z - 1.65f)));
            var sockets = root.transform.Find("Sockets");
            var sgo = new GameObject("Socket_West_Upper"); sgo.transform.SetParent(sockets, false);
            sgo.transform.localPosition = sockets.InverseTransformPoint(root.transform.TransformPoint(UpperSocket));
            sgo.transform.rotation = root.transform.rotation * Quaternion.LookRotation(Vector3.left);
            var sso = new SerializedObject(sgo.AddComponent<ConnectionSocket>());
            sso.FindProperty("wallSide").enumValueIndex = (int)ConnectionSocket.WallSide.West;
            sso.FindProperty("upperLevel").boolValue = true; sso.ApplyModifiedPropertiesWithoutUndo();
            // Anything left in the doorway volume goes (the arch frame stays).
            var hole = new Bounds(new Vector3(-10f, 8f, UpperSocket.z), new Vector3(2.2f, 3.6f, 3f));
            foreach (var r in props.GetComponentsInChildren<Renderer>(true).ToArray())
            {
                if (!r || !r.bounds.Intersects(hole) || r.name.Contains("arch jamb") || r.name.Contains("arch head")) continue;
                var t = r.transform; while (t.parent && t.parent != props) t = t.parent;
                if (t.name.Contains("arch") && t.name.StartsWith("Theme Wall")) continue;
                log.Append("doorway cleared '").Append(t.name).Append("'; "); Object.DestroyImmediate(t.gameObject);
            }
            // Daylight now comes from a high slit in the north wall on the shaft's own line (it no longer depends on the upper door).
            Kill("LWO3 daylight shaft");
            var slit = new Vector3(-8.65f, 9.95f, 14.5f);
            var frameMat = props.GetComponentsInChildren<Renderer>(true).First(r => r.name == "Theme Wall daylight arch head").sharedMaterial;
            void Stone(string n, Vector3 c, Vector3 s) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.transform.SetParent(props, false); g.transform.position = c; g.transform.localScale = s; g.GetComponent<Renderer>().sharedMaterial = frameMat; }
            Stone("LWO4 Theme Wall high slit sill", slit + new Vector3(0, -.9f, -.1f), new Vector3(.9f, .2f, .2f));
            Stone("LWO4 Theme Wall high slit head", slit + new Vector3(0, .9f, -.1f), new Vector3(.9f, .2f, .2f));
            Stone("LWO4 Theme Wall high slit jamb west", slit + new Vector3(-.35f, 0, -.1f), new Vector3(.2f, 1.6f, .2f));
            Stone("LWO4 Theme Wall high slit jamb east", slit + new Vector3(.35f, 0, -.1f), new Vector3(.2f, 1.6f, .2f));
            var paneMat = Mat("LWO4_SlitDaylight", Shader.Find("Universal Render Pipeline/Unlit"), m => m.SetColor("_BaseColor", new Color(1f, .9f, .7f)));
            var pane = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(pane.GetComponent<Collider>());
            pane.name = "LWO4 slit daylight beyond"; pane.transform.SetParent(props, false); pane.transform.position = slit + new Vector3(0, 0, -.01f);
            pane.transform.rotation = Quaternion.LookRotation(Vector3.forward); pane.transform.localScale = new Vector3(.5f, 1.6f, 1);
            pane.GetComponent<Renderer>().sharedMaterial = paneMat; pane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var shaftMat = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Generated/LWO3_Shaft.mat");
            var shaft = MeshGo("LWO4 daylight shaft", Shaft3(slit + new Vector3(0, -.15f, -.25f), new Vector3(.75f, .02f, -1.9f), .16f, .26f), shaftMat, "Shaft4");
            shaft.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var spill = Find("Daylight spill");
            if (spill) { spill.position = slit + new Vector3(0, -.3f, -.4f); spill.rotation = Quaternion.LookRotation(new Vector3(-8f, 6f, 12f) - spill.position); }

            // ---- L3: rest, mount or remove.
            for (int i = 0; i < 4; i++) Kill("Theme Wall canal pier base " + i);
            foreach (var (n, face, sign) in new[] { ("Trailing ivy 0", -10.5f, 0), ("Trailing ivy 2", .75f, 1), ("Trailing ivy 3", -.75f, -1) })
            {
                var t = Find(n); if (!t) continue;
                if (sign != 0) { t.localScale = new Vector3(t.localScale.x, t.localScale.y * .5f, t.localScale.z); var b = Bounds(t.gameObject);
                    t.position += new Vector3(0, 5.78f - b.max.y, sign > 0 ? face + .005f - b.min.z : face - .005f - b.max.z); }
                else { var b = Bounds(t.gameObject); t.position += new Vector3(face + .005f - b.min.x, 0, 0); }
                log.Append(n).Append(' ').Append(V(Bounds(t.gameObject).min)).Append('-').Append(V(Bounds(t.gameObject).max)).Append("; ");
            }
            var sconce = Find("LWO2 steady sconce gate outer");
            if (sconce)
            {
                var d = new Vector3(0, 0, .755f - Bounds(sconce.gameObject).min.z);
                Shift(sconce, d); Shift(Find("LWO3 steady torch flame 0"), d); Shift(Find("LWO3 steady torch flame 1"), d); Shift(Find("LWO2 light gate outer sconce"), d);
            }
            var plank = Find("LWO2 dropped plank");
            if (plank)
            {
                // lie it on its broad face: the rotation with the lowest height
                var best = new[] { new Vector3(90, 25, 0), new Vector3(0, 25, 90), new Vector3(90, 25, 90), new Vector3(0, 25, 0), new Vector3(90, 0, 25), new Vector3(0, 0, 90) }
                    .OrderBy(e => { plank.rotation = Quaternion.Euler(e); return Bounds(plank.gameObject).size.y; }).First();
                plank.rotation = Quaternion.Euler(best);
                var b = Bounds(plank.gameObject); plank.position += new Vector3(0, FloorTop(b.center) + .003f - b.min.y, 0);
                log.Append("plank ").Append(V(Bounds(plank.gameObject).min)).Append('-').Append(V(Bounds(plank.gameObject).max)).Append("; ");
            }
            var bowl = Find("LWO2 dropped bowl 2"); if (bowl) bowl.position = new Vector3(4.7f, bowl.position.y, -1.2f);
            // Return prints now walk round the east leaf's free end to her answer.
            Kill("LWO3 prints coming back in");
            var one = new Strokes();
            Prints(one, new[] { new Vector3(5.6f, 0, 12), new Vector3(5.6f, 0, 2.2f), new Vector3(1.2f, 0, 1.3f), new Vector3(.9f, 0, -.9f), new Vector3(1.25f, 0, -2.4f),
                new Vector3(1.9f, 0, -3.25f), new Vector3(3.25f, 0, -3.05f), new Vector3(3.45f, 0, -1.6f) }, .65f, .11f, 0, rng);
            MeshGo("LWO4 prints coming back in", Build(one, "x"), AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Generated/LWO3_DampPrints.mat"), "PrintsReturn4")
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // ---- L4: the hook stands out of the wall, the lantern rises onto it, its flame and light come up in 0.4 s and show a larger "Ro.".
            var hook = Find("Lantern hook bracket");
            var hang = new Vector3(2.65f, 2.3f, -1.2f);
            if (hook)
            {
                hook.rotation = Quaternion.Euler(270, 180, 0);
                var hb = Bounds(hook.gameObject); hook.position += new Vector3(2.65f - hb.center.x, 0, -.755f - hb.max.z);
                var w = hook.GetComponentsInChildren<MeshFilter>().SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).ToArray();
                float minZ = w.Min(v => v.z); var tip = w.Where(v => v.z < minZ + .06f).ToArray();
                hang = new Vector3(tip.Average(v => v.x), tip.Min(v => v.y), tip.Average(v => v.z));
                log.Append("hook ").Append(V(Bounds(hook.gameObject).min)).Append('-').Append(V(Bounds(hook.gameObject).max)).Append(" hang ").Append(V(hang)).Append("; ");
            }
            var action = Find("Hang the lantern").GetComponent<TempleRoomAction>();
            var aso = new SerializedObject(action);
            var motion = (Transform)aso.FindProperty("movingPart").objectReferenceValue;
            Vector3 p0 = motion.localPosition; Quaternion r0 = motion.localRotation;
            var travel = aso.FindProperty("travel").vector3Value; var turn = aso.FindProperty("turn").vector3Value;
            motion.localRotation = r0 * Quaternion.Euler(turn); motion.localPosition = p0 + travel;
            var lb = Bounds(motion.gameObject);
            travel += motion.parent.InverseTransformVector(hang - new Vector3(lb.center.x, lb.max.y, lb.center.z) - Vector3.up * .01f);
            motion.localPosition = p0 + travel; lb = Bounds(motion.gameObject);
            log.Append("lantern hung ").Append(V(lb.min)).Append('-').Append(V(lb.max)).Append(" travel ").Append(V(travel)).Append("; ");
            var flameMat = Mat("LWO4_LanternFlame", Shader.Find("Universal Render Pipeline/Lit"), m => {
                m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", new Color(.14f, .08f, .03f)); m.SetFloat("_Smoothness", .3f); NoSky(m);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; });
            var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(flame.GetComponent<Collider>());
            flame.name = "LWO4 lantern flame"; flame.transform.position = lb.center - Vector3.up * lb.extents.y * .1f; flame.transform.localScale = new Vector3(.1f, .15f, .1f);
            flame.transform.SetParent(motion, true); var fr = flame.GetComponent<Renderer>(); fr.sharedMaterial = flameMat; fr.shadowCastingMode = ShadowCastingMode.Off;
            var glowPos = lb.center;
            motion.localPosition = p0; motion.localRotation = r0;
            aso.FindProperty("travel").vector3Value = travel; aso.ApplyModifiedPropertiesWithoutUndo();
            var glow = (GameObject)aso.FindProperty("resolvedIndicator").objectReferenceValue;
            foreach (var t in glow.GetComponentsInChildren<Transform>(true).Where(t => t != glow.transform).ToArray()) if (t) Object.DestroyImmediate(t.gameObject);
            glow.transform.position = glowPos;
            var gl = glow.GetComponent<Light>(); gl.intensity = 7f; gl.range = 6f; gl.renderingLayerMask = (int)(1u | RoLayer); gl.shadows = LightShadows.None;
            var fade = new SerializedObject(glow.GetComponent<IndicatorFade>());
            fade.FindProperty("duration").floatValue = .4f;
            fade.FindProperty("emission").colorValue = new Color(2.4f, 1.4f, .5f);
            var rs = fade.FindProperty("renderers"); rs.arraySize = 1; rs.GetArrayElementAtIndex(0).objectReferenceValue = fr;
            var ls = fade.FindProperty("lights"); ls.arraySize = 1; ls.GetArrayElementAtIndex(0).objectReferenceValue = gl;
            fade.ApplyModifiedPropertiesWithoutUndo();
            var stoneTone = new Color(.42f, .35f, .27f);
            var rg = new Strokes(); var rl = new Strokes();
            Carve(rg, rl, rng, "Ro.", new Vector3(3.6f, 1.9f, -.75f), Vector3.back, .6f, -1.5f, .065f, 2);
            foreach (var go in new[] { MeshGo("LWO4 carved answer Ro", Build(rg, "x"), Solid("LWO3_Groove", stoneTone * .45f, .05f), "AnswerGroove4"),
                                       MeshGo("LWO4 carved answer Ro lip", Build(rl, "x"), Solid("LWO4_AnswerLip", stoneTone * 1.8f, .2f), "AnswerLip4") })
            { var r = go.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.renderingLayerMask = RoLayer; go.transform.SetParent(glow.transform, true); }
            log.Append("glow ").Append(V(glowPos)).Append("; ");

            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log("LWO PolishV4 saved: " + log);
        return log.ToString();
    }

    static void NoSky(Material m) { m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }

    // The wedge's v2 scale, so a rerun does not grow it again.
    static Vector3 V3WedgeBase(Transform wedge)
    {
        const string key = "LWO3.WedgeBase"; var s = EditorPrefs.GetString(key, "");
        if (s == "") { var v = wedge.localScale; EditorPrefs.SetString(key, JsonUtility.ToJson(v)); return v; }
        return JsonUtility.FromJson<Vector3>(s);
    }

    // Three planes 60 degrees apart, alpha dips slightly at the shared axis so no bright centre line forms.
    static UnityEngine.Mesh Shaft3(Vector3 from, Vector3 to, float w0, float w1)
    {
        var v = new System.Collections.Generic.List<Vector3>(); var c = new System.Collections.Generic.List<Color>(); var tr = new System.Collections.Generic.List<int>();
        var axis = (to - from).normalized; float[] us = { -1, -.45f, 0, .45f, 1 }, ua = { 0, .8f, .55f, .8f, 0 }, ts = { 0, .3f, .7f, 1 }, ta = { 0, .85f, .9f, .1f };
        for (int k = 0; k < 3; k++)
        {
            var side = Quaternion.AngleAxis(k * 60f, axis) * Vector3.Cross(axis, Vector3.forward).normalized; int s = v.Count;
            for (int i = 0; i < ts.Length; i++) for (int j = 0; j < us.Length; j++) { v.Add(Vector3.Lerp(from, to, ts[i]) + side * us[j] * Mathf.Lerp(w0, w1, ts[i])); c.Add(new Color(1,1,1,ua[j]*ta[i])); }
            for (int r = 0; r < ts.Length - 1; r++) for (int j = 0; j < us.Length - 1; j++) { int a = s + r*us.Length + j, b = a+1, d = a+us.Length, e = d+1; tr.AddRange(new[]{a,b,d,b,e,d,a,d,b,b,d,e}); }
        }
        var m = new UnityEngine.Mesh(); m.SetVertices(v); m.SetColors(c); m.SetTriangles(tr, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static void Clutter(string path, string name, Vector3 pos, float yaw, float scale, bool collider, Vector3? euler = null)
    {
        var a = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (!a) { Debug.LogWarning("LWO2 missing " + path); return; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(a, props); g.name = name;
        g.transform.position = pos; g.transform.rotation = Quaternion.Euler(euler ?? new Vector3(0,yaw,0)); g.transform.localScale *= scale;
        foreach (var c in g.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        if (collider) { var b = Bounds(g); var bc = g.AddComponent<BoxCollider>(); bc.center = g.transform.InverseTransformPoint(b.center); var s = g.transform.lossyScale; bc.size = new Vector3(b.size.x/s.x, b.size.y/s.y, b.size.z/s.z); }
        foreach (var t in g.GetComponentsInChildren<Transform>(true)) { t.tag = "Untagged"; GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); }
    }

    static Material Mat(string name, Shader shader, Action<Material> setup)
    {
        string path = Folder + "/Generated/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader; setup(m); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }

    static UnityEngine.Mesh SaveMesh(UnityEngine.Mesh mesh)
    {
        string path = Folder + "/Generated/" + mesh.name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (old)
        {
            var uv = new System.Collections.Generic.List<Vector2>(); mesh.GetUVs(0, uv);
            old.Clear(); old.vertices = mesh.vertices; old.SetUVs(0, uv); old.normals = mesh.normals; old.colors = mesh.colors; old.triangles = mesh.triangles;
            old.RecalculateBounds(); EditorUtility.SetDirty(old); return old;
        }
        AssetDatabase.CreateAsset(mesh, path); return mesh;
    }

    static GameObject MeshGo(string name, UnityEngine.Mesh mesh, Material m, string asset)
    {
        mesh.name = "LWO2_" + asset; var g = new GameObject(name); g.transform.SetParent(props, false);
        g.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh); g.AddComponent<MeshRenderer>().sharedMaterial = m; return g;
    }

    // Crossed planes around the from->to axis; vertex alpha fades to the edges and toward the floor.
    static UnityEngine.Mesh Shaft(Vector3 from, Vector3 to, float w0, float w1)
    {
        var v = new System.Collections.Generic.List<Vector3>(); var c = new System.Collections.Generic.List<Color>(); var tr = new System.Collections.Generic.List<int>();
        var axis = (to - from).normalized; float[] us = { -1, -.45f, 0, .45f, 1 }, ua = { 0, .7f, 1, .7f, 0 }, ts = { 0, .35f, .7f, 1 }, ta = { 0, .8f, .9f, .1f };
        for (int k = 0; k < 6; k++)
        {
            var side = Quaternion.AngleAxis(k * 30f, axis) * Vector3.Cross(axis, Vector3.forward).normalized; int s = v.Count;
            for (int i = 0; i < ts.Length; i++) for (int j = 0; j < us.Length; j++) { v.Add(Vector3.Lerp(from, to, ts[i]) + side * us[j] * Mathf.Lerp(w0, w1, ts[i])); c.Add(new Color(1,1,1,ua[j]*ta[i])); }
            for (int r = 0; r < ts.Length - 1; r++) for (int j = 0; j < us.Length - 1; j++) { int a = s + r*us.Length + j, b = a+1, d = a+us.Length, e = d+1; tr.AddRange(new[]{a,b,d,b,e,d,a,d,b,b,d,e}); }
        }
        var m = new UnityEngine.Mesh(); m.SetVertices(v); m.SetColors(c); m.SetTriangles(tr, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static TextMeshPro Text3(string label, string content, Vector3 p, float yaw, float roll, float size)
    {
        var g = new GameObject("LWO2 scratched " + label); g.transform.SetParent(props, false); g.transform.position = p; g.transform.rotation = Quaternion.Euler(0, yaw, roll);
        var t = g.AddComponent<TextMeshPro>(); t.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Game/Art/UI/TempleMenus/Fonts/Marcellus SDF.asset");
        t.text = content; t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.rectTransform.sizeDelta = new Vector2(3f, 1.2f);
        t.textWrappingMode = TextWrappingModes.NoWrap; t.ForceMeshUpdate(); return t;
    }

    // The SDF atlas snapshotted to RGBA (white, alpha = distance) so URP Lit can alpha-clip it at the glyph edge.
    static Material ScratchMaterial(TMP_FontAsset font)
    {
        string texPath = Folder + "/Generated/LWO2_ScratchAtlas.png";
        var atlas = font.atlasTexture; var rt = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(atlas, rt); var old = RenderTexture.active; RenderTexture.active = rt;
        var img = new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, false, true); img.ReadPixels(new Rect(0,0,atlas.width,atlas.height),0,0);
        RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt);
        var px = img.GetPixels32(); for (int i = 0; i < px.Length; i++) { byte a = px[i].a == 255 ? px[i].r : px[i].a; px[i] = new Color32(255,255,255,a); }
        img.SetPixels32(px); File.WriteAllBytes(texPath, img.EncodeToPNG()); Object.DestroyImmediate(img);
        AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(texPath); imp.sRGBTexture = false; imp.alphaIsTransparency = false; imp.mipmapEnabled = true; imp.textureCompression = TextureImporterCompression.Uncompressed; imp.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        return Mat("LWO2_ScratchedWords", Shader.Find("Universal Render Pipeline/Lit"), m => {
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(.86f,.78f,.64f)); m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .5f);
            m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Smoothness", .1f); m.SetFloat("_Cull", 0); m.renderQueue = (int)RenderQueue.AlphaTest; m.SetOverrideTag("RenderType","TransparentCutout"); });
    }

    static Transform Find(string name)=>props.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);
    static void AddLight(string name,Vector3 p,Color color,float intensity,float range)
    {
        var g=new GameObject(name);g.transform.SetParent(props,false);g.transform.localPosition=p;
        var l=g.AddComponent<Light>();l.type=LightType.Point;l.color=color;l.intensity=intensity;l.range=range;
    }
    static Bounds Bounds(GameObject g){var rr=g.GetComponentsInChildren<Renderer>(true);var b=rr[0].bounds;foreach(var r in rr.Skip(1))b.Encapsulate(r.bounds);return b;}
    static GameObject Fit(string path,Transform parent,Vector3 center,Vector3 size,float yaw)
    {
        var holder=new GameObject("Fitted");holder.transform.SetParent(parent,false);
        var g=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),holder.transform);
        g.transform.rotation=Quaternion.Euler(0,yaw,0);var b=Bounds(g);
        holder.transform.localScale=new Vector3(size.x/b.size.x,size.y/b.size.y,size.z/b.size.z);
        b=Bounds(g);holder.transform.position+=center-b.center;
        foreach(var c in g.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
        foreach(var f in g.GetComponentsInChildren<MeshFilter>())f.gameObject.AddComponent<MeshCollider>().sharedMesh=f.sharedMesh;
        return holder;
    }
    static Material Material(string name,Color color,float metallic=0)
    {
        string path=Folder+"/Generated/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
        m.color=color;m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",.28f);AssetDatabase.SaveAssetIfDirty(m);return m;
    }
    static void ConvertMaterials(Renderer r)
    {
        r.sharedMaterials=r.sharedMaterials.Select(m=>{
            if(!m|| !m.shader.name.Contains("S_Main"))return m;
            string name="Converted_"+m.name;string path=Folder+"/Generated/"+name+".mat";
            var n=AssetDatabase.LoadAssetAtPath<Material>(path);if(n)return n;
            n=new Material(Shader.Find("Universal Render Pipeline/Lit"));n.name=name;
            if(m.HasProperty("_BaseTexture"))n.SetTexture("_BaseMap",m.GetTexture("_BaseTexture"));
            n.color=Color.white;n.SetFloat("_Smoothness",.3f);AssetDatabase.CreateAsset(n,path);return n;
        }).ToArray();
    }
    static void Text(string label,string content,Vector3 p,float yaw,float size)
    {
        var g=new GameObject("Inscription "+label);g.transform.SetParent(props,false);g.transform.position=p;g.transform.rotation=Quaternion.Euler(0,yaw,0);
        var t=g.AddComponent<TextMeshPro>();t.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Game/Art/UI/TempleMenus/Fonts/Marcellus SDF.asset");
        t.text=content;t.fontSize=size;t.alignment=TextAlignmentOptions.Center;t.rectTransform.sizeDelta=new Vector2(2.8f,1.1f);
        t.color=new Color(.40f,.26f,.13f);t.textWrappingMode=TextWrappingModes.NoWrap;t.ForceMeshUpdate();
    }

    public static void ArmLook()
    {
        RoomStudioPlayTest.SceneSetup = root=>{
            RoomStudioPlayTest.SceneSetup=null;
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=LookAmbient;
            foreach(var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include).Where(l=>l.type==LightType.Directional && l.gameObject.scene==root.scene))l.intensity=0;
            var camera=root.scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Camera>()).FirstOrDefault();
            if(camera)camera.backgroundColor=new Color(.03f,.035f,.04f);
            Backdrops(root);
        };
    }
    // Studio-only stand-in for the neighbour room behind each open socket (no colliders, never in the prefab).
    static void Backdrops(GameObject room)
    {
        var theme=RoomStudioTools.ThemeForLevel(1);
        foreach(var s in room.GetComponentsInChildren<ConnectionSocket>())
        {
            var f=s.WorldDirection;f.y=0;f.Normalize();var r=new Vector3(f.z,0,-f.x);var o=s.transform.position;
            if(s.UpperLevel)
            {   // the studio has no neighbour: show the upper door sealed exactly as FloorManager.SealUnusedSockets does
                var seal=GameObject.CreatePrimitive(PrimitiveType.Cube);seal.name="Studio seal (as FloorManager) "+s.name;seal.transform.SetParent(room.transform,true);
                seal.transform.SetPositionAndRotation(o-f*.25f+Vector3.up*2f,Quaternion.LookRotation(f));seal.transform.localScale=new Vector3(3f,4f,.5f);
                if(theme&&theme.wall)seal.GetComponent<Renderer>().sharedMaterial=theme.wall;
                continue;
            }
            var stub=new GameObject("Studio socket backdrop "+s.name);stub.transform.SetParent(room.transform,true);
            void Part(Vector3 c,Vector3 size,Material m){var p=GameObject.CreatePrimitive(PrimitiveType.Cube);Object.DestroyImmediate(p.GetComponent<Collider>());
                p.transform.SetParent(stub.transform,false);p.transform.SetPositionAndRotation(c,Quaternion.LookRotation(f));p.transform.localScale=size;p.GetComponent<Renderer>().sharedMaterial=m;}
            Part(o+f*1.6f-Vector3.up*.15f,new Vector3(4.6f,.3f,3.2f),theme.floor);
            Part(o+f*1.6f-r*2.3f+Vector3.up*2.2f,new Vector3(.3f,4.4f,3.2f),theme.wall);
            Part(o+f*1.6f+r*2.3f+Vector3.up*2.2f,new Vector3(.3f,4.4f,3.2f),theme.wall);
            Part(o+f*1.6f+Vector3.up*4.35f,new Vector3(4.6f,.3f,3.2f),theme.ceiling);
            Part(o+f*3.2f+Vector3.up*2.2f,new Vector3(4.6f,4.4f,.3f),theme.wall);
        }
    }
    public static void Route(bool record)
    {
        ArmLook();
        if(record)StudioWalkthroughRecorder.Arm(Evidence+"/frames");
        StudioRouteCheck.BeginFromJob(Job,"v01");
    }
    // SessionState: a static field reset on the Play domain reload and once overwrote the v2 captures.
    public static string Prefix{get=>SessionState.GetString("LWO.Prefix","v4_");set=>SessionState.SetString("LWO.Prefix",value);}
    public static void Capture()
    {
        ArmLook();SessionState.SetBool(Pending,true);
        RoomStudioPlayTest.Start(AssetDatabase.LoadAssetAtPath<RoomDefinition>(Folder+"/Definitions/Studio_Room_Def.asset"),Job,"v01");
    }
    static void CaptureRun()
    {
        Directory.CreateDirectory(Evidence);
        bool background=Application.runInBackground;Application.runInBackground=true;
        var p=JsonUtility.FromJson<RoomStudioTools.Plan>(File.ReadAllText("Library/RoomStudio/"+Job+"/v01-plan.json"));
        // Plan views plus the Fable "stair" view (outer side up the stair to the daylight arch), taken before the lantern beat.
        var views=p.views.Select(v=>(name:v.name,eye:v.eye,target:v.target,fov:v.fov,resolve:v.resolvedActions.Length>0)).ToList();
        int firstResolve=views.FindIndex(v=>v.resolve); if(firstResolve<0)firstResolve=views.Count;
        views.Insert(firstResolve,(name:"stair",eye:new Vector3(-4,1.7f,2.5f),target:new Vector3(-10,7,13),fov:64f,resolve:false));
        if(Prefix=="v4_")
        {   // v4: both leaves from both sides, the sealed upper door from the landing, the payoff before and after from the player's spot.
            var pay=(eye:new Vector3(2.9f,1.65f,-5.6f),target:new Vector3(3.05f,2.0f,-.8f));
            views=new System.Collections.Generic.List<(string name,Vector3 eye,Vector3 target,float fov,bool resolve)>{
                views.First(v=>v.name=="entrance"),
                (name:"gate_outer",eye:new Vector3(2.2f,1.7f,6.5f),target:new Vector3(-.6f,2.2f,0),fov:64f,resolve:false),
                (name:"gate_inner",eye:new Vector3(.3f,1.7f,-7.5f),target:new Vector3(0,2.3f,-1),fov:66f,resolve:false),
                views.First(v=>v.name=="stair"),
                (name:"upper_door_landing_sealed",eye:new Vector3(-6.2f,7.7f,11.2f),target:new Vector3(-11,8,12.9f),fov:62f,resolve:false),
                (name:"payoff_before",eye:pay.eye,target:pay.target,fov:62f,resolve:false),
                (name:"payoff_after",eye:pay.eye,target:pay.target,fov:62f,resolve:true)};
        }
        var player=Object.FindAnyObjectByType<PlayerController>();foreach(var r in player.GetComponentsInChildren<Renderer>(true))r.enabled=false;
        var cam=new GameObject("LWO evidence camera").AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
        int index=0;double wait=EditorApplication.timeSinceStartup+2;var log=new System.Text.StringBuilder();
        EditorApplication.update+=Tick;
        void Tick()
        {
            try{
                if(!EditorApplication.isPlaying){Done("FAIL Play stopped");return;}
                if(EditorApplication.timeSinceStartup<wait)return;
                if(index==views.Count){Done("PASS real Play camera");return;}
                var v=views[index];var a=Object.FindAnyObjectByType<TempleRoomAction>();
                if(v.resolve&&!a.Resolved){a.Interact();log.AppendLine("Lantern resolved="+a.Resolved);wait=EditorApplication.timeSinceStartup+(Prefix=="v4_"?1.0:3);return;}
                cam.transform.SetPositionAndRotation(v.eye,Quaternion.LookRotation(v.target-v.eye));cam.fieldOfView=v.fov;
                var rt=RenderTexture.GetTemporary(1280,720,24);var old=RenderTexture.active;var img=new Texture2D(1280,720,TextureFormat.RGB24,false);
                try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;img.ReadPixels(new Rect(0,0,1280,720),0,0);img.Apply();File.WriteAllBytes(Evidence+"/"+Prefix+v.name+".png",img.EncodeToPNG());}
                finally{cam.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);Object.Destroy(img);}
                log.AppendLine(v.name+" eye="+v.eye+" target="+v.target);index++;wait=EditorApplication.timeSinceStartup+.3;
            }catch(Exception e){Done("FAIL "+e);}
        }
        void Done(string outcome){EditorApplication.update-=Tick;Application.runInBackground=background;log.AppendLine(outcome);File.WriteAllText("Library/RoomStudio/"+Job+"/v01-play-captures-"+Prefix+"txt",log.ToString());EditorApplication.ExitPlaymode();}
    }
}




