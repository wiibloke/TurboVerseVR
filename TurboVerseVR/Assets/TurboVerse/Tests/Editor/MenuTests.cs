using NUnit.Framework;
using TurboVerse;
using UnityEngine;
using UnityEngine.UI;

public sealed class MenuTests
{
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
        for(var i=0;i<3;i++){state.LastCamera=i;Assert.AreNotEqual(i,state.NextCamera(i));Assert.That(state.NextCamera(i),Is.InRange(0,2));}
        state.Quality=QualityPreset.Medium;state.LastCamera=1;Assert.AreEqual(0,state.NextCamera(1));
        state.BeginDemo(12,2);Assert.AreEqual(12,state.LastDemo);Assert.AreEqual(2,state.LastCamera);Assert.AreEqual(0,state.Idle);
        var race=new RaceSimulation();race.Start(4,RaceMode.AttractDemo,1);race.ApplyDamage(100);
        Assert.AreEqual(0,race.Damage);Assert.AreEqual(RaceState.Playing,race.State);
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
        Assert.AreEqual(8,ArcadeMenuState.MoveLevel(8,1,0));
        Assert.AreEqual(16,ArcadeMenuState.MoveLevel(8,0,1));
        Assert.AreEqual(20,ArcadeMenuState.MoveLevel(16,0,1));
        Assert.AreEqual(12,ArcadeMenuState.MoveLevel(20,0,-1));
        Assert.AreEqual(2,ArcadeMenuState.MovePreview(0,0,-1,true));
        Assert.AreEqual(1,ArcadeMenuState.MovePreview(2,0,1,false));
        Assert.AreEqual(1,ArcadeMenuState.MovePreview(1,-1,0,false));
        Assert.IsFalse(new ArcadeMenuState().CanPlay(5,1,false));
        Assert.IsTrue(new ArcadeMenuState().CanPlay(5,1,true));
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
            Assert.IsTrue(front.Find("Home/Checkered flag").gameObject.activeSelf);
            Assert.AreEqual("LEVEL 1/20  /  OPEN ROAD  /  FROST FOREST",front.Find("Home/Home level").GetComponent<Text>().text);
            hud.Levels(1,1,false);
            Assert.IsTrue(front.Find("Levels").gameObject.activeSelf);
            Assert.IsFalse(front.Find("Home").gameObject.activeSelf);
            Assert.IsEmpty(front.Find("Levels/Level 1/Course status 1").GetComponent<Text>().text);
            Assert.AreEqual("PLAY LOCKED",front.Find("Levels/Level 20/Course status 20").GetComponent<Text>().text);
            for(var i=1;i<=20;i++)
            {
                var card=front.Find("Levels/Level "+i);
                var map=card.Find("Course preview "+i).GetComponent<Graphic>();
                Assert.IsFalse(map.raycastTarget);
                Assert.Greater(map.rectTransform.anchoredPosition.y,0);
                Assert.IsTrue(card.GetComponent<Button>().interactable);
            }
            front.Find("Levels/Level 20").GetComponent<Button>().onClick.Invoke();Assert.AreEqual(20,chosen);
            hud.Levels(20,1,true);
            Assert.IsEmpty(front.Find("Levels/Level 20/Course status 20").GetComponent<Text>().text);
            Assert.AreEqual("ALL COURSES UNLOCKED",front.Find("Levels/Selector unlock").GetComponent<Text>().text);
            hud.Options(state,QuestTier.Quest3,race);
            var back=false;hud.BindOptionsBack(()=>back=true);
            front.Find("Options/Options back button").GetComponent<Button>().onClick.Invoke();Assert.IsTrue(back);
            Assert.AreEqual("QUALITY",front.Find("Options/Option 4/Option label 4").GetComponent<Text>().text);
            Assert.IsNotNull(front.Find("Options/Option 5"));
            Assert.AreEqual("SPEED UNITS",front.Find("Options/Option 7/Option label 7").GetComponent<Text>().text);
            Assert.AreEqual("MPH",front.Find("Options/Option 7/Option value 7").GetComponent<Text>().text);
            state.Kph=true;hud.Options(state,QuestTier.Quest3,race);
            Assert.AreEqual("KPH",front.Find("Options/Option 7/Option value 7").GetComponent<Text>().text);
            Assert.IsNotNull(front.Find("Options/Option 9"));
            Assert.AreEqual("MUSIC VOLUME",front.Find("Options/Option 10/Option label 10").GetComponent<Text>().text);
            Assert.AreEqual("INTRO VOLUME",front.Find("Options/Option 11/Option label 11").GetComponent<Text>().text);
            Assert.AreEqual("EFFECTS VOLUME",front.Find("Options/Option 12/Option label 12").GetComponent<Text>().text);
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
            audio.EnableIntro();
            audio.PlayRace(4);
            Assert.AreEqual("First Tracks-2",source.clip.name);Assert.IsTrue(source.loop);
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
            audio.MusicVolume=.5f;audio.IntroVolume=.25f;audio.EffectsVolume=.75f;
            state.Option=10;typeof(ArcadeGame).GetMethod("ChangeSetting",flags).Invoke(game,new object[]{-1,false});
            Assert.AreEqual(.25f,audio.MusicVolume);Assert.AreEqual(.25f,state.MusicVolume);Assert.AreEqual(.25f,PlayerPrefs.GetFloat("turbo.music"));
            Assert.AreEqual(.25f,audio.IntroVolume);Assert.AreEqual(.75f,audio.EffectsVolume);
            state.Option=11;typeof(ArcadeGame).GetMethod("ChangeSetting",flags).Invoke(game,new object[]{1,false});
            Assert.AreEqual(.5f,audio.IntroVolume);Assert.AreEqual(.5f,state.IntroVolume);Assert.AreEqual(.75f,audio.EffectsVolume);
        }
        finally
        {
            Object.DestroyImmediate(go);
            for(var i=0;i<keys.Length;i++){if(had[i])PlayerPrefs.SetFloat(keys[i],old[i]);else PlayerPrefs.DeleteKey(keys[i]);}
            PlayerPrefs.Save();
        }
    }
    [Test]
    public void ComfortHapticsAndClassicCameraHaveNativeDefaults()
    {
        var state=new ArcadeMenuState();
        Assert.IsTrue(state.Comfort);Assert.IsTrue(state.Haptics);
        Assert.AreEqual(2,ArcadeMenuState.DefaultCamera(false,QualityPreset.High));
        Assert.AreEqual(0,ArcadeMenuState.DefaultCamera(true,QualityPreset.High));
        Assert.AreEqual(0,ArcadeMenuState.DefaultCamera(false,QualityPreset.Medium));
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
