import {
  Color,
  Group,
  Matrix4,
  Mesh,
  MeshBasicMaterial,
  PerspectiveCamera,
  PlaneGeometry,
  Scene,
  WebGLRenderTarget,
} from 'three';
import { CONFIG, LEVELS } from '../config/game.ts';
import { GameView } from '../core/view.ts';
import { GameModel } from '../game/model.ts';
import { demoControls } from '../game/demo.ts';
import { formatRaceClock, formatScore } from '../game/time-bonus.ts';
import { getHazard } from '../ui/hazard.ts';
import { iconUrl } from '../ui/icons.ts';
import { readUnlocked, unlockLevel } from '../ui/progress.ts';
import { NativeAudio } from './audio.ts';
import { NativeComfort } from './comfort.ts';
import { NativeInstruments } from './instruments.ts';
import { nativePerformance, sampleNativePerformance } from './performance.ts';
import {
  cycleNativeSetting,
  DEFAULT_NATIVE_SETTINGS,
  NATIVE_SETTINGS_KEY,
  nativeRecenterYaw,
  nativeCenteredMatrix,
  nativeRaceHudMatrix,
  nativeRefreshRates,
  nativeRefreshTarget,
  readNativeSettings,
  type NativeSettings,
} from './settings.ts';
import {
  nativeButtons,
  nativeControls,
  nativeHaptics,
  nativeLevelPage,
  nativeMenuAnchor,
  clearNativeEvents,
  readNativeScores,
  recordNativeScore,
  type NativeAction,
  type NativeButton,
  type NativeScore,
  type NativeScreen,
  type PlayMode,
} from './state.ts';
import { NativeUI, type NativeHud } from './ui.ts';

const viewport = document.querySelector<HTMLElement>('#viewport');
if (!viewport) throw new Error('The native game viewport is missing.');

const model = new GameModel();
const view = new GameView(viewport, true, true);
view.setQuality('high', false);
const renderer = view.renderer;
renderer.info.autoReset = false;
renderer.xr.setReferenceSpaceType('local');
const nativeCamera = new PerspectiveCamera(70, 1, 0.1, 650);
const rig = new Group();
rig.add(nativeCamera);
const hudScene = new Scene();
const screenScene = new Scene();
screenScene.background = new Color(0x030914);
const ui = new NativeUI();
hudScene.add(ui.panel);
const comfort = new NativeComfort();
hudScene.add(comfort.panel);
let screenTarget = new WebGLRenderTarget(1920, 1080, { depthBuffer: true });
const screen = new Mesh(
  new PlaneGeometry(4.2, 2.3625),
  new MeshBasicMaterial({ map: screenTarget.texture, toneMapped: true }),
);
screen.position.set(0, 0.12, -3);
screenScene.add(screen);
const instruments = new NativeInstruments();
hudScene.add(instruments.group);
const audio = new NativeAudio();

let mode: PlayMode = 'classic';
let screenState: NativeScreen = 'home';
let page = 0;
let unlocked = 1;
let scores: NativeScore[] = [];
let settings: NativeSettings = { ...DEFAULT_NATIVE_SETTINGS };
let settingsPage = 0;
let settingsReturn: 'home' | 'pause' = 'home';
let recenterYaw = 0;
let recenteredAt = -Infinity;
let refreshMessage = '';
let refreshAttempt = 0;
let lastRefreshAttempt = 0;
let session: XRSession | undefined;
let held = new Set<string>();
let selected = 0;
let menuRepeat = 0;
let last = 0;
let buttons: NativeButton[] = [];
let hovered: NativeButton | undefined;
let menuAnchor: Matrix4 | undefined;
let centerAnchor: Matrix4 | undefined;
let recenterPending = false;
let allowAllLevels = false;
let selectedLevel = 1;
const preparedLevels = new Set<number>();
let loadingLevel = 1;
let loadingProgress = 0;
let notice: { title: string; image: string; until: number } | undefined;
let previousScreen: NativeScreen = 'home';
const framePerformance = nativePerformance();
let previousScale = 1;
let worldDirty = true;
let screenDirty = true;
let lastVisualUpdate = 0;
let appliedGraphics: NativeSettings['graphics'] | undefined;
let appliedCamera: NativeSettings['camera'] | undefined;
let debugStats:
  | { calls: number; triangles: number; geometries: number; textures: number }
  | undefined;
let sessionRequested = false;
let sessionError = '';
let uiHud: NativeHud = {
  screen: screenState,
  mode,
  environment: model.environment,
  level: model.level,
  score: 0,
  time: formatRaceClock(CONFIG.duration),
  title: '',
  detail: '',
  warning: '',
  warningDetail: '',
  warningIcon: '',
  warningKind: '',
  notice: '',
  noticeImage: '',
  unlocked,
  page,
  scores,
  controlsHint: '',
  allowAll: false,
};

try {
  unlocked = readUnlocked(
    localStorage.getItem('turboVerseVRProgress') ?? undefined,
  );
  if (localStorage.getItem('turboVerseVRMode') === 'immersive')
    mode = 'immersive';
  scores = readNativeScores(localStorage.getItem('turboVerseVRScores'));
  settings = readNativeSettings(localStorage.getItem(NATIVE_SETTINGS_KEY));
  if (
    !localStorage.getItem(NATIVE_SETTINGS_KEY) &&
    localStorage.getItem('turboVerseVRMuted') === 'true'
  ) {
    settings.music = 0;
    settings.effects = 0;
  }
} catch (error) {
  console.warn('Native progress could not be read:', error);
}

function applySettings(): void {
  model.accelerationAssist = settings.acceleration;
  model.steerAssist = settings.steering;
  audio.setMusicVolume(settings.music);
  audio.setEffectsVolume(settings.effects);
  if (settings.graphics !== appliedGraphics) {
    appliedGraphics = settings.graphics;
    const position = view.camera.position.clone();
    const quaternion = view.camera.quaternion.clone();
    const fov = view.camera.fov;
    view.setQuality(
      settings.graphics === 'performance'
        ? 'low'
        : settings.graphics === 'high'
          ? 'high'
          : 'medium',
      false,
    );
    if (screenState !== 'race') {
      view.camera.position.copy(position);
      view.camera.quaternion.copy(quaternion);
      view.camera.fov = fov;
      view.camera.updateProjectionMatrix();
    }
    worldDirty = true;
    screenDirty = true;
  }
  if (settings.camera !== appliedCamera && screenState === 'race') {
    appliedCamera = settings.camera;
    view.setCameraView(mode === 'classic' ? 0 : settings.camera);
  }
  const width =
    settings.graphics === 'performance'
      ? 1280
      : settings.graphics === 'balanced'
        ? 1600
        : 1920;
  const height =
    settings.graphics === 'performance'
      ? 720
      : settings.graphics === 'balanced'
        ? 900
        : 1080;
  if (screenTarget.width !== width || screenTarget.height !== height) {
    screenTarget.dispose();
    screenTarget = new WebGLRenderTarget(width, height, { depthBuffer: true });
    screen.material.map = screenTarget.texture;
    screen.material.needsUpdate = true;
  }
}

function applyRefresh(): void {
  if (!session || typeof session.updateTargetFrameRate !== 'function') return;
  const rates = nativeRefreshRates(
    session.supportedFrameRates ? [...session.supportedFrameRates] : undefined,
  );
  const target = nativeRefreshTarget(settings.refresh, rates);
  if (target !== settings.refresh)
    refreshMessage = `Using ${target} Hz; ${settings.refresh} Hz unavailable`;
  void session
    .updateTargetFrameRate(target)
    .then(() => {
      if (target === settings.refresh) refreshMessage = '';
    })
    .catch((error: unknown) => {
      const fallback = (rates.length ? rates : [90, 72]).filter(
        (rate) => rate < target,
      );
      const retry = fallback.sort((a, b) => b - a)[0];
      if (retry) {
        void session
          ?.updateTargetFrameRate(retry)
          .then(() => {
            refreshMessage = '';
          })
          .catch((fallbackError: unknown) => {
            refreshMessage = 'Refresh unavailable; using the headset default';
            console.warn(
              'Quest refresh rate could not be changed:',
              fallbackError,
            );
          });
      } else {
        refreshMessage = 'Refresh unavailable; using the headset default';
        console.warn('Quest refresh rate could not be changed:', error);
      }
    });
}

function save(): void {
  try {
    localStorage.setItem('turboVerseVRProgress', String(unlocked));
    localStorage.setItem('turboVerseVRMode', mode);
    localStorage.setItem('turboVerseVRScores', JSON.stringify(scores));
    localStorage.setItem(
      NATIVE_SETTINGS_KEY,
      JSON.stringify({ ...settings, questPreferencesVersion: 2 }),
    );
  } catch (error) {
    console.warn('Native progress could not be saved:', error);
  }
}

function applyMode(next: PlayMode): void {
  mode = next;
  ui.setMode(mode);
  worldDirty = true;
  screenDirty = true;
  view.setCameraView(mode === 'classic' ? 0 : settings.camera);
  save();
}

function recenter(): void {
  recenterPending = true;
  recenteredAt = performance.now();
}

function cycleCamera(): void {
  if (mode === 'classic') return;
  settings = cycleNativeSetting(settings, 'camera');
  if (screenState === 'race') {
    appliedCamera = settings.camera;
    view.setCameraView(settings.camera);
  }
  save();
}

function home(): void {
  model.exit();
  model.demo = false;
  screenState = 'home';
  selected = 0;
  audio.setPlaying(false);
  worldDirty = true;
  screenDirty = true;
}

async function race(level?: number, demo = false): Promise<void> {
  sessionError = '';
  const target =
    level ??
    (model.status === 'complete' && model.level < LEVELS.length
      ? model.level + 1
      : model.status === 'over'
        ? model.level
        : 1);
  if (!preparedLevels.has(target)) {
    const started = performance.now();
    loadingLevel = target;
    loadingProgress = 0;
    screenState = 'loading';
    await new Promise((resolve) => window.setTimeout(resolve, 32));
    try {
      await view.prewarmLevel(target, (value) => {
        loadingProgress = value;
      });
      await new Promise((resolve) =>
        window.setTimeout(
          resolve,
          Math.max(0, 350 - (performance.now() - started)),
        ),
      );
      preparedLevels.add(target);
    } catch (error) {
      console.error('Quest level preparation failed:', error);
      sessionError = 'LEVEL PREPARATION FAILED';
      screenState = 'level-preview';
      selectedLevel = target;
      return;
    }
  }
  audio.unlock();
  if (level !== undefined) model.startLevel(level);
  else if (model.status === 'over') model.retryLevel();
  else if (model.status === 'complete' && model.level < LEVELS.length)
    model.nextLevel();
  else model.start();
  model.demo = demo;
  audio.setLevel(model.level);
  audio.setPlaying(true);
  appliedCamera = settings.camera;
  view.setCameraView(mode === 'classic' ? 0 : settings.camera);
  screenState = 'race';
  worldDirty = true;
  screenDirty = true;
  selected = 0;
}

function action(action: NativeAction): void {
  if (action === 'classic' || action === 'immersive') applyMode(action);
  else if (action === 'race') {
    if (screenState === 'home') {
      page = nativeLevelPage(allowAllLevels ? selectedLevel : unlocked);
      screenState = 'levels';
      selected = 0;
    } else void race();
  } else if (action === 'levels') {
    page = nativeLevelPage(allowAllLevels ? selectedLevel : unlocked);
    screenState = 'levels';
    selected = 0;
  } else if (action === 'unlock-levels') {
    allowAllLevels = !allowAllLevels;
    if (!allowAllLevels) page = Math.min(page, nativeLevelPage(unlocked));
  } else if (action === 'preview-back') {
    screenState = 'levels';
    selected = 0;
  } else if (action === 'preview-race') {
    void race(selectedLevel);
  } else if (action === 'preview-demo') {
    void race(selectedLevel, true);
  } else if (action === 'settings' || action === 'scores') {
    screenState = action;
    selected = 0;
    if (action === 'settings') {
      settingsPage = 0;
      settingsReturn = model.status === 'playing' ? 'pause' : 'home';
    }
  } else if (action === 'assist') {
    settings = cycleNativeSetting(settings, 'acceleration');
    applySettings();
    save();
  } else if (
    action === 'steering' ||
    action === 'handedness' ||
    action === 'comfort' ||
    action === 'haptics' ||
    action === 'music' ||
    action === 'effects' ||
    action === 'graphics'
  ) {
    settings = cycleNativeSetting(settings, action);
    applySettings();
    save();
  } else if (action === 'recenter') {
    recenter();
  } else if (action === 'refresh') {
    const rates = nativeRefreshRates(
      session?.supportedFrameRates
        ? [...session.supportedFrameRates]
        : undefined,
    );
    if (rates.length < 2) {
      refreshMessage = 'Only one refresh rate is available';
      return;
    }
    const index = rates.indexOf(settings.refresh);
    settings.refresh = rates[(index + 1) % rates.length]!;
    applyRefresh();
    save();
  } else if (action === 'reset-settings') {
    settings = { ...DEFAULT_NATIVE_SETTINGS };
    recenterYaw = 0;
    applySettings();
    applyRefresh();
    save();
  } else if (action === 'settings-next') {
    settingsPage = settingsPage === 0 ? 1 : 0;
    selected = 0;
  } else if (action === 'resume') {
    appliedCamera = settings.camera;
    view.setCameraView(mode === 'classic' ? 0 : settings.camera);
    screenState = 'race';
    audio.setPlaying(true);
  } else if (action === 'home') {
    if (
      screenState === 'levels' ||
      screenState === 'settings' ||
      screenState === 'scores'
    ) {
      screenState = screenState === 'settings' ? settingsReturn : 'home';
      selected = 0;
    } else home();
  } else if (action === 'previous' || action === 'next') {
    page = Math.max(0, Math.min(3, page + (action === 'previous' ? -1 : 1)));
    selected = 0;
  } else if (action === 'camera') cycleCamera();
  else if (action.startsWith('level:')) {
    const level = Number(action.slice(6));
    if (allowAllLevels || level <= unlocked) {
      selectedLevel = level;
      screenState = 'level-preview';
      selected = 0;
    }
  }
}

function updateButtons(): void {
  buttons =
    screenState === 'race'
      ? []
      : nativeButtons(
          screenState,
          mode,
          screenState === 'settings' ? settingsPage : page,
          allowAllLevels ? LEVELS.length : unlocked,
          model.status === 'over'
            ? 'retry'
            : model.level < LEVELS.length
              ? 'next'
              : 'restart',
          settings,
          allowAllLevels,
        );
  selected = Math.max(0, Math.min(selected, Math.max(0, buttons.length - 1)));
  if (buttons[selected]?.disabled)
    selected = buttons.findIndex((button) => !button.disabled);
}

function hud(): NativeHud {
  let title = 'READY TO RACE?';
  let detail = '20 levels | 3 minutes | Classic Arcade or Immersive VR';
  if (screenState === 'levels') {
    title = `LEVEL SELECT - ${page + 1} / 4`;
    detail = allowAllLevels
      ? 'ALL LEVELS ENABLED | B / Y TO LOCK AGAIN'
      : 'B / Y ENABLES ALL LEVELS | A / X OPENS PREVIEW';
  } else if (screenState === 'level-preview') {
    title = `LEVEL ${selectedLevel} • ${LEVELS[selectedLevel - 1]?.name ?? ''}`;
    detail = 'RACE TO PLAY | PREVIEW RUNS ONE AUTOPILOT LAP';
  } else if (screenState === 'loading') {
    title = `PREPARING LEVEL ${loadingLevel}`;
    detail = 'COMPILING GRAPHICS AND TRACK - PLEASE WAIT';
  } else if (screenState === 'settings') {
    title = 'QUEST SETTINGS';
    detail =
      performance.now() - recenteredAt < 2500
        ? 'VIEW RECENTERED'
        : refreshMessage && settingsPage === 1
          ? refreshMessage
          : settingsPage === 0
            ? 'CONTROLS & COMFORT - 1 / 2'
            : 'AUDIO & DISPLAY - 2 / 2';
  } else if (screenState === 'scores') {
    title = 'LEADERBOARD';
    detail = 'Best runs saved on this headset.';
  } else if (screenState === 'pause') {
    title = 'PAUSED';
    detail = 'POINT + TRIGGER / A / X SELECTS | MENU RESUMES';
  } else if (screenState === 'result') {
    title =
      model.status === 'over'
        ? 'GAME OVER'
        : model.level === LEVELS.length
          ? 'CAMPAIGN COMPLETE'
          : 'LEVEL COMPLETE';
    detail = `SCORE ${formatScore(model.displayedScore)} | LEVEL ${model.level} / ${LEVELS.length}`;
  }
  if (sessionError) detail = sessionError;
  const hazard = getHazard(model);
  const steering = settings.handedness === 'right' ? 'LEFT' : 'RIGHT';
  const brake = settings.handedness === 'right' ? 'RIGHT' : 'LEFT';
  return {
    screen: screenState,
    mode,
    environment: model.environment,
    level: model.level,
    score: model.score,
    time: formatRaceClock(Math.max(0, CONFIG.duration - model.realElapsed)),
    title,
    detail,
    warning: hazard?.title ?? '',
    warningDetail: hazard?.detail ?? '',
    warningIcon: hazard?.icon ?? '',
    warningKind: hazard?.kind ?? '',
    notice: notice && performance.now() < notice.until ? notice.title : '',
    noticeImage: notice && performance.now() < notice.until ? notice.image : '',
    unlocked,
    page,
    scores,
    selectedLevel,
    allowAll: allowAllLevels,
    loadingLevel,
    loadingProgress,
    controlsHint: `${steering} STICK STEER | ${steering} TRIGGER GAS | ${brake} TRIGGER BRAKE | A/X FIRE | B/Y CAMERA`,
  };
}

function moveMenu(amount: number): void {
  const enabled = buttons
    .map((button, index) => (!button.disabled ? index : -1))
    .filter((index) => index >= 0);
  if (!enabled.length) return;
  const index = enabled.indexOf(selected);
  selected =
    enabled[(index + amount + enabled.length) % enabled.length] ?? enabled[0]!;
}

function tick(now: number, frame?: XRFrame): void {
  const dt = Math.min(0.05, last ? (now - last) / 1000 : 1 / 90);
  const wallDt = last ? Math.max(0, (now - last) / 1000) : dt;
  last = now;
  const input = nativeControls(
    session ? [...session.inputSources] : [],
    held,
    settings.handedness,
  );
  held = input.held;
  if (screenState === 'race' && model.status === 'playing') {
    model.step(dt, model.demo ? demoControls(model) : input.controls, wallDt);
    if (model.events.includes('complete')) {
      if (model.demo) {
        model.exit();
        screenState = 'level-preview';
      } else {
        unlocked = unlockLevel(unlocked, model.level);
        scores = recordNativeScore(scores, model.score, model.level);
        save();
        screenState = 'result';
      }
      audio.setPlaying(false);
    }
    if (model.showGameOver) {
      if (model.demo) {
        model.exit();
        screenState = 'level-preview';
      } else if (screenState !== 'result') {
        scores = recordNativeScore(scores, model.score, model.level);
        save();
        screenState = 'result';
      }
      audio.setPlaying(false);
    }
  } else if (screenState !== 'pause') {
    model.step(dt, input.controls, 0);
    if (screenState === 'race' && model.showGameOver) {
      scores = recordNativeScore(scores, model.score, model.level);
      save();
      screenState = 'result';
      audio.setPlaying(false);
    }
  }
  if (input.edges.has('left:menu') || input.edges.has('right:menu')) {
    if (screenState === 'race') {
      if (model.events.includes('pickup') && model.lastPickup) {
        const pickup = model.lastPickup;
        const image = iconUrl(pickup.kind, model.environment, pickup.ammoKind);
        if (image)
          notice = {
            title: pickup.kind.toUpperCase(),
            image,
            until: performance.now() + 3000,
          };
      }
      screenState = 'pause';
      audio.setPlaying(false);
    } else if (screenState === 'pause') {
      screenState = 'race';
      audio.setPlaying(true);
    }
  }
  if (
    screenState === 'race' &&
    !model.demo &&
    (input.edges.has('left:camera') || input.edges.has('right:camera'))
  )
    cycleCamera();
  if (
    screenState === 'race' &&
    model.demo &&
    (input.edges.has('left:camera') || input.edges.has('right:camera'))
  ) {
    model.exit();
    screenState = 'level-preview';
    audio.setPlaying(false);
  }
  updateButtons();
  if (
    screenState !== 'race' &&
    screenState !== 'loading' &&
    input.menu &&
    now - menuRepeat > 260
  ) {
    moveMenu(input.menu);
    menuRepeat = now;
  } else if (!input.menu) menuRepeat = 0;
  if (screenState === 'race') {
    if (model.events.includes('shoot')) {
      audio.play('shoot');
      if (settings.haptics && session)
        nativeHaptics([...session.inputSources], 0.15, 35);
    }
    if (model.events.includes('enemy')) {
      audio.play('enemy');
      if (settings.haptics && session)
        nativeHaptics([...session.inputSources], 0.3, 60);
    }
    if (
      model.events.includes('crash') ||
      model.events.includes('breaker-miss')
    ) {
      audio.play('crash');
      if (settings.haptics && session)
        nativeHaptics([...session.inputSources], 0.65, 110);
    }
    if (
      model.events.includes('pickup') ||
      model.events.includes('breaker-row')
    ) {
      audio.play('pickup');
      if (settings.haptics && session)
        nativeHaptics([...session.inputSources], 0.25, 50);
    }
  }
  if (view.environment !== model.environment)
    view.setEnvironment(model.environment, model.events.includes('world'));
  if (previousScreen === 'race' && screenState !== 'race') {
    worldDirty = true;
    screenDirty = true;
  }
  const visualDue =
    screenState !== 'race' ||
    previousScale > 0.95 ||
    now - lastVisualUpdate >= 1000 / 60;
  if (
    worldDirty ||
    (visualDue && screenState === 'race') ||
    (model.status === 'over' && !model.showGameOver)
  ) {
    view.update(model, dt);
    lastVisualUpdate = now;
    worldDirty = false;
    screenDirty = true;
  }
  if (mode === 'immersive' && screenState === 'race') {
    rig.position.copy(view.camera.position);
    rig.quaternion.copy(view.camera.quaternion);
    rig.rotateY(recenterYaw);
  } else {
    rig.position.set(0, 0, 0);
    rig.quaternion.identity();
  }
  rig.updateMatrixWorld(true);
  if (session && frame) {
    renderer.info.reset();
    if (
      session.visibilityState === 'visible' &&
      refreshAttempt < 3 &&
      performance.now() - lastRefreshAttempt > 1000
    ) {
      refreshAttempt++;
      lastRefreshAttempt = performance.now();
      applyRefresh();
    }
    renderer.xr.updateCamera(nativeCamera);
    if (recenterPending || !centerAnchor) {
      centerAnchor = nativeCenteredMatrix(nativeCamera.matrix);
      menuAnchor = centerAnchor.clone();
      const q = nativeCamera.quaternion;
      recenterYaw = nativeRecenterYaw(q.x, q.y, q.z, q.w);
      recenterPending = false;
      screenDirty = true;
    }
    menuAnchor = nativeMenuAnchor(
      menuAnchor,
      previousScreen,
      screenState,
      centerAnchor,
    );
    const levelCamera = nativeCenteredMatrix(nativeCamera.matrixWorld);
    const raceHud = nativeRaceHudMatrix(mode, centerAnchor, rig.matrixWorld);
    ui.panel.position.set(0, 0.15, mode === 'classic' ? -2.3 : -1.75);
    ui.panel.quaternion.identity();
    ui.panel.applyMatrix4(menuAnchor ?? raceHud);
    ui.panel.updateMatrixWorld(true);
    screen.position.set(0, 0.12, -3);
    screen.quaternion.identity();
    screen.applyMatrix4(menuAnchor ?? centerAnchor ?? levelCamera);
    instruments.group.position.set(0, 0, 0);
    instruments.group.quaternion.identity();
    instruments.group.applyMatrix4(raceHud);
    comfort.panel.position.set(0, 0, -0.75);
    comfort.panel.quaternion.identity();
    comfort.panel.applyMatrix4(levelCamera);
    comfort.update(
      mode === 'immersive' && screenState === 'race' && settings.comfort,
      model.speedMultiplier,
      model.turboPower,
      model.space.active,
    );
    instruments.update(
      screenState === 'race',
      mode === 'immersive' &&
        settings.camera === 2 &&
        !model.space.active &&
        !model.breaker.active &&
        !model.breakerTravel,
      model.effectiveSpeedMultiplier,
      model.damage,
      model.fireMultiplier,
      model.fireBoosts,
      model.firePowerLocked,
      model.steering,
      model.environment,
    );
    if (screenState !== 'race' && screenState !== 'loading') {
      hovered = buttons[selected];
      ui.setHover(hovered);
      if (input.edges.has('left:a') || input.edges.has('right:a')) {
        const button = hovered;
        if (button && !button.disabled) action(button.action);
      }
      if (input.edges.has('left:camera') || input.edges.has('right:camera')) {
        if (screenState === 'levels') action('unlock-levels');
        else if (screenState === 'home') {
          allowAllLevels = true;
          action('levels');
        } else if (screenState === 'level-preview') action('preview-back');
        else if (screenState === 'pause') action('resume');
        else action('home');
      }
    } else ui.setHover(undefined);
    renderer.autoClear = true;
    if (mode === 'classic' || screenState !== 'race') {
      if (screenDirty || (screenState === 'race' && visualDue)) {
        view.renderNative(nativeCamera, screenTarget);
        screenDirty = false;
      }
      renderer.render(screenScene, nativeCamera);
    } else view.renderNative(nativeCamera);
    renderer.autoClear = false;
    renderer.clearDepth();
    uiHud = hud();
    ui.draw(uiHud, buttons);
    renderer.render(hudScene, nativeCamera);
    renderer.autoClear = true;
    debugStats = {
      calls: renderer.info.render.calls,
      triangles: renderer.info.render.triangles,
      geometries: renderer.info.memory.geometries,
      textures: renderer.info.memory.textures,
    };
    if (screenState === 'race') {
      const scale = sampleNativePerformance(
        framePerformance,
        wallDt,
        session.frameRate ?? settings.refresh,
      );
      if (Math.abs(scale - previousScale) > 0.001) {
        previousScale = scale;
        view.setNativeResolutionScale(scale);
      }
    }
  }
  previousScreen = screenState;
  clearNativeEvents(model);
}

async function enter(): Promise<void> {
  if (session || sessionRequested || !navigator.xr) return;
  sessionRequested = true;
  try {
    const next = await navigator.xr.requestSession('immersive-vr', {
      optionalFeatures: ['local-floor'],
    });
    await renderer.xr.setSession(next);
    session = next;
    renderer.xr.getReferenceSpace()?.addEventListener('reset', recenter);
    refreshAttempt = 0;
    lastRefreshAttempt = 0;
    applyRefresh();
    session.addEventListener('end', () => {
      session = undefined;
      sessionRequested = false;
      held.clear();
      audio.setPlaying(false);
    });
    sessionError = '';
    const fallback = document.querySelector<HTMLElement>('#enter-xr');
    if (fallback) fallback.hidden = true;
  } catch (error) {
    sessionRequested = false;
    sessionError = 'Enter Immersive VR to continue';
    console.warn('Native XR session could not start:', error);
    if (import.meta.env.DEV && !document.querySelector('#enter-xr')) {
      const button = document.createElement('button');
      button.id = 'enter-xr';
      button.textContent = 'ENTER IMMERSIVE VR';
      button.style.position = 'fixed';
      button.style.top = '25px';
      button.style.left = '25px';
      button.addEventListener('click', () => void enter());
      document.body.append(button);
    }
  }
}

applyMode(mode);
applySettings();
if (
  import.meta.env.MODE === 'metavr' ||
  import.meta.env.MODE === 'native-dev'
) {
  Object.assign(window, {
    __turboQuestDebug: (
      command?: 'race' | 'home' | 'levels' | 'preview' | 'demo' | 'world' | `level:${number}` | 'world:real' | 'world:sci-fi',
    ) => {
      if (command === 'race' && screenState !== 'race') void race();
      if (command === 'home') home();
      if (command === 'levels') action('levels');
      if (command === 'preview') {
        selectedLevel = 1;
        screenState = 'level-preview';
      }
      if (command === 'demo') void race(selectedLevel, true);
      if (command?.startsWith('level:')) {
        const level = Number(command.slice(6));
        if (Number.isInteger(level) && level >= 1 && level <= LEVELS.length) {
          selectedLevel = level;
          void race(level, true);
        }
      }
      if (command === 'world') {
        model.environment = model.environment === 'real' ? 'sci-fi' : 'real';
        view.setEnvironment(model.environment, true);
        worldDirty = true;
      }
      if (command === 'world:real' || command === 'world:sci-fi') {
        model.environment = command === 'world:real' ? 'real' : 'sci-fi';
        view.setEnvironment(model.environment, true);
        worldDirty = true;
      }
      return {
        ...debugStats,
        mode,
        screen: screenState,
        environment: model.environment,
        level: model.level,
        distance: model.distance,
        nativeFar: nativeCamera.far,
        graphics: settings.graphics,
        refresh: settings.refresh,
        scale: previousScale,
        foveation: renderer.xr.getFoveation(),
        camera: settings.camera,
        selectedLevel,
        allowAll: allowAllLevels,
        supportedRefreshRates: session?.supportedFrameRates
          ? [...session.supportedFrameRates]
          : [],
        actualRefresh: session?.frameRate ?? null,
        visibility: session?.visibilityState ?? null,
        audio: audio.diagnostics(),
        groups: view.nativeDiagnostics(),
      };
    },
  });
}
renderer.setAnimationLoop(tick);
if (navigator.xr) void enter();
else {
  window.addEventListener('load', () => void enter(), { once: true });
  window.setTimeout(() => void enter(), 100);
}
window.addEventListener(
  'pagehide',
  () => {
    renderer.setAnimationLoop(null);
    audio.dispose();
    ui.dispose();
    comfort.dispose();
    instruments.dispose();
    screenTarget.dispose();
    view.dispose();
  },
  { once: true },
);
