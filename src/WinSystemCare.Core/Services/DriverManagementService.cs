using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

/// <summary>
/// خدمة إدارة التعريفات الشاملة:
/// 1. البحث عن تحديثات التعريفات فقط (بدون تحديثات نظام ويندوز) وتنزيلها وتثبيتها بالخلفية عبر Windows Update Agent API.
/// 2. نسخ جميع تعريفات الجهاز احتياطياً عبر pnputil وحفظها في ملف واحد مضغوط ومشفّر (.wscdrv).
/// 3. استعادة التعريفات (الكل أو المحدد فقط) من ملف .wscdrv أو مجلد عادي عبر pnputil مع خيار نقطة استعادة.
/// </summary>
public sealed class DriverManagementService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // ==================== 1. تحديثات التعريفات فقط عبر Windows Update (بالخلفية) ====================

    public async Task<DriverSearchResult> SearchWindowsUpdateDriversAsync(
        IProgress<DriverOperationProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new DriverSearchResult
            {
                Success = false,
                MessageAr = "البحث عن تحديثات التعريفات عبر Windows Update متاح على نظام ويندوز فقط."
            };
        }

        progress?.Report(new DriverOperationProgress
        {
            StageAr = "جاري الاتصال بخدمة Windows Update والبحث عن تحديثات التعريفات فقط (قد يستغرق 15 إلى 45 ثانية)...",
            Percent = -1
        });

        const string ps =
            "$ErrorActionPreference = 'Stop'; " +
            "$session = New-Object -ComObject Microsoft.Update.Session; " +
            "$searcher = $session.CreateUpdateSearcher(); " +
            "$searcher.Online = $true; " +
            "$result = $searcher.Search(\"IsInstalled=0 and Type='Driver' and IsHidden=0\"); " +
            "$items = @(); " +
            "foreach ($u in $result.Updates) { " +
            "  $verDate = ''; try { if ($u.DriverVerDate) { $verDate = ([DateTime]$u.DriverVerDate).ToString('yyyy-MM-dd') } } catch {}; " +
            "  $reboot = $false; try { $reboot = ($u.InstallationBehavior.RebootBehavior -ne 0) } catch {}; " +
            "  $items += [PSCustomObject]@{ " +
            "    UpdateId = [string]$u.Identity.UpdateID; " +
            "    Title = [string]$u.Title; " +
            "    Manufacturer = [string]$u.DriverManufacturer; " +
            "    DriverClass = [string]$u.DriverClass; " +
            "    DriverModel = [string]$u.DriverModel; " +
            "    DriverVerDate = $verDate; " +
            "    MaxDownloadSizeBytes = [int64]$u.MaxDownloadSize; " +
            "    IsOptional = [bool]$u.BrowseOnly; " +
            "    MayRequireRestart = $reboot " +
            "  }; " +
            "}; " +
            "ConvertTo-Json -InputObject @($items) -Depth 4 -Compress";

        var res = await ProcessRunner.RunPowerShellAsync(ps, cancellationToken, timeoutMs: 180_000);
        if (!res.Success)
        {
            var errText = (res.StandardError + " " + res.StandardOutput).Trim();
            var friendly = errText.Contains("0x8024001E", StringComparison.OrdinalIgnoreCase) ||
                           errText.Contains("service", StringComparison.OrdinalIgnoreCase)
                ? "تعذر الاتصال بخدمة Windows Update؛ تأكد من أن خدمة Windows Update (wuauserv) مفعّلة وأن الإنترنت متصل."
                : $"تعذر إكمال البحث عن تحديثات التعريفات: {errText}";

            return new DriverSearchResult
            {
                Success = false,
                MessageAr = friendly
            };
        }

        var drivers = ParseWindowsUpdateDriversJson(res.StandardOutput);
        return new DriverSearchResult
        {
            Success = true,
            CheckedAtUtc = DateTimeOffset.UtcNow,
            Drivers = drivers,
            MessageAr = drivers.Count == 0
                ? "جهازك محدث — لا توجد تحديثات تعريفات متوفرة حالياً عبر Windows Update."
                : $"تم العثور على {drivers.Count} تحديث تعريف متوفر عبر Windows Update (التعريفات فقط دون تحديثات النظام)."
        };
    }

    public async Task<DriverInstallResult> DownloadAndInstallWindowsUpdateDriversAsync(
        IReadOnlyList<string> selectedUpdateIds,
        IProgress<DriverOperationProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new DriverInstallResult { Success = false, MessageAr = "تثبيت التعريفات متاح على ويندوز فقط." };

        if (selectedUpdateIds.Count == 0)
            return new DriverInstallResult { Success = false, MessageAr = "لم يتم تحديد أي تعريف للتنزيل والتثبيت." };

        // نمرر معرّفات التحديثات المحددة بأمان تام عبر متغير بيئة لتجنب أي مشاكل اقتباس
        var idsJoined = string.Join(";", selectedUpdateIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase));

        const string ps =
            "$ErrorActionPreference = 'Stop'; " +
            "$targetIds = ($env:WSC_DRIVER_UPDATE_IDS -split ';') | Where-Object { $_ -ne '' }; " +
            "Write-Output 'WSC_PROG|5|جاري تجهيز جلسة Windows Update للتعريفات المحددة فقط...'; " +
            "$session = New-Object -ComObject Microsoft.Update.Session; " +
            "$searcher = $session.CreateUpdateSearcher(); " +
            "$searcher.Online = $true; " +
            "$searchResult = $searcher.Search(\"IsInstalled=0 and Type='Driver' and IsHidden=0\"); " +
            "$matched = @(); " +
            "foreach ($u in $searchResult.Updates) { " +
            "  if ($targetIds -contains [string]$u.Identity.UpdateID) { $matched += $u } " +
            "}; " +
            "if ($matched.Count -eq 0) { Write-Output 'WSC_DONE|0|0|0|لم تعد التعريفات المحددة متوفرة أو تم تثبيتها مسبقاً.'; exit 0 }; " +
            "$installed = 0; $failed = 0; $reboot = $false; " +
            "for ($i = 0; $i -lt $matched.Count; $i++) { " +
            "  $u = $matched[$i]; $title = [string]$u.Title; $num = $i + 1; $tot = $matched.Count; " +
            "  $dlPct = [int](10 + (($i * 85) / $tot)); " +
            "  Write-Output (\"WSC_PROG|$dlPct|جاري تنزيل التعريف ($num من $tot): $title\"); " +
            "  try { " +
            "    if (-not $u.EulaAccepted) { $u.AcceptEula() }; " +
            "    $coll = New-Object -ComObject Microsoft.Update.UpdateColl; [void]$coll.Add($u); " +
            "    $dl = $session.CreateUpdateDownloader(); $dl.Updates = $coll; $dlRes = $dl.Download(); " +
            "    if ($dlRes.ResultCode -ne 2 -and $dlRes.ResultCode -ne 3) { " +
            "      $failed++; Write-Output (\"WSC_ITEM|FAIL|$title|فشل التنزيل (رمز $($dlRes.ResultCode))\"); continue " +
            "    }; " +
            "    $instPct = [int](10 + ((($i + 0.5) * 85) / $tot)); " +
            "    Write-Output (\"WSC_PROG|$instPct|جاري تثبيت التعريف ($num من $tot): $title\"); " +
            "    $inst = $session.CreateUpdateInstaller(); $inst.Updates = $coll; $instRes = $inst.Install(); " +
            "    if ($instRes.RebootRequired) { $reboot = $true }; " +
            "    if ($instRes.ResultCode -eq 2 -or $instRes.ResultCode -eq 3) { " +
            "      $installed++; Write-Output (\"WSC_ITEM|OK|$title|تم التثبيت بنجاح\") " +
            "    } else { " +
            "      $failed++; Write-Output (\"WSC_ITEM|FAIL|$title|فشل التثبيت (رمز $($instRes.ResultCode))\") " +
            "    } " +
            "  } catch { " +
            "    $failed++; Write-Output (\"WSC_ITEM|FAIL|$title|$($_.Exception.Message)\") " +
            "  } " +
            "}; " +
            "$rbFlag = if ($reboot) { 1 } else { 0 }; " +
            "Write-Output 'WSC_PROG|100|اكتملت عملية تثبيت التعريفات المحددة.'; " +
            "Write-Output \"WSC_DONE|$installed|$failed|$rbFlag|اكتمل التثبيت\"";

        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-NonInteractive");
        psi.ArgumentList.Add("-Command");
        psi.ArgumentList.Add($"[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; {ps}");
        psi.Environment["WSC_DRIVER_UPDATE_IDS"] = idsJoined;

        var details = new List<string>();
        int installedCount = 0;
        int failedCount = 0;
        bool rebootRequired = false;
        var errSb = new StringBuilder();

        try
        {
            using var proc = new Process { StartInfo = psi };
            proc.OutputDataReceived += (_, e) =>
            {
                if (string.IsNullOrWhiteSpace(e.Data)) return;
                var line = e.Data.Trim();

                if (line.StartsWith("WSC_PROG|", StringComparison.Ordinal))
                {
                    var parts = line.Split('|', 3);
                    if (parts.Length == 3 && int.TryParse(parts[1], out int pct))
                        progress?.Report(new DriverOperationProgress { Percent = pct, StageAr = parts[2] });
                }
                else if (line.StartsWith("WSC_ITEM|", StringComparison.Ordinal))
                {
                    var parts = line.Split('|', 4);
                    if (parts.Length == 4)
                    {
                        var statusAr = parts[1] == "OK" ? "نجح" : "فشل";
                        details.Add($"• {parts[2]}: {statusAr} — {parts[3]}");
                    }
                }
                else if (line.StartsWith("WSC_DONE|", StringComparison.Ordinal))
                {
                    var parts = line.Split('|', 5);
                    if (parts.Length >= 4)
                    {
                        int.TryParse(parts[1], out installedCount);
                        int.TryParse(parts[2], out failedCount);
                        rebootRequired = parts[3] == "1";
                    }
                }
            };
            proc.ErrorDataReceived += (_, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data))
                    errSb.AppendLine(e.Data);
            };

            if (!proc.Start())
                return new DriverInstallResult { Success = false, MessageAr = "تعذر تشغيل جلسة تثبيت التعريفات." };

            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            await proc.WaitForExitAsync(cancellationToken);

            bool success = proc.ExitCode == 0 && failedCount == 0 && installedCount > 0;
            bool hasWarnings = installedCount > 0 && failedCount > 0;
            string msg = success
                ? (rebootRequired
                    ? $"تم تنزيل وتثبيت {installedCount} تعريف بنجاح. يرجى إعادة تشغيل الجهاز لإكمال تفعيل التعريفات."
                    : $"تم تنزيل وتثبيت {installedCount} تعريف بنجاح.")
                : (hasWarnings
                    ? $"تم تثبيت {installedCount} تعريف وفشل {failedCount} تعريف."
                    : (errSb.Length > 0
                        ? $"تعذر تثبيت التعريفات: {errSb.ToString().Trim()}"
                        : "لم يتم تثبيت أي تعريف."));

            return new DriverInstallResult
            {
                Success = success,
                HasWarnings = hasWarnings,
                InstalledCount = installedCount,
                FailedCount = failedCount,
                RebootRequired = rebootRequired,
                MessageAr = msg,
                Details = details
            };
        }
        catch (OperationCanceledException)
        {
            return new DriverInstallResult { Success = false, MessageAr = "تم إلغاء عملية تثبيت التعريفات." };
        }
        catch (Exception ex)
        {
            return new DriverInstallResult { Success = false, MessageAr = $"حدث خطأ أثناء تثبيت التعريفات: {ex.Message}" };
        }
    }

    // ==================== 2. عرض التعريفات المثبّتة ونسخها احتياطياً إلى ملف .wscdrv محمي ====================

    public async Task<(bool Success, List<DriverBackupEntry> Drivers, string MessageAr)> ListInstalledThirdPartyDriversAsync(
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return (false, [], "قراءة قائمة تعريفات الجهاز متاحة على نظام ويندوز فقط.");

        try
        {
            var enumRes = await ProcessRunner.RunWithArgumentListAsync(
                "pnputil.exe", ["/enum-drivers"], cancellationToken, timeoutMs: 60_000);

            if (!enumRes.Success && string.IsNullOrWhiteSpace(enumRes.StandardOutput))
            {
                return (false, [], $"تعذرت قراءة قائمة التعريفات من pnputil (رمز الخروج: {enumRes.ExitCode}).");
            }

            var metaMap = ParsePnpUtilEnumDrivers(enumRes.StandardOutput);
            var list = BuildInstalledDriverEntries(metaMap);
            return (true, list, $"تم تحميل {list.Count} تعريف مثبّت على جهازك. حدّد التعريفات التي تريد نسخها احتياطياً.");
        }
        catch (Exception ex)
        {
            return (false, [], $"حدث خطأ أثناء قراءة قائمة التعريفات: {ex.Message}");
        }
    }

    public static List<DriverBackupEntry> BuildInstalledDriverEntries(IReadOnlyDictionary<string, PnpDriverMeta> metaMap)
    {
        var seenPublished = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<DriverBackupEntry>();

        foreach (var meta in metaMap.Values)
        {
            if (string.IsNullOrWhiteSpace(meta.PublishedName) || !seenPublished.Add(meta.PublishedName))
                continue;

            var infFile = string.IsNullOrWhiteSpace(meta.OriginalName)
                ? meta.PublishedName
                : Path.GetFileName(meta.OriginalName);

            var displayName = !string.IsNullOrWhiteSpace(meta.Provider) && !string.IsNullOrWhiteSpace(meta.ClassName)
                ? $"{meta.Provider} — {meta.ClassName} ({infFile})"
                : (!string.IsNullOrWhiteSpace(meta.Provider) ? $"{meta.Provider} ({infFile})" : infFile);

            entries.Add(new DriverBackupEntry
            {
                PublishedName = meta.PublishedName,
                InfFileName = infFile,
                DisplayName = displayName,
                Provider = meta.Provider,
                ClassName = meta.ClassName,
                Version = meta.Version,
                Date = meta.Date
            });
        }

        return entries
            .OrderBy(e => e.ClassName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<DriverBackupResult> BackupDriversToProtectedFileAsync(
        string destinationFilePath,
        DriverBackupProtectionMode protectionMode,
        string? customPassword,
        IReadOnlyList<string>? selectedPublishedNames = null,
        IProgress<DriverOperationProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new DriverBackupResult { Success = false, MessageAr = "نسخ التعريفات احتياطياً متاح على نظام ويندوز فقط." };

        var tempExportDir = Path.Combine(Path.GetTempPath(), $"wsc_drv_export_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempExportDir);

        try
        {
            progress?.Report(new DriverOperationProgress { Percent = 8, StageAr = "جاري قراءة فهرس التعريفات المثبّتة على الجهاز..." });
            var enumRes = await ProcessRunner.RunWithArgumentListAsync(
                "pnputil.exe", ["/enum-drivers"], cancellationToken, timeoutMs: 60_000);
            var driverMetaMap = ParsePnpUtilEnumDrivers(enumRes.StandardOutput);

            var cleanSelected = selectedPublishedNames?
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (cleanSelected != null && cleanSelected.Count > 0)
            {
                for (int i = 0; i < cleanSelected.Count; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var pubName = cleanSelected[i];
                    int pct = 12 + (int)((i + 1) * 53.0 / cleanSelected.Count);
                    progress?.Report(new DriverOperationProgress
                    {
                        Percent = Math.Min(pct, 65),
                        StageAr = $"جاري تصدير التعريف ({i + 1} من {cleanSelected.Count}): {pubName}..."
                    });

                    await ProcessRunner.RunWithArgumentListAsync(
                        "pnputil.exe", ["/export-driver", pubName, tempExportDir], cancellationToken, timeoutMs: 60_000);
                }
            }
            else
            {
                progress?.Report(new DriverOperationProgress { Percent = 25, StageAr = "جاري تصدير جميع تعريفات الجهاز عبر pnputil (قد يستغرق دقيقة)..." });
                await ProcessRunner.RunWithArgumentListAsync(
                    "pnputil.exe", ["/export-driver", "*", tempExportDir], cancellationToken, timeoutMs: 300_000);
            }

            var exportedDirs = Directory.GetDirectories(tempExportDir);
            if (exportedDirs.Length == 0)
            {
                return new DriverBackupResult
                {
                    Success = false,
                    MessageAr = "لم يتم تصدير أي تعريفات من الجهاز. تأكد من تحديد تعريفات صالحة ومن تشغيل الأداة بصلاحيات المسؤول."
                };
            }

            progress?.Report(new DriverOperationProgress { Percent = 68, StageAr = $"تم تصدير {exportedDirs.Length} حزمة تعريف؛ جاري بناء الفهرس..." });
            var manifest = BuildManifestFromExportDirectory(tempExportDir, driverMetaMap, protectionMode);
            manifest.DeviceModel = await ReadDeviceModelSafeAsync(cancellationToken);
            manifest.OsVersion = Environment.OSVersion.VersionString;

            var protectDesc = protectionMode == DriverBackupProtectionMode.Auto
                ? "بالتشفير الآلي"
                : "بكلمة المرور المخصصة";
            progress?.Report(new DriverOperationProgress
            {
                Percent = 82,
                StageAr = $"جاري ضغط وتشفير {manifest.DriverCount} تعريف {protectDesc} في ملف واحد (.wscdrv)..."
            });

            await Task.Run(() =>
                DriverBackupCrypto.CreateProtectedArchive(
                    tempExportDir,
                    destinationFilePath,
                    manifest,
                    protectionMode,
                    customPassword), cancellationToken);

            var archiveSize = new FileInfo(destinationFilePath).Length;
            progress?.Report(new DriverOperationProgress { Percent = 100, StageAr = "اكتمل إنشاء النسخة الاحتياطية المحمية للتعريفات بنجاح." });

            return new DriverBackupResult
            {
                Success = true,
                OutputFilePath = destinationFilePath,
                ExportedDriverCount = manifest.DriverCount,
                ArchiveSizeBytes = archiveSize,
                ProtectionMode = protectionMode,
                MessageAr = $"تم نسخ {manifest.DriverCount} تعريف احتياطياً وحمايتها في ملف واحد ({ByteSizeFormatter.Format(archiveSize)}):\n{destinationFilePath}"
            };
        }
        catch (OperationCanceledException)
        {
            return new DriverBackupResult { Success = false, MessageAr = "تم إلغاء عملية النسخ الاحتياطي للتعريفات." };
        }
        catch (Exception ex)
        {
            return new DriverBackupResult { Success = false, MessageAr = $"حدث خطأ أثناء نسخ التعريفات احتياطياً: {ex.Message}" };
        }
        finally
        {
            TryDeleteDirectory(tempExportDir);
        }
    }

    // ==================== 3. معاينة واستعادة التعريفات (من .wscdrv أو مجلد عادي) ====================

    public static DriverBackupManifest InspectBackupSource(string sourcePath)
    {
        if (File.Exists(sourcePath))
            return DriverBackupCrypto.ReadManifest(sourcePath);

        if (Directory.Exists(sourcePath))
            return BuildManifestFromExportDirectory(sourcePath, new Dictionary<string, PnpDriverMeta>(StringComparer.OrdinalIgnoreCase), DriverBackupProtectionMode.Auto);

        throw new FileNotFoundException("مسار النسخة الاحتياطية المحدد غير موجود.", sourcePath);
    }

    public async Task<DriverRestoreResult> RestoreDriversAsync(
        string sourcePath,
        bool isProtectedArchive,
        string? customPassword,
        IReadOnlyList<DriverBackupEntry>? selectedDrivers,
        bool createRestorePoint,
        IProgress<DriverOperationProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new DriverRestoreResult { Success = false, MessageAr = "استعادة التعريفات متاحة على نظام ويندوز فقط." };

        var tempExtractDir = isProtectedArchive
            ? Path.Combine(Path.GetTempPath(), $"wsc_drv_restore_{Guid.NewGuid():N}")
            : string.Empty;

        try
        {
            if (createRestorePoint)
            {
                progress?.Report(new DriverOperationProgress { Percent = 5, StageAr = "جاري إنشاء نقطة استعادة للنظام قبل استعادة التعريفات..." });
                await ProcessRunner.RunPowerShellAsync(
                    "try { Checkpoint-Computer -Description 'WinSystemCare Driver Restore' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction SilentlyContinue } catch {}",
                    cancellationToken,
                    timeoutMs: 60_000);
            }

            string workingRoot;
            var selectedFolderSet = selectedDrivers != null && selectedDrivers.Count > 0
                ? new HashSet<string>(selectedDrivers.Select(d => d.FolderName).Where(f => !string.IsNullOrWhiteSpace(f)), StringComparer.OrdinalIgnoreCase)
                : null;

            if (isProtectedArchive)
            {
                progress?.Report(new DriverOperationProgress { Percent = 15, StageAr = "جاري التحقق من سلامة النسخة الاحتياطية وفك التشفير..." });
                var extract = await Task.Run(() =>
                    DriverBackupCrypto.ExtractProtectedArchive(sourcePath, tempExtractDir, customPassword, selectedFolderSet),
                    cancellationToken);

                if (!extract.Success)
                {
                    return new DriverRestoreResult { Success = false, MessageAr = extract.MessageAr };
                }

                workingRoot = tempExtractDir;
            }
            else
            {
                workingRoot = sourcePath;
            }

            // جمع ملفات .inf المطلوب تثبيتها
            var infFiles = new List<(string DisplayName, string InfPath)>();
            if (selectedDrivers != null && selectedDrivers.Count > 0)
            {
                foreach (var entry in selectedDrivers)
                {
                    var folderPath = Path.Combine(workingRoot, entry.FolderName);
                    var infPath = Path.Combine(folderPath, entry.InfFileName);
                    if (!File.Exists(infPath) && Directory.Exists(folderPath))
                    {
                        infPath = Directory.EnumerateFiles(folderPath, "*.inf", SearchOption.TopDirectoryOnly).FirstOrDefault() ?? string.Empty;
                    }
                    if (!string.IsNullOrWhiteSpace(infPath) && File.Exists(infPath))
                        infFiles.Add((string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.InfFileName : entry.DisplayName, infPath));
                }
            }
            else
            {
                foreach (var inf in Directory.EnumerateFiles(workingRoot, "*.inf", SearchOption.AllDirectories))
                {
                    infFiles.Add((Path.GetFileName(inf), inf));
                }
            }

            if (infFiles.Count == 0)
            {
                return new DriverRestoreResult
                {
                    Success = false,
                    MessageAr = "لم يتم العثور على أي ملفات تعريف (.inf) صالحة داخل النسخة الاحتياطية المحددة."
                };
            }

            var itemResults = new List<DriverRestoreItemResult>();
            int installed = 0;
            int failed = 0;
            bool requiresRestart = false;

            for (int i = 0; i < infFiles.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (name, infPath) = infFiles[i];
                int pct = 20 + (int)((i + 1) * 78.0 / infFiles.Count);
                progress?.Report(new DriverOperationProgress
                {
                    Percent = Math.Min(pct, 98),
                    StageAr = $"جاري استعادة وتثبيت التعريف ({i + 1} من {infFiles.Count}): {name}"
                });

                var res = await ProcessRunner.RunWithArgumentListAsync(
                    "pnputil.exe", ["/add-driver", infPath, "/install"], cancellationToken, timeoutMs: 120_000);

                // رمز 0 = نجح، 3010 = نجح ويحتاج إعادة تشغيل، 259 = لا يوجد جهاز مطابق أو التعريف الأحدث مثبت بالفعل
                bool ok = res.ExitCode == 0 || res.ExitCode == 3010 || res.ExitCode == 259;
                if (res.ExitCode == 3010)
                    requiresRestart = true;

                if (ok) installed++;
                else failed++;

                string msgAr = res.ExitCode switch
                {
                    0 => "تمت الاستعادة والتثبيت بنجاح.",
                    3010 => "تمت الاستعادة بنجاح (يتطلب إعادة تشغيل).",
                    259 => "التعريف مضاف للمخزن (التعريف الأحدث مثبت مسبقاً أو لا يوجد جهاز مطابق حالياً).",
                    _ => $"تعذرت الاستعادة (رمز {res.ExitCode})."
                };

                itemResults.Add(new DriverRestoreItemResult
                {
                    DisplayName = name,
                    InfPath = infPath,
                    Success = ok,
                    MessageAr = msgAr
                });
            }

            progress?.Report(new DriverOperationProgress { Percent = 100, StageAr = "اكتملت عملية استعادة التعريفات." });

            bool allOk = failed == 0;
            string summary = allOk
                ? (requiresRestart
                    ? $"تمت استعادة {installed} تعريف بنجاح. يرجى إعادة تشغيل الجهاز لتفعيل التعريفات."
                    : $"تمت استعادة {installed} تعريف بنجاح.")
                : $"تمت استعادة {installed} تعريف وتعذرت استعادة {failed} تعريف.";

            return new DriverRestoreResult
            {
                Success = allOk,
                HasWarnings = installed > 0 && failed > 0,
                InstalledCount = installed,
                FailedCount = failed,
                RequiresRestart = requiresRestart,
                MessageAr = summary,
                Items = itemResults
            };
        }
        catch (OperationCanceledException)
        {
            return new DriverRestoreResult { Success = false, MessageAr = "تم إلغاء عملية استعادة التعريفات." };
        }
        catch (Exception ex)
        {
            return new DriverRestoreResult { Success = false, MessageAr = $"حدث خطأ أثناء استعادة التعريفات: {ex.Message}" };
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(tempExtractDir))
                TryDeleteDirectory(tempExtractDir);
        }
    }

    // ==================== أدوات التحليل النقية (قابلة للاختبار الكامل على Linux وWindows) ====================

    public static List<WindowsUpdateDriverItem> ParseWindowsUpdateDriversJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        var trimmed = json.Trim();
        if (trimmed == "null" || trimmed == "[]")
            return [];

        try
        {
            if (trimmed.StartsWith('{'))
            {
                var single = JsonSerializer.Deserialize<WindowsUpdateDriverItem>(trimmed, JsonOptions);
                return single != null && !string.IsNullOrWhiteSpace(single.Title) ? [single] : [];
            }

            var list = JsonSerializer.Deserialize<List<WindowsUpdateDriverItem>>(trimmed, JsonOptions) ?? [];
            return list
                .Where(d => !string.IsNullOrWhiteSpace(d.Title))
                .OrderBy(d => d.IsOptional)
                .ThenBy(d => d.DriverClass, StringComparer.OrdinalIgnoreCase)
                .ThenBy(d => d.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public sealed class PnpDriverMeta
    {
        public string PublishedName { get; set; } = string.Empty;
        public string OriginalName { get; set; } = string.Empty;
        public string Provider { get; set; } = string.Empty;
        public string ClassName { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
    }

    public static Dictionary<string, PnpDriverMeta> ParsePnpUtilEnumDrivers(string? output)
    {
        var map = new Dictionary<string, PnpDriverMeta>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(output))
            return map;

        PnpDriverMeta? current = null;
        void Commit()
        {
            if (current == null) return;
            if (!string.IsNullOrWhiteSpace(current.OriginalName))
                map[Path.GetFileName(current.OriginalName)] = current;
            if (!string.IsNullOrWhiteSpace(current.PublishedName))
                map[Path.GetFileName(current.PublishedName)] = current;
        }

        foreach (var raw in output.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                Commit();
                current = null;
                continue;
            }

            int colon = line.IndexOf(':');
            if (colon <= 0) continue;

            var key = line[..colon].Trim();
            var val = line[(colon + 1)..].Trim();

            if (key.Equals("Published Name", StringComparison.OrdinalIgnoreCase))
            {
                Commit();
                current = new PnpDriverMeta { PublishedName = val };
            }
            else if (current != null)
            {
                if (key.Equals("Original Name", StringComparison.OrdinalIgnoreCase))
                    current.OriginalName = val;
                else if (key.Equals("Provider Name", StringComparison.OrdinalIgnoreCase))
                    current.Provider = val;
                else if (key.Equals("Class Name", StringComparison.OrdinalIgnoreCase))
                    current.ClassName = val;
                else if (key.Equals("Driver Version", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = val.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2)
                    {
                        current.Date = parts[0];
                        current.Version = parts[1];
                    }
                    else
                    {
                        current.Version = val;
                    }
                }
            }
        }

        Commit();
        return map;
    }

    public static DriverBackupManifest BuildManifestFromExportDirectory(
        string exportRootDirectory,
        IReadOnlyDictionary<string, PnpDriverMeta> pnpMetaMap,
        DriverBackupProtectionMode protectionMode)
    {
        var entries = new List<DriverBackupEntry>();
        long totalSize = 0;

        foreach (var dir in Directory.GetDirectories(exportRootDirectory))
        {
            var folderName = Path.GetFileName(dir);
            var infPath = Directory.EnumerateFiles(dir, "*.inf", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(infPath))
                continue;

            var infFile = Path.GetFileName(infPath);
            long dirSize = 0;
            try
            {
                foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                    dirSize += new FileInfo(f).Length;
            }
            catch { }
            totalSize += dirSize;

            pnpMetaMap.TryGetValue(infFile, out var meta);
            var provider = meta?.Provider ?? string.Empty;
            var className = meta?.ClassName ?? string.Empty;
            var version = meta?.Version ?? string.Empty;
            var date = meta?.Date ?? string.Empty;

            var displayName = !string.IsNullOrWhiteSpace(provider) && !string.IsNullOrWhiteSpace(className)
                ? $"{provider} — {className} ({infFile})"
                : (!string.IsNullOrWhiteSpace(provider) ? $"{provider} ({infFile})" : infFile);

            entries.Add(new DriverBackupEntry
            {
                FolderName = folderName,
                InfFileName = infFile,
                PublishedName = meta?.PublishedName ?? string.Empty,
                DisplayName = displayName,
                Provider = provider,
                ClassName = className,
                Version = version,
                Date = date,
                SizeBytes = dirSize
            });
        }

        entries = entries
            .OrderBy(e => e.ClassName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new DriverBackupManifest
        {
            FormatVersion = 1,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            ProtectionMode = protectionMode,
            DriverCount = entries.Count,
            UncompressedBytes = totalSize,
            Drivers = entries
        };
    }

    private static async Task<string> ReadDeviceModelSafeAsync(CancellationToken cancellationToken)
    {
        try
        {
            var res = await ProcessRunner.RunPowerShellAsync(
                "(Get-CimInstance Win32_ComputerSystem -ErrorAction SilentlyContinue).Model",
                cancellationToken,
                timeoutMs: 10_000);
            var model = res.StandardOutput.Trim();
            return string.IsNullOrWhiteSpace(model) ? Environment.MachineName : model;
        }
        catch
        {
            return Environment.MachineName;
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch { }
    }
}
