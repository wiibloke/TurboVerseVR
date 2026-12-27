export type QualitySetting = 'auto' | 'low' | 'medium' | 'high' | 'ultra';

export const QUALITY_COOKIE = 'turboVerseLiteQuality';

export function readQuality(value: string | undefined): QualitySetting {
  return value === 'low' ||
    value === 'medium' ||
    value === 'high' ||
    value === 'ultra'
    ? value
    : 'auto';
}

export function isLowPower(info: {
  fireTv: boolean;
  cores?: number | undefined;
  memory?: number | undefined;
}): boolean {
  return (
    info.fireTv ||
    (info.memory !== undefined && info.memory <= 2) ||
    (info.cores !== undefined && info.cores <= 2)
  );
}

export function lowGraphics(
  setting: QualitySetting,
  lowPower = false,
): boolean {
  return setting === 'low' || (setting === 'auto' && lowPower);
}

export function weatherGraphics(setting: QualitySetting): boolean {
  return setting === 'high' || setting === 'ultra';
}

// scale (0.5-1) is the automatic downscale applied after sustained slow frames.
export function renderQuality(
  width: number,
  deviceRatio: number,
  coarse: boolean,
  setting: QualitySetting = 'auto',
  lowPower = false,
  scale = 1,
) {
  const level: Exclude<QualitySetting, 'auto'> =
    setting !== 'auto'
      ? setting
      : lowPower
        ? 'low'
        : coarse || width <= 700
          ? 'medium'
          : 'high';
  if (level === 'low')
    return {
      pixelRatio: Math.max(
        0.5,
        Math.min(setting === 'low' ? 0.75 : 1, deviceRatio) * scale,
      ),
      shadowSize: 512,
      shadows: false,
      reflectionIntensity: 0.25,
    };
  if (level === 'ultra')
    return {
      pixelRatio: Math.max(
        0.5,
        Math.min(2, Math.max(1.75, deviceRatio)) * scale,
      ),
      shadowSize: 2048,
      shadows: true,
      reflectionIntensity: 0.65,
    };
  const mobile = level === 'medium';
  return {
    pixelRatio: Math.max(
      0.5,
      Math.min(mobile ? 1.5 : 1.75, Math.max(1, deviceRatio)) * scale,
    ),
    shadowSize: mobile ? 1024 : 2048,
    shadows: true,
    reflectionIntensity: mobile ? 0.35 : 0.5,
  };
}
