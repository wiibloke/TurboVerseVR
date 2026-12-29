import {
  BoxGeometry,
  AdditiveBlending,
  CapsuleGeometry,
  CanvasTexture,
  ConeGeometry,
  CylinderGeometry,
  DoubleSide,
  IcosahedronGeometry,
  Group,
  Mesh,
  MeshBasicMaterial,
  MeshStandardMaterial,
  OctahedronGeometry,
  PlaneGeometry,
  RingGeometry,
  Shape,
  ShapeGeometry,
  SphereGeometry,
  Sprite,
  SpriteMaterial,
  SRGBColorSpace,
  Texture,
  TextureLoader,
  TorusGeometry,
} from 'three';
import {
  CONFIG,
  LEVELS,
  RACE_DISTANCE,
  RACE_PACE,
  RACE_WORLD_PACE,
  roadCenter,
  roadPoint,
  roadWidth,
  splitProfile,
  splitRibbonGeometry,
  type LandingSurface,
  type PickupKind,
  type EnemyAmmoKind,
  type Environment,
} from '../config/game.ts';
import { projectilePosition, type GameModel } from '../game/model.ts';
import { enemyFireArtworkUrl, iconUrl } from '../ui/icons.ts';
import { glowTexture, pickupGlowTexture } from '../environment/textures.ts';
import { WorldTransition } from './world-transition.ts';
import { arcadePalette } from '../core/arcade.ts';

const pickupColors: Record<PickupKind, number> = {
  speed: 0x58f5a1,
  fire: 0x5a8cff,
  shield: 0x59dfff,
  health: 0x77ffb1,
  bonus: 0xffad36,
  ammo: 0x55dfff,
  turbo: 0xff8b3d,
  breaker: 0xff9b36,
};
const pickupLabels: Record<PickupKind, string> = {
  speed: 'SPEED',
  fire: 'FIRE',
  shield: 'SHIELD',
  health: 'REPAIR',
  bonus: 'BONUS',
  ammo: 'AMMO',
  turbo: 'TURBO',
  breaker: 'BONUS',
};

export function pickupArtwork(kind: PickupKind) {
  return {
    speed: kind === 'speed',
    fire: kind === 'fire',
    ring: kind === 'bonus',
    gem: kind === 'bonus',
    halo: kind === 'bonus' || kind === 'breaker',
    label: kind === 'bonus',
    ammo: false,
  };
}

export function pickupFloatHeight(
  kind: PickupKind,
  elapsed: number,
  index: number,
  environment: Environment = 'real',
  ammoKind?: EnemyAmmoKind,
  breaker = false,
): number {
  if (breaker) return 2.2 + Math.sin(elapsed * 3 + index) * 0.15;
  if (kind === 'ammo' && ammoKind === 'mine')
    return enemyFireHeight('mine') + Math.sin(elapsed * 4 + index) * 0.08;
  if (kind === 'breaker') return 1.8 + Math.sin(elapsed * 4 + index) * 0.2;
  return iconUrl(kind, environment, ammoKind)
    ? 1.25 + Math.sin(elapsed * 3 + index) * 0.15
    : 0.2 + Math.sin(elapsed * 4 + index) * 0.13;
}

export function pickupIconScale(kind: PickupKind, breaker = false): number {
  return breaker ? 6.5 : kind === 'breaker' ? 4.5 : kind === 'turbo' ? 4 : 3.1;
}

export function pickupGlowScale(kind: PickupKind, breaker = false): number {
  return breaker ? 12 : kind === 'breaker' ? 9 : kind === 'turbo' ? 7.2 : 6.4;
}

export function pickupHasGoodGlow(
  kind: PickupKind,
  ammoKind?: EnemyAmmoKind,
): boolean {
  return kind !== 'ammo' || ammoKind !== 'mine';
}

export function enemyFireArtworkScale(kind: EnemyAmmoKind): number {
  return kind === 'bullet' ? 0.75 : kind === 'missile' ? 1 : 4.5;
}

export function enemyFireGlowScale(kind: EnemyAmmoKind): number {
  return kind === 'bullet' ? 0.7 : kind === 'missile' ? 1.1 : 3.8;
}

export function enemyFireHeight(kind: EnemyAmmoKind): number {
  return kind === 'mine' ? 0.95 : kind === 'missile' ? 0.85 : 0.75;
}

export function enemyFireGlowHeight(kind: EnemyAmmoKind): number {
  return kind === 'mine' ? 0.35 : enemyFireHeight(kind);
}

export function enemyProjectileHeading(vx: number, vz: number): number {
  return vx === 0 && vz === 0 ? 0 : Math.atan2(vx, vz);
}

export function finishBannerText(level: number): string {
  return level === LEVELS.length ? 'CONGRATULATIONS' : 'FINISH!';
}

export function finishBannerSvg(text: string): string {
  const final = text === 'CONGRATULATIONS';
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 768 128"><rect x="4" y="4" width="760" height="120" rx="18" fill="#101b32" stroke="${final ? '#ffd27d' : '#72eaff'}" stroke-width="6"/><path d="M18 24h38m-38 80h38m656-80h38m-38 80h38" stroke="${final ? '#ffd27d' : '#72eaff'}" stroke-width="5" stroke-linecap="round"/><text x="384" y="66" text-anchor="middle" dominant-baseline="middle" font-family="system-ui,sans-serif" font-weight="900" font-size="${final ? 68 : 92}" fill="#fff" stroke="#071326" stroke-width="8" paint-order="stroke">${text}</text></svg>`;
}

const finishSignTextures = new Map<string, CanvasTexture>();

function finishSignTexture(text: string): CanvasTexture | undefined {
  if (typeof document === 'undefined') return undefined;
  const cached = finishSignTextures.get(text);
  if (cached) return cached;
  const canvas = document.createElement('canvas');
  canvas.width = 768;
  canvas.height = 160;
  const context = canvas.getContext('2d');
  if (!context) return undefined;
  const final = text === 'CONGRATULATIONS';
  const gradient = context.createLinearGradient(0, 0, 0, canvas.height);
  gradient.addColorStop(0, final ? '#49332c' : '#173b53');
  gradient.addColorStop(1, '#071326');
  context.fillStyle = gradient;
  context.fillRect(0, 0, canvas.width, canvas.height);
  context.strokeStyle = final ? '#ffd27d' : '#72eaff';
  context.lineWidth = 7;
  context.strokeRect(5, 5, canvas.width - 10, canvas.height - 10);
  const colors = ['#ff638d', '#ffd54a', '#72eaff', '#74f4a8', '#b78bff'];
  for (let index = 0; index < 34; index++) {
    const x = 18 + ((index * 97) % 732);
    const y =
      index % 2 === 0 ? 18 + ((index * 19) % 30) : 112 + ((index * 17) % 30);
    context.save();
    context.translate(x, y);
    context.rotate((((index * 37) % 90) * Math.PI) / 180);
    context.fillStyle = colors[index % colors.length]!;
    context.fillRect(-4, -2, 8, 4);
    context.restore();
  }
  context.textAlign = 'center';
  context.textBaseline = 'middle';
  context.font = `900 ${final ? 72 : 104}px system-ui, sans-serif`;
  context.lineJoin = 'round';
  context.lineWidth = 10;
  context.strokeStyle = '#071326';
  context.shadowColor = final ? '#ffd27d' : '#72eaff';
  context.shadowBlur = 18;
  context.strokeText(text, canvas.width / 2, 84);
  context.fillStyle = '#ffffff';
  context.fillText(text, canvas.width / 2, 84);
  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  finishSignTextures.set(text, texture);
  return texture;
}

export function celebrationDuration(campaign: boolean): number {
  return campaign ? 5 : 2;
}

const FIREWORKS = [
  { x: -14, y: 25, z: -22, color: 0xff638d },
  { x: 12, y: 29, z: -30, color: 0xffd54a },
  { x: -5, y: 33, z: -38, color: 0x59dfff },
  { x: 17, y: 24, z: -20, color: 0x74f4a8 },
  { x: -18, y: 30, z: -36, color: 0x9b7bff },
  { x: 4, y: 26, z: -20, color: 0xff9b45 },
  { x: 0, y: 35, z: -44, color: 0x70f5ff },
  { x: 14, y: 32, z: -34, color: 0xfff1a1 },
] as const;

export function fireworkBurst(index: number, age: number) {
  const firework = FIREWORKS[index];
  if (!firework) return undefined;
  const progress = age - index * 0.42;
  return progress >= 0 && progress < 1.6
    ? { ...firework, progress }
    : undefined;
}

const artworkTextures = new Map<string, Texture>();
const artworkLoader = new TextureLoader();
const nativeArtwork =
  import.meta.env?.MODE === 'metavr' || import.meta.env?.MODE === 'native-dev';

function artworkTexture(url: string): Texture {
  let texture = artworkTextures.get(url);
  if (!texture) {
    texture = artworkLoader.load(url);
    texture.colorSpace = SRGBColorSpace;
    artworkTextures.set(url, texture);
  }
  return texture;
}

function setArtwork(
  material: MeshBasicMaterial | SpriteMaterial,
  url: string | undefined,
): void {
  if (!url) {
    if (material.map) {
      material.map = null;
      material.needsUpdate = true;
    }
    return;
  }
  const texture = artworkTexture(url);
  if (material.map !== texture) {
    material.map = texture;
    material.needsUpdate = true;
  }
}

function artworkReady(texture: Texture | null): boolean {
  const image = texture?.image;
  return (
    typeof image === 'object' &&
    image !== null &&
    'complete' in image &&
    image.complete === true &&
    'naturalWidth' in image &&
    typeof image.naturalWidth === 'number' &&
    image.naturalWidth > 0
  );
}

function waitForArtwork(texture: Texture): Promise<void> {
  return new Promise((resolve, reject) => {
    const image = texture.image as
      | {
          complete?: boolean;
          naturalWidth?: number;
          addEventListener?: (type: string, callback: () => void) => void;
          removeEventListener?: (type: string, callback: () => void) => void;
        }
      | undefined;
    if (!image || (image.complete && (image.naturalWidth ?? 1) > 0)) {
      resolve();
      return;
    }
    if (image.complete) {
      reject(new Error('Pickup artwork could not load.'));
      return;
    }
    if (!image.addEventListener) {
      const started = performance.now();
      const poll = () => {
        if (image.complete) {
          if ((image.naturalWidth ?? 1) > 0) resolve();
          else reject(new Error('Pickup artwork could not load.'));
        } else if (performance.now() - started > 5000) {
          reject(new Error('Pickup artwork timed out.'));
        } else setTimeout(poll, 30);
      };
      setTimeout(poll, 30);
      return;
    }
    const cleanup = () => {
      image.removeEventListener?.('load', loaded);
      image.removeEventListener?.('error', failed);
      clearTimeout(timer);
    };
    const loaded = () => {
      cleanup();
      resolve();
    };
    const failed = () => {
      cleanup();
      reject(new Error('Pickup artwork could not load.'));
    };
    const timer = setTimeout(failed, 5000);
    image.addEventListener('load', loaded);
    image.addEventListener('error', failed);
  });
}

function pickupFallbackTexture(
  kind: 'shield' | 'health',
): CanvasTexture | undefined {
  if (typeof document === 'undefined') return undefined;
  const canvas = document.createElement('canvas');
  canvas.width = 128;
  canvas.height = 128;
  const context = canvas.getContext('2d');
  if (!context) return undefined;
  context.lineJoin = 'round';
  context.lineCap = 'round';
  context.strokeStyle = '#071326';
  context.lineWidth = 10;
  if (kind === 'shield') {
    context.beginPath();
    context.moveTo(64, 12);
    context.lineTo(108, 28);
    context.lineTo(108, 58);
    context.quadraticCurveTo(108, 91, 64, 116);
    context.quadraticCurveTo(20, 91, 20, 58);
    context.lineTo(20, 28);
    context.closePath();
    context.fillStyle = '#59dfff';
    context.fill();
    context.stroke();
    context.strokeStyle = '#eaffff';
    context.lineWidth = 7;
    context.beginPath();
    context.moveTo(64, 37);
    context.lineTo(64, 89);
    context.moveTo(40, 62);
    context.lineTo(88, 62);
    context.stroke();
  } else {
    context.beginPath();
    context.moveTo(78, 22);
    context.bezierCurveTo(57, 11, 39, 34, 48, 51);
    context.lineTo(23, 77);
    context.quadraticCurveTo(18, 85, 29, 96);
    context.quadraticCurveTo(38, 103, 45, 95);
    context.lineTo(70, 70);
    context.bezierCurveTo(90, 78, 107, 53, 96, 39);
    context.lineTo(82, 54);
    context.lineTo(65, 38);
    context.closePath();
    context.fillStyle = '#77ffb1';
    context.fill();
    context.stroke();
    context.fillStyle = '#ffe28b';
    context.fillRect(94, 72, 6, 18);
    context.fillRect(88, 78, 18, 6);
  }
  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  return texture;
}

function icon(kind: PickupKind | EnemyAmmoKind): CanvasTexture | null {
  if (typeof document === 'undefined') return null;
  const canvas = document.createElement('canvas');
  canvas.width = 256;
  canvas.height = 128;
  const context = canvas.getContext('2d');
  if (!context) throw new Error('Cannot create pickup artwork.');
  context.fillStyle = '#ffffff';
  context.strokeStyle = '#101b32';
  context.lineWidth = 6;
  context.font = 'bold 34px sans-serif';
  context.textAlign = 'center';
  context.textBaseline = 'middle';
  const text =
    kind === 'bullet'
      ? 'BULLETS'
      : kind === 'missile'
        ? 'MISSILES'
        : kind === 'mine'
          ? 'MINES'
          : pickupLabels[kind];
  context.strokeText(text, 128, 68);
  context.fillText(text, 128, 68);
  return new CanvasTexture(canvas);
}

function lightningGeometry(): ShapeGeometry {
  const shape = new Shape();
  shape.moveTo(-0.2, 0.65);
  shape.lineTo(0.3, 0.65);
  shape.lineTo(0.05, 0.1);
  shape.lineTo(0.35, 0.1);
  shape.lineTo(-0.2, -0.65);
  shape.lineTo(-0.05, -0.1);
  shape.lineTo(-0.35, -0.1);
  shape.closePath();
  return new ShapeGeometry(shape);
}

export class VisualEffects {
  readonly group = new Group();
  private readonly bullets: Mesh[] = [];
  private readonly trails: Mesh[] = [];
  private readonly enemyProjectiles: {
    group: Group;
    bullet: Mesh;
    missile: Mesh;
    fins: Mesh;
    flame: Mesh;
    trail: Mesh;
  }[] = [];
  private readonly enemyMineArtwork: Sprite[] = [];
  private readonly enemyGlows: Sprite[] = [];
  private readonly pickups: {
    group: Group;
    ring: Mesh;
    gem: Mesh;
    label: Mesh;
    halo: Mesh;
    crate: Group;
    beacon: Mesh;
    ammoShapes: Record<EnemyAmmoKind, Group>;
    speedIcon: Mesh;
    fireIcon: Group;
    artwork: Sprite;
    aura: Sprite;
    groundRing: Mesh;
    breakerBeacon: Group;
    frame: Mesh;
    core: Mesh<OctahedronGeometry, MeshStandardMaterial>;
  }[] = [];
  private native = false;
  private readonly sparks: Mesh[] = [];
  private readonly smoke: Mesh[] = [];
  private readonly explosionFlash = new Mesh(
    new SphereGeometry(1, 16, 10),
    new MeshBasicMaterial({
      color: 0xffe7a0,
      transparent: true,
      opacity: 0,
      depthWrite: false,
    }),
  );
  private readonly explosionRing = new Mesh(
    new RingGeometry(1, 1.15, 48),
    new MeshBasicMaterial({
      color: 0xffa437,
      transparent: true,
      opacity: 0,
      depthWrite: false,
    }),
  );
  private readonly snow: Mesh[] = [];
  private readonly landingParticles: Mesh[] = [];
  private readonly landingMaterials: Record<LandingSurface, MeshBasicMaterial> =
    {
      water: new MeshBasicMaterial({
        color: 0x73dcff,
        transparent: true,
        opacity: 0.75,
      }),
      sand: new MeshBasicMaterial({
        color: 0xe8bb72,
        transparent: true,
        opacity: 0.75,
      }),
      gravel: new MeshBasicMaterial({
        color: 0xb49a7c,
        transparent: true,
        opacity: 0.75,
      }),
    };
  private readonly bubbles: Mesh[] = [];
  private readonly confetti: Mesh[] = [];
  private readonly fireworks: Mesh[] = [];
  private readonly fireworkRings: Mesh[] = [];
  private readonly pickupMaterials: Record<PickupKind, MeshStandardMaterial> = {
    speed: new MeshStandardMaterial({
      color: pickupColors.speed,
      roughness: 0.28,
      metalness: 0.4,
      emissive: pickupColors.speed,
      emissiveIntensity: 0.15,
    }),
    fire: new MeshStandardMaterial({
      color: pickupColors.fire,
      roughness: 0.28,
      metalness: 0.4,
      emissive: pickupColors.fire,
      emissiveIntensity: 0.15,
    }),
    shield: new MeshStandardMaterial({
      color: pickupColors.shield,
      roughness: 0.28,
      metalness: 0.4,
    }),
    health: new MeshStandardMaterial({
      color: pickupColors.health,
      roughness: 0.28,
      metalness: 0.4,
    }),
    bonus: new MeshStandardMaterial({
      color: pickupColors.bonus,
      roughness: 0.28,
      metalness: 0.4,
    }),
    ammo: new MeshStandardMaterial({
      color: pickupColors.ammo,
      roughness: 0.28,
      metalness: 0.4,
    }),
    turbo: new MeshStandardMaterial({
      color: pickupColors.turbo,
      roughness: 0.28,
      metalness: 0.4,
    }),
    breaker: new MeshStandardMaterial({
      color: pickupColors.breaker,
      roughness: 0.28,
      metalness: 0.4,
      emissive: pickupColors.breaker,
      emissiveIntensity: 0.15,
    }),
  };
  private readonly labels: Record<PickupKind, MeshBasicMaterial> = {
    speed: new MeshBasicMaterial({
      map: icon('speed'),
      transparent: true,
      depthWrite: false,
    }),
    fire: new MeshBasicMaterial({
      map: icon('fire'),
      transparent: true,
      depthWrite: false,
    }),
    shield: new MeshBasicMaterial({
      map: icon('shield'),
      transparent: true,
      depthWrite: false,
    }),
    health: new MeshBasicMaterial({
      map: icon('health'),
      transparent: true,
      depthWrite: false,
    }),
    bonus: new MeshBasicMaterial({
      map: icon('bonus'),
      transparent: true,
      depthWrite: false,
    }),
    ammo: new MeshBasicMaterial({
      map: icon('ammo'),
      transparent: true,
      depthWrite: false,
    }),
    turbo: new MeshBasicMaterial({
      map: icon('turbo'),
      transparent: true,
      depthWrite: false,
    }),
    breaker: new MeshBasicMaterial({
      map: icon('breaker'),
      transparent: true,
      depthWrite: false,
    }),
  };
  private readonly sparkMaterials = new Map<number, MeshBasicMaterial>();
  private readonly sparkGeometry = new OctahedronGeometry(0.22);
  private readonly bulletGeometry = new CapsuleGeometry(0.13, 0.65, 4, 8);
  private readonly trailGeometry = new ConeGeometry(0.16, 1.1, 8);
  private readonly bulletMaterial = new MeshBasicMaterial({ color: 0x9affff });
  private readonly trailMaterial = new MeshBasicMaterial({
    color: 0x53dfff,
    transparent: true,
    opacity: 0.28,
    depthWrite: false,
  });
  private readonly enemyAmmoMaterial = {
    missile: new MeshBasicMaterial({ color: 0xff527b }),
    mine: new MeshBasicMaterial({ color: 0xff6b87 }),
  };
  private readonly enemyMissileMaterial = new MeshStandardMaterial({
    color: 0x92a6b5,
    metalness: 0.6,
    roughness: 0.3,
    emissive: 0x2c1220,
    emissiveIntensity: 0.25,
  });
  private readonly enemyBulletGeometry = new CapsuleGeometry(0.075, 0.42, 4, 8);
  private readonly enemyMissileGeometry = new ConeGeometry(0.15, 0.8, 8);
  private readonly enemyFinGeometry = new BoxGeometry(0.52, 0.08, 0.3);
  private readonly enemyFlameGeometry = new ConeGeometry(0.11, 0.5, 8);
  private readonly enemyTrailGeometry = new CylinderGeometry(
    0.035,
    0.1,
    1.2,
    6,
  );
  private readonly enemyBulletMaterial = new MeshStandardMaterial({
    color: 0xffad68,
    roughness: 0.2,
    metalness: 0.75,
    emissive: 0xff612f,
    emissiveIntensity: 0.6,
  });
  private readonly enemyFinMaterial = new MeshStandardMaterial({
    color: 0x425668,
    metalness: 0.65,
    roughness: 0.35,
  });
  private readonly enemyFlameMaterial = new MeshBasicMaterial({
    color: 0xffa75d,
    transparent: true,
    opacity: 0.8,
    blending: AdditiveBlending,
    depthWrite: false,
    toneMapped: false,
  });
  private readonly enemyTrailMaterial = new MeshBasicMaterial({
    color: 0xff6b52,
    transparent: true,
    opacity: 0.3,
    blending: AdditiveBlending,
    depthWrite: false,
    toneMapped: false,
  });
  private readonly enemyGlowMap = glowTexture();
  private readonly enemyGlowMaterial = new SpriteMaterial({
    color: 0xff294c,
    map: this.enemyGlowMap,
    transparent: true,
    opacity: 0.65,
    depthWrite: false,
    blending: AdditiveBlending,
    toneMapped: false,
    fog: false,
  });
  private readonly enemyProjectileGlowMaterial = this.enemyGlowMaterial.clone();
  private readonly ringGeometry = new TorusGeometry(0.9, 0.1, 6, 20);
  private readonly haloGeometry = new TorusGeometry(1.13, 0.025, 6, 24);
  private readonly pickupGroundGeometry = new TorusGeometry(1.1, 0.055, 6, 32);
  private readonly pickupFrameGeometry = new TorusGeometry(1.2, 0.045, 8, 32);
  private readonly pickupFrameMaterial = new MeshStandardMaterial({
    color: 0x3d566a,
    roughness: 0.24,
    metalness: 0.8,
  });
  private readonly pickupCoreGeometry = new OctahedronGeometry(0.32, 1);
  private readonly pickupGlowMap = pickupGlowTexture();
  private readonly pickupFallbacks = {
    shield: pickupFallbackTexture('shield'),
    health: pickupFallbackTexture('health'),
  };
  private readonly pickupAuraMaterial = new SpriteMaterial({
    color: 0x92fbff,
    map: this.pickupGlowMap,
    transparent: true,
    opacity: 0.8,
    blending: AdditiveBlending,
    depthWrite: false,
    toneMapped: false,
    fog: false,
  });
  private readonly pickupGroundMaterial = new MeshBasicMaterial({
    color: 0x8fffff,
    transparent: true,
    opacity: 0.75,
    blending: AdditiveBlending,
    depthWrite: false,
    toneMapped: false,
    fog: false,
  });
  private readonly breakerAuraMaterial = new SpriteMaterial({
    color: 0xff9b36,
    map: this.pickupGlowMap,
    transparent: true,
    opacity: 1,
    blending: AdditiveBlending,
    depthWrite: false,
    toneMapped: false,
    fog: false,
  });
  private readonly breakerGroundMaterial = new MeshBasicMaterial({
    color: 0x64ff9b,
    transparent: true,
    opacity: 1,
    blending: AdditiveBlending,
    depthWrite: false,
    toneMapped: false,
    fog: false,
  });
  private readonly breakerBeaconMaterial = new MeshBasicMaterial({
    color: 0x64ff9b,
    transparent: true,
    opacity: 0.85,
    depthWrite: false,
    toneMapped: false,
    fog: false,
  });
  private readonly breakerBeaconTipMaterial = new MeshBasicMaterial({
    color: 0xff9b36,
    toneMapped: false,
    fog: false,
  });
  private readonly smokeGeometry = new SphereGeometry(0.6, 8, 6);
  private readonly gemGeometry = new OctahedronGeometry(0.65);
  private readonly labelGeometry = new PlaneGeometry(2.4, 1.2);
  private readonly speedIconGeometry = lightningGeometry();
  private readonly ammoCrateGeometry = new BoxGeometry(1.5, 0.5, 1.5);
  private readonly ammoStripeGeometry = new BoxGeometry(0.16, 0.52, 1.32);
  private readonly ammoBeaconGeometry = new ConeGeometry(0.25, 2.4, 8);
  private readonly ammoDark = new MeshBasicMaterial({ color: 0x263047 });
  private readonly ammoCartridgeMaterial = new MeshBasicMaterial({
    color: 0xffd54a,
  });
  private readonly ammoCasingMaterial = new MeshBasicMaterial({
    color: 0xff9b45,
  });
  private readonly ammoLabels: Record<EnemyAmmoKind, MeshBasicMaterial> = {
    bullet: new MeshBasicMaterial({
      map: icon('bullet'),
      transparent: true,
      depthWrite: false,
    }),
    missile: new MeshBasicMaterial({
      map: icon('missile'),
      transparent: true,
      depthWrite: false,
    }),
    mine: new MeshBasicMaterial({
      map: icon('mine'),
      transparent: true,
      depthWrite: false,
    }),
  };
  private readonly ammoBeaconMaterial = new MeshBasicMaterial({
    color: 0x55dfff,
    transparent: true,
    opacity: 0.65,
    depthWrite: false,
  });
  private readonly bubbleGeometry = new RingGeometry(1, 1.07, 48);
  private readonly confettiGeometry = new BoxGeometry(0.16, 0.08, 0.3);
  private readonly shield = new Mesh(
    new SphereGeometry(2.3, 20, 12),
    new MeshBasicMaterial({
      color: 0x52e8ff,
      transparent: true,
      opacity: 0.2,
      depthWrite: false,
    }),
  );
  private readonly muzzle = new Mesh(
    new OctahedronGeometry(0.45),
    new MeshBasicMaterial({ color: 0xfff27a }),
  );
  private readonly afterburnerOuter = new Mesh(
    new ConeGeometry(0.5, 1, 16),
    new MeshBasicMaterial({
      color: 0xff7437,
      transparent: true,
      opacity: 0.72,
      depthWrite: false,
    }),
  );
  private readonly afterburnerInner = new Mesh(
    new ConeGeometry(0.32, 1, 16),
    new MeshBasicMaterial({
      color: 0x8df6ff,
      transparent: true,
      opacity: 0.9,
      depthWrite: false,
    }),
  );
  private readonly afterburnerCore = new Mesh(
    new SphereGeometry(0.32, 10, 8),
    new MeshBasicMaterial({ color: 0xfff2a0 }),
  );
  private readonly shieldRing = new Mesh(
    this.haloGeometry,
    new MeshBasicMaterial({
      color: 0x8af5ff,
      transparent: true,
      opacity: 0.65,
      depthWrite: false,
    }),
  );
  private readonly finish = new Group();
  private readonly finishTiles: Mesh[] = [];
  private readonly finishDark = new MeshBasicMaterial({ color: 0x10213a });
  private readonly finishLight = new MeshBasicMaterial({ color: 0xf8f3dd });
  private readonly finishPost = new MeshBasicMaterial({ color: 0x58e3f5 });
  private readonly finishGeometry = new BoxGeometry(1, 1, 1);
  private readonly finishBanner = new Mesh(
    new PlaneGeometry(8, 2.5),
    new MeshBasicMaterial({
      transparent: true,
      depthWrite: false,
      depthTest: false,
      toneMapped: false,
      side: DoubleSide,
      fog: false,
    }),
  );
  private readonly finishLineLabel = new Mesh(
    new PlaneGeometry(1, 1),
    new MeshBasicMaterial({
      transparent: true,
      depthWrite: false,
      depthTest: false,
      toneMapped: false,
      side: DoubleSide,
      fog: false,
    }),
  );
  private finishText = '';
  private readonly transition = new WorldTransition();
  private readonly transitionGlow = new Sprite(
    new SpriteMaterial({
      map: this.enemyGlowMap,
      transparent: true,
      opacity: 0,
      depthWrite: false,
      blending: AdditiveBlending,
      toneMapped: false,
      fog: false,
    }),
  );
  private confettiAge = 0;
  private lowGraphics = false;

  constructor() {
    this.enemyProjectileGlowMaterial.opacity = 0.25;
    if (typeof document !== 'undefined') {
      for (const kind of [
        'speed',
        'fire',
        'turbo',
        'shield',
        'health',
      ] as const)
        for (const environment of ['real', 'sci-fi'] as const) {
          const url = iconUrl(kind, environment);
          if (url) artworkTexture(url);
        }
      for (const kind of ['bullet', 'missile', 'mine'] as const)
        for (const environment of ['real', 'sci-fi'] as const)
          artworkTexture(enemyFireArtworkUrl(kind, environment));
    }
    this.explosionFlash.visible = false;
    this.explosionRing.visible = false;
    this.explosionRing.rotation.x = -Math.PI / 2;
    this.group.add(this.explosionFlash, this.explosionRing);
    for (let i = 0; i < 48; i++) {
      const bullet = new Mesh(this.bulletGeometry, this.bulletMaterial);
      bullet.name = `player-bullet-${i + 1}`;
      bullet.rotation.x = Math.PI / 2;
      bullet.visible = false;
      this.group.add(bullet);
      this.bullets.push(bullet);
      const trail = new Mesh(this.trailGeometry, this.trailMaterial);
      trail.rotation.x = -Math.PI / 2;
      trail.visible = false;
      this.group.add(trail);
      this.trails.push(trail);
    }
    for (let i = 0; i < CONFIG.enemyProjectilePool; i++) {
      const group = new Group();
      group.name = `enemy-projectile-${i + 1}`;
      group.visible = false;
      const bullet = new Mesh(
        this.enemyBulletGeometry,
        this.enemyBulletMaterial,
      );
      bullet.name = 'enemy-projectile-bullet';
      const missile = new Mesh(
        this.enemyMissileGeometry,
        this.enemyMissileMaterial,
      );
      missile.name = 'enemy-projectile-missile';
      const fins = new Mesh(this.enemyFinGeometry, this.enemyFinMaterial);
      fins.name = 'enemy-projectile-fins';
      fins.position.y = -0.28;
      const flame = new Mesh(this.enemyFlameGeometry, this.enemyFlameMaterial);
      flame.name = 'enemy-projectile-flame';
      flame.position.y = -0.65;
      flame.rotation.z = Math.PI;
      const trail = new Mesh(this.enemyTrailGeometry, this.enemyTrailMaterial);
      trail.name = 'enemy-projectile-trail';
      trail.position.y = -0.8;
      group.add(bullet, missile, fins, flame, trail);
      this.group.add(group);
      this.enemyProjectiles.push({
        group,
        bullet,
        missile,
        fins,
        flame,
        trail,
      });
      const mine = new Sprite(
        new SpriteMaterial({
          transparent: true,
          alphaTest: 0.05,
          depthWrite: false,
          toneMapped: false,
          fog: false,
        }),
      );
      mine.name = `enemy-mine-artwork-${i + 1}`;
      mine.renderOrder = 2;
      mine.visible = false;
      this.group.add(mine);
      this.enemyMineArtwork.push(mine);
      const glow = new Sprite(this.enemyGlowMaterial);
      glow.name = `enemy-glow-${i + 1}`;
      glow.renderOrder = 1;
      glow.visible = false;
      this.group.add(glow);
      this.enemyGlows.push(glow);
    }
    for (let i = 0; i < 16; i++) {
      const group = new Group();
      group.name = `pickup-${i + 1}`;
      const ring = new Mesh(this.ringGeometry, this.pickupMaterials.fire);
      ring.name = 'pickup-ring';
      ring.rotation.x = -Math.PI / 2;
      const gem = new Mesh(this.gemGeometry, this.pickupMaterials.fire);
      gem.position.y = 0.7;
      const label = new Mesh(this.labelGeometry, this.labels.fire);
      label.name = 'pickup-label';
      label.rotation.x = -Math.PI / 2;
      label.position.y = 1.4;
      const halo = new Mesh(this.haloGeometry, this.pickupMaterials.fire);
      halo.name = 'pickup-halo';
      halo.rotation.x = -Math.PI / 2;
      halo.position.y = 0.1;
      const speedIcon = new Mesh(
        this.speedIconGeometry,
        this.pickupMaterials.speed,
      );
      speedIcon.name = 'speed-pickup-icon';
      speedIcon.rotation.x = -Math.PI / 2;
      speedIcon.position.y = 0.08;
      speedIcon.scale.setScalar(1.4);
      const fireIcon = new Group();
      fireIcon.name = 'fire-pickup-icon';
      for (let bullet = 0; bullet < 5; bullet++) {
        const angle = (bullet / 4 - 0.5) * Math.PI;
        const mesh = new Mesh(
          new CapsuleGeometry(0.09, 0.42, 4, 8),
          this.pickupMaterials.fire,
        );
        mesh.name = `fire-pickup-bullet-${bullet + 1}`;
        mesh.rotation.x = -Math.PI / 2;
        mesh.rotation.z = -angle;
        mesh.position.set(Math.sin(angle) * 0.8, 0.12, -Math.cos(angle) * 0.55);
        fireIcon.add(mesh);
      }
      const artwork = new Sprite(
        new SpriteMaterial({
          transparent: true,
          alphaTest: 0.05,
          depthWrite: false,
          toneMapped: false,
        }),
      );
      artwork.name = 'pickup-artwork';
      artwork.scale.setScalar(pickupIconScale('speed'));
      artwork.visible = false;
      artwork.renderOrder = 2;
      const frame = new Mesh(
        this.pickupFrameGeometry,
        this.pickupFrameMaterial,
      );
      frame.name = 'pickup-frame';
      frame.visible = false;
      const core = new Mesh(
        this.pickupCoreGeometry,
        new MeshStandardMaterial({
          color: 0x6bc9ff,
          roughness: 0.18,
          metalness: 0.6,
          emissive: 0x6bc9ff,
          emissiveIntensity: 0.45,
        }),
      );
      core.name = 'pickup-core';
      core.visible = false;
      core.position.z = 0.1;
      const aura = new Sprite(this.pickupAuraMaterial);
      aura.name = 'pickup-aura';
      aura.renderOrder = 1;
      aura.visible = false;
      const groundRing = new Mesh(
        this.pickupGroundGeometry,
        this.pickupGroundMaterial,
      );
      groundRing.name = 'pickup-ground-ring';
      groundRing.rotation.x = -Math.PI / 2;
      groundRing.renderOrder = 1;
      groundRing.visible = false;
      const breakerBeacon = new Group();
      breakerBeacon.name = 'pickup-breaker-beacon';
      const beaconPole = new Mesh(
        new CylinderGeometry(0.08, 0.08, 4.6, 8),
        this.breakerBeaconMaterial,
      );
      const beaconTip = new Mesh(
        new ConeGeometry(0.35, 0.7, 6),
        this.breakerBeaconTipMaterial,
      );
      beaconTip.position.y = 2.5;
      breakerBeacon.add(beaconPole, beaconTip);
      breakerBeacon.visible = false;
      const crate = new Group();
      const box = new Mesh(this.ammoCrateGeometry, this.pickupMaterials.ammo);
      box.position.y = 0.45;
      const stripe = new Mesh(this.ammoStripeGeometry, this.ammoDark);
      stripe.position.y = 0.46;
      crate.add(box, stripe);
      const ammoShapes: Record<EnemyAmmoKind, Group> = {
        bullet: new Group(),
        missile: new Group(),
        mine: new Group(),
      };
      for (const x of [-0.45, 0, 0.45]) {
        const cartridge = new Mesh(
          new CapsuleGeometry(0.1, 0.42, 4, 8),
          this.ammoCartridgeMaterial,
        );
        cartridge.position.set(x, 0.95, 0);
        const casing = new Mesh(
          new CylinderGeometry(0.12, 0.12, 0.22, 8),
          this.ammoCasingMaterial,
        );
        casing.position.set(x, 0.68, 0);
        ammoShapes.bullet.add(cartridge, casing);
      }
      for (const x of [-0.3, 0.3]) {
        const missile = new Mesh(
          new ConeGeometry(0.2, 0.9, 8),
          this.enemyAmmoMaterial.missile,
        );
        missile.position.set(x, 0.95, 0);
        ammoShapes.missile.add(missile);
      }
      const mine = new Mesh(
        new IcosahedronGeometry(0.38, 1),
        this.enemyAmmoMaterial.mine,
      );
      mine.position.y = 0.95;
      const mineRing = new Mesh(
        new TorusGeometry(0.45, 0.045, 6, 16),
        this.ammoDark,
      );
      mineRing.rotation.x = Math.PI / 2;
      mineRing.position.y = 0.95;
      ammoShapes.mine.add(mine, mineRing);
      for (const shape of Object.values(ammoShapes)) {
        shape.visible = false;
        crate.add(shape);
      }
      crate.visible = false;
      const beacon = new Mesh(this.ammoBeaconGeometry, this.ammoBeaconMaterial);
      beacon.position.y = 1.7;
      beacon.visible = false;
      group.add(
        ring,
        gem,
        label,
        halo,
        crate,
        beacon,
        speedIcon,
        fireIcon,
        artwork,
        aura,
        groundRing,
        breakerBeacon,
        frame,
        core,
      );
      group.visible = false;
      this.group.add(group);
      this.pickups.push({
        group,
        ring,
        gem,
        label,
        halo,
        crate,
        beacon,
        ammoShapes,
        speedIcon,
        fireIcon,
        artwork,
        aura,
        groundRing,
        breakerBeacon,
        frame,
        core,
      });
      const bubble = new Mesh(
        this.bubbleGeometry,
        new MeshBasicMaterial({
          color: 0xffffff,
          transparent: true,
          opacity: 0,
          depthWrite: false,
        }),
      );
      bubble.rotation.x = -Math.PI / 2;
      bubble.visible = false;
      this.group.add(bubble);
      this.bubbles.push(bubble);
    }
    for (let i = 0; i < 96; i++) {
      const spark = new Mesh(this.sparkGeometry, this.sparkMaterial(0xffa437));
      spark.visible = false;
      this.group.add(spark);
      this.sparks.push(spark);
    }
    for (let i = 0; i < 24; i++) {
      const smoke = new Mesh(
        this.smokeGeometry,
        new MeshBasicMaterial({
          color: 0x25364b,
          transparent: true,
          opacity: 0,
          depthWrite: false,
        }),
      );
      smoke.visible = false;
      this.group.add(smoke);
      this.smoke.push(smoke);
    }
    for (let i = 0; i < 36; i++) {
      const flake = new Mesh(
        new SphereGeometry(0.08, 4, 3),
        new MeshBasicMaterial({ color: 0xe4f7ff }),
      );
      flake.visible = false;
      this.group.add(flake);
      this.snow.push(flake);
    }
    for (let i = 0; i < 18; i++) {
      const particle = new Mesh(
        new SphereGeometry(0.16, 6, 4),
        this.landingMaterials.water,
      );
      particle.visible = false;
      this.group.add(particle);
      this.landingParticles.push(particle);
    }
    for (let i = 0; i < 48; i++) {
      const colors = [0xff638d, 0xffd54a, 0x59dfff, 0x74f4a8, 0x9b7bff];
      const confetti = new Mesh(
        this.confettiGeometry,
        this.sparkMaterial(colors[i % colors.length] ?? 0xffffff),
      );
      confetti.visible = false;
      this.group.add(confetti);
      this.confetti.push(confetti);
    }
    for (let i = 0; i < 192; i++) {
      const particle = new Mesh(
        new SphereGeometry(0.28, 6, 4),
        new MeshBasicMaterial({
          color: 0xffffff,
          transparent: true,
          opacity: 0,
          depthWrite: false,
          blending: AdditiveBlending,
          toneMapped: false,
          fog: false,
        }),
      );
      particle.visible = false;
      this.group.add(particle);
      this.fireworks.push(particle);
    }
    for (let i = 0; i < FIREWORKS.length; i++) {
      const ring = new Mesh(
        new RingGeometry(1, 1.025, 48),
        new MeshBasicMaterial({
          color: FIREWORKS[i]!.color,
          transparent: true,
          opacity: 0,
          depthWrite: false,
          blending: AdditiveBlending,
          toneMapped: false,
          fog: false,
        }),
      );
      ring.visible = false;
      this.group.add(ring);
      this.fireworkRings.push(ring);
    }
    this.shield.scale.y = 0.45;
    this.shield.visible = false;
    this.muzzle.visible = false;
    this.shieldRing.rotation.x = -Math.PI / 2;
    this.shieldRing.visible = false;
    this.transitionGlow.name = 'world-transition-glow';
    this.transitionGlow.visible = false;
    this.transitionGlow.renderOrder = 1;
    this.group.add(
      this.shield,
      this.shieldRing,
      this.muzzle,
      this.transitionGlow,
    );
    this.afterburnerOuter.rotation.x = Math.PI / 2;
    this.afterburnerInner.rotation.x = Math.PI / 2;
    this.group.add(
      this.afterburnerOuter,
      this.afterburnerInner,
      this.afterburnerCore,
    );
    for (let i = 0; i < 24; i++) {
      const tile = new Mesh(
        this.finishGeometry,
        ((i % 12) + Math.floor(i / 12)) % 2 === 0
          ? this.finishLight
          : this.finishDark,
      );
      this.finish.add(tile);
      this.finishTiles.push(tile);
    }
    for (const side of [-1, 1]) {
      const post = new Mesh(this.finishGeometry, this.finishPost);
      post.position.set(side * 7, 3, 0);
      post.scale.set(0.25, 6, 0.25);
      this.finish.add(post);
    }
    const beam = new Mesh(this.finishGeometry, this.finishPost);
    beam.position.y = 6;
    beam.scale.set(14, 0.23, 0.25);
    this.finish.add(beam);
    this.finishBanner.name = 'finish-banner';
    this.finishBanner.position.set(0, 6.2, 0.3);
    this.finishBanner.scale.set(1.5, 1, 1);
    this.finishBanner.renderOrder = 20;
    this.finish.add(this.finishBanner);
    this.finishLineLabel.name = 'finish-line-label';
    this.finishLineLabel.position.set(0, 0.15, 0.8);
    this.finishLineLabel.rotation.x = -Math.PI / 2;
    this.finishLineLabel.scale.set(14, 2.2, 1);
    this.finishLineLabel.renderOrder = 19;
    this.finish.add(this.finishLineLabel);
    if (typeof document !== 'undefined') {
      const normal = finishSignTexture('FINISH!');
      if (normal) this.finishBanner.material.map = normal;
      finishSignTexture('CONGRATULATIONS');
      if (!nativeArtwork)
        for (const text of ['FINISH!', 'CONGRATULATIONS'])
          artworkTexture(
            `data:image/svg+xml;charset=utf-8,${encodeURIComponent(finishBannerSvg(text))}`,
          );
    }
    this.finish.visible = false;
    this.finish.name = 'finish-line';
    this.group.add(this.finish);
  }

  switchWorld(environment: Environment, reducedMotion = false): void {
    this.transition.start(environment, reducedMotion);
  }

  setLowGraphics(low: boolean): void {
    this.lowGraphics = low;
    if (!low) return;
    for (const trail of this.trails) trail.visible = false;
    for (const particle of this.landingParticles) particle.visible = false;
    for (const particle of this.confetti) particle.visible = false;
    for (const particle of this.fireworks) particle.visible = false;
    for (const ring of this.fireworkRings) ring.visible = false;
  }

  dispose(): void {
    this.pickupAuraMaterial.dispose();
    this.pickupGlowMap.dispose();
    this.enemyGlowMaterial.dispose();
    this.enemyProjectileGlowMaterial.dispose();
    this.enemyGlowMap.dispose();
    this.enemyBulletGeometry.dispose();
    this.enemyMissileGeometry.dispose();
    this.enemyFinGeometry.dispose();
    this.enemyFlameGeometry.dispose();
    this.enemyTrailGeometry.dispose();
    this.enemyBulletMaterial.dispose();
    this.enemyMissileMaterial.dispose();
    this.enemyFinMaterial.dispose();
    this.enemyFlameMaterial.dispose();
    this.enemyTrailMaterial.dispose();
    this.transitionGlow.material.dispose();
    this.breakerAuraMaterial.dispose();
    this.breakerGroundMaterial.dispose();
  }

  setNative(native: boolean): void {
    this.native = native;
    if (native) {
      this.pickupAuraMaterial.opacity = 0.42;
      this.pickupGroundMaterial.opacity = 0.45;
      this.enemyGlowMaterial.opacity = 0.35;
      this.enemyProjectileGlowMaterial.opacity = 0.3;
      this.enemyFlameMaterial.opacity = 0.65;
      this.enemyTrailMaterial.opacity = 0.2;
    }
  }

  async prewarmArtwork(): Promise<Texture[]> {
    const urls = new Set<string>();
    for (const environment of ['real', 'sci-fi'] as const) {
      for (const kind of [
        'speed',
        'fire',
        'turbo',
        'shield',
        'health',
        'breaker',
      ] as const) {
        const url = iconUrl(kind, environment);
        if (url) urls.add(url);
      }
      for (const kind of ['bullet', 'missile', 'mine'] as const)
        urls.add(enemyFireArtworkUrl(kind, environment));
    }
    const textures = [...urls].map(artworkTexture);
    await Promise.all(textures.map(waitForArtwork));
    return textures;
  }

  update(model: GameModel, dt: number, cameraView = 1): void {
    const palette = arcadePalette(model.environment);
    this.pickupAuraMaterial.color.setHex(palette.pickup);
    this.pickupGroundMaterial.color.setHex(palette.pickup);
    this.pickupFrameMaterial.color.setHex(
      model.environment === 'sci-fi' ? palette.edge : palette.pickup,
    );
    this.afterburnerOuter.material.color.setHex(
      model.environment === 'sci-fi' ? palette.opposite : palette.pickup,
    );
    this.afterburnerInner.material.color.setHex(
      model.environment === 'sci-fi' ? palette.edge : 0x72efff,
    );
    this.afterburnerCore.material.color.setHex(0xffffff);
    const center = roadCenter(
      model.distance - CONFIG.playerZ,
      model.levelConfig.bend,
      model.level,
    );
    const point = (z: number, offset = 0, branch = model.splitBranch) => {
      const world = model.distance - z;
      const track = splitProfile(world, model.level, branch, model.environment);
      return roadPoint(
        world,
        model.distance - CONFIG.playerZ,
        model.levelConfig.bend,
        model.level,
        offset +
          (track.active
            ? splitRibbonGeometry(world, model.level, branch, track.lanes * 4)
                .offset
            : 0),
      );
    };
    for (const [index, particle] of this.landingParticles.entries()) {
      particle.visible =
        !this.lowGraphics && !!model.landing && model.status === 'playing';
      if (!model.landing || !particle.visible) continue;
      particle.material = this.landingMaterials[model.landing.surface];
      const phase = (model.landing.age * 3 + index * 0.37) % 1;
      particle.position.set(
        model.playerX +
          center +
          model.playerOffset +
          Math.sin(index * 2.4) * (0.6 + phase * 1.8),
        model.track.height + 0.2 + Math.sin(phase * Math.PI) * 1.1,
        model.playerRoadZ + 1.2 + phase * 3,
      );
      particle.scale.setScalar(0.5 + phase * 0.8);
    }
    for (const [index, visual] of this.bullets.entries()) {
      const bullet = model.bullets[index];
      visual.visible = bullet?.active ?? false;
      const trail = this.trails[index];
      if (trail) trail.visible = !this.lowGraphics && visual.visible;
      if (bullet?.active) {
        const location = projectilePosition(bullet, center);
        const heading = Math.atan2(
          bullet.vx,
          CONFIG.projectileSpeed * RACE_WORLD_PACE,
        );
        visual.position.set(location.x, 1 + location.height, location.z);
        visual.rotation.y = heading;
        trail?.position.set(
          visual.position.x,
          1 + location.height,
          location.z + 0.8,
        );
        if (trail) trail.rotation.y = heading;
      }
    }
    for (const [index, bullet] of model.enemyBullets.entries()) {
      const projectile = this.enemyProjectiles[index];
      const mine = this.enemyMineArtwork[index];
      const url = bullet?.active
        ? enemyFireArtworkUrl(bullet.kind, model.environment)
        : undefined;
      if (projectile)
        projectile.group.visible = !!bullet?.active && bullet.kind !== 'mine';
      if (mine) mine.visible = !!url && bullet?.kind === 'mine';
      const glow = this.enemyGlows[index];
      if (glow) glow.visible = !!bullet?.active;
      if (bullet?.active) {
        const location =
          bullet.kind === 'mine'
            ? {
                ...point(
                  bullet.z,
                  bullet.x,
                  bullet.branch ?? model.splitBranch,
                ),
                height: splitProfile(
                  model.distance - bullet.z,
                  model.level,
                  bullet.branch ?? model.splitBranch,
                  model.environment,
                ).height,
              }
            : model.enemyShotPosition(bullet);
        if (projectile && bullet.kind !== 'mine') {
          const next = model.enemyShotPosition({
            ...bullet,
            x: bullet.x + bullet.vx * 0.1,
            z: bullet.z + bullet.vz * 0.1,
          });
          const heading = enemyProjectileHeading(
            next.x - location.x,
            next.z - location.z,
          );
          projectile.group.position.set(
            location.x,
            enemyFireHeight(bullet.kind) + location.height,
            location.z,
          );
          projectile.group.rotation.set(Math.PI / 2, heading, 0);
          projectile.group.scale.setScalar(
            enemyFireArtworkScale(bullet.kind) * (cameraView === 2 ? 0.8 : 1),
          );
          projectile.bullet.visible = bullet.kind === 'bullet';
          projectile.missile.visible = bullet.kind === 'missile';
          projectile.fins.visible = bullet.kind === 'missile';
          projectile.flame.visible = bullet.kind === 'missile';
          projectile.flame.scale.y = 0.8 + Math.sin(bullet.age * 45) * 0.2;
          projectile.trail.visible = !this.lowGraphics;
          projectile.trail.position.y =
            bullet.kind === 'missile' ? -1.1 : -0.75;
          projectile.trail.scale.y = bullet.kind === 'missile' ? 1.15 : 0.75;
        }
        if (mine && bullet.kind === 'mine' && url) {
          if (typeof document !== 'undefined') setArtwork(mine.material, url);
          mine.position.set(
            location.x,
            enemyFireHeight('mine') + location.height,
            location.z,
          );
        }
        if (mine && bullet.kind === 'mine')
          mine.scale.setScalar(enemyFireArtworkScale('mine'));
        if (glow) {
          glow.position.set(
            location.x,
            enemyFireGlowHeight(bullet.kind) + location.height,
            location.z,
          );
          glow.material =
            bullet.kind === 'mine'
              ? this.enemyGlowMaterial
              : this.enemyProjectileGlowMaterial;
          glow.scale.setScalar(
            enemyFireGlowScale(bullet.kind) *
              (cameraView === 2 && bullet.kind !== 'mine' ? 0.8 : 1) *
              (this.native ? 0.7 : 1),
          );
        }
      }
    }
    for (const [index, visual] of this.pickups.entries()) {
      const pickup = model.pickups[index];
      visual.group.visible = pickup?.active ?? false;
      if (pickup?.active) {
        const location = point(pickup.z, pickup.x);
        const float = pickupFloatHeight(
          pickup.kind,
          model.elapsed,
          index,
          model.environment,
          pickup.ammoKind,
          pickup.breaker,
        );
        visual.group.position.set(
          location.x,
          splitProfile(
            model.distance - pickup.z,
            model.level,
            model.splitBranch,
            model.environment,
          ).height + float,
          location.z,
        );
        const url = iconUrl(pickup.kind, model.environment, pickup.ammoKind);
        const fallback =
          pickup.kind === 'shield' || pickup.kind === 'health'
            ? this.pickupFallbacks[pickup.kind]
            : undefined;
        const texture = url ? artworkTexture(url) : null;
        visual.artwork.visible = !!url || !!fallback;
        visual.artwork.scale.setScalar(
          (pickup.breaker && model.track.lanes < 4
            ? 5.5
            : pickupIconScale(pickup.kind, pickup.breaker)) *
            (this.native ? (pickup.breaker ? 0.8 : 0.72) : 1),
        );
        visual.frame.visible = this.native && !!url && !pickup.breaker;
        visual.core.visible = visual.frame.visible;
        if (visual.core.visible) {
          const color =
            model.environment === 'real' &&
            (pickup.kind === 'speed' ||
              pickup.kind === 'turbo' ||
              pickup.kind === 'bonus')
              ? palette.pickup
              : model.environment === 'sci-fi' && pickup.kind === 'fire'
                ? palette.opposite
                : pickupColors[pickup.kind];
          visual.core.material.color.setHex(color);
          visual.core.material.emissive.setHex(color);
          visual.core.rotation.y = model.elapsed * 0.7 + index;
          visual.frame.rotation.y = model.elapsed * 0.2 + index;
        }
        if (texture && artworkReady(texture)) {
          setArtwork(visual.artwork.material, url);
        } else if (fallback) {
          if (visual.artwork.material.map !== fallback) {
            visual.artwork.material.map = fallback;
            visual.artwork.material.needsUpdate = true;
          }
        } else {
          setArtwork(visual.artwork.material, url);
        }
        const goodGlow = pickupHasGoodGlow(pickup.kind, pickup.ammoKind);
        visual.aura.visible = goodGlow;
        visual.aura.material =
          pickup.kind === 'breaker' || pickup.breaker
            ? this.breakerAuraMaterial
            : this.pickupAuraMaterial;
        visual.aura.scale.setScalar(
          pickupGlowScale(pickup.kind, pickup.breaker) *
            (1 + Math.sin(model.elapsed * 3 + index) * 0.04) *
            (this.native ? 0.7 : 1),
        );
        visual.groundRing.visible = goodGlow;
        visual.groundRing.material =
          pickup.kind === 'breaker' || pickup.breaker
            ? this.breakerGroundMaterial
            : this.pickupGroundMaterial;
        visual.groundRing.position.y = -float + 0.12;
        visual.groundRing.scale.setScalar(
          (pickup.breaker ? 2.3 : 1.35) +
            Math.sin(model.elapsed * 3 + index) * 0.04,
        );
        visual.breakerBeacon.visible = !!pickup.breaker;
        visual.breakerBeacon.position.y = -float + 2.3;
        visual.ring.material = this.pickupMaterials[pickup.kind];
        visual.gem.material = this.pickupMaterials[pickup.kind];
        visual.label.material = this.labels[pickup.kind];
        if (pickup.kind === 'ammo') {
          const kind = pickup.ammoKind ?? 'bullet';
          visual.label.material = this.ammoLabels[kind];
          for (const [name, shape] of Object.entries(visual.ammoShapes))
            shape.visible = !url && name === kind;
        }
        visual.halo.material = this.pickupMaterials[pickup.kind];
        visual.halo.scale.setScalar(pickup.kind === 'ammo' ? 1.35 : 1);
        const artwork = pickupArtwork(pickup.kind);
        visual.halo.visible =
          !!pickup.breaker ||
          (artwork.halo && (!url || pickup.kind === 'breaker'));
        visual.ring.visible = artwork.ring;
        visual.gem.visible = artwork.gem;
        visual.speedIcon.visible = artwork.speed && !url;
        visual.fireIcon.visible = artwork.fire && !url;
        visual.label.visible = artwork.label && !url;
        visual.crate.visible = artwork.ammo && !url;
        visual.beacon.visible = artwork.ammo && !url;
        visual.label.position.y = pickup.kind === 'ammo' ? 1.8 : 1.4;
        visual.ring.rotation.z = model.elapsed;
        visual.gem.rotation.y = model.elapsed * 2;
      }
    }
    this.shield.visible = model.shield > 0 && model.status === 'playing';
    this.shieldRing.visible = this.shield.visible;
    const shieldWarning =
      model.shield > 0 && model.shield <= CONFIG.shieldWarning;
    const shieldFlash =
      shieldWarning && Math.floor(model.realElapsed * 8) % 2 === 0;
    this.shield.material.opacity = shieldWarning
      ? shieldFlash
        ? 0.4
        : 0.08
      : 0.2;
    this.shieldRing.material.opacity = shieldWarning
      ? shieldFlash
        ? 0.95
        : 0.15
      : 0.65;
    this.shieldRing.position.set(
      model.playerX + center + model.playerOffset,
      0.3 + model.track.height,
      model.playerRoadZ,
    );
    this.shieldRing.scale.setScalar(1.8 + Math.sin(model.elapsed * 5) * 0.08);
    this.shield.position.set(
      model.playerX + center + model.playerOffset,
      1.1 + model.track.height,
      model.playerRoadZ,
    );
    this.shield.scale.set(1 + Math.sin(model.elapsed * 5) * 0.04, 0.45, 1.1);
    this.muzzle.visible =
      model.status === 'playing' && model.fireCooldown > 0.13;
    this.muzzle.position.set(
      model.playerX + center + model.playerOffset,
      0.8 + model.track.height,
      model.playerRoadZ - 2,
    );
    this.muzzle.scale.setScalar(model.fireMultiplier >= 4 ? 1.3 : 0.8);
    this.afterburnerOuter.visible =
      model.afterburner && model.status === 'playing' && model.spaceReturn <= 0;
    this.afterburnerInner.visible =
      model.afterburner && model.status === 'playing' && model.spaceReturn <= 0;
    this.afterburnerCore.visible =
      model.afterburner && model.status === 'playing' && model.spaceReturn <= 0;
    if (model.afterburner && model.spaceReturn <= 0) {
      const flicker = 0.9 + Math.sin(model.elapsed * 35) * 0.1;
      const x =
        model.playerX +
        (model.breakerTravel
          ? roadCenter(
              model.distance + model.breakerTravelDistance - CONFIG.playerZ,
              model.levelConfig.bend,
              model.level,
            )
          : center) +
        model.playerOffset;
      const length =
        model.afterburnerLength * flicker * (this.native ? 1.15 : 1);
      const height = model.breakerTravel
        ? model.breakerTravelHeight
        : model.track.height;
      this.afterburnerOuter.position.set(
        x - (this.native ? 0.7 : 0),
        0.65 + height,
        model.playerRoadZ + 2.4 + length / 2,
      );
      this.afterburnerOuter.scale.set(
        model.afterburnerWidth * (this.native ? 0.95 : 1.4),
        length,
        model.afterburnerWidth,
      );
      this.afterburnerInner.position.set(
        x + (this.native ? 0.7 : 0),
        0.65 + height,
        model.playerRoadZ + 2.4 + length * 0.34,
      );
      this.afterburnerInner.scale.set(
        model.afterburnerWidth * 0.8,
        length * 0.7,
        model.afterburnerWidth * 0.8,
      );
      this.afterburnerCore.position.set(
        x,
        0.65 + height,
        model.playerRoadZ + 1.8,
      );
      this.afterburnerCore.scale.setScalar(
        0.75 + 1.05 * model.turboPower + Math.sin(model.elapsed * 40) * 0.1,
      );
    }
    let sparkIndex = 0;
    let bubbleIndex = 0;
    let smokeIndex = 0;
    const explosion = model.bursts.find((burst) => burst.kind === 'explosion');
    this.explosionFlash.visible = !!explosion;
    this.explosionRing.visible = !!explosion;
    if (explosion) {
      const location = point(explosion.z, explosion.x);
      this.explosionFlash.position.set(location.x, 1, location.z);
      this.explosionFlash.scale.setScalar(1 + explosion.age * 10);
      if (this.explosionFlash.material instanceof MeshBasicMaterial)
        this.explosionFlash.material.opacity = Math.max(
          0,
          1 - explosion.age * 1.5,
        );
      this.explosionRing.position.set(location.x, 0.3, location.z);
      this.explosionRing.scale.setScalar(1 + explosion.age * 14);
      if (this.explosionRing.material instanceof MeshBasicMaterial)
        this.explosionRing.material.opacity = Math.max(
          0,
          0.9 - explosion.age * 0.8,
        );
    }
    for (const burst of model.bursts) {
      const location = point(
        burst.z,
        burst.x,
        burst.branch ?? model.splitBranch,
      );
      const worldX = location.x;
      if (burst.kind === 'pickup' && !this.lowGraphics) {
        const bubble = this.bubbles[bubbleIndex++];
        if (bubble && bubble.material instanceof MeshBasicMaterial) {
          bubble.visible = true;
          bubble.position.set(worldX, 0.3, location.z);
          bubble.scale.setScalar(1 + burst.age * 4);
          bubble.material.color.setHex(burst.color);
          bubble.material.opacity = Math.max(0, 0.8 - burst.age * 0.65);
        }
      }
      const amount =
        burst.kind === 'explosion'
          ? this.lowGraphics
            ? 20
            : 64
          : burst.kind === 'enemy'
            ? this.lowGraphics
              ? 6
              : 18
            : burst.kind === 'collision'
              ? this.lowGraphics
                ? 3
                : 9
              : this.lowGraphics
                ? 2
                : 5;
      if (
        !this.lowGraphics &&
        (burst.kind === 'enemy' || burst.kind === 'explosion')
      ) {
        for (let i = 0; i < (burst.kind === 'explosion' ? 12 : 4); i++) {
          const smoke = this.smoke[smokeIndex++];
          if (!smoke || !(smoke.material instanceof MeshBasicMaterial)) break;
          smoke.visible = true;
          smoke.position.set(
            worldX +
              Math.cos(i * 2.4) *
                burst.age *
                (burst.kind === 'explosion' ? 5 : 2),
            0.7 + burst.age * (burst.kind === 'explosion' ? 4 : 2.5),
            location.z +
              Math.sin(i * 2.4) *
                burst.age *
                (burst.kind === 'explosion' ? 5 : 2),
          );
          smoke.scale.setScalar(
            0.6 + burst.age * (burst.kind === 'explosion' ? 3 : 1.8),
          );
          smoke.material.opacity = Math.max(
            0,
            (burst.kind === 'explosion' ? 0.65 : 0.35) -
              burst.age * (burst.kind === 'explosion' ? 0.45 : 0.23),
          );
        }
      }
      for (let i = 0; i < amount; i++) {
        const spark = this.sparks[sparkIndex++];
        if (!spark) break;
        spark.visible = true;
        spark.material = this.sparkMaterial(
          burst.kind === 'explosion'
            ? [0xff4d3d, 0xffb84d, 0xfff1a1][i % 3]!
            : burst.color,
        );
        const angle = i * 2.4;
        const spread =
          burst.age *
          (burst.kind === 'explosion' ? 12 : burst.kind === 'enemy' ? 6 : 3);
        spark.position.set(
          worldX + Math.cos(angle) * spread,
          0.7 +
            Math.sin(i * 1.4) * burst.age * 3 +
            burst.age * (burst.kind === 'explosion' ? 5 : 2),
          location.z + Math.sin(angle) * spread,
        );
        spark.scale.setScalar(
          Math.max(
            0.01,
            (burst.kind === 'explosion' ? 2.4 : 1.6) -
              burst.age * (burst.kind === 'explosion' ? 1.2 : 1),
          ),
        );
      }
    }
    for (let i = sparkIndex; i < this.sparks.length; i++) {
      const spark = this.sparks[i];
      if (spark) spark.visible = false;
    }
    for (let i = bubbleIndex; i < this.bubbles.length; i++) {
      const bubble = this.bubbles[i];
      if (bubble) bubble.visible = false;
    }
    for (let i = smokeIndex; i < this.smoke.length; i++) {
      const smoke = this.smoke[i];
      if (smoke) smoke.visible = false;
    }
    this.transition.update(dt);
    this.transitionGlow.visible =
      !this.lowGraphics && this.transition.active && model.status === 'playing';
    if (this.transitionGlow.visible) {
      this.transitionGlow.position.set(
        center + model.playerX + model.playerOffset,
        model.track.height + 0.6,
        CONFIG.playerZ,
      );
      this.transitionGlow.scale.setScalar(this.transition.scale);
      this.transitionGlow.material.color.setHex(this.transition.color);
      this.transitionGlow.material.opacity = this.transition.opacity;
    }
    this.finish.visible = RACE_DISTANCE - model.distance <= RACE_PACE * 4;
    if (this.finish.visible) {
      const text = finishBannerText(model.level);
      if (this.finishText !== text) {
        this.finishText = text;
        this.finishBanner.userData.text = text;
        this.finishLineLabel.userData.text = text;
        const sign = finishSignTexture(text);
        if (sign) {
          this.finishBanner.material.map = sign;
          this.finishBanner.material.needsUpdate = true;
        }
        if (nativeArtwork) {
          if (sign) {
            this.finishLineLabel.material.map = sign;
            this.finishLineLabel.material.needsUpdate = true;
          }
        } else {
          const url = `data:image/svg+xml;charset=utf-8,${encodeURIComponent(finishBannerSvg(text))}`;
          setArtwork(this.finishLineLabel.material, url);
        }
      }
      const z = model.finishZ;
      const width = roadWidth(model.distance - z);
      const location = point(z);
      this.finish.position.set(location.x, 0.12, location.z);
      this.finish.rotation.y = location.heading;
      for (const [i, tile] of this.finishTiles.entries()) {
        const col = i % 12;
        const row = Math.floor(i / 12);
        tile.position.set(((col - 5.5) * width) / 12, 0, row * 0.65);
        tile.scale.set(width / 12, 0.08, 0.65);
      }
      this.finish.children.slice(24, 27).forEach((object, index) => {
        if (index < 2)
          object.position.x = (index === 0 ? -1 : 1) * (width / 2 + 0.3);
        else object.scale.x = width + 0.6;
      });
      this.finishBanner.scale.x = Math.min((width + 0.6) / 8, 1.75);
      this.finishLineLabel.scale.x = Math.min(width + 0.6, 15);
    }
    if (model.status !== 'complete') this.confettiAge = 0;
    else this.confettiAge += dt;
    const campaignWin =
      model.status === 'complete' && model.level === LEVELS.length;
    for (const [index, ring] of this.fireworkRings.entries()) {
      const burst =
        campaignWin && !this.lowGraphics
          ? fireworkBurst(index, this.confettiAge)
          : undefined;
      ring.visible = !!burst;
      if (!burst || !(ring.material instanceof MeshBasicMaterial)) continue;
      ring.position.set(center + burst.x, burst.y, burst.z);
      ring.scale.setScalar(0.4 + burst.progress * 9);
      ring.material.opacity = Math.max(0, 0.7 - burst.progress * 0.5);
      for (let particleIndex = 0; particleIndex < 24; particleIndex++) {
        const particle = this.fireworks[index * 24 + particleIndex];
        if (!particle || !(particle.material instanceof MeshBasicMaterial))
          continue;
        const angle = particleIndex * 2.399;
        const spread = (5 + (index % 3)) * burst.progress;
        const lift = Math.sin(particleIndex * 1.7) * spread;
        particle.visible = true;
        particle.position.set(
          center + burst.x + Math.cos(angle) * spread,
          burst.y + lift - burst.progress * burst.progress * 1.4,
          burst.z + Math.sin(angle) * spread * 0.35,
        );
        particle.scale.setScalar(1.2 + (1 - burst.progress / 1.6) * 1.6);
        particle.material.color.setHex(burst.color);
        particle.material.opacity = Math.max(0, 1 - burst.progress / 1.6);
      }
    }
    for (const [index, particle] of this.fireworks.entries()) {
      const burst =
        campaignWin && !this.lowGraphics
          ? fireworkBurst(Math.floor(index / 24), this.confettiAge)
          : undefined;
      if (!burst) particle.visible = false;
    }
    for (const [index, flake] of this.snow.entries()) {
      flake.visible = !this.lowGraphics && model.snowActive;
      if (!flake.visible) continue;
      flake.position.set(
        center +
          Math.sin(index * 2.4) * 12 +
          Math.sin(model.elapsed * 2 + index) * 0.7,
        2 + ((((index * 0.7 - model.elapsed * 2) % 6) + 6) % 6),
        CONFIG.playerZ - 12 + ((index * 2.3 + model.elapsed * 4) % 28),
      );
    }
    for (const [i, piece] of this.confetti.entries()) {
      piece.visible =
        !this.lowGraphics &&
        model.status === 'complete' &&
        this.confettiAge < celebrationDuration(campaignWin);
      if (!piece.visible) continue;
      const angle = i * 2.4;
      piece.position.set(
        center +
          Math.cos(angle) * (3 + (i % 6)) +
          Math.sin(this.confettiAge * 2 + i) * 2,
        8 - this.confettiAge * 3 + Math.sin(i) * 3,
        CONFIG.playerZ - 3 + Math.sin(angle) * 5,
      );
      piece.rotation.set(this.confettiAge * 4 + i, i, this.confettiAge * 3);
    }
  }

  private sparkMaterial(color: number): MeshBasicMaterial {
    let material = this.sparkMaterials.get(color);
    if (!material) {
      material = new MeshBasicMaterial({ color });
      this.sparkMaterials.set(color, material);
    }
    return material;
  }
}
