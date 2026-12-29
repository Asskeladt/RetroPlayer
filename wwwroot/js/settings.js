(function () {
  'use strict';

  const RP = window.RP;
  const state = RP.state;
  const WIZARD_LS_KEY = 'retroplayer_v4_wizard_done';
  let currentPythonUrl = 'https://www.python.org/downloads/';

  const HOTKEY_META = {
    tabPlayer:     { title: 'Вкладка F1: PLAYER',         hint: 'Локальная (окно)' },
    tabSoundpad:   { title: 'Вкладка F3: SOUNDPAD',       hint: 'Локальная (окно)' },
    tabVoicemod:   { title: 'Вкладка F5: VOICE MOD',      hint: 'Локальная (окно)' },
    tabSearch:     { title: 'Вкладка F7: SEARCH',         hint: 'Локальная (окно)' },
    tabSettings:   { title: 'Вкладка F9: SETTINGS',       hint: 'Локальная (окно)' },
    saveSettings:  { title: 'Сохранить настройки',        hint: 'Локальная (окно)' },
    playPause:     { title: 'Play / Pause',               hint: 'Глобальная / локальная' },
    nextTrack:     { title: 'Следующий трек',             hint: 'Глобальная (поверх игр)' },
    prevTrack:     { title: 'Предыдущий трек',            hint: 'Глобальная (поверх игр)' },
    stopTrack:     { title: 'Стоп трека',                 hint: 'Глобальная (поверх игр)' },
    toggleMic:     { title: 'Вкл / Выкл микрофон',        hint: 'Глобальная (поверх игр)' },
    toggleMonitor: { title: 'Monitor (Hear Myself)',      hint: 'Глобальная (поверх игр)' },
    stopAllSfx:    { title: 'Стоп всех звуков Soundpad',  hint: 'Глобальная (поверх игр)' }
  };

  function applyThemeById(themeId) {
    const th = state.themes.find((t) => t.id === themeId) || state.themes[0];
    if (!th) return;

    const root = document.documentElement.style;
    if (th.colors) {
      root.setProperty('--bg', th.colors.bg || '#040B06');
      root.setProperty('--panel-bg', th.colors.panelBg || '#061109');
      root.setProperty('--accent', th.colors.accent || '#3EFF7D');
      root.setProperty('--accent-dim', th.colors.accentDim || '#1D7A3E');
      root.setProperty('--text', th.colors.text || '#C8FFD9');
      root.setProperty('--border', th.colors.border || '#26A854');
      root.setProperty('--glow', th.colors.glow || 'rgba(62, 255, 125, 0.35)');
    }
    if (th.font) root.setProperty('--font', th.font);
    document.body.classList.toggle('no-scanlines', th.crtScanlines === false);

    const navTheme = document.getElementById('nav-theme');
    if (navTheme) navTheme.textContent = `[ THEME: ${th.name || th.id} ]`;

    if (th.layout) {
      const grid = document.getElementById('player-grid');
      const colMap = {
        disk: document.getElementById('col-disk'),
        center: document.getElementById('col-center'),
        playlist: document.getElementById('col-playlist')
      };
      const vis = th.layout.visible || {};
      if (colMap.disk) colMap.disk.style.display = vis.disk === false ? 'none' : 'flex';
      if (colMap.playlist) colMap.playlist.style.display = vis.playlist === false ? 'none' : 'flex';

      const mascotEl = document.getElementById('block-mascot');
      const lyricsEl = document.getElementById('block-lyrics');
      if (mascotEl) mascotEl.style.display = vis.mascot === false ? 'none' : 'flex';
      if (lyricsEl) lyricsEl.style.display = vis.lyrics === false ? 'none' : 'flex';

      const order = th.layout.columns || ['disk', 'center', 'playlist'];
      order.forEach((key, idx) => {
        if (colMap[key]) colMap[key].style.order = String(idx);
      });
      if (grid && th.layout.widths && th.layout.widths.length === 3) {
        grid.style.setProperty('--col-widths', th.layout.widths.join(' '));
      }
    }

    const banner = document.getElementById('custom-banner');
    if (banner) {
      if (th.customBanner) {
        banner.textContent = th.customBanner;
        banner.style.display = 'block';
      } else {
        banner.style.display = 'none';
      }
    }

    RP.emit('themeApplied', th);
  }

  function renderThemeList() {
    const box = document.getElementById('theme-list');
    if (!box) return;
    box.innerHTML = '';

    state.themes.forEach((th) => {
      const card = document.createElement('div');
      const isAct = state.config.ThemeId === th.id;
      card.className = 'theme-card' + (isAct ? ' active' : '');
      const acc = th.colors?.accent || '#3EFF7D';
      const badge = th.snow ? ' ❄' : '';
      card.innerHTML = `
        <div><span class="swatch" style="background:${acc};"></span><b>${RP.escHtml(th.name)}${badge}</b> <span class="dim-text">by ${RP.escHtml(th.author || 'Custom')}</span></div>
        <span style="font-size:11px;color:var(--accent);">${isAct ? '[ ACTIVE ]' : '[ APPLY ]'}</span>
      `;
      card.addEventListener('click', () => {
        state.config.ThemeId = th.id;
        applyThemeById(th.id);
        RP.post({ action: 'setTheme', themeId: th.id });
        renderThemeList();
      });
      box.appendChild(card);
    });
  }

  function openThemeModal() {
    renderThemeList();
    document.getElementById('theme-modal')?.classList.add('open');
  }

  function closeThemeModal() {
    document.getElementById('theme-modal')?.classList.remove('open');
  }

  function syncMonitorBtn() {
    const on = !!state.config.HearMyself;
    const btn = document.getElementById('btn-monitor-live');
    if (btn) {
      btn.textContent = on ? '[ MONITOR (HEAR MYSELF): ON ]' : '[ MONITOR (HEAR MYSELF): OFF ]';
      btn.classList.toggle('active', on);
    }
  }

  function syncF9RoutingButtons() {
    const rMusic = document.getElementById('set-route-music');
    const rSfxMic = document.getElementById('set-route-sfx-mic');
    const rSfxLoc = document.getElementById('set-route-sfx-local');

    if (rMusic) {
      rMusic.textContent = 'MUSIC → VB-CABLE: ' + (state.config.PlayMusicToMic ? 'ON' : 'OFF');
      rMusic.classList.toggle('active', !!state.config.PlayMusicToMic);
    }
    if (rSfxMic) {
      rSfxMic.textContent = 'SFX → VB-CABLE: ' + (state.config.PlaySfxToMic ? 'ON' : 'OFF');
      rSfxMic.classList.toggle('active', !!state.config.PlaySfxToMic);
    }
    if (rSfxLoc) {
      rSfxLoc.textContent = 'SFX → HEADPHONES: ' + (state.config.HearSfxLocal ? 'ON' : 'OFF');
      rSfxLoc.classList.toggle('active', !!state.config.HearSfxLocal);
    }
  }

  function syncUnifiedTiltBtn() {
    const btn = document.getElementById('btn-unified-tilt');
    if (btn) {
      btn.textContent = state.unifiedTilt3d ? '[ UNIFIED 3D TILT: ON ]' : '[ UNIFIED 3D TILT: OFF ]';
      btn.classList.toggle('active', state.unifiedTilt3d);
    }
  }

  function populateDevices() {
    const outHtml = (state.outputDevices || [])
      .map((d) => `<option value="${d.id}">${RP.escHtml(d.name)}</option>`)
      .join('');
    const inHtml = (state.inputDevices || [])
      .map((d) => `<option value="${d.id}">${RP.escHtml(d.name)}</option>`)
      .join('');

    const pairs = [
      ['set-local-dev', outHtml, state.config.LocalDeviceId ?? -1],
      ['set-mic-out', outHtml, state.config.MicOutputDeviceId ?? -1],
      ['set-mic-in', inHtml, state.config.MicInputDeviceId ?? 0],
      ['wiz-local-dev', outHtml, state.config.LocalDeviceId ?? -1],
      ['wiz-mic-out', outHtml, state.config.MicOutputDeviceId ?? -1],
      ['wiz-mic-in', inHtml, state.config.MicInputDeviceId ?? 0]
    ];

    pairs.forEach(([id, html, val]) => {
      const sel = document.getElementById(id);
      if (!sel) return;
      sel.innerHTML = html;
      sel.value = String(val);
    });

    const sr = document.getElementById('set-sample-rate');
    if (sr) sr.value = String(state.config.MicSampleRate || 48000);
    const nr = document.getElementById('set-nr');
    if (nr) nr.checked = state.config.NoiseReduction !== false;
    const gain = document.getElementById('set-gain');
    if (gain) gain.value = String(state.config.MicGainDb || 0);
    const wh = document.getElementById('set-whisper');
    if (wh) wh.value = state.config.WhisperModel || 'base';
  }

  function saveAllSettings() {
    const payload = {
      action: 'saveSettings',
      localDeviceId: parseInt(document.getElementById('set-local-dev')?.value ?? '-1', 10),
      micOutputDeviceId: parseInt(document.getElementById('set-mic-out')?.value ?? '-1', 10),
      micInputDeviceId: parseInt(document.getElementById('set-mic-in')?.value ?? '0', 10),
      micSampleRate: parseInt(document.getElementById('set-sample-rate')?.value ?? '48000', 10),
      noiseReduction: !!document.getElementById('set-nr')?.checked,
      micGainDb: parseFloat(document.getElementById('set-gain')?.value || '0') || 0,
      hearMyself: !!state.config.HearMyself,
      whisperModel: document.getElementById('set-whisper')?.value || 'base',
      unifiedTilt3d: !!state.unifiedTilt3d
    };
    state.config.LocalDeviceId = payload.localDeviceId;
    state.config.MicOutputDeviceId = payload.micOutputDeviceId;
    state.config.MicInputDeviceId = payload.micInputDeviceId;
    RP.post(payload);
  }

  function handleAiInstallProgress(msg) {
    const statusEl = document.getElementById('ai-status-text');
    const barEl = document.getElementById('ai-progress-fill');
    const logEl = document.getElementById('ai-log-line');
    const missingBox = document.getElementById('python-missing-box');
    const installBtn = document.getElementById('btn-install-ai');
    const urlLbl = document.getElementById('python-url-lbl');

    if (msg.pythonUrl) {
      currentPythonUrl = msg.pythonUrl;
      if (urlLbl) urlLbl.textContent = currentPythonUrl;
    }

    if (statusEl && msg.message) statusEl.textContent = msg.message;
    if (barEl && typeof msg.percent === 'number') barEl.style.width = `${Math.max(0, Math.min(100, msg.percent))}%`;
    if (logEl && msg.logLine !== undefined) logEl.textContent = msg.logLine || '';

    const isMissing = msg.state === 'python_missing';
    missingBox?.classList.toggle('visible', isMissing);

    if (installBtn) {
      const busy = msg.state === 'checking' || msg.state === 'installing';
      installBtn.disabled = busy;
      if (msg.state === 'installing') installBtn.textContent = '[ INSTALLING... ]';
      else if (msg.state === 'installed') installBtn.textContent = '[ RE-INSTALL / UPDATE AI LYRICS ]';
      else installBtn.textContent = '[ DOWNLOAD & INSTALL AI LYRICS ]';
    }
  }

  function formatKeyLabel(e) {
    if (e.code.startsWith('Key')) return e.code.slice(3).toUpperCase();
    if (e.code.startsWith('Digit')) return e.code.slice(5);
    if (e.code.startsWith('Numpad')) return 'NUM ' + e.code.slice(6).toUpperCase();
    return e.code.toUpperCase();
  }

  function isFunctionKeyCode(code, vk) {
    return /^F([1-9]|1[0-9]|2[0-4])$/.test(code) || (vk >= 0x70 && vk <= 0x87);
  }

  function renderHotkeysGrid() {
    const grid = document.getElementById('hotkeys-grid');
    if (!grid) return;
    grid.innerHTML = '';

    const map = state.config.Hotkeys || state.defaultHotkeys || {};
    Object.keys(HOTKEY_META).forEach((key) => {
      const meta = HOTKEY_META[key];
      const binding = map[key] || { Code: '', Label: 'NONE', VkCode: 0, IsGlobal: false };
      const scopeTag = binding.IsGlobal ? '[ GLOBAL ]' : '[ LOCAL ]';

      const item = document.createElement('div');
      item.className = 'hotkey-item';
      item.innerHTML = `
        <div class="hk-meta">
          <span class="hk-title">${RP.escHtml(meta.title)}</span>
          <span class="hk-scope">${scopeTag} • ${RP.escHtml(meta.hint)}</span>
        </div>
        <button class="retro-btn btn-xs">[ ${RP.escHtml(binding.Label || 'NONE')} ]</button>
      `;

      const btn = item.querySelector('button');
      btn.addEventListener('click', () => {
        btn.textContent = '[ PRESS KEY... ]';
        RP.setCaptureMode({ type: 'hotkey', key, btnEl: btn });
        RP.showToast(`НАЖМИТЕ НОВУЮ КЛАВИШУ ДЛЯ: ${meta.title} (ESC = ОТМЕНА)`);
      });
      grid.appendChild(item);
    });
  }

  document.addEventListener('keydown', (e) => {
    if (state.captureMode) {
      e.preventDefault();
      e.stopPropagation();
      const cap = state.captureMode;

      if (e.code === 'Escape') {
        RP.setCaptureMode(null);
        renderHotkeysGrid();
        RP.soundpad?.renderSoundpad();
        const rb = document.getElementById('btn-rebind-radial');
        if (rb) rb.textContent = '[ REBIND RADIAL KEY ]';
        RP.showToast('ОТМЕНЕНО');
        return;
      }

      const label = formatKeyLabel(e);
      const vk = e.keyCode || 0;
      RP.setCaptureMode(null);

      if (cap.type === 'sound') {
        if (isFunctionKeyCode(e.code, vk)) {
          RP.showToast('F-КЛАВИШИ ЗАРЕЗЕРВИРОВАНЫ ДЛЯ ЛОКАЛЬНЫХ ВКЛАДОК');
          RP.soundpad?.renderSoundpad();
          return;
        }
        RP.post({ action: 'bindSoundHotkey', id: cap.id, hotkey: label, vkCode: vk });
        RP.showToast(`SOUNDPAD HOTKEY -> ${label}`);
      } else if (cap.type === 'radial') {
        const lblEl = document.getElementById('radial-key-lbl');
        if (lblEl) lblEl.textContent = label;
        if (cap.btnEl) cap.btnEl.textContent = '[ REBIND RADIAL KEY ]';
        RP.post({ action: 'setRadialKey', vkCode: vk, keyName: label });
      } else if (cap.type === 'hotkey') {
        RP.post({ action: 'bindCustomHotkey', key: cap.key, code: e.code, label, vkCode: vk });
      }
      return;
    }

    if (e.code === 'Escape') {
      closeThemeModal();
      if (state.activeTab !== 'player') RP.switchTab('player');
      return;
    }

    const typing = ['INPUT', 'TEXTAREA', 'SELECT'].includes(document.activeElement?.tagName || '');
    const hk = state.config.Hotkeys || {};

    if (hk.tabPlayer?.Code && e.code === hk.tabPlayer.Code) { e.preventDefault(); RP.switchTab('player'); return; }
    if (hk.tabSoundpad?.Code && e.code === hk.tabSoundpad.Code) { e.preventDefault(); RP.switchTab('soundpad'); return; }
    if (hk.tabVoicemod?.Code && e.code === hk.tabVoicemod.Code) { e.preventDefault(); RP.switchTab('voicemod'); return; }
    if (hk.tabSearch?.Code && e.code === hk.tabSearch.Code) { e.preventDefault(); RP.switchTab('search'); return; }
    if (hk.tabSettings?.Code && e.code === hk.tabSettings.Code) { e.preventDefault(); RP.switchTab('settings'); return; }
    if (hk.saveSettings?.Code && e.code === hk.saveSettings.Code) { e.preventDefault(); saveAllSettings(); return; }

    if (typing) return;

    if (hk.playPause?.Code && !hk.playPause.IsGlobal && e.code === hk.playPause.Code) {
      e.preventDefault();
      RP.post({ action: 'togglePause' });
      return;
    }
    if (hk.nextTrack?.Code && !hk.nextTrack.IsGlobal && e.code === hk.nextTrack.Code) {
      e.preventDefault();
      RP.post({ action: 'next' });
      return;
    }
    if (hk.prevTrack?.Code && !hk.prevTrack.IsGlobal && e.code === hk.prevTrack.Code) {
      e.preventDefault();
      RP.post({ action: 'prev' });
      return;
    }
    if (hk.stopTrack?.Code && !hk.stopTrack.IsGlobal && e.code === hk.stopTrack.Code) {
      e.preventDefault();
      RP.post({ action: 'stop' });
      return;
    }
    if (hk.toggleMic?.Code && !hk.toggleMic.IsGlobal && e.code === hk.toggleMic.Code) {
      e.preventDefault();
      RP.post({ action: 'toggleMic' });
      return;
    }
    if (hk.toggleMonitor?.Code && !hk.toggleMonitor.IsGlobal && e.code === hk.toggleMonitor.Code) {
      e.preventDefault();
      state.config.HearMyself = !state.config.HearMyself;
      RP.post({ action: 'setHearMyself', enabled: state.config.HearMyself });
      return;
    }
    if (hk.stopAllSfx?.Code && !hk.stopAllSfx.IsGlobal && e.code === hk.stopAllSfx.Code) {
      e.preventDefault();
      RP.post({ action: 'stopAllSfx' });
      return;
    }

    if (e.code === 'ArrowRight') {
      RP.post({ action: 'seek', seconds: state.currentTime + 5 });
    } else if (e.code === 'ArrowLeft') {
      RP.post({ action: 'seek', seconds: Math.max(0, state.currentTime - 5) });
    }
  });

  function openWizard() {
    populateDevices();
    updateWizardFolderCount();
    document.getElementById('wizard-modal')?.classList.add('open');
  }

  function closeWizard() {
    document.getElementById('wizard-modal')?.classList.remove('open');
  }

  function updateWizardFolderCount() {
    const el = document.getElementById('wiz-folder-status');
    if (el) el.textContent = `Треков: ${state.tracks.length}`;
  }

  function completeWizard(saveDevices) {
    try { localStorage.setItem(WIZARD_LS_KEY, '1'); } catch {}
    const payload = { action: 'completeWizard' };
    if (saveDevices) {
      payload.localDeviceId = parseInt(document.getElementById('wiz-local-dev')?.value ?? '-1', 10);
      payload.micOutputDeviceId = parseInt(document.getElementById('wiz-mic-out')?.value ?? '-1', 10);
      payload.micInputDeviceId = parseInt(document.getElementById('wiz-mic-in')?.value ?? '0', 10);
      state.config.LocalDeviceId = payload.localDeviceId;
      state.config.MicOutputDeviceId = payload.micOutputDeviceId;
      state.config.MicInputDeviceId = payload.micInputDeviceId;
      populateDevices();
    }
    RP.post(payload);
    closeWizard();
  }

  RP.on('domReady', () => {
    document.getElementById('nav-theme')?.addEventListener('click', openThemeModal);
    document.getElementById('btn-close-themes')?.addEventListener('click', closeThemeModal);
    document.getElementById('btn-reload-themes')?.addEventListener('click', () => RP.post({ action: 'reloadThemes' }));
    document.getElementById('btn-open-themes-dir')?.addEventListener('click', () => RP.post({ action: 'openThemesFolder' }));

    document.getElementById('btn-monitor-live')?.addEventListener('click', () => {
      state.config.HearMyself = !state.config.HearMyself;
      syncMonitorBtn();
      RP.post({ action: 'setHearMyself', enabled: state.config.HearMyself });
    });

    document.getElementById('vol-mic-voice')?.addEventListener('input', (e) => {
      const v = parseInt(e.target.value, 10) || 0;
      const lbl = document.getElementById('vol-mic-voice-lbl');
      if (lbl) lbl.textContent = v + '%';
      state.config.MicVoiceVolume = v / 100;
      RP.post({ action: 'setVolume', target: 'micVoice', value: v });
    });

    document.getElementById('vol-mic-media')?.addEventListener('input', (e) => {
      const v = parseInt(e.target.value, 10) || 0;
      const lbl = document.getElementById('vol-mic-media-lbl');
      if (lbl) lbl.textContent = v + '%';
      state.config.MicMediaVolume = v / 100;
      RP.post({ action: 'setVolume', target: 'micMedia', value: v });
    });

    document.getElementById('set-route-music')?.addEventListener('click', () => {
      state.config.PlayMusicToMic = !state.config.PlayMusicToMic;
      RP.post({ action: 'setRoutingOptions', playMusicToMic: state.config.PlayMusicToMic });
    });
    document.getElementById('set-route-sfx-mic')?.addEventListener('click', () => {
      state.config.PlaySfxToMic = !state.config.PlaySfxToMic;
      RP.post({ action: 'setRoutingOptions', playSfxToMic: state.config.PlaySfxToMic });
    });
    document.getElementById('set-route-sfx-local')?.addEventListener('click', () => {
      state.config.HearSfxLocal = !state.config.HearSfxLocal;
      RP.post({ action: 'setRoutingOptions', hearSfxLocal: state.config.HearSfxLocal });
    });

    document.getElementById('btn-unified-tilt')?.addEventListener('click', () => {
      RP.applyUnifiedTiltState(!state.unifiedTilt3d);
      syncUnifiedTiltBtn();
      RP.post({ action: 'setVisualPrefs', unifiedTilt3d: state.unifiedTilt3d });
    });

    document.getElementById('btn-install-ai')?.addEventListener('click', () => RP.post({ action: 'installAiLyrics' }));
    document.getElementById('btn-check-python')?.addEventListener('click', () => RP.post({ action: 'checkPython' }));
    document.getElementById('btn-open-python-url')?.addEventListener('click', () => {
      RP.post({ action: 'openUrl', url: currentPythonUrl });
    });

    document.getElementById('btn-save-settings')?.addEventListener('click', saveAllSettings);
    document.getElementById('btn-reset-hotkeys')?.addEventListener('click', () => RP.post({ action: 'resetHotkeys' }));

    document.getElementById('btn-rerun-wizard')?.addEventListener('click', openWizard);
    document.getElementById('wiz-add-folder')?.addEventListener('click', () => RP.post({ action: 'addFolder' }));
    document.getElementById('wiz-skip')?.addEventListener('click', () => completeWizard(false));
    document.getElementById('wiz-finish')?.addEventListener('click', () => completeWizard(true));
  });

  RP.on('init', (msg) => {
    state.config = msg.config || {};
    state.defaultHotkeys = msg.defaultHotkeys || {};
    state.themes = msg.themes || [];
    state.outputDevices = msg.outputDevices || [];
    state.inputDevices = msg.inputDevices || [];

    const voicePct = Math.round((state.config.MicVoiceVolume ?? 1.0) * 100);
    const mediaPct = Math.round((state.config.MicMediaVolume ?? 0.85) * 100);
    const vSlider = document.getElementById('vol-mic-voice');
    const vLbl = document.getElementById('vol-mic-voice-lbl');
    const mSlider = document.getElementById('vol-mic-media');
    const mLbl = document.getElementById('vol-mic-media-lbl');
    if (vSlider) vSlider.value = String(voicePct);
    if (vLbl) vLbl.textContent = voicePct + '%';
    if (mSlider) mSlider.value = String(mediaPct);
    if (mLbl) mLbl.textContent = mediaPct + '%';

    RP.applyUnifiedTiltState(state.config.UnifiedTilt3d !== false);
    syncUnifiedTiltBtn();
    syncMonitorBtn();
    syncF9RoutingButtons();
    populateDevices();
    renderHotkeysGrid();
    applyThemeById(state.config.ThemeId || 'ibm_green');

    const doneInCfg = !!state.config.FirstLaunchCompleted;
    let doneInLs = false;
    try { doneInLs = localStorage.getItem(WIZARD_LS_KEY) === '1'; } catch {}
    if (!doneInCfg && !doneInLs) {
      setTimeout(openWizard, 520);
    }
  });

  RP.on('monitorSync', (msg) => {
    state.config.HearMyself = !!msg.hearMyself;
    syncMonitorBtn();
  });

  RP.on('routingSync', (msg) => {
    state.config.PlayMusicToMic = !!msg.playMusicToMic;
    state.config.PlaySfxToMic = !!msg.playSfxToMic;
    state.config.HearSfxLocal = !!msg.hearSfxLocal;
    state.config.OverlapSfx = !!msg.overlapSfx;
    syncF9RoutingButtons();
  });

  RP.on('themesUpdate', (msg) => {
    state.themes = msg.themes || [];
    renderThemeList();
    applyThemeById(state.config.ThemeId || 'ibm_green');
  });

  RP.on('hotkeysUpdate', (msg) => {
    state.config.Hotkeys = msg.hotkeys || state.config.Hotkeys;
    if (msg.radialKeyName) {
      state.config.RadialKeyName = msg.radialKeyName;
      const rkLbl = document.getElementById('radial-key-lbl');
      if (rkLbl) rkLbl.textContent = msg.radialKeyName;
    }
    renderHotkeysGrid();
  });

  RP.on('aiInstallProgress', handleAiInstallProgress);

  RP.on('libraryUpdate', () => {
    updateWizardFolderCount();
  });

  RP.on('wizardCompleted', () => {
    state.config.FirstLaunchCompleted = true;
    closeWizard();
  });
})();
