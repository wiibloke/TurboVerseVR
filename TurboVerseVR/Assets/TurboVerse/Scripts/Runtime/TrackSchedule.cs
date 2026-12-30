using System;
using System.Collections.Generic;
using UnityEngine;

namespace TurboVerse
{
    public struct Jump { public int Id,Required; public float At,Time,Length; public LandingSurface Surface; }
    public struct Patch { public int Id; public string Kind; public float At,Time,Length; public bool Fade; }
    public struct SplitZone { public int Id,Lanes; public float At,Length; public bool Wrap; }
    public struct Junction { public int Id,Side; public float At; public WorldKind Branch,Main; }
    public struct RoadObstacle { public int Id,Side,Kind; public float At; }
    public struct Cyclone { public int Id; public float At,Lane; public float X(float at)=>Lane+Mathf.Sin((at-At)*.025f)*2; }
    public struct SplitProfile
    {
        public bool Active,Divided;
        public float Blend,Offset,Height;
        public int Lanes;
        public float Width(float at) => Mathf.Lerp(TrackSchedule.Width(at),Lanes*4,Blend);
    }
    public struct PickupSchedule { public float Time; public string Kind; }
    public enum LandingSurface { Water,Sand,Gravel }
    public static class TrackSchedule
    {
        public const float Pace=16.25f, Distance=5850f, Transition=110f, LengthScale=2f;
        public static readonly float[] SplitStarts={1170f,2925f,4563f};
        public static readonly int[] Gears={1,2,3,4,6,8};
        public static readonly float[] BonusAt={1680,3800};
        public static readonly int[] BonusSide={-1,1};
        private static readonly float[] WidthZones={1680f,3800f,4600f,5200f};
        private static readonly Dictionary<int,TrackScheduleData> Cache=new Dictionary<int,TrackScheduleData>();
        public static TrackScheduleData Get(int level)
        {
            if(!Cache.TryGetValue(level,out var data)) {data=new TrackScheduleData(level);Cache.Add(level,data);} return data;
        }
        public static float Width(float distance)
        {
            var width=16f+Mathf.Sin(distance/LengthScale*.014f)*1.5f;
            foreach(var at in WidthZones) {width+=5f*Mathf.Exp(-Mathf.Pow((distance-at)/42f,2));width-=4f*Mathf.Exp(-Mathf.Pow((distance-at-100)/28f,2));}
            return width;
        }
        public static float LandingLength(LandingSurface surface) => Mathf.Clamp(Pace*(surface==LandingSurface.Water?.55f:surface==LandingSurface.Sand?.70f:.85f)*1.2f,22f,72f);
        public static int Gear(int value) {for(var i=Gears.Length-1;i>=0;i--)if(value>=Gears[i])return i;return 0;}
        public static int Impact(int damage) => damage>=30?5:damage>=15?4:damage>=8?3:damage>=4?2:1;
        public static string SurfaceAt(int level,float at,WorldKind world=WorldKind.Terra)
        {
            var d=TrackData.Get(level);
            if(world==WorldKind.Neon)return d.Surface=="snow"?"ice":d.Surface=="sand"?"dust":d.Surface=="gravel"?"gravel":d.Rain?"wet":"deck";
            if(d.Surface=="mixed")
            {
                var phase=Mathf.FloorToInt(at/650f)%3;
                return phase==0?"tarmac":phase==1?"gravel":"sand";
            }
            if(d.Surface=="mixed pass"||level==11)return Mathf.FloorToInt(at/450f)%2==0?"tarmac":"gravel";
            return d.Surface;
        }
        public static float Grip(string surface)=>surface=="snow"||surface=="ice"?.45f:surface=="sand"||surface=="dust"?.65f:surface=="gravel"?.72f:surface=="wet"?.62f:surface=="tarmac"||surface=="deck"?1:.85f;
        public static float Elevation(int level,float at)
        {
            var p=Mathf.Clamp01(at/Distance);
            if(level==10)return -8+Mathf.Sin(p*Mathf.PI)*25+Mathf.Sin(p*Mathf.PI*4)*6;
            if(level==11)return Mathf.SmoothStep(0,1,p)*95+Mathf.Sin(p*Mathf.PI*4)*8;
            if(level==12)return 65+Mathf.Sin(p*Mathf.PI*2)*20+Mathf.Sin(p*Mathf.PI*5)*6;
            if(level==13)return 105*(1-Mathf.SmoothStep(0,1,p))+Mathf.Sin(p*Mathf.PI*3)*8;
            if(level>=14&&level<=17)return 28+Mathf.Sin(at/650f)*(level==17?38:30)+Mathf.Sin(at/240f)*6;
            if(level>=18)return Mathf.Sin(at/750f)*5;
            var amplitude=level<=3?2.4f:level<=6?4.5f:8;
            return Mathf.Sin(p*Mathf.PI*6)*amplitude+Mathf.Sin(p*Mathf.PI*12)*amplitude*.18f;
        }
        public static bool Breaker(int level) => level>=2&&(level-2)%4==0;
        public static bool Maze(int level) => level>=3&&(level-3)%4==0;
        public static bool Bonus(int level) => Breaker(level)||Maze(level)||Space(level);
        public static string BonusName(int level) => Breaker(level)?"TUNNEL BREAKER":Maze(level)?"ISLAND MAZE":Space(level)?"SPACE BATTLE":"";
        public static bool Space(int level) => level>=4&&(level-4)%4==0;
        /// <summary>Exit side for a bonus level: the mini-game exits alternate left (-1) and right (+1) in level order.</summary>
        public static int ExitSide(int level)
        {
            var order=0;
            for(var l=1;l<level;l++)if(Bonus(l))order++;
            return order%2==0?-1:1;
        }
        public static float BreakerLane(int level) => ExitSide(level)*5f;
        public static float MazeLane(int level) => ExitSide(level)*5f;
        public static float SpaceLane(int level) => ExitSide(level)*2.8f;
        public static float SpaceRamp(int level) => SpaceRamp(Get(level).Splits[1]);
        internal static float SpaceRamp(SplitZone zone) => zone.At+zone.Length*.55f;
        public static WorldKind? Feature(int level,int zone)
        {
            if((Breaker(level)||Maze(level))&&zone==1)return WorldKind.Real;
            if(level==4&&zone==2)return WorldKind.SciFi;
            var count=level>=15?3:level>=8?2:0;
            if(zone<1||zone>count)return null;
            return zone==2||(zone==3&&level%2==1)?WorldKind.SciFi:WorldKind.Real;
        }
        public static SplitProfile Profile(float at,int level,int side,WorldKind world=WorldKind.Real)
        {
            var data=Get(level);
            foreach(var z in data.Splits)
            {
                if(at<z.At-Transition||at>z.At+z.Length+Transition)continue;
                var blend=Mathf.Clamp01(Mathf.Min((at-(z.At-Transition))/Transition,(z.At+z.Length+Transition-at)/Transition));
                var smooth=blend*blend*(3-2*blend);var p=Mathf.Clamp01((at-z.At)/z.Length);var special=Feature(level,z.Id).HasValue;
                var offset=special?0:side*(z.Lanes*2+2)*(z.Wrap?Mathf.Cos(p*Mathf.PI):1)*smooth;
                var height=Elevation(level,at)+2*smooth+(z.Wrap&&!special?side*Mathf.Sin(p*Mathf.PI)*Mathf.Min(8,level-4)*.8f*smooth:0);
                if(Feature(level,z.Id)==WorldKind.SciFi&&world==WorldKind.SciFi)height+=(12+Mathf.Min(8,level-8)*.8f)*smooth;
                return new SplitProfile{Active=true,Divided=!special,Blend=smooth,Offset=offset,Height=height,Lanes=z.Lanes};
            }
            return new SplitProfile{Lanes=4,Height=Elevation(level,at)};
        }
        public static float Pressure(int level,float elapsed)
        {
            var targets=level>=6?new[]{84,188,284}:new[]{84,224};var result=0f;
            foreach(var target in targets) result=Mathf.Max(result,Mathf.Max(0,1-Mathf.Abs(elapsed-target)/8f));return result;
        }
        public static float Heading(float at,int level,int side)
        {
            var delta=(Profile(at+1,level,side).Offset-Profile(at-1,level,side).Offset)*.5f;
            return Mathf.Atan(delta);
        }
    }

    public sealed class TrackScheduleData
    {
        public readonly SplitZone[] Splits;
        public readonly Jump[] Jumps;
        public readonly List<Patch> Patches=new List<Patch>();
        public readonly List<Junction> Junctions=new List<Junction>();
        public readonly List<RoadObstacle> Obstacles=new List<RoadObstacle>();
        public readonly List<PickupSchedule> Pickups=new List<PickupSchedule>();
        public readonly List<Cyclone> Cyclones=new List<Cyclone>();
        private readonly int Level;
        public readonly BonusLane Entry;
        public TrackScheduleData(int level)
        {
            Level=level;
            var d=TrackData.Get(level); Splits=level<2?Array.Empty<SplitZone>():new SplitZone[level==2?1:3];
            for(var i=0;i<Splits.Length;i++)
            {
                var lanes=level<=4?4:level<=6?3:2;
                if(TrackSchedule.Feature(level,i+1)==WorldKind.Real)lanes=4;
                Splits[i]=new SplitZone{Id=i+1,At=TrackSchedule.SplitStarts[i],Length=TrackSchedule.Distance*(.1f+((level+i)%3)*.025f),Lanes=lanes,Wrap=level>=5};
            }
            if(TrackSchedule.Breaker(level)||TrackSchedule.Maze(level))Entry=new BonusLane(level,Splits[0],false,TrackSchedule.Maze(level));
            if(TrackSchedule.Space(level))Entry=new BonusLane(level,Splits[1],true);
            Jumps=new Jump[d.JumpTimes.Length];
            for(var i=0;i<Jumps.Length;i++)
            {
                var time=OutsideSplit(d.JumpTimes[i]*4f,d.JumpLengths[i]/TrackSchedule.Pace+1);
                Jumps[i]=new Jump{Id=i+1,At=time*TrackSchedule.Pace,Time=time,Required=d.JumpGears[i],Length=d.JumpLengths[i],Surface=(LandingSurface)((level-2+i)%3)};
            }
            var occupied=new List<float>();var assigned=new Dictionary<string,float>();var requests=new List<KeyValuePair<string,int>>();
            for(var i=0;i<d.Gravel.Length;i++)requests.Add(new KeyValuePair<string,int>("gravel:"+i,d.Gravel[i]));
            for(var i=0;i<d.Snow.Length;i++)requests.Add(new KeyValuePair<string,int>("snow:"+i,d.Snow[i]));
            requests.Sort((a,b)=>a.Value.CompareTo(b.Value));
            foreach(var request in requests)
            {
                var safe=OutsidePatch(request.Value*4f,occupied);if(!safe.HasValue)continue;occupied.Add(safe.Value*TrackSchedule.Pace);assigned.Add(request.Key,safe.Value);
            }
            for(var i=0;i<d.Gravel.Length;i++)if(assigned.TryGetValue("gravel:"+i,out var value))AddPatch(i+1,"gravel",value);
            for(var i=0;i<d.Snow.Length;i++)if(assigned.TryGetValue("snow:"+i,out var value))AddPatch(i+20,"snow",value);
            foreach(var jump in Jumps) Patches.Add(new Patch{Id=100+jump.Id,Kind=jump.Surface.ToString().ToLowerInvariant(),Time=jump.Time,At=jump.At+jump.Length,Length=TrackSchedule.LandingLength(jump.Surface),Fade=false});
            Patches.RemoveAll(p=>Array.Exists(Splits,z=>p.At<z.At+z.Length+TrackSchedule.Transition&&p.At+p.Length>z.At-TrackSchedule.Transition));
            var seeds=new[]{2600,3400,4400,5400};
            for(var i=0;i<seeds.Length;i++)
            {
                var branch=i%2==0?WorldKind.SciFi:WorldKind.Real;var side=i%2==0?-1:1;var previous=Junctions.Count==0?0:Junctions[Junctions.Count-1].At;
                var closest=-1f;var distance=float.MaxValue;
                for(var at=Mathf.Max(120,previous+120);at<=TrackSchedule.Distance-80;at++) if(SafeJunction(at,branch)&&Mathf.Abs(at-seeds[i])<distance) {closest=at;distance=Mathf.Abs(at-seeds[i]);}
                if(closest>=0)Junctions.Add(new Junction{Id=seeds[i],At=closest,Side=side,Branch=branch,Main=branch==WorldKind.Real?WorldKind.SciFi:WorldKind.Real});
            }
            if(!Junctions.Exists(j=>j.Branch==WorldKind.Real))
            {
                var best=float.MaxValue;var sci=0;var real=0;
                for(var a=120;a<=TrackSchedule.Distance-80;a++)if(SafeJunction(a,WorldKind.SciFi))
                    for(var b=a+120;b<=TrackSchedule.Distance-80;b++)if(SafeJunction(b,WorldKind.Real)&&Mathf.Abs(a-2600)+Mathf.Abs(b-3400)<best){best=Mathf.Abs(a-2600)+Mathf.Abs(b-3400);sci=a;real=b;}
                if(best<float.MaxValue) {Junctions.Clear();Junctions.Add(new Junction{Id=2600,At=sci,Side=-1,Branch=WorldKind.SciFi,Main=WorldKind.Real});Junctions.Add(new Junction{Id=3400,At=real,Side=1,Branch=WorldKind.Real,Main=WorldKind.SciFi});}
            }
            if(d.Cyclones)
            {
                bool Safe(float at)=>at>150&&at<TrackSchedule.Distance-150&&Array.TrueForAll(Splits,z=>at<z.At-TrackSchedule.Transition-25||at>z.At+z.Length+TrackSchedule.Transition+25)&&
                    Array.TrueForAll(Jumps,j=>at<j.At-25||at>j.At+j.Length+TrackSchedule.LandingLength(j.Surface)+25)&&Junctions.TrueForAll(j=>Mathf.Abs(at-j.At)>25);
                var targets=new[]{840,2400,4200};
                for(var i=0;i<targets.Length;i++)
                {
                    var at=(float)targets[i];
                    for(var delta=0;delta<=400;delta+=10)
                    {
                        var a=targets[i]-delta;var b=targets[i]+delta;
                        var found=false;
                        foreach(var candidate in new[]{a,b})
                            if(Safe(candidate)&&Cyclones.TrueForAll(c=>Mathf.Abs(candidate-c.At)>350)){at=candidate;found=true;break;}
                        if(found)break;
                    }
                    Cyclones.Add(new Cyclone{Id=i+1,At=at,Lane=(i%2==0?-1:1)*(i==2?1.8f:3.5f)});
                }
            }
            var fractions=new[]{.18f,.38f,.62f,.82f};
            for(var i=0;i<fractions.Length;i++)
            {
                var at=TrackSchedule.Distance*(fractions[i]+((level-1)%3)*.015f);
                var side=(i+level)%2==0?-1:1;
                if(Array.Exists(Splits,z=>at>=z.At-TrackSchedule.Transition&&at<=z.At+z.Length+TrackSchedule.Transition)||
                    Junctions.Exists(j=>Mathf.Abs(j.At-at)<35)||
                    side==1&&Array.Exists(Splits,z=>Mathf.Abs(z.At-120-at)<12)||
                    Array.Exists(Jumps,j=>at>=j.At-30&&at<=j.At+j.Length+30||side==1&&Mathf.Abs(j.At-150-at)<12))continue;
                Obstacles.Add(new RoadObstacle{Id=i+1,At=at,Side=side,Kind=(i+level)%3});
            }
        }
        private void AddPatch(int id,string kind,float time) => Patches.Add(new Patch{Id=id,Kind=kind,At=time*TrackSchedule.Pace,Time=time,Length=TrackSchedule.Pace*4.25f,Fade=true});
        public Patch? PatchAt(float at)
        {
            foreach(var patch in Patches)if(at>=patch.At&&at<patch.At+patch.Length)return patch;
            return null;
        }
        public float OutsideSplit(float time,float margin=4)
        {
            var world=time*TrackSchedule.Pace;
            foreach(var z in Splits)
            {
                var start=z.At-110;var end=z.At+z.Length+110;
                if(world>=start&&world<=end) {var before=start-TrackSchedule.Pace*margin-1;var after=end+TrackSchedule.Pace;world=world-before<=after-world?before:after;}
            }
            return Mathf.Clamp(world/TrackSchedule.Pace,1,RaceSimulation.RaceDuration-4);
        }
        public float? OutsidePatch(float time,List<float> occupied)
        {
            var desired=OutsideSplit(time)*TrackSchedule.Pace;var length=TrackSchedule.Pace*4.25f;
            bool Safe(float at) => at>=0&&at+length<=TrackSchedule.Distance&&!Array.Exists(Splits,z=>at<z.At+z.Length+110&&at+length>z.At-110)&&!Array.Exists(Jumps,j=>at<j.At+j.Length+30&&at+length>j.At-8)&&!occupied.Exists(o=>at<o+length+8&&at+length+8>o);
            if(Safe(desired))return desired/TrackSchedule.Pace;
            var candidates=new List<float>();
            for(var at=0f;at+length<=TrackSchedule.Distance;at+=4)if(Safe(at))candidates.Add(at);
            foreach(var o in occupied)foreach(var at in new[]{o-length-8,o+length+8})if(Safe(at))candidates.Add(at);
            foreach(var j in Jumps)foreach(var at in new[]{j.At-8-length,j.At+j.Length+30})if(Safe(at))candidates.Add(at);
            foreach(var z in Splits)foreach(var at in new[]{z.At-110-length,z.At+z.Length+110})if(Safe(at))candidates.Add(at);
            candidates.Sort((a,b)=>{var d=Mathf.Abs(a-desired).CompareTo(Mathf.Abs(b-desired));return d!=0?d:a.CompareTo(b);});
            return candidates.Count==0?(float?)null:candidates[0]/TrackSchedule.Pace;
        }
        private bool SafeJunction(float at,WorldKind branch)
        {
            if(at<120||at>TrackSchedule.Distance-80)return false;
            foreach(var z in Splits)if(at>=z.At-126&&at<=z.At+z.Length+126)return false;
            foreach(var z in Splits)if(branch==WorldKind.Real&&TrackSchedule.Feature(Level,z.Id)==WorldKind.SciFi&&at>z.At+z.Length+110&&at<=z.At+z.Length+200)return false;
            foreach(var j in Jumps)if(at>=j.At-45&&at<=j.At+j.Length+45)return false;
            return true;
        }
        public void BuildPickups(int level,int seed)
        {
            Pickups.Clear();var d=TrackData.Get(level);var rng=new SeedRandom(seed);
            var required=1;foreach(var jump in Jumps)required=Mathf.Max(required,jump.Required);
            var needed=required<=1?0:Mathf.CeilToInt((required-1)/.5f);var count=level<=2?2:needed+2;var first=Jumps.Length>0?Jumps[0].Time:RaceSimulation.RaceDuration;
            if(level<=2){Pickups.Add(new PickupSchedule{Time=32+Jitter(rng,4),Kind="speed"});Pickups.Add(new PickupSchedule{Time=96+Jitter(rng,4),Kind="speed"});}
            else {var spacing=Mathf.Min(8,Mathf.Max(3,(first-10)/(count-1)));var start=Mathf.Max(1,first-10-(count-1)*spacing);var gap=Mathf.Min(2,spacing*.65f);
                for(var i=0;i<count;i++)Pickups.Add(new PickupSchedule{Time=Mathf.Max(i==0?1:Pickups[i-1].Time+gap,Mathf.Min(first-3,start+i*spacing+Jitter(rng,Mathf.Min(2.5f,spacing*.3f)))),Kind="speed"});}
            var targets=level>=6?new[]{84,188,284}:new[]{84,224};foreach(var target in targets)Pickups.Add(new PickupSchedule{Time=target-5.5f,Kind="shield"});
            var fire=56+Jitter(rng,8);Pickups.Add(new PickupSchedule{Time=Mathf.Clamp(fire,1,RaceSimulation.RaceDuration-5),Kind="fire"});
            if(level%3==1)Pickups.Add(new PickupSchedule{Time=Mathf.Clamp(220+Jitter(rng,8),1,RaceSimulation.RaceDuration-5),Kind="fire"});
            var health=level<=5?new[]{150}:level<=12?new[]{130,260}:new[]{110,210,310};
            foreach(var target in health){var desired=target+Jitter(rng,4);var best=desired;var score=float.MaxValue;for(var candidate=target-14;candidate<=target+14;candidate+=2){var value=Mathf.Abs(candidate-desired)*.15f;foreach(var jump in Jumps)value+=Mathf.Pow(Mathf.Max(0,8-Mathf.Abs(jump.Time-candidate)),2);foreach(var junction in Junctions)value+=Mathf.Pow(Mathf.Max(0,8-Mathf.Abs(junction.At/16.25f-candidate)),2);foreach(var p in Pickups)value+=Mathf.Pow(Mathf.Max(0,3-Mathf.Abs(p.Time-candidate)),2);if(value<score){score=value;best=candidate;}}Pickups.Add(new PickupSchedule{Time=best,Kind="health"});}
            Pickups.Add(new PickupSchedule { Time=TurboPosition(level,rng)/TrackSchedule.Pace, Kind="turbo" });
            Pickups.Sort((a,b)=>a.Time.CompareTo(b.Time));
        }

        private float TurboPosition(int level,SeedRandom rng)
        {
            const float length=25*16*.5525f*3;
            var track=TrackCache.Get(level);
            var bestScore=float.PositiveInfinity;
            var best=0f;
            for (var at=120f;at+length+40<TrackSchedule.Distance;at+=8)
            {
                var end=at+length;
                bool TooClose(float hazard) => Mathf.Abs(hazard-at)<60 || Mathf.Abs(hazard-end)<20;
                if (Pickups.Exists(p=>Mathf.Abs(p.Time*TrackSchedule.Pace-at)<26) ||
                    Junctions.Exists(j=>TooClose(j.At)) || Array.Exists(Jumps,j=>TooClose(j.At))) continue;
                if(Entry!=null&&end>Entry.Start-60&&at<Entry.ReturnAt+25)continue;
                var score=rng.Next()+(at>TrackSchedule.Distance*.5f ? 4 : 0);
                var consecutive=0;
                for (var d=at-40;d<=end+40;d+=8)
                {
                    var curvature=Mathf.Abs(track.Curvature(d));
                    consecutive=curvature>.035f ? consecutive+8 : 0;
                    if (curvature>.05f || consecutive>24) score+=100;
                    score+=Mathf.Max(0,curvature-.015f)*100;
                    if (score>=bestScore) break;
                }
                if (score<bestScore) { bestScore=score; best=at; }
            }
            if (best==0) throw new InvalidOperationException("No turbo position for level "+level);
            return best;
        }
        private static float Jitter(SeedRandom rng,float range) => (rng.Next()-.5f)*range*2;
    }

    public sealed class SeedRandom
    {
        private uint state;
        public SeedRandom(int seed) {state=(uint)seed;}
        public float Next() {state=state*1664525u+1013904223u;return (state>>8)/16777216f;}
        public int Range(int min,int max) => min+(int)(Next()*(max-min));
    }
}
