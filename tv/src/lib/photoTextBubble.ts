import type { PhotoTextLayout } from '../../../packages/contracts/src/photoText';

// Metro bundles only tv/, so the app cannot import values from
// packages/contracts: this mirrors photoTextWordsInset and the cloud's puffs
// from cloudOutline, and photoTextBubble.test.ts checks both stay equal.

export function photoTextWordsInset(value: PhotoTextLayout) {
  if (value.mode !== 'bubble') return { left: 0.08, top: 0.08, right: 0.08, bottom: 0.08 };
  return value.shape === 'cloud'
    ? { left: 0.19, top: 0.17, right: 0.19, bottom: 0.35 }
    : { left: 0.08, top: 0.08, right: 0.08, bottom: 0.24 };
}

export function cloudPuffs(tail: 'left' | 'right') {
  const side = (x: number) => tail === 'left' ? x : 100 - x;
  return [{ cx: side(26), cy: 88, rx: 6, ry: 4.5 }, { cx: side(16), cy: 96, rx: 3.5, ry: 2.8 }];
}
