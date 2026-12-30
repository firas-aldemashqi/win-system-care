namespace WinSystemCare.Core.Models;

public sealed class RamStatusSnapshot
{
    public DateTime CapturedAt { get; init; } = DateTime.Now;
    public long TotalPhysicalBytes { get; init; }
    public long AvailablePhysicalBytes { get; init; }
    public long UsedPhysicalBytes => Math.Max(0, TotalPhysicalBytes - AvailablePhysicalBytes);
    public double UsagePercent => TotalPhysicalBytes > 0
        ? Math.Round((double)UsedPhysicalBytes / TotalPhysicalBytes * 100.0, 1)
        : 0;
    public long SystemCacheBytes { get; init; }
    public long KernelPagedBytes { get; init; }
    public long KernelNonPagedBytes { get; init; }
    public long CommitTotalBytes { get; init; }
    public long CommitLimitBytes { get; init; }
    public int ProcessCount { get; init; }
    public int ThreadCount { get; init; }
}

public sealed class ProcessMemoryItem
{
    public int ProcessId { get; init; }
    public string ProcessName { get; init; } = string.Empty;
    public string WindowTitle { get; init; } = string.Empty;
    public long WorkingSetBytes { get; init; }
    public long PrivateBytes { get; init; }
    public SafetyLevel Safety { get; init; }
    public string SafetyReasonAr { get; init; } = string.Empty;
    public bool CanTrimMemory { get; init; }
    public bool CanTerminate { get; init; }
    public bool IsWhitelisted { get; init; }
}

public sealed class RamCleanOptions
{
    public bool TrimWorkingSets { get; set; } = true;
    public bool PurgeLowPriorityStandbyList { get; set; } = true;
    public bool PurgeFullStandbyList { get; set; } = false;
    public bool FlushSystemFileCache { get; set; } = false;
    public bool FlushModifiedPageList { get; set; } = false;
}

public sealed class RamCleanResult
{
    public long BeforeUsedBytes { get; init; }
    public long AfterUsedBytes { get; init; }
    /// <summary>
    /// مقدار الانخفاض الفوري المؤقت في الاستخدام الظاهر للذاكرة الفعلية بعد تقليص مجموعات العمل (Working Sets).
    /// لا يُعد مكسباً دائماً لأن ويندوز يعيد تحميل الصفحات عند عودة البرامج لاستخدامها.
    /// </summary>
    public long ImmediateUsedDropBytes => Math.Max(0, BeforeUsedBytes - AfterUsedBytes);
    /// <summary>
    /// للتوافق مع الاستدعاءات السابقة؛ يساوي <see cref="ImmediateUsedDropBytes"/>.
    /// </summary>
    public long FreedBytes => ImmediateUsedDropBytes;
    public int TrimmedProcessCount { get; set; }
    public int SkippedProtectedCount { get; set; }
    public List<string> ActionsSummaryAr { get; init; } = [];
    public List<string> WarningsAr { get; init; } = [];
}
