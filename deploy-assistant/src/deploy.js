// Deployment targets for the Download Manager agent, and the record of instances this app created.
// Every deployment ends with a real health check against the agent's /api/status with its token;
// nothing is reported as deployed before that check answers.
const { spawn } = require('child_process');
const crypto = require('crypto');
const fs = require('fs');
const net = require('net');
const os = require('os');
const path = require('path');

const AGENT_PORT = 8765;
const IMAGE = 'download-manager-agent:local';

function newToken() {
  return crypto.randomBytes(32).toString('hex');
}

/** Runs a command, streaming each output line to log, and resolves with the exit code and output. */
function run(command, args, log, options = {}) {
  return new Promise((resolve, reject) => {
    log(`$ ${command} ${args.map((a) => (/\s/.test(a) ? `"${a}"` : a)).join(' ')}`);
    let child;
    try {
      child = spawn(command, args, { windowsHide: true, ...options });
    } catch (error) {
      reject(error);
      return;
    }
    let output = '';
    const forward = (chunk) => {
      const text = chunk.toString();
      output += text;
      for (const line of text.split(/\r?\n/)) if (line.trim()) log(line);
    };
    child.stdout?.on('data', forward);
    child.stderr?.on('data', forward);
    child.on('error', reject);
    child.on('close', (code) => resolve({ code, output }));
    options.signal?.addEventListener('abort', () => child.kill());
  });
}

async function dockerVersion() {
  try {
    const result = await run('docker', ['version', '--format', '{{.Server.Version}}'], () => {});
    return result.code === 0 ? result.output.trim() : null;
  } catch {
    return null;
  }
}

function portFree(port) {
  return new Promise((resolve) => {
    const server = net.createServer();
    server.once('error', () => resolve(false));
    server.once('listening', () => server.close(() => resolve(true)));
    server.listen(port, '0.0.0.0');
  });
}

/** The first IPv4 address other machines on the network can reach. */
function lanAddress() {
  for (const addresses of Object.values(os.networkInterfaces())) {
    for (const address of addresses || []) {
      if (address.family === 'IPv4' && !address.internal && !address.address.startsWith('169.254.')) return address.address;
    }
  }
  return '127.0.0.1';
}

/** Polls the agent until /api/status answers with the token, up to the time limit. */
async function waitForHealth(url, token, log, seconds = 90, signal) {
  const deadline = Date.now() + seconds * 1000;
  let last = 'no answer yet';
  while (Date.now() < deadline) {
    if (signal?.aborted) throw new Error('Cancelled.');
    try {
      const response = await fetch(`${url}/api/status`, { headers: { Authorization: `Bearer ${token}` }, signal: AbortSignal.timeout(4000) });
      if (response.ok) {
        const status = await response.json().catch(() => ({}));
        log(`Health check passed: ${url} answered ${response.status}.`);
        return status;
      }
      last = `HTTP ${response.status}`;
    } catch (error) {
      last = error.cause?.code || error.message;
    }
    await new Promise((resolve) => setTimeout(resolve, 2000));
  }
  throw new Error(`The agent did not answer its health check in ${seconds} seconds (${last}).`);
}

async function checkHealth(instance) {
  try {
    const response = await fetch(`${instance.url}/api/status`, { headers: { Authorization: `Bearer ${instance.token}` }, signal: AbortSignal.timeout(4000) });
    return { healthy: response.ok, detail: response.ok ? 'Answering' : `HTTP ${response.status}`, checkedAt: new Date().toISOString() };
  } catch (error) {
    return { healthy: false, detail: error.cause?.code || error.message, checkedAt: new Date().toISOString() };
  }
}

// ---- Container on this PC (Docker) ----------------------------------------------------------------

async function deployDocker(options, bundle, log, signal) {
  const name = `dm-agent-${options.name}`;
  const port = Number(options.port) || AGENT_PORT;
  const token = options.token || newToken();
  log('Step 1 of 4: checking Docker.');
  const version = await dockerVersion();
  if (!version) throw new Error('Docker is not running. Start Docker Desktop and try again.');
  log(`Docker ${version} is running.`);
  if (!(await portFree(port))) throw new Error(`Port ${port} is already in use on this PC. Choose another port.`);

  log('Step 2 of 4: building the agent image from the bundled source.');
  const build = ['build', '-t', IMAGE, '-f', 'src/DownloadManager.Agent/Dockerfile'];
  if (options.nordvpn) build.push('--build-arg', 'INSTALL_NORDVPN=true');
  build.push('.');
  const built = await run('docker', build, log, { cwd: path.join(bundle, 'source'), signal });
  if (built.code !== 0) throw new Error('Building the agent image failed. The log above shows why.');

  log('Step 3 of 4: starting the container.');
  const args = ['run', '-d', '--name', name, '--restart', 'unless-stopped', '-p', `${port}:8765`,
    '-e', `AGENT_TOKEN=${token}`, '-v', `${name}-data:/data`, '--label', 'com.dingdingprojects.download-manager=agent'];
  if (options.nordvpn) {
    args.push('--cap-add=NET_ADMIN', '--device', '/dev/net/tun');
    if (options.nordvpnToken) args.push('-e', `NORDVPN_TOKEN=${options.nordvpnToken}`);
  }
  args.push(IMAGE);
  const started = await run('docker', args, (line) => log(line.replaceAll(token, '••••').replaceAll(options.nordvpnToken || '\u0000', '••••')), { signal });
  if (started.code !== 0) throw new Error('Starting the container failed. The log above shows why.');

  log('Step 4 of 4: waiting for the health check.');
  const url = `http://${lanAddress()}:${port}`;
  await waitForHealth(`http://127.0.0.1:${port}`, token, log, 90, signal);
  return { target: 'docker', container: name, url, token, port };
}

async function dockerAction(instance, action, log) {
  const commands = { start: ['start'], stop: ['stop'], restart: ['restart'], remove: ['rm', '-f'], logs: ['logs', '--tail', '200'] };
  if (!commands[action]) throw new Error(`Unknown action ${action}.`);
  const result = await run('docker', [...commands[action], instance.container], log);
  if (action === 'remove' && result.code === 0) await run('docker', ['volume', 'rm', `${instance.container}-data`], log);
  if (result.code !== 0) throw new Error(`docker ${action} failed.`);
  return result.output;
}

// ---- Ubuntu or Debian over SSH ----------------------------------------------------------------------

function sshConnect(options) {
  const { Client } = require('ssh2');
  return new Promise((resolve, reject) => {
    const client = new Client();
    const config = { host: options.host, port: Number(options.sshPort) || 22, username: options.user, readyTimeout: 15000 };
    if (options.keyFile) config.privateKey = fs.readFileSync(options.keyFile);
    if (options.password) config.password = options.password;
    if (options.passphrase) config.passphrase = options.passphrase;
    client.on('ready', () => resolve(client)).on('error', reject).connect(config);
  });
}

function sshExec(client, command, log, stdin) {
  return new Promise((resolve, reject) => {
    client.exec(command, (error, stream) => {
      if (error) { reject(error); return; }
      let output = '';
      const forward = (chunk) => {
        output += chunk.toString();
        for (const line of chunk.toString().split(/\r?\n/)) if (line.trim()) log(line);
      };
      stream.on('data', forward).stderr.on('data', forward);
      stream.on('close', (code) => resolve({ code, output }));
      if (stdin !== undefined) stream.end(stdin);
    });
  });
}

function sshUpload(client, local, remote) {
  return new Promise((resolve, reject) => {
    client.sftp((error, sftp) => {
      if (error) { reject(error); return; }
      sftp.fastPut(local, remote, { mode: 0o755 }, (putError) => (putError ? reject(putError) : resolve()));
    });
  });
}

async function testSsh(options) {
  const client = await sshConnect(options);
  try {
    const os = await sshExec(client, '. /etc/os-release 2>/dev/null; echo "$PRETTY_NAME"; command -v systemctl >/dev/null && echo systemd; sudo -n true 2>/dev/null && echo sudo-ok || echo sudo-password', () => {});
    const lines = os.output.split(/\r?\n/).filter(Boolean);
    return { system: lines[0] || 'Unknown system', systemd: lines.includes('systemd'), sudo: lines.includes('sudo-ok') ? 'ok' : 'needs password' };
  } finally {
    client.end();
  }
}

async function deploySsh(options, bundle, log) {
  const binary = path.join(bundle, 'agents', 'linux-x64', 'download-manager-agent');
  if (!fs.existsSync(binary)) throw new Error('This build of the app has no Linux agent binary bundled. Use a release build.');
  const token = options.token || newToken();
  const port = Number(options.port) || AGENT_PORT;
  log(`Step 1 of 4: connecting to ${options.user}@${options.host}.`);
  const client = await sshConnect(options);
  try {
    const info = await testSsh(options);
    log(`${info.system} · ${info.systemd ? 'systemd' : 'no systemd'} · sudo ${info.sudo}.`);
    if (!info.systemd) throw new Error('The machine has no systemd, which the agent service needs.');
    log('Step 2 of 4: uploading the agent and its install script.');
    await sshExec(client, 'mkdir -p /tmp/dm-agent-install', log);
    await sshUpload(client, binary, '/tmp/dm-agent-install/download-manager-agent');
    await sshUpload(client, path.join(bundle, 'scripts', 'install-linux.sh'), '/tmp/dm-agent-install/install-linux.sh');
    log('Step 3 of 4: installing the service.');
    const sudo = info.sudo === 'ok' ? 'sudo -n' : 'sudo -S -p ""';
    const command = `${sudo} env AGENT_TOKEN=${token} AGENT_PORT=${port} sh /tmp/dm-agent-install/install-linux.sh /tmp/dm-agent-install/download-manager-agent${options.nordvpn ? ' --nordvpn' : ''}; status=$?; rm -rf /tmp/dm-agent-install; exit $status`;
    const masked = (line) => log(line.replaceAll(token, '••••'));
    const installed = await sshExec(client, command, masked, info.sudo === 'ok' ? undefined : `${options.password || ''}\n`);
    if (installed.code !== 0) throw new Error('The install script failed. The log above shows why.');
  } finally {
    client.end();
  }
  log('Step 4 of 4: waiting for the health check.');
  const url = `http://${options.host}:${port}`;
  await waitForHealth(url, token, log, 60);
  return { target: 'ssh', host: options.host, user: options.user, url, token, port };
}

// ---- Windows 11 or Windows Server on this PC --------------------------------------------------------

async function deployWindows(options, bundle, log) {
  if (process.platform !== 'win32') throw new Error('The Windows target installs on this PC, which needs Windows.');
  const binary = path.join(bundle, 'agents', 'win-x64', 'download-manager-agent.exe');
  if (!fs.existsSync(binary)) throw new Error('This build of the app has no Windows agent binary bundled. Use a release build.');
  const token = options.token || newToken();
  const port = Number(options.port) || AGENT_PORT;
  const script = path.join(bundle, 'scripts', 'install-windows.ps1');
  log('Step 1 of 3: asking Windows for administrator rights. Approve the prompt to continue.');
  // The UAC prompt belongs to the user; a declined prompt ends here without changing anything.
  // Paths travel in environment variables so no quoting can break them; the token is hexadecimal.
  const outer = "$a = '-NoProfile -ExecutionPolicy Bypass -File \"{0}\" -Binary \"{1}\" -Port {2} -Token {3}' -f $env:DM_SCRIPT, $env:DM_BINARY, $env:DM_PORT, $env:DM_TOKEN; "
    + '$p = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -WindowStyle Hidden -ArgumentList $a; exit $p.ExitCode';
  const env = { ...process.env, DM_SCRIPT: script, DM_BINARY: binary, DM_PORT: String(port), DM_TOKEN: token };
  const result = await run('powershell.exe', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-Command', outer], (line) => log(line.replaceAll(token, '••••')), { env });
  if (result.code !== 0) throw new Error('The service was not installed: the administrator prompt was declined or the script failed.');
  log('Step 2 of 3: the service is installed.');
  log('Step 3 of 3: waiting for the health check.');
  const url = `http://${lanAddress()}:${port}`;
  await waitForHealth(`http://127.0.0.1:${port}`, token, log, 60);
  return { target: 'windows', url, token, port };
}

// ---- Instance records ---------------------------------------------------------------------------------

class InstanceStore {
  constructor(file) {
    this.file = file;
  }

  list() {
    try {
      return JSON.parse(fs.readFileSync(this.file, 'utf8'));
    } catch {
      return [];
    }
  }

  save(instances) {
    fs.mkdirSync(path.dirname(this.file), { recursive: true });
    fs.writeFileSync(this.file + '.tmp', JSON.stringify(instances, null, 2));
    fs.renameSync(this.file + '.tmp', this.file);
  }

  add(instance) {
    const all = this.list();
    all.push({ id: crypto.randomUUID(), createdAt: new Date().toISOString(), ...instance });
    this.save(all);
    return all[all.length - 1];
  }

  remove(id) {
    this.save(this.list().filter((instance) => instance.id !== id));
  }
}

module.exports = { newToken, dockerVersion, portFree, lanAddress, checkHealth, deployDocker, dockerAction, testSsh, deploySsh, deployWindows, InstanceStore };
