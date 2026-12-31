using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

/// <summary>
/// دفتر الرجوع الشامل: يسجّل التعديلات القابلة للرجوع فقط (الخدمات، بدء التشغيل، خطط الطاقة، الإسبات)
/// ويتيح الرجوع عن آخر عملية أو أي عملية محددة بضغطة واحدة.
/// لا يدخل الحذف النهائي في هذا الدفتر لأنه غير قابل للرجوع.
/// </summary>
public sealed class RollbackService
{
    private const int MaxEntries = 50;

    public void Record(AppSettings settings, SettingsStore store, RollbackEntry entry)
    {
        settings.RollbackJournal.Insert(0, entry);
        if (settings.RollbackJournal.Count > MaxEntries)
        {
            settings.RollbackJournal.RemoveRange(MaxEntries, settings.RollbackJournal.Count - MaxEntries);
        }
        store.Save(settings);
    }

    public RollbackEntry? GetLatestRevertible(AppSettings settings)
    {
        return settings.RollbackJournal.FirstOrDefault(e => !e.IsReverted);
    }

    public async Task<OperationOutcome> RevertEntryAsync(
        RollbackEntry entry,
        AppSettings settings,
        SettingsStore store,
        BloatwareService bloatwareService,
        StartupService startupService,
        HardwareHealthService hardwareService,
        ExecutionLogger logger,
        CancellationToken cancellationToken = default,
        DellBiosService? dellBiosService = null)
    {
        if (entry.IsReverted)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = "تم التراجع عن هذه العملية مسبقاً."
            };
        }

        OperationOutcome outcome;
        switch (entry.Kind)
        {
            case RollbackKind.WindowsService:
                outcome = await RevertServiceEntryAsync(entry, settings, store, bloatwareService, cancellationToken);
                break;

            case RollbackKind.StartupEntry:
                outcome = await startupService.EnableEntryAsync(
                    new StartupEntryItem { Id = entry.TargetKey, Name = entry.PreviousValue },
                    settings,
                    store,
                    cancellationToken);
                break;

            case RollbackKind.PowerPlan:
                outcome = await hardwareService.SetActivePowerPlanAsync(
                    new PowerPlanItem { Guid = entry.TargetKey, Name = entry.PreviousValue },
                    cancellationToken);
                break;

            case RollbackKind.Hibernation:
                bool previousEnabled = entry.PreviousValue.Equals("on", StringComparison.OrdinalIgnoreCase)
                    || entry.PreviousValue.Equals("true", StringComparison.OrdinalIgnoreCase);
                outcome = await hardwareService.SetHibernationAsync(previousEnabled, cancellationToken);
                break;

            case RollbackKind.DellBios:
                var biosSvc = dellBiosService ?? new DellBiosService();
                outcome = await biosSvc.ApplySingleOptionAsync(
                    entry.TargetKey,
                    entry.PreviousValue,
                    setupPassword: null,
                    customCctkPath: settings.CustomDellCctkPath,
                    cancellationToken: cancellationToken);
                break;

            default:
                outcome = new OperationOutcome { Success = false, MessageAr = "نوع العملية غير مدعوم للرجوع التلقائي." };
                break;
        }

        if (outcome.Success)
        {
            entry.IsReverted = true;
            entry.RevertedAt = DateTime.Now;
            store.Save(settings);
        }

        logger.Append("دفتر الرجوع", $"تراجع: {entry.TitleAr}", outcome.Success, outcome.MessageAr);
        return outcome;
    }

    private static async Task<OperationOutcome> RevertServiceEntryAsync(
        RollbackEntry entry,
        AppSettings settings,
        SettingsStore store,
        BloatwareService bloatwareService,
        CancellationToken cancellationToken)
    {
        // إن كانت هناك نسخة احتياطية مسجّلة في ServiceBackups نستعيد عبر BloatwareService مباشرة
        if (settings.ServiceBackups.Any(b => b.ServiceName.Equals(entry.TargetKey, StringComparison.OrdinalIgnoreCase)))
        {
            return await bloatwareService.RestoreServiceFromBackupAsync(entry.TargetKey, settings, store, cancellationToken);
        }

        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "استعادة خدمات ويندوز متاحة على ويندوز فقط." };

        var startArg = entry.PreviousValue.ToLowerInvariant() switch
        {
            "تلقائي" or "auto" or "automatic" => "auto",
            "معطّل" or "disabled" => "disabled",
            _ => "demand"
        };

        var res = await ProcessRunner.RunAsync("sc.exe", $"config \"{entry.TargetKey}\" start= {startArg}", cancellationToken);
        return res.Success
            ? new OperationOutcome { Success = true, MessageAr = $"تمت إعادة الخدمة ({entry.TargetKey}) إلى حالتها السابقة ({entry.PreviousValue})." }
            : new OperationOutcome { Success = false, MessageAr = $"تعذرت استعادة الخدمة ({entry.TargetKey}).", TechnicalDetails = res.StandardError };
    }
}
