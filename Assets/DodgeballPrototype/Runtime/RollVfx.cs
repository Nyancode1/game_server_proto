using UnityEngine;

namespace DodgeballPrototype
{
    public sealed class RollVfx : MonoBehaviour
    {
        readonly TrailRenderer[] ribbons=new TrailRenderer[3];
        ParticleSystem dust;Material material;Texture2D texture;Color color;
        int lastDash=-1;bool rolling;
        public void Initialize(Color team)
        {
            color=Color.Lerp(team,Color.white,.55f);
            material=new Material(Resources.Load<Material>("P90Trail"));
            texture=new Texture2D(16,16,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<16;y++)for(int x=0;x<16;x++)
            {float a=Mathf.Clamp01(1-Vector2.Distance(new Vector2(x,y),new Vector2(7.5f,7.5f))/8);texture.SetPixel(x,y,new Color(1,1,1,a*a));}
            texture.Apply();material.SetTexture("_BaseMap",texture);
            for(int i=0;i<ribbons.Length;i++)
            {
                var go=new GameObject("Roll speed ribbon "+i);go.transform.SetParent(transform,false);
                go.transform.localPosition=new Vector3((i-1)*.23f,.45f+(i==1?.26f:0),0);
                var line=go.AddComponent<TrailRenderer>();ribbons[i]=line;line.sharedMaterial=material;
                line.time=.20f;line.widthMultiplier=i==1?.22f:.12f;line.minVertexDistance=.025f;
                line.widthCurve=AnimationCurve.EaseInOut(0,1,1,0);line.numCapVertices=3;line.numCornerVertices=3;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.emitting=false;
                var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(color,1)},new[]{new GradientAlphaKey(.8f,0),new GradientAlphaKey(0,1)});line.colorGradient=gradient;
            }
            var particles=new GameObject("Roll ground burst");particles.transform.SetParent(transform,false);particles.transform.localPosition=Vector3.up*.1f;
            dust=particles.AddComponent<ParticleSystem>();dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=dust.main;main.loop=true;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=.28f;main.startSize=new ParticleSystem.MinMaxCurve(.08f,.2f);main.startSpeed=.6f;main.startColor=color;main.maxParticles=80;
            var emission=dust.emission;emission.rateOverTime=50;
            var shape=dust.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.16f;
            var fade=dust.colorOverLifetime;fade.enabled=true;var alpha=new Gradient();alpha.SetKeys(new[]{new GradientColorKey(color,0),new GradientColorKey(color,1)},new[]{new GradientAlphaKey(.7f,0),new GradientAlphaKey(0,1)});fade.color=alpha;
            var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // Players can change team in the room lobby: recolour the ribbons and the dust.
        public void Recolor(Color team)
        {
            color=Color.Lerp(team,Color.white,.55f);
            foreach(var line in ribbons)
            {var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(color,1)},new[]{new GradientAlphaKey(.8f,0),new GradientAlphaKey(0,1)});line.colorGradient=gradient;}
            if(dust){var main=dust.main;main.startColor=color;}
        }
        public void Present(PlayerState player)
        {
            bool active=player.dashLeft>0;
            if(active&&lastDash!=player.dashCount)
            {
                lastDash=player.dashCount;Vector3 direction=ArenaView.ToUnity(player.dashDirection);
                foreach(var line in ribbons){line.Clear();line.transform.localRotation=Quaternion.identity;}
                dust.Play();
                for(int i=0;i<20;i++)dust.Emit(new ParticleSystem.EmitParams{
                    position=transform.position+Vector3.up*.12f+Random.insideUnitSphere*.1f,
                    velocity=-direction*Random.Range(2,5)+Random.insideUnitSphere*1.3f+Vector3.up*.8f,
                    startLifetime=Random.Range(.16f,.35f),startSize=Random.Range(.09f,.2f),startColor=color},1);
            }
            foreach(var line in ribbons)line.emitting=active;
            if(!active&&rolling)dust.Stop(true,ParticleSystemStopBehavior.StopEmitting);
            rolling=active;
        }
        void OnDestroy(){if(material)Destroy(material);if(texture)Destroy(texture);}
    }
}
