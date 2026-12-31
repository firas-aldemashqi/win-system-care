using System.Globalization;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var arabicCulture = new CultureInfo("ar-SA");
        arabicCulture.DateTimeFormat.Calendar = new GregorianCalendar();
        CultureInfo.DefaultThreadCurrentCulture = arabicCulture;
        CultureInfo.DefaultThreadCurrentUICulture = arabicCulture;

        var settingsStore = new SettingsStore();
        var settingsLoadResult = settingsStore.LoadWithDiagnostics();
        var settings = settingsLoadResult.Settings;
        var logger = new ExecutionLogger();
        if (settingsLoadResult.HasError && !string.IsNullOrWhiteSpace(settingsLoadResult.WarningMessageAr))
        {
            logger.Append("الإعدادات", "تحميل ملف الإعدادات", false, settingsLoadResult.WarningMessageAr);
        }

        var storageService = new StorageService();
        var ramService = new RamService();
        var restorePointService = new RestorePointService();
        var bloatwareService = new BloatwareService(restorePointService);
        var win32AppsService = new Win32AppsService(restorePointService);
        var startupService = new StartupService();
        var maintenanceService = new SystemMaintenanceService();
        var healthService = new HardwareHealthService();
        var schedulerService = new SchedulerService(settingsStore, logger, storageService, ramService);
        var updateService = new UpdateService();
        var rollbackService = new RollbackService();
        var diagnosticService = new DiagnosticReportService();
        var sessionTrackerService = new SessionChangeTrackerService(settingsStore.DataDirectory);
        var dellBiosService = new DellBiosService();

        // وضع التنفيذ الصامت بالخلفية عند الاستدعاء من Windows Task Scheduler
        int runTaskIdx = Array.FindIndex(args, a => a.Equals("--run-task", StringComparison.OrdinalIgnoreCase));
        if (runTaskIdx >= 0 && runTaskIdx + 1 < args.Length)
        {
            var ruleId = args[runTaskIdx + 1];
            var rule = settings.ScheduledRules.FirstOrDefault(r => r.Id.Equals(ruleId, StringComparison.OrdinalIgnoreCase));
            if (rule == null)
            {
                logger.Append("المجدول التلقائي", "تشغيل مهمة مجدولة", false, $"لم يتم العثور على المهمة ذات المعرّف ({ruleId}).");
                return 1;
            }

            if (!rule.IsEnabled)
            {
                logger.Append("المجدول التلقائي", $"تخطي مهمة متوقفة: {rule.Name}", true, "المهمة معطلة حالياً.");
                return 0;
            }

            var outcome = schedulerService.ExecuteRuleAsync(rule, settings, source: "مجدول ويندوز التلقائي").GetAwaiter().GetResult();
            return outcome.Success ? 0 : 1;
        }

        bool startMinimized = args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        ApplicationConfiguration.Initialize();
        using var mainForm = new MainForm(
            settingsStore,
            settings,
            logger,
            storageService,
            ramService,
            bloatwareService,
            win32AppsService,
            startupService,
            maintenanceService,
            healthService,
            restorePointService,
            schedulerService,
            updateService,
            rollbackService,
            diagnosticService,
            sessionTrackerService,
            dellBiosService,
            startMinimized,
            settingsLoadResult.HasError ? settingsLoadResult.WarningMessageAr : null);
        Application.Run(mainForm);
        return 0;
    }
}
