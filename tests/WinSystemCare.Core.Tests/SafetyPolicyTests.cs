using WinSystemCare.Core.Models;
using WinSystemCare.Core.Safety;
using Xunit;

namespace WinSystemCare.Core.Tests;

public sealed class SafetyPolicyTests
{
    [Theory]
    [InlineData("nvda", 1234)]
    [InlineData("nvda.exe", 1234)]
    [InlineData("nvda_slave", 2345)]
    [InlineData("Narrator", 3456)]
    [InlineData("audiodg", 4567)]
    [InlineData("csrss", 500)]
    [InlineData("lsass", 600)]
    [InlineData("services", 700)]
    [InlineData("dwm", 800)]
    [InlineData("svchost", 900)]
    [InlineData("System", 4)]
    public void CriticalSystemAndScreenReaderProcesses_AreStrictlyProtected(string processName, int pid)
    {
        var decision = SafetyPolicy.EvaluateProcess(processName, pid);

        Assert.Equal(SafetyLevel.Protected, decision.Level);
        Assert.False(decision.CanExecute);
        Assert.NotEmpty(decision.WarningMessageAr);
    }

    [Fact]
    public void UserWhitelistedProcess_IsProtected()
    {
        var decision = SafetyPolicy.EvaluateProcess("mycustomapp.exe", 5555, ["mycustomapp"]);

        Assert.Equal(SafetyLevel.Protected, decision.Level);
        Assert.False(decision.CanExecute);
    }

    [Fact]
    public void ExplorerProcess_RequiresExplicitConfirmation()
    {
        var decision = SafetyPolicy.EvaluateProcess("explorer", 4321);

        Assert.Equal(SafetyLevel.Caution, decision.Level);
        Assert.True(decision.CanExecute);
        Assert.True(decision.RequiresConfirmation);
    }

    [Fact]
    public void OrdinaryUserApp_IsSafe()
    {
        var decision = SafetyPolicy.EvaluateProcess("notepad", 9876);

        Assert.Equal(SafetyLevel.Safe, decision.Level);
        Assert.True(decision.CanExecute);
        Assert.False(decision.RequiresConfirmation);
    }

    [Theory]
    [InlineData("Microsoft.Windows.SecHealthUI")]
    [InlineData("Microsoft.Windows.ShellExperienceHost")]
    [InlineData("Microsoft.VCLibs.140.00")]
    [InlineData("Microsoft.UI.Xaml.2.8")]
    [InlineData("Windows.ImmersiveControlPanel")]
    [InlineData("Microsoft.Windows.NarratorQuickStart")]
    public void CriticalAppPackages_AreStrictlyProtected(string packageName)
    {
        var decision = SafetyPolicy.EvaluateAppPackage(packageName, out _, out _);

        Assert.Equal(SafetyLevel.Protected, decision.Level);
        Assert.False(decision.CanExecute);
    }

    [Fact]
    public void KnownBloatwareApp_IsSafeToRemove()
    {
        var decision = SafetyPolicy.EvaluateAppPackage("Clipchamp.Clipchamp", out var nameAr, out _);

        Assert.Equal(SafetyLevel.Safe, decision.Level);
        Assert.True(decision.CanExecute);
        Assert.False(decision.RequiresConfirmation);
        Assert.Contains("Clipchamp", nameAr);
    }

    [Fact]
    public void MicrosoftStore_RequiresCautionConfirmation()
    {
        var decision = SafetyPolicy.EvaluateAppPackage("Microsoft.WindowsStore", out _, out _);

        Assert.Equal(SafetyLevel.Caution, decision.Level);
        Assert.True(decision.RequiresConfirmation);
    }

    [Theory]
    [InlineData("Audiosrv")]
    [InlineData("AudioEndpointBuilder")]
    [InlineData("RpcSs")]
    [InlineData("Schedule")]
    [InlineData("Dhcp")]
    [InlineData("WinDefend")]
    public void CriticalAndAudioWindowsServices_AreStrictlyProtected(string serviceName)
    {
        var decision = SafetyPolicy.EvaluateWindowsService(serviceName, out _);

        Assert.Equal(SafetyLevel.Protected, decision.Level);
        Assert.False(decision.CanExecute);
    }

    [Fact]
    public void UnknownWindowsService_DefaultsToCautionNotSafe()
    {
        var decision = SafetyPolicy.EvaluateWindowsService("SomeUnknownCustomSvc", out _);

        Assert.Equal(SafetyLevel.Caution, decision.Level);
        Assert.True(decision.RequiresConfirmation);
    }
}
