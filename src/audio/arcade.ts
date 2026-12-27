import type { EnemyAmmoKind } from '../config/game.ts';
import {
  DEFAULT_AUDIO_VOLUMES,
  volumeLevel,
  type AudioVolumes,
} from './settings.ts';

type AudioWindow = Window & { webkitAudioContext?: typeof AudioContext };
type Bus = 'music' | 'effects';
type MusicChannel =
  | 'lead'
  | 'harmony'
  | 'bass'
  | 'arp'
  | 'pad'
  | 'pulse'
  | 'drums'
  | 'percussion'
  | 'fx'
  | 'sub';
type Output = Bus | MusicChannel;

const MELODY = [
  76, 0, 79, 81, 76, 0, 79, 84, 83, 0, 81, 79, 76, 0, 74, 72, 76, 0, 79, 81, 84,
  0, 86, 84, 83, 0, 81, 79, 76, 0, 79, 84,
];
const BASS = [48, 53, 55, 50];
const ARP = [0, 7, 12, 15, 12, 7, 3, 7];
export const MUSIC_CHANNELS = [
  'lead',
  'harmony',
  'bass',
  'arp',
  'pad',
  'pulse',
  'drums',
  'percussion',
  'fx',
  'sub',
] as const;

const CHANNEL_MIX: Record<
  MusicChannel,
  { gain: number; cutoff: number; pan: number }
> = {
  lead: { gain: 0.72, cutoff: 3200, pan: -0.12 },
  harmony: { gain: 0.42, cutoff: 2300, pan: 0.22 },
  bass: { gain: 0.75, cutoff: 720, pan: 0 },
  arp: { gain: 0.38, cutoff: 4800, pan: 0.28 },
  pad: { gain: 0.28, cutoff: 1600, pan: -0.35 },
  pulse: { gain: 0.28, cutoff: 2800, pan: 0.4 },
  drums: { gain: 0.72, cutoff: 9000, pan: 0 },
  percussion: { gain: 0.35, cutoff: 7200, pan: -0.22 },
  fx: { gain: 0.25, cutoff: 5200, pan: 0.35 },
  sub: { gain: 0.65, cutoff: 180, pan: 0 },
};

export function musicNote(step: number): number | undefined {
  return (
    MELODY[((step % MELODY.length) + MELODY.length) % MELODY.length] ||
    undefined
  );
}

export function musicChannels(step: number): {
  lead?: number | undefined;
  harmony?: number | undefined;
  bass?: number | undefined;
  arp?: number | undefined;
  pad?: number[] | undefined;
  pulse?: number | undefined;
  drums: ('kick' | 'snare' | 'hat')[];
  percussion: ('clap' | 'shaker' | 'ride')[];
  fx?: number | undefined;
  sub?: number | undefined;
} {
  const beat = ((step % 16) + 16) % 16;
  const bar = Math.floor(step / 16);
  const root = BASS[((bar % BASS.length) + BASS.length) % BASS.length] ?? 48;
  const lead = step % 2 === 0 ? musicNote(Math.floor(step / 2)) : undefined;
  const harmony = lead !== undefined && step % 4 === 0 ? lead + 7 : undefined;
  const bass = [0, 6, 10, 14].includes(beat) ? root : undefined;
  const arp =
    beat === 7 || beat === 15
      ? undefined
      : root + 24 + (ARP[step % ARP.length] ?? 0);
  const pad =
    beat === 0 || beat === 8 ? [root + 12, root + 15, root + 19] : undefined;
  const pulse = [2, 6, 10, 14].includes(beat)
    ? root + 24 + (beat === 10 ? 7 : 0)
    : undefined;
  const sub = beat === 0 || beat === 8 ? root - 12 : undefined;
  const fx = beat === 15 ? root + 36 : undefined;
  const drums: ('kick' | 'snare' | 'hat')[] = [];
  if (beat === 0 || beat === 8) drums.push('kick');
  if (beat === 4 || beat === 12) drums.push('snare');
  if (step % 2 === 0) drums.push('hat');
  const percussion: ('clap' | 'shaker' | 'ride')[] = [];
  if (beat === 4 || beat === 12) percussion.push('clap');
  if (beat % 2 === 1) percussion.push('shaker');
  if (beat === 2 || beat === 6 || beat === 10 || beat === 14)
    percussion.push('ride');
  return { lead, harmony, bass, arp, pad, pulse, drums, percussion, fx, sub };
}

export function jingleNotes(
  campaign: boolean,
): { note: number; at: number; length: number }[] {
  const notes = campaign ? [60, 64, 67, 72, 74, 76, 79, 84] : [60, 64, 67, 72];
  const spacing = campaign ? 0.18 : 0.22;
  return notes.map((note, index) => ({
    note,
    at: index * spacing,
    length: index === notes.length - 1 ? (campaign ? 0.65 : 0.32) : 0.2,
  }));
}

export class ArcadeAudio {
  private context: AudioContext | undefined;
  private engine: OscillatorNode | undefined;
  private engineGain: GainNode | undefined;
  private musicGain: GainNode | undefined;
  private effectsGain: GainNode | undefined;
  private readonly channels: Partial<Record<MusicChannel, GainNode>> = {};
  private noise: AudioBuffer | undefined;
  private volumes: AudioVolumes = { ...DEFAULT_AUDIO_VOLUMES };
  private nextMusicTime = 0;
  private musicStep = 0;
  private space = false;
  private reverb: ConvolverNode | undefined;
  private reverbGain: GainNode | undefined;
  private musicDelay: DelayNode | undefined;

  setSpace(active: boolean): void {
    if (this.space === active) return;
    this.space = active;
    if (this.reverbGain && this.context)
      this.reverbGain.gain.setTargetAtTime(
        active ? 0.38 : 0,
        this.context.currentTime,
        0.15,
      );
  }

  setVolumes(volumes: AudioVolumes): void {
    this.volumes = {
      music: volumeLevel(volumes.music),
      intro: volumeLevel(volumes.intro),
      effects: volumeLevel(volumes.effects),
    };
    if (!this.context) return;
    this.musicGain?.gain.setTargetAtTime(
      this.volumes.music / 100,
      this.context.currentTime,
      0.04,
    );
    this.effectsGain?.gain.setTargetAtTime(
      this.volumes.effects / 100,
      this.context.currentTime,
      0.04,
    );
  }

  unlock(): void {
    const Audio =
      window.AudioContext ?? (window as AudioWindow).webkitAudioContext;
    if (!Audio) return;
    if (!this.context) {
      this.context = new Audio();
      this.musicGain = this.context.createGain();
      this.effectsGain = this.context.createGain();
      this.musicGain.gain.value = this.volumes.music / 100;
      this.effectsGain.gain.value = this.volumes.effects / 100;
      const compressor = this.context.createDynamicsCompressor();
      compressor.threshold.value = -18;
      compressor.knee.value = 18;
      compressor.ratio.value = 3;
      compressor.attack.value = 0.003;
      compressor.release.value = 0.18;
      this.musicGain.connect(compressor).connect(this.context.destination);
      this.effectsGain.connect(this.context.destination);
      this.musicDelay = this.context.createDelay(0.5);
      this.musicDelay.delayTime.value = 60 / 144 / 2;
      const feedback = this.context.createGain();
      feedback.gain.value = 0.22;
      const delayFilter = this.context.createBiquadFilter();
      delayFilter.type = 'lowpass';
      delayFilter.frequency.value = 2600;
      const delayGain = this.context.createGain();
      delayGain.gain.value = 0.18;
      this.musicDelay
        .connect(delayFilter)
        .connect(feedback)
        .connect(this.musicDelay);
      delayFilter.connect(delayGain).connect(this.musicGain);
      this.reverb = this.context.createConvolver();
      const length = Math.floor(this.context.sampleRate * 1.4);
      const impulse = this.context.createBuffer(
        2,
        length,
        this.context.sampleRate,
      );
      for (let channel = 0; channel < 2; channel++) {
        const samples = impulse.getChannelData(channel);
        for (let index = 0; index < length; index++)
          samples[index] = (Math.random() * 2 - 1) * (1 - index / length) ** 3;
      }
      this.reverb.buffer = impulse;
      this.reverbGain = this.context.createGain();
      this.reverbGain.gain.value = this.space ? 0.38 : 0;
      this.reverb.connect(this.reverbGain).connect(this.context.destination);
      this.musicGain.connect(this.reverb);
      this.effectsGain.connect(this.reverb);
      for (const channel of MUSIC_CHANNELS) {
        const gain = this.context.createGain();
        const filter = this.context.createBiquadFilter();
        const pan = this.context.createStereoPanner?.();
        const mix = CHANNEL_MIX[channel];
        gain.gain.value = mix.gain;
        filter.type = 'lowpass';
        filter.frequency.value = mix.cutoff;
        filter.Q.value = 0.7;
        gain.connect(filter);
        if (pan) {
          pan.pan.value = mix.pan;
          filter.connect(pan).connect(this.musicGain);
        } else filter.connect(this.musicGain);
        if (['lead', 'harmony', 'arp', 'pulse', 'fx'].includes(channel))
          gain.connect(this.musicDelay);
        this.channels[channel] = gain;
      }
      this.engine = this.context.createOscillator();
      this.engine.type = 'sawtooth';
      this.engine.frequency.value = 55;
      const filter = this.context.createBiquadFilter();
      filter.type = 'lowpass';
      filter.frequency.value = 260;
      this.engineGain = this.context.createGain();
      this.engineGain.gain.value = 0;
      this.engine
        .connect(filter)
        .connect(this.engineGain)
        .connect(this.effectsGain);
      this.engine.start();
      this.noise = this.context.createBuffer(
        1,
        this.context.sampleRate,
        this.context.sampleRate,
      );
      const data = this.noise.getChannelData(0);
      for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
    }
    if (this.context.state === 'suspended') {
      void this.context.resume().catch((error: unknown) => {
        console.warn('Audio could not resume:', error);
      });
    }
  }

  update(speed: number, playing: boolean): void {
    if (!this.context || !this.engine || !this.engineGain) return;
    const now = this.context.currentTime;
    this.engine.frequency.setTargetAtTime(42 + speed * 1.4, now, 0.12);
    this.engineGain.gain.setTargetAtTime(playing ? 0.045 : 0, now, 0.1);
    if (!playing) {
      this.nextMusicTime = 0;
      return;
    }
    if (this.nextMusicTime < now) this.nextMusicTime = now + 0.04;
    while (this.nextMusicTime < now + 0.18) {
      const step = this.musicStep++;
      const channels = musicChannels(step);
      if (channels.lead !== undefined)
        for (const detune of [-6, 6])
          this.tone(
            channels.lead,
            this.nextMusicTime,
            0.2,
            'sawtooth',
            0.045,
            'lead',
            detune,
          );
      if (channels.harmony !== undefined)
        this.tone(
          channels.harmony,
          this.nextMusicTime,
          0.28,
          'triangle',
          0.055,
          'harmony',
          4,
        );
      if (channels.bass !== undefined)
        for (const detune of [-3, 3])
          this.tone(
            channels.bass,
            this.nextMusicTime,
            0.25,
            'sawtooth',
            0.075,
            'bass',
            detune,
          );
      if (channels.arp !== undefined)
        this.tone(
          channels.arp,
          this.nextMusicTime,
          0.11,
          'square',
          0.035,
          'arp',
        );
      if (channels.pad)
        for (const [index, note] of channels.pad.entries())
          this.tone(
            note,
            this.nextMusicTime,
            0.65,
            'triangle',
            0.035,
            'pad',
            index % 2 ? 5 : -5,
          );
      if (channels.pulse !== undefined)
        this.tone(
          channels.pulse,
          this.nextMusicTime,
          0.13,
          'square',
          0.035,
          'pulse',
        );
      if (channels.sub !== undefined)
        this.tone(channels.sub, this.nextMusicTime, 0.3, 'sine', 0.16, 'sub');
      if (channels.fx !== undefined)
        this.sweep(
          420,
          1400,
          0.14,
          'sawtooth',
          0.025,
          'fx',
          this.nextMusicTime,
        );
      for (const drum of channels.drums) {
        if (drum === 'kick') this.kick(this.nextMusicTime);
        if (drum === 'snare') this.snare(this.nextMusicTime);
        if (drum === 'hat')
          this.hat(this.nextMusicTime, step % 4 === 0 ? 0.022 : 0.012);
      }
      for (const percussion of channels.percussion) {
        if (percussion === 'clap') {
          this.noiseBurst(0.08, 0.045, 1800, 'percussion', this.nextMusicTime);
          this.noiseBurst(
            0.06,
            0.035,
            2100,
            'percussion',
            this.nextMusicTime + 0.018,
          );
        } else if (percussion === 'shaker')
          this.noiseBurst(0.035, 0.018, 7200, 'percussion', this.nextMusicTime);
        else {
          this.noiseBurst(0.1, 0.02, 5600, 'percussion', this.nextMusicTime);
          this.tone(
            90,
            this.nextMusicTime,
            0.08,
            'triangle',
            0.015,
            'percussion',
          );
        }
      }
      this.nextMusicTime += 60 / 144 / 4;
    }
  }

  playerFire(): void {
    this.sweep(920, 240, 0.11, 'sawtooth', 0.08, 'effects');
  }

  enemyFire(kind: EnemyAmmoKind): void {
    if (kind === 'missile')
      this.sweep(180, 420, 0.28, 'sawtooth', 0.045, 'effects');
    else if (kind === 'mine')
      this.sweep(125, 45, 0.2, 'triangle', 0.11, 'effects');
    else this.sweep(520, 160, 0.12, 'square', 0.055, 'effects');
  }

  pickup(): void {
    const now = this.context?.currentTime;
    if (now === undefined) return;
    this.tone(72, now, 0.1, 'triangle', 0.08, 'effects');
    this.tone(79, now + 0.07, 0.14, 'triangle', 0.07, 'effects');
  }

  collision(): void {
    this.noiseBurst(0.18, 0.08, 700, 'effects');
  }

  jingle(campaign: boolean, delay = 0): void {
    const now = this.context?.currentTime;
    if (now === undefined) return;
    for (const note of jingleNotes(campaign)) {
      this.tone(
        note.note,
        now + delay + note.at,
        note.length,
        'triangle',
        campaign ? 0.13 : 0.1,
        'music',
      );
      if (campaign && note.note >= 72)
        this.tone(
          note.note + 12,
          now + delay + note.at,
          note.length * 0.7,
          'sine',
          0.045,
          'music',
        );
    }
    if (campaign)
      for (const at of [0.15, 0.55, 0.95, 1.35, 1.75])
        this.noiseBurst(0.3, 0.07, 1600, 'effects', now + delay + at);
  }

  preview(bus: Bus): void {
    const now = this.context?.currentTime;
    if (now === undefined) return;
    this.tone(72, now, 0.12, 'triangle', 0.1, bus);
    this.tone(79, now + 0.1, 0.18, 'triangle', 0.08, bus);
  }

  private tone(
    note: number,
    at: number,
    length: number,
    type: OscillatorType,
    volume: number,
    bus: Output,
    detune = 0,
  ): void {
    const context = this.context;
    const gain = this.bus(bus);
    if (!context || !gain) return;
    const oscillator = context.createOscillator();
    const envelope = context.createGain();
    oscillator.type = type;
    oscillator.frequency.value = 440 * 2 ** ((note - 69) / 12);
    oscillator.detune.value = detune;
    envelope.gain.setValueAtTime(0, at);
    envelope.gain.linearRampToValueAtTime(volume, at + 0.012);
    envelope.gain.exponentialRampToValueAtTime(0.001, at + length);
    oscillator.connect(envelope).connect(gain);
    oscillator.start(at);
    oscillator.stop(at + length + 0.02);
  }

  private sweep(
    from: number,
    to: number,
    length: number,
    type: OscillatorType,
    volume: number,
    bus: Output,
    at?: number,
  ): void {
    const context = this.context;
    const gain = this.bus(bus);
    if (!context || !gain) return;
    const now = at ?? context.currentTime;
    const oscillator = context.createOscillator();
    const envelope = context.createGain();
    oscillator.type = type;
    oscillator.frequency.setValueAtTime(from, now);
    oscillator.frequency.exponentialRampToValueAtTime(to, now + length);
    envelope.gain.setValueAtTime(volume, now);
    envelope.gain.exponentialRampToValueAtTime(0.001, now + length);
    oscillator.connect(envelope).connect(gain);
    oscillator.start(now);
    oscillator.stop(now + length + 0.02);
  }

  private kick(at: number): void {
    const context = this.context;
    const gain = this.bus('drums');
    if (!context || !gain) return;
    const oscillator = context.createOscillator();
    const envelope = context.createGain();
    oscillator.frequency.setValueAtTime(125, at);
    oscillator.frequency.exponentialRampToValueAtTime(42, at + 0.14);
    envelope.gain.setValueAtTime(0.13, at);
    envelope.gain.exponentialRampToValueAtTime(0.001, at + 0.18);
    oscillator.connect(envelope).connect(gain);
    oscillator.start(at);
    oscillator.stop(at + 0.2);
    this.noiseBurst(0.025, 0.025, 1800, 'drums', at);
  }

  private snare(at: number): void {
    this.noiseBurst(0.13, 0.07, 1400, 'drums', at);
    this.tone(48, at, 0.08, 'triangle', 0.045, 'drums');
  }

  private hat(at: number, volume: number): void {
    this.noiseBurst(0.045, volume, 6500, 'drums', at);
  }

  private noiseBurst(
    length: number,
    volume: number,
    frequency: number,
    bus: Output,
    at?: number,
  ): void {
    const context = this.context;
    const gain = this.bus(bus);
    if (!context || !gain || !this.noise) return;
    const start = at ?? context.currentTime;
    const source = context.createBufferSource();
    const filter = context.createBiquadFilter();
    const envelope = context.createGain();
    source.buffer = this.noise;
    filter.type = 'highpass';
    filter.frequency.value = frequency;
    envelope.gain.setValueAtTime(volume, start);
    envelope.gain.exponentialRampToValueAtTime(0.001, start + length);
    source.connect(filter).connect(envelope).connect(gain);
    source.start(start);
    source.stop(start + length);
  }

  private bus(bus: Output): GainNode | undefined {
    return bus === 'music'
      ? this.musicGain
      : bus === 'effects'
        ? this.effectsGain
        : this.channels[bus];
  }

  dispose(): void {
    if (this.context)
      void this.context
        .close()
        .catch((error: unknown) =>
          console.warn('Audio could not close:', error),
        );
  }
}
