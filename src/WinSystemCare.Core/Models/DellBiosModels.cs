namespace WinSystemCare.Core.Models;

public enum DellBiosCategory
{
    BootAndStartup,
    SystemAndPorts,
    ThermalAndPerformance,
    PowerAndBattery,
    KeyboardDisplayAndPost,
    WirelessAndNetwork,
    SecurityAndPasswords,
    AdvancedAndOther
}

public enum DellBiosRiskLevel
{
    Normal,
    Medium,
    High
}

public enum DellBiosValueKind
{
    EnumChoice,
    NumericRange,
    PrimaryBatteryCharge,
    FreeText,
    Password,
    ReadOnly
}

public sealed class DellBiosOptionMetadata
{
    public string Token { get; init; } = string.Empty;
    public string TitleAr { get; init; } = string.Empty;
    public string DescriptionAr { get; init; } = string.Empty;
    public DellBiosCategory Category { get; init; } = DellBiosCategory.AdvancedAndOther;
    public DellBiosRiskLevel RiskLevel { get; init; } = DellBiosRiskLevel.Normal;
    public string WarningAr { get; init; } = string.Empty;
    public bool RequiresRestart { get; init; } = true;
    public DellBiosValueKind ValueKind { get; init; } = DellBiosValueKind.EnumChoice;
    public IReadOnlyList<string> CommonValues { get; init; } = [];
    public IReadOnlyDictionary<string, string> ValueLabelsAr { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public bool IsReadOnly { get; init; }
    public bool IsReversible { get; init; } = true;
    public int DisplayOrder { get; init; } = 500;
    public int? RangeMin { get; init; }
    public int? RangeMax { get; init; }
    public int RangeStep { get; init; } = 1;
    public string RangeSuffixAr { get; init; } = string.Empty;
}

public sealed class DellBiosLiveOption
{
    public string Token { get; init; } = string.Empty;
    public string CurrentValue { get; set; } = string.Empty;
    public string? PendingValue { get; set; }
    public List<string> SupportedValues { get; set; } = [];
    public bool IsSupportedValuesLoaded { get; set; }
    public string RawHelpDescription { get; set; } = string.Empty;
    public bool DetectedReadOnlyFromHelp { get; set; }
    public bool DiscoveredFromHelp { get; set; }
    public DellBiosOptionMetadata? Metadata { get; init; }

    public bool IsCataloged => Metadata != null;
    public string TitleAr => Metadata?.TitleAr ?? Token;
    public string DescriptionAr => !string.IsNullOrWhiteSpace(Metadata?.DescriptionAr)
        ? Metadata!.DescriptionAr
        : (!string.IsNullOrWhiteSpace(RawHelpDescription)
            ? $"خيار مدعوم من بايوس جهازك ({Token}): {RawHelpDescription}"
            : $"خيار مدعوم من بايوس جهازك ({Token}).");
    public DellBiosCategory Category => Metadata?.Category ?? DellBiosCategory.AdvancedAndOther;
    public DellBiosRiskLevel RiskLevel => Metadata?.RiskLevel ?? DellBiosRiskLevel.Normal;
    public string WarningAr => Metadata?.WarningAr ?? string.Empty;
    public bool RequiresRestart => Metadata?.RequiresRestart ?? true;
    public bool IsReadOnly => (Metadata?.IsReadOnly ?? false) || DetectedReadOnlyFromHelp;
    public DellBiosValueKind ValueKind => IsReadOnly
        ? DellBiosValueKind.ReadOnly
        : (Metadata?.ValueKind ?? DellBiosValueKind.EnumChoice);
    public bool IsReversible => Metadata?.IsReversible ?? true;
    public int DisplayOrder => Metadata?.DisplayOrder ?? 900;

    public bool HasPendingChange =>
        PendingValue != null &&
        !AreValuesEquivalent(PendingValue, CurrentValue);

    public string EffectiveValue => HasPendingChange ? PendingValue! : CurrentValue;

    public static bool AreValuesEquivalent(string? a, string? b)
    {
        var na = NormalizeForCompare(a);
        var nb = NormalizeForCompare(b);
        return string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeForCompare(string? value)
    {
        var trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Equals("enabled", StringComparison.OrdinalIgnoreCase))
            return "enable";
        if (trimmed.Equals("disabled", StringComparison.OrdinalIgnoreCase))
            return "disable";
        return trimmed;
    }
}

public sealed class DellBootOrderItem
{
    public string DeviceKey { get; init; } = string.Empty;
    public int OrderNumber { get; set; }
    public string DeviceType { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public bool IsEnabled { get; set; } = true;

    public DellBootOrderItem Clone() => new()
    {
        DeviceKey = DeviceKey,
        OrderNumber = OrderNumber,
        DeviceType = DeviceType,
        Name = Name,
        IsEnabled = IsEnabled
    };
}

public sealed class DellBootOrderState
{
    public bool IsSupported { get; init; }
    public string ActiveBootList { get; set; } = string.Empty;
    public List<DellBootOrderItem> Items { get; init; } = [];
    public string RawOutput { get; init; } = string.Empty;

    public DellBootOrderState Clone() => new()
    {
        IsSupported = IsSupported,
        ActiveBootList = ActiveBootList,
        Items = Items.Select(i => i.Clone()).ToList(),
        RawOutput = RawOutput
    };
}

public sealed class DellSystemDetectionResult
{
    public bool IsDell { get; init; }
    public string Manufacturer { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
    public string BiosVersion { get; init; } = string.Empty;
    public string ServiceTag { get; init; } = string.Empty;
}

public sealed class DellCctkInstallInfo
{
    public bool IsInstalled { get; init; }
    public string? CctkExePath { get; init; }
    public string Version { get; init; } = string.Empty;
}

public sealed class DellInstallerPackageInfo
{
    public string Version { get; init; } = string.Empty;
    public string DownloadUrl { get; init; } = string.Empty;
    public string Sha256 { get; init; } = string.Empty;
    public long ExpectedSizeBytes { get; init; }
}

public sealed class DellInstallProgress
{
    public string StageAr { get; init; } = string.Empty;
    public long BytesDownloaded { get; init; }
    public long TotalBytes { get; init; }
    public int Percent => TotalBytes > 0 ? (int)Math.Clamp((BytesDownloaded * 100L) / TotalBytes, 0, 100) : -1;
}

public sealed class DellBiosScanProgress
{
    public string StageAr { get; init; } = string.Empty;
    public int Completed { get; init; }
    public int Total { get; init; }
}

public sealed class DellBiosScanResult
{
    public bool Success { get; init; }
    public string MessageAr { get; init; } = string.Empty;
    public bool IsSetupPasswordSet { get; init; }
    public bool IsSystemPasswordSet { get; init; }
    public DellSystemDetectionResult SystemInfo { get; init; } = new();
    public string CctkVersion { get; init; } = string.Empty;
    public string CctkExePath { get; init; } = string.Empty;
    public DateTimeOffset ScannedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public bool LoadedFromCache { get; init; }
    public int DiscoveredFromHelpCount { get; init; }
    public List<DellBiosLiveOption> Options { get; init; } = [];
    public DellBootOrderState BootOrder { get; init; } = new();
}

public sealed class DellBiosCachedOption
{
    public string Token { get; set; } = string.Empty;
    public string CurrentValue { get; set; } = string.Empty;
    public List<string> SupportedValues { get; set; } = [];
    public bool IsSupportedValuesLoaded { get; set; }
    public string RawHelpDescription { get; set; } = string.Empty;
    public bool DetectedReadOnlyFromHelp { get; set; }
    public bool DiscoveredFromHelp { get; set; }
}

public sealed class DellBiosCacheDocument
{
    public int SchemaVersion { get; set; } = 2;
    public DateTimeOffset ScannedAtUtc { get; set; }
    public DellSystemDetectionResult SystemInfo { get; set; } = new();
    public string CctkVersion { get; set; } = string.Empty;
    public string CctkExePath { get; set; } = string.Empty;
    public bool IsSetupPasswordSet { get; set; }
    public bool IsSystemPasswordSet { get; set; }
    public int DiscoveredFromHelpCount { get; set; }
    public DellBootOrderState BootOrder { get; set; } = new();
    public List<DellBiosCachedOption> Options { get; set; } = [];
}

public sealed class DellBiosPendingChange
{
    public string Token { get; init; } = string.Empty;
    public string TitleAr { get; init; } = string.Empty;
    public string OldValue { get; init; } = string.Empty;
    public string NewValue { get; init; } = string.Empty;
    public string OldValueDisplayAr { get; init; } = string.Empty;
    public string NewValueDisplayAr { get; init; } = string.Empty;
    public DellBiosRiskLevel RiskLevel { get; init; }
    public string WarningAr { get; init; } = string.Empty;
    public bool RequiresRestart { get; init; } = true;
    public bool IsReversible { get; init; } = true;
    public bool IsPasswordChange { get; init; }
}

public sealed class DellBiosApplyItemResult
{
    public string Token { get; init; } = string.Empty;
    public string TitleAr { get; init; } = string.Empty;
    public string OldValue { get; init; } = string.Empty;
    public string NewValue { get; init; } = string.Empty;
    public bool Success { get; init; }
    public int ExitCode { get; init; }
    public string MessageAr { get; init; } = string.Empty;
    public bool RequiresRestart { get; init; }
}

public sealed class DellBiosApplyBatchResult
{
    public bool Success { get; init; }
    public bool HasWarnings { get; init; }
    public int AppliedCount { get; init; }
    public int FailedCount { get; init; }
    public bool RequiresRestart { get; init; }
    public bool NeedsSetupPassword { get; init; }
    public string MessageAr { get; init; } = string.Empty;
    public List<DellBiosApplyItemResult> Items { get; init; } = [];
}

public sealed class DellOptionHelpInfo
{
    public List<string> SupportedValues { get; init; } = [];
    public string Description { get; init; } = string.Empty;
    public bool IsReadOnly { get; init; }
    public int? RangeMin { get; init; }
    public int? RangeMax { get; init; }
}
