using System.Globalization;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public sealed class ReliabilityFixesTests
{
    [Fact]
    public void EvaluateRestorePointVerification_NewSequenceCreated_ReturnsSuccess()
    {
        var outcome = RestorePointService.EvaluateRestorePointVerification(
            "اختبار",
            beforeMaxSeq: 12,
            beforeCount: 3,
            afterMaxSeq: 13,
            afterCount: 4,
            warningText: string.Empty,
            errorText: string.Empty);

        Assert.True(outcome.Success);
    }

    [Fact]
    public void EvaluateRestorePointVerification_SkippedDueTo24HourThrottle_ReturnsFailureWithExplanation()
    {
        var outcome = RestorePointService.EvaluateRestorePointVerification(
            "اختبار",
            beforeMaxSeq: 12,
            beforeCount: 3,
            afterMaxSeq: 12,
            afterCount: 3,
            warningText: "A new system restore point cannot be created because one has already been created within the past 1440 minutes.",
            errorText: string.Empty);

        Assert.False(outcome.Success);
        Assert.Contains("24", outcome.MessageAr);
    }

    [Fact]
    public void EvaluateRestorePointVerification_NoChangeAndNoWarning_ReturnsFailure()
    {
        var outcome = RestorePointService.EvaluateRestorePointVerification(
            "اختبار",
            beforeMaxSeq: 5,
            beforeCount: 1,
            afterMaxSeq: 5,
            afterCount: 1,
            warningText: string.Empty,
            errorText: "System protection is disabled");

        Assert.False(outcome.Success);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(3010, true)]
    [InlineData(1602, false)]
    [InlineData(1, false)]
    public void EvaluateUninstallExitCode_ReturnsTruthfulSuccess(int exitCode, bool expectedSuccess)
    {
        var outcome = Win32AppsService.EvaluateUninstallExitCode(exitCode, "برنامج تجريبي");
        Assert.Equal(expectedSuccess, outcome.Success);
    }

    [Fact]
    public async Task DownloadAndVerifyUpdateAsync_RejectsMissingChecksumFile()
    {
        var service = new UpdateService();
        var fakeUpdate = new UpdateCheckResult
        {
            Success = true,
            IsUpdateAvailable = true,
            LatestTag = "v9.9.9",
            AssetFileName = "WinSystemCare.exe",
            AssetDownloadUrl = "https://example.invalid/WinSystemCare.exe",
            ChecksumFileUrl = null
        };

        // إذا كان رابط ملف التحقق مفقوداً يجب رفض التحديث فوراً وعدم تنزيله
        // هنا نختبر مسار الرفض الإلزامي مباشرةً عند غياب رابط التحقق أو عدم وجود ملف متاح
        var (ok, path, msg) = await service.DownloadAndVerifyUpdateAsync(fakeUpdate);
        Assert.False(ok);
        Assert.Null(path);
        Assert.False(string.IsNullOrWhiteSpace(msg));
    }

    [Fact]
    public void ArabicSaudiCulture_WithGregorianCalendar_FormatsGregorianYear()
    {
        var culture = new CultureInfo("ar-SA");
        culture.DateTimeFormat.Calendar = new GregorianCalendar();

        var formatted = new DateTime(2026, 12, 30).ToString("yyyy-MM-dd", culture);
        Assert.Equal("2026-12-30", formatted);
    }
}
