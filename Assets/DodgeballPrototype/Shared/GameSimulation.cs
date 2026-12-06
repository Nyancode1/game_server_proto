using System;
using System.Collections.Generic;

namespace DodgeballPrototype
{
    // Runs only on the dedicated server. No Unity API, render frame, or client clock controls game rules.
    public sealed class GameSimulation
    {
        public const float TickSeconds = 1f / 60f, HoldSeconds = 5f;
        // Punch: left click without the ball knocks the ball out of the holder's hands.
        public const float PunchRange = 2.3f, PunchCosine = .5f, PunchSeconds = .3f, PunchCooldownSeconds = .9f, PunchStunSeconds = .45f;
        // Horizontal speed range of the ball knocked loose by a punch (random direction).
        public const float PunchPopMin = 2.5f, PunchPopMax = 4.5f;
        // Gravity field (Q): steals a ball held by a rival inside the radius, or pulls a loose ball, toward the spot the
        // caster stood on when casting. It drops there as a loose ball: stay put to grab it, or race the rival for it.
        public const float FieldRadius = 7f, FieldCooldownSeconds = 10f, PullSpeed = 24f;
        // Coyote time: the field is a punish for a rival who holds the ball too long close by. If they let go a
        // moment before Q lands (network delay, same instant), a ball thrown this recently still counts as held.
        public const float FieldCoyoteSeconds = .1f;
        // Getting hit dazes briefly: you can still move, but slower, and you cannot roll.
        public const float DazeSeconds = .7f, DazeSpeed = .5f;
        public const float DodgeSeconds = .4f, DodgeSpeed = 16f, DodgeCooldownSeconds = 1.3f, BallRespawnSeconds = 2f;
        // Catch cone: 65 degrees either side of the camera aim (was 45).
        public const float CatchSeconds = .28f, CatchCosine = .4226183f;
        // A roll that STARTS when a locked ball is this close to impact (in seconds) breaks the lock.
        // Rolling earlier does not help: the ball keeps tracking. So dodging is about timing, not mashing.
        public const float DodgeWindowSeconds = .3f;
        // Locked-ball tracking. AimRate*: how fast the aim point chases the target (early + late*progress^2).
        // LaunchPull: how long the ball keeps the thrower's look direction before bending (fraction of distance).
        // Lift: long throws rise mid-flight (0.07 m per metre, up to 1.6 m) so a ball chasing an early roll clears
        // 1.4 m half walls; it comes back down to chest height at the target, so full cover (2.4 m+) still blocks.
        // LaunchPull grows with charge (LaunchPullPower) and rally heat: a strong throw keeps its launch line longer and
        // then hooks hard into the target, so aiming off to the side gives a visibly sharper curve.
        public const float AimRateStart = 10, AimRateEnd = 35, LaunchPull = .5f, LaunchPullPower = .45f, LiftPerMetre = .07f, LiftMax = 1.6f;
        // Wall cling: a roll that is in the air when it hits a wall grabs the wall for up to WallClingSeconds.
        // Roll or jump again to launch off it along the camera direction (no roll cooldown). Two grabs per jump.
        public const float WallClingSeconds = .8f, WallDashSpeed = 19f;
        public const int MaxWallClings = 2;
        // Rally heat: levels at these rally counts. Each level adds speed and curve to the throw.
        public static readonly int[] HeatSteps = {3, 5, 7};
        public const float HeatSpeedPerLevel = .1f, HeatPullPerLevel = .08f;
        public const float CatchRecoverySeconds = .35f, CatchCooldownSeconds = .85f;
        public const float ThrowSeconds = .45f;
        public const float FreeBallGravity = 14f, FreeBallDrag = .55f;
        // Impact bounce: the ball keeps this much of its speed off a wall (or the floor) and off a player it hits.
        public const float WallBounce = .42f, PlayerBounce = .3f, FloorBounce = .38f, MinFloorBounceSpeed = 3.5f;
        // A body hit keeps this share of the ball's sideways (curve) motion, so a curve glances off in its own direction.
        public const float GlanceKeep = .55f;
        // Shockwave: a hit landed while the thrower is within ShockRange of the victim blasts everyone within
        // ShockRadius of the impact away. The victim flies at ShockPush, the thrower at ShockSelfPush.
        public const float ShockRange = 6f, ShockRadius = 5f, ShockPush = 15f, ShockSelfPush = 8f, ShockSeconds = .4f, ShockLift = 5f;
        public readonly WorldState State = new WorldState();
        readonly Dictionary<int, InputCommand> inputs = new Dictionary<int, InputCommand>();
        readonly Dictionary<int, float> lastInput = new Dictionary<int, float>();
        readonly Random random;
        public GameSimulation(int seed = 0) { random = seed == 0 ? new Random() : new Random(seed); SpawnBall(); }
        public PlayerState Player(int id) { return Array.Find(State.players, p => p.id == id); }
        public void AddPlayer(int id, string name)
        {
            if(Player(id)!=null || State.players.Length>=2) return;
            var list=new List<PlayerState>(State.players);
            list.Add(new PlayerState {id=id,name=CleanName(name),position=ArenaMap.Spawn(id),yaw=id==1?0:180});
            list.Sort((a,b)=>a.id.CompareTo(b.id)); State.players=list.ToArray();
            inputs[id]=new InputCommand(); lastInput[id]=State.time;
            Say(CleanName(name)+" JOINED");
            if(State.players.Length==2) ResetMatch();
        }
        public static string CleanName(string name)
        {
            if(string.IsNullOrWhiteSpace(name)) return "PLAYER";
            var text=new System.Text.StringBuilder();
            foreach(char c in name) if(char.IsLetterOrDigit(c)||c==' '||c=='_'||c=='-') text.Append(c);
            string result=text.ToString(); return result.Length>16?result.Substring(0,16):result.Length==0?"PLAYER":result;
        }
        public void RemovePlayer(int id)
        {
            State.players=Array.FindAll(State.players,p=>p.id!=id); inputs.Remove(id); lastInput.Remove(id);
            State.phase="waiting"; State.phaseLeft=0; State.roundTime=0;
            foreach(var p in State.players) {p.wins=0;p.hp=2;p.charging=false;p.charge=0;}
            SpawnBall(); Say("OPPONENT LEFT / WAITING FOR PLAYER");
        }
        public bool Submit(int id, InputCommand command)
        {
            PlayerState p=Player(id);
            if(p==null||command==null||command.sequence<=p.ack || !V3.Finite(command.moveX)||!V3.Finite(command.moveZ)||
                !V3.Finite(command.yaw)||!V3.Finite(command.pitch)||!V3.Finite(command.aspect)||
                !V3.Finite(command.cameraPosition.x)||!V3.Finite(command.cameraPosition.y)||!V3.Finite(command.cameraPosition.z)||
                double.IsNaN(command.clientTime)||double.IsInfinity(command.clientTime)) return false;
            command.moveX=V3.Clamp(command.moveX,-1,1); command.moveZ=V3.Clamp(command.moveZ,-1,1);
            command.pitch=V3.Clamp(command.pitch,-55,65); command.yaw%=360;
            command.aspect=V3.Clamp(command.aspect,.6f,3.6f);
            InputCommand old=inputs[id];
            command.jump|=old.jump;command.dash|=old.dash;command.catchBall|=old.catchBall;
            command.throwBall|=old.throwBall;command.fake|=old.fake;
            command.punch|=old.punch;command.skill|=old.skill;command.cancel|=old.cancel;
            inputs[id]=command;lastInput[id]=State.time;p.ack=command.sequence;p.echoedTime=command.clientTime;
            return true;
        }
        public void Step(float dt = TickSeconds)
        {
            State.tick++;State.time+=dt;
            if(State.players.Length<2) {State.phase="waiting";return;}
            if(State.phase!="playing")
            {
                State.phaseLeft-=dt;
                if(State.phaseLeft<=0)
                {
                    if(State.phase=="countdown") {State.phase="playing";Say("PLAY / FIND THE BALL");}
                    else if(State.phase=="roundOver") {State.round++;StartRound();}
                    else if(State.phase=="matchOver") ResetMatch();
                }
                foreach(var input in inputs.Values) ClearEdges(input);
                return;
            }
            State.roundTime+=dt;State.ball.bomb=State.roundTime>=60;
            foreach(PlayerState p in State.players)
            {
                InputCommand input=inputs[p.id];
                if(State.time-lastInput[p.id]>.5f)
                {input.moveX=0;input.moveZ=0;input.charge=false;ClearEdges(input);}
                TickPlayer(p,input,dt);ClearEdges(input);
            }
            if(State.phase=="playing") TickBall(dt);
        }
        static void ClearEdges(InputCommand i) {i.jump=i.dash=i.catchBall=i.throwBall=i.fake=i.punch=i.skill=i.cancel=false;}
        public static int HeatLevel(int rally) {int level=0;foreach(int step in HeatSteps)if(rally>=step)level++;return level;}
        public static float BallSpeed(BallState b) {return (14+14*b.power)*(1+HeatSpeedPerLevel*b.heat);}
        public static float DashSpeed(PlayerState p) {return p.wallDashing?WallDashSpeed:DodgeSpeed;}
        // One tick of walking/rolling, jumping and wall grabbing. Shared with client prediction.
        public static void Locomote(PlayerState p,V3 walk,float dt,bool jump)
        {
            if(p.knockLeft>0)
            {
                // Knockback replaces walking and rolling until it fades out.
                float fade=p.knockLeft/ShockSeconds;p.knockLeft=Math.Max(0,p.knockLeft-dt);
                ArenaMap.Move(p,p.knockVelocity*(fade*dt),dt,false);
                if(p.grounded)p.wallClings=0;
                return;
            }
            if(p.clingLeft>0)
            {
                p.clingLeft=Math.Max(0,p.clingLeft-dt);p.verticalSpeed=0;p.grounded=false;p.dashLeft=0;
                // Gravity acts for one tick and is then cancelled again: the player slides down the wall slowly.
                ArenaMap.Move(p,new V3(),dt,false);p.verticalSpeed=0;
                if(p.grounded){p.clingLeft=0;p.wallClings=0;}
                return;
            }
            bool rolling=p.dashLeft>0,airborne=!p.grounded;
            V3 displacement=walk;
            if(rolling)
            {
                displacement=p.dashDirection*DashSpeed(p)*Math.Min(dt,p.dashLeft);
                p.dashLeft=Math.Max(0,p.dashLeft-dt);if(p.dashLeft==0)p.wallDashing=false;
            }
            float beforeY=p.position.y;
            V3 push=ArenaMap.Move(p,displacement,dt,jump);
            if(p.grounded){p.wallClings=0;return;}
            float pushed=push.Length;
            if(rolling&&airborne&&pushed>.001f&&p.wallClings<MaxWallClings&&V3.Dot(p.dashDirection,push/pushed)<-.3f)
            {
                p.wallNormal=push/pushed;p.clingLeft=WallClingSeconds;p.wallClings++;
                p.dashLeft=0;p.wallDashing=false;p.verticalSpeed=0;p.position.y=Math.Max(p.position.y,beforeY);
            }
        }
        public static float MoveSpeed(float yaw,bool charging,V3 movement)
        {
            float forward=V3.Dot(V3.Forward(yaw),movement.Normalized);
            float speed=forward<0?7.2f+forward:7.2f+forward*.8f;
            return charging?Math.Min(speed,6.8f):speed;
        }
        void TickPlayer(PlayerState p,InputCommand input,float dt)
        {
            p.yaw=input.yaw;p.pitch=input.pitch;
            p.dashCooldown=Math.Max(0,p.dashCooldown-dt);p.catchCooldown=Math.Max(0,p.catchCooldown-dt);
            p.stunLeft=Math.Max(0,p.stunLeft-dt);p.fakeLeft=Math.Max(0,p.fakeLeft-dt);p.dazeLeft=Math.Max(0,p.dazeLeft-dt);
            p.throwLeft=Math.Max(0,p.throwLeft-dt);
            p.bonusLeft=Math.Max(0,p.bonusLeft-dt);p.invulnerableLeft=Math.Max(0,p.invulnerableLeft-dt);
            p.punchLeft=Math.Max(0,p.punchLeft-dt);p.punchCooldown=Math.Max(0,p.punchCooldown-dt);
            p.skillCooldown=Math.Max(0,p.skillCooldown-dt);
            if(p.catchLeft>0)
            {
                p.catchLeft=Math.Max(0,p.catchLeft-dt);
                if(p.catchLeft==0) {p.catchArmed=false;p.stunLeft=CatchRecoverySeconds;Say(p.name+" MISSED THE CATCH");}
            }
            V3 move=new V3(input.moveX,0,input.moveZ);if(move.Length>1) move=move.Normalized;
            bool canAct=p.stunLeft<=0&&p.hp>0;
            if(!canAct)p.clingLeft=0;   // a hit or a punch knocks the player off the wall
            bool wallLaunch=canAct&&p.clingLeft>0&&(input.dash||input.jump);
            if(wallLaunch)WallDash(p);
            else if(canAct && input.dash && p.dashCooldown<=0 && p.clingLeft<=0 && p.dazeLeft<=0)
            {
                p.dashDirection=move.Length>.1f?move.Normalized:V3.Forward(p.yaw);p.dashCount++;p.wallDashing=false;
                p.dashLeft=DodgeSeconds;p.dashCooldown=DodgeCooldownSeconds;
            }
            V3 walk=canAct?move*(MoveSpeed(p.yaw,p.charging,move)*(p.dazeLeft>0?DazeSpeed:1)*dt):new V3();
            Locomote(p,walk,dt,canAct&&input.jump&&!wallLaunch);
            if(!canAct) {p.charging=false;p.charge=0;return;}
            BallState b=State.ball;
            bool holding=b.mode=="held"&&b.owner==p.id;
            // Catch uses camera aim and its own timing window, including during a roll.
            if(input.catchBall&&!holding&&p.catchCooldown<=0)
            {
                p.catchLeft=CatchSeconds;p.catchCooldown=CatchCooldownSeconds;p.catchCount++;
                // Pressing E must be aimed at an existing incoming ball, not a blanket contact shield.
                p.catchArmed=CanCatch(p,b);
            }
            if(!holding)
            {
                p.charging=false;p.charge=0;
                if(input.punch&&p.punchCooldown<=0)Punch(p);
                if(input.skill&&p.skillCooldown<=0)CastField(p);
                return;
            }
            // Right click cancels a charge. The ball stays in hand and the release that follows throws nothing.
            if(input.cancel&&(p.charging||p.charge>0)&&!p.throwCancelled)
            {p.charging=false;p.charge=0;p.throwCancelled=true;p.cancelCount++;Say(p.name+" / THROW CANCELLED");}
            if(p.throwCancelled)
            {p.charging=false;p.charge=0;if(!input.charge)p.throwCancelled=false;return;}
            if(input.fake&&p.fakeLeft<=0)
            {p.fakeLeft=ThrowSeconds;p.feintCount++;Say(p.name+" / FEINT");return;}   // the charge survives a feint
            if(p.fakeLeft>0) return;
            if(input.charge) {p.charging=true;p.charge=V3.Clamp(p.charge+dt/1.1f,0,1);}
            if(input.throwBall)
            {
                V3 dir=V3.Forward(p.yaw,p.pitch);
                b.mode="flying";b.owner=0;b.thrower=p.id;b.target=FindTarget(p,input);
                b.position=p.position+new V3(0,1.35f,0)+dir*.75f;
                b.power=p.bonusLeft>0?1:p.charge;
                if(State.rallyThrower!=0&&State.rallyThrower!=p.id)State.rally++;
                State.rallyThrower=p.id;b.heat=HeatLevel(State.rally);
                b.velocity=dir*BallSpeed(b);
                b.flightTime=0;b.pickupDelay=.4f;p.charging=false;p.charge=0;p.bonusLeft=0;
                b.curveInitialized=false;b.curveProgress=0;
                p.throwCount++;p.throwLeft=ThrowSeconds;
                // A hand overlapping cover cannot spawn a projectile on its other side.
                V3 hand=p.position+new V3(0,1.35f,0);
                if(ArenaMap.HitWall(hand,b.position,ArenaMap.BallRadius,out float hit))
                {b.position=V3.Lerp(hand,b.position,Math.Max(0,hit-.06f));DropBall();}
                Say(p.name+(b.target!=0?" / LOCKED THROW":" / FREE THROW"));
            }
            else if(!input.charge) {p.charging=false;p.charge=0;}
        }
        // Launch off the wall the player is clinging to, along the camera direction (bounced off the wall if it points
        // into it). Looking up gives a higher hop. Counts as a roll for dodging, but uses no roll cooldown.
        void WallDash(PlayerState p)
        {
            V3 look=V3.Forward(p.yaw),n=p.wallNormal;float into=V3.Dot(look,n);
            if(into<0)look=look-n*(2*into);
            look=look+n*.35f;look.y=0;look=look.Normalized;
            p.dashDirection=look;p.dashLeft=DodgeSeconds;p.wallDashing=true;p.clingLeft=0;p.dashCount++;p.wallDashCount++;
            float up=-(float)Math.Sin(p.pitch*Math.PI/180);
            p.verticalSpeed=V3.Clamp(5+8*up,2,9);p.grounded=false;
            Say(p.name+" / WALL DASH");
        }
        static float Flat(V3 v){return (float)Math.Sqrt(v.x*v.x+v.z*v.z);}
        // Left click without the ball. Only a rival who HOLDS the ball is affected: they drop it and are briefly stunned.
        void Punch(PlayerState p)
        {
            p.punchLeft=PunchSeconds;p.punchCooldown=PunchCooldownSeconds;p.punchCount++;
            BallState b=State.ball;
            PlayerState victim=b.mode=="held"&&b.owner!=p.id?Player(b.owner):null;
            if(victim==null){Say(p.name+" / PUNCH");return;}
            V3 offset=victim.position-p.position;float vertical=Math.Abs(offset.y);offset.y=0;
            float distance=offset.Length;
            bool facing=distance<.001f||V3.Dot(V3.Forward(p.yaw),offset/distance)>=PunchCosine;
            bool clear=ArenaMap.Clear(p.position+new V3(0,1.2f,0),victim.position+new V3(0,1.2f,0));
            if(distance>PunchRange||vertical>1.2f||!facing||!clear){Say(p.name+" / PUNCH MISSED");return;}
            p.punchHitCount++;
            victim.stunLeft=Math.Max(victim.stunLeft,PunchStunSeconds);
            victim.charging=false;victim.charge=0;victim.fakeLeft=0;
            // The ball pops out in a random direction: nobody is guaranteed to get it back.
            double angle=random.NextDouble()*Math.PI*2;
            V3 popDirection=new V3((float)Math.Sin(angle),0,(float)Math.Cos(angle));
            float popSpeed=PunchPopMin+(float)random.NextDouble()*(PunchPopMax-PunchPopMin);
            b.mode="falling";b.owner=0;b.target=0;b.thrower=0;b.holdLeft=0;
            b.position=victim.position+new V3(0,1.3f,0);
            b.velocity=popDirection*popSpeed+new V3(0,3.5f,0);b.pickupDelay=.2f;b.lockout=victim.id;b.lockoutLeft=1f;
            Say(p.name+" / PUNCH! BALL KNOCKED LOOSE");
        }
        // Q. A rival holding the ball inside the radius loses it to the caster; a loose ball is pulled in.
        // The field ignores walls on purpose: it is the defender's answer to a player hiding behind cover.
        void CastField(PlayerState p)
        {
            p.skillCooldown=FieldCooldownSeconds;p.skillCount++;
            State.fieldId++;State.fieldOwner=p.id;State.fieldPosition=p.position;State.fieldTime=State.time;State.fieldStole=false;
            BallState b=State.ball;
            bool justThrown=b.mode=="flying"&&b.thrower!=0&&b.thrower!=p.id&&b.flightTime<=FieldCoyoteSeconds+.0001f;
            PlayerState holder=b.mode=="held"?Player(b.owner):justThrown?Player(b.thrower):null;
            bool inRange=holder!=null&&holder.id!=p.id?Flat(holder.position-p.position)<=FieldRadius&&Math.Abs(holder.position.y-p.position.y)<3:
                (b.mode=="ground"||b.mode=="falling")&&Flat(b.position-p.position)<=FieldRadius;
            if(!inRange){Say(p.name+" / GRAVITY FIELD");return;}
            if(holder!=null){holder.charging=false;holder.charge=0;holder.fakeLeft=0;State.fieldStole=true;}
            b.mode="pulled";b.owner=0;b.thrower=0;b.target=0;b.velocity=new V3();b.holdLeft=0;
            Say(p.name+(State.fieldStole?" / GRAVITY FIELD STOLE THE BALL":" / GRAVITY FIELD PULLED THE BALL"));
        }
        int FindTarget(PlayerState p,InputCommand input)
        {
            PlayerState target=Array.Find(State.players,x=>x.id!=p.id&&x.hp>0);
            if(target==null)return 0;
            V3 f=V3.Forward(p.yaw,p.pitch),right=V3.Forward(p.yaw+90),up=V3.Cross(f,right);
            V3 origin=input.cameraPosition;
            if((origin-(p.position+new V3(0,1.5f,0))).Length>6.5f)
                origin=p.position+new V3(0,1.5f,0)-f*4.2f+right*.65f;
            V3 aim=target.position+new V3(0,1.05f,0),delta=aim-origin;
            float depth=V3.Dot(delta,f),tan=(float)Math.Tan(40*Math.PI/180);
            if(depth<=0 || Math.Abs(V3.Dot(delta,right))>depth*tan*input.aspect || Math.Abs(V3.Dot(delta,up))>depth*tan) return 0;
            return ArenaMap.Clear(p.position+new V3(0,1.35f,0),aim)?target.id:0;
        }
        void TickBall(float dt)
        {
            BallState b=State.ball;b.pickupDelay=Math.Max(0,b.pickupDelay-dt);b.lockoutLeft=Math.Max(0,b.lockoutLeft-dt);
            if(b.mode=="respawning") {b.respawnLeft-=dt;if(b.respawnLeft<=0)SpawnBall();return;}
            if(b.mode=="pulled")
            {
                V3 spot=State.fieldPosition+new V3(0,1.25f,0),toSpot=spot-b.position;float left=toSpot.Length;
                if(left<=PullSpeed*dt+.05f){b.position=spot;DropBall(new V3());b.pickupDelay=.1f;return;}
                b.velocity=toSpot/left*PullSpeed;b.position=b.position+b.velocity*dt;return;
            }
            if(b.mode=="held")
            {
                PlayerState p=Player(b.owner);if(p==null){SpawnBall();return;}
                b.position=p.position+new V3(0,1.25f,0)+V3.Forward(p.yaw)*.7f;
                b.holdLeft-=dt;
                if(b.holdLeft<=0) ExplodeHeldBall(p);
                return;
            }
            if(b.mode=="ground")
            {
                // Alternate priority each tick when two players overlap a pickup simultaneously.
                for(int i=0;i<State.players.Length;i++)
                {
                    var p=State.players[(i+State.tick)%State.players.Length];
                    if(p.hp>0&&p.stunLeft<=0&&b.pickupDelay<=0&&!(p.id==b.lockout&&b.lockoutLeft>0)&&(b.position-(p.position+new V3(0,.65f,0))).Length<1.25f)
                    {GiveBall(p,false);break;}
                }
                return;
            }
            if(b.mode=="falling")
            {
                b.velocity.y-=20*dt;
                float drag=(float)Math.Exp(-1.5f*dt);b.velocity.x*=drag;b.velocity.z*=drag;
                V3 slide=new V3(b.velocity.x*dt,0,b.velocity.z*dt);
                if(slide.Length>.00001f)
                {
                    V3 lift=new V3(0,.03f,0);
                    if(ArenaMap.HitWall(b.position+lift,b.position+slide+lift,ArenaMap.BallRadius,out float side,out V3 sideNormal))
                    {
                        slide=slide*Math.Max(0,side-.02f);
                        // A fast loose ball glances off a wall once more; a slow one just stops against it.
                        V3 flat=new V3(b.velocity.x,0,b.velocity.z);sideNormal.y=0;
                        if(flat.Length>3&&sideNormal.Length>.5f){flat=Reflect(flat,sideNormal.Normalized)*WallBounce;b.velocity.x=flat.x;b.velocity.z=flat.z;Bounce(flat.Length);}
                        else b.velocity.x=b.velocity.z=0;
                    }
                }
                V3 next=b.position+slide+new V3(0,b.velocity.y*dt,0);
                float floor=ArenaMap.BallFloor(next.x,next.z,b.position.y,out bool restable,out ArenaBox top);
                if(next.y<=floor&&b.bounces<2&&-b.velocity.y>MinFloorBounceSpeed)
                {
                    // One small hop off the floor after an impact, then it settles.
                    next.y=floor;Bounce(-b.velocity.y);b.velocity.y=-b.velocity.y*FloorBounce;b.velocity.x*=.7f;b.velocity.z*=.7f;b.bounces=2;
                }
                else if(next.y<=floor)
                {
                    next.y=floor;
                    // A wall top is unreachable for players: roll the ball off instead of letting it rest there.
                    if(restable){b.mode="ground";b.velocity=new V3();b.pickupDelay=Math.Max(b.pickupDelay,.25f);}
                    else{RollOff(ref next,top);b.velocity=new V3(0,0,0);}
                }
                b.position=next;
                if(Math.Abs(next.x)>ArenaMap.HalfSize-.4f||Math.Abs(next.z)>ArenaMap.HalfSize-.4f||next.y < -3) SpawnBall();
                return;
            }
            if(b.mode!="flying")return;
            b.flightTime+=dt;
            PlayerState locked=Player(b.target);
            // A geometric curve preserves the launch tangent at every charge level.
            // Arc-length stepping changes speed, not the shape, and sweeps every segment against cover.
            V3 destination;
            if(locked!=null&&locked.hp>0&&b.curveProgress<1)
            {
                // Follow the target through a smoothed aim point: early in flight the curve reacts softly to
                // dodges, near the end it tightens so a lock still lands on a target that stands still.
                V3 real=locked.position+new V3(0,1,0);
                // Timed roll: estimate how far from impact the ball was when the roll began.
                float speed=BallSpeed(b),sinceRoll=DodgeSeconds-locked.dashLeft;
                if(b.curveInitialized&&locked.dashLeft>0&&(real-b.position).Length/speed+sinceRoll<=DodgeWindowSeconds)
                {
                    locked.dodgeCount++;b.target=0;Say(locked.name+" / DODGED!");
                    locked=null;
                }
            }
            if(locked!=null&&locked.hp>0&&b.curveProgress<1)
            {
                V3 real=locked.position+new V3(0,1,0);
                if(!b.curveInitialized)b.aim=real;
                else b.aim=V3.Lerp(b.aim,real,1-(float)Math.Exp(-(AimRateStart+AimRateEnd*b.curveProgress*b.curveProgress)*dt));
                destination=AdvanceCurve(b,b.aim,dt);
            }
            else
            {
                b.target=0;
                // Integrate linear drag and gravity analytically, keeping the swept segment for collisions.
                float decay=(float)Math.Exp(-FreeBallDrag*dt),travel=(1-decay)/FreeBallDrag;
                V3 terminal=new V3(0,-FreeBallGravity/FreeBallDrag,0),relative=b.velocity-terminal;
                destination=b.position+relative*travel+terminal*dt;
                b.velocity=relative*decay+terminal;
            }
            bool wall=ArenaMap.HitWall(b.position,destination,ArenaMap.BallRadius,out float wallTime,out V3 wallNormal);
            V3 incoming=destination-b.position;incoming=incoming.Length>.00001f?incoming.Normalized*Math.Max(b.velocity.Length,4):b.velocity;
            PlayerState hitPlayer=null;float contact=wall?wallTime:2;
            foreach(var p in State.players)
            {
                if(p.id==b.thrower||p.hp<=0||p.invulnerableLeft>0)continue;
                for(int h=0;h<3;h++)
                    if(SegmentSphere(b.position,destination,p.position+new V3(0,.42f+h*.48f,0),.42f+ArenaMap.BallRadius,out float hit)&&hit<contact)
                    {contact=hit;hitPlayer=p;}
            }
            if(hitPlayer!=null)
            {
                b.position=V3.Lerp(b.position,destination,contact);
                if(hitPlayer.catchLeft>0&&hitPlayer.catchArmed&&CanCatch(hitPlayer,b)) GiveBall(hitPlayer,true);
                else
                {
                    Damage(hitPlayer,"HIT");
                    PlayerState thrower=Player(b.thrower);
                    // Split the impact into "straight at the body" and "sideways along the curve". A curved ball keeps
                    // most of its sideways motion and glances off that way; a straight throw pops back a little.
                    V3 straight=b.curveInitialized?hitPlayer.position-b.curveStart:incoming;straight.y=0;
                    straight=straight.Length>.01f?straight.Normalized:new V3(0,0,1);
                    V3 flat=new V3(incoming.x,0,incoming.z);float along=V3.Dot(flat,straight);
                    V3 side=flat-straight*along;
                    DropBall(side*GlanceKeep-straight*(Math.Max(0,along)*PlayerBounce*.6f)+new V3(0,2.5f,0));
                    if(thrower!=null&&Flat(thrower.position-hitPlayer.position)<=ShockRange)Shockwave(b.position,flat,hitPlayer,thrower);
                }
            }
            else if(wall)
            {
                b.position=V3.Lerp(b.position,destination,Math.Max(0,wallTime-.035f));
                V3 rebound=Reflect(incoming,wallNormal)*WallBounce;
                DropBall(rebound+new V3(0,1f,0));
                if(wallNormal.y<.7f)Say("WALL BLOCK / BALL IS LOOSE");
            }
            else {b.position=destination;if(b.flightTime>5||b.position.y>18||Math.Abs(b.position.x)>ArenaMap.HalfSize+1||Math.Abs(b.position.z)>ArenaMap.HalfSize+1)DropBall();}
        }
        public static bool CanCatch(PlayerState player,BallState ball)
        {
            V3 offset=ball.position-(player.position+new V3(0,1.05f,0));
            return ball.mode=="flying"&&ball.thrower!=player.id&&offset.Length>.001f&&
                V3.Dot(V3.Forward(player.yaw,player.pitch),offset.Normalized)>=CatchCosine&&V3.Dot(ball.velocity,offset)<0;
        }
        static V3 CurvePoint(BallState ball,V3 target,float t)
        {
            V3 delta=target-ball.curveStart;float length=delta.Length,u=1-t;
            float pull=LaunchPull+LaunchPullPower*ball.power+HeatPullPerLevel*ball.heat;
            V3 control1=ball.curveStart+ball.curveForward*(length*pull);
            V3 control2=target-delta*.25f;
            float lift=Math.Min(LiftMax,LiftPerMetre*length)*4*t*u;
            return ball.curveStart*(u*u*u)+control1*(3*u*u*t)+control2*(3*u*t*t)+target*(t*t*t)+new V3(0,lift,0);
        }
        static V3 AdvanceCurve(BallState ball,V3 target,float dt)
        {
            if(!ball.curveInitialized)
            {ball.curveInitialized=true;ball.curveStart=ball.position;ball.curveForward=ball.velocity.Normalized;ball.curveProgress=0;}
            float speed=BallSpeed(ball),old=ball.curveProgress,remaining=Math.Max(.00001f,1-old);
            // Retarget continuously without jumping when the opponent moves between ticks.
            V3 correction=ball.position-CurvePoint(ball,target,old);
            V3 Sample(float t){return CurvePoint(ball,target,t)+correction*((1-t)/remaining);}
            float low=old,high=1,travel=speed*dt;
            for(int i=0;i<15;i++)
            {float mid=(low+high)*.5f;if((Sample(mid)-ball.position).Length<travel)low=mid;else high=mid;}
            float next=(target-ball.position).Length<=travel&&low>.98f?1:(low+high)*.5f;
            V3 position=Sample(next),movement=position-ball.position;
            if(movement.Length>.00001f)ball.velocity=movement.Normalized*speed;
            ball.curveProgress=next;return position;
        }
        public static bool SegmentSphere(V3 from,V3 to,V3 center,float radius,out float t)
        {
            V3 d=to-from,m=from-center;float a=V3.Dot(d,d),c=V3.Dot(m,m)-radius*radius;
            if(c<=0){t=0;return true;}
            float b=V3.Dot(m,d),disc=b*b-a*c;
            if(a<.000001f||disc<0){t=1;return false;}
            t=(-b-(float)Math.Sqrt(disc))/a;return t>=0&&t<=1;
        }
        // Move a ball sitting on a wall top just past the nearest face that leads back into the court.
        static void RollOff(ref V3 p,ArenaBox box)
        {
            V3 a=box.Min,b=box.Max;float r=ArenaMap.BallRadius+.05f,limit=ArenaMap.HalfSize-.6f,best=float.MaxValue;V3 chosen=p;
            V3[] options={new V3(a.x-r,p.y,p.z),new V3(b.x+r,p.y,p.z),new V3(p.x,p.y,a.z-r),new V3(p.x,p.y,b.z+r)};
            foreach(V3 o in options)
            {
                if(Math.Abs(o.x)>limit||Math.Abs(o.z)>limit)continue;
                float d=Flat(o-p);if(d<best){best=d;chosen=o;}
            }
            p=chosen;
        }
        void GiveBall(PlayerState p,bool caught)
        {
            var b=State.ball;b.mode="held";b.owner=p.id;b.target=0;b.velocity=new V3();b.holdLeft=HoldSeconds;
            p.catchLeft=0;p.catchArmed=false;p.charging=false;p.charge=0;
            if(caught){State.rally++;p.catchSuccessCount++;p.bonusLeft=1;p.catchCooldown=.25f;Say(p.name+" / PERFECT CATCH! COUNTER NOW");}
            else Say(p.name+" HAS THE BALL / "+HoldSeconds+" SECONDS");
        }
        // Point-blank hit: the impact blasts the victim along the ball's travel and shoves the thrower back.
        void Shockwave(V3 at,V3 travel,PlayerState victim,PlayerState thrower)
        {
            State.shockId++;State.shockPosition=at;State.shockTime=State.time;
            travel.y=0;travel=travel.Length>.01f?travel.Normalized:V3.Forward(thrower.yaw);
            foreach(var p in State.players)
            {
                V3 away=p.position-at;away.y=0;float distance=away.Length;
                if(p!=victim&&distance>ShockRadius)continue;
                V3 direction=p==victim?travel:distance>.05f?away/distance:travel*-1;
                float push=p==victim?ShockPush:ShockSelfPush*(1-.5f*distance/ShockRadius);
                p.knockVelocity=direction*push;p.knockLeft=ShockSeconds;p.dashLeft=0;p.wallDashing=false;p.clingLeft=0;
                p.verticalSpeed=Math.Max(p.verticalSpeed,p==victim?ShockLift:ShockLift*.5f);p.grounded=false;
                p.charging=false;p.charge=0;
            }
            Say(thrower.name+" / SHOCKWAVE!");
        }
        static V3 Reflect(V3 v,V3 n){return v-n*(2*V3.Dot(v,n));}
        void Bounce(float speed){State.bounceId++;State.bounceSpeed=speed;}
        void DropBall(){DropBall(new V3(0,1.3f,0));}
        // The ball becomes loose with this velocity. An impact speed above a walking pace counts as one bounce.
        void DropBall(V3 velocity)
        {
            var b=State.ball;b.mode="falling";b.owner=0;b.target=0;b.velocity=velocity;b.pickupDelay=.5f;
            b.bounces=velocity.Length>3?1:0;if(b.bounces>0)Bounce(velocity.Length);
            foreach(var p in State.players){p.charging=false;p.charge=0;}
        }
        void ExplodeHeldBall(PlayerState holder)
        {
            // Keep the event outside BallState: replacing the ball cannot lose the visual event.
            var ball=State.ball;
            State.explosionId++;State.explosionOwner=holder.id;
            State.explosionPosition=ball.position;State.explosionTime=State.time;
            ball.mode="respawning";ball.owner=ball.target=ball.thrower=0;
            ball.holdLeft=ball.power=0;ball.velocity=new V3();ball.respawnLeft=BallRespawnSeconds;
            holder.charging=false;holder.charge=holder.fakeLeft=holder.throwLeft=holder.bonusLeft=0;
            Damage(holder,"BALL EXPLODED");
        }
        void Damage(PlayerState p,string reason)
        {
            // No full stun on a hit: a short daze instead (slower, no roll), so the player can still scramble.
            p.hp=Math.Max(0,p.hp-1);p.invulnerableLeft=1.5f;p.dazeLeft=DazeSeconds;p.catchLeft=0;p.catchArmed=false;p.clingLeft=0;
            State.rally=State.rallyThrower=0;
            Say(p.name+" / "+reason);
            if(p.hp==0)
            {
                var winner=Array.Find(State.players,x=>x.id!=p.id);
                winner.wins++;State.phase=winner.wins>=2?"matchOver":"roundOver";
                State.phaseLeft=winner.wins>=2?7:3;
                Say(winner.name+(winner.wins>=2?" WINS THE MATCH":" WINS THE ROUND"));
            }
        }
        void StartRound()
        {
            State.phase="countdown";State.phaseLeft=3;State.roundTime=0;
            foreach(var p in State.players)
            {
                p.position=ArenaMap.Spawn(p.id);p.hp=2;p.verticalSpeed=0;p.grounded=true;
                p.yaw=p.id==1?0:180;p.pitch=0;p.dashLeft=p.dashCooldown=p.catchLeft=p.catchCooldown=p.stunLeft=0;
                p.charge=p.bonusLeft=p.fakeLeft=p.invulnerableLeft=p.throwLeft=0;p.charging=p.catchArmed=false;
                p.punchLeft=p.punchCooldown=p.skillCooldown=0;
                p.clingLeft=0;p.wallClings=0;p.wallDashing=p.throwCancelled=false;p.knockLeft=0;p.knockVelocity=new V3();p.dazeLeft=0;
                inputs[p.id]=new InputCommand{yaw=p.yaw,sequence=p.ack};
            }
            State.rally=State.rallyThrower=0;
            SpawnBall();Say("ROUND "+State.round+" / GET READY");
        }
        void ResetMatch() {State.round=1;foreach(var p in State.players)p.wins=0;StartRound();}
        void SpawnBall()
        {
            State.ball=new BallState{position=ArenaMap.BallSpawns[random.Next(ArenaMap.BallSpawns.Length)],mode="ground",bomb=State.roundTime>=60};
        }
        void Say(string message){State.notice=message;State.eventId++;}
    }
}
