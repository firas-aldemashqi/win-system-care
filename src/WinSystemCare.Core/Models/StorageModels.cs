namespace WinSystemCare.Core.Models;

public enum StorageCategoryId
{
    UserTemp,
    WindowsTemp,
    WindowsUpdateCache,
    DeliveryOptimization,
    RecycleBin,
    ThumbnailsCache,
    WindowsErrorReports,
    CrashDumps,
    DirectXShaderCache,
    EdgeCache,
    ChromeCache,
    FirefoxCache,
    BraveCache,
    WinSxSComponentCleanup,
    WindowsOldUpgrade
}

public sealed class StorageCategoryItem
{
    public StorageCategoryId Id { get; init; }
    public string GroupNameAr { get; init; } = string.Empty;
    public string DisplayNameAr { get; init; } = string.Empty;
    public string DescriptionAr { get; init; } = string.Empty;
    public SafetyLevel Safety { get; init; } = SafetyLevel.Safe;
    public string? CautionNoteAr { get; init; }
    public bool SelectedByDefault { get; init; } = true;
    public bool IsCommandBased { get; init; }
    public List<string> TargetPaths { get; init; } = [];
    public long ScannedBytes { get; set; }
    public int ScannedFilesCount { get; set; }
    public bool IsSelected { get; set; }
}

public sealed class StorageScanSummary
{
    public DateTime ScannedAt { get; init; } = DateTime.Now;
    public List<StorageCategoryItem> Categories { get; init; } = [];
    public long TotalBytes => Categories.Sum(c => c.ScannedBytes);
    public int TotalFiles => Categories.Sum(c => c.ScannedFilesCount);
}

public sealed class StorageCleanResult
{
    public long FreedBytes { get; set; }
    public int DeletedFilesCount { get; set; }
    public int SkippedFilesCount { get; set; }
    public List<string> ExecutedCategories { get; init; } = [];
    public List<string> Warnings { get; init; } = [];
}

public sealed class LargeFileItem
{
    public string FullPath { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public DateTime LastModified { get; init; }
}

public sealed class DuplicateFileGroup
{
    public string HashSha256 { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public List<string> FilePaths { get; init; } = [];
    public long ReclaimableBytes => FilePaths.Count > 1 ? FileSizeBytes * (FilePaths.Count - 1) : 0;
}

public sealed class DriveSummaryItem
{
    public string Name { get; init; } = string.Empty;
    public string VolumeLabel { get; init; } = string.Empty;
    public string DriveFormat { get; init; } = string.Empty;
    public string MediaTypeAr { get; init; } = "غير معروف";
    public bool IsSsd { get; init; }
    public long TotalBytes { get; init; }
    public long FreeBytes { get; init; }
    public long UsedBytes => Math.Max(0, TotalBytes - FreeBytes);
    public double UsedPercent => TotalBytes > 0 ? Math.Round((double)UsedBytes / TotalBytes * 100.0, 1) : 0;
}
