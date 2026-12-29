import { CanvasTexture, Mesh, MeshBasicMaterial, PlaneGeometry } from 'three';
import { nativeComfortOpacity } from './settings.ts';

export class NativeComfort {
  readonly panel: Mesh<PlaneGeometry, MeshBasicMaterial>;
  private readonly texture: CanvasTexture;

  constructor() {
    const canvas = document.createElement('canvas');
    canvas.width = 128;
    canvas.height = 128;
    const context = canvas.getContext('2d');
    if (!context)
      throw new Error('The Quest comfort vignette needs Canvas 2D.');
    const gradient = context.createRadialGradient(64, 64, 20, 64, 64, 64);
    gradient.addColorStop(0, 'rgba(0,0,0,0)');
    gradient.addColorStop(0.55, 'rgba(0,0,0,0)');
    gradient.addColorStop(1, 'rgba(0,0,0,1)');
    context.fillStyle = gradient;
    context.fillRect(0, 0, 128, 128);
    this.texture = new CanvasTexture(canvas);
    this.panel = new Mesh(
      new PlaneGeometry(2, 2),
      new MeshBasicMaterial({
        map: this.texture,
        transparent: true,
        depthWrite: false,
        depthTest: false,
        toneMapped: false,
      }),
    );
    this.panel.renderOrder = 90;
    this.panel.frustumCulled = false;
  }

  update(enabled: boolean, speed: number, turbo: number, space: boolean): void {
    this.panel.material.opacity = nativeComfortOpacity(
      enabled,
      speed,
      turbo,
      space,
    );
    this.panel.visible = this.panel.material.opacity > 0;
  }

  dispose(): void {
    this.texture.dispose();
    this.panel.geometry.dispose();
    this.panel.material.dispose();
  }
}
