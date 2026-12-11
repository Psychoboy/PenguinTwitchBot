// Generates src/api/generated/schema.ts from openapi/v1.json.
//   --check   fail if schema.ts is out of date instead of writing it
//   --refresh first regenerate openapi/v1.json from the backend controllers (needs the .NET SDK)
import { execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const webRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const repoRoot = resolve(webRoot, '..');
const specPath = join(webRoot, 'openapi', 'v1.json');
const outputPath = join(webRoot, 'src', 'api', 'generated', 'schema.ts');
const cli = join(webRoot, 'node_modules', 'openapi-typescript', 'bin', 'cli.js');
const args = new Set(process.argv.slice(2));

if (args.has('--refresh')) {
  execFileSync(
    'dotnet',
    ['test', 'PenguinTwitchBot.Test', '--filter', 'FullyQualifiedName~OpenApiDocumentTests.CommittedDocument'],
    { cwd: repoRoot, stdio: 'inherit', env: { ...process.env, UPDATE_OPENAPI: '1' } }
  );
}

const generate = (target) => execFileSync(process.execPath, [cli, specPath, '-o', target], { cwd: webRoot, stdio: 'pipe' });

if (!args.has('--check')) {
  generate(outputPath);
  console.log(`Wrote ${outputPath}`);
  process.exit(0);
}

const tempDir = mkdtempSync(join(tmpdir(), 'ptb-api-'));
try {
  const tempPath = join(tempDir, 'schema.ts');
  generate(tempPath);
  const normalize = (text) => text.replace(/\r\n/g, '\n');
  if (normalize(readFileSync(tempPath, 'utf8')) !== normalize(readFileSync(outputPath, 'utf8'))) {
    console.error('src/api/generated/schema.ts is out of date with openapi/v1.json. Run `npm run generate:api`.');
    process.exit(1);
  }
} finally {
  rmSync(tempDir, { recursive: true, force: true });
}
