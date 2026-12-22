import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import test from 'node:test';
import { checkEnvironment } from './bundleCheck.mjs';

const repoRoot = resolve(import.meta.dirname, '../..');
const ci = readFileSync(resolve(repoRoot, '.github/workflows/ci.yml'), 'utf8');
const pkg = JSON.parse(readFileSync(resolve(repoRoot, 'tv/package.json'), 'utf8'));
const job = ci.slice(ci.indexOf('  tv_bundle:'), ci.indexOf('\n  contracts:'));

test('pull-request CI compiles the real TV bundle', () => {
  assert.ok(job.length > 0, 'ci.yml must define the tv_bundle job');
  assert.match(job, /npm run bundle:check/);
  assert.equal(pkg.scripts['bundle:check'], 'node scripts/bundleCheck.mjs');
  // Compiles whenever the TV app, the shared contracts or bundling inputs change.
  assert.match(job, /\^\(tv\/\|packages\/contracts\/\|/);
});

test('the PR bundle check never signs or publishes an OTA', () => {
  assert.doesNotMatch(job, /secrets\.|bundle:ota|docker push|ghcr-push|NUBARCA_TV_OTA|environment:/);
  const env = checkEnvironment({
    NODE_ENV: 'production', NUBARCA_TV_OTA_CERTIFICATE: '/c', TV_OTA_PRIVATE_KEY_PATH: '/k',
    NUBARCA_PUBLIC_ORIGIN: 'https://example.invalid', PATH: '/bin',
  });
  assert.deepEqual(env, { PATH: '/bin' });
});
