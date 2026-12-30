using System.Collections.Generic;
using UnityEngine;

namespace TurboVerse
{
    public enum MazePhase { Ready, Playing, Won, Lost }
    public enum MazeEnd { None, DeadEnd, Loop, Time, Exit, Walls }
    public enum MazeRoadKind { Start, Forward, Finish, Loop, DeadEnd }

    public struct MazeEvents { public bool Junction, Boost, Loop, Crash, Finish, Done, Wall; }

    /// <summary>One drivable ribbon of the island. Points are metres on the island plane (x east, y north).</summary>
    public sealed class MazeRoad
    {
        public readonly MazeRoadKind Kind;
        public readonly Vector2[] Points;
        public readonly float[] Along;
        /// <summary>Drawn part of a loop; the shared coast road and the return to START are drawn once by the island.</summary>
        public readonly float Drawn;
        public int Next=-1;
        public bool Boost;
        public float BoostAt;
        public float Length=>Along[Along.Length-1];
        public MazeRoad(MazeRoadKind kind,List<Vector2> points,int drawn=-1)
        {
            Kind=kind;Points=points.ToArray();Along=new float[Points.Length];
            for(var i=1;i<Points.Length;i++)Along[i]=Along[i-1]+Vector2.Distance(Points[i-1],Points[i]);
            Drawn=drawn<0?Length:Along[Mathf.Clamp(drawn,0,Points.Length-1)];
        }
        public Vector2 At(float s,out Vector2 forward)
        {
            s=Mathf.Clamp(s,0,Length);
            var lo=0;var hi=Along.Length-1;
            while(hi-lo>1){var mid=(lo+hi)/2;if(Along[mid]<=s)lo=mid;else hi=mid;}
            var span=Mathf.Max(.0001f,Along[hi]-Along[lo]);
            forward=(Points[hi]-Points[lo]).normalized;
            return Vector2.Lerp(Points[lo],Points[hi],(s-Along[lo])/span);
        }
    }

    public sealed class MazeJunction
    {
        public Vector2 At;
        public int Left,Right,Correct;
        public int Exit(int side)=>side<0?Left:Right;
    }

    /// <summary>
    /// Island Maze bonus. The player drives through a chain of forks: the signed route reaches the
    /// checkered flag, coast loops sweep round the island back to START and dead ends hit a barrier;
    /// any road that does not reach the flag ends the bonus.
    /// </summary>
    public sealed class MazeRun
    {
        public const float Unit=6, Cruise=4, Slow=2, BoostDrive=8, BoostDuration=2.2f, RoadWidth=7, LaneLimit=2.55f;
        public const float Column=24, Coast=60, ResultDuration=1.4f, FinishBonus=10000, SecondBonus=100, DecisionRange=30;
        public const int MaxWallHits=5;
        public const float CarScale=.72f;

        public readonly List<MazeRoad> Roads=new List<MazeRoad>();
        public readonly List<MazeJunction> Junctions=new List<MazeJunction>();
        /// <summary>Coast roads per side (0 left, 1 right) from their highest merge down and round to START.</summary>
        public readonly MazeRoad[] Coasts=new MazeRoad[2];
        public int Level {get;private set;}=3;
        public int Stage {get;private set;}
        public int Rows {get;private set;}
        public float Spacing {get;private set;}
        public MazePhase Phase {get;private set;}
        public MazeEnd Reason {get;private set;}
        public int Road {get;private set;}
        public float S {get;private set;}
        public float Lateral {get;private set;}
        public float Drive {get;private set;}
        public float Heading {get;private set;}
        public int WallHits {get;private set;}
        private int wallContact;
        public float BoostTime {get;private set;}
        public float TimeLimit {get;private set;}
        public float Remaining {get;private set;}
        public float ResultTime {get;private set;}
        public float Age {get;private set;}
        public int Score {get;private set;}
        public float RouteLength {get;private set;}
        public Vector2 Finish {get;private set;}
        public Vector2 StartPoint {get;private set;}
        public Rect Bounds {get;private set;}
        public int Choice {get;private set;}=1;
        public bool Won=>Phase==MazePhase.Won;
        public bool Done=>(Phase==MazePhase.Won||Phase==MazePhase.Lost)&&ResultTime>=ResultDuration;
        public float Speed=>Drive*Unit;
        public MazeRoad Current=>Roads[Road];

        public static int StageFor(int level)=>Mathf.Clamp((level-3)/4,0,4);
        public static float TimeFor(float routeLength,int stage)=>Mathf.Ceil(routeLength/(Cruise*Unit)*(1.12f-.02f*stage)+3);

        public void Reset(){Roads.Clear();Junctions.Clear();Coasts[0]=Coasts[1]=null;Phase=MazePhase.Ready;Score=0;Reason=MazeEnd.None;}

        /// <summary>Lays out the island for this level and parks the car at START.</summary>
        public void Start(int level)
        {
            Reset();Level=level;Stage=StageFor(level);Build();
            Road=0;S=0;Lateral=0;Drive=0;Heading=0;WallHits=0;wallContact=0;BoostTime=0;ResultTime=0;Age=0;Choice=1;
            Remaining=TimeLimit;Phase=MazePhase.Ready;
        }

        public void Go(){if(Phase==MazePhase.Ready)Phase=MazePhase.Playing;}
        public void End(MazeEnd reason){if(Phase==MazePhase.Playing||Phase==MazePhase.Ready){Phase=MazePhase.Lost;Reason=reason;ResultTime=0;}}

        private void Build()
        {
            var rng=new System.Random(7919*Level+17);
            float R()=>(float)rng.NextDouble();
            Rows=5+Stage*2;Spacing=76-Stage*4;
            var deadChance=.3f+Stage*.12f;var boostChance=.6f-Stage*.08f;
            var start=new Vector2(0,-Spacing);StartPoint=start;
            var column=0;var xs=new List<int>{0};
            var sides=new List<int>();
            for(var r=0;r<Rows;r++)
            {
                var side=column<0?1:column>0?-1:R()<.5f?-1:1;
                sides.Add(side);column+=side;xs.Add(column);
            }
            Vector2 Node(int r)=>new Vector2(xs[r]*Column,r*Spacing);
            Finish=new Vector2(xs[Rows]*Column,Rows*Spacing);
            Roads.Add(new MazeRoad(MazeRoadKind.Start,Line(start,Node(0))));
            Roads[0].Next=0;
            var routeLength=Roads[0].Length;
            var loopMerges=new List<(int road,int side,float y)>();
            var boosts=0;
            for(var r=0;r<Rows;r++)
            {
                var j=new MazeJunction{At=Node(r)};Junctions.Add(j);
                var side=sides[r];
                var target=r==Rows-1?Finish:Node(r+1);
                var forward=Fork(j.At,target);
                var correct=new MazeRoad(r==Rows-1?MazeRoadKind.Finish:MazeRoadKind.Forward,forward){Next=r==Rows-1?-1:r+1};
                routeLength+=correct.Length;
                if(r<Rows-1&&(R()<boostChance||r==Rows-2&&boosts==0)){correct.Boost=true;correct.BoostAt=correct.Length*.45f;boosts++;}
                var wrongSide=-side;
                var dead=Stage>0||r>0?R()<deadChance:false;
                MazeRoad wrong;
                if(dead)wrong=new MazeRoad(MazeRoadKind.DeadEnd,Spur(j.At,wrongSide));
                else
                {
                    var hook=Hook(j.At,wrongSide);
                    wrong=new MazeRoad(MazeRoadKind.Loop,hook);
                    loopMerges.Add((Roads.Count+(side<0?1:0),wrongSide,hook[hook.Count-1].y));
                }
                var correctIndex=Roads.Count+(side<0?0:1);
                if(side<0){Roads.Add(correct);Roads.Add(wrong);j.Left=correctIndex;j.Right=correctIndex+1;}
                else{Roads.Add(wrong);Roads.Add(correct);j.Left=correctIndex-1;j.Right=correctIndex;}
                j.Correct=side;
            }
            RouteLength=routeLength;
            TimeLimit=TimeFor(routeLength,Stage);
            // Each loop rides its coast road down from where it merges and sweeps back into START.
            for(var s=0;s<2;s++)
            {
                var top=float.MinValue;var dir=s==0?-1:1;
                foreach(var m in loopMerges)if(m.side==dir)top=Mathf.Max(top,m.y);
                if(top==float.MinValue)continue;
                Coasts[s]=new MazeRoad(MazeRoadKind.Loop,CoastPath(dir,top));
            }
            foreach(var m in loopMerges)
            {
                var hook=Roads[m.road];var points=new List<Vector2>(hook.Points);
                var tail=CoastPath(m.side,m.y);points.AddRange(tail.GetRange(1,tail.Count-1));
                Roads[m.road]=new MazeRoad(MazeRoadKind.Loop,points,hook.Points.Length-1){Next=-1};
            }
            var width=Coast+18;
            Bounds=Rect.MinMaxRect(-width,start.y-Spacing*.95f,width,Finish.y+38);
        }

        private static List<Vector2> Line(Vector2 a,Vector2 b,int steps=12)
        {
            var list=new List<Vector2>();for(var i=0;i<=steps;i++)list.Add(Vector2.Lerp(a,b,i/(float)steps));return list;
        }
        private static List<Vector2> Bezier(Vector2 a,Vector2 b,Vector2 c,Vector2 d,int steps=24,List<Vector2> list=null)
        {
            list??=new List<Vector2>();
            for(var i=list.Count==0?0:1;i<=steps;i++)
            {
                var t=i/(float)steps;var u=1-t;
                list.Add(u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d);
            }
            return list;
        }
        private static List<Vector2> Fork(Vector2 a,Vector2 b)
        {
            var rise=(b.y-a.y)*.45f;
            return Bezier(a,a+Vector2.up*rise,b-Vector2.up*rise,b,28);
        }
        private static List<Vector2> Spur(Vector2 a,int side)
        {
            return Bezier(a,a+new Vector2(side*2,14),a+new Vector2(side*12,22),a+new Vector2(side*19,31),14);
        }
        // Leaves the fork heading north, bends outward and hooks back south onto the coast road.
        private static List<Vector2> Hook(Vector2 a,int side)
        {
            var coast=side*Coast;
            return Bezier(a,a+new Vector2(side*3,30),new Vector2(coast,a.y+46),new Vector2(coast,a.y+18),30);
        }
        private List<Vector2> CoastPath(int side,float from)
        {
            var coast=side*Coast;var bottom=StartPoint.y+Spacing*.45f;
            var list=Line(new Vector2(coast,from),new Vector2(coast,bottom),Mathf.Max(2,Mathf.CeilToInt((from-bottom)/6)));
            return Bezier(new Vector2(coast,bottom),new Vector2(coast,StartPoint.y-Spacing*.75f),StartPoint+new Vector2(0,-Spacing*.85f),StartPoint,26,list);
        }

        public Vector2 Position(out Vector2 forward)
        {
            var p=Current.At(S,out forward);
            return p+new Vector2(forward.y,-forward.x)*Lateral;
        }
        public MazeJunction Upcoming=>Current.Next>=0?Junctions[Current.Next]:null;
        public float ToJunction=>Current.Next>=0?Current.Length-S:float.MaxValue;
        /// <summary>The correct road the next fork wants, for demo steering and hints.</summary>
        public int CorrectSide=>Upcoming?.Correct??0;

        public MazeEvents Step(float dt,float steering,bool brake,bool demo,bool accelerate=false)
        {
            var e=new MazeEvents();
            Age+=dt;
            if(Phase==MazePhase.Won||Phase==MazePhase.Lost)
            {
                ResultTime+=dt;Drive=Mathf.MoveTowards(Drive,0,dt*8);
                e.Done=Done;return e;
            }
            if(Phase!=MazePhase.Playing)return e;
            Remaining=Mathf.Max(0,Remaining-dt);
            if(Remaining<=0){End(MazeEnd.Time);e.Crash=true;return e;}
            if(demo)
            {
                var want=Upcoming!=null&&ToJunction<DecisionRange*1.6f?Upcoming.Correct*1.4f:0;
                steering=Mathf.Clamp((want-Lateral)*1.5f,-1,1);brake=false;accelerate=true;
            }
            var road=Current;road.At(S,out var oldForward);
            var movement=steering*9*dt;
            road.At(S+Mathf.Min(2,road.Length-S),out var nextForward);
            var turn=Mathf.Atan2(nextForward.x*oldForward.y-nextForward.y*oldForward.x,Vector2.Dot(oldForward,nextForward));
            movement-=Mathf.Clamp(turn*Drive*Unit*.12f,-2.5f*dt,2.5f*dt);
            Lateral=Mathf.Clamp(Lateral+movement,-LaneLimit,LaneLimit);
            var contact=Mathf.Abs(Lateral)>=LaneLimit-.001f?(int)Mathf.Sign(Lateral):0;
            if(contact!=0&&wallContact!=contact)
            {
                WallHits++;e.Wall=true;
                Drive=Mathf.Min(Drive,Slow);
                if(WallHits>=MaxWallHits){End(MazeEnd.Walls);e.Crash=true;return e;}
            }
            if(contact!=0)wallContact=contact;
            else if(Mathf.Abs(Lateral)<LaneLimit-.35f)wallContact=0;
            Heading=Mathf.MoveTowards(Heading,steering*12,dt*65);
            if(Mathf.Abs(Lateral)>.35f)Choice=Lateral<0?-1:1;
            if(BoostTime>0)BoostTime=Mathf.Max(0,BoostTime-dt);
            var target=brake?(accelerate?Slow:0):accelerate?(BoostTime>0?BoostDrive:Cruise):0;
            Drive=Mathf.MoveTowards(Drive,target,dt*(target>Drive?7:5));
            var before=S;S+=Speed*dt;
            if(road.Boost&&before<road.BoostAt&&S>=road.BoostAt){BoostTime=BoostDuration;e.Boost=true;}
            var guard=0;
            while(S>=Current.Length&&guard++<4)
            {
                road=Current;var over=S-road.Length;
                switch(road.Kind)
                {
                    case MazeRoadKind.Finish:
                        S=road.Length;Phase=MazePhase.Won;ResultTime=0;
                        Score=Mathf.RoundToInt(FinishBonus+SecondBonus*Mathf.Floor(Remaining));e.Finish=true;return e;
                    case MazeRoadKind.DeadEnd:
                        S=road.Length;End(MazeEnd.DeadEnd);e.Crash=true;return e;
                    case MazeRoadKind.Loop:
                        // Circled back to START without reaching the flag: the bonus is over.
                        S=road.Length;End(MazeEnd.Loop);e.Loop=true;return e;
                    default:
                        Road=Junctions[road.Next].Exit(Choice);S=over;e.Junction=true;break;
                }
            }
            return e;
        }
    }
}
