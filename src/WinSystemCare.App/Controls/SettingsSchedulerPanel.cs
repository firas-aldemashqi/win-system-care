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
    private readonly Func<GlobalHotkeyRegistrationResult>? _onGlobalHotkeyChanged;
    private readonly Func<GlobalHotkeyRegistrationResult>? _getGlobalHotkeyStatus;
    private readonly SettingsHubPanel _hub;

    // المجدول التلقائي
    private readonly Label _rulesSummaryLabel;
    private readonly ListView _rulesList;
    private readonly Button _btnEditRule;
    private readonly Button _btnToggleRule;
    private readonly Button _btnRunRule;
    private readonly Button _btnDeleteRule;

    // الإعدادات العامة والاختصار العالمي والرام التلقائي
    private readonly CheckedListBox _generalOptionsList;
    private readonly CheckBox _chkHotkeyCtrl;
    private readonly CheckBox _chkHotkeyAlt;
    private readonly CheckBox _chkHotkeyShift;
    private readonly ComboBox _cmbHotkeyKey;
    private readonly Button _btnApplySuggestedHotkey;
    private readonly Label _lblHotkeyStatus;
    private readonly NumericUpDown _numAutoRamThreshold;
    private readonly NumericUpDown _numAutoRamCooldown;
    private GlobalHotkeySpec? _lastSuggestedHotkey;
    private bool _isLoadingGeneralSettings;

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
        Func<GlobalHotkeyRegistrationResult>? onGlobalHotkeyChanged = null,
        Func<GlobalHotkeyRegistrationResult>? getGlobalHotkeyStatus = null,
        Action<AppSettings>? onSettingsReplaced = null)
    {
        _settings = settings;
        _settingsStore = settingsStore;
        _schedulerService = schedulerService;
        _logger = logger;
        _statusCallback = statusCallback;
        _onGlobalHotkeyChanged = onGlobalHotkeyChanged;
        _getGlobalHotkeyStatus = getGlobalHotkeyStatus;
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
        (
            _generalOptionsList,
            _chkHotkeyCtrl,
            _chkHotkeyAlt,
            _chkHotkeyShift,
            _cmbHotkeyKey,
            _btnApplySuggestedHotkey,
            _lblHotkeyStatus,
            _numAutoRamThreshold,
            _numAutoRamCooldown
        ) = BuildGeneralTab(generalPanel);

        var logPanel = new Panel { Dock = DockStyle.Fill };
        (_logSummaryLabel, _logList) = BuildLogTab(logPanel);

        _hub.AddSubPage(
            "المجدول التلقائي للمهام",
            "تحديد مواعيد تلقائية لمهام الصيانة والتنظيف لتعمل من تلقاء نفسها حتى بعد إغلاق النافذة.",
            schedPanel,
            () => { RefreshRulesList(); return Task.CompletedTask; });

        _hub.AddSubPage(
            "الإعدادات العامة والرام التلقائي",
            "خيارات التشغيل في الخلفية، بدء التشغيل مع ويندوز، تخصيص الاختصار العالمي للرام، التقليص التلقائي للرام، والنسخ الاحتياطي للإعدادات.",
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

    private (CheckedListBox, CheckBox, CheckBox, CheckBox, ComboBox, Button, Label, NumericUpDown, NumericUpDown) BuildGeneralTab(Panel tab)
    {
        // تخطيط جدولي صريح وثابت (بدون AutoSize مع Dock.Fill) لضمان وضوح جميع الخيارات وعدم قصّها
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 108));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 114));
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
        NvdaHelper.AttachListBoxShortcuts(optionsList);
        optionsList.Items.Add("إبقاء الأداة تعمل في الخلفية بجوار الساعة عند إغلاق النافذة", false);
        optionsList.Items.Add("تشغيل الأداة تلقائياً في الخلفية عند بدء تشغيل ويندوز", false);
        optionsList.Items.Add("إنشاء نقطة استعادة للنظام تلقائياً قبل حذف التطبيقات أو تعديل الخدمات (موصى به)", false);
        optionsList.Items.Add("نقل الملفات الكبيرة والمكررة المحذوفة إلى سلة المحذوفات بدلاً من الحذف النهائي", false);
        optionsList.Items.Add("تفعيل التقليص التلقائي للرام عند تجاوز النسبة المحددة أدناه", false);
        optionsList.Items.Add("إعلان نتيجة التقليص التلقائي للرام صوتياً عبر NVDA (معطّل افتراضياً منعاً للمقاطعة)", false);
        optionsList.Items.Add("تفعيل الاختصار العالمي لتقليص الرام من أي مكان حتى أثناء التصغير", false);
        optionsList.Items.Add("البحث التلقائي عن التحديثات عند كل تشغيل للأداة", false);
        optionsList.Items.Add("تشغيل مهام مجدول التنظيف التلقائي على مستوى النظام (SYSTEM — يعمل حتى قبل تسجيل الدخول)", false);
        optionsList.ItemCheck += (_, e) =>
        {
            if (_isLoadingGeneralSettings)
                return;

            bool willEnable = e.NewValue == CheckState.Checked;
            if (e.Index == 4)
            {
                if (IsHandleCreated)
                    BeginInvoke(() => UpdateAutoRamInputsEnabled(willEnable));
                else
                    UpdateAutoRamInputsEnabled(willEnable);
            }
            else if (e.Index == 6)
            {
                if (IsHandleCreated)
                    BeginInvoke(() => UpdateHotkeyInputsEnabled(willEnable));
                else
                    UpdateHotkeyInputsEnabled(willEnable);
            }
        };
        optionsGroup.Controls.Add(optionsList);

        var hotkeyGroup = new GroupBox
        {
            Text = "تخصيص الاختصار العالمي لتقليص الرام",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var hotkeyTable = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        hotkeyTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        hotkeyTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var hotkeyRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 2, 0, 0)
        };
        var chkCtrl = new CheckBox
        {
            Text = "Ctrl",
            AutoSize = true,
            Margin = new Padding(6, 7, 6, 4),
            AccessibleName = "تضمين مفتاح Ctrl في الاختصار العالمي"
        };
        var chkAlt = new CheckBox
        {
            Text = "Alt",
            AutoSize = true,
            Margin = new Padding(6, 7, 6, 4),
            AccessibleName = "تضمين مفتاح Alt في الاختصار العالمي"
        };
        var chkShift = new CheckBox
        {
            Text = "Shift",
            AutoSize = true,
            Margin = new Padding(6, 7, 6, 4),
            AccessibleName = "تضمين مفتاح Shift في الاختصار العالمي"
        };
        var lblKey = new Label
        {
            Text = "المفتاح:",
            AutoSize = true,
            Margin = new Padding(10, 8, 4, 4)
        };
        var cmbKey = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 90,
            Margin = new Padding(4, 4, 8, 4),
            AccessibleName = "المفتاح الأساسي للاختصار العالمي",
            AccessibleDescription = "اختر الحرف أو الرقم أو مفتاح الوظيفة المستخدم في الاختصار العالمي"
        };
        foreach (var k in GlobalHotkeyHelper.AllowedKeys)
        {
            cmbKey.Items.Add(k);
        }
        cmbKey.SelectedItem = "M";

        var btnApplySuggested = NvdaHelper.CreateAccessibleButton(
            "تطبيق البديل المقترح",
            "اعتماد الاختصار البديل المتاح تلقائياً عند تعارض الاختصار الحالي مع برنامج آخر",
            (_, _) => ApplySuggestedHotkey(),
            175);
        btnApplySuggested.Enabled = false;

        hotkeyRow.Controls.AddRange([chkCtrl, chkAlt, chkShift, lblKey, cmbKey, btnApplySuggested]);

        var lblHotkeyStatus = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "حالة تسجيل الاختصار العالمي"
        };

        hotkeyTable.Controls.Add(hotkeyRow, 0, 0);
        hotkeyTable.Controls.Add(lblHotkeyStatus, 0, 1);
        hotkeyGroup.Controls.Add(hotkeyTable);

        var ramValuesGroup = new GroupBox
        {
            Text = "حدود التقليص التلقائي للرام",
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
            Text = "نسبة استهلاك الرام لبدء التقليص التلقائي (%):",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight
        };
        var numThreshold = new NumericUpDown
        {
            Minimum = 50,
            Maximum = 95,
            Value = 82,
            Width = 90,
            AccessibleName = "نسبة استهلاك الرام لبدء التقليص التلقائي بالمئة"
        };

        var lblCooldown = new Label
        {
            Text = "أقل فاصل زمني بين عمليات التقليص التلقائي (دقائق):",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight
        };
        var numCooldown = new NumericUpDown
        {
            Minimum = 5,
            Maximum = 240,
            Value = 15,
            Width = 90,
            AccessibleName = "أقل فاصل زمني بين عمليات التقليص التلقائي للرام بالدقائق"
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
            async (_, _) => await ImportSettingsAsync(),
            185));

        layout.Controls.Add(optionsGroup, 0, 0);
        layout.Controls.Add(hotkeyGroup, 0, 1);
        layout.Controls.Add(ramValuesGroup, 0, 2);
        layout.Controls.Add(footer, 0, 3);
        tab.Controls.Add(layout);

        return (optionsList, chkCtrl, chkAlt, chkShift, cmbKey, btnApplySuggested, lblHotkeyStatus, numThreshold, numCooldown);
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
        _isLoadingGeneralSettings = true;
        try
        {
            _generalOptionsList.SetItemChecked(0, _settings.MinimizeToTrayOnClose);
            _generalOptionsList.SetItemChecked(1, _settings.StartWithWindows);
            _generalOptionsList.SetItemChecked(2, _settings.CreateRestorePointBeforeChanges);
            _generalOptionsList.SetItemChecked(3, _settings.DeletePersonalFilesToRecycleBin);
            _generalOptionsList.SetItemChecked(4, _settings.AutoRamOptimizeEnabled);
            _generalOptionsList.SetItemChecked(5, _settings.AutoRamNotifyViaScreenReader);
            _generalOptionsList.SetItemChecked(6, _settings.GlobalRamHotkeyEnabled);
            _generalOptionsList.SetItemChecked(7, _settings.CheckForUpdatesOnStartup);
            _generalOptionsList.SetItemChecked(8, _settings.RunScheduledTasksAsSystem);

            var spec = GlobalHotkeyHelper.FromSettings(_settings);
            _chkHotkeyCtrl.Checked = spec.Ctrl;
            _chkHotkeyAlt.Checked = spec.Alt;
            _chkHotkeyShift.Checked = spec.Shift;
            _cmbHotkeyKey.SelectedItem = spec.Key;
            if (_cmbHotkeyKey.SelectedIndex < 0 && _cmbHotkeyKey.Items.Count > 0)
            {
                _cmbHotkeyKey.SelectedIndex = 0;
            }
            UpdateHotkeyInputsEnabled(_settings.GlobalRamHotkeyEnabled);
            RefreshHotkeyStatus();

            _numAutoRamThreshold.Value = Math.Clamp(_settings.AutoRamThresholdPercent, 50, 95);
            _numAutoRamCooldown.Value = Math.Clamp(_settings.AutoRamCooldownMinutes, 5, 240);
            UpdateAutoRamInputsEnabled(_settings.AutoRamOptimizeEnabled);
        }
        finally
        {
            _isLoadingGeneralSettings = false;
        }
    }

    public void RefreshHotkeyStatus()
    {
        UpdateHotkeyStatusDisplay(_getGlobalHotkeyStatus?.Invoke());
    }

    private void UpdateHotkeyInputsEnabled(bool enabled)
    {
        _chkHotkeyCtrl.Enabled = enabled;
        _chkHotkeyAlt.Enabled = enabled;
        _chkHotkeyShift.Enabled = enabled;
        _cmbHotkeyKey.Enabled = enabled;
        _btnApplySuggestedHotkey.Enabled = enabled && _lastSuggestedHotkey != null;
    }

    private void UpdateHotkeyStatusDisplay(GlobalHotkeyRegistrationResult? status)
    {
        if (status == null)
        {
            var spec = GlobalHotkeyHelper.FromSettings(_settings);
            _lastSuggestedHotkey = null;
            _lblHotkeyStatus.Text = _settings.GlobalRamHotkeyEnabled
                ? $"حالة الاختصار ({spec.DisplayText}): لم يُسجَّل بعد."
                : $"حالة الاختصار ({spec.DisplayText}): متوقف.";
            _btnApplySuggestedHotkey.Enabled = false;
            return;
        }

        _lblHotkeyStatus.Text = status.StatusSummaryAr;
        _lastSuggestedHotkey = status is { Enabled: true, Registered: false } ? status.SuggestedAlternative : null;
        _btnApplySuggestedHotkey.Enabled = _lastSuggestedHotkey != null;
        _btnApplySuggestedHotkey.Text = _lastSuggestedHotkey != null
            ? $"تطبيق البديل ({_lastSuggestedHotkey.DisplayText})"
            : "تطبيق البديل المقترح";
    }

    private void ApplySuggestedHotkey()
    {
        if (_lastSuggestedHotkey == null)
            return;

        var suggested = _lastSuggestedHotkey;
        _settings.GlobalRamHotkeyEnabled = true;
        GlobalHotkeyHelper.ApplyToSettings(_settings, suggested);
        _settingsStore.Save(_settings);

        _generalOptionsList.SetItemChecked(6, true);
        _chkHotkeyCtrl.Checked = suggested.Ctrl;
        _chkHotkeyAlt.Checked = suggested.Alt;
        _chkHotkeyShift.Checked = suggested.Shift;
        _cmbHotkeyKey.SelectedItem = suggested.Key;
        UpdateHotkeyInputsEnabled(true);

        var regResult = _onGlobalHotkeyChanged?.Invoke();
        UpdateHotkeyStatusDisplay(regResult);
        _onSettingsReplaced?.Invoke(_settings);

        if (regResult is { Enabled: true, Registered: false } && !string.IsNullOrWhiteSpace(regResult.ErrorMessageAr))
        {
            _logger.Append("الإعدادات", "تطبيق اختصار بديل", false, regResult.ErrorMessageAr);
            RefreshLogList();
            _statusCallback(regResult.ErrorMessageAr, true);
            return;
        }

        var okMsg = $"تم اعتماد وتسجيل الاختصار العالمي البديل ({suggested.DisplayText}) بنجاح.";
        _logger.Append("الإعدادات", "تطبيق اختصار بديل", true, okMsg);
        RefreshLogList();
        _statusCallback(okMsg, false);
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
        var sync = await _schedulerService.SyncRuleToWindowsAsync(dlg.ResultRule, exePath, _settings.RunScheduledTasksAsSystem, _settingsStore.DataDirectory);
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
        var sync = await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settings.RunScheduledTasksAsSystem, _settingsStore.DataDirectory);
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
        var sync = await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settings.RunScheduledTasksAsSystem, _settingsStore.DataDirectory);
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
        bool hotkeyEnabled = _generalOptionsList.GetItemChecked(6);
        var selectedKey = _cmbHotkeyKey.SelectedItem?.ToString();
        bool hotkeyValid = GlobalHotkeyHelper.TryCreateSpec(
            _chkHotkeyCtrl.Checked,
            _chkHotkeyAlt.Checked,
            _chkHotkeyShift.Checked,
            selectedKey,
            out var hotkeySpec,
            out var hotkeyValidationError);

        if (hotkeyEnabled && !hotkeyValid)
        {
            _statusCallback(hotkeyValidationError ?? "تركيبة الاختصار العالمي غير صالحة.", true);
            return;
        }

        bool newStartWithWindows = _generalOptionsList.GetItemChecked(1);
        bool startupChanged = _settings.StartWithWindows != newStartWithWindows;
        bool newRunAsSystem = _generalOptionsList.GetItemChecked(8);
        bool schedulerScopeChanged = _settings.RunScheduledTasksAsSystem != newRunAsSystem;

        _settings.MinimizeToTrayOnClose = _generalOptionsList.GetItemChecked(0);
        _settings.StartWithWindows = newStartWithWindows;
        _settings.RunScheduledTasksAsSystem = newRunAsSystem;
        _settings.CreateRestorePointBeforeChanges = _generalOptionsList.GetItemChecked(2);
        _settings.DeletePersonalFilesToRecycleBin = _generalOptionsList.GetItemChecked(3);
        _settings.AutoRamOptimizeEnabled = _generalOptionsList.GetItemChecked(4);
        _settings.AutoRamNotifyViaScreenReader = _generalOptionsList.GetItemChecked(5);
        _settings.GlobalRamHotkeyEnabled = hotkeyEnabled;
        if (hotkeyValid && hotkeySpec != null)
        {
            GlobalHotkeyHelper.ApplyToSettings(_settings, hotkeySpec);
        }
        _settings.CheckForUpdatesOnStartup = _generalOptionsList.GetItemChecked(7);
        _settings.AutoRamThresholdPercent = (int)_numAutoRamThreshold.Value;
        _settings.AutoRamCooldownMinutes = (int)_numAutoRamCooldown.Value;

        _settingsStore.Save(_settings);
        var hotkeyRes = _onGlobalHotkeyChanged?.Invoke();
        UpdateHotkeyStatusDisplay(hotkeyRes);
        _onSettingsReplaced?.Invoke(_settings);

        bool hotkeyFailed = hotkeyRes is { Enabled: true, Registered: false };
        var logDetails = hotkeyFailed && !string.IsNullOrWhiteSpace(hotkeyRes?.ErrorMessageAr)
            ? $"تم حفظ الإعدادات لكن تعذر تسجيل الاختصار العالمي: {hotkeyRes.ErrorMessageAr}"
            : "تم حفظ تفضيلات الأداة وإعدادات الرام التلقائي والاختصار العالمي.";
        _logger.Append("الإعدادات", "حفظ الإعدادات العامة", !hotkeyFailed, logDetails);
        RefreshLogList();

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        if (schedulerScopeChanged && _settings.ScheduledRules.Count > 0)
        {
            foreach (var rule in _settings.ScheduledRules)
            {
                await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settings.RunScheduledTasksAsSystem, _settingsStore.DataDirectory);
            }
        }

        if (startupChanged)
        {
            var res = await _schedulerService.ConfigureStartWithWindowsAsync(_settings.StartWithWindows, exePath);
            if (hotkeyFailed && !string.IsNullOrWhiteSpace(hotkeyRes?.ErrorMessageAr))
            {
                _statusCallback($"{res.MessageAr} | {hotkeyRes.ErrorMessageAr}", true);
                return;
            }
            _statusCallback(res.MessageAr, !res.Success);
            return;
        }

        if (hotkeyFailed && !string.IsNullOrWhiteSpace(hotkeyRes?.ErrorMessageAr))
        {
            _statusCallback($"تم حفظ الإعدادات، لكن: {hotkeyRes.ErrorMessageAr}", true);
            return;
        }

        _statusCallback(schedulerScopeChanged
            ? (_settings.RunScheduledTasksAsSystem
                ? "تم حفظ الإعدادات وتحديث مهام المجدول لتعمل على مستوى النظام (SYSTEM)."
                : "تم حفظ الإعدادات وتحديث مهام المجدول لتعمل للمستخدم الحالي.")
            : "تم حفظ جميع الإعدادات بنجاح.", false);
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

    private async Task ImportSettingsAsync()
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
            var previousRules = _settings.ScheduledRules.ToList();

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
            _settings.GlobalRamHotkeyCtrl = imported.GlobalRamHotkeyCtrl;
            _settings.GlobalRamHotkeyAlt = imported.GlobalRamHotkeyAlt;
            _settings.GlobalRamHotkeyShift = imported.GlobalRamHotkeyShift;
            _settings.GlobalRamHotkeyKey = imported.GlobalRamHotkeyKey;
            _settings.CheckForUpdatesOnStartup = imported.CheckForUpdatesOnStartup;
            _settings.RunScheduledTasksAsSystem = imported.RunScheduledTasksAsSystem;
            _settings.CustomDellCctkPath = imported.CustomDellCctkPath;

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
            _settings.RollbackJournal.Clear();
            _settings.RollbackJournal.AddRange(imported.RollbackJournal);

            _settingsStore.Save(_settings);

            // مزامنة خيار بدء التشغيل التلقائي والمهام المجدولة مع Windows Task Scheduler فوراً
            var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
            await _schedulerService.ConfigureStartWithWindowsAsync(_settings.StartWithWindows, exePath);

            var importedIds = _settings.ScheduledRules
                .Select(r => r.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var oldRule in previousRules)
            {
                if (!importedIds.Contains(oldRule.Id))
                {
                    await _schedulerService.RemoveRuleFromWindowsAsync(oldRule);
                }
            }

            foreach (var rule in _settings.ScheduledRules)
            {
                await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settings.RunScheduledTasksAsSystem, _settingsStore.DataDirectory);
            }

            var hotkeyRes = _onGlobalHotkeyChanged?.Invoke();
            UpdateHotkeyStatusDisplay(hotkeyRes);
            _onSettingsReplaced?.Invoke(_settings);
            RefreshAllViews();

            bool hotkeyFailed = hotkeyRes is { Enabled: true, Registered: false };
            _logger.Append("الإعدادات", "استيراد الإعدادات", !hotkeyFailed, $"تم الاستيراد ومزامنة المجدول من: {dlg.FileName}");
            RefreshLogList();
            if (hotkeyFailed && !string.IsNullOrWhiteSpace(hotkeyRes?.ErrorMessageAr))
            {
                _statusCallback($"تم استيراد الإعدادات ومزامنة المجدول، لكن: {hotkeyRes.ErrorMessageAr}", true);
            }
            else
            {
                _statusCallback("تم استيراد الإعدادات ومزامنة جداول الصيانة وبدء التشغيل التلقائي بنجاح.", false);
            }
        }
        catch (Exception ex)
        {
            _statusCallback($"تعذر استيراد ملف الإعدادات: {ex.Message}", true);
        }
    }
}
