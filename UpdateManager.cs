using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace RetroPlayer
{
    public sealed class UpdateCheckResult
    {
        public bool Success { get; init; }
        public bool UpdateAvailable { get; init; }
        public string CurrentVersion { get; init; } = "5.0.0";
        public string LatestVersion { get; init; } = "";
        public string ReleaseUrl { get; init; } = "";
        public string DownloadUrl { get; init; } = "";
        public bool UseApiAssetDownload { get; init; }
        public string ReleaseNotes { get; init; } = "";
        public string Error { get; init; } = "";
    }

    public sealed class UpdateManager
    {
        private readonly HttpClient _http;
        private readonly string _currentVersion;

        public UpdateManager(string currentVersion = "5.0.0")
        {
            _currentVersion = currentVersion;
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd($"RetroPlayer/{currentVersion}");
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        }

        public async Task<UpdateCheckResult> CheckAsync(string repo = "Asskeladt/RetroPlayer", string? token = null)
        {
            try
            {
                string apiUrl = $"https://api.github.com/repos/{repo.Trim()}/releases/latest";
                using var req = new HttpRequestMessage(HttpMethod.Get, apiUrl);
                if (!string.IsNullOrWhiteSpace(token))
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());

                using var resp = await _http.SendAsync(req);
                if (!resp.IsSuccessStatusCode)
                {
                    return new UpdateCheckResult
                    {
                        Success = false,
                        CurrentVersion = _currentVersion,
                        Error = $"GitHub API: {(int)resp.StatusCode} {resp.ReasonPhrase}"
                    };
                }

                string json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                string tag = root.TryGetProperty("tag_name", out var t) ? (t.GetString() ?? "") : "";
                string htmlUrl = root.TryGetProperty("html_url", out var hu) ? (hu.GetString() ?? "") : "";
                string body = root.TryGetProperty("body", out var b) ? (b.GetString() ?? "") : "";

                string downloadUrl = "";
                bool useApi = false;
                if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        string name = asset.TryGetProperty("name", out var n) ? (n.GetString() ?? "") : "";
                        if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                        if (name.Contains("win-x64", StringComparison.OrdinalIgnoreCase) ||
                            name.Contains("RetroPlayer", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!string.IsNullOrWhiteSpace(token) && asset.TryGetProperty("url", out var apiAssetUrl))
                            {
                                downloadUrl = apiAssetUrl.GetString() ?? "";
                                useApi = true;
                            }
                            else if (asset.TryGetProperty("browser_download_url", out var bdu))
                            {
                                downloadUrl = bdu.GetString() ?? "";
                            }
                            break;
                        }
                    }
                }

                bool newer = CompareSemVer(tag, _currentVersion) > 0;
                return new UpdateCheckResult
                {
                    Success = true,
                    UpdateAvailable = newer,
                    CurrentVersion = _currentVersion,
                    LatestVersion = tag,
                    ReleaseUrl = htmlUrl,
                    DownloadUrl = downloadUrl,
                    UseApiAssetDownload = useApi,
                    ReleaseNotes = body.Length > 300 ? body[..300] + "..." : body
                };
            }
            catch (Exception ex)
            {
                return new UpdateCheckResult
                {
                    Success = false,
                    CurrentVersion = _currentVersion,
                    Error = ex.Message
                };
            }
        }

        public async Task<bool> DownloadAndApplyAsync(
            UpdateCheckResult release,
            string? token,
            Action<int, string> onProgress)
        {
            if (string.IsNullOrWhiteSpace(release.DownloadUrl))
            {
                onProgress(0, "В РЕЛИЗЕ НЕ НАЙДЕН ZIP-АРХИВ.");
                return false;
            }

            string tempRoot = Path.Combine(Path.GetTempPath(), "RetroPlayer_Update");
            string zipPath = Path.Combine(tempRoot, "update.zip");
            string stageDir = Path.Combine(tempRoot, "staging");
            string scriptPath = Path.Combine(tempRoot, "apply_update.ps1");
            Directory.CreateDirectory(tempRoot);
            if (File.Exists(zipPath)) File.Delete(zipPath);

            try
            {
                onProgress(5, "ПОДКЛЮЧЕНИЕ К GITHUB...");
                using var req = new HttpRequestMessage(HttpMethod.Get, release.DownloadUrl);
                if (!string.IsNullOrWhiteSpace(token))
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
                if (release.UseApiAssetDownload)
                    req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));

                using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
                resp.EnsureSuccessStatusCode();

                long total = resp.Content.Headers.ContentLength ?? -1;
                await using (var src = await resp.Content.ReadAsStreamAsync())
                await using (var dst = File.Create(zipPath))
                {
                    byte[] buffer = new byte[81920];
                    long copied = 0;
                    int read;
                    while ((read = await src.ReadAsync(buffer)) > 0)
                    {
                        await dst.WriteAsync(buffer.AsMemory(0, read));
                        copied += read;
                        if (total > 0)
                        {
                            int pct = (int)Math.Clamp(copied * 90 / total + 5, 5, 95);
                            onProgress(pct, $"СКАЧИВАНИЕ... {pct}%");
                        }
                    }
                }

                onProgress(98, "ЗАПУСК УСТАНОВКИ И ПЕРЕЗАПУСКА...");
                string appDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
                string exePath = Process.GetCurrentProcess().MainModule?.FileName
                                 ?? Path.Combine(appDir, "RetroPlayer.exe");
                int pid = Process.GetCurrentProcess().Id;

                string psScript = $@"
$ErrorActionPreference = 'SilentlyContinue'
Wait-Process -Id {pid} -Timeout 15
Start-Sleep -Milliseconds 600
if (Test-Path '{stageDir}') {{ Remove-Item -Recurse -Force '{stageDir}' }}
Expand-Archive -Path '{zipPath}' -DestinationPath '{stageDir}' -Force
Copy-Item -Path '{stageDir}\*' -Destination '{appDir}' -Recurse -Force
Start-Process -FilePath '{exePath}'
Start-Sleep -Seconds 2
Remove-Item -Recurse -Force '{tempRoot}'
";
                File.WriteAllText(scriptPath, psScript, Encoding.UTF8);

                Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });

                return true;
            }
            catch (Exception ex)
            {
                onProgress(0, $"ОШИБКА ОБНОВЛЕНИЯ: {ex.Message}");
                return false;
            }
        }

        private static int CompareSemVer(string remoteTag, string localVer)
        {
            static Version ParseClean(string raw)
            {
                string clean = raw.Trim().TrimStart('v', 'V');
                int dash = clean.IndexOf('-');
                if (dash > 0) clean = clean[..dash];
                return Version.TryParse(clean, out var v)
                    ? new Version(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build))
                    : new Version(0, 0, 0);
            }
            return ParseClean(remoteTag).CompareTo(ParseClean(localVer));
        }
    }
}
