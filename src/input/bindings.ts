import type { Layout } from '../config/game.ts';
import type { GamepadKind } from './gamepad.ts';
import type { RemoteOrientation } from './remote.ts';

export type BindingMode = 'keyboard' | 'remote' | 'gamepad';
export type BindingAction =
  | 'accelerate'
  | 'brake'
  | 'left'
  | 'right'
  | 'shoot'
  | 'camera'
  | 'pause'
  | 'select';
export type Bindings = Record<
  BindingMode,
  Partial<Record<BindingAction, string>>
>;

export const BINDINGS_COOKIE = 'turboVerseLiteBindings';
export const BINDING_ACTIONS: readonly BindingAction[] = [
  'accelerate',
  'brake',
  'left',
  'right',
  'shoot',
  'camera',
  'pause',
  'select',
];

export function readBindings(value?: string): Bindings {
  const result: Bindings = { keyboard: {}, remote: {}, gamepad: {} };
  if (!value) return result;
  try {
    const parsed: unknown = JSON.parse(value);
    if (!parsed || typeof parsed !== 'object') return result;
    for (const mode of ['keyboard', 'remote', 'gamepad'] as const) {
      const source = (parsed as Record<string, unknown>)[mode];
      if (!source || typeof source !== 'object') continue;
      for (const action of BINDING_ACTIONS) {
        const input = (source as Record<string, unknown>)[action];
        if (
          typeof input === 'string' &&
          input.length < 60 &&
          (mode !== 'gamepad' ||
            /^(button:\d+|axis:\d+:(negative|positive))$/.test(input))
        )
          result[mode][action] = input;
      }
    }
  } catch {
    return result;
  }
  return result;
}

export function defaultBindings(
  mode: BindingMode,
  layout: Layout = 'arrows',
  orientation: RemoteOrientation = 'left',
  kind?: GamepadKind,
): Record<BindingAction, string> {
  if (mode === 'keyboard')
    return {
      accelerate: layout === 'arrows' ? 'ArrowUp' : 'KeyQ',
      brake: layout === 'arrows' ? 'ArrowDown' : 'KeyA',
      left: layout === 'arrows' ? 'ArrowLeft' : 'KeyO',
      right: layout === 'arrows' ? 'ArrowRight' : 'KeyP',
      shoot: 'Space',
      camera: 'KeyC',
      pause: 'Escape',
      select: 'Enter',
    };
  if (mode === 'remote') {
    const movement =
      orientation === 'left'
        ? {
            accelerate: 'ArrowRight',
            brake: 'ArrowLeft',
            left: 'ArrowUp',
            right: 'ArrowDown',
          }
        : orientation === 'right'
          ? {
              accelerate: 'ArrowLeft',
              brake: 'ArrowRight',
              left: 'ArrowDown',
              right: 'ArrowUp',
            }
          : {
              accelerate: 'ArrowUp',
              brake: 'ArrowDown',
              left: 'ArrowLeft',
              right: 'ArrowRight',
            };
    return {
      ...movement,
      shoot: 'PlayPause',
      camera: '',
      pause: 'Back',
      select: 'Select',
    };
  }
  const xr = kind === 'meta-quest';
  return {
    accelerate: xr ? 'button:0' : 'button:4',
    brake: xr ? 'button:0' : 'button:5',
    left: xr ? 'axis:2:negative' : 'axis:0:negative',
    right: xr ? 'axis:2:positive' : 'axis:0:positive',
    shoot: xr ? 'button:4' : 'button:0',
    camera: xr ? 'button:5' : 'button:2',
    pause: 'button:9',
    select: xr ? 'button:4' : 'button:0',
  };
}

export function effectiveBindings(
  mode: BindingMode,
  saved: Bindings,
  layout?: Layout,
  orientation?: RemoteOrientation,
  kind?: GamepadKind,
): Record<BindingAction, string> {
  return {
    ...defaultBindings(mode, layout, orientation, kind),
    ...saved[mode],
  };
}

export function assignBinding(
  saved: Bindings,
  mode: BindingMode,
  action: BindingAction,
  input: string,
  defaults: Record<BindingAction, string>,
): Bindings {
  const values = { ...saved[mode] };
  const previous = values[action] ?? defaults[action];
  for (const other of BINDING_ACTIONS) {
    if (
      other === action ||
      (other === 'select' && action === 'shoot') ||
      (other === 'shoot' && action === 'select')
    )
      continue;
    if ((values[other] ?? defaults[other]) === input) {
      values[other] = previous;
    }
  }
  values[action] = input;
  return { ...saved, [mode]: values };
}

export function bindingLabel(
  mode: BindingMode,
  value: string,
  kind?: GamepadKind,
): string {
  if (!value) return '—';
  if (mode === 'gamepad') {
    if (value.startsWith('axis:')) {
      const [, axis, direction] = value.split(':');
      const stick =
        kind === 'meta-quest'
          ? 'THUMBSTICK'
          : axis === '0' || axis === '1'
            ? 'LEFT STICK'
            : 'RIGHT STICK';
      return `${stick} ${axis === '1' || axis === '3' ? (direction === 'negative' ? '↑' : '↓') : direction === 'negative' ? '←' : '→'}`;
    }
    const index = Number(value.slice(7));
    const labels =
      kind === 'playstation'
        ? [
            'CROSS',
            'CIRCLE',
            'SQUARE',
            'TRIANGLE',
            'L1',
            'R1',
            'L2',
            'R2',
            'SHARE',
            'OPTIONS',
            'L3',
            'R3',
            '↑',
            '↓',
            '←',
            '→',
          ]
        : kind === 'meta-quest'
          ? [
              'TRIGGER',
              'GRIP',
              'THUMBSTICK',
              'MENU',
              'A / X',
              'B / Y',
              'L TRIGGER',
              'R TRIGGER',
              'BACK',
              'START',
            ]
          : [
              'A',
              'B',
              'X',
              'Y',
              'LB',
              'RB',
              'LT',
              'RT',
              'BACK',
              'START',
              'LS',
              'RS',
              '↑',
              '↓',
              '←',
              '→',
            ];
    return labels[index] ?? `BUTTON ${index + 1}`;
  }
  const labels: Record<string, string> = {
    ArrowUp: '↑',
    ArrowDown: '↓',
    ArrowLeft: '←',
    ArrowRight: '→',
    Space: 'SPACE',
    Escape: 'ESC',
    Enter: 'ENTER',
    Select: 'SELECT',
    PlayPause: 'PLAY/PAUSE',
    Back: 'BACK',
  };
  return (
    labels[value] ??
    (value.startsWith('Key')
      ? value.slice(3)
      : value.startsWith('Digit')
        ? value.slice(5)
        : value)
  );
}

export function gamepadInputs(
  pads: readonly ({
    connected?: boolean;
    buttons: readonly { pressed: boolean; value?: number }[];
    axes: readonly number[];
  } | null)[],
): Set<string> {
  const inputs = new Set<string>();
  for (const pad of pads) {
    if (!pad || pad.connected === false) continue;
    for (const [index, button] of pad.buttons.entries())
      if (button.pressed || (button.value ?? 0) > 0.5)
        inputs.add(`button:${index}`);
    for (const [index, value] of pad.axes.entries())
      if (Math.abs(value) > 0.65)
        inputs.add(`axis:${index}:${value < 0 ? 'negative' : 'positive'}`);
  }
  return inputs;
}
