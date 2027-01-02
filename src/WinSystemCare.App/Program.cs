using System.Globalization;
using System.Text;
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

        bool isSelfTestUi = args.Any(a => a.Equals("--self-test-ui", StringComparison.OrdinalIgnoreCase));

        string? customDataDir = null;
        int dataDirIdx = Array.FindIndex(args, a => a.Equals("--data-dir", StringComparison.OrdinalIgnoreCase));
        if (dataDirIdx >= 0 && dataDirIdx + 1 < args.Length && !string.IsNullOrWhiteSpace(args[dataDirIdx + 1]))
        {
            customDataDir = args[dataDirIdx + 1].Trim().Trim('"');
        }

        string? initialDriverBackupFile = args.FirstOrDefault(a =>
            !a.StartsWith('-') &&
            a.EndsWith(DriverBackupCrypto.FileExtension, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(a));

        string? initialScheduledTasksFile = args.FirstOrDefault(a =>
            !a.StartsWith('-') &&
            a.EndsWith(WinSystemCare.Core.Models.ScheduledTaskRule.ExportFileExtension, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(a));

        try
        {
            var settingsStore = new SettingsStore(customDataDir);
            var settingsLoadResult = settingsStore.LoadWithDiagnostics();
            var settings = settingsLoadResult.Settings;
            var logger = new ExecutionLogger(settingsStore.DataDirectory);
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
            var driverManagementService = new DriverManagementService();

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
                    logger.Append("المجدول التلقائي", $"تخطي مهمة متوقفة: {rule.Name}", true, "المهمة متوقفة حالياً.");
                    return 0;
                }

                if (rule.IsPaused)
                {
                    logger.Append("المجدول التلقائي", $"تخطي مهمة معلّقة مؤقتاً: {rule.Name}", true, "المهمة معلّقة مؤقتاً ولن تعمل حتى يستأنفها المستخدم.");
                    return 0;
                }

                var scopeFilter = WinSystemCare.Core.Models.ScheduledActionScopeFilter.All;
                int scopeIdx = Array.FindIndex(args, a => a.Equals("--actions-scope", StringComparison.OrdinalIgnoreCase));
                if (scopeIdx >= 0 && scopeIdx + 1 < args.Length)
                {
                    if (args[scopeIdx + 1].Equals("system-only", StringComparison.OrdinalIgnoreCase))
                        scopeFilter = WinSystemCare.Core.Models.ScheduledActionScopeFilter.SystemOnly;
                    else if (args[scopeIdx + 1].Equals("user-only", StringComparison.OrdinalIgnoreCase))
                        scopeFilter = WinSystemCare.Core.Models.ScheduledActionScopeFilter.UserOnly;
                }

                var taskSource = scopeFilter switch
                {
                    WinSystemCare.Core.Models.ScheduledActionScopeFilter.SystemOnly => "مجدول ويندوز (مستوى النظام)",
                    WinSystemCare.Core.Models.ScheduledActionScopeFilter.UserOnly => "مجدول ويندوز (بعد تسجيل الدخول)",
                    _ => "مجدول ويندوز التلقائي"
                };

                var outcome = schedulerService.ExecuteRuleAsync(rule, settings, source: taskSource, scopeFilter: scopeFilter).GetAwaiter().GetResult();
                return outcome.Success ? 0 : 1;
            }

            bool startMinimized = args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase)) &&
                                  string.IsNullOrWhiteSpace(initialDriverBackupFile) &&
                                  string.IsNullOrWhiteSpace(initialScheduledTasksFile);

            // حماية النسخة الوحيدة (Single-Instance): منع تشغيل الأداة وتكرار أيقونتها في صينية النظام أكثر من مرة
            using var singleInstance = isSelfTestUi ? null : new SingleInstanceCoordinator();
            if (singleInstance != null && !singleInstance.TryAcquirePrimaryInstance())
            {
                // إذا كان التشغيل بوضع التصغير التلقائي مع بدء ويندوز والأداة تعمل أصلاً، نخرج بصمت دون إزعاج
                if (!startMinimized)
                {
                    SingleInstanceCommand command;
                    if (!string.IsNullOrWhiteSpace(initialDriverBackupFile))
                        command = new SingleInstanceCommand(SingleInstanceCommandKind.OpenDriverBackup, initialDriverBackupFile);
                    else if (!string.IsNullOrWhiteSpace(initialScheduledTasksFile))
                        command = new SingleInstanceCommand(SingleInstanceCommandKind.ImportScheduledTasks, initialScheduledTasksFile);
                    else
                        command = new SingleInstanceCommand(SingleInstanceCommandKind.Activate);

                    singleInstance.NotifyPrimaryInstance(command);
                }

                return 0;
            }

            if (!isSelfTestUi)
            {
                _ = Task.Run(() => UpdateService.CleanupOldDownloadedUpdates());
            }

            ApplicationConfiguration.Initialize();

            if (!isSelfTestUi)
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (_, exArgs) =>
                    ReportFatalOrUiException(settingsStore.DataDirectory, exArgs.Exception, isStartup: false);
                AppDomain.CurrentDomain.UnhandledException += (_, exArgs) =>
                {
                    if (exArgs.ExceptionObject is Exception ex)
                        ReportFatalOrUiException(settingsStore.DataDirectory, ex, isStartup: false);
                };
            }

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
                driverManagementService,
                startMinimized,
                settingsLoadResult.HasError ? settingsLoadResult.WarningMessageAr : null,
                initialDriverBackupFile,
                initialScheduledTasksFile);

            if (isSelfTestUi)
            {
                // اختبار بناء النافذة الرئيسية وجميع اللوحات دون عرضها (للتحقق التلقائي على ويندوز)
                return 0;
            }

            if (singleInstance != null)
            {
                mainForm.Load += (_, _) => singleInstance.StartListening(cmd =>
                {
                    mainForm.ActivateFromAnotherInstance(
                        driverBackupFilePath: cmd.Kind == SingleInstanceCommandKind.OpenDriverBackup ? cmd.FilePath : null,
                        scheduledTasksFilePath: cmd.Kind == SingleInstanceCommandKind.ImportScheduledTasks ? cmd.FilePath : null);
                });
            }

            Application.Run(mainForm);
            return 0;
        }
        catch (Exception ex)
        {
            var dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinSystemCare");

            if (isSelfTestUi)
            {
                Console.Error.WriteLine(ex.ToString());
                return 1;
            }

            ReportFatalOrUiException(dataDir, ex, isStartup: true);
            return 1;
        }
    }

    private static void ReportFatalOrUiException(string dataDirectory, Exception ex, bool isStartup)
    {
        string logPath = Path.Combine(dataDirectory, "crash.log");
        try
        {
            Directory.CreateDirectory(dataDirectory);
            var entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {(isStartup ? "STARTUP" : "RUNTIME")} CRASH\r\n{ex}\r\n----------------------------------------\r\n";
            File.AppendAllText(logPath, entry, Encoding.UTF8);
        }
        catch
        {
            // تجاهل آمن إن تعذرت الكتابة
        }

        try
        {
            MessageBox.Show(
                $"حدث خطأ غير متوقع أثناء {(isStartup ? "تشغيل" : "عمل")} أداة صيانة النظام:\r\n\r\n" +
                $"{ex.Message}\r\n\r\n" +
                $"تم حفظ التفاصيل الكاملة في الملف:\r\n{logPath}",
                "خطأ في أداة صيانة النظام",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error,
                MessageBoxDefaultButton.Button1,
                MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        }
        catch
        {
            // تجاهل آمن
        }
    }
}
