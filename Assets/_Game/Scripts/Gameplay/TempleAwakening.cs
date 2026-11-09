using UnityEngine;

/// <summary>Removable local experiment. Only awakened needs future network synchronisation.</summary>
[ExecuteAlways]
public sealed class TempleAwakening : MonoBehaviour
{
    public OrbAltar altar;
    public Renderer[] originals = new Renderer[0];
    public Light[] originalLights = new Light[0];
    public Transform visuals, door, portal;
    public Renderer[] runes = new Renderer[0];
    public Transform[] pillars = new Transform[0], floating = new Transform[0];
    public Light portalLight;
    public Renderer[] dormantGlyphs = new Renderer[0], conduit = new Renderer[0];
    public Renderer originalConduit;
    public ParticleSystem motes;
    public Renderer[] doorGlow = new Renderer[0];
    [SerializeField] private bool awakened;
    public bool Awakened => awakened;
    public float TimePosition => time;
    bool preview, captured;
    bool[] hidden, lightEnabled;
    bool[] glyphHidden;
    bool conduitHidden;
    ParticleSystem.Particle[] particles;
    Vector3[] floatScales;
    Renderer[] portalRenderers;
    float[] portalIntensities;
    float idle;
    Vector3[] pillarHomes, floatHomes;
    Vector3 portalHome;
    float time;
    double previous;
    MaterialPropertyBlock block;
    static readonly int Glow = Shader.PropertyToID("_RuneGlow");

    void OnEnable()
    {
        previous = Time.realtimeSinceStartupAsDouble;
        if (altar) { altar.OnAllFilled.AddListener(Awaken); altar.OnNoLongerFilled.AddListener(Sleep); }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update += EditorTick;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += PreviewReset;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaving += BeforeSave;
        UnityEditor.EditorApplication.playModeStateChanged += PlayChanged;
#endif
        if (Application.isPlaying) { Begin(); awakened = altar && altar.AllFilled; Apply(); }
        else if (visuals) visuals.gameObject.SetActive(false);
    }
    void OnDisable()
    {
        if (altar) { altar.OnAllFilled.RemoveListener(Awaken); altar.OnNoLongerFilled.RemoveListener(Sleep); }
        PreviewReset();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= EditorTick;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= PreviewReset;
        UnityEditor.SceneManagement.EditorSceneManager.sceneSaving -= BeforeSave;
        UnityEditor.EditorApplication.playModeStateChanged -= PlayChanged;
#endif
    }
#if UNITY_EDITOR
    void BeforeSave(UnityEngine.SceneManagement.Scene scene, string path) { if (!Application.isPlaying) PreviewReset(); }
    void PlayChanged(UnityEditor.PlayModeStateChange state) { if (state == UnityEditor.PlayModeStateChange.ExitingEditMode || state == UnityEditor.PlayModeStateChange.ExitingPlayMode) PreviewReset(); }
    void EditorTick() { if (!Application.isPlaying && preview) Tick(); }
#endif
    void Update() { if (Application.isPlaying) Tick(); }
    public void Awaken() { if (!Application.isPlaying && !preview) return; awakened = true; }
    public void Sleep() { if (!Application.isPlaying && !preview) return; awakened = false; }
    void Begin()
    {
        if (captured) return;
        hidden = new bool[originals.Length]; lightEnabled = new bool[originalLights.Length];
        glyphHidden=new bool[dormantGlyphs.Length];
        for(int i=0;i<dormantGlyphs.Length;i++) if(dormantGlyphs[i])glyphHidden[i]=dormantGlyphs[i].forceRenderingOff;
        if(originalConduit)conduitHidden=originalConduit.forceRenderingOff;
        for (int i=0;i<originals.Length;i++) if(originals[i]) hidden[i]=originals[i].forceRenderingOff;
        for (int i=0;i<originalLights.Length;i++) if(originalLights[i]) lightEnabled[i]=originalLights[i].enabled;
        pillarHomes = new Vector3[pillars.Length]; floatHomes = new Vector3[floating.Length];
        floatScales=new Vector3[floating.Length]; particles=new ParticleSystem.Particle[128];
        for(int i=0;i<pillars.Length;i++) pillarHomes[i]=pillars[i].localPosition;
        for(int i=0;i<floating.Length;i++) { floatHomes[i]=floating[i].localPosition; floatScales[i]=floating[i].localScale; }
        if(portal) portalHome=portal.localPosition;
        portalRenderers=portal?portal.GetComponentsInChildren<Renderer>(true):new Renderer[0];
        portalIntensities=new float[portalRenderers.Length];
        for(int i=0;i<portalRenderers.Length;i++) if(portalRenderers[i].sharedMaterial.HasProperty("_Intensity"))portalIntensities[i]=portalRenderers[i].sharedMaterial.GetFloat("_Intensity");
        block = new MaterialPropertyBlock(); captured=true;
        if(visuals) visuals.gameObject.SetActive(true);
        previous=Time.realtimeSinceStartupAsDouble;
    }
    [ContextMenu("Preview dormant")]
    public void PreviewDormant() { PreviewReset(); Begin(); preview=true; awakened=false; time=0; Apply(); }
    [ContextMenu("Preview awaken")]
    public void PreviewAwaken() { if(!preview) PreviewDormant(); awakened=true; }
    [ContextMenu("Preview reverse")]
    public void PreviewReverse() { awakened=false; }
    [ContextMenu("Preview reset")]
    public void PreviewReset()
    {
        preview=false;
        if(captured)
        {
            RestoreOriginals();
            for(int i=0;i<pillars.Length;i++) if(pillars[i]) pillars[i].localPosition=pillarHomes[i];
            for(int i=0;i<floating.Length;i++) if(floating[i]) { floating[i].localPosition=floatHomes[i]; floating[i].localScale=floatScales[i]; }
            for(int i=0;i<dormantGlyphs.Length;i++) if(dormantGlyphs[i])dormantGlyphs[i].forceRenderingOff=glyphHidden[i];
            if(originalConduit)originalConduit.forceRenderingOff=conduitHidden;
            if(portal) { portal.localPosition=portalHome; portal.localScale=Vector3.one; }
        }
        captured=false; time=0; idle=0; awakened=false;
        if(visuals) visuals.gameObject.SetActive(false);
    }
    void RestoreOriginals()
    {
        for(int i=0;i<originals.Length;i++) if(originals[i]) originals[i].forceRenderingOff=hidden[i];
        for(int i=0;i<originalLights.Length;i++) if(originalLights[i]) originalLights[i].enabled=lightEnabled[i];
    }
    // Absolute timeline sampling is also used for deterministic editor captures.
    public void Sample(float seconds) { if(!captured) { Begin(); preview=true; } time=Mathf.Clamp(seconds,0,14); idle=0; Apply(); }
    void Tick()
    {
        if(!captured) Begin();
        double now=Time.realtimeSinceStartupAsDouble;
        float dt=Mathf.Min(.1f,(float)(now-previous)); previous=now;
        time=Mathf.MoveTowards(time,awakened?14:0,dt); if(time>=14)idle+=dt; else idle=Mathf.MoveTowards(idle,0,dt); Apply();
#if UNITY_EDITOR
        if(!Application.isPlaying) UnityEditor.SceneView.RepaintAll();
#endif
    }
    static float Ease(float t,float start,float duration) { return Mathf.SmoothStep(0,1,Mathf.Clamp01((t-start)/duration)); }
    void Apply()
    {
        bool complete=time>=14;
        for(int i=0;i<dormantGlyphs.Length;i++) if(dormantGlyphs[i])dormantGlyphs[i].forceRenderingOff=true;
        if(originalConduit)originalConduit.forceRenderingOff=true;
        if(complete) RestoreOriginals();
        else {
            for(int i=0;i<originals.Length;i++) if(originals[i]) originals[i].forceRenderingOff=true;
            for(int i=0;i<originalLights.Length;i++) if(originalLights[i]) originalLights[i].enabled=false;
        }
        float opening=Ease(time,9,5);
        if(door) { door.localScale=Vector3.one*(1-Ease(time,9,4)); door.gameObject.SetActive(time<13); }
        if(portal) {
            portal.gameObject.SetActive(!complete && opening>0);
            portal.localPosition=Vector3.Lerp(new Vector3(portalHome.x,1.35f,portalHome.z),portalHome,opening);
            portal.localScale=Vector3.one*opening;
            portal.localRotation=Quaternion.Euler(0,0,Mathf.Sin(opening*Mathf.PI)*18);
        }
        if(portalLight) { portalLight.enabled=!complete; portalLight.intensity=3.2f*opening; }
        for(int i=0;i<portalRenderers.Length;i++) if(portalIntensities[i]>0) { portalRenderers[i].GetPropertyBlock(block); block.SetFloat("_Intensity",portalIntensities[i]*opening); portalRenderers[i].SetPropertyBlock(block); }
        for(int i=0;i<doorGlow.Length;i++) { doorGlow[i].GetPropertyBlock(block); block.SetFloat(Glow,Ease(time,7,2)); doorGlow[i].SetPropertyBlock(block); }
        for(int i=0;i<runes.Length;i++) if(runes[i]) {
            float start=2.5f+Mathf.Clamp01((runes[i].bounds.center.y-65)/35)*3;
            runes[i].GetPropertyBlock(block); block.SetFloat(Glow,Ease(time,start,2.5f)*(1-.04f*(1-Mathf.Cos(idle*.4f)))); runes[i].SetPropertyBlock(block);
        }
        for(int i=0;i<conduit.Length;i++) if(conduit[i]) { conduit[i].GetPropertyBlock(block); block.SetFloat(Glow,Ease(time,1+i*1.5f/Mathf.Max(1,conduit.Length-1),1.5f)); conduit[i].SetPropertyBlock(block); }
        for(int i=0;i<pillars.Length;i++) if(pillars[i]) pillars[i].localPosition=pillarHomes[i]-Vector3.up*(6*(1-Ease(time,5+i*.25f,4)));
        for(int i=0;i<floating.Length;i++) if(floating[i]) {
            float lift=Ease(time,7,4);
            floating[i].localScale=floatScales[i]*lift;
            floating[i].localPosition=floatHomes[i]+Vector3.up*(lift*3)+new Vector3(Mathf.Sin((time+idle)*.3f+i),Mathf.Sin((time+idle)*.5f+i)*.25f,Mathf.Cos((time+idle)*.3f+i)) * lift;
        }
        if(motes) {
            float dust=Ease(time,5,2)*(1-Ease(time,10,3)), magic=Ease(time,9,4);
            for(int i=0;i<particles.Length;i++) {
                float angle=i*2.399963f; bool isDust=i<64;
                particles[i].position=isDust?new Vector3((i%2==0?-9:9)+Mathf.Cos(angle)*1.3f,.3f+(i%13)*.12f,-4.5f+Mathf.Sin(angle)*2):new Vector3(Mathf.Cos(angle+(time+idle)*.04f)*(2+i%3),3+i%17*.6f,Mathf.Sin(angle)*1.5f-1);
                particles[i].startSize=isDust?.18f:.11f; particles[i].startColor=isDust?new Color(.65f,.59f,.4f,.22f*dust):new Color(.35f,.9f,.8f,.4f*magic);
                particles[i].startLifetime=1000; particles[i].remainingLifetime=1000;
                if(i>=124) { particles[i].position=new Vector3((i-125.5f)*1.25f,7,-.8f); particles[i].startSize3D=new Vector3(.4f,8,1); particles[i].startColor=new Color(.3f,.85f,.8f,.075f*magic); }
            }
            motes.SetParticles(particles,particles.Length);
        }
    }
}
