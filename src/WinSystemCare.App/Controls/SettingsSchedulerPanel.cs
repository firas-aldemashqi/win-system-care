using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

public sealed class SettingsSchedulerPanel : UserControl, INavigableSection
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly SchedulerService _schedulerService;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;
    private readonly Action<AppSettings>? _onSettingsReplaced;
    private readonly Action<bool>? _onGlobalHotkeyChanged;
    private readonly SettingsHubPanel _hub;

    // المجدول التلقائي
    private readonly Label _rulesSummaryLabel;
    private readonly ListView _rulesList;
    private readonly Button _btnEditRule;
    private readonly Button _btnToggleRule;
    private readonly Button _btnRunRule;
    private readonly Button _btnDeleteRule;

    // الإعدادات العامة والرام التلقائي
    private readonly CheckedListBox _generalOptionsList;
    private readonly NumericUpDown _numAutoRamThreshold;
    private readonly NumericUpDown _numAutoRamCooldown;

    // سجل التنفيذ
    private readonly Label _logSummaryLabel;
    private readonly ListView _logList;

    public bool CanGoBack => _hub.CanGoBack;
    public bool TryGoBack() => _hub.TryGoBack();
    public void ResetToHub() => _hub.ResetToHub();
    public void FocusPrimaryControl() => _hub.FocusPrimaryControl();

    public SettingsSchedulerPanel(
        AppSettings settings,
        SettingsStore settingsStore,
        SchedulerService schedulerService,
        ExecutionLogger logger,
        Action<string, bool> statusCallback,
        Action<bool>? onGlobalHotkeyChanged = null,
        Action<AppSettings>? onSettingsReplaced = null)
    {
        _settings = settings;
        _settingsStore = settingsStore;
        _schedulerService = schedulerService;
        _logger = logger;
        _statusCallback = statusCallback;
        _onGlobalHotkeyChanged = onGlobalHotkeyChanged;
        _onSettingsReplaced = onSettingsReplaced;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "الإعدادات والمجدول التلقائي";

        _hub = new SettingsHubPanel(
            "الإعدادات والمجدول التلقائي",
            "اختر قسماً فرعياً بالأسهم واضغط Enter أو مسافة لفتحه (Escape أو Alt+سهم يمين للرجوع).");

        var schedPanel = new Panel { Dock = DockStyle.Fill };
        (_rulesSummaryLabel, _rulesList, _btnEditRule, _btnToggleRule, _btnRunRule, _btnDeleteRule) = BuildSchedulerTab(schedPanel);

        var generalPanel = new Panel { Dock = DockStyle.Fill };
        (_generalOptionsList, _numAutoRamThreshold, _numAutoRamCooldown) = BuildGeneralTab(generalPanel);

        var logPanel = new Panel { Dock = DockStyle.Fill };
        (_logSummaryLabel, _logList) = BuildLogTab(logPanel);

        _hub.AddSubPage(
            "المجدول التلقائي للمهام",
            "تحديد مواعيد تلقائية لمهام الصيانة والتنظيف لتعمل من تلقاء نفسها حتى بعد إغلاق النافذة.",
            schedPanel,
            () => { RefreshRulesList(); return Task.CompletedTask; });

        _hub.AddSubPage(
            "الإعدادات العامة والرام التلقائي",
            "خيارات التشغيل في الخلفية، بدء التشغيل مع ويندوز، الاختصار السريع Ctrl+Alt+M، التنظيف التلقائي للرام، والنسخ الاحتياطي للإعدادات.",
            generalPanel,
            () => { LoadGeneralSettingsIntoControls(); return Task.CompletedTask; });

        _hub.AddSubPage(
            "سجل التنفيذ",
            "عرض سجل جميع عمليات الصيانة والتنظيف اليدوية والمجدولة ونتائجها.",
            logPanel,
            () => { RefreshLogList(); return Task.CompletedTask; });

        Controls.Add(_hub);
        RefreshAllViews();
    }

    private (Label, ListView, Button, Button, Button, Button) BuildSchedulerTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var summaryLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "ملخص المهام المجدولة"
        };

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة المهام المجدولة",
            "اضغط Enter لتعديل المهمة أو Delete لحذفها أو Shift+F10 لقائمة الخيارات.");
        list.Columns.Add("اسم المهمة", 180);
        list.Columns.Add("الحالة", 80);
        list.Columns.Add("التوقيت والتكرار", 215);
        list.Columns.Add("المهام المختارة", 265);
        list.Columns.Add("آخر تنفيذ", 155);
        list.SelectedIndexChanged += (_, _) => UpdateRuleButtons();
        list.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && GetSelectedRule() != null)
            {
                e.Handled = true;
                await EditSelectedRuleAsync();
            }
            else if (e.KeyCode == Keys.Delete && GetSelectedRule() != null)
            {
                e.Handled = true;
                await DeleteSelectedRuleAsync();
            }
        };

        var ruleMenu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        ruleMenu.Items.Add("تعديل المهمة المحددة...", null, async (_, _) => await EditSelectedRuleAsync());
        ruleMenu.Items.Add("تفعيل / تعطيل المهمة", null, async (_, _) => await ToggleSelectedRuleAsync());
        ruleMenu.Items.Add("تشغيل الآن للتجربة", null, async (_, _) => await RunSelectedRuleNowAsync());
        ruleMenu.Items.Add(new ToolStripSeparator());
        ruleMenu.Items.Add("حذف المهمة...", null, async (_, _) => await DeleteSelectedRuleAsync());
        list.ContextMenuStrip = ruleMenu;

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var btnAdd = NvdaHelper.CreateAccessibleButton("إضافة مهمة مجدولة...", "إنشاء قاعدة جدولة جديدة تعمل تلقائياً في ويندوز", async (_, _) => await AddRuleAsync(), 170);
        var btnEdit = NvdaHelper.CreateAccessibleButton("تعديل...", "تعديل المهمة المجدولة المحددة", async (_, _) => await EditSelectedRuleAsync(), 110);
        var btnToggle = NvdaHelper.CreateAccessibleButton("تفعيل / تعطيل", "تغيير حالة تفعيل المهمة المحددة", async (_, _) => await ToggleSelectedRuleAsync(), 130);
        var btnRun = NvdaHelper.CreateAccessibleButton("تشغيل الآن", "تنفيذ المهمة المجدولة المحددة فوراً للتجربة", async (_, _) => await RunSelectedRuleNowAsync(), 120);
        var btnDelete = NvdaHelper.CreateAccessibleButton("حذف...", "حذف المهمة المجدولة وإزالتها من مجدول ويندوز", async (_, _) => await DeleteSelectedRuleAsync(), 105);

        bar.Controls.AddRange([btnAdd, btnEdit, btnToggle, btnRun, btnDelete]);

        layout.Controls.Add(summaryLabel, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bar, 0, 2);
        tab.Controls.Add(layout);

        return (summaryLabel, list, btnEdit, btnToggle, btnRun, btnDelete);
    }

    private (CheckedListBox, NumericUpDown, NumericUpDown) BuildGeneralTab(Panel tab)
    {
        // تخطيط جدولي صريح وثابت (بدون AutoSize مع Dock.Fill) لضمان وضوح جميع الخيارات وعدم قصّها
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var optionsGroup = new GroupBox
        {
            Text = "خيارات التطبيق والأمان والرام التلقائي (تصفح بالأسهم وحدد بالمسافة)",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };

        var optionsList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            IntegralHeight = false,
            AccessibleName = "قائمة الإعدادات العامة",
            AccessibleDescription = "استخدم الأسهم ومفتاح المسافة لتفعيل أو تعطيل كل إعداد ثم اضغط حفظ جميع الإعدادات"
        };
        optionsList.Items.Add("إبقاء الأداة تعمل في الخلفية بجوار الساعة عند إغلاق النافذة", false);
        optionsList.Items.Add("تشغيل الأداة تلقائياً في الخلفية عند بدء تشغيل ويندوز", false);
        optionsList.Items.Add("إنشاء نقطة استعادة للنظام تلقائياً قبل حذف التطبيقات أو تعديل الخدمات (موصى به)", false);
        optionsList.Items.Add("نقل الملفات الكبيرة والمكررة المحذوفة إلى سلة المحذوفات بدلاً من الحذف النهائي", false);
        optionsList.Items.Add("تفعيل التحسين التلقائي للرام عند تجاوز النسبة المحددة أدناه", false);
        optionsList.Items.Add("إعلان نتيجة التنظيف التلقائي للرام صوتياً عبر NVDA (معطّل افتراضياً منعاً للمقاطعة)", false);
        optionsList.Items.Add("تفعيل الاختصار السريع (Ctrl+Alt+M) لتنظيف الرام من أي مكان حتى أثناء التصغير", false);
        optionsList.Items.Add("البحث التلقائي عن التحديثات عند كل تشغيل للأداة", false);
        optionsList.ItemCheck += (_, e) =>
        {
            if (e.Index == 4)
            {
                bool willEnable = e.NewValue == CheckState.Checked;
                BeginInvoke(() => UpdateAutoRamInputsEnabled(willEnable));
            }
        };
        optionsGroup.Controls.Add(optionsList);

        var ramValuesGroup = new GroupBox
        {
            Text = "حدود التحسين التلقائي للرام",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };

        var ramTable = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 2 };
        ramTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));
        ramTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        ramTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        ramTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

        var lblThreshold = new Label
        {
            Text = "نسبة استهلاك الرام لبدء التحسين التلقائي (%):",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight
        };
        var numThreshold = new NumericUpDown
        {
            Minimum = 50,
            Maximum = 95,
            Value = 82,
            Width = 90,
            AccessibleName = "نسبة استهلاك الرام لبدء التحسين التلقائي بالمئة"
        };

        var lblCooldown = new Label
        {
            Text = "أقل فاصل زمني بين عمليات التحسين التلقائي (دقائق):",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight
        };
        var numCooldown = new NumericUpDown
        {
            Minimum = 5,
            Maximum = 240,
            Value = 15,
            Width = 90,
            AccessibleName = "أقل فاصل زمني بين عمليات التحسين التلقائي للرام بالدقائق"
        };

        ramTable.Controls.Add(lblThreshold, 0, 0);
        ramTable.Controls.Add(numThreshold, 1, 0);
        ramTable.Controls.Add(lblCooldown, 0, 1);
        ramTable.Controls.Add(numCooldown, 1, 1);
        ramValuesGroup.Controls.Add(ramTable);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
        footer.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "حفظ جميع الإعدادات",
            "حفظ الإعدادات وتطبيق التغييرات فوراً",
            async (_, _) => await SaveGeneralSettingsAsync(),
            175));
        footer.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "حفظ نسخة احتياطية...",
            "حفظ نسخة احتياطية من إعدادات الأداة والمجدول وقوائم الاستثناءات في ملف",
            (_, _) => ExportSettings(),
            175));
        footer.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "استعادة نسخة احتياطية...",
            "استعادة إعدادات الأداة وجداول الصيانة من ملف محفوظ سابقاً",
            (_, _) => ImportSettings(),
            185));

        layout.Controls.Add(optionsGroup, 0, 0);
        layout.Controls.Add(ramValuesGroup, 0, 1);
        layout.Controls.Add(footer, 0, 2);
        tab.Controls.Add(layout);

        return (optionsList, numThreshold, numCooldown);
    }

    private (Label, ListView) BuildLogTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var summaryLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "ملخص سجل التنفيذ"
        };

        var list = NvdaHelper.CreateAccessibleListView("سجل تنفيذ المهام", "يعرض سجل جميع المهام اليدوية والمجدولة ونتائجها بترتيب الأحدث أولاً");
        list.Columns.Add("التاريخ والوقت", 150);
        list.Columns.Add("المصدر", 115);
        list.Columns.Add("الإجراء", 185);
        list.Columns.Add("الحالة", 80);
        list.Columns.Add("التفاصيل", 360);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث السجل", "إعادة قراءة سجل العمليات من القرص", (_, _) =>
        {
            RefreshLogList();
            _statusCallback(_logSummaryLabel.Text, false);
        }, 135));
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("مسح السجل", "حذف جميع السجلات المحفوظة", (_, _) =>
        {
            _logger.Clear();
            RefreshLogList();
            _statusCallback("تم مسح سجل التنفيذ.", false);
        }, 125));

        layout.Controls.Add(summaryLabel, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bar, 0, 2);
        tab.Controls.Add(layout);

        return (summaryLabel, list);
    }

    public void RefreshAllViews()
    {
        RefreshRulesList();
        LoadGeneralSettingsIntoControls();
        RefreshLogList();
    }

    private void LoadGeneralSettingsIntoControls()
    {
        _generalOptionsList.SetItemChecked(0, _settings.MinimizeToTrayOnClose);
        _generalOptionsList.SetItemChecked(1, _settings.StartWithWindows);
        _generalOptionsList.SetItemChecked(2, _settings.CreateRestorePointBeforeChanges);
        _generalOptionsList.SetItemChecked(3, _settings.DeletePersonalFilesToRecycleBin);
        _generalOptionsList.SetItemChecked(4, _settings.AutoRamOptimizeEnabled);
        _generalOptionsList.SetItemChecked(5, _settings.AutoRamNotifyViaScreenReader);
        _generalOptionsList.SetItemChecked(6, _settings.GlobalRamHotkeyEnabled);
        _generalOptionsList.SetItemChecked(7, _settings.CheckForUpdatesOnStartup);

        _numAutoRamThreshold.Value = Math.Clamp(_settings.AutoRamThresholdPercent, 50, 95);
        _numAutoRamCooldown.Value = Math.Clamp(_settings.AutoRamCooldownMinutes, 5, 240);
        UpdateAutoRamInputsEnabled(_settings.AutoRamOptimizeEnabled);
    }

    private void UpdateAutoRamInputsEnabled(bool enabled)
    {
        _numAutoRamThreshold.Enabled = enabled;
        _numAutoRamCooldown.Enabled = enabled;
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

        int total = _settings.ScheduledRules.Count;
        int active = _settings.ScheduledRules.Count(r => r.IsEnabled);
        _rulesSummaryLabel.Text = total == 0
            ? "لا توجد مهام مجدولة حالياً — اضغط (إضافة مهمة مجدولة...) لإنشاء أول مهمة تلقائية."
            : $"عدد المهام المجدولة: {total} (المفعّلة: {active}) — تعمل تلقائياً في مواعيدها عبر ويندوز.";

        UpdateRuleButtons();
    }

    private void UpdateRuleButtons()
    {
        bool hasSelection = GetSelectedRule() != null;
        _btnEditRule.Enabled = hasSelection;
        _btnToggleRule.Enabled = hasSelection;
        _btnRunRule.Enabled = hasSelection;
        _btnDeleteRule.Enabled = hasSelection;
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

        _logSummaryLabel.Text = entries.Count == 0
            ? "سجل التنفيذ فارغ حالياً — ستُسجّل هنا نتائج المهام اليدوية والمجدولة فور تنفيذها."
            : $"عدد العمليات المسجلة: {entries.Count} عملية (الأحدث في الأعلى).";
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
        bool newStartWithWindows = _generalOptionsList.GetItemChecked(1);
        bool startupChanged = _settings.StartWithWindows != newStartWithWindows;

        _settings.MinimizeToTrayOnClose = _generalOptionsList.GetItemChecked(0);
        _settings.StartWithWindows = newStartWithWindows;
        _settings.CreateRestorePointBeforeChanges = _generalOptionsList.GetItemChecked(2);
        _settings.DeletePersonalFilesToRecycleBin = _generalOptionsList.GetItemChecked(3);
        _settings.AutoRamOptimizeEnabled = _generalOptionsList.GetItemChecked(4);
        _settings.AutoRamNotifyViaScreenReader = _generalOptionsList.GetItemChecked(5);
        _settings.GlobalRamHotkeyEnabled = _generalOptionsList.GetItemChecked(6);
        _settings.CheckForUpdatesOnStartup = _generalOptionsList.GetItemChecked(7);
        _settings.AutoRamThresholdPercent = (int)_numAutoRamThreshold.Value;
        _settings.AutoRamCooldownMinutes = (int)_numAutoRamCooldown.Value;

        _settingsStore.Save(_settings);
        _onGlobalHotkeyChanged?.Invoke(_settings.GlobalRamHotkeyEnabled);
        _logger.Append("الإعدادات", "حفظ الإعدادات العامة", true, "تم حفظ تفضيلات الأداة وإعدادات الرام التلقائي والاختصار السريع.");
        RefreshLogList();

        if (startupChanged)
        {
            var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
            var res = await _schedulerService.ConfigureStartWithWindowsAsync(_settings.StartWithWindows, exePath);
            _statusCallback(res.MessageAr, !res.Success);
            return;
        }

        _statusCallback("تم حفظ جميع الإعدادات بنجاح.", false);
    }

    private void ExportSettings()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "حفظ نسخة احتياطية لإعدادات أداة صيانة النظام",
            Filter = "ملف نسخة احتياطية للإعدادات (*.json)|*.json",
            FileName = $"WinSystemCare-Backup-{DateTime.Now:yyyy-MM-dd}.json"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            _settingsStore.ExportToFile(_settings, dlg.FileName);
            _logger.Append("الإعدادات", "حفظ نسخة احتياطية", true, $"تم الحفظ في: {dlg.FileName}");
            RefreshLogList();
            _statusCallback("تم حفظ نسخة احتياطية من جميع الإعدادات وجداول الصيانة وقوائم الاستثناءات بنجاح.", false);
        }
        catch (Exception ex)
        {
            _statusCallback($"تعذر حفظ النسخة الاحتياطية: {ex.Message}", true);
        }
    }

    private void ImportSettings()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "استعادة نسخة احتياطية لإعدادات أداة صيانة النظام",
            Filter = "ملف نسخة احتياطية للإعدادات (*.json)|*.json"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        if (!SafetyConfirmDialog.Confirm(this, "تأكيد استيراد الإعدادات",
            "سيتم استبدال الإعدادات الحالية وجداول الصيانة وقوائم الاستثناءات بمحتويات الملف المختار. هل تريد المتابعة؟",
            "نعم، استيراد الإعدادات"))
            return;

        try
        {
            var imported = _settingsStore.ImportFromFile(dlg.FileName);
            // نسخ القيم داخل الكائن المشترك _settings حتى تنعكس فوراً على جميع الشاشات
            _settings.MinimizeToTrayOnClose = imported.MinimizeToTrayOnClose;
            _settings.StartWithWindows = imported.StartWithWindows;
            _settings.CreateRestorePointBeforeChanges = imported.CreateRestorePointBeforeChanges;
            _settings.DeletePersonalFilesToRecycleBin = imported.DeletePersonalFilesToRecycleBin;
            _settings.AutoRamOptimizeEnabled = imported.AutoRamOptimizeEnabled;
            _settings.AutoRamThresholdPercent = imported.AutoRamThresholdPercent;
            _settings.AutoRamCooldownMinutes = imported.AutoRamCooldownMinutes;
            _settings.AutoRamNotifyViaScreenReader = imported.AutoRamNotifyViaScreenReader;
            _settings.GlobalRamHotkeyEnabled = imported.GlobalRamHotkeyEnabled;

            _settings.ExcludedStorageFolders.Clear();
            _settings.ExcludedStorageFolders.AddRange(imported.ExcludedStorageFolders);
            _settings.ExcludedRamProcesses.Clear();
            _settings.ExcludedRamProcesses.AddRange(imported.ExcludedRamProcesses);
            _settings.ScheduledRules.Clear();
            _settings.ScheduledRules.AddRange(imported.ScheduledRules);
            _settings.ServiceBackups.Clear();
            _settings.ServiceBackups.AddRange(imported.ServiceBackups);
            _settings.DisabledStartupBackups.Clear();
            _settings.DisabledStartupBackups.AddRange(imported.DisabledStartupBackups);

            _onGlobalHotkeyChanged?.Invoke(_settings.GlobalRamHotkeyEnabled);
            _onSettingsReplaced?.Invoke(_settings);
            RefreshAllViews();
            _logger.Append("الإعدادات", "استيراد الإعدادات", true, $"تم الاستيراد من: {dlg.FileName}");
            RefreshLogList();
            _statusCallback("تم استيراد الإعدادات وجداول الصيانة بنجاح.", false);
        }
        catch (Exception ex)
        {
            _statusCallback($"تعذر استيراد ملف الإعدادات: {ex.Message}", true);
        }
    }
}
