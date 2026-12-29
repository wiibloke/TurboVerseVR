import {
  DataTexture,
  LinearFilter,
  LinearMipmapLinearFilter,
  RepeatWrapping,
  RGBAFormat,
  SRGBColorSpace,
} from 'three';

export type Surface =
  | 'asphalt'
  | 'ground'
  | 'grass'
  | 'gravel'
  | 'sci-fi'
  | 'water'
  | 'sand'
  | 'snow';

function random(x: number, y: number, seed: number): number {
  let value =
    Math.imul(x + seed * 71, 374761393) + Math.imul(y + seed * 137, 668265263);
  value = Math.imul(value ^ (value >>> 13), 1274126177);
  return ((value ^ (value >>> 16)) >>> 0) / 4294967295;
}

function noise(x: number, y: number, seed: number): number {
  const ix = Math.floor(x);
  const iy = Math.floor(y);
  const fx = x - ix;
  const fy = y - iy;
  const sx = fx * fx * (3 - 2 * fx);
  const sy = fy * fy * (3 - 2 * fy);
  const a = random(ix, iy, seed);
  const b = random(ix + 1, iy, seed);
  const c = random(ix, iy + 1, seed);
  const d = random(ix + 1, iy + 1, seed);
  return (a + (b - a) * sx) * (1 - sy) + (c + (d - c) * sx) * sy;
}

export function surfaceTexture(surface: Surface): DataTexture {
  const size = surface === 'asphalt' ? 512 : 256;
  const data = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const index = (y * size + x) * 4;
      const grain = random(
        x,
        y,
        surface === 'asphalt' ? 3 : surface === 'ground' ? 7 : 11,
      );
      const broad = Math.sin(x * 0.13 + Math.sin(y * 0.09)) * 0.5 + 0.5;
      const macro = noise(x / 32, y / 32, 43);
      const fine = noise(x / 3, y / 3, 71);
      let shade = 190 + grain * 48;
      if (surface === 'asphalt') {
        const wear =
          Math.exp(-(((x - size * 0.29) / 13) ** 2)) +
          Math.exp(-(((x - size * 0.71) / 13) ** 2));
        const tire =
          (Math.sin(x * 1.1 + Math.sin(y * 0.024) * 1.8) * 0.5 + 0.5) * wear;
        const crack =
          random(Math.floor(x / 32), Math.floor(y / 32), 61) > 0.78 &&
          Math.abs(Math.sin(x * 0.07 + y * 0.04 + Math.sin(y * 0.16) * 2)) <
            0.025;
        shade =
          145 +
          grain * 55 +
          broad * 8 +
          macro * 18 +
          fine * 8 +
          wear * 3 +
          tire * 3 -
          (crack ? 28 : 0) +
          (grain > 0.95 ? 11 : grain < 0.07 ? -16 : 0);
      }
      if (surface === 'ground')
        shade = 125 + grain * 42 + broad * 15 + macro * 24;
      if (surface === 'grass') {
        const clump = noise(x / 20, y / 20, 17);
        const blade = random(Math.floor(x / 3), Math.floor(y / 3), 19);
        const tuft = Math.max(0, noise(x / 7, y / 5, 29) - 0.45);
        shade =
          125 + grain * 32 + broad * 9 + clump * 35 + blade * 10 + tuft * 52;
      }
      if (surface === 'gravel') {
        const cellX = Math.floor(x / 8);
        const cellY = Math.floor(y / 8);
        const pebble = random(cellX, cellY, 23);
        const dx = (x % 8) - (2 + random(cellX, cellY, 31) * 4);
        const dy = (y % 8) - (2 + random(cellX, cellY, 47) * 4);
        const radius = 1.3 + pebble * 2.1;
        const edge = Math.hypot(dx, dy);
        shade =
          125 +
          grain * 44 +
          macro * 18 +
          (edge < radius ? 32 : 0) -
          (Math.abs(edge - radius) < 0.65 ? 24 : 0);
      }
      if (surface === 'sci-fi')
        shade =
          145 +
          grain * 22 +
          (x % 32 === 0 || y % 32 === 0 ? 34 : 0) +
          (x % 32 > 1 && x % 32 < 4 && y % 16 < 9 ? 16 : 0);
      if (surface === 'water') {
        const wave = Math.sin(y * 0.36 + Math.sin(x * 0.1) * 2);
        const ripple = Math.sin(y * 0.73 + Math.sin(x * 0.17) * 1.4);
        shade =
          155 +
          grain * 20 +
          wave * 28 +
          ripple * 9 +
          Math.max(0, wave) ** 8 * 30;
      }
      if (surface === 'sand')
        shade =
          170 +
          grain * 32 +
          Math.sin(y * 0.24 + x * 0.07 + Math.sin(x * 0.04) * 2) * 16 +
          Math.sin(y * 0.05 + x * 0.016) * 12;
      if (surface === 'snow') {
        const patch = noise(x / 18, y / 18, 41);
        shade = 180 + grain * 20 + patch * 35 + broad * 12;
      }
      const tint = surface === 'grass' ? 3 : surface === 'sand' ? 2 : 0;
      data[index] = shade + tint + (surface === 'asphalt' ? 6 : 0);
      data[index + 1] = shade + (surface === 'grass' ? 3 : 0);
      data[index + 2] = shade - tint - (surface === 'asphalt' ? 6 : 0);
      data[index + 3] = 255;
    }
  }
  const texture = new DataTexture(data, size, size, RGBAFormat);
  texture.colorSpace = SRGBColorSpace;
  texture.wrapS = RepeatWrapping;
  texture.wrapT = RepeatWrapping;
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.anisotropy = 8;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function tunnelStoneTexture(): DataTexture {
  const size = 128;
  const data = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const row = Math.floor(y / 16);
      const offset = row % 2 ? 32 : 0;
      const block = Math.floor((x + offset) / 64);
      const grain = random(x, y, 131);
      const shade = 125 + random(block, row, 97) * 48 + grain * 26;
      const horizontal = y % 16;
      const vertical = (x + offset) % 64;
      const mortar = horizontal < 3 || vertical < 3;
      const edge = horizontal === 3 || vertical === 3;
      const highlight = horizontal === 4 || vertical === 4;
      const value = mortar
        ? 42 + grain * 17
        : shade - (edge ? 24 : 0) + (highlight ? 16 : 0);
      const index = (y * size + x) * 4;
      data[index] = value + 5;
      data[index + 1] = value;
      data[index + 2] = value - 7;
      data[index + 3] = 255;
    }
  }
  const texture = new DataTexture(data, size, size, RGBAFormat);
  texture.colorSpace = SRGBColorSpace;
  texture.wrapS = RepeatWrapping;
  texture.wrapT = RepeatWrapping;
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function markingTexture(): DataTexture {
  const size = 64;
  const data = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const grain = random(x, y, 89);
      const wear = noise(x / 13, y / 9, 53);
      const chip = grain < 0.055 ? 28 : grain < 0.13 ? 12 : 0;
      const value = 225 + wear * 22 - chip;
      const index = (y * size + x) * 4;
      data[index] = value;
      data[index + 1] = value;
      data[index + 2] = value;
      data[index + 3] = 255;
    }
  }
  const texture = new DataTexture(data, size, size, RGBAFormat);
  texture.colorSpace = SRGBColorSpace;
  texture.wrapS = RepeatWrapping;
  texture.wrapT = RepeatWrapping;
  texture.repeat.set(1, 8);
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function sciFiRoadEmissionTexture(): DataTexture {
  const size = 256;
  const data = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const panelX = x % 32;
      const panelY = y % 32;
      const cyan = panelX === 1 && panelY >= 4 && panelY <= 20;
      const violet = panelY === 2 && panelX >= 6 && panelX <= 25;
      const node =
        (panelX === 1 && panelY === 20) || (panelX === 25 && panelY === 2);
      const index = (y * size + x) * 4;
      data[index] = violet || node ? 175 : cyan ? 18 : 0;
      data[index + 1] = cyan || node ? 210 : violet ? 70 : 0;
      data[index + 2] = cyan || violet || node ? 255 : 0;
      data[index + 3] = 255;
    }
  }
  const texture = new DataTexture(data, size, size, RGBAFormat);
  texture.colorSpace = SRGBColorSpace;
  texture.wrapS = RepeatWrapping;
  texture.wrapT = RepeatWrapping;
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function foliageTexture(): DataTexture {
  const size = 64;
  const data = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const grain = random(x, y, 97);
      const patch = noise(x / 8, y / 8, 83);
      const leaf = noise(x / 2, y / 3, 67);
      const value = 145 + patch * 55 + leaf * 35 - (grain < 0.15 ? 38 : 0);
      const index = (y * size + x) * 4;
      data[index] = value - 3;
      data[index + 1] = value;
      data[index + 2] = value - 7;
      data[index + 3] = 255;
    }
  }
  const texture = new DataTexture(data, size, size, RGBAFormat);
  texture.colorSpace = SRGBColorSpace;
  texture.wrapS = RepeatWrapping;
  texture.wrapT = RepeatWrapping;
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.anisotropy = 2;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function edgeBloomTexture(): DataTexture {
  const size = 32;
  const data = new Uint8Array(size * 4);
  for (let x = 0; x < size; x++) {
    const distance = Math.abs((x + 0.5) / size - 0.5) * 2;
    const glow = (1 - distance) ** 3;
    data[x * 4] = 255;
    data[x * 4 + 1] = Math.round(glow * 255);
    data[x * 4 + 2] = 255;
    data[x * 4 + 3] = 255;
  }
  const texture = new DataTexture(data, size, 1, RGBAFormat);
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearFilter;
  texture.needsUpdate = true;
  return texture;
}

export function dashMaskTexture(): DataTexture {
  const width = 8;
  const height = 64;
  const data = new Uint8Array(width * height * 4);
  for (let y = 0; y < height; y++) {
    const visible = y / height < 0.25 ? 255 : 0;
    for (let x = 0; x < width; x++) {
      const index = (y * width + x) * 4;
      data[index] = visible;
      data[index + 1] = visible;
      data[index + 2] = visible;
      data[index + 3] = 255;
    }
  }
  const texture = new DataTexture(data, width, height, RGBAFormat);
  texture.wrapS = RepeatWrapping;
  texture.wrapT = RepeatWrapping;
  texture.repeat.set(1, 110 / 7);
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function shadowTexture(): DataTexture {
  const size = 64;
  const data = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const distance = Math.hypot(
        (x - size / 2) / (size / 2),
        (y - size / 2) / (size / 2),
      );
      const alpha = Math.max(0, 1 - distance);
      const index = (y * size + x) * 4;
      data[index] = 8;
      data[index + 1] = 15;
      data[index + 2] = 24;
      data[index + 3] = Math.round(alpha * alpha * 160);
    }
  }
  const texture = new DataTexture(data, size, size, RGBAFormat);
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function glowTexture(): DataTexture {
  const size = 64;
  const data = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const distance = Math.hypot(
        (x - size / 2) / (size / 2),
        (y - size / 2) / (size / 2),
      );
      const alpha = Math.max(0, 1 - distance) ** 2;
      const index = (y * size + x) * 4;
      data[index] = 255;
      data[index + 1] = 255;
      data[index + 2] = 255;
      data[index + 3] = Math.round(alpha * 255);
    }
  }
  const texture = new DataTexture(data, size, size, RGBAFormat);
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function pickupGlowTexture(): DataTexture {
  const size = 128;
  const data = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const radius = Math.hypot(
        (x - (size - 1) / 2) / ((size - 1) / 2),
        (y - (size - 1) / 2) / ((size - 1) / 2),
      );
      const halo = Math.exp(-(((radius - 0.68) / 0.065) ** 2));
      const outer = Math.exp(-(((radius - 0.78) / 0.09) ** 2)) * 0.25;
      const fill = Math.max(0, 1 - radius) ** 2 * 0.16;
      const index = (y * size + x) * 4;
      data[index] = 255;
      data[index + 1] = 255;
      data[index + 2] = 255;
      data[index + 3] = Math.round(Math.min(1, halo + outer + fill) * 255);
    }
  }
  const texture = new DataTexture(data, size, size, RGBAFormat);
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function headlightTexture(): DataTexture {
  const width = 64;
  const height = 128;
  const data = new Uint8Array(width * height * 4);
  for (let y = 0; y < height; y++) {
    const v = y / (height - 1);
    const spread = 0.9 + v * 0.1;
    for (let x = 0; x < width; x++) {
      const u = x / (width - 1);
      const edge = Math.max(0, 1 - (Math.abs(u - 0.5) * 2) / spread);
      const start = 0.1 + Math.min(1, v / 0.2) * 0.9;
      const core = edge ** 1.2 * 0.7 + edge ** 2 * 0.3;
      const fade = 1 - Math.max(0, (v - 0.65) / 0.35) ** 1.1;
      const alpha = core * start * fade;
      const index = (y * width + x) * 4;
      data[index] = 255;
      data[index + 1] = 255;
      data[index + 2] = 255;
      data[index + 3] = Math.round(alpha * 255);
    }
  }
  const texture = new DataTexture(data, width, height, RGBAFormat);
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function sunTexture(): DataTexture {
  const size = 64;
  const data = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const radius = Math.hypot(
        (x - size / 2) / (size / 2),
        (y - size / 2) / (size / 2),
      );
      const alpha =
        radius <= 0.68 ? 1 : Math.max(0, 1 - (radius - 0.68) / 0.32);
      const index = (y * size + x) * 4;
      data[index] = 255;
      data[index + 1] = 255;
      data[index + 2] = 255;
      data[index + 3] = Math.round(alpha * 255);
    }
  }
  const texture = new DataTexture(data, size, size, RGBAFormat);
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function cloudTexture(): DataTexture {
  const width = 128;
  const height = 64;
  const data = new Uint8Array(width * height * 4);
  const blobs = [
    [0.25, 0.55, 0.18],
    [0.45, 0.42, 0.23],
    [0.65, 0.52, 0.2],
    [0.8, 0.6, 0.13],
  ] as const;
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      let alpha = 0;
      for (const [cx, cy, radius] of blobs) {
        const dx = (x / width - cx) / radius;
        const dy = (y / height - cy) / (radius * 0.65);
        const wisps = noise(x / 18, y / 12, 19) * 0.18;
        alpha = Math.max(alpha, Math.exp(-(dx * dx + dy * dy) * (2.2 + wisps)));
      }

      const index = (y * width + x) * 4;
      const detail = noise(x / 8, y / 7, 37);
      data[index] = 245 + detail * 10;
      data[index + 1] = 248 + detail * 7;
      data[index + 2] = 255;
      data[index + 3] = Math.round(Math.max(0, alpha - 0.07) * 185);
    }
  }
  const texture = new DataTexture(data, width, height, RGBAFormat);
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function nebulaTexture(width = 512, height = 256): DataTexture {
  const data = new Uint8Array(width * height * 4);
  const noise = (x: number, y: number) => {
    const ix = Math.floor(x);
    const iy = Math.floor(y);
    const fx = x - ix;
    const fy = y - iy;
    const sx = fx * fx * (3 - 2 * fx);
    const sy = fy * fy * (3 - 2 * fy);
    const a = random(ix, iy, 29);
    const b = random(ix + 1, iy, 29);
    const c = random(ix, iy + 1, 29);
    const d = random(ix + 1, iy + 1, 29);
    return (a + (b - a) * sx) * (1 - sy) + (c + (d - c) * sx) * sy;
  };
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const u = x / width;
      const v = y / height;
      let cloud = 0;
      let amplitude = 0.55;
      let frequency = 3;
      for (let octave = 0; octave < 5; octave++) {
        cloud += noise(u * frequency, v * frequency * 2) * amplitude;
        frequency *= 2;
        amplitude *= 0.5;
      }
      const ribbon = Math.exp(
        -((v - (0.48 + Math.sin(u * 8) * 0.12)) ** 2) * 35,
      );
      const dark = Math.exp(
        -((v - (0.62 + Math.sin(u * 6 + 1) * 0.13)) ** 2) * 90,
      );
      const cyanBand = Math.exp(
        -((v - (0.3 + Math.sin(u * 7 + 2) * 0.1)) ** 2) * 60,
      );
      const bright = Math.max(0, cloud - 0.28) * ribbon * 2.2;
      const violet = Math.max(0, Math.sin(u * 7 + v * 4));
      const cyan = Math.max(0, cloud - 0.36) * cyanBand * 1.3;
      const star = random(x, y, 73) > 0.9988 ? 1 : 0;
      const i = (y * width + x) * 4;
      data[i] = Math.min(
        255,
        20 + bright * 155 + violet * bright * 125 + star * 180 - dark * 8,
      );
      data[i + 1] = Math.min(
        255,
        15 + bright * 105 + cyan * 150 + star * 210 - dark * 8,
      );
      data[i + 2] = Math.min(
        255,
        65 + bright * 190 + cyan * 175 + star * 230 - dark * 16,
      );
      data[i + 3] = 255;
    }
  }
  const texture = new DataTexture(data, width, height, RGBAFormat);
  texture.colorSpace = SRGBColorSpace;
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}

export function waterfallTexture(): DataTexture {
  const width = 64;
  const height = 128;
  const data = new Uint8Array(width * height * 4);
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const edge = Math.max(0, 1 - Math.abs((x / (width - 1) - 0.5) * 2));
      const streak = noise(x / 3, y / 18, 31) * 0.65 + random(x, y, 43) * 0.35;
      const index = (y * width + x) * 4;
      data[index] = 125 + streak * 95;
      data[index + 1] = 205 + streak * 50;
      data[index + 2] = 255;
      data[index + 3] = Math.round(edge ** 0.55 * (0.48 + streak * 0.52) * 235);
    }
  }
  const texture = new DataTexture(data, width, height, RGBAFormat);
  texture.colorSpace = SRGBColorSpace;
  texture.magFilter = LinearFilter;
  texture.minFilter = LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}
