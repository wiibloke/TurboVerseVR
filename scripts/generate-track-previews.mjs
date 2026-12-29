import { mkdir } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { Buffer } from 'node:buffer';
import sharp from 'sharp';
import { LEVELS } from '../src/config/game.ts';
import { trackScene } from '../src/ui/tracks.ts';

const directory = new URL('../public/tracks/', import.meta.url);
await mkdir(directory, { recursive: true });
for (const level of LEVELS) {
  for (const [detail, width, height] of [
    ['thumbnail', 384, 256],
    ['full', 768, 512],
  ]) {
    const svg = trackScene(level.id, detail);
    await sharp(Buffer.from(svg))
      .resize(width, height)
      .png()
      .toFile(
        fileURLToPath(new URL(`level-${level.id}-${detail}.png`, directory)),
      );
  }
}
