/** Position within the available space of the photo frame, independent of its pixels.
 * (0.5,0.5) centres the block; 0/1 align it with the corresponding edge.
 * `shape` and `opacity` only affect the bubble; absent values are the
 * historical rectangular, fully opaque bubble. */
export interface PhotoTextLayout {
  mode: 'below' | 'overlay' | 'bubble';
  x: number;
  y: number;
  width: number;
  height: number;
  tail: 'left' | 'right';
  shape?: 'rect' | 'cloud';
  /** Opacity of the bubble's fill, 0 (outline only) to 1 (solid white). */
  opacity?: number;
}
export const DEFAULT_PHOTO_TEXT: PhotoTextLayout = {
  mode: 'below', x: 0.5, y: 0.5, width: 0.65, height: 0.35, tail: 'left', shape: 'rect', opacity: 1,
};
export function validPhotoText(value: PhotoTextLayout): boolean {
  const between = (n: number, lo: number, hi: number) => Number.isFinite(n) && n >= lo && n <= hi;
  return ['below', 'overlay', 'bubble'].includes(value.mode)
    && between(value.x, 0, 1) && between(value.y, 0, 1)
    && between(value.width, 0.2, 0.95) && between(value.height, 0.15, 0.8)
    && ['left', 'right'].includes(value.tail)
    && ['rect', 'cloud'].includes(value.shape ?? 'rect')
    && between(value.opacity ?? 1, 0, 1);
}
export function photoTextRect(value: PhotoTextLayout) {
  return { left: value.x * (1 - value.width), top: value.y * (1 - value.height),
    width: value.width, height: value.height };
}

/** Where the words sit inside the box, as fractions of it: the rectangle's
 * body above its tail, or the rectangle inscribed in the cloud's body. */
export function photoTextWordsInset(value: PhotoTextLayout) {
  if (value.mode !== 'bubble') return { left: 0.08, top: 0.08, right: 0.08, bottom: 0.08 };
  return value.shape === 'cloud'
    ? { left: 0.19, top: 0.17, right: 0.19, bottom: 0.35 }
    : { left: 0.08, top: 0.08, right: 0.08, bottom: 0.24 };
}

/** The rectangular bubble with its tail, in a 0..100 box stretched to the
 * bubble. The web path, the server renderer (PhotoTextRenderer) and the TV
 * draw exactly these points. */
export function rectBubbleOutline(tail: 'left' | 'right'): [number, number][] {
  return tail === 'left'
    ? [[1, 1], [99, 1], [99, 84], [32, 84], [16, 98], [20, 84], [1, 84]]
    : [[1, 1], [99, 1], [99, 84], [80, 84], [84, 98], [68, 84], [1, 84]];
}

/** The comic cloud, in a 0..100 box stretched to the bubble: a scalloped
 * ellipse plus two trailing puffs towards the tail side. The server renderer
 * (PhotoTextRenderer.CloudOutline) uses exactly the same numbers. */
export const CLOUD_SCALLOPS = 11;
export function cloudOutline(tail: 'left' | 'right') {
  const samples = 132; const body: [number, number][] = [];
  for (let i = 0; i < samples; i++) {
    const a = (i / samples) * 2 * Math.PI;
    const r = 0.86 + 0.14 * Math.sqrt(Math.abs(Math.sin(CLOUD_SCALLOPS * a / 2)));
    body.push([50 + 49 * r * Math.cos(a), 41 + 40 * r * Math.sin(a)]);
  }
  const side = (x: number) => tail === 'left' ? x : 100 - x;
  const puffs = [{ cx: side(26), cy: 88, rx: 6, ry: 4.5 }, { cx: side(16), cy: 96, rx: 3.5, ry: 2.8 }];
  return { body, puffs };
}
