using System;
using System.Collections.Generic;
using System.IO;
using NAudio.Wave;

namespace RetroPlayer
{
    public sealed class RadioFilterSampleProvider : ISampleProvider
    {
        private readonly ISampleProvider _source;
        private readonly Random _rng = new();
        private float _lpState = 0f;
        private float _hpState = 0f;
        private float _prevIn = 0f;
        public bool Enabled { get; set; }

        public WaveFormat WaveFormat => _source.WaveFormat;

        public RadioFilterSampleProvider(ISampleProvider source)
        {
            _source = source;
        }

        public int Read(float[] buffer, int offset, int count)
        {
            int read = _source.Read(buffer, offset, count);
            if (!Enabled) return read;

            for (int i = 0; i < read; i++)
            {
                float x = buffer[offset + i];
                // Band-pass approximation (cut sub-bass and harsh highs)
                _hpState = 0.92f * (_hpState + x - _prevIn);
                _prevIn = x;
                _lpState = _lpState + 0.25f * (_hpState - _lpState);

                // Subtle warm saturation + vinyl/radio crackle
                float y = (float)Math.Tanh(_lpState * 2.2f) * 0.85f;
                if (_rng.NextDouble() < 0.0007)
                    y += ((float)_rng.NextDouble() - 0.5f) * 0.16f;
                buffer[offset + i] = y;
            }
            return read;
        }
    }

    public sealed class AudioEngine : IDisposable
    {
        private WaveOutEvent? _localOut;
        private AudioFileReader? _localFile;
        private RadioFilterSampleProvider? _localRadio;

        private WaveOutEvent? _micMusicOut;
        private AudioFileReader? _micMusicFile;

        private readonly object _lock = new();
        private float _localVolume = 0.75f;
        private float _micVolume = 0.80f;
        private int _localDeviceId = -1;
        private int _micOutputDeviceId = -1;
        private int _micInputDeviceId = 0;

        private bool _manualStop = false;
        private bool _radioFilter = false;
        private bool _playToMic = false;
        private bool _hearSelf = true;
        private bool _overlapSfx = false;
        private readonly List<(WaveOutEvent Out, AudioFileReader Reader)> _activeSfx = new();

        // Voice Mod / Mic Pass-Through
        private WaveInEvent? _micIn;
        private WaveOutEvent? _micVoiceOut;
        private BufferedWaveProvider? _micVoiceBuffer;
        private WaveOutEvent? _micMonitorOut;
        private BufferedWaveProvider? _micMonitorBuffer;

        private string _voicePreset = "none";
        private bool _voiceEnabled = false;
        private float _effectMix = 0.7f;
        private bool _noiseReduction = true;
        private float _micGain = 1.0f;
        private bool _hearMyself = false;

        private readonly float[] _echoBuf = new float[16000];
        private int _echoPos = 0;
        private double _phase = 0;
        private float _lastSample = 0;

        public event Action? TrackEnded;

        public bool IsPlaying => _localOut?.PlaybackState == PlaybackState.Playing;
        public bool IsPaused => _localOut?.PlaybackState == PlaybackState.Paused;
        public bool IsMicActive => _micIn != null;

        public double CurrentSeconds
        {
            get { lock (_lock) { return _localFile?.CurrentTime.TotalSeconds ?? 0; } }
        }

        public double TotalSeconds
        {
            get { lock (_lock) { return _localFile?.TotalTime.TotalSeconds ?? 0; } }
        }

        public void ConfigureRouting(int localDev, int micOutDev, int micInDev)
        {
            _localDeviceId = localDev;
            _micOutputDeviceId = micOutDev;
            _micInputDeviceId = micInDev;
        }

        public void SetOptions(bool playToMic, bool hearSelf, bool overlap)
        {
            _playToMic = playToMic;
            _hearSelf = hearSelf;
            _overlapSfx = overlap;
        }

        public void SetVoiceConfig(string preset, bool enabled, float mix, bool noiseRed, float gainDb, bool hearMyself)
        {
            _voicePreset = preset;
            _voiceEnabled = enabled;
            _effectMix = Math.Clamp(mix, 0f, 1f);
            _noiseReduction = noiseRed;
            _micGain = (float)Math.Pow(10.0, gainDb / 20.0);
            _hearMyself = hearMyself;
        }

        public void SetRadioFilter(bool enabled)
        {
            _radioFilter = enabled;
            lock (_lock)
            {
                if (_localRadio != null) _localRadio.Enabled = enabled;
            }
        }

        public void Play(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("Аудиофайл не найден", filePath);

            lock (_lock)
            {
                StopInternal();
                _manualStop = false;

                _localFile = new AudioFileReader(filePath) { Volume = _localVolume };
                _localRadio = new RadioFilterSampleProvider(_localFile) { Enabled = _radioFilter };
                _localOut = new WaveOutEvent { DeviceNumber = _localDeviceId };
                _localOut.PlaybackStopped += OnPlaybackStopped;
                _localOut.Init(_localRadio);
                _localOut.Play();

                // Optional routing to VB-Cable
                if (_playToMic && _micOutputDeviceId >= 0 && _micOutputDeviceId != _localDeviceId)
                {
                    try
                    {
                        _micMusicFile = new AudioFileReader(filePath) { Volume = _micVolume };
                        _micMusicOut = new WaveOutEvent { DeviceNumber = _micOutputDeviceId };
                        _micMusicOut.Init(_micMusicFile);
                        _micMusicOut.Play();
                    }
                    catch { }
                }
            }
        }

        private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
        {
            if (!_manualStop) TrackEnded?.Invoke();
        }

        public void TogglePause()
        {
            lock (_lock)
            {
                if (_localOut == null) return;
                if (_localOut.PlaybackState == PlaybackState.Playing)
                {
                    _localOut.Pause();
                    _micMusicOut?.Pause();
                }
                else if (_localOut.PlaybackState == PlaybackState.Paused)
                {
                    _localOut.Play();
                    _micMusicOut?.Play();
                }
            }
        }

        public void Stop()
        {
            lock (_lock) { StopInternal(); }
        }

        private void StopInternal()
        {
            _manualStop = true;
            if (_localOut != null)
            {
                _localOut.PlaybackStopped -= OnPlaybackStopped;
                try { _localOut.Stop(); } catch { }
                _localOut.Dispose();
                _localOut = null;
            }
            _localFile?.Dispose();
            _localFile = null;
            _localRadio = null;

            if (_micMusicOut != null)
            {
                try { _micMusicOut.Stop(); } catch { }
                _micMusicOut.Dispose();
                _micMusicOut = null;
            }
            _micMusicFile?.Dispose();
            _micMusicFile = null;
        }

        public void Seek(double seconds)
        {
            lock (_lock)
            {
                if (_localFile == null) return;
                var clamped = Math.Max(0, Math.Min(seconds, _localFile.TotalTime.TotalSeconds));
                _localFile.CurrentTime = TimeSpan.FromSeconds(clamped);
                if (_micMusicFile != null)
                    _micMusicFile.CurrentTime = TimeSpan.FromSeconds(clamped);
            }
        }

        public void SetLocalVolume(float vol)
        {
            _localVolume = Math.Clamp(vol, 0f, 1f);
            lock (_lock)
            {
                if (_localFile != null) _localFile.Volume = _localVolume;
            }
        }

        public void SetMicVolume(float vol)
        {
            _micVolume = Math.Clamp(vol, 0f, 1f);
            lock (_lock)
            {
                if (_micMusicFile != null) _micMusicFile.Volume = _micVolume;
            }
        }

        public void StopAllSfx()
        {
            lock (_lock)
            {
                foreach (var item in _activeSfx)
                {
                    try { item.Out.Stop(); item.Out.Dispose(); item.Reader.Dispose(); } catch { }
                }
                _activeSfx.Clear();
            }
        }

        public void PlaySoundEffect(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return;
            if (!_overlapSfx) StopAllSfx();

            if (_hearSelf) SpawnSfx(filePath, _localDeviceId, _localVolume);
            if (_playToMic && _micOutputDeviceId >= 0 && _micOutputDeviceId != _localDeviceId)
                SpawnSfx(filePath, _micOutputDeviceId, _micVolume);
        }

        private void SpawnSfx(string filePath, int deviceId, float volume)
        {
            try
            {
                var reader = new AudioFileReader(filePath) { Volume = Math.Clamp(volume, 0f, 1f) };
                var waveOut = new WaveOutEvent { DeviceNumber = deviceId };
                var pair = (waveOut, reader);
                lock (_lock) { _activeSfx.Add(pair); }

                waveOut.PlaybackStopped += (_, _) =>
                {
                    lock (_lock) { _activeSfx.Remove(pair); }
                    try { waveOut.Dispose(); reader.Dispose(); } catch { }
                };
                waveOut.Init(reader);
                waveOut.Play();
            }
            catch { }
        }

        public List<object> GetOutputDevices()
        {
            var list = new List<object> { new { id = -1, name = "System Default Output" } };
            for (int i = 0; i < WaveOut.DeviceCount; i++)
            {
                var caps = WaveOut.GetCapabilities(i);
                list.Add(new { id = i, name = caps.ProductName });
            }
            return list;
        }

        public List<object> GetInputDevices()
        {
            var list = new List<object>();
            for (int i = 0; i < WaveInEvent.DeviceCount; i++)
            {
                var caps = WaveInEvent.GetCapabilities(i);
                list.Add(new { id = i, name = caps.ProductName });
            }
            if (list.Count == 0) list.Add(new { id = -1, name = "No Microphone Found" });
            return list;
        }

        public bool ToggleMicPassThrough()
        {
            if (_micIn != null)
            {
                StopMic();
                return false;
            }
            if (WaveInEvent.DeviceCount == 0 || _micInputDeviceId < 0) return false;

            try
            {
                _micIn = new WaveInEvent
                {
                    DeviceNumber = Math.Clamp(_micInputDeviceId, 0, WaveInEvent.DeviceCount - 1),
                    WaveFormat = new WaveFormat(44100, 16, 1),
                    BufferMilliseconds = 25
                };
                _micVoiceBuffer = new BufferedWaveProvider(_micIn.WaveFormat) { DiscardOnBufferOverflow = true };
                _micMonitorBuffer = new BufferedWaveProvider(_micIn.WaveFormat) { DiscardOnBufferOverflow = true };

                _micIn.DataAvailable += (_, a) =>
                {
                    byte[] processed = ProcessVoiceDsp(a.Buffer, a.BytesRecorded);
                    _micVoiceBuffer?.AddSamples(processed, 0, a.BytesRecorded);
                    if (_hearMyself)
                        _micMonitorBuffer?.AddSamples(processed, 0, a.BytesRecorded);
                };

                int targetOut = _micOutputDeviceId >= 0 ? _micOutputDeviceId : _localDeviceId;
                _micVoiceOut = new WaveOutEvent { DeviceNumber = targetOut };
                _micVoiceOut.Init(_micVoiceBuffer);
                _micVoiceOut.Play();

                if (_hearMyself && targetOut != _localDeviceId)
                {
                    _micMonitorOut = new WaveOutEvent { DeviceNumber = _localDeviceId };
                    _micMonitorOut.Init(_micMonitorBuffer);
                    _micMonitorOut.Play();
                }

                _micIn.StartRecording();
                return true;
            }
            catch
            {
                StopMic();
                return false;
            }
        }

        private byte[] ProcessVoiceDsp(byte[] buf, int count)
        {
            byte[] outBuf = new byte[count];
            for (int i = 0; i < count; i += 2)
            {
                short s = BitConverter.ToInt16(buf, i);
                float dry = (s / 32768f) * _micGain;
                if (_noiseReduction && Math.Abs(dry) < 0.015f) dry = 0f;

                float wet = dry;
                if (_voiceEnabled && _voicePreset != "none")
                {
                    switch (_voicePreset)
                    {
                        case "radio":
                        case "telephone":
                            float hp = dry - _lastSample;
                            _lastSample = dry;
                            wet = (float)Math.Tanh(hp * 3.5f) * 0.8f;
                            break;
                        case "robot":
                            wet = dry * (float)Math.Sin(_phase * 0.14);
                            _phase++;
                            break;
                        case "cyborg":
                            wet = (float)Math.Tanh(dry * 2.5f) * (float)Math.Sin(_phase * 0.09);
                            _phase++;
                            break;
                        case "chipmunk":
                        case "helium":
                            wet = dry * (float)Math.Cos(_phase * 0.28);
                            _phase++;
                            break;
                        case "monster":
                            wet = (float)Math.Tanh(dry * 3.0f) * (0.6f + 0.4f * (float)Math.Sin(_phase * 0.03));
                            _phase++;
                            break;
                        case "echo":
                            float del = _echoBuf[_echoPos];
                            _echoBuf[_echoPos] = dry + del * 0.45f;
                            _echoPos = (_echoPos + 1) % _echoBuf.Length;
                            wet = dry * 0.7f + del * 0.6f;
                            break;
                        case "alien":
                            wet = dry * (float)Math.Sin(_phase * (0.08 + 0.04 * Math.Sin(_phase * 0.001)));
                            _phase++;
                            break;
                    }
                }

                float mixed = dry * (1f - _effectMix) + wet * _effectMix;
                mixed = Math.Clamp(mixed * _micVolume, -1f, 1f);
                short outS = (short)(mixed * 32767f);
                outBuf[i] = (byte)(outS & 0xFF);
                outBuf[i + 1] = (byte)((outS >> 8) & 0xFF);
            }
            return outBuf;
        }

        public void StopMic()
        {
            try { _micIn?.StopRecording(); } catch { }
            _micIn?.Dispose(); _micIn = null;
            try { _micVoiceOut?.Stop(); } catch { }
            _micVoiceOut?.Dispose(); _micVoiceOut = null;
            try { _micMonitorOut?.Stop(); } catch { }
            _micMonitorOut?.Dispose(); _micMonitorOut = null;
            _micVoiceBuffer = null;
            _micMonitorBuffer = null;
        }

        public void Dispose()
        {
            Stop();
            StopAllSfx();
            StopMic();
        }
    }
}
