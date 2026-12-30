const fs = require('node:fs/promises');
const path = require('node:path');
const { createRequire } = require('node:module');
const { execFileSync } = require('node:child_process');

const workspace = process.cwd();
const localRequire = createRequire(path.join(workspace, 'package.json'));
const playwright = process.env.PLAYWRIGHT_MODULE || localRequire.resolve('playwright', {
  paths: [workspace, path.join(workspace, 'TurboVerseVR'), path.join(workspace, 'turboverselite')],
});
const { chromium } = require(playwright);
const dry = process.argv.includes('--dry');
const output = process.argv.includes('--output')
  ? process.argv[process.argv.indexOf('--output') + 1]
  : path.join(workspace, 'ExportsMedia');
const base = process.env.GAME_URL || 'http://127.0.0.1:5173/';
const names = [
  'OPEN ROAD', 'FIRST FLIGHT', 'LIFT OFF', 'GRAVEL RUN', 'LONG HAUL',
  'WHITEOUT', 'CROSSWIND', 'NIGHT RUN', 'FINAL APPROACH', 'TURBO RUN',
  'AMBER SWITCHBACK', 'BLUE HOUR', 'FROZEN SWITCHES', 'DUST DEVIL',
  'CANOPY RUSH', 'MIDNIGHT BLITZ', 'ASHEN CIRCUIT', 'CRIMSON GAUNTLET',
  'STORM CHASER', 'FINAL HORIZON',
];
const errors = [];
const results = [];

async function installAudio(context) {
  await context.addInitScript(() => {
    const original = AudioNode.prototype.connect;
    AudioNode.prototype.connect = function (destination, ...args) {
      const result = original.call(this, destination, ...args);
      if (destination === this.context.destination && destination !== window.__mediaAudio?.destination) {
        if (!window.__mediaAudio) {
          const stream = this.context.createMediaStreamDestination();
          window.__mediaAudio = { context: this.context, destination: stream, stream: stream.stream };
        }
        original.call(this, window.__mediaAudio.destination);
      }
      return result;
    };
    window.__mediaAudioStart = async () => {
      const audio = window.__mediaAudio;
      if (!audio) throw new Error('The game did not create an audio output');
      await audio.context.resume();
      if (audio.context.state !== 'running') throw new Error('The game audio is not running');
      const recorder = new MediaRecorder(audio.stream, { mimeType: 'audio/webm;codecs=opus' });
      audio.chunks = [];
      audio.recorder = recorder;
      recorder.ondataavailable = (event) => { if (event.data.size) audio.chunks.push(event.data); };
      recorder.start(100);
    };
    window.__mediaAudioStop = async () => {
      const audio = window.__mediaAudio;
      if (!audio?.recorder) return '';
      await new Promise((resolve) => {
        audio.recorder.addEventListener('stop', resolve, { once: true });
        audio.recorder.stop();
      });
      const blob = new Blob(audio.chunks, { type: 'audio/webm' });
      return await new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onload = () => resolve(String(reader.result).split(',')[1]);
        reader.onerror = reject;
        reader.readAsDataURL(blob);
      });
    };
  });
}

async function install(page) {
  await page.evaluate(async () => {
    const resources = () => performance.getEntriesByType('resource').map((entry) => entry.name);
    const find = (suffix) => resources().find((url) => url.includes(suffix));
    const modelModule = await import(find('/src/game/model.ts'));
    const viewModule = await import(find('/src/core/view.ts'));
    const demoModule = await import(find('/src/game/demo.ts'));
    const config = await import(find('/src/config/game.ts'));
    const modelStep = modelModule.GameModel.prototype.step;
    const viewUpdate = viewModule.GameView.prototype.update;
    modelModule.GameModel.prototype.step = function (...args) {
      window.__mediaModel = this;
      return modelStep.apply(this, args);
    };
    viewModule.GameView.prototype.update = function (...args) {
      window.__mediaView = this;
      return viewUpdate.apply(this, args);
    };
    window.__mediaConfig = config;
    window.__mediaDemo = demoModule.demoControls;
    window.__mediaStep = modelStep;
    window.__mediaState = () => {
      const model = window.__mediaModel;
      return model && {
        level: model.level, status: model.status, demo: model.demo,
        world: Math.round(model.distance - config.CONFIG.playerZ),
        environment: model.environment, playerX: model.playerX,
        breaker: model.breaker.active ? model.breaker.phase : model.breakerTravel,
        breakerAge: model.breaker.age, breakerCars: model.breaker.cars.filter((car) => car.active).length,
        space: model.space.active ? model.space.phase : undefined,
        spaceAge: model.space.phaseTime, spaceEnemies: model.space.enemies.filter((enemy) => enemy.active).length,
        feature: model.roadFeature?.kind,
      };
    };
    window.__mediaSelect = (level) => {
      const click = (selector) => {
        const element = document.querySelector(selector);
        if (!element) throw new Error(`Missing ${selector}`);
        element.click();
      };
      if (document.querySelector('#game').dataset.demo === 'true') {
        window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }));
      }
      if (document.querySelector('#game').dataset.menu !== 'true') {
        throw new Error('The demo did not return to the menu');
      }
      click('#play');
      click(`#level-options button[data-level="${level}"]`);
      click('#level-preview-demo');
      if (window.__mediaView) window.__mediaView.setCameraView(1);
    };
    window.__mediaLabel = (text, world) => {
      let label = document.querySelector('#capture-label');
      if (!label) {
        label = document.createElement('div');
        label.id = 'capture-label';
        label.setAttribute('aria-hidden', 'true');
        document.querySelector('#game').append(label);
      }
      label.style.cssText = 'position:absolute;z-index:12;top:53px;left:50%;transform:translateX(-50%);display:flex;flex-direction:column;align-items:center;gap:3px;pointer-events:none;white-space:nowrap;font:900 16px/1.2 system-ui,sans-serif;letter-spacing:.08em;color:#fff;text-align:center;text-shadow:0 2px 3px #071326,0 0 8px #071326;background:#08182cd9;border:1px solid #4f89a8;border-radius:8px;padding:6px 13px;';
      label.replaceChildren();
      const title = document.createElement('span');
      title.textContent = text;
      const subtitle = document.createElement('span');
      subtitle.textContent = world;
      subtitle.style.cssText = 'font-size:11px;font-weight:750;color:#8ee8ff;letter-spacing:.14em';
      label.append(title, subtitle);
    };
    window.__mediaAdvance = (options) => {
      const model = window.__mediaModel;
      if (!model || model.status !== 'playing' || !model.demo) throw new Error('Demo is not running');
      let steps = 0;
      let saw = '';
      let previousWorld = model.distance - config.CONFIG.playerZ;
      const state = () => ({
        world: model.distance - config.CONFIG.playerZ,
        environment: model.environment,
        breaker: model.breaker.active ? model.breaker.phase : model.breakerTravel,
        breakerAge: model.breaker.age,
        breakerCars: model.breaker.cars.filter((car) => car.active).length,
        space: model.space.active ? model.space.phase : undefined,
        spaceAge: model.space.phaseTime,
        spaceEnemies: model.space.enemies.filter((enemy) => enemy.active).length,
      });
      const ready = (s) => {
        if (options.goal === 'world') return s.world >= options.at;
        if (options.goal === 'sci-fi') return s.environment === 'sci-fi' && s.world > 125 && !s.breaker && !s.space;
        if (options.goal === 'sci-fi-clear') return s.environment === 'sci-fi' && s.world >= options.at;
        if (options.goal === 'breaker') return s.breaker === 'playing' && s.breakerAge >= 3 && s.breakerCars >= 3;
        if (options.goal === 'space') return s.space === 'battle' && s.spaceAge >= 2 && s.spaceEnemies >= 3;
        if (options.goal === 'mini-end') return !s.breaker && !s.space && s.world > previousWorld + 1;
        if (options.goal === 'seconds') return steps >= options.at / 0.05;
        throw new Error(`Unknown goal ${options.goal}`);
      };
      for (; steps < (options.maxSteps || 10000); steps++) {
        const before = state();
        if (ready(before)) break;
        const controls = window.__mediaDemo(model);
        if (options.routeSciFi && !before.breaker && !before.space && before.environment === 'real') {
          const junction = config.junctionSchedule(model.level).find((item) =>
            item.branch === 'sci-fi' && item.at > before.world && item.at - before.world < 70);
          if (junction) {
            const target = junction.side * 5.5;
            const delta = target - model.playerX;
            controls.left = delta < -0.3;
            controls.right = delta > 0.3;
          }
        }
        model.events = [];
        window.__mediaStep.call(model, 0.05, controls, 0.05);
        if (model.status !== 'playing') break;
        const after = state();
        if (after.breaker && after.breaker !== saw) saw = after.breaker;
        if (after.space && after.space !== saw) saw = after.space;
        if (options.goal === 'mini-end' && (after.breaker || after.space)) previousWorld = after.world;
      }
      const final = state();
      return { ...window.__mediaState(), reached: ready(final), steps, saw };
    };
  });
  await page.waitForFunction(() => window.__mediaModel && window.__mediaView);
}

async function screenshot(page, file) {
  await page.screenshot({ path: path.join(output, file), animations: 'allow' });
}

async function select(page, level) {
  await page.evaluate((n) => window.__mediaSelect(n), level);
  await page.waitForFunction((n) => window.__mediaState()?.level === n &&
    window.__mediaState()?.demo && window.__mediaState()?.status === 'playing', level);
  await page.evaluate(() => { window.__mediaModel.events = []; });
}

async function label(page, level, world) {
  await page.evaluate(({ text, world }) => window.__mediaLabel(text, world), {
    text: `${String(level).padStart(2, '0')}/20  •  ${names[level - 1]}`,
    world,
  });
}

async function advance(page, options) {
  const state = await page.evaluate((opts) => window.__mediaAdvance(opts), options);
  if (!state.reached) throw new Error(`${options.goal} not reached for level ${state.level}: ${JSON.stringify(state)}`);
  await page.evaluate(() => new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve))));
  return state;
}

async function captureSciFi(page, level, entry, stem) {
  const sciFi = await advance(page, { goal: 'sci-fi', routeSciFi: true });
  const clear = await advance(page, { goal: 'sci-fi-clear', at: sciFi.world + 45, maxSteps: 2500 });
  entry.sciFi = clear;
  if (!dry) await screenshot(page, `${stem}-sci-fi.png`);
  if (!dry) await page.waitForTimeout(450);
}

async function main() {
  await fs.mkdir(output, { recursive: true });
  const browser = await chromium.launch({
    headless: true,
    executablePath: process.env.CHROME_PATH || '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
    args: ['--no-sandbox', '--disable-dev-shm-usage', '--disable-background-timer-throttling', '--disable-backgrounding-occluded-windows', '--disable-renderer-backgrounding', '--autoplay-policy=no-user-gesture-required'],
  });
  try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: 1 });
    await context.addCookies([{ name: 'turboVerseLiteProgress', value: '20', url: base }]);
    await installAudio(context);
    const page = await context.newPage();
    page.on('pageerror', (error) => errors.push(String(error)));
    await page.goto(base, { waitUntil: 'networkidle' });
    await page.bringToFront();
    if (await page.evaluate(() => document.visibilityState) !== 'visible') throw new Error('The game page is not visible');
    await install(page);
    await select(page, 1);
    await advance(page, { goal: 'world', at: 150 });
    await select(page, 2);
    await advance(page, { goal: 'sci-fi', routeSciFi: true });
    await select(page, 3);
    await advance(page, { goal: 'breaker', maxSteps: 3000 });
    await advance(page, { goal: 'mini-end', maxSteps: 3000 });
    await select(page, 4);
    await advance(page, { goal: 'space', maxSteps: 6500 });
    await advance(page, { goal: 'mini-end', maxSteps: 3000 });
    console.log('Dry-run: real, sci-fi, Tunnel Breaker and Space Battle all reached.');
    await select(page, 1);
    const silentVideo = path.join(output, 'turbo-verse-lite-demo-all-20-levels-silent.webm');
    const audioFile = path.join(path.dirname(__filename), 'demo-game-audio.webm');
    if (!dry) {
      await page.evaluate(() => window.__mediaAudioStart());
      await page.screencast.start({
        path: silentVideo,
        size: { width: 1280, height: 720 }, fps: 30, quality: 95,
      });
    }
    try {
      for (let level = 1; level <= 20; level++) {
        if (level !== 1) await select(page, level);
        const stem = `level-${String(level).padStart(2, '0')}`;
        const entry = { level, name: names[level - 1] };
        results.push(entry);
        await label(page, level, 'DEMO • AUTOPILOT • REAL WORLD');
        const real = await advance(page, { goal: 'world', at: 150 });
        entry.real = real;
        if (!dry) await screenshot(page, `${stem}-real.png`);
        if (!dry) await page.waitForTimeout(450);
        if (level >= 3 && (level - 3) % 4 === 0) {
          await label(page, level, 'DEMO • TUNNEL BREAKER • MINI-GAME');
          const breaker = await advance(page, { goal: 'breaker', maxSteps: 3000 });
          entry.breaker = breaker;
          if (!dry) await screenshot(page, `${stem}-tunnel-breaker.png`);
          if (!dry) await page.waitForTimeout(1100);
          await advance(page, { goal: 'mini-end', maxSteps: 3000 });
        }
        if (level % 4 === 0) {
          await label(page, level, 'DEMO • SCI-FI • SPACE LAUNCH');
          await captureSciFi(page, level, entry, stem);
          await label(page, level, 'DEMO • SPACE BATTLE • MINI-GAME');
          const space = await advance(page, { goal: 'space', maxSteps: 6500 });
          entry.space = space;
          if (!dry) await screenshot(page, `${stem}-space-battle.png`);
          if (!dry) await page.waitForTimeout(1100);
          await advance(page, { goal: 'mini-end', maxSteps: 3000 });
        } else {
          await label(page, level, 'DEMO • AUTOPILOT • SCI-FI WORLD');
          await captureSciFi(page, level, entry, stem);
        }
        entry.screenshots = [`${stem}-real.png`, `${stem}-sci-fi.png`];
        if (entry.breaker) entry.screenshots.push(`${stem}-tunnel-breaker.png`);
        if (entry.space) entry.screenshots.push(`${stem}-space-battle.png`);
        console.log(`Level ${level}: real ${entry.real.world}, sci-fi ${entry.sciFi.world}, ${entry.breaker ? 'Tunnel Breaker' : entry.space ? 'Space Battle' : 'road'}`);
      }
      if (!dry) await page.waitForTimeout(350);
    } finally {
      if (!dry) {
        await page.screencast.stop();
        const audio = await page.evaluate(() => window.__mediaAudioStop());
        if (!audio) throw new Error('The game audio capture was empty');
        await fs.writeFile(audioFile, Buffer.from(audio, 'base64'));
        const video = path.join(output, 'turbo-verse-lite-demo-all-20-levels.webm');
        const muxed = path.join(output, 'turbo-verse-lite-demo-all-20-levels-muxed.webm');
        execFileSync('ffmpeg', ['-v', 'error', '-i', silentVideo, '-i', audioFile, '-map', '0:v', '-map', '1:a', '-c', 'copy', '-shortest', '-y', muxed]);
        await fs.rename(muxed, video);
        await fs.unlink(silentVideo);
      }
    }
    if (errors.length) throw new Error(`Browser errors: ${errors.join('\n')}`);
    const manifest = { game: 'TURBO VERSE LITE', levels: results, screenshots: 50, video: 'turbo-verse-lite-demo-all-20-levels.webm', script: 'record-demo.cjs', method: 'Actual demo controls and game simulation, with time skipped between selected scenes; every screenshot is a real rendered game frame. The video is a short montage, not full-length races, with captured in-game audio.' };
    if (!dry) await fs.writeFile(path.join(output, 'manifest.json'), `${JSON.stringify(manifest, null, 2)}\n`);
  } finally {
    await browser.close();
  }
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
