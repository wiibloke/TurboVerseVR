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
        public int Lanes,Level;
        public float Width(float at) => Mathf.Lerp(TrackSchedule.Width(at,Level),Lanes*4,Blend);
    }
    public struct PickupSchedule { public float Time; public string Kind; }
    public enum LandingSurface { Water,Sand,Gravel }
    public enum TrafficStyle { Cruiser,Weaver,Blocker,BrakeChecker,Rammer,Tailgater,Pincer }

    /// <summary>Every traffic difficulty setting for one level. Adjust the numbers here; the behaviour is in RaceSimulation.</summary>
    public readonly struct TrafficTuning
    {
        public const int WeaverLevel=1,BlockerLevel=3,TailgaterLevel=4,BrakeCheckerLevel=5,RammerLevel=7,PincerLevel=9,PairLevel=12;
        /// <summary>Average seconds between cars, how many rivals may shadow the player, and the seconds between their attacks.</summary>
        public readonly float SpawnInterval,AttackGap;
        public readonly int Attackers;
        /// <summary>Seconds of warning, sideways attack speed, how fast an attacker closes in, and how far it follows a dodge (0-1).</summary>
        public readonly float Signal,Swerve,Closing,Tracking;
        /// <summary>Width of a weave in metres, and the extra hits an attacking rival takes.</summary>
        public readonly float Weave;
        public readonly int Armour;
        /// <summary>Most cars on the road, and seconds between one car's shots.</summary>
        public readonly int MaxCars;
        public readonly float FireInterval;
        /// <summary>Ordinary traffic: slowest speed, seconds between lane changes and sideways speed.</summary>
        public readonly float CruiseSpeed,LaneChange,LaneSpeed;
        /// <summary>A committed attacker shrugs off shots, so holding fire in one lane is no longer a defence.</summary>
        public readonly bool Committed;
        private readonly float weaver,blocker,brakeChecker,rammer,tailgater,pincer;
        public TrafficTuning(int level)
        {
            var t=Mathf.Clamp01((level-1)/19f);
            SpawnInterval=Mathf.Lerp(1.9f,.85f,t);
            AttackGap=Mathf.Lerp(4.5f,1.9f,t);
            Attackers=level>=PairLevel?3:level>=BrakeCheckerLevel?2:1;
            Signal=Mathf.Lerp(1.1f,.6f,t);
            Swerve=Mathf.Lerp(6,10,t);
            Closing=Mathf.Lerp(16,26,t);
            Tracking=Mathf.Lerp(0,.35f,t);
            Weave=Mathf.Lerp(1.5f,3.6f,t);
            Armour=level>=16?2:level>=8?1:0;
            Committed=level>=BrakeCheckerLevel;
            MaxCars=Mathf.Min(RaceSimulation.EnemyPool,3+level);
            FireInterval=3/TrackData.Get(level).EnemyFactor;
            CruiseSpeed=Mathf.Lerp(16,28,t);
            LaneChange=Mathf.Lerp(3,1.8f,t);
            LaneSpeed=Mathf.Lerp(2.4f,3.4f,t);
            weaver=level<WeaverLevel?0:Mathf.Lerp(.15f,.22f,t);
            blocker=level<BlockerLevel?0:Mathf.Lerp(.15f,.16f,t);
            brakeChecker=level<BrakeCheckerLevel?0:Mathf.Lerp(.08f,.1f,t);
            rammer=level<RammerLevel?0:Mathf.Lerp(.1f,.18f,t);
            tailgater=level<TailgaterLevel?0:Mathf.Lerp(.08f,.12f,t);
            pincer=level<PincerLevel?0:Mathf.Lerp(.08f,.12f,t);
        }
        /// <summary>Picks a style from this level's spawn table; roll is 0-1. The remainder are ordinary cruisers.</summary>
        public TrafficStyle Pick(float roll)
        {
            if((roll-=rammer)<0)return TrafficStyle.Rammer;
            if((roll-=brakeChecker)<0)return TrafficStyle.BrakeChecker;
            if((roll-=blocker)<0)return TrafficStyle.Blocker;
            if((roll-=tailgater)<0)return TrafficStyle.Tailgater;
            if((roll-=pincer)<0)return TrafficStyle.Pincer;
            return roll<weaver?TrafficStyle.Weaver:TrafficStyle.Cruiser;
        }
    }

    public static class TrackSchedule
    {
        public const float Pace=16.25f, Distance=2925f, Transition=110f, LengthScale=1f;
        internal const float TunnelHalfWidthRatio=9f/16f;
        // Stretched levels keep their course layout but spread it over a longer road (and a longer clock).
        // Every circuit is twice its original length; drag strips set their own length.
        public static float Stretch(int level)=>level>=1&&level<=TrackData.CircuitCount?2f:1f;
        public static float Length(int level)=>Distance*Stretch(level);
        public static float Duration(int level)=>RaceSimulation.RaceDuration*Stretch(level);
        private static readonly float[] RivalPace={
            .985f,.98f,.978f,.975f,.972f,.97f,.968f,.965f,.962f,.96f,
            .958f,.956f,.954f,.952f,.95f,.948f,.946f,.944f,.942f,.94f
        };
        public static float RivalParSeconds(int level)
        {
            var clamped=Mathf.Clamp(level,1,TrackData.CircuitCount)-1;
            return Duration(level)*RivalPace[clamped];
        }
        public static readonly float[] SplitStarts={585f,1462.5f,2281.5f};
        public static readonly int[] Gears={1,2,3,4,6,8};
        public static readonly float[] BonusAt={840,1900};
        public static float BonusPosition(int index,int level)=>BonusAt[index]*Stretch(level);
        public static readonly int[] BonusSide={-1,1};
        private static readonly float[] WidthZones={840f,1900f,2300f,2600f};
        private static readonly Dictionary<int,TrackScheduleData> Cache=new Dictionary<int,TrackScheduleData>();
        public static TrackScheduleData Get(int level)
        {
            if(!Cache.TryGetValue(level,out var data)) {data=new TrackScheduleData(level);Cache.Add(level,data);} return data;
        }
        public static float Width(float distance,int level)
        {
            distance/=Stretch(level);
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
            if(Flat(level))return 0;
            var p=Mathf.Clamp01(at/Length(level));
            if(level==10)return Mathf.Sin(p*Mathf.PI*6)*18+Mathf.Sin(p*Mathf.PI*2)*24;
            if(level==11)return p*135+Mathf.Sin(p*Mathf.PI*8)*28;
            if(level==12)return 75+p*65+Mathf.Sin(p*Mathf.PI*8)*32;
            if(level==13)return 145*(1-p)+Mathf.Sin(p*Mathf.PI*8)*30;
            if(level>=14&&level<=17)
            {
                var baseHeight=level==14?25:level==15?45:level==16?95:125;
                var climb=level==14?95:level==15?115:level==16?30:-105;
                return baseHeight+p*climb+Mathf.Sin(p*Mathf.PI*8)*(level==17?35:28);
            }
            if(level>=18)return 8+Mathf.Sin(p*Mathf.PI*4)*(level==20?12:8);
            var amplitude=level<=3?4f:level<=6?8f:12f;
            return Mathf.Sin(p*Mathf.PI*6)*amplitude+Mathf.Sin(p*Mathf.PI*12)*amplitude*.22f;
        }
        /// <summary>Desert, outback, coastal and airfield courses run on level ground.</summary>
        public static bool Flat(int level)
        {
            if(Progression.IsDrag(level))return true;
            var terrain=TrackData.Get(level).Terrain;
            return terrain=="outback"||terrain=="sand"||terrain=="coast";
        }
        public static float Grade(int level,float at,int side=1,WorldKind world=WorldKind.Real)=>
            (Profile(at+2,level,side,world).Height-Profile(at-2,level,side,world).Height)/4f;
        public static bool Breaker(int level) => level>=2&&level<=TrackData.CircuitCount&&(level-2)%4==0;
        public static bool Maze(int level) => level>=3&&level<=TrackData.CircuitCount&&(level-3)%4==0;
        public static bool Bonus(int level) => Breaker(level)||Maze(level)||Space(level);
        public static string BonusName(int level) => Breaker(level)?"TUNNEL BREAKER":Maze(level)?"ISLAND MAZE":Space(level)?"SPACE BATTLE":"";
        public static bool Space(int level) => level>=4&&level<=TrackData.CircuitCount&&(level-4)%4==0;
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
            if(Progression.IsDrag(level))return null;
            var count=level>=15?3:level>=8?2:0;
            if(zone<1||zone>count)return null;
            return zone==2||(zone==3&&level%2==1)?WorldKind.SciFi:WorldKind.Real;
        }
        public static SplitProfile Profile(float at,int level,int side,WorldKind world=WorldKind.Real)=>
            Profile(at,level,side,world,Get(level).Splits);

        internal static SplitProfile Profile(float at,int level,int side,WorldKind world,SplitZone[] splits)
        {
            foreach(var z in splits)
            {
                if(at<z.At-Transition||at>z.At+z.Length+Transition)continue;
                var blend=Mathf.Clamp01(Mathf.Min((at-(z.At-Transition))/Transition,(z.At+z.Length+Transition-at)/Transition));
                var smooth=blend*blend*(3-2*blend);var p=Mathf.Clamp01((at-z.At)/z.Length);var special=Feature(level,z.Id).HasValue;
                var offset=special?0:side*(z.Lanes*2+2)*(z.Wrap?Mathf.Cos(p*Mathf.PI):1)*smooth;
                var flat=Flat(level);
                var height=Elevation(level,at)+(flat?0:2*smooth)+(z.Wrap&&!special&&!flat?side*Mathf.Sin(p*Mathf.PI)*Mathf.Min(8,level-4)*.8f*smooth:0);
                if(Feature(level,z.Id)==WorldKind.SciFi&&world==WorldKind.SciFi)height+=(12+Mathf.Min(8,level-8)*.8f)*smooth;
                return new SplitProfile{Active=true,Divided=!special,Blend=smooth,Offset=offset,Height=height,Lanes=z.Lanes,Level=level};
            }
            return new SplitProfile{Lanes=4,Height=Elevation(level,at),Level=level};
        }
        private static readonly float[] EarlyWaves={42,112},LateWaves={42,94,142};
        private const float WaveLength=14;
        /// <summary>0-1 strength of the traffic wave at this point of the course. A shield is placed just before each wave.</summary>
        public static float Pressure(int level,float elapsed)
        {
            elapsed/=Stretch(level);var result=0f;
            foreach(var wave in level>=6?LateWaves:EarlyWaves)result=Mathf.Max(result,1-Mathf.Abs(elapsed-wave)/WaveLength);
            return result;
        }
        public static float Heading(float at,int level,int side)
        {
            var delta=(Profile(at+1,level,side).Offset-Profile(at-1,level,side).Offset)*.5f;
            return Mathf.Atan(delta);
        }

        internal static float ShoulderWidth(SplitProfile profile,WorldKind world)=>
            profile.Divided?Mathf.Lerp(2.35f,world==WorldKind.Real?.95f:.28f,profile.Blend):2.35f;

        internal static float RailOffset(float at,TrackScheduleData data,int level,int branch,WorldKind world,SplitProfile profile,int edge)
        {
            var shoulder=ShoulderWidth(profile,world);
            if(profile.Divided)
            {
                var other=Profile(at,level,-branch,world);
                var onLeft=other.Offset<0||other.Offset==0&&branch>0;
                if(edge==(onLeft?-1:1))
                {
                    var sameDeck=1-Mathf.InverseLerp(.2f,1.5f,Mathf.Abs(other.Height-profile.Height));
                    // Never let the inner barrier reach into the neighbouring carriageway on the same deck.
                    var gap=Mathf.Abs(other.Offset-profile.Offset)-(profile.Width(at)+other.Width(at))*.5f;
                    shoulder=Mathf.Lerp(shoulder,Mathf.Clamp(gap,0,shoulder),sameDeck);
                    // Where the carriageways still overlap (or the other deck passes overhead) there is no room for a divider.
                    if(InsideOther(at,profile,other,edge,shoulder))return -1;
                }
            }
            var entry=data.Entry;
            if(entry!=null&&entry.World==world&&edge==entry.Side&&at>=entry.Start&&at<entry.Start+75)
                return at<entry.Path[entry.Nose].At?-1:
                    Mathf.Lerp(.28f,shoulder,Mathf.InverseLerp(entry.Start+60,entry.Start+75,at));
            return shoulder;
        }

        internal static bool InsideOther(float at,SplitProfile profile,SplitProfile other,int edge,float rail)
        {
            var x=profile.Offset+edge*(profile.Width(at)*.5f+rail);
            return Mathf.Abs(x-other.Offset)<other.Width(at)*.5f-.05f&&other.Height-profile.Height>-.2f;
        }

        internal static bool TunnelAt(float at,int level,WorldKind world,TrackScheduleData data)
        {
            if(world!=WorldKind.Real)return false;
            var entry=data.Entry;
            if(entry!=null&&!entry.Space&&at>=entry.Start-8&&at<entry.Start+68)return false;
            foreach(var zone in data.Splits)
                if(at>=zone.At&&at<zone.At+zone.Length&&Feature(level,zone.Id)==WorldKind.Real)return true;
            return false;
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
            Jumps=Array.Empty<Jump>();
            var occupied=new List<float>();var assigned=new Dictionary<string,float>();var requests=new List<KeyValuePair<string,int>>();
            for(var i=0;i<d.Gravel.Length;i++)requests.Add(new KeyValuePair<string,int>("gravel:"+i,d.Gravel[i]));
            for(var i=0;i<d.Snow.Length;i++)requests.Add(new KeyValuePair<string,int>("snow:"+i,d.Snow[i]));
            requests.Sort((a,b)=>a.Value.CompareTo(b.Value));
            foreach(var request in requests)
            {
                var safe=OutsidePatch(request.Value*2f,occupied);if(!safe.HasValue)continue;occupied.Add(safe.Value*TrackSchedule.Pace);assigned.Add(request.Key,safe.Value);
            }
            for(var i=0;i<d.Gravel.Length;i++)if(assigned.TryGetValue("gravel:"+i,out var value))AddPatch(i+1,"gravel",value);
            for(var i=0;i<d.Snow.Length;i++)if(assigned.TryGetValue("snow:"+i,out var value))AddPatch(i+20,"snow",value);
            Patches.RemoveAll(p=>Array.Exists(Splits,z=>p.At<z.At+z.Length+TrackSchedule.Transition&&p.At+p.Length>z.At-TrackSchedule.Transition));
            var seeds=new[]{1300,1700,2200,2700};
            for(var i=0;i<seeds.Length;i++)
            {
                var branch=i%2==0?WorldKind.SciFi:WorldKind.Real;var side=i%2==0?-1:1;var previous=Junctions.Count==0?0:Junctions[Junctions.Count-1].At;
                var closest=-1f;var distance=float.MaxValue;
                for(var at=Mathf.Max(120,previous+120);at<=TrackSchedule.Distance-60;at++) if(SafeJunction(at,branch)&&Mathf.Abs(at-seeds[i])<distance) {closest=at;distance=Mathf.Abs(at-seeds[i]);}
                if(closest>=0)Junctions.Add(new Junction{Id=seeds[i],At=closest,Side=side,Branch=branch,Main=branch==WorldKind.Real?WorldKind.SciFi:WorldKind.Real});
            }
            if(!Junctions.Exists(j=>j.Branch==WorldKind.Real))
            {
                var best=float.MaxValue;var sci=0;var real=0;
                for(var a=120;a<=TrackSchedule.Distance-60;a++)if(SafeJunction(a,WorldKind.SciFi))
                    for(var b=a+120;b<=TrackSchedule.Distance-60;b++)if(SafeJunction(b,WorldKind.Real)&&Mathf.Abs(a-1300)+Mathf.Abs(b-1700)<best){best=Mathf.Abs(a-1300)+Mathf.Abs(b-1700);sci=a;real=b;}
                if(best<float.MaxValue) {Junctions.Clear();Junctions.Add(new Junction{Id=1300,At=sci,Side=-1,Branch=WorldKind.SciFi,Main=WorldKind.Real});Junctions.Add(new Junction{Id=1700,At=real,Side=1,Branch=WorldKind.Real,Main=WorldKind.SciFi});}
            }
            if(d.Cyclones)
            {
                bool Safe(float at)=>at>150&&at<TrackSchedule.Distance-150&&Array.TrueForAll(Splits,z=>at<z.At-TrackSchedule.Transition-25||at>z.At+z.Length+TrackSchedule.Transition+25)&&
                    Junctions.TrueForAll(j=>Mathf.Abs(at-j.At)>25);
                var targets=new[]{420,1200,2100};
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
                    side==1&&Array.Exists(Splits,z=>Mathf.Abs(z.At-120-at)<12))continue;
                Obstacles.Add(new RoadObstacle{Id=i+1,At=at,Side=side,Kind=(i+level)%3});
            }
            var s=TrackSchedule.Stretch(level);
            if(s!=1)
            {
                for(var i=0;i<Splits.Length;i++){Splits[i].At*=s;Splits[i].Length*=s;}
                for(var i=0;i<Patches.Count;i++){var p=Patches[i];p.At*=s;p.Time*=s;p.Length*=s;Patches[i]=p;}
                for(var i=0;i<Junctions.Count;i++){var j=Junctions[i];j.At*=s;Junctions[i]=j;}
                for(var i=0;i<Obstacles.Count;i++){var o=Obstacles[i];o.At*=s;Obstacles[i]=o;}
                for(var i=0;i<Cyclones.Count;i++){var c=Cyclones[i];c.At*=s;Cyclones[i]=c;}
            }
            // The bonus lane is real road geometry, so it is built on the final (stretched) split positions.
            if(TrackSchedule.Breaker(level)||TrackSchedule.Maze(level))Entry=new BonusLane(level,Splits,false,TrackSchedule.Maze(level));
            if(TrackSchedule.Space(level))Entry=new BonusLane(level,Splits,true);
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
            bool Safe(float at) => at>=0&&at+length<=TrackSchedule.Distance&&!Array.Exists(Splits,z=>at<z.At+z.Length+110&&at+length>z.At-110)&&!occupied.Exists(o=>at<o+length+8&&at+length+8>o);
            if(Safe(desired))return desired/TrackSchedule.Pace;
            var candidates=new List<float>();
            for(var at=0f;at+length<=TrackSchedule.Distance;at+=4)if(Safe(at))candidates.Add(at);
            foreach(var o in occupied)foreach(var at in new[]{o-length-8,o+length+8})if(Safe(at))candidates.Add(at);
            foreach(var z in Splits)foreach(var at in new[]{z.At-110-length,z.At+z.Length+110})if(Safe(at))candidates.Add(at);
            candidates.Sort((a,b)=>{var d=Mathf.Abs(a-desired).CompareTo(Mathf.Abs(b-desired));return d!=0?d:a.CompareTo(b);});
            return candidates.Count==0?(float?)null:candidates[0]/TrackSchedule.Pace;
        }
        private bool SafeJunction(float at,WorldKind branch)
        {
            if(at<120||at>TrackSchedule.Distance-60)return false;
            foreach(var z in Splits)if(at>=z.At-126&&at<=z.At+z.Length+126)return false;
            foreach(var z in Splits)if(branch==WorldKind.Real&&TrackSchedule.Feature(Level,z.Id)==WorldKind.SciFi&&at>z.At+z.Length+110&&at<=z.At+z.Length+200)return false;
            return true;
        }
        public void BuildPickups(int level,int seed)
        {
            Pickups.Clear();var d=TrackData.Get(level);var rng=new SeedRandom(seed);var stretch=TrackSchedule.Stretch(level);
            var count=level<=2?2:level<=6?3:4;var spacing=level<=2?32f:level<=6?24f:19f;
            for(var i=0;i<count;i++)Pickups.Add(new PickupSchedule{Time=Mathf.Max(1,16+i*spacing+Jitter(rng,4)),Kind="speed"});
            var targets=level>=6?new[]{42,94,142}:new[]{42,112};foreach(var target in targets)Pickups.Add(new PickupSchedule{Time=target-5.5f,Kind="shield"});
            var fire=28+Jitter(rng,8);Pickups.Add(new PickupSchedule{Time=Mathf.Clamp(fire,1,RaceSimulation.RaceDuration-5),Kind="fire"});
            if(level%3==1)Pickups.Add(new PickupSchedule{Time=Mathf.Clamp(110+Jitter(rng,8),1,RaceSimulation.RaceDuration-5),Kind="fire"});
            var health=level<=12?new[]{90}:new[]{65,140};
            foreach(var target in health){var desired=target+Jitter(rng,4);var best=desired;var score=float.MaxValue;for(var candidate=target-14;candidate<=target+14;candidate+=2){var value=Mathf.Abs(candidate-desired)*.15f;foreach(var junction in Junctions)value+=Mathf.Pow(Mathf.Max(0,8-Mathf.Abs(junction.At/stretch/16.25f-candidate)),2);foreach(var p in Pickups)value+=Mathf.Pow(Mathf.Max(0,3-Mathf.Abs(p.Time-candidate)),2);if(value<score){score=value;best=candidate;}}Pickups.Add(new PickupSchedule{Time=best,Kind="health"});}
            Pickups.Add(new PickupSchedule { Time=TurboPosition(level,rng)/TrackSchedule.Pace, Kind="turbo" });
            if(stretch!=1)for(var i=0;i<Pickups.Count;i++){var p=Pickups[i];p.Time*=stretch;Pickups[i]=p;}
            Pickups.Sort((a,b)=>a.Time.CompareTo(b.Time));
        }

        private float TurboPosition(int level,SeedRandom rng)
        {
            const float length=25*16*.5525f*3;
            var track=TrackCache.Get(level);var stretch=TrackSchedule.Stretch(level);
            var bestScore=float.PositiveInfinity;
            var best=0f;
            for (var at=120f;at+length+40<TrackSchedule.Distance;at+=8)
            {
                var end=at+length;
                bool TooClose(float hazard) => Mathf.Abs(hazard-at)<60 || Mathf.Abs(hazard-end)<20;
                if (Pickups.Exists(p=>Mathf.Abs(p.Time*TrackSchedule.Pace-at)<26) ||
                    Junctions.Exists(j=>TooClose(j.At/stretch))) continue;
                if(Entry!=null&&end*stretch>Entry.Start-60&&at*stretch<Entry.ReturnAt+25)continue;
                var score=rng.Next()+(at>TrackSchedule.Distance*.5f ? 4 : 0);
                var consecutive=0;
                for (var d=at-40;d<=end+40;d+=8)
                {
                    var curvature=Mathf.Abs(track.Curvature(d*stretch))*stretch;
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
