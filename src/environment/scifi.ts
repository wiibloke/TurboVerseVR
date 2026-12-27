import {
  AdditiveBlending,
  BoxGeometry,
  CatmullRomCurve3,
  ConeGeometry,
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
import { CONFIG, roadPoint, roadWidth } from '../config/game.ts';
import { nebulaTexture } from './textures.ts';
import { sciFiMesaGeometry, stoneGeometry } from './geometry.ts';

const cyan = 0x5cecff;
const violet = 0xb478ff;

export class SciFiLandscape {
  readonly group = new Group();
  readonly nebula = nebulaTexture();
  private readonly islands: {
    group: Group;
    side: number;
    z: number;
    y: number;
    offset: number;
  }[] = [];
  private readonly buildings: {
    group: Group;
    side: number;
    z: number;
    y: number;
    offset: number;
  }[] = [];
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
    color: 0x26334f,
    roughness: 0.95,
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
    color: 0x172b55,
    roughness: 0.35,
    metalness: 0.35,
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
        opacity: 0.9,
        depthWrite: false,
      }),
  );
  private readonly rock = stoneGeometry();
  private readonly land = new CylinderGeometry(3.1, 2.6, 0.7, 12);
  private readonly trunk = new CylinderGeometry(0.12, 0.2, 1.4, 8);
  private readonly leaves = [
    new ConeGeometry(0.8, 1.2, 10),
    new ConeGeometry(0.6, 1.2, 10),
  ];
  private readonly tower = new BoxGeometry(2.2, 1, 2.2);
  private readonly crown = new CylinderGeometry(0.7, 1.4, 2.2, 6);
  private readonly fin = new BoxGeometry(0.22, 1, 0.4);
  private readonly ring = new TorusGeometry(1.6, 0.08, 6, 24);
  private readonly mesaShapes = [0, 1, 2].map((seed) =>
    sciFiMesaGeometry(seed),
  );
  private readonly mesaMaterial = new MeshStandardMaterial({
    vertexColors: true,
    roughness: 0.94,
    metalness: 0.08,
    emissive: 0x0b1830,
    emissiveIntensity: 0.35,
  });
  private readonly mesaRimMaterial = new MeshBasicMaterial({
    color: 0x54eaff,
    transparent: true,
    opacity: 0.7,
    depthWrite: false,
    toneMapped: false,
    side: DoubleSide,
  });
  private readonly crystalGeometry = new ConeGeometry(0.32, 1, 4);
  private readonly crystalDummy = new Object3D();
  private readonly crystalMaterial = new MeshBasicMaterial({
    color: 0x68eaff,
    toneMapped: false,
  });
  private lowGraphics = false;

  constructor() {
    this.group.name = 'sci-fi-landscape';
    this.group.visible = false;
    for (let index = 0; index < 20; index++) {
      const row = Math.floor(index / 2);
      const side = index % 2 === 0 ? -1 : 1;
      const distant = row % 3 === 2;
      const width = distant ? 17 + (row % 3) * 3 : 10 + (row % 3) * 3;
      const group = new Group();
      group.name = `sci-fi-mesa-${index + 1}`;
      const shape = this.mesaShapes[index % this.mesaShapes.length]!;
      const body = new Mesh(shape.body, this.mesaMaterial);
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
        y: distant ? -2 + (row % 2) : -5 - (row % 3) * 1.3,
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
      const side = index % 2 === 0 ? -1 : 1;
      const island = new Group();
      island.name = `sci-fi-island-${index + 1}`;
      const rock = new Mesh(this.rock, this.rockMaterial);
      rock.scale.set(3.2 + (index % 3) * 0.4, 3.5, 2.6);
      rock.position.y = -1.3;
      island.add(rock);
      const land = new Mesh(this.land, this.landMaterial);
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
          const leaves = new Mesh(this.leaves[crown]!, this.treeMaterial);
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
      this.group.add(island);
      this.islands.push({
        group: island,
        side,
        z: -35 - index * 19,
        y: 8 + (index % 3) * 5,
        offset: 22 + (index % 3) * 8,
      });
    }
    for (let index = 0; index < 10; index++) {
      const side = index % 2 === 0 ? -1 : 1;
      const building = new Group();
      building.name = `sci-fi-building-${index + 1}`;
      const height = 5 + (index % 4) * 2.5;
      const tower = new Mesh(this.tower, this.buildingMaterial);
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
      this.group.add(building);
      this.buildings.push({
        group: building,
        side,
        z: -22 - index * 15,
        y: 3 + (index % 3) * 3,
        offset: 20 + (index % 5) * 6,
      });
    }
  }

  setLowGraphics(low: boolean): void {
    this.lowGraphics = low;
    for (const [index, item] of this.mesas.entries()) {
      item.group.visible = !low || index % 4 < 2;
      item.crystals.visible = !low;
    }
    for (const [index, item] of this.islands.entries())
      item.group.visible = !low || index % 2 === 0;
    for (const [index, item] of this.buildings.entries())
      item.group.visible = !low || index % 2 === 0;
  }

  update(distance: number, time: number, bend: number, level: number): void {
    if (!this.group.visible) return;
    const reference = distance - CONFIG.playerZ;
    for (const item of this.mesas) {
      if (!item.group.visible) continue;
      const relative = ((((item.at - reference + 30) % 240) + 240) % 240) - 30;
      const world = reference + relative;
      const point = roadPoint(
        world,
        reference,
        bend,
        level,
        item.side * (roadWidth(world) / 2 + item.offset),
      );
      item.group.position.set(point.x, item.y, point.z);
      item.group.rotation.y = point.heading;
    }
    for (const [index, item] of this.islands.entries()) {
      if (this.lowGraphics && index % 2 !== 0) continue;
      const z = ((item.z + distance * 0.6) % 180) - 150;
      const world = distance - z;
      const point = roadPoint(
        world,
        reference,
        bend,
        level,
        item.side * (roadWidth(world) / 2 + item.offset),
      );
      item.group.position.set(
        point.x,
        item.y + Math.sin(time * 0.65 + index) * 0.7,
        point.z,
      );
      item.group.rotation.y = Math.sin(time * 0.2 + index) * 0.18;
    }
    for (const [index, item] of this.buildings.entries()) {
      if (this.lowGraphics && index % 2 !== 0) continue;
      const z = ((item.z + distance * 0.45) % 180) - 150;
      const world = distance - z;
      const point = roadPoint(
        world,
        reference,
        bend,
        level,
        item.side * (roadWidth(world) / 2 + item.offset),
      );
      item.group.position.set(
        point.x,
        item.y + Math.sin(time * 0.45 + index) * 0.4,
        point.z,
      );
      item.group.rotation.y = point.heading + (index % 2 === 0 ? 0.2 : -0.2);
    }
  }
}
