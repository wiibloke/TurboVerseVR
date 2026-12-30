using UnityEngine;

namespace TurboVerse
{
    public readonly struct TimeBonusFrame
    {
        public readonly int Remaining,Points;
        public readonly bool Complete;
        public TimeBonusFrame(int remaining,int points,bool complete){Remaining=remaining;Points=points;Complete=complete;}
    }

    public sealed class RaceResult
    {
        public const int Target=180,PerSecond=10;
        public int Seconds {get;private set;}
        public int Points=>Seconds*PerSecond;
        public float Elapsed {get;private set;}
        public float Duration=>Mathf.Clamp(Mathf.Abs(Seconds)/20f,1.2f,4.5f);
        public bool Complete=>Seconds==0||Elapsed>=Duration;
        public bool Bonus=>Seconds>0;
        public bool Penalty=>Seconds<0;
        public string Heading=>Bonus?"TIME BONUS":Penalty?"TIME PENALTY":"ON TARGET";
        public float TargetTime {get;private set;}
        public RaceResult(float actual=Target,float target=Target){TargetTime=target;Seconds=Mathf.FloorToInt(target-Mathf.Max(0,actual)+.5f);}
        public void Tick(float dt){Elapsed+=Mathf.Max(0,dt);}
        public TimeBonusFrame Display
        {
            get
            {
                var total=Mathf.Abs(Seconds);
                var shown=Complete?total:Mathf.Min(total,Mathf.FloorToInt(Mathf.Max(0,Elapsed)/Duration*total));
                var sign=Seconds<0?-1:Seconds>0?1:0;
                return new TimeBonusFrame((total-shown)*sign,shown*PerSecond*sign,shown==total);
            }
        }
        public static string Signed(int value)=>value>0?"+"+value:value<0?value.ToString():"0";
        public static string Score(int value)=>(value<0?"-":"")+Mathf.Abs(value).ToString("D6");
        public static string Clock(float value)
        {
            var whole=Mathf.Max(0,Mathf.FloorToInt(value+.5f));
            return whole/60+":"+(whole%60).ToString("D2");
        }
    }

    public sealed class ResultFlow
    {
        public int Selection,PromptSelection;
        public bool Prompt,Offered;
        public float Age;
        public void Reset(){Selection=PromptSelection=0;Prompt=Offered=false;Age=0;}
        public void Tick(float dt,RaceSimulation race,Leaderboard board)
        {
            Age+=Mathf.Max(0,dt);
            if(Offered||race.IsDemo||board.Consent==false||!board.Qualifies(race.Score))return;
            if(race.State==RaceState.Over||race.State==RaceState.Complete&&Progression.IsLast(race.Level)&&Age>=4.5f)
            {Offered=true;Prompt=true;}
        }
        public int Move(int direction,int actions)=>Mathf.Clamp(Selection+direction,0,actions-1);
    }
}
