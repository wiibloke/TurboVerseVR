using NUnit.Framework;
using TurboVerse;
using UnityEngine;

public sealed class RoadHazardTests
{
    private const float Dt=RaceSimulation.FixedStep;
    private static void Drive(RaceSimulation race,float at,float steer=0)
    {
        for(var i=0;i<15000&&race.Distance<at&&!race.Finished;i++){Clear(race);race.Step(Dt,new RaceInput(steer==0?Mathf.Clamp(-race.Lateral*.75f,-1,1):steer,false,false,false));}
    }
    private static void Aim(RaceSimulation race,float at,float target)
    {
        for(var i=0;i<15000&&race.Distance<at&&!race.Finished;i++)
        {Clear(race);race.Step(Dt,new RaceInput(Mathf.Clamp((target-race.Lateral)*.75f,-1,1),false,false,false));}
    }
    private static void Clear(RaceSimulation race)
    {
        for(var i=0;i<race.Enemies.Length;i++)race.Enemies[i].Active=false;
        for(var i=0;i<race.EnemyShots.Length;i++)race.EnemyShots[i].Active=false;
    }
    private static RaceSimulation Race(int level)
    {
        var race=new RaceSimulation();race.Start(level);race.AccelerationAssist=Assist.Medium;
        for(var i=0;i<race.Pickups.Length;i++)race.Pickups[i].Active=false;
        return race;
    }
    [Test]
    public void CyclonesAreScheduledOnSandstormsAndAvoidCourseFeatures()
    {
        Assert.AreEqual(0,TrackSchedule.Get(1).Cyclones.Count);
        foreach(var level in new[]{5,6})
        {
            var data=TrackSchedule.Get(level);
            Assert.AreEqual(3,data.Cyclones.Count);
            foreach(var cyclone in data.Cyclones)
            {
                foreach(var split in data.Splits)
                    Assert.IsTrue(cyclone.At<split.At-135||cyclone.At>split.At+split.Length+135);
                Assert.IsEmpty(data.Jumps);
                foreach(var junction in data.Junctions)Assert.Greater(Mathf.Abs(cyclone.At-junction.At),25);
            }
        }
    }
    [Test]
    public void SnowAndGravelPatchesAreAuthoredAndAffectSteering()
    {
        var level=TrackSchedule.Get(6);
        Assert.IsTrue(level.Patches.Exists(p=>p.Kind=="snow"));
        Assert.IsTrue(level.Patches.Exists(p=>p.Kind=="gravel"));
        var race=Race(6);
        var patch=level.Patches.Find(p=>p.Kind=="snow");
        Drive(race,patch.At+15);
        Assert.IsTrue(race.SnowActive,$"patch={patch.At} distance={race.Distance} world={race.World} profile={race.Split(race.Distance).Active}");
        race.SetWorld(WorldKind.Neon);race.Step(Dt,new RaceInput());
        Assert.IsFalse(race.SnowActive);
    }
    [Test]
    public void OuterLaneBonusesAwardOncePerZone()
    {
        var race=Race(1);
        var events=0;race.Event+=e=>{if(e==GameEvent.RoadBonus)events++;};
        var s=TrackSchedule.Stretch(1);
        Drive(race,TrackSchedule.BonusPosition(0,1)-60);
        Aim(race,TrackSchedule.BonusPosition(0,1)+12.5f,-9.2f);
        Assert.IsTrue(race.RoadBonusCollected(0),$"distance={race.Distance} lateral={race.Lateral} width={race.RoadWidthAt} state={race.State} damage={race.Damage} elapsed={race.Elapsed}");Assert.AreEqual(1,race.RoadBonusCount);
        Aim(race,TrackSchedule.BonusPosition(0,1)+20*s,0);Assert.AreEqual(1,race.RoadBonusCount);
        Drive(race,TrackSchedule.BonusPosition(1,1)-50);
        Aim(race,TrackSchedule.BonusPosition(1,1)+10,9.5f);
        Assert.IsTrue(race.RoadBonusCollected(1),$"distance={race.Distance} lateral={race.Lateral} width={race.RoadWidthAt}");Assert.AreEqual(2,race.RoadBonusCount);
        Assert.AreEqual(2,events);
    }
    [Test]
    public void CycloneCollisionSpinsOnceAndDemoAvoidsFailure()
    {
        var race=Race(5);
        var cyclone=TrackSchedule.Get(5).Cyclones[0];
        Drive(race,cyclone.At+8-60);
        Aim(race,cyclone.At+8-5,cyclone.Lane);
        Aim(race,cyclone.At+8+8,cyclone.Lane);
        Assert.Greater(race.Spin,0,$"cyclone={cyclone.At} lane={cyclone.Lane} distance={race.Distance} lateral={race.Lateral} world={race.World} phase={race.Phase}");
        var spin=race.Spin;Drive(race,cyclone.At+8+20,0);Assert.Less(race.Spin,spin);
    }
}
