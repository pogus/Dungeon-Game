using UnityEngine;

/// <summary>The same hatch latch can be reached from the foot of the rope.</summary>
public sealed class TempleLowerAccess : MonoBehaviour,IInteractable
{
    public TempleUpperAccess access;
    public string Prompt=>access?access.Prompt:"";
    public Vector3 InteractPoint=>transform.position;
    public float InteractRange=>access?access.InteractRange:-1;
    public void Interact(){if(access)access.Interact();}
    void OnEnable(){DoorInteractor.Register(this);}
    void OnDisable(){DoorInteractor.Unregister(this);}
}
