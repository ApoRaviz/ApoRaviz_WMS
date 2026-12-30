import { randomBytes } from 'node:crypto';
import { mkdir, writeFile } from 'node:fs/promises';

const local = new URL('../../.local/', import.meta.url);
await mkdir(local, { recursive: true });
try {
  await writeFile(new URL('foundation.env', local),
    'FOUNDATION_DB_PASSWORD=' + randomBytes(32).toString('hex') + '\n',
    { flag: 'wx', mode: 0o600 });
  console.log('Generated local test credentials in .local/foundation.env.');
} catch (error) {
  if (error.code !== 'EEXIST') throw error;
  console.log('Keeping existing .local/foundation.env.');
}
