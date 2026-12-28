import assert from 'node:assert/strict';
import { test } from 'node:test';
import { Vector3 } from 'three';
import { CONFIG, RACE_DISTANCE, splitSchedule } from '../src/config/game.ts';
import { emptyControls, GameModel } from '../src/game/model.ts';
import { alignCarHeadlights, createCar } from '../src/player/car.ts';
import {
  SPACE,
  SPACE_SEQUENCES,
  SpaceBattle,
  spaceFlightHeight,
  spacePosition,
  spaceRamp,
  spaceRampHeight,
  spaceStarMotion,
  spaceCollision,
  spaceBannerVisible,
  spaceDifficulty,
  spaceShotHitsPlayer,
  spaceLaunchMotion,
  spaceCameraBlend,
  spaceCombatFov,
  spaceCombatIntensity,
  spaceFlightIntensity,
  spaceReturnMotion,
  spaceEnemyHeading,
  spaceRoadVisible,
  spaceSequenceDifficulty,
  spaceFormationX,
} from '../src/game/space.ts';
import { getHazard } from '../src/ui/hazard.ts';
import { trackPosition } from '../src/config/tracks.ts';
import { trackScene } from '../src/ui/tracks.ts';
import { spaceBonusBanner, spaceShipIcon } from '../src/ui/space-icon.ts';

test('player headlights stay straight ahead throughout space launch and battle', () => {
  const car = createCar();
  car.headlights.rotation.y = 0.6;
  for (const [pitch, yaw, roll] of [
    [-Math.PI / 2, 0.4, 0.1],
    [-0.8, 0.2, 0.05],
    [0, 0, 0],
    [0, 0, 0.15],
  ]) {
    car.group.rotation.set(pitch!, yaw!, roll!);
    alignCarHeadlights(car);
    car.group.updateMatrixWorld(true);
    const direction = car.headlights.getWorldDirection(new Vector3()).negate();
    assert.ok(Math.abs(direction.x) < 0.001);
    assert.ok(Math.abs(direction.y) < 0.001);
    assert.ok(Math.abs(direction.z + 1) < 0.001);
  }
});

test('only every fourth level has a ramp on its sci-fi flyover', () => {
  for (let level = 1; level <= 20; level++) {
    const ramp = spaceRamp(level, splitSchedule(level));
    assert.equal(!!ramp, level % 4 === 0);
    if (ramp) {
      const zone = splitSchedule(level)[1]!;
      assert.ok(ramp.at > zone.at);
      assert.ok(ramp.end < zone.at + zone.length);
      assert.equal(spaceRampHeight(ramp.at, ramp.at), 0);
      assert.ok(spaceRampHeight(ramp.at + 15, ramp.at) < 0);
      assert.ok(spaceRampHeight(ramp.pickup, ramp.at) > 0);
      assert.equal(spaceRampHeight(ramp.end, ramp.at), SPACE.rampRise);
      assert.ok(
        spaceRampHeight(ramp.end, ramp.at) >
          spaceRampHeight(ramp.end - 3, ramp.at),
      );
      assert.ok(
        spaceRampHeight(ramp.end, ramp.at) -
          spaceRampHeight(ramp.end - 1, ramp.at) >
          1.5,
      );
      assert.equal(ramp.banner, ramp.at + SPACE.rampLength * 0.7);
      assert.ok(spaceFlightHeight(ramp.end + 12, ramp.end) > 0);
      assert.equal(spaceFlightHeight(ramp.end + SPACE.rampAfter, ramp.end), 0);
    }
  }
});

test('level and next-level previews place a small space icon above the exact launch point', () => {
  for (let level = 1; level <= 20; level++) {
    const scene = trackScene(level);
    const ramp = spaceRamp(level, splitSchedule(level));
    if (!ramp) {
      assert.doesNotMatch(scene, /class="space-marker"/);
      continue;
    }
    const [x, y] = trackPosition(ramp.pickup, level, RACE_DISTANCE);
    assert.equal((scene.match(/class="space-marker"/g) ?? []).length, 1);
    assert.ok(scene.includes(`data-world="${Math.round(ramp.pickup)}"`));
    assert.ok(
      scene.includes(
        `transform="translate(${x.toFixed(2)} ${(y - 7).toFixed(2)})"`,
      ),
    );
    assert.ok(scene.includes(`cx="${x.toFixed(2)}" cy="${y.toFixed(2)}"`));
    assert.match(scene, /<title>Space battle launch<\/title>/);
  }
});

test('hitting the ramp turbo launches and freezes race progress; missing it returns normally', () => {
  const hit = new GameModel(() => 0.5);
  hit.startLevel(4);
  const ramp = hit.spaceRamp!;
  hit.distance = ramp.pickup - 0.2 + CONFIG.playerZ;
  hit.playerX = ramp.lane;
  hit.elapsed = 80;
  hit.realElapsed = 80;
  hit.step(0.02, emptyControls());
  assert.equal(hit.space.active, true);
  assert.equal(hit.environment, 'sci-fi');
  assert.equal(hit.space.phase, 'launch');
  assert.ok(hit.events.includes('space-start'));
  assert.equal(hit.spaceLaunch, 'hit');
  assert.equal(getHazard(hit)?.title, 'SPACE LAUNCH');
  const distance = hit.distance;
  const elapsed = hit.elapsed;
  const realElapsed = hit.realElapsed;
  hit.step(0.05, emptyControls(), 0.05);
  assert.equal(hit.distance, distance);
  assert.equal(hit.elapsed, elapsed);
  assert.equal(hit.realElapsed, realElapsed);
  hit.space.phase = 'return';
  hit.space.phaseTime = 1.49;
  hit.step(0.05, emptyControls());
  assert.equal(hit.space.active, false);
  assert.ok(hit.distance > ramp.end + CONFIG.playerZ);
  assert.ok(hit.events.includes('space-return'));
  assert.equal(hit.spaceReturn, 1);

  const miss = new GameModel(() => 0.5);
  miss.startLevel(4);
  miss.distance = ramp.pickup - 0.2 + CONFIG.playerZ;
  miss.playerX = 0;
  miss.step(0.02, emptyControls());
  assert.equal(miss.space.active, false);
  assert.equal(miss.spaceLaunch, 'missed');
  assert.ok(miss.events.includes('space-miss'));
  assert.equal(getHazard(miss), undefined);
  miss.distance = ramp.end - 0.2 + CONFIG.playerZ;
  miss.step(0.02, emptyControls());
  assert.equal(miss.space.active, false);
  assert.ok(miss.spaceHeight > 0);
  assert.equal(miss.events.filter((event) => event === 'space-miss').length, 1);
});

test('the bonus turbo is off center and the car visibly flies away before hyperspace', () => {
  for (const side of [-1, 1] as const) {
    const ramp = spaceRamp(4, splitSchedule(4), side)!;
    assert.equal(ramp.lane, side * SPACE.rampLane);
    assert.ok(Math.abs(ramp.lane) > SPACE.rampCollectionRadius);
  }
  const left = new GameModel(() => 0.2);
  const right = new GameModel(() => 0.8);
  left.startLevel(4);
  right.startLevel(4);
  assert.equal(left.spaceRamp?.lane, -SPACE.rampLane);
  assert.equal(right.spaceRamp?.lane, SPACE.rampLane);
  const start = spaceLaunchMotion(0, -SPACE.rampLane);
  const departure = spaceLaunchMotion(
    SPACE.launchDuration * 0.3,
    -SPACE.rampLane,
  );
  const middle = spaceLaunchMotion(SPACE.launchDuration / 2, -SPACE.rampLane);
  const end = spaceLaunchMotion(SPACE.launchDuration, -SPACE.rampLane);
  assert.equal(start.height, 0);
  assert.ok(departure.forward > 0 && departure.forward < end.forward);
  assert.ok(departure.x < 0);
  assert.ok(middle.height > 0 && middle.height < end.height);
  assert.equal(middle.forward, end.forward);
  assert.equal(middle.x, 0);
  assert.equal(end.x, 0);
  assert.ok(end.forward >= 6 && end.forward <= 10);
  assert.ok(end.height >= 30);
  assert.ok(end.trackDrop >= 30);
  assert.ok(
    spaceLaunchMotion(SPACE.launchDuration * 0.5, -SPACE.rampLane).trackDrop >
      40,
  );
  assert.equal(spaceRoadVisible(false, 'launch', 0), true);
  assert.equal(
    spaceRoadVisible(true, 'launch', SPACE.launchDuration * 0.6),
    true,
  );
  assert.equal(
    spaceRoadVisible(true, 'launch', SPACE.launchDuration * 0.75),
    false,
  );
  assert.equal(spaceRoadVisible(true, 'flight', 0), false);
  assert.equal(spaceCameraBlend(0), 0);
  assert.equal(spaceCameraBlend(SPACE.cameraTransitionDuration), 1);
  assert.ok(spaceCameraBlend(SPACE.cameraTransitionDuration / 2) > 0);
});

test('the overhead bonus banner and crossed spaceship artwork are distinct', () => {
  assert.match(decodeURIComponent(spaceBonusBanner()), /BONUS!/);
  assert.doesNotMatch(decodeURIComponent(spaceShipIcon()), /#ff526d/);
  assert.match(decodeURIComponent(spaceShipIcon(true)), /#ff526d/);
  assert.match(
    decodeURIComponent(spaceShipIcon(true)),
    /M-3\.6 3\.6 3\.6-3\.6/,
  );
  assert.match(decodeURIComponent(spaceShipIcon(false, true)), /#ffbd55/);
  assert.doesNotMatch(
    decodeURIComponent(spaceShipIcon(false, true)),
    /#ff526d/,
  );
});

test('the bonus banner scrolls on the road but never appears in hyperspace', () => {
  const end = 1000;
  assert.equal(spaceBannerVisible(false, true, end - 180, end), true);
  assert.equal(spaceBannerVisible(false, true, end + 20, end), true);
  assert.equal(spaceBannerVisible(false, true, end + 25, end), true);
  assert.equal(spaceBannerVisible(false, true, end + 26, end), false);
  assert.equal(spaceBannerVisible(true, true, end - 3, end), false);
  assert.equal(spaceBannerVisible(true, true, end, end), false);
  assert.equal(spaceBannerVisible(false, false, end, end), false);
});

test('enemy collisions end the battle, preserve points and return to the road', () => {
  assert.equal(spaceCollision(0, { x: 0, z: 13 }, { x: 0, z: 10 }), true);
  assert.equal(spaceCollision(5, { x: 0, z: 13 }, { x: 0, z: 10 }), false);
  const game = new GameModel(() => 0.5);
  game.startLevel(4);
  game.distance = game.spaceRamp!.pickup + CONFIG.playerZ;
  game.space.start(8);
  game.space.phase = 'battle';
  game.space.spawned = 1;
  game.space.score = 30;
  game.space.playerX = 0;
  const enemy = game.space.enemies[0]!;
  enemy.active = true;
  enemy.index = 4;
  enemy.age = (SPACE.playerZ + 55) / 9 - 0.01;
  const position = spacePosition(0, enemy.index, enemy.age, 0);
  enemy.x = position.x;
  enemy.z = position.z;
  game.space.playerX = enemy.x;
  game.step(0.02, emptyControls());
  assert.equal(game.space.collision, true);
  assert.equal(game.space.phase, 'return');
  assert.ok(game.events.includes('space-collision'));
  assert.equal(game.score, 30);
  assert.equal(getHazard(game)?.title, 'SPACE HIT');
  for (let frame = 0; frame < 40 && game.space.active; frame++)
    game.step(0.05, emptyControls());
  assert.equal(game.space.active, false);
  assert.equal(game.space.score, 30);
  assert.ok(game.score >= 30);
  assert.equal(game.afterburner, false);
  assert.ok(game.events.includes('space-return'));
});

test('ascent pickups reach maximum fire, and later enemy sequences require it', () => {
  const battle = new SpaceBattle();
  battle.start(1);
  for (let frame = 0; frame < 105; frame++) {
    battle.playerX = 10;
    battle.step(0.05, false, false, false);
  }
  assert.equal(battle.phase, 'battle');
  assert.equal(battle.fire, 1);
  battle.start(1);
  for (let frame = 0; frame < 105; frame++) {
    const pickup = battle.pickups.find((item) => item.active && item.z > 3);
    if (pickup) battle.playerX = pickup.x;
    battle.step(0.05, false, false, false);
  }
  assert.equal(battle.fire, 8);
  assert.equal(battle.pickups.length, 2);
  assert.equal(battle.pickups.filter((pickup) => pickup.big).length, 1);
  battle.sequence = 5;
  battle.spawned = 1;
  battle.fire = 4;
  const enemy = battle.enemies[0]!;
  enemy.active = true;
  enemy.index = 0;
  enemy.age = 1;
  const position = spacePosition(5, 0, 1, 0);
  enemy.x = position.x;
  enemy.z = position.z;
  const shot = battle.bullets[0]!;
  shot.active = true;
  shot.x = enemy.x;
  shot.z = enemy.z + 1;
  battle.step(0.01, false, false, false);
  assert.equal(enemy.active, true);
  assert.equal(battle.kills, 0);
});

test('all eight formations contain ten killable cars and award clear and perfect bonuses', () => {
  const battle = new SpaceBattle(() => 0.5);
  battle.start(8);
  battle.phase = 'battle';
  battle.phaseTime = 0;
  for (let frame = 0; frame < 1800 && battle.active; frame++) {
    for (const enemy of battle.enemies) {
      if (!enemy.active) continue;
      const shot = battle.bullets.find((item) => !item.active)!;
      shot.active = true;
      shot.x = enemy.x;
      shot.z = enemy.z + 1;
      shot.vx = 0;
    }
    battle.step(0.05, false, false, false);
  }
  assert.equal(battle.active, false);
  assert.equal(battle.sequence, SPACE_SEQUENCES.length - 1);
  assert.equal(battle.cleared, 8);
  assert.equal(battle.kills, 80);
  assert.equal(
    battle.score,
    80 * SPACE.enemyScore + 8 * SPACE.sequenceBonus + SPACE.perfectBonus,
  );
  assert.equal(battle.bonus, SPACE.perfectBonus);
});

test('the formations enter and turn in their distinct directions', () => {
  assert.equal(spaceEnemyHeading(0, 1), Math.PI);
  assert.equal(spaceEnemyHeading(0, -1), 0);
  assert.equal(spaceEnemyHeading(1, 0), -Math.PI / 2);
  assert.equal(spacePosition(0, 4, 3, 0).x, -1.9);
  assert.notEqual(spacePosition(1, 4, 2, 0).x, spacePosition(1, 4, 3, 0).x);
  assert.ok(spacePosition(2, 1, 0.5, 0).x < 0);
  assert.ok(spacePosition(3, 1, 0.5, 0).x > 0);
  assert.ok(spacePosition(4, 0, 4.3, 0).x < 0);
  assert.ok(spacePosition(4, 1, 4, 0).x > 0);
  assert.ok(spacePosition(5, 0, 3, 0).x > spacePosition(5, 0, 2, 0).x);
  assert.ok(spacePosition(6, 0, 0, 0).z > 0);
  assert.ok(spacePosition(6, 0, 2, 0).z < 0);
  assert.ok(spacePosition(7, 0, 1, 0).z > spacePosition(0, 0, 1, 0).z);
});

test('all space formations stay reachable with single fire at the screen edges', () => {
  assert.equal(SPACE.limit, 20);
  for (let sequence = 0; sequence < 8; sequence++)
    for (let index = 0; index < 10; index++)
      for (const age of [0, 1, 2, 3, 4, 5, 7])
        for (const variation of [-1, 0, 1]) {
          const point = spacePosition(
            sequence,
            index,
            age,
            18 * variation,
            variation,
          );
          assert.ok(Math.abs(point.x) <= SPACE.limit - 1.35);
        }
  assert.equal(spaceFormationX(21), 18);
  assert.equal(spaceFormationX(-30), -18);
  assert.equal(spaceFormationX(8), 8);
});

test('space sequences move faster, keep enemy spacing and use long hyperspace streaks', () => {
  const battle = new SpaceBattle();
  battle.start(8);
  battle.phase = 'battle';
  for (let frame = 0; frame < 15; frame++)
    battle.step(0.05, false, false, false);
  assert.equal(battle.spawned, 2);
  assert.ok(battle.enemies[0]!.age > 0.5);
  assert.ok(spacePosition(0, 1, 0, 0).x - spacePosition(0, 0, 0, 0).x >= 3);
  assert.ok(spacePosition(2, 1, 0, 0).z - spacePosition(2, 0, 0, 0).z <= -10);
  assert.ok(spaceStarMotion(true, 0).speed >= 100);
  assert.ok(spaceStarMotion(true, 0).length >= 8);
  assert.ok(spaceStarMotion(false, 0).speed < 20);
  assert.ok(SPACE.pickupScale < 4);
  assert.ok(SPACE.bigPickupScale > 6);
  assert.ok(SPACE.rampPickupScale > 5);
});

test('selected formations loop without losing their original path', () => {
  const start = spacePosition(1, 0, 1.2, 0);
  const middle = spacePosition(1, 0, 1.85, 0);
  const end = spacePosition(1, 0, 2.5, 0);
  const side = spacePosition(1, 0, 1.525, 0);
  assert.ok(Math.abs(middle.z - (start.z + end.z) / 2) > 2);
  assert.ok(Math.abs(side.x - (start.x + end.x) / 2) > 1);
  assert.ok(spacePosition(4, 0, 3.65, 0).z > spacePosition(4, 0, 3, 0).z);
  assert.ok(spacePosition(5, 1, 3.05, 0).z > spacePosition(5, 1, 2.4, 0).z);
});

test('space difficulty increases after level four and varies enemy paths', () => {
  const first = spaceDifficulty(4);
  const later = spaceDifficulty(8);
  const final = spaceDifficulty(20);
  assert.equal(first.fireInterval, Infinity);
  assert.ok(later.fireInterval < Infinity);
  assert.ok(final.fireInterval < later.fireInterval);
  assert.ok(final.projectileSpeed > later.projectileSpeed);
  assert.ok(final.spread < later.spread);
  assert.ok(final.accuracy > first.accuracy);
  assert.ok(final.pace > first.pace);
  assert.equal(first.pace, 3.36);
  assert.ok(later.fireInterval < 0.7);
  assert.ok(later.fireGap < 0.2);
  assert.ok(first.spawnInterval > 0.4);
  const opening = spaceSequenceDifficulty(4, 0);
  const finale = spaceSequenceDifficulty(4, 7);
  assert.ok(finale.pace > opening.pace * 1.6);
  assert.ok(finale.spawnInterval > opening.spawnInterval + 0.3);
  assert.ok(finale.accuracy > opening.accuracy);
  assert.ok(
    spaceStarMotion(true, 0, 0.5).speed < spaceStarMotion(true, 0, 1).speed,
  );
  assert.ok(spaceFlightIntensity(3.5) < spaceFlightIntensity(2));
  assert.ok(spaceCombatIntensity(0) > spaceCombatIntensity(1.2));
  assert.ok(spaceCombatFov('battle', 0) > spaceCombatFov('battle', 1.2));
  assert.equal(spaceReturnMotion(0.5, false).spin, 0);
  assert.ok(spaceReturnMotion(0.5, true).spin > 0);
  assert.ok(
    spaceReturnMotion(0, false).height > spaceReturnMotion(1, false).height,
  );
  assert.notDeepEqual(
    spacePosition(0, 3, 2, 0, -0.8),
    spacePosition(0, 3, 2, 0, 0.8),
  );
  assert.ok(
    spacePosition(5, 0, 4, 12, 0, final.accuracy).x >
      spacePosition(5, 0, 4, 12, 0, first.accuracy).x,
  );
});

test('the large ascent pickup grants two tiers and finishing the bonus resets damage', () => {
  const game = new GameModel(() => 0.5);
  game.startLevel(4);
  game.space.start(1);
  game.space.phase = 'flight';
  const pickup = game.space.pickups[1]!;
  pickup.z = SPACE.playerZ - 0.1;
  pickup.x = 0;
  game.space.playerX = 0;
  game.step(0.02, emptyControls());
  assert.equal(game.space.fire, 4);
  assert.equal(game.fireMultiplier, 4);
  assert.equal(game.fireCollected, 2);
  game.damage = 75;
  game.space.phase = 'battle';
  game.space.sequence = 7;
  game.space.spawned = 10;
  for (const enemy of game.space.enemies) enemy.active = false;
  game.step(0.05, emptyControls());
  assert.equal(game.space.completed, true);
  assert.equal(game.damage, 0);
  game.space.phaseTime = 1.49;
  game.step(0.05, emptyControls());
  assert.equal(game.damage, 0);
  assert.ok(game.events.includes('space-repair'));
  const failed = new GameModel(() => 0.5);
  failed.startLevel(4);
  failed.damage = 75;
  failed.space.start(8);
  failed.space.phase = 'return';
  failed.space.collision = true;
  failed.space.phaseTime = SPACE.collisionReturn - 0.01;
  failed.step(0.05, emptyControls());
  assert.equal(failed.damage, 75);
  assert.equal(failed.events.includes('space-repair'), false);
});

test('only later space levels fire and enemy shots take three hits to end the mode', () => {
  const first = new SpaceBattle(() => 0.5);
  first.start(8, 4);
  first.phase = 'battle';
  for (let frame = 0; frame < 80; frame++)
    first.step(0.05, false, false, false);
  assert.equal(first.canShoot, false);
  assert.equal(
    first.enemyShots.some((shot) => shot.active),
    false,
  );

  const battle = new SpaceBattle(() => 0.5);
  battle.start(8, 20);
  battle.phase = 'battle';
  battle.spawned = 1;
  const enemy = battle.enemies[0]!;
  enemy.active = true;
  enemy.index = 4;
  enemy.age = 1;
  const position = spacePosition(0, 4, 1, 0, enemy.jitter);
  enemy.x = position.x;
  enemy.z = position.z;
  enemy.fireTimer = 0;
  const event = battle.step(0.01, false, false, false);
  assert.equal(event.enemyShot, true);
  assert.equal(battle.enemyShots.filter((shot) => shot.active).length, 1);
  assert.equal(battle.hits, 0);
  enemy.fireTimer = Infinity;
  assert.equal(spaceShotHitsPlayer(0, { x: 0, z: 13 }, { x: 0, z: 10 }), true);
  assert.equal(spaceShotHitsPlayer(5, { x: 0, z: 13 }, { x: 0, z: 10 }), false);
  for (let hit = 1; hit <= SPACE.maxHits; hit++) {
    const shot = battle.enemyShots[0]!;
    shot.active = true;
    shot.x = battle.playerX;
    shot.z = SPACE.playerZ - 0.1;
    shot.vx = 0;
    shot.vz = 10;
    battle.step(0.02, false, false, false);
    assert.equal(battle.hits, hit);
    if (hit < SPACE.maxHits) {
      assert.equal(battle.phase, 'battle');
      battle.step(0.05, false, false, false);
      assert.equal(battle.hits, hit);
      for (let frame = 0; frame < 15; frame++)
        battle.step(0.05, false, false, false);
    }
  }
  assert.equal(battle.phase, 'return');
  assert.equal(battle.collision, true);
  assert.equal(
    battle.enemyShots.some((shot) => shot.active),
    false,
  );
});
