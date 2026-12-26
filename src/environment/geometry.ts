import {
  BufferGeometry,
  ConeGeometry,
  Float32BufferAttribute,
  IcosahedronGeometry,
  SphereGeometry,
} from 'three';

function organicNoise(x: number, y: number, z: number): number {
  return (
    Math.sin(x * 13.7 + y * 8.3 + z * 4.1) * 0.6 +
    Math.sin(x * 5.2 - y * 11.3 + z * 9.7) * 0.4
  );
}

export function pineGeometry(): ConeGeometry {
  const geometry = new ConeGeometry(1, 1.5, 14, 8);
  const positions = geometry.getAttribute('position');
  for (let i = 0; i < positions.count; i++) {
    const x = positions.getX(i);
    const y = positions.getY(i);
    const z = positions.getZ(i);
    const angle = Math.atan2(z, x);
    const tier = Math.max(0, (0.75 - y) / 1.5);
    const bough = Math.sin(tier * Math.PI * 6 - 0.7);
    const jagged = Math.sin(angle * 7 + tier * 4) * 0.11;
    const variation = 1 + bough * 0.17 * (1 - tier * 0.6) + jagged;
    positions.setXYZ(
      i,
      x * variation,
      y + (tier > 0.08 ? organicNoise(x, y, z) * 0.045 : 0),
      z * variation,
    );
  }
  geometry.computeVertexNormals();
  return geometry;
}

export function shrubGeometry(): SphereGeometry {
  const geometry = new SphereGeometry(0.65, 10, 8);
  const positions = geometry.getAttribute('position');
  for (let i = 0; i < positions.count; i++) {
    const x = positions.getX(i);
    const y = positions.getY(i);
    const z = positions.getZ(i);
    const variation = 1 + organicNoise(x, y, z) * 0.14;
    positions.setXYZ(i, x * variation, y * variation, z * variation);
  }
  geometry.computeVertexNormals();
  return geometry;
}

export function stoneGeometry(): IcosahedronGeometry {
  const geometry = new IcosahedronGeometry(1, 1);
  const positions = geometry.getAttribute('position');
  for (let i = 0; i < positions.count; i++) {
    const x = positions.getX(i);
    const y = positions.getY(i);
    const z = positions.getZ(i);
    const variation = 1 + organicNoise(x, y, z) * 0.13;
    positions.setXYZ(i, x * variation, y * variation * 0.9, z * variation);
  }
  geometry.computeVertexNormals();
  return geometry;
}

export function grassGeometry(): BufferGeometry {
  const vertices: number[] = [];
  const colors: number[] = [];
  for (const [index, angle] of [0, Math.PI / 3, (Math.PI * 2) / 3].entries()) {
    const cosine = Math.cos(angle);
    const sine = Math.sin(angle);
    const height = 0.7 - index * 0.08;
    const width = 0.16 - index * 0.025;
    const tipX = cosine * 0.1 - sine * 0.08;
    const tipZ = sine * 0.1 + cosine * 0.08;
    vertices.push(
      -cosine * width,
      0,
      -sine * width,
      cosine * width,
      0,
      sine * width,
      tipX,
      height,
      tipZ,
    );
    colors.push(0.45, 0.55, 0.4, 0.45, 0.55, 0.4, 0.9, 1, 0.75);
  }
  const geometry = new BufferGeometry();
  geometry.setAttribute('position', new Float32BufferAttribute(vertices, 3));
  geometry.setAttribute('color', new Float32BufferAttribute(colors, 3));
  geometry.computeVertexNormals();
  return geometry;
}
