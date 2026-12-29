using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace RetroPlayer
{
    public sealed class AiLyricsInstallProgress
    {
        public string State { get; init; } = "idle"; // checking | python_missing | installing | installed | error
        public int Percent { get; init; }
        public string Message { get; init; } = "";
        public string LogLine { get; init; } = "";
        public string PythonDownloadUrl { get; init; } = "https://www.python.org/downloads/";
    }

    public sealed class AiLyricsInstaller
    {
        public const string PythonUrl = "https://www.python.org/downloads/";
        private int _isRunning = 0;

        public bool IsRunning => Volatile.Read(ref _isRunning) == 1;

        public async Task<(bool HasPython, string PythonExe, string VersionText, bool HasWhisper)> CheckEnvironmentAsync()
        {
            string? exe = await FindPythonExecutableAsync();
            if (exe == null)
                return (false, "", "", false);

            string ver = await RunQuickCommandAsync(exe, "--version");
            var whisperCheck = await RunCommandWithExitCodeAsync(exe, "-c \"import faster_whisper; print('OK')\"");
            return (true, exe, ver.Trim(), whisperCheck.ExitCode == 0);
        }

        public async Task InstallFasterWhisperAsync(Action<AiLyricsInstallProgress> onProgress)
        {
            if (Interlocked.Exchange(ref _isRunning, 1) == 1)
                return;

            try
            {
                onProgress(new AiLyricsInstallProgress
                {
                    State = "checking",
                    Percent = 8,
                    Message = "ПРОВЕРКА PYTHON В СИСТЕМЕ..."
                });

                string? pythonExe = await FindPythonExecutableAsync();
                if (pythonExe == null)
                {
                    onProgress(new AiLyricsInstallProgress
                    {
                        State = "python_missing",
                        Percent = 0,
                        Message = "PYTHON НЕ НАЙДЕН! УСТАНОВИТЕ PYTHON (С ГАЛОЧКОЙ 'ADD PYTHON TO PATH') И НАЖМИТЕ ПОВТОРНО.",
                        PythonDownloadUrl = PythonUrl
                    });
                    return;
                }

                string ver = (await RunQuickCommandAsync(pythonExe, "--version")).Trim();
                onProgress(new AiLyricsInstallProgress
                {
                    State = "installing",
                    Percent = 18,
                    Message = $"НАЙДЕН {ver.ToUpperInvariant()} • ПОДГОТОВКА PIP...",
                    LogLine = $"Detected: {ver} ({pythonExe})"
                });

                var psi = new ProcessStartInfo
                {
                    FileName = pythonExe,
                    Arguments = "-m pip install --upgrade faster-whisper",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                int currentPercent = 22;

                proc.OutputDataReceived += (_, e) =>
                {
                    if (string.IsNullOrWhiteSpace(e.Data)) return;
                    string line = e.Data.Trim();
                    currentPercent = EstimateProgress(line, currentPercent);
                    onProgress(new AiLyricsInstallProgress
                    {
                        State = "installing",
                        Percent = currentPercent,
                        Message = "УСТАНОВКА FASTER-WHISPER (ТИХИЙ РЕЖИМ)...",
                        LogLine = line
                    });
                };

                proc.ErrorDataReceived += (_, e) =>
                {
                    if (string.IsNullOrWhiteSpace(e.Data)) return;
                    string line = e.Data.Trim();
                    onProgress(new AiLyricsInstallProgress
                    {
                        State = "installing",
                        Percent = currentPercent,
                        Message = "УСТАНОВКА FASTER-WHISPER...",
                        LogLine = line
                    });
                };

                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                await proc.WaitForExitAsync();

                if (proc.ExitCode == 0)
                {
                    onProgress(new AiLyricsInstallProgress
                    {
                        State = "installed",
                        Percent = 100,
                        Message = "FASTER-WHISPER УСПЕШНО УСТАНОВЛЕН И ГОТОВ К РАБОТЕ!",
                        LogLine = "DONE: faster-whisper ready."
                    });
                }
                else
                {
                    onProgress(new AiLyricsInstallProgress
                    {
                        State = "error",
                        Percent = 0,
                        Message = $"ОШИБКА УСТАНОВКИ PIP (КОД {proc.ExitCode}). ПРОВЕРЬТЕ ИНТЕРНЕТ И ПРАВА.",
                        LogLine = $"pip exited with code {proc.ExitCode}"
                    });
                }
            }
            catch (Exception ex)
            {
                onProgress(new AiLyricsInstallProgress
                {
                    State = "error",
                    Percent = 0,
                    Message = $"ОШИБКА ЗАПУСКА УСТАНОВКИ: {ex.Message}"
                });
            }
            finally
            {
                Volatile.Write(ref _isRunning, 0);
            }
        }

        private static int EstimateProgress(string line, int current)
        {
            string l = line.ToLowerInvariant();
            if (l.Contains("collecting")) return Math.Max(current, Math.Min(55, current + 4));
            if (l.Contains("downloading")) return Math.Max(current, Math.Min(75, current + 5));
            if (l.Contains("installing collected")) return Math.Max(current, 85);
            if (l.Contains("successfully installed") || l.Contains("already satisfied")) return 96;
            return Math.Min(90, current + 1);
        }

        private static async Task<string?> FindPythonExecutableAsync()
        {
            foreach (var candidate in new[] { "python", "py" })
            {
                var res = await RunCommandWithExitCodeAsync(candidate, "--version");
                if (res.ExitCode == 0 && res.Output.Contains("Python", StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }
            return null;
        }

        private static async Task<string> RunQuickCommandAsync(string fileName, string args)
        {
            var res = await RunCommandWithExitCodeAsync(fileName, args);
            return res.Output;
        }

        private static async Task<(int ExitCode, string Output)> RunCommandWithExitCodeAsync(string fileName, string args)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = args,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                if (proc == null) return (-1, "");
                string stdout = await proc.StandardOutput.ReadToEndAsync();
                string stderr = await proc.StandardError.ReadToEndAsync();
                await proc.WaitForExitAsync();
                return (proc.ExitCode, string.IsNullOrWhiteSpace(stdout) ? stderr : stdout);
            }
            catch
            {
                return (-1, "");
            }
        }
    }
}
