using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public class DellBiosTests
{
    [Theory]
    [InlineData("Dell Inc.", true)]
    [InlineData("DELL", true)]
    [InlineData("Dell Computer Corporation", true)]
    [InlineData("HP", false)]
    [InlineData("LENOVO", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsDellManufacturer_DetectsDellAccurately(string? manufacturer, bool expected)
    {
        Assert.Equal(expected, DellBiosService.IsDellManufacturer(manufacturer));
    }

    [Fact]
    public void ParseOutfileIni_ExtractsOnlyRealBiosTokensAndSkipsMetaKeys()
    {
        const string sampleIni = """
            ; Dell Command | Configure INI export
            [cctk]
            sataoperation=ahci
            primarybatterycfg=primacuse
            thermalmanagement=optimized
            fnlockmode=lockmodestd
            customraretoken=foo
            outfile=dump.ini
            valsetuppwd=secret
            help=1
            """;

        var pairs = DellBiosService.ParseOutfileIni(sampleIni);

        Assert.Equal(5, pairs.Count);
        Assert.Equal("ahci", pairs["sataoperation"]);
        Assert.Equal("primacuse", pairs["primarybatterycfg"]);
        Assert.Equal("optimized", pairs["thermalmanagement"]);
        Assert.Equal("lockmodestd", pairs["fnlockmode"]);
        Assert.Equal("foo", pairs["customraretoken"]);
        Assert.False(pairs.ContainsKey("outfile"));
        Assert.False(pairs.ContainsKey("valsetuppwd"));
        Assert.False(pairs.ContainsKey("help"));
    }

    [Fact]
    public void BuildLiveOptions_ExcludesUnsupportedCatalogOptionsAndIncludesRareLiveTokens()
    {
        var livePairs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["sataoperation"] = "ahci",
            ["primarybatterycfg"] = "adaptive",
            ["rareprecisionoption"] = "enabled"
        };

        var options = DellBiosService.BuildLiveOptions(
            livePairs,
            setupPwdState: (IsSupported: true, IsSet: false),
            sysPwdState: (IsSupported: false, IsSet: false));

        // يجب أن يحتوي فقط على الخيارات الموجودة فعلياً (3 من INI + setuppwd المدعوم فقط = 4)
        Assert.Equal(4, options.Count);
        Assert.Contains(options, o => o.Token == "sataoperation" && o.Category == DellBiosCategory.SystemAndPorts);
        Assert.Contains(options, o => o.Token == "primarybatterycfg" && o.Category == DellBiosCategory.PowerAndBattery);
        Assert.Contains(options, o => o.Token == "rareprecisionoption" && o.Category == DellBiosCategory.AdvancedAndOther && !o.IsCataloged);
        Assert.Contains(options, o => o.Token == "setuppwd" && o.CurrentValue == "غير مضبوطة");

        // خيار غير مدعوم على هذا الجهاز (مثل camera) يجب ألا يظهر أصلاً
        Assert.DoesNotContain(options, o => o.Token.Equals("camera", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(options, o => o.Token.Equals("syspwd", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ParseOptionHelpOutput_PrefersMachineSupportedPlusValuesOnly()
    {
        const string sampleHelp = """
            Description: Configures SATA operation mode.
            Usage: cctk --sataoperation=<ahci|raid|ata|disabled>
            +ahci
            +raid
            -ata
            +disabled
            """;

        var info = DellBiosService.ParseOptionHelpOutput(sampleHelp, "sataoperation");

        Assert.False(info.IsReadOnly);
        Assert.Contains("SATA operation", info.Description);
        Assert.Equal(["ahci", "raid", "disabled"], info.SupportedValues);
        Assert.DoesNotContain("ata", info.SupportedValues);
    }

    [Fact]
    public void ParseOptionHelpOutput_ParsesUsagePipeFallbackAndReadOnly()
    {
        const string usageHelp = """
            Description: Configures fastboot speed.
            Usage: cctk --fastboot=<minimal|thorough|auto>
            """;

        var info = DellBiosService.ParseOptionHelpOutput(usageHelp, "fastboot");
        Assert.Equal(["minimal", "thorough", "auto"], info.SupportedValues);
        Assert.False(info.IsReadOnly);

        const string roHelp = "Description: Displays BIOS version. This option is Read-Only and cannot be modified.";
        var roInfo = DellBiosService.ParseOptionHelpOutput(roHelp, "biosver");
        Assert.True(roInfo.IsReadOnly);
    }

    [Fact]
    public void ParseBootOrderOutput_ParsesActiveBootListAndDevices()
    {
        const string sampleBoot = """
            Active Boot List : uefi
            DeviceType   OrderNumber   Device      Status     Description
            -------------------------------------------------------------
            1            UEFI          uefi.1      Enabled    Windows Boot Manager
            2            UEFI          uefi.2      Disabled   UEFI IPv4 Network
            """;

        var state = DellBiosService.ParseBootOrderOutput(sampleBoot);

        Assert.True(state.IsSupported);
        Assert.Equal("uefi", state.ActiveBootList);
        Assert.Equal(2, state.Items.Count);
        Assert.Equal("uefi.1", state.Items[0].DeviceKey);
        Assert.True(state.Items[0].IsEnabled);
        Assert.Equal("Windows Boot Manager", state.Items[0].Name);
        Assert.Equal("uefi.2", state.Items[1].DeviceKey);
        Assert.False(state.Items[1].IsEnabled);
    }

    [Fact]
    public void ParseWingetInstallerYaml_ValidatesDellHostAndSha256()
    {
        const string validYaml = """
            PackageIdentifier: Dell.CommandConfigure
            PackageVersion: 5.2.1.16
            Installers:
            - Architecture: x64
              InstallerUrl: https://dl.dell.com/FOLDER13914977M/1/Dell-Command-Configure-Application_5RNW8_WIN64_5.2.1.16_A00.EXE
              InstallerSha256: 521FAFC70F7F587B49B3F48CCD5FD24474320A43F34ACDF4CC6A72ED22A1E648
            """;

        var parsed = DellBiosService.ParseWingetInstallerYaml(validYaml);
        Assert.NotNull(parsed);
        Assert.Equal("5.2.1.16", parsed!.Version);
        Assert.Equal("521FAFC70F7F587B49B3F48CCD5FD24474320A43F34ACDF4CC6A72ED22A1E648", parsed.Sha256);

        // رفض أي نطاق خارج dl.dell.com
        var untrustedYaml = validYaml.Replace("dl.dell.com", "evil.example.com");
        Assert.Null(DellBiosService.ParseWingetInstallerYaml(untrustedYaml));

        // رفض HTTP غير المشفّر
        var httpYaml = validYaml.Replace("https://", "http://");
        Assert.Null(DellBiosService.ParseWingetInstallerYaml(httpYaml));
    }

    [Theory]
    [InlineData("sataoperation")]
    [InlineData("secureboot")]
    [InlineData("tpmsecurity")]
    [InlineData("audio")]
    [InlineData("internalspeaker")]
    [InlineData("setuppwd")]
    [InlineData("syspwd")]
    [InlineData("absolute")]
    [InlineData("cmosdefaults")]
    [InlineData("wipenextboot")]
    public void Catalog_HighSensitivityOptionsHaveDetailedArabicWarnings(string token)
    {
        var meta = DellBiosCatalog.Find(token);
        Assert.NotNull(meta);
        Assert.Equal(DellBiosRiskLevel.High, meta!.RiskLevel);
        Assert.False(string.IsNullOrWhiteSpace(meta.TitleAr));
        Assert.False(string.IsNullOrWhiteSpace(meta.WarningAr));
    }

    [Fact]
    public void Catalog_TranslatesValuesAndCctkErrorsClearlyInArabic()
    {
        Assert.Contains("مفعّل", DellBiosCatalog.TranslateValueAr("enable"));
        Assert.Contains("AHCI", DellBiosCatalog.TranslateValueAr("ahci"));
        Assert.Contains("الشاحن", DellBiosCatalog.TranslateValueAr("primacuse"));

        Assert.Contains("كلمة مرور", DellBiosCatalog.TranslateErrorAr(191, "Setup Password is required"));
        Assert.Contains("غير صحيحة", DellBiosCatalog.TranslateErrorAr(194, "incorrect password"));
        Assert.Contains("TPM", DellBiosCatalog.TranslateErrorAr(202, "cannot be modified when TPM is OFF"));
    }

    [Fact]
    public void LiveOption_TracksPendingChangeAccurately()
    {
        var opt = new DellBiosLiveOption
        {
            Token = "thermalmanagement",
            CurrentValue = "optimized",
            Metadata = DellBiosCatalog.Find("thermalmanagement")
        };

        Assert.False(opt.HasPendingChange);

        opt.PendingValue = "OPTIMIZED";
        Assert.False(opt.HasPendingChange);

        opt.PendingValue = "cool";
        Assert.True(opt.HasPendingChange);
        Assert.Equal("cool", opt.EffectiveValue);
    }

    [Fact]
    public void RollbackService_RecordsDellBiosEntry()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"wsc_dell_rb_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var store = new SettingsStore(tempDir);
            var settings = new AppSettings();
            var rollback = new RollbackService();

            rollback.Record(settings, store, new RollbackEntry
            {
                Kind = RollbackKind.DellBios,
                TitleAr = "تعديل بايوس ديل: وضع التبريد وإدارة الحرارة والمراوح",
                RestoreDescriptionAr = "إعادة وضع التبريد إلى متوازن (optimized)",
                TargetKey = "thermalmanagement",
                PreviousValue = "optimized"
            });

            var reloaded = store.Load();
            Assert.Single(reloaded.RollbackJournal);
            Assert.Equal(RollbackKind.DellBios, reloaded.RollbackJournal[0].Kind);
            Assert.Equal("thermalmanagement", reloaded.RollbackJournal[0].TargetKey);
            Assert.Equal("optimized", reloaded.RollbackJournal[0].PreviousValue);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ParseHelpCommandList_SeparatesEditableAndReadOnlyTokensAndExcludesCliMeta()
    {
        const string sampleHelp = """
            Note: Commands with * Symbol are Read-Only BIOS Features.

                --AdminSetupLockout             --EnclaveSize                   --SoftGuardEn
                --AdvBatteryChargeCfg           --HddPwd                        --SvcTag*
                --BiosVer*                      --SetupPwd                      --SysPwd
                -H or --help                    -O or --outfile                 --ValSetupPwd
                --UsbEmuNoUsbBoot               --PrimaryBattChargeCfg          --Uuid*
            """;

        var (editable, readOnly) = DellBiosService.ParseHelpCommandList(sampleHelp);

        Assert.Contains("EnclaveSize", editable);
        Assert.Contains("HddPwd", editable);
        Assert.Contains("SetupPwd", editable);
        Assert.Contains("SysPwd", editable);
        Assert.Contains("UsbEmuNoUsbBoot", editable);
        Assert.Contains("PrimaryBattChargeCfg", editable);

        Assert.Contains("BiosVer", readOnly);
        Assert.Contains("SvcTag", readOnly);
        Assert.Contains("Uuid", readOnly);

        Assert.DoesNotContain("help", editable, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("outfile", editable, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("ValSetupPwd", editable, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void ParseDirectQueryValue_ParsesValidTokenAndRejectsErrors()
    {
        Assert.Equal("Enabled", DellBiosService.ParseDirectQueryValue("SwitchableGraphics=Enabled\r\n", "switchablegraphics"));
        Assert.Equal("Custom:90-97", DellBiosService.ParseDirectQueryValue("PrimaryBattChargeCfg=Custom:90-97", "PrimaryBattChargeCfg"));
        Assert.Null(DellBiosService.ParseDirectQueryValue("The option 'ThermalManagement' is not available", "ThermalManagement"));
        Assert.Null(DellBiosService.ParseDirectQueryValue("Usage error.\r\n", "HyperThreading"));
        Assert.Null(DellBiosService.ParseDirectQueryValue("Option 'setuppwd' requires an argument.", "setuppwd"));
    }

    [Fact]
    public void ParseBootOrderFromIniFallback_ParsesPrecisionUefiBootOrderLines()
    {
        const string ini = """
            [cctk]
            BootOrder=activebootlist,uefi
            BootOrder=uefitype,+hdd,-usb
            """;

        var state = DellBiosService.ParseBootOrderFromIniFallback(ini);

        Assert.True(state.IsSupported);
        Assert.Equal("uefi", state.ActiveBootList);
        Assert.Equal(2, state.Items.Count);
        Assert.Equal("hdd", state.Items[0].DeviceKey);
        Assert.True(state.Items[0].IsEnabled);
        Assert.Equal("usb", state.Items[1].DeviceKey);
        Assert.False(state.Items[1].IsEnabled);
    }

    [Fact]
    public void InferFallbackValues_GeneratesDropdownValuesForNumericRangeAndBinaryOptions()
    {
        var hourMeta = DellBiosCatalog.Find("autoonhr");
        Assert.NotNull(hourMeta);
        Assert.Equal(DellBiosValueKind.NumericRange, hourMeta!.ValueKind);

        var hours = DellBiosService.InferFallbackValues("0", hourMeta);
        Assert.Equal(24, hours.Count);
        Assert.Equal("0", hours[0]);
        Assert.Equal("23", hours[^1]);

        var inferredEnabled = DellBiosService.InferFallbackValues("Enabled", null);
        Assert.Equal(["Enable", "Disable"], inferredEnabled);

        var inferredKeep = DellBiosService.InferFallbackValues("Keep", null);
        Assert.Equal(["Keep", "Clear"], inferredKeep);

        Assert.Equal("Disable", DellBiosService.GetAlternateCliValue("Disabled"));
        Assert.Equal("Disabled", DellBiosService.GetAlternateCliValue("Disable"));
        Assert.Equal("Enable", DellBiosService.GetAlternateCliValue("Enabled"));
        Assert.Equal("Enabled", DellBiosService.GetAlternateCliValue("Enable"));
        Assert.Null(DellBiosService.GetAlternateCliValue("Raid"));

        Assert.True(DellBiosLiveOption.AreValuesEquivalent("Enabled", "Enable"));
        Assert.True(DellBiosLiveOption.AreValuesEquivalent("Disabled", "Disable"));
        Assert.False(DellBiosLiveOption.AreValuesEquivalent("Enabled", "Disable"));
    }

    [Fact]
    public void Catalog_FormatsPrimaryBatteryCustomAndPrecisionTokens()
    {
        var formatted = DellBiosCatalog.TranslateValueAr("Custom:90-97", DellBiosCatalog.Find("PrimaryBattChargeCfg"));
        Assert.Contains("90%", formatted);
        Assert.Contains("97%", formatted);

        Assert.Equal(DellBiosValueKind.PrimaryBatteryCharge, DellBiosCatalog.Find("PrimaryBattChargeCfg")!.ValueKind);
        Assert.Equal(DellBiosCategory.BootAndStartup, DellBiosCatalog.Find("Fastboot")!.Category);
        Assert.NotNull(DellBiosCatalog.Find("EmbSataRaid"));
        Assert.NotNull(DellBiosCatalog.Find("FanCtrlOvrd"));
        Assert.NotNull(DellBiosCatalog.Find("BiosRcvrFrmHdd"));
        Assert.NotNull(DellBiosCatalog.Find("EnclaveSize"));
        Assert.Equal(DellBiosValueKind.Password, DellBiosCatalog.Find("HddPwd")!.ValueKind);
    }

    [Fact]
    public void ScanCache_RoundTripsAndInvalidatesOnBiosVersionChange()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"wsc_dell_cache_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var scan = new DellBiosScanResult
            {
                Success = true,
                SystemInfo = new DellSystemDetectionResult
                {
                    IsDell = true,
                    Manufacturer = "Dell Inc.",
                    Model = "Precision 7520",
                    BiosVersion = "1.40.0"
                },
                CctkVersion = "4.11.1",
                CctkExePath = @"C:\Program Files (x86)\Dell\Command Configure\X86_64\cctk.exe",
                ScannedAtUtc = DateTimeOffset.UtcNow,
                DiscoveredFromHelpCount = 3,
                Options =
                [
                    new DellBiosLiveOption
                    {
                        Token = "PrimaryBattChargeCfg",
                        CurrentValue = "Custom:90-97",
                        SupportedValues = ["Adaptive", "Standard", "ExpressCharge", "PrimAcUse", "Custom"],
                        IsSupportedValuesLoaded = true,
                        Metadata = DellBiosCatalog.Find("PrimaryBattChargeCfg")
                    }
                ]
            };

            DellBiosService.SaveScanCache(tempDir, scan);

            var loaded = DellBiosService.TryLoadScanCache(tempDir, scan.CctkExePath, scan.SystemInfo);
            Assert.NotNull(loaded);
            Assert.True(loaded!.LoadedFromCache);
            Assert.Single(loaded.Options);
            Assert.Equal("Custom:90-97", loaded.Options[0].CurrentValue);
            Assert.Equal(5, loaded.Options[0].SupportedValues.Count);

            // عند تغيّر إصدار البايوس يجب تجاهل الكاش القديم
            var newerBios = new DellSystemDetectionResult
            {
                IsDell = true,
                Model = "Precision 7520",
                BiosVersion = "1.41.0"
            };
            Assert.Null(DellBiosService.TryLoadScanCache(tempDir, scan.CctkExePath, newerBios));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
