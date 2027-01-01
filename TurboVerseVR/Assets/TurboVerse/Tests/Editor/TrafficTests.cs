using NUnit.Framework;
using TurboVerse;
using UnityEngine;

public sealed class TrafficTests
{
    private const float Dt=RaceSimulation.FixedStep;
    private const System.Reflection.BindingFlags Hidden=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;

    private static void Set(RaceSimulation race,string name,object value)=>typeof(RaceSimulation).GetProperty(name).SetValue(race,value);
    private static void SetTimer(RaceSimulation race,string name,float value)=>typeof(RaceSimulation).GetField(name,Hidden).SetValue(race,value);

    // A wide straight with one rival shadowing the player, and nothing else on the road.
    private static RaceSimulation Duel(int level,TrafficStyle style,int side)
    {
        var race=new RaceSimulation();race.Start(level);
        var at=300f;
        while(!Clear(level,at)&&at<TrackSchedule.Length(level)-600)at+=10;
        Set(race,nameof(RaceSimulation.Distance),at);
        Set(race,nameof(RaceSimulation.SpeedGear),3);Set(race,nameof(RaceSimulation.Drive),4f);
        for(var i=0;i<race.Pickups.Length;i++)race.Pickups[i].Active=false;
        foreach(var obstacle in race.Schedule.Obstacles)race.HitObstacles.Add(obstacle.Id);
        SetTimer(race,"attackTimer",0);
        var behind=style==TrafficStyle.Tailgater;
        var pincer=style==TrafficStyle.Pincer;
        race.Enemies[0]=new Enemy{Active=true,Branch=race.Branch,Style=style,Move=TrafficMove.Pace,Side=pincer?1:side,Health=3,FireTimer=99,
            X=style==TrafficStyle.BrakeChecker||behind?0:pincer?4.5f:side*4.3f,Z=style==TrafficStyle.Rammer?8:behind?20:-25,Speed=100};
        if(pincer){race.Enemies[1]=race.Enemies[0];race.Enemies[1].Side=-1;race.Enemies[1].X=-4.5f;}
        return race;
    }
    private static bool Clear(int level,float at)
    {
        for(var d=-20f;d<450;d+=10)
            if(TrackSchedule.Profile(at+d,level,1).Active||TrackSchedule.Width(at+d,level)<13||Mathf.Abs(TrackCache.Get(level).Sweep(at+d,30))>.004f)return false;
        var entry=TrackSchedule.Get(level).Entry;
        return entry==null||entry.Start<at-30||entry.Start>at+700;
    }
    private static void Step(RaceSimulation race,float steer,bool fire=false)
    {
        SetTimer(race,"enemyTimer",9);
        for(var i=0;i<race.EnemyShots.Length;i++)race.EnemyShots[i].Active=false;
        race.Step(Dt,new RaceInput(steer,true,false,fire));
    }
    private static void WaitFor(RaceSimulation race,TrafficMove move)
    {
        for(var i=0;i<600&&race.Enemies[0].Active&&race.Enemies[0].Move!=move;i++)Step(race,Mathf.Clamp(-race.Lateral,-1,1));
        Assert.AreEqual(move,race.Enemies[0].Move);
    }

    [TestCase(TrafficStyle.Blocker,3)] [TestCase(TrafficStyle.Blocker,20)]
    [TestCase(TrafficStyle.BrakeChecker,5)] [TestCase(TrafficStyle.BrakeChecker,20)]
    [TestCase(TrafficStyle.Rammer,7)] [TestCase(TrafficStyle.Rammer,20)]
    [TestCase(TrafficStyle.Tailgater,4)] [TestCase(TrafficStyle.Tailgater,20)]
    [TestCase(TrafficStyle.Pincer,9)] [TestCase(TrafficStyle.Pincer,20)]
    public void AttacksHitACarThatStaysPutButCanBeDodgedAfterTheSignal(TrafficStyle style,int level)
    {
        foreach(var side in new[]{-1,1})
        {
            var sitting=Duel(level,style,side);
            var warnings=0;sitting.Event+=e=>{if(e==GameEvent.TrafficWarning)warnings++;};
            WaitFor(sitting,TrafficMove.Signal);
            Assert.AreEqual(1,warnings);Assert.AreEqual(0,sitting.Damage,"Never hits before signalling");
            for(var i=0;i<200;i++)Step(sitting,Mathf.Clamp(-sitting.Lateral,-1,1));
            Assert.Greater(sitting.Damage,0,$"{style} from {side} misses a car that ignores the signal");

            var dodging=Duel(level,style,side);
            WaitFor(dodging,TrafficMove.Signal);
            // Reacts after 0.35 seconds and moves one lane, away from the side the rival is on.
            for(var i=0;i<200;i++)Step(dodging,i<21?0:Mathf.Clamp((-side*3.8f-dodging.Lateral)*2,-1,1));
            Assert.AreEqual(0,dodging.Damage,$"{style} from {side} cannot be dodged");
        }
    }

    [Test]
    public void AttackersCanBeShotWhileSignallingButNotOnceCommitted()
    {
        bool Survives(TrafficMove move)
        {
            var race=Duel(20,TrafficStyle.Blocker,1);
            WaitFor(race,move);
            race.Enemies[0].Health=1;
            race.Shots[0]=new Projectile{Active=true,X=race.Enemies[0].Position.x,Z=race.Enemies[0].Position.y+1,Vz=40,Branch=race.Branch,
                Height=race.Enemies[0].Height+.9f};
            Step(race,0);
            Assert.IsFalse(race.Shots[0].Active,"The shot lands");
            return race.Enemies[0].Active;
        }
        Assert.IsFalse(Survives(TrafficMove.Signal));
        Assert.IsTrue(Survives(TrafficMove.Strike));
    }

    [Test]
    public void APincerSignalsAsOneAndTheSurvivorAttacksAlone()
    {
        var race=Duel(20,TrafficStyle.Pincer,1);
        var warnings=0;race.Event+=e=>{if(e==GameEvent.TrafficWarning)warnings++;};
        WaitFor(race,TrafficMove.Signal);
        Assert.AreEqual(TrafficMove.Signal,race.Enemies[1].Move);
        Assert.AreEqual(1,warnings);
        Assert.AreEqual("PINCER • GO WIDE",ArcadeGame.EventMessage(race,GameEvent.TrafficWarning));

        var alone=Duel(20,TrafficStyle.Pincer,1);
        alone.Enemies[1].Active=false;
        Step(alone,0);
        Assert.AreEqual(TrafficStyle.Blocker,alone.Enemies[0].Style);
        WaitFor(alone,TrafficMove.Signal);
    }

    [Test]
    public void ATailgaterWarnsBecauseItCannotBeSeenFromTheCockpit()
    {
        var race=Duel(20,TrafficStyle.Tailgater,1);
        WaitFor(race,TrafficMove.Signal);
        Assert.Greater(race.Enemies[0].Z,8,"It waits behind the car");
        Assert.AreEqual("CAR BEHIND • CHANGE LANE",ArcadeGame.EventMessage(race,GameEvent.TrafficWarning));
    }

    [Test]
    public void NewRivalsAreIntroducedGraduallyAndEveryLevelIsHarderThanTheLast()
    {
        bool Has(int level,TrafficStyle style)
        {
            for(var roll=0f;roll<1;roll+=.01f)if(new TrafficTuning(level).Pick(roll)==style)return true;
            return false;
        }
        foreach(var (style,from) in new[]{(TrafficStyle.Weaver,1),(TrafficStyle.Blocker,3),(TrafficStyle.BrakeChecker,5),(TrafficStyle.Rammer,7),(TrafficStyle.Tailgater,4),(TrafficStyle.Pincer,9)})
            for(var level=1;level<=20;level++)Assert.AreEqual(level>=from,Has(level,style),$"{style} on level {level}");
        for(var level=2;level<=20;level++)
        {
            var easier=new TrafficTuning(level-1);var harder=new TrafficTuning(level);
            Assert.Less(harder.SpawnInterval,easier.SpawnInterval);Assert.Less(harder.AttackGap,easier.AttackGap);
            Assert.Greater(harder.Swerve,easier.Swerve);Assert.GreaterOrEqual(harder.Attackers,easier.Attackers);
            Assert.GreaterOrEqual(harder.Signal,.6f,"Always time to react");
            Assert.Greater(harder.CruiseSpeed,easier.CruiseSpeed);Assert.Less(harder.LaneChange,easier.LaneChange);
            Assert.Greater(harder.LaneSpeed,easier.LaneSpeed);Assert.GreaterOrEqual(harder.MaxCars,easier.MaxCars);
        }
    }

    [Test]
    public void TrafficComesInWavesAfterEachShield()
    {
        foreach(var level in new[]{1,6,20})
        {
            var race=new RaceSimulation();race.Start(level);
            var shields=System.Array.FindAll(race.Pickups,p=>p.Active&&p.Kind=="shield");
            Assert.Greater(shields.Length,1);
            foreach(var shield in shields)
                Assert.Greater(TrackSchedule.Pressure(level,shield.At/TrackSchedule.Pace+5.5f*TrackSchedule.Stretch(level)),.9f);
            Assert.AreEqual(0,TrackSchedule.Pressure(level,10));
        }
    }

    [Test]
    public void WithCombatOffNothingFiresAndTrafficCannotBeBurned()
    {
        var race=new RaceSimulation();race.CombatEnabled=false;race.Start(20,RaceMode.ExplicitLevel,3);
        Assert.IsFalse(System.Array.Exists(race.Pickups,p=>p.Active&&p.Kind=="fire"));
        var fired=0;race.Event+=e=>{if(e==GameEvent.Shoot||e==GameEvent.EnemyShoot)fired++;};
        race.Enemies[0]=new Enemy{Active=true,Branch=1,Z=11,Health=3,FireTimer=0};
        race.Step(Dt,new RaceInput(0,true,false,true));
        Assert.IsTrue(race.Enemies[0].Active,"The exhaust flame is a weapon too");
        for(var i=0;i<900;i++)race.Step(Dt,new RaceInput(0,true,false,true));
        Assert.AreEqual(0,fired);

        var armed=new RaceSimulation();armed.Start(20,RaceMode.ExplicitLevel,3);
        armed.Step(Dt,new RaceInput(0,true,false,true));
        Assert.IsTrue(armed.Shots[0].Active);
        armed.CombatEnabled=false;
        Assert.IsFalse(armed.Shots[0].Active,"Switching off mid-race clears what is in the air");
        Assert.IsFalse(System.Array.Exists(armed.Pickups,p=>p.Active&&p.Kind=="fire"));
    }

    // Holds one line through the bends and never reacts to traffic.
    private static RaceSimulation HoldOneLane(int level,int seed,float lane,System.Func<RaceSimulation,bool> stop)
    {
        var race=new RaceSimulation();race.Start(level,RaceMode.ExplicitLevel,seed);
        for(var i=0;i<60*200&&!race.Finished&&!race.InMiniGame&&!stop(race);i++)
            race.Step(Dt,new RaceInput(Mathf.Clamp((lane-race.Lateral)*.9f-race.Drift*.22f-race.BendPush*.1f,-1,1),true,false,true));
        return race;
    }

    [Test]
    public void TheSameSeedGivesTheSameTraffic()
    {
        string Traffic(int seed)
        {
            var race=HoldOneLane(20,seed,0,r=>r.Distance>1500);
            return string.Join("|",System.Array.ConvertAll(race.Enemies,e=>e.Active?$"{e.Style},{e.Move},{e.X:R},{e.Z:R},{e.Health}":"-"))+race.Damage;
        }
        Assert.AreEqual(Traffic(5),Traffic(5));
        Assert.AreNotEqual(Traffic(5),Traffic(6));
    }

    [Test]
    public void HoldingFireInOneLaneNoLongerSurvivesTheLastLevel()
    {
        int Wrecks(int level)
        {
            var wrecks=0;
            for(var seed=1;seed<=8;seed++)if(HoldOneLane(level,seed,seed%2==0?3.2f:-1.6f,r=>false).Damage>=100)wrecks++;
            return wrecks;
        }
        Assert.AreEqual(0,Wrecks(1),"Level 1 stays gentle");
        Assert.GreaterOrEqual(Wrecks(20),6);
    }

    [Test]
    public void OnlyAttackingRivalsShowTheirSignalLights()
    {
        var go=new GameObject("Traffic signals");
        try
        {
            var world=go.AddComponent<ArcadeWorld>();world.Build();
            var race=Duel(20,TrafficStyle.Blocker,1);
            world.RenderRace(race);
            var signal=go.transform.Find("Road traffic/Supercar/Attack signal");
            Assert.IsFalse(signal.gameObject.activeSelf);
            WaitFor(race,TrafficMove.Signal);world.RenderRace(race);
            Assert.IsTrue(signal.gameObject.activeSelf);
            Assert.Less(signal.GetComponent<MeshFilter>().sharedMesh.bounds.center.x,0,"A rival on the right signals left, towards the player");
            WaitFor(race,TrafficMove.Leave);world.RenderRace(race);
            Assert.IsFalse(signal.gameObject.activeSelf);
        }
        finally{Object.DestroyImmediate(go);}
    }
}
