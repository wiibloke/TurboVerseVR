import {
  BoxGeometry,
  Group,
  InstancedMesh,
  Mesh,
  MeshBasicMaterial,
  MeshStandardMaterial,
  Object3D,
  PlaneGeometry,
  SphereGeometry,
} from 'three';
import { BREAKER, type TunnelBreaker } from '../game/breaker.ts';
import { surfaceTexture, tunnelStoneTexture } from '../environment/textures.ts';

export class BreakerVisual {
  readonly group = new Group();
  private readonly floor = new Mesh(
    new PlaneGeometry(16, BREAKER.roadLength),
    new MeshStandardMaterial({
      color: 0x17283a,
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
  private readonly wallMaterial = new MeshStandardMaterial({
    color: 0x536675,
    map: tunnelStoneTexture(),
    roughness: 0.95,
    emissive: 0x102033,
    emissiveIntensity: 0.2,
    fog: false,
  });
  private readonly lanes = new InstancedMesh(
    new BoxGeometry(0.14, 0.05, 2.5),
    this.laneMaterial,
    3 * 28,
  );
  private readonly laneDummy = new Object3D();
  private readonly railMaterial = new MeshBasicMaterial({
    color: 0x64ff9b,
    toneMapped: false,
    fog: false,
  });
  private readonly brickMaterials = [0xff9b36, 0x64ff9b, 0x72eaff].map(
    (color) => new MeshBasicMaterial({ color, toneMapped: false, fog: false }),
  );
  private readonly bricks: Mesh[] = [];
  private readonly ball = new Mesh(
    new SphereGeometry(BREAKER.ballRadius, 12, 8),
    new MeshBasicMaterial({ color: 0xfff3a6, toneMapped: false, fog: false }),
  );

  constructor() {
    this.group.name = 'tunnel-breaker';
    this.group.visible = false;
    this.floor.name = 'breaker-road';
    this.floor.rotation.x = -Math.PI / 2;
    this.floor.position.set(0, 0, BREAKER.roadCenterZ);
    this.floor.material.map?.repeat.set(2, 8);
    this.group.add(this.floor);
    this.wallMaterial.map?.repeat.set(8, 1);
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
      edge.position.set(side * 7.5, 0.06, BREAKER.roadCenterZ);
      this.group.add(edge);
    }
    this.lanes.name = 'breaker-lanes';
    let index = 0;
    for (const x of [-4, 0, 4]) {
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
    for (let index = 0; index < 9; index++) {
      const brick = new Mesh(
        new BoxGeometry(BREAKER.brickWidth, 0.65, BREAKER.brickDepth),
        this.brickMaterials[Math.floor(index / 3)]!,
      );
      brick.name = `breaker-brick-${index + 1}`;
      brick.position.y = 0.45;
      this.bricks.push(brick);
      this.group.add(brick);
    }
    this.ball.position.set(0, 0.5, BREAKER.paddleZ - 2);
    this.group.add(this.ball);
  }

  update(model: TunnelBreaker, center: number, height: number): void {
    this.group.visible = model.active;
    if (!model.active) return;
    this.group.position.set(center, height, 0);
    this.lanes.position.z = model.roadScroll % BREAKER.roadDashSpacing;
    if (this.floor.material.map)
      this.floor.material.map.offset.y = model.roadScroll / 20;
    if (this.wallMaterial.map)
      this.wallMaterial.map.offset.x = model.roadScroll / 20;
    this.ball.visible = model.phase === 'ready' || model.phase === 'playing';
    this.ball.position.set(model.ball.x, 0.5, model.ball.z);
    for (const [index, brick] of model.bricks.entries()) {
      const mesh = this.bricks[index]!;
      mesh.visible = brick.active;
      mesh.position.x = brick.x;
      mesh.position.z = brick.z;
    }
  }
}
