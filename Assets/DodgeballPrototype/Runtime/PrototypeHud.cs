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
        sealed class LobbySlot{public RectTransform root;public Image card,mine,band,floor,crown,ready;public RawImage render;public TMP_Text number,name,badge,emptyLabel;public GameObject filled,empty;public int playerId;}
        sealed class ResultRow{public RectTransform root;public Image bar,avatar,mvp;public TMP_Text name,sub;public TMP_Text[] cells;}
        sealed class ShopCard{public RectTransform root;public Image swatch;public RawImage icon;public TMP_Text name,status;}
        TMP_Text[] lobbyPills,chatLines;TMP_Text chatNotice,startTitle,startSub,slotMenuMove,profileSub,teamButtonLabel,mapName,mapTheme,mapMystery;
        Button teamButton,mapPrevious,mapNext;Image mapRandomChip,mapPicture;RectTransform mapPlan;int planShown=-1,minimapShown=-1;
        ModelStand[] slotStands;ModelStand previewStand;float previewYaw;
        Button skinPrevious,skinNext;RawImage skinIcon;TMP_Text skinName;string skinSentFor;
        readonly LobbySlot[] slots=new LobbySlot[4];Button shuffleButton,balanceButton,startButton;TMP_InputField chatField;
        Image[] ballOptions,roundOptions,sizeOptions;Image autoTrack;RectTransform autoKnob;float autoReadySent;Image rankedTrack;RectTransform rankedKnob,slotMenu;GameObject slotMenuBlocker;int menuTarget,menuSlot;
        GameObject resultsPage,rewardLevelUp;TMP_Text resultTitle,resultSub,rewardRank,rewardRankDelta,rewardRankInfo,rewardRankDetail,rewardLevel,rewardXp,rewardXpInfo,rewardXpDetail,rewardCoins,rewardCoinsInfo,resultBack;
        Image rewardRankFill,rewardXpFill;readonly ResultRow[] resultRows=new ResultRow[4];int resultsDismissed=-1,resultsOpened=-1;bool profileFromLobby;
        GameObject profilePage;TMP_Text profileCoins,profileBigName,profileLevel,profileRank,profileRankInfo,profileModes,shopButtonLabel;
        Image profileAvatar,profileShield,profileRankFill;RawImage previewRender;readonly List<Image> ladderChips=new List<Image>();
        readonly TMP_Text[] profileStats=new TMP_Text[8],recentLabels=new TMP_Text[10];readonly Image[] recentCells=new Image[10],shopTabs=new Image[4];
        readonly ShopCard[] shopCards=new ShopCard[9];Button shopButton;int shopSlot,shopPick;
        // Fixed (north-up, your base at the bottom) minimap and the lock-on ring that holds while charging.
        RectTransform minimapRotor,minimapPlan;readonly List<Image> mapPlayers=new List<Image>(),mapBalls=new List<Image>();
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
        void Rebuild(){if(canvas)Destroy(canvas.gameObject);planShown=minimapShown=-1;mainEntries.Clear();tabs.Clear();ladderChips.Clear();mapPlayers.Clear();mapBalls.Clear();Build();}

        // The menu font (with the Korean fallback), also used by the name labels over the players.
        public static TMP_FontAsset Font{get{if(bold==null)CreateFonts();return bold;}}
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
            Text(p,"v"+Application.version,60,862,200,22,13,Dim,TextAlignmentOptions.TopLeft,false);
            Rounded(p,"Title accent",100,356,56,5,Coral,3);
            Text(p,Loc.T("title.subtitle"),100,378,700,32,22,Paper);
            Text(p,Loc.T("title.tagline"),100,412,700,28,17,Muted,TextAlignmentOptions.TopLeft,false);
            string[] keys={"menu.play","menu.profile","menu.settings","menu.quit"};
            for(int i=0;i<keys.Length;i++){int index=i;mainEntries.Add(Entry(p,Loc.T(keys[i]),84,488+i*72,400,66,30,()=>ActivateMain(index),()=>mainSelection=index));}
            // Player profile chip: click to rename.
            var chip=Card(p,"Profile",1264,48,240,64,new Color(PanelColor.r,PanelColor.g,PanelColor.b,.85f),32,true);
            Clickable(chip.gameObject,OpenRename);
            var avatar=Circle(chip,"Avatar",10,10,44,Cyan);
            profileInitial=Text(avatar.rectTransform,"",0,0,44,44,22,Ink,TextAlignmentOptions.Center);
            profileName=Text(chip,"",68,10,160,26,20,Paper);OneLine(profileName);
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
            MakeButton(rooms,UiIcons.Tag("refresh")+" "+Loc.T("find.rooms.refresh"),928-32-170,30,170,48,Style.Secondary,game.RefreshRooms);
            for(int i=0;i<rows.Length;i++)rows[i]=Row(rooms,118+i*94,i);
            emptyTitle=Text(rooms,Loc.T("find.rooms.empty"),0,250,928,34,22,Paper,TextAlignmentOptions.Center);
            emptyHint=Text(rooms,Loc.T("find.rooms.emptyHint"),0,290,928,24,15,Muted,TextAlignmentOptions.Center,false);
            Text(rooms,Loc.T("find.rooms.footer"),32,572,640,24,14,Dim,TextAlignmentOptions.TopLeft,false);
            previousPage=MakeButton(rooms,UiIcons.Tag("prev"),928-32-150,556,44,44,Style.Secondary,()=>roomPage--);
            roomPageLabel=Text(rooms,"",928-32-106,556,62,44,15,Muted,TextAlignmentOptions.Center);
            nextPage=MakeButton(rooms,UiIcons.Tag("next"),928-32-44,556,44,44,Style.Secondary,()=>roomPage++);
        }
        RoomRow Row(RectTransform parent,float y,int slot)
        {
            var r=new RoomRow();
            var card=Card(parent,"Room "+slot,32,y,864,84,new Color(Raised.r,Raised.g,Raised.b,.75f),12,false);r.root=card.gameObject;r.background=card.GetComponent<Image>();
            r.avatar=Circle(card,"Host",20,18,48,Coral);r.initial=Text(r.avatar.rectTransform,"",0,0,48,48,22,Ink,TextAlignmentOptions.Center);
            r.name=Text(card,"",84,14,480,30,21,Paper);r.name.richText=false;OneLine(r.name);
            r.players=Text(card,"",84,46,300,22,14,Muted,TextAlignmentOptions.TopLeft,false);
            r.pill=Rounded(card,"State",598,28,114,28,Cyan,14);r.pillLabel=Text(r.pill.rectTransform,"",0,0,114,28,13,Cyan,TextAlignmentOptions.Center);
            r.join=MakeButton(card,Loc.T("room.join"),728,18,120,48,Style.Primary,()=>game.JoinRoom(r.room,game.PlayerName));
            return r;
        }
        void JoinCode(){if(!game.Busy&&!game.Connected)game.JoinWithCode(codeField.text,game.PlayerName);}

        // Room lobby, laid out like the KartRider waiting room: a row of player slots, each showing the player's
        // own character (real model, bought colour and hat) on a team-coloured card with a READY stamp; the map
        // panel on the right (map picture, name, host picks the map and the rules); chat at the bottom left,
        // team / host buttons in the middle and the big start / ready button bottom right.
        void BuildLobbyPage()
        {
            lobbyPage=Group(menuStage,"3 Room Lobby");var p=lobbyPage.transform;
            Image(p,"Room backdrop",-400,-200,2400,1300,Hex("070C14")).raycastTarget=true;
            MakeButton(p,UiIcons.Tag("back")+" "+Loc.T("lobby.leave"),60,36,150,42,Style.Secondary,()=>game.Disconnect());
            lobbyTitle=Text(p,"",230,30,900,50,36,Paper);lobbyTitle.richText=false;
            lobbyPills=new TMP_Text[4];
            for(int i=0;i<4;i++)
            {
                var pill=Rounded(p,"Pill",0,80,10,28,i==0?new Color(Cyan.r,Cyan.g,Cyan.b,.16f):Raised,14);
                lobbyPills[i]=Text(pill.rectTransform,"",0,0,10,28,14,i==0?Cyan:Paper,TextAlignmentOptions.Center);
            }
            // Room code
            var invite=Card(p,"Invite",1280,28,260,84,PanelTone(),14,true);
            lobbyCodeDesc=Text(invite,Loc.T("lobby.code"),20,12,160,20,13,Muted,TextAlignmentOptions.TopLeft,false);
            lobbyCode=Text(invite,"",20,32,180,44,30,Cyan);lobbyCode.textWrappingMode=TextWrappingModes.NoWrap;
            copyLabel=MakeButton(invite,Loc.T("lobby.copy"),178,20,64,44,Style.Secondary,()=>
            {if(game.RoomCode.Length>0){GUIUtility.systemCopyBuffer=game.RoomCode;copiedTime=Time.unscaledTime;}}).GetComponentInChildren<TMP_Text>();
            copyLabel.fontSize=15;
            for(int i=0;i<4;i++)slots[i]=SlotView(p,60+i*262,128,i);
            BuildMapPanel(p);
            // Chat
            var chat=Card(p,"Chat",60,624,700,236,PanelTone(),16,true);
            Text(chat,Loc.T("lobby.chat"),22,14,300,24,16,Paper);
            chatNotice=Text(chat,"",200,16,476,22,13,Gold,TextAlignmentOptions.TopRight,false);chatNotice.richText=false;
            chatLines=new TMP_Text[4];
            for(int i=0;i<chatLines.Length;i++){chatLines[i]=Text(chat,"",22,46+i*30,656,26,16,Paper,TextAlignmentOptions.TopLeft,false);OneLine(chatLines[i]);}
            chatField=Input(chat,22,176,656,44,Loc.T("lobby.chatPlaceholder"),"",60);
            chatField.onSubmit.AddListener(text=>{if(!string.IsNullOrWhiteSpace(text))game.Lobby("chat",0,0,text);chatField.text="";chatField.ActivateInputField();});
            // Middle: change team (everyone), shuffle / balance (host), style.
            teamButton=MakeButton(p,"",780,624,320,72,Style.Secondary,()=>{var me=game.LocalPlayer;if(me!=null)game.Lobby("team",0,me.team==1?2:1);});
            teamButtonLabel=teamButton.GetComponentInChildren<TMP_Text>();teamButtonLabel.fontSize=20;
            shuffleButton=MakeButton(p,Loc.T("lobby.shuffle"),780,708,154,70,Style.Secondary,()=>game.Lobby("shuffle"));
            balanceButton=MakeButton(p,Loc.T("lobby.balance"),946,708,154,70,Style.Secondary,()=>game.Lobby("balance"));
            foreach(var b in new[]{shuffleButton,balanceButton})b.GetComponentInChildren<TMP_Text>().fontSize=15;
            MakeButton(p,Loc.T("lobby.style"),780,790,320,70,Style.Secondary,()=>{profileFromLobby=true;shopPick=Progress.Equipped(shopSlot);}).GetComponentInChildren<TMP_Text>().fontSize=17;
            // Start (host) or ready (everyone else)
            // Auto ready (saved on this PC): readies you whenever you are in a room lobby and not ready.
            var auto=Card(p,"Auto ready",1120,624,420,44,PanelTone(),12,false);
            Text(auto,Loc.T("lobby.autoReady"),18,10,250,24,16,Paper,TextAlignmentOptions.TopLeft,false);
            autoTrack=Rounded(auto,"Toggle",346,8,56,28,Cyan,14);autoTrack.raycastTarget=true;
            autoKnob=Circle(autoTrack.rectTransform,"Knob",30,4,20,Ink).rectTransform;
            Clickable(autoTrack.gameObject,()=>{AutoReady=!AutoReady;autoReadySent=0;});
            startButton=MakeButton(p,"",1120,680,420,180,Style.Primary,()=>
            {
                var me=game.LocalPlayer;if(me==null)return;
                if(game.IsHost)game.Lobby("start");
                else{if(me.ready)AutoReady=false;game.Lobby("ready",0,me.ready?0:1);}
            });
            startTitle=startButton.GetComponentInChildren<TMP_Text>();startTitle.fontSize=46;
            startTitle.rectTransform.anchoredPosition=new Vector2(0,-48);startTitle.rectTransform.sizeDelta=new Vector2(420,70);
            startSub=Text(startButton.transform,"",20,116,380,50,15,Ink,TextAlignmentOptions.Top,false);
            // Slot menu (host clicks another player's slot)
            slotMenuBlocker=Image(p,"Menu blocker",-400,-200,2400,1300,new Color(0,0,0,0)).gameObject;
            Clickable(slotMenuBlocker,()=>menuTarget=0);
            var menu=Card(p,"Slot menu",0,0,230,150,new Color(Raised.r,Raised.g,Raised.b,.99f),12,true);slotMenu=menu;
            slotMenuMove=MakeButton(menu,"",8,8,214,42,Style.Ghost,()=>{var o=Find(menuTarget);if(o!=null)game.Lobby("move",o.id,o.team==1?2:1);menuTarget=0;}).GetComponentInChildren<TMP_Text>();
            MakeButton(menu,Loc.T("lobby.giveHost"),8,54,214,42,Style.Ghost,()=>{game.Lobby("host",menuTarget);menuTarget=0;}).GetComponentInChildren<TMP_Text>().color=Paper;
            MakeButton(menu,UiIcons.Tag("close")+" "+Loc.T("lobby.kick"),8,100,214,42,Style.Ghost,()=>{game.Lobby("kick",menuTarget);menuTarget=0;}).GetComponentInChildren<TMP_Text>().color=Coral;
            slotMenuMove.color=Paper;
        }
        // Map panel: picture of the map (its plan on the theme colour), name and theme, host arrows and a random
        // choice; under it the room rules.
        void BuildMapPanel(Transform p)
        {
            var panel=Card(p,"Map",1120,128,420,476,PanelTone(),16,true);
            Text(panel,Loc.T("lobby.map"),22,16,200,24,16,Paper);
            mapRandomChip=Option(panel,UiIcons.Tag("dice")+" "+Loc.T("map.random"),300,12,100,()=>game.Lobby("map",0,-1));
            var frame=Rounded(panel,"Map picture",22,52,376,170,Raised,12);frame.gameObject.AddComponent<RectMask2D>();
            mapPicture=frame;
            mapPlan=Node(frame.rectTransform,"Plan",0,0,376,170);
            mapMystery=Text(frame.rectTransform,"?",0,0,376,170,96,new Color(1,1,1,.85f),TextAlignmentOptions.Center);
            mapPrevious=MakeButton(panel,UiIcons.Tag("prev"),22,232,44,52,Style.Secondary,()=>StepMap(-1));
            mapNext=MakeButton(panel,UiIcons.Tag("next"),354,232,44,52,Style.Secondary,()=>StepMap(1));
            foreach(var b in new[]{mapPrevious,mapNext})b.GetComponentInChildren<TMP_Text>().fontSize=26;
            mapName=Text(panel,"",72,230,276,34,24,Paper,TextAlignmentOptions.Top);
            mapTheme=Text(panel,"",72,262,276,22,14,Muted,TextAlignmentOptions.Top,false);
            Rounded(panel,"Divider",22,296,376,1,new Color(1,1,1,.07f),0);
            // Ball model: the host picks one of the balls they bought; everyone plays with it.
            Text(panel,Loc.T("lobby.ballModel"),22,316,110,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            skinPrevious=MakeButton(panel,UiIcons.Tag("prev"),118,308,34,36,Style.Secondary,()=>StepSkin(-1));
            skinIcon=Node(panel,"Ball model",158,302,48,48).gameObject.AddComponent<RawImage>();skinIcon.raycastTarget=false;
            skinName=Text(panel,"",210,314,144,26,16,Paper,TextAlignmentOptions.TopLeft);
            skinNext=MakeButton(panel,UiIcons.Tag("next"),364,308,34,36,Style.Secondary,()=>StepSkin(1));
            Text(panel,Loc.T("lobby.balls"),22,364,110,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            Text(panel,Loc.T("lobby.rounds"),22,406,110,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            ballOptions=new Image[2];roundOptions=new Image[3];
            for(int i=0;i<2;i++){int v=i+1;ballOptions[i]=Option(panel,Loc.F("lobby.ballCount",v),118+i*78,358,72,()=>game.Lobby("balls",0,v));}
            string[] rounds={"lobby.rounds1","lobby.rounds2","lobby.rounds3"};
            for(int i=0;i<3;i++){int v=i+1;roundOptions[i]=Option(panel,Loc.T(rounds[i]),118+i*96,400,90,()=>game.Lobby("rounds",0,v));}
            Text(panel,Loc.T("lobby.ranked"),22,446,110,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            rankedTrack=Rounded(panel,"Ranked",118,442,56,28,Cyan,14);rankedTrack.raycastTarget=true;
            rankedKnob=Circle(rankedTrack.rectTransform,"Knob",30,4,20,Ink).rectTransform;
            Clickable(rankedTrack.gameObject,()=>{if(game.World!=null)game.Lobby("ranked",0,game.World.ranked?0:1);});
            // Room size 2-4 (never below the players already here).
            Text(panel,Loc.T("lobby.size"),196,446,60,24,15,Muted,TextAlignmentOptions.TopLeft,false);
            sizeOptions=new Image[3];
            for(int i=0;i<3;i++){int v=i+2;sizeOptions[i]=Option(panel,v.ToString(),254+i*48,442,44,()=>game.Lobby("capacity",0,v));}
        }
        static bool AutoReady{get{return PlayerPrefs.GetInt("P90.AutoReady",0)==1;}set{PlayerPrefs.SetInt("P90.AutoReady",value?1:0);PlayerPrefs.Save();}}
        void StepSkin(int step)
        {
            var w=game.World;if(w==null)return;
            var owned=new List<int>(Progress.Owned(3));owned.Sort();if(owned.Count==0)return;
            int at=owned.IndexOf(w.ballSkin);if(at<0)at=step>0?-1:0;
            game.Lobby("skin",0,owned[((at+step)%owned.Count+owned.Count)%owned.Count]);
        }
        void StepMap(int step)
        {
            var w=game.World;if(w==null)return;int n=ArenaMap.Layouts.Length;
            int current=w.mapChoice<0?w.map:w.mapChoice;game.Lobby("map",0,((current+step)%n+n)%n);
        }
        // The map's plan drawn on its theme colour (also used by the results screen): long side across.
        void DrawPlan(RectTransform parent,int map,float w,float h)
        {
            for(int i=parent.childCount-1;i>=0;i--)Destroy(parent.GetChild(i).gameObject);
            int keep=ArenaMap.Current;ArenaMap.Use(map);
            bool night=map==1;
            Image(parent,"Ground",0,0,w,h,night?Hex("171327"):Hex("1D3A44"));
            if(night)for(int i=0;i<3;i++)Image(parent,"Neon",0,h-6-i*4,w,2,new Color(1,.25f,.64f,.25f-i*.07f));
            float scale=Mathf.Min(w/(2*ArenaMap.HalfZ),h/(2*ArenaMap.HalfX))*.92f;
            Vector2 Point(float x,float z){return new Vector2(z*scale,-x*scale);}
            var plan=Centered(parent,"Court",0,0,2*ArenaMap.HalfZ*scale,2*ArenaMap.HalfX*scale,night?Hex("221C38"):Hex("2B5560"),null).rectTransform;
            plan.anchorMin=plan.anchorMax=new Vector2(.5f,.5f);
            Centered(plan,"West base",-ArenaMap.HalfZ*scale+5*scale,0,10*scale,2*ArenaMap.HalfX*scale,new Color(Cyan.r,Cyan.g,Cyan.b,.35f),null);
            Centered(plan,"East base",ArenaMap.HalfZ*scale-5*scale,0,10*scale,2*ArenaMap.HalfX*scale,new Color(Coral.r,Coral.g,Coral.b,.35f),null);
            Color block=night?new Color(.75f,.6f,1):new Color(.93f,.88f,.75f);
            foreach(var box in ArenaMap.Boxes)
            {
                if(box.name.Contains("boundary"))continue;
                var c=Point(box.center.x,box.center.z);float alpha=box.size.y>=2.4f?.95f:box.size.y>=1.3f?.7f:.45f;
                Centered(plan,"Block",c.x,c.y,Mathf.Max(2,box.size.z*scale),Mathf.Max(2,box.size.x*scale),new Color(block.r,block.g,block.b,alpha),null);
            }
            foreach(var ramp in ArenaMap.Ramps)
            {
                var c=Point(ramp.x,(ramp.startZ+ramp.endZ)/2);
                Centered(plan,"Ramp",c.x,c.y,Mathf.Abs(ramp.endZ-ramp.startZ)*scale,ramp.width*scale,new Color(block.r,block.g,block.b,.3f),null);
            }
            ArenaMap.Use(keep);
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
            s.root=Card(parent,"Slot "+index,x,y,246,476,Raised,16,false);s.card=s.root.GetComponent<Image>();
            Clickable(s.root.gameObject,()=>OnSlot(index));
            // Own slot: an outline drawn behind the card (a sibling placed before it).
            s.mine=Rounded(parent,"Mine",x-3,y-3,252,482,Paper,19);s.mine.transform.SetSiblingIndex(s.root.GetSiblingIndex());
            s.filled=Group(s.root,"Filled");var f=s.filled.transform;
            s.band=Rounded(f,"Team band",0,0,246,8,Cyan,4);
            s.floor=Image(f,"Floor glow",23,300,200,60,Cyan);s.floor.sprite=circleSprite;
            s.number=Text(f,"",16,16,60,30,22,new Color(1,1,1,.35f));
            s.crown=Rounded(f,"Host",158,18,72,26,Gold,13);Text(s.crown.rectTransform,Loc.T("lobby.hostPill"),0,0,72,26,13,Ink,TextAlignmentOptions.Center);
            var render=Node(f,"Character",3,40,240,330).gameObject.AddComponent<RawImage>();render.raycastTarget=false;s.render=render;
            s.ready=Rounded(f,"Ready",33,300,180,52,new Color(Green.r,Green.g,Green.b,.92f),10);
            s.ready.rectTransform.localRotation=Quaternion.Euler(0,0,8);
            Text(s.ready.rectTransform,"READY",0,0,180,52,32,Ink,TextAlignmentOptions.Center).fontStyle=FontStyles.Italic;
            var info=Rounded(f,"Info",0,384,246,92,new Color(0,0,0,.28f),14);
            s.name=Text(info.rectTransform,"",12,12,222,32,24,Paper,TextAlignmentOptions.Top);s.name.richText=false;OneLine(s.name);
            s.badge=Text(info.rectTransform,"",12,52,222,24,15,Paper,TextAlignmentOptions.Top);
            s.empty=Group(s.root,"Empty");var e=s.empty.transform;
            Image(e,"Ring",73,150,100,100,new Color(1,1,1,.14f)).sprite=ringSprite;
            s.emptyLabel=Text(e,Loc.T("lobby.empty"),0,270,246,34,20,Dim,TextAlignmentOptions.Top);
            return s;
        }
        void OnSlot(int index)
        {
            var s=slots[index];var me=game.LocalPlayer;if(me==null||s.playerId==0)return;
            if(game.IsHost&&s.playerId!=me.id){menuTarget=menuTarget==s.playerId?0:s.playerId;menuSlot=index;}
        }
        void HideStands(bool lobby,bool profile)
        {
            if(!lobby&&slotStands!=null)foreach(var stand in slotStands)stand.Visible=false;
            if(!profile&&previewStand!=null)previewStand.Visible=false;
        }
        void UpdateLobby()
        {
            var w=game.World;var me=game.LocalPlayer;if(w==null||me==null)return;
            var host=Find(w.hostId);
            lobbyTitle.text=Loc.F("room.name",host!=null?host.name:game.PlayerName);
            int a=0,b=0;foreach(var x in w.players){if(x.team==1)a++;else b++;}
            string[] pills={Loc.F("lobby.mode",a,b),MapLabel(w),Loc.T("lobby.rounds"+w.roundsToWin),Loc.F("lobby.count",w.players.Length,w.capacity)};
            float px=230;
            for(int i=0;i<4;i++)
            {
                var label=lobbyPills[i];label.text=pills[i];float width=label.GetPreferredValues(pills[i]).x+28;
                var pill=(RectTransform)label.transform.parent;pill.anchoredPosition=new Vector2(px,-80);pill.sizeDelta=new Vector2(width,28);
                label.rectTransform.sizeDelta=new Vector2(width,28);px+=width+10;
            }
            bool code=game.RoomCode.Length>0;
            lobbyCode.text=code?game.RoomCode:Loc.T("lobby.codePending");lobbyCode.fontSize=code?30:16;lobbyCode.color=code?Cyan:Muted;
            lobbyCodeDesc.text=Loc.T(game.CodeLanOnly?"lobby.codeLanShort":"lobby.code");lobbyCodeDesc.color=game.CodeLanOnly?Gold:Muted;
            copyLabel.text=Loc.T(Time.unscaledTime-copiedTime<1.5f?"lobby.copied":"lobby.copy");
            // Slots in join order: team-coloured card, the player's own character, READY stamp.
            if(slotStands==null){slotStands=new ModelStand[slots.Length];for(int i=0;i<slots.Length;i++){slotStands[i]=new ModelStand(480,660,false);slots[i].render.texture=slotStands[i].Texture;}}
            var order=new List<PlayerState>(w.players);order.Sort((l,r)=>l.id.CompareTo(r.id));
            for(int i=0;i<slots.Length;i++)
            {
                var s=slots[i];var x=i<order.Count?order[i]:null;s.playerId=x==null?0:x.id;
                s.filled.SetActive(x!=null);s.empty.SetActive(x==null);slotStands[i].Visible=x!=null;
                // Slots past the room size are closed.
                if(x==null){bool closed=i>=w.capacity;s.card.color=Hex(closed?"06090F":"0A111B");s.emptyLabel.text=Loc.T(closed?"lobby.closed":"lobby.empty");s.mine.gameObject.SetActive(false);continue;}
                Color c=x.team==2?Coral:Cyan;bool mine=x.id==me.id,isHost=x.id==w.hostId;
                s.card.color=Color.Lerp(Hex("0D1622"),c,.2f);s.band.color=c;s.floor.color=new Color(c.r,c.g,c.b,.28f);
                s.mine.gameObject.SetActive(mine);s.mine.color=new Color(c.r,c.g,c.b,.9f);
                s.number.text=(i+1).ToString();
                s.name.text=x.name;s.crown.gameObject.SetActive(isHost);
                s.badge.text="Lv."+x.level+"  ·  "+Progress.RankName(x.rankPoints);s.badge.color=Progress.RankColor(x.rankPoints);
                s.ready.gameObject.SetActive(x.ready&&!isHost);
                slotStands[i].Present(x.team,x.color,x.hat,Mathf.Sin(Time.unscaledTime*.7f+i)*18,Time.unscaledDeltaTime);
            }
            bool room=(me.team==1?b:a)<GameSimulation.TeamSize;
            teamButtonLabel.text=UiIcons.Tag("swap")+" "+Loc.T(me.team==1?"lobby.toB":"lobby.toA");teamButton.interactable=room;
            teamButton.GetComponent<Image>().color=Color.Lerp(Raised,me.team==1?Coral:Cyan,.35f);
            shuffleButton.gameObject.SetActive(game.IsHost);balanceButton.gameObject.SetActive(game.IsHost);
            // Map panel
            if(planShown!=w.map){planShown=w.map;DrawPlan(mapPlan,w.map,376,170);}
            // A new host starts the room with the ball they have equipped.
            string skinKey=game.RoomCode+"/"+w.hostId;
            if(game.IsHost&&skinSentFor!=skinKey){skinSentFor=skinKey;if(Progress.Data.ball!=w.ballSkin)game.Lobby("skin",0,Progress.Data.ball);}
            skinIcon.texture=ModelIcons.Ball(w.ballSkin);skinName.text=Cosmetics.Name(3,Mathf.Clamp(w.ballSkin,0,Cosmetics.Balls.Length-1));
            skinPrevious.gameObject.SetActive(game.IsHost&&Progress.Owned(3).Count>1);skinNext.gameObject.SetActive(game.IsHost&&Progress.Owned(3).Count>1);
            bool random=w.mapChoice<0;
            mapMystery.gameObject.SetActive(random);mapPlan.gameObject.SetActive(!random);
            mapPicture.color=random?Hex("2A2F45"):Raised;
            mapName.text=random?Loc.T("map.random"):Loc.T("map."+w.map);
            mapTheme.text=random?Loc.T("map.randomSub"):Loc.T("map.theme."+w.map);
            mapPrevious.interactable=mapNext.interactable=game.IsHost;
            SetOption(mapRandomChip,random,game.IsHost);
            for(int i=0;i<2;i++)SetOption(ballOptions[i],w.ballCount==i+1,game.IsHost);
            for(int i=0;i<3;i++)SetOption(roundOptions[i],w.roundsToWin==i+1,game.IsHost);
            rankedTrack.color=w.ranked?Cyan:Raised;rankedKnob.anchoredPosition=new Vector2(w.ranked?32:4,-4);rankedKnob.GetComponent<Image>().color=w.ranked?Ink:Muted;
            rankedTrack.raycastTarget=game.IsHost;
            for(int i=0;i<3;i++)SetOption(sizeOptions[i],w.capacity==i+2,game.IsHost&&i+2>=w.players.Length);
            // Auto ready: the host never needs it (the host starts the match).
            bool auto=AutoReady;autoTrack.color=auto?Cyan:Raised;autoKnob.anchoredPosition=new Vector2(auto?32:4,-4);autoKnob.GetComponent<Image>().color=auto?Ink:Muted;
            if(auto&&!game.IsHost&&!me.ready&&Time.unscaledTime-autoReadySent>.5f){autoReadySent=Time.unscaledTime;game.Lobby("ready",0,1);}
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
                startSub.text=!teamsOk?Loc.T("lobby.needTeams"):waiting.Count>0?Loc.F("lobby.waitingFor",string.Join(", ",waiting),w.players.Length):"";
                startButton.interactable=canStart;
            }
            else
            {
                startTitle.text=Loc.T(me.ready?"lobby.unready":"lobby.readyUp");
                startSub.text=me.ready?Loc.F("lobby.waitHost",host!=null?host.name:""):"";startButton.interactable=true;
            }
            startButton.GetComponent<Image>().color=game.IsHost||!me.ready?Cyan:Green;
            startTitle.color=startSub.color=Ink;
            // Host slot menu, over the clicked slot.
            var target=Find(menuTarget);
            if(target==null||!game.IsHost)menuTarget=0;
            slotMenu.gameObject.SetActive(menuTarget!=0);slotMenuBlocker.SetActive(menuTarget!=0);
            if(menuTarget!=0)
            {
                slotMenu.anchoredPosition=new Vector2(60+menuSlot*262+8,-(128+220));slotMenu.SetAsLastSibling();
                slotMenuMove.text=UiIcons.Tag("swap")+" "+Loc.T(target.team==1?"lobby.sendB":"lobby.sendA");
            }
        }
        // LAN rooms are advertised as "<host> ROOM"; the list already says "<host>'s room".
        static string RoomHost(string name){return name!=null&&name.EndsWith(" ROOM")?name.Substring(0,name.Length-5):name??"";}
        static string MapLabel(WorldState w){return w.mapChoice<0?Loc.T("map.random"):Loc.T("map."+w.map);}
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
                row.name=Text(row.root,"",80,12,200,30,22,Paper);row.name.richText=false;OneLine(row.name);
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
            IconImage(coins,"coin",22,26,36);
            rewardCoins=Text(coins,"",74,14,400,34,26,Gold);rewardCoinsInfo=Text(coins,"",74,50,400,22,13,Paper,TextAlignmentOptions.TopLeft,false);
            resultBack=MakeButton(reward,"",30,512,250,60,Style.Primary,()=>resultsDismissed=game.LastRewardMatch).GetComponentInChildren<TMP_Text>();
            MakeButton(reward,Loc.T("results.shop"),296,512,224,60,Style.Secondary,()=>{resultsDismissed=game.LastRewardMatch;if(!game.Connected)page=Page.Profile;else profileFromLobby=true;});
            Text(p,Loc.T("results.footer"),60,846,1400,22,13,Dim,TextAlignmentOptions.TopLeft,false);
            resultsPage.SetActive(false);
        }
        // The results stay up for the whole match-over countdown (closing them early used to uncover the pause window);
        // "back to room" pressed during it only keeps them from reopening in the room.
        bool ResultsVisible {get{return game.LastReward!=null&&game.World!=null&&(game.World.phase=="matchOver"||(game.World.phase=="waiting"&&game.LastRewardMatch!=resultsDismissed));}}
        void UpdateResults()
        {
            var w=game.World;var me=game.LocalPlayer;var r=game.LastReward;if(w==null||me==null||r==null)return;
            Color mine=me.team==2?Coral:Cyan;
            resultTitle.text=Loc.T(r.win?"results.win":"results.lose");resultTitle.color=r.win?mine:Muted;
            int myWins=me.team==1?w.winsA:w.winsB,theirWins=me.team==1?w.winsB:w.winsA;
            resultSub.text=Loc.T(me.team==1?"team.a":"team.b")+"  "+myWins+" : "+theirWins+"  "+Loc.T(me.team==1?"team.b":"team.a")+"  ·  "+Loc.T("map."+w.map)+"  ·  "+Loc.T(r.ranked?"results.ranked":"results.casual");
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
            resultBack.text=w.phase=="matchOver"?(resultsDismissed==game.LastRewardMatch?Loc.T("results.returning")+" ":Loc.T("results.back")+" ")+"("+Mathf.CeilToInt(Mathf.Max(0,w.phaseLeft))+")":Loc.T("results.back");
        }
        static int Score(PlayerState p){return (p.hitCount*3+p.koCount*4+p.catchSuccessCount*3+p.passCount*2+p.punchHitCount)*40;}

        // ---------------------------------------------------------------- profile and shop (Figma "Profile & Customize")
        void BuildProfilePage()
        {
            profilePage=Group(menuStage,"7 Profile");var p=profilePage.transform;
            Image(p,"Dim",0,0,1600,900,new Color(Backdrop.r,Backdrop.g,Backdrop.b,.9f)).raycastTarget=true;
            MakeButton(p,UiIcons.Tag("back")+" "+Loc.T("common.back"),60,44,120,42,Style.Secondary,()=>{if(profileFromLobby)profileFromLobby=false;else page=Page.Main;});
            Text(p,Loc.T("profile.title"),180,36,800,50,36,Paper);
            var coinChip=Rounded(p,"Coins",1420,40,120,48,Raised,24);IconImage(coinChip.rectTransform,"coin",12,10,28);
            profileCoins=Text(coinChip.rectTransform,"",44,10,70,28,20,Gold);
            // Left: player, rank, record
            var info=Card(p,"Info",60,120,440,730,PanelTone(),16,true);
            profileAvatar=Circle(info,"Avatar",26,26,72,Cyan);
            profileBigName=Text(info,"",116,34,220,36,28,Paper);profileBigName.richText=false;
            OneLine(profileBigName);
            MakeButton(info,Loc.T("rename.edit"),340,36,76,32,Style.Secondary,OpenRename).GetComponentInChildren<TMP_Text>().fontSize=14;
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
            // Middle: preview
            var preview=Card(p,"Preview",530,120,440,730,PanelTone(),16,true);
            Text(preview,Loc.T("profile.preview"),26,22,300,22,15,Paper);
            Image(preview,"Glow",70,170,300,300,new Color(Purple.r,Purple.g,Purple.b,.12f)).sprite=circleSprite;
            previewRender=Node(preview,"Character",20,60,400,550).gameObject.AddComponent<RawImage>();
            previewRender.gameObject.AddComponent<DragRelay>().Dragged=dx=>previewYaw-=dx*.45f;
            // Right: shop
            var shop=Card(p,"Shop",1000,120,540,730,PanelTone(),16,true);
            for(int i=0;i<4;i++){int slot=i;shopTabs[i]=Option(shop,Loc.T("cos.tab."+i),24+i*124,24,116,()=>{shopSlot=slot;shopPick=Progress.Equipped(slot);});}
            for(int i=0;i<9;i++)
            {
                int index=i;var card=Card(shop,"Item",24+(i%3)*166,78+(i/3)*166,156,156,Raised,12,false);
                Clickable(card.gameObject,()=>shopPick=index);
                var item=new ShopCard{root=card,swatch=Circle(card,"Swatch",54,20,48,Paper)};
                item.icon=Node(card,"Icon",33,2,90,78).gameObject.AddComponent<RawImage>();item.icon.raycastTarget=false;
                item.name=Text(card,"",6,80,144,24,16,Paper,TextAlignmentOptions.Top);
                item.status=Text(card,"",6,108,144,20,13,Muted,TextAlignmentOptions.Top,false);
                shopCards[i]=item;
            }
            shopButton=MakeButton(shop,"",24,590,492,62,Style.Primary,()=>
            {
                if(Progress.BuyOrEquip(shopSlot,shopPick)){GameAudio.Instance?.Ui();game.SendProfile();}
            });
            shopButtonLabel=shopButton.GetComponentInChildren<TMP_Text>();shopButtonLabel.fontSize=20;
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
            int color=shopSlot==0?shopPick:d.color,hat=shopSlot==1?shopPick:d.hat,trail=shopSlot==2?shopPick:d.trail,ball=shopSlot==3?shopPick:d.ball;
            Color body=Cosmetics.Body(color,new Color(.86f,.84f,.78f));profileAvatar.color=body;
            if(previewStand==null){previewStand=new ModelStand(800,1100,true);previewRender.texture=previewStand.Texture;}
            previewStand.Visible=true;
            var show=shopSlot==2?ModelStand.Show.Trail:shopSlot==3?ModelStand.Show.Ball:ModelStand.Show.Character;
            previewStand.Present(game.LocalPlayer!=null?game.LocalPlayer.team:1,color,hat,trail,ball,show,previewYaw,Time.unscaledDeltaTime);
            // Shop grid
            var items=Cosmetics.Slot(shopSlot);var owned=Progress.Owned(shopSlot);int equipped=Progress.Equipped(shopSlot);
            shopPick=Mathf.Clamp(shopPick,0,items.Length-1);
            for(int i=0;i<4;i++)SetOption(shopTabs[i],i==shopSlot,true);
            for(int i=0;i<shopCards.Length;i++)
            {
                var card=shopCards[i];bool on=i<items.Length;card.root.gameObject.SetActive(on);if(!on)continue;
                var item=items[i];bool have=owned.Contains(i),open=Progress.Unlocked(item);
                // Colours show a swatch; hats, trails and balls show the real model, drawn once.
                Texture icon=shopSlot==1?ModelIcons.Hat(i):shopSlot==2?ModelIcons.Trail(i):shopSlot==3?ModelIcons.Ball(i):null;
                card.icon.texture=icon;card.icon.gameObject.SetActive(icon!=null);
                card.swatch.gameObject.SetActive(icon==null);
                card.swatch.sprite=shopSlot==0?circleSprite:ringSprite;
                card.swatch.color=shopSlot==0?item.swatch:new Color(1,1,1,.25f);
                card.icon.color=have||open?Color.white:new Color(.35f,.38f,.45f,.8f);
                if(!have&&!open&&shopSlot==0)card.swatch.color=new Color(.25f,.3f,.36f);
                card.name.text=Cosmetics.Name(shopSlot,i);card.name.color=have||open?Paper:Muted;
                card.status.text=i==equipped?Loc.T("shop.equipped"):have?Loc.T("shop.owned"):!open?LockText(item):UiIcons.Tag("coin",false)+" "+item.price.ToString("#,0");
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
        void OpenRename(){renameOpen=true;renameField.text=game.PlayerName;renameField.ActivateInputField();}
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
            foreach(var n in new[]{myName,rivalName}){n.enableAutoSizing=true;n.fontSizeMin=12;n.fontSizeMax=20;OneLine(n);}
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
            minimapPlan=Centered(minimapRotor,"Plan",0,0,MapW,MapH,new Color(0,0,0,0),null).rectTransform;
            DrawMinimapPlan();
            for(int i=0;i<2;i++){var b=Centered(minimapRotor,"Ball",0,0,7,7,Gold,null);b.rectTransform.localRotation=Quaternion.Euler(0,0,45);mapBalls.Add(b);}
            for(int i=0;i<GameSimulation.MaxPlayers;i++)
            {
                var dot=Centered(minimapRotor,"Player",0,0,9,9,Cyan,circleSprite);
                Centered(dot.rectTransform,"Facing",0,7,2,6,Paper,null);mapPlayers.Add(dot);
            }
        }
        void DrawMinimapPlan()
        {
            for(int i=minimapPlan.childCount-1;i>=0;i--)Destroy(minimapPlan.GetChild(i).gameObject);
            minimapShown=ArenaMap.Current;
            foreach(var box in ArenaMap.Boxes)
            {
                if(box.name.Contains("boundary"))continue;
                Vector2 c=MapPoint(box.center.x,box.center.z);
                float alpha=box.size.y>=2.4f?.6f:box.size.y>=1.3f?.38f:.22f;
                Centered(minimapPlan,"Box",c.x,c.y,Mathf.Max(2,box.size.x/(2*ArenaMap.HalfX)*MapW),Mathf.Max(2,box.size.z/(2*ArenaMap.HalfZ)*MapH),new Color(Paper.r,Paper.g,Paper.b,alpha),null);
            }
            foreach(var ramp in ArenaMap.Ramps)
            {
                Vector2 c=MapPoint(ramp.x,(ramp.startZ+ramp.endZ)/2);
                Centered(minimapPlan,"Ramp",c.x,c.y,ramp.width/(2*ArenaMap.HalfX)*MapW,Mathf.Abs(ramp.endZ-ramp.startZ)/(2*ArenaMap.HalfZ)*MapH,new Color(Paper.r,Paper.g,Paper.b,.14f),null);
            }
        }
        static Vector2 MapPoint(float x,float z){return new Vector2(x/(2*ArenaMap.HalfX)*MapW,z/(2*ArenaMap.HalfZ)*MapH);}
        void UpdateMinimap(WorldState w,PlayerState me)
        {
            if(minimapShown!=ArenaMap.Current)DrawMinimapPlan();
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
            ModelIcons.Tick();
            if(game.MenuOpen)UpdateMenu();else HideStands(false,false);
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
            HideStands(lobbyPage.activeSelf,profilePage.activeSelf);
            // Opened from the main menu chip or the profile page (also when it is opened from a room lobby).
            renamePopup.SetActive(renameOpen&&(page==Page.Main||profilePage.activeSelf));
            if(renameOpen)renamePopup.transform.SetAsLastSibling();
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
                bool open=r.room.Players<r.room.Capacity;
                r.name.text=Loc.F("room.name",RoomHost(r.room.Name));r.name.color=open?Paper:Muted;
                r.initial.text=r.room.Name.Length>0?r.room.Name.Substring(0,1):"?";
                r.players.text=Loc.F("room.players",r.room.Players,r.room.Capacity);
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
        // A picture from the Figma icon atlas (Resources/Icons/P90Icons.png).
        Image IconImage(Transform parent,string icon,float x,float y,float size)
        {
            var image=Image(parent,"Icon "+icon,x,y,size,size,Color.white);image.sprite=UiIcons.Sprite(icon);image.preserveAspect=true;return image;
        }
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
            label.spriteAsset=UiIcons.Asset;label.raycastTarget=false;label.textWrappingMode=TextWrappingModes.Normal;label.overflowMode=TextOverflowModes.Overflow;return label;
        }
        // One line, cut with "…" when too long. Ellipsis drops the WHOLE line when the box is shorter than the line,
        // and Korean (Malgun Gothic fallback) lines are about 1.33x the font size, so the box grows to fit them.
        static void OneLine(TMP_Text label)
        {
            label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;
            float size=label.enableAutoSizing?label.fontSizeMax:label.fontSize;
            var rt=label.rectTransform;rt.sizeDelta=new Vector2(rt.sizeDelta.x,Mathf.Max(rt.sizeDelta.y,size*1.45f));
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
            e.chevron=Text(rt,UiIcons.Tag("next"),w-40,0,30,h,26,Cyan,TextAlignmentOptions.Left);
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
            MakeButton(box,UiIcons.Tag("prev"),4,4,44,40,Style.Ghost,previous);MakeButton(box,UiIcons.Tag("next"),380-48,4,44,40,Style.Ghost,next);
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

    // UI icons drawn in Figma (file "P90", frame "P90 Icon Atlas") and exported to Resources/Icons/P90Icons.png:
    // ten 128 px cells in a row. Text uses them as TextMeshPro sprites (<sprite name=...>), images as Sprites.
    public static class UiIcons
    {
        static readonly string[] names={"refresh","prev","next","back","close","swap","dice","coin","dot","ring"};
        const int Cell=128;
        static TMP_SpriteAsset asset;static Texture2D atlas;
        static readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>();
        static Texture2D Atlas{get{if(!atlas)atlas=Resources.Load<Texture2D>("Icons/P90Icons");return atlas;}}
        public static TMP_SpriteAsset Asset
        {
            get
            {
                if(asset||!Atlas)return asset;
                asset=ScriptableObject.CreateInstance<TMP_SpriteAsset>();asset.name="P90 Icons";asset.hideFlags=HideFlags.DontSave;
                // Mark it as a current-format asset so TextMeshPro does not try to upgrade (and empty) it.
                typeof(TMP_Asset).GetField("m_Version",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)?.SetValue(asset,"1.1.0");
                asset.spriteSheet=Atlas;
                for(int i=0;i<names.Length;i++)
                {
                    var glyph=new TMP_SpriteGlyph((uint)i,new UnityEngine.TextCore.GlyphMetrics(Cell,Cell,0,Cell*.76f,Cell),new UnityEngine.TextCore.GlyphRect(i*Cell,0,Cell,Cell),1,0);
                    asset.spriteGlyphTable.Add(glyph);
                    asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xE000+(uint)i,asset,glyph){name=names[i],scale=1.45f});
                }
                var material=new Material(Shader.Find("TextMeshPro/Sprite"));material.mainTexture=Atlas;asset.material=material;
                asset.UpdateLookupTables();
                return asset;
            }
        }
        // Rich-text tag for an icon. White icons take the text colour (tint); the coin keeps its own colours.
        public static string Tag(string name,bool tint=true){return "<sprite name=\""+name+"\""+(tint?" tint=1":"")+">";}
        public static Sprite Sprite(string name)
        {
            if(sprites.TryGetValue(name,out var sprite)&&sprite)return sprite;
            int i=Array.IndexOf(names,name);if(i<0||!Atlas)return null;
            sprite=UnityEngine.Sprite.Create(Atlas,new UnityEngine.Rect(i*Cell,0,Cell,Cell),new Vector2(.5f,.5f),100);sprite.name=name;
            sprites[name]=sprite;return sprite;
        }
    }
}
