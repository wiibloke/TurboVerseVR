import {
  BoxGeometry,
  AdditiveBlending,
  BufferGeometry,
  CylinderGeometry,
  Float32BufferAttribute,
  Group,
  Mesh,
  MeshBasicMaterial,
  MeshPhysicalMaterial,
  MeshStandardMaterial,
  SphereGeometry,
  PlaneGeometry,
  TorusGeometry,
} from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import {
  glowTexture,
  headlightTexture,
  shadowTexture,
} from '../environment/textures.ts';
import type { Environment } from '../config/game.ts';

export interface Car {
  group: Group;
  body: MeshPhysicalMaterial;
  wheels: Group;
  headlights: Group;
  headlightMaterial: MeshBasicMaterial;
  hover: Group;
  accent: MeshStandardMaterial;
  underglow: MeshBasicMaterial;
  contactShadow: Mesh;
  realGlow: number;
  realGlowOpacity: number;
  vectorLights?: MeshStandardMaterial | undefined;
  vectorArches?: Group | undefined;
  spaceship: Group;
  breakerBumper: Group;
}

type Section = { z: number; width: number; bottom: number; top: number };

const geometries = {
  box: new BoxGeometry(1, 1, 1),
  wheel: new CylinderGeometry(0.43, 0.43, 0.34, 20),
  hub: new CylinderGeometry(0.22, 0.22, 0.08, 16),
  brake: new CylinderGeometry(0.25, 0.25, 0.025, 20),
  rim: new TorusGeometry(0.31, 0.065, 8, 24),
  spoke: new BoxGeometry(0.055, 0.32, 0.055),
  cap: new SphereGeometry(0.1, 10, 8),
  lamp: new SphereGeometry(1, 12, 8),
  glow: new PlaneGeometry(1, 1),
  contactShadow: new PlaneGeometry(3.3, 5.4),
  hover: new CylinderGeometry(0.25, 0.32, 0.28, 12),
  vectorHover: new BoxGeometry(0.4, 0.18, 0.8),
  vectorArch: new TorusGeometry(0.48, 0.045, 6, 20, Math.PI),
};
const glowMap = glowTexture();
const headlightMap = headlightTexture();
const contactShadowMap = shadowTexture();

function material(
  color: number,
  emissive = 0,
  roughness = 0.48,
): MeshStandardMaterial {
  return new MeshStandardMaterial({
    color,
    emissive,
    emissiveIntensity: 0.7,
    roughness,
    metalness: 0.15,
  });
}

function box(
  parent: Group,
  mat: MeshStandardMaterial,
  x: number,
  y: number,
  z: number,
  sx: number,
  sy: number,
  sz: number,
): Mesh {
  const mesh = new Mesh(geometries.box, mat);
  mesh.position.set(x, y, z);
  mesh.scale.set(sx, sy, sz);
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  parent.add(mesh);
  return mesh;
}

function loft(sections: Section[]): BufferGeometry {
  const vertices: number[] = [];
  const indices: number[] = [];
  for (const section of sections) {
    const { z, width, bottom, top } = section;
    const bevel = Math.min(0.16, (top - bottom) * 0.35);
    const points = [
      [-width * 0.78, bottom],
      [width * 0.78, bottom],
      [width * 0.94, bottom + bevel * 0.35],
      [width, bottom + bevel],
      [width, top - bevel],
      [width * 0.94, top - bevel * 0.35],
      [width * 0.78, top],
      [-width * 0.78, top],
      [-width * 0.94, top - bevel * 0.35],
      [-width, top - bevel],
      [-width, bottom + bevel],
      [-width * 0.94, bottom + bevel * 0.35],
    ];
    for (const [x, y] of points) vertices.push(x ?? 0, y ?? 0, z);
  }
  const sides = 12;
  for (let ring = 0; ring < sections.length - 1; ring++) {
    for (let point = 0; point < sides; point++) {
      const next = (point + 1) % sides;
      const a = ring * sides + point;
      const b = ring * sides + next;
      const c = (ring + 1) * sides + point;
      const d = (ring + 1) * sides + next;
      indices.push(a, b, c, b, d, c);
    }
  }
  const end = (sections.length - 1) * sides;
  for (let i = 1; i < sides - 1; i++) {
    indices.push(0, i + 1, i, end, end + i, end + i + 1);
  }
  const geometry = new BufferGeometry();
  geometry.setAttribute('position', new Float32BufferAttribute(vertices, 3));
  geometry.setIndex(indices);
  geometry.computeVertexNormals();
  return geometry;
}

function addMesh(
  parent: Group,
  geometry: BufferGeometry,
  mat: MeshStandardMaterial,
): Mesh {
  const mesh = new Mesh(geometry, mat);
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  parent.add(mesh);
  return mesh;
}

function mergeStaticParts(parent: Group): void {
  const batches = new Map<MeshStandardMaterial, Mesh[]>();
  for (const child of parent.children) {
    if (
      child instanceof Mesh &&
      !child.name &&
      (child.geometry === geometries.box ||
        child.geometry === geometries.spoke) &&
      child.material instanceof MeshStandardMaterial
    ) {
      const batch = batches.get(child.material) ?? [];
      batch.push(child);
      batches.set(child.material, batch);
    }
  }
  for (const [material, meshes] of batches) {
    if (meshes.length < 2) continue;
    const parts = meshes.map((mesh) => {
      mesh.updateMatrix();
      return mesh.geometry.clone().applyMatrix4(mesh.matrix);
    });
    const geometry = mergeGeometries(parts, false);
    for (const part of parts) part.dispose();
    if (!geometry) {
      console.warn(
        'Could not merge static car parts; keeping separate meshes.',
      );
      continue;
    }
    const merged = new Mesh(geometry, material);
    merged.name = 'car-merged-parts';
    merged.castShadow = meshes[0]!.castShadow;
    merged.receiveShadow = meshes[0]!.receiveShadow;
    parent.add(merged);
    for (const mesh of meshes) parent.remove(mesh);
  }
}

export function createCar(
  variant = 0,
  color = 0x173d60,
  style: 'classic' | 'vector' = 'classic',
): Car {
  const group = new Group();
  const vector = variant === 0 && style === 'vector';
  if (vector) group.name = 'vector-one';
  const wheels = new Group();
  wheels.name = 'car-wheels';
  group.add(wheels);
  const headlights = new Group();
  headlights.name = 'car-headlights';
  headlights.visible = false;
  const hover = new Group();
  hover.name = 'car-hover';
  hover.visible = false;
  group.add(hover);
  const spaceship = new Group();
  spaceship.name = 'car-spaceship';
  spaceship.visible = false;
  group.add(spaceship);
  const breakerBumper = new Group();
  breakerBumper.name = 'car-breaker-bumper';
  breakerBumper.visible = false;
  group.add(breakerBumper);
  const vectorArches = vector ? new Group() : undefined;
  if (vectorArches) {
    vectorArches.name = 'vector-arches';
    group.add(vectorArches);
  }
  const headlightMaterial = new MeshBasicMaterial({
    color: 0xd8f4ff,
    map: headlightMap,
    transparent: true,
    opacity: 0,
    depthWrite: false,
    blending: AdditiveBlending,
    toneMapped: false,
  });
  group.add(headlights);
  const body = new MeshPhysicalMaterial({
    color,
    roughness: 0.24,
    metalness: 0.65,
    clearcoat: 1,
    clearcoatRoughness: 0.14,
    envMapIntensity: 1.2,
  });
  const dark = material(0x111a29, 0, 0.7);
  const rubber = material(0x10131b, 0, 0.95);
  const glass = new MeshPhysicalMaterial({
    color: 0x102b42,
    roughness: 0.08,
    metalness: 0.55,
    clearcoat: 1,
    clearcoatRoughness: 0.06,
    envMapIntensity: 1.35,
    emissive: 0x0a2038,
    emissiveIntensity: 0.3,
  });
  const trim = material(0xc8d8e3, 0, 0.25);
  const brake = material(0x71838e, 0, 0.4);
  brake.metalness = 0.65;
  const lamp = material(0xf0ffff, 0x8aefff, 0.18);
  const rear = material(0xff394f, 0xff1640, 0.25);
  const vectorLights = vector ? material(0xd8fbff, 0x66ddff, 0.18) : undefined;
  if (vectorLights) vectorLights.emissiveIntensity = 0.45;
  const accent = material(
    variant === 1
      ? 0x74e5ff
      : variant === 2
        ? 0xffcf62
        : variant === 3
          ? 0xff6b45
          : vector
            ? 0x7ad9e8
            : 0x58eaff,
    0,
    0.35,
  );
  accent.metalness = 0.45;
  accent.roughness = 0.3;
  const hoverMaterial = material(
    variant === 0 ? 0x47dfff : 0xff526f,
    variant === 0 ? 0x28bfff : 0xff264e,
    0.2,
  );
  hoverMaterial.emissiveIntensity = 1.2;
  hoverMaterial.metalness = 0.65;
  const hoverGlowMaterial = new MeshBasicMaterial({
    color: variant === 0 ? 0x42deff : 0xff405f,
    map: glowMap,
    transparent: true,
    opacity: vector ? 0.5 : 0.7,
    depthWrite: false,
    blending: AdditiveBlending,
    toneMapped: false,
  });
  const underglow = new MeshBasicMaterial({
    color: variant === 0 ? 0x53e6ff : 0xff405f,
    map: glowMap,
    transparent: true,
    opacity: variant === 0 ? (vector ? 0.14 : 0.22) : 0.28,
    depthWrite: false,
  });
  const contactShadow = new Mesh(
    geometries.contactShadow,
    new MeshBasicMaterial({
      map: contactShadowMap,
      transparent: true,
      opacity: 0.55,
      depthWrite: false,
    }),
  );
  contactShadow.name = 'car-contact-shadow';
  contactShadow.rotation.x = -Math.PI / 2;
  contactShadow.position.set(0.2, 0.06, 0.2);
  group.add(contactShadow);
  const realGlow = underglow.color.getHex();
  const realGlowOpacity = underglow.opacity;
  const glow = new Mesh(geometries.glow, underglow);
  glow.name = 'car-underglow';
  glow.rotation.x = -Math.PI / 2;
  glow.position.y = 0.08;
  glow.scale.set(variant === 0 ? 3.8 : 4.2, variant === 0 ? 5.8 : 6.2, 1);
  group.add(glow);

  box(group, dark, 0, vector ? 0.32 : 0.4, 0, 1.85, 0.18, vector ? 3.8 : 3.5);
  const shell = addMesh(
    group,
    loft(
      vector
        ? [
            { z: -2.35, width: 0.72, bottom: 0.3, top: 0.52 },
            { z: -1.75, width: 1.1, bottom: 0.32, top: 0.66 },
            { z: -0.85, width: 1.22, bottom: 0.32, top: 0.82 },
            { z: 0.3, width: 1.15, bottom: 0.34, top: 0.8 },
            { z: 1.25, width: 1.25, bottom: 0.34, top: 0.74 },
            { z: 1.9, width: 1.12, bottom: 0.34, top: 0.66 },
            { z: 2.15, width: 0.87, bottom: 0.35, top: 0.6 },
          ]
        : [
            { z: -2.05, width: 0.72, bottom: 0.42, top: 0.72 },
            { z: -1.55, width: 1.02, bottom: 0.48, top: 1.02 },
            { z: -0.8, width: 1.08, bottom: 0.48, top: 1.08 },
            { z: 0.25, width: 1.04, bottom: 0.48, top: 1.06 },
            { z: 1.2, width: 1.1, bottom: 0.48, top: 1.08 },
            { z: 1.75, width: 0.98, bottom: 0.5, top: 0.96 },
            { z: 2.05, width: 0.8, bottom: 0.48, top: 0.82 },
          ],
    ),
    body,
  );
  shell.name = 'car-body';
  const cabin = addMesh(
    group,
    loft(
      vector
        ? [
            { z: -0.65, width: 0.72, bottom: 0.75, top: 0.83 },
            { z: -0.18, width: 0.62, bottom: 0.8, top: 1.22 },
            { z: 0.42, width: 0.58, bottom: 0.78, top: 1.18 },
            { z: 0.85, width: 0.74, bottom: 0.73, top: 0.8 },
          ]
        : [
            { z: -0.78, width: 0.78, bottom: 1.02, top: 1.08 },
            { z: -0.3, width: 0.61, bottom: 1.08, top: 1.62 },
            { z: 0.4, width: 0.58, bottom: 1.08, top: 1.62 },
            { z: 0.83, width: 0.76, bottom: 1.02, top: 1.08 },
          ],
    ),
    glass,
  );
  cabin.name = 'car-cabin';
  addMesh(
    group,
    loft(
      vector
        ? [
            { z: -0.15, width: 0.62, bottom: 1.18, top: 1.25 },
            { z: 0.08, width: 0.64, bottom: 1.2, top: 1.28 },
            { z: 0.4, width: 0.6, bottom: 1.16, top: 1.23 },
          ]
        : [
            { z: -0.25, width: 0.62, bottom: 1.58, top: 1.68 },
            { z: 0.08, width: 0.64, bottom: 1.6, top: 1.71 },
            { z: 0.42, width: 0.6, bottom: 1.58, top: 1.66 },
          ],
    ),
    body,
  );

  for (const side of [-1, 1]) {
    if (vector && vectorLights) {
      const head = box(
        group,
        vectorLights,
        side * 0.7,
        0.58,
        -2.04,
        0.72,
        0.065,
        0.13,
      );
      head.name = `vector-front-light-${side < 0 ? 'left' : 'right'}`;
      head.rotation.y = side * -0.18;
      const skirt = box(group, dark, side * 1.13, 0.34, 0.15, 0.13, 0.1, 2.5);
      skirt.name = `vector-side-skirt-${side < 0 ? 'left' : 'right'}`;
      const trimLine = box(
        group,
        accent,
        side * 1.2,
        0.39,
        0.15,
        0.035,
        0.035,
        2.15,
      );
      trimLine.name = `vector-side-light-${side < 0 ? 'left' : 'right'}`;
    } else {
      const head = new Mesh(geometries.lamp, lamp);
      head.position.set(side * 0.68, 0.85, -1.82);
      head.scale.set(0.29, 0.12, 0.13);
      head.rotation.y = side * -0.15;
      group.add(head);
    }
    const beam = new Mesh(
      geometries.glow,
      new MeshBasicMaterial({
        color: 0x8aefff,
        map: glowMap,
        transparent: true,
        opacity: 0.25,
        depthWrite: false,
      }),
    );
    beam.rotation.x = -Math.PI / 2;
    beam.position.set(side * 0.68, 0.18, -2.1);
    beam.scale.set(1.1, 1.6, 1);
    group.add(beam);
    const headlight = new Mesh(geometries.glow, headlightMaterial);
    headlight.rotation.x = -Math.PI / 2;
    headlight.position.set(side * 0.68, 0.13, -8);
    headlight.scale.set(2.6, 12, 1);
    headlights.add(headlight);
    if (!vector) {
      const tail = new Mesh(geometries.lamp, rear);
      tail.position.set(side * 0.67, 0.82, 1.83);
      tail.scale.set(0.3, 0.1, 0.1);
      group.add(tail);
      box(group, dark, side * 0.65, 0.58, -1.91, 0.42, 0.17, 0.08);
      box(group, trim, side * 0.86, 1.05, 0.1, 0.09, 0.08, 0.65);
      box(group, dark, side * 0.87, 0.6, 0.05, 0.08, 0.08, 1.3);
      box(group, dark, side * 1.02, 0.46, 0.15, 0.18, 0.12, 2.3);
      box(group, accent, side * 1.06, 0.5, 0.15, 0.04, 0.04, 2.1);
      const intake = box(
        group,
        dark,
        side * 0.96,
        0.72,
        0.65,
        0.08,
        0.25,
        0.65,
      );
      intake.rotation.z = side * -0.18;
      const lightStrip = box(
        group,
        lamp,
        side * 0.68,
        0.87,
        -1.86,
        0.42,
        0.045,
        0.08,
      );
      lightStrip.rotation.y = side * -0.2;
    }
    const mirror = new Mesh(geometries.cap, body);
    mirror.position.set(
      side * (vector ? 1.08 : 1.04),
      vector ? 0.87 : 1.12,
      -0.48,
    );
    mirror.scale.set(vector ? 1.1 : 1.5, vector ? 0.45 : 0.65, 1);
    group.add(mirror);
    for (const z of [-1.15, 1.15]) {
      const pod = new Mesh(
        vector ? geometries.vectorHover : geometries.hover,
        hoverMaterial,
      );
      pod.position.set(side * 1.12, vector ? 0.3 : 0.38, z);
      hover.add(pod);
      const hoverGlow = new Mesh(geometries.glow, hoverGlowMaterial);
      hoverGlow.rotation.x = -Math.PI / 2;
      hoverGlow.position.set(side * 1.12, 0.12, z);
      hoverGlow.scale.set(1.5, vector ? 1.9 : 1.8, 1);
      hover.add(hoverGlow);
      if (vectorArches) {
        const arch = new Mesh(geometries.vectorArch, body);
        arch.name = `vector-wheel-arch-${side < 0 ? 'left' : 'right'}-${z < 0 ? 'front' : 'rear'}`;
        arch.rotation.y = Math.PI / 2;
        arch.position.set(side * 1.22, 0.48, z);
        vectorArches.add(arch);
      }
      const wheel = new Group();
      wheel.name = `car-wheel-${side < 0 ? 'left' : 'right'}-${z < 0 ? 'front' : 'rear'}`;
      wheels.add(wheel);
      if (vector) wheel.position.x = side * 0.12;
      const tire = new Mesh(geometries.wheel, rubber);
      tire.rotation.z = Math.PI / 2;
      tire.position.set(side * 1.06, 0.48, z);
      if (vector) tire.scale.y = 1.3;
      tire.castShadow = true;
      wheel.add(tire);
      const rim = new Mesh(geometries.rim, dark);
      rim.rotation.y = Math.PI / 2;
      rim.position.set(side * 1.25, 0.48, z);
      if (vector) rim.scale.setScalar(1.08);
      wheel.add(rim);
      const hub = new Mesh(geometries.hub, trim);
      hub.rotation.z = Math.PI / 2;
      hub.position.set(side * 1.28, 0.48, z);
      wheel.add(hub);
      const disc = new Mesh(geometries.brake, brake);
      disc.rotation.z = Math.PI / 2;
      disc.position.set(side * 1.26, 0.48, z);
      wheel.add(disc);
      for (let i = 0; i < 5; i++) {
        const spoke = new Mesh(geometries.spoke, trim);
        const angle = (i / 5) * Math.PI * 2;
        spoke.position.set(
          side * 1.33,
          0.48 + Math.cos(angle) * 0.13,
          z + Math.sin(angle) * 0.13,
        );
        spoke.rotation.x = -angle;
        wheel.add(spoke);
      }
      const cap = new Mesh(geometries.cap, dark);
      cap.position.set(side * 1.35, 0.48, z);
      cap.scale.x = 0.45;
      wheel.add(cap);
      if (!vector)
        box(wheel, rear, side * 1.22, 0.48, z + 0.18, 0.08, 0.18, 0.12);
      mergeStaticParts(wheel);
    }
  }
  if (vector) {
    box(group, dark, 0, 0.38, -2.22, 1.35, 0.13, 0.18);
    box(group, dark, 0, 0.36, 2.02, 1.6, 0.13, 0.22);
    const tail = box(group, rear, 0, 0.6, 2.08, 1.28, 0.065, 0.08);
    tail.name = 'vector-rear-light';
    const diffuser = box(group, dark, 0, 0.35, 2.17, 1.1, 0.11, 0.2);
    diffuser.name = 'vector-diffuser';
  } else {
    box(group, dark, 0, 0.56, -1.93, 0.65, 0.13, 0.1);
    box(group, trim, 0, 0.78, -1.93, 0.42, 0.045, 0.08);
    box(group, dark, 0, 0.62, 1.92, 1.2, 0.17, 0.1);
    box(group, dark, 0, 0.38, -2.02, 1.65, 0.12, 0.28);
    box(group, accent, 0, 0.4, -2.15, 1.5, 0.04, 0.08);
    box(group, dark, 0, 0.4, 2.02, 1.65, 0.14, 0.28);
    for (const side of [-1, 1])
      box(group, dark, side * 0.45, 0.42, 2.08, 0.18, 0.18, 0.3);
  }
  if (vector) {
    box(group, accent, 0, 0.8, -1.02, 0.13, 0.025, 0.55);
    box(group, accent, 0, 0.75, 1.22, 0.13, 0.025, 0.55);
  } else if (variant === 0) {
    box(group, accent, 0, 1.08, -1.03, 0.23, 0.025, 0.75);
    box(group, accent, 0, 1.06, 1.18, 0.23, 0.025, 0.75);
  } else if (variant === 1) {
    for (const side of [-1, 1]) {
      box(group, accent, side * 0.23, 1.08, -1.03, 0.13, 0.025, 0.78);
      box(group, accent, side * 0.23, 1.06, 1.18, 0.13, 0.025, 0.75);
    }
  } else if (variant === 2) {
    box(group, accent, 0, 1.08, -1.03, 1.15, 0.025, 0.3);
    box(group, accent, 0, 1.06, 1.18, 1.15, 0.025, 0.3);
  } else {
    box(group, trim, 0, 1.08, -1.03, 0.13, 0.025, 0.8);
    box(group, trim, 0, 1.06, 1.18, 0.13, 0.025, 0.75);
  }
  if (!vector && variant !== 2) {
    for (const side of [-1, 1])
      box(group, dark, side * 0.72, 1.16, 1.62, 0.12, 0.3, 0.15);
    box(group, body, 0, 1.32, 1.66, 2.15, 0.13, 0.38);
    box(group, dark, 0, 1.39, 1.66, 2.2, 0.035, 0.4);
  }
  const spaceMetal = material(0x6c91b9, 0x143052, 0.28);
  const spaceNeon = material(0x78f6ff, 0x33dfff, 0.2);
  for (const side of [-1, 1]) {
    box(spaceship, spaceMetal, side * 1.12, 0.72, 0.15, 0.65, 0.16, 2.05);
    box(spaceship, spaceNeon, side * 1.42, 0.82, 0.2, 0.09, 0.1, 1.5);
    box(spaceship, spaceMetal, side * 0.72, 0.75, 1.25, 0.35, 0.35, 0.8);
    box(spaceship, spaceNeon, side * 0.72, 0.75, 1.69, 0.22, 0.22, 0.1);
  }
  box(spaceship, spaceNeon, 0, 1.05, -1.3, 0.22, 0.18, 0.65);
  const bumperMetal = material(0x173d60, 0x123d58, 0.3);
  const bumperGlow = material(0x72eaff, 0x28dfff, 0.2);
  const bumperTip = material(0xff9b36, 0xff6b21, 0.2);
  box(breakerBumper, bumperMetal, 0, 0.62, -1.8, 4, 0.28, 0.55);
  box(breakerBumper, bumperGlow, 0, 0.72, -2.08, 4.1, 0.12, 0.12);
  for (const side of [-1, 1]) {
    box(breakerBumper, bumperTip, side * 1.92, 0.66, -1.85, 0.28, 0.38, 0.62);
    box(breakerBumper, bumperGlow, side * 1.35, 0.78, -1.8, 0.22, 0.08, 0.4);
  }
  mergeStaticParts(group);
  return {
    group,
    body,
    wheels,
    headlights,
    headlightMaterial,
    hover,
    accent,
    underglow,
    contactShadow,
    realGlow,
    realGlowOpacity,
    vectorLights,
    vectorArches,
    spaceship,
    breakerBumper,
  };
}

export function setCarEnvironment(car: Car, environment: Environment): void {
  const sciFi = environment === 'sci-fi';
  car.wheels.visible = !sciFi;
  car.hover.visible = sciFi;
  if (car.vectorArches) car.vectorArches.visible = !sciFi;
  car.accent.emissive.setHex(sciFi ? 0x27bfff : 0);
  car.accent.emissiveIntensity = sciFi ? 0.8 : 0;
  if (car.vectorLights) {
    car.vectorLights.emissiveIntensity = sciFi ? 1.3 : 0.45;
    car.vectorLights.color.setHex(sciFi ? 0x86f4ff : 0xd8fbff);
  }
  car.underglow.color.setHex(car.realGlow);
  car.underglow.opacity = sciFi ? 0.6 : car.realGlowOpacity;
  if (car.contactShadow.material instanceof MeshBasicMaterial)
    car.contactShadow.material.opacity = sciFi ? 0.28 : 0.55;
}

export function setCarLighting(
  car: Car,
  strength: number,
  projected = false,
): void {
  car.headlights.visible = strength > 0.05;
  car.headlightMaterial.opacity = Math.min(
    0.9,
    strength * (projected ? 0.35 : 0.85),
  );
  const length = 8 + strength * 14;
  for (const beam of car.headlights.children) {
    beam.position.z = -2 - length / 2;
    beam.scale.set(3.2, length, 1);
  }
}

export function alignCarHeadlights(car: Car): void {
  car.headlights.quaternion.copy(car.group.quaternion).invert();
}
