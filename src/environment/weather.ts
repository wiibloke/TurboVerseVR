import {
  AdditiveBlending,
  BufferGeometry,
  Float32BufferAttribute,
  Group,
  LineBasicMaterial,
  LineSegments,
  NormalBlending,
  Points,
  PointsMaterial,
} from 'three';
import type { Environment, LevelTheme } from '../config/game.ts';
import { glowTexture } from './textures.ts';

type Weather = LevelTheme['weather'];

const wrap = (value: number, range: number) =>
  ((value % range) + range) % range;

export class WeatherVisual {
  readonly group = new Group();
  private weather: Weather = 'clear';
  private low = false;
  private enabled = false;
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

  constructor() {
    this.group.name = 'real-weather';
    this.points.name = 'weather-particles';
    this.lines.name = 'weather-streaks';
    this.points.frustumCulled = false;
    this.lines.frustumCulled = false;
    this.group.add(this.points, this.lines);
    this.setWeather('clear', 'real', false);
  }

  setWeather(weather: Weather, environment: Environment, low: boolean): void {
    this.weather = weather;
    this.low = low;
    this.enabled = environment === 'real' && weather !== 'clear';
    this.group.visible = this.enabled;
    this.points.visible = weather === 'snow' || weather === 'mist';
    this.lines.visible =
      weather === 'rain' || weather === 'wind' || weather === 'heat';
    this.particleMaterial.size = weather === 'mist' ? 36 : 0.3;
    this.particleMaterial.sizeAttenuation = weather !== 'mist';
    this.particleMaterial.opacity = weather === 'mist' ? 0.12 : 0.8;
    this.particleMaterial.color.setHex(
      weather === 'mist' ? 0xc8e8ee : 0xf3fbff,
    );
    this.streakMaterial.color.setHex(
      weather === 'rain' ? 0xa7dfff : weather === 'wind' ? 0xe8f7e6 : 0xffc36d,
    );
    this.streakMaterial.opacity =
      weather === 'rain' ? 0.65 : weather === 'wind' ? 0.5 : 0.28;
    this.streakMaterial.blending =
      weather === 'heat' ? AdditiveBlending : NormalBlending;
    this.streakMaterial.needsUpdate = true;
  }

  update(time: number, center: number, level: number, occluded = false): void {
    this.group.visible = this.enabled && !occluded;
    if (!this.group.visible) return;
    const direction = level % 2 === 0 ? -1 : 1;
    if (this.points.visible) {
      const count =
        this.weather === 'snow' ? (this.low ? 70 : 180) : this.low ? 30 : 70;
      for (let index = 0; index < count; index++) {
        const z =
          wrap(index * 13 - time * (this.weather === 'snow' ? 9 : 3), 120) -
          100;
        const x =
          ((index * 17) % 61) -
          30 +
          Math.sin(time * (this.weather === 'snow' ? 1.4 : 0.35) + index) *
            (this.weather === 'snow' ? 2.5 : 7);
        const y =
          this.weather === 'snow'
            ? wrap(index * 7 - time * 4, 24) + 2
            : 3 + wrap(index * 11 + time * 1.5, 18);
        this.particles.setXYZ(index, center + x, y, z);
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
          : this.weather === 'wind'
            ? this.low
              ? 14
              : 32
            : this.low
              ? 10
              : 24;
      for (let index = 0; index < count; index++) {
        const z =
          wrap(index * 19 + time * (this.weather === 'rain' ? 15 : 10), 120) -
          100;
        const x =
          ((index * 23) % 65) -
          32 +
          (this.weather === 'wind'
            ? direction * wrap(time * 18 + index * 3, 18)
            : Math.sin(time + index) * 0.8);
        const y =
          this.weather === 'rain'
            ? wrap(index * 9 - time * 18, 24) + 2
            : this.weather === 'wind'
              ? 1.5 + (index % 7) * 2.5 + Math.sin(time * 2 + index) * 0.4
              : 0.5 + (index % 6) * 2 + Math.sin(time * 3 + index) * 0.3;
        const dx =
          this.weather === 'rain'
            ? -0.45
            : this.weather === 'wind'
              ? direction * (2.5 + (index % 3) * 0.8)
              : 1.8;
        const dy =
          this.weather === 'rain'
            ? -1.3
            : Math.sin(time * 3 + index) *
              (this.weather === 'wind' ? 0.35 : 0.5);
        this.streaks.setXYZ(index * 2, center + x, y, z);
        this.streaks.setXYZ(
          index * 2 + 1,
          center + x + dx,
          y + dy,
          z + (this.weather === 'rain' ? 0.3 : 0.2),
        );
      }
      this.lines.geometry.setDrawRange(0, count * 2);
      this.streaks.needsUpdate = true;
    }
  }
}
