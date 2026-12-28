import {
  LEVEL_THEMES,
  RACE_DISTANCE,
  SPLIT_TRANSITION,
  junctionSchedule,
  levelJumpSchedule,
  levelRoadPatches,
  shoreProfile,
  splitProfile,
  splitSchedule,
  featureKind,
  featureWorld,
  breakerLevel,
  breakerPickupAt,
  breakerPickupLane,
  type RoadPatch,
} from '../config/game.ts';
import { trackDirection, trackPath, trackPosition } from '../config/tracks.ts';
import { spaceRamp } from '../game/space.ts';
import { spaceShipMarkup } from './space-icon.ts';

export { trackPath } from '../config/tracks.ts';

const surfaceColors: Record<RoadPatch['kind'] | 'asphalt', string> = {
  asphalt: '#526273',
  gravel: '#b69a72',
  snow: '#dce8ef',
  water: '#43bce8',
  sand: '#e2b46e',
};

function courseSurfaces(level: number): (RoadPatch['kind'] | 'asphalt')[] {
  const kinds = new Set<RoadPatch['kind'] | 'asphalt'>(['asphalt']);
  for (const jump of levelJumpSchedule(level))
    if (jump.surface) kinds.add(jump.surface);
  for (const patch of levelRoadPatches(level)) kinds.add(patch.kind);
  return [...kinds];
}

export function trackSurface(level: number): string {
  return courseSurfaces(level).join(' • ');
}

export function trackBonuses(level: number): {
  space: boolean;
  breaker: boolean;
} {
  return {
    space: !!spaceRamp(level, splitSchedule(level)),
    breaker: breakerLevel(level),
  };
}

export function trackSummary(level: number, locked = false): string {
  const theme = LEVEL_THEMES[level - 1];
  const terrain = theme?.terrain ?? 'grass';
  const weather =
    theme?.weather === 'snow'
      ? 'snowfall'
      : theme?.weather === 'sandstorm' && theme.lighting === 'night'
        ? 'night storm'
        : (theme?.weather ?? 'clear');
  return `${terrain} • ${weather}${locked ? ' • LOCKED' : ''}`;
}

export function trackNote(level: number): string {
  const zones = splitSchedule(level);
  const split = zones.find((zone) => !featureWorld(level, zone.id)) ?? zones[0];
  const track = !split
    ? 'open loop'
    : `${split.lanes}-lane ${split.wrap ? 'wrap' : 'split'}`;
  const theme = LEVEL_THEMES[level - 1];
  const lighting = theme?.lighting;
  const weather =
    theme?.weather === 'sandstorm'
      ? `sandstorm/cyclones${lighting === 'night' ? '/night' : ''}`
      : theme?.weather === 'wind'
        ? 'wind'
        : lighting === 'night' ||
            lighting === 'golden' ||
            lighting === 'sunset' ||
            lighting === 'dusk'
          ? lighting
          : (theme?.weather ?? 'clear');
  const scheduled = levelRoadPatches(level).filter((patch) => patch.id < 100);
  const kinds = scheduled.length
    ? [...new Set(scheduled.map((patch) => patch.kind))]
    : courseSurfaces(level).filter((kind) => kind !== 'asphalt');
  const surface = kinds.length ? `asphalt/${kinds.join('/')}` : 'asphalt';
  const feature = breakerLevel(level)
    ? ` • tunnel breaker${level >= 8 ? '/flyover' : ''}`
    : featureKind(level, 1, 'real')
      ? ' • tunnel/flyover'
      : '';
  const tunnel = zones.some(
    (zone) => featureKind(level, zone.id, 'real') === 'tunnel',
  )
    ? ' • 4-lane tunnel'
    : '';
  return `${track} • ${weather} • ${surface}${feature}${tunnel}`;
}

function point(level: number, world: number, offset = 0): [number, number] {
  const [x, y] = trackPosition(world, level, RACE_DISTANCE);
  const [tx, ty] = trackDirection(world, level, RACE_DISTANCE);
  return [x - ty * offset, y + tx * offset];
}

function fullFrame(level: number): string {
  let minX = Infinity;
  let minY = Infinity;
  let maxX = -Infinity;
  let maxY = -Infinity;
  const include = (x: number, y: number, margin = 3.5) => {
    minX = Math.min(minX, x - margin);
    minY = Math.min(minY, y - margin);
    maxX = Math.max(maxX, x + margin);
    maxY = Math.max(maxY, y + margin);
  };
  for (let index = 0; index <= 180; index++) {
    const world = (RACE_DISTANCE * index) / 180;
    const [x, y] = point(level, world);
    include(x, y);
    for (const side of [-1, 1]) {
      const profile = splitProfile(world, level, side);
      if (profile.active) {
        const [branchX, branchY] = point(level, world, profile.offset * 0.42);
        include(branchX, branchY);
      }
    }
  }
  const [startX, startY] = point(level, 0, -3);
  include(startX, startY, 2);
  const pickup = breakerPickupAt(level);
  if (pickup !== undefined) {
    const [x, y] = point(level, pickup, breakerPickupLane(level) * 0.6);
    include(x, y, 9);
  }
  const ramp = spaceRamp(level, splitSchedule(level));
  if (ramp) {
    const [x, y] = point(level, ramp.pickup);
    include(x, y - 7, 5.5);
  }
  const padding = 2;
  return `${(minX + 16 - padding).toFixed(2)} ${(minY - padding).toFixed(2)} ${(maxX - minX + padding * 2).toFixed(2)} ${(maxY - minY + padding * 2).toFixed(2)}`;
}

function path(points: readonly (readonly [number, number])[]): string {
  return points
    .map(
      ([x, y], index) =>
        `${index === 0 ? 'M' : 'L'}${x.toFixed(2)} ${y.toFixed(2)}`,
    )
    .join(' ');
}

function rangePath(
  level: number,
  start: number,
  end: number,
  offset: (world: number) => number = () => 0,
): string {
  const steps = Math.max(2, Math.ceil((end - start) / 10));
  return path(
    Array.from({ length: steps + 1 }, (_, index) => {
      const world = start + ((end - start) * index) / steps;
      return point(level, world, offset(world));
    }),
  );
}

function scenery(level: number, full = false): string {
  const theme = LEVEL_THEMES[level - 1] ?? LEVEL_THEMES[0];
  const color = (value: number) => `#${value.toString(16).padStart(6, '0')}`;
  const items: string[] = [];
  const shores: string[] = [];
  const count = full ? 24 : 12;
  for (let index = 0; index < count; index++) {
    const world = (index / count) * RACE_DISTANCE + 35;
    const side = index % 2 === 0 ? -1 : 1;
    const [px, py] = point(
      level,
      world,
      side * (7 + (index % (full ? 5 : 3)) * (full ? 1.8 : 1.2)),
    );
    const x = Math.max(full ? -8 : 2, Math.min(full ? 70 : 60, px));
    const y = Math.max(full ? -1 : 3, Math.min(full ? 65 : 61, py));
    const size = index % 3 === 0 ? 1.15 : 0.85;
    if (theme.terrain === 'snow' || theme.terrain === 'grass') {
      items.push(
        `<g class="course-scenery" transform="translate(${x.toFixed(2)} ${y.toFixed(2)}) scale(${size})"><path d="M0 3V-2" stroke="#59483c" stroke-width="1"/><path d="M0-6-3 0h6ZM0-3-4 3h8Z" fill="${color(theme.tree)}" stroke="#102b35" stroke-width=".35"/>${theme.terrain === 'snow' ? '<path d="M0-6-2-2h4ZM0-3-2 0h4Z" fill="#e6f3f7"/>' : ''}</g>`,
      );
    } else if (theme.terrain === 'sand') {
      items.push(
        `<g class="course-scenery" transform="translate(${x.toFixed(2)} ${y.toFixed(2)}) scale(${size})"><path d="M0 3Q1 0 0-3" stroke="#6b4934" stroke-width=".8" fill="none"/><path d="M0-3Q-3-6-5-3M0-3Q3-6 5-3M0-3Q-2-1-4-1M0-3Q2-1 4-1" stroke="${color(theme.tree)}" stroke-width="1.1" fill="none" stroke-linecap="round"/></g>`,
      );
    } else {
      items.push(
        `<g class="course-scenery" transform="translate(${x.toFixed(2)} ${y.toFixed(2)}) scale(${size})"><path d="M-3 2-2-2 1-3 4 0 3 3Z" fill="${color(theme.hill)}" stroke="#33434a" stroke-width=".5"/><path d="M-2-2 1-3 2 0Z" fill="#b5a28a" opacity=".7"/></g>`,
      );
    }
  }
  if (theme.river) {
    let shore: [number, number][] = [];
    const flush = () => {
      if (shore.length < 2) return;
      const d = path(shore);
      shores.push(
        `<path class="course-shore" d="${d}" fill="none" stroke="${color(theme.sand)}" stroke-width="4.2" stroke-linecap="round" opacity=".85"/><path class="course-water" d="${d}" fill="none" stroke="${color(theme.water)}" stroke-width="2.8" stroke-linecap="round"/>`,
      );
      shore = [];
    };
    for (let world = 0; world <= RACE_DISTANCE; world += 24) {
      if (shoreProfile(world, level).water > 0.2)
        shore.push(point(level, world, -8));
      else flush();
    }
    flush();
  }
  return shores.join('') + items.join('');
}

function surfaces(level: number): string {
  const items: string[] = [];
  const draw = (
    kind: RoadPatch['kind'],
    start: number,
    end: number,
    name: string,
  ) => {
    const d = rangePath(level, start, end);
    items.push(
      `<path class="course-surface surface-${kind}" data-start="${Math.round(start)}" data-end="${Math.round(end)}" d="${d}" fill="none" stroke="#071326" stroke-width="5.3" stroke-linecap="round"/><path class="course-surface surface-${kind}" d="${d}" fill="none" stroke="${surfaceColors[kind]}" stroke-width="3.8" stroke-linecap="round"/><title>${name}: ${Math.round((start / RACE_DISTANCE) * 100)}–${Math.round((end / RACE_DISTANCE) * 100)}%</title>`,
    );
  };
  for (const jump of levelJumpSchedule(level)) {
    if (jump.surface)
      draw(jump.surface, jump.at, jump.at + jump.length, `${jump.surface} gap`);
    const [x, y] = point(level, jump.at);
    items.push(
      `<path class="jump-marker" d="M${x.toFixed(2)} ${(y - 2).toFixed(2)}l2 2-2 2-2-2Z" fill="#ffda69" stroke="#071326" stroke-width=".6"/>`,
    );
  }
  for (const patch of levelRoadPatches(level))
    draw(patch.kind, patch.at, patch.at + patch.length, patch.kind);
  return items.join('');
}

function splits(level: number): string {
  const items: string[] = [];
  for (const zone of splitSchedule(level)) {
    const start = zone.at - SPLIT_TRANSITION;
    const end = zone.at + zone.length + SPLIT_TRANSITION;
    const environment = featureWorld(level, zone.id);
    if (environment) {
      const d = rangePath(level, start, end);
      const kind = environment === 'real' ? 'tunnel' : 'flyover';
      items.push(
        `<path class="course-feature" data-kind="${kind}" d="${d}" fill="none" stroke="#071326" stroke-width="6" stroke-linecap="round"/><path class="course-feature" data-kind="${kind}" d="${d}" fill="none" stroke="${kind === 'tunnel' ? '#ffd27d' : '#72eaff'}" stroke-width="3.5" stroke-linecap="round"/>`,
      );
      continue;
    }
    for (const side of [-1, 1]) {
      const d = rangePath(
        level,
        start,
        end,
        (world) => splitProfile(world, level, side).offset * 0.42,
      );
      const lower =
        zone.wrap &&
        splitProfile(zone.at + zone.length / 2, level, side).height < 0;
      items.push(
        `<path class="course-split" data-start="${Math.round(zone.at)}" data-end="${Math.round(zone.at + zone.length)}" d="${d}" fill="none" stroke="#071326" stroke-width="5" stroke-linecap="round" opacity="${lower ? 0.65 : 1}"/><path class="course-split" d="${d}" fill="none" stroke="#718da5" stroke-width="3.3" stroke-linecap="round" opacity="${lower ? 0.65 : 1}"/><path d="${d}" fill="none" stroke="#a8f3ff" stroke-width=".65" stroke-dasharray="${lower ? '1 1.3' : '2 1.5'}" opacity=".9"/>`,
      );
    }
    const [x, y] = point(level, zone.at);
    items.push(
      `<circle class="split-marker" cx="${x.toFixed(2)}" cy="${y.toFixed(2)}" r="2" fill="#68eaff" stroke="#071326" stroke-width=".7"/>`,
    );
  }
  return items.join('');
}

function junctions(level: number): string {
  return junctionSchedule(level)
    .map((junction) => {
      const [x, y] = point(level, junction.at, junction.side * 3);
      return `<circle class="world-junction" data-world="${junction.branch}" cx="${x.toFixed(2)}" cy="${y.toFixed(2)}" r="1.5" fill="${junction.branch === 'sci-fi' ? '#8befff' : '#ffd477'}" stroke="#071326" stroke-width=".5"/>`;
    })
    .join('');
}

function features(level: number): string {
  return splitSchedule(level)
    .filter((zone) => !!featureWorld(level, zone.id))
    .map((zone) => {
      const [x, y] = point(level, zone.at + zone.length / 2);
      return featureWorld(level, zone.id) === 'real'
        ? `<path class="feature-marker" data-kind="tunnel" d="M${(x - 2).toFixed(2)} ${(y + 2).toFixed(2)}v-3a2 2 0 0 1 4 0v3" fill="none" stroke="#ffd27d" stroke-width="1.2"/>`
        : `<path class="feature-marker" data-kind="flyover" d="M${(x - 3).toFixed(2)} ${(y - 2).toFixed(2)}h6m-5 0v3m4-3v3" fill="none" stroke="#72eaff" stroke-width="1.2"/>`;
    })
    .join('');
}

function spaceLaunch(level: number, full = false): string {
  const ramp = spaceRamp(level, splitSchedule(level));
  if (!ramp) return '';
  const [x, y] = point(level, ramp.pickup);
  const iconX = x.toFixed(2);
  const iconY = (y - 7).toFixed(2);
  return `<g class="space-marker" data-world="${Math.round(ramp.pickup)}"><title>Space battle launch</title><path d="M${iconX} ${(y - 2).toFixed(2)}V${(y - 4.5).toFixed(2)}" fill="none" stroke="#a4f8ff" stroke-width=".7" stroke-dasharray=".6 .8" stroke-linecap="round"/><circle cx="${iconX}" cy="${y.toFixed(2)}" r="1.15" fill="#09172d" stroke="#9cf8ff" stroke-width=".55"/><g transform="translate(${iconX} ${iconY})"><g transform="scale(${full ? 1.5 : 1.2})">${spaceShipMarkup()}<path d="M-4-3h1m-.5-.5v1M4-2h1m-.5-.5v1" stroke="#fff" stroke-width=".4" stroke-linecap="round"/></g></g></g>`;
}

function breakerMarker(level: number, full = false): string {
  const at = breakerPickupAt(level);
  if (at === undefined) return '';
  const [x, y] = point(level, at, breakerPickupLane(level) * 0.6);
  return `<g class="breaker-marker" data-world="${Math.round(at)}" transform="translate(${x.toFixed(2)} ${y.toFixed(2)})"><title>Tunnel Breaker: collect the cars</title><g transform="scale(${full ? 1.7 : 1.35})"><circle class="breaker-halo" r="6" fill="#ff9b36" opacity=".24"/><circle r="5.1" fill="#071326" stroke="#ff9b36" stroke-width="1.1"/><circle r="3.9" fill="#102b3a" stroke="#64ff9b" stroke-width=".65"/><path class="breaker-funnel" d="M-2.8-2.3 0 2.5 2.8-2.3M-2.8-2.3Q0-1 2.8-2.3M-1.5-.3 0 2.5 1.5-.3" fill="none" stroke="#64ff9b" stroke-width=".65" stroke-linecap="round"/><path class="breaker-car" d="M-.65-2.1h1.3l.3 1.1v1h-1.9v-1Z" fill="#ff9b36" stroke="#fff0a1" stroke-width=".3"/><path d="M-.5-.8h1" stroke="#64ff9b" stroke-width=".3"/></g></g>`;
}

export function trackScene(
  level: number,
  detail: 'thumbnail' | 'full' = 'thumbnail',
): string {
  const full = detail === 'full';
  const theme = LEVEL_THEMES[level - 1] ?? LEVEL_THEMES[0];
  const color = (value: number) => `#${value.toString(16).padStart(6, '0')}`;
  const lighting = theme.lighting;
  const sandstorm =
    theme.weather === 'sandstorm'
      ? '<g class="sandstorm" fill="none" stroke="#ffd08a" stroke-width="1.2" stroke-linecap="round"><path d="M12 20c-7-4 0-13 8-9s2 12-4 8 0-7 3-4M70 16c-8-4 0-13 8-9s2 12-4 8 0-7 3-4"/><path d="M5 23h22m37-4h22" opacity=".6"/></g>'
      : '';
  const weather =
    lighting === 'night'
      ? '<g fill="#e6f4ff"><circle class="night-star" cx="12" cy="8" r=".8"/><circle class="night-star" cx="29" cy="15" r=".6"/><circle class="night-star" cx="52" cy="6" r=".8"/><circle class="night-star" cx="73" cy="18" r=".7"/><circle class="night-star" cx="88" cy="7" r=".6"/></g><circle cx="78" cy="10" r="5" fill="#dcecff"/><circle cx="80" cy="8" r="5" fill="#07142d"/>'
      : theme.weather === 'wind'
        ? '<path d="M8 15q12-8 24 0m-18 8q12-8 24 0m25-12q12-8 24 0m-18 8q12-8 24 0" fill="none" stroke="#e8f7e6" stroke-width="1.2" stroke-linecap="round"/>'
        : lighting === 'sunset' || lighting === 'dusk' || lighting === 'golden'
          ? '<circle cx="78" cy="15" r="7" fill="#ffb66a"/><circle cx="78" cy="15" r="10" fill="#ffb66a" opacity=".2"/>'
          : theme.weather === 'snow'
            ? '<g fill="#fff"><circle cx="12" cy="10" r="1"/><circle cx="80" cy="18" r="1.2"/><circle cx="22" cy="28" r=".8"/><circle cx="70" cy="8" r=".8"/></g>'
            : theme.weather === 'rain'
              ? '<path d="M10 8l-3 7m18-9-3 7m57-3-3 7m10 6-3 7" stroke="#b8e8ff" stroke-width=".8"/>'
              : theme.weather === 'mist'
                ? '<path d="M0 20Q24 12 48 20T96 20M0 29Q24 21 48 29T96 29" fill="none" stroke="#d8eef4" stroke-opacity=".5" stroke-width="3"/>'
                : theme.weather === 'heat'
                  ? '<circle cx="80" cy="12" r="7" fill="#ffd36b"/><circle cx="80" cy="12" r="10" fill="#ffd36b" opacity=".2"/>'
                  : '<path d="M8 15q5-7 10 0q6-5 10 0M68 10q5-7 10 0q6-5 10 0" fill="none" stroke="#e8f7ff" stroke-width="2" opacity=".8"/>';
  const [startX, startY] = point(level, 0, -3);
  return `<svg data-detail="${detail}" viewBox="${full ? fullFrame(level) : '0 0 96 64'}" preserveAspectRatio="${full ? 'xMidYMid meet' : 'xMidYMid slice'}" aria-hidden="true"><rect x="-100" y="-100" width="300" height="300" fill="${color(theme.sky)}"/><path d="M0 38 18 28 34 36 52 24 72 34 96 26V64H0Z" fill="${color(theme.hill)}" opacity=".25"/><path d="M0 44 20 38 40 46 60 38 80 44 96 40V64H0Z" fill="${color(theme.ground)}" opacity=".35"/>${weather}${sandstorm}<g transform="translate(16 0)">${scenery(level, full)}<path d="${trackPath(level)}" fill="none" stroke="#071326" stroke-width="7" stroke-linejoin="round"/><path d="${trackPath(level)}" fill="none" stroke="${surfaceColors.asphalt}" stroke-width="4.5" stroke-linejoin="round"/>${splits(level)}${surfaces(level)}<path d="${trackPath(level)}" fill="none" stroke="#edf5ff" stroke-width=".65" stroke-dasharray="2 2" opacity=".75"/>${junctions(level)}${features(level)}${breakerMarker(level, full)}${spaceLaunch(level, full)}<g class="start-marker" transform="translate(${startX.toFixed(2)} ${startY.toFixed(2)})"><rect x="-1.5" y="-1.5" width="3" height="3" fill="#fff" stroke="#071326" stroke-width=".4"/><path d="M0-1.5v3M-1.5 0h3" stroke="#071326" stroke-width=".7"/></g></g></svg>`;
}
