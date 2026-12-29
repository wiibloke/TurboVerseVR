import { emptyControls, type Controls } from '../game/model.ts';
import { DEFAULT_NATIVE_SETTINGS, type NativeSettings } from './settings.ts';
import type { Matrix4 } from 'three';

export type PlayMode = 'classic' | 'immersive';
export type NativeScreen =
  | 'home'
  | 'levels'
  | 'level-preview'
  | 'loading'
  | 'race'
  | 'pause'
  | 'result'
  | 'settings'
  | 'scores';
export type NativeAction =
  | 'race'
  | 'levels'
  | 'settings'
  | 'scores'
  | 'assist'
  | 'steering'
  | 'handedness'
  | 'comfort'
  | 'haptics'
  | 'music'
  | 'effects'
  | 'graphics'
  | 'refresh'
  | 'recenter'
  | 'reset-settings'
  | 'settings-next'
  | 'classic'
  | 'immersive'
  | 'resume'
  | 'home'
  | 'previous'
  | 'next'
  | 'camera'
  | 'unlock-levels'
  | 'preview-race'
  | 'preview-demo'
  | 'preview-back'
  | `level:${number}`;

export interface NativeButton {
  action: NativeAction;
  label: string;
  x: number;
  y: number;
  width: number;
  height: number;
  disabled?: boolean;
  thumbnail?: number;
}

export interface NativeInputSource {
  handedness: string;
  gamepad?:
    | {
        axes: readonly number[];
        buttons: readonly { pressed: boolean; value?: number }[];
        hapticActuators?: readonly {
          pulse(value: number, duration: number): Promise<boolean> | boolean;
        }[];
        vibrationActuator?: {
          playEffect(
            type: string,
            options: { duration: number; strongMagnitude: number },
          ): Promise<unknown>;
        };
      }
    | undefined;
}

export function nativeButtons(
  screen: NativeScreen,
  mode: PlayMode,
  page: number,
  unlocked: number,
  result?: 'retry' | 'next' | 'restart',
  settings: NativeSettings = DEFAULT_NATIVE_SETTINGS,
  allowAll = false,
): NativeButton[] {
  if (screen === 'loading') return [];
  const button = (
    action: NativeAction,
    label: string,
    x: number,
    y: number,
    width = 280,
    disabled = false,
    height = 70,
  ): NativeButton => ({
    action,
    label,
    x,
    y,
    width,
    height,
    disabled,
  });
  if (screen === 'levels')
    return [
      ...Array.from({ length: 5 }, (_, index) => {
        const level = page * 5 + index + 1;
        const x = index % 2 === 0 ? 110 : 522;
        const y = 260 + Math.floor(index / 2) * 120;
        return {
          ...button(
            `level:${level}`,
            `LEVEL ${level}`,
            x,
            y,
            392,
            level > unlocked && !allowAll,
            108,
          ),
          thumbnail: level,
        };
      }),
      button(
        'unlock-levels',
        allowAll ? 'ALL LEVELS: ON' : 'ALL LEVELS: OFF',
        522,
        500,
        392,
        false,
        108,
      ),
      button('previous', 'PREVIOUS', 100, 650, 240, page === 0, 60),
      button('home', 'BACK', 392, 650, 240, false, 60),
      button('next', 'NEXT', 684, 650, 240, page === 3, 60),
    ];
  if (screen === 'level-preview')
    return [
      button('preview-race', 'RACE', 110, 650, 240, false, 60),
      button('preview-demo', 'PREVIEW', 392, 650, 240, false, 60),
      button('preview-back', 'BACK', 674, 650, 240, false, 60),
    ];
  if (screen === 'settings') {
    const row = (
      action: NativeAction,
      label: string,
      index: number,
      disabled = false,
    ) => button(action, label, 160, 260 + index * 70, 704, disabled, 60);
    return [
      ...(page === 0
        ? [
            row(
              'handedness',
              `DOMINANT HAND: ${settings.handedness.toUpperCase()}`,
              0,
            ),
            row(
              'comfort',
              `COMFORT VIGNETTE: ${settings.comfort ? 'ON' : 'OFF'}`,
              1,
            ),
            row(
              'haptics',
              `CONTROLLER VIBRATION: ${settings.haptics ? 'ON' : 'OFF'}`,
              2,
            ),
            row(
              'assist',
              `ACCELERATION ASSIST: ${settings.acceleration.toUpperCase()}`,
              3,
            ),
            row(
              'steering',
              `STEERING ASSIST: ${settings.steering.toUpperCase()}`,
              4,
            ),
            row(
              'camera',
              mode === 'classic'
                ? 'CAMERA: CLASSIC SCREEN'
                : `CAMERA: ${settings.camera === 1 ? 'CHASE' : 'COCKPIT'}`,
              5,
              mode === 'classic',
            ),
          ]
        : [
            row('music', `MUSIC VOLUME: ${settings.music}%`, 0),
            row('effects', `EFFECTS VOLUME: ${settings.effects}%`, 1),
            row('graphics', `GRAPHICS: ${settings.graphics.toUpperCase()}`, 2),
            row('recenter', 'RECENTER VIEW', 3),
            row('reset-settings', 'RESET QUEST SETTINGS', 4),
            row('refresh', `REFRESH TARGET: ${settings.refresh} HZ`, 5),
          ]),
      button('home', 'BACK', 160, 680, 300, false, 45),
      button(
        'settings-next',
        page === 0 ? 'AUDIO / DISPLAY' : 'CONTROLS / COMFORT',
        564,
        680,
        300,
        false,
        45,
      ),
    ];
  }
  if (screen === 'scores') return [button('home', 'BACK', 260, 640, 504)];
  const modes = [
    button('classic', 'CLASSIC ARCADE', 175, 550, 320),
    button('immersive', 'IMMERSIVE VR', 529, 550, 320),
  ];
  for (const entry of modes)
    if (entry.action === mode) entry.label = `> ${entry.label} <`;
  if (screen === 'pause')
    return [
      button('resume', 'RESUME RACE', 260, 260, 504),
      button('settings', 'QUEST SETTINGS', 260, 350, 504),
      button('home', 'EXIT RACE', 260, 440, 504),
      ...modes,
    ];
  if (screen === 'result')
    return [
      button(
        'race',
        result === 'retry'
          ? 'RETRY LEVEL'
          : result === 'next'
            ? 'NEXT LEVEL'
            : 'RESTART CAMPAIGN',
        260,
        300,
        504,
      ),
      button('home', 'MAIN MENU', 260, 400, 504),
      ...modes,
    ];
  return [
    button('race', 'RACE', 260, 260, 504),
    button('levels', 'SELECT LEVEL', 260, 340, 504),
    button('settings', 'SETTINGS', 260, 420, 504),
    button('scores', 'LEADERBOARD', 260, 500, 504),
    button(
      'classic',
      mode === 'classic' ? '> CLASSIC ARCADE <' : 'CLASSIC ARCADE',
      175,
      590,
      320,
    ),
    button(
      'immersive',
      mode === 'immersive' ? '> IMMERSIVE VR <' : 'IMMERSIVE VR',
      529,
      590,
      320,
    ),
  ];
}

export function nativeButtonAt(
  buttons: readonly NativeButton[],
  x: number,
  y: number,
): NativeButton | undefined {
  return buttons.find(
    (button) =>
      !button.disabled &&
      x >= button.x &&
      x <= button.x + button.width &&
      y >= button.y &&
      y <= button.y + button.height,
  );
}

export function nativeControls(
  sources: readonly NativeInputSource[],
  previous: ReadonlySet<string>,
  handedness: 'right' | 'left' = 'right',
): {
  controls: Controls;
  edges: Set<string>;
  held: Set<string>;
  menu: number;
} {
  const controls = emptyControls();
  const held = new Set<string>();
  let menu = 0;
  for (const source of sources) {
    const gamepad = source.gamepad;
    if (!gamepad) continue;
    const hand = source.handedness === 'left' ? 'left' : 'right';
    const pressed = (index: number) =>
      !!gamepad.buttons[index]?.pressed ||
      (gamepad.buttons[index]?.value ?? 0) > 0.6;
    const axis = (index: number) =>
      gamepad.axes[index] ??
      (index >= 2 ? gamepad.axes[index - 2] : undefined) ??
      0;
    const x = axis(2);
    const y = axis(3);
    const steeringHand = handedness === 'right' ? 'left' : 'right';
    if (hand === steeringHand) {
      controls.left ||= x < -0.3;
      controls.right ||= x > 0.3;
      if (Math.abs(y) > 0.3) controls.vertical = y;
      controls.accelerate ||= pressed(0);
    } else {
      controls.brake ||= pressed(0);
    }

    if (Math.abs(y) > 0.65) menu = y > 0 ? 1 : -1;
    if (Math.abs(x) > 0.65) menu = x > 0 ? 1 : -1;
    if (pressed(13) || pressed(15)) menu = 1;
    if (pressed(12) || pressed(14)) menu = -1;
    controls.shoot ||= pressed(4);
    if (pressed(0)) held.add(`${hand}:select`);
    if (pressed(4)) held.add(`${hand}:a`);
    if (pressed(5)) held.add(`${hand}:camera`);
    if (pressed(7) || pressed(8) || pressed(9)) held.add(`${hand}:menu`);
  }
  return {
    controls,
    held,
    edges: new Set([...held].filter((key) => !previous.has(key))),
    menu,
  };
}

export function nativeHaptics(
  sources: readonly NativeInputSource[],
  strength: number,
  duration: number,
): void {
  for (const source of sources) {
    const gamepad = source.gamepad;
    if (!gamepad) continue;
    const actuator = gamepad.hapticActuators?.[0];
    const vibration = gamepad.vibrationActuator;
    try {
      if (vibration)
        void vibration
          .playEffect('dual-rumble', { duration, strongMagnitude: strength })
          .catch((error: unknown) =>
            console.warn('Controller vibration unavailable:', error),
          );
      else if (actuator) {
        const result = actuator.pulse(strength, duration);
        if (result instanceof Promise)
          void result.catch((error: unknown) =>
            console.warn('Controller vibration unavailable:', error),
          );
      }
    } catch (error) {
      console.warn('Controller vibration unavailable:', error);
    }
  }
}

export function nativeLevelPage(level: number): number {
  return Math.max(0, Math.min(3, Math.floor((level - 1) / 5)));
}

export function nativeMenuAnchor(
  current: Matrix4 | undefined,
  previous: NativeScreen,
  screen: NativeScreen,
  camera: Matrix4,
): Matrix4 | undefined {
  if (screen === 'race') return undefined;
  if (current && previous !== 'race') return current;
  return camera.clone();
}

export function clearNativeEvents(model: { events: unknown[] }): void {
  model.events.length = 0;
}

export interface NativeScore {
  score: number;
  level: number;
}

export function readNativeScores(value: string | null): NativeScore[] {
  if (!value) return [];
  try {
    const parsed: unknown = JSON.parse(value);
    if (!Array.isArray(parsed)) return [];
    return parsed
      .filter(
        (entry): entry is NativeScore =>
          typeof entry === 'object' &&
          entry !== null &&
          typeof entry.score === 'number' &&
          Number.isFinite(entry.score) &&
          typeof entry.level === 'number' &&
          Number.isInteger(entry.level) &&
          entry.level >= 1 &&
          entry.level <= 20,
      )
      .slice(0, 5);
  } catch {
    return [];
  }
}

export function recordNativeScore(
  scores: readonly NativeScore[],
  score: number,
  level: number,
): NativeScore[] {
  if (
    !Number.isFinite(score) ||
    score <= 0 ||
    !Number.isInteger(level) ||
    level < 1 ||
    level > 20
  )
    return [...scores];
  return [...scores, { score, level }]
    .sort((a, b) => b.score - a.score)
    .slice(0, 5);
}
