using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Channels;
using DodgeballPrototype;

if (args.Contains("--self-test")) return SimulationTests.Run();
if (args.Contains("--network-test")) return await NetworkSmokeTest.Run();
if (args.Contains("--lan-test")) return await LanSmokeTest.Run();
if (args.Contains("--launch-local")) return LocalLauncher.Run();
if (args.Contains("--timing-test")) return await TimingTest.Run();
int port = 7777,ownerPid=0;
string roomName=null;
// --upnp: ask the router to forward the port, so players on other networks can join (prints P90_PUBLIC ip:port).
bool upnp=args.Contains("--upnp");
for(int i=0;i<args.Length-1;i++)
{
    if(args[i]=="--port"&&!int.TryParse(args[i+1],out port)){Console.Error.WriteLine("--port needs a number, got: "+args[i+1]);return 2;}
    if(args[i]=="--room-name")roomName=args[i+1];
    if(args[i]=="--owner-pid"&&!int.TryParse(args[i+1],out ownerPid)){Console.Error.WriteLine("--owner-pid needs a number, got: "+args[i+1]);return 2;}
}
if(port!=0&&(port<1024||port>65535)){Console.Error.WriteLine("Port must be 0 (automatic) or 1024..65535");return 2;}
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_,e)=>{e.Cancel=true;stop.Cancel();};
Task ownerWatch=WatchOwner(ownerPid,stop);
// Windows wakes sleeping threads every ~15.6 ms by default, so Task.Delay(2) really waits ~15 ms
// and a 60 Hz loop (16.7 ms) would tick in uneven bursts. Ask for a 1 ms timer while the server runs.
using var timer=HighResolutionTimer.Begin();
try { await new DodgeballServer(port,roomName){Upnp=upnp}.Run(stop.Token); return 0; }
catch(SocketException e){Console.Error.WriteLine("Cannot start server: "+e.Message);return 1;}
finally{stop.Cancel();await ownerWatch;}

static async Task WatchOwner(int pid,CancellationTokenSource stop)
{
    if(pid<=0)return;
    try
    {
        using var owner=Process.GetProcessById(pid);
        while(!stop.IsCancellationRequested)
        {
            if(owner.HasExited){stop.Cancel();return;}
            await Task.Delay(500,stop.Token);
        }
    }
    catch(ArgumentException){stop.Cancel();}
    catch(OperationCanceledException){}
}

internal sealed class DodgeballServer
{
    // Clients send input at 30 Hz, so 5 s of silence means the client is gone (frozen, unplugged, crashed).
    internal const double TimeoutSeconds=5;
    internal const int SnapshotEveryTicks=3;
    internal static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields=true, IgnoreReadOnlyProperties=true, MaxDepth=16 };
    // The listening socket: created with the Socket class itself, then Bind -> Listen -> Accept.
    readonly Socket listenSocket;readonly int port;
    readonly GameSimulation game=new GameSimulation();
    readonly ConcurrentQueue<Action> events=new ConcurrentQueue<Action>();
    readonly Dictionary<int,Peer> peers=new Dictionary<int,Peer>();
    readonly string roomName;readonly int discoveryPort;
    internal int ListeningPort {get;private set;}
    internal bool Upnp {get;init;}
    internal DodgeballServer(int port,string roomName=null,int discoveryPort=LanDiscovery.Port)
    {listenSocket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);this.port=port;this.roomName=roomName;this.discoveryPort=discoveryPort;}
    internal async Task Run(CancellationToken token)
    {
        listenSocket.Bind(new IPEndPoint(IPAddress.Any,port));
        listenSocket.Listen(8);
        ListeningPort=((IPEndPoint)listenSocket.LocalEndPoint).Port;
        LanAdvertiser discovery;
        try{discovery=roomName==null?null:new LanAdvertiser(roomName,ListeningPort,discoveryPort);}
        catch{listenSocket.Close();throw;}
        using var discoveryLifetime=discovery;
        Task discover=discovery?.Run(token)??Task.CompletedTask;
        Console.WriteLine("P90_READY "+ListeningPort);
        Console.WriteLine("P90 dedicated socket server | TCP "+ListeningPort+" | 60 Hz simulation / 20 Hz snapshots");
        // Runs beside the game loop: a slow or missing router never delays the room.
        await using var mapper=Upnp?new UpnpPortMapper():null;
        using var forwardStop=CancellationTokenSource.CreateLinkedTokenSource(token);
        Task forward=mapper?.Run(ListeningPort,forwardStop.Token)??Task.CompletedTask;
        var clock=Stopwatch.StartNew();double next=clock.Elapsed.TotalSeconds;int lastEvent=-1,lastSnapshotTick=-1;
        Task accept=AcceptLoop(token);
        try
        {
            while(!token.IsCancellationRequested)
            {
                // 1) Apply network events (joins, inputs, leaves) on this single game thread.
                int count=0;
                while(count++<512&&events.TryDequeue(out Action action))
                {
                    try{action();}
                    catch(Exception e){Console.Error.WriteLine("Event failed (server keeps running): "+e);}
                }
                if(discovery!=null){discovery.Players=peers.Count;discovery.Capacity=game.Capacity;}
                // 2) Fixed-step simulation: always 1/60 s per tick, however late the loop woke up.
                double now=clock.Elapsed.TotalSeconds;int steps=0;
                while(now>=next&&steps++<6)
                {
                    try{game.Step();}
                    catch(Exception e){Console.Error.WriteLine("Tick "+game.State.tick+" failed (server keeps running): "+e);}
                    next+=GameSimulation.TickSeconds;
                }
                // More than 6 ticks behind (100 ms): skip ahead instead of fast-forwarding the match.
                if(steps>=6)next=now+GameSimulation.TickSeconds;
                // 3) One snapshot per 3 ticks (20 Hz), sent once with the newest state even after a catch-up.
                if(game.State.tick/SnapshotEveryTicks!=lastSnapshotTick/SnapshotEveryTicks)
                {
                    lastSnapshotTick=game.State.tick;
                    foreach(Peer peer in peers.Values)
                    {
                        try
                        {
                            var packet=new Packet{type="state",localId=peer.Id,world=game.State};
                            peer.Outgoing.Writer.TryWrite(WireProtocol.Frame(JsonSerializer.Serialize(packet,Json)));
                        }
                        catch(Exception e)when(e is IOException||e is NotSupportedException){Console.Error.WriteLine("Snapshot not sent: "+e.Message);}
                    }
                }
                if(game.State.eventId!=lastEvent){lastEvent=game.State.eventId;Console.WriteLine("["+game.State.tick+"] "+game.State.notice);}
                foreach(Peer peer in peers.Values.ToArray())
                    if(clock.Elapsed.TotalSeconds-peer.LastSeen>TimeoutSeconds){Console.WriteLine("Player "+peer.Id+" timed out");Disconnect(peer);}
                // 4) Sleep until the next tick is due (never less than 1 ms, so the CPU is not spun at 100%).
                double wait=(next-clock.Elapsed.TotalSeconds)*1000;
                await Task.Delay(Math.Max(1,(int)wait),token);
            }
        }
        catch(OperationCanceledException) { }
        finally {forwardStop.Cancel();listenSocket.Close();discovery?.Dispose();foreach(var peer in peers.Values)peer.Close();try{await accept;await discover;await forward;}catch(OperationCanceledException){}catch(SocketException){} }
        async Task AcceptLoop(CancellationToken cancellation)
        {
            try
            {
                while(!cancellation.IsCancellationRequested)
                {
                    Socket client;
                    try{client=await listenSocket.AcceptAsync(cancellation);}
                    catch(SocketException e) when(!cancellation.IsCancellationRequested)
                    {
                        // A client that resets during the handshake must not stop the server from accepting others.
                        Console.Error.WriteLine("Accept failed, still listening: "+e.SocketErrorCode);
                        await Task.Delay(50,cancellation);continue;
                    }
                    client.NoDelay=true;
                    events.Enqueue(()=>
                    {
                        // Up to the room size the host set (2-4), and only while the room is in its lobby (not mid-match).
                        if(peers.Count>=game.Capacity){_=Reject(client,"Room is full ("+peers.Count+"/"+game.Capacity+").");return;}
                        if(game.State.phase!="waiting"){_=Reject(client,"Match in progress. Try again after this match.");return;}
                        int id=1;while(peers.ContainsKey(id))id++;
                        var peer=new Peer(id,client){LastSeen=clock.Elapsed.TotalSeconds};peers[id]=peer;
                        game.AddPlayer(id,"PLAYER "+id);
                        _=Receive(peer,cancellation);_=Send(peer,cancellation);
                    });
                }
            }
            catch(OperationCanceledException){}catch(SocketException) when(cancellation.IsCancellationRequested){}
        }
        async Task Receive(Peer peer,CancellationToken cancellation)
        {
            try
            {
                while(!cancellation.IsCancellationRequested)
                {
                    string text=await WireProtocol.ReadAsync(peer.Stream,cancellation);if(text==null)break;
                    Packet packet=JsonSerializer.Deserialize<Packet>(text,Json);
                    if(packet==null||packet.protocol!=1)break;
                    if(Interlocked.Increment(ref peer.Pending)>128)break;
                    events.Enqueue(()=>
                    {
                        Interlocked.Decrement(ref peer.Pending);
                        if(!peers.TryGetValue(peer.Id,out var live)||live!=peer)return;
                        peer.LastSeen=clock.Elapsed.TotalSeconds;
                        if(packet.type=="hello")
                        {
                            var player=game.Player(peer.Id);
                            if(player!=null)
                            {
                                // The profile lives on the player's PC; the server only clamps it to sane values.
                                player.name=GameSimulation.CleanName(packet.name);
                                player.level=Math.Clamp(packet.level,1,999);player.rankPoints=Math.Clamp(packet.rankPoints,0,99999);
                                player.color=Math.Clamp(packet.color,0,31);player.hat=Math.Clamp(packet.hat,0,31);player.trail=Math.Clamp(packet.trail,0,31);
                            }
                        }
                        else if(packet.type=="input")game.Submit(peer.Id,packet.input);
                        else if(packet.type=="lobby")
                        {
                            int kicked=game.LobbyCommand(peer.Id,packet.command,packet.target,packet.value,packet.text);
                            if(kicked!=0&&peers.TryGetValue(kicked,out var victim))Kick(victim);
                        }
                    });
                }
            }
            catch(Exception e) when(e is IOException||e is SocketException||e is JsonException||e is OperationCanceledException||e is ObjectDisposedException){}
            finally{events.Enqueue(()=>Disconnect(peer));}
        }
        async Task Send(Peer peer,CancellationToken cancellation)
        {
            try
            {
                await foreach(byte[] frame in peer.Outgoing.Reader.ReadAllAsync(cancellation))
                    await peer.Stream.WriteAsync(frame,cancellation);
            }
            catch(Exception e) when(e is IOException||e is SocketException||e is OperationCanceledException||e is ObjectDisposedException){}
            finally{events.Enqueue(()=>Disconnect(peer));}
        }
    }
    static async Task Reject(Socket client,string reason)
    {
        var stream=new NetworkStream(client,ownsSocket:true);
        try{byte[] frame=WireProtocol.Frame(JsonSerializer.Serialize(new Packet{type="error",error=reason},Json));await stream.WriteAsync(frame);}
        catch(Exception e) when(e is IOException||e is SocketException||e is ObjectDisposedException||e is InvalidOperationException){}
        finally{stream.Dispose();}
    }
    // The host removed this player: tell them why, then let the send loop close the socket.
    void Kick(Peer peer)
    {
        peers.Remove(peer.Id);game.RemovePlayer(peer.Id);
        try{peer.Outgoing.Writer.TryWrite(WireProtocol.Frame(JsonSerializer.Serialize(new Packet{type="error",error="kicked"},Json)));}
        catch(Exception e)when(e is IOException||e is NotSupportedException){}
        peer.Outgoing.Writer.TryComplete();
    }
    void Disconnect(Peer peer)
    {
        if(peers.TryGetValue(peer.Id,out var live)&&live==peer){peers.Remove(peer.Id);game.RemovePlayer(peer.Id);}
        peer.Close();
    }
    sealed class Peer
    {
        // The accepted Socket; NetworkStream only adds Read/Write on top of it (and closes it on Dispose).
        public readonly int Id;public readonly Socket Socket;public readonly NetworkStream Stream;public double LastSeen;public int Pending;
        public readonly Channel<byte[]> Outgoing=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(4){FullMode=BoundedChannelFullMode.DropOldest,SingleReader=true});
        public Peer(int id,Socket socket){Id=id;Socket=socket;Stream=new NetworkStream(socket,ownsSocket:true);}
        public void Close(){Outgoing.Writer.TryComplete();Stream.Dispose();}
    }
}

internal static class LocalLauncher
{
    internal static int Run()
    {
        string serverFile=Path.Combine(AppContext.BaseDirectory,"Dodgeball.Server.exe");
        string clientFile=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","Dodgeball.exe"));
        if(!File.Exists(clientFile)){Console.Error.WriteLine("Client missing. Build with Unity menu P90 > Build Windows Client.");return 1;}
        Process server=null,first=null,second=null;
        try
        {
            server=Process.Start(new ProcessStartInfo(serverFile,"--port 7777") {UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=AppContext.BaseDirectory});
            Thread.Sleep(700);
            string options="--p90-connect 127.0.0.1 --p90-port 7777 -screen-fullscreen 0 -screen-width 1100 -screen-height 720 --p90-name ";
            first=Process.Start(new ProcessStartInfo(clientFile,options+"CYAN"){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(clientFile)});
            second=Process.Start(new ProcessStartInfo(clientFile,options+"CORAL"){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(clientFile)});
            Console.WriteLine("P90 local match is running. Alt+Tab switches clients. ESC unlocks the mouse.");
            Console.WriteLine("Close both game windows to stop the server and finish this launcher.");
            first.WaitForExit();second.WaitForExit();return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
        finally{if(server!=null&&!server.HasExited)server.Kill();}
    }
}

// timeBeginPeriod(1) raises the Windows timer resolution to 1 ms for this process; Dispose restores it.
internal sealed class HighResolutionTimer : IDisposable
{
    [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint period);
    [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern uint timeEndPeriod(uint period);
    bool active;
    internal static HighResolutionTimer Begin()
    {
        var timer=new HighResolutionTimer();
        if(OperatingSystem.IsWindows()){try{timer.active=timeBeginPeriod(1)==0;}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}}
        return timer;
    }
    public void Dispose(){if(active){timeEndPeriod(1);active=false;}}
}
