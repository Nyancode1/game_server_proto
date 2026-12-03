using System.Net;
using System.Net.Sockets;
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
            CheckRollingCatch();
            CheckFreeBallPhysics();
            CheckRamps();
            Check(ArenaMap.SegmentBox(new V3(-2,1,0),new V3(2,1,0),new V3(-.1f,0,-1),new V3(.1f,2,1),out float t)&&t<.5f,"Swept collision catches thin walls");
            var g=Ready();var a=g.Player(1);var b=g.Player(2);
            a.position=new V3(0,0,0);b.position=new V3(0,0,3);
            g.State.ball=new BallState{mode="ground",position=new V3(0,.25f,0)};g.Step();
            Check(g.State.ball.owner==1,"Pickup assigned by server");
            g.Submit(1,new InputCommand{sequence=1,yaw=40,cameraPosition=new V3(-2.7f,2,-3.2f),throwBall=true});g.Step();
            Check(g.State.ball.mode=="flying"&&g.State.ball.target==2,"Screen-edge target acquired");
            V3 first=g.State.ball.velocity;
            for(int i=0;i<20;i++)g.Step();
            Check(g.State.ball.mode!="flying" || V3.Dot(first.Normalized,g.State.ball.velocity.Normalized)<.999f,"Homing changes trajectory");
            g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(-2,0,-1);b.position=new V3(-7,0,-1);
            g.State.ball=new BallState{mode="flying",position=new V3(-2,1,-1),velocity=new V3(-28,0,0),thrower=1,target=2};
            for(int i=0;i<12;i++)g.Step();
            Check(g.State.ball.mode!="flying"&&b.hp==2,"Wall stops homing and shields opponent");
            g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(0,0,-3);b.position=new V3(0,0,1);
            g.Submit(2,new InputCommand{sequence=1,yaw=180,catchBall=true});
            g.State.ball=new BallState{mode="flying",position=new V3(0,1,-1),velocity=new V3(0,0,20),thrower=1};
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
            g=Ready();g.Submit(1,new InputCommand{sequence=1,catchBall=true});for(int i=0;i<20;i++)g.Step();
            Check(g.Player(1).stunLeft>0&&g.Player(1).stunLeft<=.35f,"Missed catch has at most 0.35 seconds of recovery");
            for(int i=0;i<24;i++)g.Step();
            Check(g.Player(1).stunLeft==0&&g.Player(1).catchCooldown<.2f,"Missed catch quickly returns movement and catch readiness");
            g=Ready();g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};
            g.Submit(1,new InputCommand{sequence=1,fake=true});g.Step();
            Check(g.State.ball.owner==1&&g.Player(1).fakeLeft>0&&g.State.ball.holdLeft<10,"Feint retains ball without resetting timer");
            Check(g.Player(1).feintCount==1&&g.Player(1).throwCount==0&&g.Player(1).fakeLeft==GameSimulation.ThrowSeconds,"Feint replicates a throw-length gesture without a projectile event");
            for(int i=0;i<30;i++)g.Step();
            Check(g.State.ball.mode=="held"&&g.State.ball.owner==1&&g.Player(1).fakeLeft==0&&g.Player(1).feintCount==1,"Feint finishes with the same held ball and one animation event");
            Check(!g.Submit(1,new InputCommand{sequence=2,moveX=float.NaN}),"Nonfinite movement rejected");
            a=new PlayerState{position=new V3(-10,0,-4),grounded=true};
            for(int i=0;i<90;i++)ArenaMap.Move(a,new V3(0,0,.08f),1f/60,false);
            Check(a.position.y>2.3f,"West ramp reaches the elevated platform");
            g=Ready();g.Player(2).hp=1;g.Player(1).position=new V3(0,0,-2);g.Player(2).position=new V3(0,0,1);
            g.State.ball=new BallState{mode="flying",position=new V3(0,1,0),velocity=new V3(0,0,28),thrower=1};
            for(int i=0;i<5;i++)g.Step();
            Check(g.State.phase=="roundOver"&&g.Player(1).wins==1,"KO advances authoritative round score");
            g.RemovePlayer(2);Check(g.State.phase=="waiting"&&g.State.players.Length==1,"Disconnect returns room to waiting");
            g=Ready();g.Player(1).position=new V3(0,0,0);g.Player(2).position=new V3(0,0,-5);
            g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};
            g.Submit(1,new InputCommand{sequence=1,yaw=0,cameraPosition=new V3(0,1.5f,-4),throwBall=true});g.Step();
            Check(g.State.ball.target==0&&Math.Abs(g.State.ball.velocity.x)<.001f,"Off-screen opponent does not acquire a lock");
            g=Ready();g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};
            for(int i=1;i<80;i++){g.Submit(1,new InputCommand{sequence=i,charge=true});g.Step();}
            g.Submit(1,new InputCommand{sequence=81,throwBall=true});g.Step();
            Check(g.State.ball.power>.99f&&g.State.ball.velocity.Length>27.5f,"Charged release increases ball speed before free-flight drag");
            g=Ready();g.Player(1).position=new V3(-2.8f,0,-1);
            g.Submit(1,new InputCommand{sequence=1,moveX=-1,dash=true});for(int i=0;i<20;i++)g.Step();
            Check(g.Player(1).position.x>=-3.081f,"Dash cannot cross a cover wall");
            g=Ready();a=g.Player(1);a.position=new V3(0,0,-9);
            g.Submit(1,new InputCommand{sequence=1,moveX=1,dash=true});g.Step();
            Check(a.dashCount==1&&a.dashLeft>.37f&&a.dashDirection.x==1,"Roll direction and duration are replicated independently of aim");
            g.Submit(1,new InputCommand{sequence=2,yaw=180});for(int i=0;i<29;i++)g.Step();
            Check(a.position.x>6.35f&&a.position.x<6.45f&&Math.Abs(a.position.z+9)<.01f,"Roll travels 6.4 metres and keeps its direction while the camera turns");
            g=Ready();g.Submit(1,new InputCommand{sequence=1,moveX=1});for(int i=0;i<65;i++)g.Step();
            float stopped=g.Player(1).position.x;for(int i=0;i<30;i++)g.Step();
            Check(Math.Abs(g.Player(1).position.x-stopped)<.001f,"Stale input stops movement");
            g=Ready();a=g.Player(1);b=g.Player(2);a.position=new V3(0,0,0);b.position=new V3(0,0,3);
            g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};
            g.Submit(1,new InputCommand{sequence=1,moveZ=-1,yaw=0,throwBall=true,cameraPosition=new V3(0,1.5f,-4)});g.Step();
            Check(a.position.z<0&&a.yaw==0&&g.State.ball.velocity.z>0&&a.throwCount==1&&a.throwLeft>0,"Backpedal and forward throw are independent and replicated");
            Check(GameSimulation.MoveSpeed(0,false,new V3(0,0,-1))<GameSimulation.MoveSpeed(0,false,new V3(0,0,1)),"Backpedalling uses a controlled walking pace");
            Check(GameSimulation.MoveSpeed(0,false,new V3(0,0,1))==8&&GameSimulation.MoveSpeed(0,true,new V3(0,0,1))==6.8f,"Movement uses the moderated forward and charging speeds");
            a=new PlayerState{position=new V3(0,0,10),grounded=true};
            for(int i=0;i<90;i++)ArenaMap.Move(a,new V3(0,0,.08f),1f/60,false);
            Check(a.position.y>2.3f,"North lookout is reachable by its ramp");
            Check(ArenaMap.HitWall(new V3(20,1,0),new V3(23,1,0),ArenaMap.BallRadius,out _)&&ArenaMap.BallRadius==.35f,"Expanded boundary blocks the enlarged ball");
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
        {
            var g=Ready();var a=g.Player(1);var b=g.Player(2);
            a.position=new V3(-distance*.5f,6,-10);b.position=new V3(distance*.5f,6,-10);
            float yaw=90+offset;V3 forward=V3.Forward(yaw,pitch),right=V3.Forward(yaw+90),up=V3.Cross(forward,right);
            a.charge=power;g.State.ball=new BallState{mode="held",owner=1,holdLeft=10};
            g.Submit(1,new InputCommand{sequence=1,yaw=yaw,pitch=pitch,throwBall=true,
                cameraPosition=a.position+new V3(0,1.5f,0)+right*.65f+up*.25f-forward*4.2f});
            g.Step();bool locked=g.State.ball.target==2||b.hp==1;
            for(int i=0;i<180&&g.State.ball.mode=="flying"&&b.hp==2;i++)
            {a.position.y=b.position.y=6;a.verticalSpeed=b.verticalSpeed=0;g.Step();}
            shots++;
            if(!locked||b.hp!=1)failures.Add($"distance={distance}, offset={offset}, pitch={pitch}, power={power}, locked={locked}, mode={g.State.ball.mode}");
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
        Check(Math.Abs(peaks[0]-peaks[1])<.12f&&times[1]<times[0]*.65f,"Full charge preserves curve geometry while travelling faster");
    }
    static void CheckDirectionalCatch()
    {
        foreach(var sample in new[]{(180f,0f,true),(140f,0f,true),(130f,0f,false),(90f,0f,false),(0f,0f,false),(180f,60f,false)})
        {
            var g=Ready();var a=g.Player(1);var b=g.Player(2);a.position=new V3(0,0,-4);b.position=new V3(0,0,0);
            g.State.ball=new BallState{mode="flying",thrower=1,position=new V3(0,1.05f,-3),velocity=new V3(0,0,20)};
            g.Submit(2,new InputCommand{sequence=1,yaw=sample.Item1,pitch=sample.Item2,catchBall=true});
            for(int i=0;i<12;i++)g.Step();
            Check(sample.Item3?g.State.ball.owner==2&&b.hp==2:b.hp==1&&g.State.ball.owner!=2,"Catch cone yaw="+sample.Item1+" pitch="+sample.Item2+" allowed="+sample.Item3);
        }
        var game=Ready();game.Player(1).position=new V3(0,0,-4);game.Player(2).position=new V3(0,0,0);
        game.State.ball=new BallState{mode="flying",thrower=1,position=new V3(0,1.05f,-3),velocity=new V3(0,0,20)};
        game.Submit(2,new InputCommand{sequence=1,yaw=180,catchBall=true});game.Step();
        game.Submit(2,new InputCommand{sequence=2,yaw=0});for(int i=0;i<12;i++)game.Step();
        Check(game.Player(2).hp==1,"Turning away after E invalidates the catch at contact");
        game=Ready();game.Player(1).position=new V3(0,0,-4);game.Player(2).position=new V3(0,0,0);
        game.Submit(2,new InputCommand{sequence=1,yaw=180,catchBall=true});game.Step();
        game.State.ball=new BallState{mode="flying",thrower=1,position=new V3(0,1.05f,-3),velocity=new V3(0,0,20)};
        for(int i=0;i<12;i++)game.Step();
        Check(game.Player(2).hp==1,"E pressed before an incoming ball is present does not arm a contact shield");
    }
    static void CheckRollingCatch()
    {
        foreach(int leadTicks in new[]{0,6})
        {
            var g=Ready();var player=g.Player(2);player.position=new V3(6,0,-9);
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
            var g=Ready();var player=g.Player(2);player.position=new V3(6,0,-9);
            g.State.ball=new BallState{mode="flying",thrower=1,position=player.position+new V3(0,1.05f,-1.05f),velocity=new V3(0,0,20)};
            // Roll away from the ball while the camera can still face it.
            g.Submit(2,new InputCommand{sequence=1,yaw=facingBall?180:0,moveZ=1,dash=true,catchBall=true});
            for(int i=0;i<16&&g.State.ball.mode=="flying";i++)g.Step();
            Check(facingBall?g.State.ball.owner==2&&player.hp==2&&player.dashLeft>0:player.hp==1&&g.State.ball.owner!=2,
                facingBall?"Backward roll catches using camera aim independently of roll direction":"Rolling does not bypass the forward catch cone");
        }
        var game=Ready();var catcher=game.Player(2);catcher.position=new V3(6,0,-9);catcher.catchCooldown=.6f;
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
            float maxStep=0;bool grounded=true;
            for(int i=0;i<75;i++)
            {float before=player.position.y;ArenaMap.Move(player,new V3(0,0,direction*.08f),1f/60,false);maxStep=Math.Max(maxStep,Math.Abs(player.position.y-before));grounded&=player.grounded;}
            Check(Math.Abs(player.position.y-ramp.height)<.01f&&maxStep<.06f&&grounded,ramp.name+" climbs continuously onto its platform without a height jump (y="+player.position.y+", z="+player.position.z+", largest step="+maxStep+", grounded="+grounded+")");
            maxStep=0;grounded=true;
            for(int i=0;i<75;i++)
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
    static GameSimulation Ready(){var g=new GameSimulation(42);g.AddPlayer(1,"CYAN");g.AddPlayer(2,"CORAL");for(int i=0;i<182;i++)g.Step();return g;}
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
            await third.ConnectAsync(IPAddress.Loopback,port);Packet rejected=await Read(third,stop.Token);
            if(rejected.type!="error")throw new Exception("Third client should be rejected");
            do{a=await Read(first,stop.Token);}while(a.world.phase!="playing");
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
            Console.WriteLine("PASS: two sockets, independent server, fragmented frames, replicated movement, full-room rejection, disconnect");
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
            byte[] reply=LanDiscovery.Advertisement(nonce,Guid.NewGuid().ToString("N"),"TEAM ROOM",server.ListeningPort,1);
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
