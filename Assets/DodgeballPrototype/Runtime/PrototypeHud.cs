using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DodgeballPrototype
{
    // The whole interface, built in code from the Figma file "P90 UI v5" (1600x900 frames):
    //   1 Main Menu, 2 Find Game, 3 Room Lobby, 4 Settings, 5 In-Game HUD, 6 Pause.
    // Every screen is laid out on a 1600x900 stage in Figma coordinates (x, y from the top-left), scaled to fit.
    // All words come from Loc (Resources/Localization/ko.txt, en.txt); changing the language rebuilds the canvas.
    public sealed class PrototypeHud : MonoBehaviour
    {
        enum Page{Main,Find,Settings,Lobby,Pause,Profile}
        enum Style{Primary,Secondary,Danger,Ghost}

        static readonly Color Ink=Hex("061018"),PanelColor=Hex("0E1520"),Raised=Hex("172233"),FieldColor=Hex("111A27"),
            Paper=Hex("EAF2F8"),Muted=Hex("8A9BB0"),Dim=Hex("55657A"),Cyan=ArenaView.Cyan,Coral=ArenaView.Coral,
            Green=Hex("6FE6A0"),Purple=Hex("B79BFF"),Gold=Hex("FFBD4A"),Backdrop=Hex("05080D");
        static TMP_FontAsset bold,regular;
        static Sprite roundSprite,circleSprite,ringSprite,thickRingSprite,fadeSprite,vignetteSprite,speedSprite;

        DodgeballGame game;Canvas canvas;RectTransform rootRect,menuStage,hudStage,overlay;
        Page page=Page.Main,settingsReturn=Page.Main;int settingsTab,mainSelection,roomPage;bool renameOpen;float copiedTime=-10;

        // menu
        GameObject mainPage,findPage,settingsPage,lobbyPage,pausePage,renamePopup,busyPopup,errorToast;
        readonly List<MenuEntry> mainEntries=new List<MenuEntry>();
        readonly List<MenuEntry> tabs=new List<MenuEntry>();
        readonly GameObject[] tabPages=new GameObject[4];
        TMP_Text profileName,profileInitial,busyLabel,errorLabel,roomCountLabel,roomPageLabel,emptyTitle,emptyHint;
        RectTransform roomCountPill;
        readonly RoomRow[] rows=new RoomRow[4];
        Button createButton,codeButton,previousPage,nextPage;TMP_InputField codeField,renameField;
        TMP_Text lobbyTitle,lobbyName,lobbyCode,lobbyCodeDesc,copyLabel,pauseSub,pauseLeaveLabel,settingsTitle;Image lobbyDot;
        TMP_Text windowValue,resolutionValue,frameValue,languageValue;Image vsyncTrack;RectTransform vsyncKnob;
        // HUD
        TMP_Text myName,rivalName,score,round,bigText,subText,toast,delay,powerValue,holdLabel,ballHint,aimPower,heatLabel;
        Image speedLines;float speedFlicker;
        Image[] myLives,rivalLives;Image hurtOverlay,powerFill,holdFill,aimRing,aimRingBack,heatDot;RectTransform meter,target,ballChip,heatBadge;
        int lastCancel,lastWallDash,lastHeat,lastShockToast=-1;
        Ability roll,catchBall,punch,field;
        float toastTime=-10,goTime=-10,hurt;int lastHp=2,myWinsBefore,rivalWinsBefore;string lastPhase="";
        int lastDodge,lastCatch,lastPunch;bool countersPrimed;

        // Room lobby, results and profile / shop pieces.
        sealed class LobbySlot{public RectTransform root;public Image band,teamChip,avatar,crown,pill;public TMP_Text teamLabel,number,name,badge,pillLabel,initial;public Button teamButton;public GameObject filled,empty;public int playerId;}
        sealed class ResultRow{public RectTransform root;public Image bar,avatar,mvp;public TMP_Text name,sub;public TMP_Text[] cells;}
        sealed class ShopCard{public RectTransform root;public Image swatch;public TMP_Text name,status;}
        TMP_Text[] lobbyPills,chatLines;TMP_Text chatNotice,lobbyHint,startTitle,startSub,slotMenuMove,profileSub;
        readonly LobbySlot[] slots=new LobbySlot[4];Button shuffleButton,balanceButton,startButton;TMP_InputField chatField;
        Image[] ballOptions,roundOptions;Image rankedTrack;RectTransform rankedKnob,slotMenu;GameObject slotMenuBlocker;int menuTarget,menuSlot;
        GameObject resultsPage,rewardLevelUp;TMP_Text resultTitle,resultSub,rewardRank,rewardRankDelta,rewardRankInfo,rewardRankDetail,rewardLevel,rewardXp,rewardXpInfo,rewardXpDetail,rewardCoins,rewardCoinsInfo,resultBack;
        Image rewardRankFill,rewardXpFill;readonly ResultRow[] resultRows=new ResultRow[4];int resultsDismissed=-1,resultsOpened=-1;bool profileFromLobby;
        GameObject profilePage;TMP_Text profileCoins,profileBigName,profileLevel,profileRank,profileRankInfo,profileModes,shopButtonLabel,previewHatName;
        Image profileAvatar,profileShield,profileRankFill,previewRing,previewBody,previewHead,previewHat,previewTrail;readonly List<Image> ladderChips=new List<Image>();
        readonly TMP_Text[] profileStats=new TMP_Text[8],recentLabels=new TMP_Text[10];readonly Image[] recentCells=new Image[10],shopTabs=new Image[3];
        readonly ShopCard[] shopCards=new ShopCard[9];Button shopButton;int shopSlot,shopPick;
        // Fixed (north-up, your base at the bottom) minimap and the lock-on ring that holds while charging.
        RectTransform minimapRotor;readonly List<Image> mapPlayers=new List<Image>(),mapBalls=new List<Image>();
        Image targetRing,targetChip;TMP_Text targetLabel;
        sealed class MenuEntry{public Image highlight,bar;public TMP_Text label,chevron;}
        sealed class RoomRow{public GameObject root;public Image background,avatar,pill;public TMP_Text name,players,pillLabel,initial;public Button join;public LanRoom room;}
        sealed class Ability{public RectTransform root;public Image bar,shade;public TMP_Text name,timer;}

        // ---------------------------------------------------------------- lifetime
        public void Initialize(DodgeballGame owner)
        {
            game=owner;
            if(roundSprite==null){roundSprite=RoundedSprite();circleSprite=CircleSprite(false);ringSprite=CircleSprite(true);thickRingSprite=CircleSprite(true,16);fadeSprite=FadeSprite();vignetteSprite=VignetteSprite();speedSprite=SpeedLineSprite();}
            if(bold==null)CreateFonts();
            if(!FindFirstObjectByType<EventSystem>())
            {var events=new GameObject("P90 Event System",typeof(EventSystem),typeof(InputSystemUIInputModule));events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();}
            Build();
            Loc.Changed+=Rebuild;
        }
        void OnDestroy(){Loc.Changed-=Rebuild;if(canvas)Destroy(canvas.gameObject);}
        void Rebuild(){if(canvas)Destroy(canvas.gameObject);mainEntries.Clear();tabs.Clear();ladderChips.Clear();mapPlayers.Clear();mapBalls.Clear();Build();}

        // Windows fonts so Korean renders: Bahnschrift for Latin and numbers, Malgun Gothic for Hangul.
        static void CreateFonts()
        {
            var fallback=Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            bold=Compose(SystemFont("Bahnschrift","Bold")??SystemFont("Bahnschrift","SemiBold")??SystemFont("Bahnschrift","Regular"),SystemFont("Malgun Gothic","Bold"),fallback);
            regular=Compose(SystemFont("Bahnschrift","Regular"),SystemFont("Malgun Gothic","Regular"),fallback);
        }
        static TMP_FontAsset SystemFont(string family,string style)
        {
            try{var font=TMP_FontAsset.CreateFontAsset(family,style,64);if(font)font.isMultiAtlasTexturesEnabled=true;return font;}
            catch(Exception e){Debug.LogWarning("P90 font "+family+" "+style+": "+e.Message);return null;}
        }
        static TMP_FontAsset Compose(TMP_FontAsset latin,TMP_FontAsset korean,TMP_FontAsset fallback)
        {
            var main=latin??korean??fallback;
            main.fallbackFontAssetTable=new List<TMP_FontAsset>();
            if(korean&&korean!=main)main.fallbackFontAssetTable.Add(korean);
            if(fallback&&fallback!=main)main.fallbackFontAssetTable.Add(fallback);
            return main;
        }

        void Build()
        {
            var root=new GameObject("P90 Interface",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=10;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=1;
            rootRect=(RectTransform)root.transform;
            BuildWorldMarkers();
            hudStage=Stage("HUD");BuildHud();
            // Faint streaks at the screen edges at high speed, and a soft red edge glow when hit (centre stays clear).
            speedLines=Stretch(root.transform,"Speed lines",new Color(1,1,1,0));speedLines.sprite=speedSprite;
            speedLines.rectTransform.offsetMin=new Vector2(-260,-260);speedLines.rectTransform.offsetMax=new Vector2(260,260);
            hurtOverlay=Stretch(root.transform,"Hit glow",new Color(1,.16f,.1f,0));hurtOverlay.sprite=vignetteSprite;
            menuStage=Stage("Menu");BuildMenu();
        }
        RectTransform Stage(string name)
        {
            var stage=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();stage.SetParent(rootRect,false);
            stage.anchorMin=stage.anchorMax=stage.pivot=new Vector2(.5f,.5f);stage.sizeDelta=new Vector2(1600,900);return stage;
        }

        // ---------------------------------------------------------------- menu pages
        void BuildMenu()
        {
            var shade=Stretch(menuStage,"Shade",new Color(Backdrop.r,Backdrop.g,Backdrop.b,0));shade.raycastTarget=true;
            shade.rectTransform.offsetMin=new Vector2(-2000,-1000);shade.rectTransform.offsetMax=new Vector2(2000,1000);
            BuildMainPage();BuildFindPage();BuildLobbyPage();BuildSettingsPage();BuildPausePage();BuildProfilePage();BuildResults();BuildRename();BuildBusy();
            var toastCard=Card(menuStage,"Error",400,806,800,52,new Color(Coral.r,Coral.g,Coral.b,.18f),12,false);errorToast=toastCard.gameObject;
            errorLabel=Text(toastCard,"",0,0,800,52,16,Coral,TextAlignmentOptions.Center);errorToast.SetActive(false);
        }

        void BuildMainPage()
        {
            mainPage=Group(menuStage,"1 Main Menu");var p=mainPage.transform;
            var fade=Image(p,"Left fade",0,0,1000,900,new Color(Backdrop.r,Backdrop.g,Backdrop.b,.96f));fade.sprite=fadeSprite;
            var title=Text(p,"P90",88,118,700,220,200,Paper,TextAlignmentOptions.TopLeft);title.fontStyle=FontStyles.Italic;title.characterSpacing=-2;
            Rounded(p,"Title accent",100,356,56,5,Coral,3);
            Text(p,Loc.T("title.subtitle"),100,378,700,32,22,Paper);
            Text(p,Loc.T("title.tagline"),100,412,700,28,17,Muted,TextAlignmentOptions.TopLeft,false);
            string[] keys={"menu.play","menu.profile","menu.settings","menu.quit"};
            for(int i=0;i<keys.Length;i++){int index=i;mainEntries.Add(Entry(p,Loc.T(keys[i]),84,488+i*72,400,66,30,()=>ActivateMain(index),()=>mainSelection=index));}
            // Player profile chip: click to rename.
            var chip=Card(p,"Profile",1264,48,240,64,new Color(PanelColor.r,PanelColor.g,PanelColor.b,.85f),32,true);
            Clickable(chip.gameObject,()=>{renameOpen=true;renameField.text=game.PlayerName;renameField.ActivateInputField();});
            var avatar=Circle(chip,"Avatar",10,10,44,Cyan);
            profileInitial=Text(avatar.rectTransform,"",0,0,44,44,22,Ink,TextAlignmentOptions.Center);
            profileName=Text(chip,"",68,10,160,26,20,Paper);profileName.overflowMode=TextOverflowModes.Ellipsis;profileName.textWrappingMode=TextWrappingModes.NoWrap;
            profileSub=Text(chip,"",68,36,160,20,13,Muted,TextAlignmentOptions.TopLeft,false);
            KeyHints(p,1504,836,("Enter","common.select"),("Esc","common.back"));
        }
        void ActivateMain(int index)
        {
            GameAudio.Instance?.Ui();
            if(index==0){page=Page.Find;game.RefreshRooms();}
            else if(index==1){page=Page.Profile;shopPick=Progress.Equipped(shopSlot);}
            else if(index==2){settingsReturn=Page.Main;page=Page.Settings;}
            else Application.Quit();
        }

        void BuildFindPage()
        {
            findPage=Group(menuStage,"2 Find Game");var p=findPage.transform;
            Image(p,"Dim",0,0,1600,900,new Color(Backdrop.r,Backdrop.g,Backdrop.b,.78f)).raycastTarget=true;
            BackButton(p,()=>{if(!game.Busy)page=Page.Main;});
            Text(p,Loc.T("find.title"),96,92,800,60,44,Paper);
            // Create a room
            var create=Card(p,"Create room",96,196,440,250,PanelTone(),16,true);
            Rounded(create,"Accent",0,0,440,4,Cyan,2);
            Text(create,Loc.T("find.create.title"),28,32,384,38,28,Paper);
            Text(create,Loc.T("find.create.desc"),28,78,384,60,15,Muted,TextAlignmentOptions.TopLeft,false);
            createButton=MakeButton(create,Loc.T("find.create.button"),28,170,384,56,Style.Primary,()=>game.CreateRoom(game.PlayerName));
            // Join with a room code
            var join=Card(p,"Join with code",96,468,440,252,PanelTone(),16,true);
            Text(join,Loc.T("find.code.title"),28,28,384,34,24,Paper);
            Text(join,Loc.T("find.code.desc"),28,66,384,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            codeField=Input(join,28,104,384,52,Loc.T("find.code.placeholder"),"",14);
            codeField.onValidateInput=(text,index,c)=>char.IsLetterOrDigit(c)||c=='-'?char.ToUpperInvariant(c):'\0';
            codeField.onSubmit.AddListener(_=>JoinCode());
            codeButton=MakeButton(join,Loc.T("find.code.button"),28,172,384,56,Style.Secondary,JoinCode);
            // Nearby rooms
            var rooms=Card(p,"Nearby rooms",576,196,928,620,PanelTone(),16,true);
            var roomsTitle=Text(rooms,Loc.T("find.rooms.title"),32,28,400,38,26,Paper);
            float pillX=32+roomsTitle.GetPreferredValues(roomsTitle.text).x+12;
            roomCountPill=Rounded(rooms,"Count",pillX,36,32,24,new Color(Cyan.r,Cyan.g,Cyan.b,.14f),12).rectTransform;
            roomCountLabel=Text(roomCountPill,"0",0,0,32,24,13,Cyan,TextAlignmentOptions.Center);
            Text(rooms,Loc.T("find.rooms.desc"),32,70,600,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            MakeButton(rooms,"↻  "+Loc.T("find.rooms.refresh"),928-32-170,30,170,48,Style.Secondary,game.RefreshRooms);
            for(int i=0;i<rows.Length;i++)rows[i]=Row(rooms,118+i*94,i);
            emptyTitle=Text(rooms,Loc.T("find.rooms.empty"),0,250,928,34,22,Paper,TextAlignmentOptions.Center);
            emptyHint=Text(rooms,Loc.T("find.rooms.emptyHint"),0,290,928,24,15,Muted,TextAlignmentOptions.Center,false);
            Text(rooms,Loc.T("find.rooms.footer"),32,572,640,24,14,Dim,TextAlignmentOptions.TopLeft,false);
            previousPage=MakeButton(rooms,"‹",928-32-150,556,44,44,Style.Secondary,()=>roomPage--);
            roomPageLabel=Text(rooms,"",928-32-106,556,62,44,15,Muted,TextAlignmentOptions.Center);
            nextPage=MakeButton(rooms,"›",928-32-44,556,44,44,Style.Secondary,()=>roomPage++);
        }
        RoomRow Row(RectTransform parent,float y,int slot)
        {
            var r=new RoomRow();
            var card=Card(parent,"Room "+slot,32,y,864,84,new Color(Raised.r,Raised.g,Raised.b,.75f),12,false);r.root=card.gameObject;r.background=card.GetComponent<Image>();
            r.avatar=Circle(card,"Host",20,18,48,Coral);r.initial=Text(r.avatar.rectTransform,"",0,0,48,48,22,Ink,TextAlignmentOptions.Center);
            r.name=Text(card,"",84,14,480,30,21,Paper);r.name.richText=false;r.name.textWrappingMode=TextWrappingModes.NoWrap;r.name.overflowMode=TextOverflowModes.Ellipsis;
            r.players=Text(card,"",84,46,300,22,14,Muted,TextAlignmentOptions.TopLeft,false);
            r.pill=Rounded(card,"State",598,28,114,28,Cyan,14);r.pillLabel=Text(r.pill.rectTransform,"",0,0,114,28,13,Cyan,TextAlignmentOptions.Center);
            r.join=MakeButton(card,Loc.T("room.join"),728,18,120,48,Style.Primary,()=>game.JoinRoom(r.room,game.PlayerName));
            return r;
        }
        void JoinCode(){if(!game.Busy&&!game.Connected)game.JoinWithCode(codeField.text,game.PlayerName);}

        // Room lobby, KartRider style: one row of four player slots in join order; the slot's colour band shows the
        // team. Your own slot has a team-change button; the host clicks another slot for move / host / kick.
        // Below: chat, room settings (host) and the start / ready button. The server decides who may do what.
        void BuildLobbyPage()
        {
            lobbyPage=Group(menuStage,"3 Room Lobby");var p=lobbyPage.transform;
            Image(p,"Dim",0,0,1600,900,new Color(Backdrop.r,Backdrop.g,Backdrop.b,.86f)).raycastTarget=true;
            MakeButton(p,"←  "+Loc.T("lobby.leave"),60,44,150,42,Style.Secondary,()=>game.Disconnect());
            lobbyTitle=Text(p,"",230,38,900,50,38,Paper);lobbyTitle.richText=false;
            lobbyPills=new TMP_Text[4];
            for(int i=0;i<4;i++)
            {
                var pill=Rounded(p,"Pill",0,88,10,28,i==0?new Color(Cyan.r,Cyan.g,Cyan.b,.16f):Raised,14);
                lobbyPills[i]=Text(pill.rectTransform,"",0,0,10,28,14,i==0?Cyan:Paper,TextAlignmentOptions.Center);
            }
            // Room code
            var invite=Card(p,"Invite",1280,36,260,90,PanelTone(),14,true);
            lobbyCodeDesc=Text(invite,Loc.T("lobby.code"),20,14,160,20,13,Muted,TextAlignmentOptions.TopLeft,false);
            lobbyCode=Text(invite,"",20,36,180,44,32,Cyan);lobbyCode.textWrappingMode=TextWrappingModes.NoWrap;
            copyLabel=MakeButton(invite,Loc.T("lobby.copy"),178,22,64,46,Style.Secondary,()=>
            {if(game.RoomCode.Length>0){GUIUtility.systemCopyBuffer=game.RoomCode;copiedTime=Time.unscaledTime;}}).GetComponentInChildren<TMP_Text>();
            copyLabel.fontSize=15;
            for(int i=0;i<4;i++)slots[i]=SlotView(p,60+i*375,150,i);
            // Chat
            var chat=Card(p,"Chat",60,506,700,344,PanelTone(),16,true);
            Text(chat,Loc.T("lobby.chat"),24,18,300,26,17,Paper);
            chatNotice=Text(chat,"",200,20,476,22,13,Gold,TextAlignmentOptions.TopRight,false);chatNotice.richText=false;
            chatLines=new TMP_Text[GameSimulation.MaxChat];
            for(int i=0;i<chatLines.Length;i++){chatLines[i]=Text(chat,"",24,58+i*36,652,28,16,Paper,TextAlignmentOptions.TopLeft,false);chatLines[i].textWrappingMode=TextWrappingModes.NoWrap;chatLines[i].overflowMode=TextOverflowModes.Ellipsis;}
            chatField=Input(chat,24,278,652,46,Loc.T("lobby.chatPlaceholder"),"",60);
            chatField.onSubmit.AddListener(text=>{if(!string.IsNullOrWhiteSpace(text))game.Lobby("chat",0,0,text);chatField.text="";chatField.ActivateInputField();});
            // Room settings (host)
            var settings=Card(p,"Room settings",790,506,750,176,PanelTone(),16,true);
            Text(settings,Loc.T("lobby.settings"),24,18,400,26,17,Paper);
            Text(settings,Loc.T("lobby.balls"),24,64,140,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            Text(settings,Loc.T("lobby.rounds"),24,112,140,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            ballOptions=new Image[2];roundOptions=new Image[3];
            for(int i=0;i<2;i++){int v=i+1;ballOptions[i]=Option(settings,Loc.F("lobby.ballCount",v),140+i*74,58,70,()=>game.Lobby("balls",0,v));}
            string[] rounds={"lobby.rounds1","lobby.rounds2","lobby.rounds3"};
            for(int i=0;i<3;i++){int v=i+1;roundOptions[i]=Option(settings,Loc.T(rounds[i]),140+i*96,106,92,()=>game.Lobby("rounds",0,v));}
            Text(settings,Loc.T("lobby.ranked"),470,64,120,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            rankedTrack=Rounded(settings,"Ranked",560,60,56,28,Cyan,14);rankedTrack.raycastTarget=true;
            rankedKnob=Circle(rankedTrack.rectTransform,"Knob",30,4,20,Ink).rectTransform;
            Clickable(rankedTrack.gameObject,()=>{if(game.World!=null)game.Lobby("ranked",0,game.World.ranked?0:1);});
            Text(settings,Loc.T("lobby.rankedHint"),630,60,100,40,11,Dim,TextAlignmentOptions.TopLeft,false);
            shuffleButton=MakeButton(settings,Loc.T("lobby.shuffle"),470,104,124,40,Style.Secondary,()=>game.Lobby("shuffle"));
            balanceButton=MakeButton(settings,Loc.T("lobby.balance"),602,104,124,40,Style.Secondary,()=>game.Lobby("balance"));
            foreach(var b in new[]{shuffleButton,balanceButton})b.GetComponentInChildren<TMP_Text>().fontSize=14;
            // Start (host) or ready (everyone else)
            startButton=MakeButton(p,"",790,700,750,104,Style.Primary,()=>
            {
                var me=game.LocalPlayer;if(me==null)return;
                if(game.IsHost)game.Lobby("start");else game.Lobby("ready",0,me.ready?0:1);
            });
            startTitle=startButton.GetComponentInChildren<TMP_Text>();startTitle.fontSize=30;
            startTitle.rectTransform.anchoredPosition=new Vector2(0,-16);startTitle.rectTransform.sizeDelta=new Vector2(750,46);
            startSub=Text(startButton.transform,"",0,62,750,24,14,Ink,TextAlignmentOptions.Top,false);
            lobbyHint=Text(p,"",790,820,750,22,13,Dim,TextAlignmentOptions.TopLeft,false);
            // Slot menu (host clicks another player's slot)
            slotMenuBlocker=Image(p,"Menu blocker",0,0,1600,900,new Color(0,0,0,0)).gameObject;
            Clickable(slotMenuBlocker,()=>menuTarget=0);
            var menu=Card(p,"Slot menu",0,0,230,150,new Color(Raised.r,Raised.g,Raised.b,.99f),12,true);slotMenu=menu;
            slotMenuMove=MakeButton(menu,"",8,8,214,42,Style.Ghost,()=>{var o=Find(menuTarget);if(o!=null)game.Lobby("move",o.id,o.team==1?2:1);menuTarget=0;}).GetComponentInChildren<TMP_Text>();
            MakeButton(menu,Loc.T("lobby.giveHost"),8,54,214,42,Style.Ghost,()=>{game.Lobby("host",menuTarget);menuTarget=0;}).GetComponentInChildren<TMP_Text>().color=Paper;
            MakeButton(menu,"✕  "+Loc.T("lobby.kick"),8,100,214,42,Style.Ghost,()=>{game.Lobby("kick",menuTarget);menuTarget=0;}).GetComponentInChildren<TMP_Text>().color=Coral;
            slotMenuMove.color=Paper;
        }
        PlayerState Find(int id){return game.World==null?null:Array.Find(game.World.players,x=>x.id==id);}
        Image Option(Transform parent,string caption,float x,float y,float w,Action click)
        {
            var image=Rounded(parent,caption,x,y,w,34,Raised,8);Clickable(image.gameObject,click);
            Text(image.rectTransform,caption,0,0,w,34,14,Paper,TextAlignmentOptions.Center);return image;
        }
        LobbySlot SlotView(Transform parent,float x,float y,int index)
        {
            var s=new LobbySlot();
            s.root=Card(parent,"Slot "+index,x,y,355,330,Raised,16,false);
            Clickable(s.root.gameObject,()=>OnSlot(index));
            s.filled=Group(s.root,"Filled");var f=s.filled.transform;
            s.band=Rounded(f,"Team band",0,0,355,10,Cyan,5);
            s.teamChip=Rounded(f,"Team",20,26,110,28,Cyan,8);s.teamLabel=Text(s.teamChip.rectTransform,"",0,0,110,28,13,Ink,TextAlignmentOptions.Center);
            s.number=Text(f,"",255,26,80,28,18,Dim,TextAlignmentOptions.TopRight);
            s.avatar=Circle(f,"Avatar",117,70,120,Cyan);s.initial=Text(s.avatar.rectTransform,"",0,0,120,120,52,Ink,TextAlignmentOptions.Center);
            s.crown=Rounded(f,"Host",150,62,56,22,Gold,11);Text(s.crown.rectTransform,"HOST",0,0,56,22,12,Ink,TextAlignmentOptions.Center);
            s.name=Text(f,"",16,200,323,36,28,Paper,TextAlignmentOptions.Top);s.name.richText=false;s.name.textWrappingMode=TextWrappingModes.NoWrap;s.name.overflowMode=TextOverflowModes.Ellipsis;
            var badge=Rounded(f,"Rank",87,240,180,26,FieldColor,6);s.badge=Text(badge.rectTransform,"",0,0,180,26,13,Paper,TextAlignmentOptions.Center);
            s.pill=Rounded(f,"State",20,280,315,36,FieldColor,18);s.pillLabel=Text(s.pill.rectTransform,"",0,0,315,36,15,Muted,TextAlignmentOptions.Center);
            // Own slot: change team (stays out of the click that opens the host menu).
            s.teamButton=MakeButton(f,"",20,280,315,36,Style.Secondary,()=>{var me=game.LocalPlayer;if(me!=null)game.Lobby("team",0,me.team==1?2:1);});
            s.teamButton.GetComponentInChildren<TMP_Text>().fontSize=15;
            s.empty=Group(s.root,"Empty");var e=s.empty.transform;
            Image(e,"Ring",117,90,120,120,new Color(1,1,1,.18f)).sprite=ringSprite;
            Text(e,Loc.T("lobby.empty"),0,230,355,34,24,Dim,TextAlignmentOptions.Top);
            Text(e,Loc.T("lobby.emptySub"),20,268,315,40,13,Dim,TextAlignmentOptions.Top,false);
            return s;
        }
        void OnSlot(int index)
        {
            var s=slots[index];var me=game.LocalPlayer;if(me==null||s.playerId==0)return;
            if(game.IsHost&&s.playerId!=me.id){menuTarget=menuTarget==s.playerId?0:s.playerId;menuSlot=index;}
        }
        void UpdateLobby()
        {
            var w=game.World;var me=game.LocalPlayer;if(w==null||me==null)return;
            var host=Find(w.hostId);
            lobbyTitle.text=Loc.F("room.name",host!=null?host.name:game.PlayerName);
            int a=0,b=0;foreach(var x in w.players){if(x.team==1)a++;else b++;}
            string[] pills={Loc.F("lobby.mode",a,b),Loc.T("lobby.rounds"+w.roundsToWin),Loc.F("lobby.ballCount",w.ballCount),Loc.F("lobby.count",w.players.Length)};
            float px=230;
            for(int i=0;i<4;i++)
            {
                var label=lobbyPills[i];label.text=pills[i];float width=label.GetPreferredValues(pills[i]).x+28;
                var pill=(RectTransform)label.transform.parent;pill.anchoredPosition=new Vector2(px,-88);pill.sizeDelta=new Vector2(width,28);
                label.rectTransform.sizeDelta=new Vector2(width,28);px+=width+10;
            }
            bool code=game.RoomCode.Length>0;
            lobbyCode.text=code?game.RoomCode:Loc.T("lobby.codePending");lobbyCode.fontSize=code?30:16;lobbyCode.color=code?Cyan:Muted;
            lobbyCodeDesc.text=Loc.T(game.CodeLanOnly?"lobby.codeLanShort":"lobby.code");lobbyCodeDesc.color=game.CodeLanOnly?Gold:Muted;
            copyLabel.text=Loc.T(Time.unscaledTime-copiedTime<1.5f?"lobby.copied":"lobby.copy");
            // Slots in join order; the colour band, chip and avatar show the team.
            var order=new List<PlayerState>(w.players);order.Sort((l,r)=>l.id.CompareTo(r.id));
            for(int i=0;i<slots.Length;i++)
            {
                var s=slots[i];var x=i<order.Count?order[i]:null;s.playerId=x==null?0:x.id;
                s.filled.SetActive(x!=null);s.empty.SetActive(x==null);
                if(x==null){s.root.GetComponent<Image>().color=new Color(1,1,1,.03f);continue;}
                Color c=x.team==2?Coral:Cyan;bool mine=x.id==me.id,isHost=x.id==w.hostId;
                s.root.GetComponent<Image>().color=Color.Lerp(Raised,c,mine?.2f:.08f);
                s.band.color=s.teamChip.color=s.avatar.color=c;
                s.teamLabel.text=Loc.T(x.team==1?"team.a":"team.b");s.number.text=(i+1)+"P";
                s.name.text=x.name;s.initial.text=x.name.Length>0?x.name.Substring(0,1):"?";
                s.crown.gameObject.SetActive(isHost);
                s.badge.text="Lv."+x.level+" · "+Progress.RankName(x.rankPoints);s.badge.color=Progress.RankColor(x.rankPoints);
                s.pill.gameObject.SetActive(!mine);s.teamButton.gameObject.SetActive(mine);
                if(mine)
                {
                    bool room=(x.team==1?b:a)<GameSimulation.TeamSize;
                    s.teamButton.GetComponentInChildren<TMP_Text>().text="⇄  "+Loc.T(x.team==1?"lobby.toB":"lobby.toA");s.teamButton.interactable=room;
                }
                s.pillLabel.text=Loc.T(isHost?"lobby.hostPill":x.ready?"lobby.ready":"lobby.notReady");
                s.pillLabel.color=isHost?Gold:x.ready?Green:Muted;
                s.pill.color=isHost?new Color(Gold.r,Gold.g,Gold.b,.14f):x.ready?new Color(Green.r,Green.g,Green.b,.14f):FieldColor;
            }
            shuffleButton.interactable=balanceButton.interactable=game.IsHost;
            for(int i=0;i<2;i++)SetOption(ballOptions[i],w.ballCount==i+1,game.IsHost);
            for(int i=0;i<3;i++)SetOption(roundOptions[i],w.roundsToWin==i+1,game.IsHost);
            rankedTrack.color=w.ranked?Cyan:Raised;rankedKnob.anchoredPosition=new Vector2(w.ranked?32:4,-4);rankedKnob.GetComponent<Image>().color=w.ranked?Ink:Muted;
            rankedTrack.raycastTarget=game.IsHost;
            // Chat: newest at the bottom; names in team colour.
            var chat=w.chat??new ChatLine[0];
            for(int i=0;i<chatLines.Length;i++)
            {
                int k=chat.Length-chatLines.Length+i;var line=k>=0?chat[k]:null;
                chatLines[i].text=line==null?"":"<color=#"+ColorUtility.ToHtmlStringRGB(line.team==2?Coral:Cyan)+">"+Escape(line.name)+"</color>   "+Escape(line.text);
            }
            chatNotice.text=w.notice??"";
            // Start / ready
            var waiting=new List<string>();foreach(var x in w.players)if(x.id!=w.hostId&&!x.ready)waiting.Add(x.name);
            bool teamsOk=a>0&&b>0,canStart=teamsOk&&waiting.Count==0;
            if(game.IsHost)
            {
                startTitle.text=Loc.T("lobby.start");
                startSub.text=!teamsOk?Loc.T("lobby.needTeams"):waiting.Count>0?Loc.F("lobby.waitingFor",string.Join(", ",waiting),w.players.Length):Loc.F("lobby.allReady",w.players.Length);
                startButton.interactable=canStart;lobbyHint.text=Loc.T("lobby.hostHint");
            }
            else
            {
                startTitle.text=Loc.T(me.ready?"lobby.unready":"lobby.readyUp");
                startSub.text=Loc.F("lobby.waitHost",host!=null?host.name:"");startButton.interactable=true;lobbyHint.text=Loc.T("lobby.guestHint");
            }
            startButton.GetComponent<Image>().color=game.IsHost||!me.ready?Cyan:Raised;
            startTitle.color=startSub.color=game.IsHost||!me.ready?Ink:Paper;
            // Host slot menu, under the clicked slot.
            var target=Find(menuTarget);
            if(target==null||!game.IsHost)menuTarget=0;
            slotMenu.gameObject.SetActive(menuTarget!=0);slotMenuBlocker.SetActive(menuTarget!=0);
            if(menuTarget!=0)
            {
                slotMenu.anchoredPosition=new Vector2(60+menuSlot*375+62,-(150+230));slotMenu.SetAsLastSibling();
                slotMenuMove.text="⇄  "+Loc.T(target.team==1?"lobby.sendB":"lobby.sendA");
            }
        }
        static string Escape(string s){return string.IsNullOrEmpty(s)?"":s.Replace("<","").Replace(">","");}
        void SetOption(Image option,bool on,bool enabled)
        {
            option.color=on?new Color(Cyan.r,Cyan.g,Cyan.b,.2f):Raised;option.raycastTarget=enabled;
            option.GetComponentInChildren<TMP_Text>().color=on?Cyan:enabled?Paper:Dim;
        }

        // ---------------------------------------------------------------- results (Figma "Match Results")
        void BuildResults()
        {
            resultsPage=Group(menuStage,"Results");var p=resultsPage.transform;
            Image(p,"Dim",0,0,1600,900,new Color(Backdrop.r,Backdrop.g,Backdrop.b,.93f)).raycastTarget=true;
            resultTitle=Text(p,"",60,30,800,110,96,Cyan);resultTitle.fontStyle=FontStyles.Italic;
            resultSub=Text(p,"",64,128,900,28,18,Paper);
            var table=Card(p,"Scores",60,180,900,420,PanelTone(),16,true);
            string[] heads={"results.player","results.hits","results.catches","results.passes","results.kos","results.punches","results.score"};
            float[] cols={28,300,390,480,570,660,760};
            for(int i=0;i<heads.Length;i++)Text(table,Loc.T(heads[i]),cols[i],22,i==0?200:90,20,13,Muted,i==0?TextAlignmentOptions.TopLeft:TextAlignmentOptions.Top,false);
            for(int r=0;r<4;r++)
            {
                var row=new ResultRow();row.root=Card(table,"Row",20,58+r*88,860,76,Raised,10,false);
                row.bar=Rounded(row.root,"Team",0,0,5,76,Cyan,2);row.avatar=Circle(row.root,"Avatar",20,16,44,Cyan);
                row.name=Text(row.root,"",80,12,200,30,22,Paper);row.name.richText=false;row.name.textWrappingMode=TextWrappingModes.NoWrap;row.name.overflowMode=TextOverflowModes.Ellipsis;
                row.sub=Text(row.root,"",80,44,200,20,13,Muted,TextAlignmentOptions.TopLeft,false);
                row.mvp=Rounded(row.root,"MVP",216,16,44,22,new Color(Gold.r,Gold.g,Gold.b,.2f),6);Text(row.mvp.rectTransform,"MVP",0,0,44,22,12,Gold,TextAlignmentOptions.Center);
                row.cells=new TMP_Text[6];
                for(int c=0;c<6;c++)row.cells[c]=Text(row.root,"",cols[c+1]-20,22,90,34,24,c==5?Cyan:Paper,TextAlignmentOptions.Top);
                resultRows[r]=row;
            }
            Text(p,Loc.T("results.passHint"),60,612,900,22,13,Dim,TextAlignmentOptions.TopLeft,false);
            var reward=Card(p,"Rewards",990,60,550,600,PanelTone(),18,true);
            Text(reward,Loc.T("results.rewards"),30,26,300,30,22,Paper);
            Text(reward,Loc.T("results.rank"),30,78,200,20,13,Muted,TextAlignmentOptions.TopLeft,false);
            rewardRank=Text(reward,"",30,98,360,40,32,Paper);rewardRankDelta=Text(reward,"",330,102,190,34,24,Green,TextAlignmentOptions.TopRight);
            Rounded(reward,"Rank track",30,148,490,8,FieldColor,4);rewardRankFill=Rounded(reward,"Rank fill",30,148,0,8,Paper,4);
            rewardRankInfo=Text(reward,"",30,164,490,20,13,Muted,TextAlignmentOptions.TopLeft,false);
            rewardRankDetail=Text(reward,"",30,188,490,20,13,Paper,TextAlignmentOptions.TopLeft,false);
            Text(reward,Loc.T("results.level"),30,236,200,20,13,Muted,TextAlignmentOptions.TopLeft,false);
            rewardLevel=Text(reward,"",30,256,360,40,30,Cyan);rewardXp=Text(reward,"",330,262,190,34,24,Cyan,TextAlignmentOptions.TopRight);
            rewardLevelUp=Rounded(reward,"Level up",350,224,170,30,new Color(Cyan.r,Cyan.g,Cyan.b,.16f),8).gameObject;
            Text(rewardLevelUp.transform,Loc.F("results.levelUp",Progress.LevelCoins),0,0,170,30,13,Cyan,TextAlignmentOptions.Center);
            Rounded(reward,"Xp track",30,306,490,8,FieldColor,4);rewardXpFill=Rounded(reward,"Xp fill",30,306,0,8,Cyan,4);
            rewardXpInfo=Text(reward,"",30,322,490,20,13,Muted,TextAlignmentOptions.TopLeft,false);
            rewardXpDetail=Text(reward,"",30,346,490,40,13,Paper,TextAlignmentOptions.TopLeft,false);
            var coins=Card(reward,"Coins",30,400,490,88,new Color(Gold.r,Gold.g,Gold.b,.1f),12,false);
            Circle(coins,"Coin",22,26,36,Gold);
            rewardCoins=Text(coins,"",74,14,400,34,26,Gold);rewardCoinsInfo=Text(coins,"",74,50,400,22,13,Paper,TextAlignmentOptions.TopLeft,false);
            resultBack=MakeButton(reward,"",30,512,250,60,Style.Primary,()=>resultsDismissed=game.LastRewardMatch).GetComponentInChildren<TMP_Text>();
            MakeButton(reward,Loc.T("results.shop"),296,512,224,60,Style.Secondary,()=>{resultsDismissed=game.LastRewardMatch;if(!game.Connected)page=Page.Profile;else profileFromLobby=true;});
            Text(p,Loc.T("results.footer"),60,846,1400,22,13,Dim,TextAlignmentOptions.TopLeft,false);
            resultsPage.SetActive(false);
        }
        bool ResultsVisible {get{return game.LastReward!=null&&game.LastRewardMatch!=resultsDismissed&&game.World!=null&&(game.World.phase=="matchOver"||game.World.phase=="waiting");}}
        void UpdateResults()
        {
            var w=game.World;var me=game.LocalPlayer;var r=game.LastReward;if(w==null||me==null||r==null)return;
            Color mine=me.team==2?Coral:Cyan;
            resultTitle.text=Loc.T(r.win?"results.win":"results.lose");resultTitle.color=r.win?mine:Muted;
            int myWins=me.team==1?w.winsA:w.winsB,theirWins=me.team==1?w.winsB:w.winsA;
            resultSub.text=Loc.T(me.team==1?"team.a":"team.b")+"  "+myWins+" : "+theirWins+"  "+Loc.T(me.team==1?"team.b":"team.a")+"  ·  "+Loc.T(r.ranked?"results.ranked":"results.casual");
            var order=new List<PlayerState>(w.players);
            order.Sort((x,y)=>x.team!=y.team?(x.team==me.team?-1:1):Score(y).CompareTo(Score(x)));
            int mvp=Progress.MvpId(w);
            for(int i=0;i<resultRows.Length;i++)
            {
                var row=resultRows[i];bool on=i<order.Count;row.root.gameObject.SetActive(on);if(!on)continue;
                var x=order[i];Color c=x.team==2?Coral:Cyan;
                row.bar.color=row.avatar.color=c;row.name.text=x.name;
                row.sub.text=(x.id==me.id?Loc.T("lobby.me")+" · ":"")+Loc.T(x.team==1?"team.short.a":"team.short.b");
                row.mvp.gameObject.SetActive(x.id==mvp);
                row.root.GetComponent<Image>().color=x.id==me.id?Color.Lerp(Raised,c,.12f):Raised;
                int[] v={x.hitCount,x.catchSuccessCount,x.passCount,x.koCount,x.punchHitCount,Score(x)};
                for(int c2=0;c2<6;c2++)row.cells[c2].text=v[c2].ToString("#,0");
                row.cells[5].color=c;
            }
            rewardRank.text=Progress.RankName(r.newRank);rewardRank.color=Progress.RankColor(r.newRank);
            rewardRankDelta.text=!r.ranked?Loc.T("results.casualShort"):(r.rankDelta>=0?"+":"")+r.rankDelta;rewardRankDelta.color=r.rankDelta>=0?Green:Coral;
            rewardRankFill.rectTransform.sizeDelta=new Vector2(490*Mathf.Clamp01(Progress.DivisionProgress(r.newRank)/(float)Progress.Division),8);
            rewardRankFill.color=Progress.RankColor(r.newRank);
            rewardRankInfo.text=Loc.F("results.rankPoints",r.newRank);
            rewardRankDetail.text=!r.ranked?Loc.T("results.casualDetail"):r.promoted?Loc.T("results.promoted"):r.protectedLoss?Loc.T("results.protected"):r.demoted?Loc.T("results.demoted"):
                Loc.F("results.rankRule",Progress.WinPoints,Progress.MvpPoints,Progress.LossPoints);
            rewardLevel.text=r.levelUp?"Lv."+r.oldLevel+" → Lv."+r.newLevel:"Lv."+r.newLevel;rewardXp.text="+"+r.xp+" XP";
            rewardLevelUp.SetActive(r.levelUp);
            rewardXpFill.rectTransform.sizeDelta=new Vector2(490*Mathf.Clamp01(r.xpAfter/(float)r.xpNeeded),8);
            rewardXpInfo.text=Loc.F("results.xp",r.xpAfter,r.xpNeeded);
            rewardXpDetail.text=Loc.F("results.xpDetail",Progress.BaseXp,r.win?Progress.WinXp:0,me.hitCount,me.catchSuccessCount,me.passCount,me.koCount);
            rewardCoins.text=Loc.F("results.coins",r.coins);
            rewardCoinsInfo.text=Loc.F("results.coinsDetail",r.win?Progress.WinCoins:Progress.LossCoins,r.levelUp?Progress.LevelCoins*(r.newLevel-r.oldLevel):0,Progress.Data.coins);
            resultBack.text=w.phase=="matchOver"?Loc.F("results.backIn",Mathf.CeilToInt(Mathf.Max(0,w.phaseLeft))):Loc.T("results.back");
        }
        static int Score(PlayerState p){return (p.hitCount*3+p.koCount*4+p.catchSuccessCount*3+p.passCount*2+p.punchHitCount)*40;}

        // ---------------------------------------------------------------- profile and shop (Figma "Profile & Customize")
        void BuildProfilePage()
        {
            profilePage=Group(menuStage,"7 Profile");var p=profilePage.transform;
            Image(p,"Dim",0,0,1600,900,new Color(Backdrop.r,Backdrop.g,Backdrop.b,.9f)).raycastTarget=true;
            MakeButton(p,"←  "+Loc.T("common.back"),60,44,120,42,Style.Secondary,()=>{if(profileFromLobby)profileFromLobby=false;else page=Page.Main;});
            Text(p,Loc.T("profile.title"),180,36,800,50,36,Paper);
            var coinChip=Rounded(p,"Coins",1420,40,120,48,Raised,24);Circle(coinChip.rectTransform,"Coin",14,12,24,Gold);
            profileCoins=Text(coinChip.rectTransform,"",44,10,70,28,20,Gold);
            // Left: player, rank, record
            var info=Card(p,"Info",60,120,440,730,PanelTone(),16,true);
            profileAvatar=Circle(info,"Avatar",26,26,72,Cyan);
            profileBigName=Text(info,"",116,34,300,36,28,Paper);profileBigName.richText=false;
            profileLevel=Text(info,"",116,72,300,22,14,Muted,TextAlignmentOptions.TopLeft,false);
            profileShield=Rounded(info,"Shield",26,130,80,90,Paper,18);
            profileRank=Text(info,"",124,138,300,34,28,Paper);profileRankInfo=Text(info,"",124,176,300,20,13,Muted,TextAlignmentOptions.TopLeft,false);
            Rounded(info,"Rank track",124,202,290,8,FieldColor,4);profileRankFill=Rounded(info,"Rank fill",124,202,0,8,Paper,4);
            Text(info,Loc.T("profile.ladder"),26,250,300,20,14,Paper);
            float lx=26;
            for(int i=0;i<=Progress.TierCount;i++)
            {
                string n=Loc.T("rank."+i);var chip=Rounded(info,"Tier",lx,278,10,28,FieldColor,6);
                var label=Text(chip.rectTransform,n,0,0,10,28,12,Progress.RankColor(i*300),TextAlignmentOptions.Center);
                float width=label.GetPreferredValues(n).x+18;chip.rectTransform.sizeDelta=new Vector2(width,28);label.rectTransform.sizeDelta=new Vector2(width,28);
                ladderChips.Add(chip);lx+=width+6;
            }
            Text(info,Loc.T("profile.ladderHint"),26,314,390,20,12,Dim,TextAlignmentOptions.TopLeft,false);
            Text(info,Loc.T("profile.record"),26,350,300,20,14,Paper);
            string[] statKeys={"profile.games","profile.wins","profile.losses","profile.winRate","results.hits","results.catches","results.passes","MVP"};
            for(int i=0;i<8;i++)
            {
                float sx=26+(i%4)*100,sy=380+(i/4)*72;
                profileStats[i]=Text(info,"",sx,sy,96,36,i<4?30:24,i==1?Green:i==2?Coral:Paper);
                Text(info,Loc.T(statKeys[i]),sx,sy+(i<4?38:32),96,18,12,Muted,TextAlignmentOptions.TopLeft,false);
            }
            Text(info,Loc.T("profile.recent"),26,540,300,20,14,Paper);
            for(int i=0;i<10;i++)
            {
                var cell=Rounded(info,"Recent",26+i*39,570,34,34,FieldColor,6);
                recentCells[i]=cell;recentLabels[i]=Text(cell.rectTransform,"",0,0,34,34,12,Paper,TextAlignmentOptions.Center);
            }
            profileModes=Text(info,"",26,620,390,22,14,Paper);
            Text(info,Loc.T("profile.saved"),26,690,390,30,12,Dim,TextAlignmentOptions.TopLeft,false);
            // Middle: preview
            var preview=Card(p,"Preview",530,120,440,730,PanelTone(),16,true);
            Text(preview,Loc.T("profile.preview"),26,22,300,22,15,Paper);
            Image(preview,"Glow",80,190,280,280,new Color(Purple.r,Purple.g,Purple.b,.14f)).sprite=circleSprite;
            previewRing=Image(preview,"Ring",120,560,200,40,Cyan);previewRing.sprite=ringSprite;
            previewBody=Rounded(preview,"Body",165,330,110,240,Paper,55);
            previewHead=Circle(preview,"Head",176,240,88,new Color(.95f,.86f,.76f));
            previewHat=Rounded(preview,"Hat",170,214,100,34,Gold,12);
            previewHatName=Text(previewHat.rectTransform,"",0,0,100,34,12,Ink,TextAlignmentOptions.Center);
            previewTrail=Rounded(preview,"Trail",60,470,70,10,Gold,5);
            Text(preview,Loc.T("profile.previewHint"),26,640,388,40,13,Muted,TextAlignmentOptions.Top,false);
            // Right: shop
            var shop=Card(p,"Shop",1000,120,540,730,PanelTone(),16,true);
            for(int i=0;i<3;i++){int slot=i;shopTabs[i]=Option(shop,Loc.T("cos.tab."+i),24+i*120,24,112,()=>{shopSlot=slot;shopPick=Progress.Equipped(slot);});}
            for(int i=0;i<9;i++)
            {
                int index=i;var card=Card(shop,"Item",24+(i%3)*166,78+(i/3)*166,156,156,Raised,12,false);
                Clickable(card.gameObject,()=>shopPick=index);
                var item=new ShopCard{root=card,swatch=Circle(card,"Swatch",54,20,48,Paper)};
                item.name=Text(card,"",6,80,144,24,16,Paper,TextAlignmentOptions.Top);
                item.status=Text(card,"",6,108,144,20,13,Muted,TextAlignmentOptions.Top,false);
                shopCards[i]=item;
            }
            shopButton=MakeButton(shop,"",24,590,492,62,Style.Primary,()=>
            {
                if(Progress.BuyOrEquip(shopSlot,shopPick)){GameAudio.Instance?.Ui();game.SendProfile();}
            });
            shopButtonLabel=shopButton.GetComponentInChildren<TMP_Text>();shopButtonLabel.fontSize=20;
            Text(shop,Loc.T("profile.lookOnly"),24,664,492,40,12,Dim,TextAlignmentOptions.TopLeft,false);
            profilePage.SetActive(false);
        }
        void UpdateProfile()
        {
            var d=Progress.Data;
            profileCoins.text=d.coins.ToString("#,0");
            profileBigName.text=game.PlayerName;profileLevel.text=Loc.F("profile.level",d.level,Progress.XpToNext(d.level)-d.xp);
            Color rank=Progress.RankColor(d.rankPoints);
            profileRank.text=Progress.RankName(d.rankPoints);profileRank.color=rank;profileShield.color=rank;
            profileRankInfo.text=d.rankPoints>=Progress.MasterPoints?Loc.F("results.rankPoints",d.rankPoints):Loc.F("profile.rankInfo",d.rankPoints,Progress.Division-Progress.DivisionProgress(d.rankPoints));
            profileRankFill.rectTransform.sizeDelta=new Vector2(290*Mathf.Clamp01(Progress.DivisionProgress(d.rankPoints)/(float)Progress.Division),8);profileRankFill.color=rank;
            int tier=Progress.TierOf(d.rankPoints);
            for(int i=0;i<ladderChips.Count;i++)ladderChips[i].color=i==tier?new Color(1,1,1,.16f):FieldColor;
            string[] stats={d.games.ToString(),d.wins.ToString(),d.losses.ToString(),d.games>0?Mathf.RoundToInt(100f*d.wins/d.games)+"%":"-",d.hits.ToString(),d.catches.ToString(),d.passes.ToString(),d.mvps.ToString()};
            for(int i=0;i<8;i++)profileStats[i].text=stats[i];
            for(int i=0;i<10;i++)
            {
                var m=i<d.recent.Count?d.recent[i]:null;
                recentCells[i].color=m==null?FieldColor:m.win?new Color(Green.r,Green.g,Green.b,.22f):new Color(Coral.r,Coral.g,Coral.b,.22f);
                recentLabels[i].text=m==null?"":Loc.T(m.win?"profile.w":"profile.l");recentLabels[i].color=m==null?Dim:m.win?Green:Coral;
            }
            profileModes.text=Loc.F("profile.modes",d.games1v1,d.games2v2);
            // Preview: the picked item over what is equipped.
            int color=shopSlot==0?shopPick:d.color,hat=shopSlot==1?shopPick:d.hat,trail=shopSlot==2?shopPick:d.trail;
            Color body=Cosmetics.Body(color,new Color(.86f,.84f,.78f));
            previewBody.color=body;profileAvatar.color=body;
            previewHat.gameObject.SetActive(hat>0);previewHat.color=Cosmetics.Hats[Mathf.Clamp(hat,0,Cosmetics.Hats.Length-1)].swatch;previewHatName.text=hat>0?Cosmetics.Name(1,hat):"";
            Color trailColor=Cosmetics.Trail(trail,out Color tc)?tc:new Color(1,.65f,.08f);
            previewTrail.color=trailColor;float t=Mathf.Repeat(Time.unscaledTime*.6f,1);
            previewTrail.rectTransform.anchoredPosition=new Vector2(40+t*300,-470+Mathf.Sin(t*Mathf.PI)*-60);
            previewTrail.rectTransform.sizeDelta=new Vector2(40+60*Mathf.Sin(t*Mathf.PI),10);
            // Shop grid
            var items=Cosmetics.Slot(shopSlot);var owned=Progress.Owned(shopSlot);int equipped=Progress.Equipped(shopSlot);
            shopPick=Mathf.Clamp(shopPick,0,items.Length-1);
            for(int i=0;i<3;i++)SetOption(shopTabs[i],i==shopSlot,true);
            for(int i=0;i<shopCards.Length;i++)
            {
                var card=shopCards[i];bool on=i<items.Length;card.root.gameObject.SetActive(on);if(!on)continue;
                var item=items[i];bool have=owned.Contains(i),open=Progress.Unlocked(item);
                card.swatch.color=shopSlot==2&&i==5?Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime*.5f,1),.6f,1):item.swatch;
                if(!have&&!open)card.swatch.color=new Color(.25f,.3f,.36f);
                card.name.text=Cosmetics.Name(shopSlot,i);card.name.color=have||open?Paper:Muted;
                card.status.text=i==equipped?Loc.T("shop.equipped"):have?Loc.T("shop.owned"):!open?LockText(item):"● "+item.price.ToString("#,0");
                card.status.color=i==equipped?Cyan:have?Paper:!open?Dim:Gold;
                card.root.GetComponent<Image>().color=i==shopPick?Color.Lerp(Raised,Cyan,.16f):Raised;
            }
            var picked=items[shopPick];bool pickedOwned=owned.Contains(shopPick),pickedOpen=Progress.Unlocked(picked);
            string name=Cosmetics.Name(shopSlot,shopPick);
            shopButtonLabel.text=shopPick==equipped?Loc.T("shop.equipped"):pickedOwned?Loc.F("shop.equip",name):!pickedOpen?LockText(picked):
                d.coins<picked.price?Loc.F("shop.short",picked.price-d.coins):Loc.F("shop.buy",name,picked.price.ToString("#,0"));
            shopButton.interactable=shopPick!=equipped&&(pickedOwned||(pickedOpen&&d.coins>=picked.price));
        }
        static string LockText(Cosmetics.Item item){return item.rank>0?Loc.F("shop.lockRank",Progress.RankName(item.rank)):Loc.F("shop.lockLevel",item.level);}

        void BuildPausePage()
        {
            pausePage=Group(menuStage,"6 Pause");var p=pausePage.transform;
            Image(p,"Dim",0,0,1600,900,new Color(Backdrop.r,Backdrop.g,Backdrop.b,.72f)).raycastTarget=true;
            var card=Card(p,"Pause",590,230,420,440,PanelTone(.96f),20,true);
            Text(card,Loc.T("pause.title"),36,36,348,44,32,Paper);
            pauseSub=Text(card,"",36,84,348,22,14,Muted,TextAlignmentOptions.TopLeft,false);pauseSub.richText=false;
            MakeButton(card,Loc.T("pause.resume"),36,140,348,56,Style.Primary,()=>game.SetMenu(false));
            MakeButton(card,Loc.T("menu.settings"),36,212,348,56,Style.Secondary,()=>{settingsReturn=Page.Pause;page=Page.Settings;});
            pauseLeaveLabel=MakeButton(card,"",36,284,348,56,Style.Danger,()=>game.Disconnect()).GetComponentInChildren<TMP_Text>();
            KeyHints(card,36,380,false,("Esc","pause.hint"));
        }

        void BuildSettingsPage()
        {
            settingsPage=Group(menuStage,"4 Settings");var p=settingsPage.transform;
            Image(p,"Dim",0,0,1600,900,new Color(Backdrop.r,Backdrop.g,Backdrop.b,.82f)).raycastTarget=true;
            BackButton(p,()=>page=settingsReturn);
            Text(p,Loc.T("settings.title"),96,92,800,60,44,Paper);
            string[] names={"settings.tab.display","settings.tab.sound","settings.tab.controls","settings.tab.language"};
            for(int i=0;i<names.Length;i++){int index=i;tabs.Add(Entry(p,Loc.T(names[i]),96,196+i*58,260,54,22,()=>{GameAudio.Instance?.Ui();settingsTab=index;},null));}
            var panel=Card(p,"Panel",416,196,1088,600,PanelTone(),16,true);
            settingsTitle=Text(panel,"",40,32,600,38,26,Paper);
            Text(panel,Loc.T("settings.saved"),40,70,800,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            // Display
            var display=Group(panel,"Display");tabPages[0]=display;
            windowValue=Selector(display.transform,118,Loc.T("settings.windowMode"),()=>GameSettings.SetWindowMode(GameSettings.WindowMode-1),()=>GameSettings.SetWindowMode(GameSettings.WindowMode+1));
            resolutionValue=Selector(display.transform,202,Loc.T("settings.resolution"),()=>GameSettings.SetResolution(GameSettings.ResolutionIndex-1),()=>GameSettings.SetResolution(GameSettings.ResolutionIndex+1));
            frameValue=Selector(display.transform,286,Loc.T("settings.frameLimit"),()=>GameSettings.SetFrameLimit(GameSettings.FrameLimitIndex-1),()=>GameSettings.SetFrameLimit(GameSettings.FrameLimitIndex+1));
            var vsync=SettingRow(display.transform,370,Loc.T("settings.vsync"));
            vsyncTrack=Rounded(vsync,"Toggle",1008-24-64,20,64,32,Cyan,16);vsyncTrack.raycastTarget=true;
            vsyncKnob=Circle(vsyncTrack.rectTransform,"Knob",36,4,24,Ink).rectTransform;
            Clickable(vsyncTrack.gameObject,()=>GameSettings.SetVSync(!GameSettings.VSync));
            // Sound
            var sound=Group(panel,"Sound");tabPages[1]=sound;
            SliderRow(sound.transform,118,Loc.T("settings.master"),0,1,GameSettings.MasterVolume,GameSettings.SetMaster);
            SliderRow(sound.transform,202,Loc.T("settings.music"),0,1,GameSettings.MusicVolume,GameSettings.SetMusic);
            SliderRow(sound.transform,286,Loc.T("settings.effects"),0,1,GameSettings.EffectsVolume,GameSettings.SetEffects);
            // Controls
            var controls=Group(panel,"Controls");tabPages[2]=controls;
            SliderRow(controls.transform,118,Loc.T("settings.sensitivity"),.2f,3,GameSettings.Sensitivity,GameSettings.SetSensitivity);
            Text(controls.transform,Loc.T("controls.keys"),40,216,600,26,18,Paper);
            var bindings=new[]{("controls.move","W A S D"),("controls.jump",Loc.T("key.space")),("controls.roll","Shift"),("controls.catch","E / "+Loc.T("key.rmb")),
                ("controls.throw",Loc.T("key.lmb")),("controls.cancel",Loc.T("key.rmb")),("controls.punch",Loc.T("key.lmb")),("controls.feint","F"),("controls.field","Q"),("controls.menu","Esc")};
            for(int i=0;i<bindings.Length;i++)
            {
                float x=40+(i/5)*516,y=254+(i%5)*62;
                var row=Card(controls.transform,"Key row",x,y,492,52,new Color(Raised.r,Raised.g,Raised.b,.55f),10,false);
                Text(row,Loc.T(bindings[i].Item1),20,14,300,24,16,Paper,TextAlignmentOptions.TopLeft,false);
                Keycap(row,bindings[i].Item2,472,14,true);
            }
            // Language
            var language=Group(panel,"Language");tabPages[3]=language;
            languageValue=Selector(language.transform,118,Loc.T("settings.language"),()=>CycleLanguage(-1),()=>CycleLanguage(1));
            Text(language.transform,Loc.T("settings.languageDesc"),40,206,800,24,15,Muted,TextAlignmentOptions.TopLeft,false);
        }
        void CycleLanguage(int step)
        {
            int i=Array.IndexOf(Loc.Languages,Loc.Language);i=((i+step)%Loc.Languages.Length+Loc.Languages.Length)%Loc.Languages.Length;
            Loc.Set(Loc.Languages[i]);
        }
        static string LanguageName(string code){return code=="ko"?"한국어":"English";}

        void BuildRename()
        {
            renamePopup=Group(menuStage,"Rename");var p=renamePopup.transform;
            Image(p,"Dim",0,0,1600,900,new Color(Backdrop.r,Backdrop.g,Backdrop.b,.7f)).raycastTarget=true;
            var card=Card(p,"Rename",560,290,480,300,PanelTone(.98f),20,true);
            Text(card,Loc.T("rename.title"),32,30,416,36,26,Paper);
            Text(card,Loc.T("rename.desc"),32,72,416,22,14,Muted,TextAlignmentOptions.TopLeft,false);
            renameField=Input(card,32,116,416,52,Loc.T("rename.placeholder"),"",16);
            renameField.onSubmit.AddListener(_=>SaveName());
            MakeButton(card,Loc.T("common.cancel"),32,212,200,56,Style.Secondary,()=>renameOpen=false);
            MakeButton(card,Loc.T("common.save"),248,212,200,56,Style.Primary,SaveName);
            renamePopup.SetActive(false);
        }
        void SaveName(){if(!string.IsNullOrWhiteSpace(renameField.text))game.SetPlayerName(renameField.text);renameOpen=false;}

        void BuildBusy()
        {
            busyPopup=Group(menuStage,"Busy");var p=busyPopup.transform;
            Image(p,"Dim",0,0,1600,900,new Color(Backdrop.r,Backdrop.g,Backdrop.b,.6f)).raycastTarget=true;
            var card=Card(p,"Busy",560,340,480,220,PanelTone(.98f),20,true);
            busyLabel=Text(card,"",0,48,480,40,24,Paper,TextAlignmentOptions.Center);
            MakeButton(card,Loc.T("common.cancel"),140,128,200,56,Style.Secondary,()=>game.Disconnect(false));
            busyPopup.SetActive(false);
        }

        // ---------------------------------------------------------------- in-game HUD
        void BuildHud()
        {
            var t=hudStage;
            var board=Card(t,"Scoreboard",520,22,560,80,new Color(PanelColor.r,PanelColor.g,PanelColor.b,.88f),14,true);
            Rounded(board,"My team",0,0,5,80,Cyan,2);Rounded(board,"Rival team",555,0,5,80,Coral,2);
            myName=Text(board,"",24,12,190,28,20,Cyan);rivalName=Text(board,"",346,12,190,28,20,Coral,TextAlignmentOptions.TopRight);
            myName.richText=rivalName.richText=false;
            foreach(var n in new[]{myName,rivalName}){n.enableAutoSizing=true;n.fontSizeMin=12;n.fontSizeMax=20;n.textWrappingMode=TextWrappingModes.NoWrap;n.overflowMode=TextOverflowModes.Ellipsis;}
            // Two hearts per player, one group per teammate.
            myLives=new Image[4];rivalLives=new Image[4];
            for(int k=0;k<2;k++)for(int i=0;i<2;i++)
            {myLives[k*2+i]=Rounded(board,"My life",24+k*78+i*34,50,28,10,Cyan,5);rivalLives[k*2+i]=Rounded(board,"Rival life",560-24-28-k*78-i*34,50,28,10,Coral,5);}
            score=Text(board,"0 : 0",180,2,200,56,48,Paper,TextAlignmentOptions.Top);score.fontStyle=FontStyles.Italic;
            round=Text(board,"",150,58,260,18,12,Muted,TextAlignmentOptions.Top,false);
            KeyHints(t,1560,40,("Esc","hud.menu"));
            bigText=Text(t,"",300,220,1000,110,88,Paper,TextAlignmentOptions.Center);bigText.fontStyle=FontStyles.Italic;
            subText=Text(t,"",300,330,1000,34,22,Paper,TextAlignmentOptions.Center);
            toast=Text(t,"",400,560,800,36,24,Cyan,TextAlignmentOptions.Center);
            delay=Text(t,"",500,118,600,26,16,Coral,TextAlignmentOptions.Center);
            // Throw meter (only while holding the ball)
            // A solid card behind the bar keeps it readable over bright arena surfaces.
            meter=Card(t,"Throw meter",560,662,480,112,new Color(PanelColor.r,PanelColor.g,PanelColor.b,.9f),14,true);
            Text(meter,Loc.T("hud.power"),24,14,200,24,17,Paper);
            powerValue=Text(meter,"",256,8,200,34,28,Cyan,TextAlignmentOptions.TopRight);
            Rounded(meter,"Power track",24,46,432,18,new Color(0,0,0,.55f),9);
            powerFill=Rounded(meter,"Power fill",24,46,0,18,Cyan,9);
            for(int i=1;i<4;i++)Image(meter,"Power notch",24+i*108,46,2,18,new Color(Paper.r,Paper.g,Paper.b,.25f));
            Rounded(meter,"Hold track",24,74,432,6,new Color(0,0,0,.55f),3);
            holdFill=Rounded(meter,"Hold fill",24,74,0,6,Coral,3);
            holdLabel=Text(meter,"",24,84,432,20,13,Coral,TextAlignmentOptions.Top,false);
            // Rally heat badge under the scoreboard.
            heatBadge=Card(t,"Rally heat",660,108,280,34,new Color(PanelColor.r,PanelColor.g,PanelColor.b,.9f),17,true);
            heatDot=Circle(heatBadge,"Heat dot",16,11,12,Gold);
            heatLabel=Text(heatBadge,"",36,6,232,24,16,Gold,TextAlignmentOptions.TopLeft);
            // Ability bar, bottom centre
            roll=AbilityCard(t,0,Loc.T("ability.roll"),"Shift",Cyan);
            catchBall=AbilityCard(t,1,Loc.T("ability.catch"),"E",Green);
            punch=AbilityCard(t,2,Loc.T("ability.punch"),Loc.T("key.lmb"),Cyan);
            field=AbilityCard(t,3,Loc.T("ability.field"),"Q",Purple);
            BuildMinimap(t);
        }
        // North-up map of the arena: buildings, both bases, players and balls. Team B sees it turned 180 degrees
        // so their own base is always at the bottom; it never spins with the camera.
        const float MapW=150,MapH=200;
        void BuildMinimap(RectTransform t)
        {
            var card=Card(t,"Minimap",28,630,172,226,new Color(PanelColor.r,PanelColor.g,PanelColor.b,.82f),12,true);
            minimapRotor=Centered(card,"Map",0,0,MapW,MapH,new Color(0,0,0,.25f),null).rectTransform;
            minimapRotor.anchorMin=minimapRotor.anchorMax=new Vector2(0,1);minimapRotor.anchoredPosition=new Vector2(86,-113);
            Centered(minimapRotor,"South base",0,-MapH/2+MapH*(10f/64)/2,MapW,MapH*10f/64,new Color(Cyan.r,Cyan.g,Cyan.b,.16f),null);
            Centered(minimapRotor,"North base",0,MapH/2-MapH*(10f/64)/2,MapW,MapH*10f/64,new Color(Coral.r,Coral.g,Coral.b,.16f),null);
            foreach(var box in ArenaMap.Boxes)
            {
                if(box.name.Contains("boundary"))continue;
                Vector2 c=MapPoint(box.center.x,box.center.z);
                float alpha=box.size.y>=2.4f?.6f:box.size.y>=1.3f?.38f:.22f;
                Centered(minimapRotor,"Box",c.x,c.y,Mathf.Max(2,box.size.x/(2*ArenaMap.HalfX)*MapW),Mathf.Max(2,box.size.z/(2*ArenaMap.HalfZ)*MapH),new Color(Paper.r,Paper.g,Paper.b,alpha),null);
            }
            foreach(var ramp in ArenaMap.Ramps)
            {
                Vector2 c=MapPoint(ramp.x,(ramp.startZ+ramp.endZ)/2);
                Centered(minimapRotor,"Ramp",c.x,c.y,ramp.width/(2*ArenaMap.HalfX)*MapW,Mathf.Abs(ramp.endZ-ramp.startZ)/(2*ArenaMap.HalfZ)*MapH,new Color(Paper.r,Paper.g,Paper.b,.14f),null);
            }
            for(int i=0;i<2;i++){var b=Centered(minimapRotor,"Ball",0,0,7,7,Gold,null);b.rectTransform.localRotation=Quaternion.Euler(0,0,45);mapBalls.Add(b);}
            for(int i=0;i<GameSimulation.MaxPlayers;i++)
            {
                var dot=Centered(minimapRotor,"Player",0,0,9,9,Cyan,circleSprite);
                Centered(dot.rectTransform,"Facing",0,7,2,6,Paper,null);mapPlayers.Add(dot);
            }
        }
        static Vector2 MapPoint(float x,float z){return new Vector2(x/(2*ArenaMap.HalfX)*MapW,z/(2*ArenaMap.HalfZ)*MapH);}
        void UpdateMinimap(WorldState w,PlayerState me)
        {
            minimapRotor.localRotation=Quaternion.Euler(0,0,me.team==2?180:0);
            for(int i=0;i<mapPlayers.Count;i++)
            {
                var dot=mapPlayers[i];bool on=i<w.players.Length;dot.gameObject.SetActive(on);if(!on)continue;
                var x=w.players[i];bool self=x.id==game.LocalId;
                Vector3 pos=x.position.x==0&&x.position.z==0?Vector3.zero:ArenaView.ToUnity(x.position);
                dot.rectTransform.anchoredPosition=MapPoint(pos.x,pos.z);
                dot.rectTransform.sizeDelta=Vector2.one*(self?12:9);
                dot.rectTransform.localRotation=Quaternion.Euler(0,0,-(self?game.ViewCamera.transform.eulerAngles.y:x.yaw));
                Color c=x.team==2?Coral:Cyan;dot.color=x.hp<=0?new Color(c.r,c.g,c.b,.3f):self?Color.Lerp(c,Color.white,.35f):c;
                dot.transform.GetChild(0).gameObject.SetActive(x.hp>0);
            }
            var balls=game.BallList;
            for(int i=0;i<mapBalls.Count;i++)
            {
                bool on=i<balls.Length&&balls[i].mode!="respawning"&&balls[i].mode!="held";mapBalls[i].gameObject.SetActive(on);
                if(on)mapBalls[i].rectTransform.anchoredPosition=MapPoint(balls[i].position.x,balls[i].position.z);
            }
        }
        Ability AbilityCard(RectTransform parent,int slot,string name,string key,Color color)
        {
            var a=new Ability();
            a.root=Card(parent,name,593+slot*106,788,96,84,new Color(PanelColor.r,PanelColor.g,PanelColor.b,.9f),12,true);
            a.bar=Image(a.root,"Ready bar",0,0,96,3,color);
            a.shade=Image(a.root,"Cooldown",0,0,96,84,new Color(0,0,0,.5f));
            Keycap(a.root,key,48,10,false,true);
            a.name=Text(a.root,name,0,40,96,24,16,Paper,TextAlignmentOptions.Top);
            a.timer=Text(a.root,"",0,36,96,32,26,Paper,TextAlignmentOptions.Top);
            return a;
        }
        void SetAbility(Ability a,float left,float total,string name,Color color,bool active=false)
        {
            bool cooling=left>0;
            a.shade.gameObject.SetActive(cooling);a.timer.gameObject.SetActive(cooling);a.name.gameObject.SetActive(!cooling);
            a.timer.text=left.ToString("0.0");a.name.text=active?Loc.T("ability.on"):name;a.name.color=active?color:Paper;
            float f=total>0?1-Mathf.Clamp01(left/total):1;
            a.bar.rectTransform.sizeDelta=new Vector2(96*f,3);a.bar.color=new Color(color.r,color.g,color.b,cooling?.5f:1);
        }

        // Crosshair, lock ring and loose-ball chip follow the 3D world, so they live on the canvas itself.
        void BuildWorldMarkers()
        {
            var centre=new GameObject("Crosshair",typeof(RectTransform)).GetComponent<RectTransform>();centre.SetParent(rootRect,false);
            centre.anchorMin=centre.anchorMax=new Vector2(.5f,.5f);centre.sizeDelta=Vector2.zero;
            Centered(centre,"Dot",0,0,4,4,Paper,circleSprite);
            foreach(var d in new[]{Vector2.up,Vector2.down,Vector2.left,Vector2.right})
                Centered(centre,"Tick",d.x*16,d.y*16,d.x!=0?9:2,d.x!=0?2:9,new Color(Paper.r,Paper.g,Paper.b,.85f),null);
            // Charge ring around the crosshair: where the eyes already are while aiming.
            aimRingBack=Centered(centre,"Charge ring track",0,0,64,64,new Color(0,0,0,.45f),thickRingSprite);
            aimRing=Centered(centre,"Charge ring",0,0,64,64,Cyan,thickRingSprite);
            aimRing.type=UnityEngine.UI.Image.Type.Filled;aimRing.fillMethod=UnityEngine.UI.Image.FillMethod.Radial360;
            aimRing.fillOrigin=(int)UnityEngine.UI.Image.Origin360.Top;aimRing.fillClockwise=true;aimRing.fillAmount=0;
            aimPower=Text(centre,"",-60,-46,120,26,18,Paper,TextAlignmentOptions.Top);
            aimPower.rectTransform.anchorMin=aimPower.rectTransform.anchorMax=aimPower.rectTransform.pivot=new Vector2(.5f,.5f);
            aimPower.rectTransform.anchoredPosition=new Vector2(0,-50);
            target=new GameObject("Lock marker",typeof(RectTransform)).GetComponent<RectTransform>();target.SetParent(rootRect,false);
            target.anchorMin=target.anchorMax=new Vector2(.5f,.5f);target.sizeDelta=Vector2.zero;
            targetRing=Centered(target,"Ring",0,0,84,84,Coral,ringSprite);
            var chip=Centered(target,"Chip",0,-58,80,24,Coral,roundSprite);chip.pixelsPerUnitMultiplier=14f/6;targetChip=chip;
            targetLabel=Text(chip.rectTransform,Loc.T("hud.lock"),0,0,80,24,13,Ink,TextAlignmentOptions.Center);
            ballChip=new GameObject("Ball marker",typeof(RectTransform)).GetComponent<RectTransform>();ballChip.SetParent(rootRect,false);
            ballChip.anchorMin=ballChip.anchorMax=new Vector2(.5f,.5f);ballChip.sizeDelta=Vector2.zero;
            var bc=Centered(ballChip,"Chip",0,0,170,30,new Color(PanelColor.r,PanelColor.g,PanelColor.b,.85f),roundSprite);bc.pixelsPerUnitMultiplier=14f/15;
            Centered(ballChip,"Diamond",-66,0,10,10,Gold,null).rectTransform.localRotation=Quaternion.Euler(0,0,45);
            ballHint=Text(bc.rectTransform,"",22,0,140,30,14,Gold,TextAlignmentOptions.Left);
        }

        // ---------------------------------------------------------------- per frame
        bool InMatch{get{return game.Connected&&game.World!=null&&game.World.phase!="waiting";}}
        bool InLobby{get{return game.Connected&&game.World!=null&&game.World.phase=="waiting";}}

        void Update()
        {
            if(!game||!canvas)return;
            var keyboard=Keyboard.current;if(keyboard==null)return;
            if(keyboard.escapeKey.wasPressedThisFrame)Escape();
            if(game.MenuOpen&&page==Page.Main&&!renameOpen)
            {
                if(keyboard.upArrowKey.wasPressedThisFrame||keyboard.wKey.wasPressedThisFrame)mainSelection=(mainSelection+3)%4;
                if(keyboard.downArrowKey.wasPressedThisFrame||keyboard.sKey.wasPressedThisFrame)mainSelection=(mainSelection+1)%4;
                if(keyboard.enterKey.wasPressedThisFrame||keyboard.numpadEnterKey.wasPressedThisFrame)ActivateMain(mainSelection);
            }
            // Hidden test helper: F9 in your own lobby opens a second window that joins it.
            if(game.MenuOpen&&page==Page.Lobby&&game.IsHosting&&keyboard.f9Key.wasPressedThisFrame)game.OpenSecondClient();
        }
        void Escape()
        {
            if(renameOpen){renameOpen=false;return;}
            if(ResultsVisible)return;
            if(menuTarget!=0){menuTarget=0;return;}
            if(profileFromLobby){profileFromLobby=false;return;}
            if(game.MenuOpen&&page==Page.Profile){page=Page.Main;return;}
            if(!game.MenuOpen){if(InMatch){page=Page.Pause;game.SetMenu(true);}return;}
            if(page==Page.Settings)page=settingsReturn;
            else if(page==Page.Find&&!game.Busy&&!game.Connected)page=Page.Main;
            else if(page==Page.Pause)game.SetMenu(false);
        }

        void LateUpdate()
        {
            if(!game||!canvas)return;
            float fit=Mathf.Min(1,rootRect.rect.width/1600f);
            menuStage.localScale=hudStage.localScale=Vector3.one*fit;
            ResolvePage();
            // A finished match opens the results screen (with the cursor) once per match.
            if(ResultsVisible&&resultsOpened!=game.LastRewardMatch){resultsOpened=game.LastRewardMatch;game.SetMenu(true);}
            if(!game.Connected)profileFromLobby=false;
            menuStage.gameObject.SetActive(game.MenuOpen);
            if(game.MenuOpen)UpdateMenu();
            UpdateHud();
        }
        void ResolvePage()
        {
            if(InLobby)page=Page.Lobby;
            else if(InMatch){if(page!=Page.Pause&&page!=Page.Settings)page=Page.Pause;}
            else if(page==Page.Pause||page==Page.Lobby||(page==Page.Settings&&settingsReturn==Page.Pause)){page=Page.Find;settingsReturn=Page.Main;}
            if(page!=Page.Lobby&&page!=Page.Pause&&page!=Page.Settings&&page!=Page.Profile&&InMatch)page=Page.Pause;
            if(!game.MenuOpen&&page==Page.Settings&&InMatch)page=Page.Pause;
        }

        void UpdateMenu()
        {
            mainPage.SetActive(page==Page.Main);findPage.SetActive(page==Page.Find);settingsPage.SetActive(page==Page.Settings);
            bool results=ResultsVisible,profile=page==Page.Profile||(profileFromLobby&&InLobby);
            lobbyPage.SetActive(page==Page.Lobby&&!profile);pausePage.SetActive(page==Page.Pause&&!results);
            resultsPage.SetActive(results);profilePage.SetActive(profile&&!results);
            if(results)UpdateResults();
            if(profile&&!results)UpdateProfile();
            renamePopup.SetActive(renameOpen&&page==Page.Main);
            bool busy=game.Busy||(game.Connected&&game.World==null);
            busyPopup.SetActive(busy&&page==Page.Find);
            if(busy)busyLabel.text=Loc.T(game.CreatingRoom||game.IsHosting?"busy.creating":"busy.joining")+new string('.',(int)(Time.unscaledTime*2)%3);
            bool showError=game.ErrorKey.Length>0&&Time.unscaledTime-game.ErrorTime<6&&!busy;
            errorToast.SetActive(showError);if(showError)errorLabel.text=Loc.T(game.ErrorKey);

            switch(page)
            {
                case Page.Main:
                    for(int i=0;i<mainEntries.Count;i++)SetEntry(mainEntries[i],i==mainSelection);
                    profileName.text=game.PlayerName;profileInitial.text=game.PlayerName.Length>0?game.PlayerName.Substring(0,1):"?";
                    profileSub.text="Lv."+Progress.Data.level+" · "+Progress.RankName(Progress.Data.rankPoints);profileSub.color=Progress.RankColor(Progress.Data.rankPoints);
                    break;
                case Page.Find:UpdateRooms(busy);break;
                case Page.Lobby:UpdateLobby();break;
                case Page.Pause:
                    var w=game.World;
                    pauseSub.text=(game.IsHosting?Loc.F("room.name",game.PlayerName)+"  ·  ":"")+(w!=null?Loc.F("hud.countdown",w.round):"");
                    pauseLeaveLabel.text=Loc.T(game.IsHosting?"lobby.close":"pause.leave");
                    break;
                case Page.Settings:
                    string[] titles={"settings.tab.display","settings.tab.sound","settings.tab.controls","settings.tab.language"};
                    settingsTitle.text=Loc.T(titles[settingsTab]);
                    for(int i=0;i<tabs.Count;i++){SetEntry(tabs[i],i==settingsTab);tabPages[i].SetActive(i==settingsTab);}
                    windowValue.text=Loc.T("window."+GameSettings.WindowMode);
                    resolutionValue.text=GameSettings.ResolutionLabel(GameSettings.ResolutionIndex).Replace(" x "," × ");
                    frameValue.text=GameSettings.VSync?Loc.T("settings.vsyncLocked"):GameSettings.FrameLimits[GameSettings.FrameLimitIndex]==0?Loc.T("settings.unlimited"):GameSettings.FrameLimits[GameSettings.FrameLimitIndex]+" FPS";
                    vsyncTrack.color=GameSettings.VSync?Cyan:Raised;vsyncKnob.anchoredPosition=new Vector2(GameSettings.VSync?36:4,-4);
                    vsyncKnob.GetComponent<Image>().color=GameSettings.VSync?Ink:Muted;
                    languageValue.text=LanguageName(Loc.Language);
                    break;
            }
        }
        void UpdateRooms(bool busy)
        {
            bool available=!game.Connected&&!busy;
            createButton.interactable=codeButton.interactable=available;
            var rooms=game.Rooms;int pages=Mathf.Max(1,(rooms.Count+3)/4);roomPage=Mathf.Clamp(roomPage,0,pages-1);
            roomCountLabel.text=rooms.Count.ToString();
            previousPage.gameObject.SetActive(pages>1);nextPage.gameObject.SetActive(pages>1);roomPageLabel.gameObject.SetActive(pages>1);
            previousPage.interactable=roomPage>0;nextPage.interactable=roomPage+1<pages;roomPageLabel.text=(roomPage+1)+" / "+pages;
            emptyTitle.gameObject.SetActive(rooms.Count==0);emptyHint.gameObject.SetActive(rooms.Count==0);
            for(int i=0;i<rows.Length;i++)
            {
                int index=roomPage*4+i;var r=rows[i];bool visible=index<rooms.Count;r.root.SetActive(visible);r.room=visible?rooms[index]:null;
                if(!visible)continue;
                bool open=r.room.Players<GameSimulation.MaxPlayers;
                r.name.text=Loc.F("room.name",r.room.Name);r.name.color=open?Paper:Muted;
                r.initial.text=r.room.Name.Length>0?r.room.Name.Substring(0,1):"?";
                r.players.text=Loc.F("room.players",r.room.Players);
                r.avatar.color=open?Coral:Dim;r.background.color=new Color(Raised.r,Raised.g,Raised.b,open?.75f:.35f);
                r.pill.color=open?new Color(Cyan.r,Cyan.g,Cyan.b,.14f):new Color(1,1,1,.06f);
                r.pillLabel.text=Loc.T(open?"room.open":"room.full");r.pillLabel.color=open?Cyan:Dim;
                r.join.interactable=available&&open;
            }
        }

        void UpdateHud()
        {
            var w=game.World;var me=game.LocalPlayer;
            bool show=!game.MenuOpen&&w!=null&&me!=null;
            hudStage.gameObject.SetActive(show);
            if(!show){target.gameObject.SetActive(false);ballChip.gameObject.SetActive(false);SetCrosshair(false);hurtOverlay.color=Color.clear;speedLines.color=Color.clear;countersPrimed=false;return;}
            SetCrosshair(true);
            var mates=new List<PlayerState>();var rivals=new List<PlayerState>();
            foreach(var x in w.players)(x.team==me.team?mates:rivals).Add(x);
            mates.Sort((l,r)=>l.id==me.id?-1:r.id==me.id?1:l.id.CompareTo(r.id));rivals.Sort((l,r)=>l.id.CompareTo(r.id));
            Color mine=me.team==2?Coral:Cyan,theirs=me.team==2?Cyan:Coral;
            myName.text=Names(mates);myName.color=mine;rivalName.text=rivals.Count==0?Loc.T("hud.rival"):Names(rivals);rivalName.color=theirs;
            for(int k=0;k<2;k++)for(int i=0;i<2;i++)
            {
                var a=myLives[k*2+i];a.gameObject.SetActive(k<mates.Count);if(k<mates.Count)a.color=mates[k].hp>i?mine:FieldColor;
                var b=rivalLives[k*2+i];b.gameObject.SetActive(k<rivals.Count||(k==0&&rivals.Count==0));b.color=k<rivals.Count&&rivals[k].hp>i?theirs:FieldColor;
            }
            int myWins=me.team==1?w.winsA:w.winsB,theirWins=me.team==1?w.winsB:w.winsA;
            score.text=myWins+" : "+theirWins;
            round.text=Loc.F("hud.round",w.round,w.roundsToWin);
            Announcements(w,me,myWins,theirWins,mine,theirs);
            Feedback(me);
            UpdateMinimap(w,me);

            var heldBall=game.HeldBall;bool holding=heldBall!=null;
            meter.gameObject.SetActive(holding);
            float charge=holding?game.ChargeShown:0;
            Color chargeColor=charge>=.999f?Color.Lerp(Gold,Color.white,(Mathf.Sin(Time.unscaledTime*14)+1)*.3f):Color.Lerp(Cyan,Gold,charge);
            if(holding)
            {
                powerFill.rectTransform.sizeDelta=new Vector2(432*charge,18);powerFill.color=chargeColor;
                powerValue.text=Mathf.RoundToInt(charge*100)+"%";powerValue.color=chargeColor;
                holdFill.rectTransform.sizeDelta=new Vector2(432*Mathf.Clamp01(heldBall.holdLeft/GameSimulation.HoldSeconds),6);
                holdLabel.text=heldBall.bomb?Loc.T("hud.bomb"):Loc.F("hud.throwWithin",heldBall.holdLeft.ToString("0.0"));
            }
            bool ring=charge>0;
            aimRing.gameObject.SetActive(ring);aimRingBack.gameObject.SetActive(ring);aimPower.gameObject.SetActive(ring);
            if(ring)
            {
                aimRing.fillAmount=charge;aimRing.color=chargeColor;
                float pulse=charge>=.999f?1+Mathf.Sin(Time.unscaledTime*14)*.06f:1;
                aimRing.rectTransform.localScale=aimRingBack.rectTransform.localScale=Vector3.one*pulse;
                aimPower.text=charge>=.999f?Loc.T("hud.max"):Mathf.RoundToInt(charge*100)+"%";aimPower.color=chargeColor;
            }
            int heat=GameSimulation.HeatLevel(w.rally);
            heatBadge.gameObject.SetActive(w.rally>0);
            if(w.rally>0)
            {
                Color hc=heat>0?BallFlightVfx.HeatColor(heat):Muted;
                heatLabel.text=Loc.F("hud.rally",w.rally)+(heat>0?"  ·  "+Loc.T("hud.heat"+heat):"");heatLabel.color=hc;heatDot.color=hc;
                heatDot.rectTransform.localScale=Vector3.one*(heat>0?1+Mathf.Sin(Time.unscaledTime*(5+3*heat))*.2f:1);
            }
            bool rivalHolds=false;
            foreach(var ball in game.BallList)if(ball.mode=="held"){var owner=Find(ball.owner);if(owner!=null&&owner.team!=me.team)rivalHolds=true;}
            SetAbility(roll,me.dashCooldown,GameSimulation.DodgeCooldownSeconds,Loc.T("ability.roll"),Cyan);
            SetAbility(catchBall,me.catchCooldown,GameSimulation.CatchCooldownSeconds,Loc.T("ability.catch"),Green,me.catchLeft>0&&me.catchArmed);
            SetAbility(field,me.skillCooldown,GameSimulation.FieldCooldownSeconds,Loc.T("ability.field"),Purple);
            SetAbility(punch,holding?0:me.punchCooldown,GameSimulation.PunchCooldownSeconds,Loc.T(holding?"ability.throw":"ability.punch"),holding?Cyan:Coral);
            if(rivalHolds&&me.punchCooldown<=0)punch.name.color=Coral;

            delay.text=game.StateAge>1?Loc.T("hud.delay"):"";
            UpdateBallChip(w,me);
            // While charging the lock is fixed on one rival (server lockTarget): gold ring, "LOCKED".
            // Otherwise the ring previews who a throw would lock right now.
            var locked=holding&&me.charging?Find(me.lockTarget):null;bool fixedLock=locked!=null&&locked.hp>0;
            Vector3 lockScreen=game.TargetScreen;bool showLock=game.HasTarget&&holding;
            if(fixedLock){lockScreen=game.ViewCamera.WorldToScreenPoint(ArenaView.ToUnity(locked.position)+Vector3.up*1.75f);showLock=lockScreen.z>0;}
            target.gameObject.SetActive(showLock);
            targetRing.color=targetChip.color=fixedLock?Gold:Coral;targetLabel.text=Loc.T(fixedLock?"hud.locked":"hud.lock");
            target.localScale=Vector3.one*(fixedLock?1.1f:1);
            if(target.gameObject.activeSelf)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect,lockScreen,null,out Vector2 point);
                target.anchoredPosition=point;target.GetChild(0).localRotation=Quaternion.Euler(0,0,-Time.unscaledTime*40);
            }
            if(me.hp<lastHp)hurt=.7f;lastHp=me.hp;hurt=Mathf.Max(0,hurt-Time.deltaTime);
            float glow=Mathf.Clamp01(hurt/.7f);
            hurtOverlay.color=new Color(1,.16f,.1f,.5f*glow*glow+(me.dazeLeft>0?.08f:0));
            // Speed lines: none while running (8 m/s), fading in for rolls, wall dashes and blasts.
            float fast=Mathf.Clamp01((game.LocalSpeed-9)/8);
            speedFlicker+=Time.deltaTime;
            if(speedFlicker>.05f){speedFlicker=0;speedLines.rectTransform.localRotation=Quaternion.Euler(0,0,UnityEngine.Random.Range(0f,360f));}
            speedLines.color=new Color(1,1,1,.22f*fast);
        }
        void SetCrosshair(bool on){var c=rootRect.Find("Crosshair");if(c)c.gameObject.SetActive(on);}

        // Countdown, GO!, round and match results: worked out on this client from the replicated wins.
        static string Names(List<PlayerState> team){var names=new List<string>();foreach(var x in team)names.Add(x.name);return string.Join(" · ",names);}
        void Announcements(WorldState w,PlayerState me,int myWins,int rivalWins,Color mine,Color theirs)
        {
            if(w.phase!=lastPhase)
            {
                if(lastPhase=="countdown"&&w.phase=="playing")goTime=Time.unscaledTime;
                lastPhase=w.phase;
            }
            if(w.phase=="countdown"||w.phase=="playing"){myWinsBefore=myWins;rivalWinsBefore=rivalWins;}
            bigText.text=subText.text="";bigText.color=Paper;
            if(w.phase=="countdown"){bigText.text=Mathf.CeilToInt(w.phaseLeft).ToString();subText.text=Loc.F("hud.countdown",w.round);}
            else if(w.phase=="playing"&&Time.unscaledTime-goTime<.9f){bigText.text=Loc.T("hud.go");bigText.color=Cyan;}
            else if(w.phase=="matchOver")
            {bool won=w.winnerTeam==me.team;bigText.text=Loc.T(won?"hud.matchWin":"hud.matchLose");bigText.color=won?mine:theirs;subText.text=myWins+" : "+rivalWins;}
            else if(w.phase=="roundOver")
            {
                bool won=myWins>myWinsBefore,lost=rivalWins>rivalWinsBefore;
                bigText.text=Loc.T(won?"hud.roundWin":lost?"hud.roundLose":"hud.roundEnd");bigText.color=won?mine:lost?theirs:Paper;
            }
            // Out of the round: say whom the camera is following.
            if(w.phase=="playing"&&me.hp<=0&&bigText.text.Length==0)
            {var mate=Find(game.SpectatingId);subText.text=mate!=null?Loc.F("hud.spectating",mate.name):Loc.T("hud.out");subText.color=Muted;}
            else subText.color=Paper;
        }
        void Feedback(PlayerState me)
        {
            if(countersPrimed)
            {
                if(me.dodgeCount>lastDodge)ShowToast("hud.dodged",Cyan);
                if(me.catchSuccessCount>lastCatch)ShowToast("hud.perfectCatch",Green);
                if(me.punchHitCount>lastPunch)ShowToast("hud.punchHit",Coral);
                if(me.cancelCount>lastCancel)ShowToast("hud.cancelled",Muted);
                if(me.wallDashCount>lastWallDash)ShowToast("hud.wallDash",Cyan);
                int heat=GameSimulation.HeatLevel(game.World.rally);
                if(heat>lastHeat)ShowToast("hud.heat"+heat+".up",BallFlightVfx.HeatColor(heat));
                if(game.World.shockId!=lastShockToast&&lastShockToast>=0)ShowToast("hud.shock",new Color(.6f,.9f,1f));
            }
            lastDodge=me.dodgeCount;lastCatch=me.catchSuccessCount;lastPunch=me.punchHitCount;
            lastCancel=me.cancelCount;lastWallDash=me.wallDashCount;lastHeat=GameSimulation.HeatLevel(game.World.rally);lastShockToast=game.World.shockId;countersPrimed=true;
            float age=Time.unscaledTime-toastTime;
            toast.alpha=age<1.6f?1:Mathf.Clamp01(1-(age-1.6f)/.4f);
        }
        void ShowToast(string key,Color color){toast.text=Loc.T(key);toast.color=color;toastTime=Time.unscaledTime;}

        void UpdateBallChip(WorldState w,PlayerState me)
        {
            BallState nearest=null;float distance=float.MaxValue;Vector3 mePos=ArenaView.ToUnity(me.position);
            foreach(var b in game.BallList)
            {
                if(b.mode!="ground"&&b.mode!="falling")continue;
                float dd=Vector3.Distance(ArenaView.ToUnity(b.position),mePos);if(dd<distance){distance=dd;nearest=b;}
            }
            ballChip.gameObject.SetActive(nearest!=null&&me.hp>0);if(nearest==null||me.hp<=0)return;
            Vector3 ball=ArenaView.ToUnity(nearest.position),screen=game.ViewCamera.WorldToScreenPoint(ball+Vector3.up*.6f);
            bool behind=screen.z<0;
            if(behind){screen.x=Vector3.Dot(game.ViewCamera.transform.right,ball-game.ViewCamera.transform.position)>0?Screen.width-140:140;screen.y=Screen.height*.5f;}
            screen.x=Mathf.Clamp(screen.x,140,Screen.width-140);screen.y=Mathf.Clamp(screen.y,Screen.height*.22f,Screen.height*.8f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect,screen,null,out Vector2 point);
            ballChip.anchoredPosition=point;
            ballHint.text=Loc.F(behind?"hud.ballBehind":"hud.ball",distance.ToString("0"));
        }

        // ---------------------------------------------------------------- building blocks (Figma coordinates)
        static Color Hex(string h){ColorUtility.TryParseHtmlString("#"+h,out Color c);return c;}
        static Color PanelTone(float alpha=.94f){return new Color(PanelColor.r,PanelColor.g,PanelColor.b,alpha);}
        GameObject Group(Transform parent,string name)
        {
            var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rt.SetParent(parent,false);
            rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;return rt.gameObject;
        }
        RectTransform Node(Transform parent,string name,float x,float y,float w,float h)
        {
            var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rt.SetParent(parent,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);rt.anchoredPosition=new Vector2(x,-y);rt.sizeDelta=new Vector2(w,h);return rt;
        }
        Image Image(Transform parent,string name,float x,float y,float w,float h,Color color)
        {var image=Node(parent,name,x,y,w,h).gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;}
        Image Rounded(Transform parent,string name,float x,float y,float w,float h,Color color,float radius)
        {var image=Image(parent,name,x,y,w,h,color);image.sprite=roundSprite;image.type=UnityEngine.UI.Image.Type.Sliced;image.pixelsPerUnitMultiplier=14f/Mathf.Max(1,radius);return image;}
        Image Circle(Transform parent,string name,float x,float y,float size,Color color)
        {var image=Image(parent,name,x,y,size,size,color);image.sprite=circleSprite;return image;}
        Image Stretch(Transform parent,string name,Color color)
        {
            var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rt.SetParent(parent,false);
            rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;
            var image=rt.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;
        }
        Image Centered(Transform parent,string name,float x,float y,float w,float h,Color color,Sprite sprite)
        {
            var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rt.SetParent(parent,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);rt.anchoredPosition=new Vector2(x,y);rt.sizeDelta=new Vector2(w,h);
            var image=rt.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;
            if(sprite){image.sprite=sprite;if(sprite==roundSprite)image.type=UnityEngine.UI.Image.Type.Sliced;}
            return image;
        }
        // A rounded card with an optional 1px light edge (the Figma stroke).
        RectTransform Card(Transform parent,string name,float x,float y,float w,float h,Color fill,float radius,bool edge)
        {
            if(!edge)return Rounded(parent,name,x,y,w,h,fill,radius).rectTransform;
            var outer=Rounded(parent,name,x,y,w,h,new Color(1,1,1,.08f),radius);
            var inner=Rounded(outer.rectTransform,"Fill",1,1,w-2,h-2,fill,radius-1);
            // Children go on the outer node so their coordinates match the Figma frame.
            inner.transform.SetAsFirstSibling();outer.color=new Color(1,1,1,.08f);
            return outer.rectTransform;
        }
        TMP_Text Text(Transform parent,string text,float x,float y,float w,float h,float size,Color color,TextAlignmentOptions align=TextAlignmentOptions.TopLeft,bool heavy=true)
        {
            var label=Node(parent,"Text",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font=heavy?bold:regular;label.text=text;label.fontSize=size;label.color=color;label.alignment=align;
            label.raycastTarget=false;label.textWrappingMode=TextWrappingModes.Normal;label.overflowMode=TextOverflowModes.Overflow;return label;
        }
        Button MakeButton(Transform parent,string caption,float x,float y,float w,float h,Style style,Action click)
        {
            Color fill=style==Style.Primary?Cyan:style==Style.Secondary?Raised:style==Style.Danger?new Color(Coral.r,Coral.g,Coral.b,.16f):new Color(0,0,0,0);
            Color text=style==Style.Primary?Ink:style==Style.Danger?Coral:style==Style.Ghost?Muted:Paper;
            var image=Rounded(parent,caption,x,y,w,h,fill,10);image.raycastTarget=true;
            var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;
            var colors=button.colors;colors.highlightedColor=new Color(1.18f,1.18f,1.18f);colors.pressedColor=new Color(.82f,.82f,.82f);colors.selectedColor=Color.white;
            colors.disabledColor=new Color(.6f,.6f,.6f,.45f);colors.fadeDuration=.08f;button.colors=colors;
            button.onClick.AddListener(()=>GameAudio.Instance?.Ui());button.onClick.AddListener(()=>click());
            Text(image.rectTransform,caption,0,0,w,h,18,text,TextAlignmentOptions.Center);
            return button;
        }
        void Clickable(GameObject target,Action click)
        {
            var graphic=target.GetComponent<Graphic>();if(graphic)graphic.raycastTarget=true;
            var button=target.AddComponent<Button>();button.transition=Selectable.Transition.None;
            button.onClick.AddListener(()=>{GameAudio.Instance?.Ui();click();});
        }
        // Main-menu items and settings tabs: highlight + accent bar when selected, hover selects.
        MenuEntry Entry(Transform parent,string caption,float x,float y,float w,float h,float size,Action click,Action hover)
        {
            var e=new MenuEntry();
            var rt=Node(parent,caption,x,y,w,h);
            e.highlight=rt.gameObject.AddComponent<Image>();e.highlight.sprite=fadeSprite;e.highlight.color=new Color(Cyan.r,Cyan.g,Cyan.b,0);
            e.bar=Image(rt,"Accent",0,(h-34)/2,4,34,Cyan);
            e.label=Text(rt,caption,22,0,w-60,h,size,Muted,TextAlignmentOptions.Left);
            e.chevron=Text(rt,"›",w-40,0,30,h,34,Cyan,TextAlignmentOptions.Left);
            var button=rt.gameObject.AddComponent<Button>();button.transition=Selectable.Transition.None;button.onClick.AddListener(()=>click());
            if(hover!=null)rt.gameObject.AddComponent<HoverRelay>().Entered=hover;
            return e;
        }
        void SetEntry(MenuEntry e,bool on)
        {
            e.highlight.color=new Color(Cyan.r,Cyan.g,Cyan.b,on?.2f:0);e.bar.enabled=on;e.chevron.enabled=on&&e.chevron.rectTransform.parent.parent==mainPage.transform;
            e.label.color=on?Paper:Muted;
        }
        TMP_InputField Input(Transform parent,float x,float y,float w,float h,string placeholder,string value,int limit)
        {
            var image=Rounded(parent,"Field",x,y,w,h,FieldColor,10);image.raycastTarget=true;
            var input=image.gameObject.AddComponent<TMP_InputField>();input.targetGraphic=image;
            var colors=input.colors;colors.highlightedColor=new Color(1.2f,1.2f,1.2f);colors.selectedColor=new Color(1.35f,1.35f,1.35f);input.colors=colors;
            var area=Node(image.rectTransform,"Text area",16,0,w-32,h);area.gameObject.AddComponent<RectMask2D>();
            var hint=Text(area,placeholder,0,0,w-32,h,16,Dim,TextAlignmentOptions.Left,false);
            var label=Text(area,"",0,0,w-32,h,18,Paper,TextAlignmentOptions.Left);label.textWrappingMode=TextWrappingModes.NoWrap;
            input.textViewport=area;input.textComponent=label;input.placeholder=hint;input.characterLimit=limit;input.text=value;
            input.caretColor=Cyan;input.customCaretColor=true;input.selectionColor=new Color(Cyan.r,Cyan.g,Cyan.b,.35f);
            return input;
        }
        void BackButton(Transform parent,Action click)
        {
            var rt=Node(parent,"Back",96,52,140,30);var hit=rt.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,0);
            float w=Keycap(rt,"Esc",0,3,false);Text(rt,Loc.T("common.back"),w+10,3,100,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            Clickable(rt.gameObject,click);
        }
        // Keycaps: dark rounded chip with the key name. rightAlign/centre place it by its right edge / centre.
        float Keycap(Transform parent,string key,float x,float y,bool rightAlign,bool centre=false)
        {
            var probe=Text(parent,key,0,0,200,22,13,Paper,TextAlignmentOptions.Center);
            float w=Mathf.Max(30,probe.GetPreferredValues(key).x+16);
            float left=rightAlign?x-w:centre?x-w/2:x;
            var cap=Card(parent,"Key "+key,left,y,w,24,Raised,5,true);
            probe.rectTransform.SetParent(cap,false);probe.rectTransform.anchoredPosition=Vector2.zero;probe.rectTransform.sizeDelta=new Vector2(w,24);
            return w;
        }
        // "Enter Select  Esc Back" hints, right-aligned at x.
        void KeyHints(Transform parent,float right,float y,params (string key,string label)[] hints){KeyHints(parent,right,y,true,hints);}
        void KeyHints(Transform parent,float x,float y,bool rightAlign,params (string key,string label)[] hints)
        {
            var parts=new List<(float width,Action<float> place)>();
            foreach(var (key,label) in hints)
            {
                var caption=Text(parent,Loc.T(label),0,0,300,24,14,Muted,TextAlignmentOptions.TopLeft,false);
                float textWidth=caption.GetPreferredValues(caption.text).x;
                string k=key;
                parts.Add((0,null));
                float capWidth=Mathf.Max(30,caption.GetPreferredValues(k).x+16);
                parts[parts.Count-1]=(capWidth+8+textWidth+18,left=>{Keycap(parent,k,left,y,false);caption.rectTransform.anchoredPosition=new Vector2(left+capWidth+8,-y-2);});
            }
            float total=0;foreach(var p in parts)total+=p.width;
            float cursor=rightAlign?x-total+18:x;
            foreach(var p in parts){p.place(cursor);cursor+=p.width;}
        }
        RectTransform SettingRow(Transform parent,float y,string title)
        {
            var row=Card(parent,"Row",40,y,1008,72,new Color(Raised.r,Raised.g,Raised.b,.55f),12,false);
            Text(row,title,24,22,500,28,19,Paper);return row;
        }
        TMP_Text Selector(Transform parent,float y,string title,Action previous,Action next)
        {
            var row=SettingRow(parent,y,title);
            var box=Card(row,"Selector",1008-24-380,12,380,48,FieldColor,10,true);
            MakeButton(box,"‹",4,4,44,40,Style.Ghost,previous);MakeButton(box,"›",380-48,4,44,40,Style.Ghost,next);
            return Text(box,"",52,0,276,48,18,Paper,TextAlignmentOptions.Center);
        }
        void SliderRow(Transform parent,float y,string title,float min,float max,float value,Action<float> changed)
        {
            var row=SettingRow(parent,y,title);
            var holder=Node(row,"Slider",1008-24-380,26,320,20);
            Rounded(holder,"Track",0,7,320,6,FieldColor,3);
            var fillArea=Node(holder,"Fill area",0,7,320,6);
            var fill=Rounded(fillArea,"Fill",0,0,0,6,Cyan,3);
            fill.rectTransform.anchorMin=new Vector2(0,0);fill.rectTransform.anchorMax=new Vector2(0,1);fill.rectTransform.sizeDelta=Vector2.zero;
            var handleArea=Node(holder,"Handle area",10,0,300,20);
            var handle=Circle(handleArea,"Handle",0,0,20,Paper);handle.raycastTarget=true;
            handle.rectTransform.anchorMin=new Vector2(0,0);handle.rectTransform.anchorMax=new Vector2(0,1);handle.rectTransform.pivot=new Vector2(.5f,.5f);handle.rectTransform.sizeDelta=new Vector2(20,0);
            var hit=holder.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,0);
            var slider=holder.gameObject.AddComponent<Slider>();
            slider.fillRect=fill.rectTransform;slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;slider.direction=Slider.Direction.LeftToRight;
            slider.minValue=min;slider.maxValue=max;slider.SetValueWithoutNotify(value);
            var readout=Text(row,"",1008-24-56,22,56,28,18,Muted,TextAlignmentOptions.TopRight);
            Action<float> show=v=>readout.text=max>1.01f?v.ToString("0.00")+"x":Mathf.RoundToInt(v*100)+"%";
            show(value);slider.onValueChanged.AddListener(v=>{changed(v);show(v);});
        }

        // ---------------------------------------------------------------- generated sprites
        static Sprite RoundedSprite()
        {
            const int size=64,radius=14;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float dx=Mathf.Max(0,Mathf.Max(radius-x-.5f,x+.5f-(size-radius))),dy=Mathf.Max(0,Mathf.Max(radius-y-.5f,y+.5f-(size-radius)));
                pixels[y*size+x]=new Color32(255,255,255,(byte)(Mathf.Clamp01(radius-Mathf.Sqrt(dx*dx+dy*dy)+.5f)*255));
            }
            tex.SetPixels32(pixels);tex.Apply();
            return Sprite.Create(tex,new UnityEngine.Rect(0,0,size,size),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(radius+2,radius+2,radius+2,radius+2));
        }
        static Sprite CircleSprite(bool ring,float thickness=3.5f)
        {
            const int size=128;const float r=63;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float d=Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(size/2f,size/2f));
                float a=Mathf.Clamp01(r-d+.5f);if(ring)a*=Mathf.Clamp01(d-(r-thickness)+.5f);
                pixels[y*size+x]=new Color32(255,255,255,(byte)(a*255));
            }
            tex.SetPixels32(pixels);tex.Apply();
            return Sprite.Create(tex,new UnityEngine.Rect(0,0,size,size),new Vector2(.5f,.5f),100);
        }
        // Left-to-right fade (opaque to clear), for the main-menu shade and the selected menu item.
        // Clear centre, soft edges: alpha rises from 55% of the way out to the corners.
        static Sprite VignetteSprite()
        {
            const int size=128;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size*2-1,v=(y+.5f)/size*2-1,r=Mathf.Sqrt(u*u+v*v)/1.414f;
                float a=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.4f,1f,r));
                pixels[y*size+x]=new Color32(255,255,255,(byte)(a*255));
            }
            tex.SetPixels32(pixels);tex.Apply();
            return Sprite.Create(tex,new UnityEngine.Rect(0,0,size,size),new Vector2(.5f,.5f),100);
        }
        // Thin radial streaks that only exist near the edges; the HUD spins it a little to make them flicker.
        static Sprite SpeedLineSprite()
        {
            const int size=256;var rng=new System.Random(7);
            var widths=new float[96];for(int i=0;i<widths.Length;i++)widths[i]=rng.NextDouble()<.55?(float)(.15+rng.NextDouble()*.35):0;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size*2-1,v=(y+.5f)/size*2-1,r=Mathf.Sqrt(u*u+v*v);
                float slot=(Mathf.Atan2(v,u)/(Mathf.PI*2)+.5f)*widths.Length;int i=(int)slot%widths.Length;
                float across=Mathf.Abs(slot-Mathf.Floor(slot)-.5f)*2;   // 0 at the streak centre
                float line=widths[i]>0?Mathf.Clamp01(1-across/widths[i]):0;
                float a=line*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1f,r));
                pixels[y*size+x]=new Color32(255,255,255,(byte)(a*255));
            }
            tex.SetPixels32(pixels);tex.Apply();
            return Sprite.Create(tex,new UnityEngine.Rect(0,0,size,size),new Vector2(.5f,.5f),100);
        }
        static Sprite FadeSprite()
        {
            const int size=128;
            var tex=new Texture2D(size,1,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var pixels=new Color32[size];
            for(int x=0;x<size;x++){float t=x/(size-1f);pixels[x]=new Color32(255,255,255,(byte)((1-t*t*(3-2*t))*255));}
            tex.SetPixels32(pixels);tex.Apply();
            return Sprite.Create(tex,new UnityEngine.Rect(0,0,size,1),new Vector2(.5f,.5f),100);
        }
    }
}
