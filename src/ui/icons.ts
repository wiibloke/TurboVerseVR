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

export function enemyFireArtworkSvg(
  kind: EnemyAmmoKind,
  environment: Environment,
): string {
  const sciFi = environment === 'sci-fi';
  const body = sciFi ? '#17375b' : '#273c50';
  const trim = sciFi ? '#75eaff' : '#a9bec8';
  const warning = '#ff527b';
  const shapes =
    kind === 'bullet'
      ? `<path d="M64 12c-12 0-18 18-18 34v43h36V46c0-16-6-34-18-34Z" fill="${warning}" stroke="#071326" stroke-width="5"/><path d="M46 53h36v40H46z" fill="${body}" stroke="${trim}" stroke-width="4"/><path d="M48 64h32M48 82h32" stroke="${trim}" stroke-width="4"/><path d="M52 94h24v10H52z" fill="${warning}"/>`
      : kind === 'missile'
        ? `<path d="M64 10c-12 0-18 18-18 34v45h36V44c0-16-6-34-18-34Z" fill="${warning}" stroke="#071326" stroke-width="5"/><path d="M50 42h28v55H50z" fill="${body}" stroke="${trim}" stroke-width="4"/><path d="m50 66-16 22v18l16-12m28-28 16 22v18L78 94" fill="${body}" stroke="${trim}" stroke-width="4" stroke-linejoin="round"/><path d="M57 98h14v14H57z" fill="${warning}"/><path d="M55 52h18" stroke="${trim}" stroke-width="4"/>`
        : `<path d="M34 58 46 42h36l12 16v26L82 98H46L34 84Z" fill="${body}" stroke="${trim}" stroke-width="5" stroke-linejoin="round"/><path d="M40 60 50 48h28l10 12v18L78 90H50L40 78Z" fill="#10243b" stroke="${trim}" stroke-width="3"/><path d="M56 55h16v18H56z" fill="${warning}" stroke="#071326" stroke-width="3"/><path d="M42 82h44M48 92h32" stroke="${warning}" stroke-width="4"/><path d="M40 62h-8v12h8m48-12h8v12h-8" fill="${trim}" stroke="#071326" stroke-width="3"/>`;
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128">${shapes}</svg>`;
}

export function enemyFireArtworkUrl(
  kind: EnemyAmmoKind,
  environment: Environment,
): string {
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(enemyFireArtworkSvg(kind, environment))}`;
}
