namespace WinSystemCare.Core.Models;

public enum AppInstallMode
{
    InstalledSetup,
    InstalledSetupLight,
    PortableStandalone,
    PortableLight
}

public sealed class UpdateCheckResult
{
    public bool Success { get; init; }
    public bool IsUpdateAvailable { get; init; }
    public Version CurrentVersion { get; init; } = new(1, 0, 0);
    public Version? LatestVersion { get; init; }
    public string LatestTag { get; init; } = string.Empty;
    public string ReleaseTitle { get; init; } = string.Empty;
    public string ReleaseNotes { get; init; } = string.Empty;
    public DateTime? PublishedAt { get; init; }
    public string ReleasePageUrl { get; init; } = string.Empty;
    public string AssetFileName { get; init; } = string.Empty;
    public string AssetDownloadUrl { get; init; } = string.Empty;
    public long AssetSizeBytes { get; init; }
    public string? ChecksumFileUrl { get; init; }
    public string MessageAr { get; init; } = string.Empty;
}

public sealed class UpdateDownloadProgress
{
    public long BytesDownloaded { get; init; }
    public long TotalBytes { get; init; }
    public int Percent => TotalBytes > 0 ? (int)Math.Clamp(BytesDownloaded * 100L / TotalBytes, 0, 100) : 0;
}
