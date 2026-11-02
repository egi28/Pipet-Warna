const {
  app, BrowserWindow, Menu, nativeTheme, shell, desktopCapturer, screen, ipcMain
} = require('electron');
const path = require('path');

let picking = null; // { finish, windows }

function createWindow() {
  const win = new BrowserWindow({
    width: 400,
    height: 680,
    minWidth: 340,
    minHeight: 480,
    title: 'Pipet Warna',
    icon: path.join(__dirname, 'icon.png'),
    autoHideMenuBar: true,
    backgroundColor: nativeTheme.shouldUseDarkColors ? '#0E1012' : '#F1F3F5',
    webPreferences: {
      preload: path.join(__dirname, 'preload.js'),
      contextIsolation: true,
      nodeIntegration: false,
      sandbox: true
    }
  });

  win.loadFile(path.join(__dirname, 'index.html'));

  win.webContents.setWindowOpenHandler(({ url }) => {
    if (/^https?:/i.test(url)) shell.openExternal(url);
    return { action: 'deny' };
  });
  win.webContents.on('will-navigate', (event, url) => {
    if (!url.startsWith('file://')) event.preventDefault();
  });
  return win;
}

/* ---------- pengambil warna layar ---------- */

async function captureDisplay(display) {
  const scale = display.scaleFactor || 1;
  const size = {
    width: Math.max(1, Math.round(display.size.width * scale)),
    height: Math.max(1, Math.round(display.size.height * scale))
  };
  const sources = await desktopCapturer.getSources({ types: ['screen'], thumbnailSize: size });
  const all = screen.getAllDisplays();
  let src = sources.find((s) => String(s.display_id) === String(display.id));
  if (!src) src = sources[all.findIndex((d) => d.id === display.id)] || sources[0];
  return src ? src.thumbnail : null;
}

function restoreOpener(opener) {
  if (opener && !opener.isDestroyed()) {
    opener.show();
    opener.focus();
  }
}

async function runPicker(opener) {
  if (picking) return null;

  if (opener && !opener.isDestroyed()) opener.hide();
  await new Promise((r) => setTimeout(r, 220));

  const displays = screen.getAllDisplays();
  const shots = [];
  for (const d of displays) {
    try {
      const img = await captureDisplay(d);
      shots.push(img && !img.isEmpty() ? img : null);
    } catch (err) {
      shots.push(null);
    }
  }
  if (!shots.some(Boolean)) {
    restoreOpener(opener);
    return null;
  }

  return new Promise((resolve) => {
    const windows = [];
    let done = false;
    let readyCount = 0;

    const finish = (hex) => {
      if (done) return;
      done = true;
      picking = null;
      clearTimeout(failSafe);
      windows.forEach((w) => { if (!w.isDestroyed()) w.destroy(); });
      restoreOpener(opener);
      resolve(hex || null);
    };

    const failSafe = setTimeout(() => { if (readyCount === 0) finish(null); }, 6000);
    picking = { finish, windows, markReady: () => { readyCount += 1; } };

    displays.forEach((d, i) => {
      const shot = shots[i];
      if (!shot) return;
      const pw = new BrowserWindow({
        x: d.bounds.x,
        y: d.bounds.y,
        width: d.bounds.width,
        height: d.bounds.height,
        show: false,
        frame: false,
        resizable: false,
        movable: false,
        minimizable: false,
        maximizable: false,
        fullscreenable: false,
        skipTaskbar: true,
        alwaysOnTop: true,
        hasShadow: false,
        backgroundColor: '#000000',
        webPreferences: {
          preload: path.join(__dirname, 'picker-preload.js'),
          contextIsolation: true,
          nodeIntegration: false,
          sandbox: true
        }
      });
      pw.setAlwaysOnTop(true, 'screen-saver');
      pw.setBounds(d.bounds);
      pw.loadFile(path.join(__dirname, 'picker.html'));
      pw.webContents.once('did-finish-load', () => {
        const size = shot.getSize();
        pw.webContents.send('picker-init', {
          image: shot.toDataURL(),
          width: size.width,
          height: size.height
        });
      });
      windows.push(pw);
    });

    if (windows.length === 0) finish(null);
  });
}

function fromPicker(event) {
  return picking && picking.windows.some((w) => !w.isDestroyed() && w.webContents === event.sender);
}

ipcMain.handle('pick-screen-color', (event) => runPicker(BrowserWindow.fromWebContents(event.sender)));

ipcMain.on('picker-ready', (event) => {
  if (!fromPicker(event)) return;
  picking.markReady();
  const w = BrowserWindow.fromWebContents(event.sender);
  if (w && !w.isDestroyed()) {
    w.show();
    w.focus();
  }
});

ipcMain.on('picker-done', (event, hex) => {
  if (!fromPicker(event)) return;
  if (typeof hex === 'string' && /^#[0-9A-Fa-f]{6}$/.test(hex)) picking.finish(hex.toUpperCase());
});

ipcMain.on('picker-cancel', (event) => {
  if (fromPicker(event)) picking.finish(null);
});

ipcMain.handle('set-always-on-top', (event, on) => {
  const w = BrowserWindow.fromWebContents(event.sender);
  if (!w) return false;
  w.setAlwaysOnTop(!!on);
  return w.isAlwaysOnTop();
});

/* ---------- aplikasi ---------- */

const template = [
  {
    label: 'Edit',
    submenu: [
      { role: 'undo' }, { role: 'redo' }, { type: 'separator' },
      { role: 'cut' }, { role: 'copy' }, { role: 'paste' }, { role: 'selectAll' }
    ]
  },
  {
    label: 'Tampilan',
    submenu: [
      { role: 'resetZoom' }, { role: 'zoomIn' }, { role: 'zoomOut' },
      { type: 'separator' }, { role: 'togglefullscreen' }
    ]
  }
];

if (!app.requestSingleInstanceLock()) {
  app.quit();
} else {
  app.on('second-instance', () => {
    const win = BrowserWindow.getAllWindows().find((w) => !picking || !picking.windows.includes(w));
    if (win) {
      if (win.isMinimized()) win.restore();
      win.show();
      win.focus();
    }
  });

  app.whenReady().then(() => {
    Menu.setApplicationMenu(Menu.buildFromTemplate(template));
    createWindow();
    app.on('activate', () => {
      if (BrowserWindow.getAllWindows().length === 0) createWindow();
    });
  });

  app.on('window-all-closed', () => {
    if (process.platform !== 'darwin') app.quit();
  });
}
