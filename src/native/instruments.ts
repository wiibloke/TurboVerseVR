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
import { dialAngle, fireProgress, speedometer } from '../ui/meters.ts';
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

  update(value: number, boosts?: readonly number[], locked = false): void {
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
    const key = `${displayed}:${progress.toFixed(1)}`;
    if (key === this.key) return;
    this.key = key;
    const ctx = this.context;
    ctx.clearRect(0, 0, 256, 256);
    ctx.fillStyle = '#071326';
    ctx.strokeStyle = '#315675';
    ctx.lineWidth = 7;
    ctx.beginPath();
    ctx.arc(128, 128, 108, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();
    ctx.strokeStyle =
      this.kind === 'damage'
        ? '#ff9b36'
        : this.kind === 'fire'
          ? '#b78bff'
          : '#72eaff';
    ctx.lineWidth = 5;
    ctx.beginPath();
    ctx.arc(128, 128, 96, Math.PI * 0.75, Math.PI * 2.25);
    ctx.stroke();
    ctx.fillStyle = '#dff9ff';
    ctx.font = nativeFont(19);
    ctx.textAlign = 'center';
    const max = this.kind === 'speed' ? 16 : this.kind === 'damage' ? 100 : 8;
    for (let index = 0; index <= 4; index++) {
      const angle = ((-120 + index * 60) * Math.PI) / 180;
      const x = 128 + Math.sin(angle) * 76;
      const y = 128 - Math.cos(angle) * 76;
      ctx.fillText(String(Math.round((max * index) / 4)), x, y + 6);
    }
    ctx.save();
    ctx.translate(128, 128);
    ctx.rotate((progress * Math.PI) / 180);
    ctx.strokeStyle = this.kind === 'damage' ? '#ff526d' : '#ffd27d';
    ctx.lineWidth = 7;
    ctx.lineCap = 'round';
    ctx.beginPath();
    ctx.moveTo(0, 12);
    ctx.lineTo(0, -72);
    ctx.stroke();
    ctx.restore();
    ctx.fillStyle = '#ffd27d';
    ctx.beginPath();
    ctx.arc(128, 128, 8, 0, Math.PI * 2);
    ctx.fill();
    ctx.fillStyle = '#fff3a6';
    ctx.font = nativeFont(34);
    ctx.fillText(
      this.kind === 'speed'
        ? `x${displayed.toFixed(1)}`
        : this.kind === 'damage'
          ? `${displayed}%`
          : `x${displayed}`,
      128,
      174,
    );
    ctx.fillStyle = '#9cefff';
    ctx.font = nativeFont(18);
    ctx.fillText(this.kind.toUpperCase(), 128, 204);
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
          [-0.62, 0.58, -1.5],
          [-0.34, 0.58, -1.5],
          [0.62, 0.58, -1.5],
        ];
    for (const [index, dial] of [
      this.damage,
      this.speed,
      this.fire,
    ].entries()) {
      const position = positions[index]!;
      dial.mesh.position.set(position[0]!, position[1]!, position[2]!);
      dial.mesh.scale.setScalar(cockpit ? 0.65 : 1);
    }
    this.speed.update(speed);
    this.damage.update(damage);
    this.fire.update(fire, boosts, locked);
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
