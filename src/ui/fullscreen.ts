export interface FullscreenDocument {
  fullscreenElement?: Element | null;
  exitFullscreen?: () => Promise<void>;
}

export interface FullscreenTarget {
  requestFullscreen?: () => Promise<void>;
}

export function fullscreenLabel(active: boolean): string {
  return active ? 'WINDOW' : 'FULL SCREEN';
}

export async function toggleFullscreen(
  document: FullscreenDocument,
  target: FullscreenTarget,
): Promise<void> {
  if (document.fullscreenElement) {
    if (!document.exitFullscreen)
      throw new Error('Fullscreen exit is unavailable.');
    await document.exitFullscreen();
  } else {
    if (!target.requestFullscreen)
      throw new Error('Fullscreen is unavailable.');
    await target.requestFullscreen();
  }
}
