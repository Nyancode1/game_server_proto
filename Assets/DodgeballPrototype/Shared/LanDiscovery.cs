using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace DodgeballPrototype
{
    public sealed class LanRoom
    {
        public string Id,Name,Address;
        public int Port,Players,Capacity=GameSimulation.MaxPlayers;
        public double LastSeen;
    }

    public static class LanDiscovery
    {
        public const int Port=47777;
        public const string Query="P90_FIND_1|",Reply="P90_ROOM_2|";
        public static bool IsTransient(SocketException error)
        {
            return error.SocketErrorCode==SocketError.ConnectionReset||error.SocketErrorCode==SocketError.ConnectionRefused||
                error.SocketErrorCode==SocketError.HostUnreachable||error.SocketErrorCode==SocketError.NetworkUnreachable;
        }
        public static byte[] Advertisement(string nonce,string id,string name,int port,int players,int capacity)
        {
            return Encoding.UTF8.GetBytes(Reply+nonce+"|"+id+"|"+port+"|"+players+"|"+capacity+"|"+Convert.ToBase64String(Encoding.UTF8.GetBytes(name)));
        }
        public static bool TryRead(byte[] data,string nonce,IPAddress source,out LanRoom room)
        {
            room=null;
            if(data==null||data.Length>512||source.AddressFamily!=AddressFamily.InterNetwork)return false;
            string[] parts=Encoding.UTF8.GetString(data).Split('|');
            if(parts.Length!=7||parts[0]+"|"!=Reply||parts[1]!=nonce||!Guid.TryParseExact(parts[2],"N",out _)||
                !int.TryParse(parts[3],out int port)||port<1024||port>65535||
                !int.TryParse(parts[4],out int players)||players<0||players>GameSimulation.MaxPlayers||
                !int.TryParse(parts[5],out int capacity)||capacity<2||capacity>GameSimulation.MaxPlayers)return false;
            try
            {
                string name=Encoding.UTF8.GetString(Convert.FromBase64String(parts[6]));
                if(name.Length<1||name.Length>32)return false;
                room=new LanRoom{Id=parts[2],Name=name,Address=source.ToString(),Port=port,Players=players,Capacity=capacity};return true;
            }
            catch(FormatException){return false;}
        }
    }

    // Only discovery uses UDP. Game inputs and authoritative snapshots still use our TCP protocol.
    public sealed class LanRoomBrowser : IDisposable
    {
        public readonly List<LanRoom> Rooms=new List<LanRoom>();
        public string Error {get;private set;}
        readonly UdpClient socket;
        readonly int discoveryPort;
        readonly string nonce=Guid.NewGuid().ToString("N");
        readonly ConcurrentQueue<LanRoom> received=new ConcurrentQueue<LanRoom>();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly HashSet<IPAddress> destinations=new HashSet<IPAddress>{IPAddress.Broadcast,IPAddress.Loopback};
        double nextSearch;volatile bool disposed;
        public LanRoomBrowser(int port=LanDiscovery.Port)
        {
            discoveryPort=port;
            socket=new UdpClient(new IPEndPoint(IPAddress.Any,0)){EnableBroadcast=true};
            try
            {
                foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if(adapter.OperationalStatus!=OperationalStatus.Up||adapter.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                    foreach(var address in adapter.GetIPProperties().UnicastAddresses)
                    {
                        if(address.Address.AddressFamily!=AddressFamily.InterNetwork||address.IPv4Mask==null)continue;
                        byte[] ip=address.Address.GetAddressBytes(),mask=address.IPv4Mask.GetAddressBytes();
                        for(int i=0;i<4;i++)ip[i]=(byte)(ip[i]|(mask[i]^255));
                        destinations.Add(new IPAddress(ip));
                    }
                }
            }
            catch(NetworkInformationException){}catch(NotSupportedException){}
            _=Receive();
        }
        async Task Receive()
        {
            while(!disposed)
            {
                try
                {
                    UdpReceiveResult packet=await socket.ReceiveAsync().ConfigureAwait(false);
                    if(LanDiscovery.TryRead(packet.Buffer,nonce,packet.RemoteEndPoint.Address,out var room))
                    {
                        Error=null;
                        received.Enqueue(room);
                        while(received.Count>128)received.TryDequeue(out _);
                    }
                }
                catch(ObjectDisposedException){return;}
                catch(SocketException e)
                {
                    if(disposed)return;
                    // No room is listening yet, or a previous room closed. Keep listening for the next host.
                    if(LanDiscovery.IsTransient(e)){await Task.Delay(50).ConfigureAwait(false);continue;}
                    Error=e.Message;return;
                }
            }
        }
        public void Search(IPAddress address=null)
        {
            if(disposed)return;
            byte[] data=Encoding.ASCII.GetBytes(LanDiscovery.Query+nonce);
            if(address!=null)Send(address,data);
            else foreach(var destination in destinations)Send(destination,data);
            nextSearch=clock.Elapsed.TotalSeconds+1;
        }
        void Send(IPAddress address,byte[] data)
        {
            try{socket.Send(data,data.Length,new IPEndPoint(address,discoveryPort));}
            catch(SocketException e){if(!LanDiscovery.IsTransient(e))Error=e.Message;}
        }
        public void Update(bool autoSearch=true)
        {
            if(disposed)return;
            double now=clock.Elapsed.TotalSeconds;
            if(autoSearch&&now>=nextSearch)Search();
            while(received.TryDequeue(out var room))
            {
                var existing=Rooms.Find(r=>r.Id==room.Id);
                if(existing==null){if(Rooms.Count>=64)continue;existing=room;Rooms.Add(existing);}
                // Prefer a usable LAN address when both the loopback and LAN probes find our own room.
                if(existing.Address==null||!IPAddress.IsLoopback(IPAddress.Parse(room.Address)))existing.Address=room.Address;
                existing.Name=room.Name;existing.Port=room.Port;existing.Players=room.Players;existing.Capacity=room.Capacity;existing.LastSeen=now;
            }
            Rooms.RemoveAll(room=>now-room.LastSeen>3.5);
            Rooms.Sort((a,b)=>{int order=string.CompareOrdinal(a.Name,b.Name);return order!=0?order:string.CompareOrdinal(a.Id,b.Id);});
        }
        public void Dispose(){disposed=true;socket.Close();Rooms.Clear();}
    }
}
