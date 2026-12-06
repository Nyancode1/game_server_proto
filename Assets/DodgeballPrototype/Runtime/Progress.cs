using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DodgeballPrototype
{
    // The player's record, level, rank and coins live on this PC only (persistentDataPath/p90_profile.json).
    // The server never stores them: hello sends level, rank points and the equipped look so others can see them.
    [Serializable]
    public class MatchRecord {public bool win,mvp,ranked;public int hits,catches,passes,kos,rankDelta,teamSize;public long time;}

    [Serializable]
    public class ProfileData
    {
        public int level=1,xp,rankPoints,coins=300,protect;
        public int games,wins,losses,hits,catches,passes,kos,mvps,games1v1,games2v2;
        public int color,hat,trail,ball;
        public List<int> ownedColors=new List<int>{0},ownedHats=new List<int>{0},ownedTrails=new List<int>{0},ownedBalls=new List<int>{0};
        public List<MatchRecord> recent=new List<MatchRecord>();
    }

    // What one match gave: shown on the results screen.
    public sealed class MatchReward
    {
        public bool win,mvp,ranked,levelUp,promoted,demoted,protectedLoss;
        public int xp,coins,rankDelta,oldLevel,newLevel,oldRank,newRank,xpBefore,xpAfter,xpNeeded;
    }

    public static class Progress
    {
        // Rank points: 100 per division. Bronze III..I, Silver, Gold, Platinum, Diamond (each III..I), then Master.
        public const int Division=100,TierCount=5,MasterPoints=1500;
        public const int WinPoints=20,MvpPoints=5,LossPoints=15,ProtectGames=3;
        public const int BaseXp=100,WinXp=150,HitXp=30,CatchXp=25,PassXp=20,KoXp=35;
        public const int WinCoins=60,LossCoins=25,LevelCoins=100;
        static ProfileData data;
        public static event Action Changed;
        static string FilePath {get{return Path.Combine(Application.persistentDataPath,"p90_profile.json");}}
        public static ProfileData Data {get{if(data==null)Load();return data;}}

        public static void Load()
        {
            data=null;
            try{if(File.Exists(FilePath))data=JsonUtility.FromJson<ProfileData>(File.ReadAllText(FilePath));}
            catch(Exception e){Debug.LogWarning("Profile could not be read, starting fresh: "+e.Message);}
            if(data==null)data=new ProfileData();
            if(data.ownedColors==null||data.ownedColors.Count==0)data.ownedColors=new List<int>{0};
            if(data.ownedHats==null||data.ownedHats.Count==0)data.ownedHats=new List<int>{0};
            if(data.ownedTrails==null||data.ownedTrails.Count==0)data.ownedTrails=new List<int>{0};
            if(data.ownedBalls==null||data.ownedBalls.Count==0)data.ownedBalls=new List<int>{0};
            if(!data.ownedBalls.Contains(data.ball))data.ball=0;
            if(data.recent==null)data.recent=new List<MatchRecord>();
            data.level=Mathf.Max(1,data.level);
        }
        public static void Save()
        {
            try{File.WriteAllText(FilePath,JsonUtility.ToJson(data,true));}
            catch(Exception e){Debug.LogWarning("Profile could not be saved: "+e.Message);}
            Changed?.Invoke();
        }

        public static int XpToNext(int level){return 200+level*50;}
        public static int TierOf(int points){return points>=MasterPoints?TierCount:Mathf.Clamp(points/(Division*3),0,TierCount-1);}
        // 3 = lowest division (III), 1 = highest (I); Master has no division.
        public static int DivisionOf(int points){return points>=MasterPoints?0:3-(points%(Division*3))/Division;}
        public static string RankName(int points)
        {
            int tier=TierOf(points);string name=Loc.T("rank."+tier);
            return tier>=TierCount?name:name+" "+new[]{"","I","II","III"}[DivisionOf(points)];
        }
        public static Color RankColor(int points)
        {
            switch(TierOf(points))
            {
                case 0:return new Color(.8f,.52f,.3f);case 1:return new Color(.75f,.8f,.86f);case 2:return new Color(1,.78f,.25f);
                case 3:return new Color(.35f,.9f,.82f);case 4:return new Color(.55f,.7f,1);default:return new Color(.85f,.45f,1);
            }
        }
        // Points into the current division, 0..99 (Master shows its points above 1500).
        public static int DivisionProgress(int points){return points>=MasterPoints?points-MasterPoints:points%Division;}

        // The match's best player: hits and KOs count most, then catches and passes. Ties go to the winning team.
        public static int MvpId(WorldState w)
        {
            int best=0,bestScore=-1;
            foreach(var p in w.players)
            {
                int score=p.hitCount*3+p.koCount*4+p.catchSuccessCount*3+p.passCount*2+(p.team==w.winnerTeam?1:0);
                if(score>bestScore){bestScore=score;best=p.id;}
            }
            return best;
        }

        public static MatchReward Record(WorldState w,PlayerState me)
        {
            var d=Data;var r=new MatchReward{win=me.team==w.winnerTeam,ranked=w.ranked,oldLevel=d.level,oldRank=d.rankPoints};
            r.mvp=MvpId(w)==me.id;
            int teamSize=0;foreach(var p in w.players)if(p.team==me.team)teamSize++;
            r.xp=BaseXp+(r.win?WinXp:0)+me.hitCount*HitXp+me.catchSuccessCount*CatchXp+me.passCount*PassXp+me.koCount*KoXp;
            r.coins=r.win?WinCoins:LossCoins;
            if(r.ranked)
            {
                if(r.win)
                {
                    r.rankDelta=WinPoints+(r.mvp?MvpPoints:0);
                    int before=d.rankPoints/Division;d.rankPoints+=r.rankDelta;
                    if(d.rankPoints/Division>before){r.promoted=true;d.protect=ProtectGames;}
                }
                else
                {
                    int floor=d.rankPoints/Division*Division,next=Mathf.Max(0,d.rankPoints-LossPoints);
                    // Just promoted: a few losses cannot drop you back down a division.
                    if(d.protect>0&&next<floor){next=floor;r.protectedLoss=true;}
                    if(d.protect>0)d.protect--;
                    if(next/Division<d.rankPoints/Division)r.demoted=true;
                    r.rankDelta=next-d.rankPoints;d.rankPoints=next;
                }
            }
            r.xpBefore=d.xp;d.xp+=r.xp;
            while(d.xp>=XpToNext(d.level)){d.xp-=XpToNext(d.level);d.level++;r.levelUp=true;r.coins+=LevelCoins;}
            r.xpAfter=d.xp;r.xpNeeded=XpToNext(d.level);r.newLevel=d.level;r.newRank=d.rankPoints;
            d.coins+=r.coins;d.games++;if(r.win)d.wins++;else d.losses++;if(r.mvp)d.mvps++;
            if(teamSize>=2)d.games2v2++;else d.games1v1++;
            d.hits+=me.hitCount;d.catches+=me.catchSuccessCount;d.passes+=me.passCount;d.kos+=me.koCount;
            d.recent.Insert(0,new MatchRecord{win=r.win,mvp=r.mvp,ranked=r.ranked,hits=me.hitCount,catches=me.catchSuccessCount,passes=me.passCount,kos=me.koCount,rankDelta=r.rankDelta,teamSize=teamSize,time=DateTime.Now.Ticks});
            while(d.recent.Count>10)d.recent.RemoveAt(d.recent.Count-1);
            Save();return r;
        }

        public static List<int> Owned(int slot){var d=Data;return slot==0?d.ownedColors:slot==1?d.ownedHats:slot==2?d.ownedTrails:d.ownedBalls;}
        public static int Equipped(int slot){var d=Data;return slot==0?d.color:slot==1?d.hat:slot==2?d.trail:d.ball;}
        public static bool Unlocked(Cosmetics.Item item){return Data.level>=item.level&&Data.rankPoints>=item.rank;}
        // Buy (if needed and affordable) and equip. Returns false when locked or too expensive.
        public static bool BuyOrEquip(int slot,int index)
        {
            var items=Cosmetics.Slot(slot);if(index<0||index>=items.Length)return false;
            var owned=Owned(slot);var d=Data;
            if(!owned.Contains(index))
            {
                if(!Unlocked(items[index])||d.coins<items[index].price)return false;
                d.coins-=items[index].price;owned.Add(index);
            }
            if(slot==0)d.color=index;else if(slot==1)d.hat=index;else if(slot==2)d.trail=index;else d.ball=index;
            Save();return true;
        }
    }

    // Look-only items. Prices are in coins; some also need a level or a rank. Names come from Loc ("cos.<slot>.<i>").
    public static class Cosmetics
    {
        public struct Item {public int price,level,rank;public Color swatch;public Item(int price,int level,int rank,Color swatch){this.price=price;this.level=level;this.rank=rank;this.swatch=swatch;}}
        public static readonly string[] SlotKeys={"color","hat","trail","ball"};
        public static readonly Item[] Colors={
            new Item(0,1,0,new Color(.86f,.84f,.78f)), new Item(120,1,0,new Color(.45f,.95f,.78f)), new Item(150,1,0,new Color(.62f,.45f,1)),
            new Item(150,1,0,new Color(1,.5f,.68f)), new Item(200,3,0,new Color(.16f,.2f,.36f)), new Item(300,5,0,new Color(1,.78f,.28f)),
            new Item(450,1,600,new Color(.82f,.88f,.95f))};
        public static readonly Item[] Hats={
            new Item(0,1,0,Color.gray), new Item(150,1,0,new Color(.95f,.35f,.3f)), new Item(120,1,0,new Color(.95f,.95f,.95f)),
            new Item(250,2,0,new Color(.85f,.2f,.2f)), new Item(200,4,0,new Color(.5f,.9f,.4f)), new Item(400,10,0,new Color(1,.92f,.55f)),
            new Item(600,1,900,new Color(1,.78f,.25f))};
        public static readonly Item[] Trails={
            new Item(0,1,0,Color.white), new Item(200,1,0,new Color(1,.45f,.1f)), new Item(200,1,0,new Color(.55f,.85f,1)),
            new Item(250,3,0,new Color(.5f,1,.3f)), new Item(350,8,0,new Color(1,.82f,.3f)), new Item(800,1,1200,new Color(.9f,.4f,1))};
        // Ball models (ArtSource/Blender/build_p90_balls.py). The room plays with the host's pick.
        public static readonly Item[] Balls={
            new Item(0,1,0,new Color(1,.5f,.08f)), new Item(200,1,0,new Color(.1f,.3f,.75f)), new Item(250,2,0,new Color(.9f,.4f,.1f)),
            new Item(300,4,0,new Color(.8f,.95f,.2f)), new Item(600,1,700,new Color(1,.25f,.64f))};
        public static Item[] Slot(int slot){return slot==0?Colors:slot==1?Hats:slot==2?Trails:Balls;}
        public static string Name(int slot,int index){return Loc.T("cos."+SlotKeys[slot]+"."+index);}

        public static Color Body(int index,Color fallback){return index<=0||index>=Colors.Length?fallback:Colors[index].swatch;}
        // Ball trail colour while this player's throw is in the air. 0 keeps the default heat colours.
        public static bool Trail(int index,out Color color)
        {
            color=Color.white;if(index<=0||index>=Trails.Length)return false;
            color=index==5?Color.HSVToRGB(Mathf.Repeat(Time.time*.8f,1),.75f,1):Trails[index].swatch;return true;
        }

        // The ball model, radius 1 (scale it to the ball). Main is the material the game tints while the ball is live.
        public static Transform BuildBall(int index,Transform parent,out Material main)
        {
            index=Mathf.Clamp(index,0,Balls.Length-1);main=null;
            var model=Resources.Load<GameObject>("Balls/Ball"+index);
            if(!model)return null;
            var instance=UnityEngine.Object.Instantiate(model,parent,false);instance.name="Ball model";
            var made=new System.Collections.Generic.Dictionary<string,Material>();
            foreach(var r in instance.GetComponentsInChildren<Renderer>())
            {
                var materials=r.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    var source=materials[i];string n=source?source.name.Replace(" (Instance)",""):"Main";
                    if(!made.TryGetValue(n,out var m))
                    {
                        Color c=source?source.color:Color.white;
                        m=ArenaView.Surface(c,n.Contains("Glow")?2.4f:0);m.SetFloat("_Smoothness",n.Contains("Dark")?.75f:.35f);
                        made[n]=m;if(n.Contains("Main")&&main==null)main=m;
                    }
                    materials[i]=m;
                }
                r.sharedMaterials=materials;
            }
            if(main==null)foreach(var pair in made)if(pair.Key.Contains("Glow")){main=pair.Value;break;}
            return instance.transform;
        }

        public static Transform BuildHat(int index,Transform parent)
        {
            if(index<=0||index>=Hats.Length)return null;
            var root=new GameObject("Hat").transform;root.SetParent(parent,false);
            Material main=ArenaView.Surface(Hats[index].swatch,index>=5?.6f:0),dark=ArenaView.Surface(new Color(.08f,.09f,.12f));
            // Modelled hats (ArtSource/Blender/build_p90_hats.py), origin on the Head joint. Material names say the role.
            var model=Resources.Load<GameObject>("Hats/Hat"+index);
            if(model)
            {
                var instance=UnityEngine.Object.Instantiate(model,root,false);instance.name="Hat model";
                Material glow=ArenaView.Surface(Hats[index].swatch,2.2f),accent=ArenaView.Surface(new Color(.95f,.15f,.25f),1.2f);
                foreach(var r in instance.GetComponentsInChildren<Renderer>())
                {
                    var materials=r.sharedMaterials;
                    for(int i=0;i<materials.Length;i++)
                    {
                        string n=materials[i]?materials[i].name:"";
                        materials[i]=n.Contains("Glow")?glow:n.Contains("Dark")?dark:n.Contains("Accent")?accent:main;
                    }
                    r.sharedMaterials=materials;
                }
                foreach(var r in root.GetComponentsInChildren<Renderer>()){r.gameObject.layer=2;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
                return root;
            }
            // Fallback when the models are missing: primitives on top of the head.
            var top=new GameObject("Fallback").transform;top.SetParent(root,false);top.localPosition=new Vector3(0,.5f,0);var holder=root;root=top;
            switch(index)
            {
                case 1: // cap
                    ArenaView.Shape("Cap",PrimitiveType.Sphere,root,new Vector3(0,-.02f,0),new Vector3(.42f,.22f,.44f),main,false);
                    ArenaView.Shape("Brim",PrimitiveType.Cube,root,new Vector3(0,-.07f,.25f),new Vector3(.3f,.03f,.22f),main,false);break;
                case 2: // headband
                    ArenaView.Shape("Band",PrimitiveType.Cylinder,root,new Vector3(0,-.12f,0),new Vector3(.44f,.04f,.44f),main,false);
                    ArenaView.Shape("Knot",PrimitiveType.Cube,root,new Vector3(0,-.12f,-.23f),new Vector3(.08f,.18f,.04f),main,false);break;
                case 3: // horns
                    foreach(float side in new[]{-1f,1f})
                    {var horn=ArenaView.Shape("Horn",PrimitiveType.Capsule,root,new Vector3(side*.14f,.02f,0),new Vector3(.07f,.13f,.07f),main,false);horn.transform.localRotation=Quaternion.Euler(0,0,-side*25);}
                    break;
                case 4: // antenna
                    ArenaView.Shape("Stalk",PrimitiveType.Cylinder,root,new Vector3(0,.1f,0),new Vector3(.025f,.13f,.025f),dark,false);
                    ArenaView.Shape("Bulb",PrimitiveType.Sphere,root,new Vector3(0,.25f,0),Vector3.one*.1f,ArenaView.Surface(Hats[4].swatch,1.4f),false);break;
                case 5: // halo
                    ArenaView.Shape("Halo",PrimitiveType.Cylinder,root,new Vector3(0,.16f,0),new Vector3(.4f,.012f,.4f),main,false);break;
                default: // crown
                    ArenaView.Shape("Crown",PrimitiveType.Cylinder,root,new Vector3(0,0,0),new Vector3(.34f,.07f,.34f),main,false);
                    for(int i=0;i<5;i++){float a=i*72*Mathf.Deg2Rad;ArenaView.Shape("Point",PrimitiveType.Cube,root,new Vector3(Mathf.Sin(a)*.14f,.1f,Mathf.Cos(a)*.14f),new Vector3(.06f,.12f,.06f),main,false).transform.localRotation=Quaternion.Euler(0,i*72,45);}
                    break;
            }
            foreach(var r in holder.GetComponentsInChildren<Renderer>()){r.gameObject.layer=2;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
            return holder;
        }
    }
}
