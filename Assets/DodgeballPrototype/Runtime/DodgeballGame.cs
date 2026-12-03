using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DodgeballPrototype
{
    [DefaultExecutionOrder(200)]
    public sealed class DodgeballGame : MonoBehaviour
    {
        public WorldState World {get;private set;}
        public int LocalId {get;private set;}
        public Camera ViewCamera {get;private set;}
        public bool HasTarget {get;private set;}
        public Vector2 TargetScreen {get;private set;}
        public float StateAge {get;private set;}
        public string Status {get;private set;}="Same Wi-Fi / LAN: create a room, or join a nearby room.";
        public bool MenuOpen {get;private set;}=true;
        public PlayerState LocalPlayer {get{return World==null?null:Array.Find(World.players,p=>p.id==LocalId);}}
        public bool Connected {get{return connection!=null&&connection.Connected;}}
        public string Address="127.0.0.1",PlayerName="PLAYER";
        public int Port=7777;
        public string RoomName {get;private set;}="";
        public bool IsHosting {get{return ownedServer!=null;}}
        public bool Busy {get{return hostRoutine!=null||(connection!=null&&!Connected&&!helloSent&&Time.unscaledTime-connectStarted<5.5f);}}
        public IReadOnlyList<LanRoom> Rooms {get{return browser!=null?browser.Rooms:emptyRooms;}}
        public string DiscoveryError {get{return browser==null?"Room search unavailable. Use DIRECT IP.":browser.Error;}}
        readonly List<LanRoom> emptyRooms=new List<LanRoom>();
        LanRoomBrowser browser;
        System.Diagnostics.Process ownedServer;
        Coroutine hostRoutine;
        readonly ConcurrentQueue<string> hostMessages=new ConcurrentQueue<string>();
        PrototypeConnection connection;PrototypeHud hud;
        readonly Dictionary<int,PlayerAvatar> avatars=new Dictionary<int,PlayerAvatar>();
        PlayerState predicted=new PlayerState();bool predictionReady,helloSent;
        Vector3 predictionVisualOffset;
        readonly SmoothCameraFollow cameraFollow=new SmoothCameraFollow();
        bool jumpPredictionQueued,jumpAwaitingAck;int jumpSequence;float jumpStarted;
        Transform entities,ballVisual;TrailRenderer trail;Light ballLight;
        BallFlightVfx ballFx;
        Material ballMaterial;float yaw,pitch=12,sendTime,lastSnapshot,visualShake,connectStarted;
        InputCommand pending=new InputCommand();int sequence,lastRound,oldHp=2;
        bool wasPlaying,smoke,smokeSawTwo;float smokeStart,smokeDuration=14;string smokeCapture;bool captured;
        Vector3 lastPosition;float traveled;int received;
        string[] arguments;
        void Awake()
        {
            Application.runInBackground=true;Application.targetFrameRate=90;
            QualitySettings.vSyncCount=0;
            if(!GameObject.Find("P90 Arena"))ArenaView.Build();
            ViewCamera=Camera.main;
            if(!ViewCamera){var cam=new GameObject("Main Camera");cam.tag="MainCamera";ViewCamera=cam.AddComponent<Camera>();cam.AddComponent<AudioListener>();}
            ViewCamera.fieldOfView=70;ViewCamera.nearClipPlane=.1f;ViewCamera.farClipPlane=140;
            ViewCamera.clearFlags=CameraClearFlags.SolidColor;ViewCamera.backgroundColor=new Color(.055f,.085f,.12f);
            entities=new GameObject("Network visuals").transform;
            ballMaterial=ArenaView.Surface(new Color(1,.65f,.12f),.5f);
            ballVisual=ArenaView.Shape("Dodgeball",PrimitiveType.Sphere,entities,new Vector3(0,ArenaMap.BallRadius,0),Vector3.one*(ArenaMap.BallRadius*2),ballMaterial,false).transform;
            trail=ballVisual.gameObject.AddComponent<TrailRenderer>();trail.time=.38f;trail.startWidth=.25f;trail.endWidth=.015f;
            trail.minVertexDistance=.06f;trail.material=ArenaView.Surface(new Color(1,.45f,.1f),2);trail.emitting=false;
            ballFx=ballVisual.gameObject.AddComponent<BallFlightVfx>();ballFx.Initialize(trail);
            ballLight=ballVisual.gameObject.AddComponent<Light>();ballLight.range=3;ballLight.intensity=1.7f;ballLight.color=new Color(1,.55f,.1f);
            PlayerName=PlayerPrefs.GetString("P90.Name","PLAYER");Address=PlayerPrefs.GetString("P90.Address","127.0.0.1");
            arguments=Environment.GetCommandLineArgs();
            string address=Arg("--p90-connect"),name=Arg("--p90-name"),port=Arg("--p90-port");
            if(!string.IsNullOrEmpty(name))PlayerName=name;
            if(int.TryParse(port,out int commandPort)&&commandPort>0)Port=commandPort;
            if(!string.IsNullOrEmpty(address))Address=address;
            try{browser=new LanRoomBrowser();}catch(Exception e){Status="Room search failed: "+e.Message;}
            hud=gameObject.AddComponent<PrototypeHud>();hud.Initialize(this);
            smoke=Array.IndexOf(arguments,"--p90-smoke")>=0;smokeCapture=Arg("--p90-capture");
            if(float.TryParse(Arg("--p90-duration"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float duration))smokeDuration=duration;
            smokeStart=Time.unscaledTime;
            if(Array.IndexOf(arguments,"--p90-host")>=0)CreateRoom(PlayerName);
            else if(!string.IsNullOrEmpty(Arg("--p90-find-room")))StartCoroutine(AutoFindRoom(Arg("--p90-find-room")));
            else if(!string.IsNullOrEmpty(address)){Address=address;StartCoroutine(AutoJoin());}
            SetMenu(true);
        }
        string Arg(string key){int i=Array.IndexOf(arguments,key);return i>=0&&i+1<arguments.Length?arguments[i+1]:null;}
        IEnumerator AutoJoin(){yield return null;Join(Address,PlayerName,Port);smokeStart=Time.unscaledTime;}
        IEnumerator AutoFindRoom(string roomName)
        {
            while(Time.unscaledTime-smokeStart<12)
            {
                foreach(var room in Rooms)
                    if(room.Name==roomName&&room.Players<2){JoinRoom(room,PlayerName);yield break;}
                yield return null;
            }
            Status="Room not found. Check that both PCs are on the same network.";
        }
        public void RefreshRooms(){browser?.Search();}
        public void JoinRoom(LanRoom room,string name)
        {
            if(room==null||Busy||Connected)return;
            if(room.Players>=2){Status="That room is full.";return;}
            Join(room.Address,name,room.Port);RoomName=room.Name;
        }
        public void Join(string address,string name,int port)
        {
            if(string.IsNullOrWhiteSpace(address)||port<1024||port>65535){Status="Enter a valid address and port (1024-65535).";return;}
            Disconnect(false);OpenConnection(address,name,port);
        }
        void OpenConnection(string address,string name,int port)
        {
            Address=address.Trim();PlayerName=GameSimulation.CleanName(name);Port=port;
            try {PlayerPrefs.SetString("P90.Name",PlayerName);PlayerPrefs.SetString("P90.Address",Address);}
            catch(PlayerPrefsException){Debug.LogWarning("P90 preferences are read-only; continuing without saving the address.");}
            connection=new PrototypeConnection();connectStarted=Time.unscaledTime;helloSent=false;sequence=0;
            connection.Connect(Address,Port);Status="Connecting...";
        }
        public void CreateRoom(string name){HostLocal(name,0);}
        public void HostLocal(string name,int port)
        {
            if(Busy||Connected){Status="Leave the current room before creating another.";return;}
            Disconnect(false);PlayerName=GameSimulation.CleanName(name);RoomName=PlayerName+" ROOM";
            string executable=FindServer();
            if(executable==null){Status="Server executable is missing. Rebuild the Windows client.";return;}
            try
            {
                var info=new System.Diagnostics.ProcessStartInfo(executable,"--port "+port+" --room-name \""+PlayerName+"\" --owner-pid "+System.Diagnostics.Process.GetCurrentProcess().Id)
                {UseShellExecute=false,CreateNoWindow=true,WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden,WorkingDirectory=Path.GetDirectoryName(executable),RedirectStandardOutput=true,RedirectStandardError=true};
                var process=new System.Diagnostics.Process{StartInfo=info};ownedServer=process;
                process.OutputDataReceived+=(_,e)=>{if(ReferenceEquals(ownedServer,process)&&e.Data!=null)hostMessages.Enqueue(e.Data);};
                process.ErrorDataReceived+=(_,e)=>{if(ReferenceEquals(ownedServer,process)&&e.Data!=null)hostMessages.Enqueue("ERROR "+e.Data);};
                process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();
                Status="Creating your room...";hostRoutine=StartCoroutine(JoinAfterServer(process,PlayerName));
            }
            catch(Exception e){StopHosting();Status="Could not create room: "+e.Message;}
        }
        IEnumerator JoinAfterServer(System.Diagnostics.Process process,string name)
        {
            float deadline=Time.unscaledTime+10;string error="Check .NET 10 Runtime and whether another room is already hosted on this PC.";
            // Always yield once so hostRoutine is assigned before it can be cleared.
            yield return null;
            while(Time.unscaledTime<deadline)
            {
                while(hostMessages.TryDequeue(out string line))
                {
                    if(line.StartsWith("ERROR "))error=line.Substring(6);
                    if(line.StartsWith("P90_READY ")&&int.TryParse(line.Substring(10),out int readyPort)&&readyPort>=1024&&readyPort<=65535)
                    {
                        hostRoutine=null;OpenConnection("127.0.0.1",name,readyPort);
                        Debug.Log("P90 room ready: serverPid="+process.Id+" port="+readyPort);yield break;
                    }
                }
                if(process.HasExited)break;
                yield return null;
            }
            hostRoutine=null;StopHosting();Status="Room creation failed. "+error;
        }
        void StopHosting()
        {
            if(hostRoutine!=null){StopCoroutine(hostRoutine);hostRoutine=null;}
            var process=ownedServer;ownedServer=null;
            if(process!=null)
            {
                try{if(!process.HasExited){process.Kill();process.WaitForExit(1000);}}
                catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception e){Debug.LogWarning(e.Message);}
                finally{process.Dispose();}
            }
            while(hostMessages.TryDequeue(out _)){}
        }
        string FindServer()
        {
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            string[] candidates={Path.Combine(root,"Server","Dodgeball.Server.exe"),Path.Combine(root,"Server","bin","Release","net10.0","Dodgeball.Server.exe")};
            foreach(string file in candidates)if(File.Exists(file))return file;return null;
        }
        public void OpenSecondClient()
        {
            if(!Connected){Status="Create or join a room first.";return;}
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            string executable=Application.isEditor?Path.Combine(root,"Builds","Dodgeball","Dodgeball.exe"):
                System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
            if(!File.Exists(executable)){Status="Build the client using P90 > Build Windows Client.";return;}
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(executable,"--p90-connect \""+Address.Replace("\"","")+"\" --p90-name PLAYER_2 --p90-port "+Port+" -screen-fullscreen 0 -screen-width 1100 -screen-height 720")
                {UseShellExecute=false,WindowStyle=System.Diagnostics.ProcessWindowStyle.Normal,WorkingDirectory=Path.GetDirectoryName(executable)});
            }
            catch(Exception e){Status=e.Message;}
        }
        public void Disconnect(bool openMenu=true)
        {
            StopHosting();RoomName="";received=0;wasPlaying=false;smokeSawTwo=false;traveled=0;pending=new InputCommand();
            connection?.Dispose();connection=null;World=null;LocalId=0;predictionReady=false;
            predictionVisualOffset=Vector3.zero;cameraFollow.Reset();jumpPredictionQueued=jumpAwaitingAck=false;
            foreach(var avatar in avatars.Values)Destroy(avatar.Root);avatars.Clear();
            trail.Clear();ballFx.ResetPresentation();Status="Disconnected";if(openMenu)SetMenu(true);
        }
        public void SetMenu(bool value)
        {
            MenuOpen=value;Cursor.lockState=value||smoke?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=value||smoke;
        }
        void Update()
        {
            float dt=Mathf.Min(Time.deltaTime,.05f);
            browser?.Update(MenuOpen||!Connected);
            if(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame)SetMenu(!MenuOpen);
            if(connection!=null)
            {
                if(connection.Connected&&!helloSent){helloSent=true;connection.Send(new Packet{type="hello",name=PlayerName});}
                while(connection.Read(out string text))
                {
                    try
                    {
                        var packet=JsonUtility.FromJson<Packet>(text);
                        if(packet.type=="error"){string error=packet.error;Disconnect();Status=error;break;}
                        if(packet.type=="state"&&packet.world!=null)ReceiveState(packet);
                    }
                    catch(Exception e){Debug.LogWarning("P90 invalid server snapshot: "+e.Message);}
                }
                if(connection!=null)
                {
                    Status=connection.Connected?(IsHosting?"YOUR ROOM  /  ":"CONNECTED  /  ")+(RoomName.Length>0?RoomName:Address+":"+Port):connection.Status;
                    if(helloSent&&!connection.Connected)
                    {Disconnect();Status="Room closed or connection lost. Choose another room.";}
                    else if(!helloSent&&!connection.Connected&&Time.unscaledTime-connectStarted>5.5f)
                    {string error=connection.Status;Disconnect();Status=error;}
                }
            }
            if(ownedServer!=null&&hostRoutine==null&&ownedServer.HasExited)
            {Disconnect();Status="Room server stopped. Create a new room.";}
            if(hostRoutine==null)while(hostMessages.TryDequeue(out string hostLine))
                if(hostLine.StartsWith("ERROR "))Debug.LogWarning(hostLine.Substring(6));
            StateAge=World!=null?Time.unscaledTime-lastSnapshot:0;
            if(Connected&&World!=null)
            {
                ReadInput(dt);
                Predict(dt);
                if(Time.unscaledTime>=sendTime)
                {
                    pending.sequence=++sequence;pending.clientTime=Time.realtimeSinceStartupAsDouble;
                    pending.yaw=yaw;pending.pitch=pitch;pending.aspect=ViewCamera.aspect;
                    pending.cameraPosition=ArenaView.ToShared(ViewCamera.transform.position);
                    connection.Send(new Packet{type="input",input=pending});
                    pending.jump=pending.dash=pending.catchBall=pending.throwBall=pending.fake=false;
                    sendTime=Time.unscaledTime+1f/30;
                }
            }
            UpdateVisuals(dt);
            if(smoke)UpdateSmoke();
        }
        void ReceiveState(Packet packet)
        {
            World=packet.world;LocalId=packet.localId;lastSnapshot=Time.unscaledTime;received++;
            if(World.players.Length==2&&World.phase=="playing")smokeSawTwo=true;
            foreach(var p in World.players)if(!avatars.ContainsKey(p.id))avatars[p.id]=new PlayerAvatar(p.id,entities);
            var gone=new List<int>();foreach(var id in avatars.Keys)if(Array.Find(World.players,p=>p.id==id)==null)gone.Add(id);
            foreach(int id in gone){Destroy(avatars[id].Root);avatars.Remove(id);}
            PlayerState me=LocalPlayer;
            if(me==null)return;
            bool reset=!predictionReady||lastRound!=World.round||(me.position-predicted.position).Length>5;
            if(reset)
            {
                predicted.position=me.position;predicted.verticalSpeed=me.verticalSpeed;predicted.grounded=me.grounded;
                yaw=me.yaw;pitch=12;predictionReady=true;lastPosition=ArenaView.ToUnity(me.position);
                predictionVisualOffset=Vector3.zero;cameraFollow.Reset();jumpAwaitingAck=jumpPredictionQueued=false;
            }
            else
            {
                Vector3 displayed=ArenaView.ToUnity(predicted.position)+predictionVisualOffset;
                bool awaitingJump=jumpAwaitingAck&&me.ack<jumpSequence&&Time.unscaledTime-jumpStarted<.3f;
                float jumpY=predicted.position.y;
                predicted.position=me.position;
                if(awaitingJump)predicted.position.y=jumpY;
                else {predicted.verticalSpeed=me.verticalSpeed;predicted.grounded=me.grounded;jumpAwaitingAck=false;}
                // Correct physics immediately, but absorb the correction in the visible model/camera.
                predictionVisualOffset=displayed-ArenaView.ToUnity(predicted.position);
            }
            predicted.stunLeft=me.stunLeft;predicted.dashLeft=me.dashLeft;predicted.dashDirection=me.dashDirection;predicted.charging=me.charging;
            if(me.hp<oldHp)visualShake=.3f;oldHp=me.hp;lastRound=World.round;
            if(!wasPlaying&&World.phase=="playing"&&!smoke)SetMenu(false);
            wasPlaying=World.phase=="playing";
            if(received==1){SetMenu(false);Debug.Log("P90 connected: localId="+LocalId+" players="+World.players.Length);}
        }
        void ReadInput(float dt)
        {
            pending.moveX=pending.moveZ=0;pending.charge=false;
            if(smoke)
            {
                if(World.phase=="playing")
                {
                    pending.moveX=LocalId==1?1:-1;
                    if(Time.unscaledTime-smokeStart>8)pending.moveX=-pending.moveX;
                }
                yaw=LocalId==1?0:180;return;
            }
            if(MenuOpen||World.phase!="playing"||Keyboard.current==null||Mouse.current==null)return;
            Vector2 delta=Mouse.current.delta.ReadValue();yaw+=delta.x*.115f;pitch=Mathf.Clamp(pitch-delta.y*.115f,-50,60);
            var k=Keyboard.current;float x=(k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),z=(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0);
            Vector3 move=Quaternion.Euler(0,yaw,0)*new Vector3(x,0,z).normalized;
            pending.moveX=move.x;pending.moveZ=move.z;
            pending.jump|=k.spaceKey.wasPressedThisFrame;pending.dash|=k.leftShiftKey.wasPressedThisFrame;
            jumpPredictionQueued|=k.spaceKey.wasPressedThisFrame;
            pending.catchBall|=Mouse.current.rightButton.wasPressedThisFrame||k.eKey.wasPressedThisFrame;
            pending.fake|=k.fKey.wasPressedThisFrame;
            pending.charge=Mouse.current.leftButton.isPressed;
            pending.throwBall|=Mouse.current.leftButton.wasReleasedThisFrame;
        }
        void Predict(float dt)
        {
            predictionVisualOffset*=Mathf.Exp(-16*dt);
            if(!predictionReady||World.phase!="playing"||StateAge>.5f)return;
            var me=LocalPlayer;if(me==null)return;
            V3 move=new V3(pending.moveX,0,pending.moveZ);
            if(me.stunLeft>0)move=new V3();
            V3 displacement=predicted.dashLeft>0?predicted.dashDirection*GameSimulation.DodgeSpeed*Mathf.Min(dt,predicted.dashLeft):move*GameSimulation.MoveSpeed(yaw,me.charging,move)*dt;
            predicted.dashLeft=Mathf.Max(0,predicted.dashLeft-dt);
            bool jump=jumpPredictionQueued&&predicted.grounded&&me.stunLeft<=0;
            jumpPredictionQueued=false;
            if(jump){jumpAwaitingAck=true;jumpSequence=sequence+1;jumpStarted=Time.unscaledTime;}
            ArenaMap.Move(predicted,displacement,dt,jump);
        }
        void LateUpdate()
        {
            // Animator and the aim correction have now evaluated this frame's hand pose.
            if(World!=null&&World.ball.mode=="held"&&avatars.TryGetValue(World.ball.owner,out var holder)&&holder.BallGrip)
                ballVisual.position=holder.BallGrip.position;
            if(predictionReady&&LocalPlayer!=null)
            {
                Vector3 feet=ArenaView.ToUnity(predicted.position)+predictionVisualOffset;
                float dt=Mathf.Min(Time.deltaTime,.05f);
                Vector3 pivot=cameraFollow.Track(feet,predicted.grounded,dt);
                Quaternion rotation=Quaternion.Euler(pitch,yaw,0);
                Vector3 offset=rotation*new Vector3(.65f,.25f,-4.2f);float distance=offset.magnitude;
                float allowed=distance;
                if(Physics.SphereCast(pivot,.2f,offset.normalized,out RaycastHit hit,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    allowed=Mathf.Max(.35f,hit.distance-.15f);
                Vector3 desired=pivot+offset.normalized*cameraFollow.ObstructionDistance(allowed,dt);
                ViewCamera.transform.position=desired;
                ViewCamera.transform.rotation=rotation;
                if(visualShake>0){visualShake-=Time.deltaTime;ViewCamera.transform.position+=UnityEngine.Random.insideUnitSphere*visualShake*.15f;}
                HasTarget=false;
                foreach(var p in World.players)
                {
                    if(p.id==LocalId)continue;
                    Vector3 target=ArenaView.ToUnity(p.position)+Vector3.up*1.05f,viewport=ViewCamera.WorldToViewportPoint(target);
                    HasTarget=viewport.z>0&&viewport.x>.01f&&viewport.x<.99f&&viewport.y>.01f&&viewport.y<.99f&&
                        ArenaMap.Clear(ArenaView.ToShared(feet+Vector3.up*1.35f),ArenaView.ToShared(target));
                    TargetScreen=ViewCamera.WorldToScreenPoint(target+Vector3.up*.7f);
                }
            }
            else
            {
                float angle=Time.time*.045f;
                ViewCamera.transform.position=new Vector3(Mathf.Sin(angle)*33,28,-Mathf.Cos(angle)*33);
                ViewCamera.transform.LookAt(new Vector3(0,1,0));
            }
        }
        void UpdateVisuals(float dt)
        {
            if(World==null)
            {
                ballVisual.position=new Vector3(0,.65f+Mathf.Sin(Time.time*2)*.1f,0);ballFx.SetVisible(true);ballFx.Present(new BallState(),null);return;
            }
            foreach(var p in World.players)
            {
                PlayerAvatar avatar=avatars[p.id];Vector3 target=ArenaView.ToUnity(p.position);
                if(p.id==LocalId&&predictionReady)target=ArenaView.ToUnity(predicted.position)+predictionVisualOffset;
                else target=Vector3.Lerp(avatar.Root.transform.position,target,1-Mathf.Exp(-16*dt));
                avatar.Update(p,World.ball,target,ViewCamera,dt,p.id==LocalId,p.id==LocalId?yaw:p.yaw);
                if(p.id==LocalId){traveled+=Vector3.Distance(lastPosition,target);lastPosition=target;}
            }
            ballFx.ObserveExplosion(World);
            BallState b=World.ball;Vector3 pos=ArenaView.ToUnity(b.position);
            Transform grip=null;
            if(b.mode=="held"&&avatars.TryGetValue(b.owner,out var holder))
            {grip=holder.BallGrip;pos=grip?grip.position:holder.Root.transform.position+Vector3.up*1.25f+holder.Root.transform.forward*.7f;}
            else if(b.mode=="flying")
            {
                float ahead=Mathf.Min(StateAge,.07f);
                if(b.target!=0)pos+=ArenaView.ToUnity(b.velocity)*ahead;
                else
                {
                    float travel=(1-Mathf.Exp(-GameSimulation.FreeBallDrag*ahead))/GameSimulation.FreeBallDrag;
                    Vector3 terminal=Vector3.down*(GameSimulation.FreeBallGravity/GameSimulation.FreeBallDrag);
                    pos+=(ArenaView.ToUnity(b.velocity)-terminal)*travel+terminal*ahead;
                }
            }
            ballVisual.position=Vector3.Distance(ballVisual.position,pos)>4?pos:Vector3.Lerp(ballVisual.position,pos,1-Mathf.Exp(-35*dt));
            ballVisual.Rotate(new Vector3(150,90,60)*dt,Space.Self);
            ballFx.Present(b,grip);
            Color color=b.bomb?Color.Lerp(ArenaView.Coral,Color.white,(Mathf.Sin(Time.time*12)+1)*.25f):b.mode=="flying"?ArenaView.Coral:new Color(1,.67f,.13f);
            ballMaterial.color=color;ballMaterial.SetColor("_EmissionColor",color*.6f);ballLight.color=color;
            // Keep the effect driver alive after hiding the ball so its explosion can finish.
            ballFx.SetVisible(b.mode!="respawning");
        }
        void UpdateSmoke()
        {
            float elapsed=Time.unscaledTime-smokeStart;
            if(!captured&&elapsed>10&&!string.IsNullOrEmpty(smokeCapture))
            {captured=true;ScreenCapture.CaptureScreenshot(smokeCapture);}
            if(elapsed>smokeDuration)
            {
                bool ok=received>40&&smokeSawTwo&&traveled>.5f;
                Debug.Log("P90_SMOKE "+(ok?"PASS":"FAIL")+" localId="+LocalId+" snapshots="+received+" players="+(World==null?0:World.players.Length)+" distance="+traveled+" tick="+(World==null?0:World.tick));
                Application.Quit(ok?0:2);smoke=false;
            }
        }
        void OnDestroy(){connection?.Dispose();StopHosting();browser?.Dispose();Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
    }
}
