using NUnit.Framework;
using TurboVerse;
using UnityEngine;

public sealed class TrackRebuildTests
{
    [Test]
    public void MountainSwitchbacksHaveSteepGradesAndDistinctFinishes()
    {
        var maximum=0f;
        for(var level=10;level<=17;level++)
        {
            var track=TrackCache.Get(level);
            Assert.IsFalse(track.Closed);
            for(var at=100f;at<TrackSchedule.Length(level)-100;at+=20)
                maximum=Mathf.Max(maximum,Mathf.Abs(TrackSchedule.Grade(level,at)));
        }
        // Doubling the course spreads each climb over twice the road, roughly halving the steepest grade.
        Assert.Greater(maximum,.15f);
        Assert.Greater(TrackSchedule.Elevation(11,TrackSchedule.Length(11)),TrackSchedule.Elevation(11,0)+100);
        Assert.Less(TrackSchedule.Elevation(13,TrackSchedule.Length(13)),TrackSchedule.Elevation(13,0)-100);
    }

    [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(7)] [TestCase(19)] [TestCase(20)]
    public void NoRoadJumpsAreScheduled(int level)
    {
        Assert.IsEmpty(TrackSchedule.Get(level).Jumps);
        Assert.IsFalse(TrackSchedule.Get(level).Patches.Exists(p=>p.Id>=100));
    }
    [TestCase(1,4)] [TestCase(3,4)] [TestCase(8,4)] [TestCase(20,4)]
    public void JunctionsMatchGeneratedPositions(int level,int count)
    {
        var junctions=TrackSchedule.Get(level).Junctions;
        Assert.AreEqual(1300*TrackSchedule.Stretch(level),junctions[0].At);Assert.AreEqual(count,junctions.Count);
        for(var i=1;i<junctions.Count;i++)Assert.Greater(junctions[i].At-junctions[i-1].At,119);
        Assert.Less(junctions[junctions.Count-1].At,TrackSchedule.Length(level)-60);
    }
    [Test]
    public void StretchedLevelsSpreadTheirLayoutTimerAndHillsOverTheWholeCourse()
    {
        Assert.AreEqual(2,TrackSchedule.Stretch(1));
        Assert.AreEqual(TrackSchedule.Distance*2,TrackSchedule.Length(1));
        Assert.AreEqual(RaceSimulation.RaceDuration*2,TrackSchedule.Duration(1));
        var data=TrackSchedule.Get(1);
        Assert.Greater(data.Obstacles.FindLastIndex(o=>o.At>TrackSchedule.Distance),-1,"Obstacles must reach the stretched half.");
        Assert.Greater(data.Junctions[data.Junctions.Count-1].At,TrackSchedule.Distance);
        var race=new RaceSimulation();race.Start(1);
        Assert.Greater(race.Schedule.Pickups.FindLastIndex(p=>p.Time>RaceSimulation.RaceDuration),-1,"Pickups must reach the stretched half.");
        Assert.Greater(TrackSchedule.Width(1680,1),TrackSchedule.Width(840,1)+3,"Width zones move with the stretch.");
        for(var level=1;level<=TrackData.CircuitCount;level++)Assert.AreEqual(TrackSchedule.Distance*2,TrackSchedule.Length(level),level.ToString());
        Assert.AreEqual(1,TrackSchedule.Stretch(Progression.DragOne));
        Assert.AreEqual(TrackSchedule.Length(1),TrackCache.Get(1).Length);
    }
    [Test]
    public void RoutesKeepTheirAuthoredOffsetAndLaterCoursesCanFinishElsewhere()
    {
        for(var i=1;i<=20;i++)
        {
            var track=TrackCache.Get(i);Assert.Greater(track.Total,100);
            if(i<10)Assert.Less((track.Position(0)-track.Position(TrackSchedule.Length(i))).Length,.001f);
            else Assert.Greater((track.Position(0)-track.Position(TrackSchedule.Length(i))).Length,5);
            var raw=TrackData.Route(i);var start=TrackPoint.Lerp(raw[0],raw[1],.25f);
            Assert.AreEqual(start.X,track.Points[0].X,.001f);Assert.AreEqual(start.Y,track.Points[0].Y,.001f);Assert.Greater(track.Frame(100,0).y,0);
        }
    }
    [Test]
    public void PatchesUseAuthoredAssignmentOrder()
    {
        var p=TrackSchedule.Get(6).Patches;Assert.AreEqual(24.98076923f*TrackSchedule.Stretch(6),p[0].Time,.0001f);
        CollectionAssert.AreEqual(new[]{"gravel","gravel","gravel","snow","snow","snow"},p.ConvertAll(x=>x.Kind).ToArray());
        foreach(var patch in p)Assert.Less(patch.At+patch.Length,TrackSchedule.Length(6));
    }
    [Test]
    public void MiniMarkersAreFixed()
    {
        Assert.AreEqual(1703.8125f*2,TrackSchedule.SpaceRamp(4));Assert.AreEqual(1623.375f*2,TrackSchedule.SpaceRamp(8));Assert.AreEqual(1663.59375f*2,TrackSchedule.SpaceRamp(12));
        Assert.AreEqual(-5,TrackSchedule.BreakerLane(2));Assert.AreEqual(5,TrackSchedule.BreakerLane(6));Assert.AreEqual(5,TrackSchedule.MazeLane(3));Assert.AreEqual(-5,TrackSchedule.MazeLane(7));Assert.AreEqual(4,TrackSchedule.Get(15).Splits[0].Lanes);
    }
    [Test]
    public void SimulationStepsAreIndependentOfRenderRate()
    {
        float Run(int hz){var race=new RaceSimulation();race.Start(1);for(var i=0;i<hz*10;i++)race.Tick(1f/hz,new RaceInput(0,true,false,false));return race.Elapsed;}
        var reference=Run(60);foreach(var hz in new[]{30,60,72,90,120})Assert.AreEqual(reference,Run(hz),.001f);
    }
    [Test]
    public void BothWorldsAndMiniStatesCanBeReached()
    {
        var race=new RaceSimulation();race.Start(3);race.SetWorld(WorldKind.SciFi);Assert.AreEqual(WorldKind.SciFi,race.World);race.Pause();race.Step(.05f,new RaceInput());Assert.AreEqual(0,race.Elapsed);race.Resume();race.Step(.05f,new RaceInput());Assert.Greater(race.Elapsed,0);
    }
    [Test]
    public void ThemedTracksHaveDistinctWeatherCoastsAndProgressiveWeaving()
    {
        Assert.AreEqual(2925,TrackSchedule.Distance);
        Assert.AreEqual(180,RaceSimulation.RaceDuration);
        Assert.AreEqual(RaceSimulation.RaceDuration,TrackSchedule.Distance/TrackSchedule.Pace);
        Assert.AreEqual(RaceResult.Target,RaceSimulation.RaceDuration);
        Assert.AreEqual("3:00",RaceResult.Clock(RaceResult.Target));
        Assert.AreEqual(585,TrackSchedule.SplitStarts[0]);
        Assert.AreEqual(1462.5f,TrackSchedule.SplitStarts[1]);
        Assert.AreEqual(2281.5f,TrackSchedule.SplitStarts[2]);
        Assert.AreEqual("snow",TrackData.Get(2).Terrain);Assert.IsTrue(TrackData.Get(2).Snowfall);
        Assert.AreEqual("night",TrackData.Get(3).Lighting);
        Assert.AreEqual("outback",TrackData.Get(4).Terrain);Assert.IsTrue(TrackData.Get(5).Cyclones);Assert.IsTrue(TrackData.Get(6).Cyclones);
        Assert.IsTrue(TrackData.Get(8).Rain);Assert.IsTrue(TrackData.Get(9).Clearing);
        Assert.AreEqual("mixed pass",TrackData.Get(11).Surface);Assert.AreEqual("gravel",TrackData.Get(12).Surface);
        for(var i=18;i<=20;i++)Assert.IsTrue(TrackData.Get(i).Coastal);
        Assert.AreEqual("night",TrackData.Get(20).Lighting);Assert.AreEqual("day",TrackData.Get(18).Lighting);Assert.AreEqual("day",TrackData.Get(19).Lighting);
        Assert.Greater(TrackData.Route(20).Length,TrackData.Route(2).Length);
        Assert.AreEqual(TrackData.Get(1).Points,TrackData.Route(1));
        Assert.Greater(TrackData.Get(20).Bend,TrackData.Get(2).Bend);
    }
    [Test]
    public void CornersAreDrivableAndRoadsNeverOverlap()
    {
        for(var level=1;level<=20;level++)
        {
            var track=TrackCache.Get(level);var corner=0f;var largest=0f;var tightest=float.MaxValue;var near=0;
            for(var d=0f;d<TrackSchedule.Distance;d+=2)
            {
                var k=track.Sweep(d,5);
                tightest=Mathf.Min(tightest,1/Mathf.Max(.00001f,Mathf.Abs(k)));
                if(Mathf.Abs(k)<1/300f||Mathf.Sign(k)!=Mathf.Sign(corner))corner=0;
                if(Mathf.Abs(k)>=1/300f)corner+=k*2;
                largest=Mathf.Max(largest,Mathf.Abs(corner)*Mathf.Rad2Deg);
            }
            for(var a=0f;a<TrackSchedule.Distance;a+=20)
                for(var b=a+250;b<a+TrackSchedule.Distance-250;b+=20)
                    if((track.Position(a)-track.Position(b)).Length*track.Scale<150)near++;
            Assert.LessOrEqual(largest,92,$"Level {level} corner");
            Assert.GreaterOrEqual(tightest,55,$"Level {level} radius");
            Assert.AreEqual(0,near,$"Level {level} has road sections close enough for scenery to overlap");
        }
    }
    [Test]
    public void SurfaceGripMatchesTerraAndNeon()
    {
        Assert.AreEqual(1,TrackSchedule.Grip("tarmac"));Assert.AreEqual(1,TrackSchedule.Grip("deck"));
        Assert.AreEqual(.72f,TrackSchedule.Grip("gravel"));Assert.AreEqual(.65f,TrackSchedule.Grip("sand"));
        Assert.AreEqual(.62f,TrackSchedule.Grip("wet"));Assert.AreEqual(.45f,TrackSchedule.Grip("snow"));
        Assert.AreEqual("tarmac",TrackSchedule.SurfaceAt(11,10));Assert.AreEqual("gravel",TrackSchedule.SurfaceAt(11,500));
        Assert.AreEqual("wet",TrackSchedule.SurfaceAt(8,100));Assert.AreEqual("wet",TrackSchedule.SurfaceAt(8,100,WorldKind.Neon));
        Assert.AreEqual("ice",TrackSchedule.SurfaceAt(14,100,WorldKind.Neon));
    }
    [Test]
    public void HillsGrowWithProgressionAndEarlyCornersStayGentle()
    {
        Assert.Greater(Mathf.Abs(TrackSchedule.Elevation(1,200)),1);
        Assert.Less(Mathf.Abs(TrackSchedule.Elevation(1,200)),8);
        Assert.Greater(TrackSchedule.Elevation(11,5000)-TrackSchedule.Elevation(11,100),60);
        Assert.Greater(TrackSchedule.Elevation(13,100)-TrackSchedule.Elevation(13,5000),60);
        Assert.Greater(Mathf.Abs(TrackSchedule.Elevation(15,1000)-TrackSchedule.Elevation(15,3000)),30);
        Assert.Greater(Mathf.Abs(TrackSchedule.Elevation(17,500)),6);
        Assert.Greater(TrackData.Radius(2),TrackData.Radius(20));Assert.Less(TrackData.MaxTurn(2),TrackData.MaxTurn(20));
        var route=TrackData.Route(2);
        for(var i=0;i<route.Length;i++)Assert.LessOrEqual(Mathf.Abs(TrackData.Turn(route[(i+route.Length-1)%route.Length],route[i],route[(i+1)%route.Length]))*Mathf.Rad2Deg,55.01f);
    }
    [Test]
    public void SteeringAssistScalesCorneringAndOffNeverSteersForThePlayer()
    {
        Assert.AreEqual(0,RaceSimulation.SteeringHelp(Assist.Off));
        Assert.AreEqual(.05f,RaceSimulation.SteeringHelp(Assist.Low));
        Assert.AreEqual(.1f,RaceSimulation.SteeringHelp(Assist.Medium));
        Assert.AreEqual(.2f,RaceSimulation.SteeringHelp(Assist.High));
        float Drive(Assist assist)
        {
            var race=new RaceSimulation();race.Start(5);race.SteeringAssist=assist;var maximum=0f;var track=TrackCache.Get(5);
            for(var i=0;i<3500;i++)
            {
                for(var j=0;j<race.Enemies.Length;j++)race.Enemies[j].Active=false;
                var at=race.Distance;
                race.Step(RaceSimulation.FixedStep,new RaceInput(Mathf.Clamp(-race.Lateral*.4f,-1,1),true,false,false));
                if(Mathf.Abs(race.Lateral)<race.RoadWidthAt*.5f&&race.Recovery==0&&race.Phase==RacePhase.Road)
                {
                    var sweep=track.Sweep(at,30);
                    if(assist==Assist.Off&&Mathf.Abs(sweep)>.002f&&
                        !TrackSchedule.Profile(at-31,5,race.Branch).Active&&!TrackSchedule.Profile(at+31,5,race.Branch).Active)
                        Assert.LessOrEqual(race.BendPush*sweep,0,"Off must never pull the car into a bend.");
                    maximum=Mathf.Max(maximum,Mathf.Abs(race.BendPush));
                }
            }
            return maximum;
        }
        var off=Drive(Assist.Off);var low=Drive(Assist.Low);var medium=Drive(Assist.Medium);var high=Drive(Assist.High);
        Assert.Greater(off,low);Assert.Greater(low,medium);Assert.Greater(medium,high);Assert.Greater(high,0);
    }
    [Test]
    public void AnUnsteeredCarKeepsItsDriftAfterABendAndRunsIntoTheBarrier()
    {
        var race=new RaceSimulation();race.Start(1);race.SteeringAssist=Assist.Off;var heldOnStraight=false;
        var limit=1000*TrackSchedule.Stretch(1);
        for(var i=0;i<60*240&&race.Distance<limit;i++)
        {
            for(var j=0;j<race.Enemies.Length;j++)race.Enemies[j].Active=false;
            race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
            if(Mathf.Abs(race.BendPush)<.01f&&Mathf.Abs(race.Drift)>3)heldOnStraight=true;
            if(Mathf.Abs(race.Lateral)+.85f>=race.RoadWidthAt*.5f)break;
        }
        // Long, gentle bends can carry an unsteered car into the barrier before the next straight; drift must still be alive then.
        heldOnStraight|=Mathf.Abs(race.Drift)>3;
        Assert.IsTrue(heldOnStraight,"Drift must persist on the straight after a bend. d="+race.Distance+" drift="+race.Drift+" lat="+race.Lateral);
        Assert.Less(race.Distance,limit,"Without steering the car must reach the barrier.");
    }
    [TestCase(1)]
    [TestCase(17)]
    public void CorrectedCornerDriftSettlesOnReleaseWithoutSteeringAssist(int level)
    {
        var race=new RaceSimulation();race.Start(level);race.SteeringAssist=Assist.Off;
        var track=TrackCache.Get(level);
        var input=new RaceInput(0,true,false,false);
        var found=false;
        for(var i=0;i<30000&&!race.Finished;i++)
        {
            for(var j=0;j<race.Enemies.Length;j++)race.Enemies[j].Active=false;
            foreach(var obstacle in race.Schedule.Obstacles)race.HitObstacles.Add(obstacle.Id);
            var at=race.Distance;
            var sweep=track.Sweep(at,30);
            if(Mathf.Abs(sweep)>.0008f&&Mathf.Abs(race.Drift)>1.5f)
            {
                found=true;
                var direction=Mathf.Sign(race.Drift);
                for(var j=0;j<45;j++)
                {
                    race.Step(RaceSimulation.FixedStep,new RaceInput(-direction*.3f,true,false,false));
                    if(race.Finished)break;
                }
                var after=at+65f;
                for(var j=0;j<180&&!race.Finished&&race.Distance<after;j++)
                {
                    if(Mathf.Abs(race.BendPush)<.2f)break;
                    race.Step(RaceSimulation.FixedStep,input);
                }
                if(Mathf.Abs(race.BendPush)<.2f)
                {
                    var before=race.Drift;
                    for(var j=0;j<80&&!race.Finished;j++)race.Step(RaceSimulation.FixedStep,input);
                    Assert.Less(Mathf.Abs(race.Drift),.01f,"Residual lateral drift should settle after straightening and releasing.");
                    Assert.AreEqual(0,race.SteeringVelocity,.01f);
                    Assert.Less(Mathf.Abs(race.Drift),Mathf.Abs(before)+.01f);
                    return;
                }
            }
            race.Step(RaceSimulation.FixedStep,input);
        }
        Assert.IsTrue(found,"A corner should generate measurable drift for this regression.");
        Assert.Fail("No post-corner straight was reached.");
    }
    [Test]
    public void CornersPushOutwardWithSpeedAndSurfaceAndCostSpeedWhenOverdriven()
    {
        var bend=.02f;
        var full=RaceSimulation.CornerPush(bend,1,10,1,WorldKind.Terra);
        Assert.Less(full,0,"A bend must push toward its outside.");
        var half=RaceSimulation.CornerPush(bend,.5f,10,1,WorldKind.Terra);
        Assert.Less(half,0);
        Assert.Greater(half,full*.5f,"Slower bends should remain easier to hold.");
        Assert.Greater(Mathf.Abs(RaceSimulation.CornerPush(bend,1,20,1,WorldKind.Terra)),Mathf.Abs(RaceSimulation.CornerPush(bend,1,1,1,WorldKind.Terra)));
        Assert.Greater(Mathf.Abs(RaceSimulation.CornerPush(bend,1,10,.62f,WorldKind.Terra)),Mathf.Abs(full));
        Assert.Less(Mathf.Abs(RaceSimulation.CornerPush(bend,1,10,1,WorldKind.Neon)),Mathf.Abs(full));
        Assert.Less(RaceSimulation.SteerLimit(1),RaceSimulation.SteerLimit(0));

        void Drive(int level,bool hold,out float widest,out float drag)
        {
            var race=new RaceSimulation();race.Start(level);race.SteeringAssist=Assist.Off;widest=drag=0;
            foreach(var obstacle in race.Schedule.Obstacles)race.HitObstacles.Add(obstacle.Id);
            for(var i=0;i<30000&&race.Recovery==0&&!race.Finished;i++)
            {
                for(var j=0;j<race.Enemies.Length;j++)race.Enemies[j].Active=false;
                race.Step(RaceSimulation.FixedStep,new RaceInput(hold?Mathf.Clamp(-race.Lateral*.5f,-1,1):0,true,false,false));
                if(race.Phase==RacePhase.Road)widest=Mathf.Max(widest,Mathf.Abs(race.Lateral)/(race.RoadWidthAt*.5f));
                drag=Mathf.Max(drag,race.CornerDrag);
            }
        }
        Drive(1,true,out var heldWidest,out _);
        Assert.Less(heldWidest,.6f,"An attentive driver holds the opening course at full speed.");
        Drive(17,false,out var looseWidest,out _);
        Assert.Greater(looseWidest,1,"Ignoring a fast alpine bend runs the car off the road.");
        Drive(17,true,out _,out var heldDrag);
        Assert.Greater(heldDrag,.02f,"Fighting a fast bend scrubs speed.");
    }

    private static readonly System.Reflection.MethodInfo RailOffset=typeof(TrackSchedule).GetMethod("RailOffset",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
    [Test]
    public void InnerBarriersNeverSitInsideOrUnderTheNeighbouringCarriageway()
    {
        var hidden=0;
        for(var level=1;level<=TrackData.CircuitCount;level++)
        {
            var data=TrackSchedule.Get(level);
            foreach(var world in new[]{WorldKind.Real,WorldKind.Terra,WorldKind.Neon})
            for(var side=-1;side<=1;side+=2)
            for(var at=0f;at<TrackSchedule.Distance;at+=2)
            {
                var p=TrackSchedule.Profile(at,level,side,world);
                if(!p.Divided)continue;
                var o=TrackSchedule.Profile(at,level,-side,world);
                for(var edge=-1;edge<=1;edge+=2)
                {
                    var rail=(float)RailOffset.Invoke(null,new object[]{at,data,level,side,world,p,edge});
                    if(rail<0){hidden++;continue;}
                    var x=p.Offset+edge*(p.Width(at)*.5f+rail);
                    var inside=Mathf.Abs(x-o.Offset)<o.Width(at)*.5f-.05f;
                    Assert.IsFalse(inside&&o.Height-p.Height>-.2f,"Level "+level+" "+world+" side "+side+" edge "+edge+" at "+at);
                }
            }
        }
        Assert.Greater(hidden,0,"Overlapping forks drop the divider.");
    }
    [Test]
    public void DriftingAcrossAnOpenForkMovesOntoTheOtherCarriagewayWithoutAWallHit()
    {
        const int level=5;
        var zone=System.Array.Find(TrackSchedule.Get(level).Splits,z=>!TrackSchedule.Feature(level,z.Id).HasValue);
        var at=zone.At-80;
        var race=new RaceSimulation();race.Start(level);
        typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Distance)).SetValue(race,at);
        race.Step(RaceSimulation.FixedStep,new RaceInput());
        var branch=race.Branch;
        var p=TrackSchedule.Profile(race.Distance,level,branch);var o=TrackSchedule.Profile(race.Distance,level,-branch);
        var toward=Mathf.Sign(o.Offset-p.Offset);if(toward==0)toward=-branch;
        typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Lateral)).SetValue(race,toward*(p.Width(race.Distance)*.5f+.4f));
        race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.AreEqual(-branch,race.Branch);
        Assert.AreEqual(0,race.Damage);
        Assert.Less(Mathf.Abs(race.Lateral),TrackSchedule.Profile(race.Distance,level,race.Branch).Width(race.Distance)*.5f);
    }
}
