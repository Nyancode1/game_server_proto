using System.Net;
using System.Net.Sockets;
using System.Text;
using DodgeballPrototype;

internal sealed class LanAdvertiser : IDisposable
{
    readonly UdpClient socket;
    readonly string id=Guid.NewGuid().ToString("N"),name;
    readonly int gamePort;
    internal volatile int Players,Capacity=GameSimulation.MaxPlayers;
    internal LanAdvertiser(string roomName,int tcpPort,int discoveryPort=LanDiscovery.Port)
    {
        name=GameSimulation.CleanName(roomName)+" ROOM";gamePort=tcpPort;
        socket=new UdpClient(AddressFamily.InterNetwork);
        socket.ExclusiveAddressUse=true;
        try{socket.Client.Bind(new IPEndPoint(IPAddress.Any,discoveryPort));}
        catch{socket.Dispose();throw;}
    }
    internal async Task Run(CancellationToken token)
    {
        while(!token.IsCancellationRequested)
        {
            try
            {
                var packet=await socket.ReceiveAsync(token);
                if(packet.Buffer.Length>80)continue;
                string query=Encoding.ASCII.GetString(packet.Buffer);
                if(!query.StartsWith(LanDiscovery.Query,StringComparison.Ordinal))continue;
                string nonce=query.Substring(LanDiscovery.Query.Length);
                if(!Guid.TryParseExact(nonce,"N",out _))continue;
                byte[] answer=LanDiscovery.Advertisement(nonce,id,name,gamePort,Players,Capacity);
                await socket.SendAsync(answer,answer.Length,packet.RemoteEndPoint);
            }
            catch(OperationCanceledException){return;}catch(ObjectDisposedException){return;}
            catch(SocketException e)
            {
                if(token.IsCancellationRequested)return;
                // A browser may close between its probe and our response; the room remains discoverable.
                if(LanDiscovery.IsTransient(e)){await Task.Delay(50);continue;}
                Console.Error.WriteLine("LAN discovery stopped: "+e.Message);return;
            }
        }
    }
    public void Dispose(){socket.Dispose();}
}
