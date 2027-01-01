using UnityEngine;

namespace TurboVerse
{
    public enum QualityPreset { Medium,High,Ultra }

    public sealed class ArcadeMenuState
    {
        public const int HomeCount=3,ControlCount=13,MusicVolumeOption=9,IntroVolumeOption=10,EffectsVolumeOption=11,CombatOption=12,BackOption=ControlCount,IdleSeconds=30,LevelColumns=8;
        public const int ChaseCamera=0,CockpitCamera=1,OverheadCamera=2,CloseCamera=3,FrontCamera=4;
        /// <summary>Selection order, furthest from the driver to closest to the road ahead.</summary>
        public static readonly int[] CameraOrder={OverheadCamera,ChaseCamera,CloseCamera,CockpitCamera,FrontCamera};
        public int Home=2,Option,Preview,Level=1,Page,Camera,DemoCamera,LastDemo,LastCamera=-1;
        public float Idle;
        public bool Immersive,LeftHand,Comfort=true,Haptics=true,Kph,Combat=true;
        public float MusicVolume=.45f,IntroVolume=.45f,EffectsVolume=.7f;
        public string Status=string.Empty;
        public QualityPreset Quality=QualityPreset.High;
        public int Move(int value,int direction,int count)=> (value+direction+count)%count;
        public int MoveOption(int value,int direction)=>Move(value,direction,BackOption+1);
        public int LevelPage(int level)=>0;
        /// <summary>The unlocked value is the 1-based campaign stage (see <see cref="Progression"/>), not a level id.</summary>
        public bool CanPlay(int level,int unlocked,bool all)=>all||Progression.Slot(level)+1<=unlocked;
        public static int MoveLevel(int level,int horizontal,int vertical)
        {
            var last=Progression.Count-1;
            var index=Progression.Slot(level);
            var row=index/LevelColumns;var col=index%LevelColumns;
            if(vertical!=0)row=Mathf.Clamp(row+vertical,0,last/LevelColumns);
            else col=Mathf.Clamp(col+horizontal,0,LevelColumns-1);
            return Progression.At(Mathf.Min(row*LevelColumns+col,last));
        }
        public static int MovePreview(int selection,int horizontal,int vertical,bool canPlay)
        {
            if(!canPlay&&selection==0)selection=1;
            if(vertical<0&&selection<2)return selection+2;
            if(vertical>0&&selection>=2)return !canPlay&&selection==2?1:selection-2;
            if(horizontal<0&&(selection==3||selection==1&&canPlay))return selection-1;
            if(horizontal>0&&(selection==0||selection==2))return selection+1;
            return selection;
        }
        private bool unlockHeld;
        private int pendingCourseButton;
        private float courseButtonDeadline;
        public (bool Select,bool Back,bool Unlock) CourseButtons(bool enabled,bool a,bool b,bool select,bool back,float now,bool chord)
        {
            if(!a&&!b)unlockHeld=false;
            if(unlockHeld)return (false,false,false);
            if(!enabled)
            {
                pendingCourseButton=0;
                return (select,back,false);
            }
            if(chord)
            {
                unlockHeld=true;
                pendingCourseButton=0;
                ResetIdle();
                return (false,false,true);
            }
            // Give the second button a short window so the first cannot change screens.
            if(a&&select||b&&back)
            {
                pendingCourseButton=a&&select?1:2;
                courseButtonDeadline=now+.14f;
                return (false,false,false);
            }
            if(pendingCourseButton!=0&&now>=courseButtonDeadline)
            {
                select|=pendingCourseButton==1;back|=pendingCourseButton==2;
                pendingCourseButton=0;
            }
            return (select,back,false);
        }
        public int IdleRemaining=>Mathf.Max(0,Mathf.CeilToInt(IdleSeconds-Idle));
        public void ResetIdle()=>Idle=0;
        public bool Tick(float dt,bool home,bool running,bool activity)
        {
            if(activity||!home||running){Idle=0;return false;}
            Idle+=Mathf.Max(0,dt);
            return Idle>=IdleSeconds;
        }
        public int NextDemo(int random)
        {
            var choice=Mathf.Clamp(random,0,19);
            return choice+1==LastDemo?choice==19?1:choice+2:choice+1;
        }
        public int NextCamera(int random)
        {
            var count=CameraCount(Quality);
            var choice=Mathf.Clamp(random,0,count-1);
            var mode=CameraOrder[choice+CameraOrder.Length-count];
            if(mode==LastCamera)mode=CycleCamera(mode);
            if(Quality==QualityPreset.Medium&&mode==OverheadCamera)mode=ChaseCamera;
            return mode;
        }
        public static int CameraCount(QualityPreset quality)=>CameraOrder.Length-(quality==QualityPreset.Medium?1:0);
        public static int CycleCamera(int current)=>CameraOrder[(System.Array.IndexOf(CameraOrder,current)+1)%CameraOrder.Length];
        public static string CameraName(int mode)=>mode==OverheadCamera?"OVERHEAD":mode==ChaseCamera?"CHASE":mode==CloseCamera?"CLOSE":mode==FrontCamera?"FRONT":"IN-CAR";
        public static int MigrateCamera(int mode,bool immersive)=>!immersive&&mode==CockpitCamera?CloseCamera:mode;
        public void SaveCamera(int mode)=>Camera=mode;
        public void BeginDemo(int level,int camera){LastDemo=level;LastCamera=camera;DemoCamera=camera;Idle=0;}
        public static string QualityLabel(QualityPreset preset)=>preset==QualityPreset.Ultra?"ULTRA":preset==QualityPreset.High?"HIGH":"MEDIUM";
        public static string QualityHint(QualityPreset preset)=>preset==QualityPreset.Ultra?"QUEST 3  /  120 HZ":preset==QualityPreset.High?"QUEST 3  /  90 HZ":"QUEST 2  /  72 HZ";
        public static bool QualityAvailable(QualityPreset preset,QuestTier tier)=>preset==QualityPreset.Medium||preset==QualityPreset.Ultra?tier==QuestTier.Quest3||preset==QualityPreset.Medium:tier!=QuestTier.Quest2;
        public static QualityPreset DefaultQuality(QuestTier tier)=>tier==QuestTier.Quest2?QualityPreset.Medium:QualityPreset.High;
        public static int DefaultCamera(bool immersive,QualityPreset quality)=>immersive||quality!=QualityPreset.Medium?OverheadCamera:ChaseCamera;
        public static QualityPreset ChangeQuality(QualityPreset current,int direction,QuestTier tier)
        {
            var value=(int)current;
            for(var i=0;i<3;i++)
            {
                value=(value+(direction<0?2:1))%3;
                if(QualityAvailable((QualityPreset)value,tier))return (QualityPreset)value;
            }
            return current;
        }
        public static string Course(int level)
        {
            var d=TrackData.Get(level);
            if(Progression.IsDrag(level))
                return "DRAG RACE "+(level==Progression.DragOne?1:2)+"/2  /  "+d.Name+"  /  AVERAGE x"+Progression.DragTarget(level)+" TO WIN";
            return "LEVEL "+level+"/"+TrackData.CircuitCount+"  /  "+d.Name+"  /  "+d.Theme;
        }
    }
}
