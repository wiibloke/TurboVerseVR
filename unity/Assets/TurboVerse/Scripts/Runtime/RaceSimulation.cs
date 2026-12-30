using System;
using UnityEngine;

namespace TurboVerse
{
    public enum WorldKind
    {
        Real,
        SciFi
    }

    public readonly struct RaceInput
    {
        public readonly float Steering;
        public readonly bool Accelerate;
        public readonly bool Brake;
        public readonly bool Fire;

        public RaceInput(float steering, bool accelerate, bool brake, bool fire)
        {
            Steering = Mathf.Clamp(steering, -1f, 1f);
            Accelerate = accelerate;
            Brake = brake;
            Fire = fire;
        }
    }

    public sealed class RaceSimulation
    {
        public const int LevelCount = 20;
        public const float RaceDuration = 180f;
        public const float RoadWidth = 16f;

        public int Level { get; private set; } = 1;
        public float Distance { get; private set; }
        public float Elapsed { get; private set; }
        public float Speed { get; private set; } = 25f;
        public float Lateral { get; private set; }
        public int Score { get; private set; }
        public int Damage { get; private set; }
        public int FireMultiplier { get; private set; } = 1;
        public bool Finished { get; private set; }
        public WorldKind World { get; private set; } = WorldKind.Real;

        public void Start(int level)
        {
            Level = Mathf.Clamp(level, 1, LevelCount);
            Distance = 0f;
            Elapsed = 0f;
            Speed = 25f;
            Lateral = 0f;
            Score = 0;
            Damage = 0;
            FireMultiplier = 1;
            Finished = false;
            World = WorldKind.Real;
        }

        public void SetWorld(WorldKind world)
        {
            World = world;
        }

        public void Step(float deltaTime, RaceInput input)
        {
            if (Finished)
                return;

            deltaTime = Mathf.Clamp(deltaTime, 0f, 0.05f);
            Elapsed = Mathf.Min(RaceDuration, Elapsed + deltaTime);
            var target = input.Brake ? 13f : input.Accelerate ? 43f : 25f;
            var rate = target > Speed ? 16f : 26f;
            Speed = Mathf.MoveTowards(Speed, target, rate * deltaTime);
            Lateral = Mathf.Clamp(Lateral + input.Steering * 11f * deltaTime, -RoadWidth * 0.5f + 1f, RoadWidth * 0.5f - 1f);
            Distance += Speed * 0.5525f * deltaTime;
            Score += Mathf.FloorToInt(Speed * 0.5525f * deltaTime * 3f);
            Finished = Elapsed >= RaceDuration;
        }

        public void ApplyDamage(int amount)
        {
            Damage = Mathf.Clamp(Damage + Mathf.Max(0, amount), 0, 100);
        }

        public void Repair(int amount)
        {
            Damage = Mathf.Clamp(Damage - Mathf.Max(0, amount), 0, 100);
        }

        public void AddPickup(int points, int fire = 0)
        {
            Score += Mathf.Max(0, points);
            FireMultiplier = Mathf.Clamp(FireMultiplier + Mathf.Max(0, fire), 1, 8);
        }
    }
}
