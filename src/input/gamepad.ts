import { emptyControls } from '../game/model.ts';
import type { RemoteMenuAction } from './remote.ts';
import { defaultBindings, type BindingAction } from './bindings.ts';

export type GamepadKind = 'xbox' | 'playstation' | 'meta-quest' | 'standard';

export interface Pad {
  id?: string;
  mapping?: string;
  hand?: string;
  connected?: boolean;
  buttons: readonly { pressed: boolean; value?: number }[];
  axes: readonly number[];
}

export function gamepadKind(pad: Pick<Pad, 'id' | 'mapping'>): GamepadKind {
  const id = `${pad.id ?? ''} ${pad.mapping ?? ''}`;
  if (/quest|oculus|meta|xr-standard/i.test(id)) return 'meta-quest';
  if (/playstation|dualsense|dualshock|sony|054c|wireless controller/i.test(id))
    return 'playstation';
  if (/xbox|xinput|microsoft|045e/i.test(id)) return 'xbox';
  return 'standard';
}

export function gamepadLabel(kind: GamepadKind): string {
  return kind === 'meta-quest'
    ? 'Meta Quest'
    : kind === 'playstation'
      ? 'PlayStation'
      : kind === 'xbox'
        ? 'Xbox / Windows'
        : 'Gamepad';
}

const threshold = 0.3;
const held = (pad: Pad, index: number) =>
  !!pad.buttons[index] &&
  (pad.buttons[index]!.pressed || (pad.buttons[index]!.value ?? 0) > 0.5);

function metaHand(pad: Pad): 'left' | 'right' | undefined {
  if (pad.hand === 'left' || pad.hand === 'right') return pad.hand;
  if (/\bleft\b/i.test(pad.id ?? '')) return 'left';
  if (/\bright\b/i.test(pad.id ?? '')) return 'right';
  return undefined;
}

function gamepadHeld(pad: Pad, input: string, xr: boolean): boolean {
  if (input.startsWith('button:')) return held(pad, Number(input.slice(7)));
  const [, axisValue, direction] = input.split(':');
  let axis = Number(axisValue);
  if (xr && (axis === 2 || axis === 3) && pad.axes[axis] === undefined)
    axis -= 2;
  const value = pad.axes[axis] ?? 0;
  return direction === 'negative' ? value < -threshold : value > threshold;
}

export class GamepadControls {
  readonly controls = emptyControls();
  kind: GamepadKind | undefined;
  bindings: Record<BindingAction, string> | undefined;
  pointer = { x: 0, y: 0 };
  private previous = new Set<string>();
  private repeats = new Map<string, number>();

  poll(
    pads: readonly (Pad | null)[],
    menu: boolean,
    now = Date.now(),
  ): (RemoteMenuAction | 'camera')[] {
    const active = pads.filter(
      (pad): pad is Pad => !!pad && pad.connected !== false,
    );
    const selected =
      active.find((pad) => gamepadKind(pad) !== 'standard') ?? active[0];
    this.kind = selected ? gamepadKind(selected) : undefined;
    const selectedXR = !!selected && gamepadKind(selected) === 'meta-quest';
    const left = selected
      ? {
          x:
            (selectedXR
              ? (selected.axes[2] ?? selected.axes[0])
              : selected.axes[0]) ?? 0,
          y:
            (selectedXR
              ? (selected.axes[3] ?? selected.axes[1])
              : selected.axes[1]) ?? 0,
        }
      : { x: 0, y: 0 };
    const right =
      selected && !selectedXR
        ? { x: selected.axes[2] ?? 0, y: selected.axes[3] ?? 0 }
        : { x: 0, y: 0 };
    this.pointer =
      Math.abs(right.x) > 0.2 || Math.abs(right.y) > 0.2 ? right : left;
    const controls = emptyControls();
    const edges = new Set<string>();
    for (const [index, pad] of active.entries()) {
      const kind = gamepadKind(pad);
      const meta = kind === 'meta-quest';
      const xr =
        meta &&
        (pad.mapping === 'xr-standard' ||
          /touch|quest|oculus|meta/i.test(pad.id ?? ''));
      const hand = metaHand(pad);
      const bindings =
        this.bindings ?? defaultBindings('gamepad', undefined, undefined, kind);
      const y = (xr ? (pad.axes[3] ?? pad.axes[1]) : pad.axes[1]) ?? 0;
      const active = (action: BindingAction) => {
        const input = bindings[action];
        if (!input) return false;
        if (xr && input === 'button:0') {
          if (action === 'accelerate' && hand === 'right') return false;
          if (action === 'brake' && hand !== 'right')
            return !hand && held(pad, 7);
        }
        return gamepadHeld(pad, input, xr);
      };
      controls.left ||= active('left');
      controls.right ||= active('right');
      if (
        Math.abs(y) > threshold &&
        bindings.left === (xr ? 'axis:2:negative' : 'axis:0:negative') &&
        bindings.right === (xr ? 'axis:2:positive' : 'axis:0:positive')
      )
        controls.vertical = y;
      controls.accelerate ||= active('accelerate');
      controls.brake ||= active('brake');
      if (xr && !hand && bindings.accelerate === 'button:0')
        controls.accelerate ||= held(pad, 6);
      controls.shoot ||= active('shoot');
      if (active('select')) edges.add(`${index}:select`);
      if (
        menu &&
        held(pad, 11) &&
        !Object.values(bindings).includes('button:11')
      )
        edges.add(`${index}:select`);
      if (active('camera')) edges.add(`${index}:camera`);
      if (active('pause')) edges.add(`${index}:back`);
      if (held(pad, 8) && !Object.values(bindings).includes('button:8'))
        edges.add(`${index}:back`);
      if (menu) {
        if (held(pad, 12)) edges.add(`${index}:up`);
        if (held(pad, 13)) edges.add(`${index}:down`);
        if (held(pad, 14)) edges.add(`${index}:left`);
        if (held(pad, 15)) edges.add(`${index}:right`);
      }
    }
    Object.assign(this.controls, controls);
    if (controls.vertical === undefined) delete this.controls.vertical;
    const events: (RemoteMenuAction | 'camera')[] = [];
    for (const key of edges) {
      const action = key.split(':')[1]!;
      const direction = ['up', 'down', 'left', 'right'].includes(action);
      if (this.previous.has(key)) {
        if (menu && direction && now >= (this.repeats.get(key) ?? Infinity)) {
          events.push(action as RemoteMenuAction);
          this.repeats.set(key, now + 130);
        }
        continue;
      }
      if (menu && direction) this.repeats.set(key, now + 350);
      if (action === 'camera') events.push('camera');
      else if (action === 'back') events.push('back');
      else if (menu && action === 'select') events.push('select');
      else if (menu && direction) events.push(action as RemoteMenuAction);
    }
    for (const key of this.repeats.keys())
      if (!edges.has(key)) this.repeats.delete(key);
    this.previous = edges;
    return events;
  }
}
