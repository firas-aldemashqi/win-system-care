using WinSystemCare.Core.Models;
using WinSystemCare.Core.Safety;
using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public sealed class NewFeaturesTests : IDisposable
{
    private readonly string _tempRoot;

    public NewFeaturesTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"WinSystemCareNewFeat_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true); } catch { }
    }

    [Theory]
    [InlineData("NVDA", @"C:\Program Files (x86)\NVDA\nvda.exe")]
    [InlineData("SecurityHealth", @"%windir%\system32\SecurityHealthSystray.exe")]
    [InlineData("RtkAudUService", @"C:\Windows\System32\RtkAudUService64.exe")]
    [InlineData("WinSystemCare", @"C:\Tools\WinSystemCare.exe")]
    public void StartupPolicy_StrictlyProtectsScreenReadersAudioAndSecurity(string name, string cmd)
    {
        var decision = SafetyPolicy.EvaluateStartupItem(name, cmd);

        Assert.Equal(SafetyLevel.Protected, decision.Level);
        Assert.False(decision.CanExecute);
    }

    [Fact]
    public void StartupPolicy_AllowsDisablingRegularOptionalApp()
    {
        var decision = SafetyPolicy.EvaluateStartupItem("Spotify", @"C:\Users\Me\AppData\Roaming\Spotify\Spotify.exe");

        Assert.Equal(SafetyLevel.Safe, decision.Level);
        Assert.True(decision.CanExecute);
        Assert.False(decision.RequiresConfirmation);
    }

    [Theory]
    [InlineData("NVDA 2024.4", "NV Access")]
    [InlineData("Microsoft Visual C++ 2015-2022 Redistributable", "Microsoft Corporation")]
    [InlineData("Microsoft Windows Desktop Runtime - 8.0.10", "Microsoft Corporation")]
    [InlineData("Realtek High Definition Audio Driver", "Realtek Semiconductor")]
    public void Win32Policy_StrictlyProtectsNvdaRuntimesAndAudio(string displayName, string publisher)
    {
        var decision = SafetyPolicy.EvaluateWin32Program(displayName, publisher);

        Assert.Equal(SafetyLevel.Protected, decision.Level);
        Assert.False(decision.CanExecute);
    }

    [Fact]
    public void Win32UninstallCommandParser_ConvertsMsiInstallToUninstallAndParsesQuotedExe()
    {
        var (exe1, args1) = Win32AppsService.ParseUninstallCommand("MsiExec.exe /I{12345678-ABCD-1234-ABCD-1234567890AB}");
        Assert.Equal("MsiExec.exe", exe1);
        Assert.Contains("/X{12345678-ABCD-1234-ABCD-1234567890AB}", args1);

        var (exe2, args2) = Win32AppsService.ParseUninstallCommand("\"C:\\Program Files\\MyApp\\uninst.exe\" /S");
        Assert.Equal(@"C:\Program Files\MyApp\uninst.exe", exe2);
        Assert.Equal("/S", args2);
    }

    [Fact]
    public async Task FolderSizeAnalyzer_CalculatesAndSortsSubfoldersAndFilesCorrectly()
    {
        var bigDir = Path.Combine(_tempRoot, "BigFolder");
        var smallDir = Path.Combine(_tempRoot, "SmallFolder");
        var excludedDir = Path.Combine(_tempRoot, "ExcludedFolder");
        Directory.CreateDirectory(bigDir);
        Directory.CreateDirectory(smallDir);
        Directory.CreateDirectory(excludedDir);

        await File.WriteAllBytesAsync(Path.Combine(bigDir, "a.bin"), new byte[6000]);
        await File.WriteAllBytesAsync(Path.Combine(smallDir, "b.bin"), new byte[2000]);
        await File.WriteAllBytesAsync(Path.Combine(excludedDir, "c.bin"), new byte[9000]);
        await File.WriteAllBytesAsync(Path.Combine(_tempRoot, "root.bin"), new byte[2000]);

        var svc = new StorageService();
        var items = await svc.AnalyzeFolderSizesAsync(_tempRoot, excludedFolders: [excludedDir]);

        Assert.Equal(3, items.Count);
        Assert.Equal("BigFolder", items[0].Name);
        Assert.Equal(6000, items[0].SizeBytes);
        Assert.Equal(60.0, items[0].PercentOfParent);
        Assert.DoesNotContain(items, i => i.Name == "ExcludedFolder");
    }

    [Fact]
    public void HardwareHealthService_ParsesPowerCfgListOutput()
    {
        const string sample = """
            Existing Power Schemes (* Active)
            -----------------------------------
            Power Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Balanced) *
            Power Scheme GUID: 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  (High performance)
            Power Scheme GUID: a1841308-3541-4fab-bc81-f71556f20b4a  (Power saver)
            """;

        var plans = HardwareHealthService.ParsePowerPlansOutput(sample);

        Assert.Equal(3, plans.Count);
        Assert.True(plans[0].IsActive);
        Assert.Equal("Balanced", plans[0].Name);
        Assert.False(plans[1].IsActive);
        Assert.Equal("High performance", plans[1].Name);
    }

    [Fact]
    public void SettingsStore_ExportsAndImportsFullBackupRoundTrip()
    {
        var store = new SettingsStore(_tempRoot);
        var exportFile = Path.Combine(_tempRoot, "backup.json");

        var original = new AppSettings
        {
            MigratedToUnifiedRulesV2 = true,
            GlobalRamHotkeyEnabled = true,
            AutoRamOptimizeEnabled = true,
            AutoRamThresholdPercent = 88,
            ExcludedStorageFolders = [@"C:\ImportantWork"],
            ScheduledRules =
            [
                new ScheduledTaskRule
                {
                    Name = "صيانة يومية",
                    Actions = ScheduledActionFlags.CleanTempFiles | ScheduledActionFlags.FlushDns
                }
            ]
        };

        store.ExportToFile(original, exportFile);
        var imported = store.ImportFromFile(exportFile);

        Assert.True(imported.GlobalRamHotkeyEnabled);
        Assert.Equal(88, imported.AutoRamThresholdPercent);
        Assert.Contains(@"C:\ImportantWork", imported.ExcludedStorageFolders);
        Assert.Single(imported.ScheduledRules);
        Assert.True(imported.ScheduledRules[0].Actions.HasFlag(ScheduledActionFlags.FlushDns));
    }

    [Fact]
    public void StorageCategories_IncludeWindowsOldUpgradeWithCautionSafety()
    {
        var svc = new StorageService();
        var cats = svc.BuildDefaultCategories();
        var winOld = Assert.Single(cats, c => c.Id == StorageCategoryId.WindowsOldUpgrade);

        Assert.Equal(SafetyLevel.Caution, winOld.Safety);
        Assert.False(winOld.SelectedByDefault);
    }

    [Fact]
    public void BatteryReportXml_ParsesDellBatteryDesignFullCapacityAndCycles()
    {
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <BatteryReport xmlns="http://schemas.microsoft.com/battery/2012">
              <Batteries>
                <Battery>
                  <Id>DELL 12345</Id>
                  <Manufacturer>SMP</Manufacturer>
                  <Chemistry>LION</Chemistry>
                  <DesignCapacity>97003</DesignCapacity>
                  <FullChargeCapacity>77602</FullChargeCapacity>
                  <CycleCount>184</CycleCount>
                </Battery>
              </Batteries>
            </BatteryReport>
            """;

        var parsed = HardwareHealthService.ParseBatteryReportXml(xml);

        Assert.True(parsed.FoundBattery);
        Assert.Equal(97003, parsed.DesignCapacityMwh);
        Assert.Equal(77602, parsed.FullChargeCapacityMwh);
        Assert.Equal(184, parsed.CycleCount);
        Assert.Equal("SMP", parsed.Manufacturer);
        Assert.Equal("LION", parsed.Chemistry);
    }

    [Fact]
    public void PowerPlansCimJson_ParsesArabicAndEnglishPlansCleanly()
    {
        const string json = """
            [
              {"InstanceID":"Microsoft:PowerPlan\\{381b4222-f694-41f0-9685-ff5bb260df2e}","ElementName":"متوازن","IsActive":true},
              {"InstanceID":"Microsoft:PowerPlan\\{8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c}","ElementName":"أداء عالٍ","IsActive":false},
              {"InstanceID":"Microsoft:PowerPlan\\{a1841308-3541-4fab-bc81-f71556f20b4a}","ElementName":"Dell","IsActive":false}
            ]
            """;

        var plans = HardwareHealthService.ParsePowerPlansCimJson(json);

        Assert.Equal(3, plans.Count);
        Assert.Equal("متوازن", plans[0].Name);
        Assert.True(plans[0].IsActive);
        Assert.Equal("381b4222-f694-41f0-9685-ff5bb260df2e", plans[0].Guid);
        Assert.Equal("أداء عالٍ", plans[1].Name);
        Assert.Equal("Dell", plans[2].Name);
    }
}
