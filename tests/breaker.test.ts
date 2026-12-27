import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  CONFIG,
  SPLIT_TRANSITION,
  breakerEntry,
  breakerLevel,
  breakerPickupAt,
  breakerPickupLane,
  breakerTunnel,
  featureKind,
} from '../src/config/game.ts';
import {
  BREAKER,
  TunnelBreaker,
  breakerBallSpeed,
} from '../src/game/breaker.ts';
import { emptyControls, GameModel } from '../src/game/model.ts';
import { demoControls, demoShouldShoot } from '../src/game/demo.ts';
import { spaceRamp } from '../src/game/space.ts';
import { splitSchedule } from '../src/config/game.ts';
import { getHazard } from '../src/ui/hazard.ts';
import { iconUrl } from '../src/ui/icons.ts';
import { pickupArtwork, pickupGlowScale } from '../src/effects/visuals.ts';
import { Road } from '../src/environment/road.ts';
import { trackScene } from '../src/ui/tracks.ts';
import { createCar } from '../src/player/car.ts';
import { BreakerVisual } from '../src/effects/breaker.ts';
import { InstancedMesh, Mesh, PlaneGeometry } from 'three';

test('breaker tunnels occur on 3, 7, 11, 15 and 19 without overlapping space levels', () => {
  for (let level = 1; level <= 20; level++) {
    const expected = [3, 7, 11, 15, 19].includes(level);
    assert.equal(breakerLevel(level), expected);
    assert.equal(!!breakerTunnel(level), expected);
    if (expected) {
      assert.match(trackScene(level), /class="breaker-marker"/);
      assert.equal(featureKind(level, 1, 'real'), 'tunnel');
      assert.equal(spaceRamp(level, splitSchedule(level)), undefined);
      assert.equal(
        breakerEntry(level),
        breakerTunnel(level)!.at - SPLIT_TRANSITION,
      );
      assert.equal(breakerPickupAt(level), breakerEntry(level)! - 60);
      assert.ok(Math.abs(breakerPickupLane(level)) >= 2.2);
    } else assert.doesNotMatch(trackScene(level), /class="breaker-marker"/);
  }
  assert.ok(iconUrl('breaker', 'real'));
  assert.equal(pickupArtwork('breaker').halo, true);
  assert.ok(pickupGlowScale('breaker') > pickupGlowScale('bonus'));
});

test('breaker pickup is collected before the tunnel and activates on entry', () => {
  const game = new GameModel(() => 0.5);
  game.startLevel(3);
  game.enemyTimer = Infinity;
  game.pickupNext = Infinity;
  game.turboNext = Infinity;
  const entry = breakerEntry(3)!;
  game.distance = entry - 130 + CONFIG.playerZ;
  game.step(0.05, emptyControls());
  assert.ok(game.breakerPickup);
  assert.equal(game.breaker.active, false);
  assert.equal(getHazard(game)?.kind, 'breaker');
  game.distance = entry + CONFIG.playerZ;
  game.step(0.05, emptyControls());
  assert.ok(game.breakerEntry !== undefined);
  assert.equal(game.breakerPickup, undefined);
  assert.equal(game.breaker.active, false);
  const late = new GameModel(() => 0.5);
  late.startLevel(3);
  late.enemyTimer = Infinity;
  late.pickupNext = Infinity;
  late.turboNext = Infinity;
  late.distance = entry + CONFIG.playerZ;
  late.step(0.05, emptyControls());
  const latePickup = late.pickups[15]!;
  latePickup.active = true;
  latePickup.kind = 'breaker';
  latePickup.x = 0;
  latePickup.z = CONFIG.playerZ;
  late.step(0.05, emptyControls());
  assert.equal(late.breakerArmed, false);
  assert.equal(late.breaker.active, false);

  const collect = new GameModel(() => 0.5);
  collect.startLevel(7);
  collect.enemyTimer = Infinity;
  collect.pickupNext = Infinity;
  collect.turboNext = Infinity;
  const at = breakerPickupAt(7)!;
  collect.distance = breakerEntry(7)! - 130 + CONFIG.playerZ;
  collect.step(0.05, emptyControls());
  const pickup = collect.breakerPickup!;
  pickup.z = -30;
  collect.demo = true;
  const demo = demoControls(collect);
  assert.equal(demo.right, pickup.x > 0);
  assert.equal(demo.left, pickup.x < 0);
  collect.demo = false;
  pickup.z = CONFIG.playerZ - 1;
  collect.playerX = pickup.x;
  collect.distance = at - 1 + CONFIG.playerZ;
  collect.step(0.05, emptyControls());
  assert.equal(collect.breaker.active, false);
  assert.equal(collect.breakerArmed, true);
  assert.equal(collect.breakerAttempted, true);
  assert.equal(getHazard(collect)?.title, 'TUNNEL BREAKER READY');
  collect.distance = breakerEntry(7)! - 0.1 + CONFIG.playerZ;
  collect.step(0.05, emptyControls());
  assert.equal(collect.breaker.active, true);
  assert.equal(collect.breaker.level, 7);
  assert.ok(collect.events.includes('breaker-start'));
  assert.equal(demoControls(collect).shoot, true);
  assert.equal(demoShouldShoot(collect), true);
  collect.breaker.phase = 'playing';
  assert.equal(demoShouldShoot(collect), false);
});

test('breaker wall hit and three missed balls end the bonus', () => {
  const breaker = new TunnelBreaker();
  breaker.start();
  breaker.paddleX = BREAKER.wall - BREAKER.paddleHalf - 0.1;
  breaker.step(0.05, false, true, false);
  assert.equal(breaker.phase, 'lost');
  assert.equal(breaker.reason, 'wall');
  breaker.reset();
  breaker.start();
  for (let miss = 0; miss < 3; miss++) {
    breaker.step(0.05, false, false, true);
    breaker.ball.z = BREAKER.paddleZ + 3.1;
    breaker.ball.vz = 16;
    breaker.step(0.05, false, false, false);
  }
  assert.equal(breaker.misses, 3);
  assert.equal(breaker.reason, 'misses');
  assert.equal(breaker.phase, 'lost');
});

test('breaker ball ramps faster on later levels and the car has a wide front bumper', () => {
  assert.equal(BREAKER.duration, 15);
  assert.equal(breakerBallSpeed(3, 0), 12);
  assert.ok(breakerBallSpeed(19, 0) > breakerBallSpeed(3, 0));
  assert.ok(
    breakerBallSpeed(19, 6) - breakerBallSpeed(19, 0) >
      breakerBallSpeed(3, 6) - breakerBallSpeed(3, 0),
  );
  assert.ok(breakerBallSpeed(19, 12) <= 22);
  const car = createCar();
  assert.equal(car.breakerBumper.visible, false);
  assert.equal((car.breakerBumper.children[0] as Mesh).scale.x, 4);
  const visual = new BreakerVisual();
  const road = visual.group.getObjectByName(
    'breaker-road',
  ) as Mesh<PlaneGeometry>;
  assert.equal(road.geometry.parameters.width, 16);
  assert.equal(road.geometry.parameters.height, BREAKER.roadLength);
  const lanes = visual.group.getObjectByName('breaker-lanes') as InstancedMesh;
  assert.equal(lanes.count, 84);
  const breaker = new TunnelBreaker();
  breaker.start();
  breaker.roadScroll = 7;
  visual.update(breaker, 0, 0);
  assert.equal(lanes.position.z, 1);
});

test('breaker road scroll follows ball speed and resets with the bonus', () => {
  const breaker = new TunnelBreaker();
  breaker.start(3);
  breaker.step(0.05, false, false, false);
  assert.equal(breaker.roadSpeed, breaker.speed * 1.5);
  assert.ok(breaker.roadScroll > 0);
  const early = breaker.roadScroll;
  breaker.start(19);
  breaker.step(0.05, false, false, false);
  assert.ok(breaker.roadScroll > early);
  breaker.reset();
  assert.equal(breaker.roadScroll, 0);
});

test('breaker rows award 100 each and a perfect clear awards 1000 extra', () => {
  const breaker = new TunnelBreaker();
  breaker.start();
  for (const brick of breaker.bricks) {
    if (breaker.phase === 'ready') breaker.step(0.05, false, false, true);
    breaker.ball.x = brick.x;
    breaker.ball.z = brick.z + 1;
    breaker.ball.vx = 0;
    breaker.ball.vz = -16;
    breaker.step(0.05, false, false, false);
  }
  assert.equal(breaker.phase, 'won');
  assert.equal(breaker.clearedRows, 3);
  assert.equal(breaker.perfect, true);
  assert.equal(breaker.score, 9 * 10 + 3 * 100 + 1000);
  breaker.step(0.05, false, false, false, 0.7);
  assert.equal(breaker.active, false);
  breaker.start();
  breaker.misses = 1;
  breaker.bricks.forEach((brick) => (brick.active = false));
  breaker.end('time');
  assert.equal(breaker.perfect, false);
  assert.equal(breaker.score, 0);
});

test('wide tunnel walls frame the breaker while narrow tunnel walls stay clear', () => {
  const road = new Road();
  const zone = breakerTunnel(3)!;
  road.update(zone.at + CONFIG.playerZ, [], 1, [], 0, [], 3);
  const wall = road.group
    .getObjectByName('tunnel-2')
    ?.getObjectByName('tunnel-wall-left');
  assert.ok(wall);
  road.setBreaker(true, true);
  assert.equal(wall.visible, true);
  road.setBreaker(true, false);
  assert.equal(wall.visible, false);
  road.setBreaker(false);
  assert.equal(wall.visible, true);
});

test('breaker ends at the tunnel exit and grants repair or fire on a clear', () => {
  const game = new GameModel(() => 0.5);
  game.startLevel(11);
  game.enemyTimer = Infinity;
  game.pickupNext = Infinity;
  game.turboNext = Infinity;
  const zone = breakerTunnel(11)!;
  game.breaker.start();
  game.distance =
    zone.at + zone.length + SPLIT_TRANSITION - 0.1 + CONFIG.playerZ;
  game.step(0.05, emptyControls());
  assert.equal(game.breaker.reason, 'exit');
  assert.equal(game.breaker.phase, 'lost');
  assert.equal(game.breaker.score, BREAKER.exitScore);

  const reward = new GameModel(() => 0.5);
  reward.startLevel(15);
  reward.damage = 30;
  reward.breaker.start();
  reward.breaker.phase = 'won';
  reward.breaker.resultTime = BREAKER.resultDuration - 0.01;
  reward.step(0.05, emptyControls());
  assert.equal(reward.damage, 0);
  assert.equal(reward.breakerReward, 'repair');
  assert.ok(reward.events.includes('breaker-reward'));

  const fire = new GameModel(() => 0.5);
  fire.startLevel(19);
  fire.breaker.start();
  fire.breaker.phase = 'won';
  fire.breaker.resultTime = BREAKER.resultDuration - 0.01;
  fire.step(0.05, emptyControls());
  assert.equal(fire.breakerReward, 'fire');
  assert.equal(fire.fireMultiplier, 2);
});

test('three misses return to the tunnel with a spin and failed bonus event', () => {
  const game = new GameModel(() => 0.5);
  game.startLevel(11);
  game.breaker.start(11);
  game.breaker.phase = 'lost';
  game.breaker.reason = 'misses';
  game.breaker.resultTime = BREAKER.resultDuration - 0.01;
  game.step(0.05, emptyControls());
  assert.equal(game.breaker.active, false);
  assert.ok(game.events.includes('breaker-end'));
  assert.ok(game.breakerReturn > 0);
  game.step(0.05, emptyControls());
  assert.ok(game.spinAngle > 0);
});
