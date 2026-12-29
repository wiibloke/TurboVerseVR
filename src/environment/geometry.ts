import {
  BufferGeometry,
  Color,
  Float32BufferAttribute,
  SphereGeometry,
} from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';

function organicNoise(x: number, y: number, z: number): number {
  return (
    Math.sin(x * 13.7 + y * 8.3 + z * 4.1) * 0.6 +
    Math.sin(x * 5.2 - y * 11.3 + z * 9.7) * 0.4
  );
}

function clusterGeometry(
  clusters: readonly {
    x: number;
    y: number;
    z: number;
    sx: number;
    sy: number;
    sz: number;
  }[],
): BufferGeometry {
  const parts = clusters.map((cluster, index) => {
    const geometry = new SphereGeometry(1, 7, 5);
    const positions = geometry.getAttribute('position');
    for (let vertex = 0; vertex < positions.count; vertex++) {
      const x = positions.getX(vertex);
      const y = positions.getY(vertex);
      const z = positions.getZ(vertex);
      const variation = 1 + organicNoise(x + index, y, z - index) * 0.12;
      positions.setXYZ(vertex, x * variation, y * variation, z * variation);
    }
    geometry.scale(cluster.sx, cluster.sy, cluster.sz);
    geometry.translate(cluster.x, cluster.y, cluster.z);
    geometry.computeVertexNormals();
    return geometry;
  });
  const merged = mergeGeometries(parts, false);
  for (const part of parts) part.dispose();
  return merged ?? new SphereGeometry(0.65, 8, 6);
}

export function pineGeometry(): BufferGeometry {
  const clusters: {
    x: number;
    y: number;
    z: number;
    sx: number;
    sy: number;
    sz: number;
  }[] = [];
  for (let tier = 0; tier < 3; tier++) {
    const radius = 0.6 - tier * 0.18;
    for (let branch = 0; branch < 3; branch++) {
      const angle = (branch * Math.PI * 2) / 3 + tier * 0.8;
      clusters.push({
        x: Math.cos(angle) * radius * 0.6,
        y: -0.42 + tier * 0.38,
        z: Math.sin(angle) * radius * 0.6,
        sx: radius * 0.72,
        sy: 0.25 - tier * 0.035,
        sz: radius * 0.72,
      });
    }
  }
  clusters.push({ x: 0, y: 0.48, z: 0, sx: 0.22, sy: 0.35, sz: 0.22 });
  return clusterGeometry(clusters);
}

export function shrubGeometry(): BufferGeometry {
  return clusterGeometry([
    { x: -0.22, y: 0.02, z: 0.05, sx: 0.38, sy: 0.3, sz: 0.35 },
    { x: 0.22, y: 0.05, z: -0.08, sx: 0.36, sy: 0.34, sz: 0.32 },
    { x: 0, y: 0.2, z: 0, sx: 0.34, sy: 0.28, sz: 0.32 },
    { x: -0.08, y: -0.05, z: -0.24, sx: 0.3, sy: 0.22, sz: 0.3 },
    { x: 0.08, y: -0.08, z: 0.22, sx: 0.32, sy: 0.24, sz: 0.3 },
  ]);
}

export function stoneGeometry(): BufferGeometry {
  const geometry = new SphereGeometry(1, 10, 8);
  const positions = geometry.getAttribute('position');
  for (let i = 0; i < positions.count; i++) {
    const x = positions.getX(i);
    const y = positions.getY(i);
    const z = positions.getZ(i);
    const variation = 1 + organicNoise(x, y, z) * 0.18;
    positions.setXYZ(i, x * variation, y * variation * 0.78, z * variation);
  }
  geometry.computeVertexNormals();
  return geometry;
}

export function sciFiMesaGeometry(seed: number): {
  body: BufferGeometry;
  rim: BufferGeometry;
} {
  const segments = 16;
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
