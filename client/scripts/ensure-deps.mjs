// Runs before `npm start`. On a fresh clone it installs the dependencies, so that starting the client
// really is one command. When node_modules is already there it does nothing.
import { execSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const projectRoot = fileURLToPath(new URL('..', import.meta.url));
const installed = existsSync(new URL('../node_modules/@angular/build/package.json', import.meta.url));

if (!installed) {
  console.log('First run: installing dependencies (npm ci). This takes a minute...');
  execSync('npm ci', { cwd: projectRoot, stdio: 'inherit' });
}
