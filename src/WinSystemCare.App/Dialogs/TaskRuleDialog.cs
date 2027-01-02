using WinSystemCare.App.Accessibility;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Dialogs;

/// <summary>
/// نافذة إضافة أو تعديل مهمة تلقائية/مجدولة موحّدة (بالوقت، بنسبة الرام، أو بالاختصار العالمي)
/// مع اختيار نطاق التشغيل لكل مهمة (المستخدم الحالي / مستوى النظام SYSTEM) والتنبيه الذكي للعمليات التي تتطلب تسجيل الدخول.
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

    private readonly TextBox _nameBox;
    private readonly CheckBox _enabledBox;
    private readonly CheckedListBox _actionsList;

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

    // مشغّل الاختصار العالمي
    private readonly CheckBox _chkHotkeyCtrl;
    private readonly CheckBox _chkHotkeyAlt;
    private readonly CheckBox _chkHotkeyShift;
    private readonly ComboBox _cmbHotkeyKey;

    private readonly CheckedListBox _conditionsList;

    public ScheduledTaskRule ResultRule { get; private set; }

    public TaskRuleDialog(ScheduledTaskRule? existing = null)
    {
        NvdaHelper.ApplyRtlDefaults(this);
        ResultRule = existing ?? new ScheduledTaskRule { Name = "صيانة النظام التلقائية" };

        Text = existing == null ? "إضافة مهمة تلقائية / مجدولة جديدة" : $"تعديل المهمة: {existing.Name}";
        AccessibleName = Text;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Width = 720;
        Height = 760;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            RowCount = 5,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 165));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 125));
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

        // 2. العمليات المطلوب تنفيذها
        var actionsGroup = new GroupBox { Text = "العمليات التي ستُنفذ تلقائياً (تصفح بالأسهم وحدد بالمسافة)", Dock = DockStyle.Fill, Padding = new Padding(8) };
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
        actionsGroup.Controls.Add(_actionsList);

        // 3. المشغّل والتوقيت ونطاق التشغيل
        var scheduleGroup = new GroupBox { Text = "متى تعمل المهمة ونطاق التشغيل", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var schedTable = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 2 };
        schedTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        schedTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // صف 0: نوع المشغّل + الساعة/الدقيقة
        var freqRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        freqRow.Controls.Add(new Label { Text = "المشغّل:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _freqCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 250,
            AccessibleName = "نوع مشغّل المهمة"
        };
        _freqCombo.Items.AddRange([
            "يومياً",
            "أسبوعياً",
            "شهرياً",
            "كل عدد ساعات",
            "عند بدء التشغيل / تسجيل الدخول",
            "عند تجاوز نسبة استهلاك الرام",
            "عند ضغط الاختصار العالمي فقط (بدون وقت)"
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
            Width = 390,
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

        // صف 3: إعدادات مشغّل الرام + إعدادات مشغّل الاختصار العالمي
        var ramRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        ramRow.Controls.Add(new Label { Text = "نسبة الرام (%):", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _ramThresholdNum = new NumericUpDown { Minimum = 50, Maximum = 98, Value = Math.Clamp(ResultRule.RamThresholdPercent, 50, 98), Width = 58, AccessibleName = "نسبة استهلاك الرام المطلوبة لتشغيل المهمة" };
        ramRow.Controls.Add(_ramThresholdNum);
        ramRow.Controls.Add(new Label { Text = "الفاصل (د):", AutoSize = true, Margin = new Padding(8, 8, 4, 4) });
        _ramCooldownNum = new NumericUpDown { Minimum = 5, Maximum = 180, Value = Math.Clamp(ResultRule.RamCooldownMinutes, 5, 180), Width = 58, AccessibleName = "الفاصل الزمني بين كل عمليتي تحسين رام بالدقائق" };
        ramRow.Controls.Add(_ramCooldownNum);

        var hotkeyRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        _chkHotkeyCtrl = new CheckBox { Text = "Ctrl", Checked = ResultRule.HotkeyCtrl, AutoSize = true, Margin = new Padding(4, 7, 4, 4), AccessibleName = "مفتاح Ctrl للاختصار العالمي" };
        _chkHotkeyAlt = new CheckBox { Text = "Alt", Checked = ResultRule.HotkeyAlt, AutoSize = true, Margin = new Padding(4, 7, 4, 4), AccessibleName = "مفتاح Alt للاختصار العالمي" };
        _chkHotkeyShift = new CheckBox { Text = "Shift", Checked = ResultRule.HotkeyShift, AutoSize = true, Margin = new Padding(4, 7, 4, 4), AccessibleName = "مفتاح Shift للاختصار العالمي" };
        _cmbHotkeyKey = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 78,
            Margin = new Padding(4, 4, 4, 4),
            AccessibleName = "المفتاح الأساسي للاختصار العالمي"
        };
        foreach (var k in GlobalHotkeyHelper.AllowedKeys)
            _cmbHotkeyKey.Items.Add(k);
        var currentKey = string.IsNullOrWhiteSpace(ResultRule.HotkeyKey) ? "M" : ResultRule.HotkeyKey.Trim().ToUpperInvariant();
        _cmbHotkeyKey.SelectedItem = _cmbHotkeyKey.Items.Contains(currentKey) ? currentKey : "M";
        hotkeyRow.Controls.AddRange([_chkHotkeyCtrl, _chkHotkeyAlt, _chkHotkeyShift, _cmbHotkeyKey]);

        // صف 4: أيام الأسبوع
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
        schedTable.Controls.Add(hotkeyRow, 1, 3);
        schedTable.Controls.Add(_daysList, 0, 4);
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
    }

    private void UpdateScheduleFieldStates()
    {
        var freq = (ScheduleFrequency)Math.Max(0, _freqCombo.SelectedIndex);
        bool usesClock = freq is ScheduleFrequency.Daily or ScheduleFrequency.Weekly or ScheduleFrequency.Monthly;
        bool isRamTrigger = freq == ScheduleFrequency.OnRamThreshold;
        bool isHotkeyTrigger = freq == ScheduleFrequency.OnGlobalHotkey;
        bool isWindowsTask = !isRamTrigger && !isHotkeyTrigger;

        _hourNum.Enabled = usesClock;
        _minuteNum.Enabled = usesClock;
        _daysList.Enabled = freq == ScheduleFrequency.Weekly;
        _dayOfMonthNum.Enabled = freq == ScheduleFrequency.Monthly;
        _intervalHoursNum.Enabled = freq == ScheduleFrequency.EveryXHours;
        _logonDelayNum.Enabled = freq == ScheduleFrequency.OnLogon;

        _ramThresholdNum.Enabled = isRamTrigger;
        _ramCooldownNum.Enabled = isRamTrigger;

        _chkHotkeyCtrl.Enabled = isHotkeyTrigger;
        _chkHotkeyAlt.Enabled = isHotkeyTrigger;
        _chkHotkeyShift.Enabled = isHotkeyTrigger;
        _cmbHotkeyKey.Enabled = isHotkeyTrigger;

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

        if (freq == ScheduleFrequency.OnGlobalHotkey)
        {
            var key = _cmbHotkeyKey.SelectedItem?.ToString() ?? "M";
            if (!GlobalHotkeyHelper.TryCreateSpec(_chkHotkeyCtrl.Checked, _chkHotkeyAlt.Checked, _chkHotkeyShift.Checked, key, out _, out var errAr))
            {
                NvdaHelper.Announce(this, errAr ?? "اختصار عالمي غير صالح.", urgent: true);
                MessageBox.Show(this, errAr ?? "يرجى اختيار مفتاح تعديل واحد على الأقل (Ctrl أو Alt أو Shift).", "اختصار غير صالح", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
                _chkHotkeyCtrl.Focus();
                return;
            }
        }

        // التنبيه الذكي عند اختيار مستوى النظام (SYSTEM) مع عمليات تتطلب تسجيل الدخول (المتصفحات / سلة المحذوفات)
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
        ResultRule.HotkeyCtrl = _chkHotkeyCtrl.Checked;
        ResultRule.HotkeyAlt = _chkHotkeyAlt.Checked;
        ResultRule.HotkeyShift = _chkHotkeyShift.Checked;
        ResultRule.HotkeyKey = _cmbHotkeyKey.SelectedItem?.ToString() ?? "M";
        ResultRule.SkipOnBattery = _conditionsList.GetItemChecked(0);
        ResultRule.OnlyWhenIdle = _conditionsList.GetItemChecked(1);
        ResultRule.NotifyOnCompletion = _conditionsList.GetItemChecked(2);
        ResultRule.NotifyViaScreenReader = _conditionsList.GetItemChecked(3);

        DialogResult = DialogResult.OK;
        Close();
    }
}
