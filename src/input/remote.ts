import { emptyControls, type Controls } from '../game/model.ts';
import { isEscapeKey } from './keyboard.ts';
import { defaultBindings, type BindingAction } from './bindings.ts';

export type RemoteOrientation = 'left' | 'right' | 'upright';
export type RemoteMenuAction =
  'left' | 'right' | 'up' | 'down' | 'select' | 'back';
export const REMOTE_ORIENTATION_COOKIE = 'turboVerseLiteRemoteOrientation';

export function remoteRangeStep(action: RemoteMenuAction): -1 | 1 | undefined {
  return action === 'left' ? -1 : action === 'right' ? 1 : undefined;
}

export function menuGridIndex(
  items: readonly { x: number; y: number }[],
  current: number,
  action: RemoteMenuAction,
): number | undefined {
  const from = items[current];
  if (!from || action === 'select' || action === 'back') return undefined;
  const horizontal = action === 'left' || action === 'right';
  const direction = action === 'left' || action === 'up' ? -1 : 1;
  let best: { index: number; score: number } | undefined;
  for (const [index, item] of items.entries()) {
    if (index === current) continue;
    const primary =
      (horizontal ? item.x - from.x : item.y - from.y) * direction;
    const cross = Math.abs(horizontal ? item.y - from.y : item.x - from.x);
    if (primary <= 1) continue;
    const score = primary + cross * 3;
    if (!best || score < best.score) best = { index, score };
  }
  return best?.index;
}

export function menuInitials(
  value: string,
  position: number,
  action: 'up' | 'down',
): { value: string; position: number } {
  const alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789';
  const characters = Array.from(
    { length: 3 },
    (_, index) => value[index] ?? 'A',
  );
  const index = Math.max(0, Math.min(2, position));
  const character = value[index];
  const current = character ? alphabet.indexOf(character.toUpperCase()) : -1;
  const next =
    (current < 0
      ? action === 'up'
        ? 0
        : alphabet.length - 1
      : current + (action === 'up' ? 1 : -1) + alphabet.length) %
    alphabet.length;
  characters[index] = alphabet[next]!;
  return { value: characters.join(''), position: index };
}

const directions = {
  ArrowUp: 'up',
  ArrowDown: 'down',
  ArrowLeft: 'left',
  ArrowRight: 'right',
} as const;

export function readRemoteOrientation(
  value: string | undefined,
): RemoteOrientation {
  return value === 'right' || value === 'upright' ? value : 'left';
}

export function remoteKey(
  event: Pick<KeyboardEvent, 'key' | 'code' | 'keyCode'>,
): string {
  if (event.code in directions) return event.code;
  const key = event.key;
  if (key === 'Up' || key === 'Down' || key === 'Left' || key === 'Right')
    return `Arrow${key}`;
  if (key in directions) return key;
  if (
    /play|pause/i.test(key) ||
    event.keyCode === 179 ||
    key === ' ' ||
    event.code === 'Space'
  )
    return 'PlayPause';
  if (key === 'Enter' || key === 'Select' || event.keyCode === 13)
    return 'Select';
  if (
    /back|escape/i.test(key) ||
    event.keyCode === 4 ||
    event.keyCode === 27 ||
    event.keyCode === 461
  )
    return 'Back';
  if (event.keyCode === 37) return 'ArrowLeft';
  if (event.keyCode === 38) return 'ArrowUp';
  if (event.keyCode === 39) return 'ArrowRight';
  if (event.keyCode === 40) return 'ArrowDown';
  return '';
}

export function remoteDirection(
  key: string,
  orientation: RemoteOrientation,
): 'left' | 'right' | 'up' | 'down' | undefined {
  const direction = directions[key as keyof typeof directions];
  if (!direction || orientation === 'upright') return direction;
  if (orientation === 'left')
    return ({ up: 'left', down: 'right', left: 'down', right: 'up' } as const)[
      direction
    ];
  return ({ up: 'right', down: 'left', left: 'up', right: 'down' } as const)[
    direction
  ];
}

export function remoteAction(
  key: string,
  orientation: RemoteOrientation,
): keyof Controls | undefined {
  if (key === 'PlayPause' || key === 'Select') return 'shoot';
  const direction = remoteDirection(key, orientation);
  return direction === 'up'
    ? 'accelerate'
    : direction === 'down'
      ? 'brake'
      : direction;
}

export function remoteKeys(
  orientation: RemoteOrientation,
): Record<keyof Controls, string> {
  const keys = ['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'];
  const action = (name: keyof Controls) =>
    keys
      .find((key) => remoteAction(key, orientation) === name)
      ?.replace('Arrow', '') ?? '';
  return {
    accelerate: action('accelerate'),
    brake: action('brake'),
    left: action('left'),
    right: action('right'),
    shoot: 'PLAY/PAUSE',
    vertical: '',
  };
}

export class RemoteControls {
  readonly controls = emptyControls();
  enabled = false;
  active = false;
  orientation: RemoteOrientation = 'left';
  bindings: Record<BindingAction, string> | undefined;
  onCamera: (() => void) | undefined;
  private readonly down = new Set<string>();
  private readonly menu: (action: RemoteMenuAction) => void;

  constructor(menu: (action: RemoteMenuAction) => void) {
    this.menu = menu;
    window.addEventListener('keydown', this.keydown);
    window.addEventListener('keyup', this.keyup);
    window.addEventListener('blur', this.clear);
    document.addEventListener('visibilitychange', this.visibility);
  }

  clear = (): void => {
    this.down.clear();
    this.sync();
  };

  dispose(): void {
    window.removeEventListener('keydown', this.keydown);
    window.removeEventListener('keyup', this.keyup);
    window.removeEventListener('blur', this.clear);
    document.removeEventListener('visibilitychange', this.visibility);
  }

  private keydown = (event: KeyboardEvent): void => {
    if (!this.enabled || isEscapeKey(event)) return;
    const key = remoteKey(event) || event.code || event.key;
    if (!key) return;
    const bindings =
      this.bindings ?? defaultBindings('remote', undefined, this.orientation);
    const action = (Object.keys(bindings) as BindingAction[]).find(
      (item) => bindings[item] === key,
    );
    if (action === 'camera' || action === 'pause' || action === 'select') {
      event.preventDefault();
      if (!event.repeat) {
        if (action === 'camera') this.onCamera?.();
        if (action === 'pause') this.menu('back');
        if (action === 'select' && !this.active) this.menu('select');
      }
      if (action === 'select' && this.active) {
        this.down.add(key);
        this.sync();
      }
      return;
    }
    if (this.active) {
      if (!action && key !== 'Back') return;
      event.preventDefault();
      if (key === 'Back') {
        if (!event.repeat) this.menu('back');
        return;
      }
      this.down.add(key);
      this.sync();
      return;
    }
    if (
      key === 'Back' ||
      key === 'Select' ||
      key === 'PlayPause' ||
      key in directions
    ) {
      event.preventDefault();
      if (event.repeat) return;
      if (key === 'Back') this.menu('back');
      else if (key === 'Select' || key === 'PlayPause') this.menu('select');
      else {
        const direction = remoteDirection(key, this.orientation);
        if (direction) this.menu(direction);
      }
    }
  };

  private keyup = (event: KeyboardEvent): void => {
    if (!this.enabled || isEscapeKey(event)) return;
    const key = remoteKey(event) || event.code || event.key;
    if (!key) return;
    const bindings =
      this.bindings ?? defaultBindings('remote', undefined, this.orientation);
    if (
      this.active &&
      (Object.values(bindings).includes(key) || key === 'Back')
    )
      event.preventDefault();
    this.down.delete(key);
    this.sync();
  };

  private visibility = (): void => {
    if (document.hidden) this.clear();
  };

  private sync(): void {
    const bindings =
      this.bindings ?? defaultBindings('remote', undefined, this.orientation);
    const actions = new Set(
      (Object.keys(bindings) as BindingAction[]).filter((action) =>
        this.down.has(bindings[action]),
      ),
    );
    this.controls.left = actions.has('left');
    this.controls.right = actions.has('right');
    this.controls.accelerate = actions.has('accelerate');
    this.controls.brake = actions.has('brake');
    this.controls.shoot =
      actions.has('shoot') ||
      (actions.has('select') &&
        this.down.has(bindings.select) &&
        bindings.select === 'Select');
  }
}
