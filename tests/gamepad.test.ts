import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  GamepadControls,
  gamepadKind,
  gamepadLabel,
  type Pad,
} from '../src/input/gamepad.ts';
import { detectDevice, preferredControlMode } from '../src/input/device.ts';
import { fullscreenLabel, toggleFullscreen } from '../src/ui/fullscreen.ts';

function pad(id = 'Xbox', axes: number[] = [], pressed: number[] = []): Pad {
  return {
    id,
    mapping: 'standard',
    connected: true,
    axes,
    buttons: Array.from({ length: 16 }, (_, index) => ({
      pressed: pressed.includes(index),
      value: pressed.includes(index) ? 1 : 0,
    })),
  };
}

test('gamepads detect Xbox, PlayStation, Meta Quest and standard Windows controllers', () => {
  assert.equal(gamepadKind(pad('Xbox 360 Controller')), 'xbox');
  assert.equal(
    gamepadKind(pad('DualSense Wireless Controller')),
    'playstation',
  );
  assert.equal(gamepadKind(pad('Meta Quest Touch')), 'meta-quest');
  assert.equal(gamepadKind(pad('Generic Windows Controller')), 'standard');
  assert.equal(gamepadLabel('meta-quest'), 'Meta Quest');
  assert.equal(
    detectDevice({ userAgent: 'OculusBrowser Quest' }),
    'meta-quest',
  );
  assert.equal(preferredControlMode('meta-quest'), 'gamepad');
});

test('right stick steers, triggers accelerate and brake, and face buttons fire and cycle camera', () => {
  const gamepad = new GamepadControls();
  assert.deepEqual(
    gamepad.poll([pad('DualSense', [0, 0, 0.8, -0.5], [0, 2, 6, 7])], false),
    ['camera'],
  );
  assert.equal(gamepad.controls.right, true);
  assert.equal(gamepad.controls.accelerate, true);
  assert.equal(gamepad.controls.brake, true);
  assert.equal(gamepad.controls.shoot, true);
  assert.equal(gamepad.controls.vertical, -0.5);
  assert.deepEqual(
    gamepad.poll([pad('DualSense', [0, 0, 0.8, -0.5], [0, 2, 6, 7])], false),
    [],
  );
  gamepad.poll([], false);
  assert.equal(gamepad.controls.right, false);
  assert.equal(gamepad.controls.vertical, undefined);
});

test('Quest controllers combine left and right triggers and expose menu edges', () => {
  const gamepad = new GamepadControls();
  const left = {
    ...pad('Meta Quest Touch Left', [0, 0, 0.7, 0], [0, 4]),
    hand: 'left',
    mapping: 'xr-standard',
  };
  const right = {
    ...pad('Meta Quest Touch Right', [], [0, 5]),
    hand: 'right',
    mapping: 'xr-standard',
  };
  assert.deepEqual(gamepad.poll([left, right], false), ['camera']);
  assert.equal(gamepad.controls.accelerate, true);
  assert.equal(gamepad.controls.brake, true);
  assert.equal(gamepad.controls.shoot, true);
  assert.equal(gamepad.controls.right, true);
  gamepad.poll([], false);
  assert.deepEqual(gamepad.poll([pad('Xbox', [], [12, 0])], true), [
    'select',
    'up',
  ]);
});

test('fullscreen toggles between window and full screen', async () => {
  let active = false;
  const document = {
    get fullscreenElement() {
      return active ? ({} as Element) : null;
    },
    exitFullscreen: async () => {
      active = false;
    },
  };
  const target = {
    requestFullscreen: async () => {
      active = true;
    },
  };
  assert.equal(fullscreenLabel(false), 'FULL SCREEN');
  assert.equal(fullscreenLabel(true), 'WINDOW');
  await toggleFullscreen(document, target);
  assert.equal(active, true);
  await toggleFullscreen(document, target);
  assert.equal(active, false);
  await assert.rejects(toggleFullscreen({}, {}), /unavailable/);
});
