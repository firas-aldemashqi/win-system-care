using System.Text;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

public sealed class SchedulerService
{
    private readonly SettingsStore _settingsStore;
    private readonly ExecutionLogger _logger;
    private readonly StorageService _storageService;
    private readonly RamService _ramService;

    public SchedulerService(
        SettingsStore settingsStore,
        ExecutionLogger logger,
        StorageService storageService,
        RamService ramService)
    {
        _settingsStore = settingsStore;
        _logger = logger;
        _storageService = storageService;
        _ramService = ramService;
    }

    /// <summary>
    /// يبني سكربت PowerShell نظيف لتسجيل المهمة في Windows Task Scheduler بدقة كاملة.
    /// يدعم التشغيل للمستخدم الحالي (Interactive) أو على مستوى النظام بالكامل (NT AUTHORITY\SYSTEM).
    /// </summary>
    public static string BuildRegisterTaskPowerShellScript(
        ScheduledTaskRule rule,
        string executablePath,
        bool runAsSystem = false,
        string? dataDirectory = null)
    {
        var taskName = rule.GetWindowsTaskName().Replace("'", "''");
        var safeExe = executablePath.Replace("'", "''");
        var args = !string.IsNullOrWhiteSpace(dataDirectory)
            ? $"--run-task {rule.Id} --data-dir \"{dataDirectory.Replace("\"", "")}\""
            : $"--run-task {rule.Id}";
        var safeArgs = args.Replace("'", "''");
        var timeStr = $"{Math.Clamp(rule.Hour, 0, 23):00}:{Math.Clamp(rule.Minute, 0, 59):00}";

        var sb = new StringBuilder();
        sb.AppendLine($"$action = New-ScheduledTaskAction -Execute '{safeExe}' -Argument '{safeArgs}'");

        switch (rule.Frequency)
        {
            case ScheduleFrequency.Daily:
                sb.AppendLine($"$trigger = New-ScheduledTaskTrigger -Daily -At '{timeStr}'");
                break;

            case ScheduleFrequency.Weekly:
                var days = (rule.WeeklyDays.Count > 0 ? rule.WeeklyDays : [DayOfWeek.Friday])
                    .Select(d => d.ToString());
                sb.AppendLine($"$trigger = New-ScheduledTaskTrigger -Weekly -DaysOfWeek {string.Join(",", days)} -At '{timeStr}'");
                break;

            case ScheduleFrequency.Monthly:
                int dom = Math.Clamp(rule.DayOfMonth, 1, 28);
                sb.AppendLine($"$startBoundary = (Get-Date -Day {dom} -Hour {Math.Clamp(rule.Hour, 0, 23)} -Minute {Math.Clamp(rule.Minute, 0, 59)} -Second 0).ToString('yyyy-MM-ddTHH:mm:ss')");
                sb.AppendLine($"$trigger = New-ScheduledTaskTrigger -Once -At $startBoundary -RepetitionInterval (New-TimeSpan -Days 30) -RepetitionDuration (New-TimeSpan -Days 3650)");
                break;

            case ScheduleFrequency.EveryXHours:
                int hours = Math.Clamp(rule.IntervalHours, 1, 24);
                sb.AppendLine($"$trigger = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(2) -RepetitionInterval (New-TimeSpan -Hours {hours}) -RepetitionDuration (New-TimeSpan -Days 3650)");
                break;

            case ScheduleFrequency.OnLogon:
                sb.AppendLine(runAsSystem
                    ? "$trigger = New-ScheduledTaskTrigger -AtStartup"
                    : "$trigger = New-ScheduledTaskTrigger -AtLogOn");
                if (rule.LogonDelayMinutes > 0)
                {
                    sb.AppendLine($"$trigger.Delay = 'PT{Math.Clamp(rule.LogonDelayMinutes, 1, 60)}M'");
                }
                break;
        }

        var settingsFlags = new List<string> { "-StartWhenAvailable", "-ExecutionTimeLimit (New-TimeSpan -Hours 1)" };
        if (!rule.SkipOnBattery)
        {
            settingsFlags.Add("-AllowStartIfOnBatteries");
            settingsFlags.Add("-DontStopIfGoingOnBatteries");
        }
        if (rule.OnlyWhenIdle)
        {
            settingsFlags.Add("-RunOnlyIfIdle");
        }

        sb.AppendLine($"$settings = New-ScheduledTaskSettingsSet {string.Join(" ", settingsFlags)}");
        sb.AppendLine(runAsSystem
            ? "$principal = New-ScheduledTaskPrincipal -UserId 'NT AUTHORITY\\SYSTEM' -LogonType ServiceAccount -RunLevel Highest"
            : "$principal = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Highest");
        sb.AppendLine($"Register-ScheduledTask -TaskName '{taskName}' -TaskPath '\\WinSystemCare\\' -Action $action -Trigger $trigger -Settings $settings -Principal $principal -Force | Out-Null");

        if (!rule.IsEnabled)
        {
            sb.AppendLine($"Disable-ScheduledTask -TaskName '{taskName}' -TaskPath '\\WinSystemCare\\' | Out-Null");
        }

        return sb.ToString();
    }

    public async Task<OperationOutcome> SyncRuleToWindowsAsync(
        ScheduledTaskRule rule,
        string executablePath,
        bool runAsSystem = false,
        string? dataDirectory = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome
            {
                Success = true,
                MessageAr = $"تم حفظ قاعدة الجدولة ({rule.Name}) محلياً (التسجيل التلقائي يتم على ويندوز)."
            };
        }

        var effectiveDataDir = string.IsNullOrWhiteSpace(dataDirectory) ? _settingsStore.DataDirectory : dataDirectory;
        var script = BuildRegisterTaskPowerShellScript(rule, executablePath, runAsSystem, runAsSystem ? effectiveDataDir : null);
        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 30_000);
        return res.Success
            ? new OperationOutcome
            {
                Success = true,
                MessageAr = runAsSystem
                    ? $"تم حفظ وجدولة المهمة ({rule.Name}) على مستوى النظام (SYSTEM) بنجاح."
                    : $"تم حفظ وجدولة المهمة ({rule.Name}) في ويندوز بنجاح."
            }
            : new OperationOutcome { Success = false, MessageAr = $"تعذر جدولة المهمة ({rule.Name}) في ويندوز.", TechnicalDetails = res.StandardError };
    }

    public async Task<OperationOutcome> RemoveRuleFromWindowsAsync(
        ScheduledTaskRule rule,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome { Success = true, MessageAr = "تم حذف القاعدة محلياً." };
        }

        var taskName = rule.GetWindowsTaskName().Replace("'", "''");
        var script = $"Unregister-ScheduledTask -TaskName '{taskName}' -TaskPath '\\WinSystemCare\\' -Confirm:$false -ErrorAction SilentlyContinue";
        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 20_000);
        return res.Success
            ? new OperationOutcome { Success = true, MessageAr = $"تمت إزالة المهمة ({rule.Name}) من مجدول ويندوز." }
            : new OperationOutcome { Success = false, MessageAr = "تعذرت إزالة المهمة من مجدول ويندوز.", TechnicalDetails = res.StandardError };
    }

    public async Task<OperationOutcome> ConfigureStartWithWindowsAsync(
        bool enable,
        string executablePath,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = true, MessageAr = "تم حفظ خيار بدء التشغيل." };

        var safeExe = executablePath.Replace("'", "''");
        var script = enable
            ? $"$a = New-ScheduledTaskAction -Execute '{safeExe}' -Argument '--minimized'; " +
              "$t = New-ScheduledTaskTrigger -AtLogOn; " +
              "$p = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Highest; " +
              "$s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries; " +
              "Register-ScheduledTask -TaskName 'WinSystemCare_AutoStart' -TaskPath '\\WinSystemCare\\' -Action $a -Trigger $t -Principal $p -Settings $s -Force | Out-Null"
            : "Unregister-ScheduledTask -TaskName 'WinSystemCare_AutoStart' -TaskPath '\\WinSystemCare\\' -Confirm:$false -ErrorAction SilentlyContinue";

        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 20_000);
        return res.Success
            ? new OperationOutcome { Success = true, MessageAr = enable ? "تم تفعيل التشغيل التلقائي مع ويندوز." : "تم إيقاف التشغيل التلقائي مع ويندوز." }
            : new OperationOutcome { Success = false, MessageAr = "تعذر تحديث إعداد التشغيل التلقائي.", TechnicalDetails = res.StandardError };
    }

    public async Task<OperationOutcome> ExecuteRuleAsync(
        ScheduledTaskRule rule,
        AppSettings settings,
        string source = "المجدول التلقائي",
        CancellationToken cancellationToken = default)
    {
        var summaryParts = new List<string>();
        int attemptedSteps = 0;
        int failedSteps = 0;
        bool hasWarnings = false;

        try
        {
            // 1. مهام تنظيف التخزين
            var categories = _storageService.BuildDefaultCategories();
            foreach (var c in categories) c.IsSelected = false;

            if (rule.Actions.HasFlag(ScheduledActionFlags.CleanTempFiles))
            {
                SelectCategories(categories, StorageCategoryId.UserTemp, StorageCategoryId.WindowsTemp,
                    StorageCategoryId.WindowsErrorReports, StorageCategoryId.CrashDumps, StorageCategoryId.ThumbnailsCache);
            }
            if (rule.Actions.HasFlag(ScheduledActionFlags.CleanBrowserCaches))
            {
                SelectCategories(categories, StorageCategoryId.EdgeCache, StorageCategoryId.ChromeCache,
                    StorageCategoryId.FirefoxCache, StorageCategoryId.BraveCache);
            }
            if (rule.Actions.HasFlag(ScheduledActionFlags.CleanWindowsUpdateCache))
            {
                SelectCategories(categories, StorageCategoryId.WindowsUpdateCache, StorageCategoryId.DeliveryOptimization);
            }
            if (rule.Actions.HasFlag(ScheduledActionFlags.EmptyRecycleBin))
            {
                SelectCategories(categories, StorageCategoryId.RecycleBin);
            }

            if (categories.Any(c => c.IsSelected))
            {
                attemptedSteps++;
                var cleanRes = await _storageService.CleanCategoriesAsync(
                    categories, settings.ExcludedStorageFolders, cancellationToken: cancellationToken);
                if (cleanRes.Warnings.Count > 0)
                    hasWarnings = true;
                summaryParts.Add($"تنظيف التخزين: تم تحرير {ByteSizeFormatter.Format(cleanRes.FreedBytes)} ({cleanRes.DeletedFilesCount} ملف)");
            }

            // 2. مهام تحسين الرام
            if (rule.Actions.HasFlag(ScheduledActionFlags.OptimizeRamLight) ||
                rule.Actions.HasFlag(ScheduledActionFlags.OptimizeRamDeep))
            {
                attemptedSteps++;
                bool deep = rule.Actions.HasFlag(ScheduledActionFlags.OptimizeRamDeep);
                var ramRes = await _ramService.OptimizeRamAsync(new RamCleanOptions
                {
                    TrimWorkingSets = true,
                    PurgeLowPriorityStandbyList = !deep,
                    PurgeFullStandbyList = deep,
                    FlushSystemFileCache = deep
                }, settings.ExcludedRamProcesses, cancellationToken);

                if (ramRes.WarningsAr.Count > 0)
                    hasWarnings = true;
                summaryParts.Add($"تقليص الرام ({ramRes.TrimmedProcessCount} برنامج): من {ByteSizeFormatter.Format(ramRes.BeforeUsedBytes)} إلى {ByteSizeFormatter.Format(ramRes.AfterUsedBytes)} (أثر مؤقت)");
            }

            // 3. تحسين الأقراص
            if (rule.Actions.HasFlag(ScheduledActionFlags.OptimizeDrives))
            {
                attemptedSteps++;
                var drives = await _storageService.GetDrivesSummaryAsync(cancellationToken);
                int okDrives = 0;
                foreach (var drive in drives)
                {
                    var dRes = await _storageService.OptimizeDriveAsync(drive, cancellationToken);
                    if (dRes.Success) okDrives++;
                }
                if (drives.Count > 0 && okDrives == 0)
                    failedSteps++;
                else if (drives.Count > 0 && okDrives < drives.Count)
                    hasWarnings = true;
                summaryParts.Add($"تحسين الأقراص: {okDrives} من {drives.Count} قرص");
            }

            // 4. إنعاش اتصال الإنترنت
            if (rule.Actions.HasFlag(ScheduledActionFlags.FlushDns))
            {
                attemptedSteps++;
                var maint = new SystemMaintenanceService();
                var dnsRes = await maint.FlushDnsAsync(cancellationToken);
                if (!dnsRes.Success)
                    failedSteps++;
                summaryParts.Add(dnsRes.Success ? "إنعاش اتصال الإنترنت: تم بنجاح" : "إنعاش اتصال الإنترنت: تعذر");
            }

            var fullSummary = summaryParts.Count > 0
                ? string.Join(" | ", summaryParts)
                : "لم تكن هناك مهام محددة داخل القاعدة.";

            // الفشل الحقيقي يحدث فقط إذا فشلت جميع الخطوات المنفذة (أما التحذيرات البسيطة فتُسجّل كملاحظة دون إرجاع رمز فشل 1 لمجدول ويندوز)
            bool hardFailure = attemptedSteps > 0 && failedSteps >= attemptedSteps;
            bool anyIssue = hardFailure || failedSteps > 0 || hasWarnings;

            rule.LastRunAt = DateTime.Now;
            rule.LastRunSummaryAr = fullSummary;
            _settingsStore.Save(settings);
            _logger.Append(source, $"تنفيذ الجدول: {rule.Name}", !anyIssue, fullSummary);

            return new OperationOutcome
            {
                Success = !hardFailure,
                HasWarnings = !hardFailure && anyIssue,
                MessageAr = !anyIssue
                    ? $"تم تنفيذ المهمة ({rule.Name}): {fullSummary}"
                    : hardFailure
                        ? $"تعذر تنفيذ المهمة ({rule.Name}): {fullSummary}"
                        : $"اكتمل تنفيذ المهمة ({rule.Name}) مع بعض الملاحظات: {fullSummary}"
            };
        }
        catch (Exception ex)
        {
            _logger.Append(source, $"تنفيذ الجدول: {rule.Name}", false, $"فشل التنفيذ: {ex.Message}");
            return new OperationOutcome
            {
                Success = false,
                MessageAr = $"حدث خطأ أثناء تنفيذ المهمة ({rule.Name}).",
                TechnicalDetails = ex.Message
            };
        }
    }

    private static void SelectCategories(List<StorageCategoryItem> categories, params StorageCategoryId[] ids)
    {
        foreach (var cat in categories.Where(c => ids.Contains(c.Id)))
        {
            cat.IsSelected = true;
        }
    }
}
