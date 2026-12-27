import {
  BufferGeometry,
  Color,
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

export function sciFiMesaGeometry(seed: number): {
  body: BufferGeometry;
  rim: BufferGeometry;
} {
  const segments = 10;
  const outline = (index: number, scale = 1) => {
    const angle = (index / segments) * Math.PI * 2;
    const variation = 0.92 + Math.sin(index * 7.3 + seed * 2.1) * 0.08;
    return [
      Math.cos(angle) * scale * variation,
      Math.sin(angle) * scale * variation,
    ] as const;
  };
  const top = new Color(0x2d4963);
  const shelf = new Color(0x284669);
  const cliff = new Color(0x203b58);
  const lower = new Color(0x142a47);
  const positions: number[] = [];
  const colors: number[] = [];
  const triangle = (
    a: readonly [number, number, number],
    b: readonly [number, number, number],
    c: readonly [number, number, number],
    color: Color,
  ) => {
    positions.push(...a, ...b, ...c);
    for (let index = 0; index < 3; index++)
      colors.push(color.r, color.g, color.b);
  };
  const rings = [
    { y: 0, scale: 1 },
    { y: -0.36, scale: 1.08 },
    { y: -1.25, scale: 0.94 },
    { y: -3.15, scale: 0.66 },
    { y: -3.8, scale: 0.3 },
  ];
  const vertex = (index: number, ring: (typeof rings)[number]) => {
    const [x, z] = outline(index, ring.scale);
    return [x, ring.y, z] as const;
  };
  const rim: number[] = [];
  for (let index = 0; index < segments; index++) {
    const next = (index + 1) % segments;
    triangle(
      [0, 0.04, 0],
      vertex(next, rings[0]!),
      vertex(index, rings[0]!),
      top,
    );
    for (let layer = 0; layer < rings.length - 1; layer++) {
      const a = vertex(index, rings[layer]!);
      const b = vertex(next, rings[layer]!);
      const c = vertex(next, rings[layer + 1]!);
      const d = vertex(index, rings[layer + 1]!);
      const color = layer === 0 ? shelf : layer === 1 ? cliff : lower;
      triangle(a, b, d, color);
      triangle(b, c, d, color);
    }
    if (index === 1 || index === 2 || index === 3 || index === 7) {
      const [x, z] = outline(index, 1.08);
      const [nx, nz] = outline(next, 1.08);
      rim.push(
        x,
        -0.23,
        z,
        nx,
        -0.23,
        nz,
        x,
        -0.33,
        z,
        nx,
        -0.23,
        nz,
        nx,
        -0.33,
        nz,
        x,
        -0.33,
        z,
      );
    }
  }
  const body = new BufferGeometry();
  body.setAttribute('position', new Float32BufferAttribute(positions, 3));
  body.setAttribute('color', new Float32BufferAttribute(colors, 3));
  body.computeVertexNormals();
  const rimGeometry = new BufferGeometry();
  rimGeometry.setAttribute('position', new Float32BufferAttribute(rim, 3));
  rimGeometry.computeVertexNormals();
  return { body, rim: rimGeometry };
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
