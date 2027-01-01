using NUnit.Framework;
using TurboVerse;
using UnityEngine;

public sealed class RaceSimulationTests
{
    [Test]
    public void RoadBoundaryBouncesSlowsAndDamagesInsteadOfClampingTheCar()
    {
        var race=new RaceSimulation();race.Start(1);
        typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Lateral)).SetValue(race,race.RoadWidthAt*.5f+1.6f);
        race.Step(RaceSimulation.FixedStep,new RaceInput(1,true,false,false));
        Assert.Greater(race.Damage,0);
        Assert.Less(race.SteeringVelocity,0);
        Assert.Less(race.Lateral,race.RoadWidthAt*.5f+1.4f);
        Assert.Less(race.Speed,25);
    }

    [TestCase(Assist.Off)]
    [TestCase(Assist.High)]
    public void NeutralSteeringDoesNotPushAwayFromAnUnreachedRail(Assist assist)
    {
        var race=new RaceSimulation();race.Start(1);race.SteeringAssist=assist;
        var lateral=race.RoadWidthAt*.5f-.5f;
        typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Lateral)).SetValue(race,lateral);
        race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.AreEqual(0,race.SteeringVelocity,.0001f);
        Assert.AreEqual(0,race.Damage);
    }

    [TestCase(1)]
    [TestCase(17)]
    public void ACarWithNoSteeringHitsARailEvenInFirstGear(int level)
    {
        var race=new RaceSimulation();race.Start(level);race.SteeringAssist=Assist.Off;
        foreach(var obstacle in race.Schedule.Obstacles)race.HitObstacles.Add(obstacle.Id);
        var hit=false;
        for(var i=0;i<30000&&!race.Finished&&!hit;i++)
        {
            for(var j=0;j<race.Enemies.Length;j++)race.Enemies[j].Active=false;
            for(var j=0;j<race.EnemyShots.Length;j++)race.EnemyShots[j].Active=false;
            for(var j=0;j<race.Pickups.Length;j++)race.Pickups[j].Active=false;
            race.Step(RaceSimulation.FixedStep,new RaceInput());
            hit=race.Damage>0&&UnityEngine.Mathf.Abs(race.SteeringVelocity)>1.5f;
        }
        Assert.IsTrue(hit,"No steering should lead to a rail impact, not follow the track indefinitely.");
        Assert.AreEqual(1,race.SpeedMultiplier);
    }

    [TestCase(900f)]
    [TestCase(1300f)]
    public void RoadShotsKeepTheirClearanceWithoutSteeringIntoBends(float at)
    {
        var race=new RaceSimulation();race.Start(11);
        typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Distance)).SetValue(race,at);
        var enemyZ=-60f;
        var height=TrackSchedule.Profile(at+8-enemyZ,11,1).Height;
        race.EnemyShots[0]=new Projectile {Active=true,Branch=1,X=5,Z=enemyZ,Vz=24,Age=.1f,Height=height+.8f};
        race.Step(RaceSimulation.FixedStep,new RaceInput(0,false,false,true));
        var initial=race.Shots[0];
        var initialEnemy=race.EnemyShots[0];
        for(var i=0;i<55;i++)
        {
            var shot=race.Shots[0];
            var enemy=race.EnemyShots[0];
            Assert.IsTrue(shot.Active&&enemy.Active);
            Assert.AreEqual(initial.X,shot.X,.0001f);
            Assert.AreEqual(initialEnemy.X,enemy.X,.0001f);
            var playerGround=TrackSchedule.Profile(race.Distance+8-shot.Z,11,1,race.World).Height;
            var enemyGround=TrackSchedule.Profile(race.Distance+8-enemy.Z,11,1,race.World).Height;
            Assert.AreEqual(.97f,shot.Height-playerGround,.001f);
            Assert.AreEqual(.8f,enemy.Height-enemyGround,.001f);
            race.Step(RaceSimulation.FixedStep,new RaceInput());
        }
        Assert.Greater(UnityEngine.Mathf.Abs(initial.Vy-race.Shots[0].Vy),.05f);
    }

    [Test]
    public void TurboDrainsByPositiveGradeAndKeepsItsNormalDownhillRate()
    {
        float Burn(bool uphill,float minimum,float maximum)
        {
            var race=new RaceSimulation();race.Start(11);
            var at=10f;
            while(at<TrackSchedule.Distance-10)
            {
                var grade=TrackSchedule.Grade(11,at)*(uphill?1:-1);
                if(grade>=minimum&&grade<=maximum)break;
                at+=5;
            }
            Assert.Less(at,TrackSchedule.Distance-10);
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Distance)).SetValue(race,at);
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Turbo)).SetValue(race,3f);
            race.Step(RaceSimulation.FixedStep,new RaceInput());
            return 3-race.Turbo;
        }
        var downhill=Burn(false,.06f,1);
        var gentle=Burn(true,.015f,.025f);
        var steep=Burn(true,.12f,1);
        Assert.AreEqual(RaceSimulation.FixedStep,downhill,.00001f);
        Assert.Greater(gentle,downhill);
        Assert.Greater(steep,gentle);
    }

    [Test]
    public void RoadPickupsDoNotJumpOrAbruptlyAccelerateTheCar()
    {
        foreach(var kind in new[]{"speed","fire","health","shield","ammo","turbo"})
        {
            var race=new RaceSimulation();race.Start(2);
            for(var i=0;i<race.Pickups.Length;i++)race.Pickups[i].Active=false;
            for(var i=0;i<race.Enemies.Length;i++)race.Enemies[i].Active=false;
            race.Pickups[0]=new Pickup{Active=true,Kind=kind,At=1};
            race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
            var distance=race.Distance;
            race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
            Assert.AreEqual(RacePhase.Road,race.Phase,kind);
            Assert.AreEqual(0,race.JumpHeight,kind);
            Assert.Less(race.Distance-distance,.4f,kind);
            Assert.IsFalse(race.Pickups[0].Active,kind);
        }
    }

    [Test]
    public void DemoRaceFinishesEveryCourseWithoutRoadJumps()
    {
        for(var level=1;level<=20;level++)
        {
            var race=new RaceSimulation();race.Start(level,RaceMode.LevelPreviewDemo);
            for(var i=0;i<300*60&&!race.Finished;i++)
            {
                race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
                if(race.Phase==RacePhase.Road)Assert.AreEqual(0,race.JumpHeight,"level "+level);
            }
            Assert.AreEqual(RaceState.Complete,race.State,"level "+level);
        }
    }

    [TestCase(2)] [TestCase(7)] [TestCase(15)] [TestCase(20)]
    public void LaterLevelsHarmThePlayerOnDirectRivalContact(int level)
    {
        var race=new RaceSimulation();race.Start(level,RaceMode.ExplicitLevel,1);
        race.Enemies[0]=new Enemy{Active=true,Branch=1,X=0,Z=8,PreviousZ=8,Health=2,Speed=0,Timer=10,FireTimer=10};
        race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.Greater(race.Damage,0);
        Assert.IsFalse(race.IsDemo);
    }
    [Test]
    public void OpponentsSteerAndMoveTowardsTheirOwnLaneTargets()
    {
        var race=new RaceSimulation();race.Start(1);
        race.Enemies[0]=new Enemy{Active=true,Branch=1,X=0,Z=-30,Target=4,Timer=10,FireTimer=10};
        for(var i=0;i<20;i++)race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.Greater(race.Enemies[0].X,0);
        Assert.Greater(race.Enemies[0].Steering,0);
        race.Enemies[0].Target=-4;
        for(var i=0;i<20;i++)race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.Less(race.Enemies[0].Steering,0);
    }

    [Test]
    public void RoadObstaclesUseOriginalPositionsKindsAndDamage()
    {
        var race=new RaceSimulation();race.Start(1);
        var data=TrackSchedule.Get(1);
        Assert.IsTrue(data.Obstacles.Exists(o=>o.Id==1&&o.Kind==1&&o.At==526.5f*TrackSchedule.Stretch(1)&&o.Side==1));
        Assert.IsTrue(data.Obstacles.Exists(o=>o.Id==2&&o.Kind==2&&o.At==1111.5f*TrackSchedule.Stretch(1)&&o.Side==-1));
        for(var i=0;i<10000&&race.Distance<531*TrackSchedule.Stretch(1);i++)
        {
            var target=race.RoadWidthAt*.5f+.4f;
            race.Step(RaceSimulation.FixedStep,new RaceInput(race.Distance>350*TrackSchedule.Stretch(1)?UnityEngine.Mathf.Clamp((target-race.Lateral)*3,-1,1):0,false,false,false));
            for(var e=0;e<race.Enemies.Length;e++)race.Enemies[e].Active=false;
            for(var e=0;e<race.EnemyShots.Length;e++)race.EnemyShots[e].Active=false;
        }
        Assert.IsTrue(race.HitObstacles.Contains(1));
        Assert.AreEqual(36,race.Damage);
        race.Start(2);
        Assert.AreEqual(0,race.HitObstacles.Count);
    }

    [Test]
    public void ShortQuestPressSurvivesBetweenTicksAndHitsARival()
    {
        var race = new RaceSimulation();
        race.Start(1);
        race.Enemies[0] = new Enemy { Active=true, Health=1, Branch=1, Z=-7, FireTimer=9 };
        race.Tick(1f/120,new RaceInput(0,false,false,true));
        race.Tick(1f/120,new RaceInput());
        Assert.IsTrue(race.Shots[0].Active);
        Assert.Less(race.Shots[0].Z,6);
        for (var i=0;i<30;i++) race.Tick(RaceSimulation.FixedStep,new RaceInput());
        Assert.IsFalse(race.Enemies[0].Active);
        Assert.IsTrue(System.Array.Exists(race.Pickups,p=>p.Active && p.Kind=="ammo"));
    }

    [TestCase(60)]
    [TestCase(72)]
    [TestCase(90)]
    [TestCase(120)]
    public void FireUpgradesGiveFullSustainedEightShotVolleys(int refresh)
    {
        var race = new RaceSimulation();
        race.Start(1);
        for (var i=0;i<3;i++) race.Pickups[i]=new Pickup { Active=true,Kind="fire",At=1 };
        var volleys=0;
        race.Event+=e=>{if(e==GameEvent.Shoot) volleys++;};
        for (var i=0;i<3*refresh+3;i++) race.Tick(1f/refresh,new RaceInput(0,false,false,true));
        Assert.AreEqual(16,volleys);
        Assert.AreEqual(8,race.FireMultiplier);
        Assert.AreEqual(8,System.Array.FindAll(race.Shots,s=>s.Active && s.Age<.1f).Length);
        Assert.IsTrue(race.FireLocked);
    }

    [TestCase(1)]
    [TestCase(7)]
    [TestCase(12345)]
    public void EveryLevelOffersAllRoadUpgradesWithoutDisplacingBonusEntries(int seed)
    {
        var race = new RaceSimulation();
        for (var level=1;level<=20;level++)
        {
            race.Start(level,RaceMode.ExplicitLevel,seed);
            foreach (var kind in new[]{"speed","fire","shield","health","turbo"})
                Assert.IsTrue(System.Array.Exists(race.Pickups,p=>p.Active && p.Kind==kind),$"{level}: {kind}");
            Assert.AreEqual(1,System.Array.FindAll(race.Pickups,p=>p.Active && p.Kind=="turbo").Length);
            Assert.AreEqual(TrackSchedule.Bonus(level),race.Entry!=null);
            Assert.IsFalse(System.Array.Exists(race.Pickups,p=>p.Kind=="breaker"||p.Kind=="space"));
        }
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void PlayerShotsInterceptHazardsWithoutGrantingAmmo(int kind)
    {
        var race=new RaceSimulation();
        race.Start(1);
        race.EnemyShots[0]=new Projectile {Active=true,Kind=kind,Z=1,Branch=1,Vz=16};
        race.Step(RaceSimulation.FixedStep,new RaceInput(0,false,false,true));
        for(var i=0;i<10;i++)race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.IsFalse(race.Shots[0].Active);
        Assert.IsFalse(race.EnemyShots[0].Active);
        Assert.AreEqual(0,race.Damage);
        Assert.IsFalse(System.Array.Exists(race.Pickups,p=>p.Active && p.Kind=="ammo"));
    }

    [Test]
    public void ProjectilesCannotHitAcrossBranchesOrElevations()
    {
        var race=new RaceSimulation();
        race.Start(1);
        race.EnemyShots[0]=new Projectile {Active=true,Branch=-1,Z=8};
        race.EnemyShots[1]=new Projectile {Active=true,Branch=1,Height=3,Z=8};
        race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.AreEqual(0,race.Damage);
        race.EnemyShots[1].Height=0;
        race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.AreEqual(4,race.Damage);
    }

    [Test]
    public void EnemyBulletsProjectToRoadFrameOnCurvedSections()
    {
        var race=new RaceSimulation();race.Start(11,RaceMode.ExplicitLevel,1);
        typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Distance)).SetValue(race,1300f);
        var at=race.Distance+8+24;
        var height=TrackSchedule.Profile(at,11,1,race.World).Height+.8f;
        race.EnemyShots[0]=new Projectile {Active=true,Kind=0,Branch=1,X=4,Z=-24,Vz=18,Height=height};
        race.Step(RaceSimulation.FixedStep,new RaceInput());
        var shot=race.EnemyShots[0];
        Assert.IsTrue(shot.Active);
        var straightFrameY=16-shot.Z;
        Assert.Greater(Mathf.Abs(straightFrameY-shot.Position.y),.001f,"Projected forward position should follow the curved road frame.");
    }

    [Test]
    public void MissileSeekingUsesLimitedTurnRate()
    {
        var race=new RaceSimulation();race.Start(12,RaceMode.ExplicitLevel,1);
        race.EnemyShots[0]=new Projectile {Active=true,Kind=1,Branch=1,X=-8,Z=-20,Vx=0,Vz=16,Height=0};
        race.Step(RaceSimulation.FixedStep,new RaceInput(1,true,false,false));
        var maxDelta=2.35f*RaceSimulation.FixedStep+.0001f;
        Assert.LessOrEqual(Mathf.Abs(race.EnemyShots[0].Vx),maxDelta);
    }

    [Test]
    public void LandminesDropThenSettleFlushToRoad()
    {
        var race=new RaceSimulation();race.Start(5,RaceMode.ExplicitLevel,1);
        var at=race.Distance+8+12;
        race.EnemyShots[0]=new Projectile
        {
            Active=true,Kind=2,Branch=1,X=0,Z=-12,Vz=0,
            Height=TrackSchedule.Profile(at,5,1,race.World).Height+.9f
        };
        for(var i=0;i<45;i++)race.Step(RaceSimulation.FixedStep,new RaceInput());
        var shot=race.EnemyShots[0];
        var surface=TrackSchedule.Profile(race.Distance+8-shot.Z,5,1,race.World).Height;
        Assert.Greater(shot.Height-surface,.02f);
        Assert.Less(shot.Height-surface,.2f);
    }

    [Test]
    public void RivalParResultUsesLevelTargetTime()
    {
        var race=new RaceSimulation();
        race.Start(6,RaceMode.DailyChallenge,20270101);
        race.CompleteLevel(TrackSchedule.RivalParSeconds(6)+2.5f);
        Assert.Greater(race.RivalDeltaSeconds,2.4f);
        Assert.IsTrue(race.RivalWon);
        race.Start(6,RaceMode.DailyChallenge,20270101);
        race.CompleteLevel(TrackSchedule.RivalParSeconds(6)-1.5f);
        Assert.Less(race.RivalDeltaSeconds,-1.4f);
        Assert.IsFalse(race.RivalWon);
    }

    [Test]
    public void RoadHitsCostTwiceTheHullButNoExtraGears()
    {
        var race=new RaceSimulation();race.Start(1);
        typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.SpeedGear)).SetValue(race,5);
        race.EnemyShots[0]=new Projectile {Active=true,Kind=2,Branch=1,Z=8};
        race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.AreEqual(16,race.Damage);
        Assert.AreEqual(5-TrackSchedule.Impact(8),race.SpeedGear);
    }

    [TestCase(24,0)] [TestCase(25,1)] [TestCase(50,2)] [TestCase(75,3)] [TestCase(99,3)]
    public void DamageTiersCostTopSpeedAndSteeringResponseButNeverPullTheCar(int damage,int tier)
    {
        RaceSimulation Drive(int hull,float steer,out float travelled)
        {
            var race=new RaceSimulation();race.Start(1);
            // Set the hull directly: an impact would also cost gears and speed.
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Damage)).SetValue(race,hull);
            var from=race.Distance;
            for(var i=0;i<6;i++)race.Step(RaceSimulation.FixedStep,new RaceInput(steer,true,false,false));
            travelled=race.Distance-from;
            return race;
        }
        var turning=Drive(damage,1,out var distance);
        var healthy=Drive(0,1,out var full);
        Assert.AreEqual(tier,turning.DamageTier);
        Assert.AreEqual(full*turning.SpeedPenalty,distance,.01f);
        if(tier==0){Assert.AreEqual(healthy.SteeringVelocity,turning.SteeringVelocity,.001f);return;}
        Assert.Less(turning.SteeringVelocity,healthy.SteeringVelocity);
        Assert.Less(OpenRoadInstruments.Readout(turning,4,false),OpenRoadInstruments.Readout(healthy,4,false));
        var straight=Drive(damage,0,out _);
        Assert.AreEqual(0,straight.SteeringVelocity);
        Assert.AreEqual(0,straight.Lateral,.001f);
    }

    [Test]
    public void CollectedAmmoExpiresAndRepairRestoresThirtyDamage()
    {
        var race=new RaceSimulation();
        race.Start(1);
        race.ApplyDamage(60);
        race.Pickups[0]=new Pickup {Active=true,Kind="health",At=1};
        race.Pickups[1]=new Pickup {Active=true,Kind="ammo",At=1};
        race.Step(RaceSimulation.FixedStep,new RaceInput(0,false,false,true));
        Assert.AreEqual(30,race.Damage);
        Assert.AreEqual(100,race.Score);
        Assert.AreEqual("FIREPOWER x2",ArcadeGame.EventMessage(race,GameEvent.Pickup));
        Assert.AreEqual(2,System.Array.FindAll(race.Shots,s=>s.Active).Length);
        for(var i=0;i<300;i++)race.Step(RaceSimulation.FixedStep,new RaceInput());
        race.Next();
        Assert.AreEqual(2,race.FireMultiplier);
        for(var i=0;i<305;i++)race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.AreEqual(1,race.FireMultiplier);
    }

    [Test]
    public void AfterburnerOnlyHitsTrailingTrafficUnderAcceleration()
    {
        var race=new RaceSimulation();
        race.Start(1);
        race.Enemies[0]=new Enemy {Active=true,Branch=1,Z=11,Health=3,FireTimer=5};
        race.Step(RaceSimulation.FixedStep,new RaceInput(0,false,true,false));
        Assert.IsTrue(race.Enemies[0].Active);
        race.Step(RaceSimulation.FixedStep,new RaceInput(0,true,false,false));
        Assert.IsFalse(race.Enemies[0].Active);
        Assert.GreaterOrEqual(race.Score,10);
    }

    [Test]
    public void ShieldBlocksDamageAndTurboPreservesTheUpgradedGear()
    {
        var race = new RaceSimulation();
        race.Start(1);
        race.Pickups[0]=new Pickup { Active=true,Kind="speed",At=1 };
        race.Pickups[1]=new Pickup { Active=true,Kind="shield",At=1 };
        race.Pickups[2]=new Pickup { Active=true,Kind="turbo",At=1 };
        race.Step(RaceSimulation.FixedStep,new RaceInput());
        race.ApplyDamage(30);
        Assert.AreEqual(0,race.Damage);
        Assert.AreEqual(2,race.SpeedMultiplier);
        Assert.IsTrue(race.TurboActive);
        for (var i=0;i<205;i++) race.Step(RaceSimulation.FixedStep,new RaceInput());
        Assert.AreEqual(0,race.TurboPower);
        Assert.AreEqual(2,race.SpeedMultiplier);
    }

    [Test]
    public void StartClampsTheCampaignLevelAndResetsTheRace()
    {
        var race = new RaceSimulation();
        race.Start(99);
        Assert.AreEqual(20, race.Level);
        Assert.AreEqual(0f, race.Distance);
        Assert.AreEqual(0, race.Score);
        race.Start(0);
        Assert.AreEqual(1, race.Level);
    }

    [Test]
    public void AccelerationBrakingAndSteeringStayWithinBounds()
    {
        var race = new RaceSimulation();
        race.Start(1);
        for (var index = 0; index < 100; index++)
            race.Step(0.05f, new RaceInput(0, true, false, false));
        Assert.Greater(race.Speed, 25f);
        for(var index=0;index<20;index++)race.Step(.05f,new RaceInput(1,true,false,false));
        Assert.LessOrEqual(race.Lateral, race.RoadWidthAt * 0.5f + 1f);
        race.Step(0.05f, new RaceInput(0f, false, true, false));
        Assert.Less(race.Speed, 43f);
    }

    [Test]
    public void DamageRepairAndFirePickupsAreBounded()
    {
        var race = new RaceSimulation();
        race.ApplyDamage(150);
        Assert.AreEqual(100, race.Damage);
        race.Repair(40);
        Assert.AreEqual(60, race.Damage);
        race.AddPickup(50, 20);
        Assert.AreEqual(50, race.Score);
        Assert.AreEqual(8, race.FireMultiplier);
    }

    [Test]
    public void WorldSwitchingDoesNotResetRaceProgress()
    {
        var race = new RaceSimulation();
        race.Start(4);
        race.Step(0.05f, new RaceInput(0f, true, false, false));
        var distance = race.Distance;
        race.SetWorld(WorldKind.SciFi);
        Assert.AreEqual(WorldKind.SciFi, race.World);
        Assert.AreEqual(distance, race.Distance);
    }

    [Test]
    public void DistanceScoreAccumulatesFractionalFrames()
    {
        var race = new RaceSimulation();
        race.Start(1);
        for (var index = 0; index < 20; index++)
            race.Step(0.05f, new RaceInput(0f, false, false, false));
        Assert.Greater(race.Score, 0);
    }

    [TestCase("Quest 3", "Adreno (TM) 740", 8192, QuestTier.Quest3)]
    [TestCase("Meta Quest 2", "Adreno (TM) 650", 6144, QuestTier.Quest2)]
    [TestCase("Quest 2", "", 0, QuestTier.Quest2)]
    [TestCase("Unknown Android", "", 6144, QuestTier.Other)]
    [TestCase("Meta Quest 3S", "Adreno (TM) 740", 8192, QuestTier.Quest3S)]
    [TestCase("Windows PC", "", 0, QuestTier.Other)]
    public void QuestTiersKeepQuest3Primary(string model, string gpu, int memory, QuestTier expected)
    {
        Assert.AreEqual(expected, QuestPerformance.Detect(model, gpu, memory));
    }
}
