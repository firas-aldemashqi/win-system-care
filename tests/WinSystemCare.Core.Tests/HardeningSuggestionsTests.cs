using WinSystemCare.Core.Models;
using WinSystemCare.Core.Safety;
using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public sealed class HardeningSuggestionsTests : IDisposable
{
    private readonly string _tempDir;

    public HardeningSuggestionsTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"wsc_hardening_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    // 1. القائمة المحمية والتحذيرات الصريحة للخدمات المهمة
    [Theory]
    [InlineData("BITS", "تحديثات ويندوز")]
    [InlineData("WpnService", "إشعارات")]
    [InlineData("WpnUserService_12a34", "إشعارات")]
    [InlineData("Themes", "التباين العالي")]
    public void NewlyProtectedServices_AreStrictlyProtectedWithSpecificDescription(string serviceName, string expectedKeyword)
    {
        var decision = SafetyPolicy.EvaluateWindowsService(serviceName, out var descAr);

        Assert.Equal(SafetyLevel.Protected, decision.Level);
        Assert.False(decision.CanExecute);
        Assert.Contains(expectedKeyword, descAr);
    }

    [Theory]
    [InlineData("iphlpsvc", "IPv6")]
    [InlineData("TermService", "RDP")]
    [InlineData("NcaSvc", "DirectAccess")]
    [InlineData("CDPSvc", "الحافظة")]
    [InlineData("CDPUserSvc_98f12", "الحافظة")]
    public void CautionSystemServices_HaveExplicitImpactWarnings_AndAreNotInCuratedOptionalList(string serviceName, string expectedKeyword)
    {
        var decision = SafetyPolicy.EvaluateWindowsService(serviceName, out _);

        Assert.Equal(SafetyLevel.Caution, decision.Level);
        Assert.True(decision.RequiresConfirmation);
        Assert.Contains(expectedKeyword, decision.WarningMessageAr);
        Assert.DoesNotContain(serviceName, SafetyPolicy.GetKnownOptionalServiceNames(), StringComparer.OrdinalIgnoreCase);
    }

    // 2. الكتابة الذرية لملف الإعدادات وكشف التلف الصريح مع حفظ النسخة التالفة
    [Fact]
    public void SettingsStore_SaveCreatesBackupAtomically_WithNoLeftoverTempFiles()
    {
        var store = new SettingsStore(_tempDir);

        var first = new AppSettings
        {
            ServiceBackups = [new ServiceBackupEntry { ServiceName = "SysMain", OriginalStartType = "تلقائي", OriginalStatus = "تعمل" }]
        };
        store.Save(first);

        var second = new AppSettings
        {
            ServiceBackups =
            [
                new ServiceBackupEntry { ServiceName = "SysMain", OriginalStartType = "تلقائي", OriginalStatus = "تعمل" },
                new ServiceBackupEntry { ServiceName = "Spooler", OriginalStartType = "تلقائي", OriginalStatus = "تعمل" }
            ]
        };
        store.Save(second);

        Assert.True(File.Exists(store.SettingsFilePath));
        Assert.True(File.Exists(store.BackupFilePath));
        Assert.Empty(Directory.GetFiles(_tempDir, "*.tmp"));

        var loaded = store.LoadWithDiagnostics();
        Assert.False(loaded.HasError);
        Assert.Equal(2, loaded.Settings.ServiceBackups.Count);
    }

    [Fact]
    public void SettingsStore_CorruptPrimaryFile_RecoversFromBackupAndReportsErrorExplicitly()
    {
        var store = new SettingsStore(_tempDir);

        var v1 = new AppSettings
        {
            ServiceBackups = [new ServiceBackupEntry { ServiceName = "WSearch", OriginalStartType = "تلقائي", OriginalStatus = "تعمل" }]
        };
        store.Save(v1);
        store.Save(v1); // ينشئ settings.json.bak صالحاً

        // إتلاف الملف الرئيسي عمداً
        File.WriteAllText(store.SettingsFilePath, "{ broken json !!!");

        var result = store.LoadWithDiagnostics();

        Assert.True(result.HasError);
        Assert.True(result.LoadedFromBackup);
        Assert.False(result.FellBackToDefaults);
        Assert.False(string.IsNullOrWhiteSpace(result.WarningMessageAr));
        Assert.NotNull(result.CorruptedBackupPath);
        Assert.True(File.Exists(result.CorruptedBackupPath));
        Assert.Single(result.Settings.ServiceBackups);
        Assert.Equal("WSearch", result.Settings.ServiceBackups[0].ServiceName);
    }

    [Fact]
    public void SettingsStore_CorruptPrimaryWithoutBackup_ReportsExplicitFailureAndPreservesCorruptCopy()
    {
        var store = new SettingsStore(_tempDir);
        File.WriteAllText(store.SettingsFilePath, "{ truncated");

        var result = store.LoadWithDiagnostics();

        Assert.True(result.HasError);
        Assert.False(result.LoadedFromBackup);
        Assert.True(result.FellBackToDefaults);
        Assert.False(string.IsNullOrWhiteSpace(result.WarningMessageAr));
        Assert.NotNull(result.CorruptedBackupPath);
        Assert.True(File.Exists(result.CorruptedBackupPath));
        Assert.Equal("{ truncated", File.ReadAllText(result.CorruptedBackupPath!));
    }

    // 3. عناصر بدء التشغيل غير المعروفة ترجع «يتطلب حذراً» لا «آمن»
    [Theory]
    [InlineData("SomeUnknownAgent", @"C:\Program Files\Vendor\agent.exe")]
    [InlineData("CustomAntivirusTray", @"C:\Program Files\CustomAV\tray.exe")]
    [InlineData("MysteryUtility", @"C:\Tools\mystery.exe")]
    public void StartupPolicy_UnknownItems_DefaultToCautionNotSafe(string name, string command)
    {
        var decision = SafetyPolicy.EvaluateStartupItem(name, command);

        Assert.Equal(SafetyLevel.Caution, decision.Level);
        Assert.True(decision.CanExecute);
        Assert.True(decision.RequiresConfirmation);
    }

    [Theory]
    [InlineData("Spotify", @"C:\Users\Me\AppData\Roaming\Spotify\Spotify.exe")]
    [InlineData("Discord", @"C:\Users\Me\AppData\Local\Discord\Update.exe --processStart Discord.exe")]
    [InlineData("Steam", @"C:\Program Files (x86)\Steam\steam.exe -silent")]
    [InlineData("Telegram", @"C:\Users\Me\AppData\Roaming\Telegram Desktop\Telegram.exe")]
    public void StartupPolicy_KnownOptionalApps_AreMarkedSafe(string name, string command)
    {
        var decision = SafetyPolicy.EvaluateStartupItem(name, command);

        Assert.Equal(SafetyLevel.Safe, decision.Level);
        Assert.False(decision.RequiresConfirmation);
    }

    // 4. مقياس انخفاض الرام الفوري المؤقت
    [Fact]
    public void RamCleanResult_ImmediateUsedDropBytes_ComputesNonNegativeDelta()
    {
        var dropped = new RamCleanResult { BeforeUsedBytes = 6_000_000_000, AfterUsedBytes = 5_200_000_000 };
        Assert.Equal(800_000_000, dropped.ImmediateUsedDropBytes);
        Assert.Equal(dropped.ImmediateUsedDropBytes, dropped.FreedBytes);

        var increased = new RamCleanResult { BeforeUsedBytes = 5_000_000_000, AfterUsedBytes = 5_400_000_000 };
        Assert.Equal(0, increased.ImmediateUsedDropBytes);
    }

    // 5. تخصيص الاختصار العالمي وفحص نتيجة RegisterHotKey واقتراح بديل عند التعارض
    [Fact]
    public void GlobalHotkeyHelper_ValidatesModifiersAndKeys()
    {
        Assert.True(GlobalHotkeyHelper.TryCreateSpec(true, true, false, "m", out var spec, out var err));
        Assert.Null(err);
        Assert.NotNull(spec);
        Assert.Equal("Ctrl+Alt+M", spec!.DisplayText);
        Assert.Equal((uint)'M', spec.VirtualKey);

        Assert.True(GlobalHotkeyHelper.TryCreateSpec(false, false, true, "F9", out var shiftFn, out _));
        Assert.Equal("Shift+F9", shiftFn!.DisplayText);

        // رفض مفتاح بدون معدِّل أو Shift+حرف حتى لا يعطل الكتابة
        Assert.False(GlobalHotkeyHelper.TryCreateSpec(false, false, false, "M", out _, out var bareErr));
        Assert.False(string.IsNullOrWhiteSpace(bareErr));
        Assert.False(GlobalHotkeyHelper.TryCreateSpec(false, false, true, "M", out _, out var shiftLetterErr));
        Assert.False(string.IsNullOrWhiteSpace(shiftLetterErr));
        Assert.False(GlobalHotkeyHelper.TryCreateSpec(true, false, false, "InvalidKey", out _, out _));
    }

    [Fact]
    public void GlobalHotkeyHelper_WhenRegistrationFails_ReportsNotRegisteredAndSuggestsAvailableAlternative()
    {
        var desired = GlobalHotkeyHelper.DefaultSpec; // Ctrl+Alt+M
        var candidates = GlobalHotkeyHelper.GetAlternativeCandidates(desired);
        Assert.True(candidates.Count >= 2);

        var busyCandidate = candidates[0];
        var freeCandidate = candidates[1];
        int unregisterCalls = 0;

        var result = GlobalHotkeyHelper.RegisterWithConflictDetection(
            enabled: true,
            desired: desired,
            registerAttempt: (mods, vk) => mods == freeCandidate.Modifiers && vk == freeCandidate.VirtualKey,
            unregisterAction: () => unregisterCalls++);

        Assert.True(result.Enabled);
        Assert.False(result.Registered);
        Assert.Equal(freeCandidate, result.SuggestedAlternative);
        Assert.NotEqual(busyCandidate, result.SuggestedAlternative);
        Assert.Equal(1, unregisterCalls); // فك التسجيل التجريبي فوراً بعد التحقق من توفر البديل
        Assert.Contains("لم يُسجَّل", result.StatusSummaryAr);
        Assert.DoesNotContain("مفعّل", result.StatusSummaryAr);
        Assert.Contains(freeCandidate.DisplayText, result.StatusSummaryAr);
        Assert.Contains(freeCandidate.DisplayText, result.ErrorMessageAr);
    }

    [Fact]
    public void GlobalHotkeyHelper_WhenDisabledOrSucceeded_ReportsTruthfulStatus()
    {
        var customSettings = new AppSettings
        {
            GlobalRamHotkeyEnabled = true,
            GlobalRamHotkeyCtrl = true,
            GlobalRamHotkeyAlt = false,
            GlobalRamHotkeyShift = true,
            GlobalRamHotkeyKey = "F9"
        };
        var spec = GlobalHotkeyHelper.FromSettings(customSettings);
        Assert.Equal("Ctrl+Shift+F9", spec.DisplayText);

        var okResult = GlobalHotkeyHelper.RegisterWithConflictDetection(
            enabled: true,
            desired: spec,
            registerAttempt: (_, _) => true,
            unregisterAction: () => { });

        Assert.True(okResult.Registered);
        Assert.Null(okResult.SuggestedAlternative);
        Assert.Contains("مفعّل", okResult.StatusSummaryAr);

        bool attemptedWhenDisabled = false;
        var disabledResult = GlobalHotkeyHelper.RegisterWithConflictDetection(
            enabled: false,
            desired: spec,
            registerAttempt: (_, _) => { attemptedWhenDisabled = true; return true; },
            unregisterAction: () => { });

        Assert.False(attemptedWhenDisabled);
        Assert.False(disabledResult.Enabled);
        Assert.False(disabledResult.Registered);
        Assert.Contains("متوقف", disabledResult.StatusSummaryAr);
    }
}
