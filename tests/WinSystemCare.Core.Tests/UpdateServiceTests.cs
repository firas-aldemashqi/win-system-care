using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public sealed class UpdateServiceTests
{
    private const string SampleReleaseJson = """
        {
          "tag_name": "v1.7.2",
          "name": "أداة صيانة النظام v1.7.2",
          "body": "- مثبّت رسمي خفيف WinSystemCare-Light-Setup.exe\n- كل نسخة تحدّث نفسها تلقائياً",
          "published_at": "2026-12-31T13:50:00Z",
          "html_url": "https://github.com/firas-aldemashqi/win-system-care/releases/tag/v1.7.2",
          "assets": [
            {
              "name": "WinSystemCare-Light-Setup.exe",
              "size": 1500000,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.7.2/WinSystemCare-Light-Setup.exe"
            },
            {
              "name": "WinSystemCare-Setup.exe",
              "size": 51000000,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.7.2/WinSystemCare-Setup.exe"
            },
            {
              "name": "WinSystemCare.exe",
              "size": 162000000,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.7.2/WinSystemCare.exe"
            },
            {
              "name": "WinSystemCare-Light.exe",
              "size": 920000,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.7.2/WinSystemCare-Light.exe"
            },
            {
              "name": "SHA256SUMS.txt",
              "size": 267,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.7.2/SHA256SUMS.txt"
            }
          ]
        }
        """;

    [Fact]
    public void ParseLatestReleaseJson_DetectsNewerVersionAndMatchesStandaloneAsset()
    {
        var result = UpdateService.ParseLatestReleaseJson(SampleReleaseJson, new Version(1, 4, 0), isLightEdition: false);

        Assert.True(result.Success);
        Assert.True(result.IsUpdateAvailable);
        Assert.Equal("v1.7.2", result.LatestTag);
        Assert.Equal("WinSystemCare.exe", result.AssetFileName);
        Assert.EndsWith("/WinSystemCare.exe", result.AssetDownloadUrl);
        Assert.NotNull(result.ChecksumFileUrl);
        Assert.Contains("مثبّت رسمي خفيف", result.ReleaseNotes);
    }

    [Fact]
    public void ParseLatestReleaseJson_MatchesFullSetupAssetWhenInstalledFull()
    {
        var result = UpdateService.ParseLatestReleaseJson(SampleReleaseJson, new Version(1, 7, 1), AppInstallMode.InstalledSetup);

        Assert.True(result.Success);
        Assert.True(result.IsUpdateAvailable);
        Assert.Equal("WinSystemCare-Setup.exe", result.AssetFileName);
        Assert.EndsWith("/WinSystemCare-Setup.exe", result.AssetDownloadUrl);
    }

    [Fact]
    public void ParseLatestReleaseJson_MatchesLightSetupAssetWhenInstalledLight()
    {
        var result = UpdateService.ParseLatestReleaseJson(SampleReleaseJson, new Version(1, 7, 1), AppInstallMode.InstalledSetupLight);

        Assert.True(result.Success);
        Assert.True(result.IsUpdateAvailable);
        Assert.Equal("WinSystemCare-Light-Setup.exe", result.AssetFileName);
        Assert.EndsWith("/WinSystemCare-Light-Setup.exe", result.AssetDownloadUrl);
    }

    [Fact]
    public void ParseLatestReleaseJson_MatchesLightEditionAssetWhenRunningPortableLight()
    {
        var result = UpdateService.ParseLatestReleaseJson(SampleReleaseJson, new Version(1, 4, 0), isLightEdition: true);

        Assert.True(result.Success);
        Assert.True(result.IsUpdateAvailable);
        Assert.Equal("WinSystemCare-Light.exe", result.AssetFileName);
        Assert.EndsWith("/WinSystemCare-Light.exe", result.AssetDownloadUrl);
    }

    [Fact]
    public void ParseLatestReleaseJson_ReportsUpToDateWhenSameOrNewer()
    {
        var same = UpdateService.ParseLatestReleaseJson(SampleReleaseJson, new Version(1, 7, 2), AppInstallMode.InstalledSetupLight);
        Assert.True(same.Success);
        Assert.False(same.IsUpdateAvailable);

        var newer = UpdateService.ParseLatestReleaseJson(SampleReleaseJson, new Version(1, 8, 0), AppInstallMode.InstalledSetup);
        Assert.True(newer.Success);
        Assert.False(newer.IsUpdateAvailable);
    }

    [Fact]
    public void ParseSha256ForFile_ExtractsExactHashForTargetAsset()
    {
        const string sums = """
            3333333344444444555555556666666677777777888888889999999900000000  WinSystemCare-Light-Setup.exe
            2222222233333333444444445555555566666666777777778888888899999999  WinSystemCare-Setup.exe
            ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789  WinSystemCare.exe
            """;

        Assert.Equal("3333333344444444555555556666666677777777888888889999999900000000", UpdateService.ParseSha256ForFile(sums, "WinSystemCare-Light-Setup.exe"));
        Assert.Equal("2222222233333333444444445555555566666666777777778888888899999999", UpdateService.ParseSha256ForFile(sums, "WinSystemCare-Setup.exe"));
        Assert.Equal("ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789", UpdateService.ParseSha256ForFile(sums, "WinSystemCare.exe"));
    }

    [Fact]
    public void DetectInstallMode_DistinguishesFullSetupLightSetupAndPortableLight()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"wsc_install_mode_{Guid.NewGuid():N}");
        var fullDir = Path.Combine(tempRoot, "InstalledFull");
        var lightSetupDir = Path.Combine(tempRoot, "InstalledLight");
        var portableLightDir = Path.Combine(tempRoot, "PortableLight");
        Directory.CreateDirectory(fullDir);
        Directory.CreateDirectory(lightSetupDir);
        Directory.CreateDirectory(portableLightDir);

        try
        {
            var fullExe = Path.Combine(fullDir, "WinSystemCare.exe");
            File.WriteAllBytes(fullExe, new byte[1024]);
            File.WriteAllBytes(Path.Combine(fullDir, "unins000.exe"), new byte[128]);
            File.WriteAllText(Path.Combine(fullDir, "edition.txt"), "full");
            Assert.Equal(AppInstallMode.InstalledSetup, UpdateService.DetectInstallMode(fullExe));

            var lightSetupExe = Path.Combine(lightSetupDir, "WinSystemCare.exe");
            File.WriteAllBytes(lightSetupExe, new byte[1024]);
            File.WriteAllBytes(Path.Combine(lightSetupDir, "unins000.exe"), new byte[128]);
            File.WriteAllText(Path.Combine(lightSetupDir, "edition.txt"), "light");
            Assert.Equal(AppInstallMode.InstalledSetupLight, UpdateService.DetectInstallMode(lightSetupExe));

            var portableLightExe = Path.Combine(portableLightDir, "WinSystemCare-Light.exe");
            File.WriteAllBytes(portableLightExe, new byte[1024]);
            Assert.Equal(AppInstallMode.PortableLight, UpdateService.DetectInstallMode(portableLightExe));
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    [Fact]
    public async Task RunPowerShellAsync_ExecutesPlainTextMultilineArabicAndQuotesCleanlyOnWindows()
    {
        if (!OperatingSystem.IsWindows())
            return;

        const string script = """
            $a = "hello world"
            $b = 'أداة صيانة النظام'
            Write-Output "$a|$b"
            """;

        var res = await ProcessRunner.RunPowerShellAsync(script, timeoutMs: 20_000);
        Assert.True(res.Success, res.StandardError);
        Assert.Contains("hello world|أداة صيانة النظام", res.StandardOutput);
    }

    [Fact]
    public void CleanupOldDownloadedUpdates_DeletesOnlyOldUpdateArtifacts()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"wsc_upd_cleanup_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var oldExe = Path.Combine(tempDir, "WinSystemCare_Update_v1.9.0_abc123.exe");
            var oldCmd = Path.Combine(tempDir, "wsc_apply_update_def456.cmd");
            var freshExe = Path.Combine(tempDir, "WinSystemCare_Update_v1.9.5_new789.exe");
            var unrelatedFile = Path.Combine(tempDir, "OtherApp_Update.exe");

            File.WriteAllText(oldExe, "old");
            File.WriteAllText(oldCmd, "old");
            File.WriteAllText(freshExe, "fresh");
            File.WriteAllText(unrelatedFile, "other");

            var tenMinutesAgo = DateTime.UtcNow.AddMinutes(-10);
            File.SetLastWriteTimeUtc(oldExe, tenMinutesAgo);
            File.SetLastWriteTimeUtc(oldCmd, tenMinutesAgo);
            File.SetLastWriteTimeUtc(unrelatedFile, tenMinutesAgo);

            int deleted = UpdateService.CleanupOldDownloadedUpdates(TimeSpan.FromMinutes(2), tempDir);

            Assert.Equal(2, deleted);
            Assert.False(File.Exists(oldExe));
            Assert.False(File.Exists(oldCmd));
            Assert.True(File.Exists(freshExe));
            Assert.True(File.Exists(unrelatedFile));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ExtractTagFromReleaseRedirectUrl_AndBuildDirectReleaseResult_WorkWithoutGitHubApi()
    {
        Assert.Equal("v2.0.2", UpdateService.ExtractTagFromReleaseRedirectUrl(
            "https://github.com/firas-aldemashqi/win-system-care/releases/tag/v2.0.2"));
        Assert.Equal("v2.0.2", UpdateService.ExtractTagFromReleaseRedirectUrl(
            "/firas-aldemashqi/win-system-care/releases/tag/v2.0.2?foo=bar"));
        Assert.Null(UpdateService.ExtractTagFromReleaseRedirectUrl("https://github.com/firas-aldemashqi/win-system-care/releases"));

        var res = UpdateService.BuildDirectReleaseResult(
            "v2.0.2",
            new Version(2, 0, 1),
            AppInstallMode.InstalledSetupLight);

        Assert.True(res.Success);
        Assert.True(res.IsUpdateAvailable);
        Assert.Equal("v2.0.2", res.LatestTag);
        Assert.Equal("WinSystemCare-Light-Setup.exe", res.AssetFileName);
        Assert.Equal("https://github.com/firas-aldemashqi/win-system-care/releases/download/v2.0.2/WinSystemCare-Light-Setup.exe", res.AssetDownloadUrl);
        Assert.Equal("https://github.com/firas-aldemashqi/win-system-care/releases/download/v2.0.2/SHA256SUMS.txt", res.ChecksumFileUrl);

        var upToDate = UpdateService.BuildDirectReleaseResult(
            "v2.0.2",
            new Version(2, 0, 2),
            AppInstallMode.InstalledSetupLight);
        Assert.True(upToDate.Success);
        Assert.False(upToDate.IsUpdateAvailable);
    }
}
