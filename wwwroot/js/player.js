(function () {
  'use strict';

  const RP = window.RP;
  const state = RP.state;
  let lastAnimatedIndex = -1;

  function updateRadioUi() {
    const on = !!state.config.RadioFilter;
    const btn = document.getElementById('btn-radio');
    if (btn) {
      btn.textContent = on ? '[ RADIO FILTER: ON ]' : '[ RADIO FILTER: OFF ]';
      btn.classList.toggle('active', on);
    }
  }

  function pushRadioParams() {
    const cr = parseInt(document.getElementById('rf-crackle')?.value || '35', 10);
    const wm = parseInt(document.getElementById('rf-warmth')?.value || '55', 10);
    const bp = parseInt(document.getElementById('rf-bandpass')?.value || '65', 10);

    const crLbl = document.getElementById('rf-crackle-lbl');
    const wmLbl = document.getElementById('rf-warmth-lbl');
    const bpLbl = document.getElementById('rf-bandpass-lbl');
    if (crLbl) crLbl.textContent = cr + '%';
    if (wmLbl) wmLbl.textContent = wm + '%';
    if (bpLbl) bpLbl.textContent = bp + '%';

    RP.post({
      action: 'setRadioFilter',
      enabled: !!state.config.RadioFilter,
      crackle: cr / 100,
      warmth: wm / 100,
      bandpass: bp / 100
    });
  }

  function cyclePlaylistFilter() {
    const order = ['ALL', 'ALBUMS', 'ARTISTS', 'FAV'];
    state.playlistFilter = order[(order.indexOf(state.playlistFilter) + 1) % order.length];
    const btn = document.getElementById('pl-filter-btn');
    if (btn) btn.textContent = `[ ${state.playlistFilter} ]`;
    renderPlaylist();
  }

  function renderPlaylist(animateTrackIndex = -1) {
    const box = document.getElementById('playlist-scroll');
    if (!box) return;
    const q = (document.getElementById('pl-search')?.value || '').toLowerCase().trim();
    const favs = new Set(state.config.Favorites || []);

    let list = state.tracks.filter((t) => {
      if (state.playlistFilter === 'FAV' && !favs.has(t.Path)) return false;
      if (!q) return true;
      return `${t.Title} ${t.Artist} ${t.Album} ${t.SubFolder}`.toLowerCase().includes(q);
    });

    if (state.playlistFilter === 'ALBUMS') list = [...list].sort((a, b) => a.Album.localeCompare(b.Album));
    if (state.playlistFilter === 'ARTISTS') list = [...list].sort((a, b) => a.Artist.localeCompare(b.Artist));

    if (list.length === 0) {
      box.innerHTML = `<div style="padding:18px;text-align:center;opacity:0.7;">Нажми [ + ADD FOLDER ], чтобы выбрать папку с музыкой.</div>`;
    } else {
      const frag = document.createDocumentFragment();
      list.forEach((t, i) => {
        const row = document.createElement('div');
        const isCurrent = t.Index === state.currentIndex;
        row.className = 'track-row' + (isCurrent ? ' playing' : '');
        if (isCurrent && t.Index === animateTrackIndex) {
          row.classList.add('fill-sweep');
        }
        row.dataset.index = String(t.Index);

        const isFav = favs.has(t.Path);
        const sub = t.SubFolder ? `<span class="track-sub">[${RP.escHtml(t.SubFolder)}]</span>` : '';
        row.innerHTML = `
          <span class="track-num">${isCurrent ? '▶' : String(i + 1).padStart(2, '0') + '.'}</span>
          <span class="track-main">${RP.escHtml(t.Artist)} - ${RP.escHtml(t.Title)} ${sub}</span>
          <span class="track-fav" title="Избранное">${isFav ? '★' : '☆'}</span>
          <span class="track-dur">[${t.Duration}]</span>
        `;

        row.addEventListener('click', (e) => {
          if (e.target.classList.contains('track-fav')) {
            RP.post({ action: 'toggleFavorite', path: t.Path });
            return;
          }
          document.querySelectorAll('#playlist-scroll .track-row.playing').forEach((r) => {
            r.classList.remove('playing', 'fill-sweep');
          });
          row.classList.add('playing', 'fill-sweep');
          lastAnimatedIndex = t.Index;
          RP.post({ action: 'playIndex', index: t.Index });
        });

        frag.appendChild(row);
      });

      const sep = document.createElement('div');
      sep.className = 'playlist-end-sep';
      sep.textContent = '═══ END OF PLAYLIST ═══';
      frag.appendChild(sep);

      box.innerHTML = '';
      box.appendChild(frag);
    }

    const totalSec = list.reduce((acc, t) => acc + (t.DurationSec || 0), 0);
    const statsEl = document.getElementById('pl-stats');
    if (statsEl) {
      statsEl.textContent = `TRACKS: ${list.length} | ${RP.fmtHms(totalSec)} | DUPES: ${state.dupesRemoved}`;
    }
  }

  function parseLyrics(content, synced) {
    state.lyrics = [];
    state.lyricsSynced = !!synced;
    const body = document.getElementById('lyrics-body');
    if (!body) return;

    if (!content || !content.trim()) {
      body.innerHTML = `<div class="muted-hint">Текст не найден. Нажми [ AI LYRICS ] для распознавания нейросетью.</div>`;
      return;
    }

    const lines = content.split(/\r?\n/);
    const re = /\[(\d{1,2}):(\d{2})(?:\.(\d{1,3}))?\]\s*(.*)/;
    lines.forEach((line) => {
      const m = re.exec(line);
      if (m) {
        const sec = parseInt(m[1], 10) * 60 + parseInt(m[2], 10) + (m[3] ? parseInt(m[3].padEnd(3, '0'), 10) / 1000 : 0);
        state.lyrics.push({ time: sec, text: m[4] || '♪' });
      } else if (line.trim()) {
        state.lyrics.push({ time: -1, text: line.trim() });
      }
    });

    body.innerHTML = state.lyrics
      .map((l, idx) => `<div class="lyric-line" id="lyr-${idx}">${RP.escHtml(l.text)}</div>`)
      .join('');
  }

  function updateActiveLyric(sec) {
    if (!state.lyrics.length || !state.lyricsSynced) return;
    let activeIdx = -1;
    for (let i = 0; i < state.lyrics.length; i++) {
      if (state.lyrics[i].time >= 0 && state.lyrics[i].time <= sec + 0.25) activeIdx = i;
    }
    const prev = document.querySelector('.lyric-line.current');
    if (prev && prev.id === 'lyr-' + activeIdx) return;

    if (prev) prev.classList.remove('current');
    if (activeIdx >= 0) {
      const el = document.getElementById('lyr-' + activeIdx);
      if (el) {
        el.classList.add('current');
        el.scrollIntoView({ block: 'center', behavior: 'smooth' });
      }
    }
  }

  function setLocalVolumeUi(val, sendToBackend = true) {
    const v = Math.max(0, Math.min(100, parseInt(val, 10) || 0));
    const mainSlider = document.getElementById('vol-local');
    const mainLbl = document.getElementById('vol-local-lbl');
    const miniSlider = document.getElementById('mini-vol-local');
    const miniLbl = document.getElementById('mini-vol-lbl');

    if (mainSlider) mainSlider.value = String(v);
    if (mainLbl) mainLbl.textContent = v + '%';
    if (miniSlider) miniSlider.value = String(v);
    if (miniLbl) miniLbl.textContent = v + '%';

    state.config.LocalVolume = v / 100;
    if (sendToBackend) {
      RP.post({ action: 'setVolume', target: 'local', value: v });
    }
  }

  function updateMiniMarquee(text) {
    const box = document.getElementById('mini-marquee-box');
    const titleEl = document.getElementById('mini-title');
    if (!box || !titleEl) return;

    if (titleEl.textContent !== text) {
      titleEl.textContent = text;
    }
    titleEl.classList.remove('scrolling');
    titleEl.style.removeProperty('--marquee-shift');

    requestAnimationFrame(() => {
      const overflow = titleEl.scrollWidth - box.clientWidth;
      if (overflow > 6) {
        titleEl.style.setProperty('--marquee-shift', `-${overflow + 24}px`);
        titleEl.classList.add('scrolling');
      }
    });
  }

  function renderGlobalSearch() {
    const input = document.getElementById('global-search-input');
    const box = document.getElementById('global-search-results');
    if (!input || !box) return;
    const q = (input.value || '').toLowerCase().trim();
    box.innerHTML = '';

    const tMatches = state.tracks
      .filter((t) => !q || `${t.Title} ${t.Artist} ${t.Album}`.toLowerCase().includes(q))
      .slice(0, 60);

    tMatches.forEach((t) => {
      const row = document.createElement('div');
      row.className = 'track-row';
      row.innerHTML = `<span class="track-num">[TRK]</span><span class="track-main">${RP.escHtml(t.Artist)} - ${RP.escHtml(t.Title)}</span><span class="track-dur">[${t.Duration}]</span>`;
      row.addEventListener('click', () => {
        RP.post({ action: 'playIndex', index: t.Index });
        RP.switchTab('player');
      });
      box.appendChild(row);
    });

    const sMatches = (state.config.Soundpad || [])
      .filter((s) => !q || s.Name.toLowerCase().includes(q))
      .slice(0, 30);

    sMatches.forEach((s) => {
      const row = document.createElement('div');
      row.className = 'track-row';
      row.innerHTML = `<span class="track-num">[SFX]</span><span class="track-main">${RP.escHtml(s.Name)}</span><span class="track-dur">[${s.Duration}]</span>`;
      row.addEventListener('click', () => RP.post({ action: 'playSoundId', id: s.Id }));
      box.appendChild(row);
    });
  }

  function seekFromBar(e) {
    if (!state.duration) return;
    const bg = e.currentTarget.querySelector('.progress-bar-bg');
    if (!bg) return;
    const r = bg.getBoundingClientRect();
    const pct = Math.max(0, Math.min(1, (e.clientX - r.left) / r.width));
    RP.post({ action: 'seek', seconds: pct * state.duration });
  }

  function syncMusicToMicBtn() {
    const on = !!state.config.PlayMusicToMic;
    const btn = document.getElementById('btn-music-to-mic');
    if (btn) {
      btn.textContent = on ? '[ MUSIC → VB-CABLE: ON ]' : '[ MUSIC → VB-CABLE: OFF ]';
      btn.classList.toggle('active', on);
    }
  }

  RP.on('domReady', () => {
    document.getElementById('btn-radio')?.addEventListener('click', () => {
      state.config.RadioFilter = !state.config.RadioFilter;
      updateRadioUi();
      pushRadioParams();
    });
    document.getElementById('btn-radio-tune')?.addEventListener('click', () => {
      document.getElementById('radio-drawer')?.classList.toggle('open');
    });
    ['rf-crackle', 'rf-warmth', 'rf-bandpass'].forEach((id) => {
      document.getElementById(id)?.addEventListener('input', pushRadioParams);
    });

    document.getElementById('btn-prev')?.addEventListener('click', () => RP.post({ action: 'prev' }));
    document.getElementById('btn-playpause')?.addEventListener('click', () => RP.post({ action: 'togglePause' }));
    document.getElementById('btn-stop')?.addEventListener('click', () => RP.post({ action: 'stop' }));
    document.getElementById('btn-next')?.addEventListener('click', () => RP.post({ action: 'next' }));
    document.getElementById('pl-prev-btn')?.addEventListener('click', () => RP.post({ action: 'prev' }));
    document.getElementById('pl-next-btn')?.addEventListener('click', () => RP.post({ action: 'next' }));

    document.getElementById('mini-btn-prev')?.addEventListener('click', () => RP.post({ action: 'prev' }));
    document.getElementById('mini-btn-play')?.addEventListener('click', () => RP.post({ action: 'togglePause' }));
    document.getElementById('mini-btn-next')?.addEventListener('click', () => RP.post({ action: 'next' }));

    document.getElementById('btn-rept')?.addEventListener('click', () => {
      state.config.RepeatMode = !state.config.RepeatMode;
      document.getElementById('btn-rept')?.classList.toggle('active', state.config.RepeatMode);
      RP.post({ action: 'setPlaybackModes', repeat: state.config.RepeatMode });
    });

    document.getElementById('btn-shuf')?.addEventListener('click', () => {
      state.config.ShuffleMode = !state.config.ShuffleMode;
      document.getElementById('btn-shuf')?.classList.toggle('active', state.config.ShuffleMode);
      RP.post({ action: 'setPlaybackModes', shuffle: state.config.ShuffleMode });
    });

    document.getElementById('progress-click')?.addEventListener('click', seekFromBar);
    document.getElementById('mini-progress-click')?.addEventListener('click', seekFromBar);

    document.getElementById('vol-local')?.addEventListener('input', (e) => setLocalVolumeUi(e.target.value, true));
    document.getElementById('mini-vol-local')?.addEventListener('input', (e) => setLocalVolumeUi(e.target.value, true));

    document.getElementById('btn-mic-quick')?.addEventListener('click', () => RP.post({ action: 'toggleMic' }));
    document.getElementById('btn-music-to-mic')?.addEventListener('click', () => {
      state.config.PlayMusicToMic = !state.config.PlayMusicToMic;
      RP.post({ action: 'setRoutingOptions', playMusicToMic: state.config.PlayMusicToMic });
    });

    document.getElementById('btn-add-folder')?.addEventListener('click', () => RP.post({ action: 'addFolder' }));
    document.getElementById('pl-search')?.addEventListener('input', () => renderPlaylist());
    document.getElementById('pl-filter-btn')?.addEventListener('click', cyclePlaylistFilter);
    document.getElementById('btn-ai-lyrics')?.addEventListener('click', () => RP.post({ action: 'requestAiLyrics' }));
    document.getElementById('global-search-input')?.addEventListener('input', renderGlobalSearch);
  });

  RP.on('tabChanged', (name) => {
    if (name === 'search') {
      setTimeout(() => document.getElementById('global-search-input')?.focus(), 60);
      renderGlobalSearch();
    }
  });

  RP.on('init', (msg) => {
    const cfg = msg.config || {};
    state.tracks = msg.tracks || [];
    state.dupesRemoved = msg.dupesRemoved || 0;

    setLocalVolumeUi(Math.round((cfg.LocalVolume ?? 0.75) * 100), false);

    const cr = Math.round((cfg.RadioCrackle ?? 0.35) * 100);
    const wm = Math.round((cfg.RadioWarmth ?? 0.55) * 100);
    const bp = Math.round((cfg.RadioBandpass ?? 0.65) * 100);
    if (document.getElementById('rf-crackle')) document.getElementById('rf-crackle').value = String(cr);
    if (document.getElementById('rf-warmth')) document.getElementById('rf-warmth').value = String(wm);
    if (document.getElementById('rf-bandpass')) document.getElementById('rf-bandpass').value = String(bp);
    if (document.getElementById('rf-crackle-lbl')) document.getElementById('rf-crackle-lbl').textContent = cr + '%';
    if (document.getElementById('rf-warmth-lbl')) document.getElementById('rf-warmth-lbl').textContent = wm + '%';
    if (document.getElementById('rf-bandpass-lbl')) document.getElementById('rf-bandpass-lbl').textContent = bp + '%';

    document.getElementById('btn-rept')?.classList.toggle('active', !!cfg.RepeatMode);
    document.getElementById('btn-shuf')?.classList.toggle('active', !!cfg.ShuffleMode);

    updateRadioUi();
    syncMusicToMicBtn();
    renderPlaylist();
  });

  RP.on('state', (msg) => {
    const changedIdx = state.currentIndex !== msg.index;
    state.currentIndex = msg.index;
    state.isPlaying = !!msg.isPlaying;
    state.isPaused = !!msg.isPaused;
    state.currentTime = msg.currentTime || 0;
    state.duration = msg.duration || 0;
    state.micActive = !!msg.micActive;
    state.micFormat = msg.micFormat || 'OFF';
    state.hearMyself = !!msg.hearMyself;

    const pct = state.duration > 0 ? Math.min(100, Math.round((state.currentTime / state.duration) * 100)) : 0;
    document.getElementById('lbl-time').textContent = `${RP.fmtTime(state.currentTime)} / ${RP.fmtTime(state.duration)}`;
    document.getElementById('lbl-pct').textContent = pct + '%';
    document.getElementById('progress-fill').style.width = pct + '%';
    document.getElementById('lbl-title').textContent = msg.title;
    document.getElementById('lbl-artist').textContent = msg.artist;
    document.getElementById('lbl-album').textContent = msg.album;
    document.getElementById('lbl-genre').textContent = msg.genre;
    document.getElementById('lbl-year').textContent = msg.year;
    document.getElementById('lbl-format').textContent = msg.formatInfo;
    document.getElementById('lbl-status').textContent = msg.isPlaying ? 'PLAYING [>]' : (msg.isPaused ? 'PAUSED [||]' : 'STOPPED [■]');
    document.getElementById('btn-playpause').textContent = msg.isPlaying ? '[ || ]' : '[ > ]';

    const miniText = msg.index >= 0 ? `${msg.artist} — ${msg.title}` : 'IBM PC MP3 PLAYER v4.0';
    updateMiniMarquee(miniText);
    document.getElementById('mini-btn-play').textContent = msg.isPlaying ? '[ || ]' : '[ > ]';
    document.getElementById('mini-progress-fill').style.width = pct + '%';
    document.getElementById('mini-time').textContent = RP.fmtTime(state.currentTime);

    document.getElementById('mic-badge').textContent = state.micActive ? `MIC: ON (${state.micFormat})` : 'MIC: OFF';
    const quickMic = document.getElementById('btn-mic-quick');
    if (quickMic) {
      quickMic.textContent = state.micActive ? '[ MIC PASS-THROUGH: ON ]' : '[ MIC PASS-THROUGH: OFF ]';
      quickMic.classList.toggle('active', state.micActive);
    }

    if (changedIdx) {
      const animIdx = lastAnimatedIndex === state.currentIndex ? -1 : state.currentIndex;
      lastAnimatedIndex = -1;
      renderPlaylist(animIdx);
    }
    updateActiveLyric(state.currentTime);
  });

  RP.on('miniMode', (enabled) => {
    if (enabled) {
      const title = document.getElementById('mini-title')?.textContent || 'IBM PC MP3 PLAYER v4.0';
      setTimeout(() => updateMiniMarquee(title), 60);
    }
  });

  RP.on('lyrics', (msg) => {
    const hdr = document.getElementById('lyrics-header');
    if (hdr) hdr.textContent = `[ AI LYRICS • ${msg.source || 'LOADED'} ]`;
    parseLyrics(msg.content, msg.synced);
  });

  RP.on('lyricsStatus', (msg) => {
    const hdr = document.getElementById('lyrics-header');
    if (hdr) hdr.textContent = `[ AI LYRICS • ${msg.status} ]`;
  });

  RP.on('libraryUpdate', (msg) => {
    state.tracks = msg.tracks || [];
    state.dupesRemoved = msg.dupesRemoved || 0;
    renderPlaylist();
  });

  RP.on('favoritesUpdate', (msg) => {
    state.config.Favorites = msg.favorites || [];
    renderPlaylist();
  });

  RP.on('routingSync', (msg) => {
    state.config.PlayMusicToMic = !!msg.playMusicToMic;
    syncMusicToMicBtn();
  });

  RP.player = {
    renderPlaylist,
    renderGlobalSearch,
    setLocalVolumeUi
  };
})();
