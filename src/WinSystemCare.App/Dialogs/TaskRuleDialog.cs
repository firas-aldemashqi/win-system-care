using WinSystemCare.App.Accessibility;
using WinSystemCare.Core.Models;

namespace WinSystemCare.App.Dialogs;

/// <summary>
/// نافذة إضافة أو تعديل قاعدة مهمة مجدولة بتخطيط ويندوز قياسي ومجمّع (أقل عدد ممكن من ضغطات Tab لـ NVDA).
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
        (ScheduledActionFlags.CleanBrowserCaches, "تنظيف الملفات المؤقتة للمتصفحات (بدون حذف كلمات المرور)"),
        (ScheduledActionFlags.CleanWindowsUpdateCache, "تنظيف بقايا تحديثات ويندوز القديمة"),
        (ScheduledActionFlags.EmptyRecycleBin, "تفريغ سلة المحذوفات (حذف نهائي لا يمكن التراجع عنه)"),
        (ScheduledActionFlags.OptimizeRamLight, "تحسين الرام السريع والآمن"),
        (ScheduledActionFlags.OptimizeRamDeep, "تحسين الرام العميق (متقدم)"),
        (ScheduledActionFlags.OptimizeDrives, "تحسين سرعة الأقراص تلقائياً"),
        (ScheduledActionFlags.FlushDns, "إنعاش وتنظيف اتصال الإنترنت")
    ];

    private readonly TextBox _nameBox;
    private readonly CheckBox _enabledBox;
    private readonly CheckedListBox _actionsList;

    private readonly ComboBox _freqCombo;
    private readonly NumericUpDown _hourNum;
    private readonly NumericUpDown _minuteNum;
    private readonly CheckedListBox _daysList;
    private readonly NumericUpDown _dayOfMonthNum;
    private readonly NumericUpDown _intervalHoursNum;
    private readonly NumericUpDown _logonDelayNum;

    private readonly CheckedListBox _conditionsList;

    public ScheduledTaskRule ResultRule { get; private set; }

    public TaskRuleDialog(ScheduledTaskRule? existing = null)
    {
        NvdaHelper.ApplyRtlDefaults(this);
        ResultRule = existing ?? new ScheduledTaskRule { Name = "صيانة النظام المجدولة" };

        Text = existing == null ? "إضافة مهمة مجدولة جديدة" : $"تعديل المهمة المجدولة: {existing.Name}";
        AccessibleName = Text;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Width = 650;
        Height = 680;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            RowCount = 5,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 165));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        // 1. الاسم والتفعيل
        var basicGroup = new GroupBox { Text = "بيانات المهمة", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var basicTable = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 3 };
        basicTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        basicTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        basicTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));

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

        // 2. المهام المطلوب تنفيذها (قائمة واحدة بدل 7 مربعات متفرقة)
        var actionsGroup = new GroupBox { Text = "المهام التي ستُنفذ تلقائياً (تصفح بالأسهم وحدد بالمسافة)", Dock = DockStyle.Fill, Padding = new Padding(8) };
        _actionsList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            IntegralHeight = false,
            AccessibleName = "قائمة مهام الصيانة داخل الجدول"
        };
        NvdaHelper.AttachListBoxShortcuts(_actionsList);
        foreach (var (flag, label) in ActionItems)
        {
            _actionsList.Items.Add(label, ResultRule.Actions.HasFlag(flag));
        }
        actionsGroup.Controls.Add(_actionsList);

        // 3. التوقيت والتكرار
        var scheduleGroup = new GroupBox { Text = "التوقيت والتكرار", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var schedTable = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 2 };
        schedTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        schedTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        schedTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var freqRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        freqRow.Controls.Add(new Label { Text = "التكرار:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _freqCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 210,
            AccessibleName = "نوع التكرار"
        };
        _freqCombo.Items.AddRange(["يومياً", "أسبوعياً", "شهرياً", "كل عدد ساعات", "عند تسجيل الدخول"]);
        _freqCombo.SelectedIndex = (int)ResultRule.Frequency;
        _freqCombo.SelectedIndexChanged += (_, _) => UpdateScheduleFieldStates();
        freqRow.Controls.Add(_freqCombo);

        var clockRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        clockRow.Controls.Add(new Label { Text = "الساعة:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _hourNum = new NumericUpDown { Minimum = 0, Maximum = 23, Value = Math.Clamp(ResultRule.Hour, 0, 23), Width = 60, AccessibleName = "الساعة بنظام 24 ساعة" };
        clockRow.Controls.Add(_hourNum);
        clockRow.Controls.Add(new Label { Text = "الدقيقة:", AutoSize = true, Margin = new Padding(8, 8, 4, 4) });
        _minuteNum = new NumericUpDown { Minimum = 0, Maximum = 59, Value = Math.Clamp(ResultRule.Minute, 0, 59), Width = 60, AccessibleName = "الدقيقة" };
        clockRow.Controls.Add(_minuteNum);

        var extraRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        extraRow.Controls.Add(new Label { Text = "يوم الشهر:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _dayOfMonthNum = new NumericUpDown { Minimum = 1, Maximum = 28, Value = Math.Clamp(ResultRule.DayOfMonth, 1, 28), Width = 55, AccessibleName = "يوم الشهر من 1 إلى 28" };
        extraRow.Controls.Add(_dayOfMonthNum);
        extraRow.Controls.Add(new Label { Text = "كل (ساعات):", AutoSize = true, Margin = new Padding(8, 8, 4, 4) });
        _intervalHoursNum = new NumericUpDown { Minimum = 1, Maximum = 24, Value = Math.Clamp(ResultRule.IntervalHours, 1, 24), Width = 55, AccessibleName = "الفاصل الزمني بالساعات" };
        extraRow.Controls.Add(_intervalHoursNum);

        var logonRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        logonRow.Controls.Add(new Label { Text = "تأخير الإقلاع (دقائق):", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _logonDelayNum = new NumericUpDown { Minimum = 0, Maximum = 60, Value = Math.Clamp(ResultRule.LogonDelayMinutes, 0, 60), Width = 60, AccessibleName = "تأخير التشغيل بعد تسجيل الدخول بالدقائق" };
        logonRow.Controls.Add(_logonDelayNum);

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
        schedTable.Controls.Add(extraRow, 0, 1);
        schedTable.Controls.Add(logonRow, 1, 1);
        schedTable.Controls.Add(_daysList, 0, 2);
        schedTable.SetColumnSpan(_daysList, 2);
        scheduleGroup.Controls.Add(schedTable);

        // 4. الشروط الذكية (قائمة واحدة)
        var condGroup = new GroupBox { Text = "شروط التنفيذ (تصفح بالأسهم وحدد بالمسافة)", Dock = DockStyle.Fill, Padding = new Padding(8) };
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
        condGroup.Controls.Add(_conditionsList);

        // 5. أزرار الحفظ والإلغاء
        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };
        var cancelBtn = new Button { Text = "إلغاء", DialogResult = DialogResult.Cancel, Width = 120, Height = 34 };
        var saveBtn = new Button { Text = "حفظ المهمة المجدولة", Width = 180, Height = 34 };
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
        _hourNum.Enabled = usesClock;
        _minuteNum.Enabled = usesClock;
        _daysList.Enabled = freq == ScheduleFrequency.Weekly;
        _dayOfMonthNum.Enabled = freq == ScheduleFrequency.Monthly;
        _intervalHoursNum.Enabled = freq == ScheduleFrequency.EveryXHours;
        _logonDelayNum.Enabled = freq == ScheduleFrequency.OnLogon;
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_nameBox.Text))
        {
            NvdaHelper.Announce(this, "يرجى كتابة اسم للمهمة المجدولة أولاً.", urgent: true);
            MessageBox.Show(this, "يرجى كتابة اسم للمهمة المجدولة.", "حقل مطلوب", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            NvdaHelper.Announce(this, "يرجى اختيار مهمة صيانة واحدة على الأقل.", urgent: true);
            MessageBox.Show(this, "يرجى اختيار مهمة صيانة واحدة على الأقل لتنفيذها.", "اختيار مطلوب", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _actionsList.Focus();
            return;
        }

        var freq = (ScheduleFrequency)Math.Max(0, _freqCombo.SelectedIndex);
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
        ResultRule.Hour = (int)_hourNum.Value;
        ResultRule.Minute = (int)_minuteNum.Value;
        ResultRule.WeeklyDays = selectedDays;
        ResultRule.DayOfMonth = (int)_dayOfMonthNum.Value;
        ResultRule.IntervalHours = (int)_intervalHoursNum.Value;
        ResultRule.LogonDelayMinutes = (int)_logonDelayNum.Value;
        ResultRule.SkipOnBattery = _conditionsList.GetItemChecked(0);
        ResultRule.OnlyWhenIdle = _conditionsList.GetItemChecked(1);
        ResultRule.NotifyOnCompletion = _conditionsList.GetItemChecked(2);

        DialogResult = DialogResult.OK;
        Close();
    }
}
