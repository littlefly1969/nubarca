import assert from 'node:assert/strict';
import test from 'node:test';
import { readFileSync } from 'node:fs';
import { cloudOutline as sharedCloud, photoTextWordsInset as sharedInset, rectBubbleOutline as sharedRect,
  DEFAULT_PHOTO_TEXT, type PhotoTextLayout } from '../../../packages/contracts/src/photoText.ts';
import { BUBBLE_INK, bubbleLayers, bubblePolygons, cloudOutline, photoTextWordsInset, rectBubbleOutline }
  from './photoTextBubble.ts';

const tails = ['left', 'right'] as const;
const shapes = ['rect', 'cloud'] as const;
const opacities = [0, 0.5, 1];

test('the TV bubble geometry is the shared contract, number for number', () => {
  for (const mode of ['overlay', 'bubble'] as const)
    for (const shape of shapes) {
      const layout = { ...DEFAULT_PHOTO_TEXT, mode, shape };
      assert.deepEqual(photoTextWordsInset(layout), sharedInset(layout));
    }
  for (const tail of tails) {
    assert.deepEqual(rectBubbleOutline(tail), sharedRect(tail));
    assert.deepEqual(cloudOutline(tail), sharedCloud(tail));
  }
});

test('the print renderer draws the same rectangle and tail', () => {
  const renderer = readFileSync(new URL('../../../src/NubArca.Api/Print/PhotoTextRenderer.cs', import.meta.url), 'utf8');
  for (const tail of tails) {
    const points = rectBubbleOutline(tail).map(([x, y]) => `P(${x === 1 ? '.01' : `.${String(x).padStart(2, '0')}`},${`.${String(y).padStart(2, '0')}`})`
      .replace('.100', '1'));
    assert.ok(renderer.includes(points.join(',')), `${tail} tail differs from PhotoTextRenderer`);
  }
});

const layout = (shape: 'rect' | 'cloud', tail: 'left' | 'right', opacity?: number): PhotoTextLayout =>
  ({ ...DEFAULT_PHOTO_TEXT, mode: 'bubble', shape, tail, opacity });

test('the outline is opaque ink at every fill opacity, including 0', () => {
  for (const shape of shapes) for (const tail of tails) {
    const reference = bubbleLayers(layout(shape, tail, 1), 400, 200).strokes;
    for (const opacity of opacities) {
      const { strokes } = bubbleLayers(layout(shape, tail, opacity), 400, 200);
      // Detects a vanished stroke: present, opaque, and the same at every opacity.
      assert.ok(strokes.length >= bubblePolygons(layout(shape, tail)).flat().length);
      assert.ok(strokes.every((s) => s.color === BUBBLE_INK && s.height > 0 && s.width > 0));
      assert.deepEqual(strokes, reference);
    }
  }
});

test('the outline runs all the way round every shape, tail and puffs included', () => {
  for (const shape of shapes) for (const tail of tails) {
    const w = 400; const h = 200;
    const polygons = bubblePolygons(layout(shape, tail)).map((p) => p.map(([x, y]) => [x / 100 * w, y / 100 * h]));
    const perimeter = polygons.reduce((sum, p) => sum + p.reduce((s, [x, y], i) => {
      const [nx, ny] = p[(i + 1) % p.length]; return s + Math.hypot(nx - x, ny - y);
    }, 0), 0);
    const { strokes } = bubbleLayers(layout(shape, tail, 0), w, h);
    const drawn = strokes.reduce((sum, s) => sum + s.width - 1.5, 0);
    assert.ok(Math.abs(drawn - perimeter) < 1e-6, `${shape}/${tail}`);
    // The tail's tip (rectangle) and the far puff (cloud) are reached.
    const tip = shape === 'rect' ? [(tail === 'left' ? 16 : 84) / 100 * w, 98 / 100 * h]
      : [(tail === 'left' ? 16 : 84) / 100 * w, (96 + 2.8) / 100 * h];
    const distance = (s: typeof strokes[number]) => {
      const cx = s.left + s.width / 2; const cy = s.top + s.height / 2;
      const half = (s.width - 1.5) / 2; const ux = Math.cos(s.angle); const uy = Math.sin(s.angle);
      const t = Math.max(-half, Math.min(half, (tip[0] - cx) * ux + (tip[1] - cy) * uy));
      return Math.hypot(cx + t * ux - tip[0], cy + t * uy - tip[1]);
    };
    assert.ok(strokes.some((s) => distance(s) < 1), `${shape}/${tail} outline misses its tail`);
  }
});

test('the fill alone carries the opacity, never overlaps itself and stays inside the box', () => {
  for (const shape of shapes) for (const tail of tails) for (const opacity of opacities) {
    const { fills } = bubbleLayers(layout(shape, tail, opacity), 400, 200);
    if (opacity === 0) { assert.equal(fills.length, 0); continue; }
    assert.ok(fills.every((f) => f.color === `rgba(255,255,255,${opacity})`));
    assert.ok(fills.every((f) => f.left >= 0 && f.top >= 0 && f.left + f.width <= 400 && f.top + f.height <= 200));
    // Overlapping translucent rectangles would show darker seams.
    for (let i = 0; i < fills.length; i++) for (let j = i + 1; j < fills.length; j++) {
      const a = fills[i]; const b = fills[j];
      const overlap = Math.min(a.left + a.width, b.left + b.width) - Math.max(a.left, b.left) > 1e-9
        && Math.min(a.top + a.height, b.top + b.height) - Math.max(a.top, b.top) > 1e-9;
      assert.ok(!overlap, `${shape}/${tail}: fills ${i} and ${j} overlap`);
    }
  }
});

test('the fill covers the shape: about its real area', () => {
  for (const shape of shapes) for (const tail of tails) {
    const w = 400; const h = 200;
    const area = bubblePolygons(layout(shape, tail)).reduce((sum, p) => sum + Math.abs(p.reduce((s, [x, y], i) => {
      const [nx, ny] = p[(i + 1) % p.length]; return s + x * ny - nx * y;
    }, 0)) / 2 / 10000 * w * h, 0);
    const filled = bubbleLayers(layout(shape, tail, 1), w, h).fills.reduce((s, f) => s + f.width * f.height, 0);
    assert.ok(Math.abs(filled - area) / area < 0.02, `${shape}/${tail}: ${filled} vs ${area}`);
  }
});

test('saved layouts without shape or opacity stay an opaque rectangle', () => {
  const legacy = { mode: 'bubble', x: 0.5, y: 0.5, width: 0.65, height: 0.35, tail: 'left' } as PhotoTextLayout;
  assert.deepEqual(bubblePolygons(legacy), [rectBubbleOutline('left')]);
  assert.ok(bubbleLayers(legacy, 300, 120).fills.every((f) => f.color === 'rgba(255,255,255,1)'));
});

test('the overlay applies no opacity to the bubble group, the outline or the words', () => {
  const source = readFileSync(new URL('../components/PhotoTextOverlay.tsx', import.meta.url), 'utf8');
  assert.match(source, /bubbleLayers\(/);
  assert.doesNotMatch(source, /\bopacity\s*:/);
  assert.doesNotMatch(source, /needsOffscreenAlphaCompositing/);
});

// The Metro boundary (no runtime import from outside tv/) is enforced by
// scripts/metroBoundary.test.mjs over the real syntax tree.
