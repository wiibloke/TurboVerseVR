export const SPACE_SEQUENCES = [
  'TOP DOWN • LINE',
  'TOP DOWN • WAVE',
  'LEFT • UP THE MIDDLE',
  'RIGHT • UP THE MIDDLE',
  'LEFT & RIGHT • SCRAMBLE',
  'SIDES • DIVE TO THE MIDDLE',
  'FROM BEHIND • SPLIT & DIVE',
  'HIGH SPEED • DOUBLE FLANK',
] as const;

export interface SpaceEnemy {
  active: boolean;
  x: number;
  z: number;
  age: number;
  index: number;
  variant: number;
  target: number;
  shot: boolean;
  jitter: number;
  fireTimer: number;
  heading: number;
}

export interface SpaceShot {
  active: boolean;
  x: number;
  z: number;
  vx: number;
}

export interface SpacePickup {
  active: boolean;
  x: number;
  z: number;
  big: boolean;
}

export interface SpaceEnemyShot {
  active: boolean;
  x: number;
  z: number;
  vx: number;
  vz: number;
}

export const SPACE = {
  playerZ: 12,
  limit: 20,
  speed: 22,
  shotSpeed: 90,
  shotCooldown: 0.11,
  sequencePace: 3.36,
  spawnInterval: 0.42,
  pickupScale: 3.2,
  bigPickupScale: 6.5,
  rampPickupScale: 5.5,
  enemyCount: 10,
  enemyScore: 10,
  sequenceBonus: 100,
  perfectBonus: 1000,
  rampLength: 58,
  rampRise: 24,
  rampAfter: 24,
  launchDuration: 1.5,
  cameraTransitionDuration: 0.65,
  rampLane: 2.8,
  rampCollectionRadius: 1.8,
  collisionRadius: 1.65,
  collisionReturn: 1.2,
  successReturn: 1.5,
  maxHits: 3,
  hitInvulnerability: 0.7,
  enemyProjectilePool: 64,
};

export function spaceFormationX(x: number): number {
  const magnitude = Math.abs(x);
  if (magnitude <= 14) return x;
  return Math.sign(x) * Math.min(18, 14 + (magnitude - 14) * 0.75);
}

export function spaceDifficulty(level: number) {
  const stage = Math.max(0, Math.min(4, (level - 4) / 4));
  return {
    pace: SPACE.sequencePace + stage * 0.3,
    spawnInterval: SPACE.spawnInterval - stage * 0.015,
    accuracy: Math.min(1, 0.78 + stage * 0.06),
    tracking: stage * 0.8,
    fireInterval: stage === 0 ? Infinity : (1.5 - stage * 0.18) / 2,
    fireGap: (0.42 - stage * 0.05) / 2,
    projectileSpeed: 24 + stage * 4,
    spread: 4.5 - stage * 0.85,
  };
}

export function spaceSequenceDifficulty(level: number, sequence: number) {
  const base = spaceDifficulty(level);
  const wave = Math.max(0, Math.min(SPACE_SEQUENCES.length - 1, sequence));
  return {
    pace: base.pace * (0.75 + wave * 0.085),
    spawnInterval: base.spawnInterval + wave * 0.055,
    accuracy: Math.min(1, base.accuracy + wave * 0.035),
    tracking: base.tracking + wave * 0.15,
    fireInterval: base.fireInterval * (1 - wave * 0.045),
    projectileSpeed: base.projectileSpeed + wave * 1.2,
  };
}

export function spaceShotHitsPlayer(
  playerX: number,
  shot: { x: number; z: number },
  previous: { x: number; z: number },
): boolean {
  const delta = shot.z - previous.z;
  const t =
    Math.abs(delta) < 0.0001
      ? 0
      : Math.max(0, Math.min(1, (SPACE.playerZ - previous.z) / delta));
  const x = previous.x + (shot.x - previous.x) * t;
  const z = previous.z + delta * t;
  return Math.abs(x - playerX) < 1.05 && Math.abs(z - SPACE.playerZ) < 1.3;
}

export function spaceBulletHitsEnemy(
  start: { x: number; z: number },
  end: { x: number; z: number },
  enemyStart: { x: number; z: number },
  enemyEnd: { x: number; z: number },
): boolean {
  const x = start.x - enemyStart.x;
  const z = start.z - enemyStart.z;
  const dx = end.x - enemyEnd.x - x;
  const dz = end.z - enemyEnd.z - z;
  const denominator = (dx / 1.35) ** 2 + (dz / 2.2) ** 2;
  const t = denominator
    ? Math.max(
        0,
        Math.min(
          1,
          -((x * dx) / 1.35 ** 2 + (z * dz) / 2.2 ** 2) / denominator,
        ),
      )
    : 0;
  return Math.abs(x + dx * t) < 1.35 && Math.abs(z + dz * t) < 2.2;
}

export function spaceCollision(
  playerX: number,
  enemy: { x: number; z: number },
  previous: { x: number; z: number },
): boolean {
  const delta = enemy.z - previous.z;
  const t =
    Math.abs(delta) < 0.0001
      ? 0
      : Math.max(0, Math.min(1, (SPACE.playerZ - previous.z) / delta));
  const x = previous.x + (enemy.x - previous.x) * t;
  const z = previous.z + delta * t;
  return (
    Math.abs(x - playerX) < SPACE.collisionRadius &&
    Math.abs(z - SPACE.playerZ) < 2.1
  );
}

export function spaceEnemyHeading(
  dx: number,
  dz: number,
  previous = Math.PI,
): number {
  if (Math.hypot(dx, dz) < 0.001) return previous;
  const heading = Math.atan2(-dx, -dz);
  return Math.abs(heading) < 0.0001
    ? 0
    : heading <= -Math.PI + 0.0001
      ? Math.PI
      : heading;
}

export function spaceStarMotion(flight: boolean, index: number, intensity = 1) {
  const amount = Math.max(0, Math.min(1, intensity));
  return flight
    ? {
        speed: (105 + (index % 4) * 20) * amount,
        length: 0.4 + (7.6 + (index % 5) * 2) * amount,
      }
    : { speed: 12 + (index % 4) * 3, length: 0.4 };
}

export function spaceFlightIntensity(time: number): number {
  const progress = Math.max(0, Math.min(1, (time - 2.2) / 1.3));
  return 1 - progress * progress * (3 - 2 * progress) * 0.75;
}

export function spaceCombatIntensity(time: number): number {
  const progress = Math.max(0, Math.min(1, time / 1.2));
  return 0.25 - progress * progress * (3 - 2 * progress) * 0.13;
}

export function spaceCombatFov(phase: string, time: number): number {
  if (phase === 'flight') return 60;
  if (phase !== 'battle' || time >= 1.2) return 55;
  const progress = Math.max(0, time / 1.2);
  return 60 - 5 * progress * progress * (3 - 2 * progress);
}

export function spaceReturnMotion(progress: number, failed: boolean) {
  const amount = Math.max(0, Math.min(1, progress));
  const remaining = 1 - amount;
  return {
    height: 8 * remaining * remaining,
    spin: failed ? amount * Math.PI * 4 : 0,
    pitch: failed ? 0 : -remaining * 0.25,
  };
}

export function spaceRamp(
  level: number,
  zones: readonly { id: number; at: number; length: number }[],
  side: -1 | 1 = level % 8 === 0 ? 1 : -1,
) {
  if (level % 4 !== 0) return undefined;
  const zone = zones.find((item) => item.id === 2);
  if (!zone) return undefined;
  const at = zone.at + zone.length * 0.55;
  return {
    at,
    end: at + SPACE.rampLength,
    pickup: at + SPACE.rampLength - 3,
    banner: at + SPACE.rampLength * 0.7,
    lane: side * SPACE.rampLane,
  };
}

export function spaceLaunchMotion(time: number, lane: number) {
  const progress = Math.max(0, Math.min(1, time / SPACE.launchDuration));
  const smooth = (value: number) => value * value * (3 - 2 * value);
  const departure = smooth(Math.min(1, progress / 0.35));
  const ascent = smooth(Math.max(0, (progress - 0.35) / 0.65));
  const drop = smooth(Math.min(1, Math.max(0, (progress - 0.2) / 0.45)));
  return {
    progress,
    height: departure * 3 + ascent * 32,
    forward: departure * 8,
    x: departure >= 1 ? 0 : lane * (1 - departure),
    pitch: departure * 0.2 + ascent * (Math.PI / 2 - 0.2),
    trackDrop: drop * 65,
  };
}

export function spaceRoadVisible(
  active: boolean,
  phase: string,
  time: number,
): boolean {
  return !active || (phase === 'launch' && time / SPACE.launchDuration < 0.7);
}

export function spaceCameraBlend(time: number): number {
  const progress = Math.max(
    0,
    Math.min(1, time / SPACE.cameraTransitionDuration),
  );
  return progress * progress * (3 - 2 * progress);
}

export function spaceBannerVisible(
  active: boolean,
  playing: boolean,
  world: number,
  end: number,
): boolean {
  return !active && playing && world >= end - 180 && world <= end + 25;
}

export function spaceRampHeight(world: number, at: number): number {
  const progress = (world - at) / SPACE.rampLength;
  if (progress <= 0 || progress > 1) return 0;
  if (progress <= 0.45)
    return -Math.sin(((progress / 0.45) * Math.PI) / 2) * 4.5;
  const rise = (progress - 0.45) / 0.55;
  return -4.5 + 4.5 * rise + SPACE.rampRise * rise ** 3;
}

export function spaceFlightHeight(world: number, end: number): number {
  const progress = (world - end) / SPACE.rampAfter;
  return progress >= 0 && progress < 1
    ? SPACE.rampRise * (1 - progress) ** 2
    : 0;
}

export function spacePosition(
  sequence: number,
  index: number,
  age: number,
  target: number,
  variation = 0,
  accuracy = 0.78,
): { x: number; z: number } {
  const point = spaceFormation(
    sequence,
    index,
    age + variation * 0.12,
    target,
    accuracy,
  );
  return {
    x: spaceFormationX(point.x + variation * (0.75 + sequence * 0.1)),
    z: point.z + variation * (2.4 + sequence * 0.3),
  };
}

function spaceFormation(
  sequence: number,
  index: number,
  age: number,
  target: number,
  accuracy: number,
): { x: number; z: number } {
  const side = index % 2 === 0 ? -1 : 1;
  const lane = (index - 4.5) * 3.8;
  const t = Math.max(0, age);
  const ease = (value: number) => Math.min(1, Math.max(0, value));
  const loop = (start: number, radius = 3.8) => {
    const p = (t - start) / 1.3;
    if (p < 0 || p > 1) return { x: 0, z: 0 };
    const angle = p * Math.PI * 2;
    return {
      x: Math.sin(angle) * radius * side,
      z: (1 - Math.cos(angle)) * radius * 0.65,
    };
  };
  const attack = (start: number, x: number, z: number, speed = 1) => {
    const p = ease((t - start) * speed);
    return {
      x: x + (target - x) * p * accuracy,
      z: z + (SPACE.playerZ + 10 - z) * p,
    };
  };
  if (sequence === 0) return { x: lane, z: -55 + t * 9 };
  if (sequence === 1) {
    const turn = index % 3 === 0 ? loop(1.2) : { x: 0, z: 0 };
    return {
      x: lane + Math.sin(t * 2.3 + index * 0.6) * 2.2 + turn.x,
      z: -55 + t * 9 + turn.z,
    };
  }
  if (sequence === 2 || sequence === 3) {
    const entry = sequence === 2 ? -1 : 1;
    const p = ease(t / 2.4);
    if (t < 2.4)
      return {
        x: entry * 21 + (lane * 0.75 - entry * 21) * p,
        z: -10 - (index % 3) * 11 - p * 8,
      };
    return {
      x: lane * 0.75 + Math.sin((t - 2.4) * 2) * 1.2,
      z: -18 - (index % 3) * 11 - (t - 2.4) * 12,
    };
  }
  if (sequence === 4) {
    const p = ease(t / 2.4);
    const end = side * (3 + (index % 5) * 2.4);
    if (t < 2.4)
      return {
        x: side * 21 + (lane * 0.6 - side * 21) * p,
        z: -48 + p * 29 + (index % 3) * 4.5,
      };
    const q = ease((t - 2.4) / 1.5);
    const turn = index % 2 === 0 ? loop(3, 3.2) : { x: 0, z: 0 };
    return {
      x: lane * 0.6 + (end - lane * 0.6) * q + turn.x,
      z: -19 + (index % 3) * 4.5 + (t - 2.4) * 11 + turn.z,
    };
  }
  if (sequence === 5) {
    const p = ease(t / 2.2);
    const x = side * 21 + (lane * 0.6 - side * 21) * p;
    if (t < 2.2) return { x, z: -45 + (index % 5) * 6 + p * 18 };
    const position = attack(2.2, lane * 0.6, -27 + (index % 5) * 6, 0.4);
    const turn = index % 3 === 1 ? loop(2.4, 3) : { x: 0, z: 0 };
    return { x: position.x + turn.x, z: position.z + turn.z };
  }
  if (sequence === 6) {
    if (t < 2.5) return { x: lane * 0.9, z: 24 - t * 28 };
    const p = ease((t - 2.5) / 1.1);
    const x = lane * 0.9 + side * 10 * p;
    if (t < 3.6) return { x, z: -46 + p * 9 };
    return attack(3.6, lane * 0.9 + side * 10, -37, 0.45);
  }
  if (t < 1.8) return { x: lane * 0.85, z: -65 + t * 28 };
  if (t < 3)
    return { x: lane * 0.85 + side * (t - 1.8) * 10, z: -14.6 + (t - 1.8) * 5 };
  const position = attack(3, lane * 0.85 + side * 12, -8.6, 0.62);
  const turn = index % 3 === 2 ? loop(3.1, 3) : { x: 0, z: 0 };
  return { x: position.x + turn.x, z: position.z + turn.z };
}

export class SpaceBattle {
  active = false;
  phase: 'launch' | 'flight' | 'battle' | 'return' = 'launch';
  elapsed = 0;
  phaseTime = 0;
  sequence = 0;
  sequenceTime = 0;
  spawned = 0;
  cleared = 0;
  kills = 0;
  score = 0;
  playerX = 0;
  cooldown = 0;
  fire = 1;
  bonus = 0;
  bonusTime = 0;
  collision = false;
  completed = false;
  demo = false;
  level = 4;
  hits = 0;
  hitFlash = 0;
  private invulnerability = 0;
  private enemyFireCooldown = 0;
  private readonly random: () => number;
  private readonly previousEnemies = new WeakMap<
    SpaceEnemy,
    { x: number; z: number }
  >();
  readonly enemies: SpaceEnemy[] = Array.from({ length: 10 }, () => ({
    active: false,
    x: 0,
    z: 0,
    age: 0,
    index: 0,
    variant: 0,
    target: 0,
    shot: false,
    jitter: 0,
    fireTimer: 0,
    heading: Math.PI,
  }));
  readonly bullets: SpaceShot[] = Array.from({ length: 96 }, () => ({
    active: false,
    x: 0,
    z: 0,
    vx: 0,
  }));
  readonly pickups: SpacePickup[] = Array.from({ length: 2 }, () => ({
    active: false,
    x: 0,
    z: 0,
    big: false,
  }));
  readonly enemyShots: SpaceEnemyShot[] = Array.from(
    { length: SPACE.enemyProjectilePool },
    () => ({
      active: false,
      x: 0,
      z: 0,
      vx: 0,
      vz: 0,
    }),
  );

  constructor(random: () => number = Math.random) {
    this.random = random;
  }

  get difficulty() {
    return spaceDifficulty(this.level);
  }

  get canShoot(): boolean {
    return Number.isFinite(this.difficulty.fireInterval);
  }

  start(fire: number, level = 4): void {
    this.active = true;
    this.level = level;
    this.phase = 'launch';
    this.elapsed = 0;
    this.phaseTime = 0;
    this.sequence = 0;
    this.sequenceTime = 0;
    this.spawned = 0;
    this.cleared = 0;
    this.kills = 0;
    this.score = 0;
    this.playerX = 0;
    this.cooldown = 0;
    this.fire = fire;
    this.bonus = 0;
    this.bonusTime = 0;
    this.collision = false;
    this.completed = false;
    this.hits = 0;
    this.hitFlash = 0;
    this.invulnerability = 0;
    this.enemyFireCooldown = 0;
    for (const enemy of this.enemies) {
      enemy.active = false;
      enemy.jitter = this.random() * 2 - 1;
      enemy.fireTimer = 0;
    }
    for (const bullet of this.bullets) bullet.active = false;
    for (const shot of this.enemyShots) shot.active = false;
    for (const [index, pickup] of this.pickups.entries()) {
      pickup.active = true;
      pickup.big = index === 1;
      pickup.x = index === 0 ? -2.2 : 2.2;
      pickup.z = -20 - index * 18;
    }
  }

  step(
    dt: number,
    left: boolean,
    right: boolean,
    shoot: boolean,
  ): {
    shot: boolean;
    pickup: boolean;
    pickupPower: number;
    kill: boolean;
    bonus: number;
    done: boolean;
    collision: boolean;
    hit: boolean;
    enemyShot: boolean;
  } {
    const event = {
      shot: false,
      pickup: false,
      pickupPower: 0,
      kill: false,
      bonus: 0,
      done: false,
      collision: false,
      hit: false,
      enemyShot: false,
    };
    if (!this.active) return event;
    this.elapsed += dt;
    this.phaseTime += dt;
    this.bonusTime = Math.max(0, this.bonusTime - dt);
    this.hitFlash = Math.max(0, this.hitFlash - dt);
    this.invulnerability = Math.max(0, this.invulnerability - dt);
    this.enemyFireCooldown = Math.max(0, this.enemyFireCooldown - dt);
    this.playerX = Math.max(
      -SPACE.limit,
      Math.min(
        SPACE.limit,
        this.playerX + (Number(right) - Number(left)) * SPACE.speed * dt,
      ),
    );
    this.cooldown = Math.max(0, this.cooldown - dt);
    if (this.phase === 'launch') {
      if (this.phaseTime >= SPACE.launchDuration) {
        this.phase = 'flight';
        this.phaseTime = 0;
        this.playerX = 0;
      }
    } else if (this.phase === 'flight') {
      for (const pickup of this.pickups) {
        if (!pickup.active) continue;
        pickup.z += dt * 19;
        if (
          pickup.z >= SPACE.playerZ - 4 &&
          pickup.z <= SPACE.playerZ + 4 &&
          Math.abs(pickup.x - this.playerX) < (pickup.big ? 4.2 : 2.4)
        ) {
          pickup.active = false;
          const power = pickup.big ? 2 : 1;
          this.fire = Math.min(8, this.fire * 2 ** power);
          event.pickup = true;
          event.pickupPower = power;
        } else if (pickup.z > SPACE.playerZ + 5) pickup.active = false;
      }
      if (this.phaseTime >= 3.5) {
        this.phase = 'battle';
        this.phaseTime = 0;
        this.sequenceTime = 0;
        this.spawned = 0;
      }
    } else if (this.phase === 'battle') {
      const sequence = spaceSequenceDifficulty(this.level, this.sequence);
      this.sequenceTime += dt;
      while (
        this.spawned < SPACE.enemyCount &&
        this.sequenceTime >= this.spawned * sequence.spawnInterval + 0.28
      ) {
        const enemy = this.enemies[this.spawned]!;
        enemy.active = true;
        enemy.age = 0;
        enemy.index = this.spawned;
        enemy.variant = this.spawned % 3;
        enemy.target = this.playerX;
        enemy.shot = false;
        enemy.fireTimer = 0.375 + this.random() * 0.4;
        const position = spacePosition(
          this.sequence,
          enemy.index,
          0,
          enemy.target,
          enemy.jitter,
          sequence.accuracy,
        );
        enemy.x = position.x;
        enemy.z = position.z;
        const ahead = spacePosition(
          this.sequence,
          enemy.index,
          0.05,
          enemy.target,
          enemy.jitter,
          sequence.accuracy,
        );
        enemy.heading = spaceEnemyHeading(ahead.x - enemy.x, ahead.z - enemy.z);
        this.previousEnemies.set(enemy, { x: enemy.x, z: enemy.z });
        this.spawned++;
      }
      for (const enemy of this.enemies) {
        if (!enemy.active) continue;
        const previous = { x: enemy.x, z: enemy.z };
        this.previousEnemies.set(enemy, previous);
        enemy.age += dt * sequence.pace;
        if (enemy.age >= 2.2 && enemy.age - dt * sequence.pace < 2.2)
          enemy.target = this.playerX;
        else if (enemy.age > 2.2 && sequence.tracking > 0)
          enemy.target +=
            (this.playerX - enemy.target) *
            (1 - Math.exp(-dt * sequence.tracking));
        const position = spacePosition(
          this.sequence,
          enemy.index,
          enemy.age,
          enemy.target,
          enemy.jitter,
          sequence.accuracy,
        );
        enemy.x = position.x;
        enemy.z = position.z;
        enemy.heading = spaceEnemyHeading(
          enemy.x - previous.x,
          enemy.z - previous.z,
          enemy.heading,
        );
        if (!this.demo && spaceCollision(this.playerX, enemy, previous)) {
          this.collision = true;
          this.phase = 'return';
          this.phaseTime = 0;
          event.collision = true;
          for (const item of this.enemies) item.active = false;
          for (const bullet of this.bullets) bullet.active = false;
          for (const shot of this.enemyShots) shot.active = false;
          return event;
        }
        if (
          enemy.z > 27 ||
          (this.sequence >= 2 && this.sequence <= 3 && enemy.z < -65) ||
          enemy.age > 10
        )
          enemy.active = false;
        if (enemy.active && this.canShoot && enemy.z > -48 && enemy.z < 22) {
          enemy.fireTimer -= dt;
          if (enemy.fireTimer <= 0 && this.enemyFireCooldown <= 0) {
            const shot = this.enemyShots.find((item) => !item.active);
            if (shot) {
              const target =
                this.playerX +
                (this.random() - 0.5) * this.difficulty.spread * 2;
              const dx = target - enemy.x;
              const dy =
                Math.abs(SPACE.playerZ - enemy.z) < 4
                  ? 4
                  : SPACE.playerZ - enemy.z;
              const length = Math.hypot(dx, dy) || 1;
              shot.active = true;
              shot.x = enemy.x;
              shot.z = enemy.z;
              shot.vx = (dx / length) * sequence.projectileSpeed;
              shot.vz = (dy / length) * sequence.projectileSpeed;
              this.enemyFireCooldown = this.difficulty.fireGap;
              event.enemyShot = true;
            }
            enemy.fireTimer =
              sequence.fireInterval * (0.8 + this.random() * 0.4);
          }
        }
      }
      if (shoot && this.cooldown <= 0) {
        this.cooldown = SPACE.shotCooldown;
        event.shot = true;
        const offsets =
          this.fire >= 8
            ? [-3.6, -2.55, -1.5, -0.5, 0.5, 1.5, 2.55, 3.6]
            : this.fire >= 4
              ? [-2.4, -0.8, 0.8, 2.4]
              : this.fire >= 2
                ? [-0.75, 0.75]
                : [0];
        for (const offset of offsets) {
          const bullet = this.bullets.find((item) => !item.active);
          if (!bullet) break;
          bullet.active = true;
          bullet.x = this.playerX + offset;
          bullet.z = SPACE.playerZ - 2;
          bullet.vx = offset * 0.55;
        }
      }
      for (const bullet of this.bullets) {
        if (!bullet.active) continue;
        const previousX = bullet.x;
        const previousZ = bullet.z;
        bullet.x += bullet.vx * dt;
        bullet.z -= SPACE.shotSpeed * dt;
        if (bullet.z < -72 || Math.abs(bullet.x) > 24) bullet.active = false;
        for (const enemy of this.enemies) {
          if (!bullet.active || !enemy.active) continue;
          if (
            spaceBulletHitsEnemy(
              { x: previousX, z: previousZ },
              bullet,
              this.previousEnemies.get(enemy) ?? enemy,
              enemy,
            )
          ) {
            if (this.sequence >= 5 && this.fire < 8) {
              bullet.active = false;
              continue;
            }
            bullet.active = false;
            enemy.active = false;
            enemy.shot = true;
            this.kills++;
            this.score += SPACE.enemyScore;
            event.kill = true;
          }
        }
      }
      for (const shot of this.enemyShots) {
        if (!shot.active) continue;
        const previous = { x: shot.x, z: shot.z };
        shot.x += shot.vx * dt;
        shot.z += shot.vz * dt;
        if (shot.z > 30 || shot.z < -75 || Math.abs(shot.x) > 24) {
          shot.active = false;
          continue;
        }
        if (
          !this.demo &&
          this.invulnerability <= 0 &&
          spaceShotHitsPlayer(this.playerX, shot, previous)
        ) {
          shot.active = false;
          this.hits = Math.min(SPACE.maxHits, this.hits + 1);
          this.hitFlash = 0.25;
          this.invulnerability = SPACE.hitInvulnerability;
          event.hit = true;
          if (this.hits >= SPACE.maxHits) {
            this.collision = true;
            this.phase = 'return';
            this.phaseTime = 0;
            event.collision = true;
            for (const enemy of this.enemies) enemy.active = false;
            for (const other of this.enemyShots) other.active = false;
            for (const bullet of this.bullets) bullet.active = false;
            return event;
          }
        }
      }
      if (
        this.spawned === SPACE.enemyCount &&
        !this.enemies.some((enemy) => enemy.active)
      ) {
        const clear = this.enemies.every((enemy) => enemy.shot);
        if (clear) {
          this.cleared++;
          this.score += SPACE.sequenceBonus;
          this.bonus = SPACE.sequenceBonus;
          event.bonus = SPACE.sequenceBonus;
          this.bonusTime = 2;
        }
        if (this.sequence === SPACE_SEQUENCES.length - 1) {
          this.completed = true;
          if (this.cleared === SPACE_SEQUENCES.length) {
            this.score += SPACE.perfectBonus;
            this.bonus = SPACE.perfectBonus;
            event.bonus = SPACE.perfectBonus;
            this.bonusTime = 2.5;
          }
          this.phase = 'return';
          this.phaseTime = 0;
          for (const shot of this.enemyShots) shot.active = false;
        } else {
          this.sequence++;
          this.sequenceTime = -0.5 - this.sequence * 0.08;
          this.spawned = 0;
          for (const enemy of this.enemies) {
            enemy.shot = false;
            enemy.jitter = this.random() * 2 - 1;
          }
        }
      }
    } else if (
      this.phaseTime >=
      (this.collision ? SPACE.collisionReturn : SPACE.successReturn)
    ) {
      this.active = false;
      event.done = true;
    }
    return event;
  }
}
