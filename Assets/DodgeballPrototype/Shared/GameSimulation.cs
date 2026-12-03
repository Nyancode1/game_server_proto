using System;
using System.Collections.Generic;

namespace DodgeballPrototype
{
    // Runs only on the dedicated server. No Unity API, render frame, or client clock controls game rules.
    public sealed class GameSimulation
    {
        public const float TickSeconds = 1f / 60f, HoldSeconds = 10f;
        public const float DodgeSeconds = .4f, DodgeSpeed = 16f, DodgeCooldownSeconds = 1.3f, BallRespawnSeconds = 2f;
        public const float CatchSeconds = .28f, CatchCosine = .7071068f;
        public const float CatchRecoverySeconds = .35f, CatchCooldownSeconds = .85f;
        public const float ThrowSeconds = .45f;
        public const float FreeBallGravity = 14f, FreeBallDrag = .55f;
        public readonly WorldState State = new WorldState();
        readonly Dictionary<int, InputCommand> inputs = new Dictionary<int, InputCommand>();
        readonly Dictionary<int, float> lastInput = new Dictionary<int, float>();
        readonly Dictionary<int, V3> dashDirections = new Dictionary<int, V3>();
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
        static void ClearEdges(InputCommand i) {i.jump=i.dash=i.catchBall=i.throwBall=i.fake=false;}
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
            p.stunLeft=Math.Max(0,p.stunLeft-dt);p.fakeLeft=Math.Max(0,p.fakeLeft-dt);
            p.throwLeft=Math.Max(0,p.throwLeft-dt);
            p.bonusLeft=Math.Max(0,p.bonusLeft-dt);p.invulnerableLeft=Math.Max(0,p.invulnerableLeft-dt);
            if(p.catchLeft>0)
            {
                p.catchLeft=Math.Max(0,p.catchLeft-dt);
                if(p.catchLeft==0) {p.catchArmed=false;p.stunLeft=CatchRecoverySeconds;Say(p.name+" MISSED THE CATCH");}
            }
            V3 move=new V3(input.moveX,0,input.moveZ);if(move.Length>1) move=move.Normalized;
            bool canAct=p.stunLeft<=0&&p.hp>0;
            if(canAct && input.dash && p.dashCooldown<=0)
            {
                dashDirections[p.id]=move.Length>.1f?move.Normalized:V3.Forward(p.yaw);
                p.dashDirection=dashDirections[p.id];p.dashCount++;
                p.dashLeft=DodgeSeconds;p.dashCooldown=DodgeCooldownSeconds;
            }
            V3 displacement=canAct?move*MoveSpeed(p.yaw,p.charging,move)*dt:new V3();
            if(p.dashLeft>0)
            {displacement=dashDirections[p.id]*DodgeSpeed*Math.Min(dt,p.dashLeft);p.dashLeft=Math.Max(0,p.dashLeft-dt);}
            ArenaMap.Move(p,displacement,dt,canAct&&input.jump);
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
            if(!holding) {p.charging=false;p.charge=0;return;}
            if(input.fake&&p.fakeLeft<=0)
            {p.fakeLeft=ThrowSeconds;p.feintCount++;p.charging=false;p.charge=0;Say(p.name+" / FEINT");return;}
            if(p.fakeLeft>0) return;
            if(input.charge) {p.charging=true;p.charge=V3.Clamp(p.charge+dt/1.1f,0,1);}
            if(input.throwBall)
            {
                V3 dir=V3.Forward(p.yaw,p.pitch);
                b.mode="flying";b.owner=0;b.thrower=p.id;b.target=FindTarget(p,input);
                b.position=p.position+new V3(0,1.35f,0)+dir*.75f;
                b.power=p.bonusLeft>0?1:p.charge;b.velocity=dir*(14+14*b.power);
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
        int FindTarget(PlayerState p,InputCommand input)
        {
            PlayerState target=Array.Find(State.players,x=>x.id!=p.id&&x.hp>0);
            if(target==null)return 0;
            V3 f=V3.Forward(p.yaw,p.pitch),right=V3.Forward(p.yaw+90),up=V3.Cross(f,right);
            V3 origin=input.cameraPosition;
            if((origin-(p.position+new V3(0,1.5f,0))).Length>6.5f)
                origin=p.position+new V3(0,1.5f,0)-f*4.2f+right*.65f;
            V3 aim=target.position+new V3(0,1.05f,0),delta=aim-origin;
            float depth=V3.Dot(delta,f),tan=(float)Math.Tan(35*Math.PI/180);
            if(depth<=0 || Math.Abs(V3.Dot(delta,right))>depth*tan*input.aspect || Math.Abs(V3.Dot(delta,up))>depth*tan) return 0;
            return ArenaMap.Clear(p.position+new V3(0,1.35f,0),aim)?target.id:0;
        }
        void TickBall(float dt)
        {
            BallState b=State.ball;b.pickupDelay=Math.Max(0,b.pickupDelay-dt);
            if(b.mode=="respawning") {b.respawnLeft-=dt;if(b.respawnLeft<=0)SpawnBall();return;}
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
                    if(p.hp>0&&p.stunLeft<=0&&b.pickupDelay<=0&&(b.position-(p.position+new V3(0,.65f,0))).Length<1.25f)
                    {GiveBall(p,false);break;}
                }
                return;
            }
            if(b.mode=="falling")
            {
                b.velocity=new V3(0,b.velocity.y-20*dt,0);
                V3 next=b.position+b.velocity*dt;
                float floor=ArenaMap.BallRadius;
                foreach(var box in ArenaMap.Boxes)
                {
                    V3 a=box.Min,max=box.Max;
                    if(b.position.x>a.x-.05f&&b.position.x<max.x+.05f&&b.position.z>a.z-.05f&&b.position.z<max.z+.05f&&
                        b.position.y>=max.y+ArenaMap.BallRadius-.04f) floor=Math.Max(floor,max.y+ArenaMap.BallRadius);
                }
                foreach(var ramp in ArenaMap.Ramps)
                {
                    if(!ramp.Contains(b.position.x,b.position.z))continue;
                    float top=ramp.SurfaceHeight(b.position.z)+ArenaMap.BallRadius*(float)Math.Sqrt(1+ramp.Slope*ramp.Slope);
                    if(b.position.y>=top-.04f)floor=Math.Max(floor,top);
                }
                if(next.y<=floor) {next.y=floor;b.mode="ground";b.velocity=new V3();b.pickupDelay=.25f;}
                b.position=next;
                if(Math.Abs(next.x)>ArenaMap.HalfSize+1||Math.Abs(next.z)>ArenaMap.HalfSize+1||next.y < -3) SpawnBall();
                return;
            }
            if(b.mode!="flying")return;
            b.flightTime+=dt;
            PlayerState locked=Player(b.target);
            // A geometric curve preserves the launch tangent at every charge level.
            // Arc-length stepping changes speed, not the shape, and sweeps every segment against cover.
            V3 destination;
            if(locked!=null&&locked.hp>0&&b.curveProgress<1)destination=AdvanceCurve(b,locked.position+new V3(0,1,0),dt);
            else
            {
                b.target=0;
                // Integrate linear drag and gravity analytically, keeping the swept segment for collisions.
                float decay=(float)Math.Exp(-FreeBallDrag*dt),travel=(1-decay)/FreeBallDrag;
                V3 terminal=new V3(0,-FreeBallGravity/FreeBallDrag,0),relative=b.velocity-terminal;
                destination=b.position+relative*travel+terminal*dt;
                b.velocity=relative*decay+terminal;
            }
            bool wall=ArenaMap.HitWall(b.position,destination,ArenaMap.BallRadius,out float wallTime);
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
                else {Damage(hitPlayer,"HIT");DropBall();}
            }
            else if(wall)
            {
                b.position=V3.Lerp(b.position,destination,Math.Max(0,wallTime-.035f));DropBall();Say("WALL BLOCK / BALL IS LOOSE");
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
            V3 control1=ball.curveStart+ball.curveForward*(length*.65f);
            V3 control2=target-delta*.25f;
            return ball.curveStart*(u*u*u)+control1*(3*u*u*t)+control2*(3*u*t*t)+target*(t*t*t);
        }
        static V3 AdvanceCurve(BallState ball,V3 target,float dt)
        {
            if(!ball.curveInitialized)
            {ball.curveInitialized=true;ball.curveStart=ball.position;ball.curveForward=ball.velocity.Normalized;ball.curveProgress=0;}
            float speed=14+14*ball.power,old=ball.curveProgress,remaining=Math.Max(.00001f,1-old);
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
        void GiveBall(PlayerState p,bool caught)
        {
            var b=State.ball;b.mode="held";b.owner=p.id;b.target=0;b.velocity=new V3();b.holdLeft=HoldSeconds;
            p.catchLeft=0;p.catchArmed=false;p.charging=false;p.charge=0;
            if(caught){p.catchSuccessCount++;p.bonusLeft=1;p.catchCooldown=.25f;Say(p.name+" / PERFECT CATCH! COUNTER NOW");}
            else Say(p.name+" HAS THE BALL / 10 SECONDS");
        }
        void DropBall()
        {
            var b=State.ball;b.mode="falling";b.owner=0;b.target=0;b.velocity=new V3(0,1.3f,0);b.pickupDelay=.5f;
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
            p.hp=Math.Max(0,p.hp-1);p.invulnerableLeft=1.5f;p.stunLeft=.35f;p.catchLeft=0;p.catchArmed=false;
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
                inputs[p.id]=new InputCommand{yaw=p.yaw,sequence=p.ack};
            }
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
