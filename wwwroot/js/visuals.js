(function () {
  'use strict';

  const RP = window.RP;
  const state = RP.state;

  // === Пиксельный диск (wwwroot/disc.png) и обложка трека ===
  const defaultDiscImg = new Image();
  let hasDefaultDiscImg = false;
  defaultDiscImg.onload = () => {
    hasDefaultDiscImg = true;
    renderCoverMode();
  };
  defaultDiscImg.src = 'disc.png';

  let coverImgObj = new Image();
  let hasCoverImg = false;
  let wheelAngle = 0;
  let wheelSpeed = 0;
  let slideOutTimer = null;

  // === Маскот-кот (активный и спящий) ===
  const CAT_PLAY_MAIN = [
`  /\\_/\\
 ( o.o )
  > ^ <
 ( - - - )
 ~~~~~~~~~`,
`  /\\_/\\
 ( ^.^ )
  > ^ <
 ( - - - )
 ~~~~~~~~~`,
`  /\\_/\\
 ( o.o )
  > w <
 (  ---  )
 ~~~~~~~~~`,
`  /\\_/\\
 ( ^.^ )
  > w <
 ( - - - )
 ~~~~~~~~~`
  ];

  const CAT_SLEEP_MAIN =
`  /\\_/\\
 ( -.- )
  > ^ <
 ( - - - )
 ~~~~~~~~~`;

  const CAT_PLAY_MINI = [
` /\\_/\\
( o.o )
 > ^ <`,
` /\\_/\\
( ^.^ )
 > w <`,
` /\\_/\\
( o.o )
 > w <`
  ];

  const CAT_SLEEP_MINI =
` /\\_/\\
( -.- )
 > ^ <`;

  let catFrameIdx = 0;

  // === Эквалайзеры-кубики вокруг кота ===
  const eqGroups = {
    mainLeft: [],
    mainRight: [],
    miniLeft: [],
    miniRight: []
  };
  let smoothL = 0;
  let smoothR = 0;

  function buildEqCubes(containerId, cols, rows) {
    const el = document.getElementById(containerId);
    if (!el) return [];
    el.innerHTML = '';
    const matrix = [];
    for (let c = 0; c < cols; c++) {
      const colEl = document.createElement('div');
      colEl.className = 'eq-col';
      const cubes = [];
      for (let r = 0; r < rows; r++) {
        const cube = document.createElement('div');
        cube.className = 'eq-cube';
        colEl.appendChild(cube);
        cubes.push(cube);
      }
      el.appendChild(colEl);
      matrix.push(cubes);
    }
    return matrix;
  }

  function updateEqGroup(matrix, level, phaseOffset) {
    if (!matrix.length) return;
    const now = performance.now() * 0.012;
    const cols = matrix.length;
    for (let c = 0; c < cols; c++) {
      const cubes = matrix[c];
      const rows = cubes.length;
      const wave = 0.72 + 0.35 * Math.sin(now + c * 1.45 + phaseOffset);
      const colVal = state.isPlaying ? Math.min(1, level * wave * 1.45) : 0;
      const litCount = state.isPlaying ? Math.round(colVal * rows) : 0;
      for (let r = 0; r < rows; r++) {
        cubes[r].classList.toggle('lit', r < litCount);
      }
    }
  }

  // === Новогодний снег по всему окну + гирлянда ===
  let snowEnabled = false;
  let snowColor = '#FFFFFF';
  let snowFlakes = [];
  let snowAnimId = null;

  function initSnowFlakes(w, h) {
    const count = Math.max(48, Math.min(95, Math.floor((w * h) / 14000)));
    snowFlakes = [];
    for (let i = 0; i < count; i++) {
      snowFlakes.push({
        x: Math.random() * w,
        y: Math.random() * h,
        r: 1.2 + Math.random() * 2.4,
        vy: 0.45 + Math.random() * 1.15,
        vx: (Math.random() - 0.5) * 0.5,
        alpha: 0.35 + Math.random() * 0.55,
        phase: Math.random() * Math.PI * 2
      });
    }
  }

  function resizeSnowCanvas() {
    const canvas = document.getElementById('snow-canvas');
    if (!canvas) return;
    canvas.width = window.innerWidth;
    canvas.height = window.innerHeight;
    if (snowEnabled) initSnowFlakes(canvas.width, canvas.height);
  }

  function snowLoop() {
    if (!snowEnabled) {
      snowAnimId = null;
      return;
    }
    const canvas = document.getElementById('snow-canvas');
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    const w = canvas.width;
    const h = canvas.height;
    ctx.clearRect(0, 0, w, h);

    ctx.fillStyle = snowColor;
    for (const f of snowFlakes) {
      f.y += f.vy;
      f.phase += 0.018;
      f.x += f.vx + Math.sin(f.phase) * 0.35;

      if (f.y > h + 4) {
        f.y = -4;
        f.x = Math.random() * w;
      }
      if (f.x < -6) f.x = w + 6;
      if (f.x > w + 6) f.x = -6;

      ctx.globalAlpha = f.alpha;
      const size = Math.max(2, Math.round(f.r * 1.6));
      ctx.fillRect(Math.round(f.x), Math.round(f.y), size, size);
    }
    ctx.globalAlpha = 1;
    snowAnimId = requestAnimationFrame(snowLoop);
  }

  function setHolidayEffects(theme) {
    const useSnow = !!(theme && theme.snow);
    const useGarland = !!(theme && theme.garland);
    snowColor = (theme && theme.snowColor) || '#E0FFFF';

    document.body.classList.toggle('snow-enabled', useSnow);
    document.body.classList.toggle('garland-enabled', useGarland);

    if (useGarland && theme.garlandColors && theme.garlandColors.length >= 4) {
      const root = document.documentElement.style;
      root.setProperty('--garland-c1', theme.garlandColors[0]);
      root.setProperty('--garland-c2', theme.garlandColors[1]);
      root.setProperty('--garland-c3', theme.garlandColors[2]);
      root.setProperty('--garland-c4', theme.garlandColors[3]);
    }

    const gBar = document.getElementById('garland-bar');
    if (gBar && useGarland && gBar.children.length === 0) {
      for (let i = 0; i < 28; i++) {
        const bulb = document.createElement('span');
        bulb.className = 'garland-bulb';
        gBar.appendChild(bulb);
      }
    }

    snowEnabled = useSnow;
    if (snowEnabled) {
      resizeSnowCanvas();
      if (!snowAnimId) snowAnimId = requestAnimationFrame(snowLoop);
    } else if (snowAnimId) {
      cancelAnimationFrame(snowAnimId);
      snowAnimId = null;
    }
  }

  // === Отрисовка вращающегося диска с обложкой по кругу, отверстием в центре и двусторонними бликами ===
  function drawDiscFrame() {
    const targetSpeed = state.isPlaying ? 0.044 : 0;
    wheelSpeed += (targetSpeed - wheelSpeed) * 0.055;
    wheelAngle = (wheelAngle + wheelSpeed) % (Math.PI * 2);

    const rpm = Math.round((wheelSpeed / 0.044) * 33);
    const rpmEl = document.getElementById('rpm-badge');
    if (rpmEl) rpmEl.textContent = rpm + ' RPM';

    const targetL = state.isPlaying ? (state.meter.left || 0) : 0;
    const targetR = state.isPlaying ? (state.meter.right || 0) : 0;
    smoothL = smoothL * 0.65 + targetL * 0.35;
    smoothR = smoothR * 0.65 + targetR * 0.35;

    if (state.miniMode) {
      updateEqGroup(eqGroups.miniLeft, smoothL, 0);
      updateEqGroup(eqGroups.miniRight, smoothR, 1.9);
    } else {
      updateEqGroup(eqGroups.mainLeft, smoothL, 0);
      updateEqGroup(eqGroups.mainRight, smoothR, 2.1);
    }

    if (!state.miniMode && state.activeTab === 'player' && state.diskShape === 'disk') {
      renderSpinningDisc();
    }

    requestAnimationFrame(drawDiscFrame);
  }

  function renderSpinningDisc() {
    const canvas = document.getElementById('vinyl-canvas');
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    const size = canvas.width;
    const half = size / 2;
    const outerR = half - 6;
    const holeR = Math.round(size * 0.115);

    const accent = RP.getCssVar('--accent', '#3EFF7D');
    const bg = RP.getCssVar('--bg', '#040B06');

    ctx.clearRect(0, 0, size, size);

    if (hasCoverImg) {
      ctx.save();
      ctx.translate(half, half);
      ctx.rotate(wheelAngle);

      ctx.beginPath();
      ctx.arc(0, 0, outerR, 0, Math.PI * 2);
      ctx.clip();

      const iw = coverImgObj.naturalWidth || coverImgObj.width;
      const ih = coverImgObj.naturalHeight || coverImgObj.height;
      const minSide = Math.min(iw, ih);
      const sx = (iw - minSide) / 2;
      const sy = (ih - minSide) / 2;
      ctx.drawImage(coverImgObj, sx, sy, minSide, minSide, -outerR, -outerR, outerR * 2, outerR * 2);

      ctx.strokeStyle = 'rgba(0, 0, 0, 0.22)';
      ctx.lineWidth = 1;
      for (let r = holeR + 18; r < outerR - 6; r += 11) {
        ctx.beginPath();
        ctx.arc(0, 0, r, 0, Math.PI * 2);
        ctx.stroke();
      }
      ctx.restore();

      drawDualGlossyHighlights(ctx, half, outerR, holeR);

      ctx.save();
      ctx.beginPath();
      ctx.arc(half, half, outerR, 0, Math.PI * 2);
      ctx.strokeStyle = accent;
      ctx.lineWidth = 2;
      ctx.stroke();

      ctx.beginPath();
      ctx.arc(half, half, holeR + 11, 0, Math.PI * 2);
      ctx.strokeStyle = 'rgba(255, 255, 255, 0.42)';
      ctx.lineWidth = 2;
      ctx.stroke();

      ctx.globalCompositeOperation = 'destination-out';
      ctx.beginPath();
      ctx.arc(half, half, holeR, 0, Math.PI * 2);
      ctx.fill();
      ctx.globalCompositeOperation = 'source-over';

      ctx.beginPath();
      ctx.arc(half, half, holeR, 0, Math.PI * 2);
      ctx.strokeStyle = accent;
      ctx.lineWidth = 2;
      ctx.stroke();
      ctx.restore();
    } else if (hasDefaultDiscImg) {
      ctx.save();
      ctx.translate(half, half);
      ctx.rotate(wheelAngle);
      ctx.imageSmoothingEnabled = !state.pixelFx;
      ctx.drawImage(defaultDiscImg, -outerR, -outerR, outerR * 2, outerR * 2);
      ctx.restore();

      drawDualGlossyHighlights(ctx, half, outerR, holeR, 0.55);
    } else {
      ctx.save();
      ctx.translate(half, half);
      ctx.rotate(wheelAngle);
      ctx.beginPath();
      ctx.arc(0, 0, outerR, 0, Math.PI * 2);
      ctx.fillStyle = bg;
      ctx.fill();
      ctx.strokeStyle = accent;
      ctx.lineWidth = 3;
      ctx.stroke();
      ctx.beginPath();
      ctx.arc(0, 0, holeR, 0, Math.PI * 2);
      ctx.stroke();
      ctx.restore();
    }

    if (state.pixelFx && wheelSpeed > 0.002 && hasCoverImg) {
      const tmp = document.createElement('canvas');
      tmp.width = 68;
      tmp.height = 68;
      const tctx = tmp.getContext('2d');
      tctx.drawImage(canvas, 0, 0, 68, 68);
      ctx.save();
      ctx.imageSmoothingEnabled = false;
      ctx.clearRect(0, 0, size, size);
      ctx.drawImage(tmp, 0, 0, size, size);
      ctx.restore();
    }
  }

  function drawDualGlossyHighlights(ctx, half, outerR, holeR, strength = 1.0) {
    ctx.save();
    ctx.translate(half, half);
    ctx.beginPath();
    ctx.arc(0, 0, outerR - 1, 0, Math.PI * 2);
    ctx.arc(0, 0, holeR + 2, 0, Math.PI * 2, true);
    ctx.clip('evenodd');

    drawSpecularWedge(ctx, -2.35, -1.65, outerR, 0.28 * strength);
    drawSpecularWedge(ctx, -2.18, -1.85, outerR, 0.22 * strength);

    drawSpecularWedge(ctx, 0.78, 1.48, outerR, 0.24 * strength);
    drawSpecularWedge(ctx, 0.96, 1.28, outerR, 0.18 * strength);

    ctx.restore();
  }

  function drawSpecularWedge(ctx, a1, a2, radius, alpha) {
    const grad = ctx.createRadialGradient(0, 0, radius * 0.18, 0, 0, radius);
    grad.addColorStop(0, `rgba(255, 255, 255, ${(alpha * 0.35).toFixed(3)})`);
    grad.addColorStop(0.55, `rgba(255, 255, 255, ${alpha.toFixed(3)})`);
    grad.addColorStop(1, 'rgba(255, 255, 255, 0)');

    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.arc(0, 0, radius, a1, a2);
    ctx.closePath();
    ctx.fillStyle = grad;
    ctx.fill();
  }

  // === Режим квадратной обложки (HD / PIXEL / ASCII) ===
  function renderCoverMode() {
    const imgEl = document.getElementById('cover-hd-img');
    const pxCanvas = document.getElementById('cover-pixel-canvas');
    const asciiPre = document.getElementById('cover-ascii-pre');
    if (!imgEl || !pxCanvas || !asciiPre) return;

    imgEl.style.display = 'none';
    pxCanvas.style.display = 'none';
    asciiPre.style.display = 'none';

    const accent = RP.getCssVar('--accent', '#3EFF7D');
    const srcImg = hasCoverImg ? coverImgObj : (hasDefaultDiscImg ? defaultDiscImg : null);

    if (state.coverMode === 'hd') {
      if (hasCoverImg && state.coverUrl) {
        imgEl.src = state.coverUrl;
        imgEl.style.display = 'block';
      } else if (hasDefaultDiscImg) {
        imgEl.src = 'disc.png';
        imgEl.style.display = 'block';
      } else {
        pxCanvas.style.display = 'block';
        drawFallbackCover(pxCanvas, accent);
      }
    } else if (state.coverMode === 'pixel') {
      pxCanvas.style.display = 'block';
      const ctx = pxCanvas.getContext('2d');
      ctx.clearRect(0, 0, pxCanvas.width, pxCanvas.height);
      if (srcImg) {
        ctx.drawImage(srcImg, 0, 0, pxCanvas.width, pxCanvas.height);
        const idata = ctx.getImageData(0, 0, pxCanvas.width, pxCanvas.height);
        const rgb = RP.hexToRgb(accent);
        for (let i = 0; i < idata.data.length; i += 4) {
          const lum = (0.299 * idata.data[i] + 0.587 * idata.data[i + 1] + 0.114 * idata.data[i + 2]) / 255;
          idata.data[i] = Math.round(rgb.r * lum);
          idata.data[i + 1] = Math.round(rgb.g * lum);
          idata.data[i + 2] = Math.round(rgb.b * lum);
        }
        ctx.putImageData(idata, 0, 0);
      } else {
        drawFallbackCover(pxCanvas, accent);
      }
    } else if (state.coverMode === 'ascii') {
      asciiPre.style.display = 'block';
      const tmp = document.createElement('canvas');
      tmp.width = 42;
      tmp.height = 28;
      const tctx = tmp.getContext('2d');
      if (srcImg) tctx.drawImage(srcImg, 0, 0, 42, 28);
      else drawFallbackCover(tmp, accent);
      const d = tctx.getImageData(0, 0, 42, 28).data;
      const chars = ' .:-=+*#%@';
      let out = '';
      for (let y = 0; y < 28; y++) {
        for (let x = 0; x < 42; x++) {
          const idx = (y * 42 + x) * 4;
          const lum = (0.299 * d[idx] + 0.587 * d[idx + 1] + 0.114 * d[idx + 2]) / 255;
          out += chars[Math.min(chars.length - 1, Math.floor(lum * chars.length))];
        }
        out += '\n';
      }
      asciiPre.textContent = out;
    }
  }

  function drawFallbackCover(canvas, accent) {
    const ctx = canvas.getContext('2d');
    const w = canvas.width;
    const h = canvas.height;
    ctx.fillStyle = '#041208';
    ctx.fillRect(0, 0, w, h);
    ctx.strokeStyle = accent;
    ctx.lineWidth = Math.max(1, w / 26);
    ctx.beginPath();
    ctx.arc(w / 2, h / 2, w * 0.38, 0, Math.PI * 2);
    ctx.stroke();
    ctx.beginPath();
    ctx.arc(w / 2, h / 2, w * 0.11, 0, Math.PI * 2);
    ctx.stroke();
  }

  // === Морфинг DISK <-> COVER и выезд кнопок ASCII / PIXEL / HD ===
  function updateDiskShapeUi() {
    const isCover = state.diskShape === 'cover';
    const frame = document.getElementById('media-morph-frame');
    const sw = document.getElementById('shape-switch');
    const drawer = document.getElementById('cover-modes-drawer');

    if (frame) {
      frame.classList.toggle('mode-cover', isCover);
      frame.classList.toggle('mode-disk', !isCover);
    }
    if (sw) sw.classList.toggle('on', isCover);
    if (drawer) drawer.classList.toggle('open', isCover);

    if (isCover) renderCoverMode();
  }

  function setCoverMode(mode, notifyBackend = true) {
    state.coverMode = mode || 'hd';
    ['ascii', 'pixel', 'hd'].forEach((m) => {
      document.getElementById('cm-' + m)?.classList.toggle('active', m === state.coverMode);
    });
    renderCoverMode();
    if (notifyBackend) RP.post({ action: 'setVisualPrefs', coverMode: state.coverMode });
  }

  // === Смена трека: старый диск уезжает влево, новый выезжает справа ===
  function animateTrackDiscSwap(newCoverUrl) {
    const trackEl = document.getElementById('disk-slide-track');
    const applyNewMedia = () => {
      state.coverUrl = newCoverUrl || null;
      if (state.coverUrl) {
        const img = new Image();
        img.onload = () => {
          coverImgObj = img;
          hasCoverImg = true;
          renderCoverMode();
        };
        img.src = state.coverUrl;
      } else {
        hasCoverImg = false;
        renderCoverMode();
      }
    };

    if (!trackEl) {
      applyNewMedia();
      return;
    }

    clearTimeout(slideOutTimer);
    trackEl.classList.remove('slide-in-right', 'slide-out-left');
    void trackEl.offsetWidth;
    trackEl.classList.add('slide-out-left');

    slideOutTimer = setTimeout(() => {
      applyNewMedia();
      trackEl.classList.remove('slide-out-left');
      void trackEl.offsetWidth;
      trackEl.classList.add('slide-in-right');
      setTimeout(() => trackEl.classList.remove('slide-in-right'), 360);
    }, 220);
  }

  // === Анимация кота и сна Zzz ===
  function syncCatSleepState() {
    const sleeping = !state.isPlaying;
    const mainZzz = document.getElementById('main-cat-zzz');
    const miniZzz = document.getElementById('mini-cat-zzz');
    const mainCat = document.getElementById('ascii-cat');
    const miniCat = document.getElementById('mini-ascii-cat');

    mainZzz?.classList.toggle('sleeping', sleeping);
    miniZzz?.classList.toggle('sleeping', sleeping);

    if (sleeping) {
      if (mainCat) mainCat.textContent = CAT_SLEEP_MAIN;
      if (miniCat) miniCat.textContent = CAT_SLEEP_MINI;
    }
  }

  setInterval(() => {
    if (!state.isPlaying) {
      syncCatSleepState();
      return;
    }
    catFrameIdx++;
    const mainCat = document.getElementById('ascii-cat');
    const miniCat = document.getElementById('mini-ascii-cat');
    if (mainCat) mainCat.textContent = CAT_PLAY_MAIN[catFrameIdx % CAT_PLAY_MAIN.length];
    if (miniCat) miniCat.textContent = CAT_PLAY_MINI[catFrameIdx % CAT_PLAY_MINI.length];
  }, 420);

  RP.on('domReady', () => {
    eqGroups.mainLeft = buildEqCubes('main-eq-left', 3, 7);
    eqGroups.mainRight = buildEqCubes('main-eq-right', 3, 7);
    eqGroups.miniLeft = buildEqCubes('mini-eq-left', 2, 7);
    eqGroups.miniRight = buildEqCubes('mini-eq-right', 2, 7);

    document.getElementById('btn-toggle-shape')?.addEventListener('click', () => {
      state.diskShape = state.diskShape === 'disk' ? 'cover' : 'disk';
      updateDiskShapeUi();
      RP.post({ action: 'setVisualPrefs', diskShape: state.diskShape });
    });

    document.querySelectorAll('[data-cm]').forEach((btn) => {
      btn.addEventListener('click', () => setCoverMode(btn.dataset.cm, true));
    });

    document.getElementById('btn-pixelfx')?.addEventListener('click', () => {
      state.pixelFx = !state.pixelFx;
      const b = document.getElementById('btn-pixelfx');
      if (b) {
        b.textContent = state.pixelFx ? '[ PIXEL FX: ON ]' : '[ PIXEL FX: OFF ]';
        b.classList.toggle('active', state.pixelFx);
      }
    });

    window.addEventListener('resize', resizeSnowCanvas);
    syncCatSleepState();
    requestAnimationFrame(drawDiscFrame);
  });

  RP.on('init', (msg) => {
    const cfg = msg.config || {};
    state.diskShape = cfg.DiskShape || 'disk';
    state.coverMode = cfg.CoverMode || 'hd';
    updateDiskShapeUi();
    setCoverMode(state.coverMode, false);
  });

  RP.on('state', () => {
    syncCatSleepState();
  });

  RP.on('trackMedia', (msg) => {
    animateTrackDiscSwap(msg.cover || null);
  });

  RP.on('meter', (msg) => {
    state.meter.left = msg.left || 0;
    state.meter.right = msg.right || 0;
    state.meter.peak = msg.peak || 0;
    state.meter.micLevel = msg.micLevel || 0;
  });

  RP.on('themeApplied', (theme) => {
    setHolidayEffects(theme);
    renderCoverMode();
  });

  RP.visuals = {
    updateDiskShapeUi,
    setCoverMode,
    renderCoverMode,
    setHolidayEffects
  };
})();

(function () {
  function syncMediaSize() {
    const wrap = document.querySelector('.disk-stage-wrap');
    if (!wrap) return;
    const r = wrap.getBoundingClientRect();
    const sz = Math.max(180, Math.min(420, Math.floor(Math.min(r.width - 16, r.height - 16))));
    wrap.style.setProperty('--media-size', sz + 'px');
  }
  window.addEventListener('load', () => {
    syncMediaSize();
    const wrap = document.querySelector('.disk-stage-wrap');
    if (wrap && typeof ResizeObserver !== 'undefined') new ResizeObserver(syncMediaSize).observe(wrap);
  });
  window.addEventListener('resize', syncMediaSize);
})();
