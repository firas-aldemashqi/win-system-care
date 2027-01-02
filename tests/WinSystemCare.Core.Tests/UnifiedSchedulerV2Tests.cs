using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public class UnifiedSchedulerV2Tests
{
    [Fact]
    public void MigrateLegacySettingsIfNeeded_ConvertsAutoRamHotkeyAndSystemScopeOnce()
    {
        var legacy = new AppSettings
        {
            MigratedToUnifiedRulesV2 = false,
            RunScheduledTasksAsSystem = true,
            AutoRamOptimizeEnabled = true,
            AutoRamThresholdPercent = 85,
            AutoRamCooldownMinutes = 20,
            AutoRamNotifyViaScreenReader = true,
            GlobalRamHotkeyEnabled = true,
            GlobalRamHotkeyCtrl = true,
            GlobalRamHotkeyAlt = true,
            GlobalRamHotkeyShift = false,
            GlobalRamHotkeyKey = "K",
            ScheduledRules =
            [
                new ScheduledTaskRule
                {
                    Name = "تنظيف ليلي",
                    Frequency = ScheduleFrequency.Daily,
                    RunAsSystem = false
                }
            ]
        };

        bool migratedFirst = SettingsStore.MigrateLegacySettingsIfNeeded(legacy);
        Assert.True(migratedFirst);
        Assert.True(legacy.MigratedToUnifiedRulesV2);
        Assert.Equal(3, legacy.ScheduledRules.Count);

        var daily = Assert.Single(legacy.ScheduledRules, r => r.Frequency == ScheduleFrequency.Daily);
        Assert.True(daily.RunAsSystem);

        var ramRule = Assert.Single(legacy.ScheduledRules, r => r.Frequency == ScheduleFrequency.OnRamThreshold);
        Assert.Equal(85, ramRule.RamThresholdPercent);
        Assert.Equal(20, ramRule.RamCooldownMinutes);
        Assert.True(ramRule.NotifyViaScreenReader);
        Assert.False(ramRule.IsWindowsScheduledTask);

        var hotkeyRule = Assert.Single(legacy.ScheduledRules, r => r.Frequency == ScheduleFrequency.OnGlobalHotkey);
        Assert.Equal("Ctrl+Alt+K", hotkeyRule.GetHotkeyDisplayText());
        Assert.False(hotkeyRule.IsWindowsScheduledTask);

        // استدعاء الترحيل مرة ثانية لا يكرر المهام
        bool migratedSecond = SettingsStore.MigrateLegacySettingsIfNeeded(legacy);
        Assert.False(migratedSecond);
        Assert.Equal(3, legacy.ScheduledRules.Count);
    }

    [Fact]
    public void SystemScopeRule_WithUserOnlyActions_SplitsSystemAndPostLogonTasksAccurately()
    {
        var rule = new ScheduledTaskRule
        {
            Name = "تنظيف شامل",
            Frequency = ScheduleFrequency.OnLogon,
            RunAsSystem = true,
            Actions = ScheduledActionFlags.CleanTempFiles |
                      ScheduledActionFlags.FlushDns |
                      ScheduledActionFlags.CleanBrowserCaches |
                      ScheduledActionFlags.EmptyRecycleBin
        };

        Assert.True(rule.HasDeferredPostLogonActions);
        Assert.Equal(ScheduledActionFlags.CleanTempFiles | ScheduledActionFlags.FlushDns, rule.GetSystemLevelActions());
        Assert.Equal(ScheduledActionFlags.CleanBrowserCaches | ScheduledActionFlags.EmptyRecycleBin, rule.GetUserSessionOnlyActions());

        var sysScript = SchedulerService.BuildRegisterTaskPowerShellScript(
            rule,
            @"C:\Program Files\WinSystemCare\WinSystemCare.exe",
            runAsSystem: true,
            dataDirectory: @"C:\Users\Firas\AppData\Local\WinSystemCare",
            scopeFilter: ScheduledActionScopeFilter.SystemOnly);

        Assert.Contains("NT AUTHORITY\\SYSTEM", sysScript);
        Assert.Contains("--actions-scope system-only", sysScript);
        Assert.Contains("-AtStartup", sysScript);

        var postLogonScript = SchedulerService.BuildRegisterTaskPowerShellScript(
            rule,
            @"C:\Program Files\WinSystemCare\WinSystemCare.exe",
            runAsSystem: false,
            dataDirectory: null,
            scopeFilter: ScheduledActionScopeFilter.UserOnly,
            overrideTaskName: rule.GetWindowsPostLogonTaskName(),
            forceAtLogonTrigger: true);

        Assert.Contains("$env:USERNAME", postLogonScript);
        Assert.Contains("--actions-scope user-only", postLogonScript);
        Assert.Contains("-AtLogOn", postLogonScript);
        Assert.Contains(rule.GetWindowsPostLogonTaskName(), postLogonScript);
    }

    [Fact]
    public void PausedRule_PersistsAcrossReload_AndEmitsDisableScheduledTask()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"wsc_pause_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var store = new SettingsStore(tempDir);
            var pausedRule = new ScheduledTaskRule
            {
                Name = "مهمة معلقة مؤقتاً",
                IsEnabled = true,
                IsPaused = true,
                Frequency = ScheduleFrequency.Daily
            };

            Assert.False(pausedRule.IsActiveNow);
            Assert.Equal("معلّقة مؤقتاً", pausedRule.GetStatusSummaryAr());

            var script = SchedulerService.BuildRegisterTaskPowerShellScript(
                pausedRule,
                @"C:\Program Files\WinSystemCare\WinSystemCare.exe");
            Assert.Contains("Disable-ScheduledTask", script);

            store.Save(new AppSettings
            {
                MigratedToUnifiedRulesV2 = true,
                ScheduledRules = [pausedRule]
            });

            var reloaded = store.Load();
            var loadedRule = Assert.Single(reloaded.ScheduledRules);
            Assert.True(loadedRule.IsEnabled);
            Assert.True(loadedRule.IsPaused);
            Assert.False(loadedRule.IsActiveNow);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ExportAndImportRules_StrictlyUsesWscTasksExtension_AndRejectsJson()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"wsc_tasks_ext_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var exportPath = Path.Combine(tempDir, "my-tasks.wsctasks");
            var rules = new List<ScheduledTaskRule>
            {
                new() { Name = "مهمة يومية", Frequency = ScheduleFrequency.Daily, Hour = 22, Minute = 30, RunAsSystem = true },
                new() { Name = "اختصار رام", Frequency = ScheduleFrequency.OnGlobalHotkey, HotkeyKey = "R", Actions = ScheduledActionFlags.OptimizeRamLight }
            };

            SchedulerService.ExportRulesToFile(rules, exportPath);
            Assert.True(File.Exists(exportPath));

            var imported = SchedulerService.ImportRulesFromFile(exportPath);
            Assert.Equal(2, imported.Count);
            Assert.Equal("مهمة يومية", imported[0].Name);
            Assert.True(imported[0].RunAsSystem);
            Assert.Equal(ScheduleFrequency.OnGlobalHotkey, imported[1].Frequency);
            Assert.Equal("Ctrl+Alt+R", imported[1].GetHotkeyDisplayText());

            var wrongExtPath = Path.Combine(tempDir, "my-tasks.json");
            File.Copy(exportPath, wrongExtPath);
            Assert.Throws<InvalidDataException>(() => SchedulerService.ImportRulesFromFile(wrongExtPath));

            // التحقق من أمر IPC الخاص بـ .wsctasks
            var payload = SingleInstanceCoordinator.SerializePayload(
                new SingleInstanceCommand(SingleInstanceCommandKind.ImportScheduledTasks, exportPath));
            var parsed = SingleInstanceCoordinator.ParsePayload(payload);
            Assert.NotNull(parsed);
            Assert.Equal(SingleInstanceCommandKind.ImportScheduledTasks, parsed!.Kind);
            Assert.Equal(exportPath, parsed.FilePath);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void CleanupAllAppTempCache_RemovesOnlyWinSystemCareTempArtifacts()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"wsc_exit_cache_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var updExe = Path.Combine(tempDir, "WinSystemCare_Update_v2.0.3_abc.exe");
            var drvZip = Path.Combine(tempDir, "wsc_drv_zip_123.zip");
            var biosIni = Path.Combine(tempDir, "wsc_dell_bios_456.ini");
            var drvDir = Path.Combine(tempDir, "wsc_drv_export_789");
            var otherFile = Path.Combine(tempDir, "user-document.txt");

            File.WriteAllText(updExe, "a");
            File.WriteAllText(drvZip, "b");
            File.WriteAllText(biosIni, "c");
            Directory.CreateDirectory(drvDir);
            File.WriteAllText(Path.Combine(drvDir, "test.inf"), "d");
            File.WriteAllText(otherFile, "keep");

            int removed = UpdateService.CleanupAllAppTempCache(tempDir);
            Assert.Equal(4, removed);
            Assert.False(File.Exists(updExe));
            Assert.False(File.Exists(drvZip));
            Assert.False(File.Exists(biosIni));
            Assert.False(Directory.Exists(drvDir));
            Assert.True(File.Exists(otherFile));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void WindowRescueService_ProtectsNvdaAndSystem_AndOrdersHungAppsFirst()
    {
        Assert.True(WindowRescueService.IsProtectedProcessName("nvda"));
        Assert.True(WindowRescueService.IsProtectedProcessName("nvda.exe"));
        Assert.True(WindowRescueService.IsProtectedProcessName("explorer"));
        Assert.True(WindowRescueService.IsProtectedProcessName("WinSystemCare"));
        Assert.False(WindowRescueService.IsProtectedProcessName("notepad"));

        var apps = new List<DesktopAppWindowInfo>
        {
            new(100, "nvda", "NVDA", false),
            new(101, "notepad", "مفكرة", true),
            new(102, "chrome", "متصفح معلق", false),
            new(103, "winword", "مستند وورد", true)
        };

        var ordered = WindowRescueService.OrderAppsForRescue(apps);
        Assert.Equal(3, ordered.Count);
        Assert.DoesNotContain(ordered, a => a.ProcessName.Equals("nvda", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("chrome", ordered[0].ProcessName); // البرنامج العالق أولاً
        Assert.False(ordered[0].IsResponding);
    }

    [Fact]
    public void Rule_CanCombineTimeSchedule_WithIndependentGlobalHotkey()
    {
        var rule = new ScheduledTaskRule
        {
            Name = "تنظيف الرام اليومي + اختصار",
            Frequency = ScheduleFrequency.Daily,
            Hour = 21,
            Minute = 0,
            HasGlobalHotkey = true,
            HotkeyCtrl = true,
            HotkeyAlt = true,
            HotkeyKey = "R",
            Actions = ScheduledActionFlags.OptimizeRamLight
        };

        Assert.True(rule.IsWindowsScheduledTask);
        Assert.True(rule.HasEffectiveGlobalHotkey);
        Assert.Contains("يومياً الساعة 21:00", rule.GetFrequencySummaryAr());
        Assert.Contains("Ctrl+Alt+R", rule.GetFrequencySummaryAr());
    }

    [Fact]
    public void ActiveBackgroundFeature_HungAppRescue_DefaultsAndDisplay()
    {
        var settings = new AppSettings();
        Assert.False(settings.HungAppRescueEnabled);
        Assert.False(settings.HasAnyActiveBackgroundFeature);
        Assert.False(settings.UseRamExclusionsInManualClean);

        settings.HungAppRescueEnabled = true;
        settings.HungAppRescueHotkeyCtrl = true;
        settings.HungAppRescueHotkeyAlt = true;
        settings.HungAppRescueHotkeyShift = false;
        settings.HungAppRescueHotkeyKey = "K";

        Assert.True(settings.HasAnyActiveBackgroundFeature);
        Assert.Equal("Ctrl+Alt+K", settings.GetHungAppRescueHotkeyDisplayText());
    }

    [Fact]
    public void ScheduledTaskRule_CustomRamExclusions_PreservedInExportImport()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"wsc_ram_excl_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var exportPath = Path.Combine(tempDir, "ram-excl.wsctasks");
            var rule = new ScheduledTaskRule
            {
                Name = "تنظيف رام مع استثناءات",
                Frequency = ScheduleFrequency.Daily,
                Actions = ScheduledActionFlags.OptimizeRamLight,
                UseCustomRamExclusions = true,
                CustomRamExclusions = ["obs64", "chrome"]
            };

            SchedulerService.ExportRulesToFile([rule], exportPath);
            var parsed = SchedulerService.ImportRulesFromFile(exportPath);

            Assert.Single(parsed);
            Assert.True(parsed[0].UseCustomRamExclusions);
            Assert.Contains("obs64", parsed[0].CustomRamExclusions);
            Assert.Contains("chrome", parsed[0].CustomRamExclusions);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
