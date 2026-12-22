import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { chmodSync, mkdtempSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';

// scripts/ghcr-push.sh repeats only `docker push`. A fake docker fails the
// first FAIL_TIMES pushes with GHCR's "unknown blob" and logs every call.
const root = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const script = join(root, 'scripts/ghcr-push.sh');
const image = 'ghcr.io/owner/nubarca-api:0123456789abcdef0123456789abcdef01234567';

function run(failTimes, attempts = '3') {
  const dir = mkdtempSync(join(tmpdir(), 'ghcr-push-'));
  const log = join(dir, 'calls');
  writeFileSync(log, '');
  writeFileSync(join(dir, 'docker'), `#!/usr/bin/env bash
echo "$*" >> "${log}"
calls=$(wc -l < "${log}")
if [ "$calls" -le "$FAIL_TIMES" ]; then echo "unknown blob" >&2; exit 1; fi
`);
  chmodSync(join(dir, 'docker'), 0o755);
  const result = spawnSync('bash', [script, image], {
    encoding: 'utf8',
    env: { ...process.env, PATH: `${dir}:${process.env.PATH}`, FAIL_TIMES: String(failTimes),
      GHCR_PUSH_ATTEMPTS: attempts, GHCR_PUSH_DELAY_SECONDS: '0' },
  });
  return { ...result, calls: readFileSync(log, 'utf8').trim().split('\n').filter(Boolean) };
}

test('a clean push runs once', () => {
  const r = run(0);
  assert.equal(r.status, 0);
  assert.deepEqual(r.calls, [`push ${image}`]);
});

test('an unknown blob is retried with the same image and nothing else', () => {
  const r = run(2);
  assert.equal(r.status, 0, r.stderr);
  assert.deepEqual(r.calls, Array(3).fill(`push ${image}`));
  assert.match(r.stderr, /attempt 2 of 3/);
});

test('it gives up after the last attempt and fails the step', () => {
  const r = run(5);
  assert.equal(r.status, 1);
  assert.equal(r.calls.length, 3);
  assert.match(r.stderr, /failed 3 times/);
});

test('every workflow publishes through the retrying push', () => {
  const dir = join(root, '.github/workflows');
  for (const name of readdirSync(dir)) {
    const text = readFileSync(join(dir, name), 'utf8');
    assert.doesNotMatch(text, /\bdocker push\b/, `${name} still calls docker push directly`);
  }
});
