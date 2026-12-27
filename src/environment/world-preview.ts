import {
  DataTexture,
  LineSegments,
  LinearFilter,
  Material,
  Mesh,
  MeshBasicMaterial,
  MeshStandardMaterial,
  Object3D,
  Plane,
  Points,
  Sprite,
  RGBAFormat,
  UnsignedByteType,
  Vector3,
} from 'three';
import { roadPoint } from '../config/game.ts';

export function worldBoundaryPlanes(
  at: number,
  reference: number,
  bend: number,
  level: number,
): { foreground: Plane; destination: Plane } {
  const point = roadPoint(at, reference, bend, level);
  const normal = new Vector3(
    Math.sin(point.heading),
    0,
    Math.cos(point.heading),
  );
  const origin = new Vector3(point.x, 0, point.z);
  const foreground = new Plane(normal.clone(), -normal.dot(origin));
  return { foreground, destination: foreground.clone().negate() };
}

export function worldSkyTexture(): DataTexture {
  const data = new Uint8Array(64 * 4);
  for (let index = 0; index < 64; index++) {
    const y = index / 63;
    const fade = Math.max(0, Math.min(1, (0.65 - y) / 0.15));
    data[index * 4] = 255;
    data[index * 4 + 1] = 255;
    data[index * 4 + 2] = 255;
    data[index * 4 + 3] = Math.round(fade * 255);
  }
  const texture = new DataTexture(data, 1, 64, RGBAFormat, UnsignedByteType);
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearFilter;
  texture.needsUpdate = true;
  return texture;
}

export function clipWorld(
  group: Object3D,
  plane?: Plane,
  preserveSigns = false,
): void {
  const materials = new Set<Material>();
  group.traverse((object) => {
    if (
      !(object instanceof Mesh) &&
      !(object instanceof Points) &&
      !(object instanceof LineSegments) &&
      !(object instanceof Sprite)
    )
      return;
    if (preserveSigns) {
      let parent: Object3D | null = object;
      while (parent && parent !== group) {
        if (
          parent.name.startsWith('road-junction-') ||
          parent.name.startsWith('feature-sign-')
        )
          return;
        parent = parent.parent;
      }
    }

    if (Array.isArray(object.material)) {
      for (const material of object.material) materials.add(material);
    } else materials.add(object.material);
  });
  for (const material of materials) {
    const previous = material.clippingPlanes?.[0];
    if (previous === plane) continue;
    material.clippingPlanes = plane ? [plane] : null;
    material.needsUpdate = true;
  }
}

export function worldFog(group: Object3D, enabled: boolean): void {
  group.traverse((object) => {
    if (!(object instanceof Mesh)) return;
    const materials = Array.isArray(object.material)
      ? object.material
      : [object.material];
    for (const material of materials) {
      if (
        !(material instanceof MeshBasicMaterial) &&
        !(material instanceof MeshStandardMaterial)
      )
        continue;
      if (material.fog === enabled) continue;
      material.fog = enabled;
      material.needsUpdate = true;
    }
  });
}
