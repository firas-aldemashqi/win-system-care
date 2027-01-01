using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public class DriverManagementTests
{
    [Fact]
    public void DriverBackupCrypto_AutoEncryption_RoundTripsAndHidesPayload()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wsc_drv_test_{Guid.NewGuid():N}");
        var srcDir = Path.Combine(root, "src");
        var outDir = Path.Combine(root, "out");
        var archivePath = Path.Combine(root, "test-auto.wscdrv");

        try
        {
            var drv1 = Path.Combine(srcDir, "netwtw08.inf_amd64_1111");
            var drv2 = Path.Combine(srcDir, "rtkvhd64.inf_amd64_2222");
            Directory.CreateDirectory(drv1);
            Directory.CreateDirectory(drv2);

            File.WriteAllText(Path.Combine(drv1, "netwtw08.inf"), "UNIQUE_WIFI_DRIVER_PAYLOAD_12345");
            File.WriteAllText(Path.Combine(drv1, "netwtw08.sys"), "BINARY_WIFI_SYS_CONTENT");
            File.WriteAllText(Path.Combine(drv2, "rtkvhd64.inf"), "UNIQUE_AUDIO_DRIVER_PAYLOAD_67890");

            var manifest = DriverManagementService.BuildManifestFromExportDirectory(
                srcDir,
                new Dictionary<string, DriverManagementService.PnpDriverMeta>(StringComparer.OrdinalIgnoreCase),
                DriverBackupProtectionMode.Auto);
            manifest.DeviceModel = "Precision 7520";

            DriverBackupCrypto.CreateProtectedArchive(srcDir, archivePath, manifest, DriverBackupProtectionMode.Auto);

            Assert.True(File.Exists(archivePath));

            // التحقق من أن المحتوى مشفر فعلياً ولا يظهر نصياً داخل الملف
            var rawBytes = File.ReadAllText(archivePath);
            Assert.DoesNotContain("UNIQUE_WIFI_DRIVER_PAYLOAD_12345", rawBytes);
            Assert.DoesNotContain("BINARY_WIFI_SYS_CONTENT", rawBytes);

            // قراءة الترويسة الفورية بدون فك التشفير
            var readManifest = DriverBackupCrypto.ReadManifest(archivePath);
            Assert.Equal("Precision 7520", readManifest.DeviceModel);
            Assert.Equal(DriverBackupProtectionMode.Auto, readManifest.ProtectionMode);
            Assert.Equal(2, readManifest.DriverCount);

            // فك التشفير الآلي والاستعادة
            var extract = DriverBackupCrypto.ExtractProtectedArchive(archivePath, outDir);
            Assert.True(extract.Success);
            Assert.Equal(2, extract.ExtractedInfCount);
            Assert.Equal("UNIQUE_WIFI_DRIVER_PAYLOAD_12345", File.ReadAllText(Path.Combine(outDir, "netwtw08.inf_amd64_1111", "netwtw08.inf")));
            Assert.Equal("UNIQUE_AUDIO_DRIVER_PAYLOAD_67890", File.ReadAllText(Path.Combine(outDir, "rtkvhd64.inf_amd64_2222", "rtkvhd64.inf")));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    public void DriverBackupCrypto_CustomPassword_ValidatesPasswordAndSupportsSelectiveExtract()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wsc_drv_pwd_{Guid.NewGuid():N}");
        var srcDir = Path.Combine(root, "src");
        var outDir = Path.Combine(root, "out");
        var archivePath = Path.Combine(root, "test-pwd.wscdrv");

        try
        {
            var drv1 = Path.Combine(srcDir, "wifi_pkg");
            var drv2 = Path.Combine(srcDir, "audio_pkg");
            Directory.CreateDirectory(drv1);
            Directory.CreateDirectory(drv2);
            File.WriteAllText(Path.Combine(drv1, "wifi.inf"), "WIFI_INF_DATA");
            File.WriteAllText(Path.Combine(drv2, "audio.inf"), "AUDIO_INF_DATA");

            var manifest = DriverManagementService.BuildManifestFromExportDirectory(
                srcDir,
                new Dictionary<string, DriverManagementService.PnpDriverMeta>(StringComparer.OrdinalIgnoreCase),
                DriverBackupProtectionMode.CustomPassword);

            DriverBackupCrypto.CreateProtectedArchive(
                srcDir, archivePath, manifest, DriverBackupProtectionMode.CustomPassword, "MyStrong#Pass2027");

            var readManifest = DriverBackupCrypto.ReadManifest(archivePath);
            Assert.Equal(DriverBackupProtectionMode.CustomPassword, readManifest.ProtectionMode);

            // رفض كلمة مرور فارغة
            var emptyRes = DriverBackupCrypto.ExtractProtectedArchive(archivePath, outDir, customPassword: null);
            Assert.False(emptyRes.Success);

            // رفض كلمة مرور خاطئة
            var wrongRes = DriverBackupCrypto.ExtractProtectedArchive(archivePath, outDir, customPassword: "WrongPassword");
            Assert.False(wrongRes.Success);

            // استعادة انتقائية لمجلد واحد فقط بكلمة المرور الصحيحة
            var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "wifi_pkg" };
            var okRes = DriverBackupCrypto.ExtractProtectedArchive(archivePath, outDir, "MyStrong#Pass2027", selected);
            Assert.True(okRes.Success);
            Assert.Equal(1, okRes.ExtractedInfCount);
            Assert.True(File.Exists(Path.Combine(outDir, "wifi_pkg", "wifi.inf")));
            Assert.False(File.Exists(Path.Combine(outDir, "audio_pkg", "audio.inf")));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    public void DriverBackupCrypto_DetectsTamperedArchiveViaHmac()
    {
        var root = Path.Combine(Path.GetTempPath(), $"wsc_drv_tamper_{Guid.NewGuid():N}");
        var srcDir = Path.Combine(root, "src");
        var outDir = Path.Combine(root, "out");
        var archivePath = Path.Combine(root, "tamper.wscdrv");

        try
        {
            var drv = Path.Combine(srcDir, "pkg1");
            Directory.CreateDirectory(drv);
            File.WriteAllText(Path.Combine(drv, "sample.inf"), "SAMPLE_DRIVER_DATA");

            var manifest = DriverManagementService.BuildManifestFromExportDirectory(
                srcDir,
                new Dictionary<string, DriverManagementService.PnpDriverMeta>(StringComparer.OrdinalIgnoreCase),
                DriverBackupProtectionMode.Auto);

            DriverBackupCrypto.CreateProtectedArchive(srcDir, archivePath, manifest, DriverBackupProtectionMode.Auto);

            // تعديل بايت واحد في نهاية الملف المشفّر
            var bytes = File.ReadAllBytes(archivePath);
            bytes[^1] ^= 0xFF;
            File.WriteAllBytes(archivePath, bytes);

            var res = DriverBackupCrypto.ExtractProtectedArchive(archivePath, outDir);
            Assert.False(res.Success);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ParsePnpUtilEnumDrivers_ExtractsDriverMetadataAccurately()
    {
        const string sample = """
            Microsoft PnP Utility

            Published Name:     oem12.inf
            Original Name:      rtkvhd64.inf
            Provider Name:      Realtek Semiconductor Corp.
            Class Name:         MEDIA
            Class GUID:         {4d36e96c-e325-11ce-bfc1-08002be10318}
            Driver Version:     06/18/2024 6.0.9694.1
            Signer Name:        Microsoft Windows Hardware Compatibility Publisher

            Published Name:     oem15.inf
            Original Name:      netwtw08.inf
            Provider Name:      Intel
            Class Name:         Net
            Driver Version:     09/01/2024 23.80.0.7
            """;

        var map = DriverManagementService.ParsePnpUtilEnumDrivers(sample);

        Assert.True(map.ContainsKey("rtkvhd64.inf"));
        Assert.Equal("Realtek Semiconductor Corp.", map["rtkvhd64.inf"].Provider);
        Assert.Equal("MEDIA", map["rtkvhd64.inf"].ClassName);
        Assert.Equal("6.0.9694.1", map["rtkvhd64.inf"].Version);
        Assert.Equal("06/18/2024", map["rtkvhd64.inf"].Date);

        Assert.True(map.ContainsKey("netwtw08.inf"));
        Assert.Equal("Intel", map["netwtw08.inf"].Provider);
    }

    [Fact]
    public void ParseWindowsUpdateDriversJson_ParsesAndSortsRecommendedBeforeOptional()
    {
        const string json = """
            [
              {
                "UpdateId": "id-opt",
                "Title": "Realtek - MEDIA - 6.0.9694.1",
                "Manufacturer": "Realtek",
                "DriverClass": "MEDIA",
                "DriverVerDate": "2024-06-18",
                "MaxDownloadSizeBytes": 45000000,
                "IsOptional": true,
                "MayRequireRestart": true
              },
              {
                "UpdateId": "id-rec",
                "Title": "Intel - Net - 23.80.0.7",
                "Manufacturer": "Intel",
                "DriverClass": "Net",
                "DriverVerDate": "2024-09-01",
                "MaxDownloadSizeBytes": 12000000,
                "IsOptional": false,
                "MayRequireRestart": false
              }
            ]
            """;

        var list = DriverManagementService.ParseWindowsUpdateDriversJson(json);

        Assert.Equal(2, list.Count);
        Assert.Equal("id-rec", list[0].UpdateId);
        Assert.False(list[0].IsOptional);
        Assert.False(list[0].IsSensitiveAudioOrDisplay);

        Assert.Equal("id-opt", list[1].UpdateId);
        Assert.True(list[1].IsOptional);
        Assert.True(list[1].IsSensitiveAudioOrDisplay);
    }

    [Fact]
    public void BuildInstalledDriverEntries_DeduplicatesByPublishedNameAndSortsByClass()
    {
        const string sample = "Published Name:     oem12.inf\r\n" +
                              "Original Name:      rtkvhd64.inf\r\n" +
                              "Provider Name:      Realtek\r\n" +
                              "Class Name:         MEDIA\r\n" +
                              "Driver Version:     06/18/2024 6.0.9694.1\r\n\r\n" +
                              "Published Name:     oem15.inf\r\n" +
                              "Original Name:      netwtw08.inf\r\n" +
                              "Provider Name:      Intel\r\n" +
                              "Class Name:         Net\r\n" +
                              "Driver Version:     09/01/2024 23.80.0.7\r\n";

        var map = DriverManagementService.ParsePnpUtilEnumDrivers(sample);
        var entries = DriverManagementService.BuildInstalledDriverEntries(map);

        Assert.Equal(2, entries.Count);
        Assert.Equal("oem12.inf", entries[0].PublishedName);
        Assert.Equal("rtkvhd64.inf", entries[0].InfFileName);
        Assert.Equal("MEDIA", entries[0].ClassName);
        Assert.Equal("oem15.inf", entries[1].PublishedName);
        Assert.Equal("Net", entries[1].ClassName);
    }

    [Fact]
    public void SchedulerService_BuildRegisterTaskScript_SupportsSystemWideMode()
    {
        var rule = new ScheduledTaskRule
        {
            Id = "clean01",
            Name = "تنظيف يومي",
            Frequency = ScheduleFrequency.OnLogon,
            IsEnabled = true
        };

        var userScript = SchedulerService.BuildRegisterTaskPowerShellScript(rule, @"C:\Program Files\WinSystemCare\WinSystemCare.exe", runAsSystem: false);
        Assert.Contains("-UserId $env:USERNAME -LogonType Interactive -RunLevel Highest", userScript);
        Assert.Contains("-AtLogOn", userScript);

        var sysScript = SchedulerService.BuildRegisterTaskPowerShellScript(
            rule,
            @"C:\Program Files\WinSystemCare\WinSystemCare.exe",
            runAsSystem: true,
            dataDirectory: @"C:\Users\Firas\AppData\Local\WinSystemCare");
        Assert.Contains("NT AUTHORITY\\SYSTEM", sysScript);
        Assert.Contains("-LogonType ServiceAccount -RunLevel Highest", sysScript);
        Assert.Contains("-AtStartup", sysScript);
        Assert.Contains("--data-dir", sysScript);
    }
}
