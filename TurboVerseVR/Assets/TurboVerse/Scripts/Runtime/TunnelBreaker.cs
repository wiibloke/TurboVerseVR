using UnityEngine;

namespace TurboVerse
{
    public enum BreakerPhase { Ready, Playing, Won, Lost }
    public enum BreakerEnd { None, Time, Exit, Hits }

    public struct BreakerCar
    {
        public bool Active, Collected, Fired, Motion;
        public int Row, Index;
        public float X, Z, Capture, Age, Vx, Pull;
    }

    public struct BreakerShot { public bool Active; public float X, Z, Vx, Vz; }

    public struct BreakerEvents
    {
        public bool Car, Row, Miss, Done, Release, Hit, Shot;
    }

    public readonly struct BreakerDifficulty
    {
        public readonly float Speed, Interval, Gap, Spread, Funnel, StartZ, FireInterval, FireSpeed, Weave, Frequency;
        public readonly int FireSequence;
        public BreakerDifficulty(int level)
        {
            var stage = Mathf.Clamp((level - 2) / 4f, 0, 4);
            // Harder levels get faster and busier, but the cars stay close enough together to be caught.
            Speed = 34 + stage * 3; Interval = .32f - stage * .01f; Gap = .4f - stage * .05f;
            Spread = 3.5f + stage * .8f; Funnel = TunnelBreaker.PaddleHalfBase - stage * .25f; StartZ = -34 + stage * 1;
            FireInterval = 3.2f - stage * .3f; FireSpeed = 14 + stage * 2f;
            FireSequence = stage < 2 ? 2 : stage < 4 ? 1 : 0;
            Weave = 1.2f + stage * .3f; Frequency = 1.3f + stage * .25f;
        }
    }

    /// <summary>Port of turboverselite/src/game/breaker.ts. Coordinates use the original convention: cars approach along +z.</summary>
    public sealed class TunnelBreaker
    {
        public const float Duration = 40, Wall = 12, PaddleHalfBase = 4, PaddleSpeed = 14, PlayerZ = 8;
        public const float PaddleZ = PlayerZ - 1.8f, FunnelZ = PlayerZ - 3.5f, CarWidth = 2.1f, CarDepth = 2.8f;
        public const int Columns = 10, Rows = 8, CarScore = 10, RowScore = 100, PerfectScore = 1000, MaxHits = 3, ShotLimit = 16;
        public const float ResultDuration = .65f, ReturnSpinDuration = 1.1f, RoadLength = 160, RoadCenterZ = -50, RoadDashSpacing = 6;
        // How much of the paddle's width counts towards reaching the next car (one half-width at each end).
        private const float StretchOfPaddle = 1.5f;
        public const float EntryDuration = 1.7f, TravelDuration = .8f, RoadBoost = 7, RoadSpeed = 25 * .65f * RoadBoost;

        public static readonly string[] Sequences =
        {
            "CENTER • WARM UP", "LEFT & RIGHT • SWITCHBACK", "WAVE • SWEEP", "LEFT TO RIGHT • CROSSOVER",
            "THREE LANES • ZIGZAG", "OUTER LANES • ALTERNATE", "DOUBLE FLANK • RUSH", "HIGH SPEED • SCRAMBLE",
        };

        public readonly BreakerCar[] Cars = new BreakerCar[Columns];
        public readonly BreakerShot[] Shots = new BreakerShot[ShotLimit];
        public bool Active { get; private set; }
        public BreakerPhase Phase { get; private set; }
        public BreakerEnd Reason { get; private set; }
        public int Level { get; private set; } = 3;
        public float Age { get; private set; }
        public float Remaining { get; private set; } = Duration;
        public float ResultTime { get; private set; }
        public float PaddleX { get; set; }
        public int Misses { get; private set; }
        public int Hits { get; private set; }
        public float HitFlash { get; private set; }
        public int Collected { get; private set; }
        public int ClearedRows { get; private set; }
        public bool Perfect { get; private set; }
        public int Score { get; private set; }
        public float RoadScroll { get; private set; }
        public int Sequence { get; private set; }
        public int SequenceCollected { get; private set; }
        public float CollectFlash { get; private set; }
        public int Bonus { get; private set; }
        public float BonusTime { get; private set; }
        private int spawned, resolved;
        private float nextSpawn = .15f, gap, fireTimer = 1.8f;

        public float PaddleHalf => PaddleHalfFor(Level);
        public float CarSpeed => new BreakerDifficulty(Level).Speed;
        public string SequenceName => Sequences[Mathf.Clamp(Sequence, 0, Sequences.Length - 1)];
        public bool Won => Phase == BreakerPhase.Won;

        public static float PaddleHalfFor(int level) => new BreakerDifficulty(level).Funnel;
        public static float Smooth(float value) { var t = Mathf.Clamp01(value); return t * t * (3 - 2 * t); }

        /// <summary>Portal sweep for entry (z -70 to +12) and return (z 12 to -70). Returns false when hidden.</summary>
        public static bool Portal(bool entry, float progress, out float z, out float opacity)
        {
            var t = Mathf.Clamp01(progress);
            var motion = Smooth((t - (entry ? .08f : .04f)) / .85f);
            opacity = Smooth(t / .16f) * (1 - Smooth((t - .9f) / .1f));
            z = entry ? -70 + motion * 82 : 12 - motion * 82;
            return opacity > 0;
        }

        public static Vector2 Transition(bool entry, float progress)
        {
            var t = Mathf.Clamp01(progress);
            return entry
                ? new Vector2(Smooth((t - .4f) / .5f), Smooth((t - .75f) / .25f))
                : new Vector2(1 - Smooth((t - .1f) / .5f), 1 - Smooth((t - .25f) / .5f));
        }

        public static float Lane(int level, int sequence, int index)
        {
            float lane;
            switch (sequence)
            {
                case 0: lane = Mathf.Sin(index * .8f) * .35f; break;
                case 1: lane = (index % 2 == 1 ? 1 : -1) * .6f; break;
                case 2: lane = Mathf.Sin(index * .75f) * .8f; break;
                case 3: lane = (index / (float)(Columns - 1) * 2 - 1) * .8f; break;
                case 4: lane = (index % 3 - 1) * .9f; break;
                case 5: lane = index % 2 == 1 ? 1 : -1; break;
                case 6: lane = (index % 4 < 2 ? -1 : 1) * (index % 2 == 1 ? .7f : 1); break;
                default: lane = Mathf.Sin(index * 1.6f); break;
            }
            return lane * new BreakerDifficulty(level).Spread;
        }

        public static float CarX(int level, int sequence, int index, float age) =>
            PathX(level, sequence, index, age) * Reach(level, sequence);

        /// <summary>Narrows a wave only as far as needed for the paddle to get from each car to the next in time.</summary>
        public static float Reach(int level, int sequence)
        {
            var d = new BreakerDifficulty(level);
            var arrival = (FunnelZ - d.StartZ) / d.Speed;
            var widest = 0f;
            var previous = PathX(level, sequence, 0, arrival);
            for (var i = 1; i < Columns; i++)
            {
                var x = PathX(level, sequence, i, arrival);
                widest = Mathf.Max(widest, Mathf.Abs(x - previous));
                previous = x;
            }
            var possible = PaddleSpeed * d.Interval + d.Funnel * StretchOfPaddle;
            return widest > possible ? possible / widest : 1;
        }

        private static float PathX(int level, int sequence, int index, float age)
        {
            var d = new BreakerDifficulty(level);
            var phase = index * 1.7f + sequence * .9f;
            var amount = d.Weave * Mathf.Min(1, Mathf.Max(0, age) / .65f);
            var wave = Mathf.Sin(age * d.Frequency + phase) - Mathf.Sin(phase);
            var jitter = Mathf.Sin(age * d.Frequency * 2.1f + phase * 1.4f) - Mathf.Sin(phase * 1.4f);
            var x = Lane(level, sequence, index) + amount * (wave * .75f + jitter * .25f);
            return x > 10 ? 20 - x : x < -10 ? -20 - x : x;
        }

        public int IncomingCar
        {
            get
            {
                var best = -1;
                for (var i = 0; i < Cars.Length; i++) if (Cars[i].Active && (best < 0 || Cars[i].Z > Cars[best].Z)) best = i;
                return best;
            }
        }

        public float IncomingTarget
        {
            get
            {
                var i = IncomingCar;
                if (i < 0) return 0;
                var car = Cars[i];
                if (!car.Motion) return car.X;
                var lead = Mathf.Clamp((FunnelZ - car.Z) / CarSpeed, 0, .25f);
                return CarX(Level, car.Row, car.Index, car.Age + lead);
            }
        }

        public void Reset()
        {
            Active = false; Phase = BreakerPhase.Ready; Reason = BreakerEnd.None; Age = 0; Remaining = Duration; ResultTime = 0;
            PaddleX = 0; Misses = Hits = Collected = ClearedRows = Score = Sequence = SequenceCollected = Bonus = 0;
            HitFlash = CollectFlash = BonusTime = RoadScroll = 0; Perfect = false;
            spawned = resolved = 0; nextSpawn = .15f; gap = 0; fireTimer = 1.8f;
            for (var i = 0; i < Cars.Length; i++) Cars[i] = new BreakerCar { Z = -42 };
            for (var i = 0; i < Shots.Length; i++) Shots[i] = default;
        }

        public void Start(int level)
        {
            Level = level; Reset(); Active = true; Phase = BreakerPhase.Playing;
        }

        public void End(BreakerEnd reason)
        {
            if (!Active || Phase == BreakerPhase.Won || Phase == BreakerPhase.Lost) return;
            Phase = BreakerPhase.Lost; Reason = reason; ResultTime = 0;
        }

        private void Spawn()
        {
            var d = new BreakerDifficulty(Level);
            Cars[spawned % Cars.Length] = new BreakerCar
            {
                Active = true, Motion = true, Row = Sequence, Index = spawned,
                X = CarX(Level, Sequence, spawned, 0), Z = d.StartZ,
            };
            spawned++;
        }

        private void FireCar(ref BreakerEvents e)
        {
            var d = new BreakerDifficulty(Level);
            if (Sequence < d.FireSequence || fireTimer > 0) return;
            var car = -1;
            for (var i = 0; i < Cars.Length; i++)
            {
                var c = Cars[i];
                if (c.Active && !c.Fired && c.Z < FunnelZ - 6 && c.Z > -35 && (car < 0 || c.Z > Cars[car].Z)) car = i;
            }
            var shot = -1;
            for (var i = 0; i < Shots.Length && shot < 0; i++) if (!Shots[i].Active) shot = i;
            if (car < 0 || shot < 0) return;
            var source = Cars[car];
            var distance = Mathf.Max(1, PlayerZ - source.Z);
            Shots[shot] = new BreakerShot
            {
                Active = true, X = source.X, Z = source.Z + 1, Vz = d.FireSpeed,
                Vx = (PaddleX - source.X) / distance * d.FireSpeed,
            };
            Cars[car].Fired = true; fireTimer = d.FireInterval; e.Shot = true;
        }

        private void FinishSequence(ref BreakerEvents e)
        {
            if (SequenceCollected == Columns) { ClearedRows++; Score += RowScore; Bonus = RowScore; BonusTime = 2; e.Row = true; }
            if (Sequence + 1 >= Rows)
            {
                Perfect = Collected == Columns * Rows;
                if (Perfect) { Score += PerfectScore; Bonus = PerfectScore; BonusTime = 2; }
                Phase = BreakerPhase.Won; ResultTime = 0; return;
            }
            Sequence++; SequenceCollected = 0; spawned = 0; resolved = 0; gap = new BreakerDifficulty(Level).Gap;
        }

        /// <summary>Steer is -1..1 (left..right). Demo steers itself and ignores hits.</summary>
        public BreakerEvents Step(float dt, float steer, bool demo = false, float wallDt = -1)
        {
            var e = new BreakerEvents();
            if (!Active) return e;
            dt = Mathf.Clamp(dt, 0, .05f);
            var elapsed = Mathf.Max(0, wallDt < 0 ? dt : wallDt);
            Age += elapsed; RoadScroll += RoadSpeed * dt;
            CollectFlash = Mathf.Max(0, CollectFlash - dt); HitFlash = Mathf.Max(0, HitFlash - dt); BonusTime = Mathf.Max(0, BonusTime - elapsed);
            if (Phase == BreakerPhase.Won || Phase == BreakerPhase.Lost)
            {
                ResultTime += elapsed;
                if (ResultTime >= ResultDuration) { Active = false; e.Done = true; }
                return e;
            }
            Remaining = Mathf.Max(0, Remaining - elapsed);
            if (Remaining <= 0) { End(BreakerEnd.Time); return e; }
            fireTimer = Mathf.Max(0, fireTimer - elapsed);
            FireCar(ref e);
            var limit = Wall - PaddleHalf;
            if (demo)
            {
                var delta = IncomingTarget - PaddleX;
                var step = Mathf.Min(Mathf.Abs(delta), Mathf.Min(22, Mathf.Abs(delta) * 6) * dt);
                PaddleX = Mathf.Clamp(PaddleX + Mathf.Sign(delta) * step, -limit, limit);
            }
            else PaddleX = Mathf.Clamp(PaddleX + Mathf.Clamp(steer, -1, 1) * PaddleSpeed * dt, -limit, limit);

            if (gap > 0) { gap = Mathf.Max(0, gap - dt); if (gap == 0) nextSpawn = 0; }
            else if (spawned < Columns)
            {
                nextSpawn -= dt;
                if (nextSpawn <= 0) { Spawn(); e.Release = true; nextSpawn = new BreakerDifficulty(Level).Interval; }
            }

            for (var i = 0; i < Cars.Length; i++)
            {
                var car = Cars[i];
                if (car.Collected && car.Capture > 0) car.Capture = Mathf.Max(0, car.Capture - dt);
                if (!car.Active) { Cars[i] = car; continue; }
                var previous = car.Z; var previousX = car.X;
                if (car.Motion) { car.Age += dt; car.X = CarX(Level, car.Row, car.Index, car.Age); }
                car.Z += CarSpeed * dt;
                var proximity = Mathf.Clamp01((8 - (FunnelZ - car.Z)) / 8);
                var delta = PaddleX - car.X; var reach = PaddleHalf + 2.5f;
                if (proximity > 0 && Mathf.Abs(delta) < reach)
                    car.Pull = Mathf.Max(car.Pull, proximity * proximity * (1 - Mathf.Abs(delta) / (reach * 1.2f)) * .85f);
                if (car.Pull > 0) car.X += delta * car.Pull;
                car.Vx = dt > 0 ? (car.X - previousX) / dt : 0;
                if (previous <= FunnelZ && car.Z >= FunnelZ)
                {
                    if (Mathf.Abs(car.X - PaddleX) <= PaddleHalf)
                    {
                        car.Collected = true; car.Capture = .3f; Collected++; SequenceCollected++; Score += CarScore; CollectFlash = .3f; e.Car = true;
                    }
                    else { Misses++; e.Miss = true; }
                    car.Active = false; resolved++;
                }
                else if (car.Z > FunnelZ + 3) { car.Active = false; Misses++; resolved++; e.Miss = true; }
                Cars[i] = car;
            }

            for (var i = 0; i < Shots.Length; i++)
            {
                var shot = Shots[i];
                if (!shot.Active) continue;
                var previous = shot.Z;
                shot.X += shot.Vx * dt; shot.Z += shot.Vz * dt;
                if (previous <= PlayerZ && shot.Z >= PlayerZ)
                {
                    var t = (PlayerZ - previous) / (shot.Z - previous);
                    var x = shot.X - shot.Vx * dt * (1 - t);
                    if (Mathf.Abs(x - PaddleX) < 1.2f)
                    {
                        shot.Active = false;
                        if (!demo)
                        {
                            Hits++; HitFlash = .3f; e.Hit = true;
                            if (Hits >= MaxHits) { Shots[i] = shot; End(BreakerEnd.Hits); return e; }
                        }
                    }
                }
                if (shot.Z > PlayerZ + 3) shot.Active = false;
                Shots[i] = shot;
            }
            if (resolved == Columns) FinishSequence(ref e);
            return e;
        }
    }
}
