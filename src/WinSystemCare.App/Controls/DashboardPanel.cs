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
    private readonly Func<GlobalHotkeyRegistrationResult>? _getHotkeyStatus;

    private readonly GroupBox _ramGroup;
    private readonly TextBox _ramSummaryBox;
    private readonly TextBox _storageSummaryBox;
    private readonly TextBox _schedulerSummaryBox;

    public DashboardPanel(
        RamService ramService,
        StorageService storageService,
        SystemMaintenanceService maintenanceService,
        ExecutionLogger logger,
        AppSettings settings,
        Action<string, bool> statusCallback,
        Func<GlobalHotkeyRegistrationResult>? getHotkeyStatus = null)
    {
        _ramService = ramService;
        _storageService = storageService;
        _maintenanceService = maintenanceService;
        _logger = logger;
        _settings = settings;
        _statusCallback = statusCallback;
        _getHotkeyStatus = getHotkeyStatus;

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

        var initialHotkey = GlobalHotkeyHelper.FromSettings(_settings).DisplayText;
        _ramGroup = WrapInGroup($"حالة الرام (Ctrl+Shift+R للإعلان الصوتي | {initialHotkey} للتقليص العالمي)", _ramSummaryBox);
        layout.Controls.Add(_ramGroup, 0, 1);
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
            "تنظيف الملفات المؤقتة وتقليص الرام وإنعاش اتصال الإنترنت في خطوة واحدة",
            async (_, _) => await RunQuickComprehensiveAsync(),
            175));

        actionsBar.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "تقليص الرام السريع الآن",
            "تقليص الذاكرة النشطة للبرامج مؤقتاً مع حماية NVDA وبرامج النظام",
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
        var hotkeyStatus = _getHotkeyStatus?.Invoke();
        var hotkeySpec = hotkeyStatus?.ConfiguredSpec ?? GlobalHotkeyHelper.FromSettings(_settings);
        _ramGroup.Text = hotkeyStatus is { Enabled: true, Registered: true }
            ? $"حالة الرام (Ctrl+Shift+R للإعلان الصوتي | {hotkeySpec.DisplayText} للتقليص العالمي)"
            : "حالة الرام (Ctrl+Shift+R للإعلان الصوتي)";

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
            ? $"التقليص التلقائي للرام: مفعّل عند تجاوز {_settings.AutoRamThresholdPercent}%."
            : "التقليص التلقائي للرام حسب الحد: متوقف حالياً.";
        var hotkeyLine = hotkeyStatus != null
            ? hotkeyStatus.StatusSummaryAr
            : _settings.GlobalRamHotkeyEnabled
                ? $"الاختصار العالمي لتقليص الرام ({hotkeySpec.DisplayText}): لم يُسجَّل بعد."
                : $"الاختصار العالمي لتقليص الرام ({hotkeySpec.DisplayText}): متوقف.";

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
        _statusCallback("جارٍ تنفيذ الصيانة السريعة الشاملة (الملفات المؤقتة + تقليص الرام + إنعاش اتصال الإنترنت)...", false);
        var res = await _maintenanceService.RunQuickComprehensiveMaintenanceAsync(
            _storageService, _ramService, _settings, _logger);
        await RefreshSummaryAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task QuickOptimizeRamAsync()
    {
        _statusCallback("جارٍ تقليص الذاكرة النشطة للبرامج مع حماية النظام وNVDA...", false);
        var res = await _ramService.OptimizeRamAsync(new RamCleanOptions
        {
            TrimWorkingSets = true,
            PurgeLowPriorityStandbyList = true
        }, _settings.ExcludedRamProcesses);

        await RefreshSummaryAsync(announce: false);
        var summary = $"اكتمل تقليص الرام السريع لـ {res.TrimmedProcessCount} برنامج (مع حماية {res.SkippedProtectedCount} عملية) — الاستهلاك الفوري: من {ByteSizeFormatter.Format(res.BeforeUsedBytes)} إلى {ByteSizeFormatter.Format(res.AfterUsedBytes)} (أثر مؤقت).";
        bool ok = res.WarningsAr.Count == 0;
        if (!ok)
        {
            summary += $" | تنبيه: {string.Join("؛ ", res.WarningsAr)}";
        }
        _logger.Append("لوحة المعلومات", "تقليص الرام السريع", ok, summary);
        _statusCallback(summary, !ok);
    }
}
