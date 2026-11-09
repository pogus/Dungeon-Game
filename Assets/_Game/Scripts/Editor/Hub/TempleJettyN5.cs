#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
public static class TempleJettyN5
{
 const string Reports="Docs/Hub/Overnight/reports/";
 const string Art="Assets/_Game/Art/Hub/N5/";
 const string Old="REPAIR_F/Jetty_V3_Crafted_F";
 const string Extension="LIFE_Astra/Fishing_spot_dock_extension";
 static Transform root;
 static Material stone,carved,timber,moss,rune;
 static GameObject Box(string name,Vector3 p,Vector3 size,Material mat,bool solid=false)
 {
  var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(root,false);g.transform.position=p;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=mat;
  if(!solid)UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());return g;
 }
 static Material Mat(string name)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Hub/Materials/"+name+".mat");
 static void Beam(string name,Vector3 a,Vector3 b,float width,float depth,Material mat)
 {var g=Box(name,(a+b)*.5f,new Vector3(width,depth,Vector3.Distance(a,b)),mat);g.transform.rotation=Quaternion.LookRotation(b-a);}
 static void Pier(float x,float z)
 {
  float bottom=100;
  foreach(float dx in new[]{-.6f,0,.6f})foreach(float dz in new[]{-.6f,0,.6f})bottom=Mathf.Min(bottom,TempleBridgeN2.Bed(x+dx,z+dz));bottom-=.18f;
  Box("Bedded_Foundation",new Vector3(x,bottom+.16f,z),new Vector3(1.2f,.32f,1.2f),carved);
  Box("Stone_Pier",new Vector3(x,(bottom+54.93f)/2,z),new Vector3(.85f,54.93f-bottom,.85f),stone);
  Box("Carved_Capital",new Vector3(x,54.91f,z),new Vector3(1.12f,.24f,1.12f),carved);
  Box("Moss_Waterline",new Vector3(x,54.42f,z-.431f),new Vector3(.72f,.14f,.025f),moss);
 }
 static void GlyphPost(float x,float z)
 {
  Box("Glyph_Post",new Vector3(x,55.86f,z),new Vector3(.48f,1.12f,.48f),carved,true);
  Box("Glyph_Crown",new Vector3(x,56.45f,z),new Vector3(.62f,.16f,.62f),stone);
  foreach(int side in new[]{-1,1})
  {
   float xx=x+side*.246f;
   Beam("Rune_Stem",new Vector3(xx,55.64f,z),new Vector3(xx,56.15f,z),.035f,.035f,rune);
   Beam("Rune_Branch",new Vector3(xx,55.88f,z),new Vector3(xx,56.10f,z+.17f),.035f,.035f,rune);
   Beam("Rune_Branch",new Vector3(xx,55.79f,z),new Vector3(xx,55.98f,z-.17f),.035f,.035f,rune);
  }
 }
 public static void Build()
 {
  if(EditorApplication.isPlaying)throw new Exception("Edit mode only");
  if(GameObject.Find("REPAIR_F/Jetty_Temple_N5"))throw new Exception("N5 already exists");
  var old=GameObject.Find(Old);var ext=GameObject.Find(Extension);if(!old||!ext)throw new Exception("Original missing");
  Directory.CreateDirectory(Art);AssetDatabase.Refresh();stone=Mat("Hub_StoneLimestone");carved=Mat("Hub_StoneCarved");timber=Mat("Hub_Timber");
  moss=new Material(stone){name="N5_MossStone"};moss.color=new Color(.25f,.34f,.17f);AssetDatabase.CreateAsset(moss,Art+"N5_MossStone.mat");
  rune=new Material(Shader.Find("Reliquary/N1 Rune Inlay")){name="N5_DimRune"};rune.SetFloat("_RuneGlow",.12f);AssetDatabase.CreateAsset(rune,Art+"N5_DimRune.mat");
  root=new GameObject("Jetty_Temple_N5").transform;root.SetParent(old.transform.parent,false);Undo.RegisterCreatedObjectUndo(root.gameObject,"N5 temple landing");
  // Continuous collision preserves the exact original end positions and deck top.
  Box("Main_Deck",new Vector3(169,55.08f,307.6f),new Vector3(3.4f,.44f,12.4f),stone,true);
  Box("Fishing_Landing",new Vector3(172.155f,55.08f,303.5f),new Vector3(2.91f,.44f,3.4032f),stone,true);
  // Timber inset is flush with the stone border and collision surface.
  for(int i=0;i<25;i++)Box("Worn_Timber_Inset_"+i,new Vector3(169,55.24f,301.648f+i*.496f),new Vector3(2.58f,.12f,.477f),timber);
  for(int i=0;i<6;i++)Box("Landing_Timber_"+i,new Vector3(172.02f,55.24f,302.20f+i*.52f),new Vector3(2.5f,.12f,.50f),timber);
  // Clear 3.4m central walk; eastern side opens fully onto the fishing platform.
  foreach(int side in new[]{-1,1})for(int i=0;i<6;i++)
  {
   float z=302.43f+i*2.066f;if(side==1&&z<305.4f)continue;
   Box("Low_Stone_Parapet",new Vector3(169+side*1.9f,55.61f,z),new Vector3(.4f,.62f,2.04f),stone,true);
   Box("Carved_Coping",new Vector3(169+side*1.9f,55.96f,z),new Vector3(.46f,.12f,2.02f),carved);
  }
  foreach(float z in new[]{302.2f,307.6f,312.95f})foreach(float x in new[]{167.1f,170.9f}){Pier(x,z);GlyphPost(x,z);}
  foreach(float z in new[]{302.4f,304.6f})Pier(173.15f,z);
  foreach(float z in new[]{302.0f,305.0f})
  {Box("Mooring_Post",new Vector3(173.43f,55.67f,z),new Vector3(.26f,.74f,.26f),timber,true);Box("Mooring_Collar",new Vector3(173.43f,55.8f,z),new Vector3(.32f,.1f,.32f),carved);}
  foreach(float z in new[]{302.2f,307.6f,312.95f})
   Box("Carved_Transom",new Vector3(169,54.85f,z),new Vector3(4.15f,.28f,.58f),carved);
  // The identified hand-placed fishing arrangement remains in place at the same deck elevation.
  Undo.RecordObject(old,"Archive N5 original");Undo.RecordObject(ext,"Archive N5 extension");old.SetActive(false);ext.SetActive(false);
  Refine();Physics.SyncTransforms();SeatProps();Physics.SyncTransforms();UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
  Debug.Log("N5 built; originals disabled in place; H2 fishing props preserved; scene unsaved");
 }
 public static void SeatProps()
 {
  root=GameObject.Find("REPAIR_F/Jetty_Temple_N5").transform;
  var props=GameObject.Find("LIFE_Astra/H2_Fishing_Dock").transform;
  foreach(string name in new[]{"Fish_crate","Fish_barrel","Coiled_mooring_rope","Rinse_bucket","Dock_post_lamp","Drying_rack_post_0","Drying_rack_post_1"})
  {
   var tr=props.Find(name);Renderer r=null;
   foreach(var candidate in tr.GetComponentsInChildren<Renderer>())if(!candidate.name.Contains("LOD")||candidate.name.Contains("LOD0")){r=candidate;break;}
   float surface=float.NaN;var p=r.bounds.center;
   foreach(var hit in Physics.RaycastAll(new Vector3(p.x,55.5f,p.z),Vector3.down,.5f))if(hit.collider.transform.IsChildOf(root))surface=hit.point.y;
   if(float.IsNaN(surface))throw new Exception("No new deck under "+name);
   Undo.RecordObject(tr,"Seat N5 fishing prop");tr.position+=Vector3.up*(surface-r.bounds.min.y);
  }
  var crate=props.Find("Fish_crate");Renderer top=null;foreach(var r in crate.GetComponentsInChildren<Renderer>())if(r.name.Contains("LOD0")){top=r;break;}
  var fish=props.Find("Fresh_catch");var fr=fish.GetComponentInChildren<Renderer>();Undo.RecordObject(fish,"Seat catch on crate");fish.position+=Vector3.up*(top.bounds.max.y-fr.bounds.min.y);
  Physics.SyncTransforms();
 }
 public static void Refine()
 {
  root=GameObject.Find("REPAIR_F/Jetty_Temple_N5").transform;stone=Mat("Hub_StoneLimestone");
  if(root.Find("Recessed_Main_Base"))throw new Exception("Already refined");
  root.Find("Main_Deck").GetComponent<Renderer>().enabled=false;
  root.Find("Fishing_Landing").GetComponent<Renderer>().enabled=false;
  Box("Recessed_Main_Base",new Vector3(169,55.02f,307.6f),new Vector3(3.4f,.32f,12.4f),stone);
  Box("Recessed_Landing_Base",new Vector3(172.155f,55.02f,303.5f),new Vector3(2.91f,.32f,3.4032f),stone);
  foreach(float x in new[]{167.505f,170.495f})Box("Deck_Stone_Edge",new Vector3(x,55.24f,307.6f),new Vector3(.41f,.12f,12.4f),stone);
  Box("Landing_Outer_Edge",new Vector3(173.44f,55.24f,303.5f),new Vector3(.34f,.12f,3.4032f),stone);
  foreach(float z in new[]{301.94f,305.06f})Box("Landing_End_Edge",new Vector3(172.155f,55.24f,z),new Vector3(2.91f,.12f,.28f),stone);
  // End trim must stop at the inset edges, never share its upper plane.
  foreach(var tr in root.GetComponentsInChildren<Transform>())if(tr.name.StartsWith("Landing_Timber_"))tr.localScale=new Vector3(2.5f,.12f,.50f);
 }
 public static void Capture(string state)
 {
  var g=new GameObject("N5_CaptureCamera");var cam=g.AddComponent<Camera>();if(Camera.main)cam.CopyFrom(Camera.main);cam.enabled=false;cam.useOcclusionCulling=false;cam.depthTextureMode=DepthTextureMode.Depth;cam.nearClipPlane=.1f;cam.farClipPlane=1000;cam.fieldOfView=60;cam.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
  var rt=new RenderTexture(1280,850,24);var tex=new Texture2D(1280,850,TextureFormat.RGB24,false);var previous=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;
  try{ShaderUtil.allowAsyncCompilation=false;cam.targetTexture=rt;
   Vector3[] pos={new Vector3(169,57,314),new Vector3(185,72,291),new Vector3(180,55.9f,296)};
   Vector3[] aim={new Vector3(170,55.8f,303),new Vector3(170,55,307),new Vector3(170,55,307)};
   string[] names={"eye","aerial","water"};
   for(int i=0;i<3;i++){cam.transform.position=pos[i];cam.transform.LookAt(aim[i]);cam.Render();cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,850),0,0);tex.Apply();File.WriteAllBytes(Reports+"N5_"+state+"_"+names[i]+".png",tex.EncodeToPNG());}
  }finally{ShaderUtil.allowAsyncCompilation=async;RenderTexture.active=previous;cam.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(g);}
 }
 public static void SurveyWater()
 {
  var log=new StringBuilder();var mf=GameObject.Find("RiverSurface").GetComponent<MeshFilter>();var v=mf.sharedMesh.vertices;var t=mf.sharedMesh.triangles;
  foreach(float x in new[]{167.1f,169f,173.15f})foreach(float z in new[]{302.2f,307.6f,312.95f})
  {float y=float.NaN;for(int i=0;i<t.Length;i+=3){var a=mf.transform.TransformPoint(v[t[i]]);var b=mf.transform.TransformPoint(v[t[i+1]]);var c=mf.transform.TransformPoint(v[t[i+2]]);float d=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);if(Mathf.Abs(d)<.00001f)continue;float u=((b.z-c.z)*(x-c.x)+(c.x-b.x)*(z-c.z))/d;float w=((c.z-a.z)*(x-c.x)+(a.x-c.x)*(z-c.z))/d;if(u>=0&&w>=0&&u+w<=1){y=u*a.y+w*b.y+(1-u-w)*c.y;break;}}log.AppendLine("x="+x+" z="+z+" water="+y+" bed="+TempleBridgeN2.Bed(x,z));}
  File.WriteAllText(Reports+"N5_water_measurements.txt",log.ToString());Debug.Log(log);
 }
 public static void Verify()
 {
  var g=GameObject.Find("REPAIR_F/Jetty_Temple_N5");if(!g)throw new Exception("N5 missing: expected failure before Build");root=g.transform;Physics.SyncTransforms();var log=new StringBuilder();int walks=0;
  foreach(float x in new[]{167.9f,169f,170.1f})for(int reverse=0;reverse<2;reverse++)
  {
   float start=reverse==0?324:302,end=reverse==0?302:324,dir=reverse==0?-1:1;var probe=new GameObject("N5_CC_Probe");
   try{probe.transform.position=new Vector3(x,reverse==0?TempleBridgeN2.Bed(x,start)+.06f:55.36f,start);var cc=probe.AddComponent<CharacterController>();cc.radius=.3f;cc.height=1.8f;cc.center=Vector3.up*.9f;cc.stepOffset=.35f;cc.slopeLimit=55;cc.skinWidth=.03f;cc.minMoveDistance=0;
    int stalled=0;float drop=0;for(int i=0;i<630;i++){var prev=probe.transform.position;cc.Move(new Vector3(0,-.025f,dir*.035f));if(Mathf.Abs(probe.transform.position.z-prev.z)<.005f)stalled++;drop=Mathf.Max(drop,prev.y-probe.transform.position.y);}
    bool ok=dir*(probe.transform.position.z-end)>-.15f&&stalled<5&&drop<.36f&&Mathf.Abs(probe.transform.position.y-(reverse==0?55.3f:TempleBridgeN2.Bed(x,probe.transform.position.z)))<.15f;if(ok)walks++;log.AppendLine("Walk x="+x+" reverse="+reverse+" "+(ok?"PASS":"FAIL")+" end="+probe.transform.position+" stalls="+stalled+" maxDrop="+drop);
   }finally{UnityEngine.Object.DestroyImmediate(probe);}
  }
  int supported=0,total=0,tris=0;foreach(var mf in root.GetComponentsInChildren<MeshFilter>())tris+=mf.sharedMesh.triangles.Length/3;
  foreach(var tr in root.GetComponentsInChildren<Transform>())if(tr.name=="Bedded_Foundation")foreach(float x in new[]{-.5f,.5f})foreach(float z in new[]{-.5f,.5f}){total++;var p=tr.TransformPoint(new Vector3(x,-.5f,z));float bed=TempleBridgeN2.Bed(p.x,p.z);if(p.y<=bed+.005f)supported++;else log.AppendLine("FLOATING support "+p+" bed="+bed);}
  int clear=0,samples=0;for(float z=301.7f;z<313.6f;z+=.25f){samples++;float surface=55.3f;foreach(var hit in Physics.RaycastAll(new Vector3(169,55.7f,z),Vector3.down,.5f))surface=Mathf.Max(surface,hit.point.y);if(Physics.OverlapBox(new Vector3(169,surface+1.27f,z),new Vector3(1.49f,1.24f,.1f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore).Length==0)clear++;}
  var original=root.parent.Find("Jetty_V3_Crafted_F").GetComponentInChildren<BoxCollider>(true);var deck=root.Find("Main_Deck").GetComponent<BoxCollider>();float error=0;foreach(int s in new[]{-1,1})error=Mathf.Max(error,Vector3.Distance(original.transform.TransformPoint(original.center+new Vector3(0,original.size.y/2,s*original.size.z/2)),deck.transform.TransformPoint(new Vector3(0,.5f,s*.5f))));
  log.AppendLine("Walks="+walks+"/6 support="+supported+"/"+total+" clear3m="+clear+"/"+samples+" triangles="+tris+" endpoints="+error+" sceneDirty="+g.scene.isDirty);
  bool okAll=walks==6&&supported==total&&clear==samples&&tris<25000&&error<.001f&&!root.parent.Find("Jetty_V3_Crafted_F").gameObject.activeSelf;
  log.AppendLine("OVERALL "+(okAll?"PASS":"FAIL"));File.WriteAllText(Reports+"N5_verification.txt",log.ToString());Debug.Log(log);
 }
}
#endif
