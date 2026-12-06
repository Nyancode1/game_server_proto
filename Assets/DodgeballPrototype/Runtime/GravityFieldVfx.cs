using UnityEngine;

namespace DodgeballPrototype
{
    // Plays once per server field event (WorldState.fieldId): two rings collapse inward toward the caster,
    // showing the 7 m radius, then a flash. Purely visual; the steal itself already happened on the server.
    public sealed class GravityFieldVfx : MonoBehaviour
    {
        const float Duration=.75f;
        LineRenderer outer,inner;Light glow;Material material;
        int lastField=-1;float age=10;Color color;Vector3 center;bool stole;
        void Awake()
        {
            material=new Material(Resources.Load<Material>("P90Trail"));
            outer=Ring("Field edge",.16f);inner=Ring("Field pull",.08f);
            glow=gameObject.AddComponent<Light>();glow.type=LightType.Point;glow.range=GameSimulation.FieldRadius*1.4f;glow.enabled=false;
        }
        LineRenderer Ring(string name,float width)
        {
            var line=new GameObject(name).AddComponent<LineRenderer>();line.transform.SetParent(transform,false);
            line.useWorldSpace=false;line.loop=true;line.positionCount=72;line.widthMultiplier=width;line.sharedMaterial=material;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.enabled=false;
            for(int i=0;i<72;i++){float a=i*Mathf.PI*2/72;line.SetPosition(i,new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)));}
            return line;
        }
        public void Observe(WorldState world)
        {
            if(world==null)return;
            if(lastField<0){lastField=world.fieldId;return;}   // joining mid-match must not replay an old cast
            if(world.fieldId==lastField)return;
            lastField=world.fieldId;age=0;stole=world.fieldStole;
            center=ArenaView.ToUnity(world.fieldPosition)+Vector3.up*.08f;
            var caster=System.Array.Find(world.players,p=>p.id==world.fieldOwner);
            color=Color.Lerp(caster!=null&&caster.team==2?ArenaView.Coral:ArenaView.Cyan,new Color(.62f,.4f,1f),.55f);
        }
        public void ResetPresentation(){lastField=-1;age=10;outer.enabled=inner.enabled=glow.enabled=false;}
        void Update()
        {
            age+=Time.deltaTime;bool on=age<Duration;
            outer.enabled=inner.enabled=glow.enabled=on;if(!on)return;
            float t=age/Duration,radius=GameSimulation.FieldRadius;
            transform.position=center;
            // The edge appears at full radius, then both rings sweep inward: the ball is being pulled in.
            float edge=Mathf.Lerp(radius,radius*.15f,Mathf.SmoothStep(0,1,t));
            float pull=Mathf.Lerp(radius*.6f,0,Mathf.SmoothStep(0,1,Mathf.Clamp01(t*1.4f)));
            outer.transform.localScale=new Vector3(edge,1,edge);inner.transform.localScale=new Vector3(pull,1,pull);
            float alpha=1-t*t;
            Color c=new Color(color.r,color.g,color.b,alpha);
            outer.startColor=outer.endColor=c;inner.startColor=inner.endColor=new Color(1,1,1,alpha*.7f);
            glow.color=color;glow.intensity=(stole?7:4)*alpha;
        }
    }
}
