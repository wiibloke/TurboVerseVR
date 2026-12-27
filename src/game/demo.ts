import { CONFIG, LEVELS } from '../config/game.ts';
import { emptyControls, type Controls, type GameModel } from './model.ts';
import { SPACE } from './space.ts';
import { BREAKER } from './breaker.ts';
import { cameraViews, type CameraView } from '../core/camera.ts';

export const DEMO_IDLE_SECONDS = 30;

export function demoShouldStart(
  lastInput: number,
  now: number,
  ready: boolean,
  panelOpen = false,
  musicFinished = false,
): boolean {
  return (
    ready &&
    !panelOpen &&
    musicFinished &&
    now - lastInput >= DEMO_IDLE_SECONDS * 1000
  );
}

export function randomDemoLevel(random: () => number, previous = 0): number {
  const levels = LEVELS.filter((level) => level.id !== previous);
  return (
    levels[
      Math.min(
        levels.length - 1,
        Math.max(0, Math.floor(random() * levels.length)),
      )
    ]?.id ?? 1
  );
}

export function randomDemoCamera(
  random: () => number,
  previous: CameraView,
  low = false,
): CameraView {
  const available = cameraViews(low);
  const options = available.filter((view) => view !== previous);
  const choices = options.length ? options : available;
  return (
    choices[
      Math.min(
        choices.length - 1,
        Math.max(0, Math.floor(random() * choices.length)),
      )
    ] ?? available[0]!
  );
}

export function gamepadInput(
  pads: readonly ({
    buttons: readonly { pressed: boolean; value?: number }[];
    axes: readonly number[];
  } | null)[],
): boolean {
  return pads.some(
    (pad) =>
      !!pad &&
      (pad.buttons.some(
        (button) => button.pressed || (button.value ?? 0) > 0.3,
      ) ||
        pad.axes.some((axis) => Math.abs(axis) > 0.35)),
  );
}

export function demoControls(model: GameModel): Controls {
  const controls = {
    ...emptyControls(),
    accelerate: true,
    shoot: demoShouldShoot(model),
  };
  let target = 0;
  if (model.breaker.active) {
    const breaker = model.breaker;
    controls.shoot = breaker.phase === 'ready';
    if (breaker.phase === 'ready' || breaker.phase === 'playing') {
      target = breaker.ball.active ? breaker.ball.x : 0;
      if (breaker.ball.active && breaker.ball.vz > 0) {
        const remaining = Math.max(
          0,
          Math.min(3, (BREAKER.paddleZ - breaker.ball.z) / breaker.ball.vz),
        );
        target = breaker.ball.x + breaker.ball.vx * remaining;
        const side = BREAKER.wall - BREAKER.ballRadius;
        while (Math.abs(target) > side)
          target = target > side ? 2 * side - target : -2 * side - target;
      }
    }
    target = Math.max(-5.5, Math.min(5.5, target));
    const delta = target - breaker.paddleX;
    controls.left = delta < -0.3;
    controls.right = delta > 0.3;
    return controls;
  }
  if (model.space.active) {
    const battle = model.space;
    if (battle.phase === 'launch' || battle.phase === 'return') return controls;
    if (battle.phase === 'flight') {
      const pickup = battle.pickups
        .filter((item) => item.active && item.z < SPACE.playerZ + 4)
        .sort((a, b) => b.z - a.z)[0];
      if (pickup) target = pickup.x;
    } else {
      const contact = battle.enemies.find(
        (enemy) =>
          enemy.active &&
          enemy.z > SPACE.playerZ - 8 &&
          enemy.z < SPACE.playerZ + 5 &&
          Math.abs(enemy.x - battle.playerX) < 2.5,
      );
      const danger = battle.enemyShots
        .filter(
          (shot) =>
            shot.active &&
            shot.z < SPACE.playerZ + 2 &&
            shot.z > SPACE.playerZ - 15 &&
            Math.abs(shot.x - battle.playerX) < 3,
        )
        .sort((a, b) => b.z - a.z)[0];
      if (danger) {
        target =
          danger.x >= battle.playerX ? battle.playerX - 5 : battle.playerX + 5;
        if (Math.abs(target) > SPACE.limit)
          target = -Math.sign(target) * (SPACE.limit - 1);
      } else if (contact) {
        target =
          contact.x >= battle.playerX ? battle.playerX - 4 : battle.playerX + 4;
        if (Math.abs(target) > SPACE.limit)
          target = -Math.sign(target) * (SPACE.limit - 1);
      } else {
        const enemy = battle.enemies
          .filter((item) => item.active && item.z < SPACE.playerZ + 8)
          .sort(
            (a, b) =>
              Math.abs(a.z - SPACE.playerZ) - Math.abs(b.z - SPACE.playerZ) ||
              Math.abs(a.x - battle.playerX) - Math.abs(b.x - battle.playerX),
          )[0];
        if (enemy) target = enemy.x;
      }
    }
    const delta = target - battle.playerX;
    controls.left = delta < -0.5;
    controls.right = delta > 0.5;
    return controls;
  }

  const world = model.distance - CONFIG.playerZ;
  const ramp = model.spaceRamp;
  if (ramp && world >= ramp.at - 150 && world < ramp.pickup) target = ramp.lane;
  else {
    const breaker = model.breakerPickup;
    const pickup = model.pickups
      .filter(
        (item) =>
          item.active &&
          item.kind !== 'ammo' &&
          item.z > -45 &&
          item.z < CONFIG.playerZ + 2,
      )
      .sort((a, b) => b.z - a.z)[0];
    if (breaker && breaker.z > -65 && breaker.z < CONFIG.playerZ + 2)
      target = breaker.x;
    else if (pickup) target = pickup.x;
    else {
      const enemy = model.enemies.find(
        (item) =>
          item.active &&
          model.enemyOnPlayerRoad(item) &&
          item.z > CONFIG.playerZ - 18 &&
          item.z < CONFIG.playerZ - 2 &&
          Math.abs(item.x - model.playerX) < 1.8,
      );
      const mine = model.enemyBullets.find(
        (item) =>
          item.active &&
          item.kind === 'mine' &&
          item.z > CONFIG.playerZ - 18 &&
          item.z < CONFIG.playerZ - 2 &&
          Math.abs(item.x - model.playerX) < 1.8,
      );
      if (enemy || mine)
        target = (enemy?.x ?? mine?.x ?? 0) >= model.playerX ? -2.2 : 2.2;
    }
  }
  const delta = target - model.playerX;
  controls.left = delta < -0.35;
  controls.right = delta > 0.35;
  return controls;
}

export function demoShouldShoot(model: GameModel): boolean {
  if (model.breaker.active) return model.breaker.phase === 'ready';
  if (model.space.active) {
    const battle = model.space;
    if (battle.phase !== 'battle') return false;
    if (battle.sequence >= 5 && battle.fire < 8) return false;
    const spread =
      battle.fire >= 8
        ? 5
        : battle.fire >= 4
          ? 3
          : battle.fire >= 2
            ? 1.8
            : 1.3;
    return battle.enemies.some(
      (enemy) =>
        enemy.active &&
        enemy.z < SPACE.playerZ - 2 &&
        enemy.z > -72 &&
        Math.abs(enemy.x - battle.playerX) < spread,
    );
  }
  const spread =
    model.fireMultiplier >= 8
      ? 4.5
      : model.fireMultiplier >= 4
        ? 3
        : model.fireMultiplier >= 2
          ? 1.8
          : 1.4;
  return model.enemies.some(
    (enemy) =>
      enemy.active &&
      model.enemyOnPlayerRoad(enemy) &&
      enemy.z < CONFIG.playerZ - 2 &&
      enemy.z > -75 &&
      Math.abs(enemy.x - model.playerX) < spread,
  );
}
