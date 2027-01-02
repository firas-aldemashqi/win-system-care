using WinSystemCare.App.Accessibility;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Dialogs;

/// <summary>
/// نافذة إضافة أو تعديل مهمة تلقائية/مجدولة موحّدة:
/// - الاختصار العالمي خيار مستقل (CheckBox) يعمل مع أي جدول زمني أو بدونه ويُلتقط تلقائياً بأسلوب NVDA.
/// - تدعم عملية «إغلاق البرامج العالقة / غير المستجيبة (نافذة الإنقاذ السريع)».
/// - نطاق التشغيل لكل مهمة (المستخدم الحالي / مستوى النظام SYSTEM) مع التنبيه الذكي لعمليات ما بعد تسجيل الدخول.
/// </summary>
public sealed class TaskRuleDialog : Form
{
    private static readonly DayOfWeek[] OrderedWeekDays =
    [
        DayOfWeek.Saturday,
        DayOfWeek.Sunday,
        DayOfWeek.Monday,
        DayOfWeek.Tuesday,
        DayOfWeek.Wednesday,
        DayOfWeek.Thursday,
        DayOfWeek.Friday
    ];

    private static readonly (ScheduledActionFlags Flag, string LabelAr)[] ActionItems =
    [
        (ScheduledActionFlags.CleanTempFiles, "تنظيف الملفات المؤقتة وسجلات الأخطاء والصور المصغرة"),
        (ScheduledActionFlags.CleanBrowserCaches, "تنظيف الملفات المؤقتة للمتصفحات (بدون حذف كلمات المرور — يتطلب تسجيل الدخول)"),
        (ScheduledActionFlags.CleanWindowsUpdateCache, "تنظيف بقايا تحديثات ويندوز القديمة"),
        (ScheduledActionFlags.EmptyRecycleBin, "تفريغ سلة المحذوفات (حذف نهائي — يتطلب تسجيل الدخول)"),
        (ScheduledActionFlags.OptimizeRamLight, "تحسين الرام السريع والآمن"),
        (ScheduledActionFlags.OptimizeRamDeep, "تحسين الرام العميق (متقدم)"),
        (ScheduledActionFlags.OptimizeDrives, "تحسين سرعة الأقراص تلقائياً"),
        (ScheduledActionFlags.FlushDns, "إنعاش وتنظيف اتصال الإنترنت")
    ];

    private readonly IReadOnlyList<ScheduledTaskRule> _allExistingRules;
    private readonly RamService _ramService;
    private readonly GlobalHotkeySpec? _hungAppRescueHotkey;
    private readonly GlobalHotkeySpec? _originalOwnedHotkey;

    private readonly TextBox _nameBox;
    private readonly CheckBox _enabledBox;
    private readonly CheckedListBox _actionsList;
    private readonly CheckBox _chkUseCustomRamExclusions;
    private readonly Button _btnSelectRamExclusions;
    private List<string> _customRamExclusions;

    private readonly ComboBox _freqCombo;
    private readonly ComboBox _scopeCombo;
    private readonly NumericUpDown _hourNum;
    private readonly NumericUpDown _minuteNum;
    private readonly CheckedListBox _daysList;
    private readonly NumericUpDown _dayOfMonthNum;
    private readonly NumericUpDown _intervalHoursNum;
    private readonly NumericUpDown _logonDelayNum;

    // مشغّل نسبة استهلاك الرام
    private readonly NumericUpDown _ramThresholdNum;
    private readonly NumericUpDown _ramCooldownNum;

    // الاختصار العالمي المستقل (بأسلوب التقاط NVDA)
    private readonly CheckBox _chkEnableHotkey;
    private readonly Label _lblAssignedHotkey;
    private readonly Button _btnCaptureHotkey;
    private GlobalHotkeySpec? _capturedHotkeySpec;
    private bool _suppressHotkeyCheckHandler;

    private readonly CheckedListBox _conditionsList;

    public ScheduledTaskRule ResultRule { get; private set; }

    public TaskRuleDialog(
        ScheduledTaskRule? existing = null,
        IEnumerable<ScheduledTaskRule>? allExistingRules = null,
        RamService? ramService = null,
        GlobalHotkeySpec? hungAppRescueHotkey = null)
    {
        _allExistingRules = allExistingRules?.ToList() ?? [];
        _ramService = ramService ?? new RamService();
        _hungAppRescueHotkey = hungAppRescueHotkey;

        NvdaHelper.ApplyRtlDefaults(this);
        ResultRule = existing ?? new ScheduledTaskRule { Name = "صيانة النظام التلقائية" };
        _customRamExclusions = ResultRule.CustomRamExclusions?.ToList() ?? [];

        if (existing != null && existing.HasEffectiveGlobalHotkey &&
            GlobalHotkeyHelper.TryCreateSpec(existing.HotkeyCtrl, existing.HotkeyAlt, existing.HotkeyShift, existing.HotkeyKey, out var existingSpec, out _) &&
            existingSpec != null)
        {
            _capturedHotkeySpec = existingSpec;
            _originalOwnedHotkey = existingSpec;
        }

        Text = existing == null ? "إضافة مهمة تلقائية / مجدولة جديدة" : $"تعديل المهمة: {existing.Name}";
        AccessibleName = Text;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Width = 735;
        Height = 820;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            RowCount = 5,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 212));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 122));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        // 1. الاسم والتفعيل
        var basicGroup = new GroupBox { Text = "بيانات المهمة", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var basicTable = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 3 };
        basicTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        basicTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        basicTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175));

        basicTable.Controls.Add(new Label { Text = "اسم المهمة:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight }, 0, 0);
        _nameBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Text = ResultRule.Name,
            AccessibleName = "اسم المهمة المجدولة"
        };
        _enabledBox = new CheckBox
        {
            Text = "تفعيل المهمة تلقائياً",
            Dock = DockStyle.Fill,
            Checked = ResultRule.IsEnabled,
            AccessibleName = "تفعيل المهمة المجدولة"
        };
        basicTable.Controls.Add(_nameBox, 1, 0);
        basicTable.Controls.Add(_enabledBox, 2, 0);
        basicGroup.Controls.Add(basicTable);

        // 2. العمليات المطلوب تنفيذها + استثناءات تحسين الرام لهذه المهمة
        var actionsGroup = new GroupBox { Text = "العمليات التي ستُنفذ تلقائياً (تصفح بالأسهم وحدد بالمسافة)", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var actionsLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        actionsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        actionsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

        _actionsList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            IntegralHeight = false,
            AccessibleName = "قائمة عمليات المهمة"
        };
        NvdaHelper.AttachListBoxShortcuts(_actionsList);
        foreach (var (flag, label) in ActionItems)
        {
            _actionsList.Items.Add(label, ResultRule.Actions.HasFlag(flag));
        }
        _actionsList.ItemCheck += (_, _) => BeginInvoke(UpdateRamExclusionsUi);

        var ramExclRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0)
        };
        _chkUseCustomRamExclusions = new CheckBox
        {
            Text = "استثناء برامج معينة من تحسين الرام في هذه المهمة",
            AutoSize = true,
            Checked = ResultRule.UseCustomRamExclusions,
            Margin = new Padding(4, 7, 6, 4),
            AccessibleName = "استثناء برامج معينة من تحسين الرام في هذه المهمة",
            AccessibleDescription = "يتفعّل هذا الخيار عند اختيار تحسين الرام، ويتيح لك استثناء برامج محددة لا تُقلّص ذاكرتها أثناء تشغيل المهمة"
        };
        _chkUseCustomRamExclusions.CheckedChanged += (_, _) => UpdateRamExclusionsUi();

        _btnSelectRamExclusions = NvdaHelper.CreateAccessibleButton(
            "اختيار البرامج المستثناة...",
            "فتح قائمة البرامج لاختيار البرامج المستثناة من تحسين الرام في هذه المهمة",
            (_, _) => OpenRamExclusionsDialog(),
            205);

        ramExclRow.Controls.AddRange([_chkUseCustomRamExclusions, _btnSelectRamExclusions]);

        actionsLayout.Controls.Add(_actionsList, 0, 0);
        actionsLayout.Controls.Add(ramExclRow, 0, 1);
        actionsGroup.Controls.Add(actionsLayout);

        // 3. الجدول الزمني + نطاق التشغيل + الاختصار العالمي المستقل
        var scheduleGroup = new GroupBox { Text = "الجدول الزمني ونطاق التشغيل والاختصار العالمي", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var schedTable = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 6, ColumnCount = 2 };
        schedTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        schedTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // صف 0: نوع الجدول الزمني + الساعة/الدقيقة
        var freqRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        freqRow.Controls.Add(new Label { Text = "الجدول:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _freqCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 265,
            AccessibleName = "الجدول الزمني للمهمة"
        };
        _freqCombo.Items.AddRange([
            "يومياً",
            "أسبوعياً",
            "شهرياً",
            "كل عدد ساعات",
            "عند بدء التشغيل / تسجيل الدخول",
            "عند تجاوز نسبة استهلاك الرام",
            "بدون جدول زمني (تشغيل بالاختصار أو يدوياً فقط)"
        ]);
        _freqCombo.SelectedIndex = Math.Clamp((int)ResultRule.Frequency, 0, _freqCombo.Items.Count - 1);
        _freqCombo.SelectedIndexChanged += (_, _) => UpdateScheduleFieldStates();
        freqRow.Controls.Add(_freqCombo);

        var clockRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        clockRow.Controls.Add(new Label { Text = "الساعة:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _hourNum = new NumericUpDown { Minimum = 0, Maximum = 23, Value = Math.Clamp(ResultRule.Hour, 0, 23), Width = 60, AccessibleName = "الساعة بنظام 24 ساعة" };
        clockRow.Controls.Add(_hourNum);
        clockRow.Controls.Add(new Label { Text = "الدقيقة:", AutoSize = true, Margin = new Padding(8, 8, 4, 4) });
        _minuteNum = new NumericUpDown { Minimum = 0, Maximum = 59, Value = Math.Clamp(ResultRule.Minute, 0, 59), Width = 60, AccessibleName = "الدقيقة" };
        clockRow.Controls.Add(_minuteNum);

        // صف 1: نطاق التشغيل لكل مهمة
        var scopeRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        scopeRow.Controls.Add(new Label { Text = "نطاق التشغيل:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _scopeCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 400,
            AccessibleName = "نطاق تشغيل المهمة",
            AccessibleDescription = "اختر هل تعمل المهمة لحساب المستخدم الحالي أم على مستوى النظام العام حتى قبل تسجيل الدخول"
        };
        _scopeCombo.Items.AddRange([
            "المستخدم الحالي (يعمل بعد تسجيل الدخول)",
            "مستوى النظام العام (SYSTEM — يعمل حتى قبل تسجيل الدخول)"
        ]);
        _scopeCombo.SelectedIndex = ResultRule.RunAsSystem ? 1 : 0;
        scopeRow.Controls.Add(_scopeCombo);

        // صف 2: يوم الشهر / كل ساعات / تأخير الإقلاع
        var extraRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        extraRow.Controls.Add(new Label { Text = "يوم الشهر:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _dayOfMonthNum = new NumericUpDown { Minimum = 1, Maximum = 28, Value = Math.Clamp(ResultRule.DayOfMonth, 1, 28), Width = 55, AccessibleName = "يوم الشهر من 1 إلى 28" };
        extraRow.Controls.Add(_dayOfMonthNum);
        extraRow.Controls.Add(new Label { Text = "كل (ساعات):", AutoSize = true, Margin = new Padding(8, 8, 4, 4) });
        _intervalHoursNum = new NumericUpDown { Minimum = 1, Maximum = 24, Value = Math.Clamp(ResultRule.IntervalHours, 1, 24), Width = 55, AccessibleName = "الفاصل الزمني بالساعات" };
        extraRow.Controls.Add(_intervalHoursNum);

        var logonRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        logonRow.Controls.Add(new Label { Text = "تأخير الإقلاع (دقائق):", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _logonDelayNum = new NumericUpDown { Minimum = 0, Maximum = 60, Value = Math.Clamp(ResultRule.LogonDelayMinutes, 0, 60), Width = 60, AccessibleName = "تأخير التشغيل بعد الإقلاع أو تسجيل الدخول بالدقائق" };
        logonRow.Controls.Add(_logonDelayNum);

        // صف 3: إعدادات مشغّل الرام
        var ramRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        ramRow.Controls.Add(new Label { Text = "نسبة الرام (%):", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _ramThresholdNum = new NumericUpDown { Minimum = 50, Maximum = 98, Value = Math.Clamp(ResultRule.RamThresholdPercent, 50, 98), Width = 58, AccessibleName = "نسبة استهلاك الرام المطلوبة لتشغيل المهمة" };
        ramRow.Controls.Add(_ramThresholdNum);
        ramRow.Controls.Add(new Label { Text = "الفاصل (د):", AutoSize = true, Margin = new Padding(8, 8, 4, 4) });
        _ramCooldownNum = new NumericUpDown { Minimum = 5, Maximum = 180, Value = Math.Clamp(ResultRule.RamCooldownMinutes, 5, 180), Width = 58, AccessibleName = "الفاصل الزمني بين كل عمليتي تحسين رام بالدقائق" };
        ramRow.Controls.Add(_ramCooldownNum);

        // صف 4: الاختصار العالمي المستقل (CheckBox + التقاط بأسلوب NVDA)
        var hotkeyRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        _chkEnableHotkey = new CheckBox
        {
            Text = "تعيين اختصار عالمي لهذه المهمة",
            AutoSize = true,
            Checked = _capturedHotkeySpec != null,
            Margin = new Padding(4, 8, 6, 4),
            AccessibleName = "تعيين اختصار عالمي لتشغيل هذه المهمة",
            AccessibleDescription = "عند تحديد هذا الخيار يفتح مربع التقاط الاختصار تلقائياً لتضغط الاختصار الذي تريده"
        };
        _chkEnableHotkey.CheckedChanged += OnEnableHotkeyCheckedChanged;

        _lblAssignedHotkey = new Label
        {
            AutoSize = true,
            Margin = new Padding(8, 9, 8, 4),
            Font = new Font(NvdaHelper.DefaultUiFont, FontStyle.Bold),
            AccessibleName = "الاختصار العالمي المعيّن حالياً"
        };

        _btnCaptureHotkey = NvdaHelper.CreateAccessibleButton(
            "تعيين / تغيير الاختصار...",
            "فتح مربع التقاط الاختصار العالمي للضغط على الاختصار المطلوب وفحص توفره فوراً",
            (_, _) => OpenHotkeyCaptureDialog(),
            175);

        hotkeyRow.Controls.AddRange([_chkEnableHotkey, _lblAssignedHotkey, _btnCaptureHotkey]);

        // صف 5: أيام الأسبوع
        _daysList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            MultiColumn = true,
            ColumnWidth = 105,
            IntegralHeight = false,
            AccessibleName = "أيام الأسبوع للتكرار الأسبوعي"
        };
        NvdaHelper.AttachListBoxShortcuts(_daysList);
        foreach (var day in OrderedWeekDays)
        {
            _daysList.Items.Add(ScheduledTaskRule.DayToArabic(day), ResultRule.WeeklyDays.Contains(day));
        }

        schedTable.Controls.Add(freqRow, 0, 0);
        schedTable.Controls.Add(clockRow, 1, 0);
        schedTable.Controls.Add(scopeRow, 0, 1);
        schedTable.SetColumnSpan(scopeRow, 2);
        schedTable.Controls.Add(extraRow, 0, 2);
        schedTable.Controls.Add(logonRow, 1, 2);
        schedTable.Controls.Add(ramRow, 0, 3);
        schedTable.SetColumnSpan(ramRow, 2);
        schedTable.Controls.Add(hotkeyRow, 0, 4);
        schedTable.SetColumnSpan(hotkeyRow, 2);
        schedTable.Controls.Add(_daysList, 0, 5);
        schedTable.SetColumnSpan(_daysList, 2);
        scheduleGroup.Controls.Add(schedTable);

        // 4. الشروط والإعلان الصوتي
        var condGroup = new GroupBox { Text = "شروط التنفيذ والإشعارات (تصفح بالأسهم وحدد بالمسافة)", Dock = DockStyle.Fill, Padding = new Padding(8) };
        _conditionsList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            IntegralHeight = false,
            AccessibleName = "شروط تنفيذ المهمة المجدولة"
        };
        NvdaHelper.AttachListBoxShortcuts(_conditionsList);
        _conditionsList.Items.Add("عدم التشغيل أثناء العمل على البطارية (لأجهزة اللابتوب)", ResultRule.SkipOnBattery);
        _conditionsList.Items.Add("التشغيل فقط عندما يكون الجهاز في وضع الخمول", ResultRule.OnlyWhenIdle);
        _conditionsList.Items.Add("إظهار إشعار عند اكتمال المهمة", ResultRule.NotifyOnCompletion);
        _conditionsList.Items.Add("إعلان النتيجة صوتياً عبر NVDA عند التنفيذ التلقائي", ResultRule.NotifyViaScreenReader);
        condGroup.Controls.Add(_conditionsList);

        // 5. أزرار الحفظ والإلغاء
        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };
        var cancelBtn = new Button { Text = "إلغاء", DialogResult = DialogResult.Cancel, Width = 120, Height = 34 };
        var saveBtn = new Button { Text = "حفظ المهمة", Width = 175, Height = 34 };
        saveBtn.Click += OnSaveClick;
        footer.Controls.AddRange([cancelBtn, saveBtn]);

        layout.Controls.Add(basicGroup, 0, 0);
        layout.Controls.Add(actionsGroup, 0, 1);
        layout.Controls.Add(scheduleGroup, 0, 2);
        layout.Controls.Add(condGroup, 0, 3);
        layout.Controls.Add(footer, 0, 4);

        Controls.Add(layout);
        CancelButton = cancelBtn;

        UpdateScheduleFieldStates();
        UpdateHotkeyDisplay();
        UpdateRamExclusionsUi();
    }

    private bool HasRamActionChecked()
    {
        for (int i = 0; i < ActionItems.Length; i++)
        {
            if (_actionsList.GetItemChecked(i) &&
                (ActionItems[i].Flag == ScheduledActionFlags.OptimizeRamLight ||
                 ActionItems[i].Flag == ScheduledActionFlags.OptimizeRamDeep))
            {
                return true;
            }
        }
        return false;
    }

    private void UpdateRamExclusionsUi()
    {
        bool hasRam = HasRamActionChecked();
        _chkUseCustomRamExclusions.Enabled = hasRam;
        bool showBtn = hasRam && _chkUseCustomRamExclusions.Checked;
        _btnSelectRamExclusions.Visible = showBtn;
        if (showBtn)
        {
            var btnText = _customRamExclusions.Count > 0
                ? $"اختيار البرامج المستثناة ({_customRamExclusions.Count})..."
                : "اختيار البرامج المستثناة...";
            _btnSelectRamExclusions.Text = btnText;
            _btnSelectRamExclusions.AccessibleName = btnText;
        }
    }

    private void OpenRamExclusionsDialog()
    {
        using var dlg = new RamExclusionsDialog(
            _ramService,
            _customRamExclusions,
            string.IsNullOrWhiteSpace(_nameBox.Text) ? "المهمة المجدولة" : _nameBox.Text.Trim());
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _customRamExclusions = dlg.SelectedExclusions;
            UpdateRamExclusionsUi();
            var msg = _customRamExclusions.Count == 0
                ? "تم مسح قائمة البرامج المستثناة لهذه المهمة."
                : $"تم تحديد {_customRamExclusions.Count} برنامج مستثنى من تحسين الرام لهذه المهمة.";
            NvdaHelper.Announce(this, msg);
        }
    }

    private void OnEnableHotkeyCheckedChanged(object? sender, EventArgs e)
    {
        if (_suppressHotkeyCheckHandler)
            return;

        if (_chkEnableHotkey.Checked)
        {
            // عند تحديد الخيار: نفتح مربع التقاط الاختصار تلقائياً بأسلوب NVDA
            if (!OpenHotkeyCaptureDialog() && _capturedHotkeySpec == null)
            {
                _suppressHotkeyCheckHandler = true;
                try
                {
                    _chkEnableHotkey.Checked = false;
                }
                finally
                {
                    _suppressHotkeyCheckHandler = false;
                }
            }
        }

        UpdateHotkeyDisplay();
    }

    private bool OpenHotkeyCaptureDialog()
    {
        using var captureDlg = new HotkeyCaptureDialog(
            _allExistingRules,
            ResultRule.Id,
            _originalOwnedHotkey,
            additionalReservedSpec: _hungAppRescueHotkey,
            additionalReservedLabel: "أداة إغلاق البرامج العالقة",
            targetNameAr: string.IsNullOrWhiteSpace(_nameBox.Text) ? "هذه المهمة" : _nameBox.Text.Trim());
        if (captureDlg.ShowDialog(this) == DialogResult.OK && captureDlg.CapturedSpec != null)
        {
            _capturedHotkeySpec = captureDlg.CapturedSpec;
            _suppressHotkeyCheckHandler = true;
            try
            {
                _chkEnableHotkey.Checked = true;
            }
            finally
            {
                _suppressHotkeyCheckHandler = false;
            }
            UpdateHotkeyDisplay();
            NvdaHelper.Announce(this, $"تم تعيين الاختصار العالمي ({_capturedHotkeySpec.DisplayText}) لهذه المهمة.");
            return true;
        }

        return false;
    }

    private void UpdateHotkeyDisplay()
    {
        bool enabled = _chkEnableHotkey.Checked;
        _btnCaptureHotkey.Enabled = enabled;
        _lblAssignedHotkey.Text = enabled && _capturedHotkeySpec != null
            ? $"الاختصار: {_capturedHotkeySpec.DisplayText}"
            : "لم يُعيّن اختصار";
    }

    private void UpdateScheduleFieldStates()
    {
        var freq = (ScheduleFrequency)Math.Max(0, _freqCombo.SelectedIndex);
        bool usesClock = freq is ScheduleFrequency.Daily or ScheduleFrequency.Weekly or ScheduleFrequency.Monthly;
        bool isRamTrigger = freq == ScheduleFrequency.OnRamThreshold;
        bool isManualOnly = freq == ScheduleFrequency.OnGlobalHotkey;
        bool isWindowsTask = !isRamTrigger && !isManualOnly;

        _hourNum.Enabled = usesClock;
        _minuteNum.Enabled = usesClock;
        _daysList.Enabled = freq == ScheduleFrequency.Weekly;
        _dayOfMonthNum.Enabled = freq == ScheduleFrequency.Monthly;
        _intervalHoursNum.Enabled = freq == ScheduleFrequency.EveryXHours;
        _logonDelayNum.Enabled = freq == ScheduleFrequency.OnLogon;

        _ramThresholdNum.Enabled = isRamTrigger;
        _ramCooldownNum.Enabled = isRamTrigger;

        _scopeCombo.Enabled = isWindowsTask;
        if (!isWindowsTask)
        {
            _scopeCombo.SelectedIndex = 0;
        }
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_nameBox.Text))
        {
            NvdaHelper.Announce(this, "يرجى كتابة اسم للمهمة أولاً.", urgent: true);
            MessageBox.Show(this, "يرجى كتابة اسم للمهمة.", "حقل مطلوب", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            _nameBox.Focus();
            return;
        }

        var flags = ScheduledActionFlags.None;
        for (int i = 0; i < ActionItems.Length; i++)
        {
            if (_actionsList.GetItemChecked(i))
                flags |= ActionItems[i].Flag;
        }

        if (flags == ScheduledActionFlags.None)
        {
            NvdaHelper.Announce(this, "يرجى اختيار عملية صيانة واحدة على الأقل.", urgent: true);
            MessageBox.Show(this, "يرجى اختيار عملية صيانة واحدة على الأقل لتنفيذها.", "اختيار مطلوب", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            _actionsList.Focus();
            return;
        }

        var freq = (ScheduleFrequency)Math.Max(0, _freqCombo.SelectedIndex);
        bool runAsSystem = _scopeCombo.Enabled && _scopeCombo.SelectedIndex == 1;
        bool hasHotkey = _chkEnableHotkey.Checked && _capturedHotkeySpec != null;

        if (_chkEnableHotkey.Checked && _capturedHotkeySpec == null)
        {
            NvdaHelper.Announce(this, "يرجى تعيين الاختصار العالمي أولاً أو إلغاء تحديد خيار الاختصار.", urgent: true);
            OpenHotkeyCaptureDialog();
            return;
        }

        // التنبيه الذكي عند اختيار مستوى النظام (SYSTEM) مع عمليات تتطلب تسجيل الدخول
        var userOnlyActions = flags & ScheduledTaskRule.UserSessionOnlyActionsMask;
        var systemActions = flags & ~ScheduledTaskRule.UserSessionOnlyActionsMask;
        if (runAsSystem && userOnlyActions != ScheduledActionFlags.None)
        {
            var sysText = systemActions != ScheduledActionFlags.None
                ? $"العمليات التالية ستُنفَّذ على مستوى النظام العام قبل تسجيل الدخول:\r\n• {ScheduledTaskRule.FormatActionsSummaryAr(systemActions)}\r\n\r\n"
                : "لم تختر عمليات تعمل قبل تسجيل الدخول.\r\n\r\n";

            var userText =
                $"أما العمليات التالية التي اخترتها فلا يمكن تنفيذها إلا بعد تسجيل الدخول، وستبقى محفوظة وتُنفَّذ تلقائياً فور تسجيل دخولك:\r\n• {ScheduledTaskRule.FormatActionsSummaryAr(userOnlyActions)}\r\n\r\n" +
                "هل تريد حفظ المهمة بهذا الترتيب التلقائي؟";

            var dlgRes = MessageBox.Show(
                this,
                sysText + userText,
                "ملاحظة حول التشغيل على مستوى النظام (SYSTEM)",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1,
                MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);

            if (dlgRes != DialogResult.OK)
                return;
        }

        var selectedDays = new List<DayOfWeek>();
        for (int i = 0; i < OrderedWeekDays.Length; i++)
        {
            if (_daysList.GetItemChecked(i))
                selectedDays.Add(OrderedWeekDays[i]);
        }
        if (freq == ScheduleFrequency.Weekly && selectedDays.Count == 0)
        {
            selectedDays.Add(DayOfWeek.Friday);
        }

        ResultRule.Name = _nameBox.Text.Trim();
        ResultRule.IsEnabled = _enabledBox.Checked;
        ResultRule.Actions = flags;
        ResultRule.Frequency = freq;
        ResultRule.RunAsSystem = runAsSystem;
        ResultRule.Hour = (int)_hourNum.Value;
        ResultRule.Minute = (int)_minuteNum.Value;
        ResultRule.WeeklyDays = selectedDays;
        ResultRule.DayOfMonth = (int)_dayOfMonthNum.Value;
        ResultRule.IntervalHours = (int)_intervalHoursNum.Value;
        ResultRule.LogonDelayMinutes = (int)_logonDelayNum.Value;
        ResultRule.RamThresholdPercent = (int)_ramThresholdNum.Value;
        ResultRule.RamCooldownMinutes = (int)_ramCooldownNum.Value;
        ResultRule.HasGlobalHotkey = hasHotkey;
        if (hasHotkey && _capturedHotkeySpec != null)
        {
            ResultRule.HotkeyCtrl = _capturedHotkeySpec.Ctrl;
            ResultRule.HotkeyAlt = _capturedHotkeySpec.Alt;
            ResultRule.HotkeyShift = _capturedHotkeySpec.Shift;
            ResultRule.HotkeyKey = _capturedHotkeySpec.Key;
        }
        ResultRule.SkipOnBattery = _conditionsList.GetItemChecked(0);
        ResultRule.OnlyWhenIdle = _conditionsList.GetItemChecked(1);
        ResultRule.NotifyOnCompletion = _conditionsList.GetItemChecked(2);
        ResultRule.NotifyViaScreenReader = _conditionsList.GetItemChecked(3);
        bool hasRamAction = flags.HasFlag(ScheduledActionFlags.OptimizeRamLight) || flags.HasFlag(ScheduledActionFlags.OptimizeRamDeep);
        ResultRule.UseCustomRamExclusions = hasRamAction && _chkUseCustomRamExclusions.Checked;
        ResultRule.CustomRamExclusions = _customRamExclusions.ToList();

        DialogResult = DialogResult.OK;
        Close();
    }
}
