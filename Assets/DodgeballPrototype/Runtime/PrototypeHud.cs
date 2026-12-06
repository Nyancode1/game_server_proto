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
        enum Page{Main,Find,Settings,Lobby,Pause}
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
        void Rebuild(){if(canvas)Destroy(canvas.gameObject);mainEntries.Clear();tabs.Clear();Build();}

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
            BuildMainPage();BuildFindPage();BuildLobbyPage();BuildSettingsPage();BuildPausePage();BuildRename();BuildBusy();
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
            string[] keys={"menu.play","menu.settings","menu.quit"};
            for(int i=0;i<keys.Length;i++){int index=i;mainEntries.Add(Entry(p,Loc.T(keys[i]),84,488+i*72,400,66,30,()=>ActivateMain(index),()=>mainSelection=index));}
            // Player profile chip: click to rename.
            var chip=Card(p,"Profile",1264,48,240,64,new Color(PanelColor.r,PanelColor.g,PanelColor.b,.85f),32,true);
            Clickable(chip.gameObject,()=>{renameOpen=true;renameField.text=game.PlayerName;renameField.ActivateInputField();});
            var avatar=Circle(chip,"Avatar",10,10,44,Cyan);
            profileInitial=Text(avatar.rectTransform,"",0,0,44,44,22,Ink,TextAlignmentOptions.Center);
            profileName=Text(chip,"",68,10,160,26,20,Paper);profileName.overflowMode=TextOverflowModes.Ellipsis;profileName.textWrappingMode=TextWrappingModes.NoWrap;
            Text(chip,Loc.T("profile.rename"),68,36,160,20,13,Muted,TextAlignmentOptions.TopLeft,false);
            KeyHints(p,1504,836,("Enter","common.select"),("Esc","common.back"));
        }
        void ActivateMain(int index)
        {
            GameAudio.Instance?.Ui();
            if(index==0){page=Page.Find;game.RefreshRooms();}
            else if(index==1){settingsReturn=Page.Main;page=Page.Settings;}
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

        void BuildLobbyPage()
        {
            lobbyPage=Group(menuStage,"3 Room Lobby");var p=lobbyPage.transform;
            Image(p,"Dim",0,0,1600,900,new Color(Backdrop.r,Backdrop.g,Backdrop.b,.78f)).raycastTarget=true;
            var card=Card(p,"Lobby",400,120,800,660,PanelTone(.96f),20,true);
            lobbyTitle=Text(card,"",48,44,704,48,36,Paper);lobbyTitle.richText=false;
            lobbyDot=Circle(card,"Live",48,106,10,Cyan);
            Text(card,Loc.T("lobby.waiting"),66,96,600,28,17,Cyan);
            // Player slots
            var mine=Card(card,"Me",48,150,340,150,Raised,16,false);Rounded(mine,"Team",0,0,4,150,Cyan,2);
            Circle(mine,"Avatar",24,43,64,Cyan);
            lobbyName=Text(mine,"",108,48,220,32,24,Paper);lobbyName.richText=false;lobbyName.textWrappingMode=TextWrappingModes.NoWrap;lobbyName.overflowMode=TextOverflowModes.Ellipsis;
            Text(mine,Loc.T("lobby.host"),108,84,220,22,14,Cyan,TextAlignmentOptions.TopLeft,false);
            var vs=Text(card,"VS",372,204,56,40,30,Dim,TextAlignmentOptions.Center);vs.fontStyle=FontStyles.Italic;
            var open=Card(card,"Open slot",412,150,340,150,new Color(1,1,1,.025f),16,true);
            Image(open,"Ring",24,43,64,64,new Color(1,1,1,.25f)).sprite=ringSprite;
            Text(open,Loc.T("lobby.empty"),108,48,220,32,24,Dim);
            Text(open,Loc.T("lobby.emptySub"),108,84,220,22,14,Dim,TextAlignmentOptions.TopLeft,false);
            // Room code
            var invite=Card(card,"Invite",48,332,704,180,FieldColor,14,true);
            Text(invite,Loc.T("lobby.code"),24,22,500,26,18,Paper);
            lobbyCodeDesc=Text(invite,"",24,52,520,40,14,Muted,TextAlignmentOptions.TopLeft,false);
            lobbyCode=Text(invite,"",24,86,520,70,52,Cyan);lobbyCode.characterSpacing=12;
            copyLabel=MakeButton(invite,Loc.T("lobby.copy"),704-24-110,98,110,52,Style.Secondary,()=>
            {if(game.RoomCode.Length>0){GUIUtility.systemCopyBuffer=game.RoomCode;copiedTime=Time.unscaledTime;}}).GetComponentInChildren<TMP_Text>();
            Text(card,Loc.T("lobby.lanHint"),48,528,704,22,14,Dim,TextAlignmentOptions.TopLeft,false);
            MakeButton(card,Loc.T("lobby.close"),48,580,704,56,Style.Danger,()=>game.Disconnect());
        }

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
            myLives=new Image[2];rivalLives=new Image[2];
            for(int i=0;i<2;i++){myLives[i]=Rounded(board,"My life",24+i*34,50,28,10,Cyan,5);rivalLives[i]=Rounded(board,"Rival life",560-24-28-i*34,50,28,10,Coral,5);}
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
            Centered(target,"Ring",0,0,84,84,Coral,ringSprite);
            var chip=Centered(target,"Chip",0,-58,64,24,Coral,roundSprite);chip.pixelsPerUnitMultiplier=14f/6;
            Text(chip.rectTransform,Loc.T("hud.lock"),0,0,64,24,13,Ink,TextAlignmentOptions.Center);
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
                if(keyboard.upArrowKey.wasPressedThisFrame||keyboard.wKey.wasPressedThisFrame)mainSelection=(mainSelection+2)%3;
                if(keyboard.downArrowKey.wasPressedThisFrame||keyboard.sKey.wasPressedThisFrame)mainSelection=(mainSelection+1)%3;
                if(keyboard.enterKey.wasPressedThisFrame||keyboard.numpadEnterKey.wasPressedThisFrame)ActivateMain(mainSelection);
            }
            // Hidden test helper: F9 in your own lobby opens a second window that joins it.
            if(game.MenuOpen&&page==Page.Lobby&&game.IsHosting&&keyboard.f9Key.wasPressedThisFrame)game.OpenSecondClient();
        }
        void Escape()
        {
            if(renameOpen){renameOpen=false;return;}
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
            menuStage.gameObject.SetActive(game.MenuOpen);
            if(game.MenuOpen)UpdateMenu();
            UpdateHud();
        }
        void ResolvePage()
        {
            if(InLobby)page=Page.Lobby;
            else if(InMatch){if(page!=Page.Pause&&page!=Page.Settings)page=Page.Pause;}
            else if(page==Page.Pause||page==Page.Lobby||(page==Page.Settings&&settingsReturn==Page.Pause)){page=Page.Find;settingsReturn=Page.Main;}
            if(!game.MenuOpen&&page==Page.Settings&&InMatch)page=Page.Pause;
        }

        void UpdateMenu()
        {
            mainPage.SetActive(page==Page.Main);findPage.SetActive(page==Page.Find);settingsPage.SetActive(page==Page.Settings);
            lobbyPage.SetActive(page==Page.Lobby);pausePage.SetActive(page==Page.Pause);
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
                    break;
                case Page.Find:UpdateRooms(busy);break;
                case Page.Lobby:
                    lobbyTitle.text=Loc.F("room.name",game.PlayerName);lobbyName.text=game.PlayerName;
                    lobbyDot.color=new Color(Cyan.r,Cyan.g,Cyan.b,.45f+.55f*Mathf.Abs(Mathf.Sin(Time.unscaledTime*2.5f)));
                    bool ready=game.RoomCode.Length>0;
                    lobbyCode.text=ready?game.RoomCode:Loc.T("lobby.codePending");lobbyCode.fontSize=ready?52:24;lobbyCode.color=ready?Cyan:Muted;
                    lobbyCodeDesc.text=Loc.T(game.CodeLanOnly?"lobby.codeLan":"lobby.codeDesc");lobbyCodeDesc.color=game.CodeLanOnly?Gold:Muted;
                    copyLabel.text=Loc.T(Time.unscaledTime-copiedTime<1.5f?"lobby.copied":"lobby.copy");
                    break;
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
                bool open=r.room.Players<2;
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
            PlayerState enemy=Array.Find(w.players,p=>p.id!=game.LocalId);
            Color mine=game.LocalId==1?Cyan:Coral,theirs=game.LocalId==1?Coral:Cyan;
            myName.text=me.name;myName.color=mine;rivalName.text=enemy==null?Loc.T("hud.rival"):enemy.name;rivalName.color=theirs;
            for(int i=0;i<2;i++){myLives[i].color=me.hp>i?mine:FieldColor;rivalLives[i].color=enemy!=null&&enemy.hp>i?theirs:FieldColor;}
            score.text=me.wins+" : "+(enemy==null?0:enemy.wins);
            round.text=Loc.F("hud.round",w.round);
            Announcements(w,me,enemy,mine,theirs);
            Feedback(me);

            bool holding=w.ball.mode=="held"&&w.ball.owner==game.LocalId;
            meter.gameObject.SetActive(holding);
            float charge=holding?game.ChargeShown:0;
            Color chargeColor=charge>=.999f?Color.Lerp(Gold,Color.white,(Mathf.Sin(Time.unscaledTime*14)+1)*.3f):Color.Lerp(Cyan,Gold,charge);
            if(holding)
            {
                powerFill.rectTransform.sizeDelta=new Vector2(432*charge,18);powerFill.color=chargeColor;
                powerValue.text=Mathf.RoundToInt(charge*100)+"%";powerValue.color=chargeColor;
                holdFill.rectTransform.sizeDelta=new Vector2(432*Mathf.Clamp01(w.ball.holdLeft/GameSimulation.HoldSeconds),6);
                holdLabel.text=w.ball.bomb?Loc.T("hud.bomb"):Loc.F("hud.throwWithin",w.ball.holdLeft.ToString("0.0"));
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
            bool rivalHolds=w.ball.mode=="held"&&w.ball.owner!=game.LocalId&&w.ball.owner!=0;
            SetAbility(roll,me.dashCooldown,GameSimulation.DodgeCooldownSeconds,Loc.T("ability.roll"),Cyan);
            SetAbility(catchBall,me.catchCooldown,GameSimulation.CatchCooldownSeconds,Loc.T("ability.catch"),Green,me.catchLeft>0&&me.catchArmed);
            SetAbility(field,me.skillCooldown,GameSimulation.FieldCooldownSeconds,Loc.T("ability.field"),Purple);
            SetAbility(punch,holding?0:me.punchCooldown,GameSimulation.PunchCooldownSeconds,Loc.T(holding?"ability.throw":"ability.punch"),holding?Cyan:Coral);
            if(rivalHolds&&me.punchCooldown<=0)punch.name.color=Coral;

            delay.text=game.StateAge>1?Loc.T("hud.delay"):"";
            UpdateBallChip(w,me);
            target.gameObject.SetActive(game.HasTarget&&holding);
            if(target.gameObject.activeSelf)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect,game.TargetScreen,null,out Vector2 point);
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
        void Announcements(WorldState w,PlayerState me,PlayerState enemy,Color mine,Color theirs)
        {
            int rivalWins=enemy==null?0:enemy.wins;
            if(w.phase!=lastPhase)
            {
                if(lastPhase=="countdown"&&w.phase=="playing")goTime=Time.unscaledTime;
                lastPhase=w.phase;
            }
            if(w.phase=="countdown"||w.phase=="playing"){myWinsBefore=me.wins;rivalWinsBefore=rivalWins;}
            bigText.text=subText.text="";bigText.color=Paper;
            if(w.phase=="countdown"){bigText.text=Mathf.CeilToInt(w.phaseLeft).ToString();subText.text=Loc.F("hud.countdown",w.round);}
            else if(w.phase=="playing"&&Time.unscaledTime-goTime<.9f){bigText.text=Loc.T("hud.go");bigText.color=Cyan;}
            else if(w.phase=="matchOver")
            {bool won=me.wins>=2;bigText.text=Loc.T(won?"hud.matchWin":"hud.matchLose");bigText.color=won?mine:theirs;subText.text=me.wins+" : "+rivalWins;}
            else if(w.phase=="roundOver")
            {
                bool won=me.wins>myWinsBefore,lost=rivalWins>rivalWinsBefore;
                bigText.text=Loc.T(won?"hud.roundWin":lost?"hud.roundLose":"hud.roundEnd");bigText.color=won?mine:lost?theirs:Paper;
            }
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
            bool loose=w.ball.mode=="ground"||w.ball.mode=="falling";
            ballChip.gameObject.SetActive(loose);if(!loose)return;
            Vector3 ball=ArenaView.ToUnity(w.ball.position),screen=game.ViewCamera.WorldToScreenPoint(ball+Vector3.up*.6f);
            float distance=Vector3.Distance(ball,ArenaView.ToUnity(me.position));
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
