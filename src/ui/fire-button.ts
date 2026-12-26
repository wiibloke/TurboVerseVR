import { fireOffsets } from '../game/model.ts';

export function fireButtonState(multiplier: number, locked = false) {
  const offsets = fireOffsets(multiplier);
  const count = offsets.length;
  return {
    count,
    offsets,
    label: `Fire, ×${count} firepower${locked && count === 8 ? ', locked' : ''}`,
    locked: locked && count === 8,
  };
}

export function renderTouchFire(
  button: HTMLButtonElement,
  multiplier: number,
  locked = false,
): void {
  const state = fireButtonState(multiplier, locked);
  const bullets = button.querySelector<SVGGElement>('#touch-fire-bullets');
  const tier = button.querySelector<HTMLElement>('#touch-fire-tier');
  const changed =
    button.dataset.tier !== String(state.count) ||
    button.dataset.locked !== String(state.locked);
  if (changed || (bullets && !bullets.childElementCount)) {
    button.dataset.tier = String(state.count);
    button.dataset.locked = String(state.locked);
    button.setAttribute('aria-label', state.label);
    button.title = state.label;
    if (tier) tier.textContent = `×${state.count}`;
    if (bullets) {
      const namespace = 'http://www.w3.org/2000/svg';
      const shapes = state.offsets.map((offset) => {
        const group = document.createElementNS(namespace, 'g');
        const x = 24 + offset * 8;
        const y = 23 - Math.abs(offset) * 1.5;
        group.setAttribute(
          'transform',
          `translate(${x} ${y}) rotate(${offset * 6})`,
        );
        const bullet = document.createElementNS(namespace, 'path');
        bullet.setAttribute('d', 'M-2-6Q-2-9 0-9Q2-9 2-6V4Q2 7 0 7Q-2 7-2 4Z');
        bullet.setAttribute('class', 'shoot-bullet');
        const trail = document.createElementNS(namespace, 'path');
        trail.setAttribute('d', 'M0 9V13');
        trail.setAttribute('class', 'shoot-trail');
        group.append(bullet, trail);
        return group;
      });
      bullets.replaceChildren(...shapes);
    }
  }
}
