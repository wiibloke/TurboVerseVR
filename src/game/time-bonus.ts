import { CONFIG } from '../config/game.ts';

export function timeBonusSeconds(target: number, actual: number): number {
  return Math.round(target - Math.max(0, actual)) || 0;
}

export function timeBonusAnimation(seconds: number, elapsed: number) {
  const total = Math.abs(seconds);
  const duration = Math.max(1.2, Math.min(4.5, total / 20));
  const shown =
    total === 0 || elapsed >= duration
      ? total
      : Math.min(total, Math.floor((Math.max(0, elapsed) / duration) * total));
  const sign = Math.sign(seconds);
  return {
    remaining: (total - shown) * sign || 0,
    points: shown * CONFIG.timeBonusPerSecond * sign || 0,
    complete: shown === total,
  };
}

export function formatRaceClock(seconds: number): string {
  const whole = Math.ceil(Math.abs(seconds));
  return `${seconds < 0 ? '-' : ''}${Math.floor(whole / 60)}:${String(whole % 60).padStart(2, '0')}`;
}

export function formatScore(score: number): string {
  return `${score < 0 ? '-' : ''}${String(Math.abs(score)).padStart(6, '0')}`;
}
