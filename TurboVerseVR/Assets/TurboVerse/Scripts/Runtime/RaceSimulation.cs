using System;
using UnityEngine;

namespace TurboVerse
{
    public enum WorldKind { Terra,Neon,Real=Terra,SciFi=Neon }
    public enum RaceState { Ready,Loading,Playing,Paused,Complete,Over }
    public enum RaceMode { Campaign,ExplicitLevel,DailyChallenge,Endless,LevelPreviewDemo,AttractDemo }
    public enum RacePhase { Road,Jump,Landing,TunnelBreakerTravel,TunnelBreaker,SpaceLaunch,SpaceFlight,SpaceBattle,SpaceReturn,EntryLane,Maze }
    public enum Assist { Off,Low,Medium,High }
    public enum GameEvent { Shoot,EnemyShoot,Enemy,AmmoDrop,Pickup,Collision,Obstacle,Crash,Landing,World,Cyclone,SpaceStart,SpaceMiss,SpaceCollision,SpaceHit,SpaceEnemyShoot,SpaceRepair,SpaceBonus,SpaceReturn,BreakerStart,BreakerCar,BreakerRow,BreakerMiss,BreakerRelease,BreakerHit,BreakerEnd,BreakerReward,Over,Complete,RoadBonus,MazeJunction,MazeBoost,MazeLoop,MazeCrash,MazeFinish,MazeWall,BonusEntry,TrafficWarning,DriftTier }
    public readonly struct RaceInput
    {
        public readonly float Steering; public readonly bool Accelerate,Brake,Fire,Select,Back,Camera,Recenter;
        public RaceInput(float steering,bool accelerate,bool brake,bool fire,bool select=false,bool back=false,bool camera=false,bool recenter=false)
        {Steering=Mathf.Clamp(steering,-1,1);Accelerate=accelerate;Brake=brake;Fire=fire;Select=select;Back=back;Camera=camera;Recenter=recenter;}
    }
    public sealed class RaceSimulation
    {
        public const int LevelCount=TrackData.CircuitCount; public const float PickupWindow=2.3f,RaceDuration=180f,RoadWidth=16f,FixedStep=1f/60f;
        public int Level {get;private set;}=1; public float Distance {get;private set;} public float Elapsed {get;private set;} public float RealElapsed {get;private set;}
        public float Speed {get;private set;}=25; public float Lateral {get;private set;} public int Score {get;private set;} public int Damage {get;private set;}
        public int FireMultiplier {get;private set;}=1; public bool FireLocked {get;private set;} public int SpeedGear {get;private set;} public int SpeedMultiplier=>TrackSchedule.Gears[SpeedGear];
        // Effective engine multiplier; it pulls up through each gear instead of jumping, and tapers near the top.
        public float Drive {get;private set;}=1;
        public bool Finished=>State==RaceState.Complete||State==RaceState.Over; public WorldKind World {get;private set;}=WorldKind.Real;
        public RaceState State {get;private set;}=RaceState.Ready; public RacePhase Phase {get;private set;}=RacePhase.Road; public RaceMode Mode {get;private set;}
        public Assist AccelerationAssist=Assist.Low,SteeringAssist=Assist.Off; public bool Paused=>State==RaceState.Paused; public bool IsDemo=>Mode==RaceMode.AttractDemo||Mode==RaceMode.LevelPreviewDemo;
        public static float SteeringHelp(Assist assist)=>assist==Assist.High?.2f:assist==Assist.Medium?.1f:assist==Assist.Low?.05f:0;
        public int Seed {get;private set;} public int LevelsPlayed {get;private set;}=1; public int Unlocked {get;private set;}=1; public float Shield {get;private set;}
        public const float TurboDuration=3;
        public float Turbo {get;private set;} public float TurboPower {get;private set;} public bool TurboActive=>Turbo>0; public float JumpHeight=>0;
        public float CornerLoad {get;private set;} public float CornerDrag {get;private set;}
        public float SpeedFraction=>Mathf.Clamp01(Mathf.Min(Speed,25)*Drive*SpeedPenalty/(25f*TrackSchedule.Gears[TrackSchedule.Gears.Length-1]));
        public const int DamageScale=2,HealthRepair=30,BonusRepair=50;
        private static readonly float[] TierSpeed={1,.92f,.84f,.75f},TierResponse={1,.8f,.65f,.5f};
        /// <summary>0 below 25% damage, then 1, 2 and 3 from 25%, 50% and 75%.</summary>
        public int DamageTier=>Mathf.Min(3,Damage/25);
        public float SpeedPenalty=>TierSpeed[DamageTier];
        public float SteeringResponse=>TierResponse[DamageTier];
        public float SteeringVelocity {get;private set;} public float Cornering {get;private set;} public float BendPush {get;private set;} public float Drift {get;private set;} public float Recovery {get;private set;} public float CrashAge {get;private set;}
        public float DriftCharge {get;private set;}
        public int DriftTier {get;private set;}
        public float DriftBoost {get;private set;}
        public float DriftBoostTime {get;private set;}
        public float VisualTime {get;private set;} public float MiniTime {get;private set;} public float PhaseTime {get;private set;}
        public int FireEncountered {get;private set;} public int FireCollected {get;private set;} public int FireBoosts {get;private set;}
        public int Bonus=>Result?.Points??0; public int DistancePoints {get;private set;} public int Branch {get;private set;}=1;
        public int BankedScore {get;private set;}
        public int LevelBaseScore=>Score-BankedScore-(State==RaceState.Complete?Bonus:0);
        public int LevelScore=>Score-BankedScore;
        public int DisplayedScore=>State==RaceState.Complete?BankedScore+LevelBaseScore+DisplayedBonus:Score;
        public int DisplayedLevelScore=>DisplayedScore-BankedScore;
        public int DisplayedBonus=>Result?.Display.Points??0;
        public bool GravelActive {get;private set;}
        public bool SnowActive {get;private set;}
        public string RoadSurface {get;private set;}="tarmac";
        public float RoadGrip {get;private set;}=1;
        public float Spin {get;private set;}
        public float CycloneHit {get;private set;}
        public float RoadBonus {get;private set;}
        public int RoadBonusCount {get;private set;}
        public bool RoadBonusCollected(int index)=>roadBonuses.Contains(index);
        public Cyclone? UpcomingCyclone {get;private set;}
        private readonly System.Collections.Generic.HashSet<int> roadPatches=new System.Collections.Generic.HashSet<int>(),cyclones=new System.Collections.Generic.HashSet<int>(),roadBonuses=new System.Collections.Generic.HashSet<int>();
        public RaceResult Result {get;private set;}
        private float finishTime;
        public float FinishTime=>finishTime;
        public event Action<GameEvent> Event;
        private float accumulator,scoreProgress,gearTime,fireCooldown,boostTimer,collisionCooldown,wallCooldown,spin; private int junctionIndex; private bool turboEnding;
        private float originDistance,originElapsed,originReal,originLane;private int originPoints;
        private readonly float[] boosts=new float[3];private bool branchChosen;private int lastSplit; private float enemyTimer,attackTimer;private int featureZone;private WorldKind featureOrigin;
        public const int PickupCount=23, ShotCount=112, EnemyShotCount=48, EnemyPool=18;
        public readonly Enemy[] Enemies=new Enemy[EnemyPool];public readonly Projectile[] Shots=new Projectile[ShotCount];public readonly Projectile[] EnemyShots=new Projectile[EnemyShotCount];
        public readonly Pickup[] Pickups=new Pickup[PickupCount];
        public readonly System.Collections.Generic.HashSet<int> HitObstacles=new System.Collections.Generic.HashSet<int>();
        public string LastPickup { get; private set; }
        public int LastEnemyWeapon {get;private set;}
        public bool Afterburner { get; private set; }
        private bool queuedFire;
        private bool cornerSteered;
        private bool combatEnabled=true;
        /// <summary>Off for pure racing: no firing, enemy fire, burning traffic or fire pickups. Space Battle keeps its weapons.</summary>
        public bool CombatEnabled
        {
            get=>combatEnabled;
            set{combatEnabled=value;if(!value)Disarm();}
        }
        private void Disarm()
        {
            for(var i=0;i<Shots.Length;i++)Shots[i]=default;for(var i=0;i<EnemyShots.Length;i++)EnemyShots[i]=default;
            for(var i=0;i<Pickups.Length;i++)if(Pickups[i].Kind=="fire"||Pickups[i].Kind=="ammo")Pickups[i].Active=false;
        }
        private static readonly float[][] Fans = {
            new[]{0f},new[]{-.5f,.5f},new[]{-1.2f,-.4f,.4f,1.2f},
            new[]{-1.8f,-1.25f,-.7f,-.2f,.2f,.7f,1.25f,1.8f}
        };
        private readonly int[] bag={0,1,2};private int bagIndex=3;private int spawnCount,lastLane=-99,killCount;private float lastSpawn;private SeedRandom rng=new SeedRandom(1);
        public TrackScheduleData Schedule=>TrackSchedule.Get(Level);
        public BonusLane Entry=>Schedule.Entry;
        public float EntryDistance {get;private set;}
        public float EntrySpeed {get;private set;}
        private float entryBoostSpeed;
        public float EntryOffset {get;private set;}
        public bool OnEntryLane=>Phase==RacePhase.EntryLane||
            Phase==RacePhase.TunnelBreakerTravel&&!BreakerReturning&&BreakerTravelProgress<.78f||
            Phase==RacePhase.SpaceLaunch&&PhaseTime<.16f;
        public bool EntryBoost=>(OnEntryLane&&EntryDistance>=Entry.BoostAt)||Phase==RacePhase.SpaceLaunch;
        public bool EntryAhead=>Phase==RacePhase.Road&&Entry!=null&&Distance<Entry.Start&&Entry.Start-Distance<220;
        public float RoadWidthAt=>TrackSchedule.Profile(Distance,Level,Branch,World).Width(Distance);
        public float FlameLength=>Mathf.Lerp(2.5f+1.3f*SpeedGear,14,TurboPower);
        public float FlameWidth=>Mathf.Lerp(.65f+.18f*SpeedGear,2.4f,TurboPower);
        public int Position {get {var position=1;foreach(var rival in Enemies)if(rival.Active&&rival.Z<8)position++;return position;}}
        public bool GhostVisible {get;set;}
        public float GhostDistance {get;set;}
        public float GhostLateral {get;set;}
        public int GhostBranch {get;set;}=1;
        public float GhostDeltaSeconds {get;set;}
        public float RivalDeltaSeconds {get;set;}
        public bool RivalWon {get;set;}
        public float GearProgress=>SpeedGear>=TrackSchedule.Gears.Length-1?1:Mathf.Clamp01(Mathf.InverseLerp(SpeedGear>0?TrackSchedule.Gears[SpeedGear-1]:0,SpeedMultiplier,Drive)*.6f+gearTime/ShiftDelay*.4f);
        public const float ShiftDelay=.45f;
        public void Start(int level) => Start(level,Mode,Seed);
        public void Start(int level,RaceMode mode,int seed=1)
        {
            Level=Progression.IsDrag(level)?level:Mathf.Clamp(level,1,LevelCount);Mode=mode;Seed=seed;rng=new SeedRandom(seed);Distance=Elapsed=RealElapsed=VisualTime=MiniTime=PhaseTime=0;Speed=25;Lateral=0;Score=DistancePoints=Damage=0;scoreProgress=0;FireMultiplier=1;FireLocked=false;FireBoosts=FireEncountered=FireCollected=0;Shield=Turbo=TurboPower=0;turboEnding=false;SteeringVelocity=Cornering=Drift=BendPush=CornerLoad=CornerDrag=Recovery=CrashAge=0;DriftCharge=0;DriftTier=0;DriftBoost=DriftBoostTime=0;GhostVisible=false;GhostDistance=GhostLateral=GhostDeltaSeconds=RivalDeltaSeconds=0;GhostBranch=1;RivalWon=false;State=RaceState.Playing;Phase=RacePhase.Road;World=WorldKind.Real;accumulator=gearTime=fireCooldown=boostTimer=collisionCooldown=spin=enemyTimer=lastSpawn=0;attackTimer=2;junctionIndex=bagIndex=spawnCount=killCount=0;bagIndex=3;lastLane=-99;branchChosen=false;lastSplit=0;Result=null;finishTime=0;BankedScore=0;LevelsPlayed=1;for(var i=0;i<boosts.Length;i++)boosts[i]=0;
            wallCooldown=0;
            cornerSteered=false;
            for(var i=0;i<Enemies.Length;i++)Enemies[i]=default;for(var i=0;i<Shots.Length;i++)Shots[i]=default;for(var i=0;i<EnemyShots.Length;i++)EnemyShots[i]=default;for(var i=0;i<Pickups.Length;i++)Pickups[i]=default;Breaker.Reset();Maze.Reset();BreakerReturning=false;BreakerResult=BreakerEnd.None;BreakerWon=false;BreakerReward=string.Empty;ReturnSpin=SpaceRoadReturn=0;SpaceAttempted=SpaceMissed=SpaceFailed=false;miniScore=0;
            SpeedGear=0;Drive=1;Branch=1;featureZone=0;featureOrigin=WorldKind.Real;LastPickup=null;Afterburner=queuedFire=false;
            LastEnemyWeapon=0;
            HitObstacles.Clear();
            roadPatches.Clear();cyclones.Clear();roadBonuses.Clear();GravelActive=SnowActive=false;Spin=CycloneHit=RoadBonus=RoadBonusCount=0;UpcomingCyclone=null;
            EntryDistance=EntrySpeed=EntryOffset=entryBoostSpeed=0;
            SpaceGame.Reset();
            Schedule.BuildPickups(Level,seed);
            if (Schedule.Pickups.Count>Pickups.Length) throw new InvalidOperationException("Road pickup pool exhausted");
            for(var i=0;i<Schedule.Pickups.Count;i++)
            {
                var p=Schedule.Pickups[i];
                var at=p.Time*TrackSchedule.Pace;
                var lane=Mathf.Min(4.2f,TrackSchedule.Profile(at,Level,Branch).Width(at)*.5f-1.4f);
                Pickups[i]=new Pickup{Active=true,Kind=p.Kind,At=at,Lane=p.Kind=="turbo"?0:(i%3-1)*lane};
            }
            if(Drag)StartDrag();
            if(!combatEnabled)Disarm();
        }
        public void Next()
        {
            var previous=Score;var damage=Damage;var speed=SpeedGear;var shield=Shield;var played=LevelsPlayed;
            var timers=(float[])boosts.Clone();
            var locked=FireLocked;var collected=FireCollected;var encountered=FireEncountered;
            Start(Progression.Next(Level),RaceMode.Campaign,Seed);
            BankedScore=previous;Score=previous;scoreProgress=previous;Damage=damage;Shield=shield;LevelsPlayed=Mathf.Min(Progression.Count,played+1);
            // A drag race is always a standing start; circuits keep the gear carried from the previous stage.
            if(!Drag){SpeedGear=speed;Drive=SpeedMultiplier;}
            for(var i=0;i<timers.Length;i++) if(timers[i]>0){boosts[i]=timers[i];FireBoosts++;}
            FireCollected=collected;FireEncountered=encountered;FireLocked=locked;
            UpdateFire();
        }
        public void Retry()
        {
            var banked=BankedScore;var played=LevelsPlayed;var level=Level;var mode=Mode;var seed=Seed;
            Start(level,mode,seed);BankedScore=banked;Score=banked;scoreProgress=banked;LevelsPlayed=played;
        }
        public void RestartCampaign()=>Start(1,RaceMode.Campaign,Seed);
        public void AdvanceTimeBonus(float dt){if(State==RaceState.Complete)Result?.Tick(dt);}
        public void CompleteLevel(float actual)
        {
            if(State==RaceState.Complete)return;
            finishTime=Mathf.Max(0,actual);RealElapsed=finishTime;Result=new RaceResult(finishTime,TrackSchedule.Duration(Level));
            RivalDeltaSeconds=finishTime-TrackSchedule.RivalParSeconds(Level);
            RivalWon=RivalDeltaSeconds>0;
            Score+=Bonus;scoreProgress=Score;State=RaceState.Complete;if(!IsDemo)Unlocked=Mathf.Max(Unlocked,Progression.Slot(Progression.Next(Level))+1);Event?.Invoke(GameEvent.Complete);
        }
        public void Pause() {if(State==RaceState.Playing){State=RaceState.Paused;queuedFire=false;}}
        public void Resume() {if(State==RaceState.Paused)State=RaceState.Playing;}
        public void Exit() {var seed=Seed;Start(1,RaceMode.Campaign,seed);State=RaceState.Ready;Phase=RacePhase.Road;SpaceGame.Reset();ClearPools();}
        public void SetWorld(WorldKind world) {if(World==world)return;World=world;Event?.Invoke(GameEvent.World);}
        public void Tick(float dt,RaceInput input)
        {
            // A short button press can start and end between two simulation steps at 120 Hz.
            queuedFire |= input.Fire && State==RaceState.Playing;
            accumulator+=Mathf.Max(0,dt);
            while(accumulator+1e-6f>=FixedStep)
            {
                Step(FixedStep,queuedFire && !input.Fire ? new RaceInput(input.Steering,input.Accelerate,input.Brake,true) : input);
                queuedFire=false;
                accumulator-=FixedStep;
            }
        }
        public void Step(float dt,RaceInput input)
        {
            if(State!=RaceState.Playing){if(State==RaceState.Complete)AdvanceTimeBonus(dt);return;}dt=Mathf.Clamp(dt,0,.05f);VisualTime+=dt;
            if(Drag) {DragStep(dt,input);return;}
            if(InMiniGame) {MiniStep(dt,input);return;}
            RealElapsed+=dt;ReturnSpin=Mathf.Max(0,ReturnSpin-dt);SpaceRoadReturn=Mathf.Max(0,SpaceRoadReturn-dt);collisionCooldown=Mathf.Max(0,collisionCooldown-dt);wallCooldown=Mathf.Max(0,wallCooldown-dt);Recovery=Mathf.Max(0,Recovery-dt);Shield=Mathf.Max(0,Shield-dt);
            Spin=Mathf.Max(0,Spin-dt);CycloneHit=Mathf.Max(0,CycloneHit-dt);RoadBonus=Mathf.Max(0,RoadBonus-dt);
            if(CrashAge>0){CrashAge+=dt;if(CrashAge>=1.2f){State=RaceState.Over;Event?.Invoke(GameEvent.Over);}return;}
            if(Recovery>0)return;
            UpdateThrottle(dt,input);
            var assistance=IsDemo?1:SteeringHelp(SteeringAssist);
            var guiding=IsDemo&&EntryAhead;
            var steering=guiding?Mathf.Clamp(Entry.Centre-Lateral,-1,1):input.Steering;
            UpdateSteering(dt,steering,SpeedFraction);
            var profile=Split(Distance);var boundary=profile.Width(Distance)*.5f-1;
            var previousPatch=Schedule.PatchAt(Distance-8);
            GravelActive=World==WorldKind.Terra&&!profile.Active&&previousPatch.HasValue&&previousPatch.Value.Kind=="gravel"&&previousPatch.Value.Id<100;
            SnowActive=World==WorldKind.Terra&&!profile.Active&&previousPatch.HasValue&&previousPatch.Value.Kind=="snow"&&previousPatch.Value.Id<100;
            RoadSurface=TrackSchedule.SurfaceAt(Level,Distance,World);
            if(GravelActive)RoadSurface="gravel";if(SnowActive)RoadSurface="snow";
            RoadGrip=TrackSchedule.Grip(RoadSurface);
            var patchGrip=RoadGrip;
            var wind=TrackData.Get(Level).Wind;
            if(World==WorldKind.Neon)wind*=.7f;
            if(wind>0&&Phase==RacePhase.Road)Lateral+=Mathf.Sin(VisualTime*2.4f)*wind*dt;
            foreach(var zone in Schedule.Splits){var forced=TrackSchedule.Feature(Level,zone.Id);if(!forced.HasValue)continue;if(featureZone==0&&Distance>=zone.At&&Distance<=zone.At+zone.Length){featureZone=zone.Id;featureOrigin=World;SetWorld(forced.Value);}if(featureZone==zone.Id&&Distance>zone.At+zone.Length){featureZone=0;SetWorld(featureOrigin);}}
            const float sweepHalf=30;
            var curvature=TrackCache.Get(Level).Sweep(Distance,sweepHalf)+
                (TrackSchedule.Heading(Distance+sweepHalf,Level,Branch)-TrackSchedule.Heading(Distance-sweepHalf,Level,Branch))/(2*sweepHalf);
            var load=CornerPush(curvature,SpeedFraction,Level,patchGrip,World);
            CornerLoad=Mathf.Abs(load)/Mathf.Max(.01f,SteerLimit(SpeedFraction)*Mathf.Lerp(1,patchGrip,.75f));
            var limit=SteerLimit(SpeedFraction)*assistance;
            var cornerHelp=IsDemo?load:Mathf.Clamp(load*assistance,-limit,limit);
            var corner=load-cornerHelp;
            if(IsDemo&&!guiding&&Mathf.Abs(steering)<.05f&&Mathf.Abs(Lateral)>boundary*.8f)
                SteeringVelocity=Mathf.MoveTowards(SteeringVelocity,-Mathf.Sign(Lateral)*4,85*dt);
            if(guiding)corner=0;
            BendPush=corner;
            // A driver can still carry an uncorrected corner into the rail; returning to neutral after
            // steering out of it settles the old drift instead of indefinitely carrying it down the straight.
            if(Mathf.Abs(steering)>.15f&&(Mathf.Abs(corner)>.2f||steering*Drift<-.2f))cornerSteered=true;
            Drift=Mathf.Clamp(Drift+Mathf.Clamp(corner*DriftGain,-DriftGrowth,DriftGrowth)*dt,-14,14);
            if(steering*Drift<0)Drift=Mathf.MoveTowards(Drift,0,Mathf.Abs(steering)*DriftBleed*Mathf.Lerp(1,patchGrip,.75f)*dt);
            if(Mathf.Abs(steering)<=.15f&&Mathf.Abs(corner)<.2f&&cornerSteered)
            {
                Drift=Mathf.MoveTowards(Drift,0,DriftSettle*Mathf.Lerp(1,patchGrip,.75f)*dt);
                if(Drift==0)cornerSteered=false;
            }
            if(IsDemo||guiding)Drift=0;
            Cornering=Drift;
            // Loose surfaces dull steering, but not so far that lane changes become sluggish at speed.
            Lateral+= (SteeringVelocity*Mathf.Lerp(1,patchGrip,.75f)+Drift)*dt;
            var scrub=SpeedFraction*(.05f*Mathf.Abs(SteeringVelocity)/11+.2f*Mathf.Clamp01((CornerLoad-.6f)/.6f));
            CornerDrag=Mathf.MoveTowards(CornerDrag,scrub,(scrub>CornerDrag?.8f:.4f)*dt);
            if(GravelActive)Lateral+=Mathf.Sin(Elapsed*4)*2.8f*dt;
            if(SnowActive)
            {
                Lateral+=Mathf.Sin(Elapsed*5)*4*dt;
                if(previousPatch.HasValue&&roadPatches.Add(previousPatch.Value.Id)&&rng.Next()<.6f)Spin=1.1f;
            }
            UpdateDriftBoost(dt,steering,corner,boundary);
            if(Spin>0)Lateral+=Mathf.Sign(Lateral==0?1:Lateral)*(Mathf.Abs(Lateral)>boundary?4:1.5f)*dt;
            var travel=RoadTravelSpeed()*dt;
            CheckRail(Distance+travel);
            var previous=Distance;
            AdvanceRoad(travel);
            var currentPatch=Schedule.PatchAt(Distance-8);
            GravelActive=World==WorldKind.Terra&&!Split(Distance).Active&&currentPatch.HasValue&&currentPatch.Value.Kind=="gravel"&&currentPatch.Value.Id<100;
            SnowActive=World==WorldKind.Terra&&!Split(Distance).Active&&currentPatch.HasValue&&currentPatch.Value.Kind=="snow"&&currentPatch.Value.Id<100;
            CheckRoadHazards(previous);
            CheckObstacles(previous);
            if(junctionIndex<Schedule.Junctions.Count&&Distance>=Schedule.Junctions[junctionIndex].At){var j=Schedule.Junctions[junctionIndex++];if(Mathf.Sign(Lateral)==j.Side&&Mathf.Abs(Lateral)>=TrackSchedule.Width(j.At,Level)*.5f-.8f)SetWorld(j.Branch);else SetWorld(j.Main);}
            Afterburner=!input.Brake && (input.Accelerate || TurboPower>0);
            if(Entry!=null&&previous<Entry.Start&&Distance>=Entry.Start)
            {
                if(Entry.Space)SpaceAttempted=true;
                if(Phase==RacePhase.Road&&World==Entry.World&&Entry.Contains(Lateral))
                {
                    EntryDistance=Distance-Entry.Start;
                    EntryOffset=Mathf.Clamp(Lateral-Entry.Centre,-1.35f,1.35f);
                    EntrySpeed=RoadTravelSpeed();
                    Phase=RacePhase.EntryLane;PhaseTime=MiniTime=0;
                    Spin=CycloneHit=0;
                    Cornering=Drift=BendPush=0;
                    cornerSteered=false;
                    ClearPools();
                    Event?.Invoke(GameEvent.BonusEntry);
                    return;
                }
                if(Entry.Space){SpaceMissed=true;Event?.Invoke(GameEvent.SpaceMiss);}
            }
            for(var i=0;i<Pickups.Length;i++)
            {
                var p=Pickups[i];
                if(!p.Active || Distance<p.At-PickupWindow) continue;
                if(Distance-travel<=p.At+PickupWindow && Mathf.Abs(Lateral-p.Lane)<1.8f)
                {
                    Collect(i);
                    if(InMiniGame)return;
                }
                else if(Distance>p.At+PickupWindow)
                {
                    if(p.Kind=="fire" || p.Kind=="ammo") { FireEncountered++; UpdateFire(); }
                    Pickups[i].Active=false;
                }
            }
            fireCooldown=Mathf.Max(0,fireCooldown-dt);
            if(CombatEnabled&&input.Fire&&fireCooldown<=.00001f){Fire();fireCooldown=.2f;}
            for(var i=0;i<3;i++)if(boosts[i]>0){boosts[i]-=dt;if(boosts[i]<=0){boosts[i]=0;FireBoosts--;UpdateFire();}}
            Combat(dt,travel);
            if(Distance>=TrackSchedule.Length(Level)||Elapsed>=TrackSchedule.Duration(Level))CompleteLevel(RealElapsed>0?RealElapsed:Elapsed);
        }
        public static readonly float[] DriftTierCharge={.34f,.62f,.9f};
        public static readonly float[] DriftTierPower={.12f,.2f,.3f};
        public static readonly float[] DriftTierDuration={1.2f,1.8f,2.4f};
        private void UpdateDriftBoost(float dt,float steering,float corner,float boundary)
        {
            if(InMiniGame||IsDemo||Drag){DriftCharge=0;SetDriftTier(0);DriftBoost=0;DriftBoostTime=0;return;}
            if(DriftBoostTime>0)
            {
                DriftBoostTime=Mathf.Max(0,DriftBoostTime-dt);
                var span=Mathf.Max(.01f,DriftTierDuration[Mathf.Clamp(DriftTier,1,3)-1]);
                DriftBoost=Mathf.Lerp(0,DriftTierPower[Mathf.Clamp(DriftTier,1,3)-1],Mathf.Clamp01(DriftBoostTime/span));
                if(DriftBoostTime<=0){DriftBoost=0;SetDriftTier(0);}
            }
            var sustained=Mathf.Abs(Drift)>2.6f&&Mathf.Abs(steering)>.2f&&Mathf.Sign(steering)==Mathf.Sign(Drift)&&Mathf.Abs(corner)>.12f&&Mathf.Abs(Lateral)<boundary*.92f&&!GravelActive&&!SnowActive;
            if(sustained)DriftCharge=Mathf.MoveTowards(DriftCharge,1,dt*.35f);
            else DriftCharge=Mathf.MoveTowards(DriftCharge,0,dt*.22f);
            if(Mathf.Abs(Drift)>12||Mathf.Abs(Lateral)>=boundary*.98f){DriftCharge=0;DriftBoost=0;DriftBoostTime=0;Drive=Mathf.Max(1,Drive*.95f);SetDriftTier(0);return;}
            if(DriftBoostTime<=0&&DriftCharge>.1f&&Mathf.Abs(steering)<.1f&&Mathf.Abs(corner)<.1f&&Mathf.Abs(Drift)<1.6f)
            {
                var tier=DriftCharge>=DriftTierCharge[2]?3:DriftCharge>=DriftTierCharge[1]?2:DriftCharge>=DriftTierCharge[0]?1:0;
                if(tier>0){SetDriftTier(tier);DriftBoostTime=DriftTierDuration[tier-1];DriftBoost=DriftTierPower[tier-1];DriftCharge=0;return;}
            }
            if(DriftBoostTime<=0)SetDriftTier(DriftCharge>=DriftTierCharge[2]?3:DriftCharge>=DriftTierCharge[1]?2:DriftCharge>=DriftTierCharge[0]?1:0);
        }
        private void SetDriftTier(int tier)
        {
            tier=Mathf.Clamp(tier,0,3);
            if(tier==DriftTier)return;
            DriftTier=tier;
            if(tier>0)Event?.Invoke(GameEvent.DriftTier);
        }
        private void CheckRoadHazards(float previous)
        {
            var at=Distance-8;var old=previous-8;
            UpcomingCyclone=null;
            if(World==WorldKind.Terra&&!Split(at).Active&&Phase==RacePhase.Road&&Recovery<=0)
            {
                foreach(var cyclone in Schedule.Cyclones)
                {
                    if(cyclone.At>at&&cyclone.At-at<85&&UpcomingCyclone==null)UpcomingCyclone=cyclone;
                    if(cyclones.Contains(cyclone.Id)||old>cyclone.At+3||at<cyclone.At-3||Mathf.Abs(Lateral-cyclone.X(cyclone.At))>2.4f)continue;
                    cyclones.Add(cyclone.Id);
                    if(IsDemo)continue;
                    Spin=CycloneHit=1.1f;Turbo=TurboPower=0;turboEnding=false;Speed*=.8f;Event?.Invoke(GameEvent.Cyclone);
                }
            }
            for(var i=0;i<2;i++)
            {
                var zone=TrackSchedule.BonusPosition(i,Level);
                if(roadBonuses.Contains(i)||Mathf.Abs(at-zone)>20||Mathf.Sign(Lateral)!=TrackSchedule.BonusSide[i]||
                    Mathf.Abs(Lateral)<TrackSchedule.Width(at,Level)*.5f-2)continue;
                roadBonuses.Add(i);RoadBonus=1.5f;RoadBonusCount++;AddPickup(150);Event?.Invoke(GameEvent.RoadBonus);
            }
        }
        public SplitProfile Split(float distance) {var active=false;foreach(var z in Schedule.Splits)if(distance>=z.At-110&&distance<=z.At+z.Length+110){active=true;if(lastSplit!=z.Id){lastSplit=z.Id;branchChosen=false;}if(!branchChosen&&distance<z.At){Branch=Lateral<0?-1:1;branchChosen=true;}if(TrackSchedule.Feature(Level,z.Id).HasValue)Branch=1;}if(!active)branchChosen=false;return TrackSchedule.Profile(distance,Level,Branch,World);}
        public void ApplyDamage(int amount) =>ApplyDamage(amount,TrackSchedule.Impact(amount));
        // A road hit costs DamageScale times its strength in damage, but only its strength in lost gears.
        private void Hit(int strength) =>ApplyDamage(strength*DamageScale,TrackSchedule.Impact(strength));
        private void ApplyDamage(int amount,int gears) {if(amount<=0||IsDemo)return;if(Shield>0)return;Damage=Mathf.Clamp(Damage+amount,0,100);SpeedGear=Mathf.Max(0,SpeedGear-gears);Drive=Mathf.Min(Drive,SpeedMultiplier);if(SpeedGear==0)Speed=Mathf.Min(Speed,13);Event?.Invoke(GameEvent.Collision);if(Damage>=100&&CrashAge==0){CrashAge=.001f;Event?.Invoke(GameEvent.Crash);}}
        public void Repair(int amount) {Damage=Mathf.Clamp(Damage-Mathf.Max(0,amount),0,100);}
        private void CheckObstacles(float previous)
        {
            if(IsDemo||collisionCooldown>0)return;
            foreach(var o in Schedule.Obstacles)
            {
                if(HitObstacles.Contains(o.Id)||previous>o.At+1.5f||Distance<o.At-1.5f)continue;
                var x=o.Side*(TrackSchedule.Width(o.At,Level)*.5f+(o.Kind==0?.4f:1));
                if(Mathf.Abs(Lateral-x)>(o.Kind==0?1.4f:1.2f))continue;
                HitObstacles.Add(o.Id);collisionCooldown=1.1f;Lateral-=o.Side*.8f;Speed*=.8f;
                if(Shield>0)continue;
                var damage=o.Kind==0?12:o.Kind==1?18:16;
                Hit(damage);Event?.Invoke(GameEvent.Obstacle);return;
            }
        }
        public void AddPickup(int points,int fire=0) {Score+=Mathf.Max(0,points);scoreProgress+=Mathf.Max(0,points);if(fire>0)AddFire(fire);}
        public void AddFire(int tiers=1) {for(var t=0;t<tiers;t++){var found=false;for(var i=0;i<3;i++)if(boosts[i]<=0){boosts[i]=10;FireBoosts++;found=true;break;}if(!found)boosts[0]=10;}UpdateFire();}
        private void UpdateFire()
        {
            var qualifies=FireCollected>=3 && FireCollected>=.8f*FireEncountered;
            if(FireLocked && !qualifies)
            {
                FireLocked=false;
                if(FireBoosts<2) AddFire(2-FireBoosts);
            }
            if(qualifies && FireBoosts>=3) FireLocked=true;
            FireMultiplier=FireLocked ? 8 : 1<<FireBoosts;
        }
        private void Collect(int i)
        {
            var p=Pickups[i];Pickups[i].Active=false;
            LastPickup=p.Kind;
            if(p.Kind=="speed"){SpeedGear=Mathf.Min(5,SpeedGear+1);AddPickup(50);}
            else if(p.Kind=="fire"){FireEncountered++;FireCollected++;AddFire();AddPickup(50);}
            else if(p.Kind=="health"){Repair(HealthRepair);AddPickup(50);}
            else if(p.Kind=="shield"){Shield=5;AddPickup(50);}
            else if(p.Kind=="turbo"){Turbo=TurboDuration;AddPickup(50);}
            else if(p.Kind=="ammo"){FireEncountered++;FireCollected++;AddFire();AddPickup(50);}
            Event?.Invoke(GameEvent.Pickup);
        }
        private void WallHit(float boundary)
        {
            var side=Mathf.Sign(Lateral);
            if(Drift*side>0){Drift=0;cornerSteered=false;}
            if(IsDemo){Lateral=side*(boundary-.8f);SteeringVelocity=0;return;}
            if(wallCooldown>0){Lateral=side*boundary;return;}
            wallCooldown=.7f;Lateral=side*(boundary-.45f);
            SteeringVelocity=-side*Mathf.Max(2,Mathf.Abs(SteeringVelocity)*.45f);
            Speed*=.72f;CornerLoad=CornerDrag=0;
            Hit(8);
        }

        private void CheckRail(float at)
        {
            const float carHalfWidth=.85f;
            var profile=TrackSchedule.Profile(at,Level,Branch,World);
            var width=profile.Width(at);
            if(profile.Divided&&Mathf.Abs(Lateral)>width*.5f)
            {
                // Drifting across an open fork puts the car on the neighbouring carriageway, not behind a divider.
                var other=TrackSchedule.Profile(at,Level,-Branch,World);
                var across=Lateral+profile.Offset-other.Offset;
                if(Mathf.Abs(across)<other.Width(at)*.5f&&Mathf.Abs(other.Height-profile.Height)<.2f)
                {Branch=-Branch;Lateral=across;profile=other;width=other.Width(at);}
            }
            var side=Lateral<0?-1:1;
            var rail=TrackSchedule.RailOffset(at,Schedule,Level,Branch,World,profile,side);
            if(rail<0)return;
            var wall=TrackSchedule.TunnelAt(at,Level,World,Schedule)?width*TrackSchedule.TunnelHalfWidthRatio:width*.5f+rail;
            if(Mathf.Abs(Lateral)+carHalfWidth>=wall)WallHit(wall-carHalfWidth);
        }
        private void Fire()
        {
            var offsets=Fans[FireMultiplier==8?3:FireMultiplier==4?2:FireMultiplier==2?1:0];
            const float muzzleZ=5.7f, velocity=72*.5525f, clearance=.97f;
            var at=Distance+8-muzzleZ;
            var height=TrackSchedule.Profile(at,Level,Branch,World).Height;
            var grade=TrackSchedule.Grade(Level,at,Branch,World);
            var slot=0;
            foreach(var o in offsets)
            {
                while(slot<Shots.Length && Shots[slot].Active) slot++;
                if(slot==Shots.Length) break;
                Shots[slot++]=new Projectile{Active=true,X=Lateral+o,Z=muzzleZ,Vx=1.8f*o*.5525f,Vz=velocity,Vy=velocity*grade,Branch=Branch,Height=height+clearance,RoadClearance=clearance};
            }
            Event?.Invoke(GameEvent.Shoot);
        }
        // Only road-bound targets follow the horizontal bends.
        private Vector2 RoadTarget(float at,float lane,float reference,int side)
        {
            var frame=TrackCache.Get(Level).Frame(at,reference);
            var target=TrackSchedule.Profile(at,Level,side,World);
            var origin=TrackSchedule.Profile(reference,Level,Branch,World);
            var position=TrackSampler.RoadPoint(frame,target.Offset+lane,origin.Offset,0);
            return new Vector2(position.x,16-position.z);
        }

        private void Combat(float dt,float travel)
        {
            var playerHeight=TrackSchedule.Profile(Distance,Level,Branch,World).Height;
            var tuning=new TrafficTuning(Level);
            var pressure=TrackSchedule.Pressure(Level,Elapsed);
            var pace=travel/dt;
            enemyTimer-=dt;attackTimer-=dt*(1+pressure);
            var active=0;
            foreach(var car in Enemies)if(car.Active)active++;
            if(enemyTimer<=0&&active<tuning.MaxCars)
            {
                // Waves pack cars closer together; the stretches between them let the player recover.
                enemyTimer=tuning.SpawnInterval*Mathf.Lerp(1.15f,.55f,pressure)*(.65f+rng.Next()*.7f);
                SpawnEnemy(tuning,pace);
            }
            for(var i=0;i<Enemies.Length;i++)
            {
                ref var e=ref Enemies[i];
                if(!e.Active)continue;
                e.PreviousZ=e.Z;
                if(e.Move!=TrafficMove.Drive)Attack(ref e,tuning,dt,pace);
                e.Z+=travel-(e.Speed+(e.FromBehind&&e.Move==TrafficMove.Drive?10:0))*.5525f*dt;
                e.PreviousPosition=RoadTarget(Distance-travel+8-e.PreviousZ,e.X,Distance-travel,e.Branch);
                var at=Distance+8-e.Z;
                var profile=TrackSchedule.Profile(at,Level,e.Branch,World);
                var edge=profile.Width(at)*.5f-1.6f;
                e.Timer-=dt;
                var drift=tuning.LaneSpeed;
                if(e.Move!=TrafficMove.Drive)drift=e.Move==TrafficMove.Strike?tuning.Swerve:5;
                else if(e.Style==TrafficStyle.Weaver)
                {
                    e.Clock+=dt;drift=6;
                    e.Target=e.Base+Mathf.Sin(e.Clock*WeaveRate)*tuning.Weave*e.Side;
                }
                else if(e.Timer<=0)
                {
                    e.Target=e.X+(rng.Next()-.5f)*profile.Width(at)*.6f;
                    e.Timer=tuning.LaneChange*(.7f+rng.Next()*.9f);
                }
                e.Target=Mathf.Clamp(e.Target,-edge,edge);
                var direction=Mathf.Clamp((e.Target-e.X)/2,-1,1);
                e.Steering=Mathf.MoveTowards(e.Steering,direction,(e.Move==TrafficMove.Strike?12:5)*dt);
                e.X=Mathf.MoveTowards(e.X,e.Target,drift*Mathf.Abs(e.Steering)*dt);
                e.X=Mathf.Clamp(e.X,-edge,edge);
                e.Position=RoadTarget(at,e.X,Distance,e.Branch);
                e.Height=profile.Height;
                if(!IsDemo&&e.Branch==Branch&&Mathf.Abs(e.Height-playerHeight)<1.5f&&collisionCooldown<=0&&
                    Mathf.Abs(e.X-Lateral)<1.8f&&Mathf.Min(e.PreviousZ,e.Z)<=11.5f&&Mathf.Max(e.PreviousZ,e.Z)>=4.5f)
                {
                    e.Target=e.X<Lateral?-4.8f:4.8f;e.Timer=1.5f;e.Z+=e.FromBehind||e.Z>8?.8f:-2;
                    collisionCooldown=1.1f;
                    if(e.Move!=TrafficMove.Drive)e.Move=TrafficMove.Leave;
                    if(Shield<=0)Hit(1+Mathf.FloorToInt(rng.Next()*10));
                }
                // The exhaust flame cannot burn off a rival that is attacking.
                if(CombatEnabled && Afterburner && (e.Move==TrafficMove.Drive||e.Move==TrafficMove.Leave) && e.Branch==Branch && Mathf.Abs(e.Height-playerHeight)<1.5f &&
                    e.Position.y>9.8f && e.Position.y<9.8f+FlameLength && Mathf.Abs(e.Position.x-Lateral)<.9f+FlameWidth*.5f)
                {
                    e.Active=false;
                    AddPickup(10);
                    Event?.Invoke(GameEvent.Enemy);
                    continue;
                }
                e.FireTimer-=dt;
                e.Flash=Mathf.Max(0,e.Flash-dt);
                // A tailgater cannot be seen or shot from the driver's seat, so it holds its fire.
                if(CombatEnabled && (e.Style!=TrafficStyle.Tailgater||e.Move==TrafficMove.Drive) && e.FireTimer<=0 && e.Branch==Branch &&
                    (e.Z<3&&e.Z>-80 || e.Z>11&&e.Z<22))
                {
                    EnemyFire(e);
                    e.FireTimer=tuning.FireInterval+rng.Next()*.8f;
                }
                if(e.Z>35||e.Z<-100)e.Active=false;
            }
            for(var i=0;i<EnemyShots.Length;i++)
            {
                ref var enemyShot=ref EnemyShots[i];
                if(!enemyShot.Active)continue;
                enemyShot.Age+=dt;
                var previousAt=Distance-travel+8-enemyShot.Z+enemyShot.StationOffset;
                enemyShot.PreviousPosition=RoadTarget(previousAt,enemyShot.X,Distance-travel,enemyShot.Branch);
                if(enemyShot.Kind==2)
                {
                    enemyShot.Z+=travel;
                    var at=Distance+8-enemyShot.Z;
                    enemyShot.Position=RoadTarget(at,enemyShot.X,Distance,enemyShot.Branch);
                    var settle=Mathf.Clamp01(enemyShot.Age/.5f);
                    var bounce=Mathf.Sin(settle*Mathf.PI*2)*(1-settle)*.25f;
                    var clearance=Mathf.Lerp(.9f,.08f,settle)+bounce;
                    enemyShot.Height=TrackSchedule.Profile(at,Level,enemyShot.Branch,World).Height+clearance;
                    continue;
                }
                if(enemyShot.Kind==1)
                    enemyShot.Vx=Mathf.MoveTowards(enemyShot.Vx,Mathf.Clamp((Lateral-enemyShot.X)*3.5f,-5,5),dt*2.35f);
                enemyShot.Z+=enemyShot.Vz*dt;
                enemyShot.X+=enemyShot.Vx*dt;
                FollowShotGrade(ref enemyShot,travel,-enemyShot.Vz);
                var atAfter=Distance+8-enemyShot.Z+enemyShot.StationOffset;
                enemyShot.Position=RoadTarget(atAfter,enemyShot.X,Distance,enemyShot.Branch);
            }
            for(var i=0;i<Shots.Length;i++)
            {
                ref var s=ref Shots[i];
                if(!s.Active) continue;
                s.PreviousPosition=new Vector2(s.X,s.Z);
                s.Z-=s.Vz*dt; s.X+=s.Vx*dt;
                FollowShotGrade(ref s,travel,s.Vz);
                s.Age+=dt;
                s.Position=new Vector2(s.X,s.Z);
                if(s.Z<-95||s.Age>3)s.Active=false;
                for(var j=0;s.Active && j<EnemyShots.Length;j++)
                {
                    ref var hazard=ref EnemyShots[j];
                    if(hazard.Active && hazard.Branch==s.Branch && Mathf.Abs(hazard.Height-s.Height)<1.5f &&
                        Crossed(s.PreviousPosition-hazard.PreviousPosition,s.Position-hazard.Position,hazard.Kind==2?.9f:.65f,.9f))
                        s.Active=hazard.Active=false;
                }

                for(var j=0;s.Active && j<Enemies.Length;j++)
                {
                    ref var rival=ref Enemies[j];
                    if(!rival.Active || rival.Branch!=s.Branch || Mathf.Abs(rival.Height+.9f-s.Height)>=1.5f ||
                        !Crossed(s.PreviousPosition-rival.PreviousPosition,s.Position-rival.Position,1.3f,2.2f)) continue;
                    rival.Flash=.18f; s.Active=false;
                    // Shoot an attacker while it lines up or signals; once committed it has to be avoided.
                    if(rival.Move==TrafficMove.Strike&&new TrafficTuning(Level).Committed)continue;
                    rival.Health--;
                    if(rival.Health>0) continue;
                    rival.Active=false; AddPickup(10); killCount++; Event?.Invoke(GameEvent.Enemy);
                    if(rival.Variant>=2 || !(killCount==1 || killCount%3==0 && rng.Next()<.7f)) continue;
                    for(var k=0;k<Pickups.Length;k++)
                    {
                        if(Pickups[k].Active) continue;
                        Pickups[k]=new Pickup{Active=true,Kind="ammo",Missile=rival.Variant==1,At=Distance+Mathf.Max(15,8-rival.Z),Lane=rival.X};
                        Event?.Invoke(GameEvent.AmmoDrop);
                        break;
                    }
                }
            }
            for(var i=0;i<EnemyShots.Length;i++)
            {
                ref var s=ref EnemyShots[i];
                if(!s.Active)continue;
                var player=new Vector2(Lateral,8);
                if(s.Branch==Branch && Mathf.Abs(s.Height-(playerHeight+.9f))<1.5f && collisionCooldown<=0 &&
                    Crossed(s.PreviousPosition-player,s.Position-player,1.2f,1.2f))
                {
                    Hit(s.Kind==0?2:s.Kind==1?4:8);
                    collisionCooldown=1.1f;s.Active=false;
                }
                if(s.Age>12||s.Z>35||s.Z<-100)s.Active=false;
            }
        }
        private void FollowShotGrade(ref Projectile shot,float travel,float forwardSpeed)
        {
            var at=Distance+8-shot.Z+shot.StationOffset;
            var before=Distance-travel+8-shot.PreviousPosition.y+shot.StationOffset;
            var clearance=shot.RoadClearance??(shot.Height-TrackSchedule.Profile(before,Level,shot.Branch,World).Height);
            shot.Height=TrackSchedule.Profile(at,Level,shot.Branch,World).Height+clearance;
            shot.Vy=forwardSpeed*TrackSchedule.Grade(Level,at,shot.Branch,World);
        }

        private static bool Crossed(Vector2 before,Vector2 after,float width,float depth)
        {
            var enter=0f;var exit=1f;
            for(var axis=0;axis<2;axis++)
            {
                var radius=axis==0?width:depth;
                var delta=after[axis]-before[axis];
                if(Mathf.Abs(delta)<.00001f)
                {
                    if(Mathf.Abs(before[axis])>radius)return false;
                    continue;
                }
                var a=(-radius-before[axis])/delta;var b=(radius-before[axis])/delta;
                enter=Mathf.Max(enter,Mathf.Min(a,b));exit=Mathf.Min(exit,Mathf.Max(a,b));
                if(enter>exit)return false;
            }
            return true;
        }
        /// <summary>The kind of rival now signalling or making its move, if any.</summary>
        public TrafficStyle? Threat
        {
            get
            {
                foreach(var car in Enemies)if(car.Active&&(car.Move==TrafficMove.Signal||car.Move==TrafficMove.Strike))return car.Style;
                return null;
            }
        }
        private const float WeaveRate=2.4f,BlockGap=-20,BrakeGap=-16,RamGap=1,TailGap=15,RamOffset=4.2f,BlockOffset=4.5f,PincerSqueeze=1.4f;
        /// <summary>Attacks come one at a time, and wait for room to escape: a wide, gentle stretch with no fork, bonus lane or recent hit.</summary>
        private bool CanAttack=>attackTimer<=0&&Threat==null&&collisionCooldown<=0&&Spin<=0&&CornerLoad<.8f&&
            !TrackSchedule.Profile(Distance+40,Level,Branch,World).Active&&RoadWidthAt>=12&&
            !(Entry!=null&&Distance<Entry.Start+20&&Entry.Start-Distance<220);

        // Attacking rivals match the player's speed, take position, signal, and only then commit. Their speed is
        // fixed once they commit, so braking, accelerating or steering away all work as an escape.
        private void Attack(ref Enemy e,TrafficTuning tuning,float dt,float pace)
        {
            e.Clock+=dt;
            var rammer=e.Style==TrafficStyle.Rammer;var brakes=e.Style==TrafficStyle.BrakeChecker;
            var tail=e.Style==TrafficStyle.Tailgater;var pincer=e.Style==TrafficStyle.Pincer;
            var gap=rammer?RamGap:brakes?BrakeGap:tail?TailGap:BlockGap;
            if(e.Move!=TrafficMove.Leave&&e.Branch!=Branch)e.Move=TrafficMove.Leave;
            if(e.Move==TrafficMove.Pace||e.Move==TrafficMove.Signal)
            {
                var closing=Mathf.Clamp((gap-e.Z)*1.8f,-32,75);
                e.Speed=Mathf.MoveTowards(e.Speed,Mathf.Max(5,pace-closing)/.5525f,320*dt);
            }
            switch(e.Move)
            {
                case TrafficMove.Pace:
                    var offset=rammer?RamOffset:BlockOffset;
                    if(brakes||tail)e.Target=Lateral;
                    else
                    {
                        // Hold the side with room for a whole car beside the player. A pincer keeps to its own side.
                        if(!pincer&&Mathf.Abs(Lateral+e.Side*offset)>RoadWidthAt*.5f-1.6f)e.Side=-e.Side;
                        e.Target=Lateral+e.Side*offset;
                    }
                    var partner=pincer?Partner(e.Side):-1;
                    // With its partner gone, the survivor attacks alone.
                    if(pincer&&partner<0){e.Style=TrafficStyle.Blocker;break;}
                    var ready=Mathf.Abs(e.Z-gap)<4&&(brakes||(tail?Mathf.Abs(e.X-Lateral)<1.2f:Mathf.Abs(e.X-Lateral)>2.6f));
                    // The right-hand car of a pincer gives the signal for both.
                    if(pincer)ready&=e.Side>0&&Mathf.Abs(Enemies[partner].Z-gap)<4&&Mathf.Abs(Enemies[partner].X-Lateral)>2.6f;
                    if(ready&&e.Clock>.8f&&CanAttack)
                    {
                        e.Move=TrafficMove.Signal;e.Clock=0;e.Base=Lateral;
                        if(pincer){Enemies[partner].Move=TrafficMove.Signal;Enemies[partner].Clock=0;Enemies[partner].Base=Lateral;}
                        attackTimer=tuning.AttackGap;
                        Event?.Invoke(GameEvent.TrafficWarning);
                    }
                    else if(e.Clock>14)e.Move=TrafficMove.Leave;
                    break;
                case TrafficMove.Signal:
                    e.Target=e.X;
                    if(e.Clock<tuning.Signal)break;
                    e.Move=TrafficMove.Strike;e.Clock=0;
                    e.Target=brakes||tail?e.X:pincer?e.Base+e.Side*PincerSqueeze:Mathf.Lerp(e.Base,Lateral,tuning.Tracking);
                    // A tailgater lunges forwards; the others drop back onto the player.
                    e.Speed=Mathf.Max(4,pace-(rammer?8:brakes?tuning.Closing*1.3f:tail?-tuning.Closing:tuning.Closing))/.5525f;
                    break;
                case TrafficMove.Strike:
                    if(tail?e.Clock>1.6f||e.Z<-6:e.Clock>(rammer?1.1f:2.4f)||e.Z>13)e.Move=TrafficMove.Leave;
                    break;
                default:
                    // Drops back out of the way instead of sitting beside the player; a tailgater that got past drives off.
                    e.Speed=Mathf.MoveTowards(e.Speed,(tail&&e.Z<4.5f?pace+30:Mathf.Max(0,pace-45))/.5525f,200*dt);
                    break;
            }
        }

        private int Partner(int side)=>Array.FindIndex(Enemies,car=>car.Active&&car.Style==TrafficStyle.Pincer&&car.Move==TrafficMove.Pace&&car.Side==-side);

        private void SpawnEnemy(TrafficTuning tuning,float pace)
        {
            var slot=Array.FindIndex(Enemies,car=>!car.Active);
            if(slot<0)return;
            if(bagIndex>=bag.Length)
            {
                for(var b=0;b<bag.Length;b++)bag[b]=b;
                for(var b=bag.Length-1;b>0;b--){var n=rng.Range(0,b+1);var v=bag[b];bag[b]=bag[n];bag[n]=v;}
                bagIndex=0;
            }
            var lane=rng.Range(0,4);if(lane==lastLane)lane=(lane+1)%4;lastLane=lane;
            var style=tuning.Pick(rng.Next());
            var attackers=0;foreach(var car in Enemies)if(car.Active&&car.Move!=TrafficMove.Drive)attackers++;
            var second=style==TrafficStyle.Pincer?Array.FindIndex(Enemies,slot+1,car=>!car.Active):-1;
            if(style==TrafficStyle.Pincer&&(second<0||attackers+2>tuning.Attackers))style=TrafficStyle.Blocker;
            if(style>=TrafficStyle.Blocker&&(spawnCount<2||attackers>=tuning.Attackers))style=TrafficStyle.Weaver;
            var attacker=style>=TrafficStyle.Blocker;
            // Ordinary traffic can only catch a slow car from behind; at speed it would vanish at once.
            var behind=style==TrafficStyle.Rammer||style==TrafficStyle.Tailgater||!attacker&&spawnCount>=2&&pace<16&&rng.Next()<.35f;
            var variant=bag[bagIndex++];
            var e=new Enemy
            {
                Active=true,Variant=variant,Style=style,Move=attacker?TrafficMove.Pace:TrafficMove.Drive,
                X=(lane-1.5f)*3.2f+(rng.Next()-.5f)*1.3f,Z=behind?28:-67-rng.Next()*8,Side=rng.Next()<.5f?-1:1,
                Speed=attacker?pace/.5525f:tuning.CruiseSpeed+rng.Next()*12,Health=variant+1+(attacker?tuning.Armour:0),
                FireTimer=tuning.FireInterval+rng.Next()*.8f,
                FromBehind=behind,Branch=Branch,Height=Split(Distance).Height,Timer=1.5f+rng.Next()*2
            };
            if(style==TrafficStyle.Rammer)e.X=Lateral+e.Side*RamOffset;
            if(style==TrafficStyle.Tailgater)e.X=Lateral;
            if(style==TrafficStyle.Pincer){e.Side=1;e.X=Lateral+BlockOffset;}
            e.Target=e.Base=e.X;
            Enemies[slot]=e;spawnCount++;lastSpawn=VisualTime;
            if(style!=TrafficStyle.Pincer)return;
            e.Side=-1;e.X=e.Target=e.Base=Lateral-BlockOffset;
            Enemies[second]=e;
        }
        private void EnemyFire(Enemy e)
        {
            var slot=Array.FindIndex(EnemyShots,s=>!s.Active);
            if(slot<0)return;
            var mine=e.Variant==2;
            var speed=e.Variant==1?12*.5525f:34*.5525f;
            var direction=Mathf.Sign(8-e.Position.y);
            var aim=(Lateral-e.Position.x)*speed/Mathf.Max(1,Mathf.Abs(8-e.Position.y));
            var z=mine?e.Z+1.8f:e.Position.y+direction*1.8f;
            var stationOffset=mine?0:e.Position.y-e.Z;
            var at=Distance+8-z+stationOffset;
            var clearance=mine?0:.8f;
            EnemyShots[slot]=new Projectile {
                Active=true,Kind=e.Variant,Branch=e.Branch,Height=TrackSchedule.Profile(at,Level,e.Branch,World).Height+clearance,RoadClearance=clearance,
                X=mine?e.X:e.Position.x,Z=z,StationOffset=stationOffset,
                Vx=e.Variant==0?Mathf.Clamp(aim,-9,9):0,Vz=mine?0:direction*speed
            };
            LastEnemyWeapon=e.Variant;Event?.Invoke(GameEvent.EnemyShoot);
        }
        public readonly TunnelBreaker Breaker=new TunnelBreaker();
        public readonly SpaceBattle SpaceGame;
        public readonly MazeRun Maze=new MazeRun();
        public RaceSimulation(){SpaceGame=new SpaceBattle(()=>rng.Next());}
        public bool BreakerReturning {get;private set;}
        public BreakerEnd BreakerResult {get;private set;}
        public bool BreakerWon {get;private set;}
        public string BreakerReward {get;private set;}=string.Empty;
        public float ReturnSpin {get;private set;}
        public float SpaceRoadReturn {get;private set;}
        public bool SpaceAttempted {get;private set;}
        public bool SpaceMissed {get;private set;}
        public bool SpaceFailed {get;private set;}
        public bool InMiniGame=>Phase!=RacePhase.Road;
        public float BreakerTravelProgress=>Mathf.Clamp01(PhaseTime/(BreakerReturning?TunnelBreaker.TravelDuration:TunnelBreaker.EntryDuration));
        private int miniScore;
        private void AdvanceRoad(float travel)
        {
            Distance+=travel;Elapsed=Mathf.Min(TrackSchedule.Duration(Level),Elapsed+travel/TrackSchedule.Pace);
            DistancePoints+=Mathf.FloorToInt(travel*3);scoreProgress+=travel*3;Score=Mathf.FloorToInt(scoreProgress);
        }
        private void UpdateThrottle(float dt,RaceInput input)
        {
            if(input.Brake) {if(gearTime>0)gearTime-=dt;else {gearTime=.65f;if(SpeedGear>0)SpeedGear--;}} else if(input.Accelerate||AccelerationAssist==Assist.High) {gearTime+=dt;if(gearTime>=ShiftDelay&&Drive>=SpeedMultiplier-.05f&&SpeedGear<TrackSchedule.Gears.Length-1){gearTime=0;SpeedGear++;}} else gearTime=0;
            var top=TrackSchedule.Gears[TrackSchedule.Gears.Length-1];
            var pull=Mathf.Lerp(1.3f,.38f,Mathf.InverseLerp(1,top,Drive))*Mathf.Lerp(.7f,1,TrackSchedule.Grip(TrackSchedule.SurfaceAt(Level,Distance,World)));
            Drive=Drive<SpeedMultiplier?Mathf.MoveTowards(Drive,SpeedMultiplier,pull*dt):Mathf.MoveTowards(Drive,SpeedMultiplier,(input.Brake?3.2f:2)*dt);
            var coast=AccelerationAssist==Assist.Off?0:AccelerationAssist==Assist.Medium?25:AccelerationAssist==Assist.High?43:13;
            var target=input.Brake?13:input.Accelerate?43:coast;var rate=target>Speed?16f:26f;
            var traction=TrackSchedule.Grip(TrackSchedule.SurfaceAt(Level,Distance,World));
            Speed=Mathf.MoveTowards(Speed,target,rate*Mathf.Lerp(.65f,1,traction)*dt);
            if(Turbo>0)
            {
                var climb=TrackSchedule.Grade(Level,Distance,Branch,World);
                if(OnEntryLane)
                {
                    var forward=Entry.Sample(EntryDistance).F;
                    climb=forward.y/Mathf.Max(.01f,new Vector2(forward.x,forward.z).magnitude);
                }
                Turbo=Mathf.Max(0,Turbo-dt*(1+4*Mathf.Max(0,climb)));
                TurboPower=Mathf.MoveTowards(TurboPower,1,dt/.35f);
                if(Turbo==0)turboEnding=true;
            }
            else if(turboEnding){TurboPower=Mathf.MoveTowards(TurboPower,0,dt/.4f);if(TurboPower==0)turboEnding=false;}
        }
        // Full lateral steering at low speed, calmer and heavier to turn in at top gear.
        public static float SteerLimit(float speedFraction)=>11*Mathf.Lerp(1,.7f,speedFraction);
        // Damage makes the car slower to turn in. Centring is unaffected, so it never keeps veering.
        private void UpdateSteering(float dt,float steer,float speedFraction=0)=>
            SteeringVelocity=Mathf.MoveTowards(SteeringVelocity,steer*SteerLimit(speedFraction),(steer==0?Mathf.Lerp(85,55,speedFraction):Mathf.Lerp(75,42,speedFraction)*SteeringResponse)*dt);
        // The road bends away under a car that holds its heading: the outward drift is the bend times the
        // travel speed over a short heading-hold distance, so an unsteered car meets the outside rail in every
        // real bend. Full lock still holds the line at all but the fastest speeds in the tightest bends.
        public const float HeadingHold=11f,DriftGain=1.6f,DriftBleed=30f,DriftGrowth=18f,DriftSettle=14f;
        public static float CornerPush(float sweep,float speedFraction,int level,float grip,WorldKind world)
        {
            var progression=Mathf.Lerp(.9f,1.1f,(Mathf.Clamp(level,1,LevelCount)-1)/(float)(LevelCount-1));
            var surface=Mathf.Lerp(1.1f,1,Mathf.Clamp01(grip));
            var hover=world==WorldKind.Neon?.8f:1;
            var n=Mathf.Clamp01(speedFraction);
            var travel=TopTravel*Mathf.Pow(n,1.2f);
            return -Mathf.Sign(sweep)*HeadingHold*Mathf.Abs(sweep)*travel*progression*surface*hover;
        }
        public const float TopTravel=25*.5525f*8;
        private float RoadTravelSpeed()
        {
            var speed=Mathf.Min(Speed,25)*.5525f;
            var travel=speed*Drive*(1-CornerDrag);
            var boosted=TurboPower>0?Mathf.Max(travel,speed*Mathf.Lerp(Drive,16,TurboPower*TurboPower*TurboPower)):travel;
            if(DriftBoostTime>0)
            {
                boosted*=1+DriftBoost;
                boosted=Mathf.Min(boosted,speed*5);
            }
            return boosted*SpeedPenalty;
        }
        private void AdvanceEntry(float dt,RaceInput input)
        {
            var lane=Entry;
            var before=EntryDistance;
            var previousOffset=EntryOffset;
            var limit=BonusLane.Half-.9f;
            if(before>=lane.BoostAt)
            {
                EntrySpeed=Mathf.MoveTowards(EntrySpeed,entryBoostSpeed,dt*38);
            }
            else
            {
                if(input.Brake)Speed=Mathf.Min(Speed,25);
                UpdateThrottle(dt,input);
                EntrySpeed=RoadTravelSpeed();
                var steer=IsDemo?Mathf.Clamp(-EntryOffset,-1,1):input.Steering;
                UpdateSteering(dt,steer);
                var grip=TrackSchedule.Grip(TrackSchedule.SurfaceAt(Level,Distance,World));
                var manualTime=Mathf.Min(dt,(lane.BoostAt-before)/Mathf.Max(EntrySpeed,.001f));
                EntryOffset=Mathf.Clamp(EntryOffset+SteeringVelocity*grip*manualTime,-limit,limit);
                Afterburner=!input.Brake&&(input.Accelerate||TurboPower>0);
            }
            EntryDistance=Mathf.Min(lane.Gate,before+EntrySpeed*dt);
            if(EntryDistance>=lane.BoostAt)
            {
                var remaining=Mathf.Max(.001f,lane.Gate-Mathf.Max(before,lane.BoostAt));
                EntryOffset*=Mathf.Clamp01((lane.Gate-EntryDistance)/remaining);
                SteeringVelocity=(EntryOffset-previousOffset)/Mathf.Max(dt,.001f);
            }
            AdvanceRoad(Mathf.Max(0,lane.Sample(EntryDistance).At-Distance));
            if(before<lane.BoostAt&&EntryDistance>=lane.BoostAt)
            {
                entryBoostSpeed=Mathf.Max(lane.Space?54:34,EntrySpeed+(lane.Space?24:16));
                Afterburner=true;LastPickup="turbo";Event?.Invoke(GameEvent.Pickup);
            }
            if(EntryDistance<lane.Gate)return;
            EntryOffset=0;
            for(int i=0;i<Pickups.Length;i++)
                if(Pickups[i].Active&&Pickups[i].At<=Distance)Pickups[i].Active=false;
            Lateral=lane.Centre;
            if(lane.Space)EnterSpace();else EnterBreaker();
        }
        private void Snapshot(){originDistance=Distance;originElapsed=Elapsed;originReal=RealElapsed;originPoints=DistancePoints;originLane=Lateral;miniScore=0;PhaseTime=0;MiniTime=0;Turbo=0;TurboPower=0;turboEnding=false;SteeringVelocity=Drift=BendPush=0;CornerLoad=CornerDrag=0;ClearPools();}
        private void EnterBreaker(){Snapshot();BreakerReturning=false;BreakerResult=BreakerEnd.None;BreakerWon=false;BreakerReward=string.Empty;Breaker.Reset();Maze.Reset();if(Entry.Maze)Maze.Start(Level);Phase=RacePhase.TunnelBreakerTravel;Event?.Invoke(GameEvent.BreakerStart);}
        private void EnterSpace(){Snapshot();SpaceAttempted=true;SpaceFailed=false;SpaceGame.Start(FireMultiplier,Level);SpaceGame.Demo=IsDemo;Lateral=0;Phase=RacePhase.SpaceLaunch;Event?.Invoke(GameEvent.SpaceStart);}
        /// <summary>Explicit exit from an active bonus (pause menu).</summary>
        public void ExitMini(){if(Phase==RacePhase.Maze)Maze.End(MazeEnd.Exit);else if(Phase==RacePhase.TunnelBreaker)Breaker.End(BreakerEnd.Exit);else if(SpaceGame.Active)SpaceGame.Abort();}
        private void SyncMiniScore(int score){if(score>miniScore){AddPickup(score-miniScore);miniScore=score;}}
        private void MiniStep(float dt,RaceInput input)
        {
            PhaseTime+=dt;MiniTime+=dt;
            if(IsDemo)Damage=0;
            if(Phase==RacePhase.EntryLane){AdvanceEntry(dt,input);return;}
            if(Phase==RacePhase.SpaceLaunch||Phase==RacePhase.TunnelBreakerTravel&&!BreakerReturning)
            {
                EntrySpeed=Mathf.MoveTowards(EntrySpeed,Mathf.Max(EntrySpeed,TunnelBreaker.RoadSpeed),dt*130);
                EntryDistance+=EntrySpeed*dt;
            }
            if(Phase==RacePhase.TunnelBreakerTravel)
            {
                if(BreakerTravelProgress<1)return;
                PhaseTime=0;
                if(!BreakerReturning){MiniTime=0;if(Entry.Maze){Phase=RacePhase.Maze;Maze.Go();}else{Phase=RacePhase.TunnelBreaker;Breaker.Start(Level);}return;}
                Phase=RacePhase.Road;BreakerReturning=false;Distance=originDistance;Elapsed=originElapsed;RealElapsed=originReal;DistancePoints=originPoints;
                Lateral=BreakerWon?originLane:0;ReturnSpin=BreakerWon?0:TunnelBreaker.ReturnSpinDuration;Event?.Invoke(GameEvent.BreakerEnd);return;
            }
            if(Phase==RacePhase.Maze)
            {
                var m=Maze.Step(dt,input.Steering,input.Brake,IsDemo,input.Accelerate);
                Lateral=Maze.Lateral;
                if(m.Junction)Event?.Invoke(GameEvent.MazeJunction);
                if(m.Boost){LastPickup="turbo";Event?.Invoke(GameEvent.MazeBoost);}
                if(m.Wall)Event?.Invoke(GameEvent.MazeWall);
                if(m.Loop)Event?.Invoke(GameEvent.MazeLoop);
                else if(m.Crash)Event?.Invoke(GameEvent.MazeCrash);
                if(m.Finish){SyncMiniScore(Maze.Score);Event?.Invoke(GameEvent.MazeFinish);}
                if(!m.Done)return;
                BreakerWon=Maze.Won;BreakerResult=Maze.Won?BreakerEnd.None:Maze.Reason==MazeEnd.Exit?BreakerEnd.Exit:BreakerEnd.Time;SteeringVelocity=0;
                // Reaching the chequered flag always repairs the car.
                if(BreakerWon){Repair(BonusRepair);BreakerReward="repair";Event?.Invoke(GameEvent.BreakerReward);}
                Phase=RacePhase.TunnelBreakerTravel;BreakerReturning=true;PhaseTime=0;return;
            }
            if(Phase==RacePhase.TunnelBreaker)
            {
                var e=Breaker.Step(dt,input.Steering,IsDemo);SyncMiniScore(Breaker.Score);Lateral=Breaker.PaddleX;
                if(e.Shot)Event?.Invoke(GameEvent.EnemyShoot);if(e.Car)Event?.Invoke(GameEvent.BreakerCar);if(e.Row)Event?.Invoke(GameEvent.BreakerRow);
                if(e.Miss)Event?.Invoke(GameEvent.BreakerMiss);if(e.Release)Event?.Invoke(GameEvent.BreakerRelease);if(e.Hit)Event?.Invoke(GameEvent.BreakerHit);
                if(!e.Done)return;
                BreakerWon=Breaker.Won;BreakerResult=Breaker.Reason;SteeringVelocity=0;
                if(BreakerWon){if(Damage>0){Repair(BonusRepair);BreakerReward="repair";}else{FireEncountered++;FireCollected++;AddFire();BreakerReward="fire";}Event?.Invoke(GameEvent.BreakerReward);}
                Phase=RacePhase.TunnelBreakerTravel;BreakerReturning=true;PhaseTime=0;return;
            }
            var wasCompleted=SpaceGame.Completed;var steer=input.Steering;var shoot=input.Fire;if(IsDemo)steer=SpaceGame.DemoSteer(out shoot);
            var s=SpaceGame.Step(dt,steer,shoot);SyncMiniScore(SpaceGame.Score);Lateral=SpaceGame.PlayerX;
            if(s.Shot)Event?.Invoke(GameEvent.Shoot);
            if(s.Pickup){FireCollected+=s.PickupPower;FireEncountered+=s.PickupPower;AddFire(s.PickupPower);FireMultiplier=Mathf.Max(FireMultiplier,SpaceGame.Fire);Event?.Invoke(GameEvent.Pickup);}
            if(s.Kill)Event?.Invoke(GameEvent.Enemy);if(s.Bonus>0)Event?.Invoke(GameEvent.SpaceBonus);if(s.Collision){SpaceFailed=true;Event?.Invoke(GameEvent.SpaceCollision);}
            if(s.Hit)Event?.Invoke(GameEvent.SpaceHit);if(s.EnemyShot)Event?.Invoke(GameEvent.SpaceEnemyShoot);
            if(SpaceGame.Completed&&!wasCompleted){Repair(BonusRepair);Event?.Invoke(GameEvent.SpaceRepair);}
            if(s.Done)
            {
                AdvanceRoad(Mathf.Max(0,Entry.ReturnAt-Distance));
                Lateral=Mathf.Clamp(SpaceGame.PlayerX,-2.4f,2.4f);SteeringVelocity=0;Turbo=0;TurboPower=0;turboEnding=false;SpaceRoadReturn=1;Phase=RacePhase.Road;PhaseTime=0;ClearPools();
                for(var i=0;i<Pickups.Length;i++)if(Pickups[i].Active&&Pickups[i].At<Distance)Pickups[i].Active=false;
                Event?.Invoke(GameEvent.SpaceReturn);return;
            }
            Phase=SpaceGame.Phase==SpacePhase.Launch?RacePhase.SpaceLaunch:SpaceGame.Phase==SpacePhase.Flight?RacePhase.SpaceFlight:SpaceGame.Phase==SpacePhase.Battle?RacePhase.SpaceBattle:RacePhase.SpaceReturn;
        }
        // ---- Airfield drag race: a straight 6-lane runway against a rival pacing the target average multiplier.
        public const float DragLength=7200f,DragLaneWidth=4f,DragHalfWidth=12f,DragUnit=25*.5525f,DragRivalLane=2f,DragStartLane=-2f,DragRivalLaunch=4f;
        public const int DragCarCount=120;
        public static float DragTurboSpacing(int level)=>level==Progression.DragTwo?420f:560f;
        public bool Drag=>Progression.IsDrag(Level);
        public int DragTarget=>Progression.DragTarget(Level);
        public float RivalDistance {get;private set;}
        public float RivalSpeed {get;private set;}
        public readonly DragCar[] DragCars=new DragCar[DragCarCount];
        /// <summary>Average travel so far as a gear multiplier, comparable with the x6/x8 target.</summary>
        public float DragAverage=>RealElapsed>.5f?Distance/RealElapsed/DragUnit:0;
        public bool DragLeading=>Distance>=RivalDistance;
        public static float DragLaneX(int lane)=>(lane-2.5f)*DragLaneWidth;
        /// <summary>Time the rival takes over the runway; equal to running the whole strip at the target average.</summary>
        public static float RivalFinishTime(int target)=>DragLength/(target*DragUnit);
        // The rival launches hard, reaches its cruise speed after DragRivalLaunch seconds and finishes exactly on the target average.
        public static float RivalCruise(int target)=>DragLength/(RivalFinishTime(target)-DragRivalLaunch*.5f);
        public static float RivalAt(int target,float time)
        {
            var cruise=RivalCruise(target);
            return time<DragRivalLaunch?.5f*cruise*time*time/DragRivalLaunch:cruise*(time-DragRivalLaunch*.5f);
        }
        private void StartDrag()
        {
            Lateral=DragStartLane;SpeedGear=0;Drive=1;RivalDistance=RivalSpeed=0;
            for(var i=0;i<Pickups.Length;i++)Pickups[i]=default;
            var random=new SeedRandom(Level*7919+Seed);
            // One 3 s turbo carries the car ~660 m, so turbos closer than that can be chained all the way down the strip.
            // Each turbo is at most two lanes from the last, so a chain can be steered at full turbo speed.
            var turboSpacing=DragTurboSpacing(Level);var turbos=0;var turboLane=1;
            for(var at=120f;at<DragLength-300&&turbos<Pickups.Length;at+=turboSpacing)
            {
                var lane=turboLane;while(lane==turboLane||lane==3)lane=Mathf.Clamp(turboLane+random.Range(-2,3),0,5);
                turboLane=lane;
                var jitter=turbos==0?0:(random.Next()-.5f)*60;
                Pickups[turbos++]=new Pickup{Active=true,Kind="turbo",At=at+jitter,Lane=DragLaneX(lane)};
            }
            var spacing=Level==Progression.DragTwo?62f:88f;var count=0;var lastLane=-1;
            for(var at=320f;at<DragLength-60&&count<DragCars.Length;at+=spacing*(.75f+random.Next()*.5f))
            {
                var lane=random.Range(0,5);if(lane>=3)lane++;
                if(lane==lastLane){lane=(lane+2)%6;if(lane==3)lane=4;}
                lastLane=lane;
                DragCars[count++]=new DragCar{Active=true,At=at+300,X=DragLaneX(lane)+(random.Next()-.5f)*.8f,Speed=14+random.Next()*10};
            }
            for(var i=count;i<DragCars.Length;i++)DragCars[i]=default;
        }
        private float DragDemoSteer()
        {
            var lane=Mathf.Clamp(Mathf.RoundToInt(Lateral/DragLaneWidth+2.5f),0,5);
            bool Blocked(int l){foreach(var c in DragCars)if(c.Active&&Mathf.Abs(c.X-DragLaneX(l))<2.2f&&c.At-Distance>-3&&c.At-Distance<95)return true;return false;}
            var target=lane;
            foreach(var p in Pickups)if(p.Active&&p.At-Distance>0&&p.At-Distance<120){var l=Mathf.Clamp(Mathf.RoundToInt(p.Lane/DragLaneWidth+2.5f),0,5);if(!Blocked(l)){target=l;break;}}
            if(Blocked(target))for(var d=1;d<6;d++){if(target-d>=0&&!Blocked(target-d)){target-=d;break;}if(target+d<6&&!Blocked(target+d)){target+=d;break;}}
            var delta=DragLaneX(target)-Lateral;
            return Mathf.Abs(delta)>.3f?Mathf.Clamp(delta*.6f,-1,1):0;
        }
        private void DragStep(float dt,RaceInput input)
        {
            RealElapsed+=dt;collisionCooldown=Mathf.Max(0,collisionCooldown-dt);wallCooldown=Mathf.Max(0,wallCooldown-dt);Shield=Mathf.Max(0,Shield-dt);
            if(IsDemo)Damage=0;
            if(CrashAge>0){CrashAge+=dt;if(CrashAge>=1.2f){State=RaceState.Over;Event?.Invoke(GameEvent.Over);}return;}
            var rivalBefore=RivalDistance;
            RivalDistance=Mathf.Min(DragLength,RivalAt(DragTarget,RealElapsed));
            RivalSpeed=(RivalDistance-rivalBefore)/Mathf.Max(dt,.0001f);
            UpdateThrottle(dt,IsDemo?new RaceInput(0,true,false,false):input);
            UpdateSteering(dt,IsDemo?DragDemoSteer():input.Steering,SpeedFraction);
            Lateral+=SteeringVelocity*dt;
            CornerLoad=CornerDrag=Cornering=0;RoadSurface="tarmac";RoadGrip=1;
            const float carHalfWidth=.85f;
            if(Mathf.Abs(Lateral)+carHalfWidth>=DragHalfWidth)WallHit(DragHalfWidth-carHalfWidth);
            var travel=RoadTravelSpeed()*dt;var previous=Distance;
            AdvanceRoad(travel);
            Afterburner=!input.Brake&&(input.Accelerate||TurboPower>0||IsDemo);
            for(var i=0;i<DragCars.Length;i++)
            {
                ref var c=ref DragCars[i];
                if(!c.Active)continue;
                var before=c.At-previous;
                c.At-=c.Speed*dt;
                var after=c.At-Distance;
                if(collisionCooldown<=0&&Mathf.Abs(c.X-Lateral)<1.9f&&Mathf.Min(before,after)<=2.4f&&Mathf.Max(before,after)>=-2.4f)
                {
                    c.Active=false;collisionCooldown=.8f;
                    Turbo=0;Speed=Mathf.Min(Speed,18);
                    if(!IsDemo&&Shield<=0)Hit(12);else{Drive=Mathf.Max(1,Drive*.6f);Event?.Invoke(GameEvent.Collision);}
                    continue;
                }
                if(after<-40)c.Active=false;
            }
            for(var i=0;i<Pickups.Length;i++)
            {
                var p=Pickups[i];
                if(!p.Active||Distance<p.At-PickupWindow)continue;
                if(previous<=p.At+PickupWindow&&Mathf.Abs(Lateral-p.Lane)<1.8f)Collect(i);
                else if(Distance>p.At+PickupWindow)Pickups[i].Active=false;
            }
            if(Distance>=DragLength)
            {
                Distance=DragLength;
                if(RivalAt(DragTarget,RealElapsed-dt)<DragLength||IsDemo)CompleteLevel(RealElapsed);
                else LoseDrag();
                return;
            }
            if(RivalDistance>=DragLength&&!IsDemo)LoseDrag();
        }
        private void LoseDrag(){State=RaceState.Over;finishTime=RealElapsed;Event?.Invoke(GameEvent.Over);}
        private void ClearPools(){for(var i=0;i<Enemies.Length;i++)Enemies[i]=default;for(var i=0;i<Shots.Length;i++)Shots[i]=default;for(var i=0;i<EnemyShots.Length;i++)EnemyShots[i]=default;}
    }
    /// <summary>Attack steps: match the player's speed, signal, commit, then fall away. Ordinary traffic only drives.</summary>
    public enum TrafficMove { Drive,Pace,Signal,Strike,Leave }
    public struct Enemy {public bool Active,FromBehind;public TrafficStyle Style;public TrafficMove Move;public int Variant,Health,Sequence,Branch,Side;public float X,Z,PreviousZ,Speed,Target,Steering,Timer,FireTimer,Flash,Height,Clock,Base;public Vector2 Position,PreviousPosition;}
    public struct Projectile {public bool Active;public int Kind,Branch;public float X,Z,Vx,Vz,Vy,Age,Height;internal float StationOffset;internal float? RoadClearance;public Vector2 Position,PreviousPosition;}
    public struct Pickup {public bool Active,Missile;public string Kind;public float At,Lane;}
    public struct DragCar {public bool Active;public float At,X,Speed;}
    public static class TrackCache {private static readonly TrackSampler[] Tracks=new TrackSampler[TrackData.Levels.Length];public static TrackSampler Get(int level){var i=Mathf.Clamp(level,1,Tracks.Length)-1;return Tracks[i]??(Tracks[i]=new TrackSampler(i+1));}}
}
