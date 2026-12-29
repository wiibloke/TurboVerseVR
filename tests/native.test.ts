import assert from 'node:assert/strict';
import test from 'node:test';
import { Euler, Matrix4 } from 'three';
import {
  nativeButtonAt,
  nativeButtons,
  nativeControls,
  nativeLevelPage,
  nativeMenuAnchor,
  clearNativeEvents,
  readNativeScores,
  recordNativeScore,
} from '../src/native/state.ts';
import {
  cycleNativeSetting,
  DEFAULT_NATIVE_SETTINGS,
  nativeComfortOpacity,
  nativeRecenterYaw,
  nativeRefreshRates,
  nativeRefreshTarget,
  nativeCenteredMatrix,
  nativeRaceHudMatrix,
  readNativeSettings,
} from '../src/native/settings.ts';
import {
  nativePerformance,
  sampleNativePerformance,
} from '../src/native/performance.ts';
import { levelLighting } from '../src/core/lighting.ts';
import { LEVEL_THEMES } from '../src/config/game.ts';
import { arcadePalette } from '../src/core/arcade.ts';
import { nativeSpeedDisplay } from '../src/ui/meters.ts';

test('bold arcade uses distinct world colors and a readable digital speed', () => {
  assert.equal(arcadePalette('real').pickup, 0xffd54a);
  assert.equal(arcadePalette('sci-fi').pickup, 0x65f5ff);
  assert.notEqual(arcadePalette('real').sky, arcadePalette('sci-fi').sky);
  assert.notEqual(
    arcadePalette('sci-fi').edge,
    arcadePalette('sci-fi').opposite,
  );
  assert.equal(nativeSpeedDisplay(1), 10);
  assert.equal(nativeSpeedDisplay(14.2), 142);
  assert.equal(nativeSpeedDisplay(20), 160);
});

test('native controllers split gas, brake, fire and menu edges by hand', () => {
  const pad = (handedness: string, axes: number[], buttons: number[]) => ({
    handedness,
    gamepad: {
      axes,
      buttons: buttons.map((value) => ({ pressed: value > 0.6, value })),
    },
  });
  const first = nativeControls(
    [
      pad('left', [0, 0, -0.8, 0], [1, 0, 0, 0, 1, 0, 0, 1]),
      pad('right', [0, 0, 0, 0], [1]),
    ],
    new Set(),
  );
  assert.equal(first.controls.left, true);
  assert.equal(first.controls.accelerate, true);
  assert.equal(first.controls.brake, true);
  assert.equal(first.controls.shoot, true);
  assert.deepEqual([...first.edges].sort(), [
    'left:a',
    'left:menu',
    'left:select',
    'right:select',
  ]);
  const repeat = nativeControls(
    [pad('left', [0, 0, 0, 0], [1, 0, 0, 0, 1, 0, 0, 1])],
    first.held,
  );
  assert.equal(repeat.edges.size, 0);
  assert.equal(repeat.controls.left, false);
});

test('native fog preserves a longer view in both environments', () => {
  for (const theme of LEVEL_THEMES) {
    for (const environment of ['real', 'sci-fi'] as const) {
      const classic = levelLighting(theme, environment);
      const native = levelLighting(theme, environment, true);
      assert.equal(native.fogFar, classic.fogFar * 1.8);
      assert.ok(native.fogFar >= 420);
    }
  }
});

test('native menu hit testing excludes disabled levels and mode buttons', () => {
  const home = nativeButtons('home', 'classic', 0, 1);
  assert.equal(nativeButtonAt(home, 400, 300)?.action, 'race');
  assert.equal(nativeButtonAt(home, 400, 580), undefined);
  assert.equal(nativeButtonAt(home, 1000, 750), undefined);
  const levels = nativeButtons('levels', 'classic', 0, 2);
  assert.equal(nativeButtonAt(levels, 200, 280)?.action, 'level:1');
  assert.equal(nativeButtonAt(levels, 600, 420)?.action, undefined);
  assert.equal(nativeButtonAt(levels, 400, 670)?.action, 'home');
});

test('native level pages and result actions follow campaign progress', () => {
  assert.equal(nativeLevelPage(1), 0);
  assert.equal(nativeLevelPage(5), 0);
  assert.equal(nativeLevelPage(6), 1);
  assert.equal(nativeLevelPage(20), 3);
  assert.equal(
    nativeButtons('result', 'immersive', 0, 20, 'retry')[0]?.label,
    'RETRY LEVEL',
  );
  assert.equal(
    nativeButtons('result', 'immersive', 0, 20, 'next')[0]?.label,
    'NEXT LEVEL',
  );
  assert.equal(
    nativeButtons('result', 'immersive', 0, 20, 'restart')[0]?.label,
    'RESTART CAMPAIGN',
  );
});

test('native leaderboard persists valid scores and keeps the best five', () => {
  assert.deepEqual(readNativeScores('not-json'), []);
  assert.deepEqual(readNativeScores('[{"score":10,"level":0}]'), []);
  assert.deepEqual(readNativeScores('[{"score":10,"level":1}]'), [
    { score: 10, level: 1 },
  ]);
  let scores = readNativeScores(null);
  for (let index = 1; index <= 7; index++)
    scores = recordNativeScore(scores, index * 100, index);
  assert.deepEqual(
    scores.map((entry) => entry.score),
    [700, 600, 500, 400, 300],
  );
  assert.deepEqual(recordNativeScore(scores, -1, 1), scores);
});

test('Quest settings expose controller, comfort, audio and display controls', () => {
  const controls = nativeButtons('settings', 'immersive', 0, 1);
  assert.deepEqual(
    controls.map((button) => button.action),
    [
      'handedness',
      'comfort',
      'haptics',
      'assist',
      'steering',
      'camera',
      'home',
      'settings-next',
    ],
  );
  assert.equal(nativeButtonAt(controls, 400, 290)?.action, 'handedness');
  assert.equal(nativeButtonAt(controls, 400, 700)?.action, 'home');
  assert.equal(
    nativeButtons('settings', 'classic', 0, 1).find(
      (button) => button.action === 'camera',
    )?.disabled,
    true,
  );
  assert.deepEqual(
    nativeButtons('settings', 'immersive', 1, 1).map((button) => button.action),
    [
      'music',
      'effects',
      'graphics',
      'recenter',
      'reset-settings',
      'refresh',
      'home',
      'settings-next',
    ],
  );
});

test('Quest settings are bounded, persisted and cycle without changing the original', () => {
  assert.deepEqual(readNativeSettings('invalid'), DEFAULT_NATIVE_SETTINGS);
  assert.deepEqual(
    readNativeSettings(
      '{"music":200,"effects":-10,"graphics":"ultra","camera":9}',
    ),
    {
      ...DEFAULT_NATIVE_SETTINGS,
      music: 100,
      effects: 0,
    },
  );
  const settings = cycleNativeSetting(DEFAULT_NATIVE_SETTINGS, 'handedness');
  assert.equal(settings.handedness, 'left');
  assert.equal(DEFAULT_NATIVE_SETTINGS.handedness, 'right');
  assert.equal(cycleNativeSetting(settings, 'handedness').handedness, 'right');
  assert.equal(
    cycleNativeSetting({ ...settings, music: 100 }, 'music').music,
    0,
  );
  assert.deepEqual(nativeRefreshRates([72, 90]), [72, 90]);
  assert.deepEqual(nativeRefreshRates(), [72, 90, 120]);
  assert.equal(nativeRefreshTarget(120, [72, 90]), 90);
  assert.equal(nativeRefreshTarget(120, [72, 90, 120]), 120);
  assert.equal(nativeRefreshTarget(90, [72]), 72);
});

test('Quest defaults prioritize 120 Hz and high graphics while preserving explicit choices', () => {
  assert.equal(DEFAULT_NATIVE_SETTINGS.refresh, 120);
  assert.equal(DEFAULT_NATIVE_SETTINGS.graphics, 'high');
  assert.equal(
    readNativeSettings('{"refresh":90,"graphics":"balanced"}').refresh,
    120,
  );
  assert.equal(
    readNativeSettings(
      '{"refresh":90,"graphics":"balanced","questPreferencesVersion":2}',
    ).refresh,
    90,
  );
  assert.equal(
    readNativeSettings('{"refresh":72,"graphics":"performance"}').graphics,
    'performance',
  );
});

test('Quest adaptive performance only reduces quality after sustained slow frames', () => {
  const state = nativePerformance();
  for (let index = 0; index < 119; index++)
    sampleNativePerformance(state, 0.02, 120);
  assert.equal(state.scale, 1);
  sampleNativePerformance(state, 0.02, 120);
  assert.equal(state.scale, 0.95);
  for (let index = 0; index < 120; index++)
    sampleNativePerformance(state, 0.006, 120);
  assert.equal(state.scale, 0.975);
});

test('left-handed Quest controls swap steering and triggers without swapping fire', () => {
  const pad = (handedness: string, x: number, trigger: boolean) => ({
    handedness,
    gamepad: {
      axes: [0, 0, x, 0],
      buttons: [
        { pressed: trigger },
        { pressed: false },
        { pressed: false },
        { pressed: false },
        { pressed: true },
      ],
    },
  });

  test('Quest menus use directional buttons and B/Y back without motion pointers', () => {
    const input = nativeControls(
      [
        {
          handedness: 'right',
          gamepad: {
            axes: [],
            buttons: Array.from({ length: 16 }, (_, index) => ({
              pressed: index === 5 || index === 13,
            })),
          },
        },
      ],
      new Set(),
    );
    assert.equal(input.menu, 1);
    assert.equal(input.edges.has('right:camera'), true);
    assert.equal(input.edges.has('right:select'), false);
  });
  const input = nativeControls(
    [pad('right', 0.8, true), pad('left', 0, true)],
    new Set(),
    'left',
  );
  assert.equal(input.controls.right, true);
  assert.equal(input.controls.accelerate, true);
  assert.equal(input.controls.brake, true);
  assert.equal(input.controls.shoot, true);
});

test('Quest comfort vignette is disabled outside immersive settings and recenter uses head yaw', () => {
  assert.equal(nativeComfortOpacity(false, 8, 1, true), 0);
  assert.equal(nativeComfortOpacity(true, 1, 0, false), 0);
  assert.ok(nativeComfortOpacity(true, 8, 1, true) > 0.3);
  assert.equal(nativeRecenterYaw(0, 0, 0, 1), -0);
  assert.ok(
    Math.abs(
      nativeRecenterYaw(0, Math.sin(Math.PI / 4), 0, Math.cos(Math.PI / 4)) +
        Math.PI / 2,
    ) < 0.001,
  );
});

test('Quest menus stay anchored when the player moves their head', () => {
  const first = new Matrix4().makeTranslation(1, 2, 3);
  const anchor = nativeMenuAnchor(undefined, 'race', 'home', first);
  const moved = new Matrix4().makeTranslation(9, 8, 7);
  assert.equal(nativeMenuAnchor(anchor, 'home', 'settings', moved), anchor);
  assert.deepEqual(anchor?.elements, first.elements);
  assert.equal(nativeMenuAnchor(anchor, 'settings', 'race', moved), undefined);
});

test('Quest level previews and all-level override are available from the selector', () => {
  const locked = nativeButtons('levels', 'classic', 0, 1);
  assert.equal(
    locked.find((button) => button.action === 'level:2')?.disabled,
    true,
  );
  assert.equal(
    locked.find((button) => button.action === 'unlock-levels')?.label,
    'ALL LEVELS: OFF',
  );
  const all = nativeButtons(
    'levels',
    'classic',
    3,
    1,
    undefined,
    undefined,
    true,
  );
  assert.equal(
    all.find((button) => button.action === 'level:20')?.disabled,
    false,
  );
  assert.deepEqual(
    nativeButtons('level-preview', 'classic', 0, 1).map(
      (button) => button.action,
    ),
    ['preview-race', 'preview-demo', 'preview-back'],
  );
});

test('Quest centered view strips headset pitch and roll while retaining heading', () => {
  const camera = new Matrix4().makeRotationFromEuler(new Euler(0.4, 0.7, 0.3));
  camera.setPosition(1, 2, 3);
  const centered = nativeCenteredMatrix(camera);
  assert.equal(centered.elements[12], 1);
  assert.equal(centered.elements[13], 2);
  assert.equal(centered.elements[14], 3);
  assert.ok(Math.abs(centered.elements[4]) < 0.001);
  assert.ok(Math.abs(centered.elements[6]) < 0.001);
});

test('race HUD stays fixed to the game view rather than following head movement', () => {
  const center = new Matrix4().makeTranslation(1, 2, 3);
  const rig = new Matrix4().makeRotationY(0.4);
  assert.equal(nativeRaceHudMatrix('classic', center, rig), center);
  const immersive = nativeRaceHudMatrix('immersive', center, rig);
  assert.ok(Math.abs(immersive.elements[4]) < 0.001);
  assert.ok(Math.abs(immersive.elements[6]) < 0.001);
});

test('Quest audio events are drained so one shot never repeats every frame', () => {
  const model = { events: ['shoot', 'pickup'] };
  clearNativeEvents(model);
  assert.deepEqual(model.events, []);
});
