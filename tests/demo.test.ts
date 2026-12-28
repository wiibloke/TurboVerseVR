import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  CONFIG,
  breakerEntry,
  featureWindow,
  SPLIT_TRANSITION,
  splitProfile,
  splitSchedule,
} from '../src/config/game.ts';
import {
  nextCameraView,
  CAMERA_VIEWS,
  cameraFraming,
  cameraRearBlend,
  cameraTransitionBlend,
  cameraViews,
  availableCameraView,
  readCameraView,
  cameraViewLabel,
  cameraTopDownFraming,
  cameraWheelFraming,
  cameraRearLookZ,
  cameraTunnel,
  cameraTunnelExitZ,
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

test('camera modes cycle from rear views directly to the steering wheel', () => {
  assert.deepEqual(CAMERA_VIEWS, [
    'TOP DOWN',
    'CLOSE BEHIND',
    'STEERING WHEEL',
  ]);
  assert.equal(cameraRearBlend(1), 1);
  assert.equal(nextCameraView(0), 1);
  assert.equal(nextCameraView(1), 2);
  assert.equal(nextCameraView(2), 0);
  assert.deepEqual(cameraWheelFraming(), {
    y: 1.3,
    lookY: 1.1,
    z: CONFIG.playerZ,
    fov: 72,
  });
  assert.equal(cameraRearBlend(0), 0);
  const topDown = cameraTopDownFraming(1024, 768);
  assert.equal(topDown.y, 39);
  assert.equal(topDown.z, 26);
  assert.equal(topDown.lookZ, -10);
  assert.equal(cameraRearLookZ(1, 2.4, 0.75), cameraRearLookZ(1, 1, 0.75));
  const camera = new PerspectiveCamera(55, 1024 / 768, 0.1, 360);
  camera.position.set(0, topDown.y, topDown.z);
  camera.lookAt(0, 0.5, topDown.lookZ);
  camera.updateMatrixWorld();
  const player = new Vector3(0, 0, CONFIG.playerZ).project(camera);
  const rear = new Vector3(0, 0, CONFIG.playerZ + 6).project(camera);
  assert.ok(player.y < -0.5);
  assert.ok(rear.y > -1);
  assert.deepEqual(cameraViews(true), [1, 2]);
  assert.equal(availableCameraView(3), 1);
  assert.equal(availableCameraView(0, true), 1);
  assert.equal(availableCameraView(2, true), 2);
  assert.equal(readCameraView('0'), 0);
  assert.equal(readCameraView('2'), 2);
  assert.equal(readCameraView('3'), 1);
  assert.equal(readCameraView(undefined), 1);
  assert.equal(nextCameraView(3), 2);
  assert.equal(cameraViewLabel(3), 'Camera view 2 of 3: CLOSE BEHIND');
  assert.equal(nextCameraView(1, true), 2);
  assert.equal(nextCameraView(2, true), 1);
  assert.equal(cameraViewLabel(1, true), 'Camera view 1 of 2: CLOSE BEHIND');
  assert.equal(cameraViewLabel(2), 'Camera view 3 of 3: STEERING WHEEL');
  assert.notEqual(
    randomDemoCamera(() => 0, 1),
    1,
  );
  assert.ok(cameraViews(true).includes(randomDemoCamera(() => 0.99, 2, true)));
  for (const low of [false, true]) {
    for (const previous of [0, 1, 2, 3] as const) {
      for (const random of [0, 0.3, 0.6, 0.99]) {
        const selected = randomDemoCamera(() => random, previous, low);
        assert.ok(cameraViews(low).includes(selected));
        assert.notEqual(selected, availableCameraView(previous, low));
      }
    }
  }
  assert.ok(cameraTransitionBlend(0.25) > 0 && cameraTransitionBlend(0.25) < 1);
});

test('tunnel camera zoom applies in demo and returns smoothly for rear views', () => {
  const zone = splitSchedule(8)[0]!;
  const window = featureWindow(8, zone);
  assert.equal(cameraTunnel(0, 8).active, false);
  assert.equal(cameraTunnel(window.start, 8).blend, 0);
  assert.equal(
    cameraTunnel(zone.at - SPLIT_TRANSITION - CONFIG.tunnelCameraClearance, 8)
      .blend,
    1,
  );
  assert.equal(cameraTunnel(zone.at - 80, 8).blend, 1);
  assert.equal(cameraTunnel(zone.at, 8).blend, 1);
  assert.equal(cameraTunnel(zone.at + zone.length, 8).blend, 1);
  assert.ok(cameraTunnel(zone.at + zone.length + 100, 8).blend > 0.9);
  assert.equal(cameraTunnel(zone.at + zone.length + 130, 8).blend, 1);
  assert.ok(cameraTunnel(zone.at + zone.length + 150, 8).blend < 1);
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

test('demo and gameplay cameras clear tunnel portals before zooming out at any screen width', () => {
  const level = 8;
  const zone = splitSchedule(level)[0]!;
  const entrance = zone.at - SPLIT_TRANSITION;
  const exit = zone.at + zone.length + SPLIT_TRANSITION;
  const game = new GameModel(() => 0.5);
  game.startLevel(level);
  for (const demo of [false, true]) {
    game.demo = demo;
    for (const [width, height] of [
      [1024, 768],
      [768, 1024],
      [390, 844],
      [320, 900],
    ]) {
      const framing = cameraFraming(width!, height!);
      const topDown = cameraTopDownFraming(width!, height!);
      for (const view of [0, 1] as const) {
        for (let world = entrance - 120; world <= exit + 120; world += 2) {
          game.distance = world + CONFIG.playerZ;
          const tunnel = cameraTunnel(world, level);
          assert.equal(game.featureCamera, tunnel.blend);
          const rear = cameraRearBlend(view);
          const mix = rear * rear * (3 - 2 * rear);
          const featureBlend = Math.max(game.featureCamera, mix);
          const heightAt = splitProfile(world, level, 1, 'real').height;
          const featureY = heightAt + CONFIG.tunnelCameraHeight;
          const featureZ = CONFIG.tunnelCameraDistance;
          let y = framing.y + (featureY - framing.y) * featureBlend;
          let z = framing.z + (featureZ - framing.z) * featureBlend;
          if (view === 0) {
            y = topDown.y + (y - topDown.y) * tunnel.blend;
            z = topDown.z + (z - topDown.z) * tunnel.blend;
          }
          if (tunnel.active) z = cameraTunnelExitZ(world, level, z);
          const cameraWorld = world - (z - CONFIG.playerZ);
          if (cameraWorld >= entrance - 2 && cameraWorld <= exit + 2) {
            const cameraTrack = splitProfile(cameraWorld, level, 1, 'real');
            assert.ok(
              y < cameraTrack.height + CONFIG.tunnelHeight - 1,
              `view ${view}, ${width}x${height}, player ${world}, camera ${cameraWorld}: ${y}`,
            );
          }
          if (view === 0 && world === exit + 20) {
            assert.equal(z, CONFIG.tunnelCameraDistance);
            assert.equal(y, CONFIG.tunnelCameraHeight);
          }
          if (view === 0 && world === exit + 90) {
            assert.equal(z, topDown.z);
            assert.equal(y, topDown.y);
          }
        }
      }
    }
  }
  assert.equal(cameraTunnelExitZ(exit + 20, level, 68), 20);
  assert.equal(cameraTunnelExitZ(exit + 35, level, 68), 35);
  assert.equal(cameraTunnelExitZ(exit + 80, level, 68), 68);
  assert.equal(cameraTunnelExitZ(exit + 25, level, 18), 20);
  assert.equal(cameraTunnelExitZ(exit + 25, 1, 68), 68);
});

test('demo starts after thirty idle seconds without waiting for title music', () => {
  assert.equal(
    demoShouldStart(1000, 1000 + DEMO_IDLE_SECONDS * 1000 - 1, true, false),
    false,
  );
  assert.equal(
    demoShouldStart(1000, 1000 + DEMO_IDLE_SECONDS * 1000, true, false),
    true,
  );
  assert.equal(demoShouldStart(1000, 40000, true, false), true);
  assert.equal(demoShouldStart(1000, 40000, false, false), false);
  assert.equal(demoShouldStart(1000, 40000, true, true), false);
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

test('demo collects every space and blocks bonus pickup even when steering is late', () => {
  for (const level of [4, 8, 12, 16, 20]) {
    const game = new GameModel(() => 0.5);
    game.startLevel(level);
    game.demo = true;
    game.enemyTimer = Infinity;
    game.pickupNext = Infinity;
    game.turboNext = Infinity;
    const ramp = game.spaceRamp!;
    game.distance = ramp.pickup - 0.2 + CONFIG.playerZ;
    game.playerX = -ramp.lane;
    game.step(0.05, emptyControls());
    assert.equal(game.space.active, true, `level ${level}`);
    assert.equal(game.spaceLaunch, 'hit');
  }
  for (const level of [3, 7, 11, 15, 19]) {
    const game = new GameModel(() => 0.5);
    game.startLevel(level);
    game.demo = true;
    game.enemyTimer = Infinity;
    game.pickupNext = Infinity;
    game.turboNext = Infinity;
    const entry = breakerEntry(level)!;
    game.distance = entry + CONFIG.playerZ;
    game.step(0.05, emptyControls());
    const pickup = game.breakerPickup!;
    pickup.z = CONFIG.playerZ - 1;
    game.playerX = -pickup.x;
    game.step(0.05, emptyControls());
    assert.equal(game.breakerTravel, 'entry', `level ${level}`);
  }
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

test('demo targets shared tunnel and flyover enemies and avoids narrow wall damage', () => {
  for (const [level, zoneIndex] of [
    [8, 0],
    [8, 1],
  ]) {
    const game = new GameModel(() => 0.5);
    game.startLevel(level!);
    game.demo = true;
    game.enemyTimer = Infinity;
    game.pickupNext = Infinity;
    game.turboNext = Infinity;
    const zone = splitSchedule(level!)[zoneIndex!]!;
    game.distance = zone.at + zone.length / 2 + CONFIG.playerZ;
    const enemy = game.enemies[0]!;
    enemy.active = true;
    enemy.branch = 0;
    enemy.x = 0;
    enemy.target = 0;
    enemy.z = -10;
    enemy.speed = 0;
    enemy.timer = Infinity;
    enemy.fireTimer = 0;
    assert.equal(demoShouldShoot(game), true);
    game.step(0.05, emptyControls());
    assert.equal(enemy.branch, 0);
    assert.ok(game.enemyBullets.some((bullet) => bullet.active));
    assert.equal(game.damage, 0);
    game.playerX = 2.4;
    game.steering = 1;
    game.steeringVelocity = CONFIG.steerSpeed;
    game.wallCooldown = 0;
    game.step(0.05, { ...emptyControls(), right: true });
    assert.equal(game.damage, 0);
    assert.equal(game.events.includes('collision'), false);
  }
});

test('home music uses the supplied track and respects play, stop and volume', () => {
  assert.match(HOME_MUSIC_URL, /Music\/Intro\/Turbo%20Accelerator\.mp3$/);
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

test('home music retries muted autoplay and starts audibly from the beginning on a gesture', async () => {
  let allowAudio = false;
  const attempts: boolean[] = [];
  const audio = {
    paused: true,
    ended: false,
    muted: false,
    currentTime: 12,
    volume: 1,
    preload: '' as const,
    play: () => {
      attempts.push(audio.muted);
      if (!audio.muted && !allowAudio)
        return Promise.reject(new DOMException('Blocked', 'NotAllowedError'));
      audio.paused = false;
      return Promise.resolve();
    },
    pause: () => {
      audio.paused = true;
    },
  };
  const music = new HomeMusic(audio);
  music.play();
  await new Promise<void>((resolve) => setImmediate(resolve));
  assert.deepEqual(attempts, [false, true]);
  assert.equal(audio.muted, true);
  assert.equal(music.needsGesture, true);
  music.play();
  assert.equal(attempts.length, 2);
  audio.currentTime = 18;
  allowAudio = true;
  music.enable();
  await new Promise<void>((resolve) => setImmediate(resolve));
  assert.deepEqual(attempts, [false, true, false]);
  assert.equal(audio.muted, false);
  assert.equal(audio.currentTime, 0);
  assert.equal(music.needsGesture, false);
  music.enable();
  assert.equal(attempts.length, 3);
});

test('stopping home music invalidates a pending autoplay attempt', async () => {
  let reject: (error: unknown) => void = () => {};
  let attempts = 0;
  const audio = {
    paused: true,
    ended: false,
    muted: false,
    currentTime: 0,
    volume: 1,
    preload: '' as const,
    play: () => {
      attempts++;
      return new Promise<void>((_, fail) => {
        reject = fail;
      });

      test('title music cannot resume after a pending play resolves during a demo', async () => {
        let resolve: () => void = () => {};
        const audio = {
          paused: true,
          ended: false,
          muted: false,
          currentTime: 0,
          volume: 1,
          preload: '' as const,
          play: () =>
            new Promise<void>((done) => {
              resolve = () => {
                audio.paused = false;
                done();
              };
            }),
          pause: () => {
            audio.paused = true;
          },
        };
        const music = new HomeMusic(audio);
        music.play();
        music.stop();
        resolve();
        await new Promise<void>((done) => setImmediate(done));
        assert.equal(audio.paused, true);
        assert.equal(audio.currentTime, 0);
      });
    },
    pause: () => {
      audio.paused = true;
    },
  };
  const music = new HomeMusic(audio);
  music.play();
  music.stop();
  reject(new DOMException('Blocked', 'NotAllowedError'));
  await new Promise<void>((resolve) => setImmediate(resolve));
  assert.equal(attempts, 1);
  assert.equal(music.needsGesture, false);
});
