using System;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace DodgeballPrototype
{
    public sealed class PrototypeConnection : IDisposable
    {
        readonly ConcurrentQueue<string> incoming=new ConcurrentQueue<string>();
        readonly ConcurrentQueue<byte[]> outgoing=new ConcurrentQueue<byte[]>();
        readonly SemaphoreSlim signal=new SemaphoreSlim(0);
        readonly CancellationTokenSource cancellation=new CancellationTokenSource();
        // Created with the Socket class itself (Connect -> Send/Receive); NetworkStream adds Read/Write on top.
        Socket socket;NetworkStream stream;
        public volatile bool Connected;
        public string Status="Disconnected";
        public bool Read(out string text){return incoming.TryDequeue(out text);}
        public void Send(Packet packet)
        {
            if(!Connected)return;
            // JsonUtility runs on the Unity thread. Socket I/O never touches Unity objects.
            outgoing.Enqueue(WireProtocol.Frame(JsonUtility.ToJson(packet)));signal.Release();
        }
        public async void Connect(string host,int port)
        {
            try
            {
                Status="Connecting to "+host+":"+port+"...";
                socket=new Socket(SocketType.Stream,ProtocolType.Tcp){NoDelay=true};
                Task attempt=socket.ConnectAsync(host,port);
                if(await Task.WhenAny(attempt,Task.Delay(5000,cancellation.Token))!=attempt)
                    throw new TimeoutException("Connection timed out. Check the address and server.");
                await attempt;
                if(cancellation.IsCancellationRequested)return;
                stream=new NetworkStream(socket,ownsSocket:true);
                Connected=true;Status="Connected / waiting for server state";
                _=Task.Run(()=>WriteLoop(cancellation.Token));
                await Task.Run(()=>ReadLoop(cancellation.Token));
            }
            catch(Exception e){if(!cancellation.IsCancellationRequested)Status="Connection failed: "+e.Message;}
            finally{Connected=false;Close();}
        }
        async Task ReadLoop(CancellationToken token)
        {
            while(!token.IsCancellationRequested)
            {
                string text=await WireProtocol.ReadAsync(stream,token).ConfigureAwait(false);
                if(text==null){Status="Server disconnected. Rejoin from the menu.";return;}
                incoming.Enqueue(text);
                while(incoming.Count>64)incoming.TryDequeue(out _);
            }
        }
        async Task WriteLoop(CancellationToken token)
        {
            try
            {
                while(!token.IsCancellationRequested)
                {
                    await signal.WaitAsync(token).ConfigureAwait(false);
                    while(outgoing.TryDequeue(out byte[] frame))
                        await stream.WriteAsync(frame,0,frame.Length,token).ConfigureAwait(false);
                }
            }
            catch(Exception e){if(!token.IsCancellationRequested){Status="Connection lost: "+e.Message;Close();}}
        }
        void Close(){if(stream!=null)stream.Dispose();else socket?.Close();}
        public void Dispose(){cancellation.Cancel();Connected=false;Close();}
    }
}
