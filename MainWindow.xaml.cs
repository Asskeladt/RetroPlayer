using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using NAudio.Wave;
using Point = System.Windows.Point;
using DrawingColor = System.Drawing.Color;

namespace RetroPlayer
{
    public class TrackItem
    {
        public int Index { get; set; }
        public string Path { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = "Unknown Artist";
        public string Album { get; set; } = "Single";
        public string Genre { get; set; } = "Audio";
        public string Year { get; set; } = "----";
        public string FolderName { get; set; } = "MUSIC";
        public string SubFolder { get; set; } = "";
        public string Duration { get; set; } = "00:00";
        public double DurationSec { get; set; } = 0;
        public string FormatInfo { get; set; } = "MP3 :: 44.1 kHz :: 320 kbps :: STEREO";
        public string BitrateLabel { get; set; } = "320 kbps";
    }

    public class SoundpadItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Path { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Folder { get; set; } = "ALL SOUNDS";
        public string Hotkey { get; set; } = "";
        public int VkCode { get; set; } = 0;
        public string Duration { get; set; } = "00:02";
    }

    public class RadialSlotConfig
    {
        public int Slot { get; set; }
        public string Kind { get; set; } = "SOUND";
        public string Target { get; set; } = "";
        public string Label { get; set; } = "EMPTY";
    }

    public class HotkeyBinding
    {
        public string Code { get; set; } = "";
        public string Label { get; set; } = "NONE";
        public int VkCode { get; set; } = 0;
        public bool IsGlobal { get; set; } = false;
    }

    public class PlayerConfig
    {
        public string AppVersion { get; set; } = "5.0.0";
        public int TrackGapMs { get; set; } = 1000;
        public bool AutoNormalize { get; set; } = true;
        public bool AutoCheckUpdates { get; set; } = true;
        public string GitHubRepo { get; set; } = "Asskeladt/RetroPlayer";
        public string GitHubToken { get; set; } = "";
        public bool FirstLaunchCompleted { get; set; } = false;

        public List<string> Folders { get; set; } = new();
        public List<string> Favorites { get; set; } = new();
        public List<SoundpadItem> Soundpad { get; set; } = new();
        public List<string> SoundpadFolders { get; set; } = new() { "ALL SOUNDS", "MEMES", "SFX_RETRO", "VOICE_LINES" };
        public List<RadialSlotConfig> RadialSlots { get; set; } = new();

        public string ThemeId { get; set; } = "ibm_green";

        public float LocalVolume { get; set; } = 0.75f;
        public float MicVoiceVolume { get; set; } = 1.00f;
        public float MicMediaVolume { get; set; } = 0.85f;
        public float SfxVolume { get; set; } = 0.85f;

        public int LocalDeviceId { get; set; } = -1;
        public int MicOutputDeviceId { get; set; } = -1;
        public int MicInputDeviceId { get; set; } = 0;
        public int MicSampleRate { get; set; } = 48000;

        public bool PlayMusicToMic { get; set; } = false;
        public bool PlaySfxToMic { get; set; } = true;
        public bool HearSfxLocal { get; set; } = true;
        public bool OverlapSfx { get; set; } = false;

        public string VoicePreset { get; set; } = "robot";
        public bool VoiceEnabled { get; set; } = false;
        public float EffectMix { get; set; } = 0.70f;
        public bool NoiseReduction { get; set; } = true;
        public float MicGainDb { get; set; } = 0f;
        public bool HearMyself { get; set; } = false;

        public bool RadioFilter { get; set; } = false;
        public float RadioCrackle { get; set; } = 0.35f;
        public float RadioWarmth { get; set; } = 0.55f;
        public float RadioBandpass { get; set; } = 0.65f;

        public bool UnifiedTilt3d { get; set; } = true;
        public string DiskShape { get; set; } = "disk";
        public string CoverMode { get; set; } = "hd";
        public bool RepeatMode { get; set; } = false;
        public bool ShuffleMode { get; set; } = false;

        public int RadialKeyVk { get; set; } = 0xA4;
        public string RadialKeyName { get; set; } = "LEFT ALT";
        public Dictionary<string, HotkeyBinding> Hotkeys { get; set; } = CreateDefaultHotkeys();

        public string WhisperModel { get; set; } = "base";

        public static Dictionary<string, HotkeyBinding> CreateDefaultHotkeys() => new()
        {
            ["tabPlayer"]     = new HotkeyBinding { Code = "F1",  Label = "F1",  VkCode = 0x70, IsGlobal = false },
            ["tabSoundpad"]   = new HotkeyBinding { Code = "F3",  Label = "F3",  VkCode = 0x72, IsGlobal = false },
            ["tabVoicemod"]   = new HotkeyBinding { Code = "F5",  Label = "F5",  VkCode = 0x74, IsGlobal = false },
            ["tabSearch"]     = new HotkeyBinding { Code = "F7",  Label = "F7",  VkCode = 0x76, IsGlobal = false },
            ["tabSettings"]   = new HotkeyBinding { Code = "F9",  Label = "F9",  VkCode = 0x78, IsGlobal = false },
            ["saveSettings"]  = new HotkeyBinding { Code = "F10", Label = "F10", VkCode = 0x79, IsGlobal = false },

            ["playPause"]     = new HotkeyBinding { Code = "Space",          Label = "SPACE", VkCode = 0,    IsGlobal = false },
            ["nextTrack"]     = new HotkeyBinding { Code = "Numpad6",        Label = "NUM 6", VkCode = 0x66, IsGlobal = true },
            ["prevTrack"]     = new HotkeyBinding { Code = "Numpad4",        Label = "NUM 4", VkCode = 0x64, IsGlobal = true },
            ["stopTrack"]     = new HotkeyBinding { Code = "Numpad5",        Label = "NUM 5", VkCode = 0x65, IsGlobal = true },
            ["toggleMic"]     = new HotkeyBinding { Code = "F4",             Label = "F4",    VkCode = 0x73, IsGlobal = true },
            ["toggleMonitor"] = new HotkeyBinding { Code = "NumpadDecimal",  Label = "NUM .", VkCode = 0x6E, IsGlobal = true },
            ["stopAllSfx"]    = new HotkeyBinding { Code = "NumpadSubtract", Label = "NUM -", VkCode = 0x6D, IsGlobal = true }
        };
    }

    public partial class MainWindow : Window
    {
        private const string VirtualHost = "retroplayer.local";
        private static readonly string[] AudioExtensions = { ".mp3", ".wav", ".flac", ".m4a", ".wma", ".aac", ".ogg" };
        private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;
        private const int WM_GETMINMAXINFO = 0x0024;
        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }
        [StructLayout(LayoutKind.Sequential)] private struct MINMAXINFO { public POINT ptReserved; public POINT ptMaxSize; public POINT ptMaxPosition; public POINT ptMinTrackSize; public POINT ptMaxTrackSize; }

        private IntPtr _hwnd;
        private readonly AudioEngine _audio = new();
        private readonly GlobalHotkeyManager _hotkeys = new();
        private readonly AiLyricsInstaller _aiInstaller = new();
        private readonly AudioNormalizer _normalizer = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetroPlayer_v5", "norm_cache.json"));
        private readonly UpdateManager _updater = new("5.0.0");
        private readonly DispatcherTimer _gapTimer = new();
        private bool _waitingTrackGap = false;
        private HwndSource? _hwndSource;
        private UpdateCheckResult? _lastUpdateResult;

        private readonly DispatcherTimer _stateTimer = new();
        private readonly DispatcherTimer _meterTimer = new();
        private readonly DispatcherTimer _radialTimer = new();

        private RadialOverlayWindow? _radialOverlay;
        private bool _radialOpen = false;
        private bool _isMiniMode = false;
        private bool _uiRevealed = false;
        private bool _wasMeterActive = false;
        private Rect _savedNormalBounds = new(100, 100, 1360, 780);
        private bool _forceClosing = false;
        private bool _closingAnimationRunning = false;

        private List<TrackItem> _tracks = new();
        private int _dupesRemoved = 0;
        private int _currentIndex = -1;
        private readonly Random _rng = new();

        private PlayerConfig _config = new();
        private string _configPath = string.Empty;
        private string _themesDir = string.Empty;
        private string _lyricsCacheDir = string.Empty;
        private List<JsonElement> _loadedThemes = new();

        public MainWindow()
        {
            InitializeComponent();
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("RetroPlayer-v4/4.0");

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string dataRoot = Path.Combine(localAppData, "RetroPlayer_v5");
            _configPath = Path.Combine(dataRoot, "config.json");
            _lyricsCacheDir = Path.Combine(dataRoot, "lyrics_cache");
            _themesDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "themes");

            Directory.CreateDirectory(dataRoot);
            Directory.CreateDirectory(_lyricsCacheDir);
            Directory.CreateDirectory(_themesDir);

            LoadConfig(Path.Combine(localAppData, "RetroPlayer_v3", "config.json"));
            LoadThemesFromDisk();
            ApplyWindowThemeBackground();

            _audio.TrackEnded += () => Dispatcher.Invoke(OnTrackEnded);
            _gapTimer.Tick += (_, _) => { _gapTimer.Stop(); _waitingTrackGap = false; PlayNext(); };

            _stateTimer.Interval = TimeSpan.FromMilliseconds(200);
            _stateTimer.Tick += (_, _) => PushStateToUi();

            _meterTimer.Interval = TimeSpan.FromMilliseconds(48);
            _meterTimer.Tick += (_, _) => PushMeterToUi();

            _radialTimer.Interval = TimeSpan.FromMilliseconds(16);
            _radialTimer.Tick += (_, _) =>
            {
                if (_radialOpen && _radialOverlay != null && GetCursorPos(out POINT pt))
                    _radialOverlay.UpdateCursor(new Point(pt.X, pt.Y));
            };

            SourceInitialized += MainWindow_SourceInitialized;
            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
            Closed += MainWindow_Closed;
        }

        private void LoadConfig(string legacyV3ConfigPath)
        {
            try
            {
                if (File.Exists(_configPath))
                {
                    var json = File.ReadAllText(_configPath);
                    _config = JsonSerializer.Deserialize<PlayerConfig>(json) ?? new PlayerConfig();
                }
                else if (File.Exists(legacyV3ConfigPath))
                {
                    var json = File.ReadAllText(legacyV3ConfigPath);
                    _config = JsonSerializer.Deserialize<PlayerConfig>(json) ?? new PlayerConfig();
                    _config.AppVersion = "4.0.0";
                    _config.FirstLaunchCompleted = false;
                }
            }
            catch
            {
                _config = new PlayerConfig();
            }

            var defaults = PlayerConfig.CreateDefaultHotkeys();
            _config.Hotkeys ??= new Dictionary<string, HotkeyBinding>();
            foreach (var kv in defaults)
            {
                if (!_config.Hotkeys.ContainsKey(kv.Key))
                    _config.Hotkeys[kv.Key] = kv.Value;
            }

            if (_config.RadialSlots.Count < 8)
            {
                _config.RadialSlots.Clear();
                string[] defaultSlots = { "radio", "robot", "chipmunk", "monster", "helium", "telephone", "echo", "cheapmic" };
                for (int i = 0; i < 8; i++)
                {
                    _config.RadialSlots.Add(new RadialSlotConfig
                    {
                        Slot = i + 1,
                        Kind = "VOICE",
                        Target = defaultSlots[i],
                        Label = defaultSlots[i] == "cheapmic" ? "CHEAP MIC" : defaultSlots[i].ToUpperInvariant()
                    });
                }
            }

            if (_config.MicOutputDeviceId == -1)
            {
                for (int i = 0; i < WaveOut.DeviceCount; i++)
                {
                    var name = WaveOut.GetCapabilities(i).ProductName;
                    if (name.Contains("CABLE", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("VB-Audio", StringComparison.OrdinalIgnoreCase))
                    {
                        _config.MicOutputDeviceId = i;
                        break;
                    }
                }
            }

            ApplyAudioConfig();
        }

        private void LoadThemesFromDisk()
        {
            _loadedThemes.Clear();
            if (!Directory.Exists(_themesDir)) return;

            foreach (var file in Directory.EnumerateFiles(_themesDir, "*.json").OrderBy(f => f))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(file));
                    _loadedThemes.Add(doc.RootElement.Clone());
                }
                catch { }
            }
        }

        private (string Accent, string Bg) GetCurrentThemeColors()
        {
            foreach (var th in _loadedThemes)
            {
                if (th.TryGetProperty("id", out var idEl) && idEl.GetString() == _config.ThemeId)
                {
                    if (th.TryGetProperty("colors", out var cols))
                    {
                        string acc = cols.TryGetProperty("accent", out var a) ? (a.GetString() ?? "#3EFF7D") : "#3EFF7D";
                        string bg = cols.TryGetProperty("bg", out var b) ? (b.GetString() ?? "#040B06") : "#040B06";
                        return (acc, bg);
                    }
                }
            }
            return ("#3EFF7D", "#040B06");
        }

        private void ApplyWindowThemeBackground()
        {
            try
            {
                var (_, bgHex) = GetCurrentThemeColors();
                var wpfColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(bgHex);
                var brush = new SolidColorBrush(wpfColor);
                Background = brush;
                if (RootGrid != null) RootGrid.Background = brush;
                if (webView != null)
                    webView.DefaultBackgroundColor = DrawingColor.FromArgb(255, wpfColor.R, wpfColor.G, wpfColor.B);
            }
            catch { }
        }

        private void ApplyAudioConfig()
        {
            _audio.ConfigureRouting(_config.LocalDeviceId, _config.MicOutputDeviceId, _config.MicInputDeviceId, _config.MicSampleRate);
            _audio.SetLocalVolume(_config.LocalVolume);
            _audio.SetMicVoiceVolume(_config.MicVoiceVolume);
            _audio.SetMicMediaVolume(_config.MicMediaVolume);
            _audio.SetSfxVolume(_config.SfxVolume);
            _audio.SetRoutingOptions(_config.PlayMusicToMic, _config.PlaySfxToMic, _config.HearSfxLocal, _config.OverlapSfx);
            _audio.SetVoiceConfig(_config.VoicePreset, _config.VoiceEnabled, _config.EffectMix, _config.NoiseReduction, _config.MicGainDb);
            _audio.SetHearMyself(_config.HearMyself);
            _audio.SetRadioFilter(_config.RadioFilter, _config.RadioCrackle, _config.RadioWarmth, _config.RadioBandpass);
        }

        private void SyncGlobalHotkeys()
        {
            _hotkeys.UpdateBindings(_config.RadialKeyVk, _config.Hotkeys, _config.Soundpad);
        }

        private void SaveConfig()
        {
            try
            {
                var dir = Path.GetDirectoryName(_configPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(_configPath, JsonSerializer.Serialize(_config, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        private void MainWindow_SourceInitialized(object? sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            _hwndSource = HwndSource.FromHwnd(_hwnd);
            _hwndSource?.AddHook(WndProc);
            StateChanged += (_, _) => SendToUi(new { type = "windowState", maximized = WindowState == WindowState.Maximized });

            _hotkeys.RadialKeyDown += () => Dispatcher.BeginInvoke(() =>
            {
                if (_radialOpen) return;
                _radialOpen = true;
                SyncRadialOverlay();
                var (acc, bg) = GetCurrentThemeColors();
                _radialOverlay?.SetAccentHex(acc, bg);
                _radialOverlay?.Show();
                _radialTimer.Start();
            });

            _hotkeys.RadialKeyUp += () => Dispatcher.BeginInvoke(() =>
            {
                if (!_radialOpen) return;
                _radialOpen = false;
                _radialTimer.Stop();
                int slot = _radialOverlay?.GetSelectedSlot() ?? -1;
                _radialOverlay?.Hide();
                if (slot >= 1 && slot <= 8) TriggerRadialSlot(slot);
            });

            _hotkeys.GlobalActionTriggered += actionName => Dispatcher.BeginInvoke(() => HandleGlobalAction(actionName));
            _hotkeys.SoundpadKeyTriggered += soundId => Dispatcher.BeginInvoke(() =>
            {
                var item = _config.Soundpad.FirstOrDefault(s => s.Id == soundId);
                if (item != null) _audio.PlaySoundEffect(item.Path);
            });

            SyncGlobalHotkeys();
            _hotkeys.Start();

            _radialOverlay = new RadialOverlayWindow();
            var (accColor, bgColor) = GetCurrentThemeColors();
            _radialOverlay.SetAccentHex(accColor, bgColor);
            SyncRadialOverlay();
        }

        private void HandleGlobalAction(string actionName)
        {
            switch (actionName)
            {
                case "playPause":
                    TogglePauseAction();
                    break;
                case "nextTrack":
                    PlayNext();
                    break;
                case "prevTrack":
                    PlayPrev();
                    break;
                case "stopTrack":
                    _audio.Stop();
                    PushStateToUi();
                    break;
                case "toggleMic":
                    bool active = _audio.ToggleMicPassThrough();
                    PushStateToUi();
                    SendToUi(new { type = "toast", message = active ? $"MIC ON ({_audio.ActiveMicFormatInfo})" : "MIC OFF" });
                    break;
                case "toggleMonitor":
                    _config.HearMyself = !_config.HearMyself;
                    _audio.SetHearMyself(_config.HearMyself);
                    SaveConfig();
                    SendToUi(new { type = "monitorSync", hearMyself = _config.HearMyself });
                    SendToUi(new { type = "toast", message = _config.HearMyself ? "MONITOR (HEAR MYSELF): ON" : "MONITOR (HEAR MYSELF): OFF" });
                    break;
                case "stopAllSfx":
                    _audio.StopAllSfx();
                    SendToUi(new { type = "toast", message = "ALL SFX STOPPED" });
                    break;
            }
        }

        private void SyncRadialOverlay()
        {
            if (_radialOverlay == null) return;
            var list = _config.RadialSlots.Select(r => new RadialSlotInfo
            {
                Slot = r.Slot,
                Kind = r.Kind == "VOICE" ? "VOI" : "SND",
                Label = r.Label
            }).ToList();
            _radialOverlay.UpdateSlots(list);
        }

        private void TriggerRadialSlot(int slot)
        {
            var cfg = _config.RadialSlots.FirstOrDefault(r => r.Slot == slot);
            if (cfg == null) return;

            if (cfg.Kind == "VOICE")
            {
                _config.VoicePreset = cfg.Target;
                _config.VoiceEnabled = cfg.Target != "none";
                ApplyAudioConfig();
                SaveConfig();
                SendToUi(new { type = "voiceSync", preset = _config.VoicePreset, enabled = _config.VoiceEnabled });
                SendToUi(new { type = "toast", message = $"VOICE PRESET: {cfg.Label}" });
            }
            else if (cfg.Kind == "SOUND")
            {
                var item = _config.Soundpad.FirstOrDefault(s => s.Id == cfg.Target);
                if (item != null) _audio.PlaySoundEffect(item.Path);
            }
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                string userDataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "RetroPlayer_v4",
                    "WebView2"
                );
                Directory.CreateDirectory(userDataFolder);
                var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
                await webView.EnsureCoreWebView2Async(env);

                var core = webView.CoreWebView2;
                core.Settings.AreDevToolsEnabled = true;
                core.Settings.IsWebMessageEnabled = true;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.WebMessageReceived += Core_WebMessageReceived;

                ApplyWindowThemeBackground();

                string wwwrootPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot");
                if (Directory.Exists(wwwrootPath))
                {
                    core.SetVirtualHostNameToFolderMapping(VirtualHost, wwwrootPath, CoreWebView2HostResourceAccessKind.Allow);
                    core.Navigate($"https://{VirtualHost}/index.html");
                }
                else
                {
                    RevealWindow();
                    System.Windows.MessageBox.Show($"Папка wwwroot не найдена:\n{wwwrootPath}", "RetroPlayer v4.0 Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }

                _stateTimer.Start();
                _meterTimer.Start();
            }
            catch (Exception ex)
            {
                RevealWindow();
                System.Windows.MessageBox.Show($"Ошибка WebView2:\n{ex.Message}", "RetroPlayer v4.0 Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RevealWindow()
        {
            if (_uiRevealed) return;
            _uiRevealed = true;
            webView.Visibility = Visibility.Visible;
            Opacity = 1.0;
            Activate();
        }

        private void SendToUi(object payload)
        {
            try
            {
                if (webView?.CoreWebView2 == null) return;
                webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(payload));
            }
            catch { }
        }

        private void ScanAllFolders()
        {
            var list = new List<TrackItem>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int dupes = 0;
            int idx = 0;

            foreach (var rootFolder in _config.Folders.Where(Directory.Exists))
            {
                string rootName = new DirectoryInfo(rootFolder).Name.ToUpperInvariant();
                IEnumerable<string> files;
                try
                {
                    files = Directory.EnumerateFiles(rootFolder, "*.*", SearchOption.AllDirectories)
                        .Where(f => AudioExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
                }
                catch { continue; }

                foreach (var f in files)
                {
                    string fileName = Path.GetFileNameWithoutExtension(f);
                    string artist = "Local Library";
                    string title = fileName;
                    string album = "Single";
                    string genre = "Audio";
                    string year = "----";
                    string durationStr = "00:00";
                    double durSec = 0;
                    string ext = Path.GetExtension(f).TrimStart('.').ToUpperInvariant();
                    string formatInfo = $"{ext} :: 44.1 kHz :: STEREO";
                    string bitrateLabel = "Lossy";

                    int sep = fileName.IndexOf(" - ", StringComparison.Ordinal);
                    if (sep > 0)
                    {
                        artist = fileName.Substring(0, sep).Trim();
                        title = fileName.Substring(sep + 3).Trim();
                    }

                    long fileSize = 0;
                    try { fileSize = new FileInfo(f).Length; } catch { }
                    string dedupeKey = $"{artist}|{title}|{fileSize / 4096}";
                    if (!seenKeys.Add(dedupeKey))
                    {
                        dupes++;
                        continue;
                    }

                    try
                    {
                        using var tf = TagLib.File.Create(f);
                        if (!string.IsNullOrWhiteSpace(tf.Tag.Title)) title = tf.Tag.Title.Trim();
                        if (!string.IsNullOrWhiteSpace(tf.Tag.FirstPerformer)) artist = tf.Tag.FirstPerformer.Trim();
                        if (!string.IsNullOrWhiteSpace(tf.Tag.Album)) album = tf.Tag.Album.Trim();
                        if (!string.IsNullOrWhiteSpace(tf.Tag.FirstGenre)) genre = tf.Tag.FirstGenre.Trim();
                        if (tf.Tag.Year > 0) year = tf.Tag.Year.ToString();

                        durSec = tf.Properties.Duration.TotalSeconds;
                        durationStr = $"{(int)tf.Properties.Duration.TotalMinutes:D2}:{tf.Properties.Duration.Seconds:D2}";
                        double khz = tf.Properties.AudioSampleRate / 1000.0;
                        int kbps = tf.Properties.AudioBitrate;
                        string ch = tf.Properties.AudioChannels >= 2 ? "STEREO" : "MONO";
                        formatInfo = $"{ext} :: {khz:0.0} kHz :: {kbps} kbps :: {ch}";
                        bitrateLabel = (ext == "FLAC" || ext == "WAV") ? "Lossless" : $"{kbps} kbps";
                    }
                    catch
                    {
                        durationStr = GetDurationFast(f, out durSec);
                    }

                    string relDir = Path.GetRelativePath(rootFolder, Path.GetDirectoryName(f) ?? rootFolder);
                    string subFolder = relDir == "." ? "" : relDir.Replace('\\', '/');

                    list.Add(new TrackItem
                    {
                        Index = idx++,
                        Path = f,
                        Title = title,
                        Artist = artist,
                        Album = album,
                        Genre = genre,
                        Year = year,
                        FolderName = rootName,
                        SubFolder = subFolder,
                        Duration = durationStr,
                        DurationSec = durSec,
                        FormatInfo = formatInfo,
                        BitrateLabel = bitrateLabel
                    });
                }
            }

            _tracks = list;
            _dupesRemoved = dupes;
            if (_currentIndex >= _tracks.Count) _currentIndex = _tracks.Count > 0 ? 0 : -1;
        }

        private static string GetDurationFast(string path, out double seconds)
        {
            seconds = 0;
            try
            {
                using var r = new AudioFileReader(path);
                seconds = r.TotalTime.TotalSeconds;
                return $"{(int)r.TotalTime.TotalMinutes:D2}:{r.TotalTime.Seconds:D2}";
            }
            catch { return "00:00"; }
        }

        private string? ExtractCoverArtDataUrl(string path)
        {
            try
            {
                using var tf = TagLib.File.Create(path);
                var pic = tf.Tag.Pictures?.FirstOrDefault();
                if (pic != null && pic.Data != null && pic.Data.Count > 0)
                {
                    string mime = string.IsNullOrWhiteSpace(pic.MimeType) ? "image/jpeg" : pic.MimeType;
                    return $"data:{mime};base64,{Convert.ToBase64String(pic.Data.Data)}";
                }
            }
            catch { }
            return null;
        }

        private async Task LoadLyricsForTrackAsync(TrackItem track)
        {
            string basePath = Path.Combine(Path.GetDirectoryName(track.Path) ?? "", Path.GetFileNameWithoutExtension(track.Path));
            string localLrc = basePath + ".lrc";
            string localTxt = basePath + ".txt";
            string cachedLrc = Path.Combine(_lyricsCacheDir, $"{SanitizeFileName(track.Artist)}_{SanitizeFileName(track.Title)}.lrc");

            if (File.Exists(localLrc))
            {
                SendToUi(new { type = "lyrics", trackIndex = track.Index, source = "LOCAL .LRC", content = File.ReadAllText(localLrc), synced = true });
                return;
            }
            if (File.Exists(cachedLrc))
            {
                SendToUi(new { type = "lyrics", trackIndex = track.Index, source = "CACHED .LRC", content = File.ReadAllText(cachedLrc), synced = true });
                return;
            }
            if (File.Exists(localTxt))
            {
                SendToUi(new { type = "lyrics", trackIndex = track.Index, source = "LOCAL .TXT", content = File.ReadAllText(localTxt), synced = false });
                return;
            }

            try
            {
                using var tf = TagLib.File.Create(track.Path);
                if (!string.IsNullOrWhiteSpace(tf.Tag.Lyrics))
                {
                    bool hasTs = tf.Tag.Lyrics.Contains("[0");
                    SendToUi(new { type = "lyrics", trackIndex = track.Index, source = "EMBEDDED TAG", content = tf.Tag.Lyrics, synced = hasTs });
                    return;
                }
            }
            catch { }

            try
            {
                string qArtist = Uri.EscapeDataString(track.Artist);
                string qTitle = Uri.EscapeDataString(track.Title);
                string url = $"https://lrclib.net/api/get?artist_name={qArtist}&track_name={qTitle}";
                var resp = await _http.GetAsync(url);
                if (resp.IsSuccessStatusCode)
                {
                    string json = await resp.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("syncedLyrics", out var syncEl) && syncEl.ValueKind == JsonValueKind.String)
                    {
                        string lrc = syncEl.GetString() ?? "";
                        if (!string.IsNullOrWhiteSpace(lrc))
                        {
                            try { File.WriteAllText(cachedLrc, lrc); } catch { }
                            SendToUi(new { type = "lyrics", trackIndex = track.Index, source = "LRCLIB SYNCED", content = lrc, synced = true });
                            return;
                        }
                    }
                    if (doc.RootElement.TryGetProperty("plainLyrics", out var plainEl) && plainEl.ValueKind == JsonValueKind.String)
                    {
                        string txt = plainEl.GetString() ?? "";
                        if (!string.IsNullOrWhiteSpace(txt))
                        {
                            SendToUi(new { type = "lyrics", trackIndex = track.Index, source = "LRCLIB PLAIN", content = txt, synced = false });
                            return;
                        }
                    }
                }
            }
            catch { }

            SendToUi(new { type = "lyrics", trackIndex = track.Index, source = "NONE", content = "", synced = false });
        }

        private async Task GenerateAiLyricsOnDemandAsync(TrackItem track)
        {
            var env = await _aiInstaller.CheckEnvironmentAsync();
            if (!env.HasPython)
            {
                SendToUi(new
                {
                    type = "aiInstallProgress",
                    state = "python_missing",
                    percent = 0,
                    message = "PYTHON НЕ УСТАНОВЛЕН! ОТКРОЙТЕ F9: SETTINGS ДЛЯ УСТАНОВКИ.",
                    pythonUrl = AiLyricsInstaller.PythonUrl
                });
                SendToUi(new { type = "toast", message = "PYTHON НЕ НАЙДЕН — ОТКРОЙТЕ F9: SETTINGS" });
                return;
            }

            SendToUi(new { type = "toast", message = "AI LYRICS: РАСПОЗНАВАНИЕ (FASTER-WHISPER)..." });
            SendToUi(new { type = "lyricsStatus", status = "AI RECOGNIZING..." });

            string workerPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ai_lyrics_worker.py");
            string outLrc = Path.Combine(Path.GetDirectoryName(track.Path) ?? _lyricsCacheDir, Path.GetFileNameWithoutExtension(track.Path) + ".lrc");

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = env.PythonExe,
                    Arguments = $"\"{workerPath}\" \"{track.Path}\" \"{outLrc}\" \"{_config.WhisperModel}\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using var proc = Process.Start(psi);
                if (proc == null)
                {
                    SendToUi(new { type = "toast", message = "AI LYRICS ERROR: PYTHON NOT FOUND" });
                    return;
                }

                _ = await proc.StandardOutput.ReadToEndAsync();
                string stderr = await proc.StandardError.ReadToEndAsync();
                await proc.WaitForExitAsync();

                if (proc.ExitCode == 0 && File.Exists(outLrc))
                {
                    string lrc = File.ReadAllText(outLrc);
                    SendToUi(new { type = "lyrics", trackIndex = track.Index, source = "AI WHISPER .LRC", content = lrc, synced = true });
                    SendToUi(new { type = "toast", message = "AI LYRICS СОХРАНЁН В .LRC!" });
                }
                else
                {
                    string err = string.IsNullOrWhiteSpace(stderr) ? "Установите faster-whisper в F9: SETTINGS" : stderr.Trim();
                    SendToUi(new { type = "toast", message = $"AI LYRICS: {err}" });
                    SendToUi(new { type = "lyricsStatus", status = "AI FAILED (CHECK F9)" });
                }
            }
            catch (Exception ex)
            {
                SendToUi(new { type = "toast", message = $"AI LYRICS ERROR: {ex.Message}" });
            }
        }

        private async Task CheckPythonStatusToUiAsync()
        {
            var env = await _aiInstaller.CheckEnvironmentAsync();
            if (!env.HasPython)
            {
                SendToUi(new
                {
                    type = "aiInstallProgress",
                    state = "python_missing",
                    percent = 0,
                    message = "PYTHON НЕ НАЙДЕН В СИСТЕМЕ.",
                    pythonUrl = AiLyricsInstaller.PythonUrl
                });
            }
            else if (env.HasWhisper)
            {
                SendToUi(new
                {
                    type = "aiInstallProgress",
                    state = "installed",
                    percent = 100,
                    message = $"{env.VersionText.ToUpperInvariant()} • FASTER-WHISPER ГОТОВ К РАБОТЕ",
                    pythonUrl = AiLyricsInstaller.PythonUrl
                });
            }
            else
            {
                SendToUi(new
                {
                    type = "aiInstallProgress",
                    state = "ready_to_install",
                    percent = 0,
                    message = $"{env.VersionText.ToUpperInvariant()} НАЙДЕН • НАЖМИТЕ ДЛЯ ТИХОЙ УСТАНОВКИ FASTER-WHISPER",
                    pythonUrl = AiLyricsInstaller.PythonUrl
                });
            }
        }

        private static string SanitizeFileName(string input)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                input = input.Replace(c, '_');
            return input.Length > 48 ? input.Substring(0, 48) : input;
        }

        private void PushInitialData()
        {
            ScanAllFolders();
            LoadThemesFromDisk();
            SyncGlobalHotkeys();

            SendToUi(new
            {
                type = "init",
                config = _config,
                defaultHotkeys = PlayerConfig.CreateDefaultHotkeys(),
                tracks = _tracks,
                dupesRemoved = _dupesRemoved,
                themes = _loadedThemes,
                outputDevices = _audio.GetOutputDevices(),
                inputDevices = _audio.GetInputDevices(),
                micActive = _audio.IsMicActive,
                micFormat = _audio.ActiveMicFormatInfo,
                hearMyself = _audio.HearMyself
            });

            PushStateToUi();
            _ = CheckPythonStatusToUiAsync();

            SendToUi(new { type = "boot" });
            RevealWindow();
        }

        private void PushStateToUi()
        {
            var current = (_currentIndex >= 0 && _currentIndex < _tracks.Count) ? _tracks[_currentIndex] : null;
            SendToUi(new
            {
                type = "state",
                index = _currentIndex,
                title = current?.Title ?? "---",
                artist = current?.Artist ?? "---",
                album = current?.Album ?? "---",
                genre = current?.Genre ?? "---",
                year = current?.Year ?? "----",
                formatInfo = current?.FormatInfo ?? "---",
                bitrateLabel = current?.BitrateLabel ?? "---",
                currentTime = _audio.CurrentSeconds,
                duration = _audio.TotalSeconds,
                isPlaying = _audio.IsPlaying,
                isPaused = _audio.IsPaused,
                micActive = _audio.IsMicActive,
                micFormat = _audio.ActiveMicFormatInfo,
                hearMyself = _audio.HearMyself
            });
        }

        private void PushMeterToUi()
        {
            if (!_audio.IsPlaying && !_audio.IsMicActive)
            {
                if (_wasMeterActive)
                {
                    _wasMeterActive = false;
                    SendToUi(new { type = "meter", left = 0f, right = 0f, peak = 0f, micLevel = 0f });
                }
                return;
            }

            _wasMeterActive = true;
            var (_, left, right, peak) = _audio.GetMeterSnapshot();
            SendToUi(new
            {
                type = "meter",
                left,
                right,
                peak,
                micLevel = _audio.GetMicLevel()
            });
        }

        private void PlayTrackAt(int index)
        {
            if (index < 0 || index >= _tracks.Count) return;
            _currentIndex = index;
            var track = _tracks[index];
            try
            {
                _audio.Play(track.Path);
            }
            catch (Exception ex)
            {
                SendToUi(new { type = "toast", message = $"Ошибка: {ex.Message}" });
            }

            PushStateToUi();
            string? cover = ExtractCoverArtDataUrl(track.Path);
            SendToUi(new { type = "trackMedia", index, cover });
            _ = LoadLyricsForTrackAsync(track);
        }

        private void OnTrackEnded()
        {
            if (_tracks.Count == 0) return;
            if (_config.RepeatMode)
            {
                PlayTrackAt(_currentIndex);
            }
            else if (_config.ShuffleMode && _tracks.Count > 1)
            {
                int nextIdx;
                do { nextIdx = _rng.Next(_tracks.Count); } while (nextIdx == _currentIndex);
                PlayTrackAt(nextIdx);
            }
            else
            {
                PlayNext();
            }
        }

        private void PlayNext()
        {
            if (_tracks.Count == 0) return;
            if (_config.ShuffleMode && _tracks.Count > 1)
            {
                int nextIdx;
                do { nextIdx = _rng.Next(_tracks.Count); } while (nextIdx == _currentIndex);
                PlayTrackAt(nextIdx);
                return;
            }
            PlayTrackAt((_currentIndex + 1) % _tracks.Count);
        }

        private void PlayPrev()
        {
            if (_tracks.Count == 0) return;
            PlayTrackAt(_currentIndex <= 0 ? _tracks.Count - 1 : _currentIndex - 1);
        }

        private void TogglePauseAction()
        {
            if (!_audio.IsPlaying && !_audio.IsPaused && _tracks.Count > 0)
                PlayTrackAt(_currentIndex >= 0 ? _currentIndex : 0);
            else
                _audio.TogglePause();
            PushStateToUi();
        }

        private void ToggleMiniMode()
        {
            _isMiniMode = !_isMiniMode;
            if (_isMiniMode)
            {
                if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
                _savedNormalBounds = new Rect(Left, Top, Width, Height);
                Topmost = true;
                Width = 520;
                Height = 136;
            }
            else
            {
                Topmost = false;
                Left = _savedNormalBounds.Left;
                Top = _savedNormalBounds.Top;
                Width = Math.Max(980, _savedNormalBounds.Width);
                Height = Math.Max(640, _savedNormalBounds.Height);
            }
            SendToUi(new { type = "miniMode", enabled = _isMiniMode });
        }

        private void Core_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string raw = e.TryGetWebMessageAsString();
                if (string.IsNullOrWhiteSpace(raw)) return;
                using var doc = JsonDocument.Parse(raw);
                var root = doc.RootElement;
                string action = root.TryGetProperty("action", out var a) ? (a.GetString() ?? "") : "";

                Dispatcher.Invoke(() =>
                {
                    switch (action)
                    {
                        case "ready":
                            PushInitialData();
                            break;

                        case "drag":
                            ReleaseCapture();
                            SendMessage(_hwnd, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
                            break;

                        case "minimize":
                            WindowState = WindowState.Minimized;
                            break;

                        case "maximize":
                            if (_isMiniMode) ToggleMiniMode();
                            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                            break;

                        case "toggleMini":
                            ToggleMiniMode();
                            break;

                        case "closeNow":
                            webView.Visibility = Visibility.Hidden;
                            Opacity = 0;
                            _forceClosing = true;
                            Close();
                            break;

                        case "openUrl":
                            if (root.TryGetProperty("url", out var urlEl))
                            {
                                string url = urlEl.GetString() ?? "";
                                if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                                {
                                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                                }
                            }
                            break;

                        case "addFolder":
                            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
                            {
                                dlg.Description = "Выберите папку с музыкой (сканирует подпапки рекурсивно)";
                                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                                {
                                    if (!_config.Folders.Contains(dlg.SelectedPath))
                                        _config.Folders.Add(dlg.SelectedPath);
                                    SaveConfig();
                                    ScanAllFolders();
                                    SendToUi(new { type = "libraryUpdate", tracks = _tracks, folders = _config.Folders, dupesRemoved = _dupesRemoved });
                                    if (_tracks.Count > 0 && !_audio.IsPlaying) PlayTrackAt(0);
                                }
                            }
                            break;

                        case "toggleFavorite":
                            if (root.TryGetProperty("path", out var pEl))
                            {
                                string p = pEl.GetString() ?? "";
                                if (_config.Favorites.Contains(p)) _config.Favorites.Remove(p);
                                else _config.Favorites.Add(p);
                                SaveConfig();
                                SendToUi(new { type = "favoritesUpdate", favorites = _config.Favorites });
                            }
                            break;

                        case "playIndex":
                            if (root.TryGetProperty("index", out var idxEl)) PlayTrackAt(idxEl.GetInt32());
                            break;

                        case "togglePause":
                            TogglePauseAction();
                            break;

                        case "stop":
                            _audio.Stop();
                            PushStateToUi();
                            break;

                        case "next":
                            PlayNext();
                            break;

                        case "prev":
                            PlayPrev();
                            break;

                        case "seek":
                            if (root.TryGetProperty("seconds", out var sEl)) _audio.Seek(sEl.GetDouble());
                            PushStateToUi();
                            break;

                        case "setVolume":
                        {
                            string vt = root.GetProperty("target").GetString() ?? "local";
                            int rawVal = root.GetProperty("value").GetInt32();
                            if (vt == "local")
                            {
                                _config.LocalVolume = Math.Clamp(rawVal / 100f, 0f, 1.0f);
                                _audio.SetLocalVolume(_config.LocalVolume);
                            }
                            else if (vt == "micVoice")
                            {
                                _config.MicVoiceVolume = Math.Clamp(rawVal / 100f, 0f, 3.0f);
                                _audio.SetMicVoiceVolume(_config.MicVoiceVolume);
                            }
                            else if (vt == "micMedia")
                            {
                                _config.MicMediaVolume = Math.Clamp(rawVal / 100f, 0f, 3.0f);
                                _audio.SetMicMediaVolume(_config.MicMediaVolume);
                            }
                            else if (vt == "sfx")
                            {
                                _config.SfxVolume = Math.Clamp(rawVal / 100f, 0f, 2.0f);
                                _audio.SetSfxVolume(_config.SfxVolume);
                            }
                            SaveConfig();
                            break;
                        }

                        case "setHearMyself":
                            _config.HearMyself = root.GetProperty("enabled").GetBoolean();
                            _audio.SetHearMyself(_config.HearMyself);
                            SaveConfig();
                            SendToUi(new { type = "monitorSync", hearMyself = _config.HearMyself });
                            break;

                        case "setRoutingOptions":
                            if (root.TryGetProperty("playMusicToMic", out var pmm)) _config.PlayMusicToMic = pmm.GetBoolean();
                            if (root.TryGetProperty("playSfxToMic", out var psm)) _config.PlaySfxToMic = psm.GetBoolean();
                            if (root.TryGetProperty("hearSfxLocal", out var hsl)) _config.HearSfxLocal = hsl.GetBoolean();
                            if (root.TryGetProperty("overlapSfx", out var ov)) _config.OverlapSfx = ov.GetBoolean();
                            _audio.SetRoutingOptions(_config.PlayMusicToMic, _config.PlaySfxToMic, _config.HearSfxLocal, _config.OverlapSfx);
                            SaveConfig();
                            SendToUi(new
                            {
                                type = "routingSync",
                                playMusicToMic = _config.PlayMusicToMic,
                                playSfxToMic = _config.PlaySfxToMic,
                                hearSfxLocal = _config.HearSfxLocal,
                                overlapSfx = _config.OverlapSfx
                            });
                            break;

                        case "setRadioFilter":
                            _config.RadioFilter = root.GetProperty("enabled").GetBoolean();
                            if (root.TryGetProperty("crackle", out var cr)) _config.RadioCrackle = (float)cr.GetDouble();
                            if (root.TryGetProperty("warmth", out var wm)) _config.RadioWarmth = (float)wm.GetDouble();
                            if (root.TryGetProperty("bandpass", out var bp)) _config.RadioBandpass = (float)bp.GetDouble();
                            _audio.SetRadioFilter(_config.RadioFilter, _config.RadioCrackle, _config.RadioWarmth, _config.RadioBandpass);
                            SaveConfig();
                            break;

                        case "setPlaybackModes":
                            if (root.TryGetProperty("repeat", out var rep)) _config.RepeatMode = rep.GetBoolean();
                            if (root.TryGetProperty("shuffle", out var shf)) _config.ShuffleMode = shf.GetBoolean();
                            SaveConfig();
                            break;

                        case "setVisualPrefs":
                            if (root.TryGetProperty("diskShape", out var ds)) _config.DiskShape = ds.GetString() ?? "disk";
                            if (root.TryGetProperty("coverMode", out var cm)) _config.CoverMode = cm.GetString() ?? "hd";
                            if (root.TryGetProperty("unifiedTilt3d", out var ut)) _config.UnifiedTilt3d = ut.GetBoolean();
                            SaveConfig();
                            break;

                        case "requestAiLyrics":
                            if (_currentIndex >= 0 && _currentIndex < _tracks.Count)
                                _ = GenerateAiLyricsOnDemandAsync(_tracks[_currentIndex]);
                            break;

                        case "installAiLyrics":
                            _ = _aiInstaller.InstallFasterWhisperAsync(p => Dispatcher.BeginInvoke(() =>
                            {
                                SendToUi(new
                                {
                                    type = "aiInstallProgress",
                                    state = p.State,
                                    percent = p.Percent,
                                    message = p.Message,
                                    logLine = p.LogLine,
                                    pythonUrl = p.PythonDownloadUrl
                                });
                            }));
                            break;

                        case "checkPython":
                            _ = CheckPythonStatusToUiAsync();
                            break;

                        case "setTheme":
                            _config.ThemeId = root.GetProperty("themeId").GetString() ?? "ibm_green";
                            ApplyWindowThemeBackground();
                            var (acc, bg) = GetCurrentThemeColors();
                            _radialOverlay?.SetAccentHex(acc, bg);
                            SaveConfig();
                            break;

                        case "reloadThemes":
                            LoadThemesFromDisk();
                            SendToUi(new { type = "themesUpdate", themes = _loadedThemes });
                            SendToUi(new { type = "toast", message = $"LOADED {_loadedThemes.Count} THEMES" });
                            break;

                        case "openThemesFolder":
                            try { Process.Start("explorer.exe", _themesDir); } catch { }
                            break;

                        case "toggleMic":
                            bool active = _audio.ToggleMicPassThrough();
                            PushStateToUi();
                            SendToUi(new { type = "toast", message = active ? $"MIC ON ({_audio.ActiveMicFormatInfo})" : "MIC PASS-THROUGH: OFF" });
                            break;

                        case "addSoundFile":
                        {
                            var ofd = new Microsoft.Win32.OpenFileDialog
                            {
                                Multiselect = true,
                                Filter = "Audio Files|*.mp3;*.wav;*.flac;*.m4a;*.ogg|All Files|*.*"
                            };
                            string targetFolder = root.TryGetProperty("folder", out var fEl) ? (fEl.GetString() ?? "ALL SOUNDS") : "ALL SOUNDS";
                            if (ofd.ShowDialog() == true)
                            {
                                foreach (var f in ofd.FileNames)
                                {
                                    _config.Soundpad.Add(new SoundpadItem
                                    {
                                        Path = f,
                                        Name = Path.GetFileName(f),
                                        Folder = targetFolder == "ALL SOUNDS" ? "MEMES" : targetFolder,
                                        Duration = GetDurationFast(f, out _)
                                    });
                                }
                                SaveConfig();
                                SendToUi(new { type = "soundpadUpdate", soundpad = _config.Soundpad, folders = _config.SoundpadFolders });
                            }
                            break;
                        }

                        case "removeSoundFile":
                        {
                            string delId = root.GetProperty("id").GetString() ?? "";
                            _config.Soundpad.RemoveAll(s => s.Id == delId);
                            SaveConfig();
                            SyncGlobalHotkeys();
                            SendToUi(new { type = "soundpadUpdate", soundpad = _config.Soundpad, folders = _config.SoundpadFolders });
                            break;
                        }

                        case "addSoundFolder":
                        {
                            string newF = root.GetProperty("name").GetString()?.Trim().ToUpperInvariant() ?? "";
                            if (!string.IsNullOrEmpty(newF) && !_config.SoundpadFolders.Contains(newF))
                            {
                                _config.SoundpadFolders.Add(newF);
                                SaveConfig();
                                SendToUi(new { type = "soundpadUpdate", soundpad = _config.Soundpad, folders = _config.SoundpadFolders });
                            }
                            break;
                        }

                        case "setHotkeyCapture":
                            _hotkeys.IsCapturing = root.GetProperty("capturing").GetBoolean();
                            break;

                        case "bindSoundHotkey":
                        {
                            string sid = root.GetProperty("id").GetString() ?? "";
                            string hk = root.GetProperty("hotkey").GetString() ?? "";
                            int vk = root.GetProperty("vkCode").GetInt32();
                            var spItem = _config.Soundpad.FirstOrDefault(x => x.Id == sid);
                            if (spItem != null)
                            {
                                spItem.Hotkey = hk;
                                spItem.VkCode = vk;
                                SaveConfig();
                                SyncGlobalHotkeys();
                                SendToUi(new { type = "soundpadUpdate", soundpad = _config.Soundpad, folders = _config.SoundpadFolders });
                            }
                            break;
                        }

                        case "bindCustomHotkey":
                        {
                            string keyName = root.GetProperty("key").GetString() ?? "";
                            string code = root.GetProperty("code").GetString() ?? "";
                            string label = root.GetProperty("label").GetString() ?? "";
                            int vk = root.GetProperty("vkCode").GetInt32();
                            bool isFuncKey = GlobalHotkeyManager.IsFunctionKey(vk);
                            bool isTabKey = keyName.StartsWith("tab", StringComparison.Ordinal) || keyName == "saveSettings";

                            _config.Hotkeys[keyName] = new HotkeyBinding
                            {
                                Code = code,
                                Label = label,
                                VkCode = vk,
                                IsGlobal = !isFuncKey && !isTabKey
                            };
                            SaveConfig();
                            SyncGlobalHotkeys();
                            SendToUi(new { type = "hotkeysUpdate", hotkeys = _config.Hotkeys });
                            SendToUi(new { type = "toast", message = $"HOTKEY [{keyName.ToUpperInvariant()}] -> {label}" });
                            break;
                        }

                        case "resetHotkeys":
                            _config.Hotkeys = PlayerConfig.CreateDefaultHotkeys();
                            _config.RadialKeyVk = 0xA4;
                            _config.RadialKeyName = "LEFT ALT";
                            SaveConfig();
                            SyncGlobalHotkeys();
                            SendToUi(new { type = "hotkeysUpdate", hotkeys = _config.Hotkeys, radialKeyName = _config.RadialKeyName });
                            SendToUi(new { type = "toast", message = "HOTKEYS RESET TO DEFAULT" });
                            break;

                        case "playSoundId":
                        {
                            string pid = root.GetProperty("id").GetString() ?? "";
                            var pItem = _config.Soundpad.FirstOrDefault(x => x.Id == pid);
                            if (pItem != null) _audio.PlaySoundEffect(pItem.Path);
                            break;
                        }

                        case "stopAllSfx":
                            _audio.StopAllSfx();
                            break;

                        case "setVoiceState":
                            _config.VoicePreset = root.GetProperty("preset").GetString() ?? "none";
                            _config.VoiceEnabled = root.GetProperty("enabled").GetBoolean();
                            _config.EffectMix = root.GetProperty("mix").GetInt32() / 100f;
                            _audio.SetVoiceConfig(_config.VoicePreset, _config.VoiceEnabled, _config.EffectMix, _config.NoiseReduction, _config.MicGainDb);
                            SaveConfig();
                            break;

                        case "setRadialSlot":
                        {
                            int rSlot = root.GetProperty("slot").GetInt32();
                            var rCfg = _config.RadialSlots.FirstOrDefault(r => r.Slot == rSlot);
                            if (rCfg != null)
                            {
                                rCfg.Kind = root.GetProperty("kind").GetString() ?? "VOICE";
                                rCfg.Target = root.GetProperty("target").GetString() ?? "";
                                rCfg.Label = root.GetProperty("label").GetString() ?? "EMPTY";
                                SaveConfig();
                                SyncRadialOverlay();
                                SendToUi(new { type = "radialUpdate", radialSlots = _config.RadialSlots });
                            }
                            break;
                        }

                        case "setRadialKey":
                            _config.RadialKeyVk = root.GetProperty("vkCode").GetInt32();
                            _config.RadialKeyName = root.GetProperty("keyName").GetString() ?? "LEFT ALT";
                            SaveConfig();
                            SyncGlobalHotkeys();
                            SendToUi(new { type = "toast", message = $"RADIAL KEY SET TO: {_config.RadialKeyName}" });
                            break;

                        case "saveSettings":
                            _config.LocalDeviceId = root.GetProperty("localDeviceId").GetInt32();
                            _config.MicOutputDeviceId = root.GetProperty("micOutputDeviceId").GetInt32();
                            _config.MicInputDeviceId = root.GetProperty("micInputDeviceId").GetInt32();
                            if (root.TryGetProperty("micSampleRate", out var srEl)) _config.MicSampleRate = srEl.GetInt32();
                            _config.NoiseReduction = root.GetProperty("noiseReduction").GetBoolean();
                            _config.MicGainDb = (float)root.GetProperty("micGainDb").GetDouble();
                            if (root.TryGetProperty("hearMyself", out var hmEl)) _config.HearMyself = hmEl.GetBoolean();
                            if (root.TryGetProperty("whisperModel", out var wmEl)) _config.WhisperModel = wmEl.GetString() ?? "base";
                            if (root.TryGetProperty("unifiedTilt3d", out var utEl)) _config.UnifiedTilt3d = utEl.GetBoolean();
                            ApplyAudioConfig();
                            SaveConfig();
                            SendToUi(new { type = "toast", message = "SETTINGS SAVED & APPLIED" });
                            break;

                        case "completeWizard":
                            if (root.TryGetProperty("localDeviceId", out var wLoc)) _config.LocalDeviceId = wLoc.GetInt32();
                            if (root.TryGetProperty("micOutputDeviceId", out var wMicOut)) _config.MicOutputDeviceId = wMicOut.GetInt32();
                            if (root.TryGetProperty("micInputDeviceId", out var wMicIn)) _config.MicInputDeviceId = wMicIn.GetInt32();
                            _config.FirstLaunchCompleted = true;
                            ApplyAudioConfig();
                            SaveConfig();
                            SendToUi(new { type = "wizardCompleted" });
                            SendToUi(new { type = "toast", message = "НАСТРОЙКА ЗАВЕРШЕНА • RETROPLAYER v4.0 ГОТОВ" });
                            break;
                    }
                });
            }
            catch { }
        }

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_forceClosing && webView?.CoreWebView2 != null)
            {
                e.Cancel = true;
                if (!_closingAnimationRunning)
                {
                    _closingAnimationRunning = true;
                    SendToUi(new { type = "powerOff" });
                }
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_GETMINMAXINFO)
            {
                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                if (monitor != IntPtr.Zero)
                {
                    var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                    if (GetMonitorInfo(monitor, ref info))
                    {
                        var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
                        mmi.ptMaxPosition.X = Math.Abs(info.rcWork.Left - info.rcMonitor.Left);
                        mmi.ptMaxPosition.Y = Math.Abs(info.rcWork.Top - info.rcMonitor.Top);
                        mmi.ptMaxSize.X = Math.Abs(info.rcWork.Right - info.rcWork.Left);
                        mmi.ptMaxSize.Y = Math.Abs(info.rcWork.Bottom - info.rcWork.Top);
                        Marshal.StructureToPtr(mmi, lParam, true);
                        handled = true;
                    }
                }
            }
            return IntPtr.Zero;
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            _hwndSource?.RemoveHook(WndProc);
            _gapTimer.Stop();
            _stateTimer.Stop();
            _meterTimer.Stop();
            _radialTimer.Stop();
            _hotkeys.Dispose();
            _radialOverlay?.Close();
            _audio.Dispose();
            webView?.Dispose();
        }
    }
}
