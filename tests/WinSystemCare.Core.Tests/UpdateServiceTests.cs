using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public sealed class UpdateServiceTests
{
    private const string SampleReleaseJson = """
        {
          "tag_name": "v1.5.0",
          "name": "أداة صيانة النظام v1.5.0",
          "body": "- تحسينات في تنظيف الرام\n- إصلاحات إضافية",
          "published_at": "2026-12-30T20:00:00Z",
          "html_url": "https://github.com/firas-aldemashqi/win-system-care/releases/tag/v1.5.0",
          "assets": [
            {
              "name": "WinSystemCare.exe",
              "size": 71000000,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.5.0/WinSystemCare.exe"
            },
            {
              "name": "WinSystemCare-Light.exe",
              "size": 580000,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.5.0/WinSystemCare-Light.exe"
            },
            {
              "name": "SHA256SUMS.txt",
              "size": 190,
              "browser_download_url": "https://github.com/firas-aldemashqi/win-system-care/releases/download/v1.5.0/SHA256SUMS.txt"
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
        Assert.Equal("v1.5.0", result.LatestTag);
        Assert.Equal("WinSystemCare.exe", result.AssetFileName);
        Assert.EndsWith("/WinSystemCare.exe", result.AssetDownloadUrl);
        Assert.NotNull(result.ChecksumFileUrl);
        Assert.Contains("تحسينات في تنظيف الرام", result.ReleaseNotes);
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
        var same = UpdateService.ParseLatestReleaseJson(SampleReleaseJson, new Version(1, 5, 0), isLightEdition: false);
        Assert.True(same.Success);
        Assert.False(same.IsUpdateAvailable);

        var newer = UpdateService.ParseLatestReleaseJson(SampleReleaseJson, new Version(1, 6, 0), isLightEdition: false);
        Assert.True(newer.Success);
        Assert.False(newer.IsUpdateAvailable);
    }

    [Fact]
    public void ParseSha256ForFile_ExtractsExactHashForTargetAsset()
    {
        const string sums = """
            ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789  WinSystemCare.exe
            1111111122222222333333334444444455555555666666667777777788888888  WinSystemCare-Light.exe
            """;

        var hashStandalone = UpdateService.ParseSha256ForFile(sums, "WinSystemCare.exe");
        var hashLight = UpdateService.ParseSha256ForFile(sums, "WinSystemCare-Light.exe");

        Assert.Equal("ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789", hashStandalone);
        Assert.Equal("1111111122222222333333334444444455555555666666667777777788888888", hashLight);
    }
}
