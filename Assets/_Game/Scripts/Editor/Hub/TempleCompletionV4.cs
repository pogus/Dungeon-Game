#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Part=TempleAwakeningP6.Part;
using Kind=TempleAwakeningP6.Kind;

public static class TempleCompletionV4
{
    public const string Dir="Assets/_Game/Art/Hub/Temple/V4";
    static UnityEngine.Mesh Save(UnityEngine.Mesh mesh,string name)
    {
        string path=Dir+"/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if(!old){mesh.name=name;AssetDatabase.CreateAsset(mesh,path);return mesh;}
        old.Clear();old.SetVertices(mesh.vertices);old.SetNormals(mesh.normals);old.SetUVs(0,new List<Vector2>(mesh.uv));old.SetUVs(1,new List<Vector2>(mesh.uv2));old.subMeshCount=mesh.subMeshCount;
        for(int i=0;i<mesh.subMeshCount;i++)old.SetTriangles(mesh.GetTriangles(i),i);old.RecalculateBounds();EditorUtility.SetDirty(old);Object.DestroyImmediate(mesh);return old;
    }
    static GameObject MeshObject(string name,Transform parent,UnityEngine.Mesh mesh,Material[] materials,bool collider)
    {
        var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=materials;
        if(collider)go.AddComponent<MeshCollider>().sharedMesh=mesh;return go;
    }
    public static string Check()
    {
        var c=TempleAwakeningP6Build.Controller;
        if(!c.upperAccess)return "FAIL upper access missing";
        var body=GameObject.Find("TEMPLE_Expedition/Unified_Body").GetComponent<Renderer>().sharedMaterial;
        foreach(var p in c.parts)if(p.kind==Kind.Slab||p.kind==Kind.Head||p.kind==Kind.RingPillar||p.kind==Kind.Rise)
            foreach(var r in p.renderers)if(r)foreach(var m in r.sharedMaterials)if(m&&m.shader.name.Contains("/Stone"))
            {if(m!=body)return "FAIL moving stone material differs: "+r.name;if(r.HasPropertyBlock())return "FAIL unused motion property block on plain stone: "+r.name;}
        var hall=c.transform.Find("A4_Front/A4_Interior");float oldT=c.T,oldIdle=c.IdleSeconds;
        try
        {
            c.SetState(0,0);if(c.upperAccess.InteractRange>=0f||c.upperAccess.rope.gameObject.activeSelf)return "FAIL hatch/rope available while dormant";
            c.SetState(1,0);foreach(var r in hall.GetComponentsInChildren<Renderer>())if(r.forceRenderingOff)return "FAIL furnished room hidden while portal active";
            c.upperAccess.SetOpen(true);c.upperAccess.Advance(5f);if(!c.upperAccess.IsOpen||!c.upperAccess.rope.gameObject.activeSelf)return "FAIL E hatch does not expose rope";
            c.upperAccess.SetOpen(false);c.upperAccess.Advance(5f);if(c.upperAccess.OpenAmount!=0)return "FAIL hatch does not close";
            return "PASS matched stone/no unused blocks; room persists; hatch and rope unlock only after awakening; reversible hatch movement";
        }
        finally{c.SetState(oldT,oldIdle);}
    }
    public static string Build()
    {
        if(!AssetDatabase.IsValidFolder(Dir))AssetDatabase.CreateFolder("Assets/_Game/Art/Hub/Temple","V4");
        var c=TempleAwakeningP6Build.Controller;c.PreviewReset();var p4=GameObject.Find("TEMPLE_Expedition/P4_Portal").transform;
        var stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/Hub_StoneRuin.mat");
        var parts=new List<Part>(c.parts);var hall=c.transform.Find("A4_Front/A4_Interior");
        // A narrow access passage through the existing tier riser, above the occupied hall.
        var hallMesh=Object.Instantiate(AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>("Assets/_Game/Art/Hub/Temple/V3/RoyalHall_Structure.asset"));
        var vertices=hallMesh.vertices;var kept=new List<int>();var triangles=hallMesh.GetTriangles(0);
        System.Func<Vector3,bool> inRiser=v=>v.y>=15.49f&&v.y<=22.31f&&v.z>=1.749f&&v.z<=2.151f;
        for(int i=0;i<triangles.Length;i+=3)if(!(inRiser(vertices[triangles[i]])&&inRiser(vertices[triangles[i+1]])&&inRiser(vertices[triangles[i+2]])))
        {kept.Add(triangles[i]);kept.Add(triangles[i+1]);kept.Add(triangles[i+2]);}
        hallMesh.SetTriangles(kept,0);var fittedHall=Save(hallMesh,"RoyalHall_AccessPassage");hall.GetComponent<MeshFilter>().sharedMesh=fittedHall;
        foreach(var collider in hall.GetComponents<MeshCollider>())collider.sharedMesh=fittedHall;
        foreach(var box in hall.GetComponents<BoxCollider>())
            if(Mathf.Abs(box.center.z-1.95f)<.01f&&Mathf.Abs(box.center.y-18.9f)<.01f&&box.size.x>28f)Object.DestroyImmediate(box);
        var riser=new TempleFrontA4.MB(1);riser.Box(0,-14.4f,15.5f,1.75f,14.4f,16.5f,2.15f);
        var opening=hall.Find("V4_TierAccess");var riserMesh=Save(riser.ToMesh(),"TierAccessRiser");
        if(!opening)opening=MeshObject("V4_TierAccess",hall,riserMesh,new[]{hall.GetComponent<Renderer>().sharedMaterials[0]},true).transform;
        else{opening.GetComponent<MeshFilter>().sharedMesh=riserMesh;opening.GetComponent<MeshCollider>().sharedMesh=riserMesh;}
        foreach(var p in parts)
        {
            if(p.name=="RoyalHall_Visible")p.a=float.MaxValue;
            if(p.light&&p.light.transform.IsChildOf(hall)){p.kind=Kind.Glow;p.ga=0;p.gb=0;}
            foreach(var r in p.renderers)if(r&&!r.transform.IsChildOf(hall))
            {
                var materials=r.sharedMaterials;bool changed=false,hasStone=false;
                for(int i=0;i<materials.Length;i++)if(materials[i]&&materials[i].shader.name.Contains("/Stone")){materials[i]=stone;changed=true;hasStone=true;}
                if(changed)r.sharedMaterials=materials;
                if(hasStone&&r!=p.glow)r.SetPropertyBlock(null);
            }
        }
        // Keep animated rune overrides on their own renderer so they cannot change stone lighting.
        foreach(var p in parts)if(p.glow&&p.name!="A4_Crown")
        {
            var r=p.glow;var mf=r.GetComponent<MeshFilter>();if(!mf)continue;
            var mats=r.sharedMaterials;bool mixed=false;foreach(var m in mats)if(m==stone)mixed=true;
            if(!mixed)continue;
            var solid=Object.Instantiate(mf.sharedMesh);var glyph=Object.Instantiate(mf.sharedMesh);
            for(int i=0;i<mats.Length;i++){if(mats[i]==stone)glyph.SetTriangles(new int[0],i);else solid.SetTriangles(new int[0],i);}
            mf.sharedMesh=Save(solid,p.name+"_Stone");
            var rune=MeshObject("V4_SeparateRunes",r.transform,Save(glyph,p.name+"_Runes"),mats,false);
            // No stone triangles remain in the rune renderer; omit those material slots from the audit.
            var runemats=rune.GetComponent<Renderer>().sharedMaterials;for(int i=0;i<runemats.Length;i++)if(runemats[i]==stone)runemats[i]=null;
            rune.GetComponent<Renderer>().sharedMaterials=runemats;
            p.glow=rune.GetComponent<Renderer>();r.SetPropertyBlock(null);
        }
        var root=c.transform.Find("V4_SealedAccess");if(!root){root=new GameObject("V4_SealedAccess").transform;root.SetParent(c.transform,false);root.SetPositionAndRotation(p4.position,p4.rotation);}
        var mb=new TempleFrontA4.MB(1);
        // Recessed backing remains throughout the transformation; small ground-level door stays open only while dormant.
        mb.Box(0,-10.2f,0,-7.7f,-.9f,2.94f,-7.3f);mb.Box(0,.9f,0,-7.7f,10.2f,2.94f,-7.3f);
        mb.Box(0,-10.2f,2.94f,-7.7f,10.2f,8.9f,-7.3f);
        mb.Box(0,-10.2f,8.9f,-4.1f,10.2f,16.9f,-3.7f);
        mb.Box(0,-10.2f,8.6f,-8.69f,10.2f,8.86f,-4.69f);
        // Upper enclosure: no sky behind the crown, and a real 2.4 x 2.4m shaft opening in its floor.
        mb.Box(0,-10.2f,16.9f,5.15f,10.2f,23.9f,5.55f);
        mb.Box(0,-10.2f,23.55f,1.31f,10.2f,23.86f,5.55f);
        mb.Box(0,-10.2f,16.6f,-4.69f,-1.2f,16.86f,5.55f);mb.Box(0,1.2f,16.6f,-4.69f,10.2f,16.86f,5.55f);
        mb.Box(0,-1.2f,16.6f,-4.69f,1.2f,16.86f,1.6f);mb.Box(0,-1.2f,16.6f,4f,1.2f,16.86f,5.55f);
        mb.Box(0,-10.2f,16.9f,1.31f,-9.8f,23.9f,5.55f);mb.Box(0,9.8f,16.9f,1.31f,10.2f,23.9f,5.55f);
        var shell=root.Find("Permanent_StoneBacking");if(!shell)shell=MeshObject("Permanent_StoneBacking",root,Save(mb.ToMesh(),"SealedBacking"),new[]{stone},true).transform;
        else{var m=Save(mb.ToMesh(),"SealedBacking");shell.GetComponent<MeshFilter>().sharedMesh=m;shell.GetComponent<MeshCollider>().sharedMesh=m;shell.GetComponent<Renderer>().sharedMaterial=stone;}
        // The P6 crown pose remains on its original timeline; its child is the independently sliding access stone.
        Part crown=null;foreach(var p in parts)if(p.name=="A4_Crown")crown=p;
        if(crown==null)throw new System.Exception("Missing A4 crown");var crownRoot=crown.tr;
        var leaf=crownRoot.Find("V4_HatchStone");
        if(!leaf)
        {
            var original=crownRoot.GetComponent<MeshFilter>().sharedMesh;var oldRenderer=crownRoot.GetComponent<MeshRenderer>();
            var solid=Object.Instantiate(original);solid.subMeshCount=2;
            leaf=MeshObject("V4_HatchStone",crownRoot,Save(solid,"CrownStone"),new[]{stone,stone},true).transform;
            var glyph=Object.Instantiate(original);var glyphTriangles=glyph.GetTriangles(2);glyph.subMeshCount=1;glyph.SetTriangles(glyphTriangles,0);
            var rune=MeshObject("Crown_RuneGlow",leaf,Save(glyph,"CrownRunes"),new[]{oldRenderer.sharedMaterials[2]},false);
            var plug=new TempleFrontA4.MB(1);plug.Box(0,-1.2f,16.55f,1.6f,1.2f,16.95f,4f);
            var cover=MeshObject("Hatch_HoleCover",leaf,Save(plug.ToMesh(),"HoleCover"),new[]{stone},true);
            crown.renderers=new[]{leaf.GetComponent<Renderer>(),cover.GetComponent<Renderer>()};crown.glow=rune.GetComponent<Renderer>();oldRenderer.enabled=false;
        }
        foreach(var r in crown.renderers)r.SetPropertyBlock(null);
        var access=root.GetComponent<TempleUpperAccess>();if(!access)access=root.gameObject.AddComponent<TempleUpperAccess>();
        var anchor=root.Find("InteractHere");if(!anchor){anchor=new GameObject("InteractHere").transform;anchor.SetParent(root,false);}anchor.localPosition=new Vector3(0,18f,1f);
        var rope=root.Find("Awakened_Rope");if(!rope)
        {
            var ropeMesh=new TempleFrontA4.MB(1);ropeMesh.Prism(0,new Vector3(0,.7f,2.8f),.07f,16.4f,8);
            var ropeMat=new Material(Shader.Find("Universal Render Pipeline/Lit"));ropeMat.SetColor("_BaseColor",new Color(.3f,.18f,.07f));AssetDatabase.CreateAsset(ropeMat,Dir+"/Rope.mat");
            rope=MeshObject("Awakened_Rope",root,Save(ropeMesh.ToMesh(),"Rope"),new[]{ropeMat},false).transform;
        }
        access.controller=c;access.stone=leaf;access.interactionPoint=anchor;access.rope=rope;access.closedPosition=Vector3.zero;
        var lower=root.Find("LowerLatch");if(!lower){lower=new GameObject("LowerLatch").transform;lower.SetParent(root,false);}lower.localPosition=new Vector3(0,1.5f,2.8f);var latch=lower.GetComponent<TempleLowerAccess>();if(!latch)latch=lower.gameObject.AddComponent<TempleLowerAccess>();latch.access=access;
        var climb=root.GetComponent<ClimbableRope>();if(!climb)climb=root.gameObject.AddComponent<ClimbableRope>();climb.access=access;
        c.parts=parts.ToArray();c.upperAccess=access;access.Evaluate();c.SetState(0,0);
        EditorUtility.SetDirty(c);EditorUtility.SetDirty(access);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        return "V4 permanent stone backing and upper enclosure built; hall remains present; crown becomes an awakened-only E hatch with a 16.4m rope; moving stone matches Hub_StoneRuin without unused property blocks.";
    }
    public static string GapCheck()
    {
        var c=TempleAwakeningP6Build.Controller;var frame=GameObject.Find("TEMPLE_Expedition/P4_Portal").transform;
        float oldT=c.T,oldIdle=c.IdleSeconds;int count=0;
        try
        {
            foreach(float time in new[]{0f,20.8f,22f,25f,30f,36f})
            {
                c.SetState(time/c.duration,0);Physics.SyncTransforms();
                // V6: the user explicitly requested the portal hood/roof disappear after the transition.
                // Full-awake aperture rays must be open; the furnished hall envelope is checked separately.
                if (c.transitionHood.Length > 0 && time >= c.portalStart + c.portalLength) continue;
                foreach(float x in new[]{-9f,-5f,0f,5f,9f})foreach(float y in new[]{5f,12f,20f})
                {if(!StoneClosure(new Ray(frame.TransformPoint(new Vector3(x,y,-20)),frame.forward),frame,false))return "FAIL backing gap at "+x+","+y+" time="+time;count++;}
                foreach(float x in new[]{-5f,5f})foreach(float z in new[]{-6f,0f,3f})
                {if(!StoneClosure(new Ray(frame.TransformPoint(new Vector3(x,30,z)),Vector3.down),frame,true))return "FAIL roof gap at "+x+","+z;count++;}
            }
            c.SetState(1,0);c.upperAccess.SetOpen(false);c.upperAccess.Advance(5);Physics.SyncTransforms();
            var rope=c.upperAccess.rope.GetComponent<ClimbableRope>();
            var ray=new Ray(rope.Point(rope.top.y+2.5f),Vector3.down);
            if(!Physics.Raycast(ray,out var closed,40,~0,QueryTriggerInteraction.Ignore)||rope.Local(closed.point).y<rope.top.y-.1f)return "FAIL closed altar hatch has no safe cover";
            c.upperAccess.SetOpen(true);c.upperAccess.Advance(5);Physics.SyncTransforms();
            if(!Physics.Raycast(ray,out var opened,40,~0,QueryTriggerInteraction.Ignore)||Mathf.Abs(rope.Local(opened.point).y-rope.bottom.y)>.15f)return "FAIL open altar shaft blocked above dais floor";
            return "PASS backing/roof rays "+count+"/"+count+" (V6 full-awake portal hood intentionally absent); hatch covers shaft closed and opens clear to royal hall floor.";
        }
        finally{c.SetState(0,0);c.SetState(oldT,oldIdle);Physics.SyncTransforms();}
    }
    static bool StoneClosure(Ray ray,Transform frame,bool roof)
    {
        foreach(var hit in Physics.RaycastAll(ray,40,~0,QueryTriggerInteraction.Ignore))
        {
            if(roof&&frame.InverseTransformPoint(hit.point).y<8.1f)continue;
            var r=hit.collider.GetComponent<Renderer>();if(!r||!r.enabled||r.forceRenderingOff)continue;
            foreach(var m in r.sharedMaterials)if(m&&m.shader.name.Contains("/Stone"))return true;
        }
        return false;
    }
}
#endif
