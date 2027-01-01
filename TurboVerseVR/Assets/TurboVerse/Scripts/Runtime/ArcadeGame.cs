using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace TurboVerse
{
    [DefaultExecutionOrder(-100)]
    public sealed class ArcadeGame : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap(){if(FindFirstObjectByType<ArcadeGame>()==null)new GameObject("TurboVerse Arcade",typeof(ArcadeGame));}
        private readonly RaceSimulation race=new RaceSimulation();
        private readonly List<InputDevice> controllers=new List<InputDevice>();
        private UnityEngine.InputSystem.InputAction primaryAction;
        private bool waitForFireRelease;
        private ArcadeWorld world;private ArcadeHud hud;private ArcadeAudio audio;
        private bool running,preview,immersive,allLevels,debug;private int selected=1,cameraMode;private float refreshAttempt;private int refreshAttempts;
        private readonly ArcadeMenuState menuState=new ArcadeMenuState();
        private readonly ResultFlow result=new ResultFlow();
        private bool settingsFromResult,settingsFromPause;
        private bool loading;
        private int loadingLevel;
        private float loadingProgress;
        private string loadingDetail=string.Empty;
        private System.Action loadingAction;
        private Coroutine loadingRoutine;
        private int pauseSelection;
        private int previousCamera=-1,previousHome=1;
        private string message=string.Empty;private float messageUntil;private bool leftHand,prevSelect,prevBack,prevMenu,prevCamera,prevStick;private bool lastConnected;
        private readonly bool[] connected=new bool[2];private QuestTier tier;private RaceMode demoReturn;
        private enum Screen { Home,Levels,Preview,Settings,Leaderboard,Result }
        private Screen screen;private readonly Leaderboard board=new Leaderboard();private char[] initials={'A','A','A'};private int initialCursor;private bool submitted;private const string Glyphs="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        [Serializable] private struct GhostSample { public float Time; public float Distance; public float Lateral; public int Branch; }
        [Serializable] private sealed class GhostRun { public int Level; public int Seed; public float Finish; public GhostSample[] Samples; }
        [Serializable] private sealed class GhostStore { public GhostRun[] Runs; }
        private readonly List<GhostSample> activeGhostSamples=new List<GhostSample>();
        private GhostRun loadedGhost;
        private float ghostSampleTimer;
        private const float GhostSampleStep=.2f;
        private const string GhostKey="turbo.ghost.v1";
        private RaceMode activeMode=RaceMode.ExplicitLevel;
        private int activeSeed=1;
        private bool endlessActive;
        private int endlessStage;
        private void Awake()
        {
            primaryAction=new UnityEngine.InputSystem.InputAction("Fire",UnityEngine.InputSystem.InputActionType.Button,
                "<XRController>/primaryButton");
            primaryAction.Enable();
            world=gameObject.AddComponent<ArcadeWorld>();world.Build();hud=gameObject.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);audio=gameObject.AddComponent<ArcadeAudio>();audio.Build();
            tier=QuestPerformance.Detect(SystemInfo.deviceModel,SystemInfo.graphicsDeviceName,SystemInfo.systemMemorySize);
            race.Event+=OnEvent;race.Start(selected);race.Exit();world.SetLevel(selected);world.Car.gameObject.SetActive(false);hud.UpdateHud(race,false,false,false,selected,message);
            LoadSettings();
            if(EventSystem.current==null)
            {
                var events=new GameObject("Menu events",typeof(EventSystem),typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform,false);
            }
            hud.BindMenu(HomeAction,LevelAction,OptionAction);
            hud.BindVolumes((option,direction)=>{menuState.Option=option;ChangeSetting(direction);});
            hud.BindLevelsBack(ReturnHome);
            hud.BindOptionsBack(BackSettings);
            hud.BindMusic(()=>audio.EnableIntro());
            hud.BindPreview(StartRace,()=>StartDemo(false),()=>screen=Screen.Levels,ReturnHome);
            hud.BindResult(PrimaryResult,HomeResult,()=>{settingsFromResult=true;screen=Screen.Settings;},()=>{result.Prompt=true;result.Offered=true;},AllowResult,DenyResult,ClosePrompt,SaveResult);
            hud.BindPause(ResumePause,ExitRace,OpenPauseSettings,ExitMini);
            audio.PlayIntro();
#if UNITY_ANDROID && !UNITY_EDITOR
            StartCoroutine(LogQuestRendering());
#endif
        }
        private void OnDestroy() => primaryAction?.Dispose();
        private void ReturnHome(){screen=Screen.Home;menuState.Home=2;menuState.ResetIdle();}
#if UNITY_ANDROID && !UNITY_EDITOR
        private System.Collections.IEnumerator LogQuestRendering()
        {
            var renderedFrames = 0;
            void CountCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
            {
                if (camera == world.View) renderedFrames++;
            }
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += CountCamera;
            try
            {
                yield return new WaitForSecondsRealtime(2);
                var displays = new List<XRDisplaySubsystem>();
                SubsystemManager.GetSubsystems(displays);
                var display = displays.Find(candidate => candidate.running);
                Debug.Log($"TurboVerse XR startup: active={XRSettings.isDeviceActive}, passes={display?.GetRenderPassCount() ?? 0}, cameraFrames={renderedFrames}, stereo={world.View.stereoEnabled}, seatEye={world.SeatEye:F3}, pipeline={UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.name}");
            }
            finally
            {
                UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= CountCamera;
            }
        }
#endif
        private void Update()
        {
            if(loading){hud.Loading(true,loadingLevel,loadingProgress,loadingDetail);return;}
            var dt=Mathf.Min(Time.deltaTime,.05f);
            if(XRSettings.enabled&&refreshAttempts<3&&Time.unscaledTime-refreshAttempt>1f){refreshAttempt=Time.unscaledTime;refreshAttempts++;if(QuestPerformance.RequestRefresh(menuState.Quality==QualityPreset.Ultra?120:menuState.Quality==QualityPreset.High?90:72))refreshAttempts=3;}
            var input=ReadInput();var meaningful=HasInput(input);
            if(meaningful&&audio.IntroMuted)audio.EnableIntro();
            if(input.Recenter)Recenter();
            if(menuState.Tick(dt,screen==Screen.Home,running,meaningful))StartDemo(true);
            if(loading)return;
            if(running&&race.IsDemo&&meaningful&&Time.unscaledTime>demoGuard){ExitDemo();return;}
            if(menu&&running&&!settingsFromPause){if(race.Paused)ResumePause();else PauseRace();return;}
            if(running&&race.Paused&&!settingsFromPause)
            {
                var actions=race.Phase==RacePhase.TunnelBreaker||race.Phase==RacePhase.Maze||race.SpaceGame.Active?4:3;
                if(level!=0||vertical!=0)pauseSelection=menuState.Move(pauseSelection,level!=0?level:vertical,actions);
                if(select){waitForFireRelease=input.Fire;if(pauseSelection==0)ResumePause();else if(pauseSelection==1)ExitRace();else if(pauseSelection==2)OpenPauseSettings();else ExitMini();return;}
            }
            if(back&&running&&!settingsFromPause){if(race.Paused){ExitRace();return;}ToggleHud();}
            if(running&&!race.Paused&&UnityEngine.InputSystem.Keyboard.current?.hKey.wasPressedThisFrame==true)ToggleHud();
            if(camera&&running&&!settingsFromPause)ChangeCamera();
            if(!running||settingsFromPause)
            {
                Menu(input);
                if(loading)return;
                if(running)
                {
                    waitForFireRelease=input.Fire;
                    input=new RaceInput(input.Steering,input.Accelerate,input.Brake,false);
                }
            }
            if(running&&!race.Paused)
            {
                if(race.Distance==0)world.SetCamera(cameraMode,immersive);
                if(race.IsDemo)input=DemoInput();
                race.Tick(dt,input);
                UpdateTransitionHaptics();
                UpdateGhostRuntime(dt);
                world.RenderRace(race);
                if(race.Finished)
                {
                    if(race.IsDemo){ExitDemo();return;}
                    if(activeMode==RaceMode.Endless&&race.State==RaceState.Complete){AdvanceEndless();return;}
                    if(race.State==RaceState.Complete)SaveGhostIfBest();
                    running=false;screen=Screen.Result;audio.Stop();if(race.State==RaceState.Complete)SaveProgress();BeginResult();
                }
            }
            if(!running)world.LevelView();
            if(!running&&screen!=Screen.Result) {world.Advance(dt,Time.time*2,0,false);world.MenuCamera();if(screen==Screen.Preview)world.SetLevel(selected);}
            world.Preview(selected,false);
            if(!running&&screen==Screen.Result){race.AdvanceTimeBonus(dt);result.Tick(dt,race,board);}
            if(Time.time>messageUntil)message=string.Empty;
            hud.Cockpit=cameraMode==ArcadeMenuState.CockpitCamera;
            hud.Immersive=immersive;hud.Comfort=menuState.Comfort;hud.Kph=menuState.Kph;
            audio.Environment(race.Phase==RacePhase.TunnelBreaker||race.Phase==RacePhase.TunnelBreakerTravel&&!(race.Entry!=null&&race.Entry.Maze),race.SpaceGame.Active);
            hud.UpdateHud(race,running&&!settingsFromPause,race.Paused&&!settingsFromPause,preview,selected,message);
            hud.ShowMenu(running&&!settingsFromPause,!running&&screen==Screen.Home,!running&&screen==Screen.Levels,!running&&screen==Screen.Preview,settingsFromPause||!running&&screen==Screen.Settings,!running&&screen==Screen.Leaderboard,!running&&screen==Screen.Result,selected,Progression.Slot(selected)/ArcadeMenuState.LevelColumns,Progression.Slot(selected)%ArcadeMenuState.LevelColumns,allLevels,Unlocked(),immersive,debug,leftHand,tier,QuestPerformance.RefreshStatus,QuestPerformance.FoveationStatus);
            if(!running&&screen==Screen.Home)hud.Home(menuState,selected,Unlocked(),allLevels,audio.IntroMuted);
            else if(!running&&screen==Screen.Levels)hud.Levels(selected,Unlocked(),allLevels);
            else if(settingsFromPause||!running&&screen==Screen.Settings)hud.Options(menuState,tier,race);
            else if(!running&&screen==Screen.Preview)hud.PreviewLevel(selected,menuState.Preview,CanPlaySelected(),allLevels);
            else if(!running&&screen==Screen.Result)hud.Result(race,result,board,initials,initialCursor,submitted);
            else hud.HideFront();
            if(!running&&screen==Screen.Leaderboard)hud.RestoreMenu();
            DetailMenu();
            hud.PauseSelection(pauseSelection);
        }
        private void ChangeCamera()
        {
            if(!running||settingsFromPause)return;
            cameraMode=ArcadeMenuState.CycleCamera(cameraMode);
            world.SetCamera(cameraMode,immersive);
            if(!race.IsDemo)SaveCamera();
            hud.Cockpit=cameraMode==ArcadeMenuState.CockpitCamera;
            if(hud.Cockpit&&XRSettings.enabled)Debug.Log($"TurboVerse cockpit fitted to seat eye {world.SeatEye:F3}");
        }
        private void ToggleHud()
        {
            hud.HudVisible=!hud.HudVisible;
            PlayerPrefs.SetInt("turbo.hud",hud.HudVisible?1:0);PlayerPrefs.Save();
            hud.Toast(hud.HudVisible?string.Empty:"HUD OFF   •   B TO SHOW");
        }
        private void SaveCamera(){menuState.SaveCamera(cameraMode);PlayerPrefs.SetInt("turbo.camera",cameraMode);PlayerPrefs.SetInt("turbo.cameraV2",1);PlayerPrefs.Save();}
        private bool HasInput(RaceInput input)
        {
            var k=UnityEngine.InputSystem.Keyboard.current;var m=UnityEngine.InputSystem.Mouse.current;var g=UnityEngine.InputSystem.Gamepad.current;
            if(k!=null&&k.anyKey.wasPressedThisFrame)return true;
            if(m!=null&&(m.leftButton.wasPressedThisFrame||m.rightButton.wasPressedThisFrame||m.middleButton.wasPressedThisFrame||m.scroll.ReadValue()!=Vector2.zero||m.position.ReadValue().sqrMagnitude>0&&m.delta.ReadValue()!=Vector2.zero))return true;
            if(g!=null&&(g.wasUpdatedThisFrame&&(g.leftStick.ReadValue().sqrMagnitude>.01f||g.buttonSouth.wasPressedThisFrame||g.buttonEast.wasPressedThisFrame||g.startButton.wasPressedThisFrame)))return true;
            return input.Steering!=0||input.Accelerate||input.Brake||input.Fire||select||back||menu||camera||level!=0||debugKey;
        }
        private RaceInput DemoInput()
        {
            var steer=0f;var target=0f;
            foreach(var p in race.Pickups){var ahead=p.At-race.Distance;if(p.Active&&p.Kind!="ammo"&&ahead>-3&&ahead<53){target=p.Lane;break;}}
            foreach(var obstacle in race.Schedule.Obstacles)
            {
                var ahead=obstacle.At-race.Distance;
                var x=obstacle.Side*(TrackSchedule.Width(obstacle.At,race.Level)*.5f+(obstacle.Kind==0?.4f:1));
                if(ahead>0&&ahead<42&&Mathf.Abs(race.Lateral-x)<2.5f){target=-obstacle.Side*Mathf.Max(3,race.RoadWidthAt*.5f-2);break;}
            }
            if(race.UpcomingCyclone.HasValue)
            {
                var cyclone=race.UpcomingCyclone.Value;var x=cyclone.X(race.Distance-8);
                if(Mathf.Abs(x-race.Lateral)<3.9f)target=x>=0?-4.5f:4.5f;
            }
            if(Mathf.Abs(target-race.Lateral)>.35f)steer=Mathf.Clamp(target-race.Lateral,-1,1);
            var fire=false;foreach(var e in race.Enemies)if(e.Active&&Mathf.Abs(e.X-race.Lateral)<1.4f&&e.Z<6&&e.Z>-75)fire=true;
            return new RaceInput(steer,true,false,fire);
        }
        private void Menu(RaceInput input)
        {
            if(screen==Screen.Result&&result.Prompt){EnterInitials();return;}
            if(screen==Screen.Result&&(level!=0||vertical!=0))
                result.Selection=result.Move(level!=0?level:vertical,race.State==RaceState.Complete&&race.Mode!=RaceMode.DailyChallenge&&!Progression.IsLast(race.Level)?3:2);
            if(screen==Screen.Preview)menuState.Preview=ArcadeMenuState.MovePreview(menuState.Preview,level,vertical,CanPlaySelected());
            if(screen==Screen.Levels&&(level!=0||vertical!=0))selected=ArcadeMenuState.MoveLevel(selected,level,vertical);
            if(level!=0){if(screen==Screen.Home)menuState.Home=menuState.Move(menuState.Home,level,ArcadeMenuState.HomeCount);if(screen==Screen.Settings&&menuState.Option!=ArcadeMenuState.BackOption)ChangeSetting(level);}
            if(vertical!=0){if(screen==Screen.Home)menuState.Home=menuState.Move(menuState.Home,vertical,ArcadeMenuState.HomeCount);if(screen==Screen.Settings){menuState.Option=menuState.MoveOption(menuState.Option,vertical);menuState.Status=string.Empty;}}
            if(camera&&screen==Screen.Home&&UnityEngine.InputSystem.Keyboard.current?.cKey.wasPressedThisFrame==true){immersive=!immersive;menuState.Immersive=immersive;PlayerPrefs.SetInt("turbo.immersive",immersive?1:0);PlayerPrefs.Save();return;}
            if(select)
            {
                if(screen==Screen.Home)HomeAction(menuState.Home);
                else if(screen==Screen.Levels)LevelAction(selected);
                else if(screen==Screen.Preview){if(menuState.Preview==0)StartRace();else if(menuState.Preview==1)StartDemo(false);else if(menuState.Preview==2)screen=Screen.Levels;else ReturnHome();}
                else if(screen==Screen.Settings){if(menuState.Option==ArcadeMenuState.BackOption)BackSettings();else ChangeSetting(1,true);}
                else if(screen==Screen.Leaderboard)board.SetConsent(board.Consent!=true);
                else if(screen==Screen.Result){if(result.Selection==1)HomeResult();else PrimaryResult();}
            }
            if(back){if(screen==Screen.Settings)BackSettings();else if(screen==Screen.Result)HomeResult();else if(screen==Screen.Levels||screen==Screen.Leaderboard)ReturnHome();else if(screen==Screen.Preview)screen=Screen.Levels;}
            if(previewKey&&screen==Screen.Preview)StartDemo(false);
            if(debugKey&&Application.isEditor){debug=!debug;race.SetWorld(race.World==WorldKind.Real?WorldKind.SciFi:WorldKind.Real);}
        }
        private void HomeAction(int action)
        {
            menuState.Home=action;menuState.ResetIdle();
            if(action==0)screen=Screen.Settings;
            else if(action==1)screen=Screen.Leaderboard;
            else if(action==2)screen=Screen.Levels;
            else if(action==3)StartDaily();
            else StartEndless();
        }
        private void LevelAction(int value)
        {
            selected=Progression.At(Progression.Slot(value));menuState.Level=selected;menuState.ResetIdle();
            menuState.Preview=CanPlaySelected()?0:1;screen=Screen.Preview;BeginLoading(selected);
        }
        private void BeginLoading(int level,System.Action after=null)
        {
            if(loading&&loadingLevel==level){if(after!=null)loadingAction=after;return;}
            if(loadingRoutine!=null)StopCoroutine(loadingRoutine);
            loading=true;loadingLevel=level;loadingProgress=0;loadingDetail="PREPARING LEVEL";loadingAction=after;
            hud.Loading(true,level,0,loadingDetail);
            loadingRoutine=StartCoroutine(LoadLevel(level));
        }
        private System.Collections.IEnumerator LoadLevel(int level)
        {
            var steps=world.PrepareLevelSteps(level,(progress,detail)=>{loadingProgress=progress;loadingDetail=detail;hud.Loading(true,level,progress,detail);});
            while(steps.MoveNext())yield return steps.Current;
            if(loadingAction!=null)yield return new WaitForSecondsRealtime(.15f);
            loading=false;loadingRoutine=null;
            hud.Loading(false,level,1,"");
            var action=loadingAction;loadingAction=null;action?.Invoke();
        }
        private bool CanPlaySelected()=>menuState.CanPlay(selected,Unlocked(),allLevels);
        private void OptionAction(int value){menuState.Option=value;if(value<ArcadeMenuState.MusicVolumeOption||value==ArcadeMenuState.CombatOption)ChangeSetting(1,true);}
        private void OpenPauseSettings(){settingsFromPause=true;screen=Screen.Settings;menuState.Option=1;menuState.Status=string.Empty;}
        private void BackSettings()
        {
            if(settingsFromPause){settingsFromPause=false;screen=Screen.Home;pauseSelection=2;return;}
            if(settingsFromResult){settingsFromResult=false;screen=Screen.Result;return;}
            ReturnHome();
        }
        private int DailySeed()=>int.Parse(System.DateTime.UtcNow.ToString("yyyyMMdd"));
        private int DailyLevel()=>Mathf.Clamp((System.DateTime.UtcNow.DayOfYear%TrackData.CircuitCount)+1,1,TrackData.CircuitCount);
        private int EndlessSeed()=>DailySeed()*37+13;
        private void BeginRun(int level,RaceMode mode,int seed)
        {
            activeMode=mode;activeSeed=seed;endlessActive=mode==RaceMode.Endless;endlessStage=0;
            BeginLoading(level,()=>{
                race.Start(level,mode,seed);
                board.Category=mode==RaceMode.DailyChallenge?LeaderboardCategory.Daily:mode==RaceMode.Endless?LeaderboardCategory.Endless:LeaderboardCategory.Campaign;
                PrepareGhost(level,seed);
                lastHapticDamage=race.Damage;running=true;preview=false;world.SetWorld(WorldKind.Real);world.Car.gameObject.SetActive(true);audio.PlayRace(level);demoGuard=Time.unscaledTime+.3f;
            });
        }
        private void StartRace(){if(!CanPlaySelected())return;BeginRun(selected,RaceMode.ExplicitLevel,1);}
        private void StartDaily(){selected=DailyLevel();BeginRun(selected,RaceMode.DailyChallenge,DailySeed());}
        private void StartEndless(){selected=DailyLevel();BeginRun(selected,RaceMode.Endless,EndlessSeed());}
        private void StartResultRace()
        {
            selected=race.Level;BeginLoading(selected,()=>{running=true;preview=false;screen=Screen.Home;world.SetWorld(WorldKind.Real);world.Car.gameObject.SetActive(true);audio.PlayRace(selected);demoGuard=Time.unscaledTime+.3f;waitForFireRelease=true;});
        }
        private void PrimaryResult()
        {
            if(race.State==RaceState.Over||race.Mode==RaceMode.DailyChallenge)race.Retry();
            else if(Progression.IsLast(race.Level))race.RestartCampaign();
            else race.Next();
            lastHapticDamage=race.Damage;
            StartResultRace();
        }
        private void HomeResult()
        {
            race.Exit();selected=1;world.SetLevel(1);world.Car.gameObject.SetActive(false);audio.PlayIntro();ReturnHome();result.Reset();settingsFromResult=false;
        }
        private void AllowResult(){board.SetConsent(true);result.PromptSelection=0;}
        private void DenyResult(){board.SetConsent(false);ClosePrompt();}
        private void ClosePrompt(){result.Prompt=false;result.PromptSelection=0;}
        private void SaveResult(){submitted=board.Add(new string(initials),race.Score,race.Level,race.LevelsPlayed,System.DateTime.Now);}
        private void ChangeSetting(int direction,bool activate=false)
        {
            var option=menuState.Option;
            if(option==0){leftHand=!leftHand;menuState.LeftHand=leftHand;PlayerPrefs.SetInt("turbo.left",leftHand?1:0);}
            if(option==1){race.SteeringAssist=(Assist)menuState.Move((int)race.SteeringAssist,direction,4);PlayerPrefs.SetInt("turbo.steer",(int)race.SteeringAssist);}
            if(option==2){immersive=!immersive;menuState.Immersive=immersive;cameraMode=ArcadeMenuState.DefaultCamera(immersive,menuState.Quality);SaveCamera();world.SetCamera(cameraMode,immersive);PlayerPrefs.SetInt("turbo.immersive",immersive?1:0);}
            if(option==3){menuState.Quality=ArcadeMenuState.ChangeQuality(menuState.Quality,direction,tier);QuestPerformance.Apply(menuState.Quality,tier);world.SetQuality(menuState.Quality);PlayerPrefs.SetInt("turbo.quality",(int)menuState.Quality);refreshAttempts=0;}
            if(option==4){menuState.Comfort=!menuState.Comfort;PlayerPrefs.SetInt("turbo.comfort",menuState.Comfort?1:0);}
            if(option==5){menuState.Haptics=!menuState.Haptics;PlayerPrefs.SetInt("turbo.haptics",menuState.Haptics?1:0);}
            if(option==6){menuState.Kph=!menuState.Kph;PlayerPrefs.SetInt("turbo.kph",menuState.Kph?1:0);}
            if(option==7&&activate)Recenter();
            if(option==8&&activate)ResetSettings();
            if(option==ArcadeMenuState.CombatOption){menuState.Combat=!menuState.Combat;race.CombatEnabled=menuState.Combat;PlayerPrefs.SetInt("turbo.combat",menuState.Combat?1:0);}
            if(option>=ArcadeMenuState.MusicVolumeOption&&option<=ArcadeMenuState.EffectsVolumeOption)
            {
                float Step(float value)=>Mathf.Clamp01(Mathf.Round(value*4+direction)/4f);
                if(option==ArcadeMenuState.MusicVolumeOption){audio.MusicVolume=menuState.MusicVolume=Step(audio.MusicVolume);PlayerPrefs.SetFloat("turbo.music",audio.MusicVolume);}
                if(option==ArcadeMenuState.IntroVolumeOption){audio.IntroVolume=menuState.IntroVolume=Step(audio.IntroVolume);PlayerPrefs.SetFloat("turbo.intro",audio.IntroVolume);}
                if(option==ArcadeMenuState.EffectsVolumeOption){audio.EffectsVolume=menuState.EffectsVolume=Step(audio.EffectsVolume);PlayerPrefs.SetFloat("turbo.effects",audio.EffectsVolume);}
                audio.ApplyVolumes();
            }
            PlayerPrefs.Save();
        }
        private void Recenter(){menuState.Status=world.Recenter()?"VIEW RECENTERED":"RECENTER UNAVAILABLE / NO XR HEADSET";message=menuState.Status;messageUntil=Time.time+3;}
        private void ResetSettings()
        {
            leftHand=menuState.LeftHand=false;immersive=menuState.Immersive=false;race.AccelerationAssist=Assist.Off;race.SteeringAssist=Assist.Off;
            menuState.Comfort=menuState.Haptics=true;menuState.Kph=false;menuState.Combat=race.CombatEnabled=true;PlayerPrefs.SetInt("turbo.combat",1);menuState.Quality=ArcadeMenuState.DefaultQuality(tier);
            cameraMode=ArcadeMenuState.DefaultCamera(immersive,menuState.Quality);
            audio.MusicVolume=audio.IntroVolume=.45f;audio.EffectsVolume=.7f;audio.ApplyVolumes();
            menuState.MusicVolume=audio.MusicVolume;menuState.IntroVolume=audio.IntroVolume;menuState.EffectsVolume=audio.EffectsVolume;
            hud.HudVisible=true;PlayerPrefs.SetInt("turbo.hud",1);PlayerPrefs.SetInt("turbo.left",0);PlayerPrefs.SetInt("turbo.immersive",0);PlayerPrefs.SetInt("turbo.camera",cameraMode);PlayerPrefs.SetInt("turbo.cameraV2",1);
            PlayerPrefs.DeleteKey("turbo.accel");PlayerPrefs.SetInt("turbo.steer",(int)Assist.Off);
            PlayerPrefs.SetInt("turbo.comfort",1);PlayerPrefs.SetInt("turbo.haptics",1);PlayerPrefs.SetInt("turbo.kph",0);PlayerPrefs.SetInt("turbo.quality",(int)menuState.Quality);
            PlayerPrefs.SetFloat("turbo.music",audio.MusicVolume);PlayerPrefs.SetFloat("turbo.intro",audio.IntroVolume);PlayerPrefs.SetFloat("turbo.effects",audio.EffectsVolume);
            QuestPerformance.Apply(menuState.Quality,tier);world.SetQuality(menuState.Quality);world.SetCamera(cameraMode,immersive);refreshAttempts=0;
            menuState.Status="SETTINGS RESET / PROGRESS AND SCORES KEPT";
        }
        private float demoGuard;
        private void StartDemo(bool idleDemo)
        {
            demoReturn=idleDemo?RaceMode.AttractDemo:RaceMode.LevelPreviewDemo;
            if(idleDemo){previousHome=selected;selected=menuState.NextDemo(UnityEngine.Random.Range(0,20));}
            if(previousCamera<0)previousCamera=cameraMode;
            var mode=idleDemo?menuState.NextCamera(UnityEngine.Random.Range(0,ArcadeMenuState.CameraCount(menuState.Quality))):menuState.Quality==QualityPreset.Medium?ArcadeMenuState.CloseCamera:ArcadeMenuState.OverheadCamera;
            menuState.BeginDemo(selected,mode);cameraMode=mode;world.SetCamera(cameraMode,immersive);
            activeMode=demoReturn;activeSeed=1;endlessActive=false;
            race.Start(selected,demoReturn,1);lastHapticDamage=race.Damage;BeginLoading(selected,()=>{running=true;preview=true;world.Car.gameObject.SetActive(true);audio.PlayRace(selected);demoGuard=Time.unscaledTime+.3f;});
        }
        private void ExitDemo(){running=false;preview=false;race.Exit();world.Car.gameObject.SetActive(false);audio.PlayIntro();screen=demoReturn==RaceMode.LevelPreviewDemo?Screen.Preview:Screen.Home;if(demoReturn==RaceMode.AttractDemo){selected=previousHome;world.SetLevel(selected);}if(previousCamera>=0){cameraMode=previousCamera;world.SetCamera(cameraMode,immersive);previousCamera=-1;}menuState.ResetIdle();}
        private void ExitRace(){running=false;settingsFromPause=false;race.Exit();selected=1;world.SetLevel(1);world.Car.gameObject.SetActive(false);screen=Screen.Home;audio.PlayIntro();menuState.ResetIdle();}
        // Progress is stored as a 1-based campaign stage; older saves only knew the highest circuit level.
        private int Unlocked()=>Mathf.Clamp(PlayerPrefs.HasKey("turbo.stage")?PlayerPrefs.GetInt("turbo.stage",1):Progression.StageFromLegacy(PlayerPrefs.GetInt("turbo.unlocked",1)),1,Progression.Count);
        private void SaveProgress(){var unlocked=Unlocked();if(!race.IsDemo&&Progression.Slot(race.Level)+1==unlocked&&unlocked<Progression.Count){PlayerPrefs.SetInt("turbo.stage",unlocked+1);PlayerPrefs.Save();}}
        private void LoadSettings()
        {
            leftHand=PlayerPrefs.GetInt("turbo.left",0)==1;immersive=PlayerPrefs.GetInt("turbo.immersive",0)==1;
            race.AccelerationAssist=Assist.Off;PlayerPrefs.DeleteKey("turbo.accel");race.SteeringAssist=(Assist)Mathf.Clamp(PlayerPrefs.GetInt("turbo.steer",0),0,3);
            audio.MusicVolume=Mathf.Clamp01(PlayerPrefs.GetFloat("turbo.music",.45f));audio.IntroVolume=Mathf.Clamp01(PlayerPrefs.GetFloat("turbo.intro",.45f));audio.EffectsVolume=Mathf.Clamp01(PlayerPrefs.GetFloat("turbo.effects",.7f));audio.ApplyVolumes();board.Load();
            menuState.MusicVolume=audio.MusicVolume;menuState.IntroVolume=audio.IntroVolume;menuState.EffectsVolume=audio.EffectsVolume;
            menuState.LeftHand=leftHand;menuState.Immersive=immersive;menuState.Comfort=PlayerPrefs.GetInt("turbo.comfort",1)==1;menuState.Haptics=PlayerPrefs.GetInt("turbo.haptics",1)==1;hud.HudVisible=PlayerPrefs.GetInt("turbo.hud",1)==1;menuState.Kph=PlayerPrefs.GetInt("turbo.kph",0)==1;
            menuState.Quality=PlayerPrefs.HasKey("turbo.quality")?(QualityPreset)Mathf.Clamp(PlayerPrefs.GetInt("turbo.quality"),0,2):ArcadeMenuState.DefaultQuality(tier);
            if(!ArcadeMenuState.QualityAvailable(menuState.Quality,tier))menuState.Quality=ArcadeMenuState.DefaultQuality(tier);
            cameraMode=PlayerPrefs.GetInt("turbo.camera",ArcadeMenuState.DefaultCamera(immersive,menuState.Quality));
            if(!PlayerPrefs.HasKey("turbo.cameraV2")){cameraMode=ArcadeMenuState.MigrateCamera(cameraMode,immersive);PlayerPrefs.SetInt("turbo.cameraV2",1);if(PlayerPrefs.HasKey("turbo.camera"))PlayerPrefs.SetInt("turbo.camera",cameraMode);}
            menuState.Camera=cameraMode;
            menuState.Combat=race.CombatEnabled=PlayerPrefs.GetInt("turbo.combat",1)==1;
            world.SetCamera(cameraMode,immersive);QuestPerformance.Apply(menuState.Quality,tier);world.SetQuality(menuState.Quality);
        }
        private int lastHapticDamage;
        private void OnEvent(GameEvent e)
        {
            if(e==GameEvent.BonusEntry)audio.EnterBonus(race.Entry);else if(e==GameEvent.BreakerEnd||e==GameEvent.SpaceReturn)audio.ExitBonus();
            var text=EventMessage(race,e);if(text!=null){message=text;messageUntil=Time.time+(e==GameEvent.BreakerEnd||e==GameEvent.SpaceCollision||e==GameEvent.SpaceMiss?3f:1.5f);}
            if(e==GameEvent.Crash&&race.Damage>=100){audio.Explosion();hud.Explosion();}
            audio.Event(e,race.LastEnemyWeapon,race.LastPickup);hud.Notify(race,e);
            var damage=e==GameEvent.Collision?Mathf.Max(0,race.Damage-lastHapticDamage):0;
            Haptic(e,damage);
            lastHapticDamage=race.Damage;
        }
        private void PauseRace(){race.Pause();pauseSelection=0;audio.Pause(true);}
        private void ResumePause(){race.Resume();audio.Pause(false);}
        private void ExitMini(){race.ExitMini();ResumePause();}
        private float lastHaptic,transitionHapticStart=-1;
        public static float HapticAmplitude(GameEvent e,int damage)
        {
            if(e==GameEvent.Shoot)return .15f;
            if(e==GameEvent.DriftTier)return .24f;
            return e==GameEvent.Collision&&damage>0?Mathf.Lerp(.22f,.75f,Mathf.Clamp01(damage/20f)):0;
        }
        public static bool IsHapticTransition(RacePhase phase,bool returning)
            =>phase==RacePhase.EntryLane||phase==RacePhase.SpaceLaunch||phase==RacePhase.TunnelBreakerTravel&&!returning;
        public static float TransitionHapticAmplitude(float elapsed)
            =>Mathf.Lerp(.05f,.35f,Mathf.Clamp01(elapsed/1.2f));
        private void Haptic(GameEvent e,int damage)
        {
            if(!menuState.Haptics||!XRSettings.enabled||race.InMiniGame)return;
            SendHaptic(HapticAmplitude(e,damage),e==GameEvent.Collision?.12f:.08f);
        }
        private void UpdateTransitionHaptics()
        {
            if(!IsHapticTransition(race.Phase,race.BreakerReturning)||!menuState.Haptics||!XRSettings.enabled||race.IsDemo){transitionHapticStart=-1;return;}
            if(transitionHapticStart<0)transitionHapticStart=Time.unscaledTime;
            if(Time.unscaledTime-lastHaptic<.12f)return;
            SendHaptic(TransitionHapticAmplitude(Time.unscaledTime-transitionHapticStart),.06f);
        }
        private void SendHaptic(float amplitude,float duration)
        {
            if(amplitude<=0||Time.unscaledTime-lastHaptic<.08f)return;
            lastHaptic=Time.unscaledTime;
            for(var i=0;i<2;i++)
            {
                var dominant=leftHand?XRNode.LeftHand:XRNode.RightHand;
                var hand=i==0?dominant:dominant==XRNode.LeftHand?XRNode.RightHand:XRNode.LeftHand;
                InputDevices.GetDevicesAtXRNode(hand,controllers);
                foreach(var device in controllers)if(device.SendHapticImpulse(0,amplitude,duration))return;
            }
        }
        public static string EventMessage(RaceSimulation race,GameEvent e)
        {
            switch(e)
            {
                case GameEvent.Pickup:
                    if(race.InMiniGame)return null;
                    switch(race.LastPickup)
                    {
                        case "speed":return "SPEED x"+race.SpeedMultiplier;
                        case "fire":case "ammo":return "FIREPOWER x"+race.FireMultiplier+(race.FireLocked?" LOCKED":"");
                        case "shield":return "IMMUNITY 5s";
                        case "turbo":return "TURBO BOOST x16";
                        case "health":return "REPAIR";
                        default:return null;
                    }
                // A tailgater cannot be seen from the driver's seat, and a pincer needs a particular escape.
                case GameEvent.TrafficWarning:return race.Threat==TrafficStyle.Tailgater?"CAR BEHIND • CHANGE LANE":race.Threat==TrafficStyle.Pincer?"PINCER • GO WIDE":null;
                case GameEvent.BreakerCar:return "COLLECTED +"+TunnelBreaker.CarScore;
                case GameEvent.MazeFinish:return "FINISH! • +"+race.Maze.Score;
                case GameEvent.MazeLoop:return "LOOPED BACK TO START • BONUS OVER";
                case GameEvent.MazeWall:return "WALL HIT • "+race.Maze.WallHits+"/"+MazeRun.MaxWallHits;
                case GameEvent.MazeCrash:return race.Maze.Reason==MazeEnd.DeadEnd?"DEAD END • BONUS OVER":race.Maze.Reason==MazeEnd.Walls?"5 WALL HITS • BONUS OVER":"TIME UP • BONUS OVER";
                case GameEvent.BreakerEnd:if(race.Entry!=null&&race.Entry.Maze)return race.BreakerWon?"ISLAND MAZE CLEAR • +"+race.Maze.Score+" • "+RaceSimulation.BonusRepair+"% REPAIR":"ISLAND MAZE • BONUS ENDED";var b=race.Breaker;return race.BreakerWon?"TUNNEL BREAKER CLEAR • +"+b.Score+(b.Perfect?" • PERFECT":"")+" • "+(race.BreakerReward=="repair"?RaceSimulation.BonusRepair+"% REPAIR":"FIRE BOOST"):"BONUS ENDED • "+(race.BreakerResult==BreakerEnd.Hits?"3 SHOTS HIT":race.BreakerResult==BreakerEnd.Exit?"TUNNEL EXIT":"TIME UP");
                case GameEvent.SpaceCollision:return "SPACE BATTLE INCOMPLETE • BACK TO THE ROAD";
                case GameEvent.SpaceMiss:return null;
                case GameEvent.SpaceRepair:return "SPACE BATTLE COMPLETE • "+RaceSimulation.BonusRepair+"% REPAIR";
                default:return null;
            }
        }
        private void UpdateGhostRuntime(float dt)
        {
            if(race.IsDemo){race.GhostVisible=false;return;}
            ghostSampleTimer+=dt;
            if(ghostSampleTimer>=GhostSampleStep)
            {
                ghostSampleTimer=0;
                activeGhostSamples.Add(new GhostSample{Time=race.RealElapsed,Distance=race.Distance,Lateral=race.Lateral,Branch=race.Branch});
            }
            if(loadedGhost?.Samples==null||loadedGhost.Samples.Length<2){race.GhostVisible=false;race.GhostDeltaSeconds=0;return;}
            var sample=SampleGhost(race.RealElapsed,loadedGhost.Samples);
            race.GhostVisible=sample.HasValue;
            if(sample.HasValue)
            {
                race.GhostDistance=sample.Value.Distance;
                race.GhostLateral=sample.Value.Lateral;
                race.GhostBranch=sample.Value.Branch;
                var ahead=sample.Value.Distance-race.Distance;
                var speed=Mathf.Max(.1f,Mathf.Min(race.Speed,25)*.5525f*race.Drive);
                race.GhostDeltaSeconds=-ahead/speed;
            }
            else race.GhostDeltaSeconds=0;
        }
        private static GhostSample? SampleGhost(float elapsed,GhostSample[] samples)
        {
            if(samples==null||samples.Length==0)return null;
            if(elapsed<=samples[0].Time)return samples[0];
            for(var i=1;i<samples.Length;i++)
            {
                if(elapsed>samples[i].Time)continue;
                var a=samples[i-1];var b=samples[i];
                var span=Mathf.Max(.001f,b.Time-a.Time);
                var t=Mathf.Clamp01((elapsed-a.Time)/span);
                return new GhostSample
                {
                    Time=elapsed,
                    Distance=Mathf.Lerp(a.Distance,b.Distance,t),
                    Lateral=Mathf.Lerp(a.Lateral,b.Lateral,t),
                    Branch=t<.5f?a.Branch:b.Branch
                };
            }
            return null;
        }
        private void PrepareGhost(int level,int seed)
        {
            ghostSampleTimer=0;
            activeGhostSamples.Clear();
            loadedGhost=FindGhost(level,seed);
            race.GhostVisible=false;
            race.GhostDeltaSeconds=0;
        }
        private GhostRun FindGhost(int level,int seed)
        {
            try
            {
                var json=PlayerPrefs.GetString(GhostKey,string.Empty);
                if(string.IsNullOrEmpty(json))return null;
                var store=JsonUtility.FromJson<GhostStore>(json);
                if(store?.Runs==null)return null;
                foreach(var run in store.Runs)if(run!=null&&run.Level==level&&run.Seed==seed&&run.Samples!=null&&run.Samples.Length>1)return run;
            }
            catch(Exception exception){Debug.LogWarning("Ghost load failed: "+exception.Message);}
            return null;
        }
        private void SaveGhostIfBest()
        {
            if(race.IsDemo||race.State!=RaceState.Complete||activeGhostSamples.Count<2)return;
            var run=new GhostRun{Level=race.Level,Seed=activeSeed,Finish=race.FinishTime,Samples=activeGhostSamples.ToArray()};
            try
            {
                var json=PlayerPrefs.GetString(GhostKey,string.Empty);
                var store=string.IsNullOrEmpty(json)?new GhostStore{Runs=new GhostRun[0]}:JsonUtility.FromJson<GhostStore>(json);
                if(store==null||store.Runs==null)store=new GhostStore{Runs=new GhostRun[0]};
                var runs=new List<GhostRun>(store.Runs);
                var index=runs.FindIndex(existing=>existing!=null&&existing.Level==run.Level&&existing.Seed==run.Seed);
                if(index>=0&&runs[index].Finish<=run.Finish)return;
                if(index>=0)runs[index]=run;else runs.Add(run);
                store.Runs=runs.ToArray();
                PlayerPrefs.SetString(GhostKey,JsonUtility.ToJson(store));
                PlayerPrefs.Save();
            }
            catch(Exception exception){Debug.LogWarning("Ghost save failed: "+exception.Message);}
        }
        private void AdvanceEndless()
        {
            SaveGhostIfBest();
            endlessStage++;
            var stageSeed=activeSeed+endlessStage*97;
            var minLevel=Mathf.Clamp(1+endlessStage/2,1,TrackData.CircuitCount);
            var span=TrackData.CircuitCount-minLevel+1;
            var next=minLevel+Mathf.Abs(stageSeed)%Mathf.Max(1,span);
            BeginRun(next,RaceMode.Endless,stageSeed);
        }
        private RaceInput ReadInput()
        {
            var k=UnityEngine.InputSystem.Keyboard.current;var steering=0f;var accelerate=false;var brake=false;var fire=false;select=back=menu=camera=previewKey=debugKey=recenter=false;level=vertical=0;
            if(k!=null){steering=(k.rightArrowKey.isPressed||k.pKey.isPressed?1:0)-(k.leftArrowKey.isPressed||k.oKey.isPressed?1:0);accelerate=k.upArrowKey.isPressed||k.qKey.isPressed;brake=k.downArrowKey.isPressed||k.aKey.isPressed;fire=k.spaceKey.isPressed;select=k.enterKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame;back=k.escapeKey.wasPressedThisFrame;menu=k.escapeKey.wasPressedThisFrame;camera=k.cKey.wasPressedThisFrame;previewKey=k.pKey.wasPressedThisFrame;debugKey=k.bKey.wasPressedThisFrame;recenter=k.rKey.wasPressedThisFrame;if(k.rightArrowKey.wasPressedThisFrame)level=1;if(k.leftArrowKey.wasPressedThisFrame)level=-1;if(k.downArrowKey.wasPressedThisFrame)vertical=1;if(k.upArrowKey.wasPressedThisFrame)vertical=-1;if(k.tabKey.wasPressedThisFrame&&Application.isEditor)allLevels=!allLevels;if(k.f1Key.wasPressedThisFrame&&Application.isEditor)debug=!debug;}
            bool primaryHeld=primaryAction.IsPressed(),secondaryHeld=false,menuHeld=false;
            var gamepadA=false;var gamepadB=false;var questA=false;var questB=false;var leftSecondary=false;var rightSecondary=false;var gamepadCamera=false;
            var gamepad=UnityEngine.InputSystem.Gamepad.current;
            if(gamepad!=null)
            {
                steering=gamepad.leftStick.ReadValue().x;accelerate|=gamepad.rightTrigger.isPressed;brake|=gamepad.leftTrigger.isPressed;
                gamepadA=gamepad.buttonSouth.isPressed;gamepadB=gamepad.buttonEast.isPressed;gamepadCamera=gamepad.buttonWest.isPressed;
                primaryHeld|=gamepadA;secondaryHeld|=gamepadB;menuHeld|=gamepad.startButton.isPressed;
                if(gamepad.dpad.left.wasPressedThisFrame)level=-1;if(gamepad.dpad.right.wasPressedThisFrame)level=1;
                if(gamepad.dpad.up.wasPressedThisFrame)vertical=-1;if(gamepad.dpad.down.wasPressedThisFrame)vertical=1;
            }
            for(var i=0;i<2;i++){var node=i==0?XRNode.LeftHand:XRNode.RightHand;InputDevices.GetDevicesAtXRNode(node,controllers);connected[i]=controllers.Count>0&&controllers[0].isValid;foreach(var c in controllers){if(c.TryGetFeatureValue(CommonUsages.primary2DAxis,out var stick)){var steer=i==(leftHand?1:0);if(steer){steering=Mathf.Abs(stick.x)<.1f ? 0 : stick.x;if(Mathf.Abs(stick.y)>.7f&&!prevStick)vertical=stick.y>0?-1:1;if(Mathf.Abs(stick.x)>.7f&&!prevStick)level=stick.x>0?1:-1;prevStick=Mathf.Max(Mathf.Abs(stick.y),Mathf.Abs(stick.x))>.7f;}}
                if(c.TryGetFeatureValue(CommonUsages.triggerButton,out var trigger)){if(i==(leftHand?1:0))accelerate=trigger;else brake=trigger;}
                var primary=c.TryGetFeatureValue(CommonUsages.primaryButton,out var a)&&a;
                var secondary=c.TryGetFeatureValue(CommonUsages.secondaryButton,out var b)&&b;
                primaryHeld|=primary;secondaryHeld|=secondary;
                if(i==0)leftSecondary|=secondary;else rightSecondary|=secondary;
                if(i==1){questA|=primary;questB|=secondary;}
                if(c.TryGetFeatureValue(CommonUsages.menuButton,out var m))menuHeld|=m;}}
            fire|=primaryHeld || primaryAction.WasPressedThisFrame();
            if(waitForFireRelease)
            {
                waitForFireRelease=fire;
                fire=false;
            }
            var aPressed=primaryHeld&&!prevSelect;var bPressed=secondaryHeld&&!prevBack;
            var courseMenu=!running&&(screen==Screen.Home||screen==Screen.Levels||screen==Screen.Preview);
            var heldA=questA||gamepadA;var heldB=questB||gamepadB;
            var (confirm,cancel,unlock)=menuState.CourseButtons(courseMenu,
                heldA,heldB, aPressed,bPressed,Time.unscaledTime,questA&&questB||gamepadA&&gamepadB);
            if(unlock)
            {
                allLevels=true;
                if(screen==Screen.Home)HomeAction(2);
            }
            var rightBack=rightSecondary||gamepadB;
            select|=confirm;back|=running?rightBack&&!prevRightBack:cancel;camera|=gamepadCamera&&!prevGamepadCamera||leftSecondary&&!prevLeftSecondary;menu|=menuHeld&&!prevMenu;
            prevSelect=primaryHeld;prevBack=secondaryHeld;prevMenu=menuHeld;
            prevLeftSecondary=leftSecondary;prevRightBack=rightBack;prevGamepadCamera=gamepadCamera;
            var bothConnected=connected[0]&&connected[1];
            if(XRSettings.enabled&&running&&lastConnected&&!bothConnected)PauseRace();
            lastConnected=bothConnected;
            if(running&&menu&&!settingsFromPause)back=false;
            if(running&&!race.Paused&&fire&&select)select=false;
            return new RaceInput(steering,accelerate,brake,fire,select,back,camera,recenter);
        }
        private bool select,back,menu,camera,previewKey,debugKey,recenter,prevLeftSecondary,prevRightBack,prevGamepadCamera;private int level,vertical;
        private void BeginResult()
        {
            submitted=false;initialCursor=0;result.Reset();result.Tick(0,race,board);
            if(race.State==RaceState.Complete){var final=Progression.IsLast(race.Level);audio.Complete(final);hud.Celebrate(final,menuState.Quality);}
        }
        private void EnterInitials()
        {
            if(back){ClosePrompt();return;}
            if(board.Consent==true)
            {
                if(level!=0){var i=Glyphs.IndexOf(initials[initialCursor]);initials[initialCursor]=Glyphs[(i+level+Glyphs.Length)%Glyphs.Length];}
                if(vertical!=0)initialCursor=(initialCursor+vertical+3)%3;
                if(select){if(initialCursor<2)initialCursor++;else SaveResult();}
                return;
            }
            if(level!=0||vertical!=0)result.PromptSelection=Mathf.Clamp(result.PromptSelection+(level!=0?level:vertical),0,2);
            if(select){if(result.PromptSelection==0)AllowResult();else if(result.PromptSelection==1)DenyResult();else ClosePrompt();}
        }
        private static string Assists(Assist a)=>a.ToString().ToUpperInvariant();
        private void DetailMenu()
        {
            if(running)return;
            if(screen==Screen.Leaderboard)
            {
                var body="";if(board.Consent==true){for(var i=0;i<board.Entries.Count;i++){var e=board.Entries[i];body+=(i+1).ToString("D2")+"  "+e.Initials+"  "+e.Score.ToString("N0").PadLeft(11)+"   LV "+e.Level.ToString("D2")+"   "+e.Date+"\n";}if(board.Entries.Count==0)body="NO SCORES YET";}
                else body="SCORES ARE KEPT ONLY ON THIS HEADSET.\nTHREE INITIALS, SCORE, LEVEL AND DATE.\nNO ACCOUNTS • NO NETWORK • REVOKE ANY TIME";
                hud.SetMenuText("LEADERBOARD",board.Consent==true?"LOCAL TOP 10":"LOCAL ONLY / CONSENT REQUIRED",board.Consent==true?"ENTER: REVOKE & DELETE":"ENTER: ALLOW LOCAL SCORES",body+(board.LastError.Length>0?"\n"+board.LastError:""),"B / ESC: BACK");
            }
        }
    }
}
