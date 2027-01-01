using UnityEngine;
using UnityEngine.UI;

namespace TurboVerse
{
    public sealed class ArcadeHud : MonoBehaviour
    {
        private Canvas canvas;
        private RectTransform root;
        private Text score, levelTime, speed, damage, fire, notice, menuTitle, menuDetail, menuAction, menuHint;
        private Image scorePanel, speedRing, damageRing, fireRing, speedFill, damageFill, fireFill;
        private RectTransform menu, race;
        private Font font;
        private Color accent;
        private Text options,diagnostics,status,statusDetail;
        public bool Cockpit;
        public bool Immersive,Comfort=true,Kph;
        private Image vignette;
        private RectTransform dashboard;private Text dashboardText;
        private readonly Image[] upgrades=new Image[4];
        private readonly Sprite[,] upgradeArt=new Sprite[4,2];
        private WorldKind shown=WorldKind.Real;
        private OpenRoadInstruments instruments;
        private ArcadeWorld world;
        private ArcadeMenuUI front;
        private ArcadeCelebration celebration;
        private ArcadeNotifications notifications;
        private Button pauseResume,pauseExit,pauseMini,pauseSettings;
        private const float NoticeTime=2.6f;
        /// <summary>The floating race HUD; the dashboard screens are part of the car and stay lit.</summary>
        public bool HudVisible=true;
        private Image toast;
        private Text toastText;
        private float toastUntil;
        private RectTransform loading;
        private Text loadingTitle,loadingDetail,loadingPercent;
        private Image loadingFill;
        private readonly System.Collections.Generic.Dictionary<string,Sprite> notificationArt=new System.Collections.Generic.Dictionary<string,Sprite>();

        public static bool SimulateXr;
        public static bool Xr=>UnityEngine.XR.XRSettings.enabled||SimulateXr;
        // In VR the camera looks level, so menus centre on eye level and fill most of the view;
        // the desktop camera is pitched down 10 degrees and keeps the original framing.
        public static float MenuY=>Xr?-.35f/.0018f:-400;
        public static float MenuScale=>Xr?2.1f:2;

        public void Build(Camera view, Transform rig)
        {
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go=new GameObject("Arcade HUD",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            go.transform.SetParent(rig,false);
            canvas=go.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace; canvas.worldCamera=view; canvas.sortingOrder=100;
            var scaler=go.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1280,720);
            root=go.GetComponent<RectTransform>(); root.sizeDelta=new Vector2(1280,720); root.localScale=Vector3.one*0.0018f; root.localPosition=HudAnchor;
            var fade=ArcadeArt.Sprite("Comfort vignette",128,(x,y)=>{
                var d=Vector2.Distance(new Vector2(x,y),new Vector2(63.5f,63.5f))/63.5f;
                var t=Mathf.Clamp01((d-.22f)/.3f);
                return new Color(0,0,0,t*t*(3-2*t));
            });
            // Head-locked and larger than the field of view so its edges are never visible.
            var shade=new GameObject("Comfort vignette",typeof(Canvas));
            shade.transform.SetParent(view.transform,false);
            var shadeCanvas=shade.GetComponent<Canvas>();shadeCanvas.renderMode=RenderMode.WorldSpace;shadeCanvas.sortingOrder=90;
            var shadeRect=shade.GetComponent<RectTransform>();shadeRect.sizeDelta=new Vector2(1000,1000);shadeRect.localScale=Vector3.one*.0017f;shadeRect.localPosition=new Vector3(0,0,.3f);
            vignette=Graphic("Comfort edge",shadeRect,Vector2.zero,new Vector2(1000,1000),fade,Color.black);
            vignette.raycastTarget=false;vignette.color=new Color(0,0,0,0);
            race=Panel("Race",root,Vector2.zero,new Vector2(1280,720));
            scorePanel=Graphic("Score backing",race,new Vector2(0,295),new Vector2(290,112),Badge(),ArcadeArt.ColorFrom("#102C58"));
            Graphic("Score rim",scorePanel.rectTransform,Vector2.zero,new Vector2(290,112),Badge(true),ArcadeArt.Cyan);
            score=Label("Score",scorePanel.rectTransform,new Vector2(0,10),new Vector2(270,75),"000000",56,ArcadeArt.White);
            score.fontStyle=FontStyle.BoldAndItalic;
            levelTime=Label("Level and time",scorePanel.rectTransform,new Vector2(0,-39),new Vector2(270,35),"LEVEL 1  3:00",19,ArcadeArt.Gold);
            damageRing=Graphic("Damage frame",race,new Vector2(-510,280),new Vector2(130,130),Ring(),ArcadeArt.Gold);
            damageFill=Graphic("Damage fill",damageRing.rectTransform,Vector2.zero,new Vector2(130,130),Ring(),ArcadeArt.ColorFrom("#66FFAA"));
            damageFill.type=Image.Type.Filled; damageFill.fillMethod=Image.FillMethod.Radial360; damageFill.fillOrigin=(int)Image.Origin360.Top; damageFill.fillClockwise=true;
            damage=Label("Damage",damageRing.rectTransform,new Vector2(0,8),new Vector2(110,55),"0%",30,ArcadeArt.White);
            Label("Damage label",damageRing.rectTransform,new Vector2(0,-24),new Vector2(110,28),"DAMAGE",13,ArcadeArt.Gold);
            speedRing=Graphic("Speed frame",race,new Vector2(-355,280),new Vector2(135,135),Ring(),ArcadeArt.ColorFrom("#416B9F"));
            speedFill=Graphic("Speed fill",speedRing.rectTransform,Vector2.zero,new Vector2(135,135),Ring(),ArcadeArt.Cyan);
            speedFill.type=Image.Type.Filled; speedFill.fillMethod=Image.FillMethod.Radial360; speedFill.fillOrigin=(int)Image.Origin360.Top;
            speed=Label("Speed",speedRing.rectTransform,new Vector2(0,8),new Vector2(115,62),"128",37,ArcadeArt.White);
            Label("Speed label",speedRing.rectTransform,new Vector2(0,-26),new Vector2(110,28),"SPEED",13,ArcadeArt.Cyan);
            fireRing=Graphic("Fire frame",race,new Vector2(480,280),new Vector2(120,120),Ring(),ArcadeArt.Magenta);
            fireFill=Graphic("Fire fill",fireRing.rectTransform,Vector2.zero,new Vector2(120,120),Ring(),ArcadeArt.Gold);
            fireFill.type=Image.Type.Filled; fireFill.fillMethod=Image.FillMethod.Radial360; fireFill.fillOrigin=(int)Image.Origin360.Top;
            fire=Label("Fire",fireRing.rectTransform,new Vector2(0,8),new Vector2(110,55),"x2",30,ArcadeArt.White);
            Label("Fire label",fireRing.rectTransform,new Vector2(0,-24),new Vector2(110,28),"FIRE",13,ArcadeArt.Gold);
            notice=Label("Notice",race,new Vector2(0,165),new Vector2(750,48),"",28,ArcadeArt.Gold);
            for(var i=0;i<upgrades.Length;i++)
            {
                var name=new[]{"Health","Shield","Fire","Turbo"}[i];
                for(var w=0;w<2;w++)
                {
                    var texture=Resources.Load<Texture2D>("Icons/"+name+(w==0?"_Real":"_SciFi"));
                    upgradeArt[i,w]=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f));
                }
                upgrades[i]=Graphic("Upgrade "+i,race,new Vector2(-115+i*76,205),new Vector2(65,65),upgradeArt[i,0],ArcadeArt.White);
            }
            status=Label("Mini status",race,new Vector2(0,215),new Vector2(750,40),"",30,ArcadeArt.Cyan);status.fontStyle=FontStyle.Bold;statusDetail=Label("Mini detail",race,new Vector2(0,185),new Vector2(750,30),"",18,ArcadeArt.White);
            menu=Panel("Menu",root,Vector2.zero,new Vector2(800,430));
            Graphic("Menu backing",menu,Vector2.zero,new Vector2(800,430),Badge(),ArcadeArt.ColorFrom("#091730"));
            menuTitle=Label("Title",menu,new Vector2(0,115),new Vector2(740,85),"TURBOVERSE VR",54,ArcadeArt.Cyan);
            menuDetail=Label("Detail",menu,new Vector2(0,25),new Vector2(740,65),"BOLD ARCADE / QUEST 3",26,ArcadeArt.White);
            menuAction=Label("Action",menu,new Vector2(0,-65),new Vector2(740,60),"RACE  /  LEVEL 1",32,ArcadeArt.Gold);
            menuHint=Label("Hint",menu,new Vector2(0,-140),new Vector2(740,55),"A / ENTER  RACE    •    B / Y  WORLD    •    STICK / ARROWS  LEVEL",18,ArcadeArt.Cyan);
            options=Label("Options",menu,new Vector2(0,-105),new Vector2(740,110),"",22,ArcadeArt.White);
            pauseResume=PauseAction("Resume race",menu,new Vector2(-145,-65),"RESUME");
            pauseExit=PauseAction("Exit race",menu,new Vector2(145,-65),"EXIT TO HOME");
            pauseSettings=PauseAction("Pause settings",menu,new Vector2(-145,-130),"SETTINGS");
            pauseMini=PauseAction("Exit mini game",menu,new Vector2(145,-130),"EXIT MINI GAME");
            diagnostics=Label("Diagnostics",race,new Vector2(0,-300),new Vector2(1000,75),"",18,ArcadeArt.White);diagnostics.gameObject.SetActive(false);
            dashboard=Panel("Cockpit instruments",root,new Vector2(0,-260),new Vector2(520,95));
            Graphic("Dashboard backing",dashboard,Vector2.zero,new Vector2(520,95),Badge(),ArcadeArt.ColorFrom("#121B29"));
            dashboardText=Label("Dashboard text",dashboard,Vector2.zero,new Vector2(490,75),"",29,ArcadeArt.White);
            dashboard.gameObject.SetActive(false);
            toast=Graphic("HUD message",root,Vector2.zero,new Vector2(480,64),DashboardArt.Glass(480,64,26,26,DashboardArt.Layer.Fill),ArcadeArt.White);
            toast.raycastTarget=false;
            toastText=Label("HUD message text",toast.rectTransform,Vector2.zero,new Vector2(460,50),"",26,ArcadeArt.White);
            toast.gameObject.SetActive(false);
            world=rig.GetComponentInParent<ArcadeWorld>();
            instruments=new OpenRoadInstruments(root,rig,font,world?world.Car:null);
            front=new ArcadeMenuUI(root,font);
            if(world)world.HeadsetAligned+=front.Recenter;
            celebration=new ArcadeCelebration(root);
            notifications=new ArcadeNotifications(root,font);
            loading=Panel("Level loading",root,new Vector2(0,MenuY),new Vector2(1280,720));
            loading.localScale=Vector3.one*(Xr?MenuScale:1.4f);
            var blocker=Graphic("Loading blocker",loading,Vector2.zero,new Vector2(1280,720),null,Color.clear);blocker.raycastTarget=true;
            Graphic("Loading backing",loading,Vector2.zero,new Vector2(760,190),Badge(),ArcadeArt.ColorFrom("#09182C"));
            loadingTitle=Label("Loading title",loading,new Vector2(0,45),new Vector2(700,55),"LOADING LEVEL",34,ArcadeArt.White);
            loadingDetail=Label("Loading detail",loading,new Vector2(0,5),new Vector2(700,32),"PREPARING LEVEL",21,ArcadeArt.Cyan);
            var bar=ArcadeArt.Sprite("Loading bar",32,(x,y)=>Color.white);
            var track=Graphic("Loading track",loading,new Vector2(0,-35),new Vector2(620,18),bar,ArcadeArt.ColorFrom("#173A60"));
            loadingFill=Graphic("Loading fill",track.rectTransform,Vector2.zero,new Vector2(620,18),bar,ArcadeArt.Cyan);
            loadingFill.type=Image.Type.Filled;loadingFill.fillMethod=Image.FillMethod.Horizontal;loadingFill.fillAmount=0;
            loadingPercent=Label("Loading percent",loading,new Vector2(0,-68),new Vector2(200,30),"0%",20,ArcadeArt.Gold);
            loading.gameObject.SetActive(false);
            SetWorld(WorldKind.Real);
        }

        public void BindMenu(System.Action<int> home,System.Action<int> level,System.Action<int> option)=>front.Bind(home,level,option);
        public void BindVolumes(System.Action<int,int> action)=>front.BindVolumes(action);
        public void BindLevelsBack(System.Action back)=>front.BindLevelsBack(back);
        public void BindOptionsBack(System.Action action)=>front.BindOptionsBack(action);
        public void Home(ArcadeMenuState state,int level,int unlocked,bool all,bool muted){front.ShowHome(state,level,unlocked,all,Time.unscaledTime,muted);menu.gameObject.SetActive(false);}
        public void Levels(int selected,int unlocked,bool all){front.ShowLevels(selected,unlocked,all);menu.gameObject.SetActive(false);}
        public void Options(ArcadeMenuState state,QuestTier tier,RaceSimulation race){front.ShowOptions(state,tier,race);menu.gameObject.SetActive(false);}
        public void HideFront(){front.Hide();}
        public void Loading(bool active,int level,float progress,string detail)
        {
            if(active){front.Hide();menu.gameObject.SetActive(false);}
            loading.gameObject.SetActive(active);
            if(!active)return;
            loading.anchoredPosition=new Vector2(0,MenuY);
            loading.localScale=Vector3.one*(Xr?MenuScale:1.4f);
            loadingTitle.text="LOADING LEVEL "+level;
            loadingDetail.text=detail;
            loadingFill.fillAmount=Mathf.Clamp01(progress);
            loadingPercent.text=Mathf.RoundToInt(loadingFill.fillAmount*100)+"%";
        }
        public void RestoreMenu(){menu.gameObject.SetActive(true);}
        public void BindMusic(System.Action action)=>front.BindMusic(action);
        public void BindPreview(System.Action play,System.Action demo,System.Action levels,System.Action close)=>front.BindPreview(play,demo,levels,close);
        public void PreviewLevel(int level,int selection=0,bool canPlay=true,bool all=false){front.ShowPreview(level,selection,canPlay,all);menu.gameObject.SetActive(false);}
        public void PauseSelection(int selection)
        {
            ArcadeMenuUI.Mark(pauseResume.GetComponent<Image>(),selection==0);
            ArcadeMenuUI.Mark(pauseExit.GetComponent<Image>(),selection==1);
            ArcadeMenuUI.Mark(pauseSettings.GetComponent<Image>(),selection==2);
            ArcadeMenuUI.Mark(pauseMini.GetComponent<Image>(),selection==3);
        }
        public void Result(RaceSimulation race,ResultFlow flow,Leaderboard board,char[] initials,int cursor,bool submitted){front.ShowResult(race,flow,board,initials,cursor,submitted);menu.gameObject.SetActive(false);}
        public void BindResult(System.Action next,System.Action home,System.Action settings,System.Action leaderboard,System.Action allow,System.Action deny,System.Action close,System.Action save)=>front.BindResult(next,home,settings,leaderboard,allow,deny,close,save);
        public void Celebrate(bool final,QualityPreset quality)=>celebration.Start(final?1:0,quality);
        public void Explosion()=>celebration.Start(2,QualityPreset.High);
        public void CelebrationTick(float dt)=>celebration.Tick(dt);
        public void BindPause(System.Action resume,System.Action exit,System.Action settings,System.Action mini)
        {pauseResume.onClick.AddListener(()=>resume());pauseExit.onClick.AddListener(()=>exit());pauseSettings.onClick.AddListener(()=>settings());pauseMini.onClick.AddListener(()=>mini());}
        public void BindPause(System.Action resume,System.Action exit,System.Action mini)=>BindPause(resume,exit,()=>{},mini);
        public void Notify(RaceSimulation race,GameEvent e)
        {
            if(race.InMiniGame)return;
            var key=e.ToString();
            switch(e)
            {
                case GameEvent.Pickup:var pickup=race.LastPickup??"FIRE";notifications.Push(key+pickup,pickup.ToUpperInvariant(),"UPGRADE COLLECTED","pickup",PickupArt(pickup,race.World));break;
                case GameEvent.RoadBonus:notifications.Push(key,"B BONUS","+150 POINTS","bonus");break;
                case GameEvent.Cyclone:notifications.Push(key,"CYCLONE","STEER CLEAR / 1.1s SPIN","cyclone");break;
                case GameEvent.World:notifications.Push(key,ArcadeArt.WorldName(race.World),"WORLD CHANGED","world");break;
                case GameEvent.Obstacle:case GameEvent.Collision:notifications.Push("collision","COLLISION","CHECK DAMAGE","warning");break;
                case GameEvent.BreakerStart:case GameEvent.SpaceStart:notifications.Push(key,e==GameEvent.BreakerStart?race.Entry.Name:"SPACE BATTLE","BONUS ENTERED","mini");break;
                case GameEvent.MazeBoost:notifications.Push(key,"BOOST","x8","pickup",PickupArt("turbo",race.World));break;
                case GameEvent.MazeWall:if(race.Maze.WallHits<MazeRun.MaxWallHits)notifications.Push(key,"WALL HIT",race.Maze.WallHits+"/"+MazeRun.MaxWallHits,"warning");break;
                case GameEvent.MazeLoop:notifications.Push(key,"BONUS OVER","LOOPED TO START","warning");break;
                case GameEvent.MazeCrash:notifications.Push(key,"BONUS OVER",race.Maze.Reason==MazeEnd.DeadEnd?"DEAD END":race.Maze.Reason==MazeEnd.Walls?"5 WALL HITS":"TIME UP","warning");break;
                case GameEvent.MazeFinish:notifications.Push(key,"ISLAND MAZE CLEAR","+"+race.Maze.Score,"mini");break;
                case GameEvent.BreakerReward:notifications.Push(key,race.Entry!=null&&race.Entry.Maze?"ISLAND MAZE CLEAR":"TUNNEL BREAKER CLEAR",race.BreakerReward.ToUpperInvariant(),"mini");break;
                case GameEvent.SpaceRepair:notifications.Push(key,"SPACE BATTLE CLEAR",RaceSimulation.BonusRepair+"% REPAIR","mini");break;
            }
        }
        private Sprite PickupArt(string kind,WorldKind world)
        {
            var name=kind=="speed"?"Speed":kind=="fire"?"Fire":kind=="ammo"?"Bullet":kind=="shield"?"Shield":kind=="health"?"Health":kind=="turbo"?"Turbo":null;
            if(name==null)return null;
            var path="Icons/"+name+(world==WorldKind.Terra?"_Real":"_SciFi");
            if(notificationArt.TryGetValue(path,out var sprite))return sprite;
            var texture=Resources.Load<Texture2D>(path);if(texture==null)return null;
            sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f));notificationArt.Add(path,sprite);return sprite;
        }
        private void Hazards(RaceSimulation race)
        {
            if(race.Threat.HasValue){notifications.Hazard("traffic","RIVAL ATTACK","STEER CLEAR","warning");return;}
            if(race.UpcomingCyclone.HasValue){notifications.Hazard("cyclone","CYCLONE AHEAD","STEER CLEAR","cyclone");return;}
            if(race.SnowActive){notifications.Hazard("snow","SNOW","LOW GRIP / WATCH THE EDGE","snow");return;}
            foreach(var junction in race.Schedule.Junctions)if(junction.At-race.Distance>0&&junction.At-race.Distance<65){notifications.Hazard("junction",ArcadeArt.WorldName(junction.Branch)+" AHEAD",junction.Side<0?"LEFT LANE":"RIGHT LANE","world");return;}
            notifications.Hazard(null,null,null,null);
        }
        private Button PauseAction(string name,RectTransform parent,Vector2 position,string title)
        {
            var image=Graphic(name,parent,position,new Vector2(250,48),Badge(),ArcadeArt.ColorFrom("#173A60"));image.raycastTarget=true;
            Label(name+" label",image.rectTransform,Vector2.zero,new Vector2(235,35),title,26,ArcadeArt.White);
            var button=image.gameObject.AddComponent<Button>();button.gameObject.SetActive(false);return button;
        }

        public void ShowMenu(bool running,bool home,bool levels,bool preview,bool settings,bool leaderboard,bool result,int selected,int page,int index,bool all,int unlocked,bool immersive,bool debug,bool left,QuestTier tier,string refresh,string foveation)
        {
            options.gameObject.SetActive(!running);diagnostics.gameObject.SetActive(debug);Layout(false);
            if(home){menu.gameObject.SetActive(false);return;}
            if(levels){menu.gameObject.SetActive(false);return;}
            if(preview){menu.gameObject.SetActive(false);return;}
            if(settings){menu.gameObject.SetActive(false);return;}
            if(leaderboard){menuTitle.text="LEADERBOARD";menuDetail.text="LOCAL ONLY / EXPLICIT CONSENT REQUIRED";menuAction.text="NO SCORES YET";options.text="3 INITIALS  •  TOP 10  •  NO ACCOUNTS";menuHint.text="ESC: BACK";}
            if(result){menu.gameObject.SetActive(false);return;}
        }

        public void SetMenuText(string title,string detail,string action,string body,string hint){Layout(true);menuTitle.text=title;menuDetail.text=detail;menuAction.text=action;options.text=body;menuHint.text=hint;}
        private void Layout(bool detailed)
        {
            Place(menuTitle,detailed?160:115,85,detailed?44:54);Place(menuDetail,detailed?112:25,40,detailed?20:26);Place(menuAction,detailed?72:-65,45,detailed?26:32);
            Place(options,detailed?-55:-105,detailed?200:110,detailed?19:22);Place(menuHint,detailed?-185:-140,45,18);
        }
        private static void Place(Text label,float y,float height,int size){label.rectTransform.anchoredPosition=new Vector2(0,y);label.rectTransform.sizeDelta=new Vector2(740,height);label.fontSize=size;}

        public void SetWorld(WorldKind world)
        {
            shown=world;
            for(var i=0;i<upgrades.Length;i++)if(upgrades[i]!=null)upgrades[i].sprite=upgradeArt[i,(int)world];
            accent=ArcadeArt.WorldColor(world);
            scorePanel.color=world==WorldKind.SciFi?ArcadeArt.ColorFrom("#11213D"):ArcadeArt.ColorFrom("#202933");
            speedRing.color=world==WorldKind.SciFi?ArcadeArt.Cyan:ArcadeArt.ColorFrom("#CFD8DF");
            speedFill.color=world==WorldKind.SciFi?ArcadeArt.Cyan:ArcadeArt.White; fireRing.color=world==WorldKind.SciFi?ArcadeArt.Cyan:ArcadeArt.ColorFrom("#CFD8DF");
            score.color=ArcadeArt.White; levelTime.color=ArcadeArt.Gold;
        }

        public static (string title,string detail) MiniStatus(RaceSimulation race)
        {
            var b=race.Breaker;var s=race.SpaceGame;
            if(race.Phase==RacePhase.EntryLane||race.EntryAhead)
            {
                var lane=race.Entry;
                if(!race.EntryBoost)return (lane.Name,lane.Direction+(lane.Space?" SLIP ROAD":" LANE"));
                if(lane.Space)return race.EntryDistance>=lane.BendAt?("LAUNCH","70% LIFT"):("BOOST!","SPACE BATTLE SLIP ROAD");
                return race.EntryDistance>=lane.Gate-24?("HYPERSPEED","ENTER THE GATE"):("BOOST!","SHARP "+lane.Direction);
            }
            if(race.Phase==RacePhase.TunnelBreaker)
                return ("TUNNEL BREAKER",b.Phase==BreakerPhase.Won?"CLEAR! • +"+b.Score+(b.Perfect?" • PERFECT":""):b.Phase==BreakerPhase.Lost?"BONUS ENDED"+(b.Reason!=BreakerEnd.Hits&&b.Reason!=BreakerEnd.None?" • "+b.Reason.ToString().ToUpperInvariant():""):"STEER TO COLLECT"+(b.Score>0?" • +"+b.Score:"")+" • "+Mathf.CeilToInt(b.Remaining)+"s");
            if(race.Phase==RacePhase.Maze)return MazeStatus(race.Maze);
            if(race.Phase==RacePhase.TunnelBreakerTravel&&race.Entry!=null&&race.Entry.Maze)
                return race.BreakerReturning?("RETURNING TO THE ROAD",race.BreakerWon?"MAZE CLEAR • +"+race.Maze.Score:"BONUS ENDED • RETURNING"):("HYPERSPEED","ISLAND MAZE");
            if(race.Phase==RacePhase.TunnelBreakerTravel)
                return race.BreakerReturning?("RETURNING TO THE TUNNEL",race.BreakerWon?"BONUS CLEAR"+(b.Perfect?" • +"+TunnelBreaker.PerfectScore+" PERFECT":"")+" • HYPERSPEED RETURN":"BONUS ENDED • RETURNING"):("HYPERSPEED","TUNNEL BREAKER");
            if(s.Active)
            {
                if(s.Phase==SpacePhase.Launch)return ("HYPERSPACE","SPACE BATTLE");
                var title=s.Phase==SpacePhase.Flight?"SPACE FLIGHT":s.Phase==SpacePhase.Return?(s.Collision?"SPACE HIT":"RETURNING"):"SPACE BATTLE";
                var detail=s.BonusTime>0?"+"+s.Bonus+" BONUS":s.Phase==SpacePhase.Flight?"COLLECT FIRE • MAXIMUM POWER":s.ArmoredWarning?"ARMORED • FIRE ×8 REQUIRED":s.CanShoot&&s.Phase==SpacePhase.Battle?"DODGE ENEMY FIRE":"LEFT / RIGHT / FIRE";
                return (title,detail);
            }
            return ("","");
        }

        public static (string title,string detail) MazeStatus(MazeRun m)
        {
            var seconds=Mathf.CeilToInt(m.Remaining)+"s";
            if(m.Phase==MazePhase.Won)return ("FINISH!","+"+m.Score+" • "+Mathf.FloorToInt(m.Remaining)+"s UNDER");
            if(m.Phase==MazePhase.Lost)return ("ISLAND MAZE",m.Reason==MazeEnd.DeadEnd?"DEAD END • BONUS OVER":m.Reason==MazeEnd.Loop?"LOOPED TO START • BONUS OVER":m.Reason==MazeEnd.Time?"TIME UP • BONUS OVER":m.Reason==MazeEnd.Walls?"5 WALL HITS • BONUS OVER":"BONUS ENDED");
            var hits=m.WallHits>0?" • WALL HITS "+m.WallHits+"/"+MazeRun.MaxWallHits:"";
            if(m.BoostTime>0)return ("BOOST!","x8 • "+seconds+hits);
            return ("ISLAND MAZE",(m.Choice<0?"TAKING LEFT":"TAKING RIGHT")+" • "+seconds+hits);
        }

        private static Vector3 HudAnchor=>new Vector3(0,.35f,Xr?4:3.5f);
        // Keep the road framing (10 degree pitch, 62 degree FOV) relative to steeper camera views.
        private void FollowViewTilt(bool follow)
        {
            var view=canvas.worldCamera;
            var tilt=!Xr&&follow&&view?Mathf.Max(0,Mathf.DeltaAngle(0,view.transform.localEulerAngles.x)-10):0;
            if(tilt<=0){root.localPosition=HudAnchor;root.localRotation=Quaternion.identity;root.localScale=Vector3.one*.0018f;return;}
            // Pushing the HUD deeper along the view axis restores the road screen layout under a narrower FOV.
            var depth=Mathf.Tan(31*Mathf.Deg2Rad)/Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad);
            var road=Quaternion.Euler(10,0,0);var eye=view.transform.localPosition;
            var local=Quaternion.Inverse(road)*(HudAnchor-eye);local.z*=depth;
            root.localPosition=eye+view.transform.localRotation*local;
            root.localRotation=view.transform.localRotation*Quaternion.Inverse(road);
            root.localScale=new Vector3(.0018f,.0018f,.0018f*depth);
        }

        public void Toast(string text)
        {
            toastText.text=text;
            toastUntil=string.IsNullOrEmpty(text)?0:Time.unscaledTime+NoticeTime;
        }

        public void UpdateHud(RaceSimulation race,bool running,bool paused,bool preview,int selected,string message)
        {
            celebration.Tick(Time.unscaledDeltaTime);
            FollowViewTilt(running&&!race.OnEntryLane);
            if(Xr&&world)
            {
                root.localRotation=world.ViewTilt;
                root.localPosition=world.ViewTilt*HudAnchor+(running?world.SeatEye:Vector3.zero);
            }
            var inside=running&&Cockpit&&(!race.InMiniGame||race.OnEntryLane);
            var seat=world?world.SeatEye:Vector3.zero;
            var road=running&&!race.InMiniGame;
            toast.gameObject.SetActive(running&&!paused&&Time.unscaledTime<toastUntil);
            toast.rectTransform.anchoredPosition=new Vector2(0,Xr?330:235);
            toast.rectTransform.localScale=Vector3.one*(Xr?1.35f:.85f);
            notifications.Show(road&&!paused&&HudVisible);
            if(running&&!paused)notifications.Tick(Time.unscaledDeltaTime);
            if(road&&!paused)Hazards(race);else notifications.Hazard(null,null,null,null);
            var comfort=running&&Immersive&&Comfort;
            var strength=comfort?Mathf.Clamp01((race.Drive-3)/5f)*.24f+(race.TurboPower>0?.18f*race.TurboPower:0)+(race.EntryBoost||race.Phase==RacePhase.SpaceLaunch||race.Phase==RacePhase.SpaceFlight?.24f:0):0;
            var c=vignette.color;c.a=Mathf.MoveTowards(c.a,Mathf.Min(.42f,strength),Time.unscaledDeltaTime*.65f);vignette.color=c;
            vignette.gameObject.SetActive(c.a>.001f);
            if(shown!=race.World)SetWorld(race.World);
            var open=road;
            this.race.gameObject.SetActive(false);
            dashboard.gameObject.SetActive(false);
            menu.gameObject.SetActive(!running||paused);
            score.text=race.Score.ToString("D6");
            var remaining=Mathf.CeilToInt(Mathf.Max(0,TrackSchedule.Duration(race.Level)-race.Elapsed));
            levelTime.text=race.Drag?"DRAG  AVG x"+race.DragAverage.ToString("0.0")+" / x"+race.DragTarget+"  "+(race.DragLeading?"LEAD":"BEHIND")+" "+Mathf.Abs(Mathf.RoundToInt(race.Distance-race.RivalDistance))+"m":
                "LEVEL "+race.Level+"  "+(remaining/60)+":"+(remaining%60).ToString("D2")+"  P"+race.Position;
            var multiplier=race.EntryBoost?16:race.Phase==RacePhase.Maze?race.Maze.Drive:Mathf.Lerp(race.Drive,16,race.TurboPower);
            if(race.Phase==RacePhase.Maze||race.Phase==RacePhase.TunnelBreakerTravel&&race.Entry!=null&&race.Entry.Maze&&!race.BreakerReturning)remaining=Mathf.CeilToInt(race.Maze.Remaining);
            instruments.Kph=Kph;instruments.Overhead=world&&world.Overhead;
            instruments.Show(open,HudVisible,inside,seat,race,remaining,Mathf.RoundToInt(multiplier),preview?"DEMO • PRESS ANY KEY / TAP TO EXIT":message);
            speed.text="x"+Mathf.RoundToInt(multiplier);
            speedFill.fillAmount=multiplier/16;
            damage.text=race.Damage+"%"; damageFill.fillAmount=(100-race.Damage)/100f;
            damageFill.color=race.Damage>=70?ArcadeArt.ColorFrom("#FF4C74"):ArcadeArt.ColorFrom("#70FFAA");
            fire.text="x"+race.FireMultiplier; fireFill.fillAmount=race.FireMultiplier/8f;
            dashboardText.text="x"+Mathf.RoundToInt(multiplier)+"  GEAR "+(race.SpeedGear+1)+"    "+race.Damage+"%    FIRE x"+race.FireMultiplier;
            for(var i=0;i<upgrades.Length;i++)
            {
                var active=i==0?race.Damage>0:i==1?race.Shield>0:i==2?race.FireMultiplier>1:race.TurboActive;
                var color=i==0?ArcadeArt.ColorFrom("#6CF2A2"):i==1?ArcadeArt.Cyan:i==2?ArcadeArt.Gold:ArcadeArt.Magenta;
                color.a=active?1:.22f;upgrades[i].color=color;
            }
            notice.text=message;
            var mini=road?MiniStatus(race):(title:"",detail:"");
            status.text=mini.title;statusDetail.text=mini.detail;
            instruments.Status(mini.title,mini.detail);
            if(diagnostics.gameObject.activeSelf)diagnostics.text="SEED "+race.Seed+"  LEVEL "+race.Level+"  "+ArcadeArt.WorldName(race.World)+"  "+race.Phase+"  "+QuestPerformance.RefreshStatus+"\n"+QuestPerformance.FoveationStatus;
            menuTitle.text=paused?"PAUSED":"TURBOVERSE VR";
            menuDetail.text=paused?"CONTINUE THE RACE":race.World==WorldKind.Neon?"NEON SKIES / NEON":"COUNTRYSIDE RUSH / TERRA";
            menuAction.text=paused?"A / ENTER  RESUME":"LEVEL "+selected+"  /  "+(preview?"DEMO / AUTOPILOT":"RACE");
            menuHint.text=paused?"A / ENTER  RESUME    •    B  EXIT":"A / ENTER  RACE    •    P  PREVIEW    •    STICK / ARROWS  LEVEL";
            if(running&&paused)options.gameObject.SetActive(false);
            menu.localScale=Vector3.one*(Xr?running&&paused?MenuScale:2:running&&paused?1.3f:1);
            menu.anchoredPosition=new Vector2(0,Xr?MenuY:0);
            pauseResume.gameObject.SetActive(running&&paused);pauseExit.gameObject.SetActive(running&&paused);pauseSettings.gameObject.SetActive(running&&paused);
            pauseMini.gameObject.SetActive(running&&paused&&(race.Phase==RacePhase.TunnelBreaker||race.Phase==RacePhase.Maze||race.SpaceGame.Active));
            menuAction.gameObject.SetActive(!(running&&paused));menuHint.gameObject.SetActive(!(running&&paused));
            if(preview)notice.text="DEMO • PRESS ANY KEY / TAP TO EXIT";
        }

        private static RectTransform Panel(string name,RectTransform parent,Vector2 position,Vector2 size)
        {
            var go=new GameObject(name,typeof(RectTransform)); go.transform.SetParent(parent,false);
            var rect=go.GetComponent<RectTransform>(); rect.anchorMin=rect.anchorMax=new Vector2(0.5f,0.5f);rect.anchoredPosition=position;rect.sizeDelta=size;
            return rect;
        }

        private static Image Graphic(string name,RectTransform parent,Vector2 position,Vector2 size,Sprite sprite,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));go.transform.SetParent(parent,false);
            var rect=go.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=new Vector2(0.5f,0.5f);rect.anchoredPosition=position;rect.sizeDelta=size;
            var image=go.GetComponent<Image>();image.sprite=sprite;image.color=color;return image;
        }

        private Text Label(string name,RectTransform parent,Vector2 position,Vector2 size,string content,int fontSize,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Text));go.transform.SetParent(parent,false);
            var rect=go.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=new Vector2(0.5f,0.5f);rect.anchoredPosition=position;rect.sizeDelta=size;
            var text=go.GetComponent<Text>();text.font=font;text.fontSize=fontSize;text.fontStyle=FontStyle.Bold;text.alignment=TextAnchor.MiddleCenter;text.color=color;text.text=content;text.raycastTarget=false;
            var outline=go.AddComponent<Outline>();outline.effectColor=ArcadeArt.Navy;outline.effectDistance=new Vector2(2,-2);
            return text;
        }

        private static Sprite Ring()
        {
            return ArcadeArt.Sprite("Arcade gauge",128,(x,y)=>{
                var p=new Vector2((x-63.5f)/63.5f,(y-63.5f)/63.5f);var r=p.magnitude;
                if(r<0.78f||r>0.97f) return Color.clear;
                var edge=Mathf.Min(1,Mathf.Min((r-0.78f)*20,(0.97f-r)*20));
                return new Color(1,1,1,edge);
            });
        }

        private static Sprite Badge(bool outline=false)
        {
            return ArcadeArt.Sprite("Arcade badge",128,(x,y)=>{
                var px=Mathf.Abs(x-63.5f)/63.5f; var py=Mathf.Abs(y-63.5f)/63.5f;
                var edge=px+py*0.24f; if(edge>0.98f||py>0.87f) return Color.clear;
                if(edge>0.86f||py>0.74f) return new Color(0.6f,0.9f,1,1);
                return outline?Color.clear:new Color(0.11f,0.22f,0.45f,1);
            });
        }
    }
}
