import { CONFIG, SPEED_GEARS, speedGear } from '../config/game.ts';

export function speedProgress(multiplier: number, boost = 0): number {
  const gear = speedGear(multiplier);
  const extra = Math.min(1, Math.max(0, boost));
  return Math.min(100, ((gear + extra) / (SPEED_GEARS.length - 1)) * 100);
}

export function fireProgress(
  multiplier: number,
  boosts?: readonly number[],
  locked = false,
): number {
  if (locked) return 100;
  if (boosts)
    return (
      (boosts
        .slice(-3)
        .reduce(
          (total, remaining) =>
            total + Math.min(CONFIG.fireBoostDuration, Math.max(0, remaining)),
          0,
        ) *
        100) /
      (CONFIG.fireBoostDuration * 3)
    );
  return (Math.log2(Math.min(8, Math.max(1, multiplier))) * 100) / 3;
}

export function turboProgress(remaining: number): number {
  return (
    (Math.min(CONFIG.turboDuration, Math.max(0, remaining)) * 100) /
    CONFIG.turboDuration
  );
}

export function speedometer(multiplier: number): {
  speed: number;
  angle: number;
} {
  const speed = Math.min(16, Math.max(0, multiplier));
  return { speed, angle: -120 + (speed / 16) * 240 };
}

export function nativeSpeedDisplay(multiplier: number): number {
  return Math.round(speedometer(multiplier).speed * 10);
}

export function dialAngle(value: number, max = 100): number {
  const progress = Math.min(1, Math.max(0, value / max));
  return -120 + progress * 240;
}
