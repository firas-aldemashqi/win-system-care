using WinSystemCare.App.Accessibility;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

public sealed class DashboardPanel : UserControl
{
    private readonly RamService _ramService;
    private readonly StorageService _storageService;
    private readonly SystemMaintenanceService _maintenanceService;
    private readonly ExecutionLogger _logger;
    private readonly AppSettings _settings;
    private readonly Action<string, bool> _statusCallback;

    private readonly TextBox _ramSummaryBox;
    private readonly TextBox _storageSummaryBox;
    private readonly TextBox _schedulerSummaryBox;

    public DashboardPanel(
        RamService ramService,
        StorageService storageService,
        SystemMaintenanceService maintenanceService,
        ExecutionLogger logger,
        AppSettings settings,
        Action<string, bool> statusCallback)
    {
        _ramService = ramService;
        _storageService = storageService;
        _maintenanceService = maintenanceService;
        _logger = logger;
        _settings = settings;
        _statusCallback = statusCallback;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "لوحة المعلومات";

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            RowCount = 5,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        layout.Controls.Add(NvdaHelper.CreateHeading("لوحة المعلومات — نظرة سريعة على حالة النظام"), 0, 0);

        _ramSummaryBox = CreateReadOnlySummaryBox("ملخص حالة الذاكرة");
        _storageSummaryBox = CreateReadOnlySummaryBox("ملخص حالة الأقراص والتخزين");
        _schedulerSummaryBox = CreateReadOnlySummaryBox("ملخص المجدول التلقائي والحماية");

        layout.Controls.Add(WrapInGroup("حالة الرام (Ctrl+Shift+R للإعلان الصوتي | Ctrl+Alt+M للتنظيف العالمي)", _ramSummaryBox), 0, 1);
        layout.Controls.Add(WrapInGroup("حالة الأقراص (Ctrl+Shift+S للإعلان الصوتي)", _storageSummaryBox), 0, 2);
        layout.Controls.Add(WrapInGroup("المجدول التلقائي والحماية", _schedulerSummaryBox), 0, 3);

        var actionsBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };

        actionsBar.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "صيانة سريعة شاملة",
            "تنظيف الملفات المؤقتة الآمنة + تحسين الرام السريع + تنظيف DNS في خطوة واحدة",
            async (_, _) => await RunQuickComprehensiveAsync(),
            175));

        actionsBar.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "تحسين الرام السريع الآن",
            "تقليص ذاكرة العمل وتفريغ قائمة الانتظار منخفضة الأولوية بأمان مع حماية NVDA والنظام",
            async (_, _) => await QuickOptimizeRamAsync(),
            185));

        actionsBar.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "تحديث الملخص (F5)",
            "إعادة قراءة حالة الرام والأقراص والمجدول",
            async (_, _) => await RefreshSummaryAsync(announce: true),
            155));

        layout.Controls.Add(actionsBar, 0, 4);
        Controls.Add(layout);
    }

    private static TextBox CreateReadOnlySummaryBox(string accessibleName)
    {
        return new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            AccessibleName = accessibleName,
            BackColor = SystemColors.Window,
            BorderStyle = BorderStyle.FixedSingle
        };
    }

    private static GroupBox WrapInGroup(string title, Control child)
    {
        var grp = new GroupBox
        {
            Text = title,
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        grp.Controls.Add(child);
        return grp;
    }

    public async Task RefreshSummaryAsync(bool announce = false)
    {
        var ram = _ramService.GetRamStatus();
        _ramSummaryBox.Text =
            $"الاستهلاك الحالي: {ram.UsagePercent:0.0}% ({ByteSizeFormatter.Format(ram.UsedPhysicalBytes)} من أصل {ByteSizeFormatter.Format(ram.TotalPhysicalBytes)}){Environment.NewLine}" +
            $"المتاح حالياً: {ByteSizeFormatter.Format(ram.AvailablePhysicalBytes)} | ذاكرة التخزين المؤقت للنظام: {ByteSizeFormatter.Format(ram.SystemCacheBytes)}{Environment.NewLine}" +
            $"عدد العمليات النشطة: {ram.ProcessCount} | عمليات قارئ الشاشة NVDA ونواة النظام محمية تلقائياً.";

        var drives = await _storageService.GetDrivesSummaryAsync();
        if (drives.Count == 0)
        {
            _storageSummaryBox.Text = "لم يتم العثور على أقراص ثابتة جاهزة للقراءة.";
        }
        else
        {
            _storageSummaryBox.Text = string.Join(Environment.NewLine, drives.Select(d =>
                $"القرص {d.Name} ({d.VolumeLabel} - {d.MediaTypeAr}): مستخدم {d.UsedPercent:0.0}% | المساحة الحرة {ByteSizeFormatter.Format(d.FreeBytes)} من {ByteSizeFormatter.Format(d.TotalBytes)}"));
        }

        var enabledRules = _settings.ScheduledRules.Where(r => r.IsEnabled).ToList();
        var autoRamLine = _settings.AutoRamOptimizeEnabled
            ? $"التحسين التلقائي للرام: مفعّل عند تجاوز {_settings.AutoRamThresholdPercent}%."
            : "التحسين التلقائي للرام حسب الحد: متوقف حالياً.";
        var hotkeyLine = _settings.GlobalRamHotkeyEnabled
            ? "الاختصار العالمي لتنظيف الرام (Ctrl+Alt+M): مفعّل."
            : "الاختصار العالمي لتنظيف الرام (Ctrl+Alt+M): متوقف.";

        if (enabledRules.Count == 0)
        {
            _schedulerSummaryBox.Text =
                $"لا توجد مهام مجدولة مفعّلة حالياً.{Environment.NewLine}{autoRamLine}{Environment.NewLine}{hotkeyLine}";
        }
        else
        {
            var rulesLines = enabledRules.Select(r => $"- {r.Name}: {r.GetFrequencySummaryAr()} ({r.GetActionsSummaryAr()})");
            _schedulerSummaryBox.Text =
                $"المهام المجدولة المفعّلة ({enabledRules.Count}):{Environment.NewLine}{string.Join(Environment.NewLine, rulesLines)}{Environment.NewLine}{autoRamLine} | {hotkeyLine}";
        }

        if (announce)
        {
            _statusCallback("تم تحديث ملخص لوحة المعلومات.", false);
        }
    }

    public string BuildRamVoiceSummary()
    {
        var ram = _ramService.GetRamStatus();
        return $"حالة الرام: مستخدم {ram.UsagePercent:0.0} بالمئة، {ByteSizeFormatter.Format(ram.UsedPhysicalBytes)} من أصل {ByteSizeFormatter.Format(ram.TotalPhysicalBytes)}، المتاح {ByteSizeFormatter.Format(ram.AvailablePhysicalBytes)}.";
    }

    public async Task<string> BuildStorageVoiceSummaryAsync()
    {
        var drives = await _storageService.GetDrivesSummaryAsync();
        if (drives.Count == 0) return "لا توجد أقراص متاحة.";
        return "حالة التخزين: " + string.Join("؛ ", drives.Select(d =>
            $"القرص {d.Name} متاح فيه {ByteSizeFormatter.Format(d.FreeBytes)} بنسبة استخدام {d.UsedPercent:0.0} بالمئة"));
    }

    private async Task RunQuickComprehensiveAsync()
    {
        _statusCallback("جارٍ تنفيذ الصيانة السريعة الشاملة (ملفات مؤقتة + رام سريع + تنظيف DNS)...", false);
        var res = await _maintenanceService.RunQuickComprehensiveMaintenanceAsync(
            _storageService, _ramService, _settings, _logger);
        await RefreshSummaryAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task QuickOptimizeRamAsync()
    {
        _statusCallback("جارٍ تنفيذ التحسين السريع للرام مع احترام حد الأمان...", false);
        var res = await _ramService.OptimizeRamAsync(new RamCleanOptions
        {
            TrimWorkingSets = true,
            PurgeLowPriorityStandbyList = true
        }, _settings.ExcludedRamProcesses);

        await RefreshSummaryAsync(announce: false);
        var summary = $"اكتمل تحسين الرام السريع: تم تحرير {ByteSizeFormatter.Format(res.FreedBytes)} وتقليص {res.TrimmedProcessCount} عملية (مع حماية {res.SkippedProtectedCount} عملية أساسية).";
        _logger.Append("لوحة المعلومات", "تحسين الرام السريع", true, summary);
        _statusCallback(summary, false);
    }
}
