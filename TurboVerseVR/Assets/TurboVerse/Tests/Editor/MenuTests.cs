using NUnit.Framework;
using TurboVerse;
using UnityEngine;
using UnityEngine.UI;

public sealed class MenuTests
{
    [Test]
    public void LoadingOverlayShowsLevelStageAndPercentageWithoutTheMenu()
    {
        var go=new GameObject("Loading HUD");
        try
        {
            var hud=go.AddComponent<ArcadeHud>();hud.Build(Camera.main??new GameObject("Camera",typeof(Camera)).GetComponent<Camera>(),go.transform);
            var root=go.transform.Find("Arcade HUD");
            var loading=root.Find("Level loading");
            Assert.IsFalse(loading.gameObject.activeSelf);
            hud.Home(new ArcadeMenuState(),1,1,false,false);
            hud.Loading(true,3,.75f,"COMPILING SHADERS");
            Assert.IsTrue(loading.gameObject.activeSelf);
            Assert.IsFalse(root.Find("Front menu").gameObject.activeSelf);
            Assert.AreEqual("LOADING LEVEL 3",loading.Find("Loading title").GetComponent<Text>().text);
            Assert.AreEqual("COMPILING SHADERS",loading.Find("Loading detail").GetComponent<Text>().text);
            Assert.AreEqual("75%",loading.Find("Loading percent").GetComponent<Text>().text);
            Assert.AreEqual(.75f,loading.Find("Loading track/Loading fill").GetComponent<Image>().fillAmount);
            hud.Loading(false,3,1,"");
            Assert.IsFalse(loading.gameObject.activeSelf);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void LevelLoadingFinishesBeforeStartingTheQueuedRace()
    {
        var go=new GameObject("Loading race");
        try
        {
            var game=go.AddComponent<ArcadeGame>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(ArcadeGame).GetMethod("Awake",flags).Invoke(game,null);
            typeof(ArcadeGame).GetField("loading",flags).SetValue(game,true);
            typeof(ArcadeGame).GetField("loadingLevel",flags).SetValue(game,3);
            var started=false;
            typeof(ArcadeGame).GetField("loadingAction",flags).SetValue(game,(System.Action)(()=>started=true));
            var steps=(System.Collections.IEnumerator)typeof(ArcadeGame).GetMethod("LoadLevel",flags).Invoke(game,new object[]{3});
            Assert.IsTrue(steps.MoveNext());Assert.IsFalse(started);
            Assert.IsTrue(steps.MoveNext());Assert.IsFalse(started);
            Assert.IsTrue(steps.MoveNext());Assert.IsFalse(started);
            Assert.IsTrue(steps.MoveNext());Assert.IsFalse(started);
            while(steps.MoveNext()){}
            Assert.IsTrue(started);
            Assert.IsFalse((bool)typeof(ArcadeGame).GetField("loading",flags).GetValue(game));
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void IdleMenuStartsAtThirtySecondsAndPanelsSuppressIt()
    {
        var state=new ArcadeMenuState();
        Assert.IsFalse(state.Tick(29,true,false,false));Assert.AreEqual(1,state.IdleRemaining);
        Assert.IsFalse(state.Tick(1,true,false,true));Assert.AreEqual(30,state.IdleRemaining);
        Assert.IsFalse(state.Tick(50,false,false,false));Assert.IsFalse(state.Tick(50,true,true,false));
        Assert.IsTrue(state.Tick(30,true,false,false));Assert.AreEqual(0,state.IdleRemaining);
        state.ResetIdle();Assert.AreEqual(30,state.IdleRemaining);
    }
    [Test]
    public void DemoNeverRepeatsThePreviousLevelOrCamera()
    {
        var state=new ArcadeMenuState();
        for(var i=1;i<=20;i++)
        {
            state.LastDemo=i;Assert.AreNotEqual(i,state.NextDemo(i-1));Assert.That(state.NextDemo(i-1),Is.InRange(1,20));
        }
        for(var i=0;i<5;i++){state.LastCamera=ArcadeMenuState.CameraOrder[i];Assert.AreNotEqual(state.LastCamera,state.NextCamera(i));}
        state.Quality=QualityPreset.Medium;
        for(var i=0;i<4;i++){state.LastCamera=ArcadeMenuState.FrontCamera;Assert.AreNotEqual(ArcadeMenuState.OverheadCamera,state.NextCamera(i));}
        state.BeginDemo(12,2);Assert.AreEqual(12,state.LastDemo);Assert.AreEqual(2,state.LastCamera);Assert.AreEqual(0,state.Idle);
        var race=new RaceSimulation();race.Start(4,RaceMode.AttractDemo,1);race.ApplyDamage(100);
        Assert.AreEqual(0,race.Damage);Assert.AreEqual(RaceState.Playing,race.State);
    }
    [Test]
    public void CameraCycleVisitsEveryCameraInOrderAndWraps()
    {
        var order=ArcadeMenuState.CameraOrder;
        CollectionAssert.AreEqual(new[]{"OVERHEAD","CHASE","CLOSE","IN-CAR","FRONT"},System.Array.ConvertAll(order,ArcadeMenuState.CameraName));
        for(var i=0;i<order.Length;i++)Assert.AreEqual(order[(i+1)%order.Length],ArcadeMenuState.CycleCamera(order[i]));
        Assert.AreEqual(ArcadeMenuState.OverheadCamera,ArcadeMenuState.CycleCamera(99),"An unknown saved camera recovers");
        Assert.AreEqual(ArcadeMenuState.CloseCamera,ArcadeMenuState.MigrateCamera(ArcadeMenuState.CockpitCamera,false));
        Assert.AreEqual(ArcadeMenuState.CockpitCamera,ArcadeMenuState.MigrateCamera(ArcadeMenuState.CockpitCamera,true));
    }
    [Test]
    public void QualityUsesTheCorrectHeadsetAndRefreshAndCannotSelectUltraOnQuest2()
    {
        Assert.AreEqual(QualityPreset.Medium,ArcadeMenuState.DefaultQuality(QuestTier.Quest2));
        Assert.AreEqual(QualityPreset.High,ArcadeMenuState.DefaultQuality(QuestTier.Quest3));
        Assert.IsTrue(ArcadeMenuState.QualityAvailable(QualityPreset.Medium,QuestTier.Quest2));
        Assert.IsFalse(ArcadeMenuState.QualityAvailable(QualityPreset.High,QuestTier.Quest2));
        Assert.IsFalse(ArcadeMenuState.QualityAvailable(QualityPreset.Ultra,QuestTier.Quest3S));
        Assert.IsTrue(ArcadeMenuState.QualityAvailable(QualityPreset.Ultra,QuestTier.Quest3));
        Assert.AreEqual(QualityPreset.Medium,ArcadeMenuState.ChangeQuality(QualityPreset.Medium,1,QuestTier.Quest2));
        Assert.AreEqual(QualityPreset.Ultra,ArcadeMenuState.ChangeQuality(QualityPreset.High,1,QuestTier.Quest3));
        Assert.AreEqual("QUEST 3  /  120 HZ",ArcadeMenuState.QualityHint(QualityPreset.Ultra));
        QuestPerformance.Apply(QualityPreset.Ultra,QuestTier.Quest3);
        Assert.AreEqual(120,Application.targetFrameRate);
        QuestPerformance.Apply(QualityPreset.Medium,QuestTier.Quest2);
        Assert.AreEqual(72,Application.targetFrameRate);
        QuestPerformance.Apply(QualityPreset.High,QuestTier.Quest3);
        Assert.AreEqual(90,Application.targetFrameRate);
    }
    [Test]
    public void CourseNavigationMatchesTheGridAndSkipsLockedPlay()
    {
        Assert.AreEqual(7,ArcadeMenuState.MoveLevel(7,1,0));
        Assert.AreEqual(21,ArcadeMenuState.MoveLevel(5,1,0));
        Assert.AreEqual(14,ArcadeMenuState.MoveLevel(7,0,1));
        Assert.AreEqual(20,ArcadeMenuState.MoveLevel(14,0,1));
        Assert.AreEqual(13,ArcadeMenuState.MoveLevel(20,0,-1));
        Assert.AreEqual(2,ArcadeMenuState.MovePreview(0,0,-1,true));
        Assert.AreEqual(1,ArcadeMenuState.MovePreview(2,0,1,false));
        Assert.AreEqual(1,ArcadeMenuState.MovePreview(1,-1,0,false));
        Assert.IsFalse(new ArcadeMenuState().CanPlay(5,1,false));
        Assert.IsTrue(new ArcadeMenuState().CanPlay(5,1,true));
        Assert.IsFalse(new ArcadeMenuState().CanPlay(21,5,false));
        Assert.IsTrue(new ArcadeMenuState().CanPlay(21,6,false));
        Assert.IsFalse(new ArcadeMenuState().CanPlay(6,6,false));
    }
    [Test]
    public void CourseUnlockConsumesBothButtonsIncludingNearSimultaneousPresses()
    {
        var state=new ArcadeMenuState();
        Assert.AreEqual((false,false,false),state.CourseButtons(true,false,true,false,true,1,false));
        Assert.AreEqual((false,false,true),state.CourseButtons(true,true,true,true,false,1.08f,true));
        Assert.AreEqual((false,false,false),state.CourseButtons(true,true,true,false,false,1.3f,true));
        Assert.AreEqual((false,false,false),state.CourseButtons(true,true,false,false,false,1.4f,false));
        Assert.AreEqual((false,false,false),state.CourseButtons(true,false,false,false,false,1.5f,false));
        Assert.AreEqual((false,false,false),state.CourseButtons(true,true,false,true,false,2,false));
        Assert.AreEqual((true,false,false),state.CourseButtons(true,false,false,false,false,2.15f,false));
        Assert.AreEqual((true,true,false),state.CourseButtons(false,true,true,true,true,3,true));
    }
    [Test]
    public void FirstScreenHasOriginalLogoRaceSettingsLeaderboardAndTwentyCourseCards()
    {
        var go=new GameObject("Front menu test");
        try
        {
            var hud=go.AddComponent<ArcadeHud>();hud.Build(Camera.main??new GameObject("Camera",typeof(Camera)).GetComponent<Camera>(),go.transform);
            var race=new RaceSimulation();race.Start(1);
            var state=new ArcadeMenuState();
            hud.Home(state,1,1,false,false);
            var front=go.transform.Find("Arcade HUD/Front menu");
            var logo=front.Find("Home/Supplied Turbo Verse logo").GetComponent<Image>();
            Assert.AreEqual("TurboVerseLogo",logo.sprite.texture.name);
            var chosen=0;hud.BindMenu(i=>{},i=>chosen=i,i=>{});
            Assert.IsNotNull(front.Find("Home/Race").GetComponent<Button>());
            Assert.IsNotNull(front.Find("Home/Daily").GetComponent<Button>());
            Assert.IsNotNull(front.Find("Home/Endless").GetComponent<Button>());
            Assert.IsTrue(front.Find("Home/Checkered flag").gameObject.activeSelf);
            Assert.AreEqual("LEVEL 1/20  /  OPEN ROAD  /  FROST FOREST",front.Find("Home/Home level").GetComponent<Text>().text);
            hud.Levels(1,1,false);
            Assert.IsTrue(front.Find("Levels").gameObject.activeSelf);
            Assert.IsFalse(front.Find("Home").gameObject.activeSelf);
            Assert.IsEmpty(front.Find("Levels/Level 1/Course status 1").GetComponent<Text>().text);
            Assert.AreEqual("PLAY LOCKED",front.Find("Levels/Level 22/Course status 22").GetComponent<Text>().text);
            for(var i=1;i<=Progression.Count;i++)
            {
                var card=front.Find("Levels/Level "+i);
                var map=card.Find("Course preview "+i).GetComponent<Graphic>();
                Assert.IsFalse(map.raycastTarget);
                Assert.Greater(map.rectTransform.anchoredPosition.y,0);
                Assert.IsTrue(card.GetComponent<Button>().interactable);
            }
            front.Find("Levels/Level 22").GetComponent<Button>().onClick.Invoke();Assert.AreEqual(20,chosen);
            front.Find("Levels/Level 6").GetComponent<Button>().onClick.Invoke();Assert.AreEqual(Progression.DragOne,chosen);
            Assert.AreEqual("DRAG x10 • AIRFIELD",front.Find("Levels/Level 6/Course number 6").GetComponent<Text>().text);
            hud.Levels(20,1,true);
            Assert.IsEmpty(front.Find("Levels/Level 22/Course status 22").GetComponent<Text>().text);
            Assert.AreEqual("ALL COURSES UNLOCKED",front.Find("Levels/Selector unlock").GetComponent<Text>().text);
            hud.Options(state,QuestTier.Quest3,race);
            var back=false;hud.BindOptionsBack(()=>back=true);
            front.Find("Options/Options back button").GetComponent<Button>().onClick.Invoke();Assert.IsTrue(back);
            Assert.AreEqual("QUALITY",front.Find("Options/Option 3/Option label 3").GetComponent<Text>().text);
            Assert.IsNotNull(front.Find("Options/Option 4"));
            Assert.AreEqual("SPEED UNITS",front.Find("Options/Option 6/Option label 6").GetComponent<Text>().text);
            Assert.AreEqual("MPH",front.Find("Options/Option 6/Option value 6").GetComponent<Text>().text);
            state.Kph=true;hud.Options(state,QuestTier.Quest3,race);
            Assert.AreEqual("KPH",front.Find("Options/Option 6/Option value 6").GetComponent<Text>().text);
            Assert.IsNotNull(front.Find("Options/Option 9"));
            Assert.AreEqual("MUSIC VOLUME",front.Find("Options/Option 9/Option label 9").GetComponent<Text>().text);
            Assert.AreEqual("INTRO VOLUME",front.Find("Options/Option 10/Option label 10").GetComponent<Text>().text);
            Assert.AreEqual("EFFECTS VOLUME",front.Find("Options/Option 11/Option label 11").GetComponent<Text>().text);
            hud.PreviewLevel(3);
            Assert.IsTrue(front.Find("Preview").gameObject.activeSelf);
            Assert.AreEqual("3 • LIFT OFF",front.Find("Preview/Preview title").GetComponent<Text>().text);
            Assert.That(front.Find("Preview/Map features").GetComponent<Text>().text,Does.Contain("ISLAND MAZE"));
            var overview=front.Find("Preview/Preview course").GetComponent<Graphic>();
            Assert.Greater(overview.rectTransform.rect.width,1200);
            Canvas.ForceUpdateCanvases();
            Assert.Greater(overview.canvasRenderer.GetMesh().vertexCount,100);
            hud.PreviewLevel(3,1);
            Assert.IsTrue(front.Find("Preview/Preview demo").GetComponent<Outline>().enabled);
            Assert.IsFalse(front.Find("Preview/Play level").GetComponent<Outline>().enabled);
            hud.PreviewLevel(4,1,false);
            Assert.That(front.Find("Preview/Map features").GetComponent<Text>().text,Does.Contain("SPACE BATTLE"));
            Assert.IsFalse(front.Find("Preview/Play level").GetComponent<Button>().interactable);
            Assert.IsTrue(front.Find("Preview/Preview demo").GetComponent<Button>().interactable);
            hud.PreviewLevel(4,0,true,true);
            Assert.IsTrue(front.Find("Preview/Play level").GetComponent<Button>().interactable);
            Assert.IsTrue(front.Find("Preview/Preview unlock").gameObject.activeSelf);
            hud.UpdateHud(race,true,true,false,3,"");
            hud.ShowMenu(true,false,false,false,false,false,false,3,0,0,false,1,false,false,false,QuestTier.Quest3,"","");
            Assert.IsTrue(go.transform.Find("Arcade HUD/Menu").gameObject.activeSelf);
            Assert.IsTrue(go.transform.Find("Arcade HUD/Menu/Resume race").gameObject.activeSelf);
            Assert.IsTrue(go.transform.Find("Arcade HUD/Menu/Exit race").gameObject.activeSelf);
            Assert.IsTrue(go.transform.Find("Arcade HUD/Menu/Pause settings").gameObject.activeSelf);
            hud.PauseSelection(1);
            Assert.IsTrue(go.transform.Find("Arcade HUD/Menu/Exit race").GetComponent<Outline>().enabled);
            Assert.IsFalse(go.transform.Find("Arcade HUD/Menu/Resume race").GetComponent<Outline>().enabled);
            hud.PauseSelection(2);
            Assert.IsTrue(go.transform.Find("Arcade HUD/Menu/Pause settings").GetComponent<Outline>().enabled);
            var opened=false;hud.BindPause(()=>{},()=>{},()=>opened=true,()=>{});
            go.transform.Find("Arcade HUD/Menu/Pause settings").GetComponent<Button>().onClick.Invoke();Assert.IsTrue(opened);
        }
        finally{Object.DestroyImmediate(go);}
    }
    [Test]
    public void NativeIntroIsNonLoopingAndSeparateFromRaceAudio()
    {
        var go=new GameObject("Audio test");
        try
        {
            var audio=go.AddComponent<ArcadeAudio>();audio.Build();
            var source=go.GetComponents<AudioSource>()[0];
            var effects=go.GetComponents<AudioSource>()[1];
            Assert.AreEqual(.45f,audio.IntroVolume);Assert.AreEqual(.45f,audio.MusicVolume);Assert.AreEqual(.7f,audio.EffectsVolume);
            Assert.AreEqual("Turbo Accelerator",source.clip.name);
            Assert.IsFalse(source.loop);
            Assert.That(audio.IntroLength,Is.InRange(28f,30f));
            audio.MuteIntro();Assert.IsTrue(audio.IntroMuted);audio.EnableIntro();Assert.IsFalse(audio.IntroMuted);
            audio.MuteIntro();audio.EffectsVolume=.5f;audio.ApplyVolumes();Assert.AreEqual(0,source.volume);Assert.AreEqual(.5f,effects.volume);
            audio.IntroVolume=.25f;audio.MusicVolume=.5f;audio.ApplyVolumes();
            Assert.AreEqual(0,source.volume);Assert.AreEqual(.5f,effects.volume);
            audio.EnableIntro();
            Assert.AreEqual(.25f,source.volume);
            audio.PlayRace(4);
            Assert.AreEqual("First Tracks-2",source.clip.name);Assert.IsTrue(source.loop);
            Assert.AreEqual(.5f,source.volume);Assert.AreEqual(.5f,effects.volume);
            audio.PlayIntro();Assert.AreEqual("Turbo Accelerator",source.clip.name);Assert.IsFalse(source.loop);
            for(var level=1;level<=20;level++)
            {
                audio.PlayRace(level);
                var group=level<=5?"First":level<=10?"Middle":level<=15?"Nearing End":"Final";
                Assert.AreEqual(group+" Tracks"+(level%2==0?"-2":""),source.clip.name);
                Assert.AreEqual(string.Empty,audio.LastError);
            }
        }
        finally{Object.DestroyImmediate(go);}
    }
    [TestCase(2,"Funnel")]
    [TestCase(3,"Puzzle")]
    [TestCase(4,"Shoot em up")]
    public void MiniGameMusicCrossfadesAndResumesTheRaceTrack(int level,string track)
    {
        var go=new GameObject("Mini music");
        try
        {
            var audio=go.AddComponent<ArcadeAudio>();audio.Build();audio.PlayRace(level);
            audio.MusicVolume=.6f;audio.ApplyVolumes();
            var sources=go.GetComponents<AudioSource>();var main=sources[0];var bonus=sources[2];
            var raceTrack=main.clip.name;main.time=2;
            audio.EnterBonus(TrackSchedule.Get(level).Entry);
            Assert.AreEqual(track,audio.CurrentTrack);Assert.AreEqual(track,bonus.clip.name);
            Assert.IsTrue(bonus.loop);Assert.AreEqual(.6f,main.volume,.001f);Assert.AreEqual(0,bonus.volume,.001f);
            audio.Tick(ArcadeAudio.BonusFadeDuration*.5f);
            Assert.AreEqual(.3f,main.volume,.001f);Assert.AreEqual(.3f,bonus.volume,.001f);
            audio.MusicVolume=.4f;audio.ApplyVolumes();
            Assert.AreEqual(.2f,main.volume,.001f);Assert.AreEqual(.2f,bonus.volume,.001f);
            audio.Pause(true);audio.Tick(ArcadeAudio.BonusFadeDuration);
            Assert.AreEqual(.5f,audio.BonusMix,.001f);
            audio.Pause(false);audio.Tick(ArcadeAudio.BonusFadeDuration);
            Assert.AreEqual(1,audio.BonusMix,.001f);Assert.AreEqual(0,main.volume,.001f);Assert.AreEqual(.4f,bonus.volume,.001f);
            Assert.AreEqual(2,main.time,.2f);
            audio.ExitBonus();
            Assert.AreEqual(raceTrack,audio.CurrentTrack);
            audio.Tick(ArcadeAudio.BonusFadeDuration*.5f);
            Assert.AreEqual(.2f,main.volume,.001f);Assert.AreEqual(.2f,bonus.volume,.001f);
            audio.Tick(ArcadeAudio.BonusFadeDuration);
            Assert.AreEqual(0,audio.BonusMix,.001f);Assert.AreEqual(.4f,main.volume,.001f);
            Assert.IsNull(bonus.clip);Assert.AreEqual(2,main.time,.2f);
        }
        finally{Object.DestroyImmediate(go);}
    }
    [TestCase(2,RacePhase.TunnelBreaker,"Funnel")]
    [TestCase(3,RacePhase.Maze,"Puzzle")]
    [TestCase(4,RacePhase.SpaceBattle,"Shoot em up")]
    public void MiniGameMusicStartsAtLaneCommitBeforeTheMiniGame(int level,RacePhase mini,string track)
    {
        var go=new GameObject("Mini music lane");
        try
        {
            var game=go.AddComponent<ArcadeGame>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(ArcadeGame).GetMethod("Awake",flags).Invoke(game,null);
            var race=(RaceSimulation)typeof(ArcadeGame).GetField("race",flags).GetValue(game);
            var audio=(ArcadeAudio)typeof(ArcadeGame).GetField("audio",flags).GetValue(game);
            race.Start(level,RaceMode.LevelPreviewDemo,7);audio.PlayRace(level);
            var raceTrack=audio.CurrentTrack;var entered=false;var started=false;
            for(var i=0;i<60*260&&!race.Finished;i++)
            {
                race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
                if(!entered&&race.Phase==RacePhase.EntryLane)
                {
                    entered=true;Assert.AreEqual(track,audio.CurrentTrack);
                    Assert.IsFalse(race.SpaceGame.Active);
                    Assert.AreEqual(BreakerPhase.Ready,race.Breaker.Phase);
                    Assert.AreEqual(MazePhase.Ready,race.Maze.Phase);
                }
                if(race.Phase==mini)started=true;
                if(started&&race.Phase==RacePhase.Road)
                {
                    Assert.AreEqual(raceTrack,audio.CurrentTrack);
                    break;
                }
            }
            Assert.IsTrue(entered);Assert.IsTrue(started);Assert.AreEqual(RacePhase.Road,race.Phase);
        }
        finally{Object.DestroyImmediate(go);}
    }
    [Test]
    public void SharedPausePathPausesTheSimulationAndRaceAudio()
    {
        var go=new GameObject("Pause audio test");
        try
        {
            var game=go.AddComponent<ArcadeGame>();
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(ArcadeGame).GetMethod("Awake",flags).Invoke(game,null);
            var race=(RaceSimulation)typeof(ArcadeGame).GetField("race",flags).GetValue(game);
            var audio=(ArcadeAudio)typeof(ArcadeGame).GetField("audio",flags).GetValue(game);
            race.Start(1);audio.PlayRace(1);
            typeof(ArcadeGame).GetMethod("PauseRace",flags).Invoke(game,null);
            Assert.IsTrue(race.Paused);Assert.IsTrue(audio.Paused);
            typeof(ArcadeGame).GetMethod("ResumePause",flags).Invoke(game,null);
            Assert.IsFalse(race.Paused);Assert.IsFalse(audio.Paused);
        }
        finally{Object.DestroyImmediate(go);}
    }
    [Test]
    public void GamepadBTogglesTheHudStartPausesAndXChangesCamera()
    {
        var keys=new[]{"turbo.camera","turbo.cameraV2","turbo.hud"};
        var saved=System.Array.ConvertAll(keys,k=>PlayerPrefs.HasKey(k)?PlayerPrefs.GetInt(k):(int?)null);
        var device=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
        var go=new GameObject("Race buttons");
        try
        {
            PlayerPrefs.SetInt("turbo.hud",1);
            var game=go.AddComponent<ArcadeGame>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            T Field<T>(string name)=>(T)typeof(ArcadeGame).GetField(name,flags).GetValue(game);
            typeof(ArcadeGame).GetMethod("Awake",flags).Invoke(game,null);
            var race=Field<RaceSimulation>("race");var audio=Field<ArcadeAudio>("audio");var hud=Field<ArcadeHud>("hud");
            typeof(ArcadeGame).GetField("running",flags).SetValue(game,true);
            race.Start(1,RaceMode.ExplicitLevel);audio.PlayRace(1);
            void Press(UnityEngine.InputSystem.LowLevel.GamepadButton button)
            {
                foreach(var state in new[]{new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(button),new UnityEngine.InputSystem.LowLevel.GamepadState()})
                {
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(device,state);
                    UnityEngine.InputSystem.InputSystem.Update();
                    typeof(ArcadeGame).GetMethod("Update",flags).Invoke(game,null);
                }
            }
            Press(UnityEngine.InputSystem.LowLevel.GamepadButton.East);
            Assert.IsFalse(race.Paused);Assert.IsFalse(hud.HudVisible);Assert.AreEqual(0,PlayerPrefs.GetInt("turbo.hud"));
            Press(UnityEngine.InputSystem.LowLevel.GamepadButton.East);
            Assert.IsTrue(hud.HudVisible);Assert.AreEqual(1,PlayerPrefs.GetInt("turbo.hud"));
            var camera=Field<int>("cameraMode");
            Press(UnityEngine.InputSystem.LowLevel.GamepadButton.West);
            Assert.AreEqual(ArcadeMenuState.CycleCamera(camera),Field<int>("cameraMode"));
            Assert.AreEqual(Field<int>("cameraMode")==ArcadeMenuState.CockpitCamera,hud.Cockpit);
            Press(UnityEngine.InputSystem.LowLevel.GamepadButton.Start);
            Assert.IsTrue(race.Paused);Assert.IsTrue(audio.Paused);
        }
        finally
        {
            Object.DestroyImmediate(go);
            UnityEngine.InputSystem.InputSystem.RemoveDevice(device);
            for(var i=0;i<keys.Length;i++){if(saved[i].HasValue)PlayerPrefs.SetInt(keys[i],saved[i].Value);else PlayerPrefs.DeleteKey(keys[i]);}
            PlayerPrefs.Save();
        }
    }
    [Test]
    public void AudioSettingsChangeAndPersistIndependently()
    {
        var keys=new[]{"turbo.music","turbo.intro","turbo.effects"};var old=new float[3];var had=new bool[3];
        for(var i=0;i<keys.Length;i++){had[i]=PlayerPrefs.HasKey(keys[i]);old[i]=PlayerPrefs.GetFloat(keys[i]);}
        var go=new GameObject("Audio settings test");
        try
        {
            var game=go.AddComponent<ArcadeGame>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(ArcadeGame).GetMethod("Awake",flags).Invoke(game,null);
            var state=(ArcadeMenuState)typeof(ArcadeGame).GetField("menuState",flags).GetValue(game);
            var audio=(ArcadeAudio)typeof(ArcadeGame).GetField("audio",flags).GetValue(game);
            var hud=(ArcadeHud)typeof(ArcadeGame).GetField("hud",flags).GetValue(game);
            audio.MusicVolume=.5f;audio.IntroVolume=.25f;audio.EffectsVolume=.75f;
            state.Option=ArcadeMenuState.MusicVolumeOption;typeof(ArcadeGame).GetMethod("ChangeSetting",flags).Invoke(game,new object[]{-1,false});
            Assert.AreEqual(.25f,audio.MusicVolume);Assert.AreEqual(.25f,state.MusicVolume);Assert.AreEqual(.25f,PlayerPrefs.GetFloat("turbo.music"));
            Assert.AreEqual(.25f,audio.IntroVolume);Assert.AreEqual(.75f,audio.EffectsVolume);
            state.Option=ArcadeMenuState.IntroVolumeOption;typeof(ArcadeGame).GetMethod("ChangeSetting",flags).Invoke(game,new object[]{1,false});
            Assert.AreEqual(.5f,audio.IntroVolume);Assert.AreEqual(.5f,state.IntroVolume);Assert.AreEqual(.75f,audio.EffectsVolume);
            state.Option=ArcadeMenuState.EffectsVolumeOption;typeof(ArcadeGame).GetMethod("ChangeSetting",flags).Invoke(game,new object[]{-1,false});
            Assert.AreEqual(.5f,audio.EffectsVolume);Assert.AreEqual(.5f,state.EffectsVolume);Assert.AreEqual(.5f,PlayerPrefs.GetFloat("turbo.effects"));
            Assert.AreEqual(.25f,audio.MusicVolume);Assert.AreEqual(.5f,audio.IntroVolume);
            var front=System.Array.Find(go.GetComponentsInChildren<Canvas>(true),c=>c.name=="Arcade HUD").transform.Find("Front menu/Options");
            front.Find("Option 11/Volume down 11").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(.25f,audio.EffectsVolume);
            front.Find("Option 11/Volume up 11").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(.5f,audio.EffectsVolume);
            Assert.AreEqual(ArcadeMenuState.EffectsVolumeOption,state.Option);
            Assert.IsNotNull(front.Find("Option 11/Volume up 11/Volume up 11 icon horizontal"));
            Assert.IsNotNull(front.Find("Option 11/Volume up 11/Volume up 11 icon vertical"));
            hud.Options(state,QuestTier.Quest3,(RaceSimulation)typeof(ArcadeGame).GetField("race",flags).GetValue(game));
            Assert.AreEqual("50%",front.Find("Option 11/Option value 11").GetComponent<Text>().text);
        }
        finally
        {
            Object.DestroyImmediate(go);
            for(var i=0;i<keys.Length;i++){if(had[i])PlayerPrefs.SetFloat(keys[i],old[i]);else PlayerPrefs.DeleteKey(keys[i]);}
            PlayerPrefs.Save();
        }
    }
    [Test]
    public void CombatCanBeSwitchedOffAndResetTurnsItBackOn()
    {
        var had=PlayerPrefs.HasKey("turbo.combat");var old=PlayerPrefs.GetInt("turbo.combat");
        var hadAcceleration=PlayerPrefs.HasKey("turbo.accel");var oldAcceleration=PlayerPrefs.GetInt("turbo.accel");
        PlayerPrefs.DeleteKey("turbo.combat");
        PlayerPrefs.SetInt("turbo.accel",(int)Assist.High);
        var go=new GameObject("Combat setting test");
        try
        {
            var game=go.AddComponent<ArcadeGame>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            typeof(ArcadeGame).GetMethod("Awake",flags).Invoke(game,null);
            var state=(ArcadeMenuState)typeof(ArcadeGame).GetField("menuState",flags).GetValue(game);
            var race=(RaceSimulation)typeof(ArcadeGame).GetField("race",flags).GetValue(game);
            var hud=(ArcadeHud)typeof(ArcadeGame).GetField("hud",flags).GetValue(game);
            Assert.AreEqual(Assist.Off,race.AccelerationAssist);
            Assert.IsFalse(PlayerPrefs.HasKey("turbo.accel"));
            Assert.IsTrue(race.CombatEnabled,"On unless the player turns it off");
            state.Option=ArcadeMenuState.CombatOption;
            typeof(ArcadeGame).GetMethod("ChangeSetting",flags).Invoke(game,new object[]{1,false});
            Assert.IsFalse(race.CombatEnabled);Assert.AreEqual(0,PlayerPrefs.GetInt("turbo.combat",1));
            hud.Options(state,QuestTier.Quest3,race);
            var front=System.Array.Find(go.GetComponentsInChildren<Canvas>(true),c=>c.name=="Arcade HUD").transform.Find("Front menu/Options");
            Assert.AreEqual("COMBAT",front.Find("Option 12/Option label 12").GetComponent<Text>().text);
            Assert.AreEqual("OFF",front.Find("Option 12/Option value 12").GetComponent<Text>().text);
            Assert.IsNull(front.Find("Option 13"));
            Assert.AreEqual("STEERING ASSIST",front.Find("Option 1/Option label 1").GetComponent<Text>().text);
            var last=front.Find("Option 12").GetComponent<RectTransform>();var summary=front.Find("Options value").GetComponent<RectTransform>();
            Assert.Greater(last.anchoredPosition.y-last.sizeDelta.y*.5f,summary.anchoredPosition.y+summary.sizeDelta.y*.5f-.5f,"The new row fits above the summary");
            typeof(ArcadeGame).GetMethod("ResetSettings",flags).Invoke(game,null);
            Assert.IsTrue(race.CombatEnabled);Assert.AreEqual(1,PlayerPrefs.GetInt("turbo.combat",0));
        }
        finally
        {
            Object.DestroyImmediate(go);
            if(had)PlayerPrefs.SetInt("turbo.combat",old);else PlayerPrefs.DeleteKey("turbo.combat");
            if(hadAcceleration)PlayerPrefs.SetInt("turbo.accel",oldAcceleration);else PlayerPrefs.DeleteKey("turbo.accel");
            PlayerPrefs.Save();
        }
    }
    [Test]
    public void ComfortHapticsAndClassicCameraHaveNativeDefaults()
    {
        var state=new ArcadeMenuState();
        Assert.IsTrue(state.Comfort);Assert.IsTrue(state.Haptics);
        Assert.AreEqual(2,ArcadeMenuState.DefaultCamera(false,QualityPreset.High));
        Assert.AreEqual(2,ArcadeMenuState.DefaultCamera(true,QualityPreset.High));
        Assert.AreEqual(2,ArcadeMenuState.DefaultCamera(true,QualityPreset.Medium));
        Assert.AreEqual(0,ArcadeMenuState.DefaultCamera(false,QualityPreset.Medium));
    }
    [Test]
    public void HapticsAreLimitedToFiringDamageAndPreMiniGameTransitions()
    {
        Assert.AreEqual(.15f,ArcadeGame.HapticAmplitude(GameEvent.Shoot,0),.001f);
        Assert.Greater(ArcadeGame.HapticAmplitude(GameEvent.Collision,12),ArcadeGame.HapticAmplitude(GameEvent.Collision,1));
        Assert.AreEqual(0,ArcadeGame.HapticAmplitude(GameEvent.Collision,0),.001f);
        Assert.AreEqual(0,ArcadeGame.HapticAmplitude(GameEvent.Pickup,20));
        Assert.IsTrue(ArcadeGame.IsHapticTransition(RacePhase.SpaceLaunch,false));
        Assert.IsTrue(ArcadeGame.IsHapticTransition(RacePhase.TunnelBreakerTravel,false));
        Assert.IsFalse(ArcadeGame.IsHapticTransition(RacePhase.TunnelBreakerTravel,true));
        Assert.IsFalse(ArcadeGame.IsHapticTransition(RacePhase.SpaceBattle,false));
        Assert.Greater(ArcadeGame.TransitionHapticAmplitude(1.2f),ArcadeGame.TransitionHapticAmplitude(.1f));
    }
    [Test]
    public void NotificationsAreIconLedBoundedAndPauseActionsAreClickable()
    {
        var go=new GameObject("Notifications test");
        try
        {
            var hud=go.AddComponent<ArcadeHud>();hud.Build(Camera.main??new GameObject("Camera",typeof(Camera)).GetComponent<Camera>(),go.transform);
            var race=new RaceSimulation();race.Start(1);
            var root=go.transform.Find("Arcade HUD/Road notifications");
            foreach(var e in new[]{GameEvent.RoadBonus,GameEvent.Cyclone,GameEvent.World,GameEvent.Obstacle,GameEvent.Collision,GameEvent.MazeBoost})hud.Notify(race,e);
            hud.UpdateHud(race,true,false,false,1,"");
            var active=0;for(var i=0;i<5;i++)if(root.Find("Notice "+i).gameObject.activeSelf)active++;
            Assert.AreEqual(5,active);
            Assert.IsNotNull(root.Find("Notice 0/Notice icon 0").GetComponent<Image>().sprite);
            Assert.IsFalse(root.Find("Notice 0/Notice title 0").gameObject.activeSelf,"Notifications show the icon only");
            Assert.Less(root.Find("Notice 0").GetComponent<RectTransform>().anchoredPosition.x,0,"Notifications stack on the left");
            hud.UpdateHud(race,false,false,false,1,"");Assert.IsFalse(root.gameObject.activeSelf);
            var resume=false;hud.BindPause(()=>resume=true,()=>{},()=>{});
            go.transform.Find("Arcade HUD/Menu/Resume race").GetComponent<Button>().onClick.Invoke();Assert.IsTrue(resume);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void GravelDoesNotShowTheGenericWarningTile()
    {
        var go=new GameObject("Gravel notification test");
        try
        {
            var hud=go.AddComponent<ArcadeHud>();hud.Build(Camera.main??new GameObject("Camera",typeof(Camera)).GetComponent<Camera>(),go.transform);
            var race=new RaceSimulation();race.Start(7);race.AccelerationAssist=Assist.Medium;
            var patch=TrackSchedule.Get(7).Patches.Find(p=>p.Kind=="gravel");
            for(var i=0;i<1500&&race.Distance<patch.At+15;i++)race.Step(RaceSimulation.FixedStep,new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false));
            hud.UpdateHud(race,true,false,false,7,"");
            hud.UpdateHud(race,true,false,false,7,"");
            var row=go.transform.Find("Arcade HUD/Road notifications/Notice 0");
            Assert.IsTrue(race.GravelActive,$"distance={race.Distance} phase={race.Phase}");
            Assert.IsFalse(row.gameObject.activeSelf,"The gravel hazard should not leave a generic warning tile on the HUD");
        }
        finally{Object.DestroyImmediate(go);}
    }
}
