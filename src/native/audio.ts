import { RaceMusic } from '../audio/tracks.ts';

export class NativeAudio {
  private context: AudioContext | undefined;
  private musicGain: GainNode | undefined;
  private effectsGain: GainNode | undefined;
  private music: RaceMusic | undefined;
  private level = 1;
  private musicVolume = 75;
  private effectsVolume = 75;

  setMusicVolume(volume: number): void {
    this.musicVolume = volume;
    if (this.musicGain) this.musicGain.gain.value = (volume / 100) * 0.3;
  }

  setEffectsVolume(volume: number): void {
    this.effectsVolume = volume;
    if (this.effectsGain) this.effectsGain.gain.value = (volume / 100) * 0.3;
  }

  unlock(): void {
    if (!this.context) {
      this.context = new AudioContext();
      this.musicGain = this.context.createGain();
      this.effectsGain = this.context.createGain();
      this.musicGain.gain.value = (this.musicVolume / 100) * 0.3;
      this.effectsGain.gain.value = (this.effectsVolume / 100) * 0.3;
      this.musicGain.connect(this.context.destination);
      this.effectsGain.connect(this.context.destination);
      this.music = new RaceMusic(this.context, this.musicGain);
      this.music.setLevel(this.level);
    }
    if (this.context.state !== 'running') void this.context.resume();
  }

  setLevel(level: number): void {
    this.level = level;
    this.music?.setLevel(level);
  }

  setPlaying(playing: boolean): void {
    this.music?.setPlaying(playing);
  }

  diagnostics() {
    return {
      context: this.context?.state ?? 'not-created',
      musicVolume: this.musicVolume,
      effectsVolume: this.effectsVolume,
      music: this.music?.diagnostics(),
    };
  }

  play(kind: 'shoot' | 'crash' | 'pickup' | 'enemy'): void {
    const context = this.context;
    const gain = this.effectsGain;
    if (!context || !gain || this.effectsVolume === 0) return;
    const frequency =
      kind === 'pickup'
        ? 740
        : kind === 'shoot'
          ? 440
          : kind === 'enemy'
            ? 180
            : 80;
    const length = kind === 'pickup' ? 0.22 : kind === 'shoot' ? 0.1 : 0.35;
    const buffer = context.createBuffer(
      1,
      Math.ceil(context.sampleRate * length),
      context.sampleRate,
    );
    const channel = buffer.getChannelData(0);
    for (let index = 0; index < channel.length; index++) {
      const t = index / context.sampleRate;
      const fade = Math.max(0, 1 - t / length);
      const tone = Math.sin(
        2 *
          Math.PI *
          (frequency * t - (kind === 'pickup' ? -300 : 150) * t * t),
      );
      const noise = Math.sin(index * 127.1) * Math.sin(index * 311.7);
      channel[index] =
        (kind === 'crash' || kind === 'enemy'
          ? tone * 0.5 + noise * 0.5
          : tone) *
        fade *
        0.5;
    }
    const source = context.createBufferSource();
    source.buffer = buffer;
    source.connect(gain);
    source.start();
  }

  dispose(): void {
    this.music?.dispose();
    if (this.context) void this.context.close();
  }
}
