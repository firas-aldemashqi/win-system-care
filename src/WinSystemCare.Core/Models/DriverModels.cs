namespace WinSystemCare.Core.Models;

public enum DriverBackupProtectionMode
{
    Auto = 0,
    CustomPassword = 1
}

public sealed class DriverBackupEntry
{
    public string FolderName { get; set; } = string.Empty;
    public string InfFileName { get; set; } = string.Empty;
    public string PublishedName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public long SizeBytes { get; set; }

    public bool IsSensitiveAudioOrDisplay =>
        ClassName.Contains("MEDIA", StringComparison.OrdinalIgnoreCase) ||
        ClassName.Contains("Audio", StringComparison.OrdinalIgnoreCase) ||
        ClassName.Contains("Sound", StringComparison.OrdinalIgnoreCase) ||
        ClassName.Contains("Display", StringComparison.OrdinalIgnoreCase) ||
        DisplayName.Contains("Audio", StringComparison.OrdinalIgnoreCase) ||
        DisplayName.Contains("Realtek", StringComparison.OrdinalIgnoreCase) ||
        DisplayName.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
        DisplayName.Contains("Graphics", StringComparison.OrdinalIgnoreCase);
}

public sealed class DriverBackupManifest
{
    public int FormatVersion { get; set; } = 1;
    public string DeviceModel { get; set; } = string.Empty;
    public string OsVersion { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DriverBackupProtectionMode ProtectionMode { get; set; } = DriverBackupProtectionMode.Auto;
    public int DriverCount { get; set; }
    public long UncompressedBytes { get; set; }
    public List<DriverBackupEntry> Drivers { get; set; } = [];
}

public sealed class DriverBackupResult
{
    public bool Success { get; init; }
    public string MessageAr { get; init; } = string.Empty;
    public string OutputFilePath { get; init; } = string.Empty;
    public int ExportedDriverCount { get; init; }
    public long ArchiveSizeBytes { get; init; }
    public DriverBackupProtectionMode ProtectionMode { get; init; }
}

public sealed class DriverRestoreItemResult
{
    public string DisplayName { get; init; } = string.Empty;
    public string InfPath { get; init; } = string.Empty;
    public bool Success { get; init; }
    public string MessageAr { get; init; } = string.Empty;
}

public sealed class DriverRestoreResult
{
    public bool Success { get; init; }
    public bool HasWarnings { get; init; }
    public int InstalledCount { get; init; }
    public int FailedCount { get; init; }
    public bool RequiresRestart { get; init; }
    public string MessageAr { get; init; } = string.Empty;
    public List<DriverRestoreItemResult> Items { get; init; } = [];
}

public sealed class WindowsUpdateDriverItem
{
    public string UpdateId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string DriverClass { get; set; } = string.Empty;
    public string DriverModel { get; set; } = string.Empty;
    public string DriverVerDate { get; set; } = string.Empty;
    public long MaxDownloadSizeBytes { get; set; }
    public bool IsOptional { get; set; }
    public bool MayRequireRestart { get; set; }

    public bool IsSensitiveAudioOrDisplay =>
        DriverClass.Contains("MEDIA", StringComparison.OrdinalIgnoreCase) ||
        DriverClass.Contains("Audio", StringComparison.OrdinalIgnoreCase) ||
        DriverClass.Contains("Sound", StringComparison.OrdinalIgnoreCase) ||
        DriverClass.Contains("Display", StringComparison.OrdinalIgnoreCase) ||
        Title.Contains("Audio", StringComparison.OrdinalIgnoreCase) ||
        Title.Contains("Sound", StringComparison.OrdinalIgnoreCase) ||
        Title.Contains("Display", StringComparison.OrdinalIgnoreCase) ||
        Title.Contains("Graphics", StringComparison.OrdinalIgnoreCase);
}

public sealed class DriverSearchResult
{
    public bool Success { get; init; }
    public string MessageAr { get; init; } = string.Empty;
    public DateTimeOffset CheckedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public List<WindowsUpdateDriverItem> Drivers { get; init; } = [];
}

public sealed class DriverOperationProgress
{
    public string StageAr { get; init; } = string.Empty;
    public int Percent { get; init; } = -1;
}

public sealed class DriverInstallResult
{
    public bool Success { get; init; }
    public bool HasWarnings { get; init; }
    public int InstalledCount { get; init; }
    public int FailedCount { get; init; }
    public bool RebootRequired { get; init; }
    public string MessageAr { get; init; } = string.Empty;
    public List<string> Details { get; init; } = [];
}
