namespace WinSystemCare.Core.Models;

public sealed class WindowsAppItem
{
    public string PackageName { get; init; } = string.Empty;
    public string PackageFullName { get; init; } = string.Empty;
    public string DisplayNameAr { get; init; } = string.Empty;
    public string DescriptionAr { get; init; } = string.Empty;
    public string Publisher { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public SafetyLevel Safety { get; init; }
    public string SafetyReasonAr { get; init; } = string.Empty;
    public bool CanRemove => Safety != SafetyLevel.Protected;
}

public sealed class WindowsServiceItem
{
    public string ServiceName { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string DescriptionAr { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string StartType { get; init; } = string.Empty;
    public SafetyLevel Safety { get; init; }
    public string SafetyReasonAr { get; init; } = string.Empty;
    public bool CanModify => Safety != SafetyLevel.Protected;
}

public sealed class ServiceBackupEntry
{
    public string ServiceName { get; init; } = string.Empty;
    public string OriginalStartType { get; init; } = "Manual";
    public string OriginalStatus { get; init; } = "Stopped";
    public DateTime BackedUpAt { get; init; } = DateTime.Now;
}

public sealed class OperationOutcome
{
    public bool Success { get; init; }
    public bool HasWarnings { get; init; }
    public string MessageAr { get; init; } = string.Empty;
    public string? TechnicalDetails { get; init; }
}
