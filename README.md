# IBM PC MP3 PLAYER v4.0 — Monochrome Audio System

## Быстрый запуск
1. Распакуй архив в любую папку.
2. Запусти `run.bat` (требуется установленный **.NET 8 SDK** и WebView2 Runtime — на Windows 10/11 обычно уже есть).

## Что нового в v4.0
- **Модульная архитектура** для удобной разработки v5.0+:
  - C#: `AudioEngine.cs`, `RadioFilter.cs`, `GlobalHotkeyManager.cs`, `AiLyricsInstaller.cs`, `MainWindow.xaml(.cs)`, `RadialOverlayWindow.xaml(.cs)`.
  - Frontend: `wwwroot/index.html`, `wwwroot/css/` (`base.css`, `animations.css`), `wwwroot/js/` (`bridge.js`, `visuals.js`, `player.js`, `soundpad.js`, `settings.js`).
- **Аудио-движок и микрофон**:
  - Авто-подбор формата захвата (`48000 / 44100 Hz`, моно/стерео с даунмиксом в моно), очистка буферов `ClearBuffer()` и защита от петли/эха.
  - Раздельные громкости: `LOCAL VOLUME` на `F1` (наушники), `MIC VOICE OUTPUT` и `MIC AUDIO / MEDIA OUTPUT` в `F9` (до `300%` с мягким лимитером), отдельная громкость Soundpad в `F3` (до `200%`).
  - Независимые тумблеры вывода в VB-Cable: музыка, SFX и микрофон.
  - Мгновенный `Monitor (Hear Myself)` в `F9` (`SetHearMyself(bool)`), срабатывает на лету после всех Voice Mod фильтров.
  - Обновлённый `BiQuadFilter` радио-процессор (`HighPass + BandPass + LowPass` + `Tanh` + эфирный шум/треск): независимо для музыки (`RADIO FILTER` на `F1`) и пресета `radio` в `Voice Mod`.
- **Окно, хоткеи и AI Lyrics**:
  - Скрытый старт (`Opacity="0"`) и плавное ЭЛТ-включение/выключение без серой системной рамки.
  - Компактный мини-плеер (`136px`, поверх всех окон) с котом, эквалайзером, бегущей строкой названия, прогрессом, кнопками управления и локальной громкостью.
  - Кастомные хоткеи в `F9` + сброс к дефолту: `F`-клавиши работают локально, остальные пользовательские бинды и саундпад — глобально.
  - Тихая фоновая установка `faster-whisper` (`CreateNoWindow = true`) с проверкой Python, ссылкой на `python.org` и прогресс-баром прямо в `F9`.
  - Мастер первого запуска (`First-Launch Setup Wizard`) с возможностью повторного запуска из `F9`.
- **Визуал и темы**:
  - Новый зелёный пиксельный диск (`wwwroot/disc.png` + мультиразмерная иконка `app.ico`).
  - В режиме `DISK` встроенная обложка натягивается по кругу с отверстием в центре и двусторонними глянцевыми бликами; морфинг `DISK ↔ COVER`; выезжающие кнопки `ASCII / PIXEL / HD` только в `COVER`; сдвиг старого диска влево и выезд нового справа при смене трека.
  - Кот со сном `Zzz` на паузе/стопе и вертикальными кубиками-эквалайзерами слева и справа; быстрая заливка выбранной строки плейлиста слева направо.
  - Две новогодние темы со снегом по всему окну и мерцающей гирляндой: `themes/new_year_ice.json` и `themes/new_year_pine.json`.

## Сборка через GitHub Actions
1. Залей содержимое архива в корень репозитория на GitHub.
2. При пуше в `main`/`master` (или вручную во вкладке **Actions → Build RetroPlayer v4.0 → Run workflow**) GitHub соберёт `RetroPlayer.exe` с `wwwroot/`, `themes/` и `ai_lyrics_worker.py` и выложит архив `RetroPlayer_v4.0_win-x64.zip` в **Artifacts**.
3. При пуше тега (`v*`, например `v4.0.0`) автоматически создастся **GitHub Release**.
