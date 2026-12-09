#!/usr/bin/env node
// Compile the real Android/Fire TV bundle exactly as an OTA would (Metro +
// Hermes, `expo export --platform android`), without any signing material and
// without publishing anything. It exists so pull requests fail on what used to
// fail only at release: a module Metro cannot resolve, a syntax Hermes refuses.
import { mkdtempSync, readFileSync, rmSync, statSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { tmpdir } from 'node:os';
import { spawnSync } from 'node:child_process';

const tvRoot = resolve(import.meta.dirname, '..');

// A PR build never sees release inputs: no certificate, no key, no production
// origin. NODE_ENV stays unset so app.config.js does not demand them; the
// export is still a minified release bundle (`expo export` defaults to --no-dev).
export function checkEnvironment(env = process.env) {
  const clean = { ...env };
  for (const name of [
    'NODE_ENV', 'NUBARCA_TV_OTA_CERTIFICATE', 'TV_OTA_PRIVATE_KEY_PATH', 'NUBARCA_PUBLIC_ORIGIN',
    'NUBARCA_TV_RELEASE_STORE_FILE', 'NUBARCA_TV_RELEASE_STORE_PASSWORD',
    'NUBARCA_TV_RELEASE_KEY_ALIAS', 'NUBARCA_TV_RELEASE_KEY_PASSWORD',
  ]) delete clean[name];
  return clean;
}

export function assertExport(output) {
  const metadata = JSON.parse(readFileSync(join(output, 'metadata.json'), 'utf8'));
  const bundle = metadata?.fileMetadata?.android?.bundle;
  if (typeof bundle !== 'string' || !bundle.endsWith('.hbc')) throw new Error('Expo export produced no Hermes Android bundle');
  if (statSync(join(output, bundle)).size === 0) throw new Error('Expo export produced an empty Android bundle');
  return bundle;
}

if (process.argv[1] && resolve(process.argv[1]) === resolve(import.meta.filename)) {
  const output = mkdtempSync(join(tmpdir(), 'nubarca-tv-bundle-check-'));
  try {
    const result = spawnSync(process.platform === 'win32' ? 'npx.cmd' : 'npx',
      ['expo', 'export', '--platform', 'android', '--output-dir', output, '--clear'],
      { cwd: tvRoot, stdio: 'inherit', env: checkEnvironment() });
    if (result.error) throw result.error;
    if (result.status !== 0) throw new Error(`Expo export failed with status ${result.status}`);
    console.log(`TV bundle check: PASS (${assertExport(output)})`);
  } catch (error) {
    console.error(`TV bundle check failed: ${error instanceof Error ? error.message : error}`);
    process.exitCode = 1;
  } finally {
    rmSync(output, { recursive: true, force: true });
  }
}
