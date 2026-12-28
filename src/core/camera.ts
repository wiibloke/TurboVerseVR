import {
  CONFIG,
  RACE_DISTANCE,
  SPLIT_TRANSITION,
  roadCenter,
  splitProfile,
  splitRibbonGeometry,
  scheduledFeature,
  featureWorld,
  featureCameraBlend,
  type Environment,
} from '../config/game.ts';
import { trackDirection } from '../config/tracks.ts';

export type CameraView = 0 | 1 | 2;

export const CAMERA_COOKIE = 'turboVerseLiteCamera';

export const CAMERA_VIEWS = [
  'TOP DOWN',
  'CLOSE BEHIND',
  'STEERING WHEEL',
] as const;

export function cameraViews(low = false): readonly CameraView[] {
  return low ? [1, 2] : [0, 1, 2];
}

export function availableCameraView(view: number, low = false): CameraView {
  return cameraViews(low).find((available) => available === view) ?? 1;
}

export function readCameraView(value: string | undefined): CameraView {
  return value === '0' ? 0 : value === '2' ? 2 : 1;
}

export function nextCameraView(view: number, low = false): CameraView {
  const views = cameraViews(low);
  const index = views.indexOf(availableCameraView(view, low));
  return views[(index + 1) % views.length] ?? views[0]!;
}

export function cameraViewLabel(view: number, low = false): string {
  const views = cameraViews(low);
  const available = availableCameraView(view, low);
  return `Camera view ${views.indexOf(available) + 1} of ${views.length}: ${CAMERA_VIEWS[available]}`;
}

export function cameraRearBlend(view: CameraView): number {
  return view === 0 ? 0 : 1;
}

export function cameraTransitionBlend(time: number): number {
  const progress = Math.max(0, Math.min(1, time / 0.55));
  return progress * progress * (3 - 2 * progress);
}

export function cameraFraming(
  width: number,
  height: number,
): { zoom: number; y: number; z: number } {
  const aspect = width / Math.max(1, height);
  const zoom = Math.min(2.4, Math.max(1, 0.95 / Math.max(0.1, aspect)));
  return { zoom, y: 1 + 15 * zoom, z: 8 + 20 * zoom };
}

export function cameraTopDownFraming(width: number, height: number) {
  const framing = cameraFraming(width, height);
  return {
    y: (framing.y + 10) * 1.5,
    z: CONFIG.playerZ + (framing.z - 8 - CONFIG.playerZ) * 1.5,
    lookZ: -10,
  };
}

export function cameraWheelFraming() {
  return {
    y: 1.3,
    lookY: 1.1,
    z: CONFIG.playerZ,
    fov: 72,
  };
}

export function cameraRearLookZ(
  view: CameraView,
  zoom: number,
  featureBlend: number,
): number {
  void view;
  void zoom;
  return -8 + 4 * featureBlend;
}

export function cameraTunnel(
  world: number,
  level: number,
): { active: boolean; blend: number } {
  const feature = scheduledFeature(world, level);
  const active = !!feature && featureWorld(level, feature.zone.id) === 'real';
  return {
    active,
    blend: active ? featureCameraBlend(world, level, 'real') : 0,
  };
}

export function cameraTunnelExitZ(
  world: number,
  level: number,
  z: number,
): number {
  const feature = scheduledFeature(world, level);
  if (feature?.environment !== 'real') return z;
  const exit = feature.zone.at + feature.zone.length + SPLIT_TRANSITION;
  if (world < exit) return z;
  // Keep the camera clear of the portal while its height eases back out.
  const clearance =
    CONFIG.playerZ + world - exit - CONFIG.tunnelCameraClearance;
  return Math.max(CONFIG.tunnelCameraDistance, Math.min(z, clearance));
}

export function cameraTracking(
  world: number,
  bend: number,
  level: number,
  branch: number,
  cameraY = 16,
  environment: Environment = 'real',
): { x: number; lookX: number; obscured: boolean } {
  const track = splitProfile(world, level, branch, environment);
  const opposite = splitProfile(world, level, -branch, environment);
  const offset = track.active
    ? splitRibbonGeometry(world, level, branch, track.lanes * 4).offset
    : 0;
  const lookX = roadCenter(world, bend, level) + offset;
  const overlap = Math.max(
    0,
    1 - Math.abs(track.offset) / Math.max(1, track.lanes * 2),
  );
  const heightGap = opposite.height - track.height;
  const obscured =
    track.active && track.blend > 0.5 && heightGap > 0.1 && overlap > 0;
  const cap = Math.min(10, 8 + Math.max(0, cameraY - 16) * 0.05);
  const shift = obscured
    ? Math.min(cap, track.lanes * 2 + 2) *
      overlap *
      Math.min(1, heightGap) *
      Math.min(1, (track.blend - 0.5) / 0.2)
    : 0;
  return { x: lookX + branch * shift, lookX, obscured };
}

export function sunPosition(
  world: number,
  level: number,
  cameraX: number,
  cameraY: number,
  cameraZ: number,
  height = 20,
): { x: number; y: number; z: number; visible: boolean } {
  const [tx, ty] = trackDirection(world, level, RACE_DISTANCE);
  const sunX = 0.65;
  const sunY = -0.76;
  const lateral = sunX * -ty + sunY * tx;
  const forward = sunX * tx + sunY * ty;
  return {
    x: cameraX + lateral * 180,
    y: cameraY + height,
    z: cameraZ - forward * 180,
    visible: forward > 0.05,
  };
}
