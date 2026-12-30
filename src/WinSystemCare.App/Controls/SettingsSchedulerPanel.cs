using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

public sealed class SettingsSchedulerPanel : UserControl
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly SchedulerService _schedulerService;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;

    // المجدول التلقائي
    private readonly ListView _rulesList;

    // الإعدادات العامة والرام التلقائي
    private readonly CheckBox _chkMinimizeToTray;
    private readonly CheckBox _chkStartWithWindows;
    private readonly CheckBox _chkAutoRestorePoint;
    private readonly CheckBox _chkDeleteToRecycleBin;
    private readonly CheckBox _chkAutoRamEnabled;
    private readonly NumericUpDown _numAutoRamThreshold;
    private readonly NumericUpDown _numAutoRamCooldown;
    private readonly CheckBox _chkAutoRamNotifySpeech;

    // سجل التنفيذ
    private readonly ListView _logList;

    public SettingsSchedulerPanel(
        AppSettings settings,
        SettingsStore settingsStore,
        SchedulerService schedulerService,
        ExecutionLogger logger,
        Action<string, bool> statusCallback)
    {
        _settings = settings;
        _settingsStore = settingsStore;
        _schedulerService = schedulerService;
        _logger = logger;
        _statusCallback = statusCallback;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "الإعدادات والمجدول التلقائي";

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            RowCount = 2,
            ColumnCount = 1
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(NvdaHelper.CreateHeading("الإعدادات والمجدول التلقائي للمهام"), 0, 0);

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            RightToLeft = RightToLeft.Yes,
            RightToLeftLayout = true,
            AccessibleName = "تبويبات الإعدادات والمجدول"
        };

        // 1. المجدول التلقائي
        var schedTab = new TabPage("المجدول التلقائي") { Padding = new Padding(8) };
        _rulesList = BuildSchedulerTab(schedTab);

        // 2. الإعدادات العامة والتحسين التلقائي للرام
        var generalTab = new TabPage("الإعدادات العامة والرام التلقائي") { Padding = new Padding(8) };
        (_chkMinimizeToTray, _chkStartWithWindows, _chkAutoRestorePoint, _chkDeleteToRecycleBin,
            _chkAutoRamEnabled, _numAutoRamThreshold, _numAutoRamCooldown, _chkAutoRamNotifySpeech) = BuildGeneralTab(generalTab);

        // 3. سجل التنفيذ
        var logTab = new TabPage("سجل التنفيذ") { Padding = new Padding(8) };
        _logList = BuildLogTab(logTab);

        tabs.TabPages.AddRange([schedTab, generalTab, logTab]);
        root.Controls.Add(tabs, 0, 1);
        Controls.Add(root);

        RefreshRulesList();
        RefreshLogList();
    }

    private ListView BuildSchedulerTab(TabPage tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(new Label
        {
            Text = "تُسجّل المهام هنا في مجدول مهام ويندوز (Windows Task Scheduler) لتعمل تلقائياً في مواعيدها حتى بعد إغلاق النافذة.",
            AutoSize = true,
            Margin = new Padding(4, 4, 4, 8)
        }, 0, 0);

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة المهام المجدولة",
            "يعرض المهام المجدولة ومواعيدها وحالتها وآخر تنفيذ");
        list.Columns.Add("اسم المهمة", 180);
        list.Columns.Add("الحالة", 80);
        list.Columns.Add("التوقيت والتكرار", 210);
        list.Columns.Add("المهام المختارة", 260);
        list.Columns.Add("آخر تنفيذ", 160);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("إضافة مهمة مجدولة", "إنشاء قاعدة جدولة جديدة", async (_, _) => await AddRuleAsync(), 165));
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("تعديل المحددة", "تعديل إعدادات المهمة المجدولة المحددة", async (_, _) => await EditSelectedRuleAsync(), 140));
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("تفعيل / تعطيل", "تغيير حالة تفعيل المهمة المحددة", async (_, _) => await ToggleSelectedRuleAsync(), 135));
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("تشغيل الآن للتجربة", "تنفيذ المهمة المجدولة المحددة فوراً للتحقق من عملها", async (_, _) => await RunSelectedRuleNowAsync(), 165));
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("حذف المهمة", "حذف المهمة المجدولة وإزالتها من مجدول ويندوز", async (_, _) => await DeleteSelectedRuleAsync(), 125));

        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bar, 0, 2);
        tab.Controls.Add(layout);

        return list;
    }

    private (CheckBox, CheckBox, CheckBox, CheckBox, CheckBox, NumericUpDown, NumericUpDown, CheckBox) BuildGeneralTab(TabPage tab)
    {
        var stack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(8)
        };

        var genGroup = new GroupBox { Text = "سلوك التطبيق والأمان", Width = 680, AutoSize = true, Padding = new Padding(10) };
        var genFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, AutoSize = true };

        var chkTray = new CheckBox { Text = "تصغير التطبيق إلى علبة النظام (System Tray) عند إغلاق النافذة لمتابعة المراقبة بالخلفية", AutoSize = true, Checked = _settings.MinimizeToTrayOnClose };
        var chkStartup = new CheckBox { Text = "تشغيل الأداة تلقائياً في الخلفية عند بدء تشغيل ويندوز", AutoSize = true, Checked = _settings.StartWithWindows };
        var chkRestore = new CheckBox { Text = "إنشاء نقطة استعادة للنظام تلقائياً قبل حذف التطبيقات أو تعديل الخدمات", AutoSize = true, Checked = _settings.CreateRestorePointBeforeChanges };
        var chkRecycle = new CheckBox { Text = "نقل الملفات الكبيرة والمكررة المحذوفة إلى سلة المحذوفات بدلاً من الحذف النهائي", AutoSize = true, Checked = _settings.DeletePersonalFilesToRecycleBin };

        genFlow.Controls.AddRange([chkTray, chkStartup, chkRestore, chkRecycle]);
        genGroup.Controls.Add(genFlow);

        var ramGroup = new GroupBox { Text = "التحسين التلقائي الذكي للرام حسب نسبة الاستهلاك", Width = 680, AutoSize = true, Padding = new Padding(10) };
        var ramFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, AutoSize = true };

        var chkAutoRam = new CheckBox { Text = "تفعيل التحسين التلقائي للرام عند تجاوز نسبة استخدام محددة", AutoSize = true, Checked = _settings.AutoRamOptimizeEnabled };

        var thresholdRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        thresholdRow.Controls.Add(new Label { Text = "بدء التحسين تلقائياً عند تجاوز الرام نسبة (%):", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        var numThreshold = new NumericUpDown { Minimum = 50, Maximum = 95, Value = Math.Clamp(_settings.AutoRamThresholdPercent, 50, 95), Width = 70, AccessibleName = "نسبة استهلاك الرام للتنظيف التلقائي" };
        thresholdRow.Controls.Add(numThreshold);

        thresholdRow.Controls.Add(new Label { Text = "أقل فاصل زمني بين التنظيفات (دقائق):", AutoSize = true, Margin = new Padding(14, 8, 4, 4) });
        var numCooldown = new NumericUpDown { Minimum = 5, Maximum = 240, Value = Math.Clamp(_settings.AutoRamCooldownMinutes, 5, 240), Width = 70, AccessibleName = "الفاصل الزمني بين تنظيفات الرام التلقائية بالدقائق" };
        thresholdRow.Controls.Add(numCooldown);

        var chkNotifySpeech = new CheckBox
        {
            Text = "إعلان نتيجة التنظيف التلقائي للرام صوتياً عبر NVDA (معطّل افتراضياً منعاً لمقاطعتك أثناء العمل)",
            AutoSize = true,
            Checked = _settings.AutoRamNotifyViaScreenReader
        };

        ramFlow.Controls.AddRange([chkAutoRam, thresholdRow, chkNotifySpeech]);
        ramGroup.Controls.Add(ramFlow);

        var saveBtn = NvdaHelper.CreateAccessibleButton("حفظ جميع الإعدادات", "حفظ التغييرات وتطبيق خيار بدء التشغيل التلقائي", async (_, _) => await SaveGeneralSettingsAsync(), 190);

        stack.Controls.AddRange([genGroup, ramGroup, saveBtn]);
        tab.Controls.Add(stack);

        return (chkTray, chkStartup, chkRestore, chkRecycle, chkAutoRam, numThreshold, numCooldown, chkNotifySpeech);
    }

    private ListView BuildLogTab(TabPage tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var list = NvdaHelper.CreateAccessibleListView("سجل تنفيذ المهام", "يعرض سجل جميع المهام اليدوية والمجدولة ونتائجها");
        list.Columns.Add("التاريخ والوقت", 150);
        list.Columns.Add("المصدر", 115);
        list.Columns.Add("الإجراء", 185);
        list.Columns.Add("الحالة", 80);
        list.Columns.Add("التفاصيل", 360);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث السجل", "إعادة تحميل سجل العمليات", (_, _) =>
        {
            RefreshLogList();
            _statusCallback("تم تحديث سجل التنفيذ.", false);
        }, 135));
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("مسح السجل", "حذف جميع السجلات المحفوظة", (_, _) =>
        {
            _logger.Clear();
            RefreshLogList();
            _statusCallback("تم مسح سجل التنفيذ.", false);
        }, 125));

        layout.Controls.Add(list, 0, 0);
        layout.Controls.Add(bar, 0, 1);
        tab.Controls.Add(layout);

        return list;
    }

    public void RefreshRulesList()
    {
        _rulesList.BeginUpdate();
        _rulesList.Items.Clear();
        foreach (var rule in _settings.ScheduledRules)
        {
            var item = new ListViewItem(rule.Name) { Tag = rule };
            item.SubItems.Add(rule.IsEnabled ? "مفعّلة" : "متوقفة");
            item.SubItems.Add(rule.GetFrequencySummaryAr());
            item.SubItems.Add(rule.GetActionsSummaryAr());
            item.SubItems.Add(rule.LastRunAt.HasValue ? rule.LastRunAt.Value.ToString("yyyy-MM-dd HH:mm") : "لم تُنفّذ بعد");
            _rulesList.Items.Add(item);
        }
        _rulesList.EndUpdate();
    }

    public void RefreshLogList()
    {
        var entries = _logger.GetAll();
        _logList.BeginUpdate();
        _logList.Items.Clear();
        foreach (var entry in entries)
        {
            var item = new ListViewItem(entry.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"));
            item.SubItems.Add(entry.Source);
            item.SubItems.Add(entry.ActionNameAr);
            item.SubItems.Add(entry.Success ? "نجاح" : "تنبيه/خطأ");
            item.SubItems.Add(entry.DetailsAr);
            _logList.Items.Add(item);
        }
        _logList.EndUpdate();
    }

    private ScheduledTaskRule? GetSelectedRule()
    {
        return _rulesList.SelectedItems.Count > 0 ? _rulesList.SelectedItems[0].Tag as ScheduledTaskRule : null;
    }

    private async Task AddRuleAsync()
    {
        using var dlg = new TaskRuleDialog();
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        _settings.ScheduledRules.Add(dlg.ResultRule);
        _settingsStore.Save(_settings);

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        var sync = await _schedulerService.SyncRuleToWindowsAsync(dlg.ResultRule, exePath);
        RefreshRulesList();
        _logger.Append("الإعدادات", $"إضافة مهمة مجدولة: {dlg.ResultRule.Name}", sync.Success, sync.MessageAr);
        RefreshLogList();
        _statusCallback(sync.MessageAr, !sync.Success);
    }

    private async Task EditSelectedRuleAsync()
    {
        var rule = GetSelectedRule();
        if (rule == null)
        {
            _statusCallback("يرجى اختيار مهمة مجدولة لتعديلها.", true);
            return;
        }

        using var dlg = new TaskRuleDialog(rule);
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        _settingsStore.Save(_settings);
        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        var sync = await _schedulerService.SyncRuleToWindowsAsync(rule, exePath);
        RefreshRulesList();
        _statusCallback(sync.MessageAr, !sync.Success);
    }

    private async Task ToggleSelectedRuleAsync()
    {
        var rule = GetSelectedRule();
        if (rule == null)
        {
            _statusCallback("يرجى اختيار مهمة مجدولة أولاً.", true);
            return;
        }

        rule.IsEnabled = !rule.IsEnabled;
        _settingsStore.Save(_settings);

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        var sync = await _schedulerService.SyncRuleToWindowsAsync(rule, exePath);
        RefreshRulesList();
        _statusCallback(rule.IsEnabled ? $"تم تفعيل المهمة ({rule.Name})." : $"تم إيقاف المهمة ({rule.Name}).", !sync.Success);
    }

    private async Task RunSelectedRuleNowAsync()
    {
        var rule = GetSelectedRule();
        if (rule == null)
        {
            _statusCallback("يرجى اختيار مهمة مجدولة لتشغيلها.", true);
            return;
        }

        _statusCallback($"جارٍ تنفيذ المهمة المجدولة ({rule.Name}) الآن...", false);
        var res = await _schedulerService.ExecuteRuleAsync(rule, _settings, source: "تشغيل تجريبي");
        RefreshRulesList();
        RefreshLogList();
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task DeleteSelectedRuleAsync()
    {
        var rule = GetSelectedRule();
        if (rule == null)
        {
            _statusCallback("يرجى اختيار مهمة مجدولة لحذفها.", true);
            return;
        }

        if (!SafetyConfirmDialog.Confirm(this, "تأكيد حذف مهمة مجدولة",
            $"هل تريد حذف المهمة المجدولة ({rule.Name}) وإزالتها من مجدول ويندوز؟",
            "نعم، حذف المهمة"))
            return;

        var res = await _schedulerService.RemoveRuleFromWindowsAsync(rule);
        _settings.ScheduledRules.Remove(rule);
        _settingsStore.Save(_settings);
        RefreshRulesList();
        _logger.Append("الإعدادات", $"حذف مهمة مجدولة: {rule.Name}", res.Success, res.MessageAr);
        RefreshLogList();
        _statusCallback($"تم حذف المهمة المجدولة ({rule.Name}).", false);
    }

    private async Task SaveGeneralSettingsAsync()
    {
        bool startupChanged = _settings.StartWithWindows != _chkStartWithWindows.Checked;
        _settings.MinimizeToTrayOnClose = _chkMinimizeToTray.Checked;
        _settings.StartWithWindows = _chkStartWithWindows.Checked;
        _settings.CreateRestorePointBeforeChanges = _chkAutoRestorePoint.Checked;
        _settings.DeletePersonalFilesToRecycleBin = _chkDeleteToRecycleBin.Checked;
        _settings.AutoRamOptimizeEnabled = _chkAutoRamEnabled.Checked;
        _settings.AutoRamThresholdPercent = (int)_numAutoRamThreshold.Value;
        _settings.AutoRamCooldownMinutes = (int)_numAutoRamCooldown.Value;
        _settings.AutoRamNotifyViaScreenReader = _chkAutoRamNotifySpeech.Checked;

        _settingsStore.Save(_settings);

        if (startupChanged)
        {
            var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
            var res = await _schedulerService.ConfigureStartWithWindowsAsync(_settings.StartWithWindows, exePath);
            _statusCallback(res.MessageAr, !res.Success);
            return;
        }

        _statusCallback("تم حفظ جميع الإعدادات بنجاح.", false);
    }
}
