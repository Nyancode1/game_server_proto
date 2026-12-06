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
        // Throw charge shown on the HUD: counted on this client from the mouse so the bar never lags the snapshots.
        public float ChargeShown {get;private set;}
        bool cancelHeld;int lastShockSeen=-1;
        // Local player's ground speed (m/s), smoothed: drives the run bob, FOV kick and HUD speed lines.
        public float LocalSpeed {get;private set;}
        Vector3 lastFeet;float bobPhase,bobAmount,fovBoost;bool feetPrimed;
        public float StateAge {get;private set;}
        public string Status {get;private set;}="Same Wi-Fi / LAN: create a room, or join a nearby room.";
        public bool MenuOpen {get;private set;}=true;
        public PlayerState LocalPlayer {get{return World==null?null:Array.Find(World.players,p=>p.id==LocalId);}}
        public bool Connected {get{return connection!=null&&connection.Connected;}}
        public string Address="127.0.0.1",PlayerName="PLAYER";
        public int Port=7777;
        public string RoomName {get;private set;}="";
        // Address a friend on another network types in (router opened by UPnP), or why it is unavailable.
        public string InternetAddress {get;private set;}="";
        // Room code for friends (see RoomCodes). CodeLanOnly: the router refused UPnP, so it holds the LAN address.
        public string RoomCode {get;private set;}="";
        public bool CodeLanOnly {get;private set;}
        // Player-facing problem, as a Loc key ("error.full"...). The HUD shows it for a few seconds.
        public string ErrorKey {get;private set;}="";
        public float ErrorTime {get;private set;}
        public bool CreatingRoom {get{return hostRoutine!=null;}}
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
        // Steps (0.45 m boxes) move the feet a whole step in one tick. Only the drawn height eases over the step;
        // collision and the server are unchanged.
        float stepOffset;
        readonly SmoothCameraFollow cameraFollow=new SmoothCameraFollow();
        bool jumpPredictionQueued,jumpAwaitingAck;int jumpSequence;float jumpStarted;
        // One drawn ball per server ball: State.ball, and State.ball2 in two-ball rooms (hidden while "off").
        sealed class BallView
        {
            public readonly Transform Visual;public readonly TrailRenderer Trail;public readonly Light Light;
            public readonly BallFlightVfx Fx;public Material Material;
            // Ball model (the room's skin). Its Main material is tinted while the ball is pulled, hot or about to burst.
            public Color BaseColor=new Color(1,.67f,.13f),BaseEmission=Color.black;int skin=-1;Transform model;
            public void Skin(int index)
            {
                if(index==skin)return;skin=index;
                if(model)UnityEngine.Object.Destroy(model.gameObject);
                var built=Cosmetics.BuildBall(index,Visual,out var main);
                if(!built||!main){model=null;return;}
                model=built;model.localPosition=Vector3.zero;model.localRotation=Quaternion.identity;model.localScale=Vector3.one*.5f;
                var sphere=Visual.GetComponent<MeshRenderer>();if(sphere)sphere.enabled=false;
                var filter=Visual.GetComponent<MeshFilter>();if(filter)filter.sharedMesh=null;
                // The model has its own seams; the drawn ones are for the plain sphere.
                for(int i=Visual.childCount-1;i>=0;i--)if(Visual.GetChild(i).name.StartsWith("Ball seam"))UnityEngine.Object.Destroy(Visual.GetChild(i).gameObject);
                foreach(var r in model.GetComponentsInChildren<MeshRenderer>())r.enabled=Visual.gameObject.activeInHierarchy&&Light.enabled;
                Material=main;BaseColor=main.color;BaseEmission=main.IsKeywordEnabled("_EMISSION")?main.GetColor("_EmissionColor"):Color.black;
                if(BaseEmission==Color.black)Material.EnableKeyword("_EMISSION");
            }
            public BallView(Transform parent,string name)
            {
                Material=ArenaView.Surface(new Color(1,.65f,.12f),.5f);
                Visual=ArenaView.Shape(name,PrimitiveType.Sphere,parent,new Vector3(0,ArenaMap.BallRadius,0),Vector3.one*(ArenaMap.BallRadius*2),Material,false).transform;
                Trail=Visual.gameObject.AddComponent<TrailRenderer>();Trail.time=.38f;Trail.startWidth=.25f;Trail.endWidth=.015f;
                Trail.minVertexDistance=.06f;Trail.material=ArenaView.Surface(new Color(1,.45f,.1f),2);Trail.emitting=false;
                Fx=Visual.gameObject.AddComponent<BallFlightVfx>();Fx.Initialize(Trail);
                Light=Visual.gameObject.AddComponent<Light>();Light.range=3;Light.intensity=1.7f;Light.color=new Color(1,.55f,.1f);
            }
        }
        Transform entities;BallView[] balls;GravityFieldVfx fieldFx;GameObject arena;
        float yaw,pitch=12,sendTime,lastSnapshot,visualShake,connectStarted;
        InputCommand pending=new InputCommand();int sequence,lastRound,oldHp=2;
        bool wasPlaying,smoke,smokeSawTwo;float smokeStart,smokeDuration=14;string smokeCapture;bool captured;
        Vector3 lastPosition;float traveled;int received;
        string[] arguments;
        void Awake()
        {
            Application.runInBackground=true;
            GameSettings.Load();Loc.Load();
            // A window size given on the command line (the local test client) wins over the saved display mode.
            GameSettings.ApplyDisplay(Array.IndexOf(Environment.GetCommandLineArgs(),"-screen-width")<0);
            // Always rebuild from ArenaMap so the drawn court matches the server's collision data,
            // even if the saved scene still contains an older layout.
            var savedArena=GameObject.Find("P90 Arena");if(savedArena){savedArena.SetActive(false);Destroy(savedArena);}
            arena=ArenaView.Build();
            fieldFx=new GameObject("Gravity field effect").AddComponent<GravityFieldVfx>();
            ViewCamera=Camera.main;
            if(!ViewCamera){var cam=new GameObject("Main Camera");cam.tag="MainCamera";ViewCamera=cam.AddComponent<Camera>();cam.AddComponent<AudioListener>();}
            ViewCamera.fieldOfView=70;ViewCamera.nearClipPlane=.1f;ViewCamera.farClipPlane=180;
            ViewCamera.clearFlags=CameraClearFlags.SolidColor;ViewCamera.backgroundColor=ArenaView.Sky;
            entities=new GameObject("Network visuals").transform;
            balls=new[]{new BallView(entities,"Dodgeball"),new BallView(entities,"Dodgeball 2")};
            PlayerName=PlayerPrefs.GetString("P90.Name","PLAYER");Address=PlayerPrefs.GetString("P90.Address","127.0.0.1");
            arguments=Environment.GetCommandLineArgs();
            string address=Arg("--p90-connect"),name=Arg("--p90-name"),port=Arg("--p90-port");
            if(!string.IsNullOrEmpty(name))PlayerName=name;
            if(int.TryParse(port,out int commandPort)&&commandPort>0)Port=commandPort;
            if(!string.IsNullOrEmpty(address))Address=address;
            try{browser=new LanRoomBrowser();}catch(Exception e){Status="Room search failed: "+e.Message;}
            gameObject.AddComponent<GameAudio>().Initialize(this);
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
                    if(room.Name==roomName&&room.Players<room.Capacity){JoinRoom(room,PlayerName);yield break;}
                yield return null;
            }
            Status="Room not found. Check that both PCs are on the same network.";
        }
        public void RefreshRooms(){browser?.Search();}
        public void JoinRoom(LanRoom room,string name)
        {
            if(room==null||Busy||Connected)return;
            if(room.Players>=room.Capacity){Status="That room is full.";Fail("error.full");return;}
            Join(room.Address,name,room.Port);RoomName=room.Name;
        }
        public void Join(string address,string name,int port)
        {
            if(string.IsNullOrWhiteSpace(address)||port<1024||port>65535){Status="Enter a valid address and port (1024-65535).";Fail("error.code");return;}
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
        public void JoinWithCode(string code,string name)
        {
            if(Busy||Connected)return;
            if(!RoomCodes.TryDecode(code,out string address,out int port)){Fail("error.code");return;}
            Join(address,name,port);
        }
        public void SetPlayerName(string name)
        {
            PlayerName=GameSimulation.CleanName(name);
            try{PlayerPrefs.SetString("P90.Name",PlayerName);PlayerPrefs.Save();}catch(PlayerPrefsException){}
            SendProfile(); // In a room the new name shows to everyone at once.
        }
        void Fail(string key){ErrorKey=key;ErrorTime=Time.unscaledTime;}
        // The standard port keeps the room code short; if it is taken, JoinAfterServer retries on a free port.
        public void CreateRoom(string name){HostLocal(name,RoomCodes.DefaultPort);}
        public void HostLocal(string name,int port)
        {
            if(Busy||Connected){Status="Leave the current room before creating another.";return;}
            Disconnect(false);PlayerName=GameSimulation.CleanName(name);RoomName=PlayerName+" ROOM";
            string executable=FindServer();
            if(executable==null){Status="Server executable is missing. Rebuild the Windows client.";Fail("error.server");return;}
            try
            {
                var info=new System.Diagnostics.ProcessStartInfo(executable,"--port "+port+" --upnp --room-name \""+PlayerName+"\" --owner-pid "+System.Diagnostics.Process.GetCurrentProcess().Id)
                {UseShellExecute=false,CreateNoWindow=true,WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden,WorkingDirectory=Path.GetDirectoryName(executable),RedirectStandardOutput=true,RedirectStandardError=true};
                var process=new System.Diagnostics.Process{StartInfo=info};ownedServer=process;
                process.OutputDataReceived+=(_,e)=>{if(ReferenceEquals(ownedServer,process)&&e.Data!=null)hostMessages.Enqueue(e.Data);};
                process.ErrorDataReceived+=(_,e)=>{if(ReferenceEquals(ownedServer,process)&&e.Data!=null)hostMessages.Enqueue("ERROR "+e.Data);};
                process.Start();process.BeginOutputReadLine();process.BeginErrorReadLine();
                Status="Creating your room...";hostRoutine=StartCoroutine(JoinAfterServer(process,PlayerName,port));
            }
            catch(Exception e){StopHosting();Status="Could not create room: "+e.Message;Fail("error.create");}
        }
        IEnumerator JoinAfterServer(System.Diagnostics.Process process,string name,int requestedPort)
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
            hostRoutine=null;StopHosting();
            if(requestedPort!=0){HostLocal(name,0);yield break;}   // standard port busy: take any free one
            Status="Room creation failed. "+error;Fail("error.create");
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
            StopHosting();RoomName="";InternetAddress="";RoomCode="";CodeLanOnly=false;received=0;wasPlaying=false;smokeSawTwo=false;traveled=0;pending=new InputCommand();
            connection?.Dispose();connection=null;World=null;LocalId=0;predictionReady=false;
            predictionVisualOffset=Vector3.zero;stepOffset=0;cameraFollow.Reset();jumpPredictionQueued=jumpAwaitingAck=false;
            foreach(var avatar in avatars.Values)Destroy(avatar.Root);avatars.Clear();
            foreach(var b in balls){b.Trail.Clear();b.Fx.ResetPresentation();}
            fieldFx.ResetPresentation();lastPhase="";smokeReadySent=false;Status="Disconnected";if(openMenu)SetMenu(true);
        }
        public void SetMenu(bool value)
        {
            MenuOpen=value;Cursor.lockState=value||smoke?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=value||smoke;
        }
        void Update()
        {
            float dt=Mathf.Min(Time.deltaTime,.05f);
            browser?.Update(MenuOpen||!Connected);
            if(connection!=null)
            {
                if(connection.Connected&&!helloSent){helloSent=true;SendProfile();}
                while(connection.Read(out string text))
                {
                    try
                    {
                        var packet=JsonUtility.FromJson<Packet>(text);
                        if(packet.type=="error")
                        {
                            string error=packet.error??"";Disconnect();Status=error;
                            Fail(error=="kicked"?"error.kicked":error.Contains("full")?"error.full":error.Contains("in progress")?"error.playing":"error.connect");break;
                        }
                        if(packet.type=="state"&&packet.world!=null)ReceiveState(packet);
                    }
                    catch(Exception e){Debug.LogWarning("P90 invalid server snapshot: "+e.Message);}
                }
                if(connection!=null)
                {
                    Status=connection.Connected?(IsHosting?"YOUR ROOM  /  ":"CONNECTED  /  ")+(RoomName.Length>0?RoomName:Address+":"+Port)+(IsHosting&&InternetAddress.Length>0?"  /  INTERNET "+InternetAddress:""):connection.Status;
                    if(helloSent&&!connection.Connected)
                    {Disconnect();Status="Room closed or connection lost. Choose another room.";Fail("error.lost");}
                    else if(!helloSent&&!connection.Connected&&Time.unscaledTime-connectStarted>5.5f)
                    {string error=connection.Status;Disconnect();Status=error;Fail("error.connect");}
                }
            }
            if(ownedServer!=null&&hostRoutine==null&&ownedServer.HasExited)
            {Disconnect();Status="Room server stopped. Create a new room.";Fail("error.lost");}
            if(hostRoutine==null)while(hostMessages.TryDequeue(out string hostLine))
            {
                if(hostLine.StartsWith("ERROR "))Debug.LogWarning(hostLine.Substring(6));
                else if(hostLine.StartsWith("P90_PUBLIC "))
                {
                    InternetAddress=hostLine.Substring(11).Trim();
                    int colon=InternetAddress.LastIndexOf(':');
                    if(colon>0&&int.TryParse(InternetAddress.Substring(colon+1),out int publicPort)){RoomCode=RoomCodes.Encode(InternetAddress.Substring(0,colon),publicPort);CodeLanOnly=false;}
                }
                else if(hostLine.StartsWith("P90_PUBLIC_FAILED"))
                {
                    InternetAddress="LAN ONLY";Debug.LogWarning("Router did not open the port: "+hostLine.Substring(17).Trim());
                    RoomCode=RoomCodes.Encode(RoomCodes.LanAddress(),Port);CodeLanOnly=true;
                }
            }
            // The room's map (picked by the host in the lobby) decides both the collision data and the drawn arena.
            if(World!=null&&World.map!=ArenaView.BuiltMap)
            {
                ArenaMap.Use(World.map);
                if(arena){arena.SetActive(false);Destroy(arena);}
                arena=ArenaView.Build();ViewCamera.backgroundColor=ArenaView.Sky;
            }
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
                    pending.jump=pending.dash=pending.catchBall=pending.throwBall=pending.fake=pending.punch=pending.skill=pending.cancel=false;
                    sendTime=Time.unscaledTime+1f/30;
                }
            }
            UpdateVisuals(dt);
            if(smoke)UpdateSmoke();
        }
        // Level, rank and the equipped look come from this PC's profile; sent again whenever the look changes.
        public void SendProfile()
        {
            if(connection==null||!connection.Connected)return;
            var d=Progress.Data;
            connection.Send(new Packet{type="hello",name=PlayerName,level=d.level,rankPoints=d.rankPoints,color=d.color,hat=d.hat,trail=d.trail});
        }
        // Room lobby commands (ready, team, move, kick, host, shuffle, balance, balls, rounds, ranked, start, chat).
        // The server checks who may do what; the client only sends the wish.
        public void Lobby(string command,int target=0,int value=0,string text=null)
        {
            if(Connected)connection.Send(new Packet{type="lobby",command=command,target=target,value=value,text=text});
        }
        public bool IsHost {get{return World!=null&&World.hostId==LocalId;}}
        public BallState HeldBall {get{return World==null?null:World.ball.mode=="held"&&World.ball.owner==LocalId?World.ball:World.ball2!=null&&World.ball2.mode=="held"&&World.ball2.owner==LocalId?World.ball2:null;}}
        public BallState[] BallList {get{return World==null?new BallState[0]:World.ball2!=null&&World.ball2.mode!="off"?new[]{World.ball,World.ball2}:new[]{World.ball};}}
        // The ball a player is holding or has just thrown (for the arm pose), else the main ball.
        BallState BallFor(PlayerState p)
        {
            var b2=World.ball2;
            if(b2!=null&&b2.mode!="off"&&((b2.mode=="held"&&b2.owner==p.id)||(b2.mode=="flying"&&b2.thrower==p.id)))return b2;
            return World.ball;
        }
        // Out of the round: the camera follows a teammate who is still standing.
        public int SpectatingId {get;private set;}
        // What the last finished match gave on this PC (results screen), recorded once per match.
        public MatchReward LastReward {get;private set;}
        public int LastRewardMatch {get;private set;}=-1;
        string lastPhase="";bool smokeReadySent;float smokeStartSent;
        void ReceiveState(Packet packet)
        {
            World=packet.world;LocalId=packet.localId;lastSnapshot=Time.unscaledTime;received++;
            if(World.players.Length>=2&&World.phase=="playing")smokeSawTwo=true;
            if(World.phase=="matchOver"&&lastPhase!="matchOver"&&!smoke&&LocalPlayer!=null&&World.matchId!=LastRewardMatch)
            {LastReward=Progress.Record(World,LocalPlayer);LastRewardMatch=World.matchId;}
            lastPhase=World.phase;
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
            predicted.wallDashing=me.wallDashing;predicted.clingLeft=me.clingLeft;predicted.wallClings=me.wallClings;predicted.wallNormal=me.wallNormal;predicted.wallCooldown=me.wallCooldown;
            predicted.knockLeft=me.knockLeft;predicted.knockVelocity=me.knockVelocity;predicted.dazeLeft=me.dazeLeft;
            if(me.hp<oldHp)visualShake=.45f;oldHp=me.hp;lastRound=World.round;
            bool active=World.phase!="waiting";
            if(active&&!wasPlaying&&!smoke)SetMenu(false);
            if(!active&&!smoke)SetMenu(true);
            wasPlaying=active;ErrorKey="";
            if(received==1){Debug.Log("P90 connected: localId="+LocalId+" players="+World.players.Length);}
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
            Vector2 delta=Mouse.current.delta.ReadValue()*GameSettings.Sensitivity;yaw+=delta.x*.115f;pitch=Mathf.Clamp(pitch-delta.y*.115f,-50,60);
            var k=Keyboard.current;float x=(k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),z=(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0);
            Vector3 move=Quaternion.Euler(0,yaw,0)*new Vector3(x,0,z).normalized;
            pending.moveX=move.x;pending.moveZ=move.z;
            pending.jump|=k.spaceKey.wasPressedThisFrame;pending.dash|=k.leftShiftKey.wasPressedThisFrame;
            jumpPredictionQueued|=k.spaceKey.wasPressedThisFrame;
            bool holdingBall=HeldBall!=null;
            // Right click: catch when empty-handed, cancel the charge while holding the ball.
            bool right=Mouse.current.rightButton.wasPressedThisFrame;
            pending.catchBall|=(!holdingBall&&right)||k.eKey.wasPressedThisFrame;
            bool charging=holdingBall&&Mouse.current.leftButton.isPressed;
            if(holdingBall&&right&&charging){pending.cancel=true;cancelHeld=true;}
            if(!Mouse.current.leftButton.isPressed)cancelHeld=false;
            var self=LocalPlayer;
            ChargeShown=!holdingBall?0:self!=null&&self.bonusLeft>0?1:charging&&!cancelHeld?Mathf.Clamp01(ChargeShown+dt/1.1f):0;
            pending.fake|=k.fKey.wasPressedThisFrame;
            // Left click: charge/throw while holding the ball, punch while empty-handed.
            pending.punch|=!holdingBall&&Mouse.current.leftButton.wasPressedThisFrame;
            pending.skill|=k.qKey.wasPressedThisFrame;
            pending.charge=Mouse.current.leftButton.isPressed;
            pending.throwBall|=Mouse.current.leftButton.wasReleasedThisFrame;
        }
        void Predict(float dt)
        {
            predictionVisualOffset*=Mathf.Exp(-16*dt);stepOffset*=Mathf.Exp(-13*dt);
            if(!predictionReady||World.phase!="playing"||StateAge>.5f)return;
            var me=LocalPlayer;if(me==null)return;
            V3 move=new V3(pending.moveX,0,pending.moveZ);
            if(me.stunLeft>0)move=new V3();
            V3 walk=move*(GameSimulation.MoveSpeed(yaw,me.charging,move)*(me.dazeLeft>0?GameSimulation.DazeSpeed:1)*dt);
            bool jump=jumpPredictionQueued&&predicted.grounded&&me.stunLeft<=0;
            jumpPredictionQueued=false;
            if(jump){jumpAwaitingAck=true;jumpSequence=sequence+1;jumpStarted=Time.unscaledTime;}
            float beforeY=predicted.position.y;bool wasGrounded=predicted.grounded;
            GameSimulation.Locomote(predicted,walk,dt,jump);
            float rise=predicted.position.y-beforeY;
            if(wasGrounded&&predicted.grounded&&!jump&&Mathf.Abs(rise)>.06f)stepOffset=Mathf.Clamp(stepOffset-rise,-.6f,.6f);
        }
        void LateUpdate()
        {
            // Animator and the aim correction have now evaluated this frame's hand pose.
            if(World!=null)
            {
                var list=BallList;
                for(int i=0;i<list.Length;i++)
                    if(list[i].mode=="held"&&avatars.TryGetValue(list[i].owner,out var holder)&&holder.BallGrip)balls[i].Visual.position=holder.BallGrip.position;
            }
            if(predictionReady&&LocalPlayer!=null)
            {
                Vector3 feet=ArenaView.ToUnity(predicted.position)+predictionVisualOffset+Vector3.up*stepOffset;
                var me=LocalPlayer;SpectatingId=0;
                if(me.hp<=0&&World.phase=="playing")
                    foreach(var mate in World.players)
                        if(mate.id!=LocalId&&mate.team==me.team&&mate.hp>0&&avatars.TryGetValue(mate.id,out var view)){feet=view.Root.transform.position;SpectatingId=mate.id;break;}
                float dt=Mathf.Min(Time.deltaTime,.05f);
                Vector3 pivot=cameraFollow.Track(feet,predicted.grounded,dt);
                Quaternion rotation=Quaternion.Euler(pitch,yaw,0);
                Vector3 offset=rotation*new Vector3(.65f,.25f,-4.2f);float distance=offset.magnitude;
                float allowed=distance;
                if(Physics.SphereCast(pivot,.2f,offset.normalized,out RaycastHit hit,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    allowed=Mathf.Max(.35f,hit.distance-.15f);
                Vector3 desired=pivot+offset.normalized*cameraFollow.ObstructionDistance(allowed,dt);
                // Ground speed from the drawn feet, smoothed so prediction corrections do not flicker it.
                Vector3 step=feet-lastFeet;step.y=0;float speedNow=feetPrimed&&dt>.0001f?step.magnitude/dt:0;lastFeet=feet;feetPrimed=true;
                LocalSpeed=Mathf.Lerp(LocalSpeed,Mathf.Min(speedNow,25),1-Mathf.Exp(-10*dt));
                // Run bob: small, smooth and only while running on the ground. No roll, so it stays easy on the stomach.
                bool rolling=predicted.dashLeft>0||predicted.knockLeft>0;
                float bobTarget=predicted.grounded&&!rolling?Mathf.Clamp01((LocalSpeed-1)/7):0;
                bobAmount=Mathf.Lerp(bobAmount,bobTarget,1-Mathf.Exp(-8*dt));
                bobPhase+=dt*Mathf.PI*2*1.3f*Mathf.Clamp(LocalSpeed/8,.5f,1.2f);
                Vector3 bob=(Vector3.up*Mathf.Sin(bobPhase*2)*.028f+rotation*Vector3.right*Mathf.Sin(bobPhase)*.014f)*bobAmount;
                // FOV opens a little above running speed: rolls, wall dashes and blasts feel faster.
                fovBoost=Mathf.Lerp(fovBoost,6*Mathf.Clamp01((LocalSpeed-8.5f)/9),1-Mathf.Exp(-6*dt));
                ViewCamera.fieldOfView=70+fovBoost;
                ViewCamera.transform.position=desired+bob;
                ViewCamera.transform.rotation=rotation;
                if(visualShake>0)
                {
                    // Smooth noise rather than a random jump every frame: a jolt, not a jitter.
                    visualShake=Mathf.Max(0,visualShake-Time.deltaTime);float t=Time.time*28,k=visualShake*visualShake*1.6f;
                    Vector3 jolt=new Vector3(Mathf.PerlinNoise(t,.3f)-.5f,Mathf.PerlinNoise(.7f,t)-.5f,0)*k;
                    ViewCamera.transform.position+=rotation*jolt;
                }
                // Lock-on preview: the visible rival nearest the centre of the screen (teammates are never targets).
                HasTarget=false;float best=float.MaxValue;
                foreach(var p in World.players)
                {
                    if(p.id==LocalId||p.team==me.team||p.hp<=0)continue;
                    Vector3 target=ArenaView.ToUnity(p.position)+Vector3.up*1.05f,viewport=ViewCamera.WorldToViewportPoint(target);
                    bool visible=viewport.z>0&&viewport.x>.01f&&viewport.x<.99f&&viewport.y>.01f&&viewport.y<.99f&&
                        ArenaMap.Clear(ArenaView.ToShared(feet+Vector3.up*1.35f),ArenaView.ToShared(target));
                    float off=(new Vector2(viewport.x,viewport.y)-new Vector2(.5f,.5f)).sqrMagnitude;
                    if(visible&&off<best){best=off;HasTarget=true;TargetScreen=ViewCamera.WorldToScreenPoint(target+Vector3.up*.7f);}
                }
            }
            else
            {
                ViewCamera.fieldOfView=70;fovBoost=0;feetPrimed=false;LocalSpeed=0;
                float angle=Time.time*.045f;
                ViewCamera.transform.position=new Vector3(Mathf.Sin(angle)*38,28,-Mathf.Cos(angle)*38);
                ViewCamera.transform.LookAt(new Vector3(0,1,0));
            }
        }
        void UpdateVisuals(float dt)
        {
            if(World==null)
            {
                balls[0].Visual.position=new Vector3(0,.65f+Mathf.Sin(Time.time*2)*.1f,0);balls[0].Fx.SetVisible(true);balls[0].Fx.Present(new BallState(),null);
                balls[1].Fx.SetVisible(false);return;
            }
            foreach(var p in World.players)
            {
                PlayerAvatar avatar=avatars[p.id];Vector3 target=ArenaView.ToUnity(p.position);
                if(p.id==LocalId&&predictionReady)target=ArenaView.ToUnity(predicted.position)+predictionVisualOffset+Vector3.up*stepOffset;
                else
                {
                    Vector3 from=avatar.Root.transform.position;
                    // Height eases slower than ground position when the rival walks up or down a step.
                    bool step=p.grounded&&Mathf.Abs(target.y-from.y)>.06f&&Mathf.Abs(target.y-from.y)<.7f;
                    target=Vector3.Lerp(from,target,1-Mathf.Exp(-16*dt));
                    if(step)target.y=Mathf.Lerp(from.y,ArenaView.ToUnity(p.position).y,1-Mathf.Exp(-11*dt));
                }
                avatar.Update(p,BallFor(p),target,ViewCamera,dt,p.id==LocalId,p.id==LocalId?yaw:p.yaw);
                if(p.id==LocalId){traveled+=Vector3.Distance(lastPosition,target);lastPosition=target;}
            }
            balls[0].Fx.ObserveExplosion(World);balls[0].Fx.ObserveShock(World);fieldFx.Observe(World);
            var self=LocalPlayer;if(self!=null&&World.shockId!=lastShockSeen&&lastShockSeen>=0&&self.knockLeft>0)visualShake=Mathf.Max(visualShake,.4f);
            lastShockSeen=World.shockId;
            for(int i=0;i<balls.Length;i++)
            {
                balls[i].Skin(World.ballSkin);
                BallState b=i==0?World.ball:World.ball2;
                if(b==null||b.mode=="off"){balls[i].Fx.SetVisible(false);balls[i].Trail.Clear();continue;}
                PresentBall(balls[i],b,dt);
            }
        }
        void PresentBall(BallView view,BallState b,float dt)
        {
            Vector3 pos=ArenaView.ToUnity(b.position);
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
            view.Visual.position=Vector3.Distance(view.Visual.position,pos)>4?pos:Vector3.Lerp(view.Visual.position,pos,1-Mathf.Exp(-35*dt));
            view.Visual.Rotate(new Vector3(150,90,60)*dt,Space.Self);
            // Rally heat: a flying ball shows the heat it was thrown with; a held or loose ball shows the heat built so far.
            int heat=b.mode=="flying"?b.heat:b.mode=="respawning"?0:GameSimulation.HeatLevel(World.rally);
            // The thrower's bought trail colour (look only).
            Color? tint=null;
            var thrower=b.mode=="flying"?Array.Find(World.players,p=>p.id==b.thrower):null;
            if(thrower!=null&&Cosmetics.Trail(thrower.trail,out Color trailColor))tint=trailColor;
            view.Fx.Present(b,grip,heat,tint);
            // The skin keeps its own colours unless the ball is pulled, about to burst or hot from a rally.
            bool plain=b.mode!="pulled"&&!b.bomb&&heat<=0;
            Color color=b.mode=="pulled"?new Color(.62f,.4f,1f):b.bomb?Color.Lerp(ArenaView.Coral,Color.white,(Mathf.Sin(Time.time*12)+1)*.25f):
                heat>0?Color.Lerp(BallFlightVfx.HeatColor(heat),Color.white,(Mathf.Sin(Time.time*(6+4*heat))+1)*.12f):
                b.mode=="flying"?tint??ArenaView.Coral:new Color(1,.67f,.13f);
            view.Material.color=plain?view.BaseColor:color;
            view.Material.SetColor("_EmissionColor",plain?(view.BaseEmission+(b.mode=="flying"?color*.35f:Color.black)):color*(.6f+.7f*heat));view.Light.color=color;
            view.Light.intensity=1.7f+1.1f*heat;view.Light.range=3+1.2f*heat;
            // Keep the effect driver alive after hiding the ball so its explosion can finish.
            view.Fx.SetVisible(b.mode!="respawning");
        }
        void UpdateSmoke()
        {
            float elapsed=Time.unscaledTime-smokeStart;
            if(Connected&&World!=null&&World.phase=="waiting")
            {
                if(!IsHost&&!smokeReadySent){Lobby("ready",0,1);smokeReadySent=true;}
                if(IsHost&&World.players.Length>=2&&Time.unscaledTime-smokeStartSent>1){Lobby("start");smokeStartSent=Time.unscaledTime;}
            }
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
