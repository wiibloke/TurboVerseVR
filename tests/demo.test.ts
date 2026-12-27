import assert from 'node:assert/strict';
import { test } from 'node:test';
import { CONFIG, featureWindow, splitSchedule } from '../src/config/game.ts';
import {
  nextCameraView,
  CAMERA_VIEWS,
  cameraRearBlend,
  cameraTransitionBlend,
  cameraViews,
  cameraViewLabel,
  cameraTopDownFraming,
  cameraRearLookZ,
  cameraTunnel,
} from '../src/core/camera.ts';
import {
  DEMO_IDLE_SECONDS,
  demoControls,
  demoShouldStart,
  gamepadInput,
  randomDemoLevel,
  demoShouldShoot,
  randomDemoCamera,
} from '../src/game/demo.ts';
import { emptyControls, GameModel } from '../src/game/model.ts';
import { SPACE, spacePosition } from '../src/game/space.ts';
import { HomeMusic, HOME_MUSIC_URL } from '../src/audio/home.ts';
import { PerspectiveCamera, Vector3 } from 'three';

test('camera modes cycle through rear, low rear, cockpit and bumper without a middle mode', () => {
  assert.deepEqual(CAMERA_VIEWS, [
    'TOP DOWN',
    '3D REAR',
    'LOW REAR',
    'IN CAR',
    'FRONT BUMPER',
  ]);
  assert.ok(cameraRearBlend(1) >= 0.7);
  assert.equal(nextCameraView(0), 1);
  assert.equal(nextCameraView(1), 2);
  assert.equal(nextCameraView(2), 3);
  assert.equal(nextCameraView(3), 4);
  assert.equal(nextCameraView(4), 0);
  assert.equal(cameraRearBlend(0), 0);
  const topDown = cameraTopDownFraming(1024, 768);
  assert.equal(topDown.y, 39);
  assert.equal(topDown.z, 26);
  assert.equal(topDown.lookZ, -10);
  assert.ok(cameraRearLookZ(1, 2.4, 0.75) < cameraRearLookZ(1, 1, 0.75));
  const camera = new PerspectiveCamera(55, 1024 / 768, 0.1, 360);
  camera.position.set(0, topDown.y, topDown.z);
  camera.lookAt(0, 0.5, topDown.lookZ);
  camera.updateMatrixWorld();
  const player = new Vector3(0, 0, CONFIG.playerZ).project(camera);
  const rear = new Vector3(0, 0, CONFIG.playerZ + 6).project(camera);
  assert.ok(player.y < -0.5);
  assert.ok(rear.y > -1);
  assert.deepEqual(cameraViews(true), [2, 3, 4]);
  assert.equal(nextCameraView(1, true), 2);
  assert.equal(nextCameraView(4, true), 2);
  assert.equal(cameraViewLabel(2, true), 'Camera view 1 of 3: LOW REAR');
  assert.notEqual(
    randomDemoCamera(() => 0, 1),
    1,
  );
  assert.ok(cameraViews(true).includes(randomDemoCamera(() => 0.99, 4, true)));
  assert.ok(cameraTransitionBlend(0.25) > 0 && cameraTransitionBlend(0.25) < 1);
});

test('tunnel camera zoom applies in demo and returns smoothly for rear views', () => {
  const zone = splitSchedule(8)[0]!;
  const window = featureWindow(8, zone);
  assert.equal(cameraTunnel(0, 8).active, false);
  assert.equal(cameraTunnel(window.start, 8).blend, 0);
  assert.ok(cameraTunnel(zone.at - 80, 8).blend > 0);
  assert.equal(cameraTunnel(zone.at, 8).blend, 1);
  assert.equal(cameraTunnel(zone.at + zone.length, 8).blend, 1);
  assert.ok(cameraTunnel(zone.at + zone.length + 100, 8).blend > 0.9);
  assert.equal(cameraTunnel(window.end, 8).blend, 0);
  assert.equal(cameraTunnel(window.end + 1, 8).active, false);
  assert.equal(cameraTunnel(zone.at, 8).active, true);
  assert.equal(cameraTunnel(splitSchedule(8)[1]!.at, 8).active, false);
  const game = new GameModel(() => 0.5);
  game.demo = true;
  game.startLevel(8);
  game.distance = zone.at + CONFIG.playerZ;
  assert.equal(game.featureCamera, 1);
  assert.ok(
    cameraViews()
      .slice(0, 3)
      .every((view) => cameraRearBlend(view) <= 1),
  );
});

test('demo starts only after thirty idle seconds on the unobstructed main screen', () => {
  assert.equal(
    demoShouldStart(
      1000,
      1000 + DEMO_IDLE_SECONDS * 1000 - 1,
      true,
      false,
      true,
    ),
    false,
  );
  assert.equal(
    demoShouldStart(1000, 1000 + DEMO_IDLE_SECONDS * 1000, true, false, true),
    true,
  );
  assert.equal(demoShouldStart(1000, 40000, true, false, false), false);
  assert.equal(demoShouldStart(1000, 40000, false, false, true), false);
  assert.equal(demoShouldStart(1000, 40000, true, true, true), false);
  assert.equal(
    randomDemoLevel(() => 0, 1),
    2,
  );
  assert.equal(
    randomDemoLevel(() => 0.99, 20),
    19,
  );
  const previousDemo = 8;
  for (const random of [0, 0.25, 0.5, 0.75, 0.99])
    assert.notEqual(
      randomDemoLevel(() => random, previousDemo),
      previousDemo,
    );
  assert.equal(
    gamepadInput([
      null,
      { buttons: [{ pressed: false, value: 0 }], axes: [0.1, 0] },
    ]),
    false,
  );
  assert.equal(
    gamepadInput([{ buttons: [{ pressed: true }], axes: [] }]),
    true,
  );
  assert.equal(gamepadInput([{ buttons: [], axes: [0.6] }]), true);
});

test('autopilot targets the off-center bonus and cannot fail a space collision', () => {
  const game = new GameModel(() => 0.5);
  game.demo = true;
  game.startLevel(4);
  const ramp = game.spaceRamp!;
  game.distance = ramp.pickup - 80 + CONFIG.playerZ;
  game.playerX = 0;
  const controls = demoControls(game);
  assert.equal(controls.accelerate, true);
  assert.equal(controls.shoot, false);
  assert.equal(controls.right, ramp.lane > 0);
  assert.equal(controls.left, ramp.lane < 0);
  game.damage = 95;
  game.step(0.05, controls);
  assert.equal(game.damage, 0);
  game.space.start(8, 4);
  game.space.demo = true;
  game.space.phase = 'battle';
  game.space.spawned = 1;
  const enemy = game.space.enemies[0]!;
  enemy.active = true;
  enemy.index = 4;
  enemy.age = (SPACE.playerZ + 55) / 9 - 0.01;
  const position = spacePosition(0, 4, enemy.age, 0);
  enemy.x = position.x;
  enemy.z = position.z;
  game.space.playerX = enemy.x;
  game.step(0.02, emptyControls());
  assert.equal(game.space.collision, false);
  assert.equal(game.space.active, true);
});

test('demo fires only when an enemy is ahead and aligned', () => {
  const game = new GameModel(() => 0.5);
  game.start();
  const enemy = game.enemies[0]!;
  enemy.active = true;
  enemy.x = 0;
  enemy.z = -15;
  assert.equal(demoShouldShoot(game), true);
  enemy.x = 8;
  assert.equal(demoShouldShoot(game), false);
  enemy.x = 0;
  enemy.z = 20;
  assert.equal(demoShouldShoot(game), false);
  game.space.start(8);
  game.space.phase = 'battle';
  const spaceEnemy = game.space.enemies[0]!;
  spaceEnemy.active = true;
  spaceEnemy.x = 0;
  spaceEnemy.z = -20;
  assert.equal(demoShouldShoot(game), true);
  spaceEnemy.x = 10;
  assert.equal(demoShouldShoot(game), false);
});

test('home music uses the supplied track and respects play, stop and volume', () => {
  assert.match(HOME_MUSIC_URL, /Music\/Turbo%20Accelerator\.mp3$/);
  let plays = 0;
  let ended = () => {};
  const audio = {
    paused: true,
    ended: false,
    currentTime: 0,
    volume: 1,
    preload: '' as const,
    play: () => {
      plays++;
      audio.paused = false;
      return Promise.resolve();
    },
    pause: () => {
      audio.paused = true;
    },
    addEventListener: (_type: 'ended', listener: () => void) => {
      ended = listener;
    },
  };
  const music = new HomeMusic(audio);
  music.setVolume(45);
  assert.equal(audio.volume, 0.45);
  music.play();
  music.play();
  assert.equal(plays, 1);
  music.stop();
  assert.equal(audio.paused, true);
  assert.equal(audio.currentTime, 0);
  assert.equal(music.finished, false);
  ended();
  assert.equal(music.finished, true);
  music.stop();
  assert.equal(music.finished, false);
});
