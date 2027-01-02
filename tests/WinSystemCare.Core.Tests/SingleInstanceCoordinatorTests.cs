using WinSystemCare.Core.Services;
using Xunit;

namespace WinSystemCare.Core.Tests;

public class SingleInstanceCoordinatorTests
{
    [Fact]
    public void PayloadSerialization_RoundTripsActivateAndDriverBackup()
    {
        var activatePayload = SingleInstanceCoordinator.SerializePayload(
            new SingleInstanceCommand(SingleInstanceCommandKind.Activate));
        var parsedActivate = SingleInstanceCoordinator.ParsePayload(activatePayload);
        Assert.NotNull(parsedActivate);
        Assert.Equal(SingleInstanceCommandKind.Activate, parsedActivate!.Kind);
        Assert.Null(parsedActivate.FilePath);

        const string samplePath = @"C:\Users\Firas\Documents\نسخة التعريفات 2027.wscdrv";
        var openPayload = SingleInstanceCoordinator.SerializePayload(
            new SingleInstanceCommand(SingleInstanceCommandKind.OpenDriverBackup, samplePath));
        var parsedOpen = SingleInstanceCoordinator.ParsePayload(openPayload);
        Assert.NotNull(parsedOpen);
        Assert.Equal(SingleInstanceCommandKind.OpenDriverBackup, parsedOpen!.Kind);
        Assert.Equal(samplePath, parsedOpen.FilePath);

        Assert.Null(SingleInstanceCoordinator.ParsePayload(null));
        Assert.Null(SingleInstanceCoordinator.ParsePayload("   "));
        Assert.Null(SingleInstanceCoordinator.ParsePayload("UNKNOWN_CMD"));
    }

    [Fact]
    public async Task Coordinator_PreventsSecondInstance_AndDeliversCommandsViaPipe()
    {
        var testKey = $"WinSystemCare_Test_{Guid.NewGuid():N}";
        var received = new List<SingleInstanceCommand>();
        var firstReceivedSignal = new TaskCompletionSource<SingleInstanceCommand>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondReceivedSignal = new TaskCompletionSource<SingleInstanceCommand>(TaskCreationOptions.RunContinuationsAsynchronously);

        // تشغيل النسخة الأساسية على خيط مخصص لضمان أن الاستحواذ والإغلاق يحدثان على نفس الخيط تماماً مثل Program.Main
        using var primaryReady = new ManualResetEventSlim(false);
        using var releasePrimary = new ManualResetEventSlim(false);
        bool primaryAcquired = false;
        Exception? primaryError = null;

        var primaryThread = new Thread(() =>
        {
            try
            {
                using var primary = new SingleInstanceCoordinator(testKey);
                primaryAcquired = primary.TryAcquirePrimaryInstance();
                primary.StartListening(cmd =>
                {
                    lock (received)
                    {
                        received.Add(cmd);
                        if (received.Count == 1)
                            firstReceivedSignal.TrySetResult(cmd);
                        else if (received.Count == 2)
                            secondReceivedSignal.TrySetResult(cmd);
                    }
                });
                primaryReady.Set();
                releasePrimary.Wait(TimeSpan.FromSeconds(10));
            }
            catch (Exception ex)
            {
                primaryError = ex;
                primaryReady.Set();
            }
        })
        {
            IsBackground = true
        };
        primaryThread.Start();

        Assert.True(primaryReady.Wait(TimeSpan.FromSeconds(5)));
        Assert.Null(primaryError);
        Assert.True(primaryAcquired);

        try
        {
            // محاولة تشغيل نسخة ثانية من خيط مخصص مختلف (يحاكي تشغيل عملية ثانية)
            bool secondAcquired = true;
            var secondaryThread = new Thread(() =>
            {
                using var secondary = new SingleInstanceCoordinator(testKey);
                secondAcquired = secondary.TryAcquirePrimaryInstance();
            })
            {
                IsBackground = true
            };
            secondaryThread.Start();
            Assert.True(secondaryThread.Join(TimeSpan.FromSeconds(5)));
            Assert.False(secondAcquired);

            // النسخة الثانية ترسل أمر إحضار النافذة ثم أمر فتح ملف .wscdrv عبر الـ Named Pipe
            using var secondaryClient = new SingleInstanceCoordinator(testKey);
            Assert.True(secondaryClient.NotifyPrimaryInstance(
                new SingleInstanceCommand(SingleInstanceCommandKind.Activate), timeoutMs: 3000));

            var cmd1 = await firstReceivedSignal.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(SingleInstanceCommandKind.Activate, cmd1.Kind);

            const string backupPath = @"D:\Backups\Dell Precision Drivers.wscdrv";
            Assert.True(secondaryClient.NotifyPrimaryInstance(
                new SingleInstanceCommand(SingleInstanceCommandKind.OpenDriverBackup, backupPath), timeoutMs: 3000));

            var cmd2 = await secondReceivedSignal.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(SingleInstanceCommandKind.OpenDriverBackup, cmd2.Kind);
            Assert.Equal(backupPath, cmd2.FilePath);
        }
        finally
        {
            releasePrimary.Set();
            primaryThread.Join(TimeSpan.FromSeconds(5));
        }

        // بعد إغلاق النسخة الأساسية، يجب أن تتمكن نسخة جديدة من الاستحواذ على القفل بنجاح
        using var nextPrimary = new SingleInstanceCoordinator(testKey);
        Assert.True(nextPrimary.TryAcquirePrimaryInstance());
    }
}
