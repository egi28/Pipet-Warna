(function () {
  'use strict';

  var shot = document.getElementById('shot');
  var tool = document.getElementById('tool');
  var hud = document.getElementById('hud');
  var loupe = document.getElementById('loupe');
  var sw = document.getElementById('sw');
  var hexEl = document.getElementById('hex');
  var rgbEl = document.getElementById('rgb');
  var hint = document.getElementById('hint');
  var ctx = shot.getContext('2d', { willReadFrequently: true });
  var lctx = loupe.getContext('2d');

  var W = 0, H = 0, px = 0, py = 0, ready = false;
  var HUD_W = 130, HUD_H = 185, GAP_X = 38, GAP_Y = 26;

  function clamp(n, a, b) { return Math.min(b, Math.max(a, n)); }

  function colorAt(x, y) {
    var d = ctx.getImageData(x, y, 1, 1).data;
    var hex = '#' + [d[0], d[1], d[2]].map(function (v) {
      return v.toString(16).padStart(2, '0');
    }).join('').toUpperCase();
    return { hex: hex, rgb: d[0] + ', ' + d[1] + ', ' + d[2] };
  }

  function render(cx, cy) {
    var c = colorAt(px, py);
    tool.style.transform = 'translate(' + cx + 'px,' + cy + 'px)';

    lctx.imageSmoothingEnabled = false;
    lctx.fillStyle = '#222';
    lctx.fillRect(0, 0, 121, 121);
    lctx.drawImage(shot, px - 5, py - 5, 11, 11, 0, 0, 121, 121);

    sw.style.background = c.hex;
    hexEl.textContent = c.hex;
    rgbEl.textContent = c.rgb;

    var flipX = cx + GAP_X + HUD_W > window.innerWidth;
    var flipY = cy + GAP_Y + HUD_H > window.innerHeight;
    hud.style.transform = 'translate(' +
      (flipX ? -(GAP_X + HUD_W) : GAP_X) + 'px,' +
      (flipY ? -(GAP_Y + HUD_H) : GAP_Y) + 'px)';

    document.body.classList.add('live');
  }

  function fromClient(cx, cy) {
    px = clamp(Math.floor(cx * W / window.innerWidth), 0, W - 1);
    py = clamp(Math.floor(cy * H / window.innerHeight), 0, H - 1);
    render(cx, cy);
  }

  function fromPixel(x, y) {
    px = clamp(x, 0, W - 1);
    py = clamp(y, 0, H - 1);
    render((px + 0.5) * window.innerWidth / W, (py + 0.5) * window.innerHeight / H);
  }

  window.picker.onInit(function (data) {
    var img = new Image();
    img.onload = function () {
      W = img.naturalWidth;
      H = img.naturalHeight;
      shot.width = W;
      shot.height = H;
      ctx.drawImage(img, 0, 0);
      ready = true;
      window.picker.ready();
      setTimeout(function () { hint.classList.add('gone'); }, 5000);
    };
    img.onerror = function () { window.picker.cancel(); };
    img.src = data.image;
  });

  window.addEventListener('mousemove', function (e) {
    if (ready) fromClient(e.clientX, e.clientY);
  });

  window.addEventListener('mousedown', function (e) {
    if (!ready) return;
    if (e.button === 0) {
      if (!document.body.classList.contains('live')) fromClient(e.clientX, e.clientY);
      window.picker.done(colorAt(px, py).hex);
    } else if (e.button === 2) {
      window.picker.cancel();
    }
  });

  window.addEventListener('contextmenu', function (e) { e.preventDefault(); });

  window.addEventListener('keydown', function (e) {
    if (e.key === 'Escape') { window.picker.cancel(); return; }
    if (!ready) return;
    var step = e.shiftKey ? 10 : 1;
    var arrows = ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'];
    if (arrows.indexOf(e.key) !== -1 && !document.body.classList.contains('live')) fromPixel(px, py);
    if (e.key === 'ArrowLeft') fromPixel(px - step, py);
    else if (e.key === 'ArrowRight') fromPixel(px + step, py);
    else if (e.key === 'ArrowUp') fromPixel(px, py - step);
    else if (e.key === 'ArrowDown') fromPixel(px, py + step);
    else if (e.key === 'Enter' || e.key === ' ') window.picker.done(colorAt(px, py).hex);
    else return;
    e.preventDefault();
  });
})();
