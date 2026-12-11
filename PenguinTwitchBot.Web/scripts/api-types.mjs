// Generates src/api/generated/schema.ts (not committed) from openapi/v1.json.
//   --refresh first regenerate openapi/v1.json from the backend controllers (needs the .NET SDK)
import { execFileSync } from 'node:child_process';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const webRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const repoRoot = resolve(webRoot, '..');
const specPath = join(webRoot, 'openapi', 'v1.json');
const outputPath = join(webRoot, 'src', 'api', 'generated', 'schema.ts');
const cli = join(webRoot, 'node_modules', 'openapi-typescript', 'bin', 'cli.js');

if (process.argv.includes('--refresh')) {
  execFileSync(
    'dotnet',
    ['test', 'PenguinTwitchBot.Test', '--filter', 'FullyQualifiedName~OpenApiDocumentTests.CommittedDocument'],
    { cwd: repoRoot, stdio: 'inherit', env: { ...process.env, UPDATE_OPENAPI: '1' } }
  );
}

execFileSync(process.execPath, [cli, specPath, '-o', outputPath], { cwd: webRoot, stdio: 'pipe' });
console.log(`Generated ${outputPath}`);
