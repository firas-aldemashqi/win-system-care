namespace WinSystemCare.Core.Models;

public enum ScheduleFrequency
{
    Daily = 0,
    Weekly = 1,
    Monthly = 2,
    EveryXHours = 3,
    OnLogon = 4,
    OnRamThreshold = 5,
    OnGlobalHotkey = 6
}

public enum ScheduledActionScopeFilter
{
    All = 0,
    SystemOnly = 1,
    UserOnly = 2
}

[Flags]
public enum ScheduledActionFlags
{
    None = 0,
    CleanTempFiles = 1 << 0,
    CleanBrowserCaches = 1 << 1,
    CleanWindowsUpdateCache = 1 << 2,
    EmptyRecycleBin = 1 << 3,
    OptimizeRamLight = 1 << 4,
    OptimizeRamDeep = 1 << 5,
    OptimizeDrives = 1 << 6,
    FlushDns = 1 << 7,
    CloseHungOrOpenApp = 1 << 8
}

public sealed class ScheduledTasksExportPackage
{
    public int FormatVersion { get; set; } = 1;
    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;
    public List<ScheduledTaskRule> Tasks { get; set; } = [];
}

public sealed class ScheduledTaskRule
{
    public const string ExportFileExtension = ".wsctasks";

    /// <summary>
    /// العمليات المرتبطة بجلسة المستخدم الحالي والتي لا يمكن تنفيذها بشكل موثوق قبل تسجيل الدخول (مثل متصفحات المستخدم وسلة محذوفاته).
    /// </summary>
    public const ScheduledActionFlags UserSessionOnlyActionsMask =
        ScheduledActionFlags.CleanBrowserCaches | ScheduledActionFlags.EmptyRecycleBin | ScheduledActionFlags.CloseHungOrOpenApp;

    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public bool IsPaused { get; set; } = false;
    public bool IsActiveNow => IsEnabled && !IsPaused;
    public string GetStatusSummaryAr() => !IsEnabled ? "متوقفة" : (IsPaused ? "معلّقة مؤقتاً" : "مفعّلة");
    public ScheduledActionFlags Actions { get; set; } = ScheduledActionFlags.CleanTempFiles | ScheduledActionFlags.OptimizeRamLight;
    public ScheduleFrequency Frequency { get; set; } = ScheduleFrequency.Daily;
    public int Hour { get; set; } = 21;
    public int Minute { get; set; } = 0;
    public List<DayOfWeek> WeeklyDays { get; set; } = [DayOfWeek.Friday];
    public int DayOfMonth { get; set; } = 1;
    public int IntervalHours { get; set; } = 4;
    public int LogonDelayMinutes { get; set; } = 3;

    // نطاق التشغيل لكل مهمة على حدة (مستوى النظام SYSTEM مقابل المستخدم الحالي)
    public bool RunAsSystem { get; set; } = false;

    // إعدادات مشغّل نسبة الرام (OnRamThreshold)
    public int RamThresholdPercent { get; set; } = 82;
    public int RamCooldownMinutes { get; set; } = 15;
    public bool NotifyViaScreenReader { get; set; } = false;

    // استثناء برامج معينة من تحسين الرام داخل هذه المهمة
    public bool UseCustomRamExclusions { get; set; } = false;
    public List<string> CustomRamExclusions { get; set; } = [];

    // إعدادات الاختصار العالمي المستقل (يعمل مع أي جدول زمني أو بدونه)
    public bool HasGlobalHotkey { get; set; } = false;
    public bool HotkeyCtrl { get; set; } = true;
    public bool HotkeyAlt { get; set; } = true;
    public bool HotkeyShift { get; set; } = false;
    public string HotkeyKey { get; set; } = "M";

    public bool HasEffectiveGlobalHotkey => HasGlobalHotkey || Frequency == ScheduleFrequency.OnGlobalHotkey;

    public bool SkipOnBattery { get; set; } = true;
    public bool OnlyWhenIdle { get; set; } = false;
    public bool NotifyOnCompletion { get; set; } = true;
    public DateTime? LastRunAt { get; set; }
    public string? LastRunSummaryAr { get; set; }

    public bool IsWindowsScheduledTask => Frequency is not (ScheduleFrequency.OnRamThreshold or ScheduleFrequency.OnGlobalHotkey);

    public bool RequiresInteractiveSession => Frequency is ScheduleFrequency.OnRamThreshold or ScheduleFrequency.OnGlobalHotkey;

    public ScheduledActionFlags GetSystemLevelActions() => Actions & ~UserSessionOnlyActionsMask;

    public ScheduledActionFlags GetUserSessionOnlyActions() => Actions & UserSessionOnlyActionsMask;

    /// <summary>
    /// يعيد true إذا كانت المهمة مضبوطة على مستوى النظام (SYSTEM) وتحتوي على عمليات
    /// لا تعمل إلا بعد تسجيل الدخول، فتُؤجَّل تلك العمليات لتُنفَّذ فور تسجيل الدخول.
    /// </summary>
    public bool HasDeferredPostLogonActions =>
        RunAsSystem && IsWindowsScheduledTask && GetUserSessionOnlyActions() != ScheduledActionFlags.None;

    public string GetWindowsTaskName() => $"WinSystemCare_Task_{Id}";

    public string GetWindowsPostLogonTaskName() => $"WinSystemCare_Task_{Id}_PostLogon";

    public string GetHotkeyDisplayText()
    {
        var parts = new List<string>(4);
        if (HotkeyCtrl) parts.Add("Ctrl");
        if (HotkeyAlt) parts.Add("Alt");
        if (HotkeyShift) parts.Add("Shift");
        parts.Add(string.IsNullOrWhiteSpace(HotkeyKey) ? "M" : HotkeyKey.Trim().ToUpperInvariant());
        return string.Join("+", parts);
    }

    public string GetScopeSummaryAr()
    {
        if (RequiresInteractiveSession)
            return "المستخدم الحالي (في الخلفية)";

        if (!RunAsSystem)
            return "المستخدم الحالي";

        return HasDeferredPostLogonActions
            ? "النظام (SYSTEM) + مكمّل بعد الدخول"
            : "مستوى النظام (SYSTEM)";
    }

    public string GetFrequencySummaryAr()
    {
        var baseText = Frequency switch
        {
            ScheduleFrequency.Daily => $"يومياً الساعة {Hour:00}:{Minute:00}",
            ScheduleFrequency.Weekly => $"أسبوعياً ({string.Join("، ", WeeklyDays.Select(DayToArabic))}) الساعة {Hour:00}:{Minute:00}",
            ScheduleFrequency.Monthly => $"شهرياً يوم {DayOfMonth} الساعة {Hour:00}:{Minute:00}",
            ScheduleFrequency.EveryXHours => $"كل {Math.Max(1, IntervalHours)} ساعات",
            ScheduleFrequency.OnLogon => RunAsSystem
                ? $"عند إقلاع النظام (بعد {Math.Max(0, LogonDelayMinutes)} دقائق)"
                : $"عند تسجيل الدخول (بعد {Math.Max(0, LogonDelayMinutes)} دقائق)",
            ScheduleFrequency.OnRamThreshold => $"عند تجاوز الرام {Math.Clamp(RamThresholdPercent, 50, 98)}% (مهلة {Math.Max(5, RamCooldownMinutes)} د)",
            ScheduleFrequency.OnGlobalHotkey => HasEffectiveGlobalHotkey
                ? $"بالاختصار فقط ({GetHotkeyDisplayText()})"
                : "بدون جدول زمني (يدوي فقط)",
            _ => "غير محدد"
        };

        if (Frequency != ScheduleFrequency.OnGlobalHotkey && HasEffectiveGlobalHotkey)
        {
            return $"{baseText} | اختصار: {GetHotkeyDisplayText()}";
        }

        return baseText;
    }

    public string GetActionsSummaryAr() => FormatActionsSummaryAr(Actions);

    public static string FormatActionsSummaryAr(ScheduledActionFlags flags)
    {
        var list = new List<string>();
        if (flags.HasFlag(ScheduledActionFlags.CleanTempFiles)) list.Add("تنظيف الملفات المؤقتة");
        if (flags.HasFlag(ScheduledActionFlags.CleanBrowserCaches)) list.Add("تنظيف الملفات المؤقتة للمتصفحات");
        if (flags.HasFlag(ScheduledActionFlags.CleanWindowsUpdateCache)) list.Add("تنظيف بقايا التحديثات");
        if (flags.HasFlag(ScheduledActionFlags.EmptyRecycleBin)) list.Add("تفريغ سلة المحذوفات");
        if (flags.HasFlag(ScheduledActionFlags.OptimizeRamLight)) list.Add("تحسين الرام السريع");
        if (flags.HasFlag(ScheduledActionFlags.OptimizeRamDeep)) list.Add("تحسين الرام العميق");
        if (flags.HasFlag(ScheduledActionFlags.OptimizeDrives)) list.Add("تحسين سرعة الأقراص");
        if (flags.HasFlag(ScheduledActionFlags.FlushDns)) list.Add("إنعاش اتصال الإنترنت");
        if (flags.HasFlag(ScheduledActionFlags.CloseHungOrOpenApp)) list.Add("إغلاق البرامج العالقة / المفتوحة");
        return list.Count == 0 ? "لم يتم اختيار مهام" : string.Join(" + ", list);
    }

    public static string DayToArabic(DayOfWeek day) => day switch
    {
        DayOfWeek.Saturday => "السبت",
        DayOfWeek.Sunday => "الأحد",
        DayOfWeek.Monday => "الاثنين",
        DayOfWeek.Tuesday => "الثلاثاء",
        DayOfWeek.Wednesday => "الأربعاء",
        DayOfWeek.Thursday => "الخميس",
        DayOfWeek.Friday => "الجمعة",
        _ => day.ToString()
    };
}

public sealed class ExecutionLogEntry
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public string Source { get; init; } = string.Empty;
    public string ActionNameAr { get; init; } = string.Empty;
    public bool Success { get; init; }
    public string DetailsAr { get; init; } = string.Empty;
}
