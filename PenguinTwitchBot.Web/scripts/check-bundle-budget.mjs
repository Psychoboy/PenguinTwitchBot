import { readFileSync } from 'node:fs';
import path from 'node:path';
import { gzipSync } from 'node:zlib';

const BUDGET_KB = Number(process.env.PTB_INITIAL_JS_BUDGET_KB ?? 240);
if (!Number.isFinite(BUDGET_KB) || BUDGET_KB < 0) {
  console.error(`Invalid PTB_INITIAL_JS_BUDGET_KB: ${process.env.PTB_INITIAL_JS_BUDGET_KB}`);
  process.exit(1);
}
const outDir = path.resolve(import.meta.dirname, '../../PenguinTwitchBot/wwwroot/app');
const html = readFileSync(path.join(outDir, 'index.html'), 'utf8');

const files = [...html.matchAll(/(?:src|href)="\/app\/(assets\/[^"]+\.js)"/g)].map((m) => m[1]);
if (files.length === 0) {
  console.error('No initial JS found in index.html. Run npm run build first.');
  process.exit(1);
}

let totalBytes = 0;
for (const file of files) {
  const size = gzipSync(readFileSync(path.join(outDir, file)), { level: 9 }).length;
  totalBytes += size;
  console.log(`${(size / 1024).toFixed(1).padStart(7)} KB  ${file}`);
}

const totalKb = totalBytes / 1024;
console.log(`Initial JS: ${totalKb.toFixed(1)} KB gzipped (budget ${BUDGET_KB} KB)`);
if (totalKb > BUDGET_KB) {
  console.error(`Initial JS is over budget by ${(totalKb - BUDGET_KB).toFixed(1)} KB.`);
  process.exit(1);
}
