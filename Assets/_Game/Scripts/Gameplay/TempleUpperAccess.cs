using UnityEngine;

/// <summary>A local interactable access stone; only unlocked after the awakening finishes.</summary>
[ExecuteAlways]
public sealed class TempleUpperAccess : MonoBehaviour,IInteractable
{
    public TempleAwakeningP6 controller;
    public Transform stone, interactionPoint, rope;
    public Vector3 closedPosition, openOffset=new Vector3(12f,-.8f,0f);
    public float travelSeconds=2.5f;
    [SerializeField] bool requestedOpen;
    [SerializeField,Range(0,1)] float openness;
    public bool Unlocked=>controller&&controller.T>=.9999f;
    public bool IsOpen=>Unlocked&&openness>.97f;
    public float OpenAmount=>openness;
    public string Prompt=>requestedOpen?"E - Close temple access":"E - Open temple access";
    public Vector3 InteractPoint=>interactionPoint?interactionPoint.position:transform.position;
    public float InteractRange=>Unlocked?3f:-1f;
    void OnEnable(){DoorInteractor.Register(this);Evaluate();}
    void OnDisable(){DoorInteractor.Unregister(this);}
    public void Interact()
    {
        if(!Unlocked)return;
        var session=LevelSession.Instance;
        if(session&&session.IsNetworked)session.RequestHatch(this);else SetOpen(!requestedOpen);
    }
        public void SetOpen(bool value)
    {
        if(!value)foreach(var motor in FindObjectsByType<PlayerRopeMotor>())if(motor.IsUsing(this))return;
        requestedOpen=Unlocked&&value;
    }
    public void Advance(float dt)
    {
        if(!Unlocked){Evaluate();return;}
        openness=Mathf.MoveTowards(openness,requestedOpen?1f:0f,Mathf.Max(0,dt)/Mathf.Max(.2f,travelSeconds));Evaluate();
    }
    public void Evaluate()
    {
        if(!Unlocked){requestedOpen=false;openness=0f;}
        float e=openness*openness*(3f-2f*openness);
        if(stone)stone.localPosition=closedPosition+openOffset*e;
        // V6: the rope only exists while the hatch is (partly) open, so it never hangs in the hall under a closed hatch
        bool showRope=Unlocked&&openness>.01f;
        if(rope&&rope.gameObject.activeSelf!=showRope)rope.gameObject.SetActive(showRope);
    }
    void Update()
    {
        if(!Application.isPlaying)return;
        var session=LevelSession.Instance;
        if(session&&session.IsNetworked)requestedOpen=Unlocked&&session.HatchOpen(this);
        Advance(Time.deltaTime);
    }
}
