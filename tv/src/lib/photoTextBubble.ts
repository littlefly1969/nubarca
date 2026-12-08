import type { PhotoTextLayout } from '../../../packages/contracts/src/photoText';

// Metro bundles only tv/, so the app cannot import values from
// packages/contracts: this mirrors photoTextWordsInset, rectBubbleOutline and
// cloudOutline, and photoTextBubble.test.ts checks every number stays equal.
//
// The TV has no SVG. It draws the SAME polygons as the web and the print
// renderer out of plain Views: the fill as horizontal, non-overlapping spans
// in the chosen transparency, and the outline as short opaque segments on top.
// Fill and outline are separate layers, so a transparent fill never takes the
// outline (or the words) with it.

export type Point = [number, number];

export function photoTextWordsInset(value: PhotoTextLayout) {
  if (value.mode !== 'bubble') return { left: 0.08, top: 0.08, right: 0.08, bottom: 0.08 };
  return value.shape === 'cloud'
    ? { left: 0.19, top: 0.17, right: 0.19, bottom: 0.35 }
    : { left: 0.08, top: 0.08, right: 0.08, bottom: 0.24 };
}

export function rectBubbleOutline(tail: 'left' | 'right'): Point[] {
  return tail === 'left'
    ? [[1, 1], [99, 1], [99, 84], [32, 84], [16, 98], [20, 84], [1, 84]]
    : [[1, 1], [99, 1], [99, 84], [80, 84], [84, 98], [68, 84], [1, 84]];
}

export const CLOUD_SCALLOPS = 11;
export function cloudOutline(tail: 'left' | 'right') {
  const samples = 132; const body: Point[] = [];
  for (let i = 0; i < samples; i++) {
    const a = (i / samples) * 2 * Math.PI;
    const r = 0.86 + 0.14 * Math.sqrt(Math.abs(Math.sin(CLOUD_SCALLOPS * a / 2)));
    body.push([50 + 49 * r * Math.cos(a), 41 + 40 * r * Math.sin(a)]);
  }
  const side = (x: number) => tail === 'left' ? x : 100 - x;
  const puffs = [{ cx: side(26), cy: 88, rx: 6, ry: 4.5 }, { cx: side(16), cy: 96, rx: 3.5, ry: 2.8 }];
  return { body, puffs };
}

/** Kept for callers that only need the puffs. */
export function cloudPuffs(tail: 'left' | 'right') { return cloudOutline(tail).puffs; }

const PUFF_SAMPLES = 32;

/** Every closed outline of the bubble, in the 0..100 box. Disjoint shapes. */
export function bubblePolygons(layout: PhotoTextLayout): Point[][] {
  if (layout.shape !== 'cloud') return [rectBubbleOutline(layout.tail)];
  const { body, puffs } = cloudOutline(layout.tail);
  return [body, ...puffs.map(({ cx, cy, rx, ry }) => Array.from({ length: PUFF_SAMPLES }, (_, i): Point => {
    const a = (i / PUFF_SAMPLES) * 2 * Math.PI;
    return [cx + rx * Math.cos(a), cy + ry * Math.sin(a)];
  }))];
}

export interface BubbleFill { left: number; top: number; width: number; height: number; color: string }
export interface BubbleStroke { left: number; top: number; width: number; height: number; angle: number; color: string }
export const BUBBLE_INK = '#171717';
export const BUBBLE_STROKE_PX = 1.5;

/** The x-intervals of a polygon on the horizontal line at y (even-odd). */
function spansAt(polygon: Point[], y: number): [number, number][] {
  const xs: number[] = [];
  for (let i = 0; i < polygon.length; i++) {
    const [x0, y0] = polygon[i]; const [x1, y1] = polygon[(i + 1) % polygon.length];
    if ((y0 <= y && y < y1) || (y1 <= y && y < y0)) xs.push(x0 + (y - y0) * (x1 - x0) / (y1 - y0));
  }
  xs.sort((a, b) => a - b);
  const spans: [number, number][] = [];
  for (let i = 0; i + 1 < xs.length; i += 2) spans.push([xs[i], xs[i + 1]]);
  return spans;
}

/** The bubble drawn in a w × h box, as plain rectangles: fill spans that
 * never overlap one another (so a translucent fill is uniform), then opaque
 * outline segments. The outline does not depend on the opacity at all. */
export function bubbleLayers(layout: PhotoTextLayout, w: number, h: number) {
  const opacity = Math.max(0, Math.min(1, layout.opacity ?? 1));
  const polygons = bubblePolygons(layout).map((p) => p.map(([x, y]): Point => [x / 100 * w, y / 100 * h]));
  const fills: BubbleFill[] = [];
  if (opacity > 0) {
    const color = `rgba(255,255,255,${opacity})`;
    // Whole-pixel bands, about 2 px, abutting exactly.
    const bands = Math.max(1, Math.round(h / 2));
    for (const polygon of polygons) {
      for (let b = 0; b < bands; b++) {
        const top = Math.round(b * h / bands); const bottom = Math.round((b + 1) * h / bands);
        if (bottom <= top) continue;
        for (const [x0, x1] of spansAt(polygon, (top + bottom) / 2))
          if (x1 > x0) fills.push({ left: x0, top, width: x1 - x0, height: bottom - top, color });
      }
    }
  }
  const strokes: BubbleStroke[] = [];
  for (const polygon of polygons) {
    for (let i = 0; i < polygon.length; i++) {
      const [x0, y0] = polygon[i]; const [x1, y1] = polygon[(i + 1) % polygon.length];
      const length = Math.hypot(x1 - x0, y1 - y0);
      if (length === 0) continue;
      // Lengthened by the stroke width so neighbouring segments meet at corners.
      const width = length + BUBBLE_STROKE_PX;
      strokes.push({ left: (x0 + x1) / 2 - width / 2, top: (y0 + y1) / 2 - BUBBLE_STROKE_PX / 2,
        width, height: BUBBLE_STROKE_PX, angle: Math.atan2(y1 - y0, x1 - x0), color: BUBBLE_INK });
    }
  }
  return { fills, strokes };
}
