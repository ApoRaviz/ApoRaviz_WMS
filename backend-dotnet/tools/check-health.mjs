// Verify the local published or Compose API. This tool sends no credentials.
import assert from 'node:assert/strict';
import { setTimeout as delay } from 'node:timers/promises';

const base = 'http://127.0.0.1:5081/api/health';
const deadline = Date.now() + 45000;

async function probe(path) {
  const response = await fetch(base + path, {
    redirect: 'error',
    signal: AbortSignal.timeout(6500),
  });
  assert.equal(response.status, 200, path + ' returned ' + response.status);
  assert.match(response.headers.get('cache-control') ?? '', /no-store/);
  assert.deepEqual(await response.json(), { status: 'ok' });
}

while (true) {
  try {
    await probe('/ready');
    break;
  } catch (error) {
    if (Date.now() >= deadline) throw error;
    await delay(1500);
  }
}
await probe('/live');
await probe('');
console.log('Health, liveness and database readiness OK on 127.0.0.1:5081.');
