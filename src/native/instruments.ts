import {
  AmbientLight,
  BoxGeometry,
  CanvasTexture,
  CylinderGeometry,
  DirectionalLight,
  Group,
  Mesh,
  MeshBasicMaterial,
  MeshStandardMaterial,
  PlaneGeometry,
  SphereGeometry,
  SRGBColorSpace,
  TorusGeometry,
} from 'three';
import {
  dialAngle,
  fireProgress,
  nativeSpeedDisplay,
  speedometer,
} from '../ui/meters.ts';
import type { Environment } from '../config/game.ts';
import { arcadePalette } from '../core/arcade.ts';

import { nativeFont } from './typography.ts';

class Dial {
  readonly mesh: Mesh<PlaneGeometry, MeshBasicMaterial>;
  private readonly canvas = document.createElement('canvas');
  private readonly context: CanvasRenderingContext2D;
  private readonly texture: CanvasTexture;
  private key = '';

  constructor(private readonly kind: 'speed' | 'damage' | 'fire') {
    this.canvas.width = 256;
    this.canvas.height = 256;
    const context = this.canvas.getContext('2d');
    if (!context) throw new Error('Quest instruments require Canvas 2D.');
    this.context = context;
    this.texture = new CanvasTexture(this.canvas);
    this.texture.colorSpace = SRGBColorSpace;
    this.mesh = new Mesh(
      new PlaneGeometry(0.22, 0.22),
      new MeshBasicMaterial({
        map: this.texture,
        transparent: true,
        depthTest: false,
        depthWrite: false,
        toneMapped: false,
      }),
    );
    this.mesh.renderOrder = 95;
  }

  update(
    value: number,
    boosts?: readonly number[],
    locked = false,
    environment: Environment = 'real',
  ): void {
    const displayed =
      this.kind === 'speed'
        ? speedometer(value).speed
        : this.kind === 'damage'
          ? Math.round(value)
          : value;
    const progress =
      this.kind === 'speed'
        ? speedometer(value).angle
        : this.kind === 'damage'
          ? dialAngle(value)
          : dialAngle(fireProgress(value, boosts, locked));
    const key = `${environment}:${displayed}:${progress.toFixed(1)}:${locked}`;
    if (key === this.key) return;
    this.key = key;
    const ctx = this.context;
    const palette = arcadePalette(environment);
    ctx.clearRect(0, 0, 256, 256);
    ctx.fillStyle = '#07152b';
    ctx.strokeStyle = palette.primary;
    ctx.shadowColor = palette.primary;
    ctx.shadowBlur = 13;
    ctx.lineWidth = 6;
    ctx.beginPath();
    ctx.arc(128, 128, 110, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();
    ctx.shadowBlur = 0;
    ctx.strokeStyle = palette.secondary;
    ctx.lineWidth = 4;
    ctx.beginPath();
    ctx.arc(128, 128, 99, Math.PI * 0.75, Math.PI * 2.25);
    ctx.stroke();
    ctx.strokeStyle = palette.primary;
    ctx.lineWidth = 7;
    ctx.beginPath();
    ctx.arc(
      128,
      128,
      99,
      Math.PI * 0.75,
      Math.PI * (0.75 + 1.5 * Math.min(1, Math.max(0, (progress + 120) / 240))),
    );
    ctx.stroke();
    ctx.textAlign = 'center';
    if (this.kind === 'damage') {
      ctx.strokeStyle = palette.accent;
      ctx.fillStyle = '#d8f8ff';
      ctx.lineWidth = 3;
      ctx.beginPath();
      ctx.moveTo(128, 48);
      ctx.lineTo(146, 55);
      ctx.lineTo(143, 74);
      ctx.quadraticCurveTo(138, 88, 128, 94);
      ctx.quadraticCurveTo(118, 88, 113, 74);
      ctx.lineTo(110, 55);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
      ctx.fillStyle = '#08172b';
      ctx.font = nativeFont(22);
      ctx.fillText('!', 128, 77);
    }
    if (this.kind === 'speed') {
      ctx.strokeStyle = palette.accent;
      ctx.lineWidth = 5;
      ctx.beginPath();
      ctx.moveTo(106, 72);
      ctx.lineTo(144, 48);
      ctx.lineTo(132, 68);
      ctx.lineTo(154, 63);
      ctx.stroke();
    }
    if (this.kind === 'fire') {
      ctx.strokeStyle = palette.secondary;
      ctx.fillStyle = palette.accent;
      ctx.lineWidth = 3;
      ctx.beginPath();
      ctx.moveTo(130, 45);
      ctx.lineTo(110, 75);
      ctx.lineTo(125, 75);
      ctx.lineTo(120, 94);
      ctx.lineTo(146, 64);
      ctx.lineTo(131, 64);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
    }
    ctx.fillStyle = '#ffffff';
    ctx.font = nativeFont(this.kind === 'speed' ? 48 : 42);
    ctx.fillText(
      this.kind === 'speed'
        ? String(nativeSpeedDisplay(value))
        : this.kind === 'damage'
          ? `${displayed}%`
          : `x${displayed}`,
      128,
      this.kind === 'damage' ? 157 : 163,
    );
    ctx.fillStyle = palette.accent;
    ctx.font = nativeFont(20);
    ctx.fillText(
      this.kind === 'speed'
        ? 'MPH'
        : this.kind === 'damage'
          ? 'DAMAGE'
          : locked
            ? 'LOCKED'
            : 'FIRE',
      128,
      198,
    );
    if (this.kind === 'speed') {
      ctx.fillStyle = palette.primary;
      ctx.font = nativeFont(14);
      ctx.fillText(`x${displayed.toFixed(1)}`, 128, 218);
    }
    this.texture.needsUpdate = true;
  }

  dispose(): void {
    this.texture.dispose();
    this.mesh.geometry.dispose();
    this.mesh.material.dispose();
  }
}

export class NativeInstruments {
  readonly group = new Group();
  private readonly wheel = new Group();
  private readonly dashboard = new Group();
  private readonly speed = new Dial('speed');
  private readonly damage = new Dial('damage');
  private readonly fire = new Dial('fire');

  constructor() {
    const rim = new MeshStandardMaterial({
      color: 0x29445e,
      metalness: 0.65,
      roughness: 0.24,
    });
    const dark = new MeshStandardMaterial({
      color: 0x071326,
      metalness: 0.3,
      roughness: 0.4,
    });
    const accent = new MeshBasicMaterial({ color: 0x72eaff });
    const outer = new Mesh(new TorusGeometry(0.15, 0.024, 12, 48), rim);
    const inner = new Mesh(new TorusGeometry(0.115, 0.008, 8, 40), accent);
    this.wheel.add(outer, inner);
    for (const angle of [0, (2 * Math.PI) / 3, (4 * Math.PI) / 3]) {
      const spoke = new Mesh(new BoxGeometry(0.025, 0.13, 0.025), rim);
      spoke.position.set(Math.sin(angle) * 0.065, Math.cos(angle) * 0.065, 0);
      spoke.rotation.z = -angle;
      this.wheel.add(spoke);
    }
    const hub = new Mesh(new CylinderGeometry(0.045, 0.045, 0.045, 20), dark);
    hub.rotation.x = Math.PI / 2;
    this.wheel.add(hub);
    const emblem = new Mesh(new SphereGeometry(0.018, 10, 8), accent);
    emblem.position.z = 0.03;
    this.wheel.add(emblem);
    const panel = new Mesh(
      new PlaneGeometry(1.05, 0.3),
      new MeshStandardMaterial({
        color: 0x08182c,
        metalness: 0.2,
        roughness: 0.4,
      }),
    );
    panel.position.set(0, -0.5, -0.72);
    panel.rotation.x = -0.2;
    this.dashboard.add(panel);
    const line = new Mesh(new BoxGeometry(0.97, 0.012, 0.01), accent);
    line.position.set(0, -0.37, -0.69);
    this.dashboard.add(line);
    this.group.add(
      this.dashboard,
      this.wheel,
      this.speed.mesh,
      this.damage.mesh,
      this.fire.mesh,
    );
    this.group.add(
      new AmbientLight(0xffffff, 1.4),
      new DirectionalLight(0x8bdfff, 2),
    );
  }

  update(
    visible: boolean,
    cockpit: boolean,
    speed: number,
    damage: number,
    fire: number,
    boosts: readonly number[],
    locked: boolean,
    steering: number,
    environment: Environment = 'real',
  ): void {
    this.group.visible = visible;
    if (!visible) return;
    this.dashboard.visible = cockpit;
    this.wheel.visible = cockpit;
    this.wheel.position.set(0, -0.45, -0.7);
    this.wheel.scale.setScalar(0.85);
    this.wheel.rotation.z = -steering * 1.1;
    const positions = cockpit
      ? [
          [-0.42, -0.39, -0.65],
          [-0.24, -0.31, -0.65],
          [0.32, -0.39, -0.65],
        ]
      : [
          [-0.68, 0.58, -1.5],
          [0.38, 0.58, -1.5],
          [0.68, 0.58, -1.5],
        ];
    for (const [index, dial] of [
      this.damage,
      this.speed,
      this.fire,
    ].entries()) {
      const position = positions[index]!;
      dial.mesh.position.set(position[0]!, position[1]!, position[2]!);
      dial.mesh.scale.setScalar(cockpit ? 0.65 : 1.15);
    }
    this.speed.update(speed, undefined, false, environment);
    this.damage.update(damage, undefined, false, environment);
    this.fire.update(fire, boosts, locked, environment);
  }

  dispose(): void {
    this.speed.dispose();
    this.damage.dispose();
    this.fire.dispose();
    this.group.traverse((object) => {
      if (
        object instanceof Mesh &&
        ![this.speed.mesh, this.damage.mesh, this.fire.mesh].includes(object)
      ) {
        object.geometry.dispose();
        if (Array.isArray(object.material))
          object.material.forEach((material) => material.dispose());
        else object.material.dispose();
      }
    });
  }
}
