import {
  AdditiveBlending,
  BoxGeometry,
  BufferGeometry,
  CanvasTexture,
  Color,
  Float32BufferAttribute,
  Group,
  LineBasicMaterial,
  LineSegments,
  Mesh,
  MeshBasicMaterial,
  PlaneGeometry,
  SphereGeometry,
  Sprite,
  SpriteMaterial,
  SRGBColorSpace,
  TextureLoader,
} from 'three';
import { CONFIG, roadPoint, splitProfile } from '../config/game.ts';
import type { GameModel } from '../game/model.ts';
import {
  SPACE,
  spaceBannerVisible,
  spaceCombatIntensity,
  spaceFlightIntensity,
  spaceRampHeight,
  spaceRoadVisible,
  spaceStarMotion,
} from '../game/space.ts';
import { iconUrl } from '../ui/icons.ts';
import { pickupGlowTexture } from '../environment/textures.ts';
import { spaceBonusBanner } from '../ui/space-icon.ts';

function icon(kind: 'turbo' | 'fire'): Sprite {
  const url = iconUrl(kind, 'sci-fi');
  const map = url ? new TextureLoader().load(url) : null;
  const sprite = new Sprite(
    new SpriteMaterial({
      map,
      color: 0xffffff,
      transparent: true,
      depthWrite: false,
      toneMapped: false,
      fog: false,
    }),
  );
  sprite.scale.setScalar(
    kind === 'turbo' ? SPACE.rampPickupScale : SPACE.pickupScale,
  );
  return sprite;
}

function bonusBannerTexture(): CanvasTexture | undefined {
  if (typeof document === 'undefined') return undefined;
  const canvas = document.createElement('canvas');
  canvas.width = 768;
  canvas.height = 180;
  const context = canvas.getContext('2d');
  if (!context) return undefined;
  context.fillStyle = '#071326';
  context.fillRect(0, 0, canvas.width, canvas.height);
  context.strokeStyle = '#72eaff';
  context.lineWidth = 10;
  context.strokeRect(6, 6, canvas.width - 12, canvas.height - 12);
  context.strokeStyle = '#b58cff';
  context.lineWidth = 8;
  context.lineCap = 'round';
  for (const y of [38, 142]) {
    context.beginPath();
    context.moveTo(30, y);
    context.lineTo(80, y);
    context.moveTo(688, y);
    context.lineTo(738, y);
    context.stroke();
  }
  context.textAlign = 'center';
  context.textBaseline = 'middle';
  context.font = '900 112px system-ui, sans-serif';
  context.lineJoin = 'round';
  context.lineWidth = 10;
  context.strokeStyle = '#173d62';
  context.strokeText('BONUS!', canvas.width / 2, 100);
  context.fillStyle = '#fff3a6';
  context.fillText('BONUS!', canvas.width / 2, 100);
  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  return texture;
}

function ribbon(): Mesh<BufferGeometry, MeshBasicMaterial> {
  const geometry = new BufferGeometry();
  const positions = new Float32Array((48 + 1) * 2 * 3);
  const indices: number[] = [];
  for (let index = 0; index < 48; index++) {
    const a = index * 2;
    indices.push(a, a + 2, a + 1, a + 1, a + 2, a + 3);
  }
  geometry.setAttribute('position', new Float32BufferAttribute(positions, 3));
  geometry.setIndex(indices);
  const material = new MeshBasicMaterial({
    color: 0x3cecff,
    transparent: true,
    opacity: 0.48,
    side: 2,
    depthWrite: false,
  });
  return new Mesh(geometry, material);
}

export class SpaceVisual {
  readonly group = new Group();
  readonly ramp = new Group();
  readonly banner = new Group();
  private readonly stars: LineSegments<BufferGeometry, LineBasicMaterial>;
  private lowGraphics = false;
  private readonly bannerGeometry = new BoxGeometry(1, 1, 1);
  private readonly bannerMaterial = new MeshBasicMaterial({
    color: 0x72eaff,
    toneMapped: false,
    fog: false,
  });
  private readonly bannerSign = new Mesh(
    new PlaneGeometry(11, 2.6),
    new MeshBasicMaterial({
      map: bonusBannerTexture() ?? new TextureLoader().load(spaceBonusBanner()),
      transparent: true,
      depthWrite: false,
      toneMapped: false,
      fog: false,
      side: 2,
    }),
  );
  private readonly missedShip = new Sprite(
    new SpriteMaterial({
      map: new TextureLoader().load(
        new URL('../../icons/Space_Ship.png', import.meta.url).href,
      ),
      transparent: true,
      depthWrite: false,
      toneMapped: false,
      fog: false,
    }),
  );
  private readonly pickupGlowMap = pickupGlowTexture();
  private readonly pickupHalos = Array.from({ length: 2 }, () => {
    const halo = new Sprite(
      new SpriteMaterial({
        map: this.pickupGlowMap,
        color: 0x74efff,
        transparent: true,
        opacity: 0.65,
        depthWrite: false,
        blending: AdditiveBlending,
        toneMapped: false,
        fog: false,
      }),
    );
    halo.scale.setScalar(SPACE.pickupScale * 1.65);
    this.group.add(halo);
    return halo;
  });
  private readonly shots = Array.from({ length: 96 }, () => {
    const mesh = new Mesh(
      new PlaneGeometry(0.22, 1.4),
      new MeshBasicMaterial({
        color: 0xb6fbff,
        transparent: true,
        opacity: 0.95,
        blending: AdditiveBlending,
        depthWrite: false,
        toneMapped: false,
        fog: false,
      }),
    );
    mesh.rotation.x = -Math.PI / 2;
    this.group.add(mesh);
    return mesh;
  });
  private readonly enemyShotGeometry = new SphereGeometry(0.35, 8, 6);
  private readonly enemyShotMaterial = new MeshBasicMaterial({
    color: 0xff607d,
    transparent: true,
    opacity: 0.95,
    toneMapped: false,
    fog: false,
  });
  private readonly enemyShots = Array.from(
    { length: SPACE.enemyProjectilePool },
    () => {
      const mesh = new Mesh(this.enemyShotGeometry, this.enemyShotMaterial);
      mesh.visible = false;
      this.group.add(mesh);
      return mesh;
    },
  );
  private readonly pickups = Array.from({ length: 2 }, () => {
    const pickup = icon('fire');
    this.group.add(pickup);
    return pickup;
  });
  private readonly rampIcon = icon('turbo');
  private readonly rampRoad = ribbon();
  private readonly rampEdges = [ribbon(), ribbon()];
  private readonly rampMarkings = Array.from({ length: 8 }, () => {
    const mesh = new Mesh<PlaneGeometry, MeshBasicMaterial>(
      new PlaneGeometry(0.15, 1.5),
      new MeshBasicMaterial({
        color: 0xffffff,
        transparent: true,
        opacity: 0.8,
        side: 2,
      }),
    );
    mesh.rotation.x = -Math.PI / 2;
    this.ramp.add(mesh);
    return mesh;
  });

  constructor() {
    this.banner.name = 'space-bonus-banner';
    const beam = new Mesh(this.bannerGeometry, this.bannerMaterial);
    beam.position.set(0, 7.2, 0);
    beam.scale.set(14, 0.25, 0.4);
    this.banner.add(beam);
    for (const side of [-1, 1]) {
      const post = new Mesh(this.bannerGeometry, this.bannerMaterial);
      post.position.set(side * 6.8, 3.6, 0);
      post.scale.set(0.3, 7.2, 0.4);
      this.banner.add(post);
    }
    this.bannerSign.name = 'space-bonus-banner-sign';
    this.bannerSign.position.set(0, 6.4, 0.3);
    this.banner.add(this.bannerSign);
    this.missedShip.name = 'space-missed-ship';
    this.missedShip.position.set(4.6, 6.4, 0.6);
    this.missedShip.scale.setScalar(2.3);
    this.missedShip.visible = false;
    this.banner.add(this.missedShip);
    const positions = new Float32Array(240 * 2 * 3);
    const colors = new Float32Array(240 * 2 * 3);
    for (let index = 0; index < 240; index++) {
      const x = ((index * 127.31) % 85) - 42.5;
      const y = -3 - (index % 5);
      const z = ((index * 53.73) % 125) - 95;
      positions.set([x, y, z, x, y, z - 0.4], index * 6);
      const color = new Color(
        index % 5 === 0 ? 0x9b9dff : index % 3 === 0 ? 0x71eeff : 0xffffff,
      );
      colors.set(
        [color.r, color.g, color.b, color.r, color.g, color.b],
        index * 6,
      );
    }
    const geometry = new BufferGeometry();
    geometry.setAttribute('position', new Float32BufferAttribute(positions, 3));
    geometry.setAttribute('color', new Float32BufferAttribute(colors, 3));
    this.stars = new LineSegments(
      geometry,
      new LineBasicMaterial({
        vertexColors: true,
        transparent: true,
        opacity: 0.9,
        depthWrite: false,
        toneMapped: false,
        blending: AdditiveBlending,
        fog: false,
        depthTest: false,
      }),
    );
    this.stars.renderOrder = 1001;
    this.group.add(this.stars);
    this.ramp.add(this.rampRoad, ...this.rampEdges, this.rampIcon);
    this.rampRoad.material.color.setHex(0x143963);
    this.rampRoad.material.opacity = 0.95;
    for (const edge of this.rampEdges) edge.material.opacity = 1;
    this.group.visible = false;
    this.ramp.visible = false;
    this.banner.visible = false;
  }

  setLowGraphics(low: boolean): void {
    this.lowGraphics = low;
    this.stars.geometry.setDrawRange(0, low ? 240 : 480);
  }

  update(model: GameModel, dt: number): void {
    const launch = model.space.phase === 'launch';
    const launchFade = launch
      ? Math.max(
          0,
          Math.min(
            1,
            (model.space.phaseTime / SPACE.launchDuration - 0.45) / 0.55,
          ),
        )
      : 0;
    this.group.visible = model.space.active && (!launch || launchFade > 0);
    const ramp = model.spaceRamp;
    this.updateBanner(model, ramp);
    if (this.group.visible) {
      const flight = model.space.phase === 'flight';
      const combatEntry =
        model.space.phase === 'battle' && model.space.phaseTime < 1.2;
      const position = this.stars.geometry.getAttribute('position');
      for (
        let index = 0;
        index < (this.lowGraphics ? 120 : position.count / 2);
        index++
      ) {
        const motion = spaceStarMotion(
          flight || launch || combatEntry,
          index,
          launch
            ? launchFade
            : flight
              ? spaceFlightIntensity(model.space.phaseTime)
              : combatEntry
                ? spaceCombatIntensity(model.space.phaseTime)
                : 1,
        );
        const z = position.getZ(index * 2) + dt * motion.speed;
        const head = z > 30 ? -100 : z;
        position.setZ(index * 2, head);
        position.setZ(index * 2 + 1, head - motion.length);
      }
      position.needsUpdate = true;
      this.stars.material.opacity = launch
        ? launchFade * 0.75
        : flight
          ? 0.65 + 0.3 * spaceFlightIntensity(model.space.phaseTime)
          : combatEntry
            ? 0.65 + 0.3 * spaceCombatIntensity(model.space.phaseTime)
            : 0.65;
      for (const [index, mesh] of this.shots.entries()) {
        const shot = model.space.bullets[index]!;
        mesh.visible = shot.active;
        if (shot.active) mesh.position.set(shot.x, 1.4, shot.z);
      }
      for (const [index, mesh] of this.enemyShots.entries()) {
        const shot = model.space.enemyShots[index]!;
        mesh.visible = shot.active;
        if (shot.active) mesh.position.set(shot.x, 1.3, shot.z);
      }
      for (const [index, sprite] of this.pickups.entries()) {
        const pickup = model.space.pickups[index]!;
        const halo = this.pickupHalos[index]!;
        sprite.visible = pickup.active && flight;
        halo.visible = sprite.visible;
        if (sprite.visible) {
          sprite.scale.setScalar(
            pickup.big ? SPACE.bigPickupScale : SPACE.pickupScale,
          );
          sprite.position.set(pickup.x, 1.5, pickup.z);
        }
        if (halo.visible) {
          halo.scale.setScalar(
            (pickup.big ? SPACE.bigPickupScale : SPACE.pickupScale) * 1.5,
          );
          halo.position.set(pickup.x, 1.4, pickup.z);
        }
      }
    }
    this.ramp.visible =
      !!ramp &&
      spaceRoadVisible(
        model.space.active,
        model.space.phase,
        model.space.phaseTime,
      ) &&
      model.status === 'playing' &&
      model.distance - ramp!.at > -200 &&
      model.distance - ramp!.end < 85;
    if (!ramp || !this.ramp.visible) return;
    const reference = model.distance - CONFIG.playerZ;
    const origin = roadPoint(
      ramp.at,
      reference,
      model.levelConfig.bend,
      model.level,
    );
    const height = (world: number) =>
      splitProfile(world, model.level, 1, model.environment).height +
      spaceRampHeight(world, ramp.at);
    const update = (mesh: Mesh, width: number, offset: number) => {
      const position = mesh.geometry.getAttribute('position');
      for (let index = 0; index < position.count / 2; index++) {
        const world =
          ramp.at + (index / (position.count / 2 - 1)) * SPACE.rampLength;
        const point = roadPoint(
          world,
          reference,
          model.levelConfig.bend,
          model.level,
        );
        for (const [sideIndex, side] of [-1, 1].entries()) {
          position.setXYZ(
            index * 2 + sideIndex,
            point.x -
              origin.x +
              (offset + (side * width) / 2) * Math.cos(point.heading),
            height(world) + 0.08,
            point.z - (offset + (side * width) / 2) * Math.sin(point.heading),
          );
        }
      }
      position.needsUpdate = true;
      mesh.geometry.computeVertexNormals();
      mesh.geometry.computeBoundingSphere();
    };
    this.ramp.position.set(origin.x, 0, 0);
    update(this.rampRoad, 7.8, 0);
    update(this.rampEdges[0]!, 0.18, -3.8);
    update(this.rampEdges[1]!, 0.18, 3.8);
    for (const [index, mesh] of this.rampMarkings.entries()) {
      const world = ramp.at + 5 + index * 6;
      const point = roadPoint(
        world,
        reference,
        model.levelConfig.bend,
        model.level,
      );
      mesh.position.set(point.x - origin.x, height(world) + 0.12, point.z);
      mesh.rotation.set(-Math.PI / 2, 0, 0);
      mesh.rotation.y = point.heading;
    }
    const point = roadPoint(
      ramp.pickup,
      reference,
      model.levelConfig.bend,
      model.level,
      ramp.lane,
    );
    this.rampIcon.position.set(
      point.x - origin.x,
      height(ramp.pickup) + 1.6,
      point.z,
    );
    this.rampIcon.visible = model.distance - CONFIG.playerZ < ramp.pickup;
  }

  private updateBanner(
    model: GameModel,
    ramp:
      { at: number; end: number; pickup: number; banner: number } | undefined,
  ): void {
    this.banner.visible = false;
    this.missedShip.visible = false;
    if (!ramp) return;
    const world = model.distance - CONFIG.playerZ;
    if (
      !spaceBannerVisible(
        model.space.active,
        model.status === 'playing',
        world,
        ramp.banner,
      )
    )
      return;
    const point = roadPoint(
      ramp.banner,
      world,
      model.levelConfig.bend,
      model.level,
    );
    this.banner.visible = true;
    this.banner.position.set(
      point.x,
      splitProfile(ramp.banner, model.level, 1, model.environment).height +
        spaceRampHeight(ramp.banner, ramp.at),
      point.z,
    );
    this.banner.rotation.set(0, point.heading, 0);
    this.banner.scale.setScalar(1);
    this.missedShip.visible = model.spaceLaunch === 'missed';
  }

  dispose(): void {
    this.stars.geometry.dispose();
    this.stars.material.dispose();
    this.pickupGlowMap.dispose();
    for (const halo of this.pickupHalos) halo.material.dispose();
    this.bannerGeometry.dispose();
    this.bannerMaterial.dispose();
    this.bannerSign.geometry.dispose();
    this.bannerSign.material.map?.dispose();
    this.bannerSign.material.dispose();
    this.missedShip.material.map?.dispose();
    this.missedShip.material.dispose();
    for (const mesh of this.shots) {
      mesh.geometry.dispose();
      mesh.material.dispose();
    }
    this.enemyShotGeometry.dispose();
    this.enemyShotMaterial.dispose();
    for (const sprite of [...this.pickups, this.rampIcon]) {
      sprite.material.map?.dispose();
      sprite.material.dispose();
    }
    for (const mesh of [
      this.rampRoad,
      ...this.rampEdges,
      ...this.rampMarkings,
    ]) {
      mesh.geometry.dispose();
      mesh.material.dispose();
    }
  }
}
