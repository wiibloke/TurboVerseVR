export function spaceShipMarkup(crossed = false, amber = false): string {
  return `<path d="M0-3.4 1.2-.6 3 .8 3.2 2.1 1 1.4 0 2.2-1 1.4-3.2 2.1-3 .8-1.2-.6Z" fill="${amber ? '#4d2e13' : '#143e64'}" stroke="#071326" stroke-width="1.4" stroke-linejoin="round"/><path d="M0-3.4 1.2-.6 3 .8 3.2 2.1 1 1.4 0 2.2-1 1.4-3.2 2.1-3 .8-1.2-.6Z" fill="${amber ? '#ffbd55' : '#72eaff'}" stroke="${amber ? '#ffe2a0' : '#c4fbff'}" stroke-width=".45" stroke-linejoin="round"/><path d="M0-1.8.6-.3H-.6ZM0 2.8v1.3" fill="#fff3a6" stroke="#ffb85a" stroke-width=".5" stroke-linecap="round"/><path d="M-2 .2v1M2 .2v1" stroke="#fff" stroke-width=".6" stroke-linecap="round"/>${crossed ? '<path d="M-3.6 3.6 3.6-3.6" stroke="#071326" stroke-width="1.5" stroke-linecap="round"/><path d="M-3.6 3.6 3.6-3.6" stroke="#ff526d" stroke-width=".8" stroke-linecap="round"/>' : ''}`;
}

export function spaceShipIcon(crossed = false, amber = false): string {
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="-5 -5 10 10">${spaceShipMarkup(crossed, amber)}</svg>`;
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`;
}

export function spaceBonusBanner(): string {
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="768" height="180" viewBox="0 0 512 120"><rect x="4" y="4" width="504" height="112" rx="12" fill="#071326" stroke="#72eaff" stroke-width="7"/><path d="M21 25h34m-34 70h34m402-70h34m-34 70h34" fill="none" stroke="#b58cff" stroke-width="6" stroke-linecap="round"/><text x="256" y="68" text-anchor="middle" dominant-baseline="middle" font-family="system-ui,sans-serif" font-size="76" font-weight="900" fill="#fff3a6" stroke="#173d62" stroke-width="7" paint-order="stroke">BONUS!</text></svg>`;
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`;
}
