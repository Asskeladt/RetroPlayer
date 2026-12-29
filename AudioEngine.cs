using System;
using System.Collections.Generic;
using System.IO;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace RetroPlayer
{
    public sealed class AudioEngine : IDisposable
    {
        public const int TargetSampleRate = 48000;
        private readonly object _musicLock = new();
        private readonly object _micLock = new();
        private readonly object _sfxLock = new();

        private string? _currentTrackPath;
        private WaveOutEvent? _localOut;
        private AudioFileReader? _localFile;
        private SoftGainSampleProvider? _localNormGain;
        private MusicRadioFilterProvider? _localRadio;
        private SoftGainSampleProvider? _localVolGain;
        private AudioMeterProvider? _localMeter;

        private WaveOutEvent? _micMusicOut;
        private AudioFileReader? _micMusicFile;
        private SoftGainSampleProvider? _micMusicNormGain;
        private MusicRadioFilterProvider? _micMusicRadio;
        private SoftGainSampleProvider? _micMusicGain;

        private bool _manualStop = false;
        private bool _autoNormalize = true;
        private float _currentTrackNormGain = 1.0f;
        public float CurrentNormGain => _autoNormalize ? _currentTrackNormGain : 1.0f;
        public string LastMicError { get; private set; } = "";

        private bool _radioFilter = false;
        private float _radioCrackle = 0.35f;
        private float _radioWarmth = 0.55f;
        private float _radioBandpass = 0.65f;

        private int _localDeviceId = -1;
        private int _micOutputDeviceId = -1;
        private int _micInputDeviceId = 0;
        private int _preferredMicSampleRate = 48000;

        private float _localVolume = 0.75f;
        private float _micVoiceVolume = 1.00f;
        private float _micMediaVolume = 0.85f;
        private float _sfxVolume = 0.85f;

        private bool _playMusicToMic = false;
        private bool _playSfxToMic = true;
        private bool _hearSfxLocal = true;
        private bool _overlapSfx = false;

        private sealed class ActiveSfxEntry
        {
            public required WaveOutEvent Out { get; init; }
            public required AudioFileReader Reader { get; init; }
            public required SoftGainSampleProvider Gain { get; init; }
            public required bool IsMicTarget { get; init; }
        }
        private readonly List<ActiveSfxEntry> _activeSfx = new();

        private WaveInEvent? _micIn;
        private int _activeMicChannels = 1;
        private int _activeMicSampleRate = 48000;
        private volatile bool _micStopping = false;

        private WaveOutEvent? _micVoiceOut;
        private BufferedWaveProvider? _micVoiceBuffer;
        private WaveOutEvent? _micMonitorOut;
        private BufferedWaveProvider? _micMonitorBuffer;

        private readonly VoiceRadioDsp _voiceRadioDsp = new(48000);
        private string _voicePreset = "none";
        private bool _voiceEnabled = false;
        private float _effectMix = 0.70f;
        private bool _noiseReduction = true;
        private float _micGain = 1.0f;
        private volatile bool _hearMyself = false;

        private readonly float[] _echoBuf = new float[16000];
        private int _echoPos = 0;
        private double _phase = 0;
        private float _lastSample = 0f;
        private float _cheapLp = 0f;
        private float _gateEnvelope = 0f;
        private float _micPeakLevel = 0f;
        private readonly Random _voiceRng = new();

        public event Action? TrackEnded;
        public bool IsPlaying => _localOut?.PlaybackState == PlaybackState.Playing;
        public bool IsPaused => _localOut?.PlaybackState == PlaybackState.Paused;
        public bool IsMicActive => _micIn != null && !_micStopping;
        public bool HearMyself => _hearMyself;
        public string ActiveMicFormatInfo => IsMicActive ? $"{_activeMicSampleRate} Hz / {(_activeMicChannels == 2 ? "STEREO->MONO" : "MONO")}" : "OFF";
        public double CurrentSeconds { get { lock (_musicLock) { return _localFile?.CurrentTime.TotalSeconds ?? 0; } } }
        public double TotalSeconds { get { lock (_musicLock) { return _localFile?.TotalTime.TotalSeconds ?? 0; } } }
        public float GetMicLevel() => _micPeakLevel;

        public (float[] Bands, float Left, float Right, float Peak) GetMeterSnapshot()
        {
            lock (_musicLock) { if (_localMeter != null && IsPlaying) return _localMeter.GetMeterSnapshot(); }
            return (new float[64], 0f, 0f, 0f);
        }

        private static ISampleProvider EnsureSampleRate(ISampleProvider src, int targetRate)
            => src.WaveFormat.SampleRate == targetRate ? src : new WdlResamplingSampleProvider(src, targetRate);

        public void SetNormalizationEnabled(bool enabled)
        {
            lock (_musicLock) { _autoNormalize = enabled; ApplyNormGainLocked(); }
        }

        public void SetCurrentTrackNormGain(float gain)
        {
            lock (_musicLock) { _currentTrackNormGain = Math.Clamp(gain, 0.15f, 3.0f); ApplyNormGainLocked(); }
        }

        private void ApplyNormGainLocked()
        {
            float g = _autoNormalize ? _currentTrackNormGain : 1.0f;
            if (_localNormGain != null) _localNormGain.Gain = g;
            if (_micMusicNormGain != null) _micMusicNormGain.Gain = g;
        }

        public void ConfigureRouting(int localDev, int micOutDev, int micInDev, int sampleRate = 48000)
        {
            bool micChanged = localDev != _localDeviceId || micOutDev != _micOutputDeviceId || micInDev != _micInputDeviceId || sampleRate != _preferredMicSampleRate;
            _localDeviceId = localDev; _micOutputDeviceId = micOutDev; _micInputDeviceId = micInDev;
            _preferredMicSampleRate = (sampleRate == 44100 || sampleRate == 48000) ? sampleRate : 48000;
            if (micChanged && IsMicActive) { StopMic(); StartMic(); }
        }

        public void SetRoutingOptions(bool playMusicToMic, bool playSfxToMic, bool hearSfxLocal, bool overlapSfx)
        {
            bool changed = _playMusicToMic != playMusicToMic;
            _playMusicToMic = playMusicToMic; _playSfxToMic = playSfxToMic; _hearSfxLocal = hearSfxLocal; _overlapSfx = overlapSfx;
            if (changed) SyncMicMusicStreamOnTheFly();
        }

        public void SetLocalVolume(float vol)
        {
            _localVolume = Math.Clamp(vol, 0f, 1.0f);
            lock (_musicLock) { if (_localVolGain != null) _localVolGain.Gain = _localVolume; }
        }

        public void SetMicVoiceVolume(float vol) => _micVoiceVolume = Math.Clamp(vol, 0f, 3.0f);
        public void SetMicMediaVolume(float vol)
        {
            _micMediaVolume = Math.Clamp(vol, 0f, 3.0f);
            lock (_musicLock) { if (_micMusicGain != null) _micMusicGain.Gain = _micMediaVolume; }
            UpdateActiveSfxVolumes();
        }
        public void SetSfxVolume(float vol) { _sfxVolume = Math.Clamp(vol, 0f, 2.0f); UpdateActiveSfxVolumes(); }

        public void SetVoiceConfig(string preset, bool enabled, float mix, bool noiseRed, float gainDb)
        {
            _voicePreset = string.IsNullOrWhiteSpace(preset) ? "none" : preset.ToLowerInvariant();
            _voiceEnabled = enabled; _effectMix = Math.Clamp(mix, 0f, 1f); _noiseReduction = noiseRed;
            _micGain = (float)Math.Pow(10.0, Math.Clamp(gainDb, -24f, 24f) / 20.0);
        }

        public void SetRadioFilter(bool enabled, float? crackle = null, float? warmth = null, float? bandpass = null)
        {
            _radioFilter = enabled;
            if (crackle.HasValue) _radioCrackle = Math.Clamp(crackle.Value, 0f, 1f);
            if (warmth.HasValue) _radioWarmth = Math.Clamp(warmth.Value, 0f, 1f);
            if (bandpass.HasValue) _radioBandpass = Math.Clamp(bandpass.Value, 0f, 1f);
            lock (_musicLock)
            {
                _localRadio?.Configure(_radioFilter, _radioCrackle, _radioWarmth, _radioBandpass);
                _micMusicRadio?.Configure(_radioFilter, _radioCrackle, _radioWarmth, _radioBandpass);
            }
        }

        public void SetHearMyself(bool enabled)
        {
            lock (_micLock)
            {
                _hearMyself = enabled;
                if (_micIn == null || _micStopping) return;
                if (enabled) EnsureMonitorOutputStarted(); else StopAndClearMonitorOutput();
            }
        }

        private void EnsureMonitorOutputStarted()
        {
            var fmt = new WaveFormat(_activeMicSampleRate, 16, 1);
            if (_micMonitorBuffer == null) _micMonitorBuffer = new BufferedWaveProvider(fmt) { DiscardOnBufferOverflow = true, BufferDuration = TimeSpan.FromMilliseconds(140) };
            else _micMonitorBuffer.ClearBuffer();
            if (_micMonitorOut == null)
            {
                try { _micMonitorOut = new WaveOutEvent { DeviceNumber = _localDeviceId, DesiredLatency = 50 }; _micMonitorOut.Init(_micMonitorBuffer); _micMonitorOut.Play(); }
                catch { StopAndClearMonitorOutput(); }
            }
            else if (_micMonitorOut.PlaybackState != PlaybackState.Playing) { try { _micMonitorOut.Play(); } catch { } }
        }

        private void StopAndClearMonitorOutput()
        {
            if (_micMonitorOut != null) { try { _micMonitorOut.Stop(); } catch { } try { _micMonitorOut.Dispose(); } catch { } _micMonitorOut = null; }
            _micMonitorBuffer?.ClearBuffer(); _micMonitorBuffer = null;
        }

        public void Play(string filePath, float normGain = 1.0f)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) throw new FileNotFoundException("Аудиофайл не найден", filePath);
            lock (_musicLock)
            {
                StopInternal();
                _manualStop = false;
                _currentTrackPath = filePath;
                _currentTrackNormGain = Math.Clamp(normGain, 0.15f, 3.0f);

                _localFile = new AudioFileReader(filePath) { Volume = 1.0f };
                var resampled = EnsureSampleRate(_localFile, TargetSampleRate);
                _localNormGain = new SoftGainSampleProvider(resampled, _autoNormalize ? _currentTrackNormGain : 1.0f);
                _localRadio = new MusicRadioFilterProvider(_localNormGain);
                _localRadio.Configure(_radioFilter, _radioCrackle, _radioWarmth, _radioBandpass);
                _localVolGain = new SoftGainSampleProvider(_localRadio, _localVolume);
                _localMeter = new AudioMeterProvider(_localVolGain);

                _localOut = new WaveOutEvent { DeviceNumber = _localDeviceId, DesiredLatency = 80 };
                _localOut.PlaybackStopped += OnPlaybackStopped;
                _localOut.Init(_localMeter);
                _localOut.Play();

                if (_playMusicToMic && CanOutputToMicCable()) StartMicMusicStreamLocked(filePath, TimeSpan.Zero, paused: false);
            }
        }

        private bool CanOutputToMicCable() => _micOutputDeviceId >= 0 && _micOutputDeviceId != _localDeviceId;

        private void SyncMicMusicStreamOnTheFly()
        {
            lock (_musicLock)
            {
                if (_localFile == null || _localOut == null || string.IsNullOrWhiteSpace(_currentTrackPath)) return;
                if (_playMusicToMic && CanOutputToMicCable())
                {
                    if (_micMusicOut == null) StartMicMusicStreamLocked(_currentTrackPath, _localFile.CurrentTime, _localOut.PlaybackState == PlaybackState.Paused);
                }
                else StopMicMusicStreamLocked();
            }
        }

        private void StartMicMusicStreamLocked(string filePath, TimeSpan startPosition, bool paused)
        {
            try
            {
                StopMicMusicStreamLocked();
                _micMusicFile = new AudioFileReader(filePath) { Volume = 1.0f };
                if (startPosition > TimeSpan.Zero && startPosition < _micMusicFile.TotalTime) _micMusicFile.CurrentTime = startPosition;
                var resampled = EnsureSampleRate(_micMusicFile, TargetSampleRate);
                _micMusicNormGain = new SoftGainSampleProvider(resampled, _autoNormalize ? _currentTrackNormGain : 1.0f);
                _micMusicRadio = new MusicRadioFilterProvider(_micMusicNormGain);
                _micMusicRadio.Configure(_radioFilter, _radioCrackle, _radioWarmth, _radioBandpass);
                _micMusicGain = new SoftGainSampleProvider(_micMusicRadio, _micMediaVolume);
                _micMusicOut = new WaveOutEvent { DeviceNumber = _micOutputDeviceId, DesiredLatency = 80 };
                _micMusicOut.Init(_micMusicGain);
                if (!paused) _micMusicOut.Play();
            }
            catch { StopMicMusicStreamLocked(); }
        }

        private void StopMicMusicStreamLocked()
        {
            if (_micMusicOut != null) { try { _micMusicOut.Stop(); } catch { } try { _micMusicOut.Dispose(); } catch { } _micMusicOut = null; }
            _micMusicFile?.Dispose(); _micMusicFile = null; _micMusicNormGain = null; _micMusicRadio = null; _micMusicGain = null;
        }

        private void OnPlaybackStopped(object? sender, StoppedEventArgs e) { if (!_manualStop) TrackEnded?.Invoke(); }

        public void TogglePause()
        {
            lock (_musicLock)
            {
                if (_localOut == null) return;
                if (_localOut.PlaybackState == PlaybackState.Playing) { _localOut.Pause(); _micMusicOut?.Pause(); }
                else if (_localOut.PlaybackState == PlaybackState.Paused) { _localOut.Play(); _micMusicOut?.Play(); }
            }
        }

        public void Stop() { lock (_musicLock) { StopInternal(); } }

        private void StopInternal()
        {
            _manualStop = true; _currentTrackPath = null;
            if (_localOut != null) { _localOut.PlaybackStopped -= OnPlaybackStopped; try { _localOut.Stop(); } catch { } try { _localOut.Dispose(); } catch { } _localOut = null; }
            _localFile?.Dispose(); _localFile = null; _localNormGain = null; _localRadio = null; _localVolGain = null; _localMeter = null;
            StopMicMusicStreamLocked();
        }

        public void Seek(double seconds)
        {
            lock (_musicLock)
            {
                if (_localFile == null) return;
                var ts = TimeSpan.FromSeconds(Math.Clamp(seconds, 0, Math.Max(0, _localFile.TotalTime.TotalSeconds)));
                _localFile.CurrentTime = ts;
                if (_micMusicFile != null) { try { _micMusicFile.CurrentTime = ts; } catch { } }
            }
        }

        public void StopAllSfx()
        {
            List<ActiveSfxEntry> copy;
            lock (_sfxLock) { copy = new List<ActiveSfxEntry>(_activeSfx); _activeSfx.Clear(); }
            foreach (var entry in copy) { try { entry.Out.Stop(); } catch { } try { entry.Out.Dispose(); } catch { } try { entry.Reader.Dispose(); } catch { } }
        }

        public void PlaySoundEffect(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return;
            if (!_overlapSfx) StopAllSfx();
            if (_hearSfxLocal) SpawnSfx(filePath, _localDeviceId, _sfxVolume, isMicTarget: false);
            if (_playSfxToMic && CanOutputToMicCable()) SpawnSfx(filePath, _micOutputDeviceId, Math.Clamp(_sfxVolume * _micMediaVolume, 0f, 3.0f), isMicTarget: true);
        }

        private void UpdateActiveSfxVolumes()
        {
            lock (_sfxLock) { foreach (var entry in _activeSfx) entry.Gain.Gain = entry.IsMicTarget ? Math.Clamp(_sfxVolume * _micMediaVolume, 0f, 3.0f) : _sfxVolume; }
        }

        private void SpawnSfx(string filePath, int deviceId, float gain, bool isMicTarget)
        {
            try
            {
                var reader = new AudioFileReader(filePath) { Volume = 1.0f };
                var resampled = EnsureSampleRate(reader, TargetSampleRate);
                var gainProvider = new SoftGainSampleProvider(resampled, gain);
                var waveOut = new WaveOutEvent { DeviceNumber = deviceId, DesiredLatency = 65 };
                var entry = new ActiveSfxEntry { Out = waveOut, Reader = reader, Gain = gainProvider, IsMicTarget = isMicTarget };
                lock (_sfxLock) { _activeSfx.Add(entry); }
                waveOut.PlaybackStopped += (_, _) =>
                {
                    lock (_sfxLock) { _activeSfx.Remove(entry); }
                    try { waveOut.Dispose(); } catch { } try { reader.Dispose(); } catch { }
                };
                waveOut.Init(gainProvider); waveOut.Play();
            }
            catch { }
        }

        public bool DetectMicFeedbackLoop(out string reason)
        {
            reason = "";
            if (_micInputDeviceId < 0 || _micInputDeviceId >= WaveInEvent.DeviceCount) return false;
            if (_micOutputDeviceId < 0 || _micOutputDeviceId >= WaveOut.DeviceCount) return false;
            string inName = WaveInEvent.GetCapabilities(_micInputDeviceId).ProductName ?? "";
            string outName = WaveOut.GetCapabilities(_micOutputDeviceId).ProductName ?? "";
            if (inName.Contains("CABLE", StringComparison.OrdinalIgnoreCase) && outName.Contains("CABLE", StringComparison.OrdinalIgnoreCase) &&
                inName.Contains("Output", StringComparison.OrdinalIgnoreCase) && outName.Contains("Input", StringComparison.OrdinalIgnoreCase))
            {
                reason = $"ПЕТЛЯ ЗВУКА: вход '{inName}' замкнут на '{outName}'! Выбери реальный микрофон в F9.";
                return true;
            }
            return false;
        }

        public List<object> GetDeviceSampleRateDiagnostics()
        {
            var list = new List<object>();
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                    using (dev) { try { list.Add(new { flow = "OUT", name = dev.FriendlyName, sampleRate = dev.AudioClient.MixFormat.SampleRate, channels = dev.AudioClient.MixFormat.Channels }); } catch { } }
                foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                    using (dev) { try { list.Add(new { flow = "IN", name = dev.FriendlyName, sampleRate = dev.AudioClient.MixFormat.SampleRate, channels = dev.AudioClient.MixFormat.Channels }); } catch { } }
            }
            catch { }
            return list;
        }

        public bool ToggleMicPassThrough() { if (IsMicActive) { StopMic(); return false; } return StartMic(); }

        public bool StartMic()
        {
            lock (_micLock)
            {
                LastMicError = "";
                if (DetectMicFeedbackLoop(out string loopReason)) { LastMicError = loopReason; return false; }
                if (_micIn != null) return true;
                if (WaveInEvent.DeviceCount == 0 || _micInputDeviceId < 0) return false;
                int devId = Math.Clamp(_micInputDeviceId, 0, WaveInEvent.DeviceCount - 1);
                int primarySr = _preferredMicSampleRate == 44100 ? 44100 : 48000;
                int fallbackSr = primarySr == 48000 ? 44100 : 48000;
                var candidates = new (int Rate, int Channels)[] { (primarySr, 1), (primarySr, 2), (fallbackSr, 1), (fallbackSr, 2) };
                foreach (var (sr, ch) in candidates)
                {
                    try
                    {
                        _micStopping = false; _activeMicSampleRate = sr; _activeMicChannels = ch;
                        Array.Clear(_echoBuf, 0, _echoBuf.Length); _echoPos = 0; _phase = 0; _lastSample = 0f; _cheapLp = 0f; _gateEnvelope = 0f;
                        _voiceRadioDsp.Configure(sr, 0.28f, 0.62f, 0.72f); _voiceRadioDsp.Reset();
                        var captureFmt = new WaveFormat(sr, 16, ch);
                        var outputFmt = new WaveFormat(sr, 16, 1);
                        _micIn = new WaveInEvent { DeviceNumber = devId, WaveFormat = captureFmt, BufferMilliseconds = 20 };
                        if (CanOutputToMicCable())
                        {
                            _micVoiceBuffer = new BufferedWaveProvider(outputFmt) { DiscardOnBufferOverflow = true, BufferDuration = TimeSpan.FromMilliseconds(140) };
                            _micVoiceOut = new WaveOutEvent { DeviceNumber = _micOutputDeviceId, DesiredLatency = 50 };
                            _micVoiceOut.Init(_micVoiceBuffer); _micVoiceOut.Play();
                        }
                        if (_hearMyself) EnsureMonitorOutputStarted();
                        _micIn.DataAvailable += OnMicDataAvailable; _micIn.StartRecording();
                        return true;
                    }
                    catch { StopMicLocked(); }
                }
                return false;
            }
        }

        private void OnMicDataAvailable(object? sender, WaveInEventArgs a)
        {
            if (_micStopping || a.BytesRecorded <= 0) return;
            int bytesPerFrame = _activeMicChannels * 2;
            int sampleCount = a.BytesRecorded / bytesPerFrame;
            if (sampleCount <= 0) return;
            byte[] monoOut = new byte[sampleCount * 2];
            float peak = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                int srcIdx = i * bytesPerFrame;
                float raw = _activeMicChannels == 1 ? BitConverter.ToInt16(a.Buffer, srcIdx) / 32768f : ((BitConverter.ToInt16(a.Buffer, srcIdx) + BitConverter.ToInt16(a.Buffer, srcIdx + 2)) * 0.5f / 32768f);
                float dry = raw * _micGain;
                if (_noiseReduction) { float absDry = Math.Abs(dry); if (absDry > 0.016f) _gateEnvelope = Math.Min(1f, _gateEnvelope + 0.08f); else _gateEnvelope *= 0.996f; dry *= _gateEnvelope; }
                float voice = dry;
                if (_voiceEnabled && _voicePreset != "none") { float wet = ApplyVoicePreset(dry); voice = dry * (1f - _effectMix) + wet * _effectMix; }
                float finalSample = Math.Clamp(SoftGainSampleProvider.SoftClip(voice * _micVoiceVolume), -1f, 1f);
                float absFinal = Math.Abs(finalSample); if (absFinal > peak) peak = absFinal;
                short outS = (short)(finalSample * 32767f);
                monoOut[i * 2] = (byte)(outS & 0xFF); monoOut[i * 2 + 1] = (byte)((outS >> 8) & 0xFF);
            }
            _micPeakLevel = _micPeakLevel * 0.6f + peak * 0.4f;
            if (!_micStopping) { _micVoiceBuffer?.AddSamples(monoOut, 0, monoOut.Length); if (_hearMyself) _micMonitorBuffer?.AddSamples(monoOut, 0, monoOut.Length); }
        }

        private float ApplyVoicePreset(float dry)
        {
            switch (_voicePreset)
            {
                case "radio": return _voiceRadioDsp.ProcessSample(dry);
                case "telephone": float hp = dry - _lastSample * 0.92f; _lastSample = dry; return (float)Math.Tanh(hp * 3.8f) * 0.82f;
                case "robot": _phase++; return dry * (float)Math.Sin(_phase * 0.14);
                case "cyborg": _phase++; return (float)Math.Tanh(dry * 2.5f) * (float)Math.Sin(_phase * 0.09);
                case "chipmunk": case "helium": _phase++; return dry * (float)Math.Cos(_phase * 0.28);
                case "monster": _phase++; return (float)Math.Tanh(dry * 3.0f) * (0.6f + 0.4f * (float)Math.Sin(_phase * 0.03));
                case "echo": float del = _echoBuf[_echoPos]; _echoBuf[_echoPos] = dry + del * 0.42f; _echoPos = (_echoPos + 1) % _echoBuf.Length; return dry * 0.72f + del * 0.55f;
                case "cheapmic": _phase++; float hp2 = dry - _lastSample * 0.9f; _lastSample = dry; _cheapLp = _cheapLp + 0.28f * (hp2 - _cheapLp); float hum = 0.035f * (float)Math.Sin(_phase * 0.0065); float hiss = ((float)_voiceRng.NextDouble() - 0.5f) * 0.09f; return (float)Math.Round(Math.Clamp((_cheapLp * 5.2f) + hum + hiss, -0.75f, 0.75f) * 18f) / 18f;
                default: return dry;
            }
        }

        public void StopMic() { lock (_micLock) { StopMicLocked(); } }
        private void StopMicLocked()
        {
            _micStopping = true; _micPeakLevel = 0f;
            if (_micIn != null) { _micIn.DataAvailable -= OnMicDataAvailable; try { _micIn.StopRecording(); } catch { } try { _micIn.Dispose(); } catch { } _micIn = null; }
            if (_micVoiceOut != null) { try { _micVoiceOut.Stop(); } catch { } try { _micVoiceOut.Dispose(); } catch { } _micVoiceOut = null; }
            _micVoiceBuffer?.ClearBuffer(); _micVoiceBuffer = null;
            StopAndClearMonitorOutput();
            Array.Clear(_echoBuf, 0, _echoBuf.Length); _echoPos = 0; _lastSample = 0f; _cheapLp = 0f; _gateEnvelope = 0f; _voiceRadioDsp.Reset();
        }

        public List<object> GetOutputDevices()
        {
            var list = new List<object> { new { id = -1, name = "System Default Output" } };
            for (int i = 0; i < WaveOut.DeviceCount; i++) list.Add(new { id = i, name = WaveOut.GetCapabilities(i).ProductName });
            return list;
        }

        public List<object> GetInputDevices()
        {
            var list = new List<object>();
            for (int i = 0; i < WaveInEvent.DeviceCount; i++) list.Add(new { id = i, name = WaveInEvent.GetCapabilities(i).ProductName });
            if (list.Count == 0) list.Add(new { id = -1, name = "No Microphone Found" });
            return list;
        }

        public void Dispose() { Stop(); StopAllSfx(); StopMic(); }
    }
}
