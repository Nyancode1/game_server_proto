using UnityEngine;

namespace DodgeballPrototype
{
    [DefaultExecutionOrder(200)]
    public sealed class BallFlightVfx : MonoBehaviour
    {
        TrailRenderer outer,core;ParticleSystem sparks,impact;Transform heldGrip;
        Material material;Texture2D texture;bool flying;
        GameObject explosionRoot;ParticleSystem explosion,smoke,flash;LineRenderer shockwave;Light explosionLight;
        float explosionAge=10;int lastExplosion=-1,lastOwner;bool visible=true;
        // Point-blank hit shockwave: two expanding rings and a light flash at the impact.
        GameObject shockRoot;LineRenderer shockRing,shockRingInner;Light shockLight;float shockAge=10;int lastShock=-1;
        public const float ShockVisualSeconds=.45f;
        public void Initialize(TrailRenderer existing)
        {
            material=new Material(Resources.Load<Material>("P90Trail"));
            texture=new Texture2D(32,32,TextureFormat.RGBA32,false){name="Soft trail",wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)
            {float d=Vector2.Distance(new Vector2(x,y),new Vector2(15.5f,15.5f))/16;texture.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-d),1.4f)));}
            texture.Apply();material.SetTexture("_BaseMap",texture);
            outer=existing;ConfigureTrail(outer,.55f,.48f);
            var coreObject=new GameObject("Hot trail core");coreObject.transform.SetParent(transform,false);core=coreObject.AddComponent<TrailRenderer>();ConfigureTrail(core,.14f,.28f);
            sparks=Particles("Flight sparks",.35f,.08f);impact=Particles("Impact sparks",.45f,.1f);
            explosionRoot=new GameObject("Ball explosion");explosionRoot.transform.SetParent(transform.parent,false);
            explosion=Particles("Explosion embers",.7f,.16f);smoke=Particles("Explosion smoke",.85f,.45f);flash=Particles("Explosion flash",.2f,1.8f);
            foreach(var ps in new[]{explosion,smoke,flash})ps.transform.SetParent(explosionRoot.transform,false);
            var blastMain=explosion.main;blastMain.startSpeed=0;
            var smokeMain=smoke.main;smokeMain.startSpeed=0;
            var flashMain=flash.main;flashMain.startSpeed=0;
            var growth=smoke.sizeOverLifetime;growth.enabled=true;growth.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.4f,1,1.6f));
            shockwave=new GameObject("Expanding shockwave").AddComponent<LineRenderer>();shockwave.transform.SetParent(explosionRoot.transform,false);
            shockwave.useWorldSpace=false;shockwave.loop=true;shockwave.positionCount=64;shockwave.sharedMaterial=material;shockwave.enabled=false;
            for(int i=0;i<64;i++){float angle=i*Mathf.PI*2/64;shockwave.SetPosition(i,new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)));}
            explosionLight=explosionRoot.AddComponent<Light>();explosionLight.color=new Color(1,.35f,.05f);explosionLight.range=5;explosionLight.enabled=false;
            shockRoot=new GameObject("Hit shockwave");shockRoot.transform.SetParent(transform.parent,false);
            shockRing=Ring("Shock ring",shockRoot.transform);shockRingInner=Ring("Shock ring inner",shockRoot.transform);
            shockLight=shockRoot.AddComponent<Light>();shockLight.color=new Color(.7f,.9f,1f);shockLight.range=7;shockLight.enabled=false;
            var emission=sparks.emission;emission.rateOverTime=38;
            var shape=sparks.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.08f;
            var seamMaterial=ArenaView.Surface(new Color(.12f,.055f,.015f));
            for(int axis=0;axis<3;axis++)
            {
                var seam=new GameObject("Ball seam "+axis);seam.transform.SetParent(transform,false);
                var line=seam.AddComponent<LineRenderer>();line.useWorldSpace=false;line.loop=true;line.positionCount=48;line.widthMultiplier=.027f;
                line.sharedMaterial=seamMaterial;
                for(int i=0;i<48;i++)
                {float a=i*Mathf.PI*2/48;Vector3 p=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*.503f;
                    if(axis==1)p=new Vector3(p.x,0,p.y);if(axis==2)p=new Vector3(0,p.x,p.y);line.SetPosition(i,p);}
            }
        }
        LineRenderer Ring(string name,Transform parent)
        {
            var ring=new GameObject(name).AddComponent<LineRenderer>();ring.transform.SetParent(parent,false);
            ring.useWorldSpace=false;ring.loop=true;ring.positionCount=72;ring.sharedMaterial=material;ring.enabled=false;
            ring.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            for(int i=0;i<72;i++){float angle=i*Mathf.PI*2/72;ring.SetPosition(i,new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)));}
            return ring;
        }
        public void ObserveShock(WorldState world)
        {
            if(lastShock<0){lastShock=world.shockId;return;}
            if(lastShock==world.shockId)return;
            lastShock=world.shockId;
            if(world.time-world.shockTime>1)return;
            Vector3 position=ArenaView.ToUnity(world.shockPosition);
            shockRoot.transform.position=new Vector3(position.x,Mathf.Max(.15f,position.y-.6f),position.z);shockAge=0;
            explosion.Play();flash.Play();
            for(int i=0;i<36;i++)
            {
                Vector3 dir=Random.onUnitSphere;dir.y=Mathf.Abs(dir.y)*.4f;
                explosion.Emit(new ParticleSystem.EmitParams{position=position,velocity=dir.normalized*Random.Range(5f,9f),
                    startColor=Color.Lerp(new Color(.5f,.85f,1f),Color.white,Random.value),startSize=Random.Range(.06f,.14f),startLifetime=Random.Range(.2f,.45f)},1);
            }
            flash.Emit(new ParticleSystem.EmitParams{position=position,velocity=Vector3.zero,startColor=new Color(.75f,.92f,1f),startSize=2.6f,startLifetime=.14f},1);
        }
        void ConfigureTrail(TrailRenderer trail,float width,float time)
        {
            trail.sharedMaterial=material;trail.time=time;trail.widthMultiplier=width;trail.minVertexDistance=.035f;
            trail.widthCurve=AnimationCurve.EaseInOut(0,1,1,0);trail.numCapVertices=4;trail.numCornerVertices=3;
            trail.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;trail.receiveShadows=false;trail.emitting=false;
        }
        ParticleSystem Particles(string name,float life,float size)
        {
            var go=new GameObject(name);go.transform.SetParent(transform,false);var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=true;main.startLifetime=new ParticleSystem.MinMaxCurve(life*.5f,life);main.startSize=new ParticleSystem.MinMaxCurve(size*.4f,size);
            main.startSpeed=.7f;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=100;main.playOnAwake=false;
            var emission=ps.emission;emission.rateOverTime=0;
            var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;
            renderer.renderMode=ParticleSystemRenderMode.Billboard;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var fade=ps.colorOverLifetime;fade.enabled=true;fade.color=Gradient(Color.white,1);
            return ps;
        }
        static Gradient Gradient(Color color,float alpha)
        {
            var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(color,.2f),new GradientColorKey(color,1)},
                new[]{new GradientAlphaKey(alpha,0),new GradientAlphaKey(alpha*.65f,.45f),new GradientAlphaKey(0,1)});return gradient;
        }
        // Rally heat colours: 1 gold, 2 red-hot, 3 blue-white.
        public static Color HeatColor(int heat)
        {return heat>=3?new Color(.35f,.78f,1f):heat==2?new Color(1,.26f,.08f):heat==1?new Color(1,.8f,.18f):new Color(1,.65f,.08f);}
        // tint: the thrower's bought trail colour (look only); heat and bomb colours still win, they carry game information.
        public void Present(BallState ball,Transform grip,int heat=0,Color? tint=null)
        {
            bool next=ball.mode=="flying";heldGrip=ball.mode=="held"?grip:null;lastOwner=ball.owner;
            Color color=ball.bomb?ArenaView.Coral:heat>0?HeatColor(heat):tint??Color.Lerp(new Color(1,.65f,.08f),new Color(1,.25f,.06f),ball.power);
            outer.colorGradient=Gradient(color,.65f+.1f*heat);core.colorGradient=Gradient(heat>=3?new Color(.9f,.97f,1f):new Color(1,.95f,.75f),1);
            outer.widthMultiplier=.55f*(1+.35f*heat);outer.time=.48f+.12f*heat;core.widthMultiplier=.14f*(1+.3f*heat);
            var main=sparks.main;main.startColor=color;
            var emission=sparks.emission;emission.rateOverTime=next?38+32*heat:12*heat;
            // From heat 2 the ball smoulders in hand and on the ground too.
            bool aura=!next&&heat>=2&&ball.mode!="respawning"&&visible;
            if(next&&!flying){Clear();sparks.Play();}
            if(aura&&!sparks.isPlaying)sparks.Play();
            if(!next&&!aura&&sparks.isPlaying&&!flying)sparks.Stop(true,ParticleSystemStopBehavior.StopEmitting);
            if(!next&&flying)
            {
                if(!aura)sparks.Stop(true,ParticleSystemStopBehavior.StopEmitting);
                if(ball.mode=="falling")
                {var burst=new ParticleSystem.EmitParams{position=ArenaView.ToUnity(ball.position),startColor=color,startSize=.08f,startLifetime=.35f};impact.Play();impact.Emit(burst,14);}
            }
            if(heldGrip){outer.Clear();core.Clear();}
            outer.emitting=core.emitting=next;flying=next;
        }
        public void ObserveExplosion(WorldState world)
        {
            if(lastExplosion<0){lastExplosion=world.explosionId;return;}
            if(lastExplosion==world.explosionId)return;
            lastExplosion=world.explosionId;
            if(world.time-world.explosionTime>1)return;
            Vector3 position=heldGrip&&lastOwner==world.explosionOwner?heldGrip.position:ArenaView.ToUnity(world.explosionPosition);
            explosionRoot.transform.position=position;explosionAge=0;heldGrip=null;Clear();
            explosion.Play();smoke.Play();flash.Play();
            for(int i=0;i<44;i++)explosion.Emit(new ParticleSystem.EmitParams{position=position,velocity=Random.onUnitSphere*Random.Range(2f,5f),startColor=Color.Lerp(new Color(1,.28f,.015f),new Color(1,.9f,.4f),Random.value),startSize=Random.Range(.07f,.18f),startLifetime=Random.Range(.25f,.7f)},1);
            for(int i=0;i<14;i++)smoke.Emit(new ParticleSystem.EmitParams{position=position+Random.insideUnitSphere*.2f,velocity=Random.insideUnitSphere+Vector3.up*.6f,startColor=new Color(.24f,.13f,.12f,.7f),startSize=Random.Range(.3f,.6f),startLifetime=.8f},1);
            flash.Emit(new ParticleSystem.EmitParams{position=position,velocity=Vector3.zero,startColor=new Color(1,.8f,.3f),startSize=2,startLifetime=.16f},1);
        }
        public void SetVisible(bool value)
        {
            if(visible==value)return;visible=value;
            foreach(var renderer in GetComponentsInChildren<MeshRenderer>())renderer.enabled=value;
            foreach(var line in GetComponentsInChildren<LineRenderer>())line.enabled=value;
            var light=GetComponent<Light>();if(light)light.enabled=value;
            if(!value){heldGrip=null;Clear();outer.emitting=core.emitting=false;}
        }
        public void ResetPresentation(){lastShock=-1;lastExplosion=-1;heldGrip=null;lastOwner=0;flying=false;Clear();}
        public void Clear(){if(outer)outer.Clear();if(core)core.Clear();if(sparks)sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
        void LateUpdate()
        {
            if(heldGrip&&visible)transform.position=heldGrip.position;
            shockAge+=Time.deltaTime;bool shocking=shockAge<ShockVisualSeconds;float k=shockAge/ShockVisualSeconds;
            shockRing.enabled=shockRingInner.enabled=shocking;shockLight.enabled=shockAge<.18f;
            if(shocking)
            {
                float eased=1-(1-k)*(1-k);
                shockRing.transform.localScale=Vector3.one*Mathf.Lerp(.3f,GameSimulation.ShockRadius,eased);
                shockRingInner.transform.localScale=Vector3.one*Mathf.Lerp(.2f,GameSimulation.ShockRadius*.6f,eased);
                shockRing.widthMultiplier=.22f*(1-k);shockRingInner.widthMultiplier=.12f*(1-k);
                shockRing.startColor=shockRing.endColor=new Color(.6f,.9f,1f,1-k);
                shockRingInner.startColor=shockRingInner.endColor=new Color(1,1,1,.8f*(1-k));
                shockLight.intensity=6*Mathf.Clamp01(1-shockAge/.18f);
            }
            explosionAge+=Time.deltaTime;bool active=explosionAge<.5f;shockwave.enabled=active;explosionLight.enabled=explosionAge<.2f;
            if(active)
            {
                shockwave.transform.localScale=Vector3.one*Mathf.Lerp(.2f,2.6f,explosionAge/.5f);
                shockwave.widthMultiplier=.10f*(1-explosionAge/.5f);
                shockwave.startColor=shockwave.endColor=new Color(1,.5f,.08f,1-explosionAge/.5f);
                explosionLight.intensity=5*Mathf.Clamp01(1-explosionAge/.2f);
            }
        }
        void OnDestroy(){if(shockRoot)Destroy(shockRoot);if(explosionRoot)Destroy(explosionRoot);if(material)Destroy(material);if(texture)Destroy(texture);}
    }
}
