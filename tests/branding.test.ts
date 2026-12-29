import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';

test('start screen and native launcher use the TurboVerse VR title', () => {
  const html = readFileSync(new URL('../index.html', import.meta.url), 'utf8');
  assert.match(html, /<title>TURBO VERSE VR<\/title>/);
  assert.match(html, /id="game-logo" aria-label="TURBO VERSE VR"/);
  assert.doesNotMatch(html, /\bLITE\b/i);
  const config = JSON.parse(
    readFileSync(new URL('../iwsdk.config.json', import.meta.url), 'utf8'),
  );
  assert.equal(config.native.appName, 'TurboVerse VR');
  assert.equal(config.native.packageId, 'com.wiibloke.turboversevr');
});
