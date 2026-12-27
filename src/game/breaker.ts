import { CONFIG } from '../config/game.ts';

export const BREAKER = {
  duration: 15,
  wall: 8,
  paddleHalf: 2,
  paddleSpeed: 10,
  paddleZ: CONFIG.playerZ - 1.8,
  ballRadius: 0.28,
  ballSpeed: 12,
  missLimit: 3,
  brickWidth: 3.2,
  brickDepth: 1.2,
  brickScore: 10,
  rowScore: 100,
  exitScore: 100,
  perfectScore: 1000,
  resultDuration: 0.65,
  returnDuration: 1.1,
  roadLength: 160,
  roadCenterZ: -50,
  roadDashSpacing: 6,
} as const;

export type BreakerPhase = 'ready' | 'playing' | 'won' | 'lost';
export type BreakerEnd = 'wall' | 'misses' | 'time' | 'exit';

export interface BreakerBrick {
  x: number;
  z: number;
  row: number;
  active: boolean;
}

export interface BreakerEvent {
  launch: boolean;
  brick: boolean;
  row: boolean;
  miss: boolean;
  done: boolean;
}

function clamp(value: number, min: number, max: number): number {
  return Math.max(min, Math.min(max, value));
}

export function breakerBallSpeed(level: number, elapsed: number): number {
  const stage = Math.max(0, Math.min(4, (level - 3) / 4));
  const base = BREAKER.ballSpeed + stage * 0.8;
  const acceleration = 0.3 + stage * 0.18;
  return Math.min(
    19 + stage * 0.75,
    base + Math.max(0, elapsed) * acceleration,
  );
}

function hitBrick(
  start: { x: number; z: number },
  end: { x: number; z: number },
  brick: BreakerBrick,
): { at: number; axis: 'x' | 'z' } | undefined {
  let enter = 0;
  let exit = 1;
  let axis: 'x' | 'z' = 'x';
  for (const key of ['x', 'z'] as const) {
    const half =
      (key === 'x' ? BREAKER.brickWidth : BREAKER.brickDepth) / 2 +
      BREAKER.ballRadius;
    const delta = end[key] - start[key];
    if (Math.abs(delta) < 0.0001) {
      if (Math.abs(start[key] - brick[key]) > half) return undefined;
      continue;
    }
    const first = (brick[key] - half - start[key]) / delta;
    const second = (brick[key] + half - start[key]) / delta;
    const near = Math.min(first, second);
    const far = Math.max(first, second);
    if (near > enter) {
      enter = near;
      axis = key;
    }
    exit = Math.min(exit, far);
    if (enter > exit) return undefined;
  }
  return enter >= 0 && enter <= 1 ? { at: enter, axis } : undefined;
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
  clearedRows = 0;
  perfect = false;
  score = 0;
  level = 3;
  roadScroll = 0;
  private ballAge = 0;
  private previousFire = false;
  readonly ball = { x: 0, z: BREAKER.paddleZ - 2, vx: 0, vz: 0, active: false };
  readonly bricks: BreakerBrick[] = Array.from({ length: 9 }, (_, index) => ({
    x: ((index % 3) - 1) * 4,
    z: -14 + Math.floor(index / 3) * 3,
    row: Math.floor(index / 3),
    active: true,
  }));

  get remainingBricks(): number {
    return this.bricks.filter((brick) => brick.active).length;
  }

  get speed(): number {
    return breakerBallSpeed(this.level, this.ballAge);
  }

  get roadSpeed(): number {
    return this.speed * 1.5;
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
    this.clearedRows = 0;
    this.perfect = false;
    this.score = 0;
    this.ballAge = 0;
    this.roadScroll = 0;
    this.previousFire = false;
    this.ball.active = false;
    this.ball.x = 0;
    this.ball.z = BREAKER.paddleZ - 2;
    this.ball.vx = 0;
    this.ball.vz = 0;
    for (const brick of this.bricks) brick.active = true;
  }

  start(level = 3): void {
    this.reset();
    this.level = level;
    this.active = true;
  }

  end(reason: BreakerEnd): void {
    if (!this.active || this.phase === 'won' || this.phase === 'lost') return;
    this.phase = 'lost';
    this.reason = reason;
    this.resultTime = 0;
    this.ball.active = false;
    if (reason === 'exit') this.score += BREAKER.exitScore;
  }

  step(
    dt: number,
    left: boolean,
    right: boolean,
    fire: boolean,
    wallDt = dt,
    demo = false,
  ): BreakerEvent {
    const event = {
      launch: false,
      brick: false,
      row: false,
      miss: false,
      done: false,
    };
    if (!this.active) return event;
    dt = Math.max(0, Math.min(0.05, dt));
    this.age += Math.max(0, wallDt);
    this.roadScroll += this.roadSpeed * dt;
    if (this.phase === 'won' || this.phase === 'lost') {
      this.resultTime += Math.max(0, wallDt);
      if (this.resultTime >= BREAKER.resultDuration) {
        this.active = false;
        event.done = true;
      }
      return event;
    }
    this.remaining = Math.max(0, this.remaining - Math.max(0, wallDt));
    if (this.remaining <= 0) {
      this.end('time');
      return event;
    }
    const limit = BREAKER.wall - BREAKER.paddleHalf;
    const next =
      this.paddleX + (Number(right) - Number(left)) * BREAKER.paddleSpeed * dt;
    if (Math.abs(next) > limit && !demo) {
      this.paddleX = clamp(next, -limit, limit);
      this.end('wall');
      return event;
    }
    this.paddleX = clamp(next, -limit, limit);
    if (
      demo &&
      this.ball.active &&
      this.ball.vz > 0 &&
      this.ball.z > BREAKER.paddleZ - 4
    )
      this.paddleX = clamp(this.ball.x, -limit, limit);
    if (this.phase === 'ready') {
      this.ball.x = this.paddleX;
      this.ball.z = BREAKER.paddleZ - 2;
      if (fire && !this.previousFire) {
        this.phase = 'playing';
        this.ball.active = true;
        const launchSpeed = breakerBallSpeed(this.level, this.ballAge);
        this.ball.vx =
          this.paddleX < 0 ? launchSpeed * 0.25 : -launchSpeed * 0.25;
        this.ball.vz = -Math.sqrt(launchSpeed ** 2 - this.ball.vx ** 2);
        event.launch = true;
      }
      this.previousFire = fire;
      return event;
    }
    this.previousFire = fire;
    this.ballAge += dt;
    const speed = breakerBallSpeed(this.level, this.ballAge);
    const currentSpeed = Math.hypot(this.ball.vx, this.ball.vz);
    if (currentSpeed > 0) {
      this.ball.vx *= speed / currentSpeed;
      this.ball.vz *= speed / currentSpeed;
    }
    const start = { x: this.ball.x, z: this.ball.z };
    const end = {
      x: start.x + this.ball.vx * dt,
      z: start.z + this.ball.vz * dt,
    };
    const side = BREAKER.wall - BREAKER.ballRadius;
    if (Math.abs(end.x) > side) {
      end.x = clamp(end.x, -side, side);
      this.ball.vx *= -1;
    }
    if (end.z < -18) {
      end.z = -18;
      this.ball.vz = Math.abs(this.ball.vz);
    }
    if (
      this.ball.vz > 0 &&
      start.z <= BREAKER.paddleZ - 0.5 &&
      end.z >= BREAKER.paddleZ - 0.5
    ) {
      const hit = (BREAKER.paddleZ - 0.5 - start.z) / (end.z - start.z);
      const x = start.x + (end.x - start.x) * hit;
      if (
        Math.abs(x - this.paddleX) <=
        BREAKER.paddleHalf + BREAKER.ballRadius
      ) {
        const offset = clamp(
          (x - this.paddleX) / (BREAKER.paddleHalf + BREAKER.ballRadius),
          -1,
          1,
        );
        const target = this.bricks
          .filter((brick) => brick.active && Math.abs(brick.x - x) > 1.2)
          .sort((a, b) => Math.abs(a.x - x) - Math.abs(b.x - x))[0];
        this.ball.vx =
          Math.abs(offset) < 0.12
            ? (target
                ? Math.sign(target.x - x)
                : this.ball.vx !== 0
                  ? Math.sign(this.ball.vx)
                  : this.paddleX < 0
                    ? 1
                    : -1) *
              speed *
              0.3
            : offset * Math.min(11, speed * 0.7);
        this.ball.vz = -Math.sqrt(speed ** 2 - this.ball.vx ** 2);
        end.z = BREAKER.paddleZ - 0.5;
        end.x = x;
      }
    }
    let collision:
      { brick: BreakerBrick; hit: { at: number; axis: 'x' | 'z' } } | undefined;
    for (const brick of this.bricks) {
      if (!brick.active) continue;
      const hit = hitBrick(start, end, brick);
      if (hit && (!collision || hit.at < collision.hit.at))
        collision = { brick, hit };
    }
    if (collision) {
      collision.brick.active = false;
      this.score += BREAKER.brickScore;
      event.brick = true;
      if (collision.hit.axis === 'x') this.ball.vx *= -1;
      else this.ball.vz *= -1;
      end.x = start.x + (end.x - start.x) * collision.hit.at;
      end.z = start.z + (end.z - start.z) * collision.hit.at;
      const row = collision.brick.row;
      if (
        this.bricks
          .filter((brick) => brick.row === row)
          .every((brick) => !brick.active)
      ) {
        this.clearedRows++;
        this.score += BREAKER.rowScore;
        event.row = true;
      }
      if (this.remainingBricks === 0) {
        this.perfect = this.misses === 0;
        if (this.perfect) this.score += BREAKER.perfectScore;
        this.phase = 'won';
        this.resultTime = 0;
        this.ball.active = false;
      }
    }
    this.ball.x = end.x;
    this.ball.z = end.z;
    if (this.phase === 'playing' && end.z > BREAKER.paddleZ + 3) {
      this.misses++;
      this.ball.active = false;
      event.miss = true;
      if (this.misses >= BREAKER.missLimit) this.end('misses');
      else {
        this.phase = 'ready';
        this.previousFire = false;
      }
    }
    return event;
  }
}
