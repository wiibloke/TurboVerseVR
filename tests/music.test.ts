import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { raceTrack } from '../src/audio/tracks.ts';
import { soundLayers } from '../src/audio/arcade.ts';

test('combat sounds have distinct layered attacks, bodies and tails', () => {
  for (const kind of [
    'player',
    'bullet',
    'missile',
    'mine',
    'collision',
    'destroyed',
  ] as const) {
    const layers = soundLayers(kind);
    assert.ok(layers.length >= 3);
    assert.ok(layers.some((layer) => layer.type === 'sweep'));
    assert.ok(layers.some((layer) => layer.type === 'noise'));
  }
  assert.ok(soundLayers('collision').length > soundLayers('bullet').length);
  assert.ok(
    soundLayers('missile').some(
      (layer) => layer.type === 'sweep' && layer.to > layer.from,
    ),
  );
  assert.ok(
    soundLayers('player').some(
      (layer) => layer.type === 'noise' && layer.frequency >= 5000,
    ),
  );
});

test('each level uses the named music stage and alternates supplied tracks', () => {
  for (let level = 1; level <= 20; level++) {
    const track = decodeURIComponent(raceTrack(level));
    assert.match(
      track,
      level <= 5
        ? /First Tracks/
        : level <= 10
          ? /Middle Tracks/
          : level <= 15
            ? /Nearing End Tracks/
            : /Final Tracks/,
    );
    assert.equal(track.endsWith('-2.mp3'), level % 2 === 0);
    const data = readFileSync(new URL(raceTrack(level)));
    assert.ok(data.length > 100000);
    let maximum = 0;
    const bitrates = [
      0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320,
    ];
    const rates = [44100, 48000, 32000];
    for (let index = 0; index < data.length - 4;) {
      if (data[index] === 255 && (data[index + 1]! & 0xe6) === 0xe2) {
        const bitrate = (data[index + 2]! >> 4) & 15;
        const sample = (data[index + 2]! >> 2) & 3;
        if (bitrate > 0 && bitrate < 15 && sample < 3) {
          maximum = Math.max(maximum, bitrates[bitrate]!);
          assert.equal(rates[sample], 32000);
          index +=
            Math.floor((144000 * bitrates[bitrate]!) / rates[sample]!) +
            ((data[index + 2]! >> 1) & 1);
          continue;
        }
      }
      index++;
    }
    assert.equal(maximum, 256);
  }
  assert.equal(
    new Set(Array.from({ length: 20 }, (_, index) => raceTrack(index + 1)))
      .size,
    8,
  );
});
