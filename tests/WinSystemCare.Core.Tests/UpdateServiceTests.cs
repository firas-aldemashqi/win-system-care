using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public sealed class UpdateServiceTests
{
    private const string SampleReleaseJson = """
        {
          "tag_name": "v1.7.0",
          "name": "أداة صيانة النظام v1.7.0",
          "body": "- مثبّت ويندوز رسمي عربي\n- تنظيف أوامر PowerShell",
          "published_at": "2026-12-31T12:00:00Z",
          "html_url": "https://github.com/firas-aldemashqi/win-system-care/releases/tag/v1.7.0",
          "assets": [
            {
              "name": "WinSystemCare-Setup.exe",
              "size": 34000000,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.7.0/WinSystemCare-Setup.exe"
            },
            {
              "name": "WinSystemCare.exe",
              "size": 71000000,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.7.0/WinSystemCare.exe"
            },
            {
              "name": "WinSystemCare-Light.exe",
              "size": 580000,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.7.0/WinSystemCare-Light.exe"
            },
            {
              "name": "SHA256SUMS.txt",
              "size": 250,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.7.0/SHA256SUMS.txt"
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
        Assert.Equal("v1.7.0", result.LatestTag);
        Assert.Equal("WinSystemCare.exe", result.AssetFileName);
        Assert.EndsWith("/WinSystemCare.exe", result.AssetDownloadUrl);
        Assert.NotNull(result.ChecksumFileUrl);
        Assert.Contains("مثبّت ويندوز رسمي عربي", result.ReleaseNotes);
    }

    [Fact]
    public void ParseLatestReleaseJson_MatchesSetupAssetWhenInstalled()
    {
        var result = UpdateService.ParseLatestReleaseJson(SampleReleaseJson, new Version(1, 6, 0), AppInstallMode.InstalledSetup);

        Assert.True(result.Success);
        Assert.True(result.IsUpdateAvailable);
        Assert.Equal("WinSystemCare-Setup.exe", result.AssetFileName);
        Assert.EndsWith("/WinSystemCare-Setup.exe", result.AssetDownloadUrl);
    }

    [Fact]
    public void ParseLatestReleaseJson_MatchesLightEditionAssetWhenRunningLight()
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
        var same = UpdateService.ParseLatestReleaseJson(SampleReleaseJson, new Version(1, 7, 0), isLightEdition: false);
        Assert.True(same.Success);
        Assert.False(same.IsUpdateAvailable);

        var newer = UpdateService.ParseLatestReleaseJson(SampleReleaseJson, new Version(1, 8, 0), isLightEdition: false);
        Assert.True(newer.Success);
        Assert.False(newer.IsUpdateAvailable);
    }

    [Fact]
    public void ParseSha256ForFile_ExtractsExactHashForTargetAsset()
    {
        const string sums = """
            2222222233333333444444445555555566666666777777778888888899999999  WinSystemCare-Setup.exe
            ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789  WinSystemCare.exe
            1111111122222222333333334444444455555555666666667777777788888888  WinSystemCare-Light.exe
            """;

        Assert.Equal("2222222233333333444444445555555566666666777777778888888899999999", UpdateService.ParseSha256ForFile(sums, "WinSystemCare-Setup.exe"));
        Assert.Equal("ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789", UpdateService.ParseSha256ForFile(sums, "WinSystemCare.exe"));
        Assert.Equal("1111111122222222333333334444444455555555666666667777777788888888", UpdateService.ParseSha256ForFile(sums, "WinSystemCare-Light.exe"));
    }

    [Fact]
    public void DetectInstallMode_DistinguishesInstalledVsPortableLight()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"wsc_install_mode_{Guid.NewGuid():N}");
        var installedDir = Path.Combine(tempRoot, "Installed");
        var portableLightDir = Path.Combine(tempRoot, "PortableLight");
        Directory.CreateDirectory(installedDir);
        Directory.CreateDirectory(portableLightDir);

        try
        {
            var installedExe = Path.Combine(installedDir, "WinSystemCare.exe");
            File.WriteAllBytes(installedExe, new byte[1024]);
            File.WriteAllBytes(Path.Combine(installedDir, "unins000.exe"), new byte[128]);
            Assert.Equal(AppInstallMode.InstalledSetup, UpdateService.DetectInstallMode(installedExe));

            var lightExe = Path.Combine(portableLightDir, "WinSystemCare-Light.exe");
            File.WriteAllBytes(lightExe, new byte[1024]);
            Assert.Equal(AppInstallMode.PortableLight, UpdateService.DetectInstallMode(lightExe));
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
}
