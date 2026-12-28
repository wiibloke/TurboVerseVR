export function moveGamepadCursor(
  x: number,
  y: number,
  dx: number,
  dy: number,
  dt: number,
  width: number,
  height: number,
): { x: number; y: number } {
  const dead = (value: number) =>
    Math.abs(value) < 0.2
      ? 0
      : (Math.sign(value) * (Math.abs(value) - 0.2)) / 0.8;
  return {
    x: Math.max(0, Math.min(width - 1, x + dead(dx) * 700 * dt)),
    y: Math.max(0, Math.min(height - 1, y + dead(dy) * 700 * dt)),
  };
}

export class GamepadCursor {
  active = false;
  hovered: HTMLElement | undefined;
  private x = 0;
  private y = 0;
  private readonly root: HTMLElement;
  private readonly cursor: HTMLElement;

  constructor(root: HTMLElement, cursor: HTMLElement) {
    this.root = root;
    this.cursor = cursor;
  }

  hide(): void {
    this.active = false;
    this.hovered = undefined;
    this.cursor.hidden = true;
  }

  update(dx: number, dy: number, dt: number): void {
    if (Math.abs(dx) < 0.2 && Math.abs(dy) < 0.2) return;
    const rect = this.root.getBoundingClientRect();
    if (!this.active) {
      const focused = document.activeElement;
      if (
        focused instanceof HTMLElement &&
        focused !== document.body &&
        this.root.contains(focused)
      ) {
        const bounds = focused.getBoundingClientRect();
        this.x = bounds.left - rect.left + bounds.width / 2;
        this.y = bounds.top - rect.top + bounds.height / 2;
      } else {
        this.x = rect.width / 2;
        this.y = rect.height / 2;
      }
      this.active = true;
    }
    const position = moveGamepadCursor(
      this.x,
      this.y,
      dx,
      dy,
      dt,
      rect.width,
      rect.height,
    );
    this.x = position.x;
    this.y = position.y;
    this.cursor.hidden = false;
    this.cursor.style.left = `${this.x}px`;
    this.cursor.style.top = `${this.y}px`;
    const hit = document.elementFromPoint(
      rect.left + this.x,
      rect.top + this.y,
    );
    const target = hit?.closest<HTMLElement>(
      'button:not(:disabled), input:not(:disabled), select:not(:disabled), [tabindex="0"]',
    );
    this.hovered =
      target && this.root.contains(target) && target.getClientRects().length
        ? target
        : undefined;
    if (this.hovered && document.activeElement !== this.hovered) {
      this.hovered.focus({ preventScroll: true });
      this.hovered.scrollIntoView({ block: 'nearest', inline: 'nearest' });
    }
  }
}
