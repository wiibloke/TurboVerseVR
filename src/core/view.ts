import {
  ACESFilmicToneMapping,
  Color,
  CanvasTexture,
  DirectionalLight,
  Fog,
  HemisphereLight,
  Mesh,
  MeshBasicMaterial,
  MeshStandardMaterial,
  Object3D,
  PCFShadowMap,
  PerspectiveCamera,
  PMREMGenerator,
  Scene,
  SpotLight,
  Sprite,
  SpriteMaterial,
  SRGBColorSpace,
  Texture,
  WebGLRenderer,
} from 'three';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import {
  CONFIG,
  LEVEL_THEMES,
  splitHeading,
  splitProfile,
  roadCenter,
  roadPoint,
  type Environment,
  type LevelTheme,
} from '../config/game.ts';
import { GameModel } from '../game/model.ts';
import { Road } from '../environment/road.ts';
import { SciFiLandscape } from '../environment/scifi.ts';
import {
  alignCarHeadlights,
  createCar,
  setCarEnvironment,
  setCarLighting,
} from '../player/car.ts';
import { VisualEffects } from '../effects/visuals.ts';
import { headlightPoint, RoadHeadlights } from '../effects/headlights.ts';
import { renderQuality, type QualitySetting } from './quality.ts';
import {
  cameraFraming,
  type CameraView,
  cameraTracking,
  sunPosition,
} from './camera.ts';
import { headlightStrength, levelLighting } from './lighting.ts';
import {
  cloudTexture,
  glowTexture,
  sunTexture,
} from '../environment/textures.ts';

export class GameView {
  readonly renderer = new WebGLRenderer({
    antialias: true,
    powerPreference: 'high-performance',
  });
  readonly scene = new Scene();
  readonly camera = new PerspectiveCamera(55, 1, 0.1, 360);
  readonly road = new Road();
  readonly sciFi = new SciFiLandscape();
  readonly player = createCar();
  readonly enemies = Array.from({ length: CONFIG.enemyPool }, (_, index) => {
    const colors = [0x577dff, 0xba60f5, 0xffcf43];
    return createCar((index % 3) + 1, colors[index % 3] ?? 0x577dff);
  });
  environment: Environment = 'real';
  cameraView: CameraView = 0;
  private cameraMix = 0;
  private level = 0;
  private theme: LevelTheme = LEVEL_THEMES[0];
  private lighting = levelLighting(this.theme);
  private reflectionBase = 0.5;
  private readonly ambient = new HemisphereLight(0xb9e7ff, 0x26372b, 1.3);
  private readonly sun = new DirectionalLight(0xffedcf, 2.8);
  private readonly fill = new DirectionalLight(0x8ccfff, 0.8);
  private readonly headlights = [-1, 1].map((side) => ({
    side,
    light: new SpotLight(0xd8f4ff, 0, 52, Math.PI / 5, 0.75, 1.1),
    target: new Object3D(),
  }));
  private currentHeadlightStrength = 0;
  private readonly roadHeadlights = new RoadHeadlights();
  private readonly effects = new VisualEffects();
  private readonly reflectionGenerator = new PMREMGenerator(this.renderer);
  private readonly room = new RoomEnvironment();
  private readonly reflections = this.reflectionGenerator.fromScene(
    this.room,
    0.04,
  );
  private readonly observer: ResizeObserver | undefined;
  private playerFalling = false;
  private readonly skyCanvas = document.createElement('canvas');
  private readonly skyTexture = new CanvasTexture(this.skyCanvas);
  private readonly sunGlow = new Sprite(
    new SpriteMaterial({
      map: glowTexture(),
      color: 0xffd27d,
      transparent: true,
      opacity: 0.8,
      depthWrite: false,
      depthTest: false,
      fog: false,
      toneMapped: false,
    }),
  );
  private readonly sunCore = new Sprite(
    new SpriteMaterial({
      map: sunTexture(),
      color: 0xfff1bd,
      transparent: true,
      opacity: 1,
      depthWrite: false,
      depthTest: false,
      fog: false,
      toneMapped: false,
    }),
  );
  private readonly cloudMap = cloudTexture();
  private readonly clouds = Array.from(
    { length: 5 },
    () =>
      new Sprite(
        new SpriteMaterial({
          map: this.cloudMap,
          color: 0xffffff,
          transparent: true,
          opacity: 0.45,
          depthWrite: false,
          depthTest: false,
          fog: false,
        }),
      ),
  );
  private slowFrames = 0;
  private shadowsDisabled = false;
  private qualitySetting: QualitySetting = 'auto';
  private lowPower = false;
  private resolutionScale = 1;
  private shadowElapsed = 0;
  private staticRenderPending = true;

  constructor(private readonly viewport: HTMLElement) {
    this.skyCanvas.width = 512;
    this.skyCanvas.height = 256;
    this.skyTexture.colorSpace = SRGBColorSpace;
    this.player.group.visible = false;
    this.scene.background = new Color(0x173a51);
    this.scene.fog = new Fog(0x173a51, 100, 320);
    this.scene.environment = this.reflections.texture;
    this.scene.environmentIntensity = 0.8;
    this.scene.add(
      this.ambient,
      this.sun,
      this.fill,
      ...this.headlights.flatMap(({ light, target }) => [light, target]),
      this.roadHeadlights.group,
      this.road.group,
      this.sciFi.group,
      this.player.group,
      this.effects.group,
      this.sunGlow,
      this.sunCore,
      ...this.clouds,
    );
    this.sunGlow.scale.setScalar(48);
    this.sunCore.scale.setScalar(18);
    this.sunCore.renderOrder = 1;
    this.sun.position.set(-15, 25, 8);
    this.fill.position.set(15, 12, -12);
    this.sun.castShadow = true;
    this.sun.target.position.set(0, 0, -45);
    this.scene.add(this.sun.target);
    this.sun.shadow.mapSize.set(2048, 2048);
    this.sun.shadow.camera.left = -45;
    this.sun.shadow.camera.right = 45;
    this.sun.shadow.camera.top = 120;
    this.sun.shadow.camera.bottom = -45;
    this.sun.shadow.camera.far = 180;
    this.sun.shadow.camera.updateProjectionMatrix();
    this.sun.shadow.normalBias = 0.04;
    this.sun.shadow.bias = -0.0002;
    for (const { light, target } of this.headlights) light.target = target;
    for (const enemy of this.enemies) {
      enemy.group.visible = false;
      this.scene.add(enemy.group);
    }
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = PCFShadowMap;
    this.renderer.shadowMap.autoUpdate = false;
    this.renderer.shadowMap.needsUpdate = true;
    if (
      this.renderer.capabilities.maxTextureSize < 2048 ||
      (navigator.hardwareConcurrency ?? 4) < 4
    ) {
      this.shadowsDisabled = true;
      this.renderer.shadowMap.enabled = false;
      this.sun.castShadow = false;
    }
    this.renderer.toneMapping = ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.05;
    this.renderer.domElement.setAttribute('aria-hidden', 'true');
    viewport.append(this.renderer.domElement);
    this.camera.position.set(0, 16, 28);
    this.camera.lookAt(0, 1, -8);
    if (typeof ResizeObserver !== 'undefined') {
      this.observer = new ResizeObserver(this.resize);
      this.observer.observe(viewport);
    } else {
      window.addEventListener('resize', this.resize);
    }
    this.resize();
  }

  setEnvironment(
    environment: Environment,
    transition = false,
    reducedMotion = false,
  ): void {
    if (environment === this.environment) return;
    this.environment = environment;
    const sciFi = this.environment === 'sci-fi';
    this.road.setEnvironment(this.environment);
    setCarEnvironment(this.player, this.environment);
    for (const enemy of this.enemies)
      setCarEnvironment(enemy, this.environment);
    this.scene.background = new Color(sciFi ? 0x09172e : 0x173a51);
    this.scene.fog = new Fog(sciFi ? 0x09172e : 0x173a51, 100, 320);
    this.ambient.color.setHex(sciFi ? 0x8cafff : 0xb9e7ff);
    this.ambient.groundColor.setHex(sciFi ? 0x192644 : 0x42513f);
    this.sun.color.setHex(sciFi ? 0x72e5ff : 0xfff0c8);
    this.fill.color.setHex(sciFi ? 0x9e78ff : 0x8ccfff);
    this.applyTheme();
    if (transition) this.effects.switchWorld(environment, reducedMotion);
  }

  cycleCameraView(): CameraView {
    this.cameraView = ((this.cameraView + 1) % 3) as CameraView;
    return this.cameraView;
  }

  update(model: GameModel, dt: number): void {
    const target = this.cameraView / 2;
    const step = Math.min(1, Math.max(0, dt) * 3);
    this.cameraMix += (target - this.cameraMix) * step;
    if (Math.abs(target - this.cameraMix) < 0.002) this.cameraMix = target;
    const width = this.viewport.clientWidth;
    const height = this.viewport.clientHeight;
    if (
      width &&
      height &&
      Math.abs(this.camera.aspect - width / height) > 0.001
    )
      this.resize();
    if (dt > 0.035 && dt < 0.15) this.slowFrames++;
    else if (dt < 0.025) this.slowFrames = Math.max(0, this.slowFrames - 1);
    if (this.slowFrames > 45) {
      if (!this.shadowsDisabled) {
        this.shadowsDisabled = true;
        this.renderer.shadowMap.enabled = false;
        this.sun.castShadow = false;
      } else if (this.qualitySetting === 'auto' && this.resolutionScale > 0.6) {
        this.resolutionScale = Math.max(0.6, this.resolutionScale * 0.85);
        this.slowFrames = 20;
        this.resize();
      }
    }
    if (this.level !== model.level) {
      this.level = model.level;
      this.theme = this.road.setTheme(model.level);
      this.applyTheme();
    }
    this.road.update(
      model.distance,
      model.levelJumps,
      model.levelConfig.bend,
      model.levelPatches,
      model.realElapsed,
      model.levelObstacles,
      model.level,
      model.playerX,
    );
    this.road.setOcclusion(
      model.distance - CONFIG.playerZ,
      model.level,
      model.splitBranch,
    );
    this.sciFi.update(
      model.distance,
      model.realElapsed,
      model.levelConfig.bend,
      model.level,
    );
    const center = roadCenter(
      model.distance - CONFIG.playerZ,
      model.levelConfig.bend,
      model.level,
    );
    const track = model.track;
    const camera = cameraTracking(
      model.distance - CONFIG.playerZ,
      model.levelConfig.bend,
      model.level,
      model.splitBranch,
      this.camera.position.y,
      model.environment,
    );
    const feature = model.roadFeature;
    const mix = this.cameraMix * this.cameraMix * (3 - 2 * this.cameraMix);
    const featureBlend = Math.max(model.featureCamera, mix);
    const framing = cameraFraming(width, height);
    const featureHeight = track.height + (feature?.kind === 'tunnel' ? 3.5 : 7);
    const featureDistance = feature?.kind === 'tunnel' ? 20 : 25;
    const playerCenter = center + model.playerOffset + model.playerX;
    const ahead = roadPoint(
      model.distance - CONFIG.playerZ + 18,
      model.distance - CONFIG.playerZ,
      model.levelConfig.bend,
      model.level,
      model.playerX + model.playerOffset,
    );
    this.camera.position.x =
      camera.x + (playerCenter - camera.x) * featureBlend;
    this.camera.position.y =
      framing.y + (featureHeight - framing.y) * featureBlend;
    this.camera.position.z =
      framing.z + (featureDistance - framing.z) * featureBlend;
    this.camera.fov = 55 + featureBlend * 7;
    this.camera.updateProjectionMatrix();
    this.camera.lookAt(
      camera.lookX + (ahead.x - camera.lookX) * featureBlend,
      1 + track.height * featureBlend,
      -8 + 4 * featureBlend,
    );
    this.sun.position.x = camera.x - 15;
    this.sun.target.position.x = camera.x;
    if (
      this.renderer.shadowMap.enabled &&
      !this.renderer.shadowMap.autoUpdate
    ) {
      this.shadowElapsed += Math.max(0, dt);
      if (this.shadowElapsed >= 1 / 30) {
        this.renderer.shadowMap.needsUpdate = true;
        this.shadowElapsed = 0;
      }
    }
    const sun = sunPosition(
      model.distance - CONFIG.playerZ,
      model.level,
      this.camera.position.x,
      this.camera.position.y,
      this.camera.position.z,
      this.lighting.sunHeight,
    );
    this.sunGlow.position.set(sun.x, sun.y, sun.z);
    this.sunCore.position.copy(this.sunGlow.position);
    this.sunGlow.visible =
      this.environment === 'real' && this.lighting.sunVisible && sun.visible;
    this.sunCore.visible = this.sunGlow.visible;
    for (const [index, cloud] of this.clouds.entries()) {
      cloud.visible =
        this.environment === 'real' && index < this.lighting.clouds;
      const base = (index - 2) * 42;
      const drift = ((model.distance * 0.12 + index * 31) % 180) - 90;
      cloud.position.set(
        this.camera.position.x + base + drift,
        this.camera.position.y + 8 + (index % 3) * 5,
        this.camera.position.z - 155 - index * 8,
      );
      cloud.scale.set(32 + (index % 2) * 12, 10 + (index % 3) * 2, 1);
    }
    const falling =
      (model.crashReason === 'jump' || model.crashReason === 'flyover') &&
      model.fallTimer > 0;
    if (falling !== this.playerFalling) {
      this.playerFalling = falling;
      this.player.group.traverse((object) => {
        if (!(object instanceof Mesh)) return;
        object.renderOrder = falling ? 20 : 0;
        const materials = Array.isArray(object.material)
          ? object.material
          : [object.material];
        for (const material of materials) material.depthTest = !falling;
      });
    }
    const progress = model.fallProgress;
    const flyoverFall = model.flyoverFallMotion;
    this.player.group.position.set(
      model.playerX + center + flyoverFall.x,
      falling
        ? model.fallStartHeight +
            Math.sin(progress * Math.PI) * 1.4 -
            progress * progress * (model.crashReason === 'flyover' ? 28 : 8)
        : 0.05 +
            (model.jump
              ? Math.sin(model.jump.progress * Math.PI) ** 2 * 3.8
              : 0) +
            (model.offRoad ? Math.sin(model.elapsed * 30) * 0.12 : 0) +
            (model.landing
              ? model.landing.surface === 'water'
                ? -0.08 * Math.min(1, model.landing.age / 0.3)
                : -0.04 * Math.min(1, model.landing.age / 0.3)
              : 0),
      CONFIG.playerZ - (falling ? progress * 4 : 0),
    );
    this.player.group.position.x += model.playerOffset;
    this.player.group.position.y += track.height;
    this.player.group.visible =
      (model.status === 'playing' || falling || model.explosionTimer > 0.8) &&
      (falling ||
        model.respawnTimer <= 0 ||
        model.respawnTimer < CONFIG.respawnDuration / 2);
    this.player.group.scale.setScalar(
      falling
        ? 1 - progress * 0.55
        : model.explosionTimer > 0
          ? 1 - (1.2 - model.explosionTimer) * 0.5
          : 1,
    );
    const playerWorld = model.distance - CONFIG.playerZ;
    const heading = roadPoint(
      playerWorld + 8,
      playerWorld,
      model.levelConfig.bend,
      model.level,
    ).heading;
    this.player.group.rotation.y =
      heading * 0.8 +
      (track.active
        ? splitHeading(playerWorld, model.level, model.splitBranch) * 0.75
        : 0) -
      (model.steeringVelocity / CONFIG.steerSpeed) * 0.18 +
      model.spinAngle;
    this.player.group.rotation.z =
      falling && model.crashReason === 'flyover'
        ? flyoverFall.roll
        : (-model.steeringVelocity / CONFIG.steerSpeed) * 0.045 +
          (model.offRoad ? -Math.sign(model.playerX) * 0.15 : 0) +
          (falling ? progress * 0.7 : 0) +
          (model.landing ? Math.sin(model.landing.age * 12) * 0.06 : 0);
    this.player.group.rotation.x = falling ? -progress * 0.8 : 0;
    alignCarHeadlights(this.player);
    const strength = headlightStrength(this.lighting.headlights, track.height);
    if (strength !== this.currentHeadlightStrength)
      this.setHeadlightStrength(strength);
    this.roadHeadlights.update(model, strength);
    for (const { light, target, side } of this.headlights) {
      light.visible = this.player.group.visible && strength > 0.05;
      light.position.set(
        this.player.group.position.x + side * 0.72,
        this.player.group.position.y + 0.75,
        this.player.group.position.z - 1.5,
      );
      const ahead = playerWorld + 22;
      const aheadTrack = splitProfile(
        ahead,
        model.level,
        model.splitBranch,
        model.environment,
      );
      const aim = headlightPoint(model, 22, side);
      target.position.set(aim.x, aheadTrack.height - 0.2, aim.z);
    }
    for (const [index, enemy] of model.enemies.entries()) {
      const visual = this.enemies[index];
      if (!visual) continue;
      visual.group.visible = enemy.active;
      visual.body.emissive.setHex(
        enemy.active && enemy.hitFlash > 0 ? 0x8feaff : 0,
      );
      visual.body.emissiveIntensity =
        enemy.active && enemy.hitFlash > 0 ? 0.6 : 0;
      const location = model.enemyPoint(enemy);
      const enemyTrack = model.enemyTrack(enemy);
      visual.group.position.set(
        location.x,
        0.05 + enemyTrack.height,
        location.z,
      );
      visual.group.rotation.y =
        location.heading +
        splitHeading(
          model.distance - enemy.z,
          model.level,
          enemy.branch ?? model.splitBranch,
        ) -
        enemy.steering * 0.15;
      alignCarHeadlights(visual);
    }
    this.effects.update(model, dt);
    this.renderer.render(this.scene, this.camera);
    this.staticRenderPending = false;
  }

  renderStatic(): void {
    if (!this.staticRenderPending) return;
    this.renderer.render(this.scene, this.camera);
    this.staticRenderPending = false;
  }

  dispose(): void {
    this.observer?.disconnect();
    window.removeEventListener('resize', this.resize);
    const geometries = new Set<import('three').BufferGeometry>();
    const materials = new Set<import('three').Material>();
    this.scene.traverse((object) => {
      if (object instanceof Mesh) {
        geometries.add(object.geometry);
        if (Array.isArray(object.material)) {
          for (const material of object.material) materials.add(material);
        } else {
          materials.add(object.material);
        }
      }
    });
    for (const geometry of geometries) geometry.dispose();
    for (const material of materials) {
      if (
        material instanceof MeshStandardMaterial ||
        material instanceof MeshBasicMaterial
      ) {
        if (material.map instanceof Texture) material.map.dispose();
      }
      material.dispose();
    }
    this.reflections.dispose();
    this.reflectionGenerator.dispose();
    this.room.dispose();
    this.effects.dispose();
    this.skyTexture.dispose();
    this.sciFi.nebula.dispose();
    this.sunGlow.material.map?.dispose();
    this.sunGlow.material.dispose();
    this.sunCore.material.map?.dispose();
    this.sunCore.material.dispose();
    this.cloudMap.dispose();
    for (const cloud of this.clouds) cloud.material.dispose();
    this.renderer.dispose();
  }

  setQuality(setting: QualitySetting, lowPower: boolean): void {
    this.qualitySetting = setting;
    this.lowPower = lowPower;
    this.road.setDetail(setting === 'ultra' ? 'ultra' : 'standard');
    this.resolutionScale = 1;
    this.slowFrames = 0;
    if (setting !== 'auto') this.shadowsDisabled = false;
    this.resize();
  }

  private resize = (): void => {
    const { width, height } = this.viewport.getBoundingClientRect();
    if (!width || !height) return;
    const quality = renderQuality(
      width,
      window.devicePixelRatio || 1,
      window.matchMedia?.('(pointer: coarse)').matches ?? false,
      this.qualitySetting,
      this.lowPower,
      this.resolutionScale,
    );
    this.renderer.setPixelRatio(quality.pixelRatio);
    if (this.sun.shadow.mapSize.x !== quality.shadowSize) {
      this.sun.shadow.mapSize.set(quality.shadowSize, quality.shadowSize);
      this.sun.shadow.map?.dispose();
      this.sun.shadow.map = null;
    }
    this.renderer.shadowMap.type = PCFShadowMap;
    this.sun.shadow.radius = quality.shadowSize >= 2048 ? 2.5 : 1.25;
    this.renderer.shadowMap.autoUpdate = this.qualitySetting === 'ultra';
    this.renderer.shadowMap.needsUpdate = true;
    this.shadowElapsed = 0;
    this.reflectionBase = quality.reflectionIntensity;
    this.scene.environmentIntensity =
      this.reflectionBase * this.lighting.reflection;
    const shadows = quality.shadows && !this.shadowsDisabled;
    if (this.renderer.shadowMap.enabled !== shadows) {
      this.renderer.shadowMap.enabled = shadows;
      this.sun.castShadow = shadows;
      this.scene.traverse((object) => {
        const material = (object as { material?: { needsUpdate: boolean } })
          .material;
        if (material && !Array.isArray(material)) material.needsUpdate = true;
      });
    }
    this.renderer.setSize(width, height, false);
    this.staticRenderPending = true;
    this.camera.aspect = width / height;
    this.camera.fov = 55;
    const framing = cameraFraming(width, height);
    this.camera.position.y = framing.y;
    this.camera.position.z = framing.z;
    this.camera.updateProjectionMatrix();
  };

  private applyTheme(): void {
    this.lighting = levelLighting(this.theme, this.environment);
    this.ambient.intensity = this.lighting.ambient;
    this.sun.intensity = this.lighting.sun;
    this.fill.intensity = this.lighting.fill;
    this.renderer.toneMappingExposure = this.lighting.exposure;
    this.scene.environmentIntensity =
      this.reflectionBase * this.lighting.reflection;
    this.setHeadlightStrength(this.lighting.headlights);
    if (this.environment === 'sci-fi') {
      this.scene.background = this.sciFi.nebula;
      this.scene.fog = new Fog(
        0x080f25,
        this.lighting.fogNear,
        this.lighting.fogFar,
      );
      this.ambient.color.setHex(0x7d9eff);
      this.ambient.groundColor.setHex(0x11172e);
      this.sun.color.setHex(0x72e5ff);
      this.fill.color.setHex(0xb178ff);
      this.sunGlow.visible = false;
      this.sunCore.visible = false;
      this.sciFi.group.visible = true;
      return;
    }
    this.sciFi.group.visible = false;
    this.sunGlow.visible = this.lighting.sunVisible;
    this.sunCore.visible = this.lighting.sunVisible;
    const context = this.skyCanvas.getContext('2d');
    if (context) {
      const color = (value: number) =>
        `#${value.toString(16).padStart(6, '0')}`;
      const gradient = context.createLinearGradient(
        0,
        0,
        0,
        this.skyCanvas.height,
      );
      gradient.addColorStop(0, color(this.theme.sky));
      gradient.addColorStop(0.48, color(this.theme.sky));
      gradient.addColorStop(0.74, color(this.theme.horizon));
      gradient.addColorStop(1, color(this.theme.fog));
      context.fillStyle = gradient;
      context.fillRect(0, 0, this.skyCanvas.width, this.skyCanvas.height);
      for (let i = 0; i < this.lighting.stars; i++) {
        const hash = (i * 7919 + 104729) % 65521;
        const x = (hash * 137) % 512;
        const y = (hash * 71) % 150;
        if (this.theme.lighting === 'night' && x > 375 && y < 75) continue;
        const radius = i % 13 === 0 ? 1.7 : 0.75 + (hash % 5) * 0.13;
        context.globalAlpha =
          (this.theme.lighting === 'night' ? 0.7 : 0.3) + (hash % 5) * 0.07;
        context.fillStyle = '#e5f4ff';
        context.beginPath();
        context.arc(x, y, radius, 0, Math.PI * 2);
        context.fill();
      }
      context.globalAlpha = 1;
      if (this.theme.lighting === 'night') {
        const glow = context.createRadialGradient(408, 48, 3, 408, 48, 34);
        glow.addColorStop(0, '#cce8ff66');
        glow.addColorStop(1, '#cce8ff00');
        context.fillStyle = glow;
        context.fillRect(374, 14, 68, 68);
        context.fillStyle = '#dcecff';
        context.beginPath();
        context.arc(408, 48, 13, 0, Math.PI * 2);
        context.fill();
        context.fillStyle = color(this.theme.sky);
        context.beginPath();
        context.arc(414, 43, 12, 0, Math.PI * 2);
        context.fill();
      }
      this.skyTexture.needsUpdate = true;
      this.scene.background = this.skyTexture;
    }
    this.scene.fog = new Fog(
      this.theme.lighting === 'mist' ||
        this.theme.lighting === 'rain' ||
        this.theme.lighting === 'overcast'
        ? this.theme.horizon
        : this.theme.fog,
      this.lighting.fogNear,
      this.lighting.fogFar,
    );
    this.ambient.color.setHex(this.theme.light);
    this.ambient.groundColor.setHex(
      this.theme.lighting === 'night'
        ? 0x0a1b34
        : this.theme.lighting === 'dusk'
          ? 0x302133
          : 0x42513f,
    );
    this.sun.color.setHex(this.theme.light);
    this.fill.color.setHex(this.theme.horizon);
    const sunColor =
      this.theme.lighting === 'sunset' || this.theme.lighting === 'dusk'
        ? 0xff8b3f
        : this.theme.weather === 'heat'
          ? 0xffa437
          : this.theme.weather === 'clear'
            ? 0xffd27d
            : 0xe8f7ff;
    this.sunGlow.material.color.setHex(sunColor);
    this.sunCore.material.color.setHex(
      this.theme.lighting === 'sunset' || this.theme.lighting === 'dusk'
        ? 0xffd08a
        : this.theme.weather === 'heat'
          ? 0xffe1a3
          : 0xfff4d6,
    );
    this.sunGlow.scale.setScalar(this.theme.lighting === 'sunset' ? 54 : 48);
    this.sunCore.scale.setScalar(this.theme.lighting === 'sunset' ? 22 : 18);
    for (const cloud of this.clouds) {
      cloud.material.opacity = this.lighting.cloudOpacity;
      cloud.material.color.setHex(
        this.theme.lighting === 'sunset' ||
          this.theme.lighting === 'golden' ||
          this.theme.lighting === 'dusk'
          ? 0xffd3ae
          : this.theme.lighting === 'mist' ||
              this.theme.lighting === 'rain' ||
              this.theme.lighting === 'overcast'
            ? 0xb9d2e3
            : 0xffffff,
      );
    }
  }

  private setHeadlightStrength(strength: number): void {
    this.currentHeadlightStrength = strength;
    for (const { light } of this.headlights) {
      light.intensity = strength * 120;
      light.color.setHex(this.environment === 'sci-fi' ? 0x93eaff : 0xd8f4ff);
    }
    setCarLighting(this.player, strength, true);
    for (const enemy of this.enemies) setCarLighting(enemy, strength * 0.65);
  }
}
