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
        public static GameObject Build()
        {
            var root=new GameObject("P90 Arena");
            var floor=Surface(new Color(.12f,.17f,.21f));var wall=Surface(new Color(.28f,.35f,.39f));
            var platform=Surface(new Color(.19f,.29f,.33f));var dark=Surface(new Color(.045f,.065f,.09f));
            var cyan=Surface(Cyan,.5f);var orange=Surface(Coral,.4f);var white=Surface(new Color(.52f,.65f,.68f));
            float span=ArenaMap.HalfSize*2+1,h=ArenaMap.HalfSize;
            Shape("Court",PrimitiveType.Cube,root.transform,new Vector3(0,-.3f,0),new Vector3(span,.6f,span),floor);
            var palette=new Palette(wall,white,cyan,orange,dark);
            foreach(ArenaBox box in ArenaMap.Boxes)
            {
                // Boundaries stay simple primitives: a 49 m wall would stretch the kit's panel detail.
                if(box.name.Contains("boundary")||!Kit(box,root.transform,palette))
                {
                    Material accent=box.center.z<0?cyan:box.center.z>0?orange:white;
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
            BuildZones(root.transform,span,dark,white,cyan,orange);
            foreach(V3 point in ArenaMap.BallSpawns)
            {
                Vector3 p=ToUnity(point);p.y-=ArenaMap.BallRadius;
                Shape("Ball spawn pad",PrimitiveType.Cylinder,root.transform,p,new Vector3(1.6f,.018f,1.6f),dark,false);
                Shape("Spawn pad mark",PrimitiveType.Cylinder,root.transform,p+Vector3.up*.025f,new Vector3(.7f,.02f,.7f),white,false);
            }
            for(int i=0;i<4;i++)
            {
                float x=i%2==0?-h+1.5f:h-1.5f,z=i<2?-h+1.5f:h-1.5f;
                Shape("Floodlight mast",PrimitiveType.Cube,root.transform,new Vector3(x,4,z),new Vector3(.2f,8,.2f),dark,false);
                Shape("Floodlight",PrimitiveType.Cube,root.transform,new Vector3(x,8,z),new Vector3(1.2f,.18f,.6f),white,false);
            }
            var lighting=new GameObject("Arena Sun");lighting.transform.SetParent(root.transform);lighting.transform.rotation=Quaternion.Euler(48,-35,0);
            var light=lighting.AddComponent<Light>();light.type=LightType.Directional;light.color=new Color(.93f,.96f,1);light.intensity=1.8f;light.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.5f,.57f,.65f);
            RenderSettings.fog=true;RenderSettings.fogColor=new Color(.055f,.085f,.12f);RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=60;RenderSettings.fogEndDistance=130;
            return root;
        }
        // Each zone gets its own floor so players can tell where they are at a glance:
        // yard = rusty concrete with hazard stripes, centre = dark steel, plaza = pale tiles, bases = team colour.
        static void BuildZones(Transform root,float span,Material dark,Material white,Material cyan,Material coral)
        {
            float h=ArenaMap.HalfSize-.5f;
            var yard=Surface(new Color(.22f,.16f,.11f));var plaza=Surface(new Color(.38f,.42f,.45f));var steel=Surface(new Color(.1f,.13f,.17f));
            var baseA=Surface(new Color(.06f,.2f,.24f));var baseB=Surface(new Color(.26f,.1f,.09f));
            var hazard=Surface(new Color(.95f,.68f,.12f),.25f);var groove=Surface(new Color(.27f,.31f,.34f));var rust=Surface(new Color(.3f,.2f,.13f));
            var water=Surface(new Color(.12f,.5f,.75f),.35f);
            Shape("Floor yard",PrimitiveType.Cube,root,new Vector3(-(9+h)/2,.003f,0),new Vector3(h-9,.006f,30),yard,false);
            Shape("Floor centre",PrimitiveType.Cube,root,new Vector3(0,.003f,0),new Vector3(18,.006f,30),steel,false);
            Shape("Floor plaza",PrimitiveType.Cube,root,new Vector3((9+h)/2,.003f,0),new Vector3(h-9,.006f,30),plaza,false);
            Shape("Floor base south",PrimitiveType.Cube,root,new Vector3(0,.003f,-(15+h)/2),new Vector3(2*h,.006f,h-15),baseA,false);
            Shape("Floor base north",PrimitiveType.Cube,root,new Vector3(0,.003f,(15+h)/2),new Vector3(2*h,.006f,h-15),baseB,false);
            // Yard: concrete slab seams and hazard stripes at both entrances.
            for(float x=-h+3;x<-9;x+=3)Shape("Yard seam",PrimitiveType.Cube,root,new Vector3(x,.008f,0),new Vector3(.05f,.006f,30),rust,false);
            foreach(float z in new[]{-14.6f,14.6f})
                for(float x=-h+.5f;x<-9.5f;x+=1.2f)
                    Shape("Yard hazard stripe",PrimitiveType.Cube,root,new Vector3(x,.009f,z),new Vector3(.55f,.006f,.5f),hazard,false);
            // Centre: steel plate grid and the lane markings toward each ramp.
            for(float x=-8;x<=8;x+=2)Shape("Centre plate X",PrimitiveType.Cube,root,new Vector3(x,.008f,0),new Vector3(.03f,.006f,30),dark,false);
            for(float z=-14;z<=14;z+=2)Shape("Centre plate Z",PrimitiveType.Cube,root,new Vector3(0,.008f,z),new Vector3(18,.006f,.03f),dark,false);
            Shape("South ramp lane",PrimitiveType.Cube,root,new Vector3(0,.01f,-12),new Vector3(.12f,.006f,6),cyan,false);
            Shape("North ramp lane",PrimitiveType.Cube,root,new Vector3(0,.01f,12),new Vector3(.12f,.006f,6),coral,false);
            // Plaza: 1.5 m tile grid and shallow water inside the fountain rim.
            for(float x=9+1.5f;x<h;x+=1.5f)Shape("Plaza tile X",PrimitiveType.Cube,root,new Vector3(x,.008f,0),new Vector3(.035f,.006f,30),groove,false);
            for(float z=-15+1.5f;z<15;z+=1.5f)Shape("Plaza tile Z",PrimitiveType.Cube,root,new Vector3((9+h)/2,.008f,z),new Vector3(h-9,.006f,.035f),groove,false);
            Shape("Fountain water",PrimitiveType.Cube,root,new Vector3(17,.12f,0),new Vector3(4.4f,.02f,5.2f),water,false);
            // Bases: team baseline in front of the half walls.
            Shape("South baseline",PrimitiveType.Cube,root,new Vector3(0,.012f,-15.2f),new Vector3(2*h,.006f,.12f),cyan,false);
            Shape("North baseline",PrimitiveType.Cube,root,new Vector3(0,.012f,15.2f),new Vector3(2*h,.006f,.12f),coral,false);
        }
        sealed class Palette
        {
            public readonly Material wall,trim,cyan,coral,dark;
            public readonly Material[] containers;public readonly Material wood,woodLight,stone,stoneLight,gold,lamp,pole;
            public Palette(Material wall,Material trim,Material cyan,Material coral,Material dark)
            {
                this.wall=wall;this.trim=trim;this.cyan=cyan;this.coral=coral;this.dark=dark;
                containers=new[]{Surface(new Color(.62f,.24f,.12f)),Surface(new Color(.15f,.38f,.55f)),Surface(new Color(.72f,.52f,.14f))};
                wood=Surface(new Color(.45f,.3f,.17f));woodLight=Surface(new Color(.6f,.42f,.24f));
                stone=Surface(new Color(.62f,.64f,.66f));stoneLight=Surface(new Color(.8f,.81f,.82f));
                gold=Surface(new Color(.95f,.72f,.25f),.6f);lamp=Surface(new Color(1,.9f,.65f),2.2f);pole=Surface(new Color(.25f,.28f,.31f));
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
        public readonly GameObject Root;public readonly Transform Body,LeftArm,RightArm;
        readonly Transform marker;readonly TMP_Text label;readonly Material suit;readonly Color teamColor;
        readonly P90AvatarAnimator animated;
        readonly RollVfx rollFx;
        // Dazed after a hit: little stars circling above the head.
        readonly Transform stars;readonly LineRenderer[] starLines=new LineRenderer[3];float starFade;
        static Material starMaterial;
        public Transform BallGrip {get{return animated?animated.Grip:null;}}
        Vector3 previous;
        public PlayerAvatar(int id,Transform parent)
        {
            teamColor=id==1?ArenaView.Cyan:ArenaView.Coral;suit=ArenaView.Surface(teamColor);
            var dark=ArenaView.Surface(new Color(.035f,.055f,.085f));var bright=ArenaView.Surface(Color.white);
            Root=new GameObject("Player "+id);Root.transform.SetParent(parent);
            rollFx=Root.AddComponent<RollVfx>();rollFx.Initialize(teamColor);
            var model=Resources.Load<GameObject>("P90Player");
            if(model)
            {
                var instance=Object.Instantiate(model,Root.transform,false);animated=instance.GetComponent<P90AvatarAnimator>();
                Body=instance.transform;
                LeftArm=System.Array.Find(instance.GetComponentsInChildren<Transform>(),t=>t.name=="UpperArm.L");
                RightArm=System.Array.Find(instance.GetComponentsInChildren<Transform>(),t=>t.name=="UpperArm.R");
            }
            else
            {
            Body=ArenaView.Shape("Suit",PrimitiveType.Capsule,Root.transform,new Vector3(0,.9f,0),new Vector3(.72f,.85f,.72f),suit,false).transform;
            ArenaView.Shape("Helmet",PrimitiveType.Sphere,Root.transform,new Vector3(0,1.55f,.02f),Vector3.one*.61f,dark,false);
            ArenaView.Shape("Visor",PrimitiveType.Cube,Root.transform,new Vector3(0,1.57f,.28f),new Vector3(.42f,.13f,.09f),bright,false);
            LeftArm=ArenaView.Shape("Left glove",PrimitiveType.Capsule,Root.transform,new Vector3(-.47f,1,.05f),new Vector3(.22f,.35f,.22f),dark,false).transform;
            RightArm=ArenaView.Shape("Right glove",PrimitiveType.Capsule,Root.transform,new Vector3(.47f,1,.05f),new Vector3(.22f,.35f,.22f),dark,false).transform;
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
            var text=new GameObject("Player label");text.layer=2;text.transform.SetParent(Root.transform,false);text.transform.localPosition=new Vector3(0,2.25f,0);
            label=text.AddComponent<TextMeshPro>();label.font=Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            label.fontSize=2.5f;label.alignment=TextAlignmentOptions.Center;label.rectTransform.sizeDelta=new Vector2(4,1);label.color=teamColor;
        }
        public void Update(PlayerState p,BallState ball,Vector3 pos,Camera camera,float dt,bool local,float facingYaw)
        {
            float speed=dt>.001f?(pos-previous).magnitude/dt:0;previous=pos;
            Root.transform.position=pos;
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
            suit.color=p.stunLeft>0?Color.Lerp(teamColor,Color.white,.5f):teamColor;
            marker.localScale=new Vector3(p.catchLeft>0?1.8f:1.15f,.012f,p.catchLeft>0?1.8f:1.15f);
            label.text=p.name+"\n"+(p.hp==2?"● ●":p.hp==1?"● ○":"○ ○");label.gameObject.SetActive(!local);
            if(camera)label.transform.rotation=camera.transform.rotation;
        }
    }
}
