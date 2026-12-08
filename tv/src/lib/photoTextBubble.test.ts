import assert from 'node:assert/strict';
import test from 'node:test';
import { cloudOutline, photoTextWordsInset as sharedInset, DEFAULT_PHOTO_TEXT }
  from '../../../packages/contracts/src/photoText.ts';
import { cloudPuffs, photoTextWordsInset } from './photoTextBubble.ts';

test('the TV bubble geometry mirrors the shared contract', () => {
  for (const mode of ['overlay', 'bubble'] as const)
    for (const shape of ['rect', 'cloud'] as const) {
      const layout = { ...DEFAULT_PHOTO_TEXT, mode, shape };
      assert.deepEqual(photoTextWordsInset(layout), sharedInset(layout));
    }
  for (const tail of ['left', 'right'] as const) assert.deepEqual(cloudPuffs(tail), cloudOutline(tail).puffs);
});

// The Metro boundary (no runtime import from outside tv/) is enforced by
// scripts/metroBoundary.test.mjs over the real syntax tree, and the real
// bundle is compiled by `npm run bundle:check` in CI.
