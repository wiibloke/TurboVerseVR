import type { Environment } from '../config/game.ts';

export function arcadePalette(environment: Environment = 'real') {
  return environment === 'sci-fi'
    ? {
        primary: '#65f5ff',
        secondary: '#ff43df',
        accent: '#ffe47a',
        sky: 0x17115a,
        horizon: 0x3155e8,
        fog: 0x22115d,
        edge: 0x39f4ff,
        opposite: 0xff38d8,
        pickup: 0x65f5ff,
      }
    : {
        primary: '#78ecff',
        secondary: '#ffcf45',
        accent: '#ffe47a',
        sky: 0x167fef,
        horizon: 0x8ae8ff,
        fog: 0x65b9ee,
        edge: 0xffd65b,
        opposite: 0x57eaff,
        pickup: 0xffd54a,
      };
}
