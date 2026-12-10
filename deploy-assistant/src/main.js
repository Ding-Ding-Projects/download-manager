// Main process: one frameless window, and the deployment work behind a narrow IPC surface.
const { app, BrowserWindow, ipcMain, dialog, shell, clipboard } = require('electron');
const path = require('path');
const fs = require('fs');
const deploy = require('./deploy');

if (require('electron-squirrel-startup')) app.quit();
if (!app.requestSingleInstanceLock()) app.quit();

const bundle = app.isPackaged ? path.join(process.resourcesPath, 'bundle') : path.join(__dirname, '..', 'bundle');
let store;
let window;
let running = null;

function createWindow() {
  window = new BrowserWindow({
    width: 1200,
    height: 780,
    minWidth: 900,
    minHeight: 600,
    frame: false,
    backgroundColor: '#0B1018',
    title: 'Download Manager Deploy Assistant',
    webPreferences: { preload: path.join(__dirname, 'preload.js'), contextIsolation: true, nodeIntegration: false, sandbox: true }
  });
  window.loadFile(path.join(__dirname, 'renderer', 'index.html'));
  window.webContents.setWindowOpenHandler(({ url }) => {
    if (/^https?:\/\//.test(url)) shell.openExternal(url);
    return { action: 'deny' };
  });
}

app.on('second-instance', () => {
  if (!window) return;
  if (window.isMinimized()) window.restore();
  window.focus();
});

app.whenReady().then(() => {
  store = new deploy.InstanceStore(path.join(app.getPath('userData'), 'instances.json'));
  createWindow();
});
app.on('window-all-closed', () => app.quit());

/** Recomputes the bundle's checksum so a deployment never runs from a damaged or changed bundle. */
function verifyBundle() {
  const crypto = require('crypto');
  const manifest = JSON.parse(fs.readFileSync(path.join(bundle, 'bundle.json'), 'utf8'));
  const files = [];
  const walk = (dir) => {
    for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
      const full = path.join(dir, entry.name);
      if (entry.isDirectory()) walk(full);
      else if (entry.name !== 'bundle.json' || dir !== bundle) files.push(path.relative(bundle, full).split(path.sep).join('/'));
    }
  };
  walk(bundle);
  files.sort();
  const hash = crypto.createHash('sha256');
  for (const file of files) hash.update(file).update(fs.readFileSync(path.join(bundle, file)));
  if (hash.digest('hex') !== manifest.sha256) throw new Error('The bundled agent source does not match its checksum. Reinstall the app.');
}

const send = (channel, payload) => window?.webContents.send(channel, payload);
const log = (line) => send('deploy:log', { at: new Date().toISOString(), line });

ipcMain.handle('app:info', () => {
  let source = null;
  try { source = JSON.parse(fs.readFileSync(path.join(bundle, 'bundle.json'), 'utf8')); } catch { /* development run */ }
  return {
    version: app.getVersion(),
    platform: process.platform,
    source,
    agents: {
      linux: fs.existsSync(path.join(bundle, 'agents', 'linux-x64', 'download-manager-agent')),
      windows: fs.existsSync(path.join(bundle, 'agents', 'win-x64', 'download-manager-agent.exe'))
    }
  };
});
ipcMain.handle('window:control', (_event, action) => {
  if (action === 'minimize') window.minimize();
  else if (action === 'maximize') window.isMaximized() ? window.unmaximize() : window.maximize();
  else if (action === 'close') window.close();
});
ipcMain.handle('env:docker', () => deploy.dockerVersion());
ipcMain.handle('env:portFree', (_event, port) => deploy.portFree(Number(port)));
ipcMain.handle('env:newToken', () => deploy.newToken());
ipcMain.handle('env:lan', () => deploy.lanAddress());
ipcMain.handle('ssh:test', (_event, options) => deploy.testSsh(options));
ipcMain.handle('file:pickKey', async () => {
  const result = await dialog.showOpenDialog(window, { title: 'Choose your SSH private key', properties: ['openFile', 'showHiddenFiles'] });
  return result.canceled ? null : result.filePaths[0];
});

ipcMain.handle('deploy:run', async (_event, target, options) => {
  if (running) throw new Error('A deployment is already running.');
  running = new AbortController();
  try {
    const bodies = { docker: deploy.deployDocker, ssh: deploy.deploySsh, windows: deploy.deployWindows };
    if (!bodies[target]) throw new Error('Unknown target.');
    verifyBundle();
    log('The bundled agent source matches its checksum.');
    const result = await bodies[target](options, bundle, log, running.signal);
    const instance = store.add({ name: options.name || target, ...result, version: app.getVersion() });
    return instance;
  } finally {
    running = null;
  }
});
ipcMain.handle('deploy:cancel', () => running?.abort());

ipcMain.handle('instances:list', () => store.list());
ipcMain.handle('instances:health', async () => {
  const instances = store.list();
  return Promise.all(instances.map(async (instance) => ({ id: instance.id, ...(await deploy.checkHealth(instance)) })));
});
ipcMain.handle('instances:action', async (_event, id, action) => {
  const instance = store.list().find((item) => item.id === id);
  if (!instance) throw new Error('That instance is no longer recorded.');
  if (action === 'open') return shell.openExternal(`${instance.url}/api/status`);
  if (action === 'copyLink') return clipboard.writeText(instance.url);
  if (action === 'copyToken') return clipboard.writeText(instance.token);
  if (action === 'forget') return store.remove(id);
  if (instance.target !== 'docker') throw new Error('Start, stop, logs and remove work for containers on this PC; manage services on other machines there.');
  const output = await deploy.dockerAction(instance, action, log);
  if (action === 'remove') store.remove(id);
  return output;
});
ipcMain.handle('instances:addToApp', (_event, id) => {
  // Download Manager reads download machines from its own settings; this copies the values it asks for.
  const instance = store.list().find((item) => item.id === id);
  if (!instance) throw new Error('That instance is no longer recorded.');
  clipboard.writeText(`${instance.url}\n${instance.token}`);
  return { url: instance.url };
});
