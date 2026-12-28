import type { GameModel } from '../game/model.ts';
import { BREAKER } from '../game/breaker.ts';
import {
  CONFIG,
  RACE_DISTANCE,
  RACE_PACE,
  SPLIT_TRANSITION,
  junctionTransition,
} from '../config/game.ts';

export interface Hazard {
  kind:
    | 'jump'
    | 'danger'
    | 'snow'
    | 'gravel'
    | 'water'
    | 'sand'
    | 'cyclone'
    | 'rear'
    | 'junction'
    | 'split'
    | 'tunnel'
    | 'flyover'
    | 'space'
    | 'breaker'
    | 'finish'
    | 'bonus';
  title: string;
  detail: string;
  icon: string;
  id?: string;
}

export const WARNING_ICON = 'M12 3 2 22h20L12 3Z M12 9v6 M12 18v1';

export function miniGameStatus(model: GameModel): {
  breaker: string;
  space: string;
} {
  let breaker = '';
  if (model.breaker.active) {
    const game = model.breaker;
    if (game.bonusTime > 0)
      breaker = game.perfect
        ? `+${BREAKER.rowScore} BONUS • +${game.bonus} PERFECT`
        : `+${game.bonus} BONUS`;
  } else if (model.breakerTravel) {
    breaker =
      model.breakerTravel === 'entry'
        ? 'TUNNEL BREAKER • HYPERSPEED'
        : model.breakerOutcome === 'won'
          ? `BONUS CLEAR${model.breaker.perfect ? ` • +${BREAKER.perfectScore} PERFECT` : ''} • HYPERSPEED RETURN`
          : 'BONUS ENDED • RETURNING';
  } else if (model.breakerPickupAvailable) {
    breaker = `TUNNEL BONUS • ${model.breakerPickup && model.breakerPickup.x < 0 ? 'LEFT' : 'RIGHT'} LANE • COLLECT TURBO`;
  }
  let space = '';
  if (model.space.active) {
    const battle = model.space;
    space =
      battle.phase === 'launch'
        ? 'SPACE LAUNCH • LEAVING THE TRACK'
        : battle.phase === 'flight'
          ? 'SPACE FLIGHT • COLLECT FIRE'
          : battle.phase === 'return'
            ? battle.collision
              ? 'SPACE HIT • RETURNING TO THE ROAD'
              : 'RETURNING TO THE ROAD'
            : 'SPACE BATTLE';
    if (battle.bonusTime > 0) space += ` • +${battle.bonus} BONUS`;
  }
  return { breaker, space };
}

const icons = {
  jump: 'M3 23h8l5-11 5 11h6 M16 12V3m-4 4 4-4 4 4',
  danger: WARNING_ICON,
  snow: 'M12 2v20 M3.3 7l17.4 10 M3.3 17 20.7 7 M8 4l4 4 4-4 M8 20l4-4 4 4 M3 11l5-1-1-5 M21 13l-5 1 1 5',
  gravel: 'M3 21h18 M5 17l3-6 4 6 M13 17l3-9 4 9 M3 9l2-3 2 3',
  water: 'M2 8c3-4 5 4 8 0s5 4 8 0 4 0 4 0 M2 15c3-4 5 4 8 0s5 4 8 0 4 0 4 0',
  sand: 'M2 20c4-8 7-8 11 0s7 8 11 0 M4 13c3-6 6-6 9 0s6 6 9 0',
  cyclone: 'M20 7c-2-4-8-5-12-2S3 15 8 16s8-3 6-6-4-3-5 0 3 4 4 1 M3 21h18',
  rear: WARNING_ICON,
  junction: 'M12 22V10 M12 10 5 3 M12 10l7-7 M5 3h5 M5 3v5 M19 3h-5 M19 3v5',
  split: 'M12 22V12 M12 12 4 4 M12 12l8-8 M4 4h5 M4 4v5 M20 4h-5 M20 4v5',
  tunnel: 'M3 22V11a9 9 0 0 1 18 0v11 M8 22V11a4 4 0 0 1 8 0v11 M2 22h20',
  flyover: 'M2 21h20 M4 21V9m16 12V9 M3 9h18 M8 9v12m8-12v12 M2 9 12 3l10 6',
  space: 'M12 2 4 14h6l-1 8 10-13h-6l2-7Z',
  breaker: '',
  finish: 'M3 3h18v18H3z M3 9h18 M3 15h18 M9 3v18 M15 3v18',
  bonus: 'm12 2 3 6 7 1-5 5 1 7-6-3-6 3 1-7-5-5 7-1 3-6Z',
};

export function getHazard(model: GameModel): Hazard | undefined {
  if (model.breaker.active) {
    const breaker = model.breaker;
    return {
      kind: 'breaker',
      title: 'TUNNEL BREAKER',
      detail:
        breaker.phase === 'won'
          ? `CLEAR! • +${breaker.score}${breaker.perfect ? ' • PERFECT' : ''}`
          : breaker.phase === 'lost'
            ? `BONUS ENDED${breaker.reason && breaker.reason !== 'hits' ? ` • ${breaker.reason.toUpperCase()}` : ''}`
            : `STEER TO COLLECT${breaker.score ? ` • +${breaker.score}` : ''}`,
      icon: icons.breaker,
    };
  }
  if (model.breakerTravel)
    return {
      kind: 'breaker',
      title:
        model.breakerTravel === 'entry'
          ? 'TUNNEL BREAKER'
          : 'RETURNING TO THE TUNNEL',
      detail:
        model.breakerTravel === 'entry'
          ? 'HYPERSPEED • BOOST COLLECTED'
          : model.breakerOutcome === 'won'
            ? 'BONUS CLEAR • HYPERSPEED RETURN'
            : 'BONUS ENDED • RETURNING',
      icon: icons.breaker,
    };
  if (model.space.active) {
    return {
      kind: 'space',
      title:
        model.space.phase === 'launch'
          ? 'SPACE LAUNCH'
          : model.space.phase === 'flight'
            ? 'SPACE FLIGHT'
            : model.space.phase === 'return'
              ? model.space.collision
                ? 'SPACE HIT'
                : 'RETURNING'
              : 'SPACE BATTLE',
      detail:
        model.space.bonusTime > 0
          ? `+${model.space.bonus} BONUS`
          : model.space.phase === 'launch'
            ? 'LEAVING THE TRACK'
            : model.space.phase === 'flight'
              ? 'COLLECT FIRE • MAXIMUM POWER'
              : model.space.phase === 'battle' &&
                  model.space.sequence >= 5 &&
                  model.space.fire < 8
                ? 'ARMORED • FIRE ×8 REQUIRED'
                : model.space.canShoot && model.space.phase === 'battle'
                  ? 'DODGE ENEMY FIRE'
                  : 'LEFT / RIGHT / FIRE',
      icon: icons.space,
    };
  }
  const ramp = model.spaceRamp;
  if (
    ramp &&
    model.distance - CONFIG.playerZ > ramp.at - 140 &&
    model.distance - CONFIG.playerZ < ramp.end
  ) {
    if (model.spaceLaunch === 'missed') return undefined;
    return {
      kind: 'space',
      id: `space:${model.level}:ramp`,
      title: 'SPACE LAUNCH AHEAD',
      detail: 'HIT THE TURBO • OR LAND AND RACE ON',
      icon: icons.space,
    };
  }
  if (model.fallTimer > 0)
    return {
      kind: 'danger',
      title: model.crashReason === 'flyover' ? 'FLYOVER FALL' : 'JUMP FAILED',
      detail:
        model.crashReason === 'flyover'
          ? 'FALLING • 35% DAMAGE'
          : 'FALLING INTO THE GAP',
      icon: icons.danger,
    };
  if (model.respawnTimer > 0)
    return {
      kind: 'danger',
      title: 'CRASH',
      detail: 'RECOVERING • POWER HALVED',
      icon: icons.danger,
    };
  if (model.distance >= RACE_DISTANCE - RACE_PACE * 4)
    return {
      kind: 'finish',
      title: model.nextLevelConfig ? 'FINISH!' : 'CONGRATULATIONS',
      detail: 'FINISH LINE AHEAD',
      icon: icons.finish,
    };
  if (model.jump)
    return {
      kind: 'jump',
      title: 'AIRBORNE',
      detail: 'HOLD ACCELERATE',
      icon: icons.jump,
    };
  if (model.landingSurface === 'water')
    return {
      kind: 'water',
      title: 'WATER',
      detail: 'SLOW • LOW GRIP',
      icon: icons.water,
    };
  if (model.landingSurface === 'sand')
    return {
      kind: 'sand',
      title: 'SAND',
      detail: 'DRAG • CORRECT STEERING',
      icon: icons.sand,
    };
  if (model.landingSurface === 'gravel')
    return {
      kind: 'gravel',
      title: 'GRAVEL',
      detail: 'LOW GRIP • CORRECT',
      icon: icons.gravel,
    };
  if (model.cycloneHitTimer > 0)
    return {
      kind: 'cyclone',
      title: 'CYCLONE HIT',
      detail: 'SPINNING • CORRECT YOUR STEERING',
      icon: icons.cyclone,
    };
  const jump = model.upcomingJump;
  const cyclone = model.upcomingCyclone;
  if (cyclone && (!jump || cyclone.at < jump.at))
    return {
      kind: 'cyclone',
      id: `cyclone:${model.level}:${cyclone.id}`,
      title: 'CYCLONE AHEAD',
      detail: 'DODGE THE SAND FUNNEL • IT WILL SPIN YOU',
      icon: icons.cyclone,
    };
  if (jump)
    return {
      kind: 'jump',
      id: `jump:${model.level}:${jump.id}`,
      title: 'JUMP AHEAD',
      detail: `${jump.required}×+ SPEED • HOLD GAS • ${Math.ceil((jump.at - (model.distance - CONFIG.playerZ)) / model.raceSpeed)}s`,
      icon: icons.jump,
    };
  if (model.snowActive)
    return {
      kind: 'snow',
      title: 'SNOW',
      detail: 'LOW GRIP • WATCH THE EDGE',
      icon: icons.snow,
    };
  if (model.gravelActive)
    return {
      kind: 'gravel',
      title: 'GRAVEL',
      detail: 'CORRECT YOUR STEERING',
      icon: icons.gravel,
    };
  const feature = model.roadFeature;
  if (model.breakerPickup && !model.breakerAttempted)
    return {
      kind: 'breaker',
      id: `breaker:${model.level}:pickup`,
      title: 'TUNNEL BONUS',
      detail: `${model.breakerPickup.x < 0 ? 'LEFT' : 'RIGHT'} LANE • COLLECT THE TURBO`,
      icon:
        model.breakerPickup.x < 0
          ? 'M21 12H3m7-7-7 7 7 7'
          : 'M3 12h18m-7-7 7 7-7 7',
    };
  const world = model.distance - CONFIG.playerZ;
  if (
    feature &&
    world <= feature.zone.at + feature.zone.length + SPLIT_TRANSITION &&
    !model.junctionAhead
  )
    return {
      kind: feature.kind,
      id: `feature:${model.level}:${feature.zone.id}:${feature.kind}`,
      title:
        feature.kind === 'tunnel'
          ? world >= feature.zone.at
            ? 'TUNNEL'
            : 'TUNNEL AHEAD'
          : world >= feature.zone.at
            ? 'FLYOVER'
            : 'FLYOVER AHEAD',
      detail:
        feature.kind === 'tunnel'
          ? `WALLS • ${CONFIG.tunnelWallDamage}% DAMAGE • NO RAILINGS`
          : 'NO RAILINGS • 35% FALL DAMAGE',
      icon: icons[feature.kind],
    };
  if (model.offRoad)
    return {
      kind: 'danger',
      title: 'OFF ROAD',
      detail: 'STEER BACK NOW',
      icon: icons.danger,
    };
  if (model.rearWarning > 0)
    return {
      kind: 'rear',
      title: 'REAR FIRE',
      detail: 'DODGE THE SHOTS',
      icon: icons.rear,
    };
  const split = model.upcomingSplit;
  if (split && !model.junctionAhead)
    return {
      kind: 'split',
      id: `split:${model.level}:${split.id}`,
      title: 'ROAD SPLIT AHEAD',
      detail: `CHOOSE LEFT OR RIGHT • ${split.lanes} LANES`,
      icon: icons.split,
    };
  const junction = model.junctionAhead;
  if (junction) {
    const transition = junctionTransition(junction, model.environment);
    if (!transition) return undefined;
    return {
      kind: 'junction',
      id: `junction:${model.level}:${junction.at}`,
      title: `${transition.target.toUpperCase()} AHEAD`,
      detail: `${transition.direction.toUpperCase()} LANE`,
      icon: icons.junction,
    };
  }
  if (model.bonusTimer > 0)
    return {
      kind: 'bonus',
      title: 'BONUS',
      detail: '+150 POINTS',
      icon: icons.bonus,
    };
  return undefined;
}
