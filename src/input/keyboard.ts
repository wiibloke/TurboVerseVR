import { emptyControls, type Controls } from '../game/model.ts';
import type { Layout } from '../config/game.ts';
import { defaultBindings, type BindingAction } from './bindings.ts';

export const KEYBOARD_LAYOUT_COOKIE = 'turboVerseLiteKeyboardLayout';

export function readKeyboardLayout(value: string | undefined): Layout {
  return value === 'qaop' ? 'qaop' : 'arrows';
}

export function keyboardKeys(layout: Layout): readonly string[] {
  return layout === 'arrows'
    ? ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown']
    : ['KeyO', 'KeyP', 'KeyQ', 'KeyA'];
}

export function isEscapeKey(
  event: Pick<KeyboardEvent, 'key' | 'code' | 'keyCode'>,
): boolean {
  return (
    event.key === 'Escape' ||
    event.key === 'Esc' ||
    event.code === 'Escape' ||
    event.keyCode === 27
  );
}

export class Keyboard {
  readonly controls = emptyControls();
  layout: Layout = 'arrows';
  enabled = true;
  menu = false;
  onCamera: (() => void) | undefined;
  onPause: (() => void) | undefined;
  onSelect: (() => void) | undefined;
  bindings: Record<BindingAction, string> | undefined;
  private readonly down = new Set<string>();

  constructor() {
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
    if (!this.enabled) return;
    const bindings = this.bindings ?? defaultBindings('keyboard', this.layout);
    const action = (Object.keys(bindings) as BindingAction[]).find(
      (item) => bindings[item] === event.code,
    );
    if (this.menu && bindings.select === event.code && event.code === 'Enter')
      return;
    if (action === 'camera' || action === 'pause' || action === 'select') {
      if (action === 'pause' && event.code === 'Escape') return;
      if (action === 'select' && event.code === 'Enter') return;
      event.preventDefault();
      if (!event.repeat) {
        if (action === 'camera') this.onCamera?.();
        if (action === 'pause') this.onPause?.();
        if (action === 'select') this.onSelect?.();
      }
      return;
    }
    if (this.isControl(event.code)) {
      event.preventDefault();
      this.down.add(event.code);
      this.sync();
    }
  };

  private keyup = (event: KeyboardEvent): void => {
    if (!this.enabled) return;
    if (this.isControl(event.code)) event.preventDefault();
    this.down.delete(event.code);
    this.sync();
  };

  private visibility = (): void => {
    if (document.hidden) this.clear();
  };

  private isControl(code: string): boolean {
    const bindings = this.bindings ?? defaultBindings('keyboard', this.layout);
    return [
      bindings.left,
      bindings.right,
      bindings.accelerate,
      bindings.brake,
      bindings.shoot,
    ].includes(code);
  }

  private sync(): void {
    const bindings = this.bindings ?? defaultBindings('keyboard', this.layout);
    this.controls.left = this.down.has(bindings.left);
    this.controls.right = this.down.has(bindings.right);
    this.controls.accelerate = this.down.has(bindings.accelerate);
    this.controls.brake = this.down.has(bindings.brake);
    this.controls.shoot = this.down.has(bindings.shoot);
  }
}

export function readControls(input: Keyboard): Controls {
  return input.controls;
}
