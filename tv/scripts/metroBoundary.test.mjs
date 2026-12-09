import assert from 'node:assert/strict';
import test from 'node:test';
import { resolve } from 'node:path';
import { runtimeImportsOutside, scanTvApp } from './metroBoundary.mjs';

const root = resolve(import.meta.dirname, '..');
const file = resolve(root, 'src/lib/example.ts');
const outside = '../../../packages/contracts/src/photoText';
const hits = (source) => runtimeImportsOutside(file, source, root).map((hit) => hit.specifier);

test('the TV app reaches nothing outside tv/ at runtime', () => {
  assert.deepEqual(scanTvApp(), []);
});

test('type-only references are erased and allowed', () => {
  for (const source of [
    `import type { PhotoTextLayout } from '${outside}';`,
    `import { type PhotoTextLayout, type PhotoTextShape } from '${outside}';`,
    `export type { PhotoTextLayout } from '${outside}';`,
    `export { type PhotoTextLayout } from '${outside}';`,
    `let x: import('${outside}').PhotoTextLayout;`,
    `import {\n  type PhotoTextLayout,\n} from '${outside}';`,
  ]) assert.deepEqual(hits(source), [], source);
});

test('every runtime shape that leaves tv/ is refused', () => {
  for (const source of [
    `import { cloudOutline } from '${outside}';`,
    `import {\n  cloudOutline,\n  photoTextWordsInset,\n} from '${outside}';`,
    `import { type PhotoTextLayout, cloudOutline } from '${outside}';`,
    `import contracts from '${outside}';`,
    `import * as contracts from '${outside}';`,
    `import '${outside}';`,
    `export { cloudOutline } from '${outside}';`,
    `export * from '${outside}';`,
    `export * as contracts from '${outside}';`,
    `const m = await import('${outside}');`,
    `const m = require('${outside}');`,
    `import {\n  cloudOutline\n}\n  from\n  '../../../frontend/src/x';`,
  ]) assert.equal(hits(source).length, 1, source);
});

test('imports inside tv/ and packages from node_modules are fine', () => {
  assert.deepEqual(hits(`import { cloudPuffs } from './photoTextBubble';\nimport React from 'react';\nimport x from '../../src/api/tv';`), []);
});
