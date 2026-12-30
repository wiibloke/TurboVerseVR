using System;
using System.Collections.Generic;
using UnityEngine;

namespace TurboVerse
{
    public readonly struct TrackPoint
    {
        public readonly float X, Y;
        public TrackPoint(float x, float y) { X=x; Y=y; }
        public static TrackPoint operator +(TrackPoint a, TrackPoint b) => new TrackPoint(a.X+b.X,a.Y+b.Y);
        public static TrackPoint operator -(TrackPoint a, TrackPoint b) => new TrackPoint(a.X-b.X,a.Y-b.Y);
        public static TrackPoint operator *(TrackPoint a, float b) => new TrackPoint(a.X*b,a.Y*b);
        public float Length => Mathf.Sqrt(X*X+Y*Y);
        public static TrackPoint Lerp(TrackPoint a, TrackPoint b, float t) => a+(b-a)*t;
        public static TrackPoint Quadratic(TrackPoint a, TrackPoint b, TrackPoint c, float t) => Lerp(Lerp(a,b,t),Lerp(b,c,t),t);
        public Vector2 Vector => new Vector2(X,Y);
    }

    public sealed class TrackDefinition
    {
        public int Id;
        public string Name;
        public float Bend, EnemyFactor;
        public TrackPoint[] Points;
        public int[] Gravel, Snow;
        public string Theme, Weather, Terrain, Lighting;
        public string TerraNote,NeonNote,Surface="tarmac";
        public float Wind;
        public bool Rain,Snowfall,Cyclones,Clearing,Coastal;
        public Color Sky, Horizon, Fog, Ground, Hill, Tree, Water, Sand, Light;
        public bool River, Beach;
        public TrackDefinition(int id,string name,float bend,float enemy,string points,string gravel="",string snow="")
        {
            Id=id; Name=name; Bend=bend; EnemyFactor=enemy;
            var raw=points.Split(' '); Points=new TrackPoint[raw.Length];
            for(var i=0;i<raw.Length;i++) {var p=raw[i].Split(','); Points[i]=new TrackPoint(float.Parse(p[0]),float.Parse(p[1]));}
            Gravel=Numbers(gravel); Snow=Numbers(snow);
        }
        public static int[] Numbers(string data)
        {
            if(string.IsNullOrEmpty(data)) return Array.Empty<int>();
            var parts=data.Split(' '); var result=new int[parts.Length];
            for(var i=0;i<parts.Length;i++) result[i]=int.Parse(parts[i]);
            return result;
        }
    }

    /// <summary>Campaign order: the airfield drag races sit between levels 5/6 and 13/14.</summary>
    public static class Progression
    {
        public const int DragOne=21,DragTwo=22;
        public static readonly int[] Order={1,2,3,4,5,DragOne,6,7,8,9,10,11,12,13,DragTwo,14,15,16,17,18,19,20};
        public static int Count=>Order.Length;
        public static bool IsDrag(int level)=>level==DragOne||level==DragTwo;
        public static int DragTarget(int level)=>level==DragTwo?14:10;
        public static int Slot(int level){var i=Array.IndexOf(Order,level);return i<0?0:i;}
        public static int At(int slot)=>Order[Mathf.Clamp(slot,0,Order.Length-1)];
        public static int Next(int level)=>At(Slot(level)+1);
        public static bool IsLast(int level)=>Slot(level)==Order.Length-1;
        /// <summary>1-based campaign stage reached when only the old circuit level unlock is known.</summary>
        public static int StageFromLegacy(int unlockedLevel)=>Slot(Mathf.Clamp(unlockedLevel,1,TrackData.CircuitCount))+1;
    }

    public static class TrackData
    {
        public static readonly TrackDefinition[] Levels = {
            new TrackDefinition(1,"OPEN ROAD",.35f,.65f,"12,18 46,18 54,30 46,42 14,42 6,30"),
            new TrackDefinition(2,"FIRST FLIGHT",.5f,.75f,"12,16 40,16 52,24 54,36 42,44 14,44 6,34 6,24"),
            new TrackDefinition(3,"LIFT OFF",.65f,.85f,"12,16 34,16 46,20 54,28 52,38 42,44 26,42 14,44 6,34 6,24"),
            new TrackDefinition(4,"GRAVEL RUN",.8f,.95f,"10,18 28,14 44,18 54,28 52,40 42,48 28,44 20,48 8,38 6,28","18 46 76"),
            new TrackDefinition(5,"LONG HAUL",.95f,1.05f,"10,16 30,16 36,22 46,16 56,26 52,38 44,44 34,38 24,46 12,42 6,30","18 45 70"),
            new TrackDefinition(6,"WHITEOUT",1.1f,1.15f,"12,14 30,14 36,20 46,14 56,24 54,36 44,44 34,38 26,48 14,44 6,32 6,24","18 45 70","25 52 78"),
            new TrackDefinition(7,"CROSSWIND",1.25f,1.25f,"10,16 26,12 36,18 46,12 56,24 52,34 42,40 34,34 26,42 16,48 6,38 6,26","15 40 68"),
            new TrackDefinition(8,"NIGHT RUN",1.4f,1.35f,"10,14 28,14 34,20 44,14 56,24 54,34 46,40 38,34 30,44 20,48 10,40 6,30 6,22","15 38 62"),
            new TrackDefinition(9,"FINAL APPROACH",1.6f,1.45f,"10,14 26,12 34,18 44,12 56,22 54,32 46,38 38,32 30,40 22,46 12,42 6,32 8,22","12 34 56 76"),
            new TrackDefinition(10,"TURBO RUN",1.8f,1.55f,"10,12 26,12 34,18 44,12 56,22 54,30 46,36 38,30 30,38 22,46 12,42 6,32 8,20","12 32 52 72"),
            new TrackDefinition(11,"AMBER SWITCHBACK",1.95f,1.65f,"10,14 44,14 54,22 50,28 56,36 46,42 38,36 30,44 20,40 12,46 6,34 10,26 6,20","12 34 56 76"),
            new TrackDefinition(12,"BLUE HOUR",2.05f,1.75f,"10,14 42,14 50,20 56,28 52,36 44,42 36,34 28,42 20,38 12,46 6,36 10,28 6,20","12 34 56 76"),
            new TrackDefinition(13,"FROZEN SWITCHES",2.15f,1.85f,"10,14 40,14 48,20 56,18 54,28 48,34 56,40 44,46 34,38 26,44 16,40 8,46 6,34 10,26","12 34 56 76","22 44 66 84"),
            new TrackDefinition(14,"DUST DEVIL",2.25f,1.95f,"10,14 38,14 46,20 54,16 56,26 50,32 56,40 44,44 36,36 28,44 18,40 10,46 6,34 10,26","12 34 56 76"),
            new TrackDefinition(15,"CANOPY RUSH",2.35f,2.05f,"10,14 44,14 52,18 56,24 56,34 52,40 44,44 36,38 28,44 20,38 12,44 6,34 10,26 6,18","12 34 56 76"),
            new TrackDefinition(16,"MIDNIGHT BLITZ",2.45f,2.15f,"10,14 44,14 52,18 56,24 56,34 52,40 44,44 36,40 28,44 20,36 12,44 6,34 10,26 6,18","12 34 56 76"),
            new TrackDefinition(17,"ASHEN CIRCUIT",2.55f,2.25f,"10,14 44,14 52,18 56,24 56,34 52,40 44,44 36,38 28,46 20,38 12,44 6,34 10,26 6,18","12 34 56 76"),
            new TrackDefinition(18,"CRIMSON GAUNTLET",2.65f,2.35f,"10,14 44,14 52,18 56,24 56,34 52,40 44,44 36,42 28,36 20,44 12,38 6,34 10,26 6,18","12 34 56 76"),
            new TrackDefinition(19,"STORM CHASER",2.75f,2.45f,"10,14 44,14 52,18 56,24 56,34 52,40 44,44 36,38 28,44 20,36 12,44 6,34 10,26 6,18","12 34 56 76"),
            new TrackDefinition(20,"FINAL HORIZON",2.85f,2.55f,"10,14 44,14 52,18 56,24 56,34 52,40 44,44 36,46 28,36 20,44 12,36 6,34 10,24 6,18","12 34 56 76"),
            new TrackDefinition(21,"AIRFIELD DRAG",.35f,1f,"12,18 46,18 54,30 46,42 14,42 6,30"),
            new TrackDefinition(22,"AIRFIELD DRAG II",.35f,2f,"12,18 46,18 54,30 46,42 14,42 6,30")
        };
        public const int CircuitCount=20;
        private static readonly string[] Themes = {
            "FROST FOREST|snow|snow|overcast|294b68|91b6ce|6a8390|8fa8ba|356b72|79cde7|dce8e8|bdefff|1|0",
            "MISTY PINES|mist|grass|mist|31575f|8eb8bb|3e6557|587d78|1e604f|62aebc|a9b6a0|c3f1e8|1|0",
            "RIVER VALLEY|rain|grass|rain|23475e|7398b3|426b43|537e6b|247b53|3eadd3|c4c49b|b8e8ff|1|1",
            "COASTAL RUN|clear|gravel|day|276e87|b6e7ef|527e53|6b967a|2d8b62|39c8e4|f0d39a|d8f7ff|1|1",
            "GOLDEN WOODS|wind|grass|golden|6a6a64|f0c38a|6b7342|8a8b62|b0913e|5caeb8|e8c17d|ffe7ad|1|0",
            "WHITEOUT|snow|snow|overcast|4c6e87|d0e4ee|8aa0a8|a8bac7|4e7e87|8bd8f1|e5edf0|d4f3ff|1|1",
            "SUNSET BEACH|sandstorm|sand|sunset|805a73|f0a26d|876c55|9b7366|4b8c68|58b8cf|f3bd83|ffd8b0|1|1",
            "NIGHT OASIS|sandstorm|sand|night|07142d|17365b|695844|705b4b|244b45|2c778f|9f8258|9cbfff|1|1",
            "VOLCANIC COAST|rain|gravel|rain|633c53|cf795e|5f4c52|85535a|6f6a50|5eabc4|d49b71|ffb78b|1|1",
            "TROPICAL HEAT|heat|grass|day|3e7d8c|ffd996|547b47|5d8a69|258b58|35d4d8|ffda91|ffefb1|1|1"
        };
        static TrackData()
        {
            for(var i=0;i<10;i++) Theme(Levels[i],Themes[i]);
            Theme(Levels[20],Themes[3]);Theme(Levels[21],Themes[7]);
            for(var i=10;i<20;i++)
            {
                var baseIndex=new[]{4,7,5,6,2,7,8,6,1,9}[i-10];
                Theme(Levels[i],Themes[baseIndex]);
                Levels[i].Theme=new[]{"AMBER RIDGE","BLUE HOUR","FROZEN PASS","DESERT STORM","EMERALD CANOPY","MIDNIGHT CITY","ASHEN VALLEY","CRIMSON DUNES","STORM FRONT","NEON HORIZON"}[i-10];
            }
            Override(11,"sky=725445 hill=a06d48 ground=7b6944 tree=b77738");
            Override(12,"lighting=dusk sky=132b55 horizon=5e83b3 ground=334c60 hill=52677e water=428cba");
            Override(13,"sky=244c73 horizon=9acde5 ground=6c91a6 hill=8faec6 tree=327d9b");
            Override(14,"weather=sandstorm lighting=mist sky=8c6458 horizon=e4a97d ground=957457 hill=ae8061 sand=f2c58b");
            Override(15,"weather=rain lighting=rain sky=245e67 ground=286d49 hill=3e855f tree=23a765 water=32c6ba");
            Override(16,"sky=070e2b horizon=28477c ground=263b55 hill=3d4e73 tree=276e87 water=2c9acb");
            Override(17,"weather=wind lighting=overcast sky=414b65 horizon=9b9fb6 ground=595c63 hill=777c87 tree=4b6670");
            Override(18,"lighting=sunset sky=663d67 horizon=ff956d ground=89554d hill=aa625a sand=f49b70");
            Override(19,"weather=rain lighting=rain sky=183b57 horizon=79a8c4 ground=31535f hill=456c7d tree=236c70");
            Override(20,"lighting=dusk sky=28305b horizon=ff9d8e ground=3b5268 hill=5b6283 tree=2d9b87 water=43d6e3");
            ConfigureWorlds();
        }
        private static void ConfigureWorlds()
        {
            void Set(int level,string theme,string terrain,string weather,string lighting,string surface,string terra,string neon,float wind=0,bool rain=false,bool snow=false,bool cyclones=false,bool clearing=false)
            {
                var d=Get(level);d.Theme=theme;d.Terrain=terrain;d.Weather=weather;d.Lighting=lighting;d.Surface=surface;d.TerraNote=terra;d.NeonNote=neon;d.Wind=wind;d.Rain=rain;d.Snowfall=snow;d.Cyclones=cyclones;d.Clearing=clearing;
            }
            Set(1,"FROST FOREST","snow","overcast","overcast","tarmac","FROST FOREST / SNOW","ICE ORBIT / CRYSTALS",0,false,true);
            Set(2,"SNOWY PINES","snow","snow","overcast","tarmac","SNOWY FOREST / SNOWING","FROST ORBIT / CRYSTAL SNOW",0,false,true);
            Set(3,"STARLIT FOREST","forest","clear","night","tarmac","NIGHT FOREST / STARS","STARFIELD / CLEAR ORBIT");
            Set(4,"OUTBACK WIND","outback","wind","day","sand","OUTBACK / LIGHT WIND","DUST BELT / ION WIND",.3f);
            Set(5,"SANDSTORM VALLEY","sand","sandstorm","sunset","sand","SANDSTORM / CYCLONES","ION CYCLONES / DUST STORM",.85f,false,false,true);
            Set(6,"NIGHT OUTBACK","outback","sandstorm","night","sand","NIGHT OUTBACK / WIND & CYCLONES","NIGHT ION STORM / STARS",.65f,false,false,true);
            Set(7,"OPEN PLAINS","plains","clear","day","tarmac","OPEN PLAINS / CLEAR SKIES","OPEN ORBIT / CLEAR SPACE");
            Set(8,"RAINY PLAINS","plains","rain","overcast","wet","OPEN PLAINS / SLIPPERY RAIN","PLASMA RAIN / WET DECK",0,true);
            Set(9,"NIGHT RAIN","plains","rain clearing","night","wet","NIGHT RAIN / CLEARING STARS","NIGHT PLASMA / CLEARING STARS",0,true,false,false,true);
            Set(10,"DEEP VALLEY","mountain","clear","day","tarmac","DEEP VALLEY / TARMAC","DEEP ORBIT / FLOATING PEAKS");
            Set(11,"MOUNTAIN PASS","mountain","mist","day","mixed pass","CLIMBING PASS / TARMAC & GRAVEL","ASCENT / DECK & GRAVEL");
            Set(12,"HIGH PASS","mountain","wind dust","dusk","gravel","HIGH PASS / WIND & GRAVEL DUST","DUSK ORBIT / ION DUST",.9f);
            Set(13,"NIGHT DESCENT","mountain","clear","night","tarmac","NIGHT DESCENT / EPIC VIEWS","NIGHT DESCENT / EPIC ORBIT");
            Set(14,"ALPINE VALLEY","snow","clear","day","snow","ALPINE VALLEY / SHEER SNOW ROADS","ICE ORBIT / FLOATING GLACIERS");
            Set(15,"ALPINE SWITCHBACK","snow","snow","overcast","snow","ALPINE SWITCHBACK / SNOW","ICE SWITCHBACK / CRYSTALS",0,false,true);
            Set(16,"ALPINE NIGHT","snow","clear","night","snow","ALPINE NIGHT / STARS","NIGHT ICE ORBIT / STARS");
            Set(17,"ALPINE DESCENT","snow","wind","dusk","snow","ALPINE DESCENT / WIND","ICE DESCENT / ION WIND",.55f);
            Set(18,"COASTAL HORIZON","coast","clear","day","mixed","COAST / BEACH HOUSES / CLEAR","COASTAL ORBIT / FLOATING ISLANDS",.3f);
            Set(19,"COASTAL WIND","coast","wind","day","mixed","COAST / PALMS / WIND","COASTAL ORBIT / ION WIND",.65f);
            Set(20,"MIDNIGHT COAST","coast","clear","night","mixed","NIGHT COAST / STARS & SEA","MIDNIGHT ORBIT / FLOATING ISLANDS",.3f);
            Set(21,"DAY AIRFIELD","airfield","clear","day","tarmac","AIRFIELD / DRAG RACE x6","ORBITAL RUNWAY / DRAG RACE x6");
            Set(22,"NIGHT AIRFIELD","airfield","clear","night","tarmac","NIGHT AIRFIELD / DRAG RACE x8","NIGHT RUNWAY / DRAG RACE x8");
            Get(18).Coastal=Get(19).Coastal=Get(20).Coastal=true;
            for(var i=3;i<=6;i++){Get(i).River=false;Get(i).Beach=false;}
            Override(1,"sky=294b68 horizon=91b6ce ground=8fa8ba hill=356b72 tree=79cde7");
            Override(2,"sky=416c99 horizon=b8d9e9 ground=809ca8 hill=7b9eae tree=337967");
            Override(3,"sky=07122d horizon=254776 ground=193e3d hill=294e65 tree=18654e");
            Override(4,"sky=4e9cc2 horizon=e7c78e ground=b7834c hill=ad6546 tree=566f40 sand=efd08b");
            Override(5,"sky=76576a horizon=f3ab70 ground=986344 hill=ae6748 tree=615b3e sand=f1bc77");
            Override(6,"sky=080f29 horizon=355078 ground=59443d hill=784f46 tree=39615b sand=a37850");
            Override(7,"sky=3c8fc5 horizon=c6e9ef ground=75945a hill=6b8467 tree=387653");
            Override(8,"sky=506783 horizon=a0b5c4 ground=566d60 hill=607779 tree=326251");
            Override(9,"sky=081730 horizon=30577e ground=283f50 hill=3c566d tree=235d65");
            Override(10,"sky=3478ab horizon=98cde3 ground=507061 hill=597f87 tree=296859");
            Override(11,"sky=6382a0 horizon=d8d5b6 ground=807656 hill=8b8a72 tree=467154");
            Override(12,"sky=54587e horizon=dc987f ground=6c6263 hill=726c83 tree=396e72");
            Override(13,"sky=07152f horizon=355986 ground=263e53 hill=3d5c79 tree=276e78");
            Override(14,"sky=4b92c0 horizon=b7e4f0 ground=a4becb hill=7f9da9 tree=437f8a");
            Override(15,"sky=526e93 horizon=a9c6dc ground=839eac hill=7390a2 tree=4e7e87");
            Override(16,"sky=07142d horizon=36598d ground=3f586e hill=52677e tree=326e83");
            Override(17,"sky=5e6086 horizon=e5ac9e ground=7a8791 hill=8593a3 tree=467d86");
            Override(18,"sky=2c83a6 horizon=86dded ground=b89f6b hill=667f72 tree=23865b water=20a9d4 sand=f0d295");
            Override(19,"sky=3d78a3 horizon=a8dbe2 ground=ae9662 hill=61756d tree=218263 water=2589b9 sand=e9c78b");
            Override(20,"sky=071630 horizon=24456f ground=4c595b hill=2a455a tree=206c65 water=194f86 sand=8e8a75");
            Override(21,"sky=3f94c8 horizon=cfeaf2 ground=6f8a5a hill=7d8c78 tree=4c7a52");
            Override(22,"sky=061026 horizon=1f3a63 ground=27343a hill=33424c tree=24464a");
            Get(21).River=Get(21).Beach=Get(22).River=Get(22).Beach=false;
        }
        public static string WeatherAt(int level,float distance)
        {
            var d=Get(level);
            if(d.Weather!="mixed"&&d.Weather!="storm")return d.Weather;
            var phase=Mathf.FloorToInt(distance/650f)%4;
            return phase==0?"wind":phase==1?"rain":phase==2?"snow":"sandstorm";
        }
        private static void Theme(TrackDefinition d,string text)
        {
            var p=text.Split('|'); d.Theme=p[0]; d.Weather=p[1]; d.Terrain=p[2]; d.Lighting=p[3];
            d.Sky=ArcadeArt.ColorFrom("#"+p[4]); d.Horizon=ArcadeArt.ColorFrom("#"+p[5]); d.Fog=d.Sky;
            d.Ground=ArcadeArt.ColorFrom("#"+p[6]);d.Hill=ArcadeArt.ColorFrom("#"+p[7]);d.Tree=ArcadeArt.ColorFrom("#"+p[8]);d.Water=ArcadeArt.ColorFrom("#"+p[9]);d.Sand=ArcadeArt.ColorFrom("#"+p[10]);d.Light=ArcadeArt.ColorFrom("#"+p[11]);d.River=p[12]=="1";d.Beach=p[13]=="1";
        }
        private static void Override(int id,string text)
        {
            var d=Levels[id-1];
            foreach(var value in text.Split(' '))
            {
                var p=value.Split('='); var v=p[1];
                switch(p[0]) {case "weather":d.Weather=v;break;case "lighting":d.Lighting=v;break;case "sky":d.Sky=ArcadeArt.ColorFrom("#"+v);break;case "horizon":d.Horizon=ArcadeArt.ColorFrom("#"+v);break;case "ground":d.Ground=ArcadeArt.ColorFrom("#"+v);break;case "hill":d.Hill=ArcadeArt.ColorFrom("#"+v);break;case "tree":d.Tree=ArcadeArt.ColorFrom("#"+v);break;case "water":d.Water=ArcadeArt.ColorFrom("#"+v);break;case "sand":d.Sand=ArcadeArt.ColorFrom("#"+v);break;}
            }
        }
        public static TrackDefinition Get(int id) => Levels[Mathf.Clamp(id,1,Levels.Length)-1];
        public static bool Open(int level)=>level>=10;
        // Target corner radius in metres. Early courses sweep; later ones tighten but stay drivable.
        public static float Radius(int level)=>level<=3?230:level<=8?170:level<=13?120:95-(level-14)*5;
        // Largest single corner in degrees. Late courses allow only a few 90 degree corners.
        public static float MaxTurn(int level)=>level<=4?55:level<=10?75:90;
        public static float Turn(TrackPoint a,TrackPoint b,TrackPoint c)
        {
            var d=Mathf.Atan2(c.Y-b.Y,c.X-b.X)-Mathf.Atan2(b.Y-a.Y,b.X-a.X);
            return Mathf.Repeat(d+Mathf.PI,Mathf.PI*2)-Mathf.PI;
        }
        public static TrackPoint[] Route(int level)
        {
            var raw=Get(level).Points;if(level==1||Progression.IsDrag(level))return raw;
            var p=(TrackPoint[])raw.Clone();var n=p.Length;
            float T(int i)=>Mathf.Abs(Turn(p[(i+n-1)%n],p[i],p[(i+1)%n]));
            void Relax(float limit,HashSet<int> keep)
            {
                // Ease the sharpest corner towards its neighbours until every corner is within the limit.
                for(var it=0;it<6000;it++)
                {
                    var worst=-1;var most=0f;
                    for(var i=0;i<n;i++)if(keep==null||!keep.Contains(i)){var t=T(i);if(t>most){most=t;worst=i;}}
                    if(worst<0||most<=limit+.0001f)return;
                    var mid=TrackPoint.Lerp(p[(worst+n-1)%n],p[(worst+1)%n],.5f);
                    p[worst]=TrackPoint.Lerp(p[worst],mid,.05f);
                }
            }
            Relax(MaxTurn(level)*Mathf.Deg2Rad,null);
            if(level>10)
            {
                var order=new List<int>();for(var i=0;i<n;i++)order.Add(i);
                order.Sort((x,y)=>T(y).CompareTo(T(x)));
                var keep=new HashSet<int>(order.GetRange(0,level<=15?2:3));
                Relax(75*Mathf.Deg2Rad,keep);Relax(90*Mathf.Deg2Rad,null);
            }
            return p;
        }
    }

    public sealed class TrackSampler
    {
        public readonly TrackPoint[] Points;
        public readonly float[] Lengths;
        public readonly bool Closed;
        public float Total => Lengths[Lengths.Length-1];
        public float Scale => TrackSchedule.Distance/Total;
        public TrackSampler(int level)
        {
            Closed=!TrackData.Open(level);
            var raw=TrackData.Route(level);var n=raw.Length;
            var perimeter=0f;for(var i=0;i<n;i++)perimeter+=(raw[(i+1)%n]-raw[i]).Length;
            var radius=TrackData.Radius(level)*perimeter/(level>=14?TrackSchedule.Distance:TrackSchedule.Distance*2);
            var start=TrackPoint.Lerp(raw[0],raw[1],.25f);
            var result=new List<TrackPoint>{start};
            for(var k=1;k<=(Closed?n:n-1);k++)
            {
                var i=k%n;var a=raw[(i+n-1)%n];var v=raw[i];var b=raw[(i+1)%n];
                if(!Closed&&i==n-1){result.Add(v);continue;}
                var la=(a-v).Length;var lb=(b-v).Length;
                var turn=TrackData.Turn(a,v,b);
                // Circular arcs, shortened only when the straights either side are too short.
                var d=Mathf.Min(radius*Mathf.Tan(Mathf.Abs(turn)*.5f),la*(i==1?.7f:.47f),lb*(i==0?.23f:.47f));
                if(Mathf.Abs(turn)<.0001f||d<.0001f){result.Add(v);continue;}
                var ua=(a-v)*(1/la);var entry=v+ua*d;
                var r=d/Mathf.Tan(Mathf.Abs(turn)*.5f);var s=Mathf.Sign(turn);
                var centre=entry+new TrackPoint(ua.Y*s,-ua.X*s)*r;
                var a0=Mathf.Atan2(entry.Y-centre.Y,entry.X-centre.X);
                var steps=Mathf.Max(2,Mathf.CeilToInt(Mathf.Abs(turn)*Mathf.Rad2Deg));
                for(var step=0;step<=steps;step++)
                {
                    var angle=a0+turn*step/steps;
                    result.Add(centre+new TrackPoint(Mathf.Cos(angle),Mathf.Sin(angle))*r);
                }
            }
            if(Closed)result.Add(start);
            Points=result.ToArray();Lengths=new float[Points.Length];
            for(var i=1;i<Points.Length;i++) Lengths[i]=Lengths[i-1]+(Points[i]-Points[i-1]).Length;
        }
        public TrackPoint Position(float distance)
        {
            if(!Closed&&distance<0)
            {
                var forward=Points[1]-Points[0];return Points[0]+forward*(distance/Scale/Mathf.Max(.0001f,forward.Length));
            }
            if(!Closed&&distance>TrackSchedule.Distance)
            {
                var last=Points.Length-1;var forward=Points[last]-Points[last-1];
                return Points[last]+forward*((distance-TrackSchedule.Distance)/Scale/Mathf.Max(.0001f,forward.Length));
            }
            var target=(Closed?((distance%TrackSchedule.Distance+TrackSchedule.Distance)%TrackSchedule.Distance):Mathf.Clamp(distance,0,TrackSchedule.Distance))/TrackSchedule.Distance*Total;
            var low=1;var high=Lengths.Length-1;
            while(low<high) {var mid=(low+high)/2;if(Lengths[mid]<target)low=mid+1;else high=mid;}
            var t=(target-Lengths[low-1])/Mathf.Max(.0001f,Lengths[low]-Lengths[low-1]);
            return TrackPoint.Lerp(Points[low-1],Points[low],t);
        }
        public TrackPoint Tangent(float distance)
        {
            var d=Position(distance+4)-Position(distance-4);var length=d.Length;
            return length>0?d*(1/length):new TrackPoint(1,0);
        }
        public Vector3 Frame(float distance,float reference)
        {
            var point=Position(reference);var target=Position(distance);var tangent=Tangent(reference);var targetTangent=Tangent(distance);
            var right=new TrackPoint(-tangent.Y,tangent.X);var d=target-point;
            var x=(d.X*right.X+d.Y*right.Y)*Scale;var forward=(d.X*tangent.X+d.Y*tangent.Y)*Scale;
            if(Closed&&distance-reference>TrackSchedule.Distance*.5f)forward+=TrackSchedule.Distance;
            else if(Closed&&reference-distance>TrackSchedule.Distance*.5f)forward-=TrackSchedule.Distance;
            var tx=targetTangent.X*right.X+targetTangent.Y*right.Y;var tf=targetTangent.X*tangent.X+targetTangent.Y*tangent.Y;
            return new Vector3(x,forward,-Mathf.Atan2(tx,tf));
        }
        public static Vector3 RoadPoint(Vector3 frame,float lateral,float referenceOffset,float height)
        {
            return new Vector3(frame.x+lateral*Mathf.Cos(frame.z)-referenceOffset,height,
                8+frame.y+lateral*Mathf.Sin(frame.z));
        }
        public float Center(float distance,float bend) => (Position(distance).X-Points[0].X)*2.2f*(.8f+bend*.2f);
        public float Curvature(float distance)
        {
            var a=Tangent(distance-6);var b=Tangent(distance+6);
            return Mathf.Atan2(a.X*b.Y-a.Y*b.X,a.X*b.X+a.Y*b.Y)/12f;
        }
        // Average turn rate across a whole corner, so short hairpins load the car for as long as they feel.
        public float Sweep(float distance,float half=20)
        {
            var a=Tangent(distance-half);var b=Tangent(distance+half);
            return Mathf.Atan2(a.X*b.Y-a.Y*b.X,a.X*b.X+a.Y*b.Y)/(half*2);
        }
    }
}
