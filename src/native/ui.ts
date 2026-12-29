import {
  CanvasTexture,
  Mesh,
  MeshBasicMaterial,
  PlaneGeometry,
  SRGBColorSpace,
} from 'three';
import {
  type NativeButton,
  type NativeScreen,
  type PlayMode,
  type NativeScore,
} from './state.ts';
import { nativeFont, nativeText } from './typography.ts';
import { LEVELS, type Environment } from '../config/game.ts';
import { arcadePalette } from '../core/arcade.ts';
import { trackNote, trackSummary } from '../ui/tracks.ts';

export interface NativeHud {
  screen: NativeScreen;
  mode: PlayMode;
  environment?: Environment;
  level: number;
  score: number;
  time: string;
  title: string;
  detail: string;
  warning: string;
  warningDetail: string;
  warningIcon: string;
  warningKind: string;
  notice: string;
  noticeImage: string;
  unlocked: number;
  page: number;
  scores: readonly NativeScore[];
  controlsHint: string;
  selectedLevel?: number;
  allowAll: boolean;
  loadingLevel?: number;
  loadingProgress?: number;
}

export class NativeUI {
  readonly canvas = document.createElement('canvas');
  readonly texture = new CanvasTexture(this.canvas);
  readonly panel = new Mesh(
    new PlaneGeometry(1.8, 1.35),
    new MeshBasicMaterial({
      map: this.texture,
      transparent: true,
      depthWrite: false,
      depthTest: false,
      toneMapped: false,
    }),
  );
  private readonly context: CanvasRenderingContext2D;
  private key = '';
  private hover: string | undefined;
  private readonly images = new Map<string, HTMLImageElement>();

  constructor() {
    this.canvas.width = 1024;
    this.canvas.height = 768;
    const context = this.canvas.getContext('2d');
    if (!context) throw new Error('The native HUD needs Canvas 2D.');
    this.context = context;
    this.texture.colorSpace = SRGBColorSpace;
    this.panel.position.set(0, 0.15, -2);
    this.panel.renderOrder = 100;
    this.panel.frustumCulled = false;
  }

  setMode(mode: PlayMode): void {
    this.panel.position.z = mode === 'classic' ? -2.3 : -1.75;
    this.panel.scale.setScalar(mode === 'classic' ? 1.3 : 1);
  }

  draw(hud: NativeHud, buttons: readonly NativeButton[]): void {
    this.panel.scale.setScalar(
      hud.screen === 'levels' || hud.screen === 'level-preview'
        ? hud.mode === 'classic'
          ? 1.45
          : 1.2
        : hud.mode === 'classic'
          ? 1.3
          : 1,
    );
    const key = JSON.stringify([hud, buttons, this.hover]);
    if (key === this.key) return;
    this.key = key;
    const ctx = this.context;
    ctx.clearRect(0, 0, 1024, 768);
    if (hud.screen !== 'race') {
      ctx.fillStyle = 'rgba(4, 13, 29, 0.93)';
      ctx.fillRect(72, 75, 880, 660);
      ctx.strokeStyle = '#36d8f4';
      ctx.lineWidth = 4;
      ctx.strokeRect(72, 75, 880, 660);
    }
    ctx.textAlign = 'center';
    if (hud.screen === 'race') {
      const palette = arcadePalette(hud.environment);
      ctx.save();
      ctx.beginPath();
      ctx.moveTo(365, 18);
      ctx.lineTo(659, 18);
      ctx.lineTo(688, 43);
      ctx.lineTo(676, 116);
      ctx.lineTo(650, 136);
      ctx.lineTo(374, 136);
      ctx.lineTo(348, 116);
      ctx.lineTo(336, 43);
      ctx.closePath();
      ctx.fillStyle = '#07152b';
      ctx.fill();
      ctx.shadowColor = palette.primary;
      ctx.shadowBlur = 20;
      ctx.strokeStyle = palette.primary;
      ctx.lineWidth = 4;
      ctx.stroke();
      ctx.shadowBlur = 0;
      ctx.strokeStyle = palette.secondary;
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.moveTo(378, 126);
      ctx.lineTo(646, 126);
      ctx.stroke();
      ctx.restore();
      nativeText(ctx, String(hud.score).padStart(6, '0'), 512, 83, {
        size: 68,
        color: '#ffffff',
        outline: '#0b1830',
        glow: palette.primary,
        blur: 13,
      });
      nativeText(ctx, `LEVEL ${hud.level}   ${hud.time}`, 512, 119, {
        size: 25,
        color: palette.accent,
        outline: '#071326',
        glow: palette.secondary,
        blur: 8,
      });
      if (hud.warning) {
        this.drawIcon(hud.warningIcon, hud.warningKind, 280, 175);
        nativeText(ctx, hud.warning.slice(0, 65), 512, 190, {
          size: 28,
          color: '#fff0a1',
          outline: '#071326',
          glow: '#ff9b36',
          blur: 12,
        });
        if (hud.warningDetail)
          nativeText(ctx, hud.warningDetail.slice(0, 80), 512, 225, {
            size: 20,
            color: '#e8fbff',
            outline: '#071326',
          });
      }
      if (hud.notice) {
        const image = hud.noticeImage
          ? this.image(hud.noticeImage, hud.noticeImage)
          : undefined;
        if (image?.complete && image.naturalWidth)
          ctx.drawImage(image, 260, 235, 48, 48);
        nativeText(ctx, hud.notice.slice(0, 60), 512, 265, {
          size: 24,
          color: '#bcefff',
          outline: '#071326',
          glow: '#247cff',
          blur: 8,
        });
      }
    } else {
      nativeText(ctx, 'TURBO VERSE VR', 512, 125, {
        size: 34,
        color: '#8ff2ff',
        outline: '#071326',
        glow: '#247cff',
      });
      ctx.fillStyle = '#ffffff';
      ctx.font = nativeFont(35);
      ctx.fillText(hud.title, 512, 190);
      ctx.fillStyle = '#9db9d1';
      ctx.font = nativeFont(22, 750);
      ctx.fillText(hud.detail.slice(0, 72), 512, 230);
      if (hud.screen === 'scores') {
        ctx.font = nativeFont(26);
        if (!hud.scores.length) {
          ctx.fillStyle = '#9db9d1';
          ctx.fillText('NO SCORES YET', 512, 320);
        }
        for (const [index, score] of hud.scores.entries()) {
          ctx.fillStyle = index === 0 ? '#ffd27d' : '#e8f7ff';
          ctx.fillText(
            `${index + 1}. YOU   ${String(score.score).padStart(6, '0')}   LEVEL ${score.level}`,
            512,
            310 + index * 58,
          );
        }
      }
      if (hud.screen === 'loading') {
        ctx.fillStyle = '#10263e';
        ctx.fillRect(180, 420, 664, 34);
        ctx.fillStyle = '#72eaff';
        ctx.fillRect(180, 420, (664 * (hud.loadingProgress ?? 0)) / 100, 34);
        nativeText(ctx, `${Math.round(hud.loadingProgress ?? 0)}%`, 512, 510, {
          size: 30,
          color: '#fff3a6',
          outline: '#071326',
        });
      }
      if (hud.screen === 'level-preview' && hud.selectedLevel) {
        const image = this.trackImage(hud.selectedLevel, 'full');
        if (image?.complete && image.naturalWidth)
          ctx.drawImage(image, 140, 260, 744, 340);
        nativeText(ctx, trackNote(hud.selectedLevel).slice(0, 80), 512, 625, {
          size: 19,
          color: '#bcefff',
          outline: '#071326',
        });
      }
      for (const button of buttons) {
        const selected = button.action === hud.mode;
        const hovered = this.hover === button.action;
        ctx.fillStyle = button.disabled
          ? '#18283c'
          : hovered
            ? '#248aaf'
            : selected
              ? '#174f73'
              : '#0b253e';
        ctx.fillRect(button.x, button.y, button.width, button.height);
        ctx.strokeStyle = button.disabled
          ? '#3b4a5b'
          : hovered || selected
            ? '#75f0ff'
            : '#3d83a8';
        ctx.lineWidth = 3;
        ctx.strokeRect(button.x, button.y, button.width, button.height);
        ctx.fillStyle = button.disabled ? '#78899c' : '#f2fbff';
        ctx.font = nativeFont(27);
        if (hud.screen === 'levels' && button.thumbnail) {
          const image = this.trackImage(button.thumbnail, 'thumbnail');
          if (image?.complete && image.naturalWidth)
            ctx.drawImage(image, button.x + 8, button.y + 8, 126, 84);
          ctx.textAlign = 'left';
          ctx.fillText(
            `${button.thumbnail} • ${LEVELS[button.thumbnail - 1]?.name ?? ''}`,
            button.x + 145,
            button.y + 36,
            230,
          );
          ctx.font = nativeFont(17, 750);
          ctx.fillStyle = button.disabled ? '#78899c' : '#9cefff';
          ctx.fillText(
            trackSummary(button.thumbnail, button.disabled),
            button.x + 145,
            button.y + 65,
            230,
          );
          ctx.textAlign = 'center';
        } else {
          ctx.fillText(
            button.label,
            button.x + button.width / 2,
            button.y + button.height / 2 + 9,
          );
        }
      }
      if (hud.screen === 'home') {
        ctx.fillStyle = '#87aabd';
        ctx.font = nativeFont(19, 750);
        ctx.fillText(
          'THUMBSTICK TO NAVIGATE  |  A / X SELECT  |  B / Y BACK',
          512,
          710,
        );
      }

      if (hud.screen === 'pause') {
        ctx.fillStyle = '#bcefff';
        ctx.font = nativeFont(19, 750);
        ctx.fillText(hud.controlsHint, 512, 700);
      }
    }
    this.texture.needsUpdate = true;
  }

  private trackImage(
    level: number,
    detail: 'thumbnail' | 'full',
  ): HTMLImageElement | undefined {
    const key = `${level}-${detail}`;
    return this.image(
      key,
      new URL(
        `${import.meta.env.BASE_URL}tracks/level-${level}-${detail}.png`,
        window.location.href,
      ).href,
    );
  }

  private image(key: string, url: string): HTMLImageElement | undefined {
    const existing = this.images.get(key);
    if (existing) return existing;
    const image = new Image();
    image.onload = () => {
      this.key = '';
    };
    image.onerror = () => console.warn(`Quest image could not load: ${key}`);
    image.src = url;
    this.images.set(key, image);
    return image;
  }

  private drawIcon(path: string, kind: string, x: number, y: number): void {
    const ctx = this.context;
    ctx.save();
    ctx.translate(x, y);
    ctx.scale(1.8, 1.8);
    ctx.strokeStyle =
      kind === 'danger' || kind === 'rear' ? '#ff526d' : '#72eaff';
    ctx.lineWidth = 2;
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
    if (path && typeof Path2D !== 'undefined') ctx.stroke(new Path2D(path));
    else if (kind === 'breaker') {
      ctx.beginPath();
      ctx.arc(12, 12, 10, 0, Math.PI * 2);
      ctx.moveTo(6, 7);
      ctx.lineTo(12, 18);
      ctx.lineTo(18, 7);
      ctx.stroke();
    } else {
      ctx.beginPath();
      ctx.moveTo(12, 2);
      ctx.lineTo(22, 21);
      ctx.lineTo(2, 21);
      ctx.closePath();
      ctx.stroke();
    }
    ctx.restore();
  }

  setHover(button: NativeButton | undefined): void {
    if (this.hover !== button?.action) {
      this.hover = button?.action;
      this.key = '';
    }
  }

  dispose(): void {
    this.texture.dispose();
    this.panel.geometry.dispose();
    this.panel.material.dispose();
  }
}
