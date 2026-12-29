import {
  AdditiveBlending,
  BoxGeometry,
  CatmullRomCurve3,
  ConeGeometry,
  Color,
  CylinderGeometry,
  DoubleSide,
  Group,
  InstancedMesh,
  Mesh,
  MeshBasicMaterial,
  MeshStandardMaterial,
  Object3D,
  TorusGeometry,
  TubeGeometry,
  Vector3,
} from 'three';
import {
  CONFIG,
  roadPoint,
  roadWidth,
  splitProfile,
  splitRibbonGeometry,
} from '../config/game.ts';
import { nebulaTexture } from './textures.ts';
import { pineGeometry, sciFiMesaGeometry, stoneGeometry } from './geometry.ts';

const cyan = 0x5cecff;
const violet = 0xb478ff;
const ISLAND_MESAS = [0, 3, 4, 7, 8, 11, 12, 15];
const BUILDING_MESAS = [1, 2, 5, 6, 9, 10, 13, 14, 16, 17];

export function sciFiMesaOffset(
  world: number,
  level: number,
  bend: number,
  side: number,
  width: number,
  minimum: number,
): number {
  const extent = width * 1.08;
  const depth = width * 0.65 * 1.08 + 3;
  const center = roadPoint(world, world, bend, level);
  let offset = extent + 6;
  for (let sample = -2; sample <= 2; sample++) {
    const at = world + (sample * depth) / 2;
    const point = roadPoint(at, world, bend, level);
    const track = splitProfile(at, level, side, 'sci-fi');
    const branch = track.active
      ? splitRibbonGeometry(at, level, side, track.lanes * 4)
      : undefined;
    const edge = Math.max(
      roadWidth(at) / 2,
      branch ? side * branch.offset + branch.width / 2 : 0,
    );
    const drift = side * (point.x - center.x);
    offset = Math.max(offset, extent + 6 + drift + edge - roadWidth(world) / 2);
  }
  return Math.max(minimum, offset);
}

export class SciFiLandscape {
  readonly group = new Group();
  nebula = nebulaTexture();
  private native = false;
  private readonly islands: Group[] = [];
  private readonly buildings: Group[] = [];
  private readonly skyline = new InstancedMesh(
    new BoxGeometry(1, 1, 1),
    new MeshStandardMaterial({
      color: 0x243a85,
      roughness: 0.35,
      metalness: 0.65,
      emissive: 0x172b65,
      emissiveIntensity: 0.4,
    }),
    24,
  );
  private readonly skylineLights = new InstancedMesh(
    new BoxGeometry(1, 1, 1),
    new MeshBasicMaterial({ color: 0xffffff, toneMapped: false }),
    24,
  );
  private readonly skylineDummy = new Object3D();
  private readonly floatingRings = new InstancedMesh(
    new TorusGeometry(1, 0.025, 6, 32),
    new MeshBasicMaterial({ color: 0xffffff, toneMapped: false }),
    20,
  );
  private readonly mesas: {
    group: Group;
    crystals: Group;
    side: number;
    at: number;
    width: number;
    offset: number;
    y: number;
  }[] = [];
  private readonly rockMaterial = new MeshStandardMaterial({
    color: 0x34445d,
    roughness: 0.7,
    metalness: 0.12,
    emissive: 0x102344,
    emissiveIntensity: 0.35,
  });
  private readonly landMaterial = new MeshStandardMaterial({
    color: 0x246b64,
    roughness: 0.9,
    emissive: 0x123d46,
    emissiveIntensity: 0.3,
  });
  private readonly treeMaterial = new MeshStandardMaterial({
    color: 0x43b6a0,
    roughness: 0.8,
    emissive: 0x174d58,
    emissiveIntensity: 0.25,
  });
  private readonly buildingMaterial = new MeshStandardMaterial({
    color: 0x253b60,
    roughness: 0.28,
    metalness: 0.65,
    emissive: 0x14264a,
    emissiveIntensity: 0.35,
  });
  private readonly neon = [cyan, violet].map(
    (color) =>
      new MeshBasicMaterial({
        color,
        toneMapped: false,
        blending: AdditiveBlending,
        transparent: true,
        opacity: 0.65,
        depthWrite: false,
      }),
  );
  private readonly rock = stoneGeometry();
  private readonly land = new CylinderGeometry(3.1, 2.6, 0.7, 12);
  private readonly trunk = new CylinderGeometry(0.12, 0.2, 1.4, 8);
  private readonly leaves = pineGeometry();
  private readonly tower = new BoxGeometry(2.2, 1, 2.2);
  private readonly crown = new CylinderGeometry(0.7, 1.4, 2.2, 6);
  private readonly fin = new BoxGeometry(0.22, 1, 0.4);
  private readonly ring = new TorusGeometry(1.6, 0.08, 6, 24);
  private readonly mesaShapes = [0, 1, 2].map((seed) =>
    sciFiMesaGeometry(seed),
  );
  private readonly mesaMaterial = new MeshStandardMaterial({
    vertexColors: true,
    roughness: 0.7,
    metalness: 0.18,
    emissive: 0x0b1830,
    emissiveIntensity: 0.35,
  });
  private readonly mesaRimMaterial = new MeshBasicMaterial({
    color: 0x54eaff,
    transparent: true,
    opacity: 0.5,
    depthWrite: false,
    toneMapped: false,
    side: DoubleSide,
  });
  private readonly crystalGeometry = new ConeGeometry(0.32, 1, 4);
  private readonly crystalDummy = new Object3D();
  private readonly crystalMaterial = new MeshStandardMaterial({
    color: 0x68b8ff,
    roughness: 0.12,
    metalness: 0.55,
    emissive: 0x124d84,
    emissiveIntensity: 0.65,
  });
  constructor() {
    this.group.name = 'sci-fi-landscape';
    this.group.visible = false;
    this.skyline.name = 'sci-fi-skyline';
    this.skylineLights.name = 'sci-fi-skyline-lights';
    this.floatingRings.name = 'sci-fi-floating-rings';
    this.skyline.frustumCulled = false;
    this.skylineLights.frustumCulled = false;
    this.floatingRings.frustumCulled = false;
    for (let index = 0; index < this.floatingRings.count; index++)
      this.floatingRings.setColorAt(
        index,
        new Color(index % 3 === 0 ? 0xff45df : 0x65f5ff),
      );
    for (let index = 0; index < this.skylineLights.count; index++)
      this.skylineLights.setColorAt(
        index,
        new Color(index % 3 === 0 ? 0xff45df : 0x65f5ff),
      );
    this.group.add(this.skyline, this.skylineLights, this.floatingRings);
    for (let index = 0; index < 20; index++) {
      const row = Math.floor(index / 2);
      const side = index % 2 === 0 ? -1 : 1;
      const distant = row % 3 === 2;
      const width = distant ? 17 + (row % 3) * 3 : 10 + (row % 3) * 3;
      const group = new Group();
      group.name = `sci-fi-mesa-${index + 1}`;
      const shape = this.mesaShapes[index % this.mesaShapes.length]!;
      const body = new Mesh(shape.body, this.mesaMaterial);
      body.name = 'mesa-body';
      const rim = new Mesh(shape.rim, this.mesaRimMaterial);
      for (const mesh of [body, rim])
        mesh.scale.set(width, distant ? 1.4 : 1.8, width * 0.65);
      rim.name = 'mesa-neon-rim';
      group.add(body, rim);
      const crystals = new Group();
      crystals.name = 'mesa-crystals';
      if (!distant && row % 2 === 0) {
        const shards = new InstancedMesh(
          this.crystalGeometry,
          this.crystalMaterial,
          3,
        );
        for (let crystal = 0; crystal < 3; crystal++) {
          this.crystalDummy.position.set(
            -width * 0.28 + crystal * width * 0.14,
            0.45 + (crystal === 1 ? 0.3 : 0),
            width * (0.1 + (crystal % 2) * 0.13),
          );
          this.crystalDummy.scale.set(
            0.75 + crystal * 0.15,
            0.9 + (crystal === 1 ? 0.6 : 0),
            0.75,
          );
          this.crystalDummy.rotation.z = (crystal - 1) * 0.22;
          this.crystalDummy.updateMatrix();
          shards.setMatrixAt(crystal, this.crystalDummy.matrix);
        }
        shards.instanceMatrix.needsUpdate = true;
        crystals.add(shards);
      }
      group.add(crystals);
      this.group.add(group);
      this.mesas.push({
        group,
        crystals,
        side,
        at: row * 24 + (side === 1 ? 7 : 0),
        width,
        offset: distant ? 28 + width * 0.7 : 7 + width * 0.7,
        y: distant ? 1.5 + (row % 2) : (row % 3) * 0.75,
      });
    }
    const strips = Array.from({ length: 4 }, (_, strip) => {
      const angle = (strip / 4) * Math.PI * 2;
      const curve = new CatmullRomCurve3([
        new Vector3(Math.cos(angle) * 0.7, -4.3, Math.sin(angle) * 0.7),
        new Vector3(
          Math.cos(angle + 0.2) * 2.1,
          -1.8,
          Math.sin(angle + 0.2) * 1.8,
        ),
        new Vector3(
          Math.cos(angle - 0.15) * 2.8,
          0.7,
          Math.sin(angle - 0.15) * 2.1,
        ),
        new Vector3(Math.cos(angle) * 2.4, 2.1, Math.sin(angle) * 1.8),
      ]);
      return new TubeGeometry(curve, 18, 0.065, 6, false);
    });
    for (let index = 0; index < 8; index++) {
      const island = new Group();
      island.name = `sci-fi-island-${index + 1}`;
      const rock = new Mesh(this.rock, this.rockMaterial);
      rock.name = 'island-rock';
      rock.scale.set(3.2 + (index % 3) * 0.4, 3.5, 2.6);
      rock.position.y = -1.3;
      island.add(rock);
      const land = new Mesh(this.land, this.landMaterial);
      land.name = 'island-land';
      land.position.y = 1.8;
      island.add(land);
      for (let tree = 0; tree < 4; tree++) {
        const trunk = new Mesh(this.trunk, this.rockMaterial);
        trunk.position.set(
          Math.cos(tree * 2.1) * 1.6,
          2.8,
          Math.sin(tree * 2.1) * 1.2,
        );
        island.add(trunk);
        for (let crown = 0; crown < 2; crown++) {
          const leaves = new Mesh(this.leaves, this.treeMaterial);
          leaves.position.set(
            trunk.position.x,
            3.3 + crown * 0.6,
            trunk.position.z,
          );
          island.add(leaves);
        }
      }
      for (let strip = 0; strip < 4; strip++) {
        const neon = new Mesh(strips[strip]!, this.neon[index % 2]!);
        neon.name = 'island-neon-strip';
        neon.rotation.y = -index * 0.4;
        island.add(neon);
      }
      island.position.set((index % 2 === 0 ? -1 : 1) * 1.2, 4, index % 3);
      island.rotation.y = (index % 2 === 0 ? -1 : 1) * 0.18;
      this.mesas[ISLAND_MESAS[index]!]!.group.add(island);
      this.islands.push(island);
    }
    for (let index = 0; index < 10; index++) {
      const building = new Group();
      building.name = `sci-fi-building-${index + 1}`;
      const height = 5 + (index % 4) * 2.5;
      const tower = new Mesh(this.tower, this.buildingMaterial);
      tower.name = 'building-tower';
      tower.scale.y = height;
      building.add(tower);
      const crown = new Mesh(this.crown, this.buildingMaterial);
      crown.position.y = height / 2 + 0.8;
      building.add(crown);
      for (const edge of [-1, 1]) {
        const fin = new Mesh(this.fin, this.neon[index % 2]!);
        fin.scale.y = height * 0.85;
        fin.position.set(edge * 1.25, 0, 1.2);
        fin.rotation.z = edge * 0.12;
        building.add(fin);
      }
      const ring = new Mesh(this.ring, this.neon[(index + 1) % 2]!);
      ring.rotation.x = Math.PI / 2;
      ring.position.y = height / 2 - 0.4;
      building.add(ring);
      building.position.set(
        ((index % 3) - 1) * 2,
        height / 2 + 0.04,
        (index % 2 === 0 ? -1 : 1) * 2,
      );
      building.rotation.y = (index % 2 === 0 ? -1 : 1) * 0.2;
      this.mesas[BUILDING_MESAS[index]!]!.group.add(building);
      this.buildings.push(building);
    }
  }

  setLowGraphics(low: boolean): void {
    this.skyline.count = low ? 12 : 24;
    this.skylineLights.count = low ? 12 : 24;
    this.floatingRings.count = low ? 10 : 20;
    for (const [index, item] of this.mesas.entries()) {
      item.group.visible = !low || index % 4 < 2;
      item.crystals.visible = !low;
    }
    for (const [index, group] of this.islands.entries())
      group.visible = !low || index % 2 === 0;
    for (const [index, group] of this.buildings.entries())
      group.visible = !low || index % 2 === 0;
  }

  setNative(native: boolean): void {
    this.native = native;
    if (native && this.nebula.image.width < 1024) {
      this.nebula.dispose();
      this.nebula = nebulaTexture(1024, 512);
    }
  }

  update(
    distance: number,
    _time: number,
    bend: number,
    level: number,
    branch = 1,
  ): void {
    if (!this.group.visible) return;
    const reference = distance - CONFIG.playerZ;
    for (let index = 0; index < this.skyline.count; index++) {
      const side = index % 2 === 0 ? -1 : 1;
      const z = -115 - ((index * 29 + distance * 0.75) % 270);
      const height = 15 + (index % 5) * 8;
      const width = 4 + (index % 3) * 1.5;
      const point = roadPoint(
        reference - z,
        reference,
        bend,
        level,
        side * (65 + (index % 4) * 14),
      );
      this.skylineDummy.position.set(point.x, height / 2 + 4, point.z);
      this.skylineDummy.rotation.set(0, point.heading, 0);
      this.skylineDummy.scale.set(width, height, width * 0.75);
      this.skylineDummy.updateMatrix();
      this.skyline.setMatrixAt(index, this.skylineDummy.matrix);
      this.skylineDummy.position.set(
        point.x + Math.cos(point.heading) * side * width * 0.28,
        height / 2 + 4,
        point.z + width * 0.4,
      );
      this.skylineDummy.scale.set(0.16, height * 0.78, 0.16);
      this.skylineDummy.updateMatrix();
      this.skylineLights.setMatrixAt(index, this.skylineDummy.matrix);
    }
    this.skyline.instanceMatrix.needsUpdate = true;
    this.skylineLights.instanceMatrix.needsUpdate = true;
    for (const [index, item] of this.mesas.entries()) {
      if (!item.group.visible) {
        if (index < this.floatingRings.count) {
          this.skylineDummy.scale.setScalar(0);
          this.skylineDummy.updateMatrix();
          this.floatingRings.setMatrixAt(index, this.skylineDummy.matrix);
        }
        continue;
      }
      const period = this.native ? 420 : 240;
      const at = this.native ? item.at * 1.75 : item.at;
      const relative =
        ((((at - reference + 30) % period) + period) % period) - 30;
      const world = reference + relative;
      const offset = sciFiMesaOffset(
        world,
        level,
        bend,
        item.side,
        item.width,
        item.offset,
      );
      const point = roadPoint(
        world,
        reference,
        bend,
        level,
        item.side * (roadWidth(world) / 2 + offset),
      );
      const track = splitProfile(world, level, branch, 'sci-fi');
      const lift = this.native ? (item.width >= 17 ? 4 : 1.5) : 0;
      item.group.position.set(point.x, track.height + item.y + lift, point.z);
      item.group.rotation.y = point.heading;
      if (index < this.floatingRings.count) {
        this.skylineDummy.position.set(
          point.x,
          track.height + item.y + lift + 0.1,
          point.z,
        );
        this.skylineDummy.rotation.set(Math.PI / 2, 0, point.heading);
        this.skylineDummy.scale.set(item.width * 1.08, item.width * 0.7, 1);
        this.skylineDummy.updateMatrix();
        this.floatingRings.setMatrixAt(index, this.skylineDummy.matrix);
      }
    }
    this.floatingRings.instanceMatrix.needsUpdate = true;
  }
}
