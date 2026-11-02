const { contextBridge, ipcRenderer } = require('electron');

contextBridge.exposeInMainWorld('picker', {
  onInit: (cb) => ipcRenderer.once('picker-init', (_event, data) => cb(data)),
  ready: () => ipcRenderer.send('picker-ready'),
  done: (hex) => ipcRenderer.send('picker-done', hex),
  cancel: () => ipcRenderer.send('picker-cancel')
});
