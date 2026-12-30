using System.Collections.Generic;
using UnityEngine;

namespace TurboVerse
{
    // Local to the fork. The mesh, boost trigger and chase camera all use metres along this path.
    public sealed class BonusLane
    {
        public const float Width=4.5f, Half=Width*.5f, Gradient=.7f, RiseLength=55, Lip=4;
        public readonly bool Space,Maze;
        public readonly int Side;
        public readonly float Start, RoadHalf, Centre, BoostAt, BendAt, Gate, ReturnAt;
        public WorldKind World=>Space?WorldKind.Neon:WorldKind.Terra;
        public string Name=>Space?"SPACE BATTLE":Maze?"ISLAND MAZE":"TUNNEL BREAKER";
        public string Direction=>Side<0?"LEFT":"RIGHT";
        internal readonly int Nose;
        internal readonly List<Station> Path=new List<Station>();
        private readonly TrackSampler track;

        internal readonly struct Station
        {
            public readonly Vector3 P,F,R,N;
            public readonly float S,At;
            public Station(Vector3 point,Vector3 forward,float distance,float at)
            {
                P=point;F=forward.normalized;R=Vector3.Cross(Vector3.up,F).normalized;
                N=Vector3.Cross(F,R);S=distance;At=at;
            }
        }

        internal BonusLane(int level,SplitZone zone,bool space,bool maze=false)
        {
            Space=space;Maze=maze&&!space;
            track=TrackCache.Get(level);
            Side=(int)Mathf.Sign(space?TrackSchedule.SpaceLane(level):Maze?TrackSchedule.MazeLane(level):TrackSchedule.BreakerLane(level));
            Start=space?TrackSchedule.SpaceRamp(zone)-110:zone.At+55;
            RoadHalf=zone.Lanes*2;
            Centre=Side*(RoadHalf-Half);
            var separation=space?60:55;
            var shift=space?10f:8f;
            float Offset(float d)=>Mathf.SmoothStep(0,shift,d/separation);
            Vector3 Point(float d)=>Main(d,Centre+Side*Offset(d));
            for(int d=0;d<=60;d++)
            {
                if(Nose==0&&Offset(d)>=Width+(space?1.4f:2))Nose=d;
                Add(Point(d),Point(d+.5f)-Point(d-.5f),Start+d);
            }
            BoostAt=Path[Nose].S+(space?4:3);
            var last=Path[Path.Count-1];
            BendAt=last.S;
            if(space)
            {
                // The 70% grade is reached progressively, then held through the launch lip.
                for(int x=1;x<=RiseLength+Lip;x++)
                {
                    var slope=Gradient*Mathf.Min(1,x/RiseLength);
                    var height=slope*Mathf.Min(x,RiseLength)*.5f+Gradient*Mathf.Max(0,x-RiseLength);
                    Add(last.P+last.F*x+Vector3.up*height,last.F+Vector3.up*slope,last.At+x);
                }
                ReturnAt=TrackSchedule.SpaceRamp(zone)+SpaceBattle.RampLength+SpaceBattle.RampAfter+TunnelBreaker.PlayerZ;
            }
            else
            {
                var pivot=last.P+last.R*(Side*11);
                for(int degrees=2;degrees<=90;degrees+=2)
                {
                    var turn=Quaternion.AngleAxis(Side*degrees,Vector3.up);
                    Add(pivot+turn*(last.P-pivot),turn*last.F,last.At);
                }
                last=Path[Path.Count-1];
                for(int d=1;d<=24;d++)Add(last.P+last.F*d,last.F,last.At);
                ReturnAt=last.At;
            }
            Gate=Path[Path.Count-1].S;
        }

        internal Vector3 Main(float d,float lateral)
        {
            var frame=track.Frame(Start+d,Start);
            return TrackSampler.RoadPoint(frame,lateral,0,0)-Vector3.forward*8;
        }

        private void Add(Vector3 p,Vector3 f,float at)
        {
            var s=0f;
            if(Path.Count>0)
            {
                var prev=Path[Path.Count-1];
                s=prev.S+Vector3.Distance(prev.P,p);
            }
            Path.Add(new Station(p,f,s,at));
        }

        public bool Contains(float lateral)=>Side*lateral>=Mathf.Max(.75f,RoadHalf-Width)&&Side*lateral<=RoadHalf+1;

        internal Station Sample(float s)
        {
            if(s<=0||s>=Gate)
            {
                var end=s<=0?Path[0]:Path[Path.Count-1];
                return new Station(end.P+(s-end.S)*end.F,end.F,s,end.At);
            }
            int lo=0,hi=Path.Count-1;
            while(hi-lo>1)
            {
                int mid=(lo+hi)/2;
                if(Path[mid].S<s)lo=mid;else hi=mid;
            }
            var a=Path[lo];var b=Path[hi];
            var t=Mathf.InverseLerp(a.S,b.S,s);
            return new Station(Vector3.Lerp(a.P,b.P,t),Vector3.Slerp(a.F,b.F,t),s,Mathf.Lerp(a.At,b.At,t));
        }
    }
}
