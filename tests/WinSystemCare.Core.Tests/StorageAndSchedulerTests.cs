using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public sealed class StorageAndSchedulerTests : IDisposable
{
    private readonly string _tempRoot;

    public StorageAndSchedulerTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"WinSystemCareTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true); } catch { }
    }

    [Fact]
    public async Task StorageService_FindsDuplicates_LargeFiles_AndEmptyFolders_RespectingExclusions()
    {
        var service = new StorageService();
        var dataDir = Path.Combine(_tempRoot, "Data");
        var excludedDir = Path.Combine(dataDir, "Excluded");
        var emptyDir = Path.Combine(dataDir, "EmptyFolder");
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(excludedDir);
        Directory.CreateDirectory(emptyDir);

        byte[] contentA = new byte[4096];
        Random.Shared.NextBytes(contentA);

        var file1 = Path.Combine(dataDir, "copy1.bin");
        var file2 = Path.Combine(dataDir, "copy2.bin");
        var excludedFile = Path.Combine(excludedDir, "copy3.bin");
        await File.WriteAllBytesAsync(file1, contentA);
        await File.WriteAllBytesAsync(file2, contentA);
        await File.WriteAllBytesAsync(excludedFile, contentA);

        // 1. Duplicate detection respects excluded folder
        var duplicates = await service.FindDuplicateFilesAsync(dataDir, minSizeBytes: 1024, excludedFolders: [excludedDir]);
        Assert.Single(duplicates);
        Assert.Equal(2, duplicates[0].FilePaths.Count);
        Assert.DoesNotContain(excludedFile, duplicates[0].FilePaths);

        // 2. Large file finder respects excluded folder
        var largeFiles = await service.FindLargeFilesAsync(dataDir, minSizeBytes: 2048, excludedFolders: [excludedDir]);
        Assert.Equal(2, largeFiles.Count);

        // 3. Empty folder detection and deletion
        var emptyFolders = await service.FindEmptyFoldersAsync(dataDir, excludedFolders: [excludedDir]);
        Assert.Contains(emptyDir, emptyFolders);
        int deletedCount = service.DeleteEmptyFolders(emptyFolders);
        Assert.Equal(1, deletedCount);
        Assert.False(Directory.Exists(emptyDir));
    }

    [Fact]
    public async Task StorageService_ScanAndCleanCategory_RespectsExclusions()
    {
        var service = new StorageService();
        var targetDir = Path.Combine(_tempRoot, "CleanTarget");
        var keepDir = Path.Combine(targetDir, "KeepMe");
        Directory.CreateDirectory(targetDir);
        Directory.CreateDirectory(keepDir);

        var removableFile = Path.Combine(targetDir, "temp.tmp");
        var keptFile = Path.Combine(keepDir, "important.tmp");
        await File.WriteAllTextAsync(removableFile, new string('A', 2000));
        await File.WriteAllTextAsync(keptFile, new string('B', 2000));

        var cat = new StorageCategoryItem
        {
            Id = StorageCategoryId.UserTemp,
            DisplayNameAr = "اختبار",
            IsSelected = true,
            TargetPaths = [targetDir]
        };

        var scan = await service.ScanCategoriesAsync([cat], excludedFolders: [keepDir]);
        Assert.Equal(1, scan.TotalFiles);
        Assert.Equal(2000, scan.TotalBytes);

        var clean = await service.CleanCategoriesAsync([cat], excludedFolders: [keepDir]);
        Assert.Equal(1, clean.DeletedFilesCount);
        Assert.False(File.Exists(removableFile));
        Assert.True(File.Exists(keptFile));
    }

    [Fact]
    public void SchedulerService_GeneratesValidPowerShellScript_WithConditionsAndTrigger()
    {
        var rule = new ScheduledTaskRule
        {
            Name = "تنظيف يومي",
            IsEnabled = true,
            Frequency = ScheduleFrequency.Weekly,
            Hour = 22,
            Minute = 30,
            WeeklyDays = [DayOfWeek.Friday, DayOfWeek.Monday],
            SkipOnBattery = false,
            OnlyWhenIdle = true,
            Actions = ScheduledActionFlags.CleanTempFiles | ScheduledActionFlags.OptimizeRamLight
        };

        var script = SchedulerService.BuildRegisterTaskPowerShellScript(rule, @"C:\Tools\WinSystemCare.exe");

        Assert.Contains($"--run-task {rule.Id}", script);
        Assert.Contains("New-ScheduledTaskTrigger -Weekly -DaysOfWeek Friday,Monday -At '22:30'", script);
        Assert.Contains("-AllowStartIfOnBatteries", script);
        Assert.Contains("-RunOnlyIfIdle", script);
        Assert.Contains("-RunLevel Highest", script);
    }

    [Fact]
    public void SettingsStore_And_ExecutionLogger_PersistCorrectly()
    {
        var store = new SettingsStore(_tempRoot);
        var logger = new ExecutionLogger(_tempRoot);

        var settings = new AppSettings
        {
            MigratedToUnifiedRulesV2 = true,
            AutoRamOptimizeEnabled = true,
            AutoRamThresholdPercent = 85,
            ExcludedRamProcesses = ["obs64"],
            ScheduledRules =
            [
                new ScheduledTaskRule { Name = "صيانة مسائية", Hour = 23, Minute = 15 }
            ]
        };

        store.Save(settings);
        var loaded = store.Load();

        Assert.True(loaded.AutoRamOptimizeEnabled);
        Assert.Equal(85, loaded.AutoRamThresholdPercent);
        Assert.Contains("obs64", loaded.ExcludedRamProcesses);
        Assert.Single(loaded.ScheduledRules);
        Assert.Equal("صيانة مسائية", loaded.ScheduledRules[0].Name);

        logger.Append("اختبار", "تنظيف تجريبي", true, "تم بنجاح");
        var logs = logger.GetAll();
        Assert.Single(logs);
        Assert.Equal("تنظيف تجريبي", logs[0].ActionNameAr);
    }
}
