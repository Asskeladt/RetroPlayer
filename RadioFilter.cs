using System;
using NAudio.Dsp;
using NAudio.Wave;

namespace RetroPlayer
{
    /// <summary>
    /// Одноканальный радио-процессор (HighPass -> BandPass -> LowPass на BiQuadFilter + Tanh-перегруз).
    /// Lock-free обновление параметров прямо в аудиопотоке без щелчков.
    /// </summary>
    public sealed class RadioChannelDsp
    {
        private int _sampleRate;
        private float _appliedBandpass = -1f;
        private volatile float _targetBandpass = 0.65f;
        private volatile float _targetWarmth = 0.55f;
        private volatile bool _resetRequested = false;

        private BiQuadFilter _highPass;
        private BiQuadFilter _bandPass;
        private BiQuadFilter _lowPass;

        public RadioChannelDsp(int sampleRate = 48000)
        {
            _sampleRate = Math.Max(8000, sampleRate);
            _highPass = BiQuadFilter.HighPassFilter(_sampleRate, 380f, 0.85f);
            _bandPass = BiQuadFilter.BandPassFilterConstantPeakGain(_sampleRate, 1550f, 1.35f);
            _lowPass = BiQuadFilter.LowPassFilter(_sampleRate, 3200f, 0.80f);
            RebuildFilters(_targetBandpass);
        }

        public void Configure(int sampleRate, float warmth, float bandpass)
        {
            int sr = Math.Max(8000, sampleRate);
            if (sr != _sampleRate)
            {
                _sampleRate = sr;
                _resetRequested = true;
            }
            _targetWarmth = Math.Clamp(warmth, 0f, 1f);
            _targetBandpass = Math.Clamp(bandpass, 0f, 1f);
        }

        public void RequestReset()
        {
            _resetRequested = true;
        }

        private void RebuildFilters(float bandpass)
        {
            // Диапазон под ретро-автомагнитолу / FM-AM эфир
            float hpFreq = 260f + 260f * bandpass;     // 260..520 Hz
            float bpFreq = 1300f + 500f * bandpass;    // 1300..1800 Hz
            float bpQ = 0.80f + 1.15f * bandpass;      // 0.80..1.95
            float lpFreq = 4100f - 1400f * bandpass;   // 4100..2700 Hz

            _highPass = BiQuadFilter.HighPassFilter(_sampleRate, hpFreq, 0.85f);
            _bandPass = BiQuadFilter.BandPassFilterConstantPeakGain(_sampleRate, bpFreq, bpQ);
            _lowPass = BiQuadFilter.LowPassFilter(_sampleRate, lpFreq, 0.80f);
            _appliedBandpass = bandpass;
        }

        public float ProcessFilterAndDrive(float input)
        {
            float bpTarget = _targetBandpass;
            if (_resetRequested || Math.Abs(bpTarget - _appliedBandpass) > 0.005f)
            {
                _resetRequested = false;
                RebuildFilters(bpTarget);
            }

            float hp = _highPass.Transform(input);
            float bp = _bandPass.Transform(hp);
            float filtered = _lowPass.Transform(bp * 1.42f);

            float drive = 1.5f + 4.2f * _targetWarmth;
            float norm = (float)Math.Tanh(drive);
            return (float)Math.Tanh(filtered * drive) / Math.Max(0.25f, norm);
        }
    }

    /// <summary>
    /// Генератор реалистичного радио-эфира: окрашенный шум несущей + короткий треск помех.
    /// </summary>
    public sealed class RadioStaticGenerator
    {
        private readonly Random _rng = new();
        private float _hissLp = 0f;
        private float _crackleEnv = 0f;
        private float _crackleSign = 1f;

        public void Reset()
        {
            _hissLp = 0f;
            _crackleEnv = 0f;
        }

        public float NextSample(float crackleAmount, float signalLevel)
        {
            if (crackleAmount <= 0.01f) return 0f;

            float white = ((float)_rng.NextDouble() * 2f) - 1f;
            _hissLp = _hissLp * 0.55f + white * 0.45f;

            float hissLevel = 0.012f + 0.038f * crackleAmount;
            float modulation = 1f + Math.Min(1.2f, signalLevel * 1.8f);
            float noise = _hissLp * hissLevel * modulation;

            double popChance = 0.00022 + 0.0020 * crackleAmount;
            if (_rng.NextDouble() < popChance)
            {
                _crackleEnv = (0.16f + 0.48f * crackleAmount) * (0.5f + 0.5f * (float)_rng.NextDouble());
                _crackleSign = _rng.NextDouble() > 0.5 ? 1f : -1f;
            }

            if (_crackleEnv > 0.001f)
            {
                noise += _crackleEnv * _crackleSign * (0.6f + 0.4f * white);
                _crackleEnv *= 0.72f;
            }

            return noise;
        }
    }

    /// <summary>
    /// Полный моно-процессор радио (для Voice Mod пресета "radio").
    /// </summary>
    public sealed class VoiceRadioDsp
    {
        private readonly RadioChannelDsp _channel;
        private readonly RadioStaticGenerator _static = new();
        private volatile float _crackle = 0.28f;

        public VoiceRadioDsp(int sampleRate = 48000)
        {
            _channel = new RadioChannelDsp(sampleRate);
            Configure(sampleRate, 0.28f, 0.62f, 0.72f);
        }

        public void Configure(int sampleRate, float crackle, float warmth, float bandpass)
        {
            _crackle = Math.Clamp(crackle, 0f, 1f);
            _channel.Configure(sampleRate, warmth, bandpass);
        }

        public void Reset()
        {
            _channel.RequestReset();
            _static.Reset();
        }

        public float ProcessSample(float input)
        {
            float driven = _channel.ProcessFilterAndDrive(input);
            float noise = _static.NextSample(_crackle, Math.Abs(driven));
            return Math.Clamp((driven + noise) * 0.92f, -0.98f, 0.98f);
        }
    }

    /// <summary>
    /// Стерео/моно радио-фильтр для музыки (эффект автомагнитолы на панели F1).
    /// Обрабатывает каждый канал отдельным BiQuad-каскадом с общим эфирным шумом.
    /// </summary>
    public sealed class MusicRadioFilterProvider : ISampleProvider
    {
        private readonly ISampleProvider _source;
        private readonly RadioChannelDsp[] _channels;
        private readonly RadioStaticGenerator _static = new();

        private volatile bool _enabled;
        private volatile float _crackle = 0.35f;

        public WaveFormat WaveFormat => _source.WaveFormat;

        public bool Enabled
        {
            get => _enabled;
            set => _enabled = value;
        }

        public MusicRadioFilterProvider(ISampleProvider source)
        {
            _source = source;
            int chCount = Math.Max(1, source.WaveFormat.Channels);
            _channels = new RadioChannelDsp[chCount];
            for (int c = 0; c < chCount; c++)
            {
                _channels[c] = new RadioChannelDsp(source.WaveFormat.SampleRate);
            }
        }

        public void Configure(bool enabled, float crackle, float warmth, float bandpass)
        {
            _enabled = enabled;
            _crackle = Math.Clamp(crackle, 0f, 1f);
            int sr = _source.WaveFormat.SampleRate;
            for (int c = 0; c < _channels.Length; c++)
            {
                _channels[c].Configure(sr, warmth, bandpass);
            }
        }

        public int Read(float[] buffer, int offset, int count)
        {
            int read = _source.Read(buffer, offset, count);
            if (!_enabled || read <= 0) return read;

            int chCount = _channels.Length;
            float crackle = _crackle;

            if (chCount == 1)
            {
                for (int i = 0; i < read; i++)
                {
                    float y = _channels[0].ProcessFilterAndDrive(buffer[offset + i]);
                    y += _static.NextSample(crackle, Math.Abs(y));
                    buffer[offset + i] = Math.Clamp(y * 0.90f, -0.98f, 0.98f);
                }
            }
            else
            {
                int frameAligned = read - (read % chCount);
                for (int i = 0; i < frameAligned; i += chCount)
                {
                    float framePeak = 0f;
                    for (int c = 0; c < chCount; c++)
                    {
                        float y = _channels[c].ProcessFilterAndDrive(buffer[offset + i + c]);
                        buffer[offset + i + c] = y;
                        float absY = Math.Abs(y);
                        if (absY > framePeak) framePeak = absY;
                    }

                    float monoMix = (buffer[offset + i] + buffer[offset + i + 1]) * 0.5f;
                    float noise = _static.NextSample(crackle, framePeak);

                    for (int c = 0; c < chCount; c++)
                    {
                        float narrowed = buffer[offset + i + c] * 0.65f + monoMix * 0.35f;
                        buffer[offset + i + c] = Math.Clamp((narrowed + noise) * 0.90f, -0.98f, 0.98f);
                    }
                }
            }

            return read;
        }
    }

    /// <summary>
    /// Усиление аудиопотока до 300% (3.0x) с мягким лимитером без цифровых хрипов.
    /// </summary>
    public sealed class SoftGainSampleProvider : ISampleProvider
    {
        private readonly ISampleProvider _source;
        private volatile float _gain = 1.0f;

        public WaveFormat WaveFormat => _source.WaveFormat;

        public float Gain
        {
            get => _gain;
            set => _gain = Math.Clamp(value, 0f, 3.0f);
        }

        public SoftGainSampleProvider(ISampleProvider source, float initialGain = 1.0f)
        {
            _source = source;
            Gain = initialGain;
        }

        public int Read(float[] buffer, int offset, int count)
        {
            int read = _source.Read(buffer, offset, count);
            float g = _gain;

            if (Math.Abs(g - 1f) < 0.001f) return read;

            for (int i = 0; i < read; i++)
            {
                buffer[offset + i] = SoftClip(buffer[offset + i] * g);
            }
            return read;
        }

        public static float SoftClip(float x)
        {
            const float threshold = 0.78f;
            const float ceiling = 0.98f;
            const float range = ceiling - threshold;

            float ax = MathF.Abs(x);
            if (ax <= threshold) return x;

            float excess = (ax - threshold) / range;
            float limited = threshold + range * MathF.Tanh(excess);
            return MathF.CopySign(MathF.Min(limited, ceiling), x);
        }
    }

    /// <summary>
    /// Лёгкий измеритель уровня громкости (Peak/VU для кубиков у кота) и FFT.
    /// </summary>
    public sealed class AudioMeterProvider : ISampleProvider
    {
        private readonly ISampleProvider _source;
        private readonly object _meterLock = new();

        private const int FftLength = 1024;
        private const int FftM = 10;
        private readonly Complex[] _fftBuffer = new Complex[FftLength];
        private int _fftPos = 0;
        private readonly float[] _bands = new float[64];
        private float _levelL = 0f;
        private float _levelR = 0f;

        public WaveFormat WaveFormat => _source.WaveFormat;

        public AudioMeterProvider(ISampleProvider source)
        {
            _source = source;
        }

        public (float[] Bands, float Left, float Right, float Peak) GetMeterSnapshot()
        {
            lock (_meterLock)
            {
                var copy = new float[64];
                Array.Copy(_bands, copy, 64);
                float peak = Math.Max(_levelL, _levelR);
                return (copy, _levelL, _levelR, peak);
            }
        }

        public int Read(float[] buffer, int offset, int count)
        {
            int read = _source.Read(buffer, offset, count);
            int channels = Math.Max(1, _source.WaveFormat.Channels);
            float peakL = 0f;
            float peakR = 0f;

            for (int i = 0; i < read; i++)
            {
                float x = buffer[offset + i];
                float absX = Math.Abs(x);

                if (channels == 1)
                {
                    if (absX > peakL) peakL = absX;
                    if (absX > peakR) peakR = absX;
                }
                else
                {
                    int ch = i % channels;
                    if (ch == 0 && absX > peakL) peakL = absX;
                    else if (ch == 1 && absX > peakR) peakR = absX;
                }

                if ((i % channels) == 0)
                {
                    double win = FastFourierTransform.HammingWindow(_fftPos, FftLength);
                    _fftBuffer[_fftPos].X = (float)(x * win);
                    _fftBuffer[_fftPos].Y = 0f;
                    _fftPos++;
                    if (_fftPos >= FftLength)
                    {
                        _fftPos = 0;
                        ComputeFft();
                    }
                }
            }

            lock (_meterLock)
            {
                _levelL = _levelL * 0.62f + Math.Min(1f, peakL) * 0.38f;
                _levelR = _levelR * 0.62f + Math.Min(1f, peakR) * 0.38f;
            }

            return read;
        }

        private void ComputeFft()
        {
            var work = new Complex[FftLength];
            Array.Copy(_fftBuffer, work, FftLength);
            FastFourierTransform.FFT(true, FftM, work);

            int half = FftLength / 2;
            lock (_meterLock)
            {
                for (int b = 0; b < 64; b++)
                {
                    double t0 = (double)b / 64.0;
                    double t1 = (double)(b + 1) / 64.0;
                    int idx0 = Math.Clamp((int)Math.Pow(half, t0) - 1, 1, half - 1);
                    int idx1 = Math.Clamp((int)Math.Pow(half, t1), idx0 + 1, half);
                    float maxMag = 0f;
                    for (int k = idx0; k < idx1; k++)
                    {
                        float mag = (float)Math.Sqrt(work[k].X * work[k].X + work[k].Y * work[k].Y);
                        if (mag > maxMag) maxMag = mag;
                    }
                    float db = 20f * (float)Math.Log10(Math.Max(maxMag, 1e-5f));
                    float norm = Math.Clamp((db + 68f) / 56f, 0f, 1f);
                    _bands[b] = _bands[b] * 0.55f + norm * 0.45f;
                }
            }
        }
    }
}
