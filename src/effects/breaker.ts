import {
  CircleGeometry,
  BoxGeometry,
  AdditiveBlending,
  BufferGeometry,
  Color,
  ConeGeometry,
  CylinderGeometry,
  DoubleSide,
  Float32BufferAttribute,
  FrontSide,
  Group,
  IcosahedronGeometry,
  InstancedMesh,
  LineBasicMaterial,
  LineSegments,
  Mesh,
  MeshBasicMaterial,
  MeshStandardMaterial,
  Object3D,
  PlaneGeometry,
  SphereGeometry,
  TorusGeometry,
} from 'three';
import { CONFIG } from '../config/game.ts';
import { BREAKER, type TunnelBreaker } from '../game/breaker.ts';
import {
  glowTexture,
  surfaceTexture,
  tunnelStoneTexture,
} from '../environment/textures.ts';
import { createCar, setCarLighting, type Car } from '../player/car.ts';

export function breakerSceneryZ(base: number, scroll: number): number {
  return ((((base + 100 + scroll) % 180) + 180) % 180) - 100;
}

export class BreakerVisual {
  readonly group = new Group();
  private readonly portal = new Group();
  private readonly portalMaterial = new MeshBasicMaterial({
    color: 0x66ffe0,
    transparent: true,
    opacity: 0,
    blending: AdditiveBlending,
    depthWrite: false,
    toneMapped: false,
    fog: false,
  });
  private readonly portalLines = new LineBasicMaterial({
    color: 0xffc36a,
    transparent: true,
    opacity: 0,
    blending: AdditiveBlending,
    depthWrite: false,
    toneMapped: false,
    fog: false,
  });
  private readonly portalRings: Mesh[] = [];
  private readonly floor = new Mesh(
    new PlaneGeometry(BREAKER.wall * 2, BREAKER.roadLength),
    new MeshStandardMaterial({
      color: 0x344859,
      map: surfaceTexture('asphalt'),
      roughness: 0.9,
      emissive: 0x071321,
      emissiveIntensity: 0.5,
      fog: false,
    }),
  );
  private readonly laneMaterial = new MeshBasicMaterial({
    color: 0xa9dbe7,
    toneMapped: false,
    fog: false,
  });
  private readonly wallTexture = tunnelStoneTexture();
  private readonly ceilingTexture = this.wallTexture.clone();
  private readonly wallMaterial = new MeshStandardMaterial({
    color: 0xb6aaa0,
    map: this.wallTexture,
    bumpMap: this.wallTexture,
    bumpScale: 0.28,
    roughness: 0.95,
    fog: false,
  });
  private readonly ceiling = new Mesh(
    new PlaneGeometry(BREAKER.wall * 2, BREAKER.roadLength),
    new MeshStandardMaterial({
      color: 0x8b8178,
      map: this.ceilingTexture,
      bumpMap: this.ceilingTexture,
      bumpScale: 0.12,
      roughness: 0.9,
      fog: false,
      side: FrontSide,
    }),
  );
  private readonly ceilingLights = new Group();
  private readonly scenery = new Group();
  private readonly sceneryDummy = new Object3D();
  private readonly sceneryInstances: {
    mesh: InstancedMesh;
    bases: number[];
  }[] = [];
  private readonly waterMaterial = new MeshStandardMaterial({
    color: 0x2898ab,
    emissive: 0x0b4559,
    emissiveIntensity: 0.55,
    metalness: 0.65,
    roughness: 0.18,
    transparent: true,
    opacity: 0.85,
    depthWrite: false,
    side: DoubleSide,
    fog: false,
  });
  private readonly rippleMaterial = new MeshBasicMaterial({
    color: 0x8ae8ee,
    transparent: true,
    opacity: 0.35,
    depthWrite: false,
    toneMapped: false,
    fog: false,
  });
  private readonly lanes = new InstancedMesh(
    new BoxGeometry(0.14, 0.05, 2.5),
    this.laneMaterial,
    5 * 28,
  );
  private readonly laneDummy = new Object3D();
  private readonly railMaterial = new MeshBasicMaterial({
    color: 0x64ff9b,
    toneMapped: false,
    fog: false,
  });
  private readonly cars: Car[] = [];
  private readonly funnel = new Group();
  private readonly funnelSurfaceMaterial = new MeshBasicMaterial({
    color: 0x31ffcf,
    transparent: true,
    opacity: 0.24,
    side: DoubleSide,
    blending: AdditiveBlending,
    depthWrite: false,
    toneMapped: false,
    fog: false,
  });
  private readonly funnelLineMaterial = new LineBasicMaterial({
    color: new Color(0x62ffdd).multiplyScalar(2),
    transparent: true,
    opacity: 0.95,
    blending: AdditiveBlending,
    depthWrite: false,
    toneMapped: false,
    fog: false,
  });
  private readonly funnelParticles = new InstancedMesh(
    new SphereGeometry(0.1, 6, 4),
    new MeshBasicMaterial({ color: 0xffe693, toneMapped: false, fog: false }),
    16,
  );
  private readonly funnelRings = new InstancedMesh(
    new TorusGeometry(1, 0.055, 6, 48),
    new MeshBasicMaterial({
      color: new Color(0x5dffe1).multiplyScalar(1.8),
      transparent: true,
      opacity: 0.95,
      blending: AdditiveBlending,
      depthWrite: false,
      toneMapped: false,
      fog: false,
    }),
    4,
  );
  private readonly funnelGlow = new Mesh(
    new SphereGeometry(0.8, 16, 10),
    new MeshBasicMaterial({
      color: 0x68fff0,
      transparent: true,
      opacity: 0.55,
      blending: AdditiveBlending,
      depthWrite: false,
      toneMapped: false,
      fog: false,
    }),
  );
  private readonly funnelBloom = new Mesh(
    new PlaneGeometry(10, 12),
    new MeshBasicMaterial({
      color: new Color(0x2dffd7).multiplyScalar(1.6),
      map: glowTexture(),
      transparent: true,
      opacity: 0.45,
      blending: AdditiveBlending,
      depthWrite: false,
      toneMapped: false,
      fog: false,
    }),
  );
  private readonly funnelDummy = new Object3D();
  private readonly funnelRingColor = new Color();
  private readonly shots: Mesh[] = [];

  constructor() {
    this.group.name = 'tunnel-breaker';
    this.group.visible = false;
    this.portal.name = 'breaker-morph-portal';
    for (let index = 0; index < 4; index++) {
      const ring = new Mesh(
        new TorusGeometry(1, 0.025, 6, 80),
        this.portalMaterial,
      );
      ring.scale.set(10.8 + index * 0.18, 4.4 + index * 0.12, 1);
      ring.position.set(0, 4.45, index * 3);
      ring.name = `breaker-morph-ring-${index + 1}`;
      this.portal.add(ring);
      this.portalRings.push(ring);
    }
    const portalLines = new Float32BufferAttribute(64 * 6, 3);
    for (let index = 0; index < 64; index++) {
      const angle = (index / 64) * Math.PI * 2;
      const x = Math.cos(angle) * 10.8;
      const y = 4.45 + Math.sin(angle) * 4.4;
      portalLines.setXYZ(index * 2, x, y, 0);
      portalLines.setXYZ(index * 2 + 1, x * 1.07, 4.45 + (y - 4.45) * 1.07, 13);
    }
    const streaks = new LineSegments(
      new BufferGeometry().setAttribute('position', portalLines),
      this.portalLines,
    );
    streaks.name = 'breaker-morph-streaks';
    this.portal.add(streaks);
    this.portal.visible = false;
    this.group.add(this.portal);
    this.floor.name = 'breaker-road';
    this.floor.rotation.x = -Math.PI / 2;
    this.floor.position.set(0, 0, BREAKER.roadCenterZ);
    this.floor.material.map?.repeat.set(2, 8);
    this.group.add(this.floor);
    this.wallMaterial.map?.repeat.set(BREAKER.roadLength / 6, 1);
    this.ceiling.name = 'breaker-ceiling';
    this.ceiling.rotation.x = Math.PI / 2;
    this.ceiling.position.set(0, CONFIG.tunnelHeight, BREAKER.roadCenterZ);
    this.ceiling.material.map?.repeat.set(1, BREAKER.roadLength / 6);
    this.group.add(this.ceiling);
    this.ceilingLights.name = 'breaker-ceiling-lights';
    for (let index = 0; index < 4; index++) {
      const light = new Mesh(
        new BoxGeometry(1.6, 0.12, 0.35),
        new MeshBasicMaterial({
          color: 0xffd27d,
          toneMapped: false,
          fog: false,
        }),
      );
      light.position.set(0, CONFIG.tunnelHeight - 0.3, -12 - index * 22);
      this.ceilingLights.add(light);
    }
    this.group.add(this.ceilingLights);
    this.scenery.name = 'breaker-outside-scenery';
    const ground = new Mesh(
      new PlaneGeometry(120, BREAKER.roadLength + 40),
      new MeshStandardMaterial({
        color: 0x203b49,
        map: surfaceTexture('gravel'),
        roughness: 1,
        fog: false,
      }),
    );
    ground.name = 'breaker-cavern-floor';
    ground.rotation.x = -Math.PI / 2;
    ground.position.set(0, -0.8, BREAKER.roadCenterZ + 10);
    ground.material.map?.repeat.set(14, 24);
    this.scenery.add(ground);
    const rocks = new InstancedMesh(
      new IcosahedronGeometry(1, 0),
      new MeshStandardMaterial({
        color: 0xffffff,
        roughness: 1,
        flatShading: true,
        fog: false,
      }),
      112,
    );
    rocks.name = 'breaker-cavern-rocks';
    const rockColor = new Color();
    const crystals = new InstancedMesh(
      new ConeGeometry(0.65, 2.5, 5),
      new MeshStandardMaterial({
        color: 0x71f4ed,
        emissive: 0x178a9b,
        emissiveIntensity: 0.8,
        roughness: 0.25,
        metalness: 0.2,
        fog: false,
      }),
      48,
    );
    crystals.name = 'breaker-cavern-crystals';
    const pipes = new InstancedMesh(
      new CylinderGeometry(0.22, 0.22, 6, 8),
      new MeshStandardMaterial({
        color: 0x7b8b8a,
        roughness: 0.55,
        metalness: 0.65,
        fog: false,
      }),
      16,
    );
    pipes.name = 'breaker-cavern-pipes';
    const lamps = new InstancedMesh(
      new SphereGeometry(0.22, 8, 6),
      new MeshBasicMaterial({ color: 0xffc36a, toneMapped: false, fog: false }),
      16,
    );
    lamps.name = 'breaker-cavern-lamps';
    const stalagmites = new InstancedMesh(
      new ConeGeometry(0.8, 3.5, 7),
      new MeshStandardMaterial({
        color: 0x7b9caa,
        roughness: 0.8,
        flatShading: true,
        fog: false,
      }),
      48,
    );
    stalagmites.name = 'breaker-cavern-stalagmites';
    const stalactites = new InstancedMesh(
      new ConeGeometry(0.8, 3.5, 7),
      new MeshStandardMaterial({
        color: 0x607f91,
        roughness: 0.85,
        flatShading: true,
        fog: false,
      }),
      48,
    );
    stalactites.name = 'breaker-cavern-stalactites';
    const pools = new InstancedMesh(
      new CircleGeometry(1, 28),
      this.waterMaterial,
      16,
    );
    pools.name = 'breaker-cavern-pools';
    pools.userData.transparent = true;
    pools.userData.depthWrite = false;
    const ripples = new InstancedMesh(
      new TorusGeometry(1, 0.025, 4, 28),
      this.rippleMaterial,
      32,
    );
    ripples.name = 'breaker-cavern-pool-ripples';
    ripples.userData.transparent = true;
    ripples.userData.depthWrite = false;
    const artifacts = new InstancedMesh(
      new BoxGeometry(1.4, 1.4, 1.4),
      new MeshStandardMaterial({
        color: 0x6e6b60,
        roughness: 0.8,
        metalness: 0.2,
        fog: false,
      }),
      18,
    );
    artifacts.name = 'breaker-cavern-artifacts';
    const runes = new InstancedMesh(
      new TorusGeometry(0.5, 0.06, 5, 10),
      new MeshBasicMaterial({ color: 0xffd27d, toneMapped: false, fog: false }),
      18,
    );
    runes.name = 'breaker-cavern-artifact-runes';
    let rockIndex = 0;
    let crystalIndex = 0;
    for (const side of [-1, 1]) {
      for (let index = 0; index < 8; index++) {
        const z = 10 - index * 15;
        const x = side * (17 + (index % 3) * 3.5);
        for (let rock = 0; rock < 2; rock++) {
          this.sceneryDummy.position.set(
            x + (rock ? side * 3 : 0),
            -0.15,
            z + (rock ? 4 : 0),
          );
          this.sceneryDummy.rotation.set(index * 0.6, index + rock, 0.3);
          this.sceneryDummy.scale.set(
            2.5 + (index % 3),
            1.2 + (index % 2),
            2.8,
          );
          this.sceneryDummy.updateMatrix();
          rocks.setColorAt(
            rockIndex,
            rockColor.setHex(index % 2 ? 0x607d8b : 0x3b6075),
          );
          this.placeScenery(rocks, rockIndex++, z + (rock ? 4 : 0));
        }
        for (let crystal = 0; crystal < 3; crystal++) {
          this.sceneryDummy.position.set(
            x + (crystal - 1) * 1.15,
            0.6 + (crystal === 1 ? 0.4 : 0),
            z + (crystal % 2) * 0.8,
          );
          this.sceneryDummy.rotation.set(
            (crystal - 1) * 0.25,
            index,
            side * (crystal - 1) * 0.2,
          );
          this.sceneryDummy.scale.setScalar(crystal === 1 ? 1.25 : 0.7);
          this.sceneryDummy.updateMatrix();
          this.placeScenery(crystals, crystalIndex++, z + (crystal % 2) * 0.8);
        }
        const item = side < 0 ? index : index + 8;
        this.sceneryDummy.position.set(side * 15, 0.7, z - 4);
        this.sceneryDummy.rotation.set(Math.PI / 2, 0, side * 0.15);
        this.sceneryDummy.scale.setScalar(1);
        this.sceneryDummy.updateMatrix();
        this.placeScenery(pipes, item, z - 4);
        this.sceneryDummy.position.set(side * 14, 2, z - 4);
        this.sceneryDummy.rotation.set(0, 0, 0);
        this.sceneryDummy.updateMatrix();
        this.placeScenery(lamps, item, z - 4);
      }
    }
    for (const side of [-1, 1]) {
      for (let index = 0; index < 40; index++) {
        const z = 20 - index * 4.5;
        const x = side * (13.5 + (index % 6) * 3.3);
        const rock = rockIndex++;
        this.sceneryDummy.position.set(x, -0.3 + (index % 3) * 0.15, z);
        this.sceneryDummy.rotation.set(index * 0.7, index * 1.3, index * 0.23);
        const size = 0.7 + (index % 4) * 0.5;
        this.sceneryDummy.scale.set(size * 1.3, size * 0.85, size);
        this.sceneryDummy.updateMatrix();
        rocks.setColorAt(
          rock,
          rockColor.setHex(
            [0x486475, 0x76939b, 0x355365, 0x8d9d9b][index % 4]!,
          ),
        );
        this.placeScenery(rocks, rock, z);
      }
      for (let index = 0; index < 24; index++) {
        const slot = (side < 0 ? 0 : 24) + index;
        const z = 18 - index * 7;
        const x = side * (14 + (index % 5) * 3.4);
        this.sceneryDummy.position.set(x, 0.3 + (index % 3) * 0.3, z);
        this.sceneryDummy.rotation.set(
          ((index % 3) - 1) * 0.18,
          index * 0.8,
          side * 0.15,
        );
        this.sceneryDummy.scale.set(
          0.7 + (index % 3) * 0.25,
          0.8 + (index % 4) * 0.45,
          0.75,
        );
        this.sceneryDummy.updateMatrix();
        this.placeScenery(stalagmites, slot, z);
        this.sceneryDummy.position.set(
          x + side * 1.3,
          7.8 + (index % 3) * 0.6,
          z - 2,
        );
        this.sceneryDummy.rotation.set(
          Math.PI + (index % 2) * 0.12,
          index,
          side * 0.1,
        );
        this.sceneryDummy.scale.set(
          0.65 + (index % 2) * 0.3,
          0.7 + (index % 4) * 0.3,
          0.7,
        );
        this.sceneryDummy.updateMatrix();
        this.placeScenery(stalactites, slot, z - 2);
      }
      for (let index = 0; index < 8; index++) {
        const slot = (side < 0 ? 0 : 8) + index;
        const z = 14 - index * 19;
        const x = side * (16 + (index % 3) * 5);
        this.sceneryDummy.position.set(x, -0.7, z);
        this.sceneryDummy.rotation.set(-Math.PI / 2, 0, index * 0.3);
        this.sceneryDummy.scale.set(
          2.3 + (index % 3) * 0.6,
          1.5 + (index % 2) * 0.5,
          1,
        );
        this.sceneryDummy.updateMatrix();
        this.placeScenery(pools, slot, z);
        for (let ripple = 0; ripple < 2; ripple++) {
          this.sceneryDummy.position.set(x, -0.65, z);
          this.sceneryDummy.rotation.set(-Math.PI / 2, 0, index * 0.3);
          this.sceneryDummy.scale.set(
            1.3 + ripple * 0.7,
            0.7 + ripple * 0.5,
            1,
          );
          this.sceneryDummy.updateMatrix();
          this.placeScenery(ripples, slot * 2 + ripple, z);
        }
      }
      for (let index = 0; index < 9; index++) {
        const slot = (side < 0 ? 0 : 9) + index;
        const z = 7 - index * 17;
        const x = side * (14 + (index % 3) * 6);
        this.sceneryDummy.position.set(x, 0.05, z);
        this.sceneryDummy.rotation.set(
          0,
          index * 0.6,
          side * (index % 2 ? 0.12 : -0.08),
        );
        this.sceneryDummy.scale.set(
          1 + (index % 2) * 0.4,
          0.8 + (index % 3) * 0.25,
          1,
        );
        this.sceneryDummy.updateMatrix();
        this.placeScenery(artifacts, slot, z);
        this.sceneryDummy.position.set(x, 1.2, z + 0.73);
        this.sceneryDummy.rotation.set(0, index * 0.6, 0);
        this.sceneryDummy.scale.setScalar(0.7);
        this.sceneryDummy.updateMatrix();
        this.placeScenery(runes, slot, z + 0.73);
      }
    }
    if (rocks.instanceColor) rocks.instanceColor.needsUpdate = true;
    this.scenery.add(
      rocks,
      crystals,
      pipes,
      lamps,
      stalagmites,
      stalactites,
      pools,
      ripples,
      artifacts,
      runes,
    );
    this.group.add(this.scenery);
    for (const side of [-1, 1]) {
      const wall = new Mesh(
        new BoxGeometry(0.7, 8, BREAKER.roadLength),
        this.wallMaterial,
      );
      wall.name = 'breaker-wall';
      wall.position.set(side * (BREAKER.wall + 0.35), 4, BREAKER.roadCenterZ);
      this.group.add(wall);
      const rail = new Mesh(
        new BoxGeometry(0.12, 0.18, BREAKER.roadLength),
        this.railMaterial,
      );
      rail.position.set(side * BREAKER.wall, 0.16, BREAKER.roadCenterZ);
      this.group.add(rail);
      const edge = new Mesh(
        new BoxGeometry(0.18, 0.05, BREAKER.roadLength),
        this.laneMaterial,
      );
      edge.position.set(side * (BREAKER.wall - 0.5), 0.06, BREAKER.roadCenterZ);
      this.group.add(edge);
    }
    this.lanes.name = 'breaker-lanes';
    let index = 0;
    for (const x of [-8, -4, 0, 4, 8]) {
      for (let dash = 0; dash < 28; dash++) {
        this.laneDummy.position.set(
          x,
          0.06,
          -136 + dash * BREAKER.roadDashSpacing,
        );
        this.laneDummy.updateMatrix();
        this.lanes.setMatrixAt(index++, this.laneDummy.matrix);
      }
    }
    this.lanes.instanceMatrix.needsUpdate = true;
    this.group.add(this.lanes);
    this.funnel.name = 'breaker-funnel';
    const radii = [4, 3, 1.6, 0.6];
    const depths = [-8, -5, -2, 0];
    const heights = [0.18, 0.35, 0.65, 1];
    const vertices: number[] = [];
    const indices: number[] = [];
    const lines: number[] = [];
    const sides = 20;
    for (let ring = 0; ring < radii.length; ring++) {
      for (let side = 0; side < sides; side++) {
        const angle = (side / sides) * Math.PI * 2;
        const x = Math.cos(angle) * radii[ring]!;
        const z = Math.sin(angle) * radii[ring]! * 0.45 + depths[ring]!;
        vertices.push(x, heights[ring]!, z);
        const next = ring * sides + ((side + 1) % sides);
        const current = ring * sides + side;
        if (ring < radii.length - 1) {
          indices.push(
            current,
            next,
            current + sides,
            next,
            next + sides,
            current + sides,
          );
        }
      }
    }
    for (let side = 0; side < sides; side++) {
      for (let ring = 0; ring < radii.length - 1; ring++) {
        for (const step of [ring, ring + 1]) {
          const i = (step * sides + side) * 3;
          lines.push(vertices[i]!, vertices[i + 1]!, vertices[i + 2]!);
        }
      }
      if (side % 2 === 0) {
        for (const ring of [0, radii.length - 1]) {
          const a = (ring * sides + side) * 3;
          const b = (ring * sides + ((side + 2) % sides)) * 3;
          lines.push(
            vertices[a]!,
            vertices[a + 1]!,
            vertices[a + 2]!,
            vertices[b]!,
            vertices[b + 1]!,
            vertices[b + 2]!,
          );
        }
      }
    }
    const geometry = new BufferGeometry();
    geometry.setAttribute('position', new Float32BufferAttribute(vertices, 3));
    geometry.setIndex(indices);
    geometry.computeVertexNormals();
    const surface = new Mesh(geometry, this.funnelSurfaceMaterial);
    surface.name = 'breaker-funnel-surface';
    const lineGeometry = new BufferGeometry();
    lineGeometry.setAttribute('position', new Float32BufferAttribute(lines, 3));
    const line = new LineSegments(lineGeometry, this.funnelLineMaterial);
    line.name = 'breaker-funnel-lines';
    this.funnelParticles.name = 'breaker-funnel-particles';
    this.funnelRings.name = 'breaker-funnel-rings';
    this.funnelGlow.name = 'breaker-funnel-glow';
    this.funnelGlow.scale.set(1, 0.3, 0.65);
    this.funnelGlow.position.y = 0.85;
    this.funnelBloom.name = 'breaker-funnel-bloom';
    this.funnelBloom.rotation.x = -Math.PI / 2;
    this.funnelBloom.position.set(0, 0.12, -3);
    this.funnel.add(
      surface,
      line,
      this.funnelParticles,
      this.funnelRings,
      this.funnelGlow,
      this.funnelBloom,
    );
    this.funnel.position.z = BREAKER.funnelZ;
    this.group.add(this.funnel);
    for (let index = 0; index < BREAKER.carColumns; index++) {
      const colors = [0x577dff, 0xba60f5, 0xffcf43];
      const car = createCar((index % 3) + 1, colors[index % 3]!);
      car.group.name = `breaker-car-${index + 1}`;
      car.group.rotation.y = Math.PI;
      car.group.scale.setScalar(0.8);
      setCarLighting(car, 0.15);
      this.cars.push(car);
      this.group.add(car.group);
    }
    for (let index = 0; index < BREAKER.shotLimit; index++) {
      const shot = new Mesh(
        new SphereGeometry(0.22, 10, 6),
        new MeshBasicMaterial({
          color: 0xff6b52,
          toneMapped: false,
          fog: false,
        }),
      );
      shot.name = `breaker-shot-${index + 1}`;
      shot.scale.z = 1.8;
      shot.visible = false;
      this.shots.push(shot);
      this.group.add(shot);
    }
  }

  private placeScenery(mesh: InstancedMesh, index: number, base: number): void {
    let instance = this.sceneryInstances.find((item) => item.mesh === mesh);
    if (!instance) {
      instance = { mesh, bases: [] };
      this.sceneryInstances.push(instance);
    }
    instance.bases[index] = base;
    mesh.setMatrixAt(index, this.sceneryDummy.matrix);
  }

  update(
    model: TunnelBreaker,
    center: number,
    height: number,
    reveal = 1,
    z = 0,
    portal?: { x: number; y: number; z: number; opacity: number },
    phase = 0,
  ): void {
    this.group.visible = model.active || reveal > 0 || !!portal;
    if (!this.group.visible) return;
    this.group.position.set(center, height, z);
    this.portal.visible = !!portal;
    if (portal) {
      this.portal.position.set(
        portal.x - center,
        portal.y - height,
        portal.z - z,
      );
      this.portalMaterial.opacity = portal.opacity * 0.95;
      this.portalLines.opacity = portal.opacity * 0.6;
      for (const [index, ring] of this.portalRings.entries()) {
        const pulse = 1 + Math.sin(phase * 13 - index * 0.8) * 0.025;
        ring.scale.set(
          (10.8 + index * 0.18) * pulse,
          (4.4 + index * 0.12) * pulse,
          1,
        );
      }
    }
    for (const material of [
      this.floor.material,
      this.wallMaterial,
      this.ceiling.material,
      this.laneMaterial,
      this.railMaterial,
    ]) {
      material.opacity = reveal;
      if (material.transparent !== reveal < 1) material.needsUpdate = true;
      material.transparent = reveal < 1;
      material.depthWrite = reveal >= 1;
    }
    for (const child of this.scenery.children) {
      if (
        (child instanceof Mesh || child instanceof InstancedMesh) &&
        (child.material instanceof MeshStandardMaterial ||
          child.material instanceof MeshBasicMaterial)
      ) {
        const transparent = child.userData.transparent === true || reveal < 1;
        const depthWrite = child.userData.depthWrite ?? reveal >= 1;
        child.material.opacity =
          (child.material === this.waterMaterial
            ? 0.85
            : child.material === this.rippleMaterial
              ? 0.35
              : 1) * reveal;
        if (child.material.transparent !== transparent)
          child.material.needsUpdate = true;
        child.material.transparent = transparent;
        child.material.depthWrite = depthWrite;
      }
    }
    this.floor.visible = reveal > 0;
    this.ceiling.visible = reveal > 0;
    this.scenery.visible = reveal > 0;
    this.lanes.visible = reveal > 0;
    for (const { mesh, bases } of this.sceneryInstances) {
      for (let index = 0; index < mesh.count; index++) {
        const base = bases[index] ?? 0;
        mesh.getMatrixAt(index, this.sceneryDummy.matrix);
        this.sceneryDummy.matrix.elements[14] = breakerSceneryZ(
          base,
          model.roadScroll,
        );
        mesh.setMatrixAt(index, this.sceneryDummy.matrix);
      }
      mesh.instanceMatrix.needsUpdate = true;
    }
    this.ceilingLights.visible = model.age < 0.6;
    this.lanes.position.z = model.roadScroll % BREAKER.roadDashSpacing;
    if (this.floor.material.map)
      this.floor.material.map.offset.y = model.roadScroll / 20;
    if (this.wallMaterial.map)
      this.wallMaterial.map.offset.x = model.roadScroll / 20;
    this.funnel.visible = model.active || reveal >= 0.8;
    this.funnel.position.x = model.paddleX;
    this.funnel.scale.x = model.paddleHalf / BREAKER.paddleHalf;
    this.funnelSurfaceMaterial.opacity = (0.24 + model.collectFlash) * reveal;
    this.funnelLineMaterial.opacity =
      (0.95 + model.collectFlash * 0.15) * reveal;
    this.funnelGlow.material.opacity =
      (0.55 + model.collectFlash * 1.5) * reveal;
    this.funnelGlow.material.color.setHex(
      model.hitFlash > 0
        ? 0xff6b52
        : model.collectFlash > 0
          ? 0xfff1a1
          : 0x68fff0,
    );
    this.funnelBloom.material.opacity =
      (0.45 + model.collectFlash * 1.2) * reveal;
    this.funnelBloom.scale.setScalar(1 + Math.sin(model.age * 4) * 0.06);
    this.funnelGlow.scale.setScalar(1 + model.collectFlash * 0.8);
    this.funnelGlow.scale.y *= 0.3;
    this.funnelGlow.scale.z *= 0.65;
    for (let index = 0; index < this.funnelRings.count; index++) {
      const phase = (model.age * 0.9 + index / this.funnelRings.count) % 1;
      const radius = 0.35 + 3.65 * (1 - phase);
      this.funnelDummy.position.set(0, 0.22 + phase * 0.8, -8 * (1 - phase));
      this.funnelDummy.rotation.set(Math.PI / 2, 0, 0);
      this.funnelDummy.scale.set(radius, radius * 0.45, 1);
      this.funnelDummy.updateMatrix();
      this.funnelRings.setMatrixAt(index, this.funnelDummy.matrix);
      this.funnelRingColor.setScalar(0.3 + 0.7 * (1 - phase));
      this.funnelRings.setColorAt(index, this.funnelRingColor);
    }
    this.funnelRings.instanceMatrix.needsUpdate = true;
    if (this.funnelRings.instanceColor)
      this.funnelRings.instanceColor.needsUpdate = true;
    for (let index = 0; index < this.funnelParticles.count; index++) {
      const phase =
        (model.roadScroll * 0.06 + index / this.funnelParticles.count) % 1;
      const angle = (index / this.funnelParticles.count) * Math.PI * 2;
      const radius = 4 * (1 - phase);
      this.funnelDummy.position.set(
        Math.cos(angle) * radius,
        0.2 + phase * 0.8,
        -8 * (1 - phase) + Math.sin(angle) * radius * 0.45,
      );
      this.funnelDummy.scale.setScalar(0.7 + phase * 0.5);
      this.funnelDummy.updateMatrix();
      this.funnelParticles.setMatrixAt(index, this.funnelDummy.matrix);
    }
    this.funnelParticles.instanceMatrix.needsUpdate = true;
    for (const [index, car] of model.cars.entries()) {
      const visual = this.cars[index]!;
      const capturing = car.collected && car.capture > 0;
      visual.group.visible =
        (model.active || reveal >= 0.8) && (car.active || capturing);
      const progress = capturing ? 1 - car.capture / 0.3 : 0;
      visual.group.position.set(
        car.x + (model.paddleX - car.x) * progress,
        0.08 + progress * 0.8,
        car.z + (CONFIG.playerZ - 1.5 - car.z) * progress,
      );
      visual.group.rotation.set(
        0,
        Math.PI - Math.max(-0.35, Math.min(0.35, car.vx * 0.035)),
        Math.max(-0.15, Math.min(0.15, car.vx * 0.015)),
      );
      visual.group.scale.setScalar(0.8 * (1 - progress * 0.75));
    }
    for (const [index, shot] of model.shots.entries()) {
      const mesh = this.shots[index]!;
      mesh.visible = shot.active;
      mesh.position.set(shot.x, 0.8, shot.z);
      mesh.rotation.y = Math.atan2(shot.vx, shot.vz);
    }
  }
}
