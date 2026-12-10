// Copies the agent source, the install scripts and any prebuilt agent binaries into bundle/,
// which ships inside the app, so every deployment works without a separate checkout.
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { execSync } = require('child_process');

const root = path.resolve(__dirname, '..', '..');
const bundle = path.resolve(__dirname, '..', 'bundle');
fs.rmSync(bundle, { recursive: true, force: true });
const copy = (from, to) => fs.cpSync(path.join(root, from), path.join(bundle, to), { recursive: true });
copy('src/DownloadManager.Agent', 'source/src/DownloadManager.Agent');
copy('scripts/agent', 'scripts');
for (const [runtime, name] of [['linux-x64', 'download-manager-agent'], ['win-x64', 'download-manager-agent.exe']]) {
  const built = path.join(root, 'artifacts', 'agent', runtime, name);
  if (fs.existsSync(built)) fs.cpSync(built, path.join(bundle, 'agents', runtime, name));
}
let commit = 'unknown';
try { commit = execSync('git rev-parse HEAD', { cwd: root }).toString().trim(); } catch { /* not a checkout */ }
const files = [];
const walk = (dir) => {
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) walk(full);
    else files.push(path.relative(bundle, full).split(path.sep).join('/'));
  }
};
walk(bundle);
files.sort();
const hash = crypto.createHash('sha256');
for (const file of files) hash.update(file).update(fs.readFileSync(path.join(bundle, file)));
fs.writeFileSync(path.join(bundle, 'bundle.json'), JSON.stringify({ commit, files: files.length, sha256: hash.digest('hex') }, null, 2));
console.log(`Bundled ${files.length} files from ${commit}`);
