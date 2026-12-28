import { CONFIG } from '../config/game.ts';

export const BREAKER = {
  duration: 40,
  wall: 12,
  paddleHalf: 4,
  paddleSpeed: 14,
  paddleZ: CONFIG.playerZ - 1.8,
  funnelZ: CONFIG.playerZ - 3.5,
  carWidth: 2.1,
  carDepth: 2.8,
  carColumns: 10,
  carRows: 8,
  carScore: 10,
  rowScore: 100,
  perfectScore: 1000,
  resultDuration: 0.65,
  returnDuration: 1.1,
  roadLength: 160,
  roadCenterZ: -50,
  roadDashSpacing: 6,
  entryDuration: 1.7,
  travelDuration: 0.8,
  travelDistance: 120,
  roadBoost: 7,
  maxHits: 3,
  shotLimit: 16,
} as const;

export const BREAKER_SEQUENCES = [
  'CENTER • WARM UP',
  'LEFT & RIGHT • SWITCHBACK',
  'WAVE • SWEEP',
  'LEFT TO RIGHT • CROSSOVER',
  'THREE LANES • ZIGZAG',
  'OUTER LANES • ALTERNATE',
  'DOUBLE FLANK • RUSH',
  'HIGH SPEED • SCRAMBLE',
] as const;

export type BreakerPhase = 'ready' | 'playing' | 'won' | 'lost';
export type BreakerEnd = 'time' | 'exit' | 'hits';

export interface BreakerCar {
  x: number;
  z: number;
  row: number;
  active: boolean;
  released: boolean;
  collected: boolean;
  fired: boolean;
  capture: number;
  index: number;
  age: number;
  motion: boolean;
  vx: number;
  pull: number;
}

export interface BreakerShot {
  x: number;
  z: number;
  vx: number;
  vz: number;
  active: boolean;
}

export interface BreakerEvent {
  launch: boolean;
  car: boolean;
  row: boolean;
  miss: boolean;
  done: boolean;
  release: boolean;
  hit: boolean;
  shot: boolean;
}

function clamp(value: number, min: number, max: number): number {
  return Math.max(min, Math.min(max, value));
}

export function breakerTravelMotion(progress: number): number {
  const t = clamp(progress, 0, 1);
  return t * t * (3 - 2 * t);
}

export function breakerChaseFraming(height: number) {
  return {
    y: height + CONFIG.tunnelCameraHeight,
    z: CONFIG.tunnelCameraDistance,
    lookY: height + 1,
  };
}

export function breakerPortal(
  direction: 'entry' | 'return' | undefined,
  progress: number,
): { z: number; opacity: number } | undefined {
  if (!direction) return undefined;
  const t = clamp(progress, 0, 1);
  const entry = direction === 'entry';
  const motion = breakerTravelMotion((t - (entry ? 0.08 : 0.04)) / 0.85);
  const opacity =
    breakerTravelMotion(t / 0.16) * (1 - breakerTravelMotion((t - 0.9) / 0.1));
  if (opacity <= 0) return undefined;
  return { z: entry ? -70 + motion * 82 : 12 - motion * 82, opacity };
}

export function breakerTransition(
  direction: 'entry' | 'return' | undefined,
  progress: number,
  active = false,
): { reveal: number; camera: number } {
  if (active) return { reveal: 1, camera: 1 };
  if (!direction) return { reveal: 0, camera: 0 };
  const t = clamp(progress, 0, 1);
  if (direction === 'entry') {
    return {
      reveal: breakerTravelMotion((t - 0.4) / 0.5),
      camera: breakerTravelMotion((t - 0.75) / 0.25),
    };
  }
  return {
    reveal: 1 - breakerTravelMotion((t - 0.1) / 0.5),
    camera: 1 - breakerTravelMotion((t - 0.25) / 0.5),
  };
}

export function breakerDifficulty(level: number) {
  const stage = clamp((level - 3) / 4, 0, 4);
  return {
    speed: 34 + stage * 4,
    interval: 0.32 - stage * 0.025,
    gap: 0.4 - stage * 0.05,
    spread: 3.5 + stage * 1.5,
    funnel: BREAKER.paddleHalf - stage * 0.4,
    startZ: -34 + stage * 2,
    fireInterval: 3.2 - stage * 0.55,
    fireSpeed: 14 + stage * 3.5,
    fireSequence: stage < 2 ? 2 : stage < 4 ? 1 : 0,
    weave: 1.2 + stage * 0.85,
    frequency: 1.3 + stage * 0.45,
  };
}

export function breakerPaddleHalf(level: number): number {
  return breakerDifficulty(level).funnel;
}

export function breakerLane(
  level: number,
  sequence: number,
  index: number,
): number {
  const spread = breakerDifficulty(level).spread;
  let lane: number;
  switch (sequence) {
    case 0:
      lane = Math.sin(index * 0.8) * 0.35;
      break;
    case 1:
      lane = (index % 2 ? 1 : -1) * 0.6;
      break;
    case 2:
      lane = Math.sin(index * 0.75) * 0.8;
      break;
    case 3:
      lane = ((index / (BREAKER.carColumns - 1)) * 2 - 1) * 0.8;
      break;
    case 4:
      lane = ((index % 3) - 1) * 0.9;
      break;
    case 5:
      lane = index % 2 ? 1 : -1;
      break;
    case 6:
      lane = (index % 4 < 2 ? -1 : 1) * (index % 2 ? 0.7 : 1);
      break;
    default:
      lane = Math.sin(index * 1.6) * 1;
  }
  return lane * spread;
}

export function breakerCarX(
  level: number,
  sequence: number,
  index: number,
  age: number,
): number {
  const difficulty = breakerDifficulty(level);
  const base = breakerLane(level, sequence, index);
  const phase = index * 1.7 + sequence * 0.9;
  const amount = difficulty.weave * Math.min(1, Math.max(0, age) / 0.65);
  const wave = Math.sin(age * difficulty.frequency + phase) - Math.sin(phase);
  const jitter =
    Math.sin(age * difficulty.frequency * 2.1 + phase * 1.4) -
    Math.sin(phase * 1.4);
  const x = base + amount * (wave * 0.75 + jitter * 0.25);
  return x > 10 ? 20 - x : x < -10 ? -20 - x : x;
}

export class TunnelBreaker {
  active = false;
  phase: BreakerPhase = 'ready';
  age = 0;
  remaining: number = BREAKER.duration;
  resultTime = 0;
  reason: BreakerEnd | undefined;
  paddleX = 0;
  misses = 0;
  hits = 0;
  hitFlash = 0;
  collected = 0;
  clearedRows = 0;
  perfect = false;
  score = 0;
  level = 3;
  roadScroll = 0;
  sequence = 0;
  sequenceCollected = 0;
  collectFlash = 0;
  bonus = 0;
  bonusTime = 0;
  private spawned = 0;
  private resolved = 0;
  private nextSpawn = 0.15;
  private gap = 0;
  private fireTimer = 1.8;
  readonly cars: BreakerCar[] = Array.from(
    { length: BREAKER.carColumns },
    () => ({
      x: 0,
      z: -42,
      row: 0,
      active: false,
      released: false,
      collected: false,
      fired: false,
      capture: 0,
      index: 0,
      age: 0,
      motion: false,
      vx: 0,
      pull: 0,
    }),
  );
  readonly shots: BreakerShot[] = Array.from(
    { length: BREAKER.shotLimit },
    () => ({
      x: 0,
      z: 0,
      vx: 0,
      vz: 0,
      active: false,
    }),
  );

  get paddleHalf(): number {
    return breakerPaddleHalf(this.level);
  }

  get remainingCars(): number {
    return this.cars.filter((car) => car.active).length;
  }

  get incomingCar(): BreakerCar | undefined {
    return this.cars.filter((car) => car.active).sort((a, b) => b.z - a.z)[0];
  }

  get incomingTarget(): number {
    const car = this.incomingCar;
    if (!car) return 0;
    if (!car.motion) return car.x;
    const lead = clamp((BREAKER.funnelZ - car.z) / this.speed, 0, 0.25);
    return breakerCarX(this.level, car.row, car.index, car.age + lead);
  }

  get speed(): number {
    return breakerDifficulty(this.level).speed;
  }

  get roadSpeed(): number {
    return CONFIG.baseSpeed * CONFIG.worldPace * BREAKER.roadBoost;
  }

  get sequenceName(): string {
    return BREAKER_SEQUENCES[this.sequence] ?? BREAKER_SEQUENCES[0];
  }

  reset(): void {
    this.active = false;
    this.phase = 'ready';
    this.age = 0;
    this.remaining = BREAKER.duration;
    this.resultTime = 0;
    this.reason = undefined;
    this.paddleX = 0;
    this.misses = 0;
    this.hits = 0;
    this.hitFlash = 0;
    this.collected = 0;
    this.clearedRows = 0;
    this.perfect = false;
    this.score = 0;
    this.roadScroll = 0;
    this.sequence = 0;
    this.sequenceCollected = 0;
    this.collectFlash = 0;
    this.bonus = 0;
    this.bonusTime = 0;
    this.spawned = 0;
    this.resolved = 0;
    this.nextSpawn = 0.15;
    this.gap = 0;
    this.fireTimer = 1.8;
    for (const car of this.cars) {
      car.active = false;
      car.released = false;
      car.collected = false;
      car.fired = false;
      car.capture = 0;
      car.age = 0;
      car.motion = false;
      car.vx = 0;
      car.pull = 0;
    }
    for (const shot of this.shots) shot.active = false;
  }

  start(level = 3): void {
    this.level = level;
    this.reset();
    this.active = true;
    this.phase = 'playing';
  }

  end(reason: BreakerEnd): void {
    if (!this.active || this.phase === 'won' || this.phase === 'lost') return;
    this.phase = 'lost';
    this.reason = reason;
    this.resultTime = 0;
  }

  private spawn(): void {
    const car = this.cars[this.spawned % this.cars.length]!;
    car.x = breakerLane(this.level, this.sequence, this.spawned);
    car.z = breakerDifficulty(this.level).startZ;
    car.row = this.sequence;
    car.active = true;
    car.released = true;
    car.collected = false;
    car.fired = false;
    car.capture = 0;
    car.index = this.spawned;
    car.age = 0;
    car.motion = true;
    car.vx = 0;
    car.pull = 0;
    this.spawned++;
  }

  private fireCar(event: BreakerEvent): void {
    const difficulty = breakerDifficulty(this.level);
    if (this.sequence < difficulty.fireSequence || this.fireTimer > 0) return;
    const car = this.cars
      .filter(
        (item) =>
          item.active &&
          !item.fired &&
          item.z < BREAKER.funnelZ - 6 &&
          item.z > -35,
      )
      .sort((a, b) => b.z - a.z)[0];
    const shot = this.shots.find((item) => !item.active);
    if (!car || !shot) return;
    const distance = Math.max(1, CONFIG.playerZ - car.z);
    shot.active = true;
    shot.x = car.x;
    shot.z = car.z + 1;
    shot.vz = difficulty.fireSpeed;
    shot.vx = ((this.paddleX - car.x) / distance) * shot.vz;
    car.fired = true;
    this.fireTimer = difficulty.fireInterval;
    event.shot = true;
  }

  private finishSequence(event: BreakerEvent): void {
    if (this.sequenceCollected === BREAKER.carColumns) {
      this.clearedRows++;
      this.score += BREAKER.rowScore;
      this.bonus = BREAKER.rowScore;
      this.bonusTime = 2;
      event.row = true;
    }
    if (this.sequence + 1 >= BREAKER.carRows) {
      this.perfect = this.collected === BREAKER.carColumns * BREAKER.carRows;
      if (this.perfect) {
        this.score += BREAKER.perfectScore;
        this.bonus = BREAKER.perfectScore;
        this.bonusTime = 2;
      }
      this.phase = 'won';
      this.resultTime = 0;
      return;
    }
    this.sequence++;
    this.sequenceCollected = 0;
    this.spawned = 0;
    this.resolved = 0;
    this.gap = breakerDifficulty(this.level).gap;
  }

  step(
    dt: number,
    left: boolean,
    right: boolean,
    _fire: boolean,
    wallDt = dt,
    demo = false,
  ): BreakerEvent {
    const event: BreakerEvent = {
      launch: false,
      car: false,
      row: false,
      miss: false,
      done: false,
      release: false,
      hit: false,
      shot: false,
    };
    if (!this.active) return event;
    dt = clamp(dt, 0, 0.05);
    const elapsed = Math.max(0, wallDt);
    this.age += elapsed;
    this.roadScroll += this.roadSpeed * dt;
    this.collectFlash = Math.max(0, this.collectFlash - dt);
    this.hitFlash = Math.max(0, this.hitFlash - dt);
    this.bonusTime = Math.max(0, this.bonusTime - elapsed);
    if (this.phase === 'won' || this.phase === 'lost') {
      this.resultTime += elapsed;
      if (this.resultTime >= BREAKER.resultDuration) {
        this.active = false;
        event.done = true;
      }
      return event;
    }
    this.remaining = Math.max(0, this.remaining - elapsed);
    if (this.remaining <= 0) {
      this.end('time');
      return event;
    }
    this.fireTimer = Math.max(0, this.fireTimer - elapsed);
    this.fireCar(event);
    const limit = BREAKER.wall - this.paddleHalf;
    if (demo) {
      const target = this.incomingTarget;
      const delta = target - this.paddleX;
      const step = Math.min(
        Math.abs(delta),
        Math.min(22, Math.abs(delta) * 6) * dt,
      );
      this.paddleX = clamp(
        this.paddleX + Math.sign(delta) * step,
        -limit,
        limit,
      );
    } else
      this.paddleX = clamp(
        this.paddleX +
          (Number(right) - Number(left)) * BREAKER.paddleSpeed * dt,
        -limit,
        limit,
      );
    if (this.gap > 0) {
      this.gap = Math.max(0, this.gap - dt);
      if (this.gap === 0) this.nextSpawn = 0;
    } else if (this.spawned < BREAKER.carColumns) {
      this.nextSpawn -= dt;
      if (this.nextSpawn <= 0) {
        this.spawn();
        event.release = true;
        this.nextSpawn = breakerDifficulty(this.level).interval;
      }
    }
    for (const car of this.cars) {
      if (car.collected && car.capture > 0)
        car.capture = Math.max(0, car.capture - dt);
      if (!car.active) continue;
      const previous = car.z;
      const previousX = car.x;
      if (car.motion) {
        car.age += dt;
        car.x = breakerCarX(this.level, car.row, car.index, car.age);
      }
      car.z += this.speed * dt;
      const proximity = clamp((8 - (BREAKER.funnelZ - car.z)) / 8, 0, 1);
      const delta = this.paddleX - car.x;
      const reach = this.paddleHalf + 2.5;
      if (proximity > 0 && Math.abs(delta) < reach)
        car.pull = Math.max(
          car.pull,
          proximity * proximity * (1 - Math.abs(delta) / (reach * 1.2)) * 0.85,
        );
      if (car.pull > 0) car.x += delta * car.pull;
      car.vx = dt > 0 ? (car.x - previousX) / dt : 0;
      if (previous <= BREAKER.funnelZ && car.z >= BREAKER.funnelZ) {
        const x = car.x;
        if (Math.abs(x - this.paddleX) <= this.paddleHalf) {
          car.collected = true;
          car.capture = 0.3;
          this.collected++;
          this.sequenceCollected++;
          this.score += BREAKER.carScore;
          this.collectFlash = 0.3;
          event.car = true;
        } else {
          this.misses++;
          event.miss = true;
        }
        car.active = false;
        this.resolved++;
      } else if (car.z > BREAKER.funnelZ + 3) {
        car.active = false;
        this.misses++;
        this.resolved++;
        event.miss = true;
      }
    }
    for (const shot of this.shots) {
      if (!shot.active) continue;
      const previous = shot.z;
      shot.x += shot.vx * dt;
      shot.z += shot.vz * dt;
      if (previous <= CONFIG.playerZ && shot.z >= CONFIG.playerZ) {
        const t = (CONFIG.playerZ - previous) / (shot.z - previous);
        const x = shot.x - shot.vx * dt * (1 - t);
        if (Math.abs(x - this.paddleX) < 1.2) {
          shot.active = false;
          if (!demo) {
            this.hits++;
            this.hitFlash = 0.3;
            event.hit = true;
            if (this.hits >= BREAKER.maxHits) {
              this.end('hits');
              return event;
            }
          }
        }
      }
      if (shot.z > CONFIG.playerZ + 3) shot.active = false;
    }
    if (this.resolved === BREAKER.carColumns) this.finishSequence(event);
    return event;
  }
}
