using UnityEngine;

namespace DodgeballPrototype
{
    [DefaultExecutionOrder(100)]
    public sealed class P90AvatarAnimator : MonoBehaviour
    {
        public Transform Grip {get;private set;}
        public Animator Animator {get;private set;}
        public float PelvisYaw {get;private set;}
        public float UpperTwist {get;private set;}
        public bool IsRolling {get;private set;}
        Transform spine,chest;Vector3 previous;
        bool initialized,turning,hasPunchState;string baseState="",upperState="";
        int lastThrow,lastDash,lastCatch,lastCatchSuccess,lastFeint,lastPunch;
        float aimYaw,aimPitch,upperWeight,rollYaw,rollElapsed,throwElapsed=10,catchElapsed=10,punchElapsed=10;
        const float CatchMotionSeconds=.57f;
        float daze;
        void Awake()
        {
            Animator=GetComponent<Animator>();Animator.applyRootMotion=false;Animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            hasPunchState=Animator.runtimeAnimatorController!=null&&Animator.HasState(1,Animator.StringToHash("Punch"));
            foreach(var bone in GetComponentsInChildren<Transform>())
            {if(bone.name=="BallGrip")Grip=bone;if(bone.name=="Spine")spine=bone;if(bone.name=="Chest")chest=bone;}
        }
        public void Present(PlayerState player,BallState ball,Vector3 position,Quaternion facing,float dt,Color team)
        {
            aimYaw=facing.eulerAngles.y;
            Vector3 velocity=initialized&&dt>.001f?(position-previous)/dt:Vector3.zero;
            previous=position;velocity.y=0;velocity=Vector3.ClampMagnitude(velocity,GameSimulation.DodgeSpeed);
            float speed=velocity.magnitude;
            if(!initialized)
            {
                PelvisYaw=aimYaw;lastThrow=player.throwCount;lastFeint=player.feintCount;
                lastCatch=player.catchCount;lastCatchSuccess=player.catchSuccessCount;lastDash=player.dashCount-1;lastPunch=player.punchCount;
                throwElapsed=player.throwLeft>0||player.fakeLeft>0?GameSimulation.ThrowSeconds-Mathf.Max(player.throwLeft,player.fakeLeft):10;
                catchElapsed=player.catchLeft>0?GameSimulation.CatchSeconds-player.catchLeft:10;
                initialized=true;
            }
            rollElapsed+=dt;throwElapsed+=dt;catchElapsed+=dt;punchElapsed+=dt;
            if(player.dashLeft>0&&lastDash!=player.dashCount)
            {
                Vector3 dash=ArenaView.ToUnity(player.dashDirection);if(dash.sqrMagnitude<.1f)dash=facing*Vector3.forward;
                rollYaw=Mathf.Atan2(dash.x,dash.z)*Mathf.Rad2Deg;
                rollElapsed=GameSimulation.DodgeSeconds-player.dashLeft;lastDash=player.dashCount;
            }
            IsRolling=rollElapsed<GameSimulation.DodgeSeconds&&player.dashLeft>0;
            if(IsRolling)
            {
                PelvisYaw=rollYaw;UpperTwist=0;turning=false;
                Animator.SetFloat("RollTime",Mathf.Clamp01(rollElapsed/GameSimulation.DodgeSeconds));
                if(baseState!="Roll"){Animator.CrossFadeInFixedTime("Roll",.025f,0);baseState="Roll";}
            }
            else
            {
                bool backwards=false;float heading=0;
                if(speed>.25f)
                {
                    float movementYaw=Mathf.Atan2(velocity.x,velocity.z)*Mathf.Rad2Deg;
                    float relative=Mathf.DeltaAngle(aimYaw,movementYaw);
                    backwards=Mathf.Abs(relative)>105;
                    // 0 = straight ahead (Sprint), 1 = full strafe (Run), 2 = backpedal.
                    heading=backwards?2:Mathf.Clamp01((Mathf.Abs(relative)-15)/55);
                    if(backwards)relative=Mathf.DeltaAngle(0,relative-Mathf.Sign(relative)*180);
                    PelvisYaw=Mathf.MoveTowardsAngle(PelvisYaw,aimYaw+Mathf.Clamp(relative*.8f,-70,70),480*dt);turning=false;
                }
                else
                {
                    if(Mathf.Abs(Mathf.DeltaAngle(PelvisYaw,aimYaw))>55)turning=true;
                    if(turning){PelvisYaw=Mathf.MoveTowardsAngle(PelvisYaw,aimYaw,250*dt);if(Mathf.Abs(Mathf.DeltaAngle(PelvisYaw,aimYaw))<3)turning=false;}
                }
                Animator.SetFloat("Speed",player.grounded?Mathf.Clamp01(speed/2.5f):.1f,.06f,dt);
                Animator.SetFloat("Backwards",heading,.1f,dt);
                Animator.SetFloat("CycleSpeed",Mathf.Lerp(1,1.4f,Mathf.Clamp01(speed/8)));
                if(baseState!="Locomotion"){Animator.CrossFadeInFixedTime("Locomotion",.055f,0);baseState="Locomotion";}
                UpperTwist=Mathf.Clamp(Mathf.DeltaAngle(PelvisYaw,aimYaw),-80,80);
            }
            // Clinging to a wall: back against it, upper body still follows the aim.
            if(player.clingLeft>0)
            {
                Vector3 n=ArenaView.ToUnity(player.wallNormal);
                if(n.sqrMagnitude>.1f)PelvisYaw=Mathf.MoveTowardsAngle(PelvisYaw,Mathf.Atan2(n.x,n.z)*Mathf.Rad2Deg,900*dt);
                UpperTwist=Mathf.Clamp(Mathf.DeltaAngle(PelvisYaw,aimYaw),-80,80);
            }
            transform.rotation=Quaternion.Euler(0,PelvisYaw,0);
            bool holding=ball.mode=="held"&&ball.owner==player.id;
            bool newThrow=lastThrow!=player.throwCount||lastFeint!=player.feintCount;
            if(newThrow)throwElapsed=Mathf.Max(0,GameSimulation.ThrowSeconds-Mathf.Max(player.throwLeft,player.fakeLeft));
            if(lastCatch!=player.catchCount)catchElapsed=Mathf.Max(0,GameSimulation.CatchSeconds-player.catchLeft);
            if(lastCatchSuccess!=player.catchSuccessCount)catchElapsed=CatchMotionSeconds*.50f;
            bool newPunch=lastPunch!=player.punchCount;
            if(newPunch)punchElapsed=Mathf.Max(0,GameSimulation.PunchSeconds-player.punchLeft);
            lastThrow=player.throwCount;lastFeint=player.feintCount;lastCatch=player.catchCount;lastCatchSuccess=player.catchSuccessCount;lastPunch=player.punchCount;
            bool punching=punchElapsed<GameSimulation.PunchSeconds;
            bool releasing=throwElapsed<GameSimulation.ThrowSeconds,catching=catchElapsed<CatchMotionSeconds;
            // Feint deliberately uses the exact throw clip and timing; only the server retains the ball.
            // Punch has its own Blender clip (add_p90_punch.py). Until the Unity import menu adds the state, reuse Throw.
            string punchState=hasPunchState?"Punch":"Throw";
            string upper=punching?punchState:releasing?"Throw":catching?"Catch":holding?(player.charging?"Charge":"Hold"):"Empty";
            float phase=punching?(hasPunchState?punchElapsed/GameSimulation.PunchSeconds:.25f+.5f*punchElapsed/GameSimulation.PunchSeconds):releasing?throwElapsed/GameSimulation.ThrowSeconds:catching?catchElapsed/CatchMotionSeconds:player.charge;
            Animator.SetFloat("UpperTime",Mathf.Clamp01(phase));
            if(upper!=upperState||newThrow||newPunch)
            {Animator.CrossFadeInFixedTime(upper,releasing?.025f:.07f,1);upperState=upper;}
            upperWeight=IsRolling?0:Mathf.MoveTowards(upperWeight,upper=="Empty"?0:1,dt*18);
            Animator.SetLayerWeight(1,upperWeight);
            // During a roll, only the arms reach out. Hips, spine and head retain the full somersault.
            Animator.SetFloat("CatchTime",Mathf.Clamp01(catchElapsed/CatchMotionSeconds));
            Animator.SetLayerWeight(2,Mathf.MoveTowards(Animator.GetLayerWeight(2),IsRolling&&catching?1:0,dt*22));
            daze=Mathf.MoveTowards(daze,player.dazeLeft>0?1:0,dt*(player.dazeLeft>0?10:3));
            aimPitch=Mathf.Lerp(aimPitch,player.pitch*(holding||releasing?.75f:.25f),1-Mathf.Exp(-14*dt));
        }
        public void ApplyAimPose()
        {
            if(IsRolling)return;
            if(spine)spine.rotation=Quaternion.AngleAxis(UpperTwist*.45f,Vector3.up)*spine.rotation;
            if(chest)chest.rotation=Quaternion.AngleAxis(UpperTwist*.55f,Vector3.up)*chest.rotation;
            if(spine)spine.rotation=Quaternion.AngleAxis(aimPitch,Quaternion.Euler(0,aimYaw,0)*Vector3.right)*spine.rotation;
            // Dazed: the upper body sways in a slow circle and slumps forward a little.
            if(daze>.001f&&spine&&chest)
            {
                float t=Time.time*7;
                spine.rotation=Quaternion.AngleAxis(Mathf.Sin(t)*13*daze,transform.forward)*Quaternion.AngleAxis((8+Mathf.Cos(t)*6)*daze,transform.right)*spine.rotation;
                chest.rotation=Quaternion.AngleAxis(Mathf.Sin(t-.8f)*9*daze,transform.forward)*chest.rotation;
            }
        }
        // Punch: the torso twists the punching shoulder forward and lunges, so the hit reads from far away.
        // Catch: the chest pulls back a little as the hands come up.
        void ApplyActionPose()
        {
            if(IsRolling||!spine||!chest)return;
            float punch=punchElapsed<GameSimulation.PunchSeconds?Mathf.Sin(punchElapsed/GameSimulation.PunchSeconds*Mathf.PI):0;
            if(punch>.001f)
            {
                spine.rotation=Quaternion.AngleAxis(-26*punch,Vector3.up)*Quaternion.AngleAxis(16*punch,transform.right)*spine.rotation;
                chest.rotation=Quaternion.AngleAxis(-20*punch,Vector3.up)*chest.rotation;
            }
            float c=catchElapsed<CatchMotionSeconds?Mathf.Sin(catchElapsed/CatchMotionSeconds*Mathf.PI):0;
            if(c>.001f)chest.rotation=Quaternion.AngleAxis(-10*c,transform.right)*chest.rotation;
        }
        void LateUpdate(){ApplyAimPose();ApplyActionPose();}
    }
}
