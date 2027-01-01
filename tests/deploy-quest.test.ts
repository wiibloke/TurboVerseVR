import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { chmodSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import test from 'node:test';

const quest = (serial: string) =>
  `${serial}  device usb:1 product:eureka model:Quest_3 device:eureka`;

function deploy(devices: string[], env: Record<string, string> = {}) {
  const folder = mkdtempSync(join(tmpdir(), 'quest-'));
  const adb = join(folder, 'adb');
  // Anything beyond listing devices would touch a headset, so the stub rejects it.
  writeFileSync(
    adb,
    `#!/bin/bash\n[ "$1" = devices ] || { echo "unexpected adb $*" >&2; exit 9; }\ncat <<'LIST'\n${['List of devices attached', ...devices].join('\n')}\nLIST\n`,
  );
  chmodSync(adb, 0o755);
  try {
    const result = spawnSync(
      'bash',
      ['scripts/deploy-quest.sh', join(folder, 'missing.apk')],
      { encoding: 'utf8', env: { ...process.env, ADB: adb, ...env } },
    );
    return { code: result.status, text: result.stdout + result.stderr };
  } finally {
    rmSync(folder, { recursive: true });
  }
}

test('skips deployment when no Quest is ready', () => {
  for (const devices of [
    [],
    ['PHONE  device usb:1 product:oriole model:Pixel_6 device:oriole'],
    ['QUEST1  offline usb:1 transport_id:1'],
  ]) {
    const { code, text } = deploy(devices);
    assert.equal(code, 3, text);
    assert.match(text, /SKIPPED: no Quest is connected/);
  }
  const { code, text } = deploy(['QUEST1  unauthorized usb:1 transport_id:1']);
  assert.equal(code, 3, text);
  assert.match(text, /USB debugging is not approved/);
});

test('does not guess between headsets and needs a finished build', () => {
  const two = [quest('QUEST1'), quest('QUEST2')];
  assert.match(deploy(two).text, /FAILED: several Quests.*QUEST1 QUEST2/);
  const chosen = deploy(two, { QUEST_SERIAL: 'QUEST2' });
  assert.equal(chosen.code, 1);
  assert.match(chosen.text, /FAILED: no APK at/);
  assert.equal(deploy(two, { QUEST_SERIAL: 'QUEST3' }).code, 3);
});
