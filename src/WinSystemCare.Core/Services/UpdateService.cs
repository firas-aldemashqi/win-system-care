using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

public sealed class UpdateService
{
    public const string RepositoryOwner = "firas-aldemashqi";
    public const string RepositoryName = "win-system-care";
    public const string LatestReleaseApiUrl = $"https://api.github.com/repos/{RepositoryOwner}/{RepositoryName}/releases/latest";

    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("WinSystemCare", "1.4"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public static bool DetectIsLightEdition(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
            return false;

        try
        {
            // النسخة الخفيفة أقل من 5 ميجابايت، بينما النسخة المستقلة نحو 68 ميجابايت
            return new FileInfo(executablePath).Length < 10L * 1024L * 1024L;
        }
        catch
        {
            return false;
        }
    }

    public async Task<UpdateCheckResult> CheckForUpdateAsync(
        Version currentVersion,
        bool isLightEdition,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
            using var resp = await SharedHttpClient.SendAsync(req, cancellationToken);

            if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return new UpdateCheckResult
                {
                    Success = false,
                    CurrentVersion = currentVersion,
                    MessageAr = "لا توجد إصدارات منشورة في صفحة Releases بعد."
                };
            }

            if (!resp.IsSuccessStatusCode)
            {
                return new UpdateCheckResult
                {
                    Success = false,
                    CurrentVersion = currentVersion,
                    MessageAr = $"تعذر الاتصال بخادم التحديثات (رمز الحالة: {(int)resp.StatusCode})."
                };
            }

            var json = await resp.Content.ReadAsStringAsync(cancellationToken);
            return ParseLatestReleaseJson(json, currentVersion, isLightEdition);
        }
        catch (TaskCanceledException)
        {
            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = currentVersion,
                MessageAr = "انتهت مهلة الاتصال أثناء التحقق من التحديثات."
            };
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = currentVersion,
                MessageAr = $"تعذر التحقق من التحديثات (تحقق من اتصال الإنترنت): {ex.Message}"
            };
        }
    }

    public static UpdateCheckResult ParseLatestReleaseJson(string json, Version currentVersion, bool isLightEdition)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString()?.Trim() ?? string.Empty : string.Empty;
            var title = root.TryGetProperty("name", out var n) ? n.GetString()?.Trim() ?? tag : tag;
            var body = root.TryGetProperty("body", out var b) ? b.GetString()?.Trim() ?? string.Empty : string.Empty;
            var htmlUrl = root.TryGetProperty("html_url", out var h) ? h.GetString()?.Trim() ?? string.Empty : string.Empty;

            DateTime? publishedAt = null;
            if (root.TryGetProperty("published_at", out var p) && DateTime.TryParse(p.GetString(), out var dt))
            {
                publishedAt = dt.ToLocalTime();
            }

            var latestVersion = ParseTagToVersion(tag);
            var preferredFileName = isLightEdition ? "WinSystemCare-Light.exe" : "WinSystemCare.exe";

            string assetName = string.Empty;
            string assetUrl = string.Empty;
            long assetSize = 0;
            string? checksumUrl = null;

            string fallbackName = string.Empty;
            string fallbackUrl = string.Empty;
            long fallbackSize = 0;

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in assets.EnumerateArray())
                {
                    var name = a.TryGetProperty("name", out var an) ? an.GetString()?.Trim() ?? string.Empty : string.Empty;
                    var url = a.TryGetProperty("browser_download_url", out var au) ? au.GetString()?.Trim() ?? string.Empty : string.Empty;
                    long size = a.TryGetProperty("size", out var asz) && asz.TryGetInt64(out var sv) ? sv : 0;

                    if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                    {
                        checksumUrl = url;
                        continue;
                    }

                    if (name.Equals(preferredFileName, StringComparison.OrdinalIgnoreCase))
                    {
                        assetName = name;
                        assetUrl = url;
                        assetSize = size;
                    }
                    else if (name.Equals("WinSystemCare.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        fallbackName = name;
                        fallbackUrl = url;
                        fallbackSize = size;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(assetUrl) && !string.IsNullOrWhiteSpace(fallbackUrl))
            {
                assetName = fallbackName;
                assetUrl = fallbackUrl;
                assetSize = fallbackSize;
            }

            bool isNewer = latestVersion != null && CompareNormalizedVersions(latestVersion, currentVersion) > 0;
            var msg = isNewer
                ? $"يتوفر إصدار جديد ({tag})! إصدارك الحالي هو {FormatVersion(currentVersion)}."
                : $"أنت تستخدم أحدث إصدار بالفعل ({FormatVersion(currentVersion)}).";

            return new UpdateCheckResult
            {
                Success = true,
                IsUpdateAvailable = isNewer,
                CurrentVersion = currentVersion,
                LatestVersion = latestVersion,
                LatestTag = tag,
                ReleaseTitle = string.IsNullOrWhiteSpace(title) ? tag : title,
                ReleaseNotes = string.IsNullOrWhiteSpace(body) ? "لا توجد ملاحظات تفصيلية لهذا الإصدار." : body,
                PublishedAt = publishedAt,
                ReleasePageUrl = htmlUrl,
                AssetFileName = assetName,
                AssetDownloadUrl = assetUrl,
                AssetSizeBytes = assetSize,
                ChecksumFileUrl = checksumUrl,
                MessageAr = msg
            };
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = currentVersion,
                MessageAr = $"تعذر قراءة بيانات الإصدار من GitHub: {ex.Message}"
            };
        }
    }

    public async Task<(bool Success, string? DownloadedPath, string MessageAr)> DownloadAndVerifyUpdateAsync(
        UpdateCheckResult update,
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(update.AssetDownloadUrl))
        {
            return (false, null, "لم يتم العثور على ملف تنفيذي مرفق في هذا الإصدار.");
        }

        if (string.IsNullOrWhiteSpace(update.ChecksumFileUrl) || string.IsNullOrWhiteSpace(update.AssetFileName))
        {
            return (false, null, "تعذر التحقق من سلامة ملف التحديث لعدم توفر بيانات التحقق؛ تم إلغاء التحديث تلقائياً لحمايتك.");
        }

        var safeTag = string.Concat(update.LatestTag.Where(c => char.IsLetterOrDigit(c) || c == '.' || c == '-'));
        var tempExe = Path.Combine(Path.GetTempPath(), $"WinSystemCare_Update_{safeTag}_{Guid.NewGuid():N}.exe");

        try
        {
            using var resp = await SharedHttpClient.GetAsync(update.AssetDownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            resp.EnsureSuccessStatusCode();

            long totalBytes = resp.Content.Headers.ContentLength ?? update.AssetSizeBytes;
            await using (var remoteStream = await resp.Content.ReadAsStreamAsync(cancellationToken))
            await using (var localStream = File.Create(tempExe))
            {
                var buffer = new byte[81920];
                long downloaded = 0;
                int read;
                while ((read = await remoteStream.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await localStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    downloaded += read;
                    progress?.Report(new UpdateDownloadProgress
                    {
                        BytesDownloaded = downloaded,
                        TotalBytes = totalBytes
                    });
                }
            }

            // التحقق الإلزامي من سلامة ملف التحديث عبر ملف SHA256SUMS.txt المرفق بالإصدار
            var checksumText = await SharedHttpClient.GetStringAsync(update.ChecksumFileUrl, cancellationToken);
            var expectedHash = ParseSha256ForFile(checksumText, update.AssetFileName);
            if (string.IsNullOrWhiteSpace(expectedHash))
            {
                TryDeleteFile(tempExe);
                return (false, null, "لم يتم العثور على بيانات التحقق المطابقة لملف التحديث؛ تم إلغاء التحديث تلقائياً لحمايتك.");
            }

            var actualHash = ComputeFileSha256(tempExe);
            if (!actualHash.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
            {
                TryDeleteFile(tempExe);
                return (false, null, "تعذر التأكد من سلامة ملف التحديث المحمّل؛ تم إلغاء التحديث تلقائياً لحمايتك.");
            }

            return (true, tempExe, "تم تنزيل التحديث بنجاح وهو جاهز للتثبيت.");
        }
        catch (OperationCanceledException)
        {
            TryDeleteFile(tempExe);
            return (false, null, "تم إلغاء تنزيل التحديث.");
        }
        catch (Exception ex)
        {
            TryDeleteFile(tempExe);
            return (false, null, $"حدث خطأ أثناء تنزيل التحديث: {ex.Message}");
        }
    }

    public static OperationOutcome LaunchInPlaceUpdateScript(string downloadedExePath, string currentExePath, int currentProcessId)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "التحديث التلقائي المباشر متاح على نظام ويندوز فقط." };

        if (!File.Exists(downloadedExePath))
            return new OperationOutcome { Success = false, MessageAr = "ملف التحديث المحمّل غير موجود." };

        try
        {
            var scriptPath = Path.Combine(Path.GetTempPath(), $"wsc_apply_update_{Guid.NewGuid():N}.ps1");
            var safeSrc = downloadedExePath.Replace("'", "''");
            var safeDst = currentExePath.Replace("'", "''");
            var safeBackup = (currentExePath + ".old").Replace("'", "''");

            var script = $$"""
                $ErrorActionPreference = 'Stop'
                $pidToWait = {{currentProcessId}}
                for ($i = 0; $i -lt 40; $i++) {
                    if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }
                    Start-Sleep -Milliseconds 300
                }
                $src = '{{safeSrc}}'
                $dst = '{{safeDst}}'
                $bak = '{{safeBackup}}'
                try {
                    if (Test-Path -LiteralPath $bak) { Remove-Item -LiteralPath $bak -Force -ErrorAction SilentlyContinue }
                    if (Test-Path -LiteralPath $dst) { Move-Item -LiteralPath $dst -Destination $bak -Force }
                    Move-Item -LiteralPath $src -Destination $dst -Force
                    if (Test-Path -LiteralPath $bak) { Remove-Item -LiteralPath $bak -Force -ErrorAction SilentlyContinue }
                    Start-Process -FilePath $dst
                } catch {
                    if ((Test-Path -LiteralPath $bak) -and -not (Test-Path -LiteralPath $dst)) {
                        Move-Item -LiteralPath $bak -Destination $dst -Force -ErrorAction SilentlyContinue
                    }
                } finally {
                    Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue
                }
                """;

            File.WriteAllText(scriptPath, script, Encoding.UTF8);

            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });

            return new OperationOutcome
            {
                Success = true,
                MessageAr = "جارٍ تطبيق التحديث وإعادة تشغيل أداة صيانة النظام..."
            };
        }
        catch (Exception ex)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = "تعذر تشغيل عملية استبدال الملف للتحديث.",
                TechnicalDetails = ex.Message
            };
        }
    }

    public static Version? ParseTagToVersion(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var clean = tag.Trim().TrimStart('v', 'V');
        int dash = clean.IndexOf('-');
        if (dash > 0) clean = clean[..dash];
        return Version.TryParse(clean, out var v) ? v : null;
    }

    public static int CompareNormalizedVersions(Version a, Version b)
    {
        var na = new Version(Math.Max(0, a.Major), Math.Max(0, a.Minor), Math.Max(0, a.Build));
        var nb = new Version(Math.Max(0, b.Major), Math.Max(0, b.Minor), Math.Max(0, b.Build));
        return na.CompareTo(nb);
    }

    public static string FormatVersion(Version v)
    {
        int build = v.Build >= 0 ? v.Build : 0;
        return $"{v.Major}.{v.Minor}.{build}";
    }

    public static string? ParseSha256ForFile(string checksumText, string targetFileName)
    {
        if (string.IsNullOrWhiteSpace(checksumText) || string.IsNullOrWhiteSpace(targetFileName))
            return null;

        foreach (var rawLine in checksumText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;

            var hash = parts[0].Trim();
            var fileName = Path.GetFileName(parts[^1].Trim().TrimStart('*'));
            if (hash.Length == 64 && fileName.Equals(targetFileName, StringComparison.OrdinalIgnoreCase))
            {
                return hash;
            }
        }
        return null;
    }

    public static string ComputeFileSha256(string filePath)
    {
        using var sha = SHA256.Create();
        using var fs = File.OpenRead(filePath);
        return Convert.ToHexString(sha.ComputeHash(fs));
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
