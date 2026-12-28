import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  assignBinding,
  bindingLabel,
  defaultBindings,
  effectiveBindings,
  gamepadInputs,
  readBindings,
} from '../src/input/bindings.ts';
import { moveGamepadCursor } from '../src/input/gamepad-cursor.ts';
import { GamepadControls, type Pad } from '../src/input/gamepad.ts';

const pad = (axes: number[] = [], pressed: number[] = []): Pad => ({
  id: 'Xbox',
  mapping: 'standard',
  connected: true,
  axes,
  buttons: Array.from({ length: 16 }, (_, index) => ({
    pressed: pressed.includes(index),
    value: pressed.includes(index) ? 1 : 0,
  })),
});

test('bindings preserve defaults and serialize independent keyboard, remote and gamepad mappings', () => {
  const empty = readBindings();
  assert.deepEqual(defaultBindings('keyboard').accelerate, 'ArrowUp');
  assert.equal(defaultBindings('keyboard', 'qaop').accelerate, 'KeyQ');
  assert.equal(
    defaultBindings('remote', undefined, 'left').accelerate,
    'ArrowRight',
  );
  assert.equal(
    defaultBindings('gamepad', undefined, undefined, 'playstation').accelerate,
    'button:4',
  );
  let saved = assignBinding(
    empty,
    'keyboard',
    'shoot',
    'KeyF',
    defaultBindings('keyboard'),
  );
  saved = assignBinding(
    saved,
    'remote',
    'camera',
    'PlayPause',
    defaultBindings('remote'),
  );
  saved = assignBinding(
    saved,
    'gamepad',
    'accelerate',
    'button:6',
    defaultBindings('gamepad'),
  );
  assert.deepEqual(readBindings(JSON.stringify(saved)), saved);
  assert.equal(effectiveBindings('keyboard', saved).shoot, 'KeyF');
  assert.equal(effectiveBindings('remote', saved).camera, 'PlayPause');
  assert.equal(effectiveBindings('remote', saved).shoot, '');
  assert.equal(effectiveBindings('gamepad', saved).accelerate, 'button:6');
  assert.equal(bindingLabel('keyboard', 'KeyF'), 'F');
  assert.equal(bindingLabel('gamepad', 'button:4', 'playstation'), 'L1');
  assert.equal(bindingLabel('gamepad', 'axis:2:positive'), 'RIGHT STICK →');
  assert.deepEqual(readBindings('{bad'), empty);
});

test('rebindings swap conflicts without losing the original control', () => {
  const empty = readBindings();
  const saved = assignBinding(
    empty,
    'keyboard',
    'shoot',
    'KeyC',
    defaultBindings('keyboard'),
  );
  assert.equal(saved.keyboard.shoot, 'KeyC');
  assert.equal(saved.keyboard.camera, 'Space');
  const gamepad = assignBinding(
    empty,
    'gamepad',
    'accelerate',
    'axis:2:positive',
    defaultBindings('gamepad'),
  );
  assert.equal(gamepad.gamepad.accelerate, 'axis:2:positive');
  assert.equal(effectiveBindings('gamepad', gamepad).brake, 'button:5');
});

test('gamepad captures button and stick edges and supports right-stick pointer and R3 click', () => {
  const gamepad = new GamepadControls();
  assert.deepEqual(
    [...gamepadInputs([pad([0.9, 0, 0, 0], [4])])],
    ['button:4', 'axis:0:positive'],
  );
  gamepad.poll([pad([0, 0, 0.8, -0.5])], true);
  assert.deepEqual(gamepad.pointer, { x: 0.8, y: -0.5 });
  assert.deepEqual(gamepad.poll([pad([0, 0, 0.8, -0.5], [11])], true), [
    'select',
  ]);
  gamepad.poll([], true);
  assert.deepEqual(gamepad.poll([pad([-0.8, 0])], true), []);
  assert.deepEqual(gamepad.pointer, { x: -0.8, y: 0 });
});

test('virtual gamepad mouse moves smoothly, respects deadzone and stays inside the game', () => {
  assert.deepEqual(moveGamepadCursor(50, 50, 0.1, -0.1, 0.1, 100, 100), {
    x: 50,
    y: 50,
  });
  assert.ok(moveGamepadCursor(50, 50, 1, 0, 0.1, 100, 100).x > 50);
  assert.deepEqual(moveGamepadCursor(98, 1, 1, -1, 1, 100, 100), {
    x: 99,
    y: 0,
  });
});
