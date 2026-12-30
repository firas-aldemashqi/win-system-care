namespace WinSystemCare.Core.Models;

public enum ScheduleFrequency
{
    Daily = 0,
    Weekly = 1,
    Monthly = 2,
    EveryXHours = 3,
    OnLogon = 4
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
    FlushDns = 1 << 7
}

public sealed class ScheduledTaskRule
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public ScheduledActionFlags Actions { get; set; } = ScheduledActionFlags.CleanTempFiles | ScheduledActionFlags.OptimizeRamLight;
    public ScheduleFrequency Frequency { get; set; } = ScheduleFrequency.Daily;
    public int Hour { get; set; } = 21;
    public int Minute { get; set; } = 0;
    public List<DayOfWeek> WeeklyDays { get; set; } = [DayOfWeek.Friday];
    public int DayOfMonth { get; set; } = 1;
    public int IntervalHours { get; set; } = 4;
    public int LogonDelayMinutes { get; set; } = 3;
    public bool SkipOnBattery { get; set; } = true;
    public bool OnlyWhenIdle { get; set; } = false;
    public bool NotifyOnCompletion { get; set; } = true;
    public DateTime? LastRunAt { get; set; }
    public string? LastRunSummaryAr { get; set; }

    public string GetWindowsTaskName() => $"WinSystemCare_Task_{Id}";

    public string GetFrequencySummaryAr() => Frequency switch
    {
        ScheduleFrequency.Daily => $"يومياً الساعة {Hour:00}:{Minute:00}",
        ScheduleFrequency.Weekly => $"أسبوعياً ({string.Join("، ", WeeklyDays.Select(DayToArabic))}) الساعة {Hour:00}:{Minute:00}",
        ScheduleFrequency.Monthly => $"شهرياً يوم {DayOfMonth} الساعة {Hour:00}:{Minute:00}",
        ScheduleFrequency.EveryXHours => $"كل {Math.Max(1, IntervalHours)} ساعات",
        ScheduleFrequency.OnLogon => $"عند تسجيل الدخول (بعد {Math.Max(0, LogonDelayMinutes)} دقائق)",
        _ => "غير محدد"
    };

    public string GetActionsSummaryAr()
    {
        var list = new List<string>();
        if (Actions.HasFlag(ScheduledActionFlags.CleanTempFiles)) list.Add("تنظيف الملفات المؤقتة");
        if (Actions.HasFlag(ScheduledActionFlags.CleanBrowserCaches)) list.Add("تنظيف الملفات المؤقتة للمتصفحات");
        if (Actions.HasFlag(ScheduledActionFlags.CleanWindowsUpdateCache)) list.Add("تنظيف بقايا التحديثات");
        if (Actions.HasFlag(ScheduledActionFlags.EmptyRecycleBin)) list.Add("تفريغ سلة المحذوفات");
        if (Actions.HasFlag(ScheduledActionFlags.OptimizeRamLight)) list.Add("تحسين الرام السريع");
        if (Actions.HasFlag(ScheduledActionFlags.OptimizeRamDeep)) list.Add("تحسين الرام العميق");
        if (Actions.HasFlag(ScheduledActionFlags.OptimizeDrives)) list.Add("تحسين سرعة الأقراص");
        if (Actions.HasFlag(ScheduledActionFlags.FlushDns)) list.Add("إنعاش اتصال الإنترنت");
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
