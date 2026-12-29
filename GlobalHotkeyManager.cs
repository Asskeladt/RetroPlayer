using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace RetroPlayer
{
    public sealed class GlobalHotkeyManager : IDisposable
    {
        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;

        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12; // Alt
        public const int VK_MEDIA_NEXT_TRACK = 0xB0;
        public const int VK_MEDIA_PREV_TRACK = 0xB1;
        public const int VK_MEDIA_STOP = 0xB2;
        public const int VK_MEDIA_PLAY_PAUSE = 0xB3;

        private IntPtr _hookId = IntPtr.Zero;
        private LowLevelKeyboardProc? _hookProc;
        private readonly object _sync = new();

        private int _radialVk = 0xA4;
        private Dictionary<int, string> _globalActions = new();
        private Dictionary<int, string> _soundpadKeys = new();
        private readonly HashSet<int> _heldKeys = new();

        private volatile bool _isCapturing = false;
        public bool IsCapturing
        {
            get => _isCapturing;
            set
            {
                _isCapturing = value;
                if (value) lock (_sync) { _heldKeys.Clear(); }
            }
        }

        public event Action? RadialKeyDown;
        public event Action? RadialKeyUp;
        public event Action<string>? GlobalActionTriggered;
        public event Action<string>? SoundpadKeyTriggered;

        public void Start()
        {
            if (_hookId != IntPtr.Zero) return;
            _hookProc = HookCallback;
            using var curProcess = Process.GetCurrentProcess();
            using var curModule = curProcess.MainModule;
            _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, GetModuleHandle(curModule?.ModuleName ?? ""), 0);
        }

        public void UpdateBindings(int radialKeyVk, Dictionary<string, HotkeyBinding> customHotkeys, IEnumerable<SoundpadItem> soundpadItems)
        {
            var actions = new Dictionary<int, string>();
            foreach (var kv in customHotkeys)
            {
                if (kv.Value.IsGlobal && kv.Value.VkCode > 0 && !IsReservedTabKey(kv.Value.VkCode))
                    actions[kv.Value.VkCode] = kv.Key;
            }

            var sfx = new Dictionary<int, string>();
            foreach (var item in soundpadItems)
            {
                if (item.VkCode > 0 && !IsReservedTabKey(item.VkCode))
                    sfx[item.VkCode] = item.Id;
            }

            lock (_sync)
            {
                _radialVk = radialKeyVk > 0 ? radialKeyVk : 0xA4;
                _globalActions = actions;
                _soundpadKeys = sfx;
            }
        }

        public static bool IsFunctionKey(int vkCode) => vkCode >= 0x70 && vkCode <= 0x87;

        public static bool IsReservedTabKey(int vkCode) =>
            vkCode is 0x70 or 0x72 or 0x74 or 0x76 or 0x78 or 0x79; // F1, F3, F5, F7, F9, F10

        private static bool IsModifierHeld() =>
            (GetAsyncKeyState(VK_MENU) & 0x8000) != 0 ||
            (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_isCapturing)
            {
                int vkCode = Marshal.ReadInt32(lParam);
                int msg = wParam.ToInt32();
                bool isDown = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
                bool isUp = msg == WM_KEYUP || msg == WM_SYSKEYUP;

                int radialVk;
                string? matchedAction = null;
                string? matchedSoundId = null;
                bool triggerDown = false;

                lock (_sync)
                {
                    radialVk = _radialVk;
                    if (isUp)
                    {
                        _heldKeys.Remove(vkCode);
                    }
                    else if (isDown && _heldKeys.Add(vkCode))
                    {
                        triggerDown = true;
                        if (vkCode != radialVk)
                        {
                            _globalActions.TryGetValue(vkCode, out matchedAction);
                            if (matchedAction == null)
                                _soundpadKeys.TryGetValue(vkCode, out matchedSoundId);
                        }
                    }
                }

                if (vkCode == radialVk)
                {
                    if (triggerDown) RadialKeyDown?.Invoke();
                    else if (isUp) RadialKeyUp?.Invoke();
                }
                else if (triggerDown)
                {
                    if (vkCode == VK_MEDIA_PLAY_PAUSE) GlobalActionTriggered?.Invoke("playPause");
                    else if (vkCode == VK_MEDIA_NEXT_TRACK) GlobalActionTriggered?.Invoke("nextTrack");
                    else if (vkCode == VK_MEDIA_PREV_TRACK) GlobalActionTriggered?.Invoke("prevTrack");
                    else if (vkCode == VK_MEDIA_STOP) GlobalActionTriggered?.Invoke("stopTrack");
                    else if (matchedAction != null && !IsModifierHeld())
                        GlobalActionTriggered?.Invoke(matchedAction);
                    else if (matchedSoundId != null && !IsModifierHeld())
                        SoundpadKeyTriggered?.Invoke(matchedSoundId);
                }
            }

            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            if (_hookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }
    }
}
