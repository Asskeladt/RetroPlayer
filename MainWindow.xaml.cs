using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using NAudio.Wave;
using Point = System.Windows.Point;

namespace RetroPlayer
{
    public class TrackItem
    {
        public int Index { get; set; }
        public string Path { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = "Unknown Artist";
        public string FolderName { get; set; } = "MUSIC";
        public string Duration { get; set; } = "00:00";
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
        public string Kind { get; set; } = "SOUND"; // SOUND or VOICE
        public string Target { get; set; } = ""; // Soundpad Id or Voice preset key
        public string Label { get; set; } = "EMPTY";
    }

    public class PlayerConfig
    {
        public List<string> Folders { get; set; } = new();
        public List<string> Favorites { get; set; } = new();
        public List<SoundpadItem> Soundpad { get; set; } = new();
        public List<string> SoundpadFolders { get; set; } = new() { "ALL SOUNDS", "MEMES", "SFX_RETRO", "VOICE_LINES" };
        public List<RadialSlotConfig> RadialSlots { get; set; } = new();
        public string Theme { get; set; } = "green";
        public float LocalVolume { get; set; } = 0.75f;
        public float MicVolume { get; set; } = 0.80f;
        public int LocalDeviceId { get; set; } = -1;
        public int MicOutputDeviceId { get; set; } = -1;
        public int MicInputDeviceId { get; set; } = 0;
        public bool PlayToMic { get; set; } = true;
        public bool HearSelf { get; set; } = true;
        public bool OverlapSfx { get; set; } = false;
        public string VoicePreset { get; set; } = "robot";
        public bool VoiceEnabled { get; set; } = false;
        public float EffectMix { get; set; } = 0.70f;
        public bool NoiseReduction { get; set; } = true;
        public float MicGainDb { get; set; } = 0f;
        public bool HearMyself { get; set; } = false;
    }

    public partial class MainWindow : Window
    {
        private const string VirtualHost = "retroplayer.local";
        private static readonly string[] AudioExtensions = { ".mp3", ".wav", ".flac", ".m4a", ".wma", ".aac" };

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] private static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;
        private const int VK_LMENU = 0xA4; // Left Alt

        private IntPtr _hwnd;
        private IntPtr _hookId = IntPtr.Zero;
        private LowLevelKeyboardProc? _hookProc;
        private readonly AudioEngine _audio = new();
        private readonly DispatcherTimer _timer = new();
        private readonly DispatcherTimer _radialTimer = new();
        private RadialOverlayWindow? _radialOverlay;
        private bool _radialOpen = false;

        private List<TrackItem> _tracks = new();
        private int _currentIndex = -1;
        private PlayerConfig _config = new();
        private string _configPath = string.Empty;

        public MainWindow()
        {
            InitializeComponent();
            _configPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RetroPlayer_v2_Final",
                "config.json"
            );
            LoadConfig();

            _audio.TrackEnded += () => Dispatcher.Invoke(PlayNext);
            _timer.Interval = TimeSpan.FromMilliseconds(200);
            _timer.Tick += (_, _) => PushStateToUi();

            _radialTimer.Interval = TimeSpan.FromMilliseconds(16);
            _radialTimer.Tick += (_, _) =>
            {
                if (_radialOpen && _radialOverlay != null && GetCursorPos(out POINT pt))
                {
                    _radialOverlay.UpdateCursor(new Point(pt.X, pt.Y));
                }
            };

            SourceInitialized += MainWindow_SourceInitialized;
            Loaded += MainWindow_Loaded;
            Closed += MainWindow_Closed;
        }

        private void LoadConfig()
        {
            try
            {
                if (File.Exists(_configPath))
                {
                    var json = File.ReadAllText(_configPath);
                    _config = JsonSerializer.Deserialize<PlayerConfig>(json) ?? new PlayerConfig();
                }
            }
            catch { _config = new PlayerConfig(); }

            if (_config.RadialSlots.Count < 8)
            {
                _config.RadialSlots.Clear();
                string[] defaults = { "radio", "robot", "chipmunk", "monster", "helium", "telephone", "echo", "alien" };
                for (int i = 0; i < 8; i++)
                {
                    _config.RadialSlots.Add(new RadialSlotConfig
                    {
                        Slot = i + 1,
                        Kind = "VOICE",
                        Target = defaults[i],
                        Label = defaults[i].ToUpperInvariant()
                    });
                }
            }

            // Auto-detect VB-Cable if not set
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

        private void ApplyAudioConfig()
        {
            _audio.ConfigureRouting(_config.LocalDeviceId, _config.MicOutputDeviceId, _config.MicInputDeviceId);
            _audio.SetLocalVolume(_config.LocalVolume);
            _audio.SetMicVolume(_config.MicVolume);
            _audio.SetOptions(_config.PlayToMic, _config.HearSelf, _config.OverlapSfx);
            _audio.SetVoiceConfig(_config.VoicePreset, _config.VoiceEnabled, _config.EffectMix,
                _config.NoiseReduction, _config.MicGainDb, _config.HearMyself);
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
            _hookProc = HookCallback;
            using var curProcess = Process.GetCurrentProcess();
            using var curModule = curProcess.MainModule;
            _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, GetModuleHandle(curModule?.ModuleName ?? ""), 0);

            _radialOverlay = new RadialOverlayWindow();
            _radialOverlay.SetTheme(_config.Theme);
            SyncRadialOverlay();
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

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int vkCode = Marshal.ReadInt32(lParam);
                int msg = wParam.ToInt32();

                if (vkCode == VK_LMENU)
                {
                    if ((msg == WM_SYSKEYDOWN || msg == WM_KEYDOWN) && !_radialOpen)
                    {
                        Dispatcher.BeginInvoke(() =>
                        {
                            _radialOpen = true;
                            SyncRadialOverlay();
                            _radialOverlay?.SetTheme(_config.Theme);
                            _radialOverlay?.Show();
                            _radialTimer.Start();
                        });
                    }
                    else if ((msg == WM_SYSKEYUP || msg == WM_KEYUP) && _radialOpen)
                    {
                        Dispatcher.BeginInvoke(() =>
                        {
                            _radialOpen = false;
                            _radialTimer.Stop();
                            int slot = _radialOverlay?.GetSelectedSlot() ?? -1;
                            _radialOverlay?.Hide();
                            if (slot >= 1 && slot <= 8) TriggerRadialSlot(slot);
                        });
                    }
                }
                else if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    // Check Soundpad global hotkeys
                    var match = _config.Soundpad.FirstOrDefault(s => s.VkCode > 0 && s.VkCode == vkCode);
                    if (match != null)
                    {
                        Dispatcher.BeginInvoke(() => _audio.PlaySoundEffect(match.Path));
                    }
                }
            }
            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        private void TriggerRadialSlot(int slot)
        {
            var cfg = _config.RadialSlots.FirstOrDefault(r => r.Slot == slot);
            if (cfg == null) return;
            if (cfg.Kind == "VOICE")
            {
                _config.VoicePreset = cfg.Target;
                _config.VoiceEnabled = true;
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
                    "RetroPlayer_v2_Final",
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

                string wwwrootPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot");
                if (Directory.Exists(wwwrootPath))
                {
                    core.SetVirtualHostNameToFolderMapping(VirtualHost, wwwrootPath, CoreWebView2HostResourceAccessKind.Allow);
                    core.Navigate($"https://{VirtualHost}/index.html");
                }
                else
                {
                    System.Windows.MessageBox.Show($"Папка wwwroot не найдена:\n{wwwrootPath}", "RetroPlayer Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                _timer.Start();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Ошибка WebView2:\n{ex.Message}", "RetroPlayer Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
            int idx = 0;
            foreach (var folder in _config.Folders.Where(Directory.Exists))
            {
                string folderName = new DirectoryInfo(folder).Name.ToUpperInvariant();
                var files = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
                    .Where(f => AudioExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                    .OrderBy(f => Path.GetFileName(f));

                foreach (var f in files)
                {
                    string name = Path.GetFileNameWithoutExtension(f);
                    string artist = "Local Library";
                    string title = name;
                    int sep = name.IndexOf(" - ", StringComparison.Ordinal);
                    if (sep > 0)
                    {
                        artist = name.Substring(0, sep).Trim();
                        title = name.Substring(sep + 3).Trim();
                    }
                    list.Add(new TrackItem
                    {
                        Index = idx++,
                        Path = f,
                        Title = title,
                        Artist = artist,
                        FolderName = folderName,
                        Duration = GetDurationFast(f)
                    });
                }
            }
            _tracks = list;
            if (_currentIndex >= _tracks.Count) _currentIndex = _tracks.Count > 0 ? 0 : -1;
        }

        private static string GetDurationFast(string path)
        {
            try
            {
                using var r = new AudioFileReader(path);
                return $"{(int)r.TotalTime.TotalMinutes:D2}:{r.TotalTime.Seconds:D2}";
            }
            catch { return "00:00"; }
        }

        private void PushInitialData()
        {
            ScanAllFolders();
            SendToUi(new
            {
                type = "init",
                config = _config,
                tracks = _tracks,
                outputDevices = _audio.GetOutputDevices(),
                inputDevices = _audio.GetInputDevices(),
                micActive = _audio.IsMicActive
            });
            PushStateToUi();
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
                currentTime = _audio.CurrentSeconds,
                duration = _audio.TotalSeconds,
                isPlaying = _audio.IsPlaying,
                isPaused = _audio.IsPaused,
                micActive = _audio.IsMicActive
            });
        }

        private void PlayTrackAt(int index)
        {
            if (index < 0 || index >= _tracks.Count) return;
            _currentIndex = index;
            try { _audio.Play(_tracks[index].Path); }
            catch (Exception ex) { SendToUi(new { type = "toast", message = $"Ошибка: {ex.Message}" }); }
            PushStateToUi();
        }

        private void PlayNext()
        {
            if (_tracks.Count == 0) return;
            PlayTrackAt((_currentIndex + 1) % _tracks.Count);
        }

        private void PlayPrev()
        {
            if (_tracks.Count == 0) return;
            PlayTrackAt(_currentIndex <= 0 ? _tracks.Count - 1 : _currentIndex - 1);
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
                        case "ready": PushInitialData(); break;
                        case "drag": ReleaseCapture(); SendMessage(_hwnd, WM_NCLBUTTONDOWN, HT_CAPTION, 0); break;
                        case "minimize": WindowState = WindowState.Minimized; break;
                        case "maximize": WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; break;
                        case "close": Close(); break;
                        case "addFolder":
                            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
                            {
                                dlg.Description = "Выберите папку с музыкой";
                                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                                {
                                    if (!_config.Folders.Contains(dlg.SelectedPath))
                                        _config.Folders.Add(dlg.SelectedPath);
                                    SaveConfig();
                                    ScanAllFolders();
                                    SendToUi(new { type = "libraryUpdate", tracks = _tracks, folders = _config.Folders });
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
                            if (!_audio.IsPlaying && !_audio.IsPaused && _tracks.Count > 0)
                                PlayTrackAt(_currentIndex >= 0 ? _currentIndex : 0);
                            else _audio.TogglePause();
                            PushStateToUi();
                            break;
                        case "stop": _audio.Stop(); PushStateToUi(); break;
                        case "next": PlayNext(); break;
                        case "prev": PlayPrev(); break;
                        case "seek":
                            if (root.TryGetProperty("seconds", out var sEl)) _audio.Seek(sEl.GetDouble());
                            PushStateToUi();
                            break;
                        case "setVolume":
                            string vt = root.GetProperty("target").GetString() ?? "local";
                            float vv = Math.Clamp(root.GetProperty("value").GetInt32() / 100f, 0f, 1f);
                            if (vt == "local") { _config.LocalVolume = vv; _audio.SetLocalVolume(vv); }
                            else { _config.MicVolume = vv; _audio.SetMicVolume(vv); }
                            SaveConfig();
                            break;
                        case "setRadioFilter":
                            _audio.SetRadioFilter(root.GetProperty("enabled").GetBoolean());
                            break;
                        case "setTheme":
                            _config.Theme = root.GetProperty("theme").GetString() ?? "green";
                            _radialOverlay?.SetTheme(_config.Theme);
                            SaveConfig();
                            break;
                        case "toggleMic":
                            bool active = _audio.ToggleMicPassThrough();
                            PushStateToUi();
                            SendToUi(new { type = "toast", message = active ? "MIC PASS-THROUGH: ON" : "MIC PASS-THROUGH: OFF" });
                            break;
                        case "addSoundFile":
                            var ofd = new Microsoft.Win32.OpenFileDialog
                            {
                                Multiselect = true,
                                Filter = "Audio Files|*.mp3;*.wav;*.flac;*.m4a|All Files|*.*"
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
                                        Duration = GetDurationFast(f)
                                    });
                                }
                                SaveConfig();
                                SendToUi(new { type = "soundpadUpdate", soundpad = _config.Soundpad, folders = _config.SoundpadFolders });
                            }
                            break;
                        case "addSoundFolder":
                            string newF = root.GetProperty("name").GetString()?.Trim().ToUpperInvariant() ?? "";
                            if (!string.IsNullOrEmpty(newF) && !_config.SoundpadFolders.Contains(newF))
                            {
                                _config.SoundpadFolders.Add(newF);
                                SaveConfig();
                                SendToUi(new { type = "soundpadUpdate", soundpad = _config.Soundpad, folders = _config.SoundpadFolders });
                            }
                            break;
                        case "bindSoundHotkey":
                            string sid = root.GetProperty("id").GetString() ?? "";
                            string hk = root.GetProperty("hotkey").GetString() ?? "";
                            int vk = root.GetProperty("vkCode").GetInt32();
                            var spItem = _config.Soundpad.FirstOrDefault(x => x.Id == sid);
                            if (spItem != null)
                            {
                                spItem.Hotkey = hk;
                                spItem.VkCode = vk;
                                SaveConfig();
                                SendToUi(new { type = "soundpadUpdate", soundpad = _config.Soundpad, folders = _config.SoundpadFolders });
                            }
                            break;
                        case "playSoundId":
                            string pid = root.GetProperty("id").GetString() ?? "";
                            var pItem = _config.Soundpad.FirstOrDefault(x => x.Id == pid);
                            if (pItem != null) _audio.PlaySoundEffect(pItem.Path);
                            break;
                        case "stopAllSfx": _audio.StopAllSfx(); break;
                        case "setSoundpadOptions":
                            _config.PlayToMic = root.GetProperty("playToMic").GetBoolean();
                            _config.HearSelf = root.GetProperty("hearSelf").GetBoolean();
                            _config.OverlapSfx = root.GetProperty("overlap").GetBoolean();
                            ApplyAudioConfig(); SaveConfig();
                            break;
                        case "setVoiceState":
                            _config.VoicePreset = root.GetProperty("preset").GetString() ?? "none";
                            _config.VoiceEnabled = root.GetProperty("enabled").GetBoolean();
                            _config.EffectMix = root.GetProperty("mix").GetInt32() / 100f;
                            ApplyAudioConfig(); SaveConfig();
                            break;
                        case "setRadialSlot":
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
                        case "saveSettings":
                            _config.LocalDeviceId = root.GetProperty("localDeviceId").GetInt32();
                            _config.MicOutputDeviceId = root.GetProperty("micOutputDeviceId").GetInt32();
                            _config.MicInputDeviceId = root.GetProperty("micInputDeviceId").GetInt32();
                            _config.NoiseReduction = root.GetProperty("noiseReduction").GetBoolean();
                            _config.MicGainDb = (float)root.GetProperty("micGainDb").GetDouble();
                            _config.HearMyself = root.GetProperty("hearMyself").GetBoolean();
                            ApplyAudioConfig(); SaveConfig();
                            SendToUi(new { type = "toast", message = "SETTINGS SAVED & APPLIED" });
                            break;
                    }
                });
            }
            catch { }
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            _timer.Stop();
            _radialTimer.Stop();
            if (_hookId != IntPtr.Zero) UnhookWindowsHookEx(_hookId);
            _radialOverlay?.Close();
            _audio.Dispose();
            webView?.Dispose();
        }
    }
}
