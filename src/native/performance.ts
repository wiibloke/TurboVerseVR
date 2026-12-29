export interface NativePerformanceState {
  samples: number;
  total: number;
  slow: number;
  scale: number;
}

export function nativePerformance(): NativePerformanceState {
  return { samples: 0, total: 0, slow: 0, scale: 1 };
}

export function sampleNativePerformance(
  state: NativePerformanceState,
  delta: number,
  target: number,
): number {
  if (delta <= 0 || delta > 0.1) return state.scale;
  state.samples++;
  state.total += delta;
  if (delta > 1.4 / target) state.slow++;
  if (state.samples < 120) return state.scale;
  const average = state.total / state.samples;
  if (average > 1.2 / target || state.slow > 36)
    state.scale = Math.max(0.8, state.scale - 0.05);
  else if (average < 0.95 / target && state.slow < 8)
    state.scale = Math.min(1, state.scale + 0.025);
  state.samples = 0;
  state.total = 0;
  state.slow = 0;
  return state.scale;
}
