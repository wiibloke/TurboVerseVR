using System.Collections.Generic;
using UnityEngine;

namespace TurboVerse
{
    public sealed class ArcadeAudio : MonoBehaviour
    {
        public const float BonusFadeDuration=1.25f;
        private AudioSource music,effects,bonus;private readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();private int level;private bool paused,muted,bonusMode,fading;
        private float bonusMix;
        private AudioEchoFilter echo;private AudioReverbFilter reverb;
        public float MusicVolume=.45f,EffectsVolume=.7f,IntroVolume=.45f;
        public bool IntroPlaying=>level==0&&music!=null&&music.isPlaying;
        public bool IntroMuted=>muted&&IntroVolume>0;
        public bool Paused=>paused;
        public float IntroLength=>clips.TryGetValue("Turbo Accelerator",out var clip)?clip.length:0;
        public string CurrentTrack=>bonusMode&&bonus!=null&&bonus.clip!=null?bonus.clip.name:music!=null&&music.clip!=null?music.clip.name:string.Empty;
        public float BonusMix=>bonusMix;
        public string LastError {get;private set;}=string.Empty;
        public void Build()
        {
            music=gameObject.AddComponent<AudioSource>();effects=gameObject.AddComponent<AudioSource>();music.spatialBlend=0;effects.spatialBlend=0;
            bonus=gameObject.AddComponent<AudioSource>();bonus.spatialBlend=0;bonus.loop=true;bonus.volume=0;
            echo=effects.gameObject.AddComponent<AudioEchoFilter>();echo.delay=140;echo.decayRatio=.28f;echo.wetMix=.22f;echo.dryMix=.8f;echo.enabled=false;
            reverb=effects.gameObject.AddComponent<AudioReverbFilter>();reverb.reverbPreset=AudioReverbPreset.Hallway;reverb.enabled=false;
            var all=Resources.LoadAll<AudioClip>("Music");foreach(var clip in all)clips[clip.name]=clip;music.volume=MusicVolume;effects.volume=EffectsVolume;
            PlayIntro();
        }
        public void PlayIntro(){ResetBonus();level=0;paused=muted=false;if(clips.TryGetValue("Turbo Accelerator",out var clip))Play(clip,IntroVolume,false,true);}
        public void PlayRace(int value)
        {
            ResetBonus();level=value;paused=false;var group=value<=5?"First":value<=10?"Middle":value<=15?"Nearing End":"Final";var name=group+" Tracks"+(value%2==0?"-2":"");
            if(!clips.TryGetValue(name,out var clip))clip=Resources.Load<AudioClip>("Music/"+name);
            if(clip==null){LastError="MISSING RACE MUSIC: "+name;Debug.LogError(LastError);return;}
            clips[name]=clip;LastError=string.Empty;
            if(clip.loadState==AudioDataLoadState.Unloaded&&!clip.LoadAudioData()){LastError="RACE MUSIC LOAD FAILED: "+name;Debug.LogError(LastError);return;}
            Play(clip,MusicVolume,true,true);
        }
        private void Play(AudioClip clip,float volume,bool loop,bool restart){if(music.clip==clip&&music.isPlaying&&!restart)return;music.Stop();music.clip=clip;music.loop=loop;music.volume=volume;music.time=0;music.Play();}
        public static string BonusTrack(BonusLane lane)=>lane==null?string.Empty:lane.Space?"Shoot em up":lane.Maze?"Puzzle":"Funnel";
        public void EnterBonus(BonusLane lane)
        {
            var name=BonusTrack(lane);
            if(name.Length==0||bonusMode&&bonus.clip!=null&&bonus.clip.name==name)return;
            if(!clips.TryGetValue(name,out var clip))clip=Resources.Load<AudioClip>("Music/"+name);
            if(clip==null){LastError="MISSING MINI-GAME MUSIC: "+name;Debug.LogError(LastError);return;}
            if(clip.loadState==AudioDataLoadState.Unloaded&&!clip.LoadAudioData()){LastError="MINI-GAME MUSIC LOAD FAILED: "+name;Debug.LogError(LastError);return;}
            clips[name]=clip;LastError=string.Empty;
            if(bonus.clip!=clip){bonus.Stop();bonus.clip=clip;bonus.time=0;}
            if(!bonus.isPlaying)bonus.Play();
            if(music.clip!=null&&!music.isPlaying)music.UnPause();
            bonusMode=true;fading=true;ApplyVolumes();
            if(paused){music.Pause();bonus.Pause();}
        }
        public void ExitBonus()
        {
            if(!bonusMode)return;
            bonusMode=false;fading=true;
            if(music.clip!=null)music.UnPause();
            if(paused){music.Pause();if(bonus.clip!=null)bonus.Pause();}
            ApplyVolumes();
        }
        private void ResetBonus()
        {
            bonusMode=fading=false;bonusMix=0;
            if(bonus==null)return;
            bonus.Stop();bonus.clip=null;bonus.volume=0;
        }
        private void Update(){Tick(Time.unscaledDeltaTime);}
        public void Tick(float dt)
        {
            if(!fading||paused)return;
            bonusMix=Mathf.MoveTowards(bonusMix,bonusMode?1:0,Mathf.Max(0,dt)/BonusFadeDuration);
            if(Mathf.Approximately(bonusMix,bonusMode?1:0))
            {
                fading=false;
                if(bonusMode)music.Pause();
                else {bonus.Stop();bonus.clip=null;}
            }
            ApplyVolumes();
        }
        public void EnableIntro(){if(IntroVolume<=0)IntroVolume=.45f;PlayIntro();ApplyVolumes();}
        public void MuteIntro(){if(level==0&&IntroVolume>0){muted=true;music.volume=0;}}
        public void Pause(bool value)
        {
            paused=value;
            if(value){music.Pause();if(bonus.clip!=null)bonus.Pause();return;}
            if(music.clip!=null&&(!bonusMode||bonusMix<1))music.UnPause();
            if(bonus.clip!=null&&(bonusMode||bonusMix>0))bonus.UnPause();
        }
        public void ApplyVolumes()
        {
            music.volume=level==0?(muted?0:IntroVolume):MusicVolume*(1-bonusMix);
            bonus.volume=MusicVolume*bonusMix;effects.volume=EffectsVolume;
        }
        public void Stop(){ResetBonus();music.Stop();}
        public void Environment(bool tunnel,bool space){echo.enabled=tunnel;reverb.enabled=space;}
        public void Complete(bool final)=>Melody(final);
        public void Explosion()=>Noise();
        private void Melody(bool final)
        {
            var key=final?"final jingle":"finish jingle";
            if(!clips.TryGetValue(key,out var clip))
            {
                var notes=final?new[]{392f,494f,587f,784f,988f,1175f,1568f}:new[]{392f,494f,587f,784f};
                var note=final?.23f:.14f;var samples=Mathf.CeilToInt(notes.Length*note*32000);
                clip=AudioClip.Create(key,samples,1,32000,false);var data=new float[samples];
                for(var i=0;i<samples;i++)
                {
                    var t=i/32000f;var n=Mathf.Min(notes.Length-1,Mathf.FloorToInt(t/note));var local=t-n*note;
                    var envelope=Mathf.Min(1,local/.012f)*Mathf.Clamp01((note-local)/.075f);
                    data[i]=(Mathf.Sin(local*notes[n]*Mathf.PI*2)+.25f*Mathf.Sin(local*notes[n]*Mathf.PI*4))*envelope*.23f;
                }
                clip.SetData(data,0);clips.Add(key,clip);
            }
            effects.PlayOneShot(clip);
        }
        private void Noise()
        {
            const string key="game over explosion";
            if(!clips.TryGetValue(key,out var clip))
            {
                const int samples=24000;clip=AudioClip.Create(key,samples,1,32000,false);
                var data=new float[samples];var rng=new System.Random(21);var low=0f;
                for(var i=0;i<samples;i++)
                {
                    var t=i/32000f;low=low*.8f+((float)rng.NextDouble()*2-1)*.2f;
                    data[i]=low*Mathf.Exp(-t*4)*Mathf.Clamp01((.75f-t)*6)*.75f;
                }
                clip.SetData(data,0);clips.Add(key,clip);
            }
            effects.PlayOneShot(clip);
        }
        public void Event(GameEvent e,int weapon=0,string pickup=null)
        {
            if(paused)return;
            var frequency=e==GameEvent.Shoot?740:e==GameEvent.EnemyShoot?(weapon==1?180:weapon==2?90:320):e==GameEvent.Collision?95:e==GameEvent.Obstacle?115:
                e==GameEvent.Pickup?(pickup=="health"?1040:pickup=="shield"?820:pickup=="turbo"?1180:920):e==GameEvent.Enemy?210:
                e==GameEvent.RoadBonus?1260:e==GameEvent.TrafficWarning?1480:e==GameEvent.Cyclone?140:e==GameEvent.AmmoDrop?560:e==GameEvent.World?520:e==GameEvent.BreakerCar?620:
                e==GameEvent.BreakerHit||e==GameEvent.SpaceHit||e==GameEvent.MazeWall?160:e==GameEvent.BreakerRelease?480:e==GameEvent.SpaceEnemyShoot?360:
                e==GameEvent.BreakerMiss?110:e==GameEvent.BreakerRow?980:e==GameEvent.SpaceStart?880:e==GameEvent.SpaceReturn?700:e==GameEvent.BreakerReward||e==GameEvent.SpaceBonus||e==GameEvent.MazeFinish?1320:e==GameEvent.MazeJunction?760:e==GameEvent.MazeBoost?1180:e==GameEvent.MazeLoop?420:e==GameEvent.MazeCrash?90:e==GameEvent.DriftTier?1180:0;
            if(frequency>0)Tone(frequency);
        }
        private void Tone(float frequency)
        {
            var key="tone"+frequency;if(!clips.TryGetValue(key,out var clip)){var samples=2048;clip=AudioClip.Create(key,samples,1,32000,false);var data=new float[samples];for(var i=0;i<samples;i++){var t=i/32000f;data[i]=Mathf.Sin(t*frequency*Mathf.PI*2)*Mathf.Exp(-t*45)*.25f;}clip.SetData(data,0);clips.Add(key,clip);}effects.PlayOneShot(clip);
        }
    }
}
