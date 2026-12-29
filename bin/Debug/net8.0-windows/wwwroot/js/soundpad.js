(function () {
  'use strict';

  const RP = window.RP;
  const state = RP.state;

  const VOICE_PRESETS = [
    { key: 'none', name: 'OFF / CLEAN' },
    { key: 'radio', name: 'RADIO COMM' },
    { key: 'telephone', name: 'TELEPHONE' },
    { key: 'robot', name: 'ROBOT' },
    { key: 'cyborg', name: 'CYBORG' },
    { key: 'chipmunk', name: 'CHIPMUNK' },
    { key: 'helium', name: 'HELIUM' },
    { key: 'monster', name: 'MONSTER' },
    { key: 'echo', name: 'CAVE ECHO' },
    { key: 'cheapmic', name: 'CHEAP NOISY MIC' }
  ];

  function syncSpOptionsUi() {
    const micBtn = document.getElementById('sp-opt-mic');
    const hearBtn = document.getElementById('sp-opt-hear');
    const ovBtn = document.getElementById('sp-opt-overlap');

    if (micBtn) {
      micBtn.textContent = 'SFX → VB-CABLE: ' + (state.config.PlaySfxToMic ? 'ON' : 'OFF');
      micBtn.classList.toggle('active', !!state.config.PlaySfxToMic);
    }
    if (hearBtn) {
      hearBtn.textContent = 'HEAR SFX LOCAL: ' + (state.config.HearSfxLocal ? 'ON' : 'OFF');
      hearBtn.classList.toggle('active', !!state.config.HearSfxLocal);
    }
    if (ovBtn) {
      ovBtn.textContent = 'OVERLAP: ' + (state.config.OverlapSfx ? 'ON' : 'OFF');
      ovBtn.classList.toggle('active', !!state.config.OverlapSfx);
    }
  }

  function renderSoundpad() {
    const fBox = document.getElementById('sp-folders');
    const sBox = document.getElementById('sp-list');
    if (!fBox || !sBox) return;

    const folders = state.config.SoundpadFolders || ['ALL SOUNDS'];
    fBox.innerHTML = '';
    folders.forEach((f) => {
      const b = document.createElement('button');
      b.className = 'retro-btn' + (f === state.activeSpFolder ? ' active' : '');
      b.style.width = '100%';
      b.style.marginBottom = '6px';
      b.style.textAlign = 'left';
      b.textContent = f;
      b.addEventListener('click', () => {
        state.activeSpFolder = f;
        renderSoundpad();
      });
      fBox.appendChild(b);
    });

    const items = (state.config.Soundpad || []).filter(
      (s) => state.activeSpFolder === 'ALL SOUNDS' || s.Folder === state.activeSpFolder
    );

    if (!items.length) {
      sBox.innerHTML = '<div style="padding:14px;opacity:0.7;">Нет звуков в этой папке. Нажми [ + ADD SOUND ].</div>';
      return;
    }

    sBox.innerHTML = '';
    items.forEach((s) => {
      const row = document.createElement('div');
      row.className = 'sp-row';
      row.innerHTML = `
        <span class="sp-name" title="${RP.escHtml(s.Name)}">${RP.escHtml(s.Name)}</span>
        <button class="retro-btn btn-xs">${s.Hotkey ? '[ ' + RP.escHtml(s.Hotkey) + ' ]' : '[ BIND ]'}</button>
        <span style="text-align:right;font-size:11px;">${s.Duration}</span>
        <button class="retro-btn btn-xs">PLAY</button>
        <button class="retro-btn btn-xs" title="Удалить">×</button>
      `;

      const bindBtn = row.children[1];
      bindBtn.addEventListener('click', () => {
        bindBtn.textContent = '[ KEY... ]';
        RP.setCaptureMode({ type: 'sound', id: s.Id, btnEl: bindBtn });
        RP.showToast('НАЖМИТЕ КЛАВИШУ ДЛЯ ГЛОБАЛЬНОГО ХОТКЕЯ (ESC = ОТМЕНА)');
      });

      row.children[3].addEventListener('click', () => RP.post({ action: 'playSoundId', id: s.Id }));
      row.children[4].addEventListener('click', () => RP.post({ action: 'removeSoundFile', id: s.Id }));
      sBox.appendChild(row);
    });
  }

  function renderVoiceMod() {
    const grid = document.getElementById('vm-presets');
    if (grid) {
      grid.innerHTML = '';
      VOICE_PRESETS.forEach((p) => {
        const card = document.createElement('div');
        const isActive = (state.config.VoicePreset === p.key) && (p.key === 'none' ? !state.config.VoiceEnabled : !!state.config.VoiceEnabled);
        card.className = 'preset-card' + (isActive ? ' active' : '');
        card.textContent = p.name;
        card.addEventListener('click', () => {
          state.config.VoicePreset = p.key;
          state.config.VoiceEnabled = p.key !== 'none';
          pushVoiceState();
          renderVoiceMod();
        });
        grid.appendChild(card);
      });
    }

    const eb = document.getElementById('vm-enable-btn');
    if (eb) {
      eb.textContent = 'VOICE EFFECT: ' + (state.config.VoiceEnabled ? 'ON' : 'OFF');
      eb.classList.toggle('active', !!state.config.VoiceEnabled);
    }

    const mixPct = Math.round((state.config.EffectMix ?? 0.7) * 100);
    const mixEl = document.getElementById('vm-mix');
    const mixLbl = document.getElementById('vm-mix-lbl');
    if (mixEl) mixEl.value = String(mixPct);
    if (mixLbl) mixLbl.textContent = mixPct + '%';

    const rkLbl = document.getElementById('radial-key-lbl');
    if (rkLbl) rkLbl.textContent = state.config.RadialKeyName || 'LEFT ALT';

    const rGrid = document.getElementById('radial-slots-grid');
    if (rGrid) {
      rGrid.innerHTML = '';
      (state.config.RadialSlots || []).forEach((slot) => {
        const cell = document.createElement('div');
        cell.className = 'radial-cell';
        const voiceOpts = VOICE_PRESETS.map((p) =>
          `<option value="VOICE:${p.key}:${p.name}" ${slot.Kind === 'VOICE' && slot.Target === p.key ? 'selected' : ''}>VOI: ${p.name}</option>`
        ).join('');
        const sfxOpts = (state.config.Soundpad || []).map((s) =>
          `<option value="SOUND:${s.Id}:${RP.escHtml(s.Name)}" ${slot.Kind === 'SOUND' && slot.Target === s.Id ? 'selected' : ''}>SND: ${RP.escHtml(s.Name)}</option>`
        ).join('');

        cell.innerHTML = `<div><b>SLOT ${slot.Slot}</b></div><select>${voiceOpts}${sfxOpts}</select>`;
        cell.querySelector('select').addEventListener('change', (e) => {
          const [kind, target, ...rest] = e.target.value.split(':');
          RP.post({ action: 'setRadialSlot', slot: slot.Slot, kind, target, label: rest.join(':') });
        });
        rGrid.appendChild(cell);
      });
    }
  }

  function pushVoiceState() {
    const mix = parseInt(document.getElementById('vm-mix')?.value || '70', 10);
    const mixLbl = document.getElementById('vm-mix-lbl');
    if (mixLbl) mixLbl.textContent = mix + '%';
    state.config.EffectMix = mix / 100;
    RP.post({
      action: 'setVoiceState',
      preset: state.config.VoicePreset || 'robot',
      enabled: !!state.config.VoiceEnabled,
      mix
    });
  }

  RP.on('domReady', () => {
    document.getElementById('btn-sp-add')?.addEventListener('click', () => {
      RP.post({ action: 'addSoundFile', folder: state.activeSpFolder });
    });
    document.getElementById('btn-sp-stop')?.addEventListener('click', () => RP.post({ action: 'stopAllSfx' }));

    document.getElementById('btn-sp-add-folder')?.addEventListener('click', () => {
      const name = prompt('Название новой папки Soundpad:');
      if (name && name.trim()) RP.post({ action: 'addSoundFolder', name: name.trim() });
    });

    document.getElementById('sp-opt-mic')?.addEventListener('click', () => {
      state.config.PlaySfxToMic = !state.config.PlaySfxToMic;
      RP.post({ action: 'setRoutingOptions', playSfxToMic: state.config.PlaySfxToMic });
    });
    document.getElementById('sp-opt-hear')?.addEventListener('click', () => {
      state.config.HearSfxLocal = !state.config.HearSfxLocal;
      RP.post({ action: 'setRoutingOptions', hearSfxLocal: state.config.HearSfxLocal });
    });
    document.getElementById('sp-opt-overlap')?.addEventListener('click', () => {
      state.config.OverlapSfx = !state.config.OverlapSfx;
      RP.post({ action: 'setRoutingOptions', overlapSfx: state.config.OverlapSfx });
    });

    document.getElementById('vol-sfx')?.addEventListener('input', (e) => {
      const v = parseInt(e.target.value, 10) || 0;
      const lbl = document.getElementById('vol-sfx-lbl');
      if (lbl) lbl.textContent = v + '%';
      state.config.SfxVolume = v / 100;
      RP.post({ action: 'setVolume', target: 'sfx', value: v });
    });

    document.getElementById('vm-toggle-mic')?.addEventListener('click', () => RP.post({ action: 'toggleMic' }));
    document.getElementById('vm-enable-btn')?.addEventListener('click', () => {
      state.config.VoiceEnabled = !state.config.VoiceEnabled;
      pushVoiceState();
      renderVoiceMod();
    });
    document.getElementById('vm-mix')?.addEventListener('input', pushVoiceState);

    document.getElementById('btn-rebind-radial')?.addEventListener('click', (e) => {
      e.target.textContent = '[ PRESS ANY KEY... ]';
      RP.setCaptureMode({ type: 'radial', btnEl: e.target });
      RP.showToast('НАЖМИТЕ КЛАВИШУ ДЛЯ РАДИАЛЬНОГО МЕНЮ');
    });
  });

  RP.on('init', (msg) => {
    const cfg = msg.config || {};
    const sfxPct = Math.round((cfg.SfxVolume ?? 0.85) * 100);
    const sfxSlider = document.getElementById('vol-sfx');
    const sfxLbl = document.getElementById('vol-sfx-lbl');
    if (sfxSlider) sfxSlider.value = String(sfxPct);
    if (sfxLbl) sfxLbl.textContent = sfxPct + '%';

    syncSpOptionsUi();
    renderSoundpad();
    renderVoiceMod();
  });

  RP.on('state', () => {
    const badge = document.getElementById('vm-format-badge');
    if (badge) badge.textContent = state.micActive ? `MIC: ${state.micFormat}` : 'MIC: OFF';
    document.getElementById('vm-toggle-mic')?.classList.toggle('active', state.micActive);
  });

  RP.on('routingSync', (msg) => {
    state.config.PlaySfxToMic = !!msg.playSfxToMic;
    state.config.HearSfxLocal = !!msg.hearSfxLocal;
    state.config.OverlapSfx = !!msg.overlapSfx;
    syncSpOptionsUi();
  });

  RP.on('soundpadUpdate', (msg) => {
    state.config.Soundpad = msg.soundpad || [];
    state.config.SoundpadFolders = msg.folders || state.config.SoundpadFolders;
    renderSoundpad();
    renderVoiceMod();
  });

  RP.on('voiceSync', (msg) => {
    state.config.VoicePreset = msg.preset;
    state.config.VoiceEnabled = !!msg.enabled;
    renderVoiceMod();
  });

  RP.on('radialUpdate', (msg) => {
    state.config.RadialSlots = msg.radialSlots || [];
    renderVoiceMod();
  });

  RP.soundpad = {
    renderSoundpad,
    renderVoiceMod
  };
})();
