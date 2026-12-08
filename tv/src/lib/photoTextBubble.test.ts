import assert from 'node:assert/strict';
import test from 'node:test';
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';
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

test('app code imports only types from outside tv/, which Metro cannot bundle', () => {
  const root = new URL('../', import.meta.url).pathname;
  const files: string[] = [];
  const walk = (dir: string) => {
    for (const name of readdirSync(dir)) {
      const path = join(dir, name);
      if (statSync(path).isDirectory()) walk(path);
      else if (/\.tsx?$/.test(name) && !/\.test\.tsx?$/.test(name)) files.push(path);
    }
  };
  walk(root);
  const offenders = files.filter((file) => readFileSync(file, 'utf8').split('\n').some((line) =>
    /^\s*(import|export)\b(?!\s+type\b).*from\s+['"](\.\.\/){3,}packages\//.test(line)));
  assert.deepEqual(offenders, []);
});
