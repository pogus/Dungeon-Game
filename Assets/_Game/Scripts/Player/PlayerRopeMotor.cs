using UnityEngine;

/// <summary>Called by the owning player's existing fixed-step simulation, before normal gravity.</summary>
public sealed class PlayerRopeMotor : MonoBehaviour
{
    CharacterController capsule;Animator animator;ClimbableRope rope;float cooldown,grabGrace;
    public bool IsActive=>rope;
    public bool IsUsing(TempleUpperAccess access)=>rope&&rope.access==access;
    static readonly int Climbing=Animator.StringToHash("IsRopeClimbing"),Speed=Animator.StringToHash("RopeSpeed");
    public void Initialize(CharacterController c,Animator a){capsule=c;animator=a;}
    public void Release(){rope=null;cooldown=.65f;if(animator){animator.SetBool(Climbing,false);animator.SetFloat(Speed,0);}}
    public bool Tick(Vector2 input,Vector3 desiredDirection,float fallingSpeed,bool jump,ref Vector3 launch)
    {
        cooldown=Mathf.Max(0,cooldown-Time.fixedDeltaTime);
        if(rope&&!rope.Available){Release();return false;}
        if(!rope&&cooldown<=0)
        {
            foreach(var candidate in ClimbableRope.Active)
            {
                if(!candidate.Available)continue;var p=candidate.Local(transform.position);
                var delta=candidate.Point(p.y)-transform.position;delta.y=0;
                bool approaching=desiredDirection.sqrMagnitude>.01f&&Vector3.Dot(desiredDirection.normalized,delta.normalized)>.3f;
                if(delta.magnitude>.85f||p.y<candidate.bottom.y-.3f||p.y>candidate.top.y+.8f||(!approaching&&fallingSpeed>-.5f))continue;
                rope=candidate;grabGrace=.2f;break;
            }
        }
        if(!rope)return false;
        if(jump){var away=-rope.transform.forward;Release();launch=away*3.5f+Vector3.up*5.5f;return true;}
        float y=rope.Local(transform.position).y;
        grabGrace=Mathf.Max(0,grabGrace-Time.fixedDeltaTime);
        float axis=grabGrace>0?0:Mathf.Abs(input.y)>.1f?input.y:0;
        float next=Mathf.Clamp(y+axis*2.5f*Time.fixedDeltaTime,rope.bottom.y,rope.top.y);
        Vector3 target=rope.Grip(next);
        capsule.Move(target-transform.position);
        transform.rotation=Quaternion.LookRotation(rope.transform.forward,Vector3.up);
        if(animator){animator.SetBool(Climbing,true);animator.SetFloat(Speed,axis);}
        bool exitTop=axis>0&&next>=rope.top.y-.01f,exitBottom=axis<0&&next<=rope.bottom.y+.15f;
        if(exitTop||exitBottom)
        {
            Vector3 landing=rope.transform.TransformPoint(exitTop?rope.upperLanding:rope.lowerLanding);
            capsule.Move(landing-transform.position);Release();
        }
        return true;
    }
}
