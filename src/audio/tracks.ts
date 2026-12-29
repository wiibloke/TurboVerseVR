const first = new URL('../../Music/In Game/First Tracks.mp3', import.meta.url)
  .href;
const first2 = new URL(
  '../../Music/In Game/First Tracks-2.mp3',
  import.meta.url,
).href;
const middle = new URL('../../Music/In Game/Middle Tracks.mp3', import.meta.url)
  .href;
const middle2 = new URL(
  '../../Music/In Game/Middle Tracks-2.mp3',
  import.meta.url,
).href;
const nearing = new URL(
  '../../Music/In Game/Nearing End Tracks.mp3',
  import.meta.url,
).href;
const nearing2 = new URL(
  '../../Music/In Game/Nearing End Tracks-2.mp3',
  import.meta.url,
).href;
const final = new URL('../../Music/In Game/Final Tracks.mp3', import.meta.url)
  .href;
const final2 = new URL(
  '../../Music/In Game/Final Tracks-2.mp3',
  import.meta.url,
).href;

export function raceTrack(level: number): string {
  const pair =
    level <= 5
      ? [first, first2]
      : level <= 10
        ? [middle, middle2]
        : level <= 15
          ? [nearing, nearing2]
          : [final, final2];
  return pair[(Math.max(1, level) - 1) % 2]!;
}

export class RaceMusic {
  private url = '';
  private buffer: AudioBuffer | undefined;
  private source: AudioBufferSourceNode | undefined;
  private playing = false;
  private offset = 0;
  private startedAt = 0;
  private token = 0;
  private error = '';
  private readonly context: AudioContext;
  private readonly destination: AudioNode;

  constructor(context: AudioContext, destination: AudioNode) {
    this.context = context;
    this.destination = destination;
  }

  setLevel(level: number): void {
    const url = raceTrack(level);
    if (url === this.url) return;
    this.url = url;
    const token = ++this.token;
    this.stop();
    this.offset = 0;
    this.buffer = undefined;
    this.error = '';
    void fetch(url)
      .then((response) => {
        if (!response.ok) throw new Error(`HTTP ${response.status}`);
        return response.arrayBuffer();
      })
      .then((data) => this.context.decodeAudioData(data))
      .then((buffer) => {
        if (token !== this.token) return;
        this.buffer = buffer;
        if (this.playing) this.start();
      })
      .catch((error: unknown) => {
        if (token === this.token) {
          this.error = error instanceof Error ? error.message : String(error);
          console.warn('In-game music could not load:', url, error);
        }
      });
  }

  diagnostics() {
    return {
      url: this.url,
      decoded: !!this.buffer,
      duration: this.buffer?.duration ?? 0,
      sampleRate: this.buffer?.sampleRate ?? 0,
      channels: this.buffer?.numberOfChannels ?? 0,
      playing: this.playing,
      sourceActive: !!this.source,
      error: this.error,
    };
  }

  setPlaying(playing: boolean): void {
    if (playing === this.playing) return;
    this.playing = playing;
    if (playing) this.start();
    else this.stop();
  }

  private start(): void {
    if (!this.buffer || this.source || !this.playing) return;
    const source = this.context.createBufferSource();
    source.buffer = this.buffer;
    source.loop = true;
    source.connect(this.destination);
    this.startedAt = this.context.currentTime;
    source.start(0, this.offset % this.buffer.duration);
    this.source = source;
  }

  private stop(): void {
    if (!this.source) return;
    if (this.buffer)
      this.offset =
        (this.offset + this.context.currentTime - this.startedAt) %
        this.buffer.duration;
    this.source.stop();
    this.source.disconnect();
    this.source = undefined;
  }

  dispose(): void {
    this.token++;
    this.playing = false;
    this.stop();
  }
}
