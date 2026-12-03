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
            float span=ArenaMap.HalfSize*2+1;
            Shape("Court",PrimitiveType.Cube,root.transform,new Vector3(0,-.3f,0),new Vector3(span,.6f,span),floor);
            foreach(ArenaBox box in ArenaMap.Boxes)
            {
                Material surface=box.name.Contains("tower")?dark:box.platform?platform:wall;
                Shape(box.name,PrimitiveType.Cube,root.transform,ToUnity(box.center),ToUnity(box.size),surface);
                if(box.platform)
                    Shape(box.name+" tread",PrimitiveType.Cube,root.transform,ToUnity(box.center)+Vector3.up*(box.size.y*.5f+.018f),new Vector3(box.size.x,.035f,box.size.z),white,false);
                if(!box.platform)
                    Shape(box.name+" cap",PrimitiveType.Cube,root.transform,ToUnity(box.center)+Vector3.up*(box.size.y/2+.025f),new Vector3(box.size.x+.035f,.045f,box.size.z+.035f),box.center.x<0?cyan:orange,false);
            }
            foreach(var ramp in ArenaMap.Ramps)
            {
                var go=new GameObject(ramp.name,typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));go.transform.SetParent(root.transform,false);
                var mesh=RampMesh(ramp);go.GetComponent<MeshFilter>().sharedMesh=mesh;
                go.GetComponent<MeshRenderer>().sharedMaterials=new[]{white,platform};go.GetComponent<MeshCollider>().sharedMesh=mesh;
            }
            for(int i=-(int)ArenaMap.HalfSize+2;i<=ArenaMap.HalfSize-2;i+=2)
            {
                Shape("Court grid X",PrimitiveType.Cube,root.transform,new Vector3(i,.009f,0),new Vector3(.015f,.012f,span-2),dark,false);
                Shape("Court grid Z",PrimitiveType.Cube,root.transform,new Vector3(0,.009f,i),new Vector3(span-2,.012f,.015f),dark,false);
            }
            Shape("Midfield",PrimitiveType.Cube,root.transform,new Vector3(0,.02f,0),new Vector3(span-2,.015f,.055f),white,false);
            Shape("Cyan baseline",PrimitiveType.Cube,root.transform,new Vector3(0,.02f,-20),new Vector3(span-4,.015f,.11f),cyan,false);
            Shape("Coral baseline",PrimitiveType.Cube,root.transform,new Vector3(0,.02f,20),new Vector3(span-4,.015f,.11f),orange,false);
            foreach(float x in new[]{-12f,12f})
                Shape("Outer route stripe",PrimitiveType.Cube,root.transform,new Vector3(x,.025f,0),new Vector3(.08f,.02f,40),x<0?cyan:orange,false);
            foreach(V3 point in ArenaMap.BallSpawns)
            {
                Vector3 p=ToUnity(point);p.y-=ArenaMap.BallRadius;
                Shape("Ball spawn pad",PrimitiveType.Cylinder,root.transform,p,new Vector3(1.8f,.018f,1.8f),dark,false);
                Shape("Spawn pad mark",PrimitiveType.Cylinder,root.transform,p+Vector3.up*.025f,new Vector3(.75f,.02f,.75f),white,false);
            }
            for(int i=0;i<4;i++)
            {
                float x=i%2==0?-20.5f:20.5f,z=i<2?-20.5f:20.5f;
                Shape("Floodlight mast",PrimitiveType.Cube,root.transform,new Vector3(x,3,z),new Vector3(.16f,6,.16f),dark,false);
                Shape("Floodlight",PrimitiveType.Cube,root.transform,new Vector3(x,6,z),new Vector3(.9f,.15f,.45f),white,false);
            }
            var lighting=new GameObject("Arena Sun");lighting.transform.SetParent(root.transform);lighting.transform.rotation=Quaternion.Euler(48,-35,0);
            var light=lighting.AddComponent<Light>();light.type=LightType.Directional;light.color=new Color(.93f,.96f,1);light.intensity=1.8f;light.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.5f,.57f,.65f);
            RenderSettings.fog=true;RenderSettings.fogColor=new Color(.055f,.085f,.12f);RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=50;RenderSettings.fogEndDistance=120;
            return root;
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
            suit.color=p.stunLeft>0?Color.Lerp(teamColor,Color.white,.5f):teamColor;
            marker.localScale=new Vector3(p.catchLeft>0?1.8f:1.15f,.012f,p.catchLeft>0?1.8f:1.15f);
            label.text=p.name+"\n"+(p.hp==2?"● ●":p.hp==1?"● ○":"○ ○");label.gameObject.SetActive(!local);
            if(camera)label.transform.rotation=camera.transform.rotation;
        }
    }
}
