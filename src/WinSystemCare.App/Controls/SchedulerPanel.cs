using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

/// <summary>
/// قسم «المجدول التلقائي» المستقل بالكامل عن إعدادات الأداة:
/// - قائمة زر التطبيقات ديناميكية بحسب حالة المهمة (أو بالأعداد الدقيقة عند تحديد عدة مهام).
/// - اختصار Delete للحذف المباشر مع التأكيد.
/// - الشريط السفلي مخصص للعمليات المتعددة فقط ويظهر حصراً عند تحديد مهمتين فأكثر.
/// - إعلان صريح لقارئ الشاشة NVDA عندما تكون القائمة فارغة.
/// - تصدير واستيراد المهام المجدولة بامتداد .wsctasks حصراً.
/// </summary>
public sealed class SchedulerPanel : UserControl, INavigableSection
{
    private const string EmptyListMessageAr = "لا توجد مهام مجدولة بعد، يمكنك إضافة مهام مجدولة والعثور عليها هنا.";

    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly SchedulerService _schedulerService;
    private readonly RamService _ramService;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;
    private readonly Action? _onRulesChanged;
    private readonly Func<string>? _getHotkeySummary;
    private readonly SettingsHubPanel _hub;

    private readonly Label _rulesSummaryLabel;
    private readonly ListView _rulesList;
    private readonly ContextMenuStrip _rulesContextMenu;
    private readonly Button _btnExportRules;
    private readonly FlowLayoutPanel _multiActionBar;
    private readonly Button _btnMultiPause;
    private readonly Button _btnMultiResume;
    private readonly Button _btnMultiStop;
    private readonly Button _btnMultiStart;
    private readonly Button _btnMultiExport;
    private readonly Button _btnMultiDelete;

    private readonly Label _logSummaryLabel;
    private readonly ListView _logList;

    public bool CanGoBack => _hub.CanGoBack;
    public bool TryGoBack() => _hub.TryGoBack();
    public void ResetToHub() => _hub.ResetToHub();
    public void FocusPrimaryControl() => _hub.FocusPrimaryControl();

    public SchedulerPanel(
        AppSettings settings,
        SettingsStore settingsStore,
        SchedulerService schedulerService,
        ExecutionLogger logger,
        Action<string, bool> statusCallback,
        Action? onRulesChanged = null,
        Func<string>? getHotkeySummary = null,
        RamService? ramService = null)
    {
        _settings = settings;
        _settingsStore = settingsStore;
        _schedulerService = schedulerService;
        _ramService = ramService ?? new RamService();
        _logger = logger;
        _statusCallback = statusCallback;
        _onRulesChanged = onRulesChanged;
        _getHotkeySummary = getHotkeySummary;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "المجدول التلقائي";

        _hub = new SettingsHubPanel(
            "المجدول التلقائي للمهام",
            "اختر قسماً فرعياً بالأسهم واضغط Enter أو مسافة لفتحه (Escape أو Alt+سهم يمين للرجوع).");

        var schedPanel = new Panel { Dock = DockStyle.Fill };
        (
            _rulesSummaryLabel,
            _rulesList,
            _rulesContextMenu,
            _btnExportRules,
            _multiActionBar,
            _btnMultiPause,
            _btnMultiResume,
            _btnMultiStop,
            _btnMultiStart,
            _btnMultiExport,
            _btnMultiDelete
        ) = BuildSchedulerTab(schedPanel);

        var logPanel = new Panel { Dock = DockStyle.Fill };
        (_logSummaryLabel, _logList) = BuildLogTab(logPanel);

        _hub.AddSubPage(
            "المهام التلقائية والمجدولة",
            "إنشاء وإدارة المهام التلقائية (بالوقت، بنسبة استهلاك الرام، أو بالاختصار العالمي)، وتصديرها واستيرادها بامتداد .wsctasks.",
            schedPanel,
            () => { RefreshRulesList(); return Task.CompletedTask; });

        _hub.AddSubPage(
            "سجل التنفيذ",
            "عرض سجل جميع عمليات الصيانة والتنظيف اليدوية والمجدولة ونتائجها.",
            logPanel,
            () => { RefreshLogList(); return Task.CompletedTask; });

        Controls.Add(_hub);
        RefreshAllViews();
    }

    private (
        Label,
        ListView,
        ContextMenuStrip,
        Button,
        FlowLayoutPanel,
        Button,
        Button,
        Button,
        Button,
        Button,
        Button) BuildSchedulerTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // شريط الإضافة والتصدير والاستيراد العلوي
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36)); // الملخص / رسالة القائمة الفارغة
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // القائمة
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));     // الشريط السفلي للتحكم الجماعي (مخفي حتى تحديد 2+)

        var topBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(0, 0, 0, 6)
        };
        var btnAdd = NvdaHelper.CreateAccessibleButton(
            "إضافة مهمة...",
            "إنشاء مهمة تلقائية أو مجدولة جديدة (بالوقت أو الرام أو الاختصار العالمي)",
            async (_, _) => await AddRuleAsync(),
            135);
        var btnExport = NvdaHelper.CreateAccessibleButton(
            "تصدير المهام...",
            $"تصدير المهام المحددة (أو جميع المهام) إلى ملف {ScheduledTaskRule.ExportFileExtension}",
            (_, _) => ExportRulesDialog(GetTargetRulesForExport()),
            140);
        var btnImport = NvdaHelper.CreateAccessibleButton(
            "استيراد مهام...",
            $"استيراد مهام مجدولة من ملف {ScheduledTaskRule.ExportFileExtension} وإضافتها إلى مهامك الحالية",
            async (_, _) => await ImportRulesDialogAsync(),
            135);
        topBar.Controls.AddRange([btnAdd, btnExport, btnImport]);

        var summaryLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "حالة قائمة المهام المجدولة"
        };

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة المهام التلقائية والمجدولة",
            "تصفح بالأسهم، اضغط زر التطبيقات لخيارات المهمة، المسافة لتحديد عدة مهام، ومفتاح Delete للحذف");
        list.CheckBoxes = true;
        list.Columns.Add("اسم المهمة", 185);
        list.Columns.Add("الحالة", 105);
        list.Columns.Add("المشغّل / التوقيت", 215);
        list.Columns.Add("نطاق التشغيل", 170);
        list.Columns.Add("العمليات", 220);
        list.Columns.Add("آخر تنفيذ", 130);

        var ctxMenu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        ctxMenu.Opening += (_, e) => BuildDynamicRulesContextMenu(e);
        list.ContextMenuStrip = ctxMenu;

        list.ItemChecked += (_, _) => UpdateMultiActionBar();
        list.SelectedIndexChanged += (_, _) => UpdateMultiActionBar();
        list.Enter += (_, _) =>
        {
            if (_settings.ScheduledRules.Count == 0)
            {
                NvdaHelper.Announce(this, EmptyListMessageAr);
            }
        };
        list.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Delete && e.Modifiers == Keys.None)
            {
                var targets = GetTargetRulesForDeleteKey();
                if (targets.Count > 0)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    await DeleteRulesAsync(targets);
                }
            }
        };

        // الشريط السفلي للتحكم الجماعي: مخفي بالكامل إلا عند تحديد مهمتين فأكثر
        var multiBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(0, 6, 0, 2),
            Visible = false,
            AccessibleName = "خيارات التحكم الجماعي للمهام المحددة"
        };

        var btnMultiPause = NvdaHelper.CreateAccessibleButton("تعليق مؤقت", "تعليق المهام النشطة المحددة مؤقتاً", async (_, _) => await PauseRulesAsync(GetCheckedRules()), 185);
        var btnMultiResume = NvdaHelper.CreateAccessibleButton("استئناف", "استئناف المهام المعلّقة المحددة", async (_, _) => await ResumeRulesAsync(GetCheckedRules()), 175);
        var btnMultiStop = NvdaHelper.CreateAccessibleButton("إيقاف", "إيقاف المهام المفعّلة المحددة", async (_, _) => await StopRulesAsync(GetCheckedRules()), 165);
        var btnMultiStart = NvdaHelper.CreateAccessibleButton("تشغيل", "تشغيل المهام المتوقفة المحددة", async (_, _) => await StartRulesAsync(GetCheckedRules()), 165);
        var btnMultiExport = NvdaHelper.CreateAccessibleButton("تصدير المحدد...", "تصدير المهام المحددة إلى ملف .wsctasks", (_, _) => ExportRulesDialog(GetCheckedRules()), 155);
        var btnMultiDelete = NvdaHelper.CreateAccessibleButton("حذف المحدد", "حذف المهام المحددة نهائياً (Delete)", async (_, _) => await DeleteRulesAsync(GetCheckedRules()), 155);

        multiBar.Controls.AddRange([btnMultiPause, btnMultiResume, btnMultiStop, btnMultiStart, btnMultiExport, btnMultiDelete]);

        layout.Controls.Add(topBar, 0, 0);
        layout.Controls.Add(summaryLabel, 0, 1);
        layout.Controls.Add(list, 0, 2);
        layout.Controls.Add(multiBar, 0, 3);
        tab.Controls.Add(layout);

        return (
            summaryLabel,
            list,
            ctxMenu,
            btnExport,
            multiBar,
            btnMultiPause,
            btnMultiResume,
            btnMultiStop,
            btnMultiStart,
            btnMultiExport,
            btnMultiDelete);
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
        list.Columns.Add("المصدر", 130);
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
        }, 115));

        layout.Controls.Add(summaryLabel, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bar, 0, 2);
        tab.Controls.Add(layout);

        return (summaryLabel, list);
    }

    public void RefreshAllViews()
    {
        RefreshRulesList();
        RefreshLogList();
    }

    public void RefreshRulesList()
    {
        var previouslyCheckedIds = GetCheckedRules()
            .Select(r => r.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        _rulesList.BeginUpdate();
        _rulesList.Items.Clear();
        foreach (var rule in _settings.ScheduledRules)
        {
            var item = new ListViewItem(rule.Name)
            {
                Tag = rule,
                Checked = previouslyCheckedIds.Contains(rule.Id)
            };
            item.SubItems.Add(rule.GetStatusSummaryAr());
            item.SubItems.Add(rule.GetFrequencySummaryAr());
            item.SubItems.Add(rule.GetScopeSummaryAr());
            item.SubItems.Add(rule.GetActionsSummaryAr());
            item.SubItems.Add(rule.LastRunAt.HasValue ? rule.LastRunAt.Value.ToString("yyyy-MM-dd HH:mm") : "لم تُنفّذ بعد");
            _rulesList.Items.Add(item);
        }
        _rulesList.EndUpdate();

        int total = _settings.ScheduledRules.Count;
        int active = _settings.ScheduledRules.Count(r => r.IsEnabled);
        int paused = _settings.ScheduledRules.Count(r => r.IsEnabled && r.IsPaused);
        var hotkeyInfo = _getHotkeySummary?.Invoke();

        _btnExportRules.Enabled = total > 0;

        if (total == 0)
        {
            _rulesSummaryLabel.Text = EmptyListMessageAr;
            _rulesList.AccessibleName = EmptyListMessageAr;
        }
        else if (active == 0)
        {
            _rulesSummaryLabel.Text = $"عدد المهام المحفوظة: {total} (النشطة: 0) — جميع المهام متوقفة، لذا لا تعمل أيقونة في صينية النظام.";
            _rulesList.AccessibleName = "قائمة المهام التلقائية والمجدولة";
        }
        else
        {
            var pausedPart = paused > 0 ? $"، المعلّقة مؤقتاً: {paused}" : string.Empty;
            var extra = !string.IsNullOrWhiteSpace(hotkeyInfo) ? $" | {hotkeyInfo}" : string.Empty;
            _rulesSummaryLabel.Text = $"عدد المهام: {total} (النشطة: {active}{pausedPart}) — اضغط زر التطبيقات لخيارات المهمة أو حدد عدة مهام للتحكم الجماعي.{extra}";
            _rulesList.AccessibleName = "قائمة المهام التلقائية والمجدولة";
        }

        UpdateMultiActionBar();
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

    /// <summary>
    /// يبني قائمة زر التطبيقات / الزر الأيمن ديناميكياً بحسب حالة المهمة الواحدة أو الأعداد الدقيقة للمهام المتعددة.
    /// </summary>
    private void BuildDynamicRulesContextMenu(System.ComponentModel.CancelEventArgs e)
    {
        _rulesContextMenu.Items.Clear();

        var checkedRules = GetCheckedRules();
        if (checkedRules.Count >= 2)
        {
            int n = checkedRules.Count;
            int pausable = checkedRules.Count(r => r.IsActiveNow);
            int resumable = checkedRules.Count(r => r.IsEnabled && r.IsPaused);
            int stoppable = checkedRules.Count(r => r.IsEnabled);
            int startable = checkedRules.Count(r => !r.IsEnabled);

            if (pausable > 0)
            {
                _rulesContextMenu.Items.Add(
                    FormatBatchActionLabel("تعليق", "مؤقتاً", pausable, n),
                    null,
                    async (_, _) => await PauseRulesAsync(checkedRules));
            }
            if (resumable > 0)
            {
                _rulesContextMenu.Items.Add(
                    FormatBatchActionLabel("استئناف", null, resumable, n),
                    null,
                    async (_, _) => await ResumeRulesAsync(checkedRules));
            }
            if (stoppable > 0)
            {
                _rulesContextMenu.Items.Add(
                    FormatBatchActionLabel("إيقاف", null, stoppable, n),
                    null,
                    async (_, _) => await StopRulesAsync(checkedRules));
            }
            if (startable > 0)
            {
                _rulesContextMenu.Items.Add(
                    FormatBatchActionLabel("تشغيل", null, startable, n),
                    null,
                    async (_, _) => await StartRulesAsync(checkedRules));
            }

            if (_rulesContextMenu.Items.Count > 0)
                _rulesContextMenu.Items.Add(new ToolStripSeparator());

            _rulesContextMenu.Items.Add(
                $"تصدير {FormatTasksCountAr(n)}...",
                null,
                (_, _) => ExportRulesDialog(checkedRules));

            _rulesContextMenu.Items.Add(
                $"حذف {FormatTasksCountAr(n)}... (Delete)",
                null,
                async (_, _) => await DeleteRulesAsync(checkedRules));
            return;
        }

        // حالة المهمة الواحدة (إما المحددة بمربع واحد أو التي يقف عليها التركيز)
        var single = checkedRules.Count == 1 ? checkedRules[0] : GetFocusedOrSelectedRule();
        if (single == null)
        {
            e.Cancel = true;
            return;
        }

        _rulesContextMenu.Items.Add("تعديل المهمة...", null, async (_, _) => await EditRuleAsync(single));
        _rulesContextMenu.Items.Add("تشغيل المهمة الآن", null, async (_, _) => await RunRuleNowAsync(single));
        _rulesContextMenu.Items.Add(new ToolStripSeparator());

        if (single.IsEnabled)
        {
            if (single.IsPaused)
                _rulesContextMenu.Items.Add("استئناف المهمة", null, async (_, _) => await ResumeRulesAsync([single]));
            else
                _rulesContextMenu.Items.Add("تعليق المهمة مؤقتاً", null, async (_, _) => await PauseRulesAsync([single]));

            _rulesContextMenu.Items.Add("إيقاف المهمة", null, async (_, _) => await StopRulesAsync([single]));
        }
        else
        {
            _rulesContextMenu.Items.Add("تشغيل المهمة", null, async (_, _) => await StartRulesAsync([single]));
        }

        _rulesContextMenu.Items.Add(new ToolStripSeparator());
        _rulesContextMenu.Items.Add("تصدير المهمة...", null, (_, _) => ExportRulesDialog([single]));
        _rulesContextMenu.Items.Add("حذف المهمة... (Delete)", null, async (_, _) => await DeleteRulesAsync([single]));
    }

    private void UpdateMultiActionBar()
    {
        var checkedRules = GetCheckedRules();
        bool showMulti = checkedRules.Count >= 2;
        _multiActionBar.Visible = showMulti;
        if (!showMulti)
            return;

        int n = checkedRules.Count;
        int pausable = checkedRules.Count(r => r.IsActiveNow);
        int resumable = checkedRules.Count(r => r.IsEnabled && r.IsPaused);
        int stoppable = checkedRules.Count(r => r.IsEnabled);
        int startable = checkedRules.Count(r => !r.IsEnabled);

        ConfigureBatchButton(_btnMultiPause, pausable > 0, FormatBatchActionLabel("تعليق", "مؤقتاً", pausable, n));
        ConfigureBatchButton(_btnMultiResume, resumable > 0, FormatBatchActionLabel("استئناف", null, resumable, n));
        ConfigureBatchButton(_btnMultiStop, stoppable > 0, FormatBatchActionLabel("إيقاف", null, stoppable, n));
        ConfigureBatchButton(_btnMultiStart, startable > 0, FormatBatchActionLabel("تشغيل", null, startable, n));
        ConfigureBatchButton(_btnMultiExport, true, $"تصدير {FormatTasksCountAr(n)}...");
        ConfigureBatchButton(_btnMultiDelete, true, $"حذف {FormatTasksCountAr(n)} (Delete)");
    }

    private static void ConfigureBatchButton(Button btn, bool visible, string text)
    {
        btn.Visible = visible;
        if (visible)
        {
            btn.Text = text;
            btn.AccessibleName = text;
            btn.AutoSize = true;
            btn.MinimumSize = new Size(140, 34);
        }
    }

    private static string FormatBatchActionLabel(string verb, string? suffix, int applicableCount, int totalSelected)
    {
        var suffixPart = string.IsNullOrWhiteSpace(suffix) ? string.Empty : $" {suffix}";
        if (applicableCount >= totalSelected)
            return $"{verb} المهام المحددة{suffixPart} ({totalSelected})";

        return $"{verb} {FormatTasksCountAr(applicableCount)}{suffixPart} من أصل {totalSelected}";
    }

    private static string FormatTasksCountAr(int count) => count switch
    {
        1 => "مهمة واحدة",
        2 => "مهمتين",
        >= 3 and <= 10 => $"{count} مهام",
        _ => $"{count} مهمة"
    };

    private List<ScheduledTaskRule> GetCheckedRules()
    {
        return _rulesList.CheckedItems
            .Cast<ListViewItem>()
            .Select(i => i.Tag as ScheduledTaskRule)
            .Where(r => r != null)
            .Cast<ScheduledTaskRule>()
            .ToList();
    }

    private ScheduledTaskRule? GetFocusedOrSelectedRule()
    {
        if (_rulesList.SelectedItems.Count > 0 && _rulesList.SelectedItems[0].Tag is ScheduledTaskRule sel)
            return sel;
        if (_rulesList.FocusedItem?.Tag is ScheduledTaskRule foc)
            return foc;
        return null;
    }

    private List<ScheduledTaskRule> GetTargetRulesForDeleteKey()
    {
        var checkedRules = GetCheckedRules();
        if (checkedRules.Count > 0)
            return checkedRules;

        var focused = GetFocusedOrSelectedRule();
        return focused != null ? [focused] : [];
    }

    private List<ScheduledTaskRule> GetTargetRulesForExport()
    {
        var checkedRules = GetCheckedRules();
        if (checkedRules.Count > 0)
            return checkedRules;

        return _settings.ScheduledRules.ToList();
    }

    private GlobalHotkeySpec? GetHungAppRescueHotkeySpec()
    {
        if (_settings.HungAppRescueEnabled &&
            GlobalHotkeyHelper.TryCreateSpec(
                _settings.HungAppRescueHotkeyCtrl,
                _settings.HungAppRescueHotkeyAlt,
                _settings.HungAppRescueHotkeyShift,
                _settings.HungAppRescueHotkeyKey,
                out var spec,
                out _))
        {
            return spec;
        }
        return null;
    }

    private async Task AddRuleAsync()
    {
        using var dlg = new TaskRuleDialog(
            existing: null,
            allExistingRules: _settings.ScheduledRules,
            ramService: _ramService,
            hungAppRescueHotkey: GetHungAppRescueHotkeySpec());
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        var rule = dlg.ResultRule;
        _settings.ScheduledRules.Add(rule);
        _settingsStore.Save(_settings);

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        var res = await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);
        _logger.Append("المجدول التلقائي", $"إضافة مهمة: {rule.Name}", res.Success, res.MessageAr);
        _onRulesChanged?.Invoke();
        RefreshAllViews();
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task EditRuleAsync(ScheduledTaskRule rule)
    {
        using var dlg = new TaskRuleDialog(
            rule,
            _settings.ScheduledRules,
            ramService: _ramService,
            hungAppRescueHotkey: GetHungAppRescueHotkeySpec());
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        _settingsStore.Save(_settings);
        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        var res = await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);
        _logger.Append("المجدول التلقائي", $"تعديل مهمة: {rule.Name}", res.Success, res.MessageAr);
        _onRulesChanged?.Invoke();
        RefreshAllViews();
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task PauseRulesAsync(List<ScheduledTaskRule> rules)
    {
        var targets = rules.Where(r => r.IsActiveNow).ToList();
        if (targets.Count == 0) return;

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        foreach (var rule in targets)
        {
            rule.IsPaused = true;
            await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
        }

        _settingsStore.Save(_settings);
        var msg = targets.Count == 1
            ? $"تم تعليق المهمة ({targets[0].Name}) مؤقتاً — لن تُستأنف حتى تضغط «استئناف المهمة»."
            : $"تم تعليق {FormatTasksCountAr(targets.Count)} مؤقتاً.";
        _logger.Append("المجدول التلقائي", "تعليق مهام مؤقتاً", true, msg);
        _onRulesChanged?.Invoke();
        RefreshAllViews();
        _statusCallback(msg, false);
    }

    private async Task ResumeRulesAsync(List<ScheduledTaskRule> rules)
    {
        var targets = rules.Where(r => r.IsEnabled && r.IsPaused).ToList();
        if (targets.Count == 0) return;

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        foreach (var rule in targets)
        {
            rule.IsPaused = false;
            await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
        }

        _settingsStore.Save(_settings);
        var msg = targets.Count == 1
            ? $"تم استئناف المهمة ({targets[0].Name}) بنجاح."
            : $"تم استئناف {FormatTasksCountAr(targets.Count)} بنجاح.";
        _logger.Append("المجدول التلقائي", "استئناف مهام", true, msg);
        _onRulesChanged?.Invoke();
        RefreshAllViews();
        _statusCallback(msg, false);
    }

    private async Task StopRulesAsync(List<ScheduledTaskRule> rules)
    {
        var targets = rules.Where(r => r.IsEnabled).ToList();
        if (targets.Count == 0) return;

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        foreach (var rule in targets)
        {
            rule.IsEnabled = false;
            rule.IsPaused = false;
            await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
        }

        _settingsStore.Save(_settings);
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);
        var msg = targets.Count == 1
            ? $"تم إيقاف المهمة ({targets[0].Name}) — تبقى محفوظة حتى تعيد تشغيلها."
            : $"تم إيقاف {FormatTasksCountAr(targets.Count)} بنجاح.";
        _logger.Append("المجدول التلقائي", "إيقاف مهام", true, msg);
        _onRulesChanged?.Invoke();
        RefreshAllViews();
        _statusCallback(msg, false);
    }

    private async Task StartRulesAsync(List<ScheduledTaskRule> rules)
    {
        var targets = rules.Where(r => !r.IsEnabled).ToList();
        if (targets.Count == 0) return;

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        foreach (var rule in targets)
        {
            rule.IsEnabled = true;
            rule.IsPaused = false;
            await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
        }

        _settingsStore.Save(_settings);
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);
        var msg = targets.Count == 1
            ? $"تم تشغيل المهمة ({targets[0].Name}) بنجاح."
            : $"تم تشغيل {FormatTasksCountAr(targets.Count)} بنجاح.";
        _logger.Append("المجدول التلقائي", "تشغيل مهام", true, msg);
        _onRulesChanged?.Invoke();
        RefreshAllViews();
        _statusCallback(msg, false);
    }

    private async Task RunRuleNowAsync(ScheduledTaskRule rule)
    {
        if (rule.Actions.HasFlag(ScheduledActionFlags.CloseHungOrOpenApp))
        {
            var apps = WindowRescueService.GetOpenDesktopApps();
            if (apps.Count == 0)
            {
                _statusCallback("لا توجد برامج مفتوحة أو عالقة قابلة للإغلاق حالياً.", false);
            }
            else
            {
                using var rescueDlg = new HungAppRescueDialog(apps);
                rescueDlg.ShowDialog(this);
                if (!string.IsNullOrWhiteSpace(rescueDlg.OutcomeMessageAr))
                {
                    _logger.Append("الإنقاذ السريع", $"تنفيذ المهمة: {rule.Name}", rescueDlg.ClosedAnApp, rescueDlg.OutcomeMessageAr);
                    _statusCallback(rescueDlg.OutcomeMessageAr, !rescueDlg.ClosedAnApp);
                }
            }

            if ((rule.Actions & ~ScheduledActionFlags.CloseHungOrOpenApp) == ScheduledActionFlags.None)
            {
                RefreshAllViews();
                return;
            }
        }

        _statusCallback($"جارٍ تنفيذ المهمة ({rule.Name}) الآن...", false);
        var res = await _schedulerService.ExecuteRuleAsync(rule, _settings, source: "تشغيل يدوي من المجدول");
        RefreshAllViews();
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task DeleteRulesAsync(List<ScheduledTaskRule> targets)
    {
        if (targets.Count == 0) return;

        var prompt = targets.Count == 1
            ? $"هل تريد حذف المهمة ({targets[0].Name}) نهائياً من الأداة ومن مجدول مهام ويندوز؟"
            : $"هل تريد حذف {FormatTasksCountAr(targets.Count)} نهائياً من الأداة ومن مجدول مهام ويندوز؟";

        if (!SafetyConfirmDialog.Confirm(this, "تأكيد حذف المهام المجدولة", prompt, "نعم، حذف نهائي"))
            return;

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        foreach (var rule in targets)
        {
            await _schedulerService.RemoveRuleFromWindowsAsync(rule);
            _settings.ScheduledRules.Remove(rule);
        }

        _settingsStore.Save(_settings);
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);

        var msg = targets.Count == 1
            ? $"تم حذف المهمة ({targets[0].Name}) نهائياً."
            : $"تم حذف {FormatTasksCountAr(targets.Count)} نهائياً من الأداة ومن مجدول ويندوز.";
        _logger.Append("المجدول التلقائي", "حذف مهام مجدولة", true, msg);
        _onRulesChanged?.Invoke();
        RefreshAllViews();
        _statusCallback(msg, false);
    }

    private void ExportRulesDialog(List<ScheduledTaskRule> rules)
    {
        if (rules.Count == 0)
        {
            _statusCallback("لا توجد مهام مجدولة لتصديرها حالياً.", true);
            return;
        }

        using var dlg = new SaveFileDialog
        {
            Title = $"تصدير {FormatTasksCountAr(rules.Count)} ({ScheduledTaskRule.ExportFileExtension})",
            Filter = $"ملف مهام مجدولة لأداة صيانة النظام (*{ScheduledTaskRule.ExportFileExtension})|*{ScheduledTaskRule.ExportFileExtension}",
            DefaultExt = ScheduledTaskRule.ExportFileExtension.TrimStart('.'),
            AddExtension = true,
            FileName = $"WinSystemCare-Tasks-{DateTime.Now:yyyy-MM-dd}{ScheduledTaskRule.ExportFileExtension}"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            SchedulerService.ExportRulesToFile(rules, dlg.FileName);
            var msg = $"تم تصدير {FormatTasksCountAr(rules.Count)} بنجاح إلى: {dlg.FileName}";
            _logger.Append("المجدول التلقائي", "تصدير مهام مجدولة", true, msg);
            RefreshLogList();
            _statusCallback(msg, false);
        }
        catch (Exception ex)
        {
            _statusCallback($"تعذر تصدير المهام المجدولة: {ex.Message}", true);
        }
    }

    private async Task ImportRulesDialogAsync()
    {
        using var dlg = new OpenFileDialog
        {
            Title = $"استيراد مهام مجدولة ({ScheduledTaskRule.ExportFileExtension})",
            Filter = $"ملف مهام مجدولة لأداة صيانة النظام (*{ScheduledTaskRule.ExportFileExtension})|*{ScheduledTaskRule.ExportFileExtension}"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        await ImportTasksFromFileAsync(dlg.FileName, requireConfirmation: false);
    }

    /// <summary>
    /// يستورد المهام المجدولة من ملف .wsctasks (سواء من زر الاستيراد أو عند النقر على الملف من مستكشف الملفات)
    /// ويضيفها إلى المهام الحالية مع مزامنتها تلقائياً في مجدول مهام ويندوز وصينية النظام.
    /// </summary>
    public async Task ImportTasksFromFileAsync(string filePath, bool requireConfirmation = true)
    {
        try
        {
            await _hub.OpenPageAsync(0);
            var importedRules = SchedulerService.ImportRulesFromFile(filePath);
            if (importedRules.Count == 0)
            {
                _statusCallback("ملف المهام المجدولة لا يحتوي على أي مهام صالحة.", true);
                return;
            }

            if (requireConfirmation)
            {
                var namesPreview = string.Join("\r\n• ", importedRules.Take(6).Select(r => r.Name));
                if (importedRules.Count > 6)
                    namesPreview += $"\r\n• ... و{importedRules.Count - 6} مهام أخرى";

                var confirmMsg =
                    $"هل تريد استيراد {FormatTasksCountAr(importedRules.Count)} من الملف المختار وإضافتها إلى مهامك الحالية؟\r\n\r\n" +
                    $"• {namesPreview}";

                if (!SafetyConfirmDialog.Confirm(this, "تأكيد استيراد المهام المجدولة", confirmMsg, "نعم، استيراد المهام"))
                    return;
            }

            var existingIds = _settings.ScheduledRules
                .Select(r => r.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
            int addedCount = 0;

            foreach (var src in importedRules)
            {
                var ruleToAdd = existingIds.Contains(src.Id)
                    ? new ScheduledTaskRule
                    {
                        Name = src.Name,
                        IsEnabled = src.IsEnabled,
                        IsPaused = src.IsPaused,
                        Actions = src.Actions,
                        Frequency = src.Frequency,
                        Hour = src.Hour,
                        Minute = src.Minute,
                        WeeklyDays = [.. src.WeeklyDays],
                        DayOfMonth = src.DayOfMonth,
                        IntervalHours = src.IntervalHours,
                        LogonDelayMinutes = src.LogonDelayMinutes,
                        RunAsSystem = src.RunAsSystem,
                        RamThresholdPercent = src.RamThresholdPercent,
                        RamCooldownMinutes = src.RamCooldownMinutes,
                        NotifyViaScreenReader = src.NotifyViaScreenReader,
                        HotkeyCtrl = src.HotkeyCtrl,
                        HotkeyAlt = src.HotkeyAlt,
                        HotkeyShift = src.HotkeyShift,
                        HotkeyKey = src.HotkeyKey,
                        SkipOnBattery = src.SkipOnBattery,
                        OnlyWhenIdle = src.OnlyWhenIdle,
                        NotifyOnCompletion = src.NotifyOnCompletion
                    }
                    : src;

                existingIds.Add(ruleToAdd.Id);
                _settings.ScheduledRules.Add(ruleToAdd);
                await _schedulerService.SyncRuleToWindowsAsync(ruleToAdd, exePath, _settingsStore.DataDirectory);
                addedCount++;
            }

            _settingsStore.Save(_settings);
            await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);

            var msg = $"تم استيراد ومزامنة {FormatTasksCountAr(addedCount)} بنجاح من الملف.";
            _logger.Append("المجدول التلقائي", "استيراد مهام مجدولة", true, $"{msg} ({filePath})");
            _onRulesChanged?.Invoke();
            RefreshAllViews();
            _statusCallback(msg, false);
        }
        catch (Exception ex)
        {
            _statusCallback($"تعذر استيراد ملف المهام المجدولة: {ex.Message}", true);
        }
    }
}
