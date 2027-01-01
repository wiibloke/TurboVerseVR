using System;
using UnityEngine;

namespace TurboVerse
{
    public enum SpacePhase { Launch, Flight, Battle, Return }

    public struct SpaceEnemy
    {
        public bool Active, Shot;
        public int Index, Variant;
        public float X, Z, PreviousX, PreviousZ, Age, Target, Jitter, FireTimer, Heading, Pass;
    }

    public struct SpaceBullet { public bool Active; public float X, Z, Vx; }
    public struct SpacePickup { public bool Active, Big; public float X, Z; }
    public struct SpaceEnemyShot { public bool Active; public float X, Z, Vx, Vz; }

    public struct SpaceEvents
    {
        public bool Shot, Pickup, Kill, Done, Collision, Hit, EnemyShot;
        public int PickupPower, Bonus;
    }

    public readonly struct SpaceDifficulty
    {
        public readonly float Pace, SpawnInterval, Accuracy, Tracking, FireInterval, FireGap, ProjectileSpeed, Spread;
        public SpaceDifficulty(int level)
        {
            var stage = Mathf.Clamp((level - 4) / 4f, 0, 4);
            Pace = SpaceBattle.SequencePace + stage * .3f; SpawnInterval = SpaceBattle.SpawnInterval - stage * .015f;
            Accuracy = Mathf.Min(1, .78f + stage * .06f); Tracking = stage * .8f;
            FireInterval = stage == 0 ? float.PositiveInfinity : (1.5f - stage * .18f) / 2;
            FireGap = (.42f - stage * .05f) / 2; ProjectileSpeed = 24 + stage * 4; Spread = 4.5f - stage * .85f;
        }
        private SpaceDifficulty(float pace, float interval, float accuracy, float tracking, float fire, float gap, float speed, float spread)
        {
            Pace = pace; SpawnInterval = interval; Accuracy = accuracy; Tracking = tracking; FireInterval = fire; FireGap = gap; ProjectileSpeed = speed; Spread = spread;
        }
        public static SpaceDifficulty ForSequence(int level, int sequence)
        {
            var b = new SpaceDifficulty(level); var w = Mathf.Clamp(sequence, 0, SpaceBattle.Sequences.Length - 1);
            // Later waves add numbers, fire and spacing; the speed-up stops early enough to stay readable.
            return new SpaceDifficulty(b.Pace * (.75f + Mathf.Min(w, SpaceBattle.PaceWaves) * .085f), b.SpawnInterval + w * .055f, Mathf.Min(1, b.Accuracy + w * .035f),
                b.Tracking + w * .15f, b.FireInterval * (1 - w * .045f), b.FireGap, b.ProjectileSpeed + w * 1.2f, b.Spread);
        }
    }

    /// <summary>Port of turboverselite/src/game/space.ts. Enemies approach along +z toward the player at z=12.</summary>
    public sealed class SpaceBattle
    {
        public const float PlayerZ = 12, Limit = 20, Speed = 22, ShotSpeed = 90, ShotCooldown = .11f, SequencePace = 3.36f, SpawnInterval = .42f;
        public const int EnemyCount = 10, EnemyScore = 10, SequenceBonus = 100, PerfectBonus = 1000, MaxHits = 3, EnemyProjectilePool = 64;
        public const float RampLength = 58, RampRise = 24, RampAfter = 24, LaunchDuration = 1.5f, FlightDuration = 3.5f, CameraTransition = .65f;
        public const float RampLane = 2.8f, RampCollectionRadius = 1.8f, CollisionRadius = 1.65f, CollisionReturn = 1.2f, SuccessReturn = 1.5f, HitInvulnerability = .7f;
        public const int PaceWaves = 2, BehindWave = 6;
        /// <summary>Enemies arriving from behind pass this far to the side; they reach the ship too fast to dodge.</summary>
        public const float BehindClearance = 5;

        public static readonly string[] Sequences =
        {
            "TOP DOWN • LINE", "TOP DOWN • WAVE", "LEFT • UP THE MIDDLE", "RIGHT • UP THE MIDDLE",
            "LEFT & RIGHT • SCRAMBLE", "SIDES • DIVE TO THE MIDDLE", "FROM BEHIND • SPLIT & DIVE", "HIGH SPEED • DOUBLE FLANK",
        };
        private static readonly float[] Fan1 = { 0 }, Fan2 = { -.75f, .75f }, Fan4 = { -2.4f, -.8f, .8f, 2.4f };
        private static readonly float[] Fan8 = { -3.6f, -2.55f, -1.5f, -.5f, .5f, 1.5f, 2.55f, 3.6f };

        public readonly SpaceEnemy[] Enemies = new SpaceEnemy[EnemyCount];
        public readonly SpaceBullet[] Bullets = new SpaceBullet[96];
        public readonly SpacePickup[] Pickups = new SpacePickup[2];
        public readonly SpaceEnemyShot[] EnemyShots = new SpaceEnemyShot[EnemyProjectilePool];
        public bool Active { get; private set; }
        public SpacePhase Phase { get; private set; }
        public float Elapsed { get; private set; }
        public float PhaseTime { get; private set; }
        public int Sequence { get; private set; }
        public float SequenceTime { get; private set; }
        public int Spawned { get; private set; }
        public int Cleared { get; private set; }
        public int Kills { get; private set; }
        public int Score { get; private set; }
        public float PlayerX { get; set; }
        public int Fire { get; private set; } = 1;
        public int Bonus { get; private set; }
        public float BonusTime { get; private set; }
        public bool Collision { get; private set; }
        public bool Completed { get; private set; }
        public bool Demo { get; set; }
        public int Level { get; private set; } = 4;
        public int Hits { get; private set; }
        public float HitFlash { get; private set; }
        private float invulnerability, enemyFireCooldown, cooldown;
        private readonly Func<float> random;

        public SpaceBattle(Func<float> random) { this.random = random; }

        public SpaceDifficulty Difficulty => new SpaceDifficulty(Level);
        public bool CanShoot => !float.IsInfinity(Difficulty.FireInterval);
        public bool Armored => Sequence >= 5;
        public bool ArmoredWarning => Phase == SpacePhase.Battle && Armored && Fire < 8;
        public string SequenceName => Sequences[Mathf.Clamp(Sequence, 0, Sequences.Length - 1)];

        public static float FormationX(float x)
        {
            var m = Mathf.Abs(x);
            return m <= 14 ? x : Mathf.Sign(x) * Mathf.Min(18, 14 + (m - 14) * .75f);
        }

        public static float Heading(float dx, float dz, float previous = Mathf.PI)
        {
            if (Mathf.Sqrt(dx * dx + dz * dz) < .001f) return previous;
            var heading = Mathf.Atan2(-dx, -dz);
            return Mathf.Abs(heading) < .0001f ? 0 : heading <= -Mathf.PI + .0001f ? Mathf.PI : heading;
        }

        public static bool ShotHitsPlayer(float playerX, float x, float z, float px, float pz)
        {
            var delta = z - pz;
            var t = Mathf.Abs(delta) < .0001f ? 0 : Mathf.Clamp01((PlayerZ - pz) / delta);
            return Mathf.Abs(px + (x - px) * t - playerX) < 1.05f && Mathf.Abs(pz + delta * t - PlayerZ) < 1.3f;
        }

        public static bool BulletHitsEnemy(Vector2 start, Vector2 end, Vector2 enemyStart, Vector2 enemyEnd)
        {
            var x = start.x - enemyStart.x; var z = start.y - enemyStart.y;
            var dx = end.x - enemyEnd.x - x; var dz = end.y - enemyEnd.y - z;
            const float ax = 1.35f * 1.35f, az = 2.2f * 2.2f;
            var denominator = dx * dx / ax + dz * dz / az;
            var t = denominator > 0 ? Mathf.Clamp01(-(x * dx / ax + z * dz / az) / denominator) : 0;
            return Mathf.Abs(x + dx * t) < 1.35f && Mathf.Abs(z + dz * t) < 2.2f;
        }

        public static bool EnemyCollision(float playerX, float x, float z, float px, float pz)
        {
            var delta = z - pz;
            var t = Mathf.Abs(delta) < .0001f ? 0 : Mathf.Clamp01((PlayerZ - pz) / delta);
            return Mathf.Abs(px + (x - px) * t - playerX) < CollisionRadius && Mathf.Abs(pz + delta * t - PlayerZ) < 2.1f;
        }

        public static float RampHeight(float world, float at)
        {
            var progress = (world - at) / RampLength;
            if (progress <= 0 || progress > 1) return 0;
            if (progress <= .45f) return -Mathf.Sin(progress / .45f * Mathf.PI / 2) * 4.5f;
            var rise = (progress - .45f) / .55f;
            return -4.5f + 4.5f * rise + RampRise * rise * rise * rise;
        }

        public static float FlightHeight(float world, float end)
        {
            var progress = (world - end) / RampAfter;
            return progress >= 0 && progress < 1 ? RampRise * (1 - progress) * (1 - progress) : 0;
        }

        public struct LaunchMotion { public float Progress, Height, Forward, X, Pitch, TrackDrop; }
        public static LaunchMotion Launch(float time, float lane)
        {
            var progress = Mathf.Clamp01(time / LaunchDuration);
            var departure = TunnelBreaker.Smooth(Mathf.Min(1, progress / .35f));
            var ascent = TunnelBreaker.Smooth(Mathf.Max(0, (progress - .35f) / .65f));
            var drop = TunnelBreaker.Smooth((progress - .2f) / .45f);
            return new LaunchMotion
            {
                Progress = progress, Height = departure * 3 + ascent * 32, Forward = departure * 8,
                X = departure >= 1 ? 0 : lane * (1 - departure), Pitch = departure * .2f + ascent * (Mathf.PI / 2 - .2f), TrackDrop = drop * 65,
            };
        }

        public static Vector3 ReturnMotion(float progress, bool failed)
        {
            var amount = Mathf.Clamp01(progress); var remaining = 1 - amount;
            return new Vector3(8 * remaining * remaining, failed ? amount * Mathf.PI * 4 : 0, failed ? 0 : -remaining * .25f);
        }

        public static float FlightIntensity(float time) { var p = Mathf.Clamp01((time - 2.2f) / 1.3f); return 1 - p * p * (3 - 2 * p) * .75f; }
        public static float CombatIntensity(float time) { var p = Mathf.Clamp01(time / 1.2f); return .25f - p * p * (3 - 2 * p) * .13f; }
        public static float CameraBlend(float time) => TunnelBreaker.Smooth(time / CameraTransition);

        public static Vector2 Position(int sequence, int index, float age, float target, float variation = 0, float accuracy = .78f)
        {
            var p = Formation(sequence, index, age + variation * .12f, target, accuracy);
            return new Vector2(FormationX(p.x + variation * (.75f + sequence * .1f)), p.y + variation * (2.4f + sequence * .3f));
        }

        private static Vector2 Loop(float t, float start, int side, float radius = 3.8f)
        {
            var p = (t - start) / 1.3f;
            if (p < 0 || p > 1) return Vector2.zero;
            var angle = p * Mathf.PI * 2;
            return new Vector2(Mathf.Sin(angle) * radius * side, (1 - Mathf.Cos(angle)) * radius * .65f);
        }

        private static Vector2 Attack(float t, float start, float x, float z, float speed, float target, float accuracy)
        {
            var p = Mathf.Clamp01((t - start) * speed);
            return new Vector2(x + (target - x) * p * accuracy, z + (PlayerZ + 10 - z) * p);
        }

        private static Vector2 Formation(int sequence, int index, float age, float target, float accuracy)
        {
            var side = index % 2 == 0 ? -1 : 1; var lane = (index - 4.5f) * 3.8f; var t = Mathf.Max(0, age);
            switch (sequence)
            {
                case 0: return new Vector2(lane, -55 + t * 9);
                case 1:
                {
                    var turn = index % 3 == 0 ? Loop(t, 1.2f, side) : Vector2.zero;
                    return new Vector2(lane + Mathf.Sin(t * 2.3f + index * .6f) * 2.2f + turn.x, -55 + t * 9 + turn.y);
                }
                case 2:
                case 3:
                {
                    var entry = sequence == 2 ? -1 : 1; var p = Mathf.Clamp01(t / 2.4f);
                    if (t < 2.4f) return new Vector2(entry * 21 + (lane * .75f - entry * 21) * p, -10 - index % 3 * 11 - p * 8);
                    return new Vector2(lane * .75f + Mathf.Sin((t - 2.4f) * 2) * 1.2f, -18 - index % 3 * 11 - (t - 2.4f) * 12);
                }
                case 4:
                {
                    var p = Mathf.Clamp01(t / 2.4f); var end = side * (3 + index % 5 * 2.4f);
                    if (t < 2.4f) return new Vector2(side * 21 + (lane * .6f - side * 21) * p, -48 + p * 29 + index % 3 * 4.5f);
                    var q = Mathf.Clamp01((t - 2.4f) / 1.5f); var turn = index % 2 == 0 ? Loop(t, 3, side, 3.2f) : Vector2.zero;
                    return new Vector2(lane * .6f + (end - lane * .6f) * q + turn.x, -19 + index % 3 * 4.5f + (t - 2.4f) * 11 + turn.y);
                }
                case 5:
                {
                    var p = Mathf.Clamp01(t / 2.2f); var x = side * 21 + (lane * .6f - side * 21) * p;
                    if (t < 2.2f) return new Vector2(x, -45 + index % 5 * 6 + p * 18);
                    var position = Attack(t, 2.2f, lane * .6f, -27 + index % 5 * 6, .4f, target, accuracy);
                    return position + (index % 3 == 1 ? Loop(t, 2.4f, side, 3) : Vector2.zero);
                }
                case 6:
                {
                    if (t < 2.5f) return new Vector2(lane * .9f, 24 - t * 28);
                    var p = Mathf.Clamp01((t - 2.5f) / 1.1f); var x = lane * .9f + side * 10 * p;
                    if (t < 3.6f) return new Vector2(x, -46 + p * 9);
                    return Attack(t, 3.6f, lane * .9f + side * 10, -37, .36f, target, accuracy);
                }
                default:
                {
                    if (t < 1.8f) return new Vector2(lane * .85f, -65 + t * 28);
                    if (t < 3) return new Vector2(lane * .85f + side * (t - 1.8f) * 10, -14.6f + (t - 1.8f) * 5);
                    var position = Attack(t, 3, lane * .85f + side * 12, -8.6f, .42f, target, accuracy);
                    return position + (index % 3 == 2 ? Loop(t, 3.1f, side, 3) : Vector2.zero);
                }
            }
        }

        public void Reset(){Active=false;}

        public void Start(int fire, int level)
        {
            Active = true; Level = level; Phase = SpacePhase.Launch;
            Elapsed = PhaseTime = SequenceTime = 0; Sequence = Spawned = Cleared = Kills = Score = 0; PlayerX = 0; cooldown = 0;
            Fire = Mathf.Clamp(fire, 1, 8); Bonus = 0; BonusTime = 0; Collision = Completed = false; Hits = 0; HitFlash = 0;
            invulnerability = enemyFireCooldown = 0;
            for (var i = 0; i < Enemies.Length; i++) Enemies[i] = new SpaceEnemy { Jitter = random() * 2 - 1, Heading = Mathf.PI };
            for (var i = 0; i < Bullets.Length; i++) Bullets[i] = default;
            for (var i = 0; i < EnemyShots.Length; i++) EnemyShots[i] = default;
            for (var i = 0; i < Pickups.Length; i++) Pickups[i] = new SpacePickup { Active = true, Big = i == 1, X = i == 0 ? -2.2f : 2.2f, Z = -20 - i * 18 };
        }

        public void Abort()
        {
            if (!Active || Phase == SpacePhase.Return) return;
            Collision = true; Phase = SpacePhase.Return; PhaseTime = 0; ClearCombat();
        }

        private void ClearCombat()
        {
            for (var i = 0; i < Enemies.Length; i++) Enemies[i].Active = false;
            for (var i = 0; i < Bullets.Length; i++) Bullets[i].Active = false;
            for (var i = 0; i < EnemyShots.Length; i++) EnemyShots[i].Active = false;
        }

        private static float PassOffset(float x, float player)
        {
            var gap = x - player;
            if (Mathf.Abs(gap) >= BehindClearance) return 0;
            var side = gap < 0 ? -1 : 1;
            if (Mathf.Abs(player + side * BehindClearance) > Limit) side = -side;
            return player + side * BehindClearance - x;
        }

        private static float[] Fan(int fire) => fire >= 8 ? Fan8 : fire >= 4 ? Fan4 : fire >= 2 ? Fan2 : Fan1;

        /// <summary>Steer is -1..1 (left..right).</summary>
        public SpaceEvents Step(float dt, float steer, bool shoot)
        {
            var e = new SpaceEvents();
            if (!Active) return e;
            Elapsed += dt; PhaseTime += dt;
            BonusTime = Mathf.Max(0, BonusTime - dt); HitFlash = Mathf.Max(0, HitFlash - dt);
            invulnerability = Mathf.Max(0, invulnerability - dt); enemyFireCooldown = Mathf.Max(0, enemyFireCooldown - dt);
            PlayerX = Mathf.Clamp(PlayerX + Mathf.Clamp(steer, -1, 1) * Speed * dt, -Limit, Limit);
            cooldown = Mathf.Max(0, cooldown - dt);
            switch (Phase)
            {
                case SpacePhase.Launch:
                    if (PhaseTime >= LaunchDuration) { Phase = SpacePhase.Flight; PhaseTime = 0; PlayerX = 0; }
                    break;
                case SpacePhase.Flight:
                    for (var i = 0; i < Pickups.Length; i++)
                    {
                        var p = Pickups[i];
                        if (!p.Active) continue;
                        p.Z += dt * 19;
                        if (p.Z >= PlayerZ - 4 && p.Z <= PlayerZ + 4 && Mathf.Abs(p.X - PlayerX) < (p.Big ? 4.2f : 2.4f))
                        {
                            p.Active = false; var power = p.Big ? 2 : 1;
                            Fire = Mathf.Min(8, Fire * (1 << power)); e.Pickup = true; e.PickupPower = power;
                        }
                        else if (p.Z > PlayerZ + 5) p.Active = false;
                        Pickups[i] = p;
                    }
                    if (PhaseTime >= FlightDuration) { Phase = SpacePhase.Battle; PhaseTime = 0; SequenceTime = 0; Spawned = 0; }
                    break;
                case SpacePhase.Battle:
                    if (BattleStep(dt, shoot, ref e)) return e;
                    break;
                default:
                    if (PhaseTime >= (Collision ? CollisionReturn : SuccessReturn)) { Active = false; e.Done = true; }
                    break;
            }
            return e;
        }

        private bool BattleStep(float dt, bool shoot, ref SpaceEvents e)
        {
            var d = SpaceDifficulty.ForSequence(Level, Sequence);
            SequenceTime += dt;
            while (Spawned < EnemyCount && SequenceTime >= Spawned * d.SpawnInterval + .28f)
            {
                var enemy = Enemies[Spawned];
                enemy.Active = true; enemy.Age = 0; enemy.Index = Spawned; enemy.Variant = Spawned % 3; enemy.Target = PlayerX; enemy.Shot = false;
                enemy.FireTimer = .375f + random() * .4f;
                var position = Position(Sequence, enemy.Index, 0, enemy.Target, enemy.Jitter, d.Accuracy);
                var ahead = Position(Sequence, enemy.Index, .05f, enemy.Target, enemy.Jitter, d.Accuracy);
                enemy.X = enemy.PreviousX = position.x; enemy.Z = enemy.PreviousZ = position.y;
                enemy.Heading = Heading(ahead.x - position.x, ahead.y - position.y);
                enemy.Pass = Sequence == BehindWave ? PassOffset(position.x, PlayerX) : 0;
                enemy.X = enemy.PreviousX = position.x + enemy.Pass;
                Enemies[Spawned] = enemy; Spawned++;
            }
            var basic = Difficulty;
            for (var i = 0; i < Enemies.Length; i++)
            {
                var enemy = Enemies[i];
                if (!enemy.Active) continue;
                enemy.PreviousX = enemy.X; enemy.PreviousZ = enemy.Z;
                enemy.Age += dt * d.Pace;
                if (enemy.Age >= 2.2f && enemy.Age - dt * d.Pace < 2.2f) enemy.Target = PlayerX;
                else if (enemy.Age > 2.2f && d.Tracking > 0) enemy.Target += (PlayerX - enemy.Target) * (1 - Mathf.Exp(-dt * d.Tracking));
                var position = Position(Sequence, enemy.Index, enemy.Age, enemy.Target, enemy.Jitter, d.Accuracy);
                // The sideways pass eases away once the enemy is well ahead of the ship.
                enemy.X = position.x + enemy.Pass * (1 - Mathf.Clamp01((enemy.Age - 1) / 1.5f)); enemy.Z = position.y;
                enemy.Heading = Heading(enemy.X - enemy.PreviousX, enemy.Z - enemy.PreviousZ, enemy.Heading);
                if (!Demo && EnemyCollision(PlayerX, enemy.X, enemy.Z, enemy.PreviousX, enemy.PreviousZ))
                {
                    Enemies[i] = enemy; Collision = true; Phase = SpacePhase.Return; PhaseTime = 0; e.Collision = true; ClearCombat(); return true;
                }
                if (enemy.Z > 27 || Sequence >= 2 && Sequence <= 3 && enemy.Z < -65 || enemy.Age > 10) enemy.Active = false;
                if (enemy.Active && CanShoot && enemy.Z > -48 && enemy.Z < 22)
                {
                    enemy.FireTimer -= dt;
                    if (enemy.FireTimer <= 0 && enemyFireCooldown <= 0)
                    {
                        var slot = -1;
                        for (var s = 0; s < EnemyShots.Length && slot < 0; s++) if (!EnemyShots[s].Active) slot = s;
                        if (slot >= 0)
                        {
                            var target = PlayerX + (random() - .5f) * basic.Spread * 2;
                            var dx = target - enemy.X; var dy = Mathf.Abs(PlayerZ - enemy.Z) < 4 ? 4 : PlayerZ - enemy.Z;
                            var length = Mathf.Sqrt(dx * dx + dy * dy); if (length <= 0) length = 1;
                            EnemyShots[slot] = new SpaceEnemyShot { Active = true, X = enemy.X, Z = enemy.Z, Vx = dx / length * d.ProjectileSpeed, Vz = dy / length * d.ProjectileSpeed };
                            enemyFireCooldown = basic.FireGap; e.EnemyShot = true;
                        }
                        enemy.FireTimer = d.FireInterval * (.8f + random() * .4f);
                    }
                }
                Enemies[i] = enemy;
            }
            if (shoot && cooldown <= 0)
            {
                cooldown = ShotCooldown; e.Shot = true;
                foreach (var offset in Fan(Fire))
                {
                    var slot = -1;
                    for (var s = 0; s < Bullets.Length && slot < 0; s++) if (!Bullets[s].Active) slot = s;
                    if (slot < 0) break;
                    Bullets[slot] = new SpaceBullet { Active = true, X = PlayerX + offset, Z = PlayerZ - 2, Vx = offset * .55f };
                }
            }
            for (var b = 0; b < Bullets.Length; b++)
            {
                var bullet = Bullets[b];
                if (!bullet.Active) continue;
                var start = new Vector2(bullet.X, bullet.Z);
                bullet.X += bullet.Vx * dt; bullet.Z -= ShotSpeed * dt;
                if (bullet.Z < -72 || Mathf.Abs(bullet.X) > 24) bullet.Active = false;
                for (var i = 0; i < Enemies.Length && bullet.Active; i++)
                {
                    var enemy = Enemies[i];
                    if (!enemy.Active) continue;
                    if (!BulletHitsEnemy(start, new Vector2(bullet.X, bullet.Z), new Vector2(enemy.PreviousX, enemy.PreviousZ), new Vector2(enemy.X, enemy.Z))) continue;
                    bullet.Active = false;
                    if (Armored && Fire < 8) continue;
                    enemy.Active = false; enemy.Shot = true; Kills++; Score += EnemyScore; e.Kill = true; Enemies[i] = enemy;
                }
                Bullets[b] = bullet;
            }
            for (var s = 0; s < EnemyShots.Length; s++)
            {
                var shot = EnemyShots[s];
                if (!shot.Active) continue;
                var px = shot.X; var pz = shot.Z;
                shot.X += shot.Vx * dt; shot.Z += shot.Vz * dt;
                if (shot.Z > 30 || shot.Z < -75 || Mathf.Abs(shot.X) > 24) { shot.Active = false; EnemyShots[s] = shot; continue; }
                if (!Demo && invulnerability <= 0 && ShotHitsPlayer(PlayerX, shot.X, shot.Z, px, pz))
                {
                    shot.Active = false; Hits = Mathf.Min(MaxHits, Hits + 1); HitFlash = .25f; invulnerability = HitInvulnerability; e.Hit = true;
                    EnemyShots[s] = shot;
                    if (Hits >= MaxHits) { Collision = true; Phase = SpacePhase.Return; PhaseTime = 0; e.Collision = true; ClearCombat(); return true; }
                }
                EnemyShots[s] = shot;
            }
            var anyActive = false;
            for (var i = 0; i < Enemies.Length; i++) anyActive |= Enemies[i].Active;
            if (Spawned == EnemyCount && !anyActive)
            {
                var clear = true;
                for (var i = 0; i < Enemies.Length; i++) clear &= Enemies[i].Shot;
                if (clear) { Cleared++; Score += SequenceBonus; Bonus = SequenceBonus; e.Bonus = SequenceBonus; BonusTime = 2; }
                if (Sequence == Sequences.Length - 1)
                {
                    Completed = true;
                    if (Cleared == Sequences.Length) { Score += PerfectBonus; Bonus = PerfectBonus; e.Bonus = PerfectBonus; BonusTime = 2.5f; }
                    Phase = SpacePhase.Return; PhaseTime = 0;
                    for (var s = 0; s < EnemyShots.Length; s++) EnemyShots[s].Active = false;
                }
                else
                {
                    Sequence++; SequenceTime = -.5f - Sequence * .08f; Spawned = 0;
                    for (var i = 0; i < Enemies.Length; i++) { Enemies[i].Shot = false; Enemies[i].Jitter = random() * 2 - 1; }
                }
            }
            return false;
        }

        /// <summary>Demo autopilot from demo.ts: returns steer (-1..1) and whether to shoot.</summary>
        public float DemoSteer(out bool shoot)
        {
            shoot = false;
            if (Phase == SpacePhase.Launch || Phase == SpacePhase.Return) return 0;
            float target = 0;
            if (Phase == SpacePhase.Flight)
            {
                var best = -1;
                for (var i = 0; i < Pickups.Length; i++) if (Pickups[i].Active && Pickups[i].Z < PlayerZ + 4 && (best < 0 || Pickups[i].Z > Pickups[best].Z)) best = i;
                target = best >= 0 ? Pickups[best].X : 0;
            }
            else
            {
                var danger = -1;
                for (var s = 0; s < EnemyShots.Length; s++)
                {
                    var shot = EnemyShots[s];
                    if (shot.Active && shot.Z < PlayerZ + 2 && shot.Z > PlayerZ - 15 && Mathf.Abs(shot.X - PlayerX) < 3 && (danger < 0 || shot.Z > EnemyShots[danger].Z)) danger = s;
                }
                var contact = -1;
                for (var i = 0; i < Enemies.Length && contact < 0; i++)
                {
                    var en = Enemies[i];
                    if (en.Active && en.Z > PlayerZ - 8 && en.Z < PlayerZ + 5 && Mathf.Abs(en.X - PlayerX) < 2.5f) contact = i;
                }
                if (danger >= 0 || contact >= 0)
                {
                    var x = danger >= 0 ? EnemyShots[danger].X : Enemies[contact].X; var dodge = danger >= 0 ? 5 : 4;
                    target = x >= PlayerX ? PlayerX - dodge : PlayerX + dodge;
                    if (Mathf.Abs(target) > Limit) target = -Mathf.Sign(target) * (Limit - 1);
                }
                else
                {
                    var best = -1;
                    for (var i = 0; i < Enemies.Length; i++)
                    {
                        var en = Enemies[i];
                        if (!en.Active || en.Z >= PlayerZ + 8) continue;
                        if (best < 0) { best = i; continue; }
                        var a = Mathf.Abs(en.Z - PlayerZ); var b = Mathf.Abs(Enemies[best].Z - PlayerZ);
                        if (a < b || Mathf.Approximately(a, b) && Mathf.Abs(en.X - PlayerX) < Mathf.Abs(Enemies[best].X - PlayerX)) best = i;
                    }
                    if (best >= 0) target = Enemies[best].X;
                }
                if (Phase == SpacePhase.Battle && !(Armored && Fire < 8))
                {
                    var spread = Fire >= 8 ? 5 : Fire >= 4 ? 3 : Fire >= 2 ? 1.8f : 1.3f;
                    for (var i = 0; i < Enemies.Length && !shoot; i++)
                    {
                        var en = Enemies[i];
                        shoot = en.Active && en.Z < PlayerZ - 2 && en.Z > -72 && Mathf.Abs(en.X - PlayerX) < spread;
                    }
                }
            }
            var delta = target - PlayerX;
            return delta < -.5f ? -1 : delta > .5f ? 1 : 0;
        }
    }
}
