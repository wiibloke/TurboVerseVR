import {
  DEFAULT_ACCELERATION_ASSIST,
  DEFAULT_STEER_ASSIST,
  type AccelerationAssist,
  type SteerAssist,
} from '../game/assist.ts';
import { Matrix4, Vector3 } from 'three';

export type NativeHandedness = 'right' | 'left';
export type NativeGraphics = 'performance' | 'balanced' | 'high';
export type NativeCamera = 1 | 2;
export type NativeRefresh = 72 | 90 | 120;

export interface NativeSettings {
  handedness: NativeHandedness;
  comfort: boolean;
  haptics: boolean;
  acceleration: AccelerationAssist;
  steering: SteerAssist;
  camera: NativeCamera;
  music: number;
  effects: number;
  graphics: NativeGraphics;
  refresh: NativeRefresh;
}

export const DEFAULT_NATIVE_SETTINGS: NativeSettings = {
  handedness: 'right',
  comfort: true,
  haptics: true,
  acceleration: DEFAULT_ACCELERATION_ASSIST,
  steering: DEFAULT_STEER_ASSIST,
  camera: 1,
  music: 75,
  effects: 75,
  graphics: 'high',
  refresh: 120,
};

export const NATIVE_SETTINGS_KEY = 'turboVerseVRSettings';

function volume(value: unknown, fallback: number): number {
  return typeof value === 'number' && Number.isFinite(value)
    ? Math.max(0, Math.min(100, Math.round(value / 25) * 25))
    : fallback;
}

function assist(value: unknown, fallback: SteerAssist): SteerAssist {
  return value === 'off' ||
    value === 'low' ||
    value === 'medium' ||
    value === 'high'
    ? value
    : fallback;
}

export function readNativeSettings(value: string | null): NativeSettings {
  if (!value) return { ...DEFAULT_NATIVE_SETTINGS };
  try {
    const parsed: unknown = JSON.parse(value);
    if (!parsed || typeof parsed !== 'object')
      return { ...DEFAULT_NATIVE_SETTINGS };
    const data = parsed as Record<string, unknown>;
    return {
      handedness: data.handedness === 'left' ? 'left' : 'right',
      comfort:
        typeof data.comfort === 'boolean'
          ? data.comfort
          : DEFAULT_NATIVE_SETTINGS.comfort,
      haptics:
        typeof data.haptics === 'boolean'
          ? data.haptics
          : DEFAULT_NATIVE_SETTINGS.haptics,
      acceleration: assist(
        data.acceleration,
        DEFAULT_NATIVE_SETTINGS.acceleration,
      ),
      steering: assist(data.steering, DEFAULT_NATIVE_SETTINGS.steering),
      camera: data.camera === 2 ? 2 : 1,
      music: volume(data.music, DEFAULT_NATIVE_SETTINGS.music),
      effects: volume(data.effects, DEFAULT_NATIVE_SETTINGS.effects),
      graphics:
        data.graphics === 'performance' || data.graphics === 'balanced'
          ? data.questPreferencesVersion === 2 ||
            data.graphics === 'performance'
            ? data.graphics
            : 'high'
          : 'high',
      refresh:
        data.refresh === 72
          ? 72
          : data.refresh === 90 && data.questPreferencesVersion === 2
            ? 90
            : 120,
    };
  } catch {
    return { ...DEFAULT_NATIVE_SETTINGS };
  }
}

export function cycleNativeSetting<K extends keyof NativeSettings>(
  settings: NativeSettings,
  key: K,
): NativeSettings {
  const values: { [P in keyof NativeSettings]: readonly NativeSettings[P][] } =
    {
      handedness: ['right', 'left'],
      comfort: [false, true],
      haptics: [false, true],
      acceleration: ['off', 'low', 'medium', 'high'],
      steering: ['off', 'low', 'medium', 'high'],
      camera: [1, 2],
      music: [0, 25, 50, 75, 100],
      effects: [0, 25, 50, 75, 100],
      graphics: ['performance', 'balanced', 'high'],
      refresh: [72, 90, 120],
    };
  const options = values[key];
  const index = options.indexOf(settings[key]);
  return { ...settings, [key]: options[(index + 1) % options.length]! };
}

export function nativeRefreshRates(
  supported?: readonly number[],
): NativeRefresh[] {
  return ([72, 90, 120] as const).filter(
    (rate) => !supported || supported.includes(rate),
  );
}

export function nativeRefreshTarget(
  preferred: NativeRefresh,
  supported?: readonly number[],
): NativeRefresh {
  if (!supported || supported.includes(preferred)) return preferred;
  return (
    ([120, 90, 72] as const).find((rate) => supported.includes(rate)) ??
    preferred
  );
}

export function nativeComfortOpacity(
  enabled: boolean,
  speed: number,
  turbo: number,
  space: boolean,
): number {
  if (!enabled) return 0;
  return Math.min(
    0.42,
    (space ? 0.2 : 0) + Math.max(0, speed - 3) * 0.055 + turbo * 0.22,
  );
}

export function nativeRecenterYaw(
  x: number,
  y: number,
  z: number,
  w: number,
): number {
  return -Math.atan2(2 * (w * y + x * z), 1 - 2 * (y * y + z * z));
}

export function nativeCenteredMatrix(camera: Matrix4): Matrix4 {
  const position = new Vector3().setFromMatrixPosition(camera);
  const forward = new Vector3(0, 0, -1).transformDirection(camera);
  const yaw = Math.atan2(-forward.x, -forward.z);
  return new Matrix4().makeRotationY(yaw).setPosition(position);
}

export function nativeHudMatrix(camera: Matrix4): Matrix4 {
  const position = new Vector3().setFromMatrixPosition(camera);
  const forward = new Vector3(0, 0, -1).transformDirection(camera);
  return new Matrix4()
    .lookAt(position, position.clone().add(forward), new Vector3(0, 1, 0))
    .setPosition(position);
}

export function nativeRaceHudMatrix(
  mode: 'classic' | 'immersive',
  center: Matrix4 | undefined,
  rig: Matrix4,
): Matrix4 {
  return mode === 'classic' ? (center ?? new Matrix4()) : nativeHudMatrix(rig);
}
