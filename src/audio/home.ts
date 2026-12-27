export const HOME_MUSIC_URL = new URL(
  '../../Music/Turbo Accelerator.mp3',
  import.meta.url,
).href;

type HomeAudio = Pick<
  HTMLAudioElement,
  'play' | 'pause' | 'volume' | 'currentTime' | 'preload' | 'paused' | 'ended'
> & { addEventListener?: (type: 'ended', listener: () => void) => void };

export class HomeMusic {
  private readonly audio: HomeAudio;
  private completed = false;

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

  play(): void {
    if (!this.audio.paused) return;
    this.completed = false;
    if (this.audio.ended) this.audio.currentTime = 0;
    void this.audio.play().catch((error: unknown) => {
      if (error instanceof DOMException && error.name === 'NotAllowedError')
        return;
      console.warn('Home-screen music could not play:', error);
    });
  }

  stop(): void {
    this.completed = false;
    this.audio.pause();
    this.audio.currentTime = 0;
  }

  setVolume(value: number): void {
    this.audio.volume = Math.max(0, Math.min(1, value / 100));
  }
}
