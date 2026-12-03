using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace DodgeballPrototype
{
    public sealed class PrototypeHud : MonoBehaviour
    {
        DodgeballGame game;Canvas canvas;TMP_FontAsset font;
        GameObject menu,gameHud,resume;
        GameObject lanActions,directActions,emptyRooms;
        UnityEngine.UI.Button createRoom,leaveRoom,secondClient,directJoin,previousPage,nextPage;
        TMP_Text leaveCaption,directCaption,roomCount,roomPageLabel,roomHelp;
        bool directMode;int roomPage;
        readonly GameObject[] roomRows=new GameObject[4];
        readonly TMP_Text[] roomNames=new TMP_Text[4],roomDetails=new TMP_Text[4];
        readonly UnityEngine.UI.Button[] joinRoom=new UnityEngine.UI.Button[4];
        readonly LanRoom[] displayedRooms=new LanRoom[4];
        TMP_InputField address,nameField,portField;
        TMP_Text connection,score,round,notice,health,enemyHealth,action,chargeLabel,holdLabel,catchStatus,dashStatus,targetLabel,warning,menuStatus,ballHint;
        RectTransform chargeFill,holdFill,chargeTrack,holdTrack,target;
        UnityEngine.UI.Image hurtOverlay;
        int lastHp=2;float hurt;
        static readonly Color Ink=new Color(.035f,.055f,.08f),Muted=new Color(.55f,.66f,.73f),Paper=new Color(.9f,.96f,.98f);

        public void Initialize(DodgeballGame owner)
        {
            game=owner;font=Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            var root=new GameObject("P90 Interface",typeof(RectTransform),typeof(Canvas),typeof(UnityEngine.UI.CanvasScaler),typeof(UnityEngine.UI.GraphicRaycaster));
            canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=10;
            var scaler=root.GetComponent<UnityEngine.UI.CanvasScaler>();scaler.uiScaleMode=UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=.5f;
            if(!FindFirstObjectByType<EventSystem>())
            {var events=new GameObject("P90 Event System",typeof(EventSystem),typeof(InputSystemUIInputModule));events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();}

            gameHud=Node("Game HUD",root.transform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero).gameObject;
            Panel("Top ribbon",gameHud.transform,new Vector2(0,1),new Vector2(1,1),new Vector2(0,-48),new Vector2(0,96),new Color(Ink.r,Ink.g,Ink.b,.92f));
            Panel("Bottom ribbon",gameHud.transform,new Vector2(0,0),new Vector2(1,0),new Vector2(0,54),new Vector2(0,108),new Color(Ink.r,Ink.g,Ink.b,.76f));
            Label("Brand",gameHud.transform,"P90  /  CURVEBALL",22,new Vector2(0,1),new Vector2(34,-30),new Vector2(350,35),Paper,TextAlignmentOptions.Left);
            connection=Label("Connection",gameHud.transform,"CONNECTING",13,new Vector2(0,1),new Vector2(34,-64),new Vector2(480,24),Muted,TextAlignmentOptions.Left);
            score=Label("Match score",gameHud.transform,"0  :  0",36,new Vector2(.5f,1),new Vector2(0,-36),new Vector2(220,48),Paper,TextAlignmentOptions.Center);
            round=Label("Round",gameHud.transform,"FIRST TO TWO ROUNDS",13,new Vector2(.5f,1),new Vector2(0,-72),new Vector2(300,24),Muted,TextAlignmentOptions.Center);
            health=Label("Your health",gameHud.transform,"YOU  2 / 2",21,new Vector2(0,1),new Vector2(34,-120),new Vector2(320,36),ArenaView.Cyan,TextAlignmentOptions.Left);
            enemyHealth=Label("Opponent health",gameHud.transform,"RIVAL  2 / 2",21,new Vector2(1,1),new Vector2(-34,-120),new Vector2(320,36),ArenaView.Coral,TextAlignmentOptions.Right);
            Label("Menu hint",gameHud.transform,"ESC   MENU",15,new Vector2(1,1),new Vector2(-34,-40),new Vector2(200,30),Muted,TextAlignmentOptions.Right);
            notice=Label("Announcement",gameHud.transform,"WAITING FOR OPPONENT",28,new Vector2(.5f,1),new Vector2(0,-185),new Vector2(1000,80),Paper,TextAlignmentOptions.Center);
            warning=Label("Incoming warning",gameHud.transform,"",22,new Vector2(.5f,.5f),new Vector2(0,150),new Vector2(700,40),ArenaView.Coral,TextAlignmentOptions.Center);
            action=Label("Action",gameHud.transform,"FIND THE BALL",19,new Vector2(.5f,0),new Vector2(0,163),new Vector2(600,35),Paper,TextAlignmentOptions.Center);
            action.gameObject.SetActive(false);
            chargeTrack=Panel("Charge track",gameHud.transform,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,82),new Vector2(380,8),new Color(.15f,.22f,.27f));
            chargeFill=Panel("Charge fill",gameHud.transform,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(-190,82),new Vector2(0,8),ArenaView.Cyan);
            chargeFill.pivot=new Vector2(0,.5f);
            chargeLabel=Label("Charge label",gameHud.transform,"",13,new Vector2(.5f,0),new Vector2(0,57),new Vector2(440,25),Muted,TextAlignmentOptions.Center);
            holdTrack=Panel("Hold track",gameHud.transform,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,44),new Vector2(380,4),new Color(.15f,.22f,.27f));
            holdFill=Panel("Hold fill",gameHud.transform,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(-190,44),new Vector2(0,4),ArenaView.Coral);holdFill.pivot=new Vector2(0,.5f);
            holdLabel=Label("Hold label",gameHud.transform,"",13,new Vector2(.5f,0),new Vector2(0,16),new Vector2(440,25),ArenaView.Coral,TextAlignmentOptions.Center);
            catchStatus=Label("Catch state",gameHud.transform,"E / RMB   CATCH",18,new Vector2(0,0),new Vector2(34,57),new Vector2(360,32),Paper,TextAlignmentOptions.Left);
            dashStatus=Label("Dash state",gameHud.transform,"SHIFT   ROLL",18,new Vector2(0,0),new Vector2(34,21),new Vector2(360,32),Paper,TextAlignmentOptions.Left);
            // A light crosshair leaves the curved projectile visible.
            Panel("Crosshair H",gameHud.transform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(15,2),Paper);
            Panel("Crosshair V",gameHud.transform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(2,15),Paper);
            target=Node("Target marker",gameHud.transform,Vector2.zero,Vector2.zero,Vector2.zero,new Vector2(170,60));
            targetLabel=Label("Lock text",target,"[  LOCK  ]",19,new Vector2(.5f,.5f),Vector2.zero,new Vector2(170,60),ArenaView.Coral,TextAlignmentOptions.Center);
            target.gameObject.SetActive(false);
            ballHint=Label("Loose ball marker",gameHud.transform,"BALL",15,new Vector2(.5f,.5f),Vector2.zero,new Vector2(220,38),new Color(1,.72f,.25f),TextAlignmentOptions.Center);
            hurtOverlay=Panel("Hit flash",root.transform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero,new Color(1,.1f,.05f,0)).GetComponent<UnityEngine.UI.Image>();

            menu=Node("Connection menu",root.transform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero).gameObject;
            Panel("Menu shade",menu.transform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero,new Color(.02f,.035f,.055f,.55f));
            var panel=Panel("Menu panel",menu.transform,new Vector2(0,.5f),new Vector2(0,.5f),new Vector2(320,0),new Vector2(560,820),new Color(.025f,.045f,.065f,.97f));
            Panel("Accent",panel,new Vector2(0,1),new Vector2(0,1),new Vector2(30,-38),new Vector2(48,5),ArenaView.Coral);
            Label("Edition",panel,"01 / SAME WI-FI ARENA",13,new Vector2(0,1),new Vector2(30,-68),new Vector2(480,25),Muted,TextAlignmentOptions.Left);
            Label("Title",panel,"P90",84,new Vector2(0,1),new Vector2(26,-137),new Vector2(470,100),Paper,TextAlignmentOptions.Left);
            Label("Subtitle",panel,"CURVEBALL",32,new Vector2(0,1),new Vector2(30,-212),new Vector2(470,45),ArenaView.Cyan,TextAlignmentOptions.Left);
            Label("Description",panel,"Curve your shot. Read the feint.\nCatch it. Send it back.",18,new Vector2(0,1),new Vector2(30,-279),new Vector2(480,65),Muted,TextAlignmentOptions.Left);
            nameField=Input(panel,"PLAYER NAME",game.PlayerName,new Vector2(30,-360),new Vector2(490,46));
            lanActions=Node("LAN actions",panel,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero).gameObject;
            createRoom=Button(lanActions.transform,"CREATE ROOM",new Vector2(30,-440),new Vector2(490,52),ArenaView.Coral,()=>game.CreateRoom(nameField.text));
            Button(lanActions.transform,"FIND ROOMS / REFRESH",new Vector2(30,-502),new Vector2(490,52),new Color(.13f,.25f,.3f),game.RefreshRooms);
            secondClient=Button(lanActions.transform,"OPEN SECOND CLIENT / LOCAL TEST",new Vector2(30,-564),new Vector2(490,42),new Color(.08f,.14f,.19f),game.OpenSecondClient);
            directActions=Node("Direct connection",panel,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero).gameObject;
            address=Input(directActions.transform,"SERVER ADDRESS",game.Address,new Vector2(30,-444),new Vector2(355,46));
            portField=Input(directActions.transform,"PORT",game.Port.ToString(),new Vector2(400,-444),new Vector2(120,46));portField.contentType=TMP_InputField.ContentType.IntegerNumber;
            directJoin=Button(directActions.transform,"JOIN SERVER",new Vector2(30,-514),new Vector2(490,52),new Color(.13f,.25f,.3f),()=>game.Join(address.text,nameField.text,ReadPort()));
            directActions.SetActive(false);
            directCaption=Button(panel,"DIRECT IP / ADVANCED",new Vector2(30,-638),new Vector2(490,32),new Color(.08f,.14f,.19f),()=>directMode=!directMode).GetComponentInChildren<TMP_Text>();
            resume=Button(panel,"RESUME",new Vector2(30,-690),new Vector2(235,40),new Color(.08f,.14f,.19f),()=>game.SetMenu(false)).gameObject;
            leaveRoom=Button(panel,"LEAVE ROOM",new Vector2(285,-690),new Vector2(235,40),new Color(.08f,.14f,.19f),()=>game.Disconnect());
            leaveCaption=leaveRoom.GetComponentInChildren<TMP_Text>();
            menuStatus=Label("Menu status",panel,game.Status,13,new Vector2(0,1),new Vector2(30,-759),new Vector2(490,65),Muted,TextAlignmentOptions.TopLeft);
            var roomsPanel=Panel("Nearby rooms",menu.transform,new Vector2(1,.5f),new Vector2(1,.5f),new Vector2(-470,40),new Vector2(820,660),new Color(.025f,.045f,.065f,.95f));
            Label("Rooms title",roomsPanel,"NEARBY ROOMS",30,new Vector2(0,1),new Vector2(30,-36),new Vector2(720,45),Paper,TextAlignmentOptions.Left);
            roomCount=Label("Room count",roomsPanel,"SEARCHING YOUR NETWORK...",14,new Vector2(0,1),new Vector2(30,-88),new Vector2(720,30),ArenaView.Cyan,TextAlignmentOptions.Left);
            for(int i=0;i<roomRows.Length;i++)
            {
                int slot=i;
                var row=Panel("Room "+i,roomsPanel,new Vector2(0,1),new Vector2(0,1),new Vector2(30,-140-i*94),new Vector2(760,84),new Color(.07f,.12f,.16f));row.pivot=new Vector2(0,1);roomRows[i]=row.gameObject;
                roomNames[i]=Label("Room name",row,"",20,new Vector2(0,1),new Vector2(18,-15),new Vector2(550,30),Paper,TextAlignmentOptions.Left);roomNames[i].richText=false;
                roomDetails[i]=Label("Players",row,"",14,new Vector2(0,1),new Vector2(18,-49),new Vector2(550,24),Muted,TextAlignmentOptions.Left);
                joinRoom[i]=Button(row,"JOIN",new Vector2(606,-22),new Vector2(135,40),new Color(.13f,.3f,.34f),()=>game.JoinRoom(displayedRooms[slot],nameField.text));
            }
            emptyRooms=Label("No rooms",roomsPanel,"NO ROOMS YET\n<size=18>Ask your friend to choose CREATE ROOM.</size>",25,new Vector2(.5f,1),new Vector2(0,-235),new Vector2(720,130),Muted,TextAlignmentOptions.Center).gameObject;
            previousPage=Button(roomsPanel,"<",new Vector2(30,-544),new Vector2(60,40),new Color(.08f,.14f,.19f),()=>roomPage--);
            nextPage=Button(roomsPanel,">",new Vector2(730,-544),new Vector2(60,40),new Color(.08f,.14f,.19f),()=>roomPage++);
            roomPageLabel=Label("Room page",roomsPanel,"",15,new Vector2(.5f,1),new Vector2(0,-553),new Vector2(300,30),Muted,TextAlignmentOptions.Center);
            roomHelp=Label("Room help",roomsPanel,"Same Wi-Fi / LAN. Rooms refresh automatically.\nAllow the game and server on your private network if Windows asks.",14,new Vector2(0,1),new Vector2(30,-603),new Vector2(760,45),Muted,TextAlignmentOptions.Left);
            Label("Arena caption",menu.transform,"THE COURT IS YOUR SHIELD",25,new Vector2(1,0),new Vector2(-45,95),new Vector2(760,45),Paper,TextAlignmentOptions.Right);
            Label("Arena subcaption",menu.transform,"1V1   /   TWO LIVES   /   FIRST TO TWO",14,new Vector2(1,0),new Vector2(-45,55),new Vector2(700,30),Muted,TextAlignmentOptions.Right);
        }
        int ReadPort(){return int.TryParse(portField.text,out int n)?n:0;}
        void UpdateRoomMenu()
        {
            lanActions.SetActive(!directMode);directActions.SetActive(directMode);
            directCaption.text=directMode?"BACK TO LAN ROOMS":"DIRECT IP / ADVANCED";
            bool available=!game.Connected&&!game.Busy;
            createRoom.interactable=available;directJoin.interactable=available;secondClient.interactable=game.Connected;
            leaveRoom.interactable=game.Connected||game.IsHosting||game.Busy;
            leaveCaption.text=game.IsHosting?"CLOSE ROOM":game.Busy?"CANCEL":"LEAVE ROOM";
            var rooms=game.Rooms;int pages=Mathf.Max(1,(rooms.Count+3)/4);
            roomPage=Mathf.Clamp(roomPage,0,pages-1);
            previousPage.interactable=roomPage>0;nextPage.interactable=roomPage+1<pages;
            roomPageLabel.text=(roomPage+1)+" / "+pages;
            roomCount.text=rooms.Count+" ROOM"+(rooms.Count==1?"":"S")+" FOUND / SAME NETWORK";
            emptyRooms.SetActive(rooms.Count==0);
            roomHelp.text=rooms.Count==0&&!string.IsNullOrEmpty(game.DiscoveryError)?"Search unavailable. Check your network or use DIRECT IP.":
                "Same Wi-Fi / LAN. Rooms refresh automatically.\nAllow the game and server on your private network if Windows asks.";
            for(int i=0;i<roomRows.Length;i++)
            {
                int index=roomPage*4+i;bool visible=index<rooms.Count;roomRows[i].SetActive(visible);
                displayedRooms[i]=visible?rooms[index]:null;if(!visible)continue;
                var room=rooms[index];roomNames[i].text=room.Name;
                roomDetails[i].text=room.Players+" / 2 PLAYERS"+(room.Players>=2?"   /   FULL":"   /   READY TO JOIN");
                joinRoom[i].interactable=available&&room.Players<2;
            }
        }
        void LateUpdate()
        {
            if(!game||!canvas)return;
            menu.SetActive(game.MenuOpen);resume.SetActive(game.Connected);menuStatus.text=game.Status;
            if(game.MenuOpen)UpdateRoomMenu();
            gameHud.SetActive(!game.MenuOpen);
            var w=game.World;var me=game.LocalPlayer;
            if(w==null||me==null){target.gameObject.SetActive(false);return;}
            connection.text=game.IsHosting?"ROOM HOST":"CONNECTED";
            PlayerState enemy=System.Array.Find(w.players,p=>p.id!=game.LocalId);
            score.text=me.wins+"  :  "+(enemy==null?0:enemy.wins);
            round.text="ROUND "+w.round+"    /    FIRST TO TWO";
            health.text="YOU   "+me.hp+" / 2";enemyHealth.text=enemy==null?"WAITING FOR RIVAL":enemy.name.ToUpperInvariant()+"   "+enemy.hp+" / 2";
            health.color=game.LocalId==1?ArenaView.Cyan:ArenaView.Coral;
            enemyHealth.color=game.LocalId==1?ArenaView.Coral:ArenaView.Cyan;
            // Server notices also describe feints and ordinary actions. Only match phases belong on the HUD.
            notice.text=w.phase=="waiting"?"WAITING FOR OPPONENT":
                w.phase=="countdown"?"ROUND "+w.round+"   /   "+Mathf.CeilToInt(w.phaseLeft):
                w.phase=="roundOver"||w.phase=="matchOver"?w.notice:"";
            bool holding=w.ball.mode=="held"&&w.ball.owner==game.LocalId;
            chargeTrack.gameObject.SetActive(holding);holdTrack.gameObject.SetActive(holding);
            action.text="";
            chargeFill.sizeDelta=new Vector2(380*(holding?(me.bonusLeft>0?1:me.charge):0),8);
            chargeLabel.text=holding?"CHARGE  "+Mathf.RoundToInt((me.bonusLeft>0?1:me.charge)*100)+"%":"";
            holdFill.sizeDelta=new Vector2(380*(holding?Mathf.Clamp01(w.ball.holdLeft/10):0),4);
            holdLabel.text=holding?"THROW WITHIN "+w.ball.holdLeft.ToString("0.0")+"s":w.ball.bomb?"OVERTIME / BOMB BALL":"";
            catchStatus.text=me.catchLeft>0&&me.catchArmed?"CATCH   ACTIVE":me.catchCooldown>0?"CATCH   "+me.catchCooldown.ToString("0.0")+"s":"E / RMB   CATCH";
            dashStatus.text=me.dashCooldown>0?"ROLL   "+me.dashCooldown.ToString("0.0")+"s":"SHIFT   ROLL READY";
            warning.text=game.StateAge>1?"CONNECTION DELAY":"";
            ballHint.gameObject.SetActive(w.ball.mode=="ground"||w.ball.mode=="falling");
            if(ballHint.gameObject.activeSelf)
            {
                Vector3 ballPosition=ArenaView.ToUnity(w.ball.position),screen=game.ViewCamera.WorldToScreenPoint(ballPosition+Vector3.up*.6f);
                float distance=Vector3.Distance(ballPosition,ArenaView.ToUnity(me.position));
                bool behind=screen.z<0;
                if(behind){screen.x=Vector3.Dot(game.ViewCamera.transform.right,ballPosition-game.ViewCamera.transform.position)>0?Screen.width-130:130;screen.y=Screen.height*.5f;}
                screen.x=Mathf.Clamp(screen.x,120,Screen.width-120);screen.y=Mathf.Clamp(screen.y,190,Screen.height-180);
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform,screen,null,out Vector2 ballPoint);
                ballHint.rectTransform.anchoredPosition=ballPoint;ballHint.text=(behind?"BEHIND / ":"")+"BALL  "+distance.ToString("0")+"m";
            }
            target.gameObject.SetActive(game.HasTarget&&holding&&!game.MenuOpen);
            if(target.gameObject.activeSelf)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform,game.TargetScreen,null,out Vector2 point);
                target.anchorMin=target.anchorMax=new Vector2(.5f,.5f);target.anchoredPosition=point;
            }
            if(me.hp<lastHp)hurt=.3f;lastHp=me.hp;hurt=Mathf.Max(0,hurt-Time.deltaTime);
            hurtOverlay.color=new Color(1,.12f,.05f,hurt*.7f);
        }
        RectTransform Node(string name,Transform parent,Vector2 min,Vector2 max,Vector2 pos,Vector2 size)
        {
            var go=new GameObject(name,typeof(RectTransform));var rt=(RectTransform)go.transform;rt.SetParent(parent,false);
            rt.anchorMin=min;rt.anchorMax=max;rt.pivot=new Vector2(.5f,.5f);rt.sizeDelta=size;rt.anchoredPosition=pos;return rt;
        }
        RectTransform Panel(string name,Transform parent,Vector2 min,Vector2 max,Vector2 pos,Vector2 size,Color color)
        {var rt=Node(name,parent,min,max,pos,size);var image=rt.gameObject.AddComponent<UnityEngine.UI.Image>();image.color=color;image.raycastTarget=false;return rt;}
        TMP_Text Label(string name,Transform parent,string text,float size,Vector2 anchor,Vector2 pos,Vector2 dimensions,Color color,TextAlignmentOptions align)
        {
            var rt=Node(name,parent,anchor,anchor,pos,dimensions);rt.pivot=new Vector2(anchor.x,anchor.y);
            // Coordinates name the center line vertically for HUD labels; top/bottom anchor pivots keep margins stable.
            var label=rt.gameObject.AddComponent<TextMeshProUGUI>();label.font=font;label.text=text;label.fontSize=size;
            label.color=color;label.alignment=align;label.raycastTarget=false;label.textWrappingMode=TextWrappingModes.Normal;return label;
        }
        TMP_InputField Input(Transform parent,string title,string text,Vector2 pos,Vector2 size)
        {
            Label(title,parent,title,12,new Vector2(0,1),pos+new Vector2(0,25),new Vector2(size.x,22),Muted,TextAlignmentOptions.Left);
            var rt=Panel(title+" Field",parent,new Vector2(0,1),new Vector2(0,1),pos,size,new Color(.08f,.13f,.18f));rt.pivot=new Vector2(0,1);
            var image=rt.GetComponent<UnityEngine.UI.Image>();image.raycastTarget=true;
            var input=rt.gameObject.AddComponent<TMP_InputField>();input.targetGraphic=image;
            var area=Node("Text area",rt,Vector2.zero,Vector2.one,Vector2.zero,new Vector2(-24,-6));
            var mask=area.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var textRect=Node("Text",area,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            var label=textRect.gameObject.AddComponent<TextMeshProUGUI>();label.font=font;label.fontSize=19;label.color=Paper;label.alignment=TextAlignmentOptions.MidlineLeft;label.raycastTarget=false;
            input.textViewport=area;input.textComponent=label;input.text=text;input.characterLimit=title=="PLAYER NAME"?16:80;
            input.caretColor=ArenaView.Cyan;input.customCaretColor=true;return input;
        }
        UnityEngine.UI.Button Button(Transform parent,string caption,Vector2 pos,Vector2 size,Color color,UnityEngine.Events.UnityAction click)
        {
            var rt=Panel(caption,parent,new Vector2(0,1),new Vector2(0,1),pos,size,color);rt.pivot=new Vector2(0,1);
            var image=rt.GetComponent<UnityEngine.UI.Image>();image.raycastTarget=true;var button=rt.gameObject.AddComponent<UnityEngine.UI.Button>();button.targetGraphic=image;
            var colors=button.colors;colors.highlightedColor=new Color(1.2f,1.2f,1.2f);colors.pressedColor=new Color(.7f,.7f,.7f);button.colors=colors;button.onClick.AddListener(click);
            Label("Caption",rt,caption,17,new Vector2(.5f,.5f),Vector2.zero,size,Paper,TextAlignmentOptions.Center);return button;
        }
        void OnDestroy(){if(canvas)Destroy(canvas.gameObject);}
    }
}
