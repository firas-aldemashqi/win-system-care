using System.Text;
using System.Text.Json;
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
    /// يدعم التشغيل للمستخدم الحالي (Interactive) أو على مستوى النظام بالكامل (NT AUTHORITY\SYSTEM)،
    /// مع تقسيم ذكي للعمليات التي تتطلب تسجيل الدخول (مثل المتصفحات وسلة المحذوفات) إلى مهمة مكمّلة فور تسجيل الدخول.
    /// </summary>
    public static string BuildRegisterTaskPowerShellScript(
        ScheduledTaskRule rule,
        string executablePath,
        bool runAsSystem = false,
        string? dataDirectory = null,
        ScheduledActionScopeFilter scopeFilter = ScheduledActionScopeFilter.All,
        string? overrideTaskName = null,
        bool forceAtLogonTrigger = false)
    {
        var taskName = (overrideTaskName ?? rule.GetWindowsTaskName()).Replace("'", "''");
        var safeExe = executablePath.Replace("'", "''");

        var argsBuilder = new StringBuilder($"--run-task {rule.Id}");
        if (scopeFilter == ScheduledActionScopeFilter.SystemOnly)
            argsBuilder.Append(" --actions-scope system-only");
        else if (scopeFilter == ScheduledActionScopeFilter.UserOnly)
            argsBuilder.Append(" --actions-scope user-only");

        if (!string.IsNullOrWhiteSpace(dataDirectory))
            argsBuilder.Append($" --data-dir \"{dataDirectory.Replace("\"", "")}\"");

        var safeArgs = argsBuilder.ToString().Replace("'", "''");
        var timeStr = $"{Math.Clamp(rule.Hour, 0, 23):00}:{Math.Clamp(rule.Minute, 0, 59):00}";

        var sb = new StringBuilder();
        sb.AppendLine($"$action = New-ScheduledTaskAction -Execute '{safeExe}' -Argument '{safeArgs}'");

        if (forceAtLogonTrigger)
        {
            sb.AppendLine("$trigger = New-ScheduledTaskTrigger -AtLogOn");
            if (rule.LogonDelayMinutes > 0)
            {
                sb.AppendLine($"$trigger.Delay = 'PT{Math.Clamp(rule.LogonDelayMinutes, 1, 60)}M'");
            }
        }
        else
        {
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
                    sb.AppendLine("$trigger = New-ScheduledTaskTrigger -Once -At $startBoundary -RepetitionInterval (New-TimeSpan -Days 30) -RepetitionDuration (New-TimeSpan -Days 3650)");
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

                default:
                    sb.AppendLine("$trigger = New-ScheduledTaskTrigger -AtLogOn");
                    break;
            }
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

        if (!rule.IsActiveNow)
        {
            sb.AppendLine($"Disable-ScheduledTask -TaskName '{taskName}' -TaskPath '\\WinSystemCare\\' | Out-Null");
        }

        return sb.ToString();
    }

    public Task<OperationOutcome> SyncRuleToWindowsAsync(
        ScheduledTaskRule rule,
        string executablePath,
        string? dataDirectory = null,
        CancellationToken cancellationToken = default)
    {
        return SyncRuleToWindowsAsync(rule, executablePath, rule.RunAsSystem, dataDirectory, cancellationToken);
    }

    public async Task<OperationOutcome> SyncRuleToWindowsAsync(
        ScheduledTaskRule rule,
        string executablePath,
        bool runAsSystem,
        string? dataDirectory = null,
        CancellationToken cancellationToken = default)
    {
        if (!rule.IsWindowsScheduledTask)
        {
            // مهام الرام التلقائي والاختصار العالمي تعمل داخل عملية الخلفية النشطة؛ ننظف أي مهمة مجدول قديمة إن وُجدت
            await RemoveRuleFromWindowsAsync(rule, cancellationToken);
            return new OperationOutcome
            {
                Success = true,
                MessageAr = $"تم حفظ المهمة التلقائية ({rule.Name}) وتفعيلها في الخلفية."
            };
        }

        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome
            {
                Success = true,
                MessageAr = $"تم حفظ قاعدة الجدولة ({rule.Name}) محلياً (التسجيل التلقائي يتم على ويندوز)."
            };
        }

        var effectiveDataDir = string.IsNullOrWhiteSpace(dataDirectory) ? _settingsStore.DataDirectory : dataDirectory;
        var postLogonName = rule.GetWindowsPostLogonTaskName().Replace("'", "''");
        var mainName = rule.GetWindowsTaskName().Replace("'", "''");

        if (runAsSystem && rule.GetUserSessionOnlyActions() != ScheduledActionFlags.None)
        {
            var sb = new StringBuilder();
            bool hasSystemActions = rule.GetSystemLevelActions() != ScheduledActionFlags.None;
            if (hasSystemActions)
            {
                sb.AppendLine(BuildRegisterTaskPowerShellScript(
                    rule,
                    executablePath,
                    runAsSystem: true,
                    dataDirectory: effectiveDataDir,
                    scopeFilter: ScheduledActionScopeFilter.SystemOnly));
            }
            else
            {
                sb.AppendLine($"Unregister-ScheduledTask -TaskName '{mainName}' -TaskPath '\\WinSystemCare\\' -Confirm:$false -ErrorAction SilentlyContinue");
            }

            // العمليات المرتبطة بجلسة المستخدم (المتصفحات / سلة المحذوفات) تبقى محفوظة لتُنفَّذ تلقائياً فور تسجيل الدخول
            sb.AppendLine(BuildRegisterTaskPowerShellScript(
                rule,
                executablePath,
                runAsSystem: false,
                dataDirectory: null,
                scopeFilter: ScheduledActionScopeFilter.UserOnly,
                overrideTaskName: rule.GetWindowsPostLogonTaskName(),
                forceAtLogonTrigger: true));

            var splitRes = await ProcessRunner.RunPowerShellAsync(sb.ToString(), cancellationToken, timeoutMs: 30_000);
            return splitRes.Success
                ? new OperationOutcome
                {
                    Success = true,
                    MessageAr = $"تمت جدولة ({rule.Name}): عمليات النظام العام على مستوى SYSTEM، وعمليات حساب المستخدم فور تسجيل الدخول."
                }
                : new OperationOutcome { Success = false, MessageAr = $"تعذر جدولة المهمة ({rule.Name}) في ويندوز.", TechnicalDetails = splitRes.StandardError };
        }

        var script = new StringBuilder();
        script.AppendLine(BuildRegisterTaskPowerShellScript(
            rule,
            executablePath,
            runAsSystem: runAsSystem,
            dataDirectory: runAsSystem ? effectiveDataDir : null,
            scopeFilter: ScheduledActionScopeFilter.All));
        script.AppendLine($"Unregister-ScheduledTask -TaskName '{postLogonName}' -TaskPath '\\WinSystemCare\\' -Confirm:$false -ErrorAction SilentlyContinue");

        var res = await ProcessRunner.RunPowerShellAsync(script.ToString(), cancellationToken, timeoutMs: 30_000);
        return res.Success
            ? new OperationOutcome
            {
                Success = true,
                MessageAr = runAsSystem
                    ? $"تم حفظ وجدولة المهمة ({rule.Name}) على مستوى النظام (SYSTEM) بنجاح."
                    : $"تم حفظ وجدولة المهمة ({rule.Name}) للمستخدم الحالي في ويندوز بنجاح."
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
        var postLogonName = rule.GetWindowsPostLogonTaskName().Replace("'", "''");
        var script =
            $"Unregister-ScheduledTask -TaskName '{taskName}' -TaskPath '\\WinSystemCare\\' -Confirm:$false -ErrorAction SilentlyContinue; " +
            $"Unregister-ScheduledTask -TaskName '{postLogonName}' -TaskPath '\\WinSystemCare\\' -Confirm:$false -ErrorAction SilentlyContinue";
        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 20_000);
        return res.Success
            ? new OperationOutcome { Success = true, MessageAr = $"تمت إزالة المهمة ({rule.Name}) من مجدول ويندوز." }
            : new OperationOutcome { Success = false, MessageAr = "تعذرت إزالة المهمة من مجدول ويندوز.", TechnicalDetails = res.StandardError };
    }

    /// <summary>
    /// يزامن مهمة بدء التشغيل الخلفية (WinSystemCare_AutoStart) تلقائياً:
    /// تُسجَّل فقط عند وجود مهمة مجدولة/تلقائية مفعّلة أو ميزة نشطة في الخلفية، وتُحذف تلقائياً عند عدم وجود أي منهما.
    /// </summary>
    public Task<OperationOutcome> SyncBackgroundTrayAutoStartAsync(
        AppSettings settings,
        string executablePath,
        CancellationToken cancellationToken = default)
    {
        bool needsBackgroundTray = settings.ScheduledRules.Any(r => r.IsEnabled) || settings.HasAnyActiveBackgroundFeature;
        return ConfigureStartWithWindowsAsync(needsBackgroundTray, executablePath, cancellationToken);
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

    public Task<OperationOutcome> ExecuteRuleAsync(
        ScheduledTaskRule rule,
        AppSettings settings,
        string source = "المجدول التلقائي",
        CancellationToken cancellationToken = default)
    {
        return ExecuteRuleAsync(rule, settings, source, ScheduledActionScopeFilter.All, cancellationToken);
    }

    public async Task<OperationOutcome> ExecuteRuleAsync(
        ScheduledTaskRule rule,
        AppSettings settings,
        string source,
        ScheduledActionScopeFilter scopeFilter,
        CancellationToken cancellationToken = default)
    {
        var effectiveActions = scopeFilter switch
        {
            ScheduledActionScopeFilter.SystemOnly => rule.GetSystemLevelActions(),
            ScheduledActionScopeFilter.UserOnly => rule.GetUserSessionOnlyActions(),
            _ => rule.Actions
        };

        var summaryParts = new List<string>();
        int attemptedSteps = 0;
        int failedSteps = 0;
        bool hasWarnings = false;

        try
        {
            // 1. مهام تنظيف التخزين
            var categories = _storageService.BuildDefaultCategories();
            foreach (var c in categories) c.IsSelected = false;

            if (effectiveActions.HasFlag(ScheduledActionFlags.CleanTempFiles))
            {
                SelectCategories(categories, StorageCategoryId.UserTemp, StorageCategoryId.WindowsTemp,
                    StorageCategoryId.WindowsErrorReports, StorageCategoryId.CrashDumps, StorageCategoryId.ThumbnailsCache);
            }
            if (effectiveActions.HasFlag(ScheduledActionFlags.CleanBrowserCaches))
            {
                SelectCategories(categories, StorageCategoryId.EdgeCache, StorageCategoryId.ChromeCache,
                    StorageCategoryId.FirefoxCache, StorageCategoryId.BraveCache);
            }
            if (effectiveActions.HasFlag(ScheduledActionFlags.CleanWindowsUpdateCache))
            {
                SelectCategories(categories, StorageCategoryId.WindowsUpdateCache, StorageCategoryId.DeliveryOptimization);
            }
            if (effectiveActions.HasFlag(ScheduledActionFlags.EmptyRecycleBin))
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
            if (effectiveActions.HasFlag(ScheduledActionFlags.OptimizeRamLight) ||
                effectiveActions.HasFlag(ScheduledActionFlags.OptimizeRamDeep))
            {
                attemptedSteps++;
                bool deep = effectiveActions.HasFlag(ScheduledActionFlags.OptimizeRamDeep);
                var ramExclusions = rule.UseCustomRamExclusions
                    ? rule.CustomRamExclusions
                    : (settings.UseRamExclusionsInManualClean ? settings.ExcludedRamProcesses : []);
                var ramRes = await _ramService.OptimizeRamAsync(new RamCleanOptions
                {
                    TrimWorkingSets = true,
                    PurgeLowPriorityStandbyList = !deep,
                    PurgeFullStandbyList = deep,
                    FlushSystemFileCache = deep
                }, ramExclusions, cancellationToken);

                if (ramRes.WarningsAr.Count > 0)
                    hasWarnings = true;
                summaryParts.Add($"تقليص الرام ({ramRes.TrimmedProcessCount} برنامج): من {ByteSizeFormatter.Format(ramRes.BeforeUsedBytes)} إلى {ByteSizeFormatter.Format(ramRes.AfterUsedBytes)} (أثر مؤقت)");
            }

            // 3. تحسين الأقراص
            if (effectiveActions.HasFlag(ScheduledActionFlags.OptimizeDrives))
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
            if (effectiveActions.HasFlag(ScheduledActionFlags.FlushDns))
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

            bool hardFailure = attemptedSteps > 0 && failedSteps >= attemptedSteps;
            bool anyIssue = hardFailure || failedSteps > 0 || hasWarnings;

            rule.LastRunAt = DateTime.Now;
            rule.LastRunSummaryAr = fullSummary;
            _settingsStore.Save(settings);
            _logger.Append(source, $"تنفيذ المهمة: {rule.Name}", !anyIssue, fullSummary);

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
            _logger.Append(source, $"تنفيذ المهمة: {rule.Name}", false, $"فشل التنفيذ: {ex.Message}");
            return new OperationOutcome
            {
                Success = false,
                MessageAr = $"حدث خطأ أثناء تنفيذ المهمة ({rule.Name}).",
                TechnicalDetails = ex.Message
            };
        }
    }

    private static readonly JsonSerializerOptions TasksExportJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// يصدّر مهمة أو عدة مهام مجدولة إلى ملف بامتداد .wsctasks حصراً.
    /// </summary>
    public static void ExportRulesToFile(IEnumerable<ScheduledTaskRule> rules, string targetFilePath)
    {
        var list = rules.ToList();
        if (list.Count == 0)
            throw new InvalidOperationException("لا توجد مهام محددة لتصديرها.");

        var normalizedPath = targetFilePath.EndsWith(ScheduledTaskRule.ExportFileExtension, StringComparison.OrdinalIgnoreCase)
            ? targetFilePath
            : targetFilePath + ScheduledTaskRule.ExportFileExtension;

        var dir = Path.GetDirectoryName(normalizedPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        var package = new ScheduledTasksExportPackage
        {
            FormatVersion = 1,
            ExportedAtUtc = DateTime.UtcNow,
            Tasks = list
        };

        var json = JsonSerializer.Serialize(package, TasksExportJsonOptions);
        File.WriteAllText(normalizedPath, json, Encoding.UTF8);
    }

    /// <summary>
    /// يستورد المهام المجدولة من ملف بامتداد .wsctasks حصراً مع التحقق من سلامة البنية.
    /// </summary>
    public static List<ScheduledTaskRule> ImportRulesFromFile(string sourceFilePath)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
            throw new FileNotFoundException("ملف المهام المجدولة غير موجود.", sourceFilePath);

        if (!sourceFilePath.EndsWith(ScheduledTaskRule.ExportFileExtension, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"صيغة الملف غير مدعومة؛ يجب اختيار ملف بامتداد {ScheduledTaskRule.ExportFileExtension} فقط.");

        var json = File.ReadAllText(sourceFilePath, Encoding.UTF8);
        var package = JsonSerializer.Deserialize<ScheduledTasksExportPackage>(json, TasksExportJsonOptions);
        if (package == null || package.Tasks.Count == 0)
            throw new InvalidDataException("ملف المهام المجدولة فارغ أو غير صالح.");

        return package.Tasks
            .Where(t => !string.IsNullOrWhiteSpace(t.Name) && t.Actions != ScheduledActionFlags.None)
            .ToList();
    }

    private static void SelectCategories(List<StorageCategoryItem> categories, params StorageCategoryId[] ids)
    {
        foreach (var cat in categories.Where(c => ids.Contains(c.Id)))
        {
            cat.IsSelected = true;
        }
    }
}
