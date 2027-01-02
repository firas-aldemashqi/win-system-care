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
    public const string LatestReleaseWebUrl = $"https://github.com/{RepositoryOwner}/{RepositoryName}/releases/latest";

    private static readonly HttpClient SharedHttpClient = CreateHttpClient(allowAutoRedirect: true, timeout: TimeSpan.FromMinutes(10));
    private static readonly HttpClient NoRedirectHttpClient = CreateHttpClient(allowAutoRedirect: false, timeout: TimeSpan.FromSeconds(25));

    public const string SetupInstallerAssetName = "WinSystemCare-Setup.exe";
    public const string LightSetupInstallerAssetName = "WinSystemCare-Light-Setup.exe";
    public const string PortableStandaloneAssetName = "WinSystemCare.exe";
    public const string PortableLightAssetName = "WinSystemCare-Light.exe";

    private static HttpClient CreateHttpClient(bool allowAutoRedirect, TimeSpan timeout)
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = allowAutoRedirect };
        var client = new HttpClient(handler) { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("WinSystemCare", "2.0"));
        return client;
    }

    /// <summary>
    /// يكتشف بدقة نوع النسخة المثبّتة أو المحمولة حتى تحدّث كل نسخة نفسها إلى نفس نسختها فقط:
    /// InstalledSetup (المثبّت الكامل) | InstalledSetupLight (المثبّت الخفيف) | PortableStandalone | PortableLight.
    /// </summary>
    public static AppInstallMode DetectInstallMode(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            return AppInstallMode.PortableStandalone;

        try
        {
            var dir = Path.GetDirectoryName(executablePath);
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
            {
                bool isUnpackedInstall = File.Exists(Path.Combine(dir, "unins000.exe")) ||
                                         File.Exists(Path.Combine(dir, "WinSystemCare.Core.dll"));
                if (isUnpackedInstall)
                {
                    var editionFile = Path.Combine(dir, "edition.txt");
                    if (File.Exists(editionFile))
                    {
                        var marker = File.ReadAllText(editionFile).Trim();
                        if (marker.Equals("light", StringComparison.OrdinalIgnoreCase))
                            return AppInstallMode.InstalledSetupLight;
                        if (marker.Equals("full", StringComparison.OrdinalIgnoreCase))
                            return AppInstallMode.InstalledSetup;
                    }

                    return File.Exists(Path.Combine(dir, "coreclr.dll"))
                        ? AppInstallMode.InstalledSetup
                        : AppInstallMode.InstalledSetupLight;
                }
            }

            if (File.Exists(executablePath))
            {
                // النسخة المحمولة الخفيفة أقل من 10 ميجابايت ولا توجد بجانبها مكتبات غير مضغوطة
                if (new FileInfo(executablePath).Length < 10L * 1024L * 1024L)
                    return AppInstallMode.PortableLight;
            }
        }
        catch
        {
            // تجاهل آمن
        }

        return AppInstallMode.PortableStandalone;
    }

    public static bool DetectIsLightEdition(string? executablePath)
    {
        var mode = DetectInstallMode(executablePath);
        return mode is AppInstallMode.PortableLight or AppInstallMode.InstalledSetupLight;
    }

    public static string GetPreferredAssetFileName(AppInstallMode installMode) => installMode switch
    {
        AppInstallMode.InstalledSetup => SetupInstallerAssetName,
        AppInstallMode.InstalledSetupLight => LightSetupInstallerAssetName,
        AppInstallMode.PortableLight => PortableLightAssetName,
        _ => PortableStandaloneAssetName
    };

    public static string? ExtractTagFromReleaseRedirectUrl(string? redirectUrl)
    {
        if (string.IsNullOrWhiteSpace(redirectUrl))
            return null;

        const string marker = "/releases/tag/";
        int idx = redirectUrl.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
            return null;

        var tail = redirectUrl[(idx + marker.Length)..].Trim();
        int cut = tail.IndexOfAny(['?', '#', '/']);
        if (cut >= 0)
            tail = tail[..cut];

        return string.IsNullOrWhiteSpace(tail) ? null : Uri.UnescapeDataString(tail);
    }

    public static UpdateCheckResult BuildDirectReleaseResult(
        string tag,
        Version currentVersion,
        AppInstallMode installMode,
        string? checksumText = null,
        long assetSizeBytes = 0,
        string? releaseNotes = null,
        DateTime? publishedAt = null)
    {
        var cleanTag = tag.Trim();
        var latestVersion = ParseTagToVersion(cleanTag);
        var preferredFileName = GetPreferredAssetFileName(installMode);

        string assetName = preferredFileName;
        if (!string.IsNullOrWhiteSpace(checksumText) &&
            string.IsNullOrWhiteSpace(ParseSha256ForFile(checksumText, preferredFileName)) &&
            !string.IsNullOrWhiteSpace(ParseSha256ForFile(checksumText, PortableStandaloneAssetName)))
        {
            assetName = PortableStandaloneAssetName;
        }

        var encodedTag = Uri.EscapeDataString(cleanTag);
        var releasePageUrl = $"https://github.com/{RepositoryOwner}/{RepositoryName}/releases/tag/{encodedTag}";
        var downloadBase = $"https://github.com/{RepositoryOwner}/{RepositoryName}/releases/download/{encodedTag}";
        var assetUrl = $"{downloadBase}/{assetName}";
        var checksumUrl = $"{downloadBase}/SHA256SUMS.txt";

        bool isNewer = latestVersion != null && CompareNormalizedVersions(latestVersion, currentVersion) > 0;
        var msg = isNewer
            ? $"يتوفر إصدار جديد ({cleanTag})! إصدارك الحالي هو {FormatVersion(currentVersion)}."
            : $"أنت تستخدم أحدث إصدار بالفعل ({FormatVersion(currentVersion)}).";

        return new UpdateCheckResult
        {
            Success = true,
            IsUpdateAvailable = isNewer,
            CurrentVersion = currentVersion,
            LatestVersion = latestVersion,
            LatestTag = cleanTag,
            ReleaseTitle = $"أداة صيانة النظام {cleanTag}",
            ReleaseNotes = !string.IsNullOrWhiteSpace(releaseNotes)
                ? releaseNotes
                : $"يتوفر الإصدار {cleanTag} جاهزاً للتنزيل والتثبيت التلقائي مع التحقق الكامل عبر SHA-256.",
            PublishedAt = publishedAt,
            ReleasePageUrl = releasePageUrl,
            AssetFileName = assetName,
            AssetDownloadUrl = assetUrl,
            AssetSizeBytes = assetSizeBytes,
            ChecksumFileUrl = checksumUrl,
            MessageAr = msg
        };
    }

    public Task<UpdateCheckResult> CheckForUpdateAsync(
        Version currentVersion,
        bool isLightEdition,
        CancellationToken cancellationToken = default)
    {
        return CheckForUpdateAsync(
            currentVersion,
            isLightEdition ? AppInstallMode.PortableLight : AppInstallMode.PortableStandalone,
            cancellationToken);
    }

    /// <summary>
    /// يتحقق من وجود تحديثات في الخلفية عبر رابط GitHub المباشر (/releases/latest) الذي لا يخضع لحد 60 طلباً/ساعة
    /// الخاص بـ api.github.com (فلا يظهر خطأ 403 أبداً)، مع جلب اختياري صامت لملاحظات الإصدار وحجم الملف.
    /// </summary>
    public async Task<UpdateCheckResult> CheckForUpdateAsync(
        Version currentVersion,
        AppInstallMode installMode,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var tag = await ResolveLatestTagViaWebRedirectAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(tag))
            {
                var baseResult = BuildDirectReleaseResult(tag, currentVersion, installMode);
                if (!baseResult.IsUpdateAvailable)
                    return baseResult;

                // إذا توفر إصدار أحدث: نقرأ SHA256SUMS.txt للتحقق من وجود ملف النسخة، ونحاول اختيارياً جلب ملاحظات الإصدار وحجم الملف
                string? checksumText = null;
                try
                {
                    if (!string.IsNullOrWhiteSpace(baseResult.ChecksumFileUrl))
                        checksumText = await SharedHttpClient.GetStringAsync(baseResult.ChecksumFileUrl, cancellationToken);
                }
                catch
                {
                    // سيُعاد التحقق من SHA256SUMS.txt عند التنزيل الفعلي
                }

                // محاولة اختيارية صامتة لجلب ملاحظات الإصدار وحجمه من API (بمهلة قصيرة، وإن أعاد 403 نتجاهله تماماً دون أي خطأ)
                var apiEnriched = await TryFetchOptionalApiMetadataAsync(currentVersion, installMode, cancellationToken);
                if (apiEnriched is { Success: true } &&
                    apiEnriched.LatestTag.Equals(tag, StringComparison.OrdinalIgnoreCase))
                {
                    return apiEnriched;
                }

                var enriched = BuildDirectReleaseResult(tag, currentVersion, installMode, checksumText);
                long probedSize = await TryProbeContentLengthAsync(enriched.AssetDownloadUrl, cancellationToken);
                if (probedSize > 0)
                {
                    return BuildDirectReleaseResult(tag, currentVersion, installMode, checksumText, assetSizeBytes: probedSize);
                }

                return enriched;
            }

            // احتياطي ثانوي عبر API فقط في حال لم يُرجع رابط الويب تحويلاً
            var apiFallback = await TryFetchOptionalApiMetadataAsync(currentVersion, installMode, cancellationToken);
            if (apiFallback != null)
                return apiFallback;

            return new UpdateCheckResult
            {
                Success = false,
                CurrentVersion = currentVersion,
                MessageAr = "تعذر تحديد أحدث إصدار من GitHub حالياً؛ يرجى التحقق من اتصال الإنترنت والمحاولة مجدداً."
            };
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

    private static async Task<string?> ResolveLatestTagViaWebRedirectAsync(CancellationToken cancellationToken)
    {
        // محاولة أولى خفيفة بـ HEAD، ثم GET فقط لالتقاط ترويسة Location إذا لم يدعم الوسيط HEAD
        HttpMethod[] methods = [HttpMethod.Head, HttpMethod.Get];
        foreach (var method in methods)
        {
            try
            {
                using var req = new HttpRequestMessage(method, LatestReleaseWebUrl);
                using var resp = await NoRedirectHttpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

                var location = resp.Headers.Location?.ToString();
                var tag = ExtractTagFromReleaseRedirectUrl(location);
                if (!string.IsNullOrWhiteSpace(tag))
                    return tag;

                var finalUri = resp.RequestMessage?.RequestUri?.ToString();
                tag = ExtractTagFromReleaseRedirectUrl(finalUri);
                if (!string.IsNullOrWhiteSpace(tag))
                    return tag;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // نجرب الطريقة التالية
            }
        }

        return null;
    }

    private static async Task<UpdateCheckResult?> TryFetchOptionalApiMetadataAsync(
        Version currentVersion,
        AppInstallMode installMode,
        CancellationToken cancellationToken)
    {
        try
        {
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(TimeSpan.FromSeconds(5));

            using var req = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var resp = await SharedHttpClient.SendAsync(req, linkedCts.Token);
            if (!resp.IsSuccessStatusCode)
                return null;

            var json = await resp.Content.ReadAsStringAsync(linkedCts.Token);
            return ParseLatestReleaseJson(json, currentVersion, installMode);
        }
        catch
        {
            return null;
        }
    }

    private static async Task<long> TryProbeContentLengthAsync(string url, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(url))
            return 0;

        try
        {
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(TimeSpan.FromSeconds(6));
            using var req = new HttpRequestMessage(HttpMethod.Head, url);
            using var resp = await SharedHttpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token);
            return resp.IsSuccessStatusCode ? (resp.Content.Headers.ContentLength ?? 0) : 0;
        }
        catch
        {
            return 0;
        }
    }

    public static UpdateCheckResult ParseLatestReleaseJson(string json, Version currentVersion, bool isLightEdition)
    {
        return ParseLatestReleaseJson(
            json,
            currentVersion,
            isLightEdition ? AppInstallMode.PortableLight : AppInstallMode.PortableStandalone);
    }

    public static UpdateCheckResult ParseLatestReleaseJson(string json, Version currentVersion, AppInstallMode installMode)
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
            var preferredFileName = installMode switch
            {
                AppInstallMode.InstalledSetup => SetupInstallerAssetName,
                AppInstallMode.InstalledSetupLight => LightSetupInstallerAssetName,
                AppInstallMode.PortableLight => PortableLightAssetName,
                _ => PortableStandaloneAssetName
            };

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
                    else if (name.Equals(PortableStandaloneAssetName, StringComparison.OrdinalIgnoreCase))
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

    public static OperationOutcome LaunchUpdate(
        UpdateCheckResult update,
        string downloadedExePath,
        string currentExePath,
        int currentProcessId)
    {
        bool isSetupAsset =
            update.AssetFileName.Equals(SetupInstallerAssetName, StringComparison.OrdinalIgnoreCase) ||
            update.AssetFileName.Equals(LightSetupInstallerAssetName, StringComparison.OrdinalIgnoreCase);

        var mode = DetectInstallMode(currentExePath);
        if (isSetupAsset || mode is AppInstallMode.InstalledSetup or AppInstallMode.InstalledSetupLight)
        {
            return LaunchInstallerUpgrade(downloadedExePath);
        }

        return LaunchInPlaceUpdateScript(downloadedExePath, currentExePath, currentProcessId);
    }

    /// <summary>
    /// يرقّي النسخة المثبّتة رسمياً عبر مثبّت Inno Setup مباشرة وبشكل صامت ونظيف دون أي سكربت مؤقت.
    /// </summary>
    public static OperationOutcome LaunchInstallerUpgrade(string downloadedSetupPath, bool launchMinimized = false)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "التحديث التلقائي المباشر متاح على نظام ويندوز فقط." };

        if (!File.Exists(downloadedSetupPath))
            return new OperationOutcome { Success = false, MessageAr = "ملف مثبّت التحديث المحمّل غير موجود." };

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = downloadedSetupPath,
                UseShellExecute = false
            };
            psi.ArgumentList.Add("/VERYSILENT");
            psi.ArgumentList.Add("/SUPPRESSMSGBOXES");
            psi.ArgumentList.Add("/NORESTART");
            psi.ArgumentList.Add("/CLOSEAPPLICATIONS");
            psi.ArgumentList.Add(launchMinimized ? "/LAUNCHMINIMIZED" : "/LAUNCHAFTER");

            Process.Start(psi);

            return new OperationOutcome
            {
                Success = true,
                MessageAr = "جارٍ ترقية أداة صيانة النظام عبر المثبّت الرسمي وإعادة تشغيلها تلقائياً..."
            };
        }
        catch (Exception ex)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = "تعذر تشغيل مثبّت التحديث الرسمي.",
                TechnicalDetails = ex.Message
            };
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
            var scriptPath = Path.Combine(Path.GetTempPath(), $"wsc_apply_update_{Guid.NewGuid():N}.cmd");
            var safeSrc = downloadedExePath.Replace("\"", string.Empty);
            var safeDst = currentExePath.Replace("\"", string.Empty);
            var safeBackup = (currentExePath + ".old").Replace("\"", string.Empty);

            var script = $"""
                @echo off
                setlocal
                for /L %%i in (1,1,30) do (
                  tasklist /FI "PID eq {currentProcessId}" 2>NUL | find /I "{currentProcessId}" >NUL
                  if errorlevel 1 goto apply
                  timeout /t 1 /nobreak >NUL
                )
                :apply
                if exist "{safeBackup}" del /f /q "{safeBackup}" >NUL 2>&1
                if exist "{safeDst}" move /y "{safeDst}" "{safeBackup}" >NUL 2>&1
                move /y "{safeSrc}" "{safeDst}" >NUL 2>&1
                if errorlevel 1 (
                  if exist "{safeBackup}" move /y "{safeBackup}" "{safeDst}" >NUL 2>&1
                ) else (
                  if exist "{safeBackup}" del /f /q "{safeBackup}" >NUL 2>&1
                )
                start "" "{safeDst}"
                del /f /q "%~f0" >NUL 2>&1
                """;

            File.WriteAllText(scriptPath, script, Encoding.UTF8);

            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("/c");
            psi.ArgumentList.Add(scriptPath);
            Process.Start(psi);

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

    /// <summary>
    /// ينظّف ملفات المثبّتات المؤقتة (WinSystemCare_Update_*.exe) وسكربتات التحديث المتبقية في %TEMP%
    /// بعد اكتمال التحديثات السابقة، مع تخطي أي ملف حديث جداً قد يكون قيد الاستخدام الآن.
    /// </summary>
    public static int CleanupOldDownloadedUpdates(TimeSpan? minAge = null, string? tempDirectory = null)
    {
        int deletedCount = 0;
        var threshold = minAge ?? TimeSpan.FromMinutes(2);
        var targetDir = string.IsNullOrWhiteSpace(tempDirectory) ? Path.GetTempPath() : tempDirectory;

        if (!Directory.Exists(targetDir))
            return 0;

        string[] patterns = ["WinSystemCare_Update_*.exe", "wsc_apply_update_*.cmd"];
        var nowUtc = DateTime.UtcNow;

        foreach (var pattern in patterns)
        {
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(targetDir, pattern, SearchOption.TopDirectoryOnly);
            }
            catch
            {
                continue;
            }

            foreach (var file in files)
            {
                try
                {
                    var lastWriteUtc = File.GetLastWriteTimeUtc(file);
                    if (nowUtc - lastWriteUtc < threshold)
                        continue;

                    File.Delete(file);
                    deletedCount++;
                }
                catch
                {
                    // الملف قد يكون قيد الاستخدام حالياً — نتجاهله بأمان
                }
            }
        }

        return deletedCount;
    }

    /// <summary>
    /// يحذف جميع الملفات والمجلدات المؤقتة الخاصة بأداة صيانة النظام داخل %TEMP% عند الخروج النهائي،
    /// دون المساس بملفات المستخدم المحفوظة في %LOCALAPPDATA%\WinSystemCare.
    /// </summary>
    public static int CleanupAllAppTempCache(string? tempDirectory = null)
    {
        int deletedCount = 0;
        var targetDir = string.IsNullOrWhiteSpace(tempDirectory) ? Path.GetTempPath() : tempDirectory;
        if (!Directory.Exists(targetDir))
            return 0;

        string[] filePatterns =
        [
            "WinSystemCare_Update_*.exe",
            "wsc_apply_update_*.cmd",
            "wsc_drv_zip_*.zip",
            "wsc_drv_dec_*.zip",
            "wsc_battery_*.xml",
            "wsc_dell_bios_*.ini"
        ];

        foreach (var pattern in filePatterns)
        {
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(targetDir, pattern, SearchOption.TopDirectoryOnly);
            }
            catch
            {
                continue;
            }

            foreach (var file in files)
            {
                try
                {
                    File.Delete(file);
                    deletedCount++;
                }
                catch
                {
                    // الملف قد يكون قيد الاستخدام — نتجاهله بأمان
                }
            }
        }

        string[] dirPatterns = ["wsc_drv_export_*", "wsc_drv_restore_*"];
        foreach (var pattern in dirPatterns)
        {
            IEnumerable<string> dirs;
            try
            {
                dirs = Directory.EnumerateDirectories(targetDir, pattern, SearchOption.TopDirectoryOnly);
            }
            catch
            {
                continue;
            }

            foreach (var dir in dirs)
            {
                try
                {
                    Directory.Delete(dir, recursive: true);
                    deletedCount++;
                }
                catch
                {
                    // المجلد قد يكون قيد الاستخدام — نتجاهله بأمان
                }
            }
        }

        return deletedCount;
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
