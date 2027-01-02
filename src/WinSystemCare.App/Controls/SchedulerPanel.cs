using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

/// <summary>
/// قسم «المجدول التلقائي» المستقل بالكامل عن إعدادات الأداة:
/// يدير المهام التلقائية والمجدولة (بالوقت، بنسبة الرام، أو بالاختصار العالمي)
/// مع نطاق تشغيل مستقل لكل مهمة (المستخدم الحالي / SYSTEM) وسجل التنفيذ.
/// </summary>
public sealed class SchedulerPanel : UserControl, INavigableSection
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly SchedulerService _schedulerService;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;
    private readonly Action? _onRulesChanged;
    private readonly Func<string>? _getHotkeySummary;
    private readonly SettingsHubPanel _hub;

    private readonly Label _rulesSummaryLabel;
    private readonly ListView _rulesList;
    private readonly Button _btnEditRule;
    private readonly Button _btnPauseResumeRule;
    private readonly Button _btnToggleRule;
    private readonly Button _btnRunRule;
    private readonly Button _btnDeleteRule;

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
        Func<string>? getHotkeySummary = null)
    {
        _settings = settings;
        _settingsStore = settingsStore;
        _schedulerService = schedulerService;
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
        (_rulesSummaryLabel, _rulesList, _btnEditRule, _btnPauseResumeRule, _btnToggleRule, _btnRunRule, _btnDeleteRule) = BuildSchedulerTab(schedPanel);

        var logPanel = new Panel { Dock = DockStyle.Fill };
        (_logSummaryLabel, _logList) = BuildLogTab(logPanel);

        _hub.AddSubPage(
            "المهام التلقائية والمجدولة",
            "إنشاء وإدارة مهام الصيانة التلقائية (بالوقت، بنسبة استهلاك الرام، أو بالاختصار العالمي) مع اختيار نطاق التشغيل لكل مهمة.",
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

    private (Label, ListView, Button, Button, Button, Button, Button) BuildSchedulerTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var summaryLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "ملخص المهام المجدولة والتلقائية"
        };

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة المهام التلقائية والمجدولة",
            "اختر مهمة بالأسهم لتعديلها أو تعليقها أو إيقافها أو تشغيلها فوراً أو حذفها");
        list.Columns.Add("اسم المهمة", 185);
        list.Columns.Add("الحالة", 105);
        list.Columns.Add("المشغّل / التوقيت", 215);
        list.Columns.Add("نطاق التشغيل", 170);
        list.Columns.Add("العمليات", 220);
        list.Columns.Add("آخر تنفيذ", 130);
        list.SelectedIndexChanged += (_, _) => UpdateRuleButtons();

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 4, 0, 0) };
        var btnAdd = NvdaHelper.CreateAccessibleButton("إضافة مهمة...", "إنشاء مهمة تلقائية أو مجدولة جديدة (بالوقت أو الرام أو الاختصار العالمي)", async (_, _) => await AddRuleAsync(), 135);
        var btnEdit = NvdaHelper.CreateAccessibleButton("تعديل", "تعديل المهمة المحددة", async (_, _) => await EditRuleAsync(), 85);
        var btnPauseResume = NvdaHelper.CreateAccessibleButton("تعليق / استئناف", "تعليق المهمة المحددة مؤقتاً أو استئنافها", async (_, _) => await TogglePauseRuleAsync(), 135);
        var btnToggle = NvdaHelper.CreateAccessibleButton("تفعيل / إيقاف", "تفعيل أو إيقاف المهمة المحددة نهائياً", async (_, _) => await ToggleRuleAsync(), 120);
        var btnRun = NvdaHelper.CreateAccessibleButton("تشغيل الآن", "تنفيذ المهمة المحددة فوراً للتحقق منها", async (_, _) => await RunRuleNowAsync(), 105);
        var btnDelete = NvdaHelper.CreateAccessibleButton("حذف", "حذف المهمة المحددة نهائياً من الأداة ومن مجدول ويندوز", async (_, _) => await DeleteRuleAsync(), 85);

        bar.Controls.AddRange([btnAdd, btnEdit, btnPauseResume, btnToggle, btnRun, btnDelete]);

        layout.Controls.Add(summaryLabel, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bar, 0, 2);
        tab.Controls.Add(layout);

        return (summaryLabel, list, btnEdit, btnPauseResume, btnToggle, btnRun, btnDelete);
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
        _rulesList.BeginUpdate();
        _rulesList.Items.Clear();
        foreach (var rule in _settings.ScheduledRules)
        {
            var item = new ListViewItem(rule.Name) { Tag = rule };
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
        if (total == 0)
        {
            _rulesSummaryLabel.Text = "لا توجد مهام تلقائية أو مجدولة حالياً — عند إغلاق الأداة ستُغلق تماماً بدون أيقونة في صينية النظام.";
        }
        else if (active == 0)
        {
            _rulesSummaryLabel.Text = $"عدد المهام المحفوظة: {total} (المفعّلة: 0) — جميع المهام متوقفة، لذا لا تعمل أيقونة في صينية النظام.";
        }
        else
        {
            var pausedPart = paused > 0 ? $"، المعلّقة مؤقتاً: {paused}" : string.Empty;
            var extra = !string.IsNullOrWhiteSpace(hotkeyInfo) ? $" | {hotkeyInfo}" : string.Empty;
            _rulesSummaryLabel.Text = $"عدد المهام: {total} (النشطة: {active}{pausedPart}) — تظهر أيقونة المجدول في صينية النظام لإدارتها وتعليقها أو إيقافها بسرعة.{extra}";
        }

        UpdateRuleButtons();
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

    private void UpdateRuleButtons()
    {
        var selected = GetSelectedRule();
        bool hasSelection = selected != null;
        _btnEditRule.Enabled = hasSelection;
        _btnPauseResumeRule.Enabled = selected is { IsEnabled: true };
        _btnPauseResumeRule.Text = selected is { IsEnabled: true, IsPaused: true } ? "استئناف المهمة" : "تعليق مؤقت";
        _btnToggleRule.Enabled = hasSelection;
        _btnRunRule.Enabled = hasSelection;
        _btnDeleteRule.Enabled = hasSelection;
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

    private async Task EditRuleAsync()
    {
        var rule = GetSelectedRule();
        if (rule == null) return;

        using var dlg = new TaskRuleDialog(rule);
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

    private async Task TogglePauseRuleAsync()
    {
        var rule = GetSelectedRule();
        if (rule == null || !rule.IsEnabled) return;

        rule.IsPaused = !rule.IsPaused;
        _settingsStore.Save(_settings);
        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        var res = await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
        var msg = rule.IsPaused
            ? $"تم تعليق المهمة ({rule.Name}) مؤقتاً — لن تستأنف حتى تضغط «استئناف المهمة»."
            : $"تم استئناف المهمة ({rule.Name}) بنجاح.";
        _logger.Append("المجدول التلقائي", rule.IsPaused ? $"تعليق مهمة: {rule.Name}" : $"استئناف مهمة: {rule.Name}", res.Success, msg);
        _onRulesChanged?.Invoke();
        RefreshAllViews();
        _statusCallback(msg, !res.Success);
    }

    private async Task ToggleRuleAsync()
    {
        var rule = GetSelectedRule();
        if (rule == null) return;

        rule.IsEnabled = !rule.IsEnabled;
        rule.IsPaused = false;
        _settingsStore.Save(_settings);
        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        var res = await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);
        var msg = rule.IsEnabled ? $"تم تفعيل المهمة ({rule.Name})." : $"تم إيقاف المهمة ({rule.Name}) — تبقى محفوظة حتى تعيد تشغيلها.";
        _logger.Append("المجدول التلقائي", $"تغيير حالة مهمة: {rule.Name}", res.Success, msg);
        _onRulesChanged?.Invoke();
        RefreshAllViews();
        _statusCallback(msg, !res.Success);
    }

    private async Task RunRuleNowAsync()
    {
        var rule = GetSelectedRule();
        if (rule == null) return;

        _statusCallback($"جارٍ تنفيذ المهمة ({rule.Name}) الآن...", false);
        var res = await _schedulerService.ExecuteRuleAsync(rule, _settings, source: "تشغيل يدوي من المجدول");
        RefreshAllViews();
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task DeleteRuleAsync()
    {
        var rule = GetSelectedRule();
        if (rule == null) return;

        if (!SafetyConfirmDialog.Confirm(this, "تأكيد حذف مهمة مجدولة",
            $"هل تريد حذف المهمة ({rule.Name}) نهائياً من الأداة ومن مجدول مهام ويندوز؟",
            "نعم، حذف المهمة"))
            return;

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        var res = await _schedulerService.RemoveRuleFromWindowsAsync(rule);
        _settings.ScheduledRules.Remove(rule);
        _settingsStore.Save(_settings);
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);
        _logger.Append("المجدول التلقائي", $"حذف مهمة: {rule.Name}", res.Success, res.MessageAr);
        _onRulesChanged?.Invoke();
        RefreshAllViews();
        _statusCallback(res.MessageAr, !res.Success);
    }
}
