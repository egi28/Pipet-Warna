const { contextBridge, ipcRenderer } = require('electron');

contextBridge.exposeInMainWorld('pipet', {
  pickScreen: () => ipcRenderer.invoke('pick-screen-color'),
  setAlwaysOnTop: (on) => ipcRenderer.invoke('set-always-on-top', !!on)
});
