using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static partial class HallOfFacesArtCandidateV03
{
    static void FinishLayout(Transform design)
    {
        var masonry = design.Find("Memorial masonry");
        var keeper = design.Find(KeeperPath);
        var aperture = Group(masonry, "Rooted roof aperture");
        var limestone = Tinted("Honey limestone", V02Stone("Hall limestone"), new Color(1.24f, 1.12f, .92f), .17f);
        var moss = Tinted("Mossed honey limestone", V02Stone("Hall mossed limestone"), new Color(1.18f, 1.05f, .84f), .40f);
        var sandstone = Tinted("Warm chamber stone", V02Stone("Hall coursed sandstone"), new Color(1.16f, 1.06f, .89f), .20f);
        var stone = Tinted("Casket and mask limestone", V02Stone("Hall fracture stone"), new Color(1.34f, 1.20f, .94f), .03f);
        foreach (var renderer in masonry.GetComponentsInChildren<MeshRenderer>())
        {
            var source = renderer.sharedMaterial;
            if (source == V02Stone("Hall limestone"))
                renderer.sharedMaterial = renderer.name.Contains("guard") ? moss : limestone;
            else if (source == V02Stone("Hall mossed limestone")) renderer.sharedMaterial = moss;
            else if (source == V02Stone("Hall coursed sandstone")) renderer.sharedMaterial = sandstone;
        }
        BuildAperture(design, masonry, aperture, keeper, stone, moss);
        FinishReliquary(design, masonry, limestone, stone, moss);
    }

    static void BuildAperture(Transform design, Transform masonry, Transform aperture, Transform keeper,
        Material stone, Material moss)
    {
        var sky = masonry.Find("Roof break daylight");
        sky.localPosition += V(0, .52f, 0);
        sky.name = "Breach daylight beyond";
        var skyMaterial = MaterialAsset("Pearl daylight", new Material(Shader.Find("Universal Render Pipeline/Unlit")), material =>
        {
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", DaylightTexture());
        });
        sky.GetComponent<MeshRenderer>().sharedMaterial = skyMaterial;
        // Old sky mesh has no useful UV variation. Map the new light gradient to room XZ.
        ReplaceMesh(sky, "Daylight opening backdrop", mesh =>
            mesh.uv = mesh.vertices.Select(point => new Vector2((point.x - 2.60f) / 5.38f, (point.z + 7.2f) / 6.52f)).ToArray());

        var outer = masonry.Find("Fractured roof edge").GetComponent<MeshRenderer>();
        outer.sharedMaterial = stone;
        var inner = masonry.Find("Broken barrel lip").GetComponent<MeshRenderer>();
        inner.sharedMaterial = moss;
        inner.transform.localPosition += V(-.12f,-.07f,0);
        ReplaceMesh(outer.transform, "Deep outer fracture stones", mesh =>
        {
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i].y = 6.17f + (vertices[i].y - 6.17f)*1.30f;
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
        });

        var branchMat = MaterialAsset("Aperture weathered wood", new Material(Shader.Find("Universal Render Pipeline/Unlit")),
            material => material.SetColor("_BaseColor", new Color(.23f, .22f, .11f)));
        var leaf = MaterialAsset("Daylit canopy leaves", new Material(Shader.Find("Universal Render Pipeline/Unlit")), material =>
        {
            material.SetColor("_BaseColor", new Color(.61f, .67f, .25f));
            material.SetFloat("_Cull", 0);
        });
        var stem = V(7.56f, 6.66f, -2.60f);
        var elbow = V(6.32f, 7.32f, -2.57f);
        var fork = V(5.38f, 7.83f, -2.63f);
        var tip = V(3.73f, 8.32f, -2.98f);
        Branch(stem, elbow, .21f);
        Branch(elbow, fork, .17f);
        Branch(fork, tip, .12f);
        Branch(fork, V(4.89f, 8.27f, -1.38f), .09f);
        Branch(V(4.88f, 7.99f, -2.74f), V(4.34f, 8.31f, -3.82f), .075f);
        var canopy = Group(aperture, "Branch canopy");
        var points = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i < 35; i++)
        {
            float t = (i % 12) / 12f;
            var root = i < 12 ? Vector3.Lerp(fork, tip, t) :
                i < 24 ? Vector3.Lerp(fork, V(4.89f, 8.27f, -1.38f), t) :
                Vector3.Lerp(V(4.88f, 7.99f, -2.74f), V(4.34f, 8.31f, -3.82f), t);
            float z = (i % 2 == 0 ? -1 : 1) * (.26f + .14f * (i % 3));
            var crown = root + V(-.30f - .03f * (i % 5), .12f - .08f * (i % 3), z);
            int start = points.Count;
            points.AddRange(new[] { root, Vector3.Lerp(root, crown, .45f) + V(.20f,.04f,0), crown,
                Vector3.Lerp(root, crown, .57f) + V(-.19f,-.035f,0), Vector3.Lerp(root, crown, .55f) + V(0,.095f,0) });
            triangles.AddRange(new[] { start, start+1, start+4, start+1, start+2, start+4,
                start+2, start+3, start+4, start+3, start, start+4 });
        }
        var bough = new Mesh();
        bough.SetVertices(points);
        bough.SetTriangles(triangles, 0);
        bough.RecalculateNormals();
        AddMesh(canopy, "Connected canopy leaf clusters", SaveMesh("Connected canopy leaf clusters", bough), leaf, false);

        var from = V(3.53f, 8.85f, -6.79f);
        var end = V(6.12f, 1.50f, -6.02f);
        var sun = design.Find("Sunbeam on the gold band").GetComponent<Light>();
        sun.transform.SetPositionAndRotation(from, Quaternion.LookRotation(V(6.10f,3.75f,-5.35f) - from));
        sun.color = new Color(1f, .87f, .65f);
        sun.intensity = 53f;
        sun.innerSpotAngle = 30;
        sun.spotAngle = 54;
        var keeperFill = Illuminate(aperture, "Warm limestone reflection on keeper", V(5.22f, 4.06f, -7.12f),
            new Color(1,.82f,.59f), 6.9f, 4.6f);
        keeperFill.shadows = LightShadows.None;
        var floor = design.Find("Sunbeam floor pool").GetComponent<Light>();
        floor.transform.SetPositionAndRotation(V(5.48f,6.15f,-5.71f), Quaternion.LookRotation(V(.71f,-4.9f,.60f)));
        floor.intensity = 7.2f;
        var response = design.Find("Static arcade lighting/Cuff response");
        response.position = keeper.Find("Gold wrist band").position + V(-.30f,.10f,-.22f);
        var inlay = keeper.Find("Band inlay plate");
        var glint = Group(response, "Resolved cuff inlay");
        glint.SetPositionAndRotation(inlay.position + inlay.forward * .017f, inlay.rotation);
        glint.localScale = inlay.lossyScale * .83f;
        glint.gameObject.AddComponent<MeshFilter>().sharedMesh = inlay.GetComponent<MeshFilter>().sharedMesh;
        var glintRenderer = glint.gameObject.AddComponent<MeshRenderer>();
        glintRenderer.sharedMaterial = MaterialAsset("Cuff inlay gilt", new Material(Shader.Find("Universal Render Pipeline/Lit")), material =>
        {
            material.SetColor("_BaseColor", new Color(.48f,.21f,.055f));
            material.EnableKeyword("_EMISSION");
        });
        var fade = new SerializedObject(response.GetComponent<IndicatorFade>());
        var renderers = fade.FindProperty("renderers");
        renderers.arraySize = 1;
        renderers.GetArrayElementAtIndex(0).objectReferenceValue = glintRenderer;
        fade.FindProperty("emission").colorValue = new Color(1.55f,.77f,.22f);
        fade.ApplyModifiedPropertiesWithoutUndo();
        var shaft = design.Find("Sunbeam shaft planes").GetComponent<MeshRenderer>();
        shaft.sharedMaterial = MaterialAsset("Diffused warm daylight", new Material(Shader.Find("Reliquary/Hall Daylight Volume")),
            material => material.SetColor("_BaseColor", new Color(1f,.81f,.53f,.58f)));
        var rays = ShaftMesh(from, end);
        shaft.GetComponent<MeshFilter>().sharedMesh = SaveMesh("Hall v03 daylight volume", rays);
        shaft.shadowCastingMode = ShadowCastingMode.Off;

        void Branch(Vector3 a, Vector3 b, float width)
        {
            var limb = Box(aperture, "Rooted branch wood", (a+b)*.5f, V(width,width,(b-a).magnitude+.04f), branchMat, false);
            limb.localRotation = Quaternion.LookRotation(b-a);
        }
    }

    static Mesh ShaftMesh(Vector3 from, Vector3 to)
    {
        var vertices = new List<Vector3>();
        var colors = new List<Color>();
        var uv = new List<Vector2>();
        var indices = new List<int>();
        Vector3 ray = (to - from).normalized;
        Vector3 axis = Vector3.Cross(ray, Vector3.forward).normalized;
        for (int plane = 0; plane < 5; plane++)
        {
            Vector3 widthDirection = Quaternion.AngleAxis(plane * 36f, ray) * axis;
            int start = vertices.Count;
            for (int z = 0; z <= 16; z++)
            for (int x = 0; x <= 8; x++)
            {
                float t = z / 16f, u = x / 8f;
                float width = Mathf.Lerp(.42f, 1.57f, t);
                vertices.Add(Vector3.Lerp(from,to,t) + widthDirection * ((u * 2 - 1) * width));
                uv.Add(new Vector2(u, t));
                float feather = Mathf.Sin(Mathf.PI*u);
                float falloff = Mathf.SmoothStep(0,1,t*9f) * Mathf.SmoothStep(0,1,(1-t)*3.4f);
                colors.Add(new Color(1,1,1,feather*feather*falloff*(.50f - .035f*plane)));
                if (z == 16 || x == 8) continue;
                int a = start+z*9+x;
                indices.AddRange(new[] { a, a+9, a+1, a+1, a+9, a+10 });
            }
        }
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static Texture2D DaylightTexture()
    {
        string path = Folder + "/Architecture/Pearl canopy daylight.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing) return existing;
        const int size = 96;
        var texture = new Texture2D(size, size, TextureFormat.RGB24, false) { name = "Pearl canopy daylight" };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = x / (float)(size-1), v = y / (float)(size-1);
            float brightness = .35f + .55f * Mathf.PerlinNoise(u*2.5f,v*4.5f);
            brightness += .24f * Mathf.Exp(-12f * ((u-.44f)*(u-.44f)+(v-.24f)*(v-.24f)));
            texture.SetPixel(x, y, Color.Lerp(new Color(.57f,.72f,.83f), new Color(1f,.96f,.82f), brightness));
        }
        texture.Apply();
        AssetDatabase.CreateAsset(texture, path);
        return texture;
    }

    static void FinishReliquary(Transform design, Transform masonry, Material limestone, Material stone, Material moss)
    {
        var casket = design.Find("Urn alcove");
        var body = casket.Find("Reliquary base");
        body.GetComponent<Renderer>().enabled = false;
        var band = casket.Find("Reliquary gold band");
        var gold = band.GetComponent<Renderer>().sharedMaterial;
        Object.DestroyImmediate(band.gameObject);
        Ring(casket, "Casket carved sides", V(5.70f,4.126f,12.64f), V(1.045f,.404f,.80f), .095f, stone);
        Ring(casket, "Casket gold collar", V(5.70f,4.220f,12.64f), V(1.057f,.105f,.813f), .058f, gold);
        Box(casket, "Casket cavity bottom", V(5.70f,3.957f,12.64f), V(.865f,.048f,.62f), moss, false);
        casket.Find("Reliquary plinth").GetComponent<Renderer>().sharedMaterial = moss;
        casket.Find("Reliquary upper plinth").GetComponent<Renderer>().sharedMaterial = limestone;
        Ring(casket, "Chest lower moulding", V(5.70f,3.986f,12.64f), V(1.085f,.074f,.842f), .11f, limestone);
        Ring(casket, "Chest upper moulding", V(5.70f,4.305f,12.64f), V(1.086f,.044f,.842f), .11f, limestone);
        for (int i = -3; i <= 3; i++)
        {
            if (i == 0) continue;
            var bead = Box(casket, "Carved band chevron " + i, V(5.70f+i*.125f,4.095f,12.230f),
                V(.054f,.062f,.025f), limestone, false);
            bead.localRotation = Quaternion.Euler(0,0,i % 2 == 0 ? 45 : -45);
        }
        var lid = design.Find("Lift the urn lid motion/Urn lid");
        foreach (var renderer in lid.GetComponentsInChildren<MeshRenderer>())
            if (!renderer.name.Contains("gold")) renderer.sharedMaterial = renderer.name.Contains("crown") ? limestone : stone;
        Box(lid, "Cover crown fillet", V(0,.465f,-.387f), V(.94f,.019f,.699f), stone, false);
        Box(lid, "Cover fillet gilt edge", V(0,.381f,-.799f), V(.96f,.036f,.020f), gold, false);

        var face = design.Find("Kept face");
        var tablet = face.Find("Kept face tablet");
        if (tablet) Object.DestroyImmediate(tablet.gameObject);
        face.localPosition += V(0,.026f,-.112f);
        face.localRotation = Quaternion.Euler(-18,180,0);
        face.gameObject.AddComponent<HallKeptFaceRise>();
        face.GetComponent<MeshFilter>().sharedMesh = SaveMesh("Carved limestone funerary mask", FuneraryMask());
        var faceMat = MaterialAsset("Warm-grey mask limestone", new Material(Shader.Find("Universal Render Pipeline/Lit")), material =>
        {
            material.SetColor("_BaseColor", new Color(.37f,.31f,.24f));
            material.SetFloat("_Smoothness", .17f);
        });
        face.GetComponent<Renderer>().sharedMaterial = faceMat;
        var faceLight = face.Find("Kept face light").GetComponent<Light>();
        faceLight.transform.position = V(CasketX-.49f, 5.24f, 12.07f);
        faceLight.intensity = 1.65f;
        faceLight.range = 2.5f;
        faceLight.color = new Color(1,.89f,.73f);

        var votive = casket.Cast<Transform>().First(t => t.name == "Votive");
        votive.localPosition = V(4.908f,3.98f,13.35f);
        var recess = masonry.Find("Memorial recess");
        var frontal = recess.Find("Memorial frontal bounce").GetComponent<Light>();
        frontal.transform.position = V(CasketX-.32f,5.33f,11.05f);
        frontal.intensity = 4.4f;
        frontal.range = 5.25f;
        var niche = recess.Find("Steady memorial niche lantern light").GetComponent<Light>();
        niche.color = new Color(1,.69f,.37f);
        niche.intensity = 5.9f;
        niche.range = 6.2f;
        design.Find("Alcove lamp").position = V(GateX+.83f,5.18f,12.05f);
        Illuminate(masonry.Find("Memorial landing and barred portal"), "Memorial grille warm spill",
            V(GateX,5.75f,9.92f), new Color(1,.72f,.39f), 4.7f, 5.25f);
        var rune = casket.Find("Urn band mark grille side");
        var plaque = Group(recess, "Empty face recess");
        plaque.position = V(CasketX,5.43f,14.22f);
        plaque.localScale = V(1f/.72f,1,1);
        Box(plaque, "Memorial incised plaque", V(0,0,0), V(.67f,.75f,.09f), limestone, false);
        var hollow = new Mesh();
        var ring = new List<Vector3> { V(0,0,-.050f) };
        var fill = new List<int>();
        for (int i = 0; i < 36; i++)
        {
            float angle = Mathf.PI*2*i/36f;
            float y = Mathf.Sin(angle);
            ring.Add(V(Mathf.Cos(angle)*(.202f+.036f*y),y*.282f,-.053f));
            fill.AddRange(new[] { 0, (i+1)%36+1, i+1 });
        }
        hollow.SetVertices(ring);
        hollow.SetTriangles(fill,0);
        hollow.RecalculateNormals();
        var bronze = casket.Find("Band lozenge 0").GetComponent<MeshRenderer>().sharedMaterial;
        AddMesh(plaque, "Recess shadow stone", SaveMesh("Empty face-shaped recess",hollow), bronze, false);
    }

    static void Ring(Transform parent, string name, Vector3 center, Vector3 size, float thickness, Material material)
    {
        var shell = Group(parent, name);
        shell.localPosition = center;
        for (int side = -1; side <= 1; side += 2)
        {
            Box(shell, "Stone profile front or back " + side, V(0,0,side*(size.z-thickness)*.5f),
                V(size.x,size.y,thickness), material, false);
            Box(shell, "Stone profile return " + side, V(side*(size.x-thickness)*.5f,0,0),
                V(thickness,size.y,size.z-2*thickness), material, false);
        }
    }

    static Mesh FuneraryMask()
    {
        var points = new List<Vector3>();
        var uv = new List<Vector2>();
        var indices = new List<int>();
        const int spokes = 80, rings = 34;
        for (int r = 0; r <= rings; r++)
        for (int j = 0; j < spokes; j++)
        {
            float angle = Mathf.PI*2*j/spokes;
            float radius = (r+.001f)/(rings+.001f);
            float x = radius * Mathf.Cos(angle), y = radius * Mathf.Sin(angle), ax = Mathf.Abs(x);
            float z = .080f * Mathf.Sqrt(Mathf.Max(0,1-radius*radius)) + .018f;
            z += .036f*G(ax,y,.32f,.35f,.27f,.095f);
            z -= .026f*G(ax,y,.34f,.15f,.20f,.114f);
            z += .014f*G(ax,y,.34f,.119f,.20f,.044f);
            z -= .011f*G(ax,y,.34f,.108f,.18f,.016f);
            z += .074f*G(x,y,0,.09f,.117f,.29f) + .071f*G(x,y,0,-.155f,.145f,.126f);
            z += .032f*G(ax,y,.125f,-.198f,.074f,.078f);
            z -= .024f*G(ax,y,.106f,-.244f,.037f,.030f);
            z += .026f*G(ax,y,.46f,-.115f,.16f,.16f);
            z += .034f*G(ax,y,.07f,-.408f,.19f,.072f) + .030f*G(x,y,0,-.50f,.232f,.056f);
            z -= .019f*G(x,y,0,-.457f,.244f,.018f);
            z += .028f*G(x,y,0,-.72f,.255f,.111f);
            z *= Mathf.SmoothStep(.67f,1f,Mathf.Clamp01((1f-radius)*12f));
            float width = .251f * Mathf.Lerp(.69f,1.05f,Mathf.SmoothStep(0,1,(y+1f)*.72f));
            points.Add(V(x*width,y*.313f,z));
            uv.Add(new Vector2(x*.5f+.5f,y*.5f+.5f));
            if (r == rings) continue;
            int a = r*spokes+j, b = r*spokes+(j+1)%spokes;
            indices.AddRange(new[] { a, a+spokes, b+spokes, a, b+spokes, b });
        }
        int center = points.Count;
        points.Add(V(0,0,-.016f));
        uv.Add(new Vector2(.5f,.5f));
        for (int j = 0; j < spokes; j++)
            indices.AddRange(new[] { center, rings*spokes+(j+1)%spokes, rings*spokes+j });
        var mask = new Mesh();
        mask.SetVertices(points);
        mask.SetUVs(0, uv);
        mask.SetTriangles(indices,0);
        mask.RecalculateNormals();
        mask.RecalculateTangents();
        return mask;
    }

    static float G(float x, float y, float cx, float cy, float sx, float sy)
    {
        float u = (x-cx)/sx, v = (y-cy)/sy;
        return Mathf.Exp(-u*u-v*v);
    }

    static Light Illuminate(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
    {
        var light = Group(parent, name).gameObject.AddComponent<Light>();
        light.transform.position = position;
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        return light;
    }

    static Material Tinted(string name, Material source, Color color, float moss) =>
        MaterialAsset(name, source, material =>
        {
            material.SetColor("_BaseColor", color);
            material.SetFloat("_MossAmount", moss);
        });

    static Material MaterialAsset(string name, Material source, Action<Material> configure)
    {
        string path = Folder + "/Architecture/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(source) { name = name };
            AssetDatabase.CreateAsset(material,path);
        }
        if (material.shader != source.shader) material.shader = source.shader;
        configure(material);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        if (!AssetDatabase.Contains(source)) Object.DestroyImmediate(source);
        return material;
    }
}







