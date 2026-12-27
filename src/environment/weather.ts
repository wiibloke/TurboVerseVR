import {
  AdditiveBlending,
  BufferGeometry,
  ConeGeometry,
  DoubleSide,
  Float32BufferAttribute,
  Group,
  LineBasicMaterial,
  LineSegments,
  Mesh,
  MeshBasicMaterial,
  NormalBlending,
  Points,
  PointsMaterial,
  TorusGeometry,
} from 'three';
import type { Environment, LevelTheme } from '../config/game.ts';
import {
  CONFIG,
  cycloneSchedule,
  cycloneX,
  levelJumpSchedule,
  roadPoint,
  splitProfile,
} from '../config/game.ts';
import { glowTexture } from './textures.ts';

type Weather = LevelTheme['weather'];

const wrap = (value: number, range: number) =>
  ((value % range) + range) % range;

export function weatherTrackHeight(
  world: number,
  level: number,
  branch = 1,
  environment: Environment = 'real',
  jumps = levelJumpSchedule(level),
): number {
  const track = splitProfile(world, level, branch, environment).height;
  const jump = jumps.find(
    (item) => world >= item.at - CONFIG.jumpRampLength && world <= item.at,
  );
  return (
    track +
    (jump
      ? Math.sin(
          (((world - (jump.at - CONFIG.jumpRampLength)) /
            CONFIG.jumpRampLength) *
            Math.PI) /
            2,
        ) * 0.28
      : 0)
  );
}

export function weatherPosition(
  world: number,
  reference: number,
  bend: number,
  level: number,
  offset: number,
  height: number,
  branch = 1,
  environment: Environment = 'real',
  jumps = levelJumpSchedule(level),
): { x: number; y: number; z: number } {
  const point = roadPoint(world, reference, bend, level, offset);
  return {
    x: point.x,
    y: weatherTrackHeight(world, level, branch, environment, jumps) + height,
    z: point.z,
  };
}

export class WeatherVisual {
  readonly group = new Group();
  private weather: Weather = 'clear';
  private low = false;
  private enabled = false;
  private graphics = true;
  private readonly particles = new Float32BufferAttribute(180 * 3, 3);
  private readonly streaks = new Float32BufferAttribute(100 * 6, 3);
  private readonly particleMaterial = new PointsMaterial({
    color: 0xe8f7ff,
    map: glowTexture(),
    transparent: true,
    opacity: 0.6,
    depthWrite: false,
    fog: false,
  });
  private readonly streakMaterial = new LineBasicMaterial({
    color: 0xa7dfff,
    transparent: true,
    opacity: 0.55,
    depthWrite: false,
    fog: false,
  });
  private readonly points = new Points(
    new BufferGeometry().setAttribute('position', this.particles),
    this.particleMaterial,
  );
  private readonly lines = new LineSegments(
    new BufferGeometry().setAttribute('position', this.streaks),
    this.streakMaterial,
  );
  private readonly cycloneGroup = new Group();
  private readonly cycloneGeometry = new TorusGeometry(
    1,
    0.055,
    6,
    28,
    Math.PI * 1.55,
  );
  private readonly cycloneCone = new ConeGeometry(1, 1, 20, 1, true);
  private readonly cycloneMaterial = new MeshBasicMaterial({
    color: 0xf2ba67,
    transparent: true,
    opacity: 0.75,
    depthWrite: false,
    side: DoubleSide,
    fog: false,
  });
  private readonly cycloneBody = new MeshBasicMaterial({
    color: 0xd98e43,
    transparent: true,
    opacity: 0.2,
    depthWrite: false,
    side: DoubleSide,
    fog: false,
  });
  private readonly cycloneDust = new PointsMaterial({
    color: 0xffd38a,
    map: glowTexture(),
    transparent: true,
    opacity: 0.9,
    size: 0.5,
    depthWrite: false,
    fog: false,
  });
  private readonly cyclones: {
    group: Group;
    rings: Mesh[];
    dust: Float32BufferAttribute;
  }[] = [];

  constructor() {
    this.group.name = 'real-weather';
    this.points.name = 'weather-particles';
    this.lines.name = 'weather-streaks';
    this.points.frustumCulled = false;
    this.lines.frustumCulled = false;
    this.group.add(this.points, this.lines);
    this.cycloneGroup.name = 'sandstorm-cyclones';
    this.group.add(this.cycloneGroup);
    for (let index = 0; index < 3; index++) {
      const group = new Group();
      group.name = `cyclone-${index + 1}`;
      const body = new Mesh(this.cycloneCone, this.cycloneBody);
      body.position.y = 4;
      body.scale.set(3.1, 8, 3.1);
      group.add(body);
      const rings: Mesh[] = [];
      for (let ringIndex = 0; ringIndex < 8; ringIndex++) {
        const ring = new Mesh(this.cycloneGeometry, this.cycloneMaterial);
        ring.position.y = 0.35 + ringIndex * 0.95;
        ring.rotation.x = Math.PI / 2;
        rings.push(ring);
        group.add(ring);
      }
      const dust = new Float32BufferAttribute(36 * 3, 3);
      const particles = new Points(
        new BufferGeometry().setAttribute('position', dust),
        this.cycloneDust,
      );
      particles.frustumCulled = false;
      group.add(particles);
      this.cycloneGroup.add(group);
      this.cyclones.push({ group, rings, dust });
    }
    this.setWeather('clear', 'real', false);
  }

  setWeather(weather: Weather, environment: Environment, low: boolean): void {
    this.weather = weather;
    this.low = low;
    this.enabled = environment === 'real' && weather !== 'clear';
    this.group.visible = this.enabled && this.graphics;
    this.points.visible =
      weather === 'snow' || weather === 'mist' || weather === 'sandstorm';
    this.lines.visible =
      weather === 'rain' ||
      weather === 'wind' ||
      weather === 'heat' ||
      weather === 'sandstorm';
    this.cycloneGroup.visible = weather === 'sandstorm';
    this.particleMaterial.size =
      weather === 'mist' ? 36 : weather === 'sandstorm' ? 0.5 : 0.3;
    this.particleMaterial.sizeAttenuation = weather !== 'mist';
    this.particleMaterial.opacity =
      weather === 'mist' ? 0.12 : weather === 'sandstorm' ? 0.55 : 0.8;
    this.particleMaterial.color.setHex(
      weather === 'mist'
        ? 0xc8e8ee
        : weather === 'sandstorm'
          ? 0xe8ae62
          : 0xf3fbff,
    );
    this.streakMaterial.color.setHex(
      weather === 'rain'
        ? 0xa7dfff
        : weather === 'wind'
          ? 0xe8f7e6
          : weather === 'sandstorm'
            ? 0xffc77b
            : 0xffc36d,
    );
    this.streakMaterial.opacity =
      weather === 'rain'
        ? 0.65
        : weather === 'wind'
          ? 0.5
          : weather === 'sandstorm'
            ? 0.42
            : 0.28;
    this.streakMaterial.blending =
      weather === 'heat' ? AdditiveBlending : NormalBlending;
    this.streakMaterial.needsUpdate = true;
  }

  setGraphics(enabled: boolean): void {
    this.graphics = enabled;
    this.group.visible = this.enabled && enabled;
  }

  update(
    time: number,
    _center: number,
    level: number,
    occluded = false,
    distance: number = CONFIG.playerZ,
    bend = 1,
    branch = 1,
    environment: Environment = 'real',
  ): void {
    this.group.visible = this.enabled && this.graphics && !occluded;
    if (!this.group.visible) return;
    const reference = distance - CONFIG.playerZ;
    const jumps = levelJumpSchedule(level);
    const direction = level % 2 === 0 ? -1 : 1;
    const windy = this.weather === 'wind' || this.weather === 'sandstorm';
    if (this.points.visible) {
      const count =
        this.weather === 'snow'
          ? this.low
            ? 70
            : 180
          : this.weather === 'sandstorm'
            ? this.low
              ? 45
              : 120
            : this.low
              ? 30
              : 70;
      for (let index = 0; index < count; index++) {
        const forward = wrap(index * 13 - reference, 120) - 12;
        const x =
          ((index * 17) % 61) -
          30 +
          Math.sin(time * (this.weather === 'snow' ? 1.4 : 0.35) + index) *
            (this.weather === 'snow' ? 2.5 : 7) +
          (this.weather === 'sandstorm'
            ? direction * Math.sin(time * 1.4 + index * 0.3) * 9
            : 0);
        const y =
          this.weather === 'snow'
            ? wrap(index * 7 - time * 4, 24) + 2
            : this.weather === 'sandstorm'
              ? 0.5 + wrap(index * 3 + time * 2, 8)
              : 3 + wrap(index * 11 + time * 1.5, 18);
        const point = weatherPosition(
          reference + forward,
          reference,
          bend,
          level,
          x,
          y,
          branch,
          environment,
          jumps,
        );
        this.particles.setXYZ(index, point.x, point.y, point.z);
      }
      this.points.geometry.setDrawRange(0, count);
      this.particles.needsUpdate = true;
    }
    if (this.lines.visible) {
      const count =
        this.weather === 'rain'
          ? this.low
            ? 40
            : 100
          : windy
            ? this.low
              ? 14
              : this.weather === 'sandstorm'
                ? 42
                : 32
            : this.low
              ? 10
              : 24;
      for (let index = 0; index < count; index++) {
        const forward = wrap(index * 19 - reference, 120) - 12;
        const x =
          ((index * 23) % 65) -
          32 +
          (windy
            ? direction * Math.sin(time * 1.8 + index * 0.35) * 9
            : Math.sin(time + index) * 0.8);
        const y =
          this.weather === 'rain'
            ? wrap(index * 9 - time * 18, 24) + 2
            : windy
              ? 1.5 + (index % 7) * 2.5 + Math.sin(time * 2 + index) * 0.4
              : 0.5 + (index % 6) * 2 + Math.sin(time * 3 + index) * 0.3;
        const dx =
          this.weather === 'rain'
            ? -0.45
            : windy
              ? direction * (2.5 + (index % 3) * 0.8)
              : 1.8;
        const dy =
          this.weather === 'rain'
            ? -1.3
            : Math.sin(time * 3 + index) * (windy ? 0.35 : 0.5);
        const point = weatherPosition(
          reference + forward,
          reference,
          bend,
          level,
          x,
          y,
          branch,
          environment,
          jumps,
        );
        const end = weatherPosition(
          reference + forward + (this.weather === 'rain' ? 0.3 : 0.2),
          reference,
          bend,
          level,
          x + dx,
          y + dy,
          branch,
          environment,
          jumps,
        );
        this.streaks.setXYZ(index * 2, point.x, point.y, point.z);
        this.streaks.setXYZ(index * 2 + 1, end.x, end.y, end.z);
      }
      this.lines.geometry.setDrawRange(0, count * 2);
      this.streaks.needsUpdate = true;
    }
    if (this.weather === 'sandstorm') {
      for (const [index, visual] of this.cyclones.entries()) {
        const cyclone = cycloneSchedule(level)[index];
        visual.group.visible =
          !!cyclone &&
          cyclone.at - reference < 140 &&
          cyclone.at - reference > -25;
        if (!cyclone || !visual.group.visible) continue;
        const point = weatherPosition(
          cyclone.at,
          reference,
          bend,
          level,
          cycloneX(cyclone, reference),
          0.08,
          branch,
          environment,
          jumps,
        );
        visual.group.position.set(point.x, point.y, point.z);
        for (const [ringIndex, ring] of visual.rings.entries()) {
          const radius = 3.1 * (1 - ringIndex / 9) + 0.2;
          ring.scale.set(radius, radius, radius);
          ring.rotation.z = time * (2.8 + ringIndex * 0.12) + ringIndex * 1.2;
        }
        for (let dustIndex = 0; dustIndex < 36; dustIndex++) {
          const angle = dustIndex * 2.4 + time * 3.5;
          const y = (dustIndex * 0.27 + time * 1.1) % 8;
          const radius = 3.3 * (1 - y / 9) + 0.15;
          visual.dust.setXYZ(
            dustIndex,
            Math.cos(angle) * radius,
            y,
            Math.sin(angle) * radius,
          );
        }
        visual.dust.needsUpdate = true;
      }
    }
  }
}
