using UnityEngine;
using TMPro;

namespace DodgeballPrototype
{
    public static class ArenaView
    {
        public static readonly Color Cyan=new Color(.12f,.85f,.92f), Coral=new Color(1,.35f,.24f);
        public static Vector3 ToUnity(V3 p){return new Vector3(p.x,p.y,p.z);}
        public static V3 ToShared(Vector3 p){return new V3(p.x,p.y,p.z);}
        public static Material Surface(Color color,float emission=0)
        {
            Material source=Resources.Load<Material>("P90Surface");
            Material result=source?new Material(source):new Material(Shader.Find("Universal Render Pipeline/Lit"));
            result.color=color;
            if(emission>0){result.EnableKeyword("_EMISSION");result.SetColor("_EmissionColor",color*emission);}
            return result;
        }
        public static GameObject Shape(string name,PrimitiveType type,Transform parent,Vector3 position,Vector3 scale,Material material,bool collider=true)
        {
            GameObject go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(parent,false);
            go.transform.localPosition=position;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=material;
            if(!collider){go.layer=2;go.GetComponent<Collider>().enabled=false;}
            return go;
        }
        // Which map the drawn arena shows, and the colour behind it (day haze or night sky).
        public static int BuiltMap {get;private set;}=-1;
        public static Color Sky {get;private set;}=new Color(.055f,.085f,.12f);
        public static GameObject Build()
        {
            bool night=ArenaMap.Current==1;BuiltMap=ArenaMap.Current;
            var root=new GameObject("P90 Arena");
            // Harbor Market is a day map; Neon Rooftops is night: dark asphalt, violet walls, neon trim.
            var floor=Surface(night?new Color(.07f,.065f,.1f):new Color(.12f,.17f,.21f));var wall=Surface(night?new Color(.17f,.16f,.24f):new Color(.28f,.35f,.39f));
            var platform=Surface(night?new Color(.14f,.13f,.21f):new Color(.19f,.29f,.33f));var dark=Surface(night?new Color(.03f,.028f,.05f):new Color(.045f,.065f,.09f));
            var cyan=Surface(Cyan,night?1.2f:.5f);var orange=Surface(Coral,night?1f:.4f);var white=Surface(night?new Color(.36f,.33f,.5f):new Color(.52f,.65f,.68f));
            var neon=night?new Neon():null;
            float hx=ArenaMap.HalfX,hz=ArenaMap.HalfZ;
            Shape("Court",PrimitiveType.Cube,root.transform,new Vector3(0,-.3f,0),new Vector3(hx*2+1,.6f,hz*2+1),floor);
            var palette=new Palette(wall,white,cyan,orange,dark);
            foreach(ArenaBox box in ArenaMap.Boxes)
            {
                // Boundaries stay simple primitives: a 49 m wall would stretch the kit's panel detail.
                if(night?Rooftop(box,root.transform,palette,neon):Prop(box,root.transform,palette))continue;
                if(box.name.Contains("boundary")||!Kit(box,root.transform,palette))
                {
                    Material accent=box.center.z<0?cyan:box.center.z>0?orange:night?neon.violet:white;
                    Shape(box.name,PrimitiveType.Cube,root.transform,ToUnity(box.center),ToUnity(box.size),box.platform?platform:wall);
                    Shape(box.name+" cap",PrimitiveType.Cube,root.transform,ToUnity(box.center)+Vector3.up*(box.size.y/2+.025f),new Vector3(box.size.x+.035f,.045f,box.size.z+.035f),accent,false);
                }
            }
            foreach(var ramp in ArenaMap.Ramps)
            {
                var go=new GameObject(ramp.name,typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));go.transform.SetParent(root.transform,false);
                var mesh=RampMesh(ramp);go.GetComponent<MeshFilter>().sharedMesh=mesh;
                go.GetComponent<MeshRenderer>().sharedMaterials=new[]{white,platform};go.GetComponent<MeshCollider>().sharedMesh=mesh;
            }
            if(night)BuildRooftopZones(root.transform,dark,cyan,orange,neon);else BuildZones(root.transform,dark,white,cyan,orange);
            foreach(V3 point in ArenaMap.BallSpawns)
            {
                Vector3 p=ToUnity(point);p.y-=ArenaMap.BallRadius;
                Shape("Ball spawn pad",PrimitiveType.Cylinder,root.transform,p,new Vector3(1.6f,.018f,1.6f),dark,false);
                Shape("Spawn pad mark",PrimitiveType.Cylinder,root.transform,p+Vector3.up*.025f,new Vector3(.7f,.02f,.7f),white,false);
            }
            for(int i=0;i<4;i++)
            {
                float x=i%2==0?-hx+1.5f:hx-1.5f,z=i<2?-hz+1.5f:hz-1.5f;
                Shape("Floodlight mast",PrimitiveType.Cube,root.transform,new Vector3(x,4,z),new Vector3(.2f,8,.2f),dark,false);
                Shape("Floodlight",PrimitiveType.Cube,root.transform,new Vector3(x,8,z),new Vector3(1.2f,.18f,.6f),night?neon.window:white,false);
            }
            var lighting=new GameObject(night?"Arena Moon":"Arena Sun");lighting.transform.SetParent(root.transform);lighting.transform.rotation=Quaternion.Euler(night?55:48,night?140:-35,0);
            var light=lighting.AddComponent<Light>();light.type=LightType.Directional;light.shadows=LightShadows.Soft;
            if(night)
            {
                light.color=new Color(.62f,.66f,1);light.intensity=.6f;
                Sky=new Color(.05f,.03f,.1f);
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.25f,.21f,.38f);
                RenderSettings.fog=true;RenderSettings.fogColor=Sky;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=45;RenderSettings.fogEndDistance=150;
                Skyline(root.transform,neon);
            }
            else
            {
                light.color=new Color(.93f,.96f,1);light.intensity=1.8f;
                Sky=new Color(.055f,.085f,.12f);
                RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.5f,.57f,.65f);
                RenderSettings.fog=true;RenderSettings.fogColor=Sky;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=60;RenderSettings.fogEndDistance=130;
            }
            return root;
        }
        // Neon Rooftops colours from the Figma plan: magenta, violet and cyan tubes, warm window light.
        sealed class Neon
        {
            public readonly Material magenta=Surface(new Color(1,.25f,.64f),2.2f),violet=Surface(new Color(.55f,.36f,.97f),2f),
                cyan=Surface(new Color(.13f,.83f,.93f),2f),window=Surface(new Color(1,.82f,.4f),1.6f),
                asphalt=Surface(new Color(.085f,.08f,.115f)),seam=Surface(new Color(.04f,.035f,.06f)),metal=Surface(new Color(.3f,.31f,.37f)),
                metalLight=Surface(new Color(.46f,.47f,.54f)),glass=Surface(new Color(.35f,.75f,.9f),.7f),solar=Surface(new Color(.07f,.12f,.3f),.15f),
                concrete=Surface(new Color(.24f,.23f,.29f)),hazard=Surface(new Color(.95f,.7f,.15f),.4f),red=Surface(new Color(1,.12f,.1f),3);
        }
        static void NeonLight(Transform parent,Vector3 position,Color color,float range,float intensity)
        {
            var l=new GameObject("Neon light").AddComponent<Light>();l.transform.SetParent(parent,false);l.transform.localPosition=position;
            l.type=LightType.Point;l.color=color;l.range=range;l.intensity=intensity;l.shadows=LightShadows.None;
        }
        // Night city around the roof: dark towers below and beside it with rows of lit windows. Look only.
        static void Skyline(Transform root,Neon neon)
        {
            var tower=Surface(new Color(.05f,.045f,.08f));var random=new System.Random(90);
            var holder=new GameObject("Skyline").transform;holder.SetParent(root,false);
            for(int i=0;i<28;i++)
            {
                float angle=i/28f*Mathf.PI*2+(float)random.NextDouble()*.15f,distance=48+(float)random.NextDouble()*30;
                float w=6+(float)random.NextDouble()*9,d=6+(float)random.NextDouble()*9,top=-6+(float)random.NextDouble()*34;
                var pos=new Vector3(Mathf.Cos(angle)*distance*.85f,0,Mathf.Sin(angle)*distance*1.1f);
                const float bottom=-70;
                Shape("Tower",PrimitiveType.Cube,holder,new Vector3(pos.x,(top+bottom)/2,pos.z),new Vector3(w,top-bottom,d),tower,false);
                Material accent=i%5==0?neon.magenta:i%7==0?neon.cyan:neon.window;
                for(float y=top-2;y>top-26;y-=3.2f)
                    if(random.NextDouble()<.65)Shape("Windows",PrimitiveType.Cube,holder,new Vector3(pos.x,y,pos.z),new Vector3(w+.05f,.35f,d*.6f),random.NextDouble()<.3?accent:neon.window,false);
                if(i%3==0)Shape("Roof beacon",PrimitiveType.Cube,holder,new Vector3(pos.x,top+.4f,pos.z),new Vector3(.5f,.5f,.5f),neon.red,false);
            }
        }
        // Night roof floor: asphalt with membrane seams, glowing roof edge, a helipad in front of each base.
        static void BuildRooftopZones(Transform root,Material dark,Material cyan,Material coral,Neon neon)
        {
            float hx=ArenaMap.HalfX-.5f,hz=ArenaMap.HalfZ-.5f;const float band=22;
            var baseA=Surface(new Color(.04f,.12f,.16f));var baseB=Surface(new Color(.17f,.06f,.1f));
            Shape("Floor roof",PrimitiveType.Cube,root,new Vector3(0,.003f,0),new Vector3(2*hx,.006f,band*2),neon.asphalt,false);
            Shape("Floor base south",PrimitiveType.Cube,root,new Vector3(0,.003f,-(band+hz)/2),new Vector3(2*hx,.006f,hz-band),baseA,false);
            Shape("Floor base north",PrimitiveType.Cube,root,new Vector3(0,.003f,(band+hz)/2),new Vector3(2*hx,.006f,hz-band),baseB,false);
            for(float x=-hx+4;x<hx;x+=4)Shape("Roof seam X",PrimitiveType.Cube,root,new Vector3(x,.008f,0),new Vector3(.06f,.006f,band*2),neon.seam,false);
            for(float z=-band+4;z<band;z+=4)Shape("Roof seam Z",PrimitiveType.Cube,root,new Vector3(0,.008f,z),new Vector3(2*hx,.006f,.06f),neon.seam,false);
            Shape("Roof edge W",PrimitiveType.Cube,root,new Vector3(-hx+.1f,.012f,0),new Vector3(.12f,.006f,2*hz),neon.violet,false);
            Shape("Roof edge E",PrimitiveType.Cube,root,new Vector3(hx-.1f,.012f,0),new Vector3(.12f,.006f,2*hz),neon.violet,false);
            Shape("South catwalk lane",PrimitiveType.Cube,root,new Vector3(-17,.01f,-19),new Vector3(.12f,.006f,6),cyan,false);
            Shape("North catwalk lane",PrimitiveType.Cube,root,new Vector3(-17,.01f,19),new Vector3(.12f,.006f,6),coral,false);
            for(int k=0;k<24;k++)
            {
                float a=k/24f*Mathf.PI*2;
                var seg=Shape("Centre ring",PrimitiveType.Cube,root,new Vector3(Mathf.Cos(a)*3.2f,.011f,Mathf.Sin(a)*3.2f),new Vector3(.9f,.006f,.1f),neon.magenta,false);
                seg.transform.localRotation=Quaternion.Euler(0,-a*Mathf.Rad2Deg+90,0);
            }
            Shape("South baseline",PrimitiveType.Cube,root,new Vector3(0,.012f,-band),new Vector3(2*hx,.006f,.14f),cyan,false);
            Shape("North baseline",PrimitiveType.Cube,root,new Vector3(0,.012f,band),new Vector3(2*hx,.006f,.14f),coral,false);
            foreach(int side in new[]{-1,1})
            {
                Material team=side<0?cyan:coral;Vector3 c=new Vector3(0,.014f,side*23.9f);
                Shape("Helipad",PrimitiveType.Cylinder,root,c,new Vector3(3.4f,.006f,3.4f),dark,false);
                for(int k=0;k<20;k++)
                {
                    float a=k/20f*Mathf.PI*2;
                    var seg=Shape("Helipad ring",PrimitiveType.Cube,root,c+new Vector3(Mathf.Cos(a)*1.55f,.004f,Mathf.Sin(a)*1.55f),new Vector3(.5f,.006f,.08f),team,false);
                    seg.transform.localRotation=Quaternion.Euler(0,-a*Mathf.Rad2Deg+90,0);
                }
                Shape("Helipad H",PrimitiveType.Cube,root,c+new Vector3(-.45f,.006f,0),new Vector3(.16f,.006f,1.3f),neon.window,false);
                Shape("Helipad H",PrimitiveType.Cube,root,c+new Vector3(.45f,.006f,0),new Vector3(.16f,.006f,1.3f),neon.window,false);
                Shape("Helipad H",PrimitiveType.Cube,root,c+new Vector3(0,.006f,0),new Vector3(.9f,.006f,.16f),neon.window,false);
            }
            for(int team=1;team<=2;team++)for(int slot=0;slot<2;slot++)
            {
                Vector3 p=ToUnity(ArenaMap.Spawn(team,slot,2));p.y=.905f;
                Shape("Spawn mark",PrimitiveType.Cylinder,root,p,new Vector3(1.3f,.01f,1.3f),team==1?cyan:coral,false);
            }
        }
        // Neon Rooftops buildings, made of primitives over the plain collision box (as Prop does for the harbor).
        static bool Rooftop(ArenaBox box,Transform parent,Palette pal,Neon neon)
        {
            string n=box.name.ToLowerInvariant();
            if(n.Contains("boundary"))return false;
            var holder=new GameObject(box.name);holder.transform.SetParent(parent,false);holder.transform.localPosition=ToUnity(box.center);
            Transform t=holder.transform;Vector3 s=ToUnity(box.size);float half=s.y/2;
            Material team=box.center.z<-.5f?pal.cyan:box.center.z>.5f?pal.coral:neon.violet;
            if(n.Contains("water tower"))
            {
                float tank=1.7f;
                for(int k=0;k<4;k++)Shape("Leg",PrimitiveType.Cube,t,new Vector3((k%2==0?-1:1)*(s.x/2-.25f),-half+(s.y-tank)/2,(k<2?-1:1)*(s.z/2-.25f)),new Vector3(.22f,s.y-tank,.22f),neon.metal,false);
                Shape("Brace",PrimitiveType.Cube,t,new Vector3(0,-half+.5f,0),new Vector3(s.x-.4f,.12f,s.z-.4f),neon.metal,false);
                Shape("Pipe",PrimitiveType.Cylinder,t,new Vector3(0,-half+(s.y-tank)/2,0),new Vector3(.9f,(s.y-tank)/2,.9f),neon.concrete,false);
                Shape("Tank",PrimitiveType.Cylinder,t,new Vector3(0,half-tank/2,0),new Vector3(s.x,tank/2,s.z),pal.wood,false);
                Shape("Tank band",PrimitiveType.Cylinder,t,new Vector3(0,half-tank*.35f,0),new Vector3(s.x+.06f,.06f,s.z+.06f),neon.magenta,false);
                Shape("Tank roof",PrimitiveType.Sphere,t,new Vector3(0,half,0),new Vector3(s.x*.95f,.5f,s.z*.95f),neon.concrete,false);
                NeonLight(t,new Vector3(0,half-tank*.35f,0),new Color(1,.25f,.64f),7,1.6f);
            }
            else if(n.Contains("water tank"))
            {
                Shape("Tank",PrimitiveType.Cylinder,t,Vector3.zero,new Vector3(s.x,half,s.z),neon.metal,false);
                Shape("Tank band",PrimitiveType.Cylinder,t,new Vector3(0,half*.4f,0),new Vector3(s.x+.05f,.05f,s.z+.05f),neon.cyan,false);
                Shape("Ladder",PrimitiveType.Cube,t,new Vector3(0,0,-s.z/2-.05f),new Vector3(.5f,s.y,.08f),neon.metalLight,false);
            }
            else if(n.Contains("ac unit")||n.Contains("ac cluster"))
            {
                Shape("Body",PrimitiveType.Cube,t,Vector3.zero,s,neon.metalLight,false);
                Shape("Base",PrimitiveType.Cube,t,new Vector3(0,-half+.06f,0),new Vector3(s.x+.1f,.12f,s.z+.1f),neon.seam,false);
                int fans=s.x>3?2:1;
                for(int k=0;k<fans;k++)
                {
                    float x=fans==1?0:(k==0?-1:1)*s.x/4,d=Mathf.Min(s.z,s.x/fans)*.75f;
                    Shape("Fan",PrimitiveType.Cylinder,t,new Vector3(x,half+.01f,0),new Vector3(d,.02f,d),neon.seam,false);
                }
                Shape("Status strip",PrimitiveType.Cube,t,new Vector3(0,half-.15f,-s.z/2-.01f),new Vector3(s.x*.7f,.06f,.02f),team,false);
                Shape("Status strip",PrimitiveType.Cube,t,new Vector3(0,half-.15f,s.z/2+.01f),new Vector3(s.x*.7f,.06f,.02f),team,false);
            }
            else if(n.Contains("billboard sign"))
            {
                Shape("Frame",PrimitiveType.Cube,t,Vector3.zero,s,neon.seam,false);
                float panel=s.z/2-.3f;
                for(int k=0;k<2;k++)
                {
                    float z=(k==0?-1:1)*(panel/2+.15f);Material face=k==0?neon.magenta:neon.cyan;
                    Shape("Panel",PrimitiveType.Cube,t,new Vector3(s.x/2+.01f,.3f,z),new Vector3(.02f,s.y-1.4f,panel),k==0?neon.violet:neon.glass,false);
                    Shape("Tube",PrimitiveType.Cube,t,new Vector3(s.x/2+.04f,half-.45f,z),new Vector3(.05f,.08f,panel),face,false);
                    Shape("Tube",PrimitiveType.Cube,t,new Vector3(s.x/2+.04f,-half+1.05f,z),new Vector3(.05f,.08f,panel),face,false);
                    for(int b=0;b<3;b++)Shape("Glyph",PrimitiveType.Cube,t,new Vector3(s.x/2+.04f,.3f+(b-1)*.6f,z+(b-1)*.8f),new Vector3(.05f,.18f,panel*.5f),neon.window,false);
                }
                NeonLight(t,new Vector3(s.x/2+2.5f,.5f,-panel/2),new Color(1,.25f,.64f),12,2.2f);
                NeonLight(t,new Vector3(s.x/2+2.5f,.5f,panel/2),new Color(.13f,.83f,.93f),12,2.2f);
            }
            else if(n.Contains("catwalk"))
            {
                Shape("Deck",PrimitiveType.Cube,t,new Vector3(0,half-.12f,0),new Vector3(s.x,.24f,s.z),neon.metal,false);
                Shape("Grating",PrimitiveType.Cube,t,new Vector3(0,half+.005f,0),new Vector3(s.x-.3f,.01f,s.z-.3f),neon.seam,false);
                for(float z=-s.z/2+1;z<s.z/2;z+=4)
                    for(int k=0;k<2;k++)Shape("Support",PrimitiveType.Cube,t,new Vector3((k==0?-1:1)*(s.x/2-.3f),-.12f,z),new Vector3(.25f,s.y-.24f,.25f),neon.concrete,false);
                Shape("Edge tube",PrimitiveType.Cube,t,new Vector3(s.x/2+.02f,half-.12f,0),new Vector3(.05f,.06f,s.z),neon.cyan,false);
                Shape("Edge tube",PrimitiveType.Cube,t,new Vector3(-s.x/2-.02f,half-.12f,0),new Vector3(.05f,.06f,s.z),neon.magenta,false);
            }
            else if(n.Contains("machine deck"))
            {
                Shape("Deck",PrimitiveType.Cube,t,Vector3.zero,s,neon.metal,false);
                Shape("Plate",PrimitiveType.Cube,t,new Vector3(0,half+.005f,0),new Vector3(s.x-.2f,.01f,s.z-.2f),neon.metalLight,false);
                for(float z=-s.z/2+.3f;z<s.z/2;z+=.9f)Shape("Hazard",PrimitiveType.Cube,t,new Vector3(-s.x/2-.01f,half-.1f,z),new Vector3(.02f,.14f,.45f),neon.hazard,false);
                if(!n.Contains("step"))for(int k=0;k<2;k++)Shape("Generator",PrimitiveType.Cube,t,new Vector3(1.2f,half+.01f,(k==0?-1:1)*3.2f),new Vector3(1.6f,.02f,2.2f),neon.seam,false);
            }
            else if(n.Contains("elevator hut")||n.Contains("stair tower"))
            {
                Shape("Hut",PrimitiveType.Cube,t,Vector3.zero,s,neon.concrete,false);
                Shape("Roof",PrimitiveType.Cube,t,new Vector3(0,half+.06f,0),new Vector3(s.x+.2f,.12f,s.z+.2f),neon.seam,false);
                float face=box.center.z>.5f?-1:box.center.z<-.5f?1:0;
                if(face!=0)
                {
                    Shape("Door",PrimitiveType.Cube,t,new Vector3(0,-half+1.05f,face*(s.z/2+.01f)),new Vector3(1,2.1f,.02f),neon.window,false);
                    Shape("Sign",PrimitiveType.Cube,t,new Vector3(0,half-.3f,face*(s.z/2+.02f)),new Vector3(s.x*.7f,.12f,.03f),team,false);
                }
                else
                {
                    Shape("Door",PrimitiveType.Cube,t,new Vector3(-s.x/2-.01f,-half+1.05f,0),new Vector3(.02f,2.1f,1),neon.window,false);
                    Shape("Sign",PrimitiveType.Cube,t,new Vector3(-s.x/2-.02f,half-.3f,0),new Vector3(.03f,.12f,s.z*.7f),neon.violet,false);
                }
            }
            else if(n.Contains("solar"))
            {
                Shape("Frame",PrimitiveType.Cube,t,new Vector3(0,-half*.5f,0),new Vector3(s.x,s.y*.5f,s.z*.5f),neon.metal,false);
                var panel=Shape("Panel",PrimitiveType.Cube,t,new Vector3(0,half*.4f,0),new Vector3(s.x,.06f,s.z*1.05f),neon.solar,false);
                panel.transform.localRotation=Quaternion.Euler(-22,0,0);
                for(float x=-s.x/2+1;x<s.x/2;x+=1)
                {
                    var line=Shape("Cell line",PrimitiveType.Cube,t,new Vector3(x,half*.4f+.035f,0),new Vector3(.03f,.01f,s.z),neon.violet,false);
                    line.transform.localRotation=Quaternion.Euler(-22,0,0);
                }
            }
            else if(n.Contains("skylight"))
            {
                Shape("Curb",PrimitiveType.Cube,t,new Vector3(0,-half*.4f,0),new Vector3(s.x,s.y*.6f,s.z),neon.concrete,false);
                Shape("Glass",PrimitiveType.Cube,t,new Vector3(0,half*.6f,0),new Vector3(s.x-.2f,s.y*.4f,s.z-.2f),neon.glass,false);
                for(float x=-s.x/2+1;x<s.x/2;x+=1)Shape("Mullion",PrimitiveType.Cube,t,new Vector3(x,half+.01f,0),new Vector3(.06f,.02f,s.z-.2f),neon.metalLight,false);
                NeonLight(t,new Vector3(0,half+.6f,0),new Color(.35f,.75f,.9f),5,1.2f);
            }
            else if(n.Contains("vent stack"))
            {
                Shape("Stack",PrimitiveType.Cylinder,t,Vector3.zero,new Vector3(s.x*.8f,half,s.z*.8f),neon.metalLight,false);
                Shape("Cap",PrimitiveType.Cylinder,t,new Vector3(0,half+.05f,0),new Vector3(s.x,.06f,s.z),neon.metal,false);
                Shape("Beacon",PrimitiveType.Sphere,t,new Vector3(0,half+.2f,0),Vector3.one*.2f,neon.red,false);
                Shape("Collar",PrimitiveType.Cylinder,t,new Vector3(0,-half+.5f,0),new Vector3(s.x*.85f,.04f,s.z*.85f),team,false);
            }
            else if(n.Contains("neon sign"))
            {
                Shape("Base",PrimitiveType.Cube,t,new Vector3(0,-half+.25f,0),new Vector3(s.x,.5f,s.z),neon.concrete,false);
                Shape("Back",PrimitiveType.Cube,t,new Vector3(0,.25f,0),new Vector3(s.x,s.y-.5f,s.z*.3f),neon.seam,false);
                float side=box.center.z>0?-1:1;
                Shape("Tube frame",PrimitiveType.Cube,t,new Vector3(0,half-.06f,side*s.z*.17f),new Vector3(s.x,.08f,.06f),neon.magenta,false);
                Shape("Tube frame",PrimitiveType.Cube,t,new Vector3(0,-half+.56f,side*s.z*.17f),new Vector3(s.x,.08f,.06f),neon.magenta,false);
                for(int k=0;k<4;k++)Shape("Letter",PrimitiveType.Cube,t,new Vector3(-s.x/2+.8f+k*1.15f,.25f,side*s.z*.17f),new Vector3(.12f,.5f,.06f),k%2==0?neon.cyan:team,false);
                NeonLight(t,new Vector3(0,.3f,side*1.5f),new Color(1,.25f,.64f),6,1.4f);
            }
            else if(n.Contains("kiosk"))
            {
                Shape("Kiosk",PrimitiveType.Cube,t,Vector3.zero,s,neon.concrete,false);
                float side=box.center.x>0?-1:1;
                Shape("Window",PrimitiveType.Cube,t,new Vector3(side*(s.x/2+.01f),-.1f,0),new Vector3(.02f,1.2f,s.z*.8f),neon.window,false);
                Shape("Roof tube",PrimitiveType.Cube,t,new Vector3(0,half-.1f,0),new Vector3(s.x+.08f,.1f,s.z+.08f),neon.magenta,false);
                Shape("Awning",PrimitiveType.Cube,t,new Vector3(side*(s.x/2+.35f),.75f,0),new Vector3(.7f,.08f,s.z),neon.violet,false);
                NeonLight(t,new Vector3(side*(s.x/2+1.2f),.5f,0),new Color(1,.82f,.4f),7,1.8f);
            }
            else if(n.Contains("parapet"))
            {
                Shape("Wall",PrimitiveType.Cube,t,Vector3.zero,s,neon.concrete,false);
                Shape("Coping",PrimitiveType.Cube,t,new Vector3(0,half+.03f,0),new Vector3(s.x+.1f,.06f,s.z+.1f),neon.metalLight,false);
                Shape("Stripe",PrimitiveType.Cube,t,Vector3.zero,new Vector3(s.x+.02f,.08f,s.z+.02f),team,false);
            }
            else if(n.Contains("cargo box"))
            {
                Shape("Box",PrimitiveType.Cube,t,Vector3.zero,s,neon.metal,false);
                for(int k=0;k<2;k++)Shape("Strap",PrimitiveType.Cube,t,new Vector3((k==0?-1:1)*s.x*.3f,0,0),new Vector3(.1f,s.y+.02f,s.z+.02f),neon.seam,false);
                Shape("Label",PrimitiveType.Cube,t,new Vector3(0,half+.005f,0),new Vector3(s.x*.4f,.01f,s.z*.4f),team,false);
            }
            else if(n.Contains("balcony")||n.Contains("base step"))
            {
                Shape("Deck",PrimitiveType.Cube,t,Vector3.zero,s,neon.concrete,false);
                Shape("Top",PrimitiveType.Cube,t,new Vector3(0,half+.005f,0),new Vector3(s.x-.1f,.01f,s.z-.1f),neon.asphalt,false);
                float front=box.center.z>0?-1:1;
                Shape("Edge tube",PrimitiveType.Cube,t,new Vector3(0,half-.04f,front*(s.z/2+.02f)),new Vector3(s.x,.06f,.04f),team,false);
            }
            else{Object.Destroy(holder);return false;}
            foreach(var r in holder.GetComponentsInChildren<Renderer>())r.gameObject.layer=2;
            var collider=holder.AddComponent<BoxCollider>();collider.size=s;
            return true;
        }

        // Each zone gets its own floor so players can tell where they are at a glance:
        // yard = rusty concrete with hazard stripes, centre = dark steel, plaza = pale tiles, bases = team colour.
        // v5 layout (48 x 64): the middle band |z| < 22 is split yard / centre / plaza; each base fills |z| 22..32.
        static void BuildZones(Transform root,Material dark,Material white,Material cyan,Material coral)
        {
            float hx=ArenaMap.HalfX-.5f,hz=ArenaMap.HalfZ-.5f;const float band=22,mid=9;
            var yard=Surface(new Color(.22f,.16f,.11f));var plaza=Surface(new Color(.38f,.42f,.45f));var steel=Surface(new Color(.1f,.13f,.17f));
            var baseA=Surface(new Color(.06f,.2f,.24f));var baseB=Surface(new Color(.26f,.1f,.09f));
            var hazard=Surface(new Color(.95f,.68f,.12f),.25f);var groove=Surface(new Color(.27f,.31f,.34f));var rust=Surface(new Color(.3f,.2f,.13f));
            var water=Surface(new Color(.12f,.5f,.75f),.35f);
            Shape("Floor yard",PrimitiveType.Cube,root,new Vector3(-(mid+hx)/2,.003f,0),new Vector3(hx-mid,.006f,band*2),yard,false);
            Shape("Floor centre",PrimitiveType.Cube,root,new Vector3(0,.003f,0),new Vector3(mid*2,.006f,band*2),steel,false);
            Shape("Floor plaza",PrimitiveType.Cube,root,new Vector3((mid+hx)/2,.003f,0),new Vector3(hx-mid,.006f,band*2),plaza,false);
            Shape("Floor base south",PrimitiveType.Cube,root,new Vector3(0,.003f,-(band+hz)/2),new Vector3(2*hx,.006f,hz-band),baseA,false);
            Shape("Floor base north",PrimitiveType.Cube,root,new Vector3(0,.003f,(band+hz)/2),new Vector3(2*hx,.006f,hz-band),baseB,false);
            // Yard: concrete slab seams and hazard stripes where the yard meets each base.
            for(float x=-hx+3;x<-mid;x+=3)Shape("Yard seam",PrimitiveType.Cube,root,new Vector3(x,.008f,0),new Vector3(.05f,.006f,band*2),rust,false);
            foreach(float z in new[]{-band+.4f,band-.4f})
                for(float x=-hx+.5f;x<-mid-.5f;x+=1.2f)
                    Shape("Yard hazard stripe",PrimitiveType.Cube,root,new Vector3(x,.009f,z),new Vector3(.55f,.006f,.5f),hazard,false);
            // Centre: steel plate grid and the lane markings toward each ramp.
            for(float x=-mid+1;x<mid;x+=2)Shape("Centre plate X",PrimitiveType.Cube,root,new Vector3(x,.008f,0),new Vector3(.03f,.006f,band*2),dark,false);
            for(float z=-band+2;z<band;z+=2)Shape("Centre plate Z",PrimitiveType.Cube,root,new Vector3(0,.008f,z),new Vector3(mid*2,.006f,.03f),dark,false);
            Shape("South ramp lane",PrimitiveType.Cube,root,new Vector3(0,.01f,-13),new Vector3(.12f,.006f,8),cyan,false);
            Shape("North ramp lane",PrimitiveType.Cube,root,new Vector3(0,.01f,13),new Vector3(.12f,.006f,8),coral,false);
            // Plaza: 1.5 m tile grid and shallow water inside the fountain rim.
            for(float x=mid+1.5f;x<hx;x+=1.5f)Shape("Plaza tile X",PrimitiveType.Cube,root,new Vector3(x,.008f,0),new Vector3(.035f,.006f,band*2),groove,false);
            for(float z=-band+1.5f;z<band;z+=1.5f)Shape("Plaza tile Z",PrimitiveType.Cube,root,new Vector3((mid+hx)/2,.008f,z),new Vector3(hx-mid,.006f,.035f),groove,false);
            Shape("Fountain water",PrimitiveType.Cube,root,new Vector3(17,.12f,0),new Vector3(6,.02f,6),water,false);
            // Bases: team baseline where the base begins, and a spawn mark for each of the two teammates.
            Shape("South baseline",PrimitiveType.Cube,root,new Vector3(0,.012f,-band),new Vector3(2*hx,.006f,.14f),cyan,false);
            Shape("North baseline",PrimitiveType.Cube,root,new Vector3(0,.012f,band),new Vector3(2*hx,.006f,.14f),coral,false);
            for(int team=1;team<=2;team++)for(int slot=0;slot<2;slot++)
            {
                Vector3 p=ToUnity(ArenaMap.Spawn(team,slot,2));p.y=.905f;
                Shape("Spawn mark",PrimitiveType.Cylinder,root,p,new Vector3(1.3f,.01f,1.3f),team==1?cyan:coral,false);
            }
        }
        // Buildings the Blender kit has no model for, made of primitives: market stalls and kiosks with an
        // awning, trees, hedges, planters, tiered seats and the crane leg. The collider is always the plain box.
        static bool Prop(ArenaBox box,Transform parent,Palette pal)
        {
            string n=box.name.ToLowerInvariant();
            bool stall=n.Contains("stall")||n.Contains("kiosk"),tree=n.Contains("tree"),hedge=n.Contains("hedge"),planter=n.Contains("planter");
            bool tier=n.Contains("seat tier"),crane=n.Contains("crane"),pillar=n.Contains("pillar");
            if(!stall&&!tree&&!hedge&&!planter&&!tier&&!crane&&!pillar)return false;
            var holder=new GameObject(box.name);holder.transform.SetParent(parent,false);holder.transform.localPosition=ToUnity(box.center);
            Transform t=holder.transform;Vector3 s=ToUnity(box.size);float half=s.y/2;
            Material team=box.center.z<-.5f?pal.cyan:box.center.z>.5f?pal.coral:pal.trim;
            if(stall)
            {
                int i=Mathf.Abs(Mathf.RoundToInt(box.center.x*5+box.center.z*3))%pal.awnings.Length;
                Shape("Counter",PrimitiveType.Cube,t,new Vector3(0,-half+.55f,0),new Vector3(s.x,1.1f,s.z),pal.wood,false);
                Shape("Back wall",PrimitiveType.Cube,t,new Vector3(0,.2f,0),new Vector3(s.x*.92f,s.y-.4f,s.z*.6f),pal.wall,false);
                for(int k=0;k<4;k++)
                    Shape("Post",PrimitiveType.Cube,t,new Vector3((k%2==0?-1:1)*(s.x/2-.1f),0,(k<2?-1:1)*(s.z/2-.1f)),new Vector3(.12f,s.y,.12f),pal.pole,false);
                // Striped awning: alternating colour strips across the top.
                int strips=Mathf.Max(3,Mathf.RoundToInt(s.x/.6f));
                for(int k=0;k<strips;k++)
                    Shape("Awning",PrimitiveType.Cube,t,new Vector3(-s.x/2+(k+.5f)*s.x/strips,half-.08f,0),new Vector3(s.x/strips,.16f,s.z+.5f),k%2==0?pal.awnings[i]:pal.trim,false);
                Shape("Sign",PrimitiveType.Cube,t,new Vector3(0,half-.4f,s.z/2+.05f),new Vector3(s.x*.6f,.35f,.05f),team,false);
                for(int k=0;k<3;k++)
                    Shape("Goods",PrimitiveType.Cube,t,new Vector3(-s.x/3+k*s.x/3,-half+1.25f,s.z/2-.35f),new Vector3(.4f,.3f,.35f),pal.awnings[(i+k)%pal.awnings.Length],false);
            }
            else if(tree)
            {
                Shape("Trunk",PrimitiveType.Cylinder,t,new Vector3(0,-half+.9f,0),new Vector3(.32f,.9f,.32f),pal.wood,false);
                Shape("Canopy",PrimitiveType.Sphere,t,new Vector3(0,half-.6f,0),new Vector3(2.1f,1.6f,2.1f),pal.leaf,false);
                Shape("Canopy top",PrimitiveType.Sphere,t,new Vector3(.25f,half+.2f,-.15f),new Vector3(1.3f,1.1f,1.3f),pal.leafLight,false);
            }
            else if(hedge||planter)
            {
                Shape("Box",PrimitiveType.Cube,t,new Vector3(0,-half+s.y*.35f,0),new Vector3(s.x,s.y*.7f,s.z),planter?pal.stone:pal.wood,false);
                Shape("Green",PrimitiveType.Cube,t,new Vector3(0,s.y*.2f,0),new Vector3(s.x-.12f,s.y*.6f,s.z-.12f),pal.leaf,false);
                if(planter)Shape("Flowers",PrimitiveType.Sphere,t,new Vector3(0,half+.05f,0),new Vector3(s.x*.6f,.35f,s.z*.6f),pal.flower,false);
            }
            else if(tier)
            {
                Shape("Seat",PrimitiveType.Cube,t,Vector3.zero,s,pal.stone,false);
                Shape("Seat edge",PrimitiveType.Cube,t,new Vector3(0,half-.03f,-s.z/2+.06f),new Vector3(s.x,.06f,.12f),team,false);
            }
            else if(crane)
            {
                Shape("Leg",PrimitiveType.Cube,t,Vector3.zero,s,pal.containers[2],false);
                for(float y=-half+.4f;y<half;y+=.7f)Shape("Hazard band",PrimitiveType.Cube,t,new Vector3(0,y,0),new Vector3(s.x+.02f,.18f,s.z+.02f),pal.dark,false);
            }
            else
            {
                Shape("Pillar",PrimitiveType.Cube,t,Vector3.zero,s,pal.wall,false);
                Shape("Pillar band",PrimitiveType.Cube,t,new Vector3(0,half-.25f,0),new Vector3(s.x+.04f,.14f,s.z+.04f),team,false);
            }
            foreach(var r in holder.GetComponentsInChildren<Renderer>())r.gameObject.layer=2;
            var collider=holder.AddComponent<BoxCollider>();collider.size=s;
            return true;
        }
        sealed class Palette
        {
            public readonly Material wall,trim,cyan,coral,dark;
            public readonly Material[] containers,awnings;public readonly Material wood,woodLight,stone,stoneLight,gold,lamp,pole,leaf,leafLight,flower;
            public Palette(Material wall,Material trim,Material cyan,Material coral,Material dark)
            {
                this.wall=wall;this.trim=trim;this.cyan=cyan;this.coral=coral;this.dark=dark;
                containers=new[]{Surface(new Color(.62f,.24f,.12f)),Surface(new Color(.15f,.38f,.55f)),Surface(new Color(.72f,.52f,.14f))};
                wood=Surface(new Color(.45f,.3f,.17f));woodLight=Surface(new Color(.6f,.42f,.24f));
                stone=Surface(new Color(.62f,.64f,.66f));stoneLight=Surface(new Color(.8f,.81f,.82f));
                gold=Surface(new Color(.95f,.72f,.25f),.6f);lamp=Surface(new Color(1,.9f,.65f),2.2f);pole=Surface(new Color(.25f,.28f,.31f));
                awnings=new[]{Surface(new Color(.85f,.25f,.22f)),Surface(new Color(.2f,.55f,.42f)),Surface(new Color(.95f,.7f,.2f)),Surface(new Color(.3f,.4f,.8f))};
                leaf=Surface(new Color(.2f,.45f,.24f));leafLight=Surface(new Color(.33f,.58f,.3f));flower=Surface(new Color(.95f,.55f,.7f),.15f);
            }
        }
        static string KindOf(ArenaBox box)
        {
            string n=box.name.ToLowerInvariant();
            if(n.Contains("container"))return "Container";
            if(n.Contains("crate"))return "Crate";
            if(n.Contains("bridge"))return "Bridge";
            if(n.Contains("half wall"))return "HalfWall";
            if(n.Contains("fountain rim"))return "FountainRim";
            if(n.Contains("statue"))return "Statue";
            if(n.Contains("lamp"))return "LampPost";
            if(n.Contains("bench"))return "Bench";
            if(n.Contains("tower"))return "Tower";
            if(n.Contains("balcony")||n.Contains("deck")||n.Contains("step"))return "Platform";
            if(n.Contains("barricade"))return "Barricade";
            return box.platform?"Platform":"Wall";
        }
        // Blender kit piece (ArtSource/Blender/build_p90_arena_kit.py) fitted exactly onto a collision box.
        // The collider stays the plain box, so the camera and the server see the same shape.
        static bool Kit(ArenaBox box,Transform parent,Palette pal)
        {
            string kind=KindOf(box);
            var prefab=Resources.Load<GameObject>("ArenaKit/"+kind);
            if(!prefab)return false;
            // holder (position) -> fit (non-uniform scale on world axes) -> turn (90 degrees for Z-long boxes) -> model.
            // Scaling a parent with no rotation stretches along the box's own axes, whatever rotation the FBX
            // import put on the model; scaling the model directly would stretch its local axes instead.
            var holder=new GameObject(box.name);holder.transform.SetParent(parent,false);holder.transform.localPosition=ToUnity(box.center);
            var fit=new GameObject("Fit").transform;fit.SetParent(holder.transform,false);
            var turn=new GameObject("Turn").transform;turn.SetParent(fit,false);
            var model=Object.Instantiate(prefab,turn,false);model.name=kind;
            Vector3 size=ToUnity(box.size);
            // Long pieces are modelled along X; a box running along Z uses the model turned 90 degrees.
            bool directional=kind=="Wall"||kind=="Container"||kind=="Bridge"||kind=="HalfWall"||kind=="FountainRim"||kind=="Bench"||kind=="Barricade";
            if(directional&&size.z>size.x*1.2f)turn.localRotation=Quaternion.Euler(0,90,0);
            if(!MeasuredBounds(model.transform,out Bounds bounds)||bounds.size.x<.001f||bounds.size.y<.001f||bounds.size.z<.001f){Object.Destroy(holder);return false;}
            fit.localScale=new Vector3(size.x/bounds.size.x,size.y/bounds.size.y,size.z/bounds.size.z);
            if(MeasuredBounds(model.transform,out bounds))fit.position+=holder.transform.position-bounds.center;
            Material team=box.center.z<-.5f?pal.cyan:box.center.z>.5f?pal.coral:pal.trim;
            Material baseM=pal.wall,trimM=pal.trim,accentM=team,darkM=pal.dark;
            switch(kind)
            {
                case "Container":{int i=Mathf.Abs(Mathf.RoundToInt(box.center.x*3+box.center.z*7))%3;baseM=pal.containers[i];trimM=pal.containers[(i+1)%3];accentM=pal.trim;break;}
                case "Crate":baseM=pal.wood;trimM=pal.woodLight;break;
                case "FountainRim":baseM=pal.stone;trimM=pal.stoneLight;break;
                case "Statue":baseM=pal.stone;trimM=pal.stoneLight;accentM=pal.gold;break;
                case "LampPost":trimM=pal.pole;accentM=pal.lamp;break;
                case "Bench":trimM=pal.woodLight;break;
                case "Bridge":accentM=pal.trim;break;
            }
            foreach(var r in model.GetComponentsInChildren<Renderer>())
            {
                var materials=r.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    string n=materials[i]?materials[i].name:"";
                    materials[i]=n.Contains("Accent")?accentM:n.Contains("Trim")?trimM:n.Contains("Dark")?darkM:baseM;
                }
                r.sharedMaterials=materials;r.gameObject.layer=2;
            }
            var collider=holder.AddComponent<BoxCollider>();collider.size=ToUnity(box.size);
            if(kind=="LampPost")
            {
                var bulb=new GameObject("Lamp light").AddComponent<Light>();bulb.transform.SetParent(holder.transform,false);
                bulb.transform.localPosition=new Vector3(0,box.size.y*.5f-.3f,0);bulb.type=LightType.Point;bulb.range=9;bulb.intensity=2.5f;bulb.color=new Color(1,.88f,.65f);
            }
            return true;
        }
        static bool MeasuredBounds(Transform model,out Bounds bounds)
        {
            bounds=new Bounds();bool first=true;
            foreach(var r in model.GetComponentsInChildren<Renderer>()){if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);}
            return !first;
        }
        static Mesh RampMesh(ArenaRamp ramp)
        {
            float left=ramp.x-ramp.width*.5f,right=ramp.x+ramp.width*.5f;
            var corners=new[]{new Vector3(left,0,ramp.startZ),new Vector3(right,0,ramp.startZ),
                new Vector3(left,0,ramp.endZ),new Vector3(right,0,ramp.endZ),
                new Vector3(left,ramp.height,ramp.endZ),new Vector3(right,ramp.height,ramp.endZ)};
            int[] order={0,4,5,0,5,1, 0,1,3,0,3,2, 2,3,5,2,5,4, 0,2,4,1,5,3};
            var vertices=new Vector3[order.Length];var top=new int[6];var sides=new int[order.Length-6];
            for(int i=0;i<order.Length;i++)
            {
                int index=ramp.endZ>ramp.startZ?i:i/3*3+(2-i%3);vertices[i]=corners[order[index]];
                if(i<6)top[i]=i;else sides[i-6]=i;
            }
            var mesh=new Mesh{name=ramp.name.Replace(' ','_')};mesh.vertices=vertices;mesh.subMeshCount=2;
            mesh.SetTriangles(top,0);mesh.SetTriangles(sides,1);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
    }

    public sealed class PlayerAvatar
    {
        static readonly string Dot=UiIcons.Tag("dot");
        public readonly GameObject Root;public readonly Transform Body,LeftArm,RightArm;
        readonly Transform marker;readonly TMP_Text label;readonly Material suit;Color teamColor;
        readonly P90AvatarAnimator animated;
        readonly RollVfx rollFx;
        // Dazed after a hit: little stars circling above the head.
        readonly Transform stars;readonly LineRenderer[] starLines=new LineRenderer[3];float starFade;
        static Material starMaterial;
        // Catch and punch read from across the arena: a hoop in front of the chest while the catch window is open
        // (white when a ball is in the cone), a gold flash on a catch, a sweeping arc for a punch and a burst on a hit.
        readonly Transform action;readonly LineRenderer catchHoop,catchFlash,punchArc,punchBurst;
        int seenCatchOk=-1,seenPunch=-1,seenPunchHit=-1;float catchFlashAge=9,punchAge=9,punchHitAge=9;
        // Team colour goes on the model's "Team" parts (and the ring and name); the bought body colour
        // goes on its "Ivory" parts; the hat sits on the head bone. All of it is look only.
        readonly System.Collections.Generic.List<Material> teamParts=new System.Collections.Generic.List<Material>(),bodyParts=new System.Collections.Generic.List<Material>();
        readonly System.Collections.Generic.List<Color> bodyDefaults=new System.Collections.Generic.List<Color>();
        readonly Transform head;Quaternion headToHat=Quaternion.identity;Transform hat;int shownTeam=-1,shownColor=-1,shownHat=-1;
        public Transform BallGrip {get{return animated?animated.Grip:null;}}
        public Color TeamColor {get{return teamColor;}}
        Vector3 previous;
        public PlayerAvatar(int id,Transform parent)
        {
            teamColor=ArenaView.Cyan;suit=ArenaView.Surface(teamColor);
            var dark=ArenaView.Surface(new Color(.035f,.055f,.085f));var bright=ArenaView.Surface(Color.white);
            Root=new GameObject("Player "+id);Root.transform.SetParent(parent);
            rollFx=Root.AddComponent<RollVfx>();rollFx.Initialize(teamColor);
            var model=Resources.Load<GameObject>("P90Player");
            if(model)
            {
                var instance=Object.Instantiate(model,Root.transform,false);animated=instance.GetComponent<P90AvatarAnimator>();
                Body=instance.transform;
                var bones=instance.GetComponentsInChildren<Transform>();
                LeftArm=System.Array.Find(bones,t=>t.name=="UpperArm.L");
                RightArm=System.Array.Find(bones,t=>t.name=="UpperArm.R");
                head=System.Array.Find(bones,t=>t.name=="Head");
                // In the model's rest pose the hat frame is the model's own frame (forward +Z); keep that offset
                // so a hat follows every nod and turn of the head.
                if(head)headToHat=Quaternion.Inverse(head.rotation)*instance.transform.rotation;
                foreach(var r in instance.GetComponentsInChildren<Renderer>())
                {
                    var materials=r.materials;
                    foreach(var m in materials)
                    {
                        if(!m)continue;
                        if(m.name.Contains("Team"))teamParts.Add(m);
                        // Body colour: the old player model calls it Ivory, the round human White.
                        else if(m.name.Contains("Ivory")||m.name.Contains("White")){bodyParts.Add(m);bodyDefaults.Add(m.color);}
                    }
                }
            }
            else
            {
            Body=ArenaView.Shape("Suit",PrimitiveType.Capsule,Root.transform,new Vector3(0,.9f,0),new Vector3(.72f,.85f,.72f),suit,false).transform;
            ArenaView.Shape("Helmet",PrimitiveType.Sphere,Root.transform,new Vector3(0,1.55f,.02f),Vector3.one*.61f,dark,false);
            ArenaView.Shape("Visor",PrimitiveType.Cube,Root.transform,new Vector3(0,1.57f,.28f),new Vector3(.42f,.13f,.09f),bright,false);
            LeftArm=ArenaView.Shape("Left glove",PrimitiveType.Capsule,Root.transform,new Vector3(-.47f,1,.05f),new Vector3(.22f,.35f,.22f),dark,false).transform;
            RightArm=ArenaView.Shape("Right glove",PrimitiveType.Capsule,Root.transform,new Vector3(.47f,1,.05f),new Vector3(.22f,.35f,.22f),dark,false).transform;
            teamParts.Add(suit);
            }
            marker=ArenaView.Shape("State ring",PrimitiveType.Cylinder,Root.transform,new Vector3(0,.025f,0),new Vector3(1.15f,.012f,1.15f),suit,false).transform;
            stars=new GameObject("Daze stars").transform;stars.SetParent(Root.transform,false);stars.localPosition=new Vector3(0,2.05f,0);
            if(!starMaterial){var source=Resources.Load<Material>("P90Trail");starMaterial=source?new Material(source):ArenaView.Surface(new Color(1,.85f,.25f));}
            for(int i=0;i<starLines.Length;i++)
            {
                var line=new GameObject("Star "+i).AddComponent<LineRenderer>();line.transform.SetParent(stars,false);
                line.useWorldSpace=false;line.loop=true;line.positionCount=10;line.widthMultiplier=.028f;line.sharedMaterial=starMaterial;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
                for(int k=0;k<10;k++){float a=k*Mathf.PI/5+Mathf.PI/2,r=k%2==0?.11f:.045f;line.SetPosition(k,new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,0));}
                starLines[i]=line;
            }
            stars.gameObject.SetActive(false);
            action=new GameObject("Action fx").transform;action.SetParent(Root.transform,false);
            catchHoop=ActionLine("Catch hoop",40,true);catchFlash=ActionLine("Catch flash",40,true);
            punchArc=ActionLine("Punch arc",24,false);punchBurst=ActionLine("Punch burst",16,true);
            var text=new GameObject("Player label");text.layer=2;text.transform.SetParent(Root.transform,false);text.transform.localPosition=new Vector3(0,2.25f,0);
            // The menu font: it has Korean (the bundled LiberationSans does not, so Korean names were blank).
            label=text.AddComponent<TextMeshPro>();label.font=PrototypeHud.Font;
            label.spriteAsset=UiIcons.Asset;label.fontSize=2.5f;label.alignment=TextAlignmentOptions.Center;label.rectTransform.sizeDelta=new Vector2(4,1);label.color=teamColor;
        }
        LineRenderer ActionLine(string name,int points,bool loop)
        {
            var line=new GameObject(name).AddComponent<LineRenderer>();line.transform.SetParent(action,false);
            line.useWorldSpace=false;line.loop=loop;line.positionCount=points;line.sharedMaterial=starMaterial;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;line.enabled=false;
            return line;
        }
        static void Ring(LineRenderer line,Vector3 centre,float radius)
        {
            int n=line.positionCount;
            for(int k=0;k<n;k++){float a=k*Mathf.PI*2/n;line.SetPosition(k,centre+new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,0));}
        }
        static void Tint(LineRenderer line,Color c,float alpha,float width){line.startColor=line.endColor=new Color(c.r,c.g,c.b,alpha);line.widthMultiplier=width;}
        void PresentActions(PlayerState p,Vector3 pos,Camera camera,float dt,float facingYaw)
        {
            action.position=pos;action.rotation=Quaternion.Euler(0,facingYaw,0);
            // First sight of a player: do not replay what happened before.
            if(seenPunch<0){seenCatchOk=p.catchSuccessCount;seenPunch=p.punchCount;seenPunchHit=p.punchHitCount;}
            if(p.catchSuccessCount!=seenCatchOk){seenCatchOk=p.catchSuccessCount;catchFlashAge=0;}
            if(p.punchCount!=seenPunch){seenPunch=p.punchCount;punchAge=0;}
            if(p.punchHitCount!=seenPunchHit){seenPunchHit=p.punchHitCount;punchHitAge=0;}
            catchFlashAge+=dt;punchAge+=dt;punchHitAge+=dt;
            Vector3 chest=new Vector3(0,1.15f,0);
            // Catch window: the hoop opens out in front and fades as the window runs out.
            float window=p.catchLeft>0&&p.hp>0?p.catchLeft/GameSimulation.CatchSeconds:0;
            catchHoop.enabled=window>0;
            if(window>0)
            {
                float open=1-window;
                Ring(catchHoop,chest+new Vector3(0,0,.7f+.2f*open),.42f+.18f*Mathf.Sin(Mathf.Min(1,open*3)*Mathf.PI*.5f));
                Tint(catchHoop,p.catchArmed?Color.white:teamColor,.45f+.5f*window,p.catchArmed?.11f:.07f);
            }
            const float FlashSeconds=.4f;
            catchFlash.enabled=catchFlashAge<FlashSeconds;
            if(catchFlash.enabled)
            {
                float t=catchFlashAge/FlashSeconds;
                Ring(catchFlash,chest+new Vector3(0,0,.8f),.5f+1.1f*t);Tint(catchFlash,new Color(1,.86f,.3f),1-t,.16f*(1-t)+.02f);
            }
            // Punch: a crescent sweeping across the front, wide and bright at the start.
            float punchT=punchAge/(GameSimulation.PunchSeconds*.8f);
            punchArc.enabled=punchT<1;
            if(punchArc.enabled)
            {
                int n=punchArc.positionCount;float reach=GameSimulation.PunchRange*(.55f+.45f*Mathf.Min(1,punchT*2.5f));
                float from=-80*Mathf.Deg2Rad,sweep=160*Mathf.Deg2Rad*Mathf.Min(1,punchT*2.2f);
                for(int k=0;k<n;k++){float a=from+sweep*k/(n-1);punchArc.SetPosition(k,chest+new Vector3(Mathf.Sin(a)*reach,.08f*Mathf.Sin(k*Mathf.PI/(n-1)),Mathf.Cos(a)*reach));}
                punchArc.widthCurve=new AnimationCurve(new Keyframe(0,.1f),new Keyframe(1,1));
                Tint(punchArc,Color.Lerp(Color.white,teamColor,punchT),1-punchT*punchT,.22f);
            }
            // A landed punch: a big gold burst where the fist met the rival.
            const float BurstSeconds=.35f;
            punchBurst.enabled=punchHitAge<BurstSeconds;
            if(punchBurst.enabled)
            {
                float t=punchHitAge/BurstSeconds;int n=punchBurst.positionCount;float size=.35f+.6f*Mathf.Sqrt(t);
                var tr=punchBurst.transform;tr.localPosition=chest+new Vector3(0,.05f,1.5f);
                if(camera)tr.rotation=camera.transform.rotation*Quaternion.Euler(0,0,t*60);
                for(int k=0;k<n;k++){float a=k*Mathf.PI*2/n,r=k%2==0?size:size*.38f;punchBurst.SetPosition(k,new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,0));}
                Tint(punchBurst,Color.Lerp(Color.white,new Color(1,.8f,.2f),t),1-t,.09f);
            }
        }
        void Dress(PlayerState p)
        {
            if(p.team!=shownTeam)
            {
                shownTeam=p.team;teamColor=p.team==2?ArenaView.Coral:ArenaView.Cyan;
                foreach(var m in teamParts)m.color=teamColor;
                suit.color=teamColor;label.color=teamColor;rollFx.Recolor(teamColor);
            }
            if(p.color!=shownColor)
            {
                shownColor=p.color;
                for(int i=0;i<bodyParts.Count;i++)bodyParts[i].color=Cosmetics.Body(p.color,bodyDefaults[i]);
            }
            if(p.hat!=shownHat)
            {
                shownHat=p.hat;if(hat)Object.Destroy(hat.gameObject);
                hat=Cosmetics.BuildHat(p.hat,Root.transform);
            }
        }
        public void Update(PlayerState p,BallState ball,Vector3 pos,Camera camera,float dt,bool local,float facingYaw)
        {
            float speed=dt>.001f?(pos-previous).magnitude/dt:0;previous=pos;
            Root.transform.position=pos;
            Dress(p);
            rollFx.Present(p);
            if(animated)animated.Present(p,ball,pos,Quaternion.Euler(0,facingYaw,0),dt,teamColor);
            else
            {
            Root.transform.rotation=Quaternion.Slerp(Root.transform.rotation,Quaternion.Euler(0,facingYaw,0),1-Mathf.Exp(-18*dt));
            float swing=Mathf.Sin(Time.time*12)*Mathf.Clamp01(speed/6)*20;
            LeftArm.localRotation=Quaternion.Euler(p.catchLeft>0?-75:swing,0,p.catchLeft>0?-25:8);
            bool releasing=ball.mode=="flying"&&ball.thrower==p.id&&ball.flightTime<.4f;
            float feint=p.fakeLeft>0?Mathf.Sin((1-p.fakeLeft/.48f)*Mathf.PI):0;
            float reach=releasing?Mathf.Sin(Mathf.Clamp01(ball.flightTime/.4f)*Mathf.PI):feint;
            RightArm.localRotation=Quaternion.Euler(p.catchLeft>0?-75:reach>0?Mathf.Lerp(-135,35,reach):p.charging?-120:-swing,0,p.catchLeft>0?25:-8);
            RightArm.localPosition=new Vector3(.47f,1+reach*.2f,p.charging?-.15f:.05f+reach*.55f);
            Body.localRotation=Quaternion.Euler(p.dashLeft>0?18:0,0,0);
            }
            // The hat follows the head bone (after the animator has posed it this frame).
            if(hat)
            {
                Vector3 top=head?head.position:pos+Vector3.up*1.57f;
                hat.position=top;hat.rotation=head?head.rotation*headToHat:Root.transform.rotation;
                hat.gameObject.SetActive(p.hp>0);
            }
            starFade=Mathf.MoveTowards(starFade,p.dazeLeft>0?1:0,dt*(p.dazeLeft>0?8:4));
            stars.gameObject.SetActive(starFade>0);
            if(starFade>0)
            {
                float spin=Time.time*300;
                for(int i=0;i<starLines.Length;i++)
                {
                    float a=(spin+i*120)*Mathf.Deg2Rad;var t=starLines[i].transform;
                    t.localPosition=new Vector3(Mathf.Cos(a)*.32f,Mathf.Sin(a*2)*.04f,Mathf.Sin(a)*.32f);
                    if(camera)t.rotation=camera.transform.rotation*Quaternion.Euler(0,0,Time.time*200+i*40);
                    t.localScale=Vector3.one*starFade;
                    Color c=Color.Lerp(new Color(1,.85f,.25f),Color.white,(Mathf.Sin(Time.time*12+i*2)+1)*.25f);
                    starLines[i].startColor=starLines[i].endColor=new Color(c.r,c.g,c.b,starFade);
                }
            }
            PresentActions(p,pos,camera,dt,facingYaw);
            Color shown=p.stunLeft>0?Color.Lerp(teamColor,Color.white,.5f):teamColor;
            suit.color=shown;foreach(var m in teamParts)m.color=shown;
            marker.localScale=new Vector3(p.catchLeft>0?1.8f:1.15f,.012f,p.catchLeft>0?1.8f:1.15f);
            label.text=p.name+"\n"+(p.hp==2?Dot+" "+Dot:p.hp==1?Dot+" "+UiIcons.Tag("ring"):"OUT");label.gameObject.SetActive(!local);
            if(camera)label.transform.rotation=camera.transform.rotation;
        }
    }

    // Real character models for the menus (lobby slots, profile preview) and the shop icons: a small studio
    // far below the arena, one camera per stand, drawn into render textures the UI shows with a RawImage.
    public sealed class ModelStand
    {
        static Transform studio;static int count;
        public readonly RenderTexture Texture;
        readonly Camera camera;readonly PlayerAvatar avatar;readonly Transform origin;
        readonly PlayerState state=new PlayerState{hp=2,grounded=true,name=""};
        static readonly BallState noBall=new BallState{mode="off"};
        static readonly BallState flyingBall=new BallState{mode="flying",power=.5f};
        readonly Vector3 cameraHome;readonly Transform ball;readonly TrailRenderer trail;readonly BallFlightVfx ballFx;Transform ballModel;int ballShown=-1;float clock;
        public static Transform Studio
        {
            get{if(!studio){studio=new GameObject("P90 Model Studio").transform;studio.position=new Vector3(0,-500,0);}return studio;}
        }
        public static Vector3 NextSpot(){return Studio.position+new Vector3(count++*14,0,0);}
        public ModelStand(int width,int height,bool withBall)
        {
            origin=new GameObject("Model stand").transform;origin.SetParent(Studio,false);origin.position=NextSpot();
            avatar=new PlayerAvatar(0,origin);
            Texture=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){antiAliasing=4,name="Model stand"};
            camera=new GameObject("Stand camera").AddComponent<Camera>();camera.transform.SetParent(origin,false);
            cameraHome=new Vector3(0,1.08f,withBall?4.3f:3.7f);camera.transform.localPosition=cameraHome;camera.transform.localRotation=Quaternion.Euler(4,180,0);
            camera.fieldOfView=30;camera.nearClipPlane=.1f;camera.farClipPlane=9;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(0,0,0,0);camera.targetTexture=Texture;camera.enabled=false;
            Lamp(origin,new Vector3(1.4f,2.6f,2.4f),new Color(1,.97f,.92f),3.2f);
            Lamp(origin,new Vector3(-1.8f,2.2f,-1.6f),new Color(.55f,.8f,1),2.4f);
            if(withBall)
            {
                ball=new GameObject("Preview ball").transform;ball.SetParent(origin,false);
                // The same trail the game draws behind a thrown ball.
                trail=ball.gameObject.AddComponent<TrailRenderer>();
                ballFx=ball.gameObject.AddComponent<BallFlightVfx>();ballFx.Initialize(trail);
                // The model has its own seams; the drawn ones belong to the plain sphere (as in the game).
                for(int i=ball.childCount-1;i>=0;i--)if(ball.GetChild(i).name.StartsWith("Ball seam"))Object.Destroy(ball.GetChild(i).gameObject);
                ball.gameObject.SetActive(false);
            }
            origin.gameObject.SetActive(false);
        }
        static void Lamp(Transform parent,Vector3 position,Color color,float intensity)
        {
            var l=new GameObject("Studio lamp").AddComponent<Light>();l.transform.SetParent(parent,false);l.transform.localPosition=position;
            l.type=LightType.Point;l.range=7;l.color=color;l.intensity=intensity;l.shadows=LightShadows.None;
        }
        public bool Visible{set{if(origin.gameObject.activeSelf!=value)origin.gameObject.SetActive(value);camera.enabled=value;}}
        // What the stand shows: the character alone, the character with a ball flying past (trail), or the ball alone.
        public enum Show{Character,Trail,Ball}
        // Pose the stand: team colour, bought colour and hat, facing yaw (0 = towards the camera).
        public void Present(int team,int color,int hat,float yaw,float dt){Present(team,color,hat,0,0,Show.Character,yaw,dt);}
        public void Present(int team,int color,int hat,int trailIndex,int skin,Show show,float yaw,float dt)
        {
            clock+=dt;
            state.team=team;state.color=color;state.hat=hat;
            // The trail needs room: the camera steps back while the ball circles.
            camera.transform.localPosition=Vector3.Lerp(camera.transform.localPosition,show==Show.Trail?new Vector3(0,1.02f,5.6f):cameraHome,1-Mathf.Exp(-10*dt));
            avatar.Root.SetActive(show!=Show.Ball);
            if(show!=Show.Ball)avatar.Update(state,noBall,origin.position,camera,dt,true,yaw);
            if(!ball)return;
            bool on=show!=Show.Character;
            if(ball.gameObject.activeSelf!=on){ball.gameObject.SetActive(on);ballFx.ResetPresentation();}
            if(!on)return;
            if(skin!=ballShown)
            {
                ballShown=skin;if(ballModel)Object.Destroy(ballModel.gameObject);
                ballModel=Cosmetics.BuildBall(skin,ball,out _);
                if(!ballModel)ballModel=ArenaView.Shape("Ball",PrimitiveType.Sphere,ball,Vector3.zero,Vector3.one*2,ArenaView.Surface(new Color(1,.65f,.12f)),false).transform;
                foreach(var r in ballModel.GetComponentsInChildren<Renderer>())r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if(show==Show.Ball)
            {
                // The ball on its own, large; dragging turns it.
                ballFx.Present(noBall,null);trail.Clear();
                ball.localScale=Vector3.one;ball.localPosition=new Vector3(0,1.05f,0);ballModel.localScale=Vector3.one*.62f;
                ball.localRotation=Quaternion.Euler(18,yaw+clock*12,0);return;
            }
            // Trail: the ball (game size) circles the character smoothly, drawing the game's own flight trail.
            // As in the game: the ball node is the ball's diameter (a little smaller here), the radius-1 model half of it.
            ball.localScale=Vector3.one*.5f;ballModel.localScale=Vector3.one*.5f;ballModel.localPosition=Vector3.zero;
            float a=clock*4.2f;
            ball.localRotation=Quaternion.identity;
            ball.localPosition=new Vector3(Mathf.Sin(a)*.85f,1.0f+Mathf.Sin(a)*.22f,Mathf.Cos(a)*.9f);
            ballModel.Rotate(new Vector3(150,90,60)*dt,Space.Self);
            ballFx.Present(flyingBall,null,0,Cosmetics.Trail(trailIndex,out Color tc)?tc:(Color?)null);
        }
    }

    // Shop icons drawn from the real models: each hat on its own, each ball trail as a ball with its streak.
    // Rendered once into a small texture (the camera is on for two frames, then off).
    public static class ModelIcons
    {
        static readonly System.Collections.Generic.Dictionary<string,RenderTexture> cache=new System.Collections.Generic.Dictionary<string,RenderTexture>();
        static readonly System.Collections.Generic.List<(Camera camera,int frames,GameObject rig)> pending=new System.Collections.Generic.List<(Camera,int,GameObject)>();
        public static Texture Hat(int index){return index<=0?null:Get("hat"+index,rig=>{var h=Cosmetics.BuildHat(index,rig);if(h)h.localRotation=Quaternion.Euler(0,-28,0);},Vector3.zero,new Vector3(18,180,0),26);}
        public static Texture Ball(int index)
        {
            return Get("ball"+index,rig=>{var m=Cosmetics.BuildBall(index,rig,out _);if(m){m.localScale=Vector3.one*.3f;m.localRotation=Quaternion.Euler(20,-30,0);}},Vector3.zero,new Vector3(10,180,0),26);
        }
        public static Texture Trail(int index)
        {
            return Get("trail"+index,rig=>
            {
                Color c=index<=0?new Color(1,.55f,.1f):Cosmetics.Trails[index].swatch;
                ArenaView.Shape("Ball",PrimitiveType.Sphere,rig,new Vector3(.34f,0,0),Vector3.one*.26f,ArenaView.Surface(new Color(1,.65f,.12f),.5f),false);
                var line=new GameObject("Streak").AddComponent<LineRenderer>();line.transform.SetParent(rig,false);line.useWorldSpace=false;
                var source=Resources.Load<Material>("P90Trail");line.sharedMaterial=source?new Material(source):ArenaView.Surface(Color.white,1);
                line.positionCount=12;for(int i=0;i<12;i++){float t=i/11f;line.SetPosition(i,new Vector3(.3f-t*.8f,Mathf.Sin(t*2.6f)*.1f,0));}
                line.widthCurve=new AnimationCurve(new Keyframe(0,.22f),new Keyframe(1,0));
                var g=new Gradient();
                if(index==5)g.SetKeys(new[]{new GradientColorKey(Color.HSVToRGB(0,.75f,1),0),new GradientColorKey(Color.HSVToRGB(.33f,.75f,1),.4f),new GradientColorKey(Color.HSVToRGB(.66f,.75f,1),.8f)},
                    new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});
                else g.SetKeys(new[]{new GradientColorKey(c,0),new GradientColorKey(c,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});
                line.colorGradient=g;
            },new Vector3(-.05f,0,1.3f),new Vector3(0,180,0),40);
        }
        static Texture Get(string key,System.Action<Transform> build,Vector3 cameraPosition,Vector3 cameraAngles,float fov)
        {
            if(cache.TryGetValue(key,out var texture)&&texture)return texture;
            var rig=new GameObject("Icon "+key).transform;rig.SetParent(ModelStand.Studio,false);rig.position=ModelStand.NextSpot();
            build(rig);
            texture=new RenderTexture(160,160,24,RenderTextureFormat.ARGB32){antiAliasing=4,name="Icon "+key};
            var camera=new GameObject("Icon camera").AddComponent<Camera>();camera.transform.SetParent(rig,false);
            camera.transform.localPosition=cameraPosition;camera.transform.localRotation=Quaternion.Euler(cameraAngles);
            // Framing: a zero camera position means "fit the model": look at its bounds from the front, tilted down.
            if(cameraPosition==Vector3.zero)
            {
                Bounds b=new Bounds(rig.position,Vector3.zero);bool any=false;
                // Renderer.bounds is only updated next frame, so measure the meshes through their transforms.
                foreach(var f in rig.GetComponentsInChildren<MeshFilter>())
                {
                    if(!f.sharedMesh)continue;Bounds m=f.sharedMesh.bounds;
                    for(int c=0;c<8;c++)
                    {
                        Vector3 corner=f.transform.TransformPoint(m.center+Vector3.Scale(m.extents,new Vector3(c%2==0?-1:1,c/2%2==0?-1:1,c<4?-1:1)));
                        if(!any){b=new Bounds(corner,Vector3.zero);any=true;}else b.Encapsulate(corner);
                    }
                }
                float distance=b.extents.magnitude/Mathf.Sin(fov*.5f*Mathf.Deg2Rad)*.68f;
                Vector3 from=Quaternion.Euler(-cameraAngles.x,0,0)*Vector3.forward;
                camera.transform.position=b.center+from*distance;camera.transform.rotation=Quaternion.LookRotation(-from);camera.farClipPlane=distance*3;
            }
            camera.fieldOfView=fov;camera.nearClipPlane=.05f;camera.farClipPlane=5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(0,0,0,0);
            camera.targetTexture=texture;
            var lamp=new GameObject("Icon lamp").AddComponent<Light>();lamp.transform.SetParent(rig,false);lamp.transform.localPosition=new Vector3(.8f,1.2f,1.4f);
            lamp.type=LightType.Point;lamp.range=5;lamp.intensity=3;
            cache[key]=texture;pending.Add((camera,0,rig.gameObject));return texture;
        }
        // Called every frame by the HUD: turns icon cameras off once they have drawn.
        public static void Tick()
        {
            for(int i=pending.Count-1;i>=0;i--)
            {
                var p=pending[i];
                if(!p.camera){pending.RemoveAt(i);continue;}
                if(p.frames>=2){p.camera.enabled=false;p.rig.SetActive(false);pending.RemoveAt(i);}
                else pending[i]=(p.camera,p.frames+1,p.rig);
            }
        }
    }
}
