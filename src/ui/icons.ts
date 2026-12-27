import type { EnemyAmmoKind, Environment, PickupKind } from '../config/game.ts';

const icons = {
  speed: {
    real: new URL('../../icons/Speed_Real.png', import.meta.url).href,
    'sci-fi': new URL('../../icons/Speed_SciFi.png', import.meta.url).href,
  },
  fire: {
    real: new URL('../../icons/Fire_Real.png', import.meta.url).href,
    'sci-fi': new URL('../../icons/Fire_SciFi.png', import.meta.url).href,
  },
  turbo: {
    real: new URL('../../icons/Turbo_Real.png', import.meta.url).href,
    'sci-fi': new URL('../../icons/Turbo_SciFi.png', import.meta.url).href,
  },
  shield: {
    real: new URL('../../icons/Shield_Real.svg', import.meta.url).href,
    'sci-fi': new URL('../../icons/Shield_SciFi.svg', import.meta.url).href,
  },
  health: {
    real: new URL('../../icons/Health_Real.svg', import.meta.url).href,
    'sci-fi': new URL('../../icons/Health_SciFi.svg', import.meta.url).href,
  },
  bullet: {
    real: new URL('../../icons/Bullet_Real.png', import.meta.url).href,
    'sci-fi': new URL('../../icons/Bullet_SciFi.png', import.meta.url).href,
  },
  missile: {
    real: new URL('../../icons/Missile_Real.png', import.meta.url).href,
    'sci-fi': new URL('../../icons/Missile_SciFi.png', import.meta.url).href,
  },
  mine: {
    real: new URL('../../icons/Landmine_Real.png', import.meta.url).href,
    'sci-fi': new URL('../../icons/Landmine_SciFi.png', import.meta.url).href,
  },
  breaker: {
    real: new URL('../../icons/Breaker_Bonus.svg', import.meta.url).href,
    'sci-fi': new URL('../../icons/Breaker_Bonus.svg', import.meta.url).href,
  },
} as const;

export function iconUrl(
  kind: PickupKind | EnemyAmmoKind,
  environment: Environment,
  ammoKind?: EnemyAmmoKind,
): string | undefined {
  if (kind === 'ammo') return icons[ammoKind ?? 'bullet'][environment];
  if (kind === 'bonus') return undefined;
  return icons[kind][environment];
}

export function enemyFireArtworkUrl(
  kind: EnemyAmmoKind,
  environment: Environment,
): string {
  return icons[kind][environment];
}
