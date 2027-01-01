using System.Collections.Generic;
using NUnit.Framework;
using TurboVerse;
using UnityEngine;

public sealed class MiniGameTests
{
    private const float Dt = 1f / 60f;

    [Test]
    public void BreakerCarsStayInsideTheTunnelWalls()
    {
        foreach (var level in new[] { 3, 7, 11, 15, 19 })
            for (var sequence = 0; sequence < TunnelBreaker.Rows; sequence++)
                for (var index = 0; index < TunnelBreaker.Columns; index++)
                    for (var age = 0f; age < 12; age += .37f)
                        Assert.LessOrEqual(Mathf.Abs(TunnelBreaker.CarX(level, sequence, index, age)), TunnelBreaker.Wall, $"L{level} S{sequence} I{index}");
    }

    [Test]
    public void BreakerDemoClearsEveryRowForThePerfectBonus()
    {
        var breaker = new TunnelBreaker();
        breaker.Start(3);
        for (var t = 0f; t < TunnelBreaker.Duration + 5 && breaker.Phase == BreakerPhase.Playing; t += Dt) breaker.Step(Dt, 0, true);
        Assert.AreEqual(BreakerPhase.Won, breaker.Phase);
        Assert.IsTrue(breaker.Perfect);
        Assert.AreEqual(TunnelBreaker.Columns * TunnelBreaker.Rows, breaker.Collected);
        Assert.AreEqual(80 * TunnelBreaker.CarScore + TunnelBreaker.Rows * TunnelBreaker.RowScore + TunnelBreaker.PerfectScore, breaker.Score);
    }

    [Test]
    public void BreakerWithoutSteeringEndsAsALoss()
    {
        var breaker = new TunnelBreaker();
        breaker.Start(19);
        for (var t = 0f; t < TunnelBreaker.Duration + 5 && breaker.Phase == BreakerPhase.Playing; t += Dt) breaker.Step(Dt, 1);
        Assert.AreEqual(BreakerPhase.Lost, breaker.Phase);
        Assert.AreNotEqual(BreakerEnd.None, breaker.Reason);
        Assert.IsFalse(breaker.Perfect);
    }

    // The two players below use only what a person has: the same speed as the controls, a 0.1 second reaction
    // delay, and what is on screen. The attract-mode autopilot is faster, so it cannot show this.
    private const int ReactionFrames = 6;

    [TestCase(2)] [TestCase(6)] [TestCase(10)] [TestCase(14)] [TestCase(18)]
    public void BreakerCanBeClearedPerfectlyAtPlayerSpeed(int level)
    {
        var game = new TunnelBreaker();
        game.Start(level);
        var seen = new Queue<float>();
        for (var t = 0f; t < TunnelBreaker.Duration + 5 && game.Phase == BreakerPhase.Playing; t += Dt)
        {
            seen.Enqueue(BreakerAim(game));
            var target = seen.Count > ReactionFrames ? seen.Dequeue() : 0;
            game.Step(Dt, Mathf.Clamp((target - game.PaddleX) * 4, -1, 1));
        }
        Assert.AreEqual(TunnelBreaker.Columns * TunnelBreaker.Rows, game.Collected, $"rows {game.ClearedRows} hits {game.Hits} {game.Reason}");
        Assert.IsTrue(game.Perfect);
    }

    private static float BreakerAim(TunnelBreaker game)
    {
        var first = game.IncomingCar;
        if (first < 0) return game.PaddleX;
        var target = game.IncomingTarget;
        var next = -1;
        for (var i = 0; i < game.Cars.Length; i++)
            if (i != first && game.Cars[i].Active && (next < 0 || game.Cars[i].Z > game.Cars[next].Z)) next = i;
        var slack = game.PaddleHalf * .8f;
        if (next >= 0) target = Mathf.Clamp(game.Cars[next].X, target - slack, target + slack);
        foreach (var shot in game.Shots)
        {
            if (!shot.Active) continue;
            var time = (TunnelBreaker.PlayerZ - shot.Z) / shot.Vz;
            if (time < 0 || time > .5f) continue;
            var x = shot.X + shot.Vx * time;
            var there = game.PaddleX + Mathf.Clamp(target - game.PaddleX, -TunnelBreaker.PaddleSpeed * time, TunnelBreaker.PaddleSpeed * time);
            if (Mathf.Abs(x - there) < 1.6f) target = x + (there >= x ? 2 : -2);
        }
        return target;
    }

    [TestCase(4)] [TestCase(8)] [TestCase(12)] [TestCase(16)] [TestCase(20)]
    public void SpaceBattleCanBeClearedPerfectlyAtPlayerSpeed(int level)
    {
        var best = 0;
        // Enemy paths and fire vary between attempts, so a good player gets several.
        for (var attempt = 1; attempt <= 20 && best < SpaceBattle.Sequences.Length * SpaceBattle.EnemyCount; attempt++)
        {
            var random = new System.Random(attempt);
            var game = new SpaceBattle(() => (float)random.NextDouble());
            game.Start(1, level);
            var seen = new Queue<float>();
            for (var t = 0f; t < 200 && game.Active; t += Dt)
            {
                seen.Enqueue(SpaceAim(game));
                var target = seen.Count > ReactionFrames ? seen.Dequeue() : 0;
                game.Step(Dt, Mathf.Clamp((target - game.PlayerX) * 3, -1, 1), true);
            }
            best = Mathf.Max(best, game.Kills);
        }
        Assert.AreEqual(SpaceBattle.Sequences.Length * SpaceBattle.EnemyCount, best);
    }

    [Test]
    public void SpaceEnemiesArrivingFromBehindPassBesideTheShip()
    {
        for (var ship = -SpaceBattle.Limit; ship <= SpaceBattle.Limit; ship += 2.5f)
        {
            var game = new SpaceBattle(() => .5f) { Demo = true };
            game.Start(8, 20);
            for (var i = 0; i < 600 && game.Phase != SpacePhase.Battle; i++) game.Step(Dt, 0, false);
            typeof(SpaceBattle).GetProperty(nameof(SpaceBattle.Sequence)).SetValue(game, SpaceBattle.BehindWave);
            game.PlayerX = ship;
            var checkedCount = 0;
            for (var i = 0; i < 360; i++)
            {
                game.Step(Dt, 0, false);
                foreach (var enemy in game.Enemies)
                {
                    if (!enemy.Active || enemy.Age > 1) continue;
                    checkedCount++;
                    Assert.Greater(Mathf.Abs(enemy.X - ship), SpaceBattle.CollisionRadius + 2, $"ship {ship} enemy {enemy.Index}");
                }
            }
            Assert.Greater(checkedCount, 0);
        }
    }

    // Where the enemy will be, as a player who has learned the formation would judge it.
    private static Vector2 SpaceFuture(SpaceBattle game, SpaceEnemy enemy, float seconds)
    {
        var d = SpaceDifficulty.ForSequence(game.Level, game.Sequence);
        var now = SpaceBattle.Position(game.Sequence, enemy.Index, enemy.Age, enemy.Target, enemy.Jitter, d.Accuracy);
        var later = SpaceBattle.Position(game.Sequence, enemy.Index, enemy.Age + seconds * d.Pace, enemy.Target, enemy.Jitter, d.Accuracy);
        return new Vector2(enemy.X, enemy.Z) + later - now;
    }

    private static float SpaceAim(SpaceBattle game)
    {
        if (game.Phase != SpacePhase.Battle) return 0;
        var aims = new List<Vector2>();
        var urgent = new Vector2(0, -1);
        var urgentValue = -1f;
        foreach (var enemy in game.Enemies)
        {
            if (!enemy.Active) continue;
            var point = new Vector2(enemy.X, enemy.Z);
            for (var k = 0; k < 3; k++)
                point = SpaceFuture(game, enemy, Mathf.Clamp((SpaceBattle.PlayerZ - 2 - point.y) / SpaceBattle.ShotSpeed, 0, .9f));
            if (point.y >= SpaceBattle.PlayerZ - 3) continue;
            var soon = SpaceFuture(game, enemy, .35f);
            var urgency = 1 + Mathf.Clamp01((enemy.Z + 40) / 45) * 3 + (soon.y > SpaceBattle.PlayerZ - 4 || soon.y < -62 ? 3 : 0);
            aims.Add(new Vector2(point.x, urgency));
            var value = urgency - Mathf.Abs(point.x - game.PlayerX) * .04f;
            if (value > urgentValue) { urgentValue = value; urgent = new Vector2(point.x, urgency); }
        }
        // Between waves, wait where the named formation starts.
        var ready = aims.Count > 0 ? urgent.x : Mathf.Clamp(SpaceBattle.Position(game.Sequence, 0, 1.8f, 0).x, -14, 14);
        var reach = game.Fire >= 8 ? 4f : 1.2f;
        float best = game.PlayerX, bestScore = float.MinValue;
        for (var x = -SpaceBattle.Limit; x <= SpaceBattle.Limit; x += .5f)
        {
            var score = -Mathf.Abs(x - game.PlayerX) * .03f - Mathf.Abs(x - ready) * .5f;
            foreach (var aim in aims) if (Mathf.Abs(aim.x - x) < reach) score += aim.y * .5f;
            foreach (var enemy in game.Enemies)
            {
                if (!enemy.Active || enemy.Z < -30) continue;
                for (var s = .04f; s <= .4f; s += .04f)
                {
                    var p = SpaceFuture(game, enemy, s);
                    var travel = Mathf.Clamp(x - game.PlayerX, -SpaceBattle.Speed * s, SpaceBattle.Speed * s);
                    if (Mathf.Abs(p.y - SpaceBattle.PlayerZ) < 2.8f && Mathf.Abs(p.x - game.PlayerX - travel) < SpaceBattle.CollisionRadius + .4f) score -= 60;
                }
            }
            foreach (var shot in game.EnemyShots)
            {
                if (!shot.Active || shot.Vz == 0) continue;
                var time = (SpaceBattle.PlayerZ - shot.Z) / shot.Vz;
                if (time < 0 || time > .8f) continue;
                var travel = Mathf.Clamp(x - game.PlayerX, -SpaceBattle.Speed * time, SpaceBattle.Speed * time);
                if (Mathf.Abs(shot.X + shot.Vx * time - game.PlayerX - travel) < 1.6f) score -= 45;
            }
            if (score > bestScore) { bestScore = score; best = x; }
        }
        return best;
    }

    [Test]
    public void WinningAMiniGameRepairsHalfTheHullNotAllOfIt()
    {
        var race = new RaceSimulation();
        race.Start(2);
        typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Phase)).SetValue(race, RacePhase.TunnelBreaker);
        typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Damage)).SetValue(race, 80);
        race.Breaker.Start(2);
        for (var i = 0; i < 60 * 60 && !race.BreakerWon; i++)
            race.Step(Dt, new RaceInput(Mathf.Clamp((BreakerAim(race.Breaker) - race.Breaker.PaddleX) * 4, -1, 1), false, false, false));
        Assert.IsTrue(race.BreakerWon);
        Assert.AreEqual(80 - RaceSimulation.BonusRepair, race.Damage);
    }

    [Test]
    public void SimulationToUnityMappingPlacesOncomingObjectsAheadOfTheCar()
    {
        Assert.AreEqual(MiniGameViews.CarZ, MiniGameViews.ToUnityZ(TunnelBreaker.PlayerZ, TunnelBreaker.PlayerZ));
        Assert.Greater(MiniGameViews.ToUnityZ(-100, TunnelBreaker.PlayerZ), MiniGameViews.CarZ);
        Assert.Greater(MiniGameViews.ToUnityZ(-40, SpaceBattle.PlayerZ), MiniGameViews.CarZ);
    }

    [TestCase(2, RacePhase.TunnelBreaker)]
    [TestCase(6, RacePhase.TunnelBreaker)]
    [TestCase(10, RacePhase.TunnelBreaker)]
    [TestCase(14, RacePhase.TunnelBreaker)]
    [TestCase(18, RacePhase.TunnelBreaker)]
    [TestCase(3, RacePhase.Maze)]
    [TestCase(7, RacePhase.Maze)]
    [TestCase(11, RacePhase.Maze)]
    [TestCase(15, RacePhase.Maze)]
    [TestCase(19, RacePhase.Maze)]
    [TestCase(4, RacePhase.SpaceBattle)]
    [TestCase(8, RacePhase.SpaceBattle)]
    [TestCase(12, RacePhase.SpaceBattle)]
    [TestCase(16, RacePhase.SpaceBattle)]
    [TestCase(20, RacePhase.SpaceBattle)]
    public void DemoRaceEntersAndReturnsFromTheMiniGame(int level, RacePhase expected)
    {
        var race = new RaceSimulation();
        race.Start(level, RaceMode.LevelPreviewDemo, 7);
        if (expected != RacePhase.SpaceBattle) typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Damage)).SetValue(race, 30);
        var seen = new HashSet<RacePhase>();
        var events = new List<GameEvent>();
        race.Event += events.Add;
        var resumedDistance = -1f;
        for (var i = 0; i < 60 * 260 && !race.Finished; i++)
        {
            var was = race.InMiniGame;
            race.Step(RaceSimulation.FixedStep, new RaceInput(0, true, false, false));
            seen.Add(race.Phase);
            if (was && !race.InMiniGame) { resumedDistance = race.Distance; break; }
        }
        Assert.Contains(expected, new List<RacePhase>(seen));
        Assert.Greater(resumedDistance, 0, "race should resume on the road");
        Assert.AreEqual(RacePhase.Road, race.Phase);
        Assert.LessOrEqual(race.Elapsed, TrackSchedule.Duration(level));
        Assert.Contains(RacePhase.EntryLane, new List<RacePhase>(seen));
        Assert.AreEqual(1,events.FindAll(e=>e==GameEvent.BreakerStart||e==GameEvent.SpaceStart).Count);
        Assert.AreEqual(1,events.FindAll(e=>e==GameEvent.BreakerEnd||e==GameEvent.SpaceReturn).Count);
        Assert.AreEqual(race.Entry.ReturnAt,resumedDistance,.01f);
        if (expected == RacePhase.TunnelBreaker)
        {
            Assert.IsTrue(race.BreakerWon);
            CollectionAssert.Contains(events, GameEvent.BreakerReward);
            StringAssert.StartsWith("TUNNEL BREAKER CLEAR", ArcadeGame.EventMessage(race, GameEvent.BreakerEnd));
            Assert.AreEqual(0, race.Damage);}
        else if (expected == RacePhase.Maze)
        {
            Assert.IsTrue(race.BreakerWon, "demo should drive the correct route to the flag");
            CollectionAssert.Contains(events, GameEvent.MazeFinish);
            Assert.GreaterOrEqual(race.Maze.Score, MazeRun.FinishBonus);
            StringAssert.StartsWith("ISLAND MAZE CLEAR", ArcadeGame.EventMessage(race, GameEvent.BreakerEnd));
            StringAssert.EndsWith("50% REPAIR", ArcadeGame.EventMessage(race, GameEvent.BreakerEnd));
            CollectionAssert.Contains(events, GameEvent.BreakerReward);
            Assert.AreEqual(0, race.Damage, "winning the maze repairs the car");
        }
        else
        {
            var ramp = TrackSchedule.SpaceRamp(level);
            Assert.AreEqual(ramp + SpaceBattle.RampLength + SpaceBattle.RampAfter + TunnelBreaker.PlayerZ, race.Distance, .01f);
            Assert.LessOrEqual(Mathf.Abs(race.Lateral), 2.4f);
            Assert.IsTrue(race.SpaceAttempted);
        }
    }

    [Test]
    public void HudAnnouncesTheSpaceRampBeforeLaunch()
    {
        var race = new RaceSimulation();
        race.Start(4, RaceMode.LevelPreviewDemo, 1);
        Assert.AreEqual("", ArcadeHud.MiniStatus(race).title);
        for (var i = 0; i < 60 * 200 && race.Distance < race.Entry.Start - 100; i++) race.Step(RaceSimulation.FixedStep, new RaceInput(0, true, false, false));
        Assert.AreEqual(("SPACE BATTLE","LEFT SLIP ROAD"), ArcadeHud.MiniStatus(race));
    }

    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    public void EntranceCarriesSpeedAndOnlyHandsControlOverAtThePad(int level)
    {
        var race=new RaceSimulation();race.Start(level,RaceMode.ExplicitLevel,7);
        var lane=race.Entry;
        var approach=new RaceInput(0,true,false,true);
        var priorDistance=0f;
        for(var i=0;i<12000&&!race.Finished&&race.Phase!=RacePhase.EntryLane;i++)
        {
            priorDistance=race.Distance;
            var steer=Mathf.Clamp((race.EntryAhead?lane.Centre:0)-race.Lateral,-1,1);
            race.Step(Dt,new RaceInput(steer,true,false,true));
        }
        Assert.AreEqual(RacePhase.EntryLane,race.Phase);
        var entrySpeed=race.EntrySpeed;
        Assert.AreEqual((race.Distance-priorDistance)/Dt,entrySpeed,.02f,"Speed must carry through the fork");
        var offset=race.EntryOffset;
        for(var i=0;i<9;i++)race.Step(Dt,new RaceInput(offset>=0?-1:1,false,true,false));
        Assert.IsFalse(race.EntryBoost);
        Assert.Less(race.EntrySpeed,entrySpeed,"Brakes still work before the pad");
        Assert.Greater(Mathf.Abs(race.EntryOffset-offset),.45f,"Steering still works before the pad");
        Assert.LessOrEqual(Mathf.Abs(race.EntryOffset),BonusLane.Half-.9f+.001f);

        for(var i=0;i<600&&!race.EntryBoost;i++)race.Step(Dt,approach);
        Assert.IsTrue(race.EntryBoost);
        var padSpeed=race.EntrySpeed;
        var padOffset=race.EntryOffset;
        for(var i=0;i<6;i++)race.Step(Dt,new RaceInput(padOffset>=0?1:-1,false,true,false));
        Assert.Greater(race.EntrySpeed,padSpeed,"The pad now controls acceleration");
        Assert.Less(Mathf.Abs(race.EntryOffset),Mathf.Abs(padOffset),"Held steering cannot pull the car away after the pad");
    }

    [TestCase(2)] [TestCase(6)] [TestCase(10)] [TestCase(14)] [TestCase(18)]
    [TestCase(3)] [TestCase(7)] [TestCase(11)] [TestCase(15)] [TestCase(19)]
    [TestCase(4)] [TestCase(8)] [TestCase(12)] [TestCase(16)] [TestCase(20)]
    public void PlayerCanTakeOrBypassTheSignedLane(int level)
    {
        foreach(var direction in new[]{0,-1,1})
        {
            var race=new RaceSimulation();
            race.Start(level,RaceMode.ExplicitLevel,7);
            var lane=race.Entry;
            var target=direction*lane.Centre;
            var boosts=0;
            race.Event+=e=>{if(e==GameEvent.Pickup&&race.Phase==RacePhase.EntryLane)boosts++;};
            for(int i=0;i<60*200&&!race.Finished&&race.Distance<lane.Start;i++)
            {
                var steer=Mathf.Clamp(((race.EntryAhead?target:0)-race.Lateral)*3,-1,1);
                race.Step(Dt,new RaceInput(steer,true,false,true));
                // This driver ignores traffic, which would wreck it on the hardest levels.
                race.Repair(100);
            }
            Assert.GreaterOrEqual(race.Distance,lane.Start);
            if(direction!=1)
            {
                for(int i=0;i<60*15&&race.Distance<lane.ReturnAt+10;i++)
                {
                    race.Step(Dt,new RaceInput(lane.Side,true,false,false));
                    Assert.IsFalse(race.InMiniGame,"Steering across after the fork must not trigger a bonus");
                }
                Assert.AreEqual(0,boosts);
                Assert.AreEqual(lane.Space,race.SpaceMissed);
                continue;
            }
            Assert.AreEqual(RacePhase.EntryLane,race.Phase,$"L{level} lateral {race.Lateral} world {race.World}");
            Assert.IsFalse(race.EntryBoost);
            var beforePause=race.EntryDistance;
            race.Pause();
            race.Step(Dt,new RaceInput());
            Assert.AreEqual(beforePause,race.EntryDistance);
            race.Resume();
            float initial=race.EntrySpeed;
            for(int i=0;i<600&&race.Phase==RacePhase.EntryLane;i++)
            {
                race.Step(Dt,new RaceInput(lane.Side,true,false,false));
                Assert.AreEqual(race.EntryDistance>=lane.BoostAt,race.EntryBoost);
            }
            Assert.AreEqual(1,boosts);
            Assert.GreaterOrEqual(race.EntrySpeed,initial);
            Assert.GreaterOrEqual(race.EntrySpeed,34);
            Assert.AreEqual(lane.Gate,race.EntryDistance,.001f);
            Assert.AreEqual(0,race.EntryOffset,.01f);
            Assert.AreEqual(lane.Space?RacePhase.SpaceLaunch:RacePhase.TunnelBreakerTravel,race.Phase);
            Assert.AreEqual(lane.Space?"HYPERSPACE":"HYPERSPEED",ArcadeHud.MiniStatus(race).title);
        }
    }

    [Test]
    public void MiniGamesRotateEveryFourLevelsFromLevelTwo()
    {
        for (var level = 1; level <= 20; level++)
        {
            Assert.AreEqual(level >= 2 && level % 4 == 2, TrackSchedule.Breaker(level), $"breaker {level}");
            Assert.AreEqual(level >= 3 && level % 4 == 3, TrackSchedule.Maze(level), $"maze {level}");
            Assert.AreEqual(level >= 4 && level % 4 == 0, TrackSchedule.Space(level), $"space {level}");
            Assert.AreEqual(level >= 2 && level % 4 != 1, TrackSchedule.Bonus(level));
        }
        var bonusLevels = new List<int>();
        for (var level = 1; level <= 20; level++)
        {
            Assert.IsFalse(TrackSchedule.Breaker(level) && TrackSchedule.Maze(level), $"level {level} has two mini-games");
            if (TrackSchedule.Bonus(level)) bonusLevels.Add(level);
        }
        CollectionAssert.AreEqual(new[] { 3, 7, 11, 15, 19 }, bonusLevels.FindAll(TrackSchedule.Maze));
        CollectionAssert.AreEqual(new[] { 2, 6, 10, 14, 18 }, bonusLevels.FindAll(TrackSchedule.Breaker));
        for (var i = 0; i < bonusLevels.Count; i++)
        {
            var side = TrackSchedule.Get(bonusLevels[i]).Entry.Side;
            Assert.AreEqual(i % 2 == 0 ? -1 : 1, side, $"level {bonusLevels[i]} exit side");
        }
        Assert.AreEqual("TUNNEL BREAKER", TrackSchedule.BonusName(2));
        Assert.AreEqual("ISLAND MAZE", TrackSchedule.BonusName(3));
        Assert.AreEqual("SPACE BATTLE", TrackSchedule.BonusName(4));
    }

    private static MazeRun PlayingMaze(int level)
    {
        var maze = new MazeRun();
        maze.Start(level);
        maze.Go();
        return maze;
    }

    [TestCase(3)] [TestCase(7)] [TestCase(11)] [TestCase(15)] [TestCase(19)]
    public void MazeDemoFollowsTheRouteToTheFlagForTheBonus(int level)
    {
        var maze = PlayingMaze(level);
        var boosts = 0;
        for (var t = 0f; t < maze.TimeLimit + 2 && maze.Phase == MazePhase.Playing; t += Dt)
            if (maze.Step(Dt, 0, false, true).Boost) boosts++;
        Assert.AreEqual(MazePhase.Won, maze.Phase);
        Assert.GreaterOrEqual(boosts, 1, "the correct route carries at least one boost");
        Assert.Greater(maze.Remaining, 0);
        Assert.AreEqual(MazeRun.FinishBonus + MazeRun.SecondBonus * Mathf.Floor(maze.Remaining), maze.Score);
    }

    [Test]
    public void MazeTimeLimitMatchesDrivingTheRouteAtFourTimesSpeed()
    {
        var maze = PlayingMaze(3);
        Assert.AreEqual(4, MazeRun.Cruise);
        var cruiseTime = maze.RouteLength / (MazeRun.Cruise * MazeRun.Unit);
        Assert.Greater(maze.TimeLimit, cruiseTime);
        Assert.Less(maze.TimeLimit, cruiseTime * 1.2f + 4);
        for (var t = 0f; t < maze.TimeLimit + 2 && maze.Phase == MazePhase.Playing; t += Dt) maze.Step(Dt, 0, true, false, true);
        Assert.AreEqual(MazePhase.Lost, maze.Phase, "crawling on the brakes cannot beat the clock");
    }

    [Test]
    public void MazeNeedsPlayerThrottleAndSteeringInsteadOfAutopilot()
    {
        var maze=PlayingMaze(3);
        for(var i=0;i<120;i++)maze.Step(Dt,0,false,false);
        Assert.AreEqual(0,maze.S);
        Assert.AreEqual(0,maze.Drive);
        for(var i=0;i<120;i++)maze.Step(Dt,0,false,false,true);
        Assert.Greater(maze.S,0);
        Assert.AreEqual(MazeRun.Cruise,maze.Drive,.01f);
        var before=maze.S;
        for(var i=0;i<120;i++)maze.Step(Dt,0,false,false);
        Assert.Greater(maze.S,before);
        Assert.AreEqual(0,maze.Drive);
        before=maze.S;
        for(var i=0;i<60;i++)maze.Step(Dt,0,false,false);
        Assert.AreEqual(before,maze.S);
        for(var i=0;i<15;i++)maze.Step(Dt,-1,false,false,true);
        Assert.Less(maze.Lateral,0);
        Assert.Less(maze.Heading,0);
        for(var i=0;i<60;i++)maze.Step(Dt,0,true,false,true);
        Assert.AreEqual(MazeRun.Slow,maze.Drive,.01f);
    }

    [Test]
    public void FifthDistinctMazeWallHitEndsTheBonus()
    {
        var maze=PlayingMaze(3);
        for(var hit=1;hit<=MazeRun.MaxWallHits;hit++)
        {
            var side=hit%2==0?-1:1;
            for(var i=0;i<180&&maze.WallHits<hit&&maze.Phase==MazePhase.Playing;i++)
                maze.Step(Dt,side,false,false,true);
            Assert.AreEqual(hit,maze.WallHits);
            Assert.AreEqual(hit==MazeRun.MaxWallHits?MazePhase.Lost:MazePhase.Playing,maze.Phase);
            for(var i=0;i<20&&maze.Phase==MazePhase.Playing;i++)maze.Step(Dt,side,false,false,true);
            Assert.AreEqual(hit,maze.WallHits,"holding a wall is not another impact");
        }
        Assert.AreEqual(MazeEnd.Walls,maze.Reason);
        StringAssert.Contains("5 WALL HITS",ArcadeHud.MazeStatus(maze).detail);
        Assert.Less(MazeRun.CarScale,1);
    }

    [Test]
    public void MazeWrongTurnsThatMissTheFlagEndTheBonus()
    {
        var sawLoop = false; var sawDead = false;
        for (var level = 3; level <= 19; level += 4)
        {
            var maze = PlayingMaze(level);
            for (var t = 0f; t < maze.TimeLimit + 2 && maze.Phase == MazePhase.Playing; t += Dt)
            {
                var steer = maze.Upcoming != null && maze.ToJunction < MazeRun.DecisionRange ? Mathf.Clamp(-maze.Upcoming.Correct * 1.5f - maze.Lateral, -1, 1) : Mathf.Clamp(-maze.Lateral, -1, 1);
                var e = maze.Step(Dt, steer, false, false, true);
                if (e.Loop)
                {
                    sawLoop = true;
                    Assert.AreEqual(0, Vector2.Distance(maze.Position(out _), maze.Roads[0].Points[0]), 3f, "the loop circles back to START");
                }
            }
            if (maze.Phase == MazePhase.Lost && maze.Reason == MazeEnd.DeadEnd) sawDead = true;
            Assert.AreEqual(MazePhase.Lost, maze.Phase, "a road that misses the flag ends the bonus");
            if (sawLoop && maze.Reason == MazeEnd.Loop) Assert.Greater(maze.Remaining, 0, "looping ends the bonus, not the clock");
        }
        Assert.IsTrue(sawLoop, "some wrong turns sweep round the island to START and end the bonus");
        Assert.IsTrue(sawDead, "some wrong turns are dead ends");
    }

    [Test]
    public void MazeGetsHarderEachTimeItReturns()
    {
        MazeRun previous = null;
        for (var level = 3; level <= 19; level += 4)
        {
            var maze = PlayingMaze(level);
            Assert.AreEqual(maze.Rows, maze.Junctions.Count);
            if (previous != null)
            {
                Assert.Greater(maze.Rows, previous.Rows);
                Assert.Greater(maze.RouteLength, previous.RouteLength);
            }
            previous = maze;
        }
    }

    [Test]
    public void MazeLevelRaceShowsCountdownInTheHudAndReturnsToTheRoad()
    {
        var race = new RaceSimulation();
        race.Start(3, RaceMode.LevelPreviewDemo, 7);
        for (var i = 0; i < 60 * 260 && race.Phase != RacePhase.Maze; i++) race.Step(RaceSimulation.FixedStep, new RaceInput(0, true, false, false));
        Assert.AreEqual(RacePhase.Maze, race.Phase);
        Assert.AreEqual("ISLAND MAZE", ArcadeHud.MiniStatus(race).title);
        race.ExitMini();
        for (var i = 0; i < 60 * 30 && race.InMiniGame; i++) race.Step(RaceSimulation.FixedStep, new RaceInput());
        Assert.AreEqual(RacePhase.Road, race.Phase);
        Assert.IsFalse(race.BreakerWon);
    }
}
