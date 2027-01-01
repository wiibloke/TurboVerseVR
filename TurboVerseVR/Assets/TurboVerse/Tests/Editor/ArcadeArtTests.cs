using NUnit.Framework;
using UnityEngine;
using TurboVerse;
using UnityEngine.UI;

public sealed class ArcadeArtTests
{
    [TestCase(180, 30, -40)]
    [TestCase(-95, -25, 15)]
    public void HeadsetAlignmentUsesHorizontalGazeAndPreservesPitch(float yaw,float pitch,float roll)
    {
        var pose=Quaternion.Euler(pitch,yaw,roll);
        Assert.IsTrue(ArcadeWorld.TryHeadsetAlignment(pose,out var alignment));
        var forward=alignment*pose*Vector3.forward;
        Assert.Less(Vector3.Angle(Vector3.ProjectOnPlane(forward,Vector3.up),Vector3.forward),.01f);
        Assert.AreEqual((pose*Vector3.forward).y,forward.y,.001f);
    }

    [Test]
    public void LookingStraightUpOrDownDoesNotSetRoadYaw()
    {
        Assert.IsFalse(ArcadeWorld.TryHeadsetAlignment(Quaternion.Euler(90,90,0),out _));
        Assert.IsFalse(ArcadeWorld.TryHeadsetAlignment(Quaternion.Euler(-90,90,0),out _));
    }

    [Test]
    public void ClassicArcadeKeepsEveryCameraInFlatProjection()
    {
        var go=new GameObject("Classic camera projection");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            foreach(var mode in ArcadeMenuState.CameraOrder)
            {
                world.SetCamera(mode,false);
                Assert.IsTrue(world.View.orthographic,$"{ArcadeMenuState.CameraName(mode)} should remain a flat view");
                Assert.AreEqual(ArcadeWorld.ClassicCameraOrthographicSize,world.View.orthographicSize);
            }
            world.SetCamera(ArcadeMenuState.OverheadCamera,true);
            Assert.IsFalse(world.View.orthographic,"Immersive VR keeps perspective");
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void BackwardStartupPoseKeepsMenuAndRaceFacingDownTheRoad()
    {
        var go=new GameObject("Quest view alignment");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var menu=world.Rig.Find("Arcade HUD");
            var view=world.View.transform;
            view.localRotation=Quaternion.Euler(0,180,0);
            Assert.IsTrue(ArcadeWorld.TryHeadsetAlignment(view.localRotation,out var alignment));
            typeof(ArcadeWorld).GetMethod("ApplyHeadsetAlignment",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                .Invoke(world,new object[]{alignment});

            void AssertRoadForward()
            {
                Assert.Less(Vector3.Angle(Vector3.forward,view.forward),.01f);
                Assert.Less(Vector3.Angle(Vector3.forward,menu.position-world.Rig.position),6f);
                Assert.Less(Vector3.Angle(Vector3.forward,menu.forward),.01f);
            }

            world.Advance(0,0,0,false);
            AssertRoadForward();
            var race=new RaceSimulation();race.Start(17);
            world.SetCamera(1,false);
            view.localRotation=Quaternion.Euler(0,180,0);
            world.RenderRace(race);
            AssertRoadForward();
            view.localRotation=Quaternion.Euler(0,205,0);
            Assert.AreEqual(25,Vector3.SignedAngle(menu.forward,view.forward,Vector3.up),.01f);
            view.localRotation=Quaternion.Euler(0,180,0);
            world.Advance(0,0,0,false);
            AssertRoadForward();
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void PlayerCarAndBulletsFollowTheRoadPitchAtRelease()
    {
        var go=new GameObject("Road pitch");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(11);
            var at=900f*TrackSchedule.Stretch(11);
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Distance)).SetValue(race,at);
            race.Step(RaceSimulation.FixedStep,new RaceInput(0,false,false,true));
            world.RenderRace(race);
            var expected=-Mathf.Atan(TrackSchedule.Grade(11,at))*Mathf.Rad2Deg;
            Assert.AreEqual(expected,Mathf.DeltaAngle(0,world.Car.rotation.eulerAngles.x),.1f);
            var shot=go.transform.Find("Road traffic/Player shot");
            Assert.IsTrue(shot.gameObject.activeSelf);
            var forward=shot.rotation*Vector3.up;
            Assert.Greater(forward.z,0);
            Assert.Greater(forward.y,0);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void MountainTerrainSceneryAndTunnelUseTheSameRoadStations()
    {
        var go=new GameObject("Mountain grades");
        try
        {
            var arcade=go.AddComponent<ArcadeWorld>();arcade.Build();
            const int level=11;
            var zone=TrackSchedule.Get(level).Splits[0];
            var at=zone.At+24f;
            var race=new RaceSimulation();race.Start(level);
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Distance)).SetValue(race,at);
            arcade.SetCamera(2,false);
            arcade.RenderRace(race);
            var real=go.transform.Find("Real world");
            var terrain=real.Find("Terrain").GetComponent<MeshFilter>().sharedMesh.vertices;
            var road=go.transform.Find("Road/Authored road").GetComponent<MeshFilter>().sharedMesh.vertices;
            for(var i=0;i<48;i++)Assert.AreEqual(road[i].y-.13f,terrain[i].y,.002f);
            Assert.Greater(Mathf.Abs(terrain[10].y-terrain[60].y),.5f);

            var sampler=TrackCache.Get(level);
            var reference=TrackSchedule.Profile(at,level,race.Branch).Height;
            var station=Mathf.Ceil(at/13)*13;
            var grove=real.Find("Grove "+(int)(station/13)%30);
            Assert.AreEqual(TrackSchedule.Profile(station,level,race.Branch).Height-reference-.13f,grove.position.y,.002f);

            Vector3 Roof(float sample)
            {
                var frame=sampler.Frame(sample,at);
                return TrackSampler.RoadPoint(frame,0,0,TrackSchedule.Profile(sample,level,race.Branch).Height-reference+7.775f);
            }
            var seam=station+6.5f;
            var expected=Roof(seam);
            var ends=0;
            foreach(Transform bay in real)
            {
                if(bay.name!="Tunnel bay"||!bay.gameObject.activeSelf)continue;
                var vertices=bay.GetComponent<MeshFilter>().sharedMesh.vertices;
                if(Vector3.Distance((vertices[0]+vertices[1])*.5f,expected)<.002f)ends++;
                if(Vector3.Distance((vertices[22]+vertices[23])*.5f,expected)<.002f)ends++;
            }
            Assert.AreEqual(2,ends,"Adjacent roof bays should meet at the same graded cross-section");
            Assert.Less(arcade.Rig.position.y,Roof(at-9).y-2);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void WeatherStopsInsideRoadAndBonusTunnelsAndReturnsOutside()
    {
        var go=new GameObject("Tunnel weather");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(15);
            var distance=typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Distance));
            var particles=go.transform.Find("Weather particles").gameObject;
            distance.SetValue(race,100f);world.RenderRace(race);
            Assert.IsTrue(particles.activeSelf);
            var zone=race.Schedule.Splits[0];
            distance.SetValue(race,zone.At+140f);world.RenderRace(race);
            Assert.IsTrue((bool)typeof(TrackSchedule).GetMethod("TunnelAt",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,new object[]{race.Distance,15,race.World,race.Schedule}));
            Assert.IsFalse(particles.activeSelf);
            var flurries=0;
            foreach(Transform child in go.transform.Find("Road/Open Road scenery"))
                if(child.name=="Flurry"&&child.gameObject.activeSelf)flurries++;
            Assert.AreEqual(0,flurries);
            distance.SetValue(race,zone.At+zone.Length+150f);world.RenderRace(race);
            Assert.IsTrue(particles.activeSelf);
            race.Start(2);
            world.RenderRace(race);
            Assert.IsTrue(particles.activeSelf);
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Phase)).SetValue(race,RacePhase.TunnelBreaker);
            race.Breaker.Start(2);world.RenderRace(race);
            Assert.IsFalse(particles.activeSelf);
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Phase)).SetValue(race,RacePhase.TunnelBreakerTravel);
            world.RenderRace(race);
            Assert.IsFalse(particles.activeSelf);
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Phase)).SetValue(race,RacePhase.Road);
            world.RenderRace(race);
            Assert.IsTrue(particles.activeSelf);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void VrMenusShareAFixedCentredAnchorAndSettingsBackIsReachable()
    {
        var go=new GameObject("VR home alignment");
        var simulated=ArcadeHud.SimulateXr;
        try
        {
            ArcadeHud.SimulateXr=true;
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(2);
            var state=new ArcadeMenuState();
            var camera=world.View.transform;
            camera.localPosition=new Vector3(.08f,.1f,.02f);
            camera.localRotation=Quaternion.Euler(0,-13,0);
            hud.Home(state,2,20,true,false);
            var front=HudCanvas(go).transform.Find("Front menu");
            var relative=camera.InverseTransformPoint(front.position);
            Assert.AreEqual(0,relative.x,.001f);
            Assert.AreEqual(0,relative.y,.001f);
            Assert.AreEqual(4,relative.z,.001f);
            Assert.AreEqual(2.1f,front.localScale.x,.001f);
            var anchored=front.position;var facing=front.rotation;
            camera.localRotation=Quaternion.Euler(0,17,0);
            hud.UpdateHud(race,false,false,false,2,"");
            relative=camera.InverseTransformPoint(front.position);
            Assert.AreEqual(0,Vector3.Distance(anchored,front.position),.001f);
            Assert.AreEqual(0,Quaternion.Angle(facing,front.rotation),.001f);
            hud.Levels(2,20,true);
            Assert.AreEqual(ArcadeHud.MenuScale,front.localScale.x,.001f);
            Assert.AreEqual(0,Vector3.Distance(anchored,front.position),.001f);
            var leaderboard=front.Find("Home/Leaderboard").GetComponent<RectTransform>();
            Assert.AreEqual(160,leaderboard.sizeDelta.x);
            Assert.AreEqual(145,leaderboard.Find("Leaderboard label").GetComponent<RectTransform>().sizeDelta.x);
            state.Option=state.MoveOption(0,-1);
            Assert.AreEqual(ArcadeMenuState.BackOption,state.Option);
            Assert.AreEqual(0,state.MoveOption(state.Option,1));
            hud.Options(state,QuestTier.Quest3,race);
            var back=front.Find("Options/Options back button").GetComponent<RectTransform>();
            Assert.AreEqual(0,back.anchoredPosition.x);
            Assert.Less(back.anchoredPosition.y,-300);
            Assert.IsTrue(back.GetComponent<Button>().interactable);
            Assert.AreEqual("BACK",front.Find("Options/Options value").GetComponent<Text>().text);
            Assert.AreEqual(0,Vector3.Distance(anchored,front.position),.001f);
            typeof(ArcadeWorld).GetMethod("ApplyHeadsetAlignment",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
                .Invoke(world,new object[]{Quaternion.Euler(0,-17,0)});
            Assert.AreEqual(0,Quaternion.Angle(camera.rotation,front.rotation),.001f);
            Assert.AreEqual(0,camera.InverseTransformPoint(front.position).x,.001f);
        }
        finally{ArcadeHud.SimulateXr=simulated;Object.DestroyImmediate(go);}
    }

    [Test]
    public void CrashRailsFollowTheRenderedRoadAndOnlyHitAtContact()
    {
        var go=new GameObject("Crash rails");
        try
        {
            var arcade=go.AddComponent<ArcadeWorld>();arcade.Build();
            const int level=12;
            var track=TrackCache.Get(level);
            var at=80f;
            for(var station=90f;station<435;station+=10)
                if(Mathf.Abs(track.Sweep(station))>Mathf.Abs(track.Sweep(at)))at=station;
            var race=new RaceSimulation();race.Start(level);
            race.SteeringAssist=Assist.High;
            var distance=typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Distance));
            distance.SetValue(race,at);
            arcade.RenderRace(race);
            var front=arcade.Car.Find("Supercar/Running gear/Wheels/Wheel FR/Knuckle");
            Assert.AreEqual(0,Mathf.DeltaAngle(0,front.localEulerAngles.y),.01f);
            var real=go.transform.Find("Real world");
            foreach(Transform child in real)Assert.IsFalse(child.name.StartsWith("Guardrail "));
            var road=go.transform.Find("Road/Authored road").GetComponent<MeshFilter>().sharedMesh.vertices;
            var rails=go.transform.Find("Road/Open Road scenery/Continuous barriers").GetComponent<MeshFilter>().sharedMesh.vertices;
            for(var i=20;i<48;i++)
            {
                var outward=(road[i]-road[i^1]).normalized;
                Assert.Less(Vector3.Distance(road[i]+outward*2.35f-Vector3.up*.15f,rails[i*4]),.002f);
            }
            var wall=race.RoadWidthAt*.5f+2.35f;
            var lateral=typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Lateral));
            lateral.SetValue(race,wall-.85f-.2f);
            race.Step(RaceSimulation.FixedStep,new RaceInput());
            Assert.AreEqual(0,race.Damage);
            lateral.SetValue(race,wall-.85f+.2f);
            race.Step(RaceSimulation.FixedStep,new RaceInput());
            Assert.AreEqual(16,race.Damage);
            Assert.Less(race.SteeringVelocity,0);
        }
        finally{Object.DestroyImmediate(go);}
    }

    // Holds the car just inside the road edge on one side, as a player does when choosing a world gate.
    private static RaceInput HoldEdge(RaceSimulation race,float side,float junctionAt,bool brake=false)
    {
        var edge=Mathf.Min(TrackSchedule.Width(junctionAt,race.Level)*.5f-.4f,race.RoadWidthAt*.5f+.6f);
        return new RaceInput(Mathf.Clamp((side*edge-race.Lateral)*3,-1,1),!brake,brake,false);
    }
    [Test]
    public void TightTurnMarkersStayOutsideTheSelectedRoadAtSplitOffsets()
    {
        var go=new GameObject("Turn markers");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(3);
            for(var i=0;i<6500&&race.Distance<1250;i++)race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
            world.RenderRace(race);
            var scenery=go.transform.Find("Road/Open Road scenery");
            var arrows=new System.Collections.Generic.List<Transform>();
            foreach(Transform child in scenery)if(child.name=="Direction")arrows.Add(child);
            var checkedCount=0;var start=Mathf.FloorToInt(race.Distance/13)-4;
            for(var n=start;n<start+30;n++)
            {
                var slot=(n%30+30)%30;var arrow=arrows[slot];
                if(!arrow.gameObject.activeSelf)continue;
                var at=n*13;var frame=TrackCache.Get(3).Frame(at,race.Distance);
                var profile=TrackSchedule.Profile(at,3,race.Branch,race.World);
                var reference=TrackSchedule.Profile(race.Distance,3,race.Branch,race.World);
                var curve=TrackCache.Get(3).Curvature(at);var sign=Mathf.Sign(curve);
                var x=frame.x+(profile.Offset-reference.Offset)*Mathf.Cos(frame.z)-Mathf.Cos(frame.z)*(profile.Width(at)*.5f+2.85f)*sign;
                Assert.AreEqual(x,arrow.position.x,.01f);
                checkedCount++;
            }
            Assert.Greater(checkedCount,0);
        }
        finally{Object.DestroyImmediate(go);}
    }
    [Test]
    public void BillboardsAlternateRoadsidesAndChangeMountsBetweenWorlds()
    {
        var go=new GameObject("Billboard test");
        try
        {
            var arcade=go.AddComponent<ArcadeWorld>();arcade.Build();
            var race=new RaceSimulation();race.Start(1);
            for(var i=0;i<10000&&race.Distance<190;i++)race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
            arcade.RenderRace(race);
            var root=go.transform.Find("Roadside signs and obstacles");
            var board=root.Find("Billboard 0");
            Assert.IsTrue(board.gameObject.activeSelf);
            Assert.IsTrue(board.Find("Ground mount").gameObject.activeSelf);
            Assert.IsFalse(board.Find("Jetpack mount").gameObject.activeSelf);
            Assert.Less(board.position.x,0);
            race.SetWorld(WorldKind.Neon);arcade.RenderRace(race);
            Assert.IsFalse(board.Find("Ground mount").gameObject.activeSelf);
            Assert.IsTrue(board.Find("Jetpack mount").gameObject.activeSelf);
            Assert.AreEqual(8,board.Find("Jetpack mount").childCount);
        }
        finally{Object.DestroyImmediate(go);}
    }
    [TestCase(2,WorldKind.Terra)] [TestCase(3,WorldKind.Neon)] [TestCase(7,WorldKind.Terra)] [TestCase(20,WorldKind.Neon)]
    public void LaterLevelsUseEnhancedVergeSceneryInBothWorlds(int level,WorldKind world)
    {
        var go=new GameObject("Later scenery");
        try
        {
            var arcade=go.AddComponent<ArcadeWorld>();arcade.Build();
            var race=new RaceSimulation();race.Start(level);race.SetWorld(world);arcade.RenderRace(race);
            var scenery=go.transform.Find("Road/Open Road scenery");
            var enabled=0;
            foreach(Transform child in scenery)if(child.name.StartsWith("Verge ")&&child.GetComponent<MeshRenderer>().enabled)enabled++;
            if(level==7&&world==WorldKind.Terra)Assert.AreEqual(0,enabled);else Assert.Greater(enabled,20);
            var sky=scenery.Find("Panorama").GetComponent<MeshRenderer>();
            Assert.AreEqual(world==WorldKind.Neon?"RL_Orbit":level==2?"Theme sky 2":"Theme sky "+level,sky.sharedMaterial.mainTexture.name);
        }
        finally{Object.DestroyImmediate(go);}
    }
    private static Canvas HudCanvas(GameObject go)=>System.Array.Find(go.GetComponentsInChildren<Canvas>(true),c=>c.name=="Arcade HUD");
    [Test]
    public void ChaseHudSplitsFourCornerDialsWithLiveReadouts()
    {
        var go=new GameObject("HUD alignment");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(2);hud.UpdateHud(race,true,false,false,2,"");
            var root=HudCanvas(go).transform.Find("Open Road HUD");
            var bar=root.Find("Dashboard");
            var ribbon=bar.Find("Score tab").GetComponent<RectTransform>();
            var status=bar.Find("Status panel").GetComponent<RectTransform>();var drive=bar.Find("Speed pod").GetComponent<RectTransform>();
            Assert.AreEqual(0,ribbon.anchoredPosition.x);Assert.Greater(ribbon.anchoredPosition.y,0);
            Assert.Less(status.anchoredPosition.x,0);Assert.AreEqual(-status.anchoredPosition.x,drive.anchoredPosition.x,.01f);
            Assert.Less(status.anchoredPosition.y,0);Assert.AreEqual(status.anchoredPosition.y,drive.anchoredPosition.y);
            Assert.IsTrue(ribbon.Find("Glass").gameObject.activeSelf);Assert.IsFalse(ribbon.Find("Styled panel").gameObject.activeSelf);
            Assert.AreEqual("DAMAGE",status.Find("Hull corner/DAMAGE").GetComponent<Text>().text);
            Assert.AreEqual("x"+race.FireMultiplier,status.Find("Boost wing/Fire").GetComponent<Text>().text);
            Assert.AreEqual(Image.Type.Filled,bar.Find("Speed pod/Speed arc").GetComponent<Image>().type);
            Assert.AreEqual(race.GearProgress,bar.Find("Speed pod/Speed arc").GetComponent<Image>().fillAmount,.001f);
            Assert.AreEqual("MPH",bar.Find("Speed pod/Units").GetComponent<Text>().text);
            var mph=int.Parse(bar.Find("Speed pod/Speed").GetComponent<Text>().text);
            Assert.AreEqual(Mathf.RoundToInt(OpenRoadInstruments.Readout(race,Mathf.RoundToInt(race.Drive),false)),mph);
            hud.Kph=true;hud.UpdateHud(race,true,false,false,2,"");
            Assert.AreEqual("KPH",bar.Find("Speed pod/Units").GetComponent<Text>().text);
            Assert.AreEqual(mph*OpenRoadInstruments.KphPerMph,int.Parse(bar.Find("Speed pod/Speed").GetComponent<Text>().text),1.5f);
            for(var i=0;i<600;i++)race.Step(RaceSimulation.FixedStep,new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false));
            hud.UpdateHud(race,true,false,false,2,"");
            var boost=bar.Find("Speed pod/Boost corner");
            for(var i=0;i<6;i++)Assert.AreEqual(0,boost.Find("Boost "+i).GetComponent<Image>().fillAmount);
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Turbo)).SetValue(race,RaceSimulation.TurboDuration*.5f);
            hud.UpdateHud(race,true,false,false,2,"");
            for(var i=0;i<6;i++)Assert.AreEqual(i<3?1:0,boost.Find("Boost "+i).GetComponent<Image>().fillAmount,.001f);
            StringAssert.Contains("1.5",boost.Find("Boost label").GetComponent<Text>().text);
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Turbo)).SetValue(race,0);
            hud.UpdateHud(race,true,false,false,2,"");
            for(var i=0;i<6;i++)Assert.AreEqual(0,boost.Find("Boost "+i).GetComponent<Image>().fillAmount);
        }
        finally{Object.DestroyImmediate(go);}
    }
    [Test]
    public void VrHudStaysFixedAndSpreadsTheDialsAroundTheCentre()
    {
        var go=new GameObject("VR HUD alignment");
        var simulated=ArcadeHud.SimulateXr;
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(2);
            ArcadeHud.SimulateXr=true;
            hud.UpdateHud(race,true,false,false,2,"");
            var group=HudCanvas(go).transform.Find("Open Road HUD");
            var bar=group.Find("Dashboard");
            var status=bar.Find("Status panel");var drive=bar.Find("Speed pod");
            var eye=world.View.transform.position;
            float Down(Transform t){var d=t.position-eye;return Mathf.Atan2(-d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;}
            Assert.That(Down(status),Is.InRange(3,14),"The clusters sit just below eye level");
            Assert.That(Down(drive),Is.InRange(3,14));
            Assert.That(Down(bar.Find("Score tab")),Is.InRange(-20,-10));
            Assert.Greater(Vector3.Dot(status.forward,(status.position-eye).normalized),.95f,"Clusters face the driver");
            Assert.Greater(Vector3.Dot(drive.forward,(drive.position-eye).normalized),.95f);
            var anchored=group.position;var facing=group.rotation;
            var camera=world.View.transform;
            camera.localPosition=new Vector3(.05f,.1f,.02f);
            camera.localRotation=Quaternion.Euler(10,20,0);
            hud.UpdateHud(race,true,false,false,2,"");
            var centre=camera.InverseTransformPoint(group.position);
            Assert.AreEqual(0,Vector3.Distance(anchored,group.position),.001f);
            Assert.AreEqual(0,Quaternion.Angle(facing,group.rotation),.001f);
            Assert.Less(centre.x,-.4f);
            race.Enemies[0]=new Enemy{Active=true,Z=-10};race.Enemies[1]=new Enemy{Active=true,Z=20};
            hud.UpdateHud(race,true,false,false,2,"");
            Assert.AreEqual("LEVEL 02 / 20",bar.Find("Score tab/Level").GetComponent<Text>().text);
            StringAssert.StartsWith("TIME ",bar.Find("Score tab/Time").GetComponent<Text>().text);
            race.Start(21);hud.UpdateHud(race,true,false,false,21,"");
            Assert.IsNull(bar.Find("Position wing"));
            Assert.IsNull(bar.Find("Track map"));
            race.Start(2);
            ArcadeHud.SimulateXr=false;
            hud.UpdateHud(race,true,false,false,2,"");
        }
        finally{ArcadeHud.SimulateXr=simulated;Object.DestroyImmediate(go);}
    }
    [Test]
    public void OverheadTiltLevelsOutInsideABonusLane()
    {
        var go=new GameObject("Overhead bonus lane");
        var simulated=ArcadeHud.SimulateXr;
        try
        {
            ArcadeHud.SimulateXr=true;
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(2,RaceMode.LevelPreviewDemo,1);
            world.SetCamera(ArcadeMenuState.OverheadCamera,true);world.RenderRace(race);
            Assert.AreEqual(ArcadeWorld.OverheadPitch,world.ViewTilt.eulerAngles.x,.01f);
            var input=new RaceInput(0,true,false,false);
            for(var i=0;i<12000&&!(race.OnEntryLane&&race.EntryDistance>15);i++)race.Step(RaceSimulation.FixedStep,input);
            Assert.IsTrue(race.OnEntryLane);
            world.RenderRace(race);
            Assert.AreEqual(0,Quaternion.Angle(Quaternion.identity,world.ViewTilt),.01f);
            race.Start(2);world.RenderRace(race);
            Assert.AreEqual(ArcadeWorld.OverheadPitch,world.ViewTilt.eulerAngles.x,.01f);
        }
        finally{ArcadeHud.SimulateXr=simulated;Object.DestroyImmediate(go);}
    }
    [TestCase(2,-1)] [TestCase(6,1)] [TestCase(3,1)] [TestCase(7,-1)]
    [TestCase(4,-1)] [TestCase(8,1)]
    public void BonusCameraFollowsThePhysicalLaneAndResetsOnRestart(int level,int side)
    {
        var go=new GameObject("Bonus camera test");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(level,RaceMode.LevelPreviewDemo,1);
            var lane=race.Entry;
            var root=go.transform.Find("Bonus lane");
            var input=new RaceInput(0,true,false,false);
            world.SetCamera(1,true);
            world.RenderRace(race);
            for(int i=0;i<12000&&!race.OnEntryLane;i++)race.Step(RaceSimulation.FixedStep,input);
            Assert.IsTrue(race.OnEntryLane);
            Assert.IsFalse(race.EntryBoost);
            world.RenderRace(race);
            var floor=root.Find("Entry floor speed markers").GetComponent<MeshFilter>().sharedMesh;
            var vertices=floor.vertices;
            Assert.Greater(vertices.Length,24);
            Assert.Less(Vector3.Distance((vertices[0]+vertices[1]+vertices[4]+vertices[5])*.25f,root.InverseTransformPoint(world.Car.position)),2.5f);
            for(int i=0;i<12000&&race.EntryDistance<lane.BendAt-2.5f;i++)race.Step(RaceSimulation.FixedStep,input);
            Assert.AreEqual(RacePhase.EntryLane,race.Phase);
            world.RenderRace(race);
            Assert.IsTrue(root.gameObject.activeInHierarchy);
            Assert.AreEqual(side,lane.Side);
            var forward=root.InverseTransformDirection(world.Car.forward);
            var entryHeight=TrackSchedule.Profile(race.Distance,level,race.Branch,lane.World).Height-
                TrackSchedule.Profile(lane.Start,level,race.Branch,lane.World).Height;
            Assert.AreEqual(entryHeight,root.InverseTransformPoint(world.Car.position).y,.02f);
            for(int i=0;i<600&&race.Phase==RacePhase.EntryLane;i++)race.Step(RaceSimulation.FixedStep,input);
            world.RenderRace(race);
            Assert.IsTrue(race.OnEntryLane);
            Assert.Less(Vector3.Distance(world.Car.position+world.Car.up*1.3f,world.Rig.position),.01f);
            Assert.Less(Vector3.Angle(world.Rig.forward,world.Car.forward),.1f);
            var exit=root.InverseTransformDirection(world.Car.forward);
            var deck=root.Find("Single lane").GetComponent<MeshFilter>().sharedMesh.vertices;
            Assert.Less(Vector3.Distance(deck[^1],root.InverseTransformPoint(world.Car.position)),.04f);
            if(lane.Space)
            {
                Assert.AreEqual(.7f,exit.y/Vector3.ProjectOnPlane(exit,Vector3.up).magnitude,.001f);
            }
            else
            {
                Assert.AreEqual(side*90,Vector3.SignedAngle(Vector3.ProjectOnPlane(forward,Vector3.up),
                    Vector3.ProjectOnPlane(exit,Vector3.up),Vector3.up),3);
                Assert.IsTrue(root.Find("Hyperspeed").gameObject.activeInHierarchy);
            }
            world.SetCamera(0,false);
            world.RenderRace(race);
            Assert.Less(Vector3.Dot(world.Rig.position-world.Car.position,world.Car.forward),-6);
            race.Start(level);
            world.RenderRace(race);
            Assert.IsFalse(root.gameObject.activeSelf);
            Assert.IsFalse(race.SpaceGame.Active);
            Assert.IsFalse(race.EntryBoost);
            Assert.AreEqual(0,Quaternion.Angle(Quaternion.identity,world.Rig.rotation),.01f);
            Assert.AreEqual(62,world.View.fieldOfView,.01f);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void PremiumManifestIncludesAllSuppliedMapsAndInstancedProps()
    {
        var data=Resources.Load<RLAssetLibrary>("RL_AssetLibrary");
        var direct=UnityEditor.AssetDatabase.LoadAssetAtPath<RLAssetLibrary>("Assets/RaceLegends/Resources/RL_AssetLibrary.asset");
        Assert.IsNotNull(data,$"direct={direct!=null} objects={Resources.LoadAll<ScriptableObject>("").Length}");
        Assert.IsNotNull(data.Asphalt);Assert.IsNotNull(data.Grass);Assert.IsNotNull(data.Gravel);Assert.IsNotNull(data.Rock);
        Assert.IsNotNull(data.Deck);Assert.IsNotNull(data.DeckEmission);Assert.IsNotNull(data.Island);
        Assert.IsNotNull(data.Pine);Assert.IsNotNull(data.RockCluster);Assert.IsNotNull(data.Pylon);Assert.IsNotNull(data.Crystal);Assert.IsNotNull(data.Tower);
        Assert.AreEqual(1,data.Pine.GetComponent<MeshFilter>().sharedMesh.subMeshCount);
        Assert.AreEqual(1,data.Tower.GetComponent<MeshFilter>().sharedMesh.subMeshCount);
        Assert.IsNotNull(data.RealAsphalt);Assert.IsNotNull(data.SciFiDeck);
    }

    [Test]
    public void CockpitUsesPremiumDashboardOnEveryLevel()
    {
        var go=new GameObject("Cockpit HUD");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(2);
            hud.Cockpit=true;hud.UpdateHud(race,true,false,false,2,"");
            Assert.IsFalse(HudCanvas(go).transform.Find("Race").gameObject.activeSelf);
            Assert.IsFalse(HudCanvas(go).transform.Find("Cockpit instruments").gameObject.activeSelf);
            Assert.IsTrue(HudCanvas(go).transform.Find("Open Road HUD").gameObject.activeSelf);
            Assert.IsTrue(world.Car.Find("Open Road interior").gameObject.activeSelf);
            Assert.IsNotNull(world.Car.Find("Open Road interior/Cockpit body"));
            Assert.IsNotNull(world.Car.Find("Open Road interior/Steering column/Steering wheel"));
            var edge=world.View.transform.Find("Comfort vignette/Comfort edge").GetComponent<Image>().sprite.texture;
            Assert.AreEqual(0,edge.GetPixel(64,64).a,"Vignette centre is fully clear");
            Assert.Greater(edge.GetPixel(0,64).a,.9f);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [TestCase(0f)]
    [TestCase(.9f)]
    [TestCase(-.4f)]
    public void CockpitIsBuiltAroundTheDriversEyeAndHidesTheRoadBelow(float headHeight)
    {
        var go=new GameObject("Cockpit fit");
        var simulated=ArcadeHud.SimulateXr;
        try
        {
            ArcadeHud.SimulateXr=true;
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(2);
            var head=world.View.transform;
            var resting=new Vector3(.05f,headHeight,-.03f);
            head.localPosition=resting;
            world.SetCamera(ArcadeMenuState.CockpitCamera,true);hud.Cockpit=true;
            void Render(){world.RenderRace(race);hud.UpdateHud(race,true,false,false,2,"");}
            Render();
            var interior=world.Car.Find("Open Road interior");
            var body=interior.Find("Cockpit body");
            Assert.AreEqual(world.Car,interior.parent,"The cabin belongs to the car, not the camera");
            Assert.AreEqual(resting,head.localPosition,"Fitting the cabin never moves the tracked camera");
            Assert.Less(Vector3.Distance(head.position,interior.position),.1f,"The cabin is authored around the eye");
            Assert.AreEqual(2,interior.GetComponentsInChildren<MeshRenderer>(true).Length,"Body and wheel only");

            var collider=body.gameObject.AddComponent<MeshCollider>();
            Physics.SyncTransforms();
            RaycastHit Look(float pitch,float yaw)
            {
                var ray=new Ray(head.position,world.Rig.rotation*Quaternion.Euler(pitch,yaw,0)*Vector3.forward);
                return collider.Raycast(ray,out var hit,4)?hit:default;
            }
            for(var yaw=-180;yaw<180;yaw+=5)
                for(var pitch=18;pitch<=88;pitch+=5)
                    // Off the exact centreline, where a ray can slip between two triangles sharing an edge.
                    Assert.IsNotNull(Look(pitch+.21f,yaw+.13f).collider,$"Road shows through the cabin at pitch {pitch}, yaw {yaw}");
            for(var yaw=-24;yaw<=24;yaw+=4)
                for(var pitch=-20;pitch<=4;pitch+=4)
                    Assert.IsNull(Look(pitch,yaw).collider,$"The cabin blocks the road at pitch {pitch}, yaw {yaw}");
            Object.DestroyImmediate(collider);

            var wheel=interior.Find("Steering column/Steering wheel");
            var centre=head.InverseTransformPoint(wheel.position);
            Assert.AreEqual(0,centre.x,.001f,"The wheel is centred on the driver");
            Assert.That(Mathf.Atan2(-centre.y,centre.z)*Mathf.Rad2Deg,Is.InRange(20,30));

            var fitted=interior.position;
            head.localPosition=resting+new Vector3(.12f,-.1f,.08f);head.localRotation=Quaternion.Euler(12,25,0);
            Render();
            Assert.Less(Vector3.Distance(fitted,interior.position),.001f,"Leaning and looking around leaves the cabin still");
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.SteeringVelocity)).SetValue(race,5f);
            Render();
            Assert.That(wheel.localEulerAngles.z,Is.InRange(180,359));
            Assert.Less(Quaternion.Angle(world.Rig.rotation,interior.rotation),.01f,"Body slip does not swing the dashboard");
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Lateral)).SetValue(race,2f);
            Render();
            Assert.AreEqual(fitted.x+2,interior.position.x,.001f);

            world.SetCamera(ArcadeMenuState.ChaseCamera,true);hud.Cockpit=false;Render();
            Assert.IsFalse(interior.gameObject.activeSelf);
            world.SetCamera(ArcadeMenuState.CockpitCamera,true);hud.Cockpit=true;
            world.RenderRace(race);hud.UpdateHud(race,false,false,false,2,"");
            Assert.IsFalse(interior.gameObject.activeSelf);
        }
        finally{ArcadeHud.SimulateXr=simulated;Object.DestroyImmediate(go);}
    }
    [Test]
    public void CockpitDisplayUsesExistingTelemetryAndWorldProfilesShareGeometry()
    {
        var go=new GameObject("Cockpit telemetry");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(2);
            world.SetCamera(ArcadeMenuState.CockpitCamera,true);hud.Cockpit=true;hud.Kph=true;
            world.RenderRace(race);hud.UpdateHud(race,true,false,false,2,"");
            var interior=world.Car.Find("Open Road interior");
            var display=interior.Find("Cockpit digital display");
            var speed=display.Find("Speed").GetComponent<Text>();
            Assert.AreEqual(Mathf.RoundToInt(OpenRoadInstruments.Readout(race,Mathf.RoundToInt(race.Drive),true)).ToString(),speed.text);
            Assert.AreEqual("KPH",display.Find("Units").GetComponent<Text>().text);
            Assert.AreEqual("GEAR "+(race.SpeedGear+1),display.Find("Gear").GetComponent<Text>().text);
            Assert.AreEqual(race.GearProgress,display.Find("Speed arc").GetComponent<Image>().fillAmount,.001f);
            var damage=interior.Find("Cockpit damage display/Hull corner/Hull value").GetComponent<Text>();
            var fire=interior.Find("Cockpit fire display/Boost wing/Fire").GetComponent<Text>();
            race.ApplyDamage(20);hud.UpdateHud(race,true,false,false,2,"");
            Assert.AreEqual(race.Damage+"%",damage.text);
            Assert.AreEqual("x"+race.FireMultiplier,fire.text);
            var body=interior.Find("Cockpit body");
            var material=body.GetComponent<MeshRenderer>().sharedMaterial;var geometry=body.GetComponent<MeshFilter>().sharedMesh;
            var real=material.GetColor("_Leather");
            race.SetWorld(WorldKind.Neon);world.RenderRace(race);hud.UpdateHud(race,true,false,false,2,"");
            Assert.AreNotEqual(real,material.GetColor("_Leather"));
            Assert.AreSame(geometry,body.GetComponent<MeshFilter>().sharedMesh);
            race.SetWorld(WorldKind.Real);world.RenderRace(race);hud.UpdateHud(race,true,false,false,2,"");
            Assert.AreEqual(real,material.GetColor("_Leather"));
            world.SetCamera(ArcadeMenuState.ChaseCamera,true);hud.Cockpit=false;
            world.RenderRace(race);hud.UpdateHud(race,true,false,false,2,"");
            Assert.AreEqual("Status panel",damage.transform.parent.parent.name,"Exterior views get the same readouts back");
            Assert.AreEqual("Status panel",fire.transform.parent.parent.name);
        }
        finally{Object.DestroyImmediate(go);}
    }
    [TestCase(0f)]
    [TestCase(.9f)]
    public void CamerasRunFromFurthestToClosestAtTheirDesignedHeights(float headHeight)
    {
        var go=new GameObject("Camera order");
        var simulated=ArcadeHud.SimulateXr;
        try
        {
            ArcadeHud.SimulateXr=true;
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(1);
            var head=world.View.transform;head.localPosition=Vector3.up*headHeight;
            var last=float.MaxValue;
            foreach(var mode in ArcadeMenuState.CameraOrder)
            {
                world.SetCamera(mode,true);world.RenderRace(race);
                var car=world.Car.position;
                var behind=car.z-head.position.z;
                Assert.Less(behind,last-1,ArcadeMenuState.CameraName(mode)+" is closer than the camera before it");
                last=behind;
                if(mode==ArcadeMenuState.OverheadCamera)
                {
                    var below=Vector3.Angle(head.forward,car+Vector3.up*.5f-head.position);
                    Assert.Less(below,7,"The car sits near the middle of a level gaze");
                    Assert.AreEqual(ArcadeWorld.OverheadCameraHeight,head.position.y,.3f);
                }
                if(mode==ArcadeMenuState.FrontCamera)
                {
                    Assert.AreEqual(ArcadeWorld.FrontCameraHeight,head.position.y,.1f);
                    Assert.Greater(head.position.z,car.z+2.36f*ArcadeCarsScale,"Nothing of the car is in shot");
                }
            }
        }
        finally{ArcadeHud.SimulateXr=simulated;Object.DestroyImmediate(go);}
    }
    private const float ArcadeCarsScale=.88f;
    [Test]
    public void OverheadHudFollowsTheTiltedViewAndHidingItLeavesTheDashboardLit()
    {
        var go=new GameObject("HUD visibility");
        var simulated=ArcadeHud.SimulateXr;
        try
        {
            ArcadeHud.SimulateXr=true;
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(1);
            void Use(int mode)
            {
                world.SetCamera(mode,true);hud.Cockpit=mode==ArcadeMenuState.CockpitCamera;
                world.RenderRace(race);hud.UpdateHud(race,true,false,false,1,"");
            }
            var group=HudCanvas(go).transform.Find("Open Road HUD");
            Use(ArcadeMenuState.OverheadCamera);
            var ribbon=world.View.transform.InverseTransformPoint(group.Find("Dashboard/Score tab").position);
            Assert.That(Mathf.Atan2(ribbon.y,ribbon.z)*Mathf.Rad2Deg,Is.InRange(10,20));
            Assert.Less(ribbon.x,-.6f,"The ribbon stays off the road ahead");
            hud.HudVisible=false;Use(ArcadeMenuState.ChaseCamera);
            Assert.IsFalse(group.gameObject.activeSelf);
            Assert.IsFalse(HudCanvas(go).transform.Find("Road notifications").gameObject.activeSelf);
            Use(ArcadeMenuState.CockpitCamera);
            Assert.IsFalse(group.gameObject.activeSelf);
            Assert.IsTrue(world.Car.Find("Open Road interior/Cockpit digital display/Speed").gameObject.activeInHierarchy);
            hud.HudVisible=true;Use(ArcadeMenuState.ChaseCamera);
            Assert.IsTrue(group.gameObject.activeSelf);
        }
        finally{ArcadeHud.SimulateXr=simulated;Object.DestroyImmediate(go);}
    }
    [Test]
    public void PremiumInstrumentsAndCarPersistWhenChangingLevels()
    {
        var go=new GameObject("Open Road camera test");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(1);
            for(int i=0;i<80;i++)race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
            world.RenderRace(race);
            hud.UpdateHud(race,true,false,false,1,"");
            var canvas=HudCanvas(go).transform;
            var display=canvas.Find("Open Road HUD");
            var exterior=world.Car.Find("Supercar");
            var interior=world.Car.Find("Open Road interior");
            var road=go.transform.Find("Road/Authored road").GetComponent<MeshRenderer>();
            var sky=go.transform.Find("Road/Open Road scenery/Panorama").GetComponent<MeshRenderer>();
            Assert.IsTrue(display.gameObject.activeInHierarchy);
            Assert.IsFalse(canvas.Find("Race").gameObject.activeSelf);
            Assert.IsTrue(exterior.gameObject.activeSelf);
            Assert.IsFalse(interior.gameObject.activeSelf);
            Assert.AreEqual("RL_Alpine",sky.sharedMaterial.mainTexture.name);
            Assert.AreEqual("RL_Raceway",road.sharedMaterial.mainTexture.name);
            Assert.AreSame(Resources.Load<RLAssetLibrary>("RL_AssetLibrary").AsphaltNormal,road.sharedMaterial.GetTexture("_Normal"));
            var body=exterior.Find("Coachwork").GetComponent<MeshFilter>();
            var gt=body.sharedMesh;
            world.SetCamera(1,true);hud.Cockpit=true;
            race.SetWorld(WorldKind.SciFi);
            world.RenderRace(race);hud.UpdateHud(race,true,false,false,1,"");
            Assert.IsTrue(interior.gameObject.activeInHierarchy);
            Assert.IsFalse(exterior.gameObject.activeSelf);
            Assert.AreEqual("RL_Orbit",sky.sharedMaterial.mainTexture.name);
            Assert.AreEqual("RL_Circuit",road.sharedMaterial.mainTexture.name);
            StringAssert.StartsWith("GEAR "+(race.SpeedGear+1),interior.Find("Cockpit digital display/Gear").GetComponent<Text>().text);
            Assert.AreEqual(race.Score.ToString("D6"),display.Find("Dashboard/Score tab/Score value").GetComponent<Text>().text);
            Assert.IsNotNull(interior.Find("Steering column/Steering wheel"));
            var dash=display.Find("Dashboard");
            Assert.Less(dash.Find("Score tab").GetComponent<RectTransform>().anchoredPosition.x,0);
            Assert.IsFalse(dash.Find("Speed pod").gameObject.activeSelf);
            Assert.IsNull(dash.Find("Speed pod/Speed"));
            Assert.Greater(dash.Find("Score tab").GetComponent<RectTransform>().anchoredPosition.y,0);
            Assert.IsNotNull(interior.Find("Cockpit damage display/Hull corner"));
            Assert.IsNotNull(interior.Find("Cockpit fire display/Boost wing"));
            world.SetCamera(0,false);hud.Cockpit=false;
            race.Start(2);world.RenderRace(race);hud.UpdateHud(race,true,false,false,2,"");
            Assert.IsTrue(sky.gameObject.activeInHierarchy);
            Assert.AreEqual("Theme sky 2",sky.sharedMaterial.mainTexture.name);
            Assert.IsTrue(display.gameObject.activeInHierarchy);
            Assert.IsFalse(interior.gameObject.activeSelf);
            Assert.IsFalse(canvas.Find("Race").gameObject.activeInHierarchy);
            Assert.IsTrue(dash.Find("Speed pod").gameObject.activeSelf);
            Assert.IsNotNull(dash.Find("Speed pod/Speed"));
            Assert.AreSame(gt,body.sharedMesh);
            Assert.AreEqual("TurboVerse/OpenRoad",road.sharedMaterial.shader.name);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void TurboVerseGTImportsNoseForwardWithWheelMountsAndZoneColours()
    {
        var gt=Resources.Load<GameObject>("Cars/RL_TurboverseGT");
        Assert.IsNotNull(gt);
        var part=gt.transform.Find("Body");
        Assert.AreEqual(0,Quaternion.Angle(Quaternion.identity,part.localRotation),.01f);
        Assert.AreEqual(Vector3.one,part.localScale);
        var body=part.GetComponent<MeshFilter>().sharedMesh;
        Assert.AreEqual(2.35f,body.bounds.max.z,.03f);
        Assert.AreEqual(-2.36f,body.bounds.min.z,.03f);
        Assert.AreEqual(1.125f,body.bounds.max.x,.02f);
        var top=Vector3.zero;
        foreach(var v in body.vertices)if(v.y>top.y)top=v;
        Assert.Less(top.z,-1.5f,"The rear wing is the highest point, so it must sit behind the cockpit.");
        var fr=gt.transform.Find("Wheel_FR").localPosition;
        Assert.Greater(fr.x,.8f);Assert.Greater(fr.z,1.3f);Assert.AreEqual(.37f,fr.y,.01f);
        Assert.Less(gt.transform.Find("Exhaust_L").localPosition.z,-2.3f);
        var alphas=new System.Collections.Generic.HashSet<byte>();
        foreach(var c in body.colors32)alphas.Add(c.a);
        foreach(var c in gt.transform.Find("Wheel").GetComponent<MeshFilter>().sharedMesh.colors32)alphas.Add(c.a);
        CollectionAssert.IsSubsetOf(new byte[]{255,220,160,130,100,60,20},alphas);
        foreach(var filter in gt.GetComponentsInChildren<MeshFilter>(true))
            Assert.AreEqual(1,filter.sharedMesh.subMeshCount,filter.name+" must draw every zone with the single car material.");
    }

    [Test]
    public void PlayerAndRivalsYawWithTheirRoadAndSteering()
    {
        var go=new GameObject("Car steering");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(1);
            float Yaw()=>Mathf.DeltaAngle(0,world.Car.rotation.eulerAngles.y);
            void Drive(int steps,float steer){for(var i=0;i<steps;i++){race.Step(RaceSimulation.FixedStep,new RaceInput(steer,true,false,false));world.RenderRace(race);}}
            world.RenderRace(race);
            Drive(30,1);
            race.Enemies[0]=new Enemy{Active=true,Branch=1,Variant=1,Health=2,X=2,Z=-20,Target=5,Timer=10,FireTimer=10};
            world.RenderRace(race);
            var right=Yaw();
            Assert.Greater(right,6,"The GT points where it is sliding instead of crabbing sideways.");
            Assert.AreEqual(0,world.Car.rotation.eulerAngles.z,.01f,"Roll belongs to the sprung body, not the whole car.");
            var rival=go.transform.Find("Road traffic/Supercar");
            var initial=rival.rotation.eulerAngles.y;
            Drive(12,1);
            Assert.Greater(race.Enemies[0].Steering,0);
            Assert.Greater(rival.rotation.eulerAngles.y,initial);
            var neutral=race.SteeringVelocity;
            Drive(1,-1);
            Assert.Less(race.SteeringVelocity,neutral);
            Assert.Greater(Yaw(),0,"The yaw spring carries the car through the change of direction.");
            Drive(40,-1);
            Assert.Less(Yaw(),-6);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void PlayerDoesNotTurnIntoRoadBendsWithoutSteering()
    {
        var go=new GameObject("Road corner yaw");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(1);
            var track=TrackCache.Get(1);
            var outward=0;
            for(var i=0;i<13000&&race.Distance<1500*TrackSchedule.Stretch(1);i++)
            {
                race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
                world.RenderRace(race);
                if(race.Distance<110)continue;
                var yaw=Mathf.DeltaAngle(0,world.Car.rotation.eulerAngles.y);
                if(race.Finished)break;
                // Drift carried out of the previous, opposite bend may still point the car this way until the new bend's drift builds.
                if(Mathf.Abs(track.Curvature(race.Distance))>.007f/TrackSchedule.Stretch(1)&&race.Drift*Mathf.Sign(track.Curvature(race.Distance))<-1)
                {
                    Assert.LessOrEqual(track.Curvature(race.Distance)*yaw,0,$"The car must not turn itself into the bend at {race.Distance:0}.");
                    if(Mathf.Abs(yaw)>.2f)outward++;
                }
            }
            Assert.Greater(outward,0,"Only physical outward drift may turn the car without input.");
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void RoundedBannersAndMazeGeometryAreReadyAtLevelLoading()
    {
        var go=new GameObject("Premium precache");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            world.PrepareLevel(3);
            var board=go.transform.Find("Roadside signs and obstacles/Junction 0/World sign");
            Assert.IsNotNull(board.Find("Rounded rim"));
            Assert.Greater(board.GetComponent<MeshFilter>().sharedMesh.vertexCount,8);
            Assert.Less(board.GetComponent<MeshFilter>().sharedMesh.normals[0].z,0);
            var maze=go.transform.Find("Mini games/Island Maze");
            Assert.IsNotNull(maze);
            Assert.IsFalse(maze.gameObject.activeSelf);
            Assert.Greater(maze.Find("Island body").GetComponent<MeshFilter>().sharedMesh.vertexCount,0);
            Assert.Greater(world.WarmedVariants,0);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void LevelPreparationReportsVisibleProgressBeforeEachHeavyStage()
    {
        var go=new GameObject("Loading stages");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var stages=new System.Collections.Generic.List<float>();
            var details=new System.Collections.Generic.List<string>();
            var steps=world.PrepareLevelSteps(3,(progress,detail)=>{stages.Add(progress);details.Add(detail);});
            Assert.IsTrue(steps.MoveNext());Assert.AreEqual(.05f,stages[0]);
            Assert.IsTrue(steps.MoveNext());Assert.AreEqual(.4f,stages[1]);
            Assert.IsTrue(steps.MoveNext());Assert.AreEqual(.75f,stages[2]);
            Assert.IsTrue(steps.MoveNext());Assert.AreEqual(1,stages[3]);
            Assert.IsFalse(steps.MoveNext());
            CollectionAssert.AreEqual(new[]{"PREPARING LEVEL","BUILDING SCENERY","COMPILING SHADERS","READY"},details);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void UltraUsesPremiumResolutionAndRestoresHighSettings()
    {
        try
        {
            QuestPerformance.Apply(QualityPreset.Ultra,QuestTier.Quest3);
            Assert.AreEqual(1,Shader.GetGlobalFloat("_TVUltra"));
            Assert.AreEqual(65,QualitySettings.shadowDistance);
            Assert.AreEqual(1.6f,QualitySettings.lodBias);
            Assert.AreEqual(AnisotropicFiltering.ForceEnable,QualitySettings.anisotropicFiltering);
            QuestPerformance.Apply(QualityPreset.High,QuestTier.Quest3);
            Assert.AreEqual(0,Shader.GetGlobalFloat("_TVUltra"));
            Assert.AreEqual(36,QualitySettings.shadowDistance);
        }
        finally{QuestPerformance.Apply(QualityPreset.High,QuestTier.Quest3);}
    }

    [Test]
    public void WorldsAreNamedTerraAndNeonInHudAndRoadSigns()
    {
        var go=new GameObject("World names");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(1);
            world.RenderRace(race);hud.UpdateHud(race,false,false,false,1,"");
            var menu=HudCanvas(go).transform.Find("Menu/Detail").GetComponent<Text>();
            Assert.AreEqual("COUNTRYSIDE RUSH / TERRA",menu.text);
            race.SetWorld(WorldKind.Neon);world.RenderRace(race);hud.UpdateHud(race,false,false,false,1,"");
            Assert.AreEqual("NEON SKIES / NEON",menu.text);
            Assert.AreEqual("TERRA",ArcadeArt.WorldName(WorldKind.Terra));
            Assert.AreEqual("NEON",ArcadeArt.WorldName(WorldKind.Neon));
            Assert.IsNotNull(Resources.Load<Texture2D>("OpenRoad/RL_TERRA"));Assert.IsNotNull(Resources.Load<Texture2D>("OpenRoad/RL_NEON"));
            race.Start(2,RaceMode.LevelPreviewDemo);race.SteeringAssist=Assist.High;
            var junctionAt=TrackSchedule.Get(2).Junctions[0].At;
            for(var i=0;i<8000&&race.Distance<junctionAt-300;i++)
            {
                for(var j=0;j<race.Enemies.Length;j++)race.Enemies[j].Active=false;
                for(var j=0;j<race.EnemyShots.Length;j++)race.EnemyShots[j].Active=false;
                race.Step(RaceSimulation.FixedStep,new RaceInput(Mathf.Clamp(-race.Lateral*.75f,-1,1),true,false,false));
            }
            world.RenderRace(race);
            var junction=go.transform.Find("Roadside signs and obstacles/Junction 0");
            Assert.IsFalse(junction.gameObject.activeSelf);
            for(var i=0;i<900&&race.Distance<junctionAt-50;i++)
            {
                for(var j=0;j<race.Enemies.Length;j++)race.Enemies[j].Active=false;
                for(var j=0;j<race.EnemyShots.Length;j++)race.EnemyShots[j].Active=false;
                race.Step(RaceSimulation.FixedStep,HoldEdge(race,-1,TrackSchedule.Get(2).Junctions[0].At));
            }
            world.RenderRace(race);
            Assert.IsTrue(junction.gameObject.activeSelf,$"distance={race.Distance} lateral={race.Lateral} junction={TrackSchedule.Get(2).Junctions[0].At} state={race.State} phase={race.Phase} world={race.World}");
            var lettering=go.transform.Find("Roadside signs and obstacles/Junction 0/World sign/Lettering/Text").GetComponent<TextMesh>();
            Assert.AreEqual("NEON",lettering.text);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void WorldGatesPreviewTheDestinationAndClearAfterCrossingInBothDirections()
    {
        var go=new GameObject("World gate");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(1);
            var destination=go.transform.Find("Road/Destination road").GetComponent<MeshRenderer>();
            var preview=go.transform.Find("Road/Open Road destination");
            var effect=go.transform.Find("World gate effect");
            var junctions=TrackSchedule.Get(1).Junctions;
            void Drive(float distance,float steer)
            {
                for(var i=0;i<10000&&race.Distance<distance;i++)
                {race.Step(RaceSimulation.FixedStep,new RaceInput(steer==0?Mathf.Clamp(-race.Lateral*.5f,-1,1):Mathf.Clamp((steer*(race.RoadWidthAt*.5f-.4f)-race.Lateral)*3,-1,1),true,false,false));world.RenderRace(race);}
            }
            Drive(junctions[0].At-250,0);
            Drive(junctions[0].At-55,-1);
            Assert.IsTrue(destination.enabled);
            Assert.IsTrue(preview.gameObject.activeSelf);
            Assert.AreEqual("RL_Circuit",destination.sharedMaterial.mainTexture.name);
            Assert.AreEqual("RL_Orbit",preview.Find("Panorama").GetComponent<MeshRenderer>().sharedMaterial.mainTexture.name);
            Assert.AreEqual(2,destination.sharedMaterial.GetFloat("_TVGateSide"));
            Assert.Greater(Shader.GetGlobalVector("_TVGate").z,.3f);
            Assert.IsTrue(effect.gameObject.activeSelf);
            Assert.IsTrue(effect.Find("Destination veil").gameObject.activeSelf);
            Drive(junctions[0].At+12,-1);
            Assert.AreEqual(WorldKind.Neon,race.World,$"distance={race.Distance} lane={race.Lateral} width={TrackSchedule.Width(junctions[0].At,1)} junction={junctions[0].At} side={junctions[0].Side}");
            Assert.IsFalse(destination.enabled);
            Assert.IsFalse(preview.gameObject.activeSelf);
            Assert.IsTrue(effect.gameObject.activeSelf);
            Assert.AreEqual(0,Shader.GetGlobalVector("_TVGate").y);
            Drive(junctions[1].At-250,0);
            Drive(junctions[1].At-55,1);
            Assert.IsTrue(destination.enabled);
            Assert.AreEqual("RL_Raceway",destination.sharedMaterial.mainTexture.name);
            Assert.AreEqual("RL_Alpine",preview.Find("Panorama").GetComponent<MeshRenderer>().sharedMaterial.mainTexture.name);
            Drive(junctions[1].At+12,1);
            Assert.AreEqual(WorldKind.Terra,race.World);
            Assert.IsFalse(destination.enabled);
            Assert.IsTrue(effect.gameObject.activeSelf);
            Drive(junctions[1].At+30,0);
            Assert.IsFalse(effect.gameObject.activeSelf);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void NeonToTerraGatePreviewRemainsStableBeforeCrossing()
    {
        var go=new GameObject("World gate stability");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(1);race.SetWorld(WorldKind.Neon);
            var destination=go.transform.Find("Road/Destination road").GetComponent<MeshRenderer>();
            var junction=TrackSchedule.Get(1).Junctions[0];
            for(var i=0;i<10000&&race.Distance<junction.At-70;i++)
            {
                race.Step(RaceSimulation.FixedStep,new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false));
                world.RenderRace(race);
            }
            for(var i=0;i<1200&&race.Distance<junction.At-20&&!destination.enabled;i++)
            {
                race.Step(RaceSimulation.FixedStep,HoldEdge(race,-junction.Side,junction.At));
                world.RenderRace(race);
            }
            Assert.IsTrue(destination.enabled,$"distance={race.Distance} lateral={race.Lateral} junction={junction.At}");
            var texture=destination.sharedMaterial.mainTexture.name;
            Assert.AreEqual("RL_Raceway",texture);
            for(var i=0;i<400&&race.Distance<junction.At-6;i++)
            {
                race.Step(RaceSimulation.FixedStep,HoldEdge(race,i%2==0?junction.Side:-junction.Side,junction.At));
                world.RenderRace(race);
                Assert.IsTrue(destination.enabled,$"preview disappeared at distance={race.Distance} lateral={race.Lateral}");
                Assert.AreEqual(texture,destination.sharedMaterial.mainTexture.name);
            }
            for(var i=0;i<900&&race.Distance<junction.At+12;i++)
            {
                race.Step(RaceSimulation.FixedStep,HoldEdge(race,-junction.Side,junction.At));
                world.RenderRace(race);
            }
            Assert.AreEqual(WorldKind.Terra,race.World);
            Assert.IsFalse(destination.enabled);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void OpenRoadGTRollsItsBodyOnPlantedSpinningWheels()
    {
        var go=new GameObject("GT rig");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(1);
            world.RenderRace(race);
            var car=world.Car.Find("Supercar");
            var body=car.Find("Coachwork");
            var gear=car.Find("Running gear");
            var wheels=gear.Find("Wheels");
            var fl=wheels.Find("Wheel FL/Knuckle");var fr=wheels.Find("Wheel FR/Knuckle");var rr=wheels.Find("Wheel RR/Knuckle");
            var shadow=car.Find("Contact shadow");
            Assert.IsFalse(gear.GetComponent<MeshRenderer>().enabled);
            Assert.Less(fl.parent.localPosition.x,0);Assert.Less(fl.lossyScale.x,0);Assert.Greater(fr.lossyScale.x,0);
            Assert.Less(fl.Find("Caliper").GetComponent<MeshRenderer>().bounds.center.z,fl.position.z,"Mirrored left calipers stay behind the axle.");
            Assert.Less(fr.Find("Caliper").GetComponent<MeshRenderer>().bounds.center.z,fr.position.z);
            var rim=fr.Find("Rim");var start=rim.localRotation;
            for(var i=0;i<30;i++){race.Step(RaceSimulation.FixedStep,new RaceInput(1,true,false,false));world.RenderRace(race);}
            Assert.Greater(Quaternion.Angle(start,rim.localRotation),1);
            Assert.AreEqual(Quaternion.Angle(start,rim.localRotation),Quaternion.Angle(start,fl.Find("Rim").localRotation),.01f);
            Assert.Greater(Mathf.DeltaAngle(0,fr.localEulerAngles.y),5,"Front wheels steer into the turn.");
            Assert.AreEqual(fr.localRotation,fl.localRotation);
            Assert.AreEqual(0,Quaternion.Angle(Quaternion.identity,rr.localRotation),.01f);
            Assert.Greater(Mathf.DeltaAngle(0,body.localEulerAngles.z),.5f,"The body leans out of the turn.");
            Assert.AreEqual(0,Quaternion.Angle(Quaternion.identity,gear.localRotation),.01f,"Tyres stay flat on the road.");
            Assert.AreEqual(.04f,shadow.position.y,.005f,"The contact shadow sits on the asphalt.");
            race.SetWorld(WorldKind.SciFi);world.RenderRace(race);
            Assert.IsTrue(wheels.Find("Wheel RR/Pod").gameObject.activeInHierarchy);
            Assert.IsFalse(rr.Find("Rim").gameObject.activeSelf);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void JunctionsWarnAboutTheChangingLaneAndFinishGantryHasLegibleArt()
    {
        var go=new GameObject("Road signs");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(1);
            world.RenderRace(race);
            var junction=go.transform.Find("Roadside signs and obstacles/Junction 0");
            var sign=junction.Find("World sign");
            var junctionAt=TrackSchedule.Get(1).Junctions[0].At;
            for(var i=0;i<8000&&race.Distance<junctionAt-200;i++)race.Step(RaceSimulation.FixedStep,new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false));
            world.RenderRace(race);
            Assert.IsFalse(junction.gameObject.activeSelf);
            race.SteeringAssist=Assist.Off;
            for(var i=0;i<900&&race.Distance<junctionAt-20;i++)race.Step(RaceSimulation.FixedStep,HoldEdge(race,-1,junctionAt,true));
            world.RenderRace(race);
            Assert.IsTrue(junction.gameObject.activeSelf);
            Assert.AreEqual("RL_NEON",sign.GetComponent<MeshRenderer>().sharedMaterial.mainTexture.name);
            Assert.IsFalse(sign.Find("Lettering").gameObject.activeInHierarchy);
            var beam=junction.Find("Beam");
            Assert.Less(sign.localPosition.z,beam.localPosition.z-beam.localScale.z*.5f);
            Assert.Greater(sign.localScale.x,0);
            Assert.Less(junction.Find("Lane cue").localPosition.x,0);
            Assert.IsTrue(junction.Find("Lane cue").gameObject.activeInHierarchy);
            foreach(Transform part in junction)
                if(part.name=="Post")
                    Assert.LessOrEqual(Mathf.Abs(part.localPosition.x),beam.localScale.x*.5f);
            var finish=go.transform.Find("Roadside signs and obstacles/Finish");
            Assert.AreEqual("RL_FINISH",finish.Find("World sign").GetComponent<MeshRenderer>().sharedMaterial.mainTexture.name);
            race.Start(2);world.RenderRace(race);
            Assert.IsFalse(junction.Find("Lane cue").gameObject.activeSelf);
            Assert.IsFalse(finish.Find("World sign/Lettering").gameObject.activeSelf);
            Assert.AreEqual("FINISH!",finish.Find("World sign/Lettering/Text").GetComponent<TextMesh>().text);
        }
        finally {Object.DestroyImmediate(go);}
    }

    [Test]
    public void EveryLevelUsesThePremiumCarRoadHudAndWorldPalettes()
    {
        var go=new GameObject("All premium levels");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();
            var canvas=HudCanvas(go).transform;
            var car=world.Car.Find("Supercar/Coachwork").GetComponent<MeshFilter>();
            var road=go.transform.Find("Road/Authored road").GetComponent<MeshRenderer>();
            var sky=go.transform.Find("Road/Open Road scenery/Panorama").GetComponent<MeshRenderer>();
            for(var level=1;level<=20;level++)
            {
                race.Start(level);world.RenderRace(race);hud.UpdateHud(race,true,false,false,level,"");
                Assert.AreEqual("Body",car.sharedMesh.name, "Level "+level);
                Assert.AreEqual("TurboVerse/OpenRoad",road.sharedMaterial.shader.name);
                Assert.IsTrue(canvas.Find("Open Road HUD").gameObject.activeSelf);
                Assert.AreEqual("TIME "+RaceResult.Clock(TrackSchedule.Duration(level)),canvas.Find("Open Road HUD/Dashboard/Score tab/Time").GetComponent<Text>().text);
                Assert.AreEqual("LEVEL "+level.ToString("D2")+" / 20",canvas.Find("Open Road HUD/Dashboard/Score tab/Level").GetComponent<Text>().text);
                Assert.IsNull(canvas.Find("Open Road HUD/Dashboard/Position wing"));
                Assert.IsTrue(sky.gameObject.activeSelf);
                Assert.AreEqual(level==1?"RL_Alpine":"Theme sky "+level,sky.sharedMaterial.mainTexture.name);
                race.SetWorld(WorldKind.Neon);world.RenderRace(race);
                Assert.AreEqual("RL_Orbit",sky.sharedMaterial.mainTexture.name);
                Assert.AreEqual("RL_Circuit",road.sharedMaterial.mainTexture.name);
            }
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void PremiumHudShowsBonusInstructionsOnTheMainRoad()
    {
        var go=new GameObject("Premium mini HUD");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(2,RaceMode.LevelPreviewDemo);
            for(var i=0;i<4000&&race.Phase==RacePhase.Road&&!race.EntryAhead;i++)race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
            world.RenderRace(race);hud.UpdateHud(race,true,false,false,3,"");
            var status=HudCanvas(go).transform.Find("Open Road HUD/Mini status").GetComponent<Text>();
            Assert.AreEqual(RacePhase.Road,race.Phase);
            Assert.IsTrue(status.gameObject.activeSelf);
            Assert.AreEqual("TUNNEL BREAKER",status.text);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [TestCase(2,RacePhase.TunnelBreaker)]
    [TestCase(3,RacePhase.Maze)]
    [TestCase(4,RacePhase.SpaceBattle)]
    public void RaceHudIsHiddenThroughoutMiniGamesAndReturnsToTheRoad(int level,RacePhase mini)
    {
        var go=new GameObject("Mini HUD visibility");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(level,RaceMode.LevelPreviewDemo,7);
            var canvas=HudCanvas(go).transform;
            var display=canvas.Find("Open Road HUD");
            var notifications=canvas.Find("Road notifications");
            var previous=RacePhase.Road;
            var sawMini=false;var returned=false;
            hud.UpdateHud(race,true,false,false,level,"");
            Assert.IsTrue(display.gameObject.activeSelf);
            for(var i=0;i<60*260&&!race.Finished;i++)
            {
                race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
                if(race.Phase!=previous)
                {
                    hud.UpdateHud(race,true,false,false,level,"");
                    Assert.AreEqual(race.Phase==RacePhase.Road,display.gameObject.activeSelf,race.Phase.ToString());
                    Assert.AreEqual(race.Phase==RacePhase.Road,notifications.gameObject.activeSelf,race.Phase.ToString());
                    if(race.Phase==RacePhase.Road&&sawMini){returned=true;break;}
                    previous=race.Phase;
                }
                if(race.Phase==mini&&!sawMini)
                {
                    sawMini=true;
                    hud.Notify(race,GameEvent.MazeWall);
                    race.Pause();hud.UpdateHud(race,true,true,false,level,"");
                    Assert.IsTrue(canvas.Find("Menu").gameObject.activeSelf,"The pause menu remains available");
                    Assert.IsFalse(display.gameObject.activeSelf);
                    race.Resume();
                }
            }
            Assert.IsTrue(sawMini);
            Assert.IsTrue(returned);
            Assert.IsTrue(display.gameObject.activeSelf);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void WorldGatesAlsoPreviewThemedDestinationsOnLaterLevels()
    {
        var go=new GameObject("Later world gates");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();
            var destination=go.transform.Find("Road/Destination road").GetComponent<MeshRenderer>();
            var sky=go.transform.Find("Road/Open Road destination/Panorama").GetComponent<MeshRenderer>();
            foreach(var level in new[]{2,5,6,20})
            {
                race.Start(level,RaceMode.LevelPreviewDemo);
                var junction=TrackSchedule.Get(level).Junctions[0];
                for(var i=0;i<10000&&race.Distance<junction.At-300;i++)
                    race.Step(RaceSimulation.FixedStep,new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false));
                world.RenderRace(race);
                Assert.IsFalse(destination.enabled,"Level "+level+" center lane");
                for(var i=0;i<600&&race.Distance<junction.At-20;i++)
                    race.Step(RaceSimulation.FixedStep,HoldEdge(race,junction.Side,junction.At));
                world.RenderRace(race);
                Assert.IsTrue(destination.enabled,$"Level {level} distance={race.Distance} lateral={race.Lateral} junction={junction.At} state={race.State}");
                Assert.AreEqual("RL_Orbit",sky.sharedMaterial.mainTexture.name);
                race.Start(level,RaceMode.LevelPreviewDemo);race.SetWorld(WorldKind.Neon);
                for(var i=0;i<10000&&race.Distance<junction.At-5;i++)
                    race.Step(RaceSimulation.FixedStep,race.Distance<junction.At-300?new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false):HoldEdge(race,-junction.Side,junction.At));
                world.RenderRace(race);
                Assert.IsTrue(destination.enabled,"Level "+level+" reverse");
                Assert.AreEqual("Theme sky "+level,sky.sharedMaterial.mainTexture.name);
            }
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void RoadMarkingsSceneryAndUpgradesApproachThePlayerTogether()
    {
        var go=new GameObject("Moving course");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();
            world.Build();
            var race=new RaceSimulation();
            race.Start(1);
            race.Pickups[0]=new Pickup { Active=true,Kind="shield",At=39 };
            race.Enemies[0]=new Enemy { Active=true,Variant=2,Health=3,Branch=1,X=4,Z=-30,FireTimer=5 };
            world.RenderRace(race);
            var tree=go.transform.Find("Real world/Grove 3");
            var marker=go.transform.Find("Road traffic/Road upgrade");
            var icon=marker.Find("Pickup icon").GetComponent<MeshRenderer>();
            Assert.AreEqual("Shield_Real",icon.sharedMaterial.mainTexture.name);
            var mesh=go.transform.Find("Road/Authored road").GetComponent<MeshFilter>().sharedMesh;
            var start=tree.position.z;
            var startUV=mesh.uv[0].y;
            var rival=go.transform.Find("Road traffic/Supercar");
            var body=rival.Find("Coachwork").GetComponent<MeshRenderer>();
            var rim=rival.Find("Running gear/Wheels/Wheel FL/Knuckle/Rim").gameObject;
            var pod=rival.Find("Running gear/Wheels/Wheel FL/Pod").gameObject;
            var paint=body.sharedMaterial;
            Assert.IsTrue(rim.activeSelf);Assert.IsFalse(pod.activeSelf);
            race.Enemies[0].Variant=1;
            world.RenderRace(race);
            Assert.AreNotSame(paint,body.sharedMaterial);
            Assert.AreEqual(start,tree.position.z);
            Assert.AreEqual(startUV,mesh.uv[0].y);
            for(var i=0;i<60;i++) race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,true));
            world.RenderRace(race);
            Assert.AreEqual(race.Distance,start-tree.position.z,.05f);
            Assert.AreEqual(tree.position.z,marker.position.z,.05f);
            Assert.Greater(mesh.uv[0].y,startUV);
            Assert.IsTrue(go.transform.Find("Road traffic/Player shot").gameObject.activeInHierarchy);
            race.SetWorld(WorldKind.SciFi);
            world.RenderRace(race);
            Assert.AreEqual("Shield_SciFi",icon.sharedMaterial.mainTexture.name);
            Assert.IsFalse(rim.activeSelf);Assert.IsTrue(pod.activeSelf);
            var shelf=go.transform.Find("Sci-fi world/Floating shelf 3");
            Assert.AreEqual(tree.position.z,shelf.position.z,.05f);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void BothWorldsHaveTheirOwnRoadAndSkyPalette()
    {
        Assert.AreNotEqual(ArcadeArt.WorldColor(WorldKind.Real),ArcadeArt.WorldColor(WorldKind.SciFi));
        var real=ArcadeArt.RoadTexture(WorldKind.Real);
        var sci=ArcadeArt.RoadTexture(WorldKind.SciFi);
        Assert.AreEqual(128,real.width);
        Assert.AreNotEqual(real.GetPixel(0,0),sci.GetPixel(0,0));
        Object.DestroyImmediate(real);Object.DestroyImmediate(sci);
    }

    [Test]
    public void ArcadeRoadAndGaugesAreProceduralMeshes()
    {
        var box=ArcadeArt.BoxMesh(Vector3.one);
        var wedge=ArcadeArt.WedgeMesh(2,3,4);
        var ring=ArcadeArt.RingMesh(1,0.8f);
        var mountain=ArcadeArt.MountainMesh();
        Assert.AreEqual(36,box.triangles.Length);
        Assert.AreEqual(18,wedge.triangles.Length);
        Assert.AreEqual(288,ring.triangles.Length);
        Assert.AreEqual(180,mountain.triangles.Length);
        Object.DestroyImmediate(box);Object.DestroyImmediate(wedge);Object.DestroyImmediate(ring);Object.DestroyImmediate(mountain);
    }

    [Test]
    public void WorldBuildsRealAndSciFiAndCanSwitchWithoutRebuilding()
    {
        var camera=new GameObject("Arcade test camera",typeof(Camera));camera.tag="MainCamera";
        var go=new GameObject("Arcade world test");
        var world=go.AddComponent<ArcadeWorld>();
        world.Build();
        var real=go.transform.Find("Real world");var sci=go.transform.Find("Sci-fi world");
        Assert.IsNotNull(real);Assert.IsNotNull(sci);
        Assert.IsTrue(real.gameObject.activeSelf);Assert.IsFalse(sci.gameObject.activeSelf);
        world.SetWorld(WorldKind.SciFi);
        Assert.IsFalse(real.gameObject.activeSelf);Assert.IsTrue(sci.gameObject.activeSelf);
        world.Advance(0.05f,20,2,true);
        Assert.AreEqual(20,world.Travel);
        Assert.AreEqual(2,world.Car.position.x);
        Object.DestroyImmediate(go);Object.DestroyImmediate(camera);
    }

    [Test]
    public void HudAnchorsTheScoreAndGaugesToTheRig()
    {
        var camera=new GameObject("Hud test camera",typeof(Camera));camera.tag="MainCamera";
        var go=new GameObject("Hud test");var world=go.AddComponent<ArcadeWorld>();world.Build();
        var hud=go.AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
        var score=HudCanvas(go).transform.Find("Race/Score backing/Score").GetComponent<Text>();
        var race=new RaceSimulation();race.Start(2);race.AddPickup(123);
        hud.UpdateHud(race,true,false,false,2,string.Empty);
        Assert.AreEqual("000123",score.text);
        Assert.IsNotNull(score.font);
        Assert.AreEqual(FontStyle.BoldAndItalic,score.fontStyle);
        Assert.AreEqual(world.Rig,HudCanvas(go).transform.parent);
        Object.DestroyImmediate(go);Object.DestroyImmediate(camera);
    }
}
