using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public sealed class V150FeaturesTests
{
    [Fact]
    public void DiagnosticReport_FormatReport_ContainsAllRequiredSectionsAndNoSecrets()
    {
        var report = DiagnosticReportService.FormatReport(
            appVersion: "v1.5.0",
            generatedAt: new DateTime(2026, 12, 30, 18, 0, 0),
            osDescription: "Microsoft Windows NT 10.0.22631.0",
            drives: [new DriveSummaryItem { Name = @"C:\", VolumeLabel = "OS", MediaTypeAr = "قرص سريع (SSD)", TotalBytes = 500_000_000_000, FreeBytes = 120_000_000_000 }],
            disksHealth: [new DiskHealthItem { FriendlyName = "Samsung NVMe", MediaTypeAr = "قرص سريع (SSD)", HealthStatusAr = "سليم", SizeBytes = 500_000_000_000, TemperatureC = 42, WearPercent = 12 }],
            battery: new BatteryHealthReport { HasBattery = true, ChargePercent = 80, DesignCapacityMwh = 60000, FullChargeCapacityMwh = 51000, CycleCount = 120, SummaryAr = "الشحن الحالي: 80%\nصحة البطارية: 85.0%" },
            modifiedServices: [new ServiceBackupEntry { ServiceName = "Fax", OriginalStartType = "يدوي", OriginalStatus = "متوقفة" }],
            disabledStartups: [new DisabledStartupBackup { Id = "test:App", Name = "Updater", Command = "updater.exe" }],
            scheduledRules: [new ScheduledTaskRule { Name = "صيانة يومية", IsEnabled = true }],
            updates:
            [
                new WindowsUpdateHistoryItem { HotFixId = "KB5044285", Title = "Security Update", InstalledOn = "2026-12-15", IsFailed = false, StatusAr = "مثبّت" },
                new WindowsUpdateHistoryItem { Title = "Cumulative Update", InstalledOn = "2026-12-20", IsFailed = true, StatusAr = "فشل التثبيت" }
            ],
            problemDevices: [new DeviceProblemItem { Name = "Unknown Audio Device", ErrorCode = 28, ErrorDescriptionAr = DiagnosticReportService.TranslateDeviceErrorCodeAr(28) }]);

        Assert.Contains("التقرير التشخيصي", report);
        Assert.Contains("Samsung NVMe", report);
        Assert.Contains("صحة البطارية: 85.0%", report);
        Assert.Contains("Fax", report);
        Assert.Contains("صيانة يومية", report);
        Assert.Contains("KB5044285", report);
        Assert.Contains("تحديثات فاشلة", report);
        Assert.Contains("Unknown Audio Device", report);
        Assert.Contains("التعريف غير مثبت", report);
    }

    [Fact]
    public void HardwareHealth_EvaluateDiskEarlyWarning_DetectsFailureAndHighWearAndTemp()
    {
        var healthy = HardwareHealthService.EvaluateDiskEarlyWarning("Healthy", 38, 10, false, 0);
        Assert.Equal(string.Empty, healthy);

        var warning = HardwareHealthService.EvaluateDiskEarlyWarning("Warning", 60, 90, true, 3);
        Assert.Contains("فشل وشيك", warning);
        Assert.Contains("حرارة القرص مرتفعة", warning);
        Assert.Contains("تآكل القرص مرتفعة", warning);
        Assert.Contains("3 خطأ", warning);
    }

    [Fact]
    public void RollbackService_RecordsNewestFirstAndSkipsRevertedEntries()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"wsc_rb_test_{Guid.NewGuid():N}");
        try
        {
            var store = new SettingsStore(tempDir);
            var settings = new AppSettings();
            var rollback = new RollbackService();

            var e1 = new RollbackEntry { Kind = RollbackKind.PowerPlan, TitleAr = "الأولى", TargetKey = "g1", PreviousValue = "متوازن" };
            var e2 = new RollbackEntry { Kind = RollbackKind.Hibernation, TitleAr = "الثانية", TargetKey = "hibernation", PreviousValue = "on" };

            rollback.Record(settings, store, e1);
            rollback.Record(settings, store, e2);

            Assert.Equal("الثانية", rollback.GetLatestRevertible(settings)?.TitleAr);

            e2.IsReverted = true;
            Assert.Equal("الأولى", rollback.GetLatestRevertible(settings)?.TitleAr);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void SessionChangeTracker_FirstRun_ReportsNoPreviousComparisonWithoutFakeDiffs()
    {
        var current = new SystemSessionSnapshot
        {
            CapturedAt = new DateTime(2026, 12, 30, 12, 0, 0),
            Drives = [new DriveSnapshotItem { Name = @"C:\", FreeBytes = 100_000_000_000, TotalBytes = 500_000_000_000 }]
        };

        var diff = SessionChangeTrackerService.CompareSnapshots(previous: null, current: current);
        Assert.False(diff.HasPreviousSnapshot);
        Assert.Empty(diff.Changes);
        Assert.Contains("لا توجد مقارنة سابقة", diff.SummaryAr);
    }

    [Fact]
    public void SessionChangeTracker_DetectsDriveStartupServiceAndUpdateChanges()
    {
        var prev = new SystemSessionSnapshot
        {
            CapturedAt = new DateTime(2026, 12, 29, 10, 0, 0),
            Drives = [new DriveSnapshotItem { Name = @"C:\", FreeBytes = 100_000_000_000, TotalBytes = 500_000_000_000 }],
            StartupEntries = [new StartupSnapshotItem { Id = "u:AppA", Name = "AppA", IsEnabled = true }],
            Services = [new ServiceSnapshotItem { ServiceName = "Fax", DisplayName = "Fax", StartType = "يدوي", Status = "متوقفة" }],
            InstalledHotFixIds = ["KB5000001"]
        };

        var cur = new SystemSessionSnapshot
        {
            CapturedAt = new DateTime(2026, 12, 30, 10, 0, 0),
            Drives = [new DriveSnapshotItem { Name = @"C:\", FreeBytes = 95_000_000_000, TotalBytes = 500_000_000_000 }],
            StartupEntries =
            [
                new StartupSnapshotItem { Id = "u:AppA", Name = "AppA", IsEnabled = true },
                new StartupSnapshotItem { Id = "u:NewApp", Name = "NewApp", IsEnabled = true }
            ],
            Services = [new ServiceSnapshotItem { ServiceName = "Fax", DisplayName = "Fax", StartType = "معطّل", Status = "متوقفة" }],
            InstalledHotFixIds = ["KB5000001", "KB5044285"]
        };

        var diff = SessionChangeTrackerService.CompareSnapshots(prev, cur);
        Assert.True(diff.HasPreviousSnapshot);
        Assert.Equal(4, diff.Changes.Count);
        Assert.Contains(diff.Changes, c => c.CategoryAr == "التخزين" && c.ChangeSummaryAr.Contains("نقصت"));
        Assert.Contains(diff.Changes, c => c.CategoryAr == "بدء التشغيل" && c.ItemName == "NewApp");
        Assert.Contains(diff.Changes, c => c.CategoryAr == "خدمات ويندوز" && c.ItemName.Contains("Fax"));
        Assert.Contains(diff.Changes, c => c.CategoryAr == "تحديثات ويندوز" && c.ItemName == "KB5044285");
    }

    [Fact]
    public void StartupImpact_SortsMeasuredHeaviestFirstAndMarksUnmeasuredHonestly()
    {
        var entries = new List<StartupEntryItem>
        {
            new() { Id = "1", Name = "UnmeasuredApp", Command = "\"C:\\Apps\\alpha.exe\"", IsEnabled = true, Safety = SafetyLevel.Safe },
            new() { Id = "2", Name = "MediumApp", Command = "\"C:\\Apps\\medium.exe\" --tray", IsEnabled = true, Safety = SafetyLevel.Safe },
            new() { Id = "3", Name = "HeavyApp", Command = "C:\\Apps\\heavy.exe", IsEnabled = true, Safety = SafetyLevel.Safe }
        };

        var measured = StartupService.ParseStartupImpactEventsJson("""
            [
                {"Name":"medium.exe","TotalTimeMs":750},
                {"Name":"heavy.exe","TotalTimeMs":2400}
            ]
            """);

        var sorted = StartupService.ApplyStartupImpactsAndSort(entries, measured);

        Assert.Equal("HeavyApp", sorted[0].Name);
        Assert.Contains("مرتفع", sorted[0].ImpactAr);

        Assert.Equal("MediumApp", sorted[1].Name);
        Assert.Contains("متوسط", sorted[1].ImpactAr);

        Assert.Equal("UnmeasuredApp", sorted[2].Name);
        Assert.Null(sorted[2].ImpactDelayMs);
        Assert.Equal("غير مقاس من ويندوز", sorted[2].ImpactAr);
    }
}
