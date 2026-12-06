using System.Collections.Generic;
using UnityEngine;

namespace DodgeballPrototype
{
    // Background music and sound effects. Effects are driven by the replicated counters in each snapshot
    // (throwCount, dashCount, hp, fieldId...), so both players hear the same events without extra packets.
    // Clips live in Resources/Audio and were made with ElevenLabs (music + sound effects).
    public sealed class GameAudio : MonoBehaviour
    {
        public static GameAudio Instance {get;private set;}
        DodgeballGame game;AudioSource music;readonly AudioSource[] voices=new AudioSource[10];int nextVoice;
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        readonly Dictionary<int,PlayerState> last=new Dictionary<int,PlayerState>();
        int lastField=-1,lastExplosion=-1,lastCountdown=-1,lastBounce=-1,lastShock=-1;bool primed;

        public void Initialize(DodgeballGame owner)
        {
            Instance=this;game=owner;
            foreach(string name in new[]{"throw","hit","catch","roll","punch","gravity","click","beep","win","explode"})
            {var clip=Resources.Load<AudioClip>("Audio/"+name);if(clip)clips[name]=clip;}
            music=gameObject.AddComponent<AudioSource>();music.loop=true;music.playOnAwake=false;music.spatialBlend=0;
            music.clip=Resources.Load<AudioClip>("Audio/bgm");if(music.clip)music.Play();
            // Each effect gets its own source, so a pitch change never bends another sound that is still playing.
            for(int i=0;i<voices.Length;i++){voices[i]=gameObject.AddComponent<AudioSource>();voices[i].playOnAwake=false;voices[i].spatialBlend=0;}
            ApplyVolumes();GameSettings.Changed+=ApplyVolumes;
        }
        void OnDestroy(){GameSettings.Changed-=ApplyVolumes;if(Instance==this)Instance=null;}
        void ApplyVolumes()
        {
            if(music)music.volume=GameSettings.MasterVolume*GameSettings.MusicVolume*.6f;
        }

        public void Ui(){Play("click",.55f,1);}

        // Quieter with distance from the camera, so the rival's actions read as further away.
        void Play(string name,float volume,float pitch,V3? at=null)
        {
            if(voices[0]==null||!clips.TryGetValue(name,out AudioClip clip))return;
            if(at.HasValue&&game.ViewCamera)
            {
                float distance=Vector3.Distance(ArenaView.ToUnity(at.Value),game.ViewCamera.transform.position);
                volume*=Mathf.Lerp(1,.35f,Mathf.InverseLerp(6,40,distance));
            }
            var voice=voices[nextVoice];nextVoice=(nextVoice+1)%voices.Length;
            voice.Stop();voice.clip=clip;voice.pitch=pitch*Random.Range(.97f,1.03f);
            voice.volume=volume*GameSettings.MasterVolume*GameSettings.EffectsVolume;voice.Play();
        }

        void LateUpdate()
        {
            var w=game.World;
            if(w==null){last.Clear();primed=false;return;}
            if(!primed){Remember(w);primed=true;return;}
            bool winPlayed=false;
            foreach(var p in w.players)
            {
                if(!last.TryGetValue(p.id,out PlayerState o))continue;
                bool mine=p.id==game.LocalId;float v=mine?1:.85f;
                if(p.throwCount>o.throwCount)Play("throw",v,1,p.position);
                if(p.feintCount>o.feintCount)Play("throw",v*.45f,1.15f,p.position);
                if(p.dashCount>o.dashCount)Play("roll",v*.8f,1,p.position);
                if(p.dodgeCount>o.dodgeCount)Play("throw",.9f,.8f,p.position);
                if(p.catchSuccessCount>o.catchSuccessCount)Play("catch",v,1,p.position);
                if(p.punchHitCount>o.punchHitCount)Play("punch",v,1,p.position);
                if(p.hp<o.hp)Play("hit",mine?1:.9f,mine?.92f:1,p.position);
                // Both teammates gain a win together: play the sting once.
                if(p.wins>o.wins&&!winPlayed){Play("win",.8f,1);winPlayed=true;}
            }
            if(w.fieldId!=lastField&&lastField>=0)Play("gravity",.8f,1);
            if(w.explosionId!=lastExplosion&&lastExplosion>=0)Play("explode",.9f,1,w.explosionPosition);
            if(w.shockId!=lastShock&&lastShock>=0)Play("explode",.6f,1.55f,w.shockPosition);
            if(w.bounceId!=lastBounce&&lastBounce>=0)Play("punch",Mathf.Clamp(w.bounceSpeed/14,.15f,.6f),1.45f,w.bouncePosition);
            int count=w.phase=="countdown"?Mathf.CeilToInt(w.phaseLeft):-1;
            if(count>0&&count!=lastCountdown)Play("beep",.75f,1);
            lastCountdown=count;
            Remember(w);
        }
        void Remember(WorldState w)
        {
            last.Clear();
            foreach(var p in w.players)last[p.id]=new PlayerState{id=p.id,hp=p.hp,wins=p.wins,throwCount=p.throwCount,feintCount=p.feintCount,dashCount=p.dashCount,
                dodgeCount=p.dodgeCount,catchSuccessCount=p.catchSuccessCount,punchHitCount=p.punchHitCount};
            lastField=w.fieldId;lastExplosion=w.explosionId;lastBounce=w.bounceId;lastShock=w.shockId;
        }
    }
}
