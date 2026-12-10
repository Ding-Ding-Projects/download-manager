const { contextBridge, ipcRenderer } = require('electron');

contextBridge.exposeInMainWorld('deployAssistant', {
  info: () => ipcRenderer.invoke('app:info'),
  windowControl: (action) => ipcRenderer.invoke('window:control', action),
  docker: () => ipcRenderer.invoke('env:docker'),
  portFree: (port) => ipcRenderer.invoke('env:portFree', port),
  newToken: () => ipcRenderer.invoke('env:newToken'),
  lanAddress: () => ipcRenderer.invoke('env:lan'),
  testSsh: (options) => ipcRenderer.invoke('ssh:test', options),
  pickKey: () => ipcRenderer.invoke('file:pickKey'),
  deploy: (target, options) => ipcRenderer.invoke('deploy:run', target, options),
  cancel: () => ipcRenderer.invoke('deploy:cancel'),
  onLog: (callback) => ipcRenderer.on('deploy:log', (_event, entry) => callback(entry)),
  instances: () => ipcRenderer.invoke('instances:list'),
  health: () => ipcRenderer.invoke('instances:health'),
  action: (id, action) => ipcRenderer.invoke('instances:action', id, action),
  addToApp: (id) => ipcRenderer.invoke('instances:addToApp', id)
});
