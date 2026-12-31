namespace WinSystemCare.Core.Models;

public sealed class Win32ProgramItem
{
    public string DisplayName { get; init; } = string.Empty;
    public string Publisher { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string InstallDate { get; init; } = string.Empty;
    public long EstimatedSizeBytes { get; init; }
    public string UninstallCommand { get; init; } = string.Empty;
    public SafetyLevel Safety { get; init; }
    public string SafetyReasonAr { get; init; } = string.Empty;
    public bool CanUninstall => Safety != SafetyLevel.Protected && !string.IsNullOrWhiteSpace(UninstallCommand);
}

public enum StartupEntrySource
{
    RegistryCurrentUserRun,
    RegistryLocalMachineRun,
    RegistryLocalMachineWow64Run,
    StartupFolderUser,
    StartupFolderCommon
}

public sealed class StartupEntryItem
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Command { get; init; } = string.Empty;
    public StartupEntrySource Source { get; init; }
    public string SourceAr => Source switch
    {
        StartupEntrySource.RegistryCurrentUserRun => "بدء تشغيل المستخدم",
        StartupEntrySource.RegistryLocalMachineRun => "بدء تشغيل الجهاز",
        StartupEntrySource.RegistryLocalMachineWow64Run => "بدء تشغيل الجهاز",
        StartupEntrySource.StartupFolderUser => "مجلد بدء التشغيل للمستخدم",
        StartupEntrySource.StartupFolderCommon => "مجلد بدء التشغيل العام",
        _ => "بدء التشغيل"
    };
    public bool IsEnabled { get; set; } = true;
    public SafetyLevel Safety { get; init; }
    public string SafetyReasonAr { get; init; } = string.Empty;
    public int? ImpactDelayMs { get; set; }
    public string ImpactAr { get; set; } = "غير مقاس من ويندوز";
    public bool CanModify => Safety != SafetyLevel.Protected;
}

public sealed class DisabledStartupBackup
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Command { get; init; } = string.Empty;
    public StartupEntrySource Source { get; init; }
    public string? DisabledShortcutBackupPath { get; init; }
    public DateTime DisabledAt { get; init; } = DateTime.Now;
}

public sealed class DiskHealthItem
{
    public string FriendlyName { get; init; } = string.Empty;
    public string MediaTypeAr { get; init; } = string.Empty;
    public string HealthStatusAr { get; init; } = string.Empty;
    public string OperationalStatusAr { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public int? TemperatureC { get; init; }
    public int? WearPercent { get; init; }
    public bool PredictFailure { get; init; }
    public long UncorrectedErrors { get; init; }
    public string WarningReasonAr { get; init; } = string.Empty;
    public bool HasEarlyWarning => !string.IsNullOrWhiteSpace(WarningReasonAr);
}

public sealed class BatteryHealthReport
{
    public bool HasBattery { get; init; }
    public int ChargePercent { get; init; }
    public string PowerStatusAr { get; init; } = string.Empty;
    public long DesignCapacityMwh { get; init; }
    public long FullChargeCapacityMwh { get; init; }
    public int CycleCount { get; init; }
    public double HealthPercent => DesignCapacityMwh > 0 && FullChargeCapacityMwh > 0
        ? Math.Min(100.0, Math.Round((double)FullChargeCapacityMwh / DesignCapacityMwh * 100.0, 1))
        : 0;
    public double WearPercent => HealthPercent > 0 ? Math.Max(0.0, Math.Round(100.0 - HealthPercent, 1)) : 0;
    public string SummaryAr { get; init; } = string.Empty;
}

public sealed class PowerPlanItem
{
    public string Guid { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public bool IsActive { get; init; }
}

public sealed class RestorePointItem
{
    public int SequenceNumber { get; init; }
    public string Description { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public string RestorePointTypeAr { get; init; } = string.Empty;
}

public sealed class FolderSizeItem
{
    public string Name { get; init; } = string.Empty;
    public string FullPath { get; init; } = string.Empty;
    public bool IsDirectory { get; init; }
    public long SizeBytes { get; init; }
    public int FileCount { get; init; }
    public double PercentOfParent { get; set; }
}
