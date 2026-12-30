using NUnit.Framework;
using TurboVerse;
using UnityEngine;

public sealed class DragRaceTests
{
    [Test]
    public void DragRacesSitBetweenFiveAndSixAndThirteenAndFourteen()
    {
        Assert.AreEqual(22,Progression.Count);
        Assert.AreEqual(Progression.DragOne,Progression.Next(5));
        Assert.AreEqual(6,Progression.Next(Progression.DragOne));
        Assert.AreEqual(Progression.DragTwo,Progression.Next(13));
        Assert.AreEqual(14,Progression.Next(Progression.DragTwo));
        Assert.IsTrue(Progression.IsLast(20));
        Assert.AreEqual(10,Progression.DragTarget(Progression.DragOne));
        Assert.AreEqual(14,Progression.DragTarget(Progression.DragTwo));
        Assert.AreEqual(Progression.Slot(6)+1,Progression.StageFromLegacy(6));
        var race=new RaceSimulation();race.Start(5,RaceMode.Campaign);race.CompleteLevel(100);race.Next();
        Assert.AreEqual(Progression.DragOne,race.Level);Assert.IsTrue(race.Drag);
    }

    [Test]
    public void SandOutbackCoastAndDragLevelsAreFlatWhileMountainsKeepTheirHills()
    {
        foreach(var level in new[]{4,5,6,18,19,20,21,22})
        {
            Assert.IsTrue(TrackSchedule.Flat(level),level.ToString());
            for(var at=0f;at<TrackSchedule.Distance;at+=250)Assert.AreEqual(0,TrackSchedule.Elevation(level,at),.0001f,level+" at "+at);
        }
        foreach(var level in new[]{1,11,15})Assert.IsFalse(TrackSchedule.Flat(level));
    }

    [TestCase(10)]
    [TestCase(14)]
    public void RivalFinishesTheRunwayExactlyOnTheTargetAverage(int target)
    {
        var time=RaceSimulation.RivalFinishTime(target);
        Assert.AreEqual(RaceSimulation.DragLength,RaceSimulation.RivalAt(target,time),.01f);
        Assert.AreEqual(target,RaceSimulation.DragLength/time/RaceSimulation.DragUnit,.0001f);
        Assert.Less(RaceSimulation.RivalAt(target,time-.1f),RaceSimulation.DragLength);
    }

    private static RaceSimulation Drag(int level)
    {
        var race=new RaceSimulation();race.Start(level,RaceMode.ExplicitLevel);
        for(var i=0;i<race.DragCars.Length;i++)race.DragCars[i].Active=false;
        return race;
    }

    private static float SteerToNextTurbo(RaceSimulation race)
    {
        var target=race.Lateral;var nearest=float.MaxValue;
        foreach(var p in race.Pickups)if(p.Active&&p.At>race.Distance-1&&p.At<nearest){nearest=p.At;target=p.Lane;}
        return Mathf.Clamp((target-race.Lateral)*.8f-race.SteeringVelocity*.05f,-1,1);
    }

    [TestCase(Progression.DragOne,6)]
    [TestCase(Progression.DragTwo,14)]
    public void ChainingTurbosBeatsTheTargetButFullThrottleAloneLoses(int level,int next)
    {
        var race=Drag(level);
        for(var i=0;i<60*200&&race.State==RaceState.Playing;i++)race.Step(RaceSimulation.FixedStep,new RaceInput(SteerToNextTurbo(race),true,false,false));
        Assert.AreEqual(RaceState.Complete,race.State,"Average x"+race.DragAverage);
        Assert.GreaterOrEqual(race.DragAverage,race.DragTarget);
        Assert.AreEqual(Progression.Slot(next)+1,race.Unlocked);
        var plain=Drag(level);
        for(var i=0;i<plain.Pickups.Length;i++)plain.Pickups[i].Active=false;
        for(var i=0;i<60*200&&plain.State==RaceState.Playing;i++)plain.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
        Assert.AreEqual(RaceState.Over,plain.State,"Average x"+plain.DragAverage);
    }

    [Test]
    public void AFasterRivalWinsWhenThePlayerFallsShortOfTheTarget()
    {
        var race=Drag(Progression.DragTwo);
        for(var i=0;i<race.Pickups.Length;i++)race.Pickups[i].Active=false;
        for(var i=0;i<60*200&&race.State==RaceState.Playing;i++)race.Step(RaceSimulation.FixedStep,new RaceInput(0,false,false,false));
        Assert.AreEqual(RaceState.Over,race.State);
        Assert.Less(race.Distance,RaceSimulation.DragLength);
        Assert.Less(race.Damage,100);
    }

    [Test]
    public void OncomingCarsAndRunwayBarriersDamageThePlayer()
    {
        var race=Drag(Progression.DragOne);
        race.DragCars[0]=new DragCar{Active=true,At=race.Distance+1,X=race.Lateral,Speed=20};
        race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
        Assert.Greater(race.Damage,0);Assert.IsFalse(race.DragCars[0].Active);
        var walled=Drag(Progression.DragOne);
        typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Lateral)).SetValue(walled,RaceSimulation.DragHalfWidth-.5f);
        walled.Step(RaceSimulation.FixedStep,new RaceInput(1,true,false,false));
        Assert.Greater(walled.Damage,0);
        Assert.Less(walled.Lateral,RaceSimulation.DragHalfWidth);
    }

    [Test]
    public void DragStartPlacesTurbosAndOncomingTrafficOutsideTheRivalLane()
    {
        var race=new RaceSimulation();race.Start(Progression.DragTwo,RaceMode.ExplicitLevel);
        var turbos=0;foreach(var p in race.Pickups)if(p.Active&&p.Kind=="turbo")turbos++;
        Assert.AreEqual(17,turbos);
        var last=race.Pickups[0];
        for(var i=1;i<turbos;i++)
        {
            var p=race.Pickups[i];
            Assert.Less(p.At-last.At,600,"A 3 s turbo must reach the next one.");
            Assert.LessOrEqual(Mathf.Abs(p.Lane-last.Lane),2*RaceSimulation.DragLaneWidth+.01f);
            last=p;
        }
        var cars=0;foreach(var c in race.DragCars)if(c.Active){cars++;Assert.Greater(Mathf.Abs(c.X-RaceSimulation.DragLaneX(3)),1.5f);}
        Assert.Greater(cars,90);
    }

    [Test]
    public void AirfieldViewShowsTheRunwayAndHidesTheCircuitRoad()
    {
        var go=new GameObject("Drag view");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(Progression.DragOne,RaceMode.ExplicitLevel);
            race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
            world.RenderRace(race);
            Assert.IsTrue(world.DragStrip.Render(race));
            Assert.AreEqual(0,Mathf.DeltaAngle(0,world.Car.rotation.eulerAngles.x),.01f);
            race.Exit();
            Assert.IsFalse(world.DragStrip.Render(race));
        }
        finally{Object.DestroyImmediate(go);}
    }

    [TestCase(21)] [TestCase(22)]
    public void AirfieldHasClearBlueSkyLargeSunAndDetailedParkedAircraft(int level)
    {
        var go=new GameObject("Detailed airfield");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(level,RaceMode.ExplicitLevel);
            world.RenderRace(race);
            var sky=go.transform.Find("Arcade sky").GetComponent<MeshRenderer>();
            Assert.IsTrue(sky.enabled);
            Assert.Greater(sky.sharedMaterial.GetColor("_SkyTop").b,sky.sharedMaterial.GetColor("_SkyTop").r);
            var sun=go.transform.Find("Sun");
            Assert.IsTrue(sun.gameObject.activeSelf);
            Assert.GreaterOrEqual(sun.localScale.x,24);
            Assert.IsTrue(go.transform.Find("Sun halo").gameObject.activeSelf);
            Assert.AreEqual("day",TrackData.Get(level).Lighting);
            var airfield=go.transform.Find("Airfield drag strip");
            var hangar=airfield.Find("Hangar");
            Assert.IsNotNull(hangar.Find("Hangar detail").GetComponent<MeshFilter>().sharedMesh);
            Assert.IsNotNull(hangar.Find("Hangar lamp"));
            Assert.IsNotNull(hangar.Find("Airfield sign").GetComponent<TextMesh>());
            var plane=airfield.Find("Parked plane");
            Assert.Greater(plane.Find("Aircraft body").GetComponent<MeshFilter>().sharedMesh.vertexCount,100);
            Assert.IsNotNull(plane.Find("Plane beacon"));
            Assert.IsNotNull(plane.Find("Airfield sign"));
            race.Start(1);world.RenderRace(race);
            Assert.IsFalse(sky.enabled);
            Assert.IsFalse(go.transform.Find("Sun halo").gameObject.activeSelf);
        }
        finally{Object.DestroyImmediate(go);}
    }

    [Test]
    public void SpaceBattleHeadlightsPointInTheDirectionOfTravel()
    {
        var go=new GameObject("Space headlights");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=new RaceSimulation();race.Start(4,RaceMode.LevelPreviewDemo,7);
            for(var i=0;i<60*260&&race.Phase!=RacePhase.SpaceBattle&&!race.Finished;i++)race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
            Assert.AreEqual(RacePhase.SpaceBattle,race.Phase);
            world.RenderRace(race);
            var minis=go.GetComponentInChildren<MiniGameViews>(true);
            Assert.Greater(Vector3.Dot(minis.HeadlightDirection,world.Car.forward),.99f);
            Assert.Greater(Vector3.Dot(minis.HeadlightDirection,go.transform.forward),.9f);
        }
        finally{Object.DestroyImmediate(go);}
    }
}
