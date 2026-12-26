import type { Environment } from '../config/game.ts';

export const WORLD_TRANSITION_DURATION = 0.45;
const REDUCED_TRANSITION_DURATION = 0.2;

export class WorldTransition {
  private age = WORLD_TRANSITION_DURATION;
  private duration = WORLD_TRANSITION_DURATION;
  private reduced = false;
  private environment: Environment = 'real';

  get active(): boolean {
    return this.age < this.duration;
  }

  get progress(): number {
    return this.age / this.duration;
  }

  get color(): number {
    return this.environment === 'sci-fi' ? 0x70eaff : 0xffc36d;
  }

  get scale(): number {
    return this.reduced ? 2.5 : 2 + this.progress * 5;
  }

  get opacity(): number {
    return (this.reduced ? 0.35 : 0.65) * (1 - this.progress) ** 2;
  }

  start(environment: Environment, reducedMotion = false): void {
    this.environment = environment;
    this.reduced = reducedMotion;
    this.duration = reducedMotion
      ? REDUCED_TRANSITION_DURATION
      : WORLD_TRANSITION_DURATION;
    this.age = 0;
  }

  update(dt: number): void {
    if (this.active)
      this.age = Math.min(this.duration, this.age + Math.max(0, dt));
  }
}
