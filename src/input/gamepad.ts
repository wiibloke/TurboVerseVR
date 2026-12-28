import { emptyControls } from '../game/model.ts';
import type { RemoteMenuAction } from './remote.ts';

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

export class GamepadControls {
  readonly controls = emptyControls();
  kind: GamepadKind | undefined;
  private previous = new Set<string>();

  poll(
    pads: readonly (Pad | null)[],
    menu: boolean,
  ): (RemoteMenuAction | 'camera')[] {
    const active = pads.filter(
      (pad): pad is Pad => !!pad && pad.connected !== false,
    );
    const selected =
      active.find((pad) => gamepadKind(pad) !== 'standard') ?? active[0];
    this.kind = selected ? gamepadKind(selected) : undefined;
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
      const main = xr ? 4 : 0;
      const camera = xr ? 5 : 2;
      const rightX = pad.axes[2] ?? 0;
      const rightY = pad.axes[3] ?? 0;
      controls.left ||= rightX < -threshold;
      controls.right ||= rightX > threshold;
      if (Math.abs(rightY) > threshold) controls.vertical = rightY;
      controls.accelerate ||= xr
        ? hand !== 'right' && held(pad, 0)
        : held(pad, 6);
      controls.brake ||= xr ? hand === 'right' && held(pad, 0) : held(pad, 7);
      if (xr && !hand) {
        controls.accelerate ||= held(pad, 6);
        controls.brake ||= held(pad, 7);
      }
      controls.shoot ||= held(pad, main);
      if (held(pad, main)) edges.add(`${index}:main`);
      if (held(pad, camera)) edges.add(`${index}:camera`);
      if (held(pad, 9)) edges.add(`${index}:start`);
      if (held(pad, 8)) edges.add(`${index}:back`);
      if (menu) {
        const leftX = pad.axes[0] ?? 0;
        const leftY = pad.axes[1] ?? 0;
        if (held(pad, 12) || leftY < -threshold) edges.add(`${index}:up`);
        if (held(pad, 13) || leftY > threshold) edges.add(`${index}:down`);
        if (held(pad, 14) || leftX < -threshold) edges.add(`${index}:left`);
        if (held(pad, 15) || leftX > threshold) edges.add(`${index}:right`);
      }
    }
    Object.assign(this.controls, controls);
    if (controls.vertical === undefined) delete this.controls.vertical;
    const events: (RemoteMenuAction | 'camera')[] = [];
    for (const key of edges) {
      if (this.previous.has(key)) continue;
      const action = key.split(':')[1]!;
      if (action === 'camera') events.push('camera');
      else if (action === 'start' || action === 'back') events.push('back');
      else if (menu && action === 'main') events.push('select');
      else if (menu && ['up', 'down', 'left', 'right'].includes(action))
        events.push(action as RemoteMenuAction);
    }
    this.previous = edges;
    return events;
  }
}
