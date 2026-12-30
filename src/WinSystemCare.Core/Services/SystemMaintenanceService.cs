using System.Diagnostics;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

public sealed class SystemMaintenanceService
{
    public async Task<OperationOutcome> FlushDnsAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = true, MessageAr = "تنظيف DNS متاح على ويندوز فقط." };

        var res = await ProcessRunner.RunAsync("ipconfig.exe", "/flushdns", cancellationToken, timeoutMs: 30_000);
        return res.Success
            ? new OperationOutcome { Success = true, MessageAr = "تم تنظيف ذاكرة التخزين المؤقت لـ DNS بنجاح.", TechnicalDetails = res.StandardOutput }
            : new OperationOutcome { Success = false, MessageAr = "تعذر تنظيف ذاكرة DNS.", TechnicalDetails = res.StandardError };
    }

    public async Task<OperationOutcome> ResetNetworkWinsockAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "إعادة ضبط الشبكة متاحة على ويندوز فقط." };

        var r1 = await ProcessRunner.RunAsync("netsh.exe", "winsock reset", cancellationToken, timeoutMs: 45_000);
        var r2 = await ProcessRunner.RunAsync("netsh.exe", "int ip reset", cancellationToken, timeoutMs: 45_000);
        await ProcessRunner.RunAsync("ipconfig.exe", "/flushdns", cancellationToken, timeoutMs: 20_000);

        bool ok = r1.Success || r2.Success;
        return new OperationOutcome
        {
            Success = ok,
            MessageAr = ok
                ? "تمت إعادة ضبط مقابس الشبكة وبروتوكول TCP/IP بنجاح. يُنصح بإعادة تشغيل الجهاز لتطبيق التغييرات بالكامل."
                : "تعذرت إعادة ضبط إعدادات الشبكة.",
            TechnicalDetails = $"{r1.StandardOutput}\n{r2.StandardOutput}\n{r1.StandardError}"
        };
    }

    public async Task<OperationOutcome> RunSfcScanAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "فحص ملفات النظام متاح على ويندوز فقط." };

        var res = await ProcessRunner.RunAsync("sfc.exe", "/scannow", cancellationToken, timeoutMs: 900_000);
        var cleanOutput = CleanNullChars(res.StandardOutput);
        return new OperationOutcome
        {
            Success = res.Success,
            MessageAr = res.Success
                ? "اكتمل فحص وإصلاح ملفات النظام (SFC /scannow) بنجاح."
                : $"انتهى فحص ملفات النظام برمز خروج ({res.ExitCode}). راجع تفاصيل التقرير أدناه.",
            TechnicalDetails = string.IsNullOrWhiteSpace(cleanOutput) ? res.StandardError : cleanOutput
        };
    }

    public async Task<OperationOutcome> RunDismRestoreHealthAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "أداة DISM متاحة على ويندوز فقط." };

        var res = await ProcessRunner.RunAsync(
            "dism.exe",
            "/Online /Cleanup-Image /RestoreHealth",
            cancellationToken,
            timeoutMs: 1_200_000);

        return new OperationOutcome
        {
            Success = res.Success,
            MessageAr = res.Success
                ? "اكتمل إصلاح صورة نظام ويندوز (DISM RestoreHealth) بنجاح."
                : $"انتهت أداة DISM برمز خروج ({res.ExitCode}). راجع التفاصيل أدناه.",
            TechnicalDetails = string.IsNullOrWhiteSpace(res.StandardOutput) ? res.StandardError : res.StandardOutput
        };
    }

    public async Task<OperationOutcome> RestartExplorerAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "إنعاش مستكشف ويندوز متاح على ويندوز فقط." };

        try
        {
            foreach (var proc in Process.GetProcessesByName("explorer"))
            {
                try { proc.Kill(); } catch { }
                finally { proc.Dispose(); }
            }

            await Task.Delay(800, cancellationToken);
            if (Process.GetProcessesByName("explorer").Length == 0)
            {
                Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
            }

            return new OperationOutcome { Success = true, MessageAr = "تمت إعادة تشغيل مستكشف ويندوز (سطح المكتب وشريط المهام) بنجاح." };
        }
        catch (Exception ex)
        {
            return new OperationOutcome { Success = false, MessageAr = "تعذرت إعادة تشغيل مستكشف ويندوز.", TechnicalDetails = ex.Message };
        }
    }

    public async Task<OperationOutcome> RestartWindowsAudioAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "إعادة تشغيل خدمة الصوت متاحة على ويندوز فقط." };

        // نعيد تشغيل Audiosrv فوراً بحيث يعود الصوت خلال ثانية واحدة
        const string script = "Restart-Service -Name 'Audiosrv' -Force -ErrorAction Stop";
        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 30_000);
        return res.Success
            ? new OperationOutcome { Success = true, MessageAr = "تمت إعادة تشغيل خدمة الصوت في ويندوز بنجاح." }
            : new OperationOutcome { Success = false, MessageAr = "تعذرت إعادة تشغيل خدمة الصوت.", TechnicalDetails = res.StandardError };
    }

    public async Task<OperationOutcome> RunQuickComprehensiveMaintenanceAsync(
        StorageService storageService,
        RamService ramService,
        AppSettings settings,
        ExecutionLogger logger,
        CancellationToken cancellationToken = default)
    {
        var parts = new List<string>();

        // 1. تنظيف الملفات المؤقتة الآمنة فقط
        var categories = storageService.BuildDefaultCategories();
        foreach (var cat in categories)
        {
            cat.IsSelected = cat.Id is StorageCategoryId.UserTemp or StorageCategoryId.WindowsTemp
                or StorageCategoryId.WindowsErrorReports or StorageCategoryId.CrashDumps
                or StorageCategoryId.ThumbnailsCache;
        }
        var storageRes = await storageService.CleanCategoriesAsync(categories, settings.ExcludedStorageFolders, cancellationToken: cancellationToken);
        parts.Add($"تنظيف التخزين: حُرر {ByteSizeFormatter.Format(storageRes.FreedBytes)} ({storageRes.DeletedFilesCount} ملف)");

        // 2. تحسين الرام السريع والآمن
        var ramRes = await ramService.OptimizeRamAsync(new RamCleanOptions
        {
            TrimWorkingSets = true,
            PurgeLowPriorityStandbyList = true
        }, settings.ExcludedRamProcesses, cancellationToken);
        parts.Add($"تحسين الرام: حُرر {ByteSizeFormatter.Format(ramRes.FreedBytes)}");

        // 3. تنظيف ذاكرة DNS
        var dnsRes = await FlushDnsAsync(cancellationToken);
        parts.Add(dnsRes.Success ? "تنظيف DNS: تم بنجاح" : "تنظيف DNS: تعذر");

        var summary = string.Join(" | ", parts);
        logger.Append("صيانة سريعة شاملة", "صيانة سريعة شاملة بضغطة واحدة", true, summary);

        return new OperationOutcome
        {
            Success = true,
            MessageAr = $"اكتملت الصيانة السريعة الشاملة: {summary}."
        };
    }

    private static string CleanNullChars(string input) => input.Replace("\0", string.Empty).Trim();
}
