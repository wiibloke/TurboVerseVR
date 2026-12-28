export const HOME_MUSIC_URL = new URL(
  '../../Music/Intro/Turbo Accelerator.mp3',
  import.meta.url,
).href;

type HomeAudio = Pick<
  HTMLAudioElement,
  'play' | 'pause' | 'volume' | 'currentTime' | 'preload' | 'paused' | 'ended'
> & {
  muted?: boolean;
  addEventListener?: (type: 'ended', listener: () => void) => void;
};

function autoplayBlocked(error: unknown): boolean {
  return (
    typeof error === 'object' &&
    error !== null &&
    'name' in error &&
    error.name === 'NotAllowedError'
  );
}

export class HomeMusic {
  private readonly audio: HomeAudio;
  private completed = false;
  private blocked = false;
  private attempt = 0;
  private stopped = false;

  constructor(audio: HomeAudio) {
    this.audio = audio;
    this.audio.preload = 'auto';
    this.audio.addEventListener?.('ended', () => {
      this.completed = true;
    });
  }

  get finished(): boolean {
    return this.completed || (this.audio.ended && this.audio.currentTime > 0);
  }

  get needsGesture(): boolean {
    return this.blocked;
  }

  play(): void {
    if (!this.audio.paused && (!this.audio.muted || this.blocked)) return;
    this.start(false);
  }

  enable(): void {
    if (!this.audio.paused && !this.audio.muted) return;
    if (this.audio.muted || this.blocked) this.audio.currentTime = 0;
    this.start(false);
  }

  private start(muted: boolean): void {
    const attempt = ++this.attempt;
    this.stopped = false;
    this.completed = false;
    this.audio.muted = muted;
    if (this.audio.ended) this.audio.currentTime = 0;
    void this.audio.play().then(
      () => {
        if (attempt === this.attempt) this.blocked = muted;
        else if (this.stopped) {
          this.audio.pause();
          this.audio.currentTime = 0;
        }
      },
      (error: unknown) => {
        if (attempt !== this.attempt) return;
        if (autoplayBlocked(error)) {
          this.blocked = true;
          if (!muted) this.start(true);
          return;
        }
        console.warn('Home-screen music could not play:', error);
      },
    );
  }

  stop(): void {
    this.attempt++;
    this.stopped = true;
    this.completed = false;
    this.blocked = false;
    this.audio.pause();
    this.audio.currentTime = 0;
  }

  setVolume(value: number): void {
    this.audio.volume = Math.max(0, Math.min(1, value / 100));
  }
}
