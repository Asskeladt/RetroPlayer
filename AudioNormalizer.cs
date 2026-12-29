using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using NAudio.Wave;

namespace RetroPlayer
{
    public sealed class AudioNormalizer
    {
        private readonly string _cachePath;
        private readonly object _saveLock = new();
        private readonly ConcurrentDictionary<string, float> _cache = new(StringComparer.OrdinalIgnoreCase);

        private const float TargetPeak = 0.96f;
        private const float TargetRms = 0.19f;
        private const float MinGain = 0.15f;
        private const float MaxGain = 3.00f;

        public AudioNormalizer(string cachePath)
        {
            _cachePath = cachePath;
            LoadCache();
        }

        private void LoadCache()
        {
            try
            {
                if (!File.Exists(_cachePath)) return;
                var dict = JsonSerializer.Deserialize<Dictionary<string, float>>(File.ReadAllText(_cachePath));
                if (dict == null) return;
                foreach (var kv in dict)
                    _cache[kv.Key] = Math.Clamp(kv.Value, MinGain, MaxGain);
            }
            catch { }
        }

        private void SaveCache()
        {
            lock (_saveLock)
            {
                try
                {
                    var dir = Path.GetDirectoryName(_cachePath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(_cachePath, JsonSerializer.Serialize(_cache));
                }
                catch { }
            }
        }

        private static string BuildKey(string filePath)
        {
            try
            {
                var fi = new FileInfo(filePath);
                return $"{filePath}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}";
            }
            catch
            {
                return filePath;
            }
        }

        public bool TryGetCachedGain(string filePath, out float gain)
            => _cache.TryGetValue(BuildKey(filePath), out gain);

        public Task<float> AnalyzeGainAsync(string filePath)
        {
            string key = BuildKey(filePath);
            if (_cache.TryGetValue(key, out float cached))
                return Task.FromResult(cached);

            return Task.Run(() =>
            {
                float gain = 1.0f;
                try
                {
                    using var reader = new AudioFileReader(filePath);
                    float[] buf = new float[8192];
                    double sumSq = 0;
                    long totalSamples = 0;
                    float peak = 0f;

                    int read;
                    while ((read = reader.Read(buf, 0, buf.Length)) > 0)
                    {
                        for (int i = 0; i < read; i++)
                        {
                            float s = buf[i];
                            float ax = MathF.Abs(s);
                            if (ax > peak) peak = ax;
                            sumSq += (double)s * s;
                        }
                        totalSamples += read;
                    }

                    if (peak > 0.0001f && totalSamples > 0)
                    {
                        float rms = (float)Math.Sqrt(sumSq / totalSamples);
                        float peakGain = TargetPeak / peak;
                        float rmsGain = rms > 0.001f ? (TargetRms / rms) : peakGain;
                        gain = Math.Clamp(Math.Min(rmsGain, peakGain), MinGain, MaxGain);
                    }
                }
                catch
                {
                    gain = 1.0f;
                }

                _cache[key] = gain;
                SaveCache();
                return gain;
            });
        }
    }
}
