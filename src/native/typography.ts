export function nativeFont(size: number, weight = 900): string {
  return `${weight} ${size}px system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif`;
}

export function nativeText(
  context: CanvasRenderingContext2D,
  text: string,
  x: number,
  y: number,
  options: {
    size: number;
    weight?: number;
    color?: string;
    outline?: string;
    glow?: string;
    blur?: number;
  },
): void {
  context.save();
  context.textAlign = 'center';
  context.textBaseline = 'alphabetic';
  context.font = nativeFont(options.size, options.weight);
  context.lineJoin = 'round';
  if (options.glow) {
    context.shadowColor = options.glow;
    context.shadowBlur = options.blur ?? 12;
  }
  if (options.outline) {
    context.strokeStyle = options.outline;
    context.lineWidth = options.size >= 45 ? 3 : 2;
    context.strokeText(text, x, y);
  }
  context.fillStyle = options.color ?? '#f3f5ff';
  context.fillText(text, x, y);
  context.restore();
}
