import {
  AdditiveBlending,
  BufferGeometry,
  Float32BufferAttribute,
  Group,
  Mesh,
  MeshBasicMaterial,
} from 'three';
import {
  CONFIG,
  roadCenter,
  splitProfile,
  splitRibbonGeometry,
} from '../config/game.ts';
import type { GameModel } from '../game/model.ts';
import { spaceRampHeight } from '../game/space.ts';
import { headlightTexture } from '../environment/textures.ts';

const SEGMENTS = 48;

export function headlightPoint(
  model: GameModel,
  forward = 0,
  side = 0,
): { x: number; z: number } {
  const reference = model.distance - CONFIG.playerZ;
  return {
    x:
      roadCenter(reference, model.levelConfig.bend, model.level) +
      model.playerX +
      model.playerOffset +
      side * 0.72,
    z: CONFIG.playerZ - 1.5 - forward,
  };
}

function beamGeometry(): BufferGeometry {
  const geometry = new BufferGeometry();
  geometry.setAttribute(
    'position',
    new Float32BufferAttribute((SEGMENTS + 1) * 6, 3),
  );
  geometry.setAttribute(
    'uv',
    new Float32BufferAttribute((SEGMENTS + 1) * 4, 2),
  );
  const indices: number[] = [];
  for (let index = 0; index < SEGMENTS; index++) {
    const a = index * 2;
    indices.push(a, a + 1, a + 2, a + 1, a + 3, a + 2);
  }
  geometry.setIndex(indices);
  return geometry;
}

export class RoadHeadlights {
  readonly group = new Group();
  private readonly material = new MeshBasicMaterial({
    color: 0xd8f4ff,
    map: headlightTexture(),
    transparent: true,
    opacity: 0,
    blending: AdditiveBlending,
    depthWrite: false,
    polygonOffset: true,
    polygonOffsetFactor: -2,
    polygonOffsetUnits: -2,
    toneMapped: false,
    fog: false,
  });
  private readonly beams = [-1, 1].map((side) => {
    const mesh = new Mesh(beamGeometry(), this.material);
    mesh.name = `road-headlight-${side < 0 ? 'left' : 'right'}`;
    mesh.frustumCulled = false;
    const uv = mesh.geometry.getAttribute('uv');
    for (let index = 0; index <= SEGMENTS; index++) {
      uv.setXY(index * 2, 0, index / SEGMENTS);
      uv.setXY(index * 2 + 1, 1, index / SEGMENTS);
    }
    uv.needsUpdate = true;
    this.group.add(mesh);
    return { mesh, side };
  });

  update(model: GameModel, strength: number): void {
    this.group.visible = strength > 0.05 && model.status === 'playing';
    if (!this.group.visible) return;
    this.material.opacity = 0.2 + strength * 0.55;
    this.material.color.setHex(
      model.environment === 'sci-fi' ? 0x93eaff : 0xd8f4ff,
    );
    const reference = model.distance - CONFIG.playerZ;
    const origin = headlightPoint(model);
    this.group.position.x = origin.x;
    const tunnel = model.roadFeature?.kind === 'tunnel';
    const length = tunnel ? 80 : 22 + strength * 16;
    const current = splitProfile(
      reference,
      model.level,
      model.splitBranch,
      model.environment,
    );
    const currentOffset = current.active
      ? splitRibbonGeometry(
          reference,
          model.level,
          model.splitBranch,
          current.lanes * 4,
        ).offset
      : 0;
    for (const { mesh, side } of this.beams) {
      const positions = mesh.geometry.getAttribute('position');
      for (let index = 0; index <= SEGMENTS; index++) {
        const t = index / SEGMENTS;
        const forward = 6 + t * length;
        const world = reference + 1.5 + forward;
        const track = splitProfile(
          world,
          model.level,
          model.splitBranch,
          model.environment,
        );
        const branchOffset = track.active
          ? splitRibbonGeometry(
              world,
              model.level,
              model.splitBranch,
              track.lanes * 4,
            ).offset - currentOffset
          : -currentOffset;
        const center = branchOffset + side * (1.5 + t * 2.8);
        const width = 2.8 + t * 4.6;
        const jump = model.levelJumps.find(
          (item) =>
            world >= item.at - CONFIG.jumpRampLength && world <= item.at,
        );
        const ramp = jump
          ? 0.04 +
            Math.sin(
              (((world - (jump.at - CONFIG.jumpRampLength)) /
                CONFIG.jumpRampLength) *
                Math.PI) /
                2,
            ) *
              0.28
          : 0;
        const rampHeight = model.spaceRamp
          ? spaceRampHeight(world, model.spaceRamp.at)
          : 0;
        const height =
          track.height +
          rampHeight +
          Math.max(track.active ? 0.12 : 0.08, ramp + 0.08);
        const z = origin.z - forward;
        positions.setXYZ(index * 2, center - width / 2, height, z);
        positions.setXYZ(index * 2 + 1, center + width / 2, height, z);
      }
      positions.needsUpdate = true;
    }
  }
}
