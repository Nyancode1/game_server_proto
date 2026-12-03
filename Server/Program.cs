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
int port = 7777,ownerPid=0;
string roomName=null;
for(int i=0;i<args.Length-1;i++) if(args[i]=="--port"&&!int.TryParse(args[i+1],out port)) return 2;
for(int i=0;i<args.Length-1;i++)
{
    if(args[i]=="--room-name")roomName=args[i+1];
    if(args[i]=="--owner-pid"&&!int.TryParse(args[i+1],out ownerPid))return 2;
}
if(port!=0&&(port<1024||port>65535)){Console.Error.WriteLine("Port must be 0 (automatic) or 1024..65535");return 2;}
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_,e)=>{e.Cancel=true;stop.Cancel();};
Task ownerWatch=WatchOwner(ownerPid,stop);
try { await new DodgeballServer(port,roomName).Run(stop.Token); return 0; }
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
    internal static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields=true, IgnoreReadOnlyProperties=true, MaxDepth=16 };
    readonly TcpListener listener;
    readonly GameSimulation game=new GameSimulation();
    readonly ConcurrentQueue<Action> events=new ConcurrentQueue<Action>();
    readonly Dictionary<int,Peer> peers=new Dictionary<int,Peer>();
    readonly string roomName;readonly int discoveryPort;
    internal int ListeningPort {get;private set;}
    internal DodgeballServer(int port,string roomName=null,int discoveryPort=LanDiscovery.Port)
    {listener=new TcpListener(IPAddress.Any,port);this.roomName=roomName;this.discoveryPort=discoveryPort;}
    internal async Task Run(CancellationToken token)
    {
        listener.Start(8);
        ListeningPort=((IPEndPoint)listener.LocalEndpoint).Port;
        LanAdvertiser discovery;
        try{discovery=roomName==null?null:new LanAdvertiser(roomName,ListeningPort,discoveryPort);}
        catch{listener.Stop();throw;}
        using var discoveryLifetime=discovery;
        Task discover=discovery?.Run(token)??Task.CompletedTask;
        Console.WriteLine("P90_READY "+ListeningPort);
        Console.WriteLine("P90 dedicated socket server | TCP "+ListeningPort+" | 60 Hz simulation / 20 Hz snapshots");
        var clock=Stopwatch.StartNew();double next=clock.Elapsed.TotalSeconds;int lastEvent=-1;
        Task accept=AcceptLoop(token);
        try
        {
            while(!token.IsCancellationRequested)
            {
                int count=0;while(count++<512&&events.TryDequeue(out Action action))action();
                if(discovery!=null)discovery.Players=peers.Count;
                double now=clock.Elapsed.TotalSeconds;int steps=0;
                while(now>=next&&steps++<6)
                {
                    game.Step();next+=GameSimulation.TickSeconds;
                    if(game.State.tick%3==0)
                    {
                        foreach(Peer peer in peers.Values)
                        {
                            var packet=new Packet{type="state",localId=peer.Id,world=game.State};
                            peer.Outgoing.Writer.TryWrite(WireProtocol.Frame(JsonSerializer.Serialize(packet,Json)));
                        }
                    }
                }
                if(steps>=6)next=now+GameSimulation.TickSeconds;
                if(game.State.eventId!=lastEvent){lastEvent=game.State.eventId;Console.WriteLine("["+game.State.tick+"] "+game.State.notice);}
                foreach(Peer peer in peers.Values.ToArray())
                    if(clock.Elapsed.TotalSeconds-peer.LastSeen>15)Disconnect(peer);
                await Task.Delay(2,token);
            }
        }
        catch(OperationCanceledException) { }
        finally {listener.Stop();discovery?.Dispose();foreach(var peer in peers.Values)peer.Close();try{await accept;await discover;}catch(OperationCanceledException){}catch(SocketException){} }
        async Task AcceptLoop(CancellationToken cancellation)
        {
            try
            {
                while(!cancellation.IsCancellationRequested)
                {
                    TcpClient client=await listener.AcceptTcpClientAsync(cancellation);client.NoDelay=true;
                    events.Enqueue(()=>
                    {
                        if(peers.Count>=2)
                        {
                            _=Reject(client);return;
                        }
                        int id=peers.ContainsKey(1)?2:1;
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
                    string text=await WireProtocol.ReadAsync(peer.Client.GetStream(),cancellation);if(text==null)break;
                    Packet packet=JsonSerializer.Deserialize<Packet>(text,Json);
                    if(packet==null||packet.protocol!=1)break;
                    if(Interlocked.Increment(ref peer.Pending)>128)break;
                    events.Enqueue(()=>
                    {
                        Interlocked.Decrement(ref peer.Pending);
                        if(!peers.TryGetValue(peer.Id,out var live)||live!=peer)return;
                        peer.LastSeen=clock.Elapsed.TotalSeconds;
                        if(packet.type=="hello")game.Player(peer.Id).name=GameSimulation.CleanName(packet.name);
                        else if(packet.type=="input")game.Submit(peer.Id,packet.input);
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
                    await peer.Client.GetStream().WriteAsync(frame,cancellation);
            }
            catch(Exception e) when(e is IOException||e is SocketException||e is OperationCanceledException||e is ObjectDisposedException){}
            finally{events.Enqueue(()=>Disconnect(peer));}
        }
    }
    static async Task Reject(TcpClient client)
    {
        try{byte[] frame=WireProtocol.Frame(JsonSerializer.Serialize(new Packet{type="error",error="Room is full (2/2)."},Json));await client.GetStream().WriteAsync(frame);}
        catch(IOException){}finally{client.Dispose();}
    }
    void Disconnect(Peer peer)
    {
        if(peers.TryGetValue(peer.Id,out var live)&&live==peer){peers.Remove(peer.Id);game.RemovePlayer(peer.Id);}
        peer.Close();
    }
    sealed class Peer
    {
        public readonly int Id;public readonly TcpClient Client;public double LastSeen;public int Pending;
        public readonly Channel<byte[]> Outgoing=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(4){FullMode=BoundedChannelFullMode.DropOldest,SingleReader=true});
        public Peer(int id,TcpClient client){Id=id;Client=client;}
        public void Close(){Outgoing.Writer.TryComplete();Client.Dispose();}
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
