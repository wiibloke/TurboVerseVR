export type SteerAssist = 'off' | 'low' | 'medium' | 'high';
export type AccelerationAssist = SteerAssist;

export const STEER_ASSIST_COOKIE = 'turboVerseLiteSteerAssist';
export const DEFAULT_STEER_ASSIST: SteerAssist = 'low';
export const ACCELERATION_ASSIST_COOKIE = 'turboVerseLiteAccelerationAssist';
export const DEFAULT_ACCELERATION_ASSIST: AccelerationAssist = 'low';

export function readAccelerationAssist(
  value: string | undefined,
): AccelerationAssist {
  return value === 'off' || value === 'medium' || value === 'high'
    ? value
    : DEFAULT_ACCELERATION_ASSIST;
}

export function accelerationAssistSettings(assist: AccelerationAssist) {
  return {
    off: { coast: 0, gears: false },
    low: { coast: 13, gears: false },
    medium: { coast: 25, gears: false },
    high: { coast: 43, gears: true },
  }[assist];
}

export function readSteerAssist(value: string | undefined): SteerAssist {
  return value === 'off' || value === 'medium' || value === 'high'
    ? value
    : DEFAULT_STEER_ASSIST;
}

const settings = {
  off: { drift: 1.65, edge: 1, recovery: 0 },
  low: { drift: 1.43, edge: 0.85, recovery: 0.9 },
  medium: { drift: 1.21, edge: 0.8, recovery: 1.8 },
  high: { drift: 1, edge: 0.7, recovery: 2.8 },
} satisfies Record<
  SteerAssist,
  { drift: number; edge: number; recovery: number }
>;

export function steerAssistDrift(assist: SteerAssist): number {
  return settings[assist].drift;
}

export function steerAssistCorrection(
  assist: SteerAssist,
  x: number,
  boundary: number,
  direction: number,
  enabled = true,
): number {
  const { edge, recovery } = settings[assist];
  if (!enabled || recovery === 0 || boundary <= 0 || x === 0) return 0;
  const outward = Math.sign(x);
  if (direction === outward) return 0;
  const proximity = Math.min(1, Math.abs(x) / boundary);
  const strength = Math.max(0, (proximity - edge) / (1 - edge));
  return -outward * strength * recovery * (direction === 0 ? 1 : 0.4);
}
