(function () {
  'use strict';

  const listeners = new Map();
  let toastTimer = null;

  const state = {
    config: {},
    defaultHotkeys: {},
    tracks: [],
    dupesRemoved: 0,
    themes: [],
    outputDevices: [],
    inputDevices: [],
    currentIndex: -1,
    isPlaying: false,
    isPaused: false,
    currentTime: 0,
    duration: 0,
    micActive: false,
    micFormat: 'OFF',
    hearMyself: false,
    coverUrl: null,
    pixelFx: true,
    unifiedTilt3d: true,
    miniMode: false,
    diskShape: 'disk',
    coverMode: 'hd',
    playlistFilter: 'ALL',
    lyrics: [],
    lyricsSynced: false,
    meter: { left: 0, right: 0, peak: 0, micLevel: 0 },
    activeTab: 'player',
    activeSpFolder: 'ALL SOUNDS',
    captureMode: null // { type: 'sound'|'radial'|'hotkey', id?, key?, btnEl? }
  };

  function post(obj) {
    try {
      if (window.chrome && window.chrome.webview) {
        window.chrome.webview.postMessage(JSON.stringify(obj));
      }
    } catch (err) {
      console.error('postMessage failed:', err);
    }
  }

  function on(eventName, fn) {
    if (!listeners.has(eventName)) listeners.set(eventName, []);
    listeners.get(eventName).push(fn);
  }

  function emit(eventName, payload) {
    const arr = listeners.get(eventName);
    if (!arr) return;
    for (const fn of arr) {
      try { fn(payload); } catch (err) { console.error(`Handler error [${eventName}]:`, err); }
    }
  }

  function showToast(msg) {
    const el = document.getElementById('toast');
    if (!el) return;
    el.textContent = msg;
    el.style.display = 'block';
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => { el.style.display = 'none'; }, 2700);
  }

  function fmtTime(sec) {
    sec = Math.max(0, Math.floor(sec || 0));
    const m = Math.floor(sec / 60);
    const s = sec % 60;
    return String(m).padStart(2, '0') + ':' + String(s).padStart(2, '0');
  }

  function fmtHms(sec) {
    sec = Math.max(0, Math.floor(sec || 0));
    const h = Math.floor(sec / 3600);
    const m = Math.floor((sec % 3600) / 60);
    const s = sec % 60;
    return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
  }

  function escHtml(str) {
    return String(str || '').replace(/[&<>"']/g, (c) => ({
      '&': '&amp;',
      '<': '&lt;',
      '>': '&gt;',
      '"': '&quot;',
      "'": '&#39;'
    }[c]));
  }

  function hexToRgb(hex) {
    const m = /^#?([a-f\d]{2})([a-f\d]{2})([a-f\d]{2})$/i.exec((hex || '').trim());
    return m
      ? { r: parseInt(m[1], 16), g: parseInt(m[2], 16), b: parseInt(m[3], 16) }
      : { r: 62, g: 255, b: 125 };
  }

  function getCssVar(name, fallback) {
    const val = getComputedStyle(document.documentElement).getPropertyValue(name).trim();
    return val || fallback;
  }

  function setCaptureMode(modeObj) {
    state.captureMode = modeObj;
    post({ action: 'setHotkeyCapture', capturing: !!modeObj });
  }

  // Морфинг переключения вкладок
  function switchTab(name, btnEl) {
    state.activeTab = name;
    document.querySelectorAll('.nav-btn[data-tab]').forEach((b) => b.classList.remove('active'));
    const targetBtn = btnEl || document.getElementById('nav-' + name);
    if (targetBtn) targetBtn.classList.add('active');

    const ws = document.getElementById('workspace');
    let dx = 0;
    let dy = -36;
    if (ws && targetBtn) {
      const wsRect = ws.getBoundingClientRect();
      const bRect = targetBtn.getBoundingClientRect();
      dx = (bRect.left + bRect.width / 2) - (wsRect.left + wsRect.width / 2);
      dy = (bRect.top + bRect.height / 2) - (wsRect.top + wsRect.height / 2);
    }

    document.querySelectorAll('.view-panel').forEach((p) => {
      p.classList.remove('active', 'morph-in');
    });

    const panel = document.getElementById('view-' + name);
    if (panel) {
      panel.style.setProperty('--morph-dx', dx.toFixed(1) + 'px');
      panel.style.setProperty('--morph-dy', dy.toFixed(1) + 'px');
      panel.classList.add('active', 'morph-in');
    }

    emit('tabChanged', name);
  }

  function triggerPowerOff() {
    const shell = document.getElementById('crt-shell');
    if (shell) {
      shell.style.transform = '';
      shell.classList.remove('pre-boot', 'booting');
      shell.classList.add('shutting-down');
    }
    setTimeout(() => post({ action: 'closeNow' }), 430);
  }

  // Единый мягкий 3D-наклон всего окна (2.5° макс, чтобы кнопки не убегали)
  function applyUnifiedTiltState(enabled) {
    state.unifiedTilt3d = !!enabled;
    document.body.classList.toggle('tilt-active', state.unifiedTilt3d);
    const shell = document.getElementById('crt-shell');
    if (!state.unifiedTilt3d && shell) {
      shell.style.transform = '';
    }
  }

  function initWindowInteractions() {
    const shell = document.getElementById('crt-shell');

    // Перетаскивание окна за шапку и пустые области
    document.addEventListener('mousedown', (e) => {
      if (e.button !== 0) return;
      const tag = e.target.tagName;
      if (['BUTTON', 'INPUT', 'SELECT', 'OPTION', 'A', 'LABEL'].includes(tag)) return;
      if (e.target.closest('.track-row, .progress-wrap, .toggle-pill, .preset-card, .theme-card, #lyrics-body, .list-scroll, #playlist-scroll, .modal-dialog, .hotkey-item')) return;
      post({ action: 'drag' });
    });

    // Кнопки управления окном
    document.getElementById('btn-mini-mode')?.addEventListener('click', () => post({ action: 'toggleMini' }));
    document.getElementById('btn-win-min')?.addEventListener('click', () => post({ action: 'minimize' }));
    document.getElementById('btn-win-max')?.addEventListener('click', () => post({ action: 'maximize' }));
    document.getElementById('btn-win-close')?.addEventListener('click', triggerPowerOff);
    document.getElementById('mini-btn-expand')?.addEventListener('click', () => post({ action: 'toggleMini' }));
    document.getElementById('mini-btn-close')?.addEventListener('click', triggerPowerOff);

    // Вкладки навигации
    document.querySelectorAll('.nav-btn[data-tab]').forEach((btn) => {
      btn.addEventListener('click', () => switchTab(btn.dataset.tab, btn));
    });

    // Единый 3D-наклон всего окна
    document.addEventListener('mousemove', (e) => {
      if (!state.unifiedTilt3d || state.miniMode || !shell) return;
      if (shell.classList.contains('booting') || shell.classList.contains('shutting-down')) return;
      const nx = (e.clientX / Math.max(1, window.innerWidth)) - 0.5;
      const ny = (e.clientY / Math.max(1, window.innerHeight)) - 0.5;
      const rx = (-ny * 3.0).toFixed(2);
      const ry = (nx * 3.4).toFixed(2);
      shell.style.transform = `rotateX(${rx}deg) rotateY(${ry}deg)`;
    });

    document.addEventListener('mouseleave', () => {
      if (shell && !shell.classList.contains('shutting-down')) {
        shell.style.transform = '';
      }
    });
  }

  // Ресивер сообщений из C# WebView2
  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.addEventListener('message', (e) => {
      let msg = null;
      try {
        msg = typeof e.data === 'string' ? JSON.parse(e.data) : e.data;
      } catch {
        return;
      }
      if (!msg || !msg.type) return;

      if (msg.type === 'boot') {
        const shell = document.getElementById('crt-shell');
        if (shell) {
          shell.classList.remove('pre-boot', 'shutting-down');
          void shell.offsetWidth;
          shell.classList.add('booting');
          setTimeout(() => shell.classList.remove('booting'), 560);
        }
        return;
      }

      if (msg.type === 'powerOff') {
        triggerPowerOff();
        return;
      }

      if (msg.type === 'miniMode') {
        state.miniMode = !!msg.enabled;
        document.body.classList.toggle('mini-mode', state.miniMode);
        const shell = document.getElementById('crt-shell');
        if (state.miniMode && shell) shell.style.transform = '';
        emit('miniMode', state.miniMode);
        return;
      }

      if (msg.type === 'toast') {
        showToast(msg.message);
        return;
      }

      // Предварительно заполняем общий state до вызова слушателей всех модулей
      if (msg.type === 'init') {
        state.config = msg.config || {};
        state.defaultHotkeys = msg.defaultHotkeys || {};
        state.tracks = msg.tracks || [];
        state.dupesRemoved = msg.dupesRemoved || 0;
        state.themes = msg.themes || [];
        state.outputDevices = msg.outputDevices || [];
        state.inputDevices = msg.inputDevices || [];
        state.micActive = !!msg.micActive;
        state.micFormat = msg.micFormat || 'OFF';
        state.hearMyself = !!msg.hearMyself;
      }

      emit(msg.type, msg);
    });
  }

  window.RP = {
    state,
    post,
    on,
    emit,
    showToast,
    fmtTime,
    fmtHms,
    escHtml,
    hexToRgb,
    getCssVar,
    switchTab,
    triggerPowerOff,
    applyUnifiedTiltState,
    setCaptureMode
  };

  window.addEventListener('load', () => {
    initWindowInteractions();
    emit('domReady');
    post({ action: 'ready' });
  });
})();
