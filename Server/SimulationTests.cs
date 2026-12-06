using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using DodgeballPrototype;

internal static class SimulationTests
{
    static int passed;
    internal static int Run()
    {
        try
        {
            CheckStationaryCurvedShots();
            CheckVisibleCurveAtBothPowers();
            CheckDirectionalCatch();
            CheckTimedRoll();
            CheckFarRollTracked();
            CheckRollingCatch();
            CheckFreeBallPhysics();
            CheckRamps();
            Check(ArenaMap.SegmentBox(new V3(-2,1,0),new V3(2,1,0),new V3(-.1f,0,-1),new V3(.1f,2,1),out float t)&&t<.5f,"Swept collision catches thin walls");
            var g=Ready();var a=g.Player(1);var b=g.Player(2);
            a.position=new V3(11,0,0);b.position=new V3(11,0,3);
            g.State.ball=new BallState{mode="ground",position=new V3(11,.25f,0)};g.Step();
            Check(g.State.ball.owner==1,"Pickup assigned by server");
            g.Submit(1,new InputCommand{sequence=1,yaw=40,cameraPosition=new V3(8.3f,2,-3.2f),throwBall=true});g.Step();
            Check(g.State.ball.mode=="flying"&&g.State.ball.target==2,"Screen-edge target acquired");
            V3 first=g.State.ball.velocity;
            for(int i=0;i<20;i++)g.Step();
            Check(g.State.ball.mode!="flying" || V3.Dot(first.Normalized,g.State.ball.velocity.Normalized)<.999f,"Homing changes trajectory");
            g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(-18.5f,0,8);b.position=new V3(-18.5f,0,3.6f);
            g.State.ball=new BallState{mode="flying",position=new V3(-18.5f,1,7.8f),velocity=new V3(0,0,-28),thrower=1,target=2};
            for(int i=0;i<12;i++)g.Step();
            Check(g.State.ball.mode!="flying"&&b.hp==2,"Wall stops homing and shields opponent");
            g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(11,0,-3);b.position=new V3(11,0,1);
            g.Submit(2,new InputCommand{sequence=1,yaw=180,catchBall=true});
            g.State.ball=new BallState{mode="flying",position=new V3(11,1,-1),velocity=new V3(0,0,20),thrower=1};
            for(int i=0;i<10;i++)g.Step();
            Check(g.State.ball.owner==2&&b.bonusLeft>0&&b.hp==2,"Catch transfers ownership and awards counter bonus");
            Check(b.catchCount==1&&b.catchSuccessCount==1&&b.catchLeft==0,"Completed catch remains observable after its short window is cleared");
            g=Ready();a=g.Player(1);g.State.ball=new BallState{mode="held",owner=1,holdLeft=.01f};g.Step();
            Check(a.hp==1&&g.State.ball.owner==0&&g.State.ball.mode=="respawning"&&g.State.explosionId==1,"Hold timeout explodes and removes the ball from its owner");
            for(int i=0;i<110;i++)g.Step();
            Check(g.State.ball.mode=="respawning"&&a.hp==1&&g.State.explosionId==1,"Expired ball cannot be picked up again during respawn delay");
            for(int i=0;i<12;i++)g.Step();
            Check(g.State.ball.mode=="ground"&&g.State.ball.owner==0&&g.State.explosionId==1&&Array.Exists(ArenaMap.BallSpawns,p=>(p-g.State.ball.position).Length<.01f),"Exactly one fresh ball respawns at a configured spawn");
            g=Ready();a=g.Player(1);a.hp=1;a.charging=true;a.charge=1;a.fakeLeft=.4f;
            g.State.ball=new BallState{mode="held",owner=1,holdLeft=.01f};g.Step();
            Check(g.State.phase=="roundOver"&&g.Player(2).wins==1&&g.State.ball.mode=="respawning"&&!a.charging&&a.fakeLeft==0,"Lethal timeout clears the held pose and still awards the round");
            for(int i=0;i<182;i++)g.Step();
            Check(g.State.phase=="countdown"&&g.State.ball.mode=="ground"&&g.State.ball.owner==0,"Next round starts with a fresh ball after a lethal explosion");
            g=Ready();g.Submit(1,new InputCommand{sequence=1,catchBall=true});for(int i=0;i<30;i++)g.Step();
            Check(g.Player(1).stunLeft>0&&g.Player(1).stunLeft<=.35f,"Missed catch has at most 0.35 seconds of recovery");
            for(int i=0;i<24;i++)g.Step();
            Check(g.Player(1).stunLeft==0&&g.Player(1).catchCooldown<.2f,"Missed catch quickly returns movement and catch readiness");
            g=Ready();g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};
            g.Submit(1,new InputCommand{sequence=1,fake=true});g.Step();
            Check(g.State.ball.owner==1&&g.Player(1).fakeLeft>0&&g.State.ball.holdLeft<10,"Feint retains ball without resetting timer");
            Check(g.Player(1).feintCount==1&&g.Player(1).throwCount==0&&g.Player(1).fakeLeft==GameSimulation.ThrowSeconds,"Feint replicates a throw-length gesture without a projectile event");
            for(int i=0;i<30;i++)g.Step();
            Check(g.State.ball.mode=="held"&&g.State.ball.owner==1&&g.Player(1).fakeLeft==0&&g.Player(1).feintCount==1,"Feint finishes with the same held ball and one animation event");
            g=Ready();g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};g.Player(1).charging=true;g.Player(1).charge=.7f;
            g.Submit(1,new InputCommand{sequence=1,fake=true,charge=true});g.Step();
            Check(g.Player(1).feintCount==1&&g.Player(1).charging&&g.Player(1).charge>=.7f,"Feint keeps the throw charge (charge="+g.Player(1).charge+")");
            Check(!g.Submit(1,new InputCommand{sequence=2,moveX=float.NaN}),"Nonfinite movement rejected");
            a=new PlayerState{position=new V3(0,0,-9.5f),grounded=true};
            for(int i=0;i<100;i++)ArenaMap.Move(a,new V3(0,0,.08f),1f/60,false);
            Check(a.position.y>2.3f,"South ramp reaches the bridge");
            g=Ready();g.Player(2).hp=1;g.Player(1).position=new V3(11,0,-2);g.Player(2).position=new V3(11,0,1);
            g.State.ball=new BallState{mode="flying",position=new V3(11,1,0),velocity=new V3(0,0,28),thrower=1};
            for(int i=0;i<5;i++)g.Step();
            Check(g.State.phase=="roundOver"&&g.Player(1).wins==1,"KO advances authoritative round score");
            g.RemovePlayer(2);Check(g.State.phase=="waiting"&&g.State.players.Length==1,"Disconnect returns room to waiting");
            g=Ready();g.Player(1).position=new V3(11,0,0);g.Player(2).position=new V3(11,0,-5);
            g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};
            g.Submit(1,new InputCommand{sequence=1,yaw=0,cameraPosition=new V3(11,1.5f,-4),throwBall=true});g.Step();
            Check(g.State.ball.target==0&&Math.Abs(g.State.ball.velocity.x)<.001f,"Off-screen opponent does not acquire a lock");
            g=Ready();g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};
            for(int i=1;i<80;i++){g.Submit(1,new InputCommand{sequence=i,charge=true});g.Step();}
            g.Submit(1,new InputCommand{sequence=81,throwBall=true});g.Step();
            Check(g.State.ball.power>.99f&&g.State.ball.velocity.Length>27.5f,"Charged release increases ball speed before free-flight drag");
            g=Ready();g.Player(1).position=new V3(-18.5f,0,8);
            g.Submit(1,new InputCommand{sequence=1,moveZ=-1,dash=true});for(int i=0;i<20;i++)g.Step();
            Check(g.Player(1).position.z>=7.2f+ArenaMap.PlayerRadius-.01f,"Dash cannot cross a container wall");
            g=Ready();a=g.Player(1);a.position=new V3(-4,0,-12);
            g.Submit(1,new InputCommand{sequence=1,moveX=1,dash=true});g.Step();
            Check(a.dashCount==1&&a.dashLeft>.37f&&a.dashDirection.x==1,"Roll direction and duration are replicated independently of aim");
            g.Submit(1,new InputCommand{sequence=2,yaw=180});for(int i=0;i<29;i++)g.Step();
            Check(a.position.x>2.35f&&a.position.x<2.45f&&Math.Abs(a.position.z+12)<.01f,"Roll travels 6.4 metres and keeps its direction while the camera turns");
            g=Ready();g.Submit(1,new InputCommand{sequence=1,moveX=1});for(int i=0;i<65;i++)g.Step();
            float stopped=g.Player(1).position.x;for(int i=0;i<30;i++)g.Step();
            Check(Math.Abs(g.Player(1).position.x-stopped)<.001f,"Stale input stops movement");
            g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(11,0,0);b.position=new V3(11,0,3);
            g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};
            g.Submit(1,new InputCommand{sequence=1,moveZ=-1,yaw=0,throwBall=true,cameraPosition=new V3(11,1.5f,-4)});g.Step();
            Check(a.position.z<0&&a.yaw==0&&g.State.ball.velocity.z>0&&a.throwCount==1&&a.throwLeft>0,"Backpedal and forward throw are independent and replicated");
            Check(GameSimulation.MoveSpeed(0,false,new V3(0,0,-1))<GameSimulation.MoveSpeed(0,false,new V3(0,0,1)),"Backpedalling uses a controlled walking pace");
            Check(GameSimulation.MoveSpeed(0,false,new V3(0,0,1))==8&&GameSimulation.MoveSpeed(0,true,new V3(0,0,1))==6.8f,"Movement uses the moderated forward and charging speeds");
            a=new PlayerState{position=new V3(0,0,9.5f),grounded=true};
            for(int i=0;i<100;i++)ArenaMap.Move(a,new V3(0,0,-.08f),1f/60,false);
            Check(a.position.y>2.3f,"North ramp reaches the bridge");
            Check(ArenaMap.HitWall(new V3(22,1,-10),new V3(25,1,-10),ArenaMap.BallRadius,out _)&&ArenaMap.BallRadius==.35f,"Expanded boundary blocks the enlarged ball");
            CheckNoStuckSpots();
            CheckBallLeavesWallTops();
            CheckPunch();
            CheckGravityField();
            CheckPunchDirections();
            CheckFieldCoyote();
            CheckDaze();
            CheckHoldTime();
            CheckSmoothLock();
            CheckDesignRules();
            CheckWallCling();
            CheckThrowCancel();
            CheckRallyHeat();
            CheckBounce();
            CheckShockwave();
            CheckTeams();
            CheckMaps();
            CheckUnevenTeams();
            CheckRoomCapacity();
            CheckWallGrab();
            Console.WriteLine("PASS: "+passed+" simulation checks");return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static void CheckStationaryCurvedShots()
    {
        // Isolate guidance above map obstacles, which now include the old south test lane.
        // Hold feet at six metres to keep targets stationary; cover blocking is tested separately.
        int shots=0;var failures=new List<string>();
        foreach(float distance in new[]{2f,3f,6f,10f,16f})
        foreach(float offset in new[]{-45f,-30f,0f,30f,45f})
        foreach(float pitch in new[]{0f,12f})
        foreach(float power in new[]{0f,1f})
        foreach(int rally in new[]{0,7})
        {
            var g=Ready();var a=g.Player(1);var b=g.Player(2);g.State.rally=rally;g.State.rallyThrower=rally>0?2:0;
            a.position=new V3(-distance*.5f,6,-10);b.position=new V3(distance*.5f,6,-10);
            float yaw=90+offset;V3 forward=V3.Forward(yaw,pitch),right=V3.Forward(yaw+90),up=V3.Cross(forward,right);
            a.charge=power;g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};
            g.Submit(1,new InputCommand{sequence=1,yaw=yaw,pitch=pitch,throwBall=true,
                cameraPosition=a.position+new V3(0,1.5f,0)+right*.65f+up*.25f-forward*4.2f});
            g.Step();bool locked=g.State.ball.target==2||b.hp==1;
            for(int i=0;i<180&&g.State.ball.mode=="flying"&&b.hp==2;i++)
            {a.position.y=b.position.y=6;a.verticalSpeed=b.verticalSpeed=0;g.Step();}
            shots++;
            if(!locked||b.hp!=1)failures.Add($"distance={distance}, offset={offset}, pitch={pitch}, power={power}, rally={rally}, locked={locked}, mode={g.State.ball.mode}");
        }
        if(failures.Count>0)Console.WriteLine(string.Join(Environment.NewLine,failures.Take(8)));
        Check(failures.Count==0,$"Stationary target hit by all {shots} clear-lane throws ({failures.Count} misses)");
    }
    static void CheckFreeBallPhysics()
    {
        var g=Ready();g.Player(1).position=new V3(-18,0,-18);g.Player(2).position=new V3(18,0,18);
        g.State.ball=new BallState{mode="flying",thrower=1,target=0,position=new V3(-5,7,-9),velocity=new V3(20,3,0)};
        for(int i=0;i<30;i++)g.Step();
        var ball=g.State.ball;
        Check(ball.mode=="flying"&&ball.target==0&&ball.velocity.x>15&&ball.velocity.x<15.3f&&ball.velocity.y< -3.7f,"Untargeted ball loses forward speed and accelerates downwards");
        Check(ball.position.x>3.6f&&ball.position.x<3.8f&&ball.position.y<7,"Untargeted trajectory follows a descending ballistic arc");
        g=Ready();g.Player(1).position=new V3(-18,0,-18);g.Player(2).position=new V3(18,0,18);
        g.State.ball=new BallState{mode="flying",thrower=1,target=0,position=new V3(0,1.5f,-9),velocity=new V3(10,0,0)};
        float lowest=100;
        for(int i=0;i<90;i++){g.Step();lowest=Math.Min(lowest,g.State.ball.position.y);}
        Check(g.State.ball.mode=="ground"&&lowest>=ArenaMap.BallRadius-.001f,"Free throw lands without crossing the ground and becomes a pickup");
    }
    static void CheckVisibleCurveAtBothPowers()
    {
        var peaks=new List<float>();var times=new List<int>();
        foreach(float power in new[]{0f,1f})
        {
            var g=Ready();var a=g.Player(1);var b=g.Player(2);
            a.position=new V3(0,6,0);b.position=new V3(0,6,10);a.charge=power;
            g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};
            g.Submit(1,new InputCommand{sequence=1,yaw=45,throwBall=true,cameraPosition=new V3(-3,7.5f,-3)});g.Step();
            Check(g.State.ball.target==2&&V3.Dot(g.State.ball.velocity.Normalized,V3.Forward(45))>.98f,"Curved throw starts along camera aim at power "+power);
            float peak=0;int frames=0;
            while(g.State.ball.mode=="flying"&&frames++<150)
            {
                peak=Math.Max(peak,g.State.ball.position.x);a.position.y=b.position.y=6;a.verticalSpeed=b.verticalSpeed=0;g.Step();
            }
            Check(peak>1.5f&&b.hp==1,"Clearly visible side arc returns to the target at power "+power);
            peaks.Add(peak);times.Add(frames);
        }
        Check(peaks[1]>peaks[0]*1.3f&&times[1]<times[0]*.8f,"Full charge bends wider and still arrives sooner (peak "+peaks[0].ToString("0.00")+" -> "+peaks[1].ToString("0.00")+" m)");
    }
    static void CheckDirectionalCatch()
    {
        foreach(var sample in new[]{(180f,0f,true),(130f,0f,true),(120f,0f,true),(110f,0f,true),(100f,0f,false),(90f,0f,false),(0f,0f,false),(180f,65f,true),(100f,40f,false)})
        {
            var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(11,0,-4);b.position=new V3(11,0,0);
            g.State.ball=new BallState{mode="flying",thrower=1,position=new V3(11,1.05f,-3),velocity=new V3(0,0,20)};
            g.Submit(2,new InputCommand{sequence=1,yaw=sample.Item1,pitch=sample.Item2,catchBall=true});
            for(int i=0;i<12;i++)g.Step();
            Check(sample.Item3?g.State.ball.owner==2&&b.hp==2:b.hp==1&&g.State.ball.owner!=2,"Catch cone yaw="+sample.Item1+" pitch="+sample.Item2+" allowed="+sample.Item3);
        }
        var game=Ready();game.Player(1).position=new V3(11,0,-4);game.Player(2).position=new V3(11,0,0);
        game.State.ball=new BallState{mode="flying",thrower=1,position=new V3(11,1.05f,-3),velocity=new V3(0,0,20)};
        game.Submit(2,new InputCommand{sequence=1,yaw=180,catchBall=true});game.Step();
        game.Submit(2,new InputCommand{sequence=2,yaw=0});for(int i=0;i<12;i++)game.Step();
        Check(game.Player(2).hp==1,"Turning away after E invalidates the catch at contact");
        game=Ready();game.Player(1).position=new V3(11,0,-4);game.Player(2).position=new V3(11,0,0);
        game.Submit(2,new InputCommand{sequence=1,yaw=180,catchBall=true});for(int i=0;i<12;i++)game.Step();
        game.State.ball=new BallState{mode="flying",thrower=1,position=new V3(11,1.05f,-3),velocity=new V3(0,0,20)};
        for(int i=0;i<12;i++)game.Step();
        Check(game.Player(2).hp==1,"E pressed 0.2 s before an incoming ball is present does not arm a contact shield");
        game=Ready();game.Player(1).position=new V3(11,0,-4);game.Player(2).position=new V3(11,0,0);
        game.Submit(2,new InputCommand{sequence=1,yaw=180,catchBall=true});for(int i=0;i<4;i++)game.Step();
        game.State.ball=new BallState{mode="flying",thrower=1,position=new V3(11,1.05f,-3),velocity=new V3(0,0,20)};
        for(int i=0;i<12;i++)game.Step();
        Check(game.State.ball.owner==2&&game.Player(2).hp==2,"E pressed a hair before the throw still catches");
    }
    static void CheckRollingCatch()
    {
        foreach(int leadTicks in new[]{0,6})
        {
            var g=Ready();var player=g.Player(2);player.position=new V3(11,0,-5);
            if(leadTicks>0)
            {
                g.Submit(2,new InputCommand{sequence=1,yaw=180,moveZ=-1,dash=true});
                for(int i=0;i<leadTicks;i++)g.Step();
            }
            g.State.ball=new BallState{mode="flying",thrower=1,position=player.position+new V3(0,1.05f,-2.5f),velocity=new V3(0,0,20)};
            g.Submit(2,new InputCommand{sequence=2,yaw=180,moveZ=-1,dash=leadTicks==0,catchBall=true});
            for(int i=0;i<12&&g.State.ball.mode=="flying";i++)g.Step();
            Check(g.State.ball.mode=="held"&&g.State.ball.owner==2&&player.hp==2&&player.dashLeft>0&&player.bonusLeft>0,
                leadTicks==0?"Simultaneous roll and catch captures the incoming ball":"Catch pressed during an active roll captures the incoming ball");
            float caughtAt=player.position.z;for(int i=0;i<3;i++)g.Step();
            Check(player.position.z<caughtAt-.75f&&player.dashLeft>0&&g.State.ball.owner==2&&player.dashCount==1,
                "Successful catch preserves the ongoing roll (lead ticks="+leadTicks+")");
        }
        foreach(bool facingBall in new[]{true,false})
        {
            var g=Ready();var player=g.Player(2);player.position=new V3(11,0,-5);
            g.State.ball=new BallState{mode="flying",thrower=1,position=player.position+new V3(0,1.05f,-1.05f),velocity=new V3(0,0,20)};
            // Roll away from the ball while the camera can still face it.
            g.Submit(2,new InputCommand{sequence=1,yaw=facingBall?180:0,moveZ=1,dash=true,catchBall=true});
            for(int i=0;i<16&&g.State.ball.mode=="flying";i++)g.Step();
            Check(facingBall?g.State.ball.owner==2&&player.hp==2&&player.dashLeft>0:player.hp==1&&g.State.ball.owner!=2,
                facingBall?"Backward roll catches using camera aim independently of roll direction":"Rolling does not bypass the forward catch cone");
        }
        var game=Ready();var catcher=game.Player(2);catcher.position=new V3(11,0,-5);catcher.catchCooldown=.6f;
        game.State.ball=new BallState{mode="flying",thrower=1,position=catcher.position+new V3(0,1.05f,-2.5f),velocity=new V3(0,0,20)};
        game.Submit(2,new InputCommand{sequence=1,yaw=180,moveZ=-1,dash=true,catchBall=true});
        for(int i=0;i<8&&game.State.ball.mode=="flying";i++)game.Step();
        Check(catcher.hp==1&&game.State.ball.owner!=2,"Rolling does not bypass catch cooldown");
    }
    static void CheckRamps()
    {
        foreach(var ramp in ArenaMap.Ramps)
        {
            float direction=Math.Sign(ramp.endZ-ramp.startZ);
            var player=new PlayerState{position=new V3(ramp.x,0,ramp.startZ-direction*.5f),grounded=true};
            float maxStep=0;bool grounded=true;int walk=(int)((Math.Abs(ramp.endZ-ramp.startZ)+1.5f)/.08f);
            for(int i=0;i<walk;i++)
            {float before=player.position.y;ArenaMap.Move(player,new V3(0,0,direction*.08f),1f/60,false);maxStep=Math.Max(maxStep,Math.Abs(player.position.y-before));grounded&=player.grounded;}
            Check(Math.Abs(player.position.y-ramp.height)<.01f&&maxStep<.06f&&grounded,ramp.name+" climbs continuously onto its platform without a height jump (y="+player.position.y+", z="+player.position.z+", largest step="+maxStep+", grounded="+grounded+")");
            maxStep=0;grounded=true;
            for(int i=0;i<walk;i++)
            {float before=player.position.y;ArenaMap.Move(player,new V3(0,0,-direction*.08f),1f/60,false);maxStep=Math.Max(maxStep,Math.Abs(player.position.y-before));grounded&=player.grounded;}
            Check(player.position.y<.01f&&maxStep<.06f&&grounded,ramp.name+" descends continuously to ground");
            float z=ramp.startZ+(ramp.endZ-ramp.startZ)*.25f;
            var from=new V3(ramp.x-ramp.width,1.9f,z);var to=new V3(ramp.x+ramp.width,1.9f,z);
            Check(!ArenaMap.SegmentRamp(from,to,ramp,ArenaMap.BallRadius,out _),ramp.name+" leaves space above the sloping surface clear for throws");
            z=(ramp.startZ+ramp.endZ)*.5f;float height=ramp.SurfaceHeight(z);
            from=new V3(ramp.x,height+2,z);to=new V3(ramp.x,height-1,z);
            bool hit=ArenaMap.SegmentRamp(from,to,ramp,ArenaMap.BallRadius,out float contact);
            float expected=height+ArenaMap.BallRadius*(float)Math.Sqrt(1+ramp.Slope*ramp.Slope);
            Check(hit&&Math.Abs(V3.Lerp(from,to,contact).y-expected)<.001f,ramp.name+" catches a fast descending ball on the slope");
        }
        var testRamp=ArenaMap.Ramps[0];float mid=(testRamp.startZ+testRamp.endZ)*.5f,level=testRamp.SurfaceHeight(mid);
        var jumper=new PlayerState{position=new V3(testRamp.x,level,mid),grounded=true};float peak=level;
        for(int i=0;i<65;i++){ArenaMap.Move(jumper,new V3(),1f/60,i==0);peak=Math.Max(peak,jumper.position.y);}
        Check(peak>level+1&&jumper.grounded&&Math.Abs(jumper.position.y-level)<.01f,"Jump from a ramp lands on the same slope without snapping back early");
        var side=new PlayerState{position=new V3(testRamp.x+testRamp.width*.5f+.5f,0,mid),grounded=true};
        for(int i=0;i<20;i++)ArenaMap.Move(side,new V3(-.08f,0,0),1f/60,false);
        Check(side.position.x>=testRamp.x+testRamp.width*.5f+ArenaMap.PlayerRadius-.09f&&side.position.y==0,"A raised ramp side blocks entry from below");
        var game=Ready();game.State.ball=new BallState{mode="falling",position=new V3(testRamp.x,level+2,mid)};
        for(int i=0;i<65;i++)game.Step();
        float restingHeight=level+ArenaMap.BallRadius*(float)Math.Sqrt(1+testRamp.Slope*testRamp.Slope);
        Check(game.State.ball.mode=="ground"&&Math.Abs(game.State.ball.position.y-restingHeight)<.01f,"A dropped ball rests on the actual ramp surface");
    }
    static void CheckNoStuckSpots()
    {
        // The reported bug: leaving a ramp the wrong way left the player overlapping its side, and every move was cancelled.
        foreach(var ramp in ArenaMap.Ramps)
        {
            float mid=(ramp.startZ+ramp.endZ)*.5f;
            foreach(float dir in new[]{-1f,1f})
            {
                // Start already overlapping the tall side of the ramp, at ground level.
                var p=new PlayerState{position=new V3(ramp.x+dir*(ramp.width*.5f+.2f),0,mid),grounded=true};
                for(int i=0;i<10;i++)ArenaMap.Move(p,new V3(dir*.1f,0,0),1f/60,false);
                Check(Math.Abs(p.position.x-ramp.x)>=ramp.width*.5f+ArenaMap.PlayerRadius-.01f,ramp.name+" side overlap is pushed out instead of trapping the player");
                // Walk off the ramp sideways from the top surface and keep moving.
                var q=new PlayerState{position=new V3(ramp.x,ramp.SurfaceHeight(mid),mid),grounded=true};
                for(int i=0;i<60;i++)ArenaMap.Move(q,new V3(dir*.08f,0,0),1f/60,false);
                Check(q.grounded&&q.position.y<.01f&&Math.Abs(q.position.x-ramp.x)>ramp.width*.5f+.4f,ramp.name+" can be left sideways without getting stuck");
            }
        }
        // Brute force: drop a player on a grid over the whole court; from every reachable spot one of four directions must move it.
        int stuck=0,samples=0;
        for(float x=-23.4f;x<=23.4f;x+=.6f)for(float z=-23.4f;z<=23.4f;z+=.6f)
        {
            var p=new PlayerState{position=new V3(x,6,z),grounded=false};
            for(int i=0;i<90;i++)ArenaMap.Move(p,new V3(),1f/60,false);
            if(!p.grounded)continue;samples++;
            bool free=false;
            foreach(var d in new[]{new V3(.1f,0,0),new V3(-.1f,0,0),new V3(0,0,.1f),new V3(0,0,-.1f)})
            {
                var t=new PlayerState{position=p.position,grounded=true};
                for(int i=0;i<5;i++)ArenaMap.Move(t,d,1f/60,false);
                if((t.position-p.position).Length>.2f){free=true;break;}
            }
            if(!free)stuck++;
        }
        Check(samples>4000&&stuck==0,"No stuck spots across "+samples+" landing positions (stuck="+stuck+")");
    }
    static void CheckBallLeavesWallTops()
    {
        foreach(var box in ArenaMap.Boxes)
        {
            if(box.platform)continue;
            var g=Ready();g.Player(1).position=new V3(-20,0,-20);g.Player(2).position=new V3(20,0,20);
            g.State.ball=new BallState{mode="falling",position=new V3(box.center.x,box.Max.y+2,box.center.z)};
            for(int i=0;i<150;i++)g.Step();
            var ball=g.State.ball;
            ArenaMap.BallFloor(ball.position.x,ball.position.z,ball.position.y+.01f,out bool standable,out _);
            Check(ball.mode=="ground"&&standable&&ball.position.y<box.Max.y&&Math.Abs(ball.position.x)<ArenaMap.HalfX-.4f&&Math.Abs(ball.position.z)<ArenaMap.HalfZ-.4f,
                "Ball dropped on "+box.name+" ends on a surface players can reach (y="+ball.position.y+")");
        }
    }
    static void CheckPunch()
    {
        var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(11,0,-8);b.position=new V3(11,0,-6.5f);
        g.State.ball=new BallState{mode="held",owner=2,holdLeft=GameSimulation.HoldSeconds};
        g.Submit(1,new InputCommand{sequence=1,yaw=0,punch=true});g.Step();
        Check(g.State.ball.mode=="falling"&&g.State.ball.owner==0&&b.stunLeft>0&&a.punchHitCount==1,"Punch knocks the ball out of the holder's hands and stuns them");
        for(int i=0;i<60;i++)g.Step();
        Check(g.State.ball.mode=="ground"||g.State.ball.owner==1||g.State.ball.owner==2,"Knocked ball lands as a pickup (mode="+g.State.ball.mode+" owner="+g.State.ball.owner+" z="+g.State.ball.position.z+" y="+g.State.ball.position.y+")");
        g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(11,0,-8);b.position=new V3(11,0,-6.5f);
        g.State.ball=new BallState{mode="held",owner=2,holdLeft=GameSimulation.HoldSeconds};
        g.Submit(1,new InputCommand{sequence=1,yaw=180,punch=true});g.Step();
        Check(g.State.ball.owner==2&&a.punchCount==1&&a.punchHitCount==0,"Punch facing away misses");
        g.Submit(1,new InputCommand{sequence=2,yaw=0,punch=true});g.Step();
        Check(g.State.ball.owner==2,"Punch cooldown prevents spamming");
        g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(11,0,-9);b.position=new V3(11,0,-5);
        g.State.ball=new BallState{mode="held",owner=2,holdLeft=GameSimulation.HoldSeconds};
        g.Submit(1,new InputCommand{sequence=1,yaw=0,punch=true});g.Step();
        Check(g.State.ball.owner==2,"Punch out of range misses");
        // A rival without the ball: no damage, dazed like a hit, shoved hard away from the puncher.
        g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(11,0,-8);b.position=new V3(11,0,-6.5f);
        g.State.ball=new BallState{mode="ground",position=new V3(-15,.4f,15)};int hp=b.hp;
        g.Submit(1,new InputCommand{sequence=1,yaw=0,punch=true});g.Step();
        Check(a.punchHitCount==1&&b.hp==hp&&b.dazeLeft>0&&b.knockLeft>0&&b.stunLeft>0,"Punch on a rival without the ball dazes and knocks back without damage");
        for(int i=0;i<30;i++)g.Step();
        Check(b.position.z-(-6.5f)>2.5f&&b.hp==hp,"Punched rival flies away from the puncher (moved "+(b.position.z+6.5f)+" m)");
    }
    static float Flat(V3 v){return (float)Math.Sqrt(v.x*v.x+v.z*v.z);}
    static void CheckPunchDirections()
    {
        // Many punches: the loose ball must scatter in every direction, not always toward the puncher.
        int toward=0,away=0,left=0,right=0;
        for(int n=0;n<40;n++)
        {
            var g=new GameSimulation(100+n);g.AddPlayer(1,"A");g.AddPlayer(2,"B");g.LobbyCommand(2,"ready",0,1,null);g.LobbyCommand(1,"start",0,0,null);for(int i=0;i<182;i++)g.Step();
            var a=g.Player(1);var b=g.Player(2);a.position=new V3(11,0,-8);b.position=new V3(11,0,-6.5f);
            g.State.ball=new BallState{mode="held",owner=2,holdLeft=GameSimulation.HoldSeconds};
            g.Submit(1,new InputCommand{sequence=1,yaw=0,punch=true});g.Step();
            V3 v=g.State.ball.velocity;
            if(v.z< -1)toward++;else if(v.z>1)away++;
            if(v.x< -1)left++;else if(v.x>1)right++;
        }
        Check(toward>3&&away>3&&left>3&&right>3,"A punched ball pops out in random directions (toward="+toward+" away="+away+" left="+left+" right="+right+")");
    }
    static void CheckFieldCoyote()
    {
        // Rival 4 m away throws; Q lands 'ticks' later. Within 0.1 s it still counts as stealing a held ball.
        foreach(var (ticks,steals) in new[]{(0,true),(3,true),(5,true),(6,false),(15,false)})
        {
            var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(11,0,-8);b.position=new V3(11,0,-4);
            g.State.ball=new BallState{mode="held",owner=2,holdLeft=5};
            g.Submit(2,new InputCommand{sequence=1,yaw=90,throwBall=true});g.Step();
            for(int i=0;i<ticks;i++)g.Step();
            g.Submit(1,new InputCommand{sequence=1,skill=true});g.Step();
            bool stole=g.State.fieldStole&&g.State.ball.mode=="pulled";
            Check(stole==steals&&g.State.fieldId==1,"Gravity field "+(steals?"still steals":"misses")+" a ball thrown "+(ticks/60f+1/60f).ToString("0.000")+" s earlier");
        }
        // A ball thrown from outside the radius is never pulled, however fresh.
        var game=Ready();game.Player(1).position=new V3(11,0,-12);game.Player(2).position=new V3(11,0,0);
        game.State.ball=new BallState{mode="held",owner=2,holdLeft=5};
        game.Submit(2,new InputCommand{sequence=1,yaw=90,throwBall=true});game.Step();
        game.Submit(1,new InputCommand{sequence=1,skill=true});game.Step();
        Check(!game.State.fieldStole&&game.State.ball.mode=="flying","Coyote time still needs the thrower inside the field");
    }
    static void CheckDaze()
    {
        // Thrower far away (no shockwave), so only the daze affects movement.
        var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(11,0,-16);b.position=new V3(11,0,-4);
        g.State.ball=new BallState{mode="flying",thrower=1,position=new V3(11,1.05f,-5.5f),velocity=new V3(0,0,25)};
        for(int i=0;i<6&&g.State.ball.mode=="flying";i++)g.Step();
        Check(b.knockLeft==0&&b.hp==1&&b.dazeLeft>.6f&&b.stunLeft==0,"A hit dazes instead of freezing");
        float before=b.position.x;
        for(int i=0;i<12;i++){g.Submit(2,new InputCommand{sequence=1+i,yaw=90,moveX=1,dash=i==0});g.Step();}
        float dazedMove=b.position.x-before;
        Check(b.dashCount==0&&b.dashLeft==0,"No rolling while dazed");
        Check(dazedMove>.6f&&dazedMove<GameSimulation.MoveSpeed(90,false,new V3(1,0,0))*12/60f*.6f,"Dazed players move at reduced speed ("+dazedMove.ToString("0.00")+" m in 0.2 s)");
        for(int i=0;i<40;i++){g.Submit(2,new InputCommand{sequence=20+i,yaw=90});g.Step();}
        g.Submit(2,new InputCommand{sequence=80,yaw=90,moveX=1,dash=true});g.Step();
        Check(b.dazeLeft==0&&b.dashCount==1,"Rolling comes back when the daze ends");
    }
    static void CheckGravityField()
    {
        var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(-18.5f,0,8);b.position=new V3(-18.5f,0,3.6f);
        g.State.ball=new BallState{mode="held",owner=2,holdLeft=GameSimulation.HoldSeconds,position=b.position+new V3(0,1.25f,-.7f)};
        g.Submit(1,new InputCommand{sequence=1,skill=true});g.Step();
        Check(g.State.ball.mode=="pulled"&&g.State.fieldId==1&&g.State.fieldStole&&a.skillCooldown>9.9f,"Gravity field steals a held ball inside its radius, even behind a wall");
        for(int i=0;i<30&&g.State.ball.mode=="pulled";i++)g.Step();
        Check(g.State.ball.mode!="held"&&Flat(g.State.ball.position-a.position)<.3f,"The stolen ball is pulled to the spot the caster cast from, as a loose ball");
        for(int i=0;i<60&&g.State.ball.mode!="held";i++)g.Step();
        Check(g.State.ball.mode=="held"&&g.State.ball.owner==1&&g.State.ball.holdLeft>GameSimulation.HoldSeconds-.5f,"Standing on the spot picks it up with a fresh hold timer (mode="+g.State.ball.mode+" owner="+g.State.ball.owner+")");
        // Walking away right after the cast: the ball lands on the old spot, not in the caster's hands.
        g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(11,0,-8);b.position=new V3(11,0,-3);
        g.State.ball=new BallState{mode="held",owner=2,holdLeft=GameSimulation.HoldSeconds,position=b.position+new V3(0,1.25f,-.7f)};
        g.Submit(1,new InputCommand{sequence=1,skill=true});g.Step();
        for(int i=0;i<60;i++){g.Submit(1,new InputCommand{sequence=2+i,moveX=1});g.Step();}
        Check(g.State.ball.mode=="ground"&&Flat(g.State.ball.position-new V3(11,0,-8))<1f&&a.position.x>14,"If the caster moves away, the ball waits on the cast spot (ball x="+g.State.ball.position.x.ToString("0.0")+")");
        g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(11,0,-12);b.position=new V3(11,0,0);
        g.State.ball=new BallState{mode="held",owner=2,holdLeft=GameSimulation.HoldSeconds};
        g.Submit(1,new InputCommand{sequence=1,skill=true});g.Step();
        Check(g.State.ball.owner==2&&g.State.fieldId==1&&!g.State.fieldStole,"Gravity field out of range still goes on cooldown but steals nothing");
        g.Submit(1,new InputCommand{sequence=2,skill=true});g.Step();
        Check(g.State.fieldId==1,"Gravity field cooldown blocks a second cast");
    }
    static void CheckHoldTime()
    {
        var g=Ready();var a=g.Player(1);a.position=new V3(11,0,-10);
        g.State.ball=new BallState{mode="ground",position=new V3(11,.4f,-10)};g.Step();
        Check(g.State.ball.owner==1&&Math.Abs(g.State.ball.holdLeft-5)<.05f,"Picked-up ball explodes after 5 seconds, not 10");
        for(int i=0;i<300;i++)g.Step();
        Check(a.hp==1&&g.State.ball.mode=="respawning","Ball held for 5 seconds explodes");
    }
    static void CheckSmoothLock()
    {
        // A dodging target: the ball must keep a smooth heading (no direction snap above 25 degrees per tick).
        var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(0,6,-10);b.position=new V3(0,6,6);
        g.State.ball=new BallState{mode="held",owner=1,holdLeft=5};
        g.Submit(1,new InputCommand{sequence=1,yaw=30,throwBall=true,cameraPosition=new V3(-1.5f,7.5f,-14)});g.Step();
        Check(g.State.ball.target==2&&V3.Dot(g.State.ball.velocity.Normalized,V3.Forward(30))>.98f,"Locked throw leaves along the look direction");
        float worst=1;V3 last=g.State.ball.velocity.Normalized;
        for(int i=0;i<90&&g.State.ball.mode=="flying";i++)
        {
            b.position=new V3((float)Math.Sin(i*.12f)*2.5f,6,6);a.position.y=b.position.y=6;a.verticalSpeed=b.verticalSpeed=0;g.Step();
            if(g.State.ball.mode!="flying")break;
            V3 now=g.State.ball.velocity.Normalized;worst=Math.Min(worst,V3.Dot(last,now));last=now;
        }
        Check(worst>(float)Math.Cos(25*Math.PI/180),"Lock-on follows a dodging target without sharp snaps (worst turn cos="+worst+")");
    }
    static void CheckTimedRoll()
    {
        // rollAt: seconds before impact the defender presses roll (-1 = never rolls).
        foreach(var (rollAt,dodges) in new[]{(-1f,false),(.5f,false),(.4f,false),(.2f,true),(.1f,true)})
        {
            var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(11,0,-10);b.position=new V3(11,0,6);
            g.State.ball=new BallState{mode="held",owner=1,holdLeft=5};
            g.Submit(1,new InputCommand{sequence=1,yaw=0,throwBall=true,cameraPosition=new V3(11,1.6f,-13)});g.Step();
            bool locked=g.State.ball.target==2;float speed=14+14*g.State.ball.power;bool rolled=false;
            for(int i=0;i<150&&g.State.ball.mode=="flying";i++)
            {
                float left=(b.position+new V3(0,1,0)-g.State.ball.position).Length/speed;
                if(!rolled&&rollAt>0&&left<=rollAt){rolled=true;g.Submit(2,new InputCommand{sequence=1,yaw=180,moveX=1,dash=true});}
                g.Step();
            }
            bool hit=b.hp==1;
            Check(locked&&hit!=dodges&&(b.dodgeCount==1)==(dodges),"Roll "+(rollAt<0?"never":rollAt+" s before impact")+(dodges?" dodges":" still gets hit")+" (hp="+b.hp+", dodges="+b.dodgeCount+")");
        }
    }
    static void CheckFarRollTracked()
    {
        // 20 m throw on an open lane: rolling a full second early, then strafing, must not shake off the lock.
        foreach(float dir in new[]{1f,-1f})
        {
            var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(-8,0,-12.5f);b.position=new V3(12,0,-12.5f);
            g.State.ball=new BallState{mode="held",owner=1,holdLeft=5};
            g.Submit(1,new InputCommand{sequence=1,yaw=90,throwBall=true,cameraPosition=new V3(-11,1.6f,-12.5f)});g.Step();
            bool rolled=false;
            for(int i=0;i<200&&g.State.ball.mode=="flying"&&b.hp==2;i++)
            {
                float left=(b.position+new V3(0,1,0)-g.State.ball.position).Length/14;
                if(!rolled&&left<=1f){rolled=true;g.Submit(2,new InputCommand{sequence=1,yaw=270,moveZ=dir,dash=true});}
                else if(rolled)g.Submit(2,new InputCommand{sequence=2+i,yaw=270,moveZ=dir});
                g.Step();
            }
            Check(b.hp==1,"A far ball keeps tracking an early roll plus strafe (dir="+dir+")");
        }
    }
    static void CheckWallCling()
    {
        // East boundary: its inner face is at x=23.5. Jump, then roll into it.
        foreach(float yaw in new[]{270f,90f})
        {
            var g=Ready();var a=g.Player(1);a.position=new V3(21.3f,0,-18);
            g.Submit(1,new InputCommand{sequence=1,yaw=yaw,jump=true});g.Step();g.Step();
            g.Submit(1,new InputCommand{sequence=2,yaw=yaw,moveX=1,dash=true});
            for(int i=0;i<12&&a.clingLeft<=0;i++)g.Step();
            Check(a.clingLeft>0&&!a.grounded&&a.wallNormal.x<-.9f&&a.position.y>.8f,"An airborne roll into a wall grabs it (yaw="+yaw+", y="+a.position.y.ToString("0.00")+")");
            float heldY=a.position.y;for(int i=0;i<10;i++)g.Step();
            Check(a.clingLeft>0&&a.position.y>heldY-.1f,"The wall holds the player up while clinging (y="+a.position.y.ToString("0.00")+")");
            float x=a.position.x;
            g.Submit(1,new InputCommand{sequence=3,yaw=yaw,dash=true});g.Step();
            Check(a.clingLeft==0&&a.wallDashing&&a.wallDashCount==1&&a.dashDirection.x<-.3f&&a.verticalSpeed>0,"Rolling again launches off the wall, away from it (yaw="+yaw+")");
            for(int i=0;i<10;i++)g.Step();
            Check(a.position.x<x-2.5f,"The wall dash covers ground fast (moved "+(x-a.position.x).ToString("0.0")+" m)");
        }
        var game=Ready();var p=game.Player(1);p.position=new V3(21.3f,0,-18);
        game.Submit(1,new InputCommand{sequence=1,moveX=1,dash=true});for(int i=0;i<20;i++)game.Step();
        Check(p.clingLeft==0&&p.grounded&&p.wallClings==0,"A grounded roll into a wall does not grab it");
        game=Ready();p=game.Player(1);p.position=new V3(21.3f,0,-18);
        game.Submit(1,new InputCommand{sequence=1,jump=true});game.Step();game.Step();
        game.Submit(1,new InputCommand{sequence=2,moveX=1,dash=true});
        for(int i=0;i<12&&p.clingLeft<=0;i++)game.Step();
        bool clung=p.clingLeft>0;
        for(int i=0;i<120&&!p.grounded;i++)game.Step();
        Check(clung&&p.grounded&&p.clingLeft==0&&p.wallClings==0,"Not launching lets the player drop off the wall and land");
    }
    static void CheckThrowCancel()
    {
        var g=Ready();var a=g.Player(1);a.position=new V3(0,0,-12);g.Player(2).position=new V3(18,0,18);
        g.State.ball=new BallState{mode="held",owner=1,holdLeft=5};
        for(int i=1;i<30;i++){g.Submit(1,new InputCommand{sequence=i,yaw=180,charge=true});g.Step();}
        Check(a.charging&&a.charge>.3f,"Holding left click charges the throw");
        g.Submit(1,new InputCommand{sequence=30,yaw=180,charge=true,cancel=true});g.Step();
        Check(!a.charging&&a.charge==0&&a.cancelCount==1&&g.State.ball.owner==1,"Right click cancels the charge and keeps the ball");
        for(int i=31;i<40;i++){g.Submit(1,new InputCommand{sequence=i,yaw=180,charge=true});g.Step();}
        Check(a.charge==0,"Still holding left click after a cancel does not charge again");
        g.Submit(1,new InputCommand{sequence=40,yaw=180,throwBall=true});g.Step();
        Check(g.State.ball.mode=="held"&&g.State.ball.owner==1&&a.throwCount==0,"Releasing after a cancel throws nothing");
        for(int i=41;i<50;i++){g.Submit(1,new InputCommand{sequence=i,yaw=180,charge=true});g.Step();}
        g.Submit(1,new InputCommand{sequence=50,yaw=180,throwBall=true});g.Step();
        Check(g.State.ball.mode=="flying"&&a.throwCount==1,"The next press and release throws normally");
    }
    static void CheckRallyHeat()
    {
        var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(-18,0,-18);b.position=new V3(18,0,18);
        int seq=0;var speeds=new List<float>();var heats=new List<int>();
        for(int i=0;i<9;i++)
        {
            int id=i%2==0?1:2;var p=g.Player(id);
            g.State.ball=new BallState{mode="held",owner=id,holdLeft=5};
            // Facing away from the rival: a free throw, so heat is read straight from the launch speed.
            g.Submit(id,new InputCommand{sequence=++seq,yaw=id==1?225:45,throwBall=true});g.Step();
            speeds.Add(g.State.ball.velocity.Length);heats.Add(g.State.ball.heat);
        }
        Check(g.State.rally==8&&string.Join(",",heats)=="0,0,0,1,1,2,2,3,3","Alternating throws build rally heat ("+string.Join(",",heats)+")");
        Check(speeds[8]>speeds[0]*1.25f,"A max-heat ball flies faster ("+speeds[0].ToString("0.0")+" -> "+speeds[8].ToString("0.0")+")");
        g.State.ball=new BallState{mode="held",owner=1,holdLeft=5};
        g.Submit(1,new InputCommand{sequence=++seq,yaw=225,throwBall=true});g.Step();
        Check(g.State.rally==8,"Throws only count when the thrower alternates");
        g.State.ball=new BallState{mode="flying",thrower=1,position=b.position+new V3(0,1.05f,-1.5f),velocity=new V3(0,0,25)};
        for(int i=0;i<10;i++)g.Step();
        Check(b.hp==1&&g.State.rally==0&&g.State.rallyThrower==0,"A hit ends the rally");
        Check(GameSimulation.HeatLevel(2)==0&&GameSimulation.HeatLevel(3)==1&&GameSimulation.HeatLevel(7)==3&&GameSimulation.HeatLevel(40)==3,"Heat levels step at rallies 3, 5 and 7");
    }
    static void CheckBounce()
    {
        // Free ball into the east boundary (face x=23.5): it rebounds instead of dropping dead.
        var g=Ready();g.Player(1).position=new V3(-18,0,-18);g.Player(2).position=new V3(-18,0,18);
        int bounces=g.State.bounceId;
        g.State.ball=new BallState{mode="flying",thrower=1,position=new V3(19,1.6f,-9.5f),velocity=new V3(26,0,0)};
        for(int i=0;i<20&&g.State.ball.mode=="flying";i++)g.Step();
        var ball=g.State.ball;
        Check(ball.mode=="falling"&&ball.velocity.x< -6&&g.State.bounceId==bounces+1,"A wall hit bounces the ball back (vx="+ball.velocity.x.ToString("0.0")+")");
        float hitX=ball.position.x;bool hopped=false;float lowest=10;int floorHits=0;bool wasDown=false;
        for(int i=0;i<240&&ball.mode=="falling";i++)
        {
            g.Step();ball=g.State.ball;lowest=Math.Min(lowest,ball.position.y);
            if(wasDown&&ball.velocity.y>0){hopped=true;floorHits++;}
            wasDown=ball.velocity.y<0;
        }
        Check(ball.mode=="ground"&&ball.position.x<hitX-1.5f&&lowest>=ArenaMap.BallRadius-.001f,"The rebound carries the ball back into the court before it settles (x="+ball.position.x.ToString("0.0")+")");
        Check(hopped&&floorHits==1,"The ball hops off the floor exactly once ("+floorHits+")");
        // Player hit: the ball pops back off the body toward the thrower's side.
        g=Ready();var b=g.Player(2);g.Player(1).position=new V3(11,0,-8);b.position=new V3(11,0,0);
        g.State.ball=new BallState{mode="flying",thrower=1,position=new V3(11,1.05f,-2.5f),velocity=new V3(0,0,25)};
        for(int i=0;i<10&&g.State.ball.mode=="flying";i++)g.Step();
        Check(b.hp==1&&g.State.ball.mode=="falling"&&g.State.ball.velocity.z< -1&&g.State.ball.velocity.y>0,"A straight body hit pops the ball back a little (vz="+g.State.ball.velocity.z.ToString("0.0")+")");
        // Curved throw: aimed 40 degrees to the right of a target 14 m away, it hooks left into the body and
        // glances off further left (the way the curve was bending), not back to the thrower.
        g=Ready();var a=g.Player(1);b=g.Player(2);a.position=new V3(0,6,-10);b.position=new V3(0,6,4);
        g.State.ball=new BallState{mode="held",owner=1,holdLeft=5};a.charge=1;
        g.Submit(1,new InputCommand{sequence=1,yaw=40,throwBall=true,cameraPosition=new V3(-2.5f,7.5f,-13.5f)});g.Step();
        bool curveLocked=g.State.ball.target==2;
        for(int i=0;i<120&&g.State.ball.mode=="flying";i++){a.position.y=b.position.y=6;a.verticalSpeed=b.verticalSpeed=0;g.Step();}
        V3 glance=g.State.ball.velocity;
        Check(curveLocked&&b.hp==1&&glance.x< -4&&Math.Abs(glance.x)>Math.Abs(glance.z),"A curved hit glances off along the curve (v="+glance.x.ToString("0.0")+","+glance.z.ToString("0.0")+")");
        // A slow loose ball rolling into a wall just stops against it.
        g=Ready();g.Player(1).position=new V3(-18,0,-18);g.Player(2).position=new V3(-18,0,18);
        g.State.ball=new BallState{mode="falling",position=new V3(22.6f,.4f,-9.5f),velocity=new V3(2.5f,0,0),bounces=2};
        for(int i=0;i<30;i++)g.Step();
        Check(g.State.ball.position.x<=23.5f-ArenaMap.BallRadius+.01f&&g.State.ball.position.x>22.5f,"A slow loose ball stops against a wall without bouncing");
    }
    static void CheckShockwave()
    {
        // Point-blank: thrower 3 m away. Both get blasted apart, the victim harder.
        var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(11,0,-3);b.position=new V3(11,0,0);
        int shocks=g.State.shockId;
        g.State.ball=new BallState{mode="flying",thrower=1,position=new V3(11,1.05f,-1.8f),velocity=new V3(0,0,25)};
        for(int i=0;i<6&&g.State.ball.mode=="flying";i++)g.Step();
        Check(b.hp==1&&g.State.shockId==shocks+1&&b.knockLeft>0&&a.knockLeft>0,"A point-blank hit sends out a shockwave");
        for(int i=0;i<60;i++)g.Step();
        Check(b.position.z>2.5f&&a.position.z< -3.8f&&a.position.z>b.position.z-12,"The shockwave throws the victim back and shoves the thrower ("+a.position.z.ToString("0.0")+" / "+b.position.z.ToString("0.0")+")");
        Check(b.grounded&&a.grounded&&b.knockLeft==0,"Both land after the blast");
        // Far hit: no shockwave.
        g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(11,0,-12);b.position=new V3(11,0,0);shocks=g.State.shockId;
        g.State.ball=new BallState{mode="flying",thrower=1,position=new V3(11,1.05f,-1.8f),velocity=new V3(0,0,25)};
        for(int i=0;i<6&&g.State.ball.mode=="flying";i++)g.Step();
        Check(b.hp==1&&g.State.shockId==shocks&&b.knockLeft==0,"A long-range hit makes no shockwave");
        // The blast cannot push a player through a wall (east boundary face x=23.5).
        g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(19,0,-9.5f);b.position=new V3(22,0,-9.5f);
        g.State.ball=new BallState{mode="flying",thrower=1,position=new V3(20.6f,1.05f,-9.5f),velocity=new V3(25,0,0)};
        for(int i=0;i<60;i++)g.Step();
        Check(b.position.x<=23.5f-ArenaMap.PlayerRadius+.01f&&b.hp==1,"The blast stops at walls");
    }
    // 2 vs 2: room lobby, teams, passes to a teammate, team elimination and the two-ball option.
    static GameSimulation Four(int balls=1)
    {
        var g=new GameSimulation(7);for(int id=1;id<=4;id++)g.AddPlayer(id,"P"+id);
        g.LobbyCommand(1,"balls",0,balls,null);
        for(int id=2;id<=4;id++)g.LobbyCommand(id,"ready",0,1,null);
        g.LobbyCommand(1,"start",0,0,null);for(int i=0;i<182;i++)g.Step();return g;
    }
    static void CheckTeams()
    {
        var g=new GameSimulation(7);
        for(int id=1;id<=4;id++)Check(g.AddPlayer(id,"P"+id),"Player "+id+" joins the room");
        Check(!g.AddPlayer(5,"P5"),"A fifth player is refused");
        Check(g.TeamCount(1)==2&&g.TeamCount(2)==2&&g.State.hostId==1,"Players fill both teams two by two; the first player hosts");
        g.LobbyCommand(2,"start",0,0,null);Check(g.State.phase=="waiting","Only the host can start");
        g.LobbyCommand(1,"start",0,0,null);Check(g.State.phase=="waiting","The match waits until everyone else is ready");
        g.LobbyCommand(2,"team",0,1,null);Check(g.Player(2).team==2,"A full team takes nobody else");
        g.LobbyCommand(1,"move",4,2,null);Check(g.Player(4).team==2&&g.TeamCount(2)==2,"The host cannot overfill a team");
        g.LobbyCommand(1,"balance",0,0,null);Check(g.TeamCount(1)==2&&g.TeamCount(2)==2,"Balancing keeps two per team");
        g.Player(1).rankPoints=900;g.Player(2).rankPoints=100;g.Player(3).rankPoints=500;g.Player(4).rankPoints=400;
        g.LobbyCommand(1,"balance",0,0,null);
        Check(g.Player(1).team==g.Player(2).team&&g.Player(3).team==g.Player(4).team&&g.Player(1).team!=g.Player(3).team,"Rank balance pairs the best with the weakest");
        g.LobbyCommand(3,"chat",0,0,"  hello <b>team</b>  ");
        Check(g.State.chat.Length==1&&g.State.chat[0].text=="hello bteam/b","Chat is trimmed and markup is stripped");
        Check(g.LobbyCommand(3,"kick",4,0,null)==0&&g.LobbyCommand(1,"kick",4,0,null)==4,"Only the host can kick");
        g.RemovePlayer(1);Check(g.State.hostId==2,"Host passes on when the host leaves");

        g=Four();
        Check(g.State.phase=="playing"&&g.Balls().Length==1,"A 2 vs 2 match starts with one ball");
        Check(!g.AddPlayer(9,"LATE"),"Nobody joins in the middle of a match");
        var a1=g.Player(1);PlayerState a2=null,b1=null,b2=null;
        foreach(var p in g.State.players){if(p!=a1&&p.team==a1.team)a2=p;else if(p.team!=a1.team){if(b1==null)b1=p;else b2=p;}}
        Check(a2!=null&&b1!=null&&b2!=null,"Two players on each team");
        Check(Math.Abs(a1.position.x-a2.position.x)>5,"Teammates spawn apart");
        // Pass: a free throw that reaches a teammate is caught by them, no damage.
        a1.position=new V3(11,0,-12);a2.position=new V3(11,0,-6);b1.position=new V3(-18,0,20);b2.position=new V3(-16,0,20);
        g.State.ball=new BallState{mode="flying",thrower=a1.id,position=new V3(11,1.1f,-11),velocity=new V3(0,0,20)};
        for(int i=0;i<30&&g.State.ball.mode=="flying";i++)g.Step();
        Check(g.State.ball.mode=="held"&&g.State.ball.owner==a2.id&&a2.hp==2&&a1.passCount==1,"Hitting a teammate passes the ball");
        // Lock-on ignores the teammate standing in front and picks the rival.
        a1.position=new V3(11,0,-12);a2.position=new V3(11,0,-9);b1.position=new V3(11,0,-4);
        g.State.ball=new BallState{mode="held",owner=a1.id,holdLeft=5};
        g.Submit(a1.id,new InputCommand{sequence=50,yaw=0,throwBall=true,cameraPosition=new V3(11,1.6f,-15)});g.Step();
        Check(g.State.ball.target==b1.id,"Lock-on never picks a teammate");
        // Lock-on is fixed when the charge starts: a rival who drifts into the screen centre does not steal it.
        a1.position=new V3(11,0,-12);b1.position=new V3(11,0,-4);b2.position=new V3(15,0,-4);
        g.State.ball=new BallState{mode="held",owner=a1.id,holdLeft=5};
        g.Submit(a1.id,new InputCommand{sequence=60,yaw=0,charge=true,cameraPosition=new V3(11,1.6f,-15)});g.Step();
        Check(a1.charging&&a1.lockTarget==b1.id,"Charging fixes the lock on the rival in the centre");
        b1.position=new V3(14,0,-4);b2.position=new V3(11,0,-4);
        g.Submit(a1.id,new InputCommand{sequence=61,yaw=0,charge=true,cameraPosition=new V3(11,1.6f,-15)});g.Step();
        g.Submit(a1.id,new InputCommand{sequence=62,yaw=0,throwBall=true,cameraPosition=new V3(11,1.6f,-15)});g.Step();
        Check(g.State.ball.target==b1.id&&a1.lockTarget==0,"The throw goes to the fixed lock, not the new centre");
        // One rival out: the round goes on until the whole team is out.
        g.State.ball=new BallState{mode="ground",position=new V3(-20,.4f,-20)};
        b1.hp=1;b1.invulnerableLeft=0;b1.position=new V3(11,0,-4);a1.position=new V3(11,0,-12);
        g.State.ball=new BallState{mode="flying",thrower=a1.id,position=new V3(11,1.1f,-6),velocity=new V3(0,0,25)};
        for(int i=0;i<20&&g.State.ball.mode=="flying";i++)g.Step();
        Check(b1.hp==0&&g.State.phase=="playing"&&a1.koCount==1&&a1.hitCount==1,"One rival out does not end the round");
        b2.hp=1;b2.invulnerableLeft=0;b2.position=new V3(11,0,4);a1.position=new V3(11,0,-3);a1.invulnerableLeft=1;
        g.State.ball=new BallState{mode="flying",thrower=a1.id,position=new V3(11,1.1f,2),velocity=new V3(0,0,25)};
        for(int i=0;i<20&&g.State.ball.mode=="flying";i++)g.Step();
        Check(g.State.phase=="roundOver"&&(a1.team==1?g.State.winsA:g.State.winsB)==1&&a2.wins==1,"Knocking out the whole team wins the round for both teammates");
        // A whole team leaving sends the room back to the lobby.
        g.RemovePlayer(b1.id);g.RemovePlayer(b2.id);Check(g.State.phase=="waiting","The room goes back to the lobby when a team is empty");

        g=Four(2);
        Check(g.Balls().Length==2&&g.State.ball2.mode=="ground"&&(g.State.ball.position-g.State.ball2.position).Length>1,"Two-ball rooms spawn a second ball elsewhere");
        a1=g.State.players[0];
        g.State.ball=new BallState{mode="held",owner=a1.id,holdLeft=5};
        g.State.ball2=new BallState{mode="ground",position=a1.position+new V3(0,.4f,0)};
        for(int i=0;i<5;i++)g.Step();
        Check(g.State.ball2.mode=="ground","A player holds one ball at a time");
    }
    // Two maps: both keep every spawn valid; the host picks the map; map 2's ramps and steps can be climbed.
    static void CheckMaps()
    {
        for(int m=0;m<ArenaMap.Layouts.Length;m++)
        {
            ArenaMap.Use(m);string name=ArenaMap.Layouts[m].key;
            bool spawnsOk=true;
            foreach(var b in ArenaMap.BallSpawns)
                foreach(var box in ArenaMap.Boxes)
                {
                    V3 lo=box.Min,hi=box.Max;
                    if(b.x>lo.x-ArenaMap.BallRadius&&b.x<hi.x+ArenaMap.BallRadius&&b.z>lo.z-ArenaMap.BallRadius&&b.z<hi.z+ArenaMap.BallRadius&&b.y-ArenaMap.BallRadius<hi.y-.01f)spawnsOk=false;
                }
            Check(spawnsOk,name+": no ball spawn is inside a building");
            bool teamOk=true;
            for(int team=1;team<=2;team++)for(int slot=0;slot<2;slot++)
            {V3 sp=ArenaMap.Spawn(team,slot,2);teamOk&=Math.Abs(ArenaMap.GroundUnder(sp.x,sp.z,sp.y+.1f)-sp.y)<.05f;}
            Check(teamOk,name+": all four player spawns stand on the base balcony");
        }
        ArenaMap.Use(1);
        Check(!ArenaMap.Clear(new V3(0,1.35f,-5),new V3(0,1.05f,5)),"Rooftop: the water tower blocks the straight line through the centre");
        var climber=new PlayerState{position=new V3(-17,0,-18),grounded=true};
        for(int i=0;i<150;i++)GameSimulation.Locomote(climber,new V3(0,0,8f/60),1f/60,false);
        Check(climber.position.y>2.3f&&climber.position.z>-10,"Rooftop: the catwalk ramp leads up to 2.4 m");
        var walker=new PlayerState{position=new V3(9,0,1),grounded=true};
        for(int i=0;i<60;i++)GameSimulation.Locomote(walker,new V3(8f/60,0,0),1f/60,false);
        Check(walker.position.y>1.3f,"Rooftop: the machine deck steps are walked up without jumping");
        ArenaMap.Use(0);

        var g=new GameSimulation(5);g.AddPlayer(1,"H");g.AddPlayer(2,"G");
        g.LobbyCommand(2,"map",0,1,null);Check(g.State.map==0,"Only the host picks the map");
        g.LobbyCommand(1,"map",0,1,null);Check(g.State.map==1&&ArenaMap.Current==1&&g.State.mapChoice==1,"The host's map shows in the lobby at once");
        g.LobbyCommand(2,"ready",0,1,null);g.LobbyCommand(1,"start",0,0,null);
        Check(g.State.phase!="waiting"&&ArenaMap.Current==1,"The match is played on the picked map");
        g=new GameSimulation(9);g.AddPlayer(1,"H");g.AddPlayer(2,"G");
        Check(ArenaMap.Current==0,"A new room starts on the harbor map");
        g.LobbyCommand(1,"map",0,-1,null);g.LobbyCommand(2,"ready",0,1,null);g.LobbyCommand(1,"start",0,0,null);
        Check(g.State.mapChoice==-1&&g.State.map>=0&&g.State.map<ArenaMap.Layouts.Length&&ArenaMap.Current==g.State.map,"Random map picks one of the maps at the start");
        ArenaMap.Use(0);
        g=new GameSimulation(11);g.AddPlayer(1,"H");g.AddPlayer(2,"G");
        Check(g.State.ballSkin==0,"A new room plays with the classic ball");
        g.LobbyCommand(2,"skin",0,3,null);Check(g.State.ballSkin==0,"Only the host picks the ball model");
        g.LobbyCommand(1,"skin",0,4,null);Check(g.State.ballSkin==4,"The host's ball model is shown to the room");
        g.LobbyCommand(1,"skin",0,GameSimulation.BallSkins,null);g.LobbyCommand(1,"skin",0,-1,null);Check(g.State.ballSkin==4,"Ball models out of range are ignored");
        g.LobbyCommand(2,"ready",0,1,null);g.LobbyCommand(1,"start",0,0,null);g.LobbyCommand(1,"skin",0,1,null);
        Check(g.State.ballSkin==4,"The ball model cannot change during a match");
    }
    // 1 vs 1 and 2 vs 1 rooms start and play like 2 vs 2.
    static void CheckUnevenTeams()
    {
        var g=new GameSimulation(21);g.AddPlayer(1,"A");g.AddPlayer(2,"B");g.AddPlayer(3,"C");
        Check(g.TeamCount(1)==2&&g.TeamCount(2)==1,"Three players join as 2 vs 1");
        g.LobbyCommand(2,"ready",0,1,null);g.LobbyCommand(3,"ready",0,1,null);g.LobbyCommand(1,"start",0,0,null);
        Check(g.State.phase=="countdown","A 2 vs 1 room starts");
        for(int i=0;i<200;i++)g.Step();
        Check(g.State.phase=="playing","A 2 vs 1 room reaches play");
        var a=g.Player(1).position;var b=g.Player(3).position;
        Check(Math.Abs(a.x-b.x)+Math.Abs(a.z-b.z)>1,"2 vs 1 players do not share a spawn");
        g=new GameSimulation(22);g.AddPlayer(1,"A");g.AddPlayer(2,"B");
        g.LobbyCommand(2,"ready",0,1,null);g.LobbyCommand(1,"start",0,0,null);for(int i=0;i<200;i++)g.Step();
        Check(g.State.phase=="playing","A 1 vs 1 room reaches play");
        ArenaMap.Use(0);
    }
    static void CheckRoomCapacity()
    {
        var g=new GameSimulation(7);g.AddPlayer(1,"A");g.AddPlayer(2,"B");
        g.LobbyCommand(2,"capacity",0,2,null);Check(g.State.capacity==4,"Only the host changes the room size");
        g.LobbyCommand(1,"capacity",0,2,null);Check(g.State.capacity==2&&!g.AddPlayer(3,"C"),"A 2-player room refuses a third player");
        g.LobbyCommand(1,"capacity",0,1,null);Check(g.State.capacity==2,"Room size never goes below 2");
        g.LobbyCommand(1,"capacity",0,3,null);Check(g.AddPlayer(3,"C")&&!g.AddPlayer(4,"D"),"A 3-player room takes exactly three");
        g.LobbyCommand(1,"capacity",0,2,null);Check(g.State.capacity==3,"Room size never drops below the players already in it");
        g.LobbyCommand(1,"capacity",0,9,null);Check(g.State.capacity==4,"Room size is at most 4");
    }
    static void CheckWallGrab()
    {
        // Airborne next to the arena edge, roll on cooldown: pressing roll toward the wall grabs it.
        var g=Ready();var p=g.Player(1);g.Player(2).position=new V3(-10,0,10);
        p.position=new V3(ArenaMap.HalfX-.9f,2.5f,0);p.grounded=false;p.verticalSpeed=0;p.dashCooldown=1;
        g.Submit(1,new InputCommand{sequence=1,yaw=90,moveX=1,dash=true});g.Step();
        Check(p.clingLeft>0&&p.wallClings==1,"Roll pressed in the air near a wall grabs it even on roll cooldown (cling="+p.clingLeft+" x="+p.position.x+")");
        g.Submit(1,new InputCommand{sequence=2,yaw=270,dash=true});g.Step();
        Check(p.wallDashing&&p.wallCooldown>0,"Wall dash starts the wall-grab cooldown");
        p.position=new V3(ArenaMap.HalfX-.9f,2.5f,0);p.grounded=false;p.dashLeft=0;p.wallDashing=false;
        Check(!GameSimulation.GrabWall(p,new V3(1,0,0)),"No new wall grab right after a wall dash");
        p.wallCooldown=0;Check(GameSimulation.GrabWall(p,new V3(1,0,0)),"Wall grab works again after the cooldown");
    }
    static GameSimulation Ready(){var g=new GameSimulation(42);g.AddPlayer(1,"CYAN");g.AddPlayer(2,"CORAL");g.LobbyCommand(2,"ready",0,1,null);g.LobbyCommand(1,"start",0,0,null);for(int i=0;i<182;i++)g.Step();return g;}
    // The v4 map is built on these movement facts (ArtSource/MapDesign/arena-v4-measured.png).
    static void CheckDesignRules()
    {
        // Jump reach: a running jump lands on a 1.4 m half wall but never on the 2.4 m bridge.
        bool onHalfWall=false;
        for(float start=-15;start<-11;start+=.1f)
        {
            var p=new PlayerState{position=new V3(-6,0,start),grounded=true};
            for(int i=0;i<60&&!onHalfWall;i++){ArenaMap.Move(p,new V3(0,0,8f/60),1f/60,i==0);onHalfWall=p.grounded&&Math.Abs(p.position.y-1.4f)<.01f;}
            if(onHalfWall)break;
        }
        Check(onHalfWall,"A running jump lands on a 1.4 m half wall");
        float highest=0;
        for(float start=-6;start<-2.5f;start+=.1f)
        {
            var p=new PlayerState{position=new V3(-6,0,start),grounded=true};
            for(int i=0;i<60;i++){ArenaMap.Move(p,new V3(0,0,8f/60),1f/60,i==0);if(p.grounded)highest=Math.Max(highest,p.position.y);}
        }
        Check(highest<.01f,"No jump reaches the 2.4 m bridge: only the ramps lead up (highest landing="+highest+")");
        // Lock-on: the throw line runs from hand 1.35 m to chest 1.05 m, so a 1.4 m half wall breaks it.
        var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(-6,0,-12);b.position=new V3(-6,0,-7.5f);
        g.State.ball=new BallState{mode="held",owner=1,holdLeft=5};
        g.Submit(1,new InputCommand{sequence=1,yaw=0,throwBall=true,cameraPosition=new V3(-5.4f,1.75f,-16.2f)});g.Step();
        Check(g.State.ball.target==0,"A 1.4 m half wall blocks lock-on");
        V3 spawnA=ArenaMap.Spawn(1),spawnB=ArenaMap.Spawn(2);
        Check(!ArenaMap.Clear(spawnA+new V3(0,1.35f,0),spawnB+new V3(0,1.05f,0))&&!ArenaMap.Clear(spawnB+new V3(0,1.35f,0),spawnA+new V3(0,1.05f,0)),"The two spawns cannot see each other");
        // Every ball spawn rests on something players can reach.
        foreach(var spawn in ArenaMap.BallSpawns)
        {
            float floor=ArenaMap.BallFloor(spawn.x,spawn.z,spawn.y,out bool standable,out _);
            Check(standable&&Math.Abs(floor-(spawn.y-.05f))<.06f,"Ball spawn ("+spawn.x+","+spawn.z+") sits on a reachable surface");
        }
    }
    static void Check(bool ok,string message){if(!ok)throw new Exception("FAIL: "+message);passed++;Console.WriteLine("PASS "+message);}
}

internal static class NetworkSmokeTest
{
    internal static async Task<int> Run()
    {
        // Exercise actual framed TCP connections, independent server tick, full-room rejection and disconnect.
        var probe=new TcpListener(IPAddress.Loopback,0);probe.Start();int port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(12));
        Task server=new DodgeballServer(port).Run(stop.Token);
        using var first=new TcpClient();using var second=new TcpClient();using var third=new TcpClient();
        try
        {
            await first.ConnectAsync(IPAddress.Loopback,port);await second.ConnectAsync(IPAddress.Loopback,port);
            await Send(first,new Packet{type="hello",name="TEST A"});await Send(second,new Packet{type="hello",name="TEST B"});
            Packet a=await Read(first,stop.Token),b=await Read(second,stop.Token);
            if(a.localId==b.localId||a.world.players.Length!=2||b.world.players.Length!=2)throw new Exception("Two clients were not assigned distinct players");
            // Room lobby: the guest readies up, the host (first player) starts the match.
            await Send(second,new Packet{type="lobby",command="ready",value=1});
            do{a=await Read(first,stop.Token);}while(!a.world.players.All(p=>p.id==a.world.hostId||p.ready));
            await Send(first,new Packet{type="lobby",command="start"});
            do{a=await Read(first,stop.Token);}while(a.world.phase!="playing");
            await third.ConnectAsync(IPAddress.Loopback,port);Packet rejected=await Read(third,stop.Token);
            if(rejected.type!="error")throw new Exception("A client joining mid-match should be rejected");
            float before=a.world.players.First(p=>p.id==a.localId).position.x;
            byte[] frame=WireProtocol.Frame(JsonSerializer.Serialize(new Packet{type="input",input=new InputCommand{sequence=1,moveX=1}},DodgeballServer.Json));
            // Deliberately fragment a frame across socket writes.
            await first.GetStream().WriteAsync(frame.AsMemory(0,2));await Task.Delay(10);await first.GetStream().WriteAsync(frame.AsMemory(2));
            bool moved=false;
            for(int i=0;i<20;i++){a=await Read(first,stop.Token);if(a.world.players.First(p=>p.id==a.localId).position.x>before+.5f){moved=true;break;}}
            if(!moved)throw new Exception("Input did not move authoritative player");
            do { b=await Read(second,stop.Token); } while(b.world.tick<a.world.tick);
            bool same=b.world.players.First(p=>p.id==a.localId).position.x>before+.5f;
            if(!same)throw new Exception("Opponent did not receive movement");
            second.Close();do{a=await Read(first,stop.Token);}while(a.world.phase!="waiting");
            Console.WriteLine("PASS: two sockets, lobby ready/start, independent server, fragmented frames, replicated movement, mid-match rejection, disconnect");
            return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{stop.Cancel();await server;}
    }
    static async Task Send(TcpClient c,Packet p){await c.GetStream().WriteAsync(WireProtocol.Frame(JsonSerializer.Serialize(p,DodgeballServer.Json)));}
    static async Task<Packet> Read(TcpClient c,CancellationToken ct){return JsonSerializer.Deserialize<Packet>(await WireProtocol.ReadAsync(c.GetStream(),ct),DodgeballServer.Json);}
}

internal static class LanSmokeTest
{
    internal static async Task<int> Run()
    {
        using var portProbe=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        int discoveryPort=((IPEndPoint)portProbe.Client.LocalEndPoint).Port;portProbe.Close();
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var server=new DodgeballServer(0,"LAN_TEST",discoveryPort);
        using var browser=new LanRoomBrowser(discoveryPort);
        // A player can open the room list before any host exists (Windows may report ICMP reset).
        browser.Search(IPAddress.Loopback);await Task.Delay(150);
        Task running=server.Run(stop.Token);
        using var first=new TcpClient();using var second=new TcpClient();
        try
        {
            string nonce=Guid.NewGuid().ToString("N");
            byte[] reply=LanDiscovery.Advertisement(nonce,Guid.NewGuid().ToString("N"),"TEAM ROOM",server.ListeningPort,1,4);
            if(LanDiscovery.TryRead(reply,"wrong-query",IPAddress.Loopback,out _)||
                LanDiscovery.TryRead(new byte[600],nonce,IPAddress.Loopback,out _))throw new Exception("Malformed/stale discovery reply accepted");
            await Until(()=>browser.Rooms.Count==1);
            var room=browser.Rooms[0];
            if(room.Name!="LAN_TEST ROOM"||room.Port!=server.ListeningPort||room.Players!=0)throw new Exception("Wrong discovery metadata");
            await first.ConnectAsync(room.Address,room.Port);await second.ConnectAsync(room.Address,room.Port);
            await Until(()=>browser.Rooms.Count==1&&browser.Rooms[0].Players==2);
            second.Close();await Until(()=>browser.Rooms.Count==1&&browser.Rooms[0].Players==1);
            stop.Cancel();await running;
            await Until(()=>browser.Rooms.Count==0);
            using(var reopenedStop=new CancellationTokenSource(TimeSpan.FromSeconds(6)))
            {
                Task reopened=new DodgeballServer(0,"REOPENED",discoveryPort).Run(reopenedStop.Token);
                try{await Until(()=>browser.Rooms.Count==1&&browser.Rooms[0].Name=="REOPENED ROOM");}
                finally{reopenedStop.Cancel();await reopened;}
            }
            Console.WriteLine("PASS: LAN discovery before host startup, deduplication, TCP join, full/leave status, expiry, reopened room discovery, invalid-reply rejection");
            return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{stop.Cancel();await running;}

        async Task Until(Func<bool> condition)
        {
            var timeout=System.Diagnostics.Stopwatch.StartNew();double nextQuery=0;
            while(timeout.Elapsed.TotalSeconds<5)
            {
                if(timeout.Elapsed.TotalSeconds>=nextQuery){browser.Search(IPAddress.Loopback);nextQuery=timeout.Elapsed.TotalSeconds+.15;}
                browser.Update(false);if(condition())return;await Task.Delay(20);
            }
            throw new Exception("LAN discovery condition timed out");
        }
    }
}

// Measures how evenly snapshots arrive (target: every 50 ms = 20 Hz), with and without the 1 ms Windows timer.
internal static class TimingTest
{
    internal static async Task<int> Run()
    {
        foreach(bool fine in new[]{false,true})
        {
            using var timer=fine?HighResolutionTimer.Begin():null;
            var probe=new TcpListener(IPAddress.Loopback,0);probe.Start();int port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(10));
            Task server=new DodgeballServer(port).Run(stop.Token);
            using var client=new TcpClient();await client.ConnectAsync(IPAddress.Loopback,port);
            var clock=System.Diagnostics.Stopwatch.StartNew();var gaps=new List<double>();double last=-1;int lastTick=0,skipped=0;
            for(int i=0;i<120;i++)
            {
                if(i%10==0)await client.GetStream().WriteAsync(WireProtocol.Frame(JsonSerializer.Serialize(new Packet{type="input",input=new InputCommand{sequence=i+1}},DodgeballServer.Json)));
                string text=await WireProtocol.ReadAsync(client.GetStream(),stop.Token);
                var packet=JsonSerializer.Deserialize<Packet>(text,DodgeballServer.Json);
                double now=clock.Elapsed.TotalMilliseconds;
                if(last>=0){gaps.Add(now-last);if(packet.world.tick-lastTick!=3)skipped++;}
                last=now;lastTick=packet.world.tick;
            }
            stop.Cancel();await server;
            double mean=gaps.Average(),sd=Math.Sqrt(gaps.Average(g=>(g-mean)*(g-mean)));
            var match=new GameSimulation(1);match.AddPlayer(1,"CYAN");match.AddPlayer(2,"CORAL");var sample=new Packet{type="state",localId=1,world=match.State};
            int bytes=Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(sample,DodgeballServer.Json));
            Console.WriteLine((fine?"1 ms timer ON ":"default timer ")+$"| snapshot gap mean {mean:0.0} ms, jitter(sd) {sd:0.0} ms, min {gaps.Min():0.0}, max {gaps.Max():0.0}, gaps not exactly 3 ticks: {skipped}/{gaps.Count}, snapshot JSON {bytes} bytes");
        }
        return 0;
    }
}
