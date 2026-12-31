namespace WinSystemCare.Core.Models;

public enum RollbackKind
{
    WindowsService,
    StartupEntry,
    PowerPlan,
    Hibernation,
    DellBios
}

public sealed class RollbackEntry
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..10];
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public RollbackKind Kind { get; init; }
    public string TitleAr { get; init; } = string.Empty;
    public string RestoreDescriptionAr { get; init; } = string.Empty;
    public string TargetKey { get; init; } = string.Empty;
    public string PreviousValue { get; init; } = string.Empty;
    public bool IsReverted { get; set; }
    public DateTime? RevertedAt { get; set; }
}

public sealed class DeviceProblemItem
{
    public string Name { get; init; } = string.Empty;
    public int ErrorCode { get; init; }
    public string ErrorDescriptionAr { get; init; } = string.Empty;
}

public sealed class WindowsUpdateHistoryItem
{
    public string Title { get; init; } = string.Empty;
    public string HotFixId { get; init; } = string.Empty;
    public string InstalledOn { get; init; } = string.Empty;
    public bool IsFailed { get; init; }
    public string StatusAr { get; init; } = string.Empty;
}

public sealed class DriveSnapshotItem
{
    public string Name { get; init; } = string.Empty;
    public long FreeBytes { get; init; }
    public long TotalBytes { get; init; }
}

public sealed class StartupSnapshotItem
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public bool IsEnabled { get; init; }
}

public sealed class ServiceSnapshotItem
{
    public string ServiceName { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string StartType { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
}

public sealed class SystemSessionSnapshot
{
    public DateTime CapturedAt { get; init; } = DateTime.Now;
    public List<DriveSnapshotItem> Drives { get; init; } = [];
    public List<StartupSnapshotItem> StartupEntries { get; init; } = [];
    public List<ServiceSnapshotItem> Services { get; init; } = [];
    public List<string> InstalledHotFixIds { get; init; } = [];
}

public sealed class SessionChangeItem
{
    public string CategoryAr { get; init; } = string.Empty;
    public string ItemName { get; init; } = string.Empty;
    public string ChangeSummaryAr { get; init; } = string.Empty;
}

public sealed class SessionDiffResult
{
    public bool HasPreviousSnapshot { get; init; }
    public DateTime? PreviousCapturedAt { get; init; }
    public DateTime CurrentCapturedAt { get; init; }
    public List<SessionChangeItem> Changes { get; init; } = [];
    public string SummaryAr { get; init; } = string.Empty;
}
