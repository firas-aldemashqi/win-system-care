using WinSystemCare.App.Accessibility;
using WinSystemCare.Core.Models;

namespace WinSystemCare.App.Dialogs;

/// <summary>
/// نافذة إضافة أو تعديل قاعدة مهمة مجدولة، مصممة للتنقل الكامل بلوحة المفاتيح وNVDA.
/// </summary>
public sealed class TaskRuleDialog : Form
{
    private readonly TextBox _nameBox;
    private readonly CheckBox _enabledBox;
    private readonly CheckBox _actTemp;
    private readonly CheckBox _actBrowsers;
    private readonly CheckBox _actWinUpdate;
    private readonly CheckBox _actRecycleBin;
    private readonly CheckBox _actRamLight;
    private readonly CheckBox _actRamDeep;
    private readonly CheckBox _actDrives;

    private readonly ComboBox _freqCombo;
    private readonly NumericUpDown _hourNum;
    private readonly NumericUpDown _minuteNum;
    private readonly NumericUpDown _dayOfMonthNum;
    private readonly NumericUpDown _intervalHoursNum;
    private readonly NumericUpDown _logonDelayNum;
    private readonly Dictionary<DayOfWeek, CheckBox> _dayChecks = new();

    private readonly CheckBox _skipBatteryBox;
    private readonly CheckBox _onlyIdleBox;
    private readonly CheckBox _notifyBox;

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
        Width = 640;
        Height = 640;

        var scrollPanel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(12) };
        var mainStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Width = 580
        };

        // 1. الاسم والتفعيل
        var basicGroup = new GroupBox { Text = "بيانات المهمة", Width = 570, Height = 95, Padding = new Padding(8) };
        var nameLabel = new Label { Text = "اسم المهمة:", Left = 460, Top = 28, AutoSize = true };
        _nameBox = new TextBox
        {
            Left = 20,
            Top = 24,
            Width = 430,
            Text = ResultRule.Name,
            AccessibleName = "اسم المهمة المجدولة"
        };
        _enabledBox = new CheckBox
        {
            Text = "تفعيل هذه المهمة تلقائياً",
            Left = 280,
            Top = 60,
            AutoSize = true,
            Checked = ResultRule.IsEnabled,
            AccessibleName = "تفعيل المهمة المجدولة"
        };
        basicGroup.Controls.AddRange([nameLabel, _nameBox, _enabledBox]);

        // 2. المهام المطلوب تنفيذها
        var actionsGroup = new GroupBox { Text = "المهام التي ستُنفذ تلقائياً", Width = 570, AutoSize = true, Padding = new Padding(10) };
        var actionsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true
        };

        _actTemp = MakeActionCheck("تنظيف الملفات المؤقتة وسجلات الأخطاء والصور المصغرة", ScheduledActionFlags.CleanTempFiles);
        _actBrowsers = MakeActionCheck("تنظيف ذاكرة التخزين المؤقت للمتصفحات (الكاش فقط)", ScheduledActionFlags.CleanBrowserCaches);
        _actWinUpdate = MakeActionCheck("تنظيف ذاكرة تحديثات ويندوز", ScheduledActionFlags.CleanWindowsUpdateCache);
        _actRecycleBin = MakeActionCheck("تفريغ سلة المحذوفات نهائياً", ScheduledActionFlags.EmptyRecycleBin);
        _actRamLight = MakeActionCheck("تحسين الرام السريع والآمن (Working Sets + Standby منخفض الأولوية)", ScheduledActionFlags.OptimizeRamLight);
        _actRamDeep = MakeActionCheck("تحسين الرام العميق (Standby الكامل + كاش النظام)", ScheduledActionFlags.OptimizeRamDeep);
        _actDrives = MakeActionCheck("تحسين الأقراص الذكي (TRIM لـ SSD / Defrag لـ HDD)", ScheduledActionFlags.OptimizeDrives);

        actionsFlow.Controls.AddRange([_actTemp, _actBrowsers, _actWinUpdate, _actRecycleBin, _actRamLight, _actRamDeep, _actDrives]);
        actionsGroup.Controls.Add(actionsFlow);

        // 3. التوقيت والتكرار
        var scheduleGroup = new GroupBox { Text = "التوقيت والتكرار", Width = 570, AutoSize = true, Padding = new Padding(10) };
        var schedStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true
        };

        var freqRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        freqRow.Controls.Add(new Label { Text = "نوع التكرار:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _freqCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 220,
            AccessibleName = "نوع التكرار"
        };
        _freqCombo.Items.AddRange(["يومياً", "أسبوعياً", "شهرياً", "كل عدد ساعات", "عند تسجيل الدخول"]);
        _freqCombo.SelectedIndex = (int)ResultRule.Frequency;
        _freqCombo.SelectedIndexChanged += (_, _) => UpdateScheduleFieldStates();
        freqRow.Controls.Add(_freqCombo);

        var timeRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        timeRow.Controls.Add(new Label { Text = "الساعة (0-23):", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _hourNum = new NumericUpDown { Minimum = 0, Maximum = 23, Value = Math.Clamp(ResultRule.Hour, 0, 23), Width = 65, AccessibleName = "الساعة" };
        timeRow.Controls.Add(_hourNum);
        timeRow.Controls.Add(new Label { Text = "الدقيقة (0-59):", AutoSize = true, Margin = new Padding(12, 8, 4, 4) });
        _minuteNum = new NumericUpDown { Minimum = 0, Maximum = 59, Value = Math.Clamp(ResultRule.Minute, 0, 59), Width = 65, AccessibleName = "الدقيقة" };
        timeRow.Controls.Add(_minuteNum);

        var daysRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, MaximumSize = new Size(540, 0) };
        daysRow.Controls.Add(new Label { Text = "أيام الأسبوع:", AutoSize = true, Margin = new Padding(4, 6, 4, 4) });
        foreach (var day in new[] { DayOfWeek.Saturday, DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
        {
            var cb = new CheckBox
            {
                Text = ScheduledTaskRule.DayToArabic(day),
                AutoSize = true,
                Checked = ResultRule.WeeklyDays.Contains(day),
                AccessibleName = $"يوم {ScheduledTaskRule.DayToArabic(day)}"
            };
            _dayChecks[day] = cb;
            daysRow.Controls.Add(cb);
        }

        var extraRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        extraRow.Controls.Add(new Label { Text = "يوم الشهر (1-28):", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _dayOfMonthNum = new NumericUpDown { Minimum = 1, Maximum = 28, Value = Math.Clamp(ResultRule.DayOfMonth, 1, 28), Width = 60, AccessibleName = "يوم الشهر" };
        extraRow.Controls.Add(_dayOfMonthNum);

        extraRow.Controls.Add(new Label { Text = "كل (ساعات):", AutoSize = true, Margin = new Padding(10, 8, 4, 4) });
        _intervalHoursNum = new NumericUpDown { Minimum = 1, Maximum = 24, Value = Math.Clamp(ResultRule.IntervalHours, 1, 24), Width = 60, AccessibleName = "الفاصل بالساعات" };
        extraRow.Controls.Add(_intervalHoursNum);

        extraRow.Controls.Add(new Label { Text = "تأخير بعد الإقلاع (دقائق):", AutoSize = true, Margin = new Padding(10, 8, 4, 4) });
        _logonDelayNum = new NumericUpDown { Minimum = 0, Maximum = 60, Value = Math.Clamp(ResultRule.LogonDelayMinutes, 0, 60), Width = 60, AccessibleName = "تأخير الإقلاع بالدقائق" };
        extraRow.Controls.Add(_logonDelayNum);

        schedStack.Controls.AddRange([freqRow, timeRow, daysRow, extraRow]);
        scheduleGroup.Controls.Add(schedStack);

        // 4. الشروط الذكية
        var condGroup = new GroupBox { Text = "شروط التنفيذ", Width = 570, AutoSize = true, Padding = new Padding(10) };
        var condFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, AutoSize = true };
        _skipBatteryBox = new CheckBox { Text = "عدم التشغيل أثناء العمل على البطارية (لأجهزة اللابتوب)", AutoSize = true, Checked = ResultRule.SkipOnBattery };
        _onlyIdleBox = new CheckBox { Text = "التشغيل فقط عندما يكون الجهاز في وضع الخمول", AutoSize = true, Checked = ResultRule.OnlyWhenIdle };
        _notifyBox = new CheckBox { Text = "إظهار إشعار عند اكتمال المهمة", AutoSize = true, Checked = ResultRule.NotifyOnCompletion };
        condFlow.Controls.AddRange([_skipBatteryBox, _onlyIdleBox, _notifyBox]);
        condGroup.Controls.Add(condFlow);

        mainStack.Controls.AddRange([basicGroup, actionsGroup, scheduleGroup, condGroup]);
        scrollPanel.Controls.Add(mainStack);

        // أزرار الحفظ والإلغاء
        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            Padding = new Padding(10, 8, 10, 8),
            FlowDirection = FlowDirection.LeftToRight
        };

        var cancelBtn = new Button { Text = "إلغاء", DialogResult = DialogResult.Cancel, Width = 120, Height = 34 };
        var saveBtn = new Button { Text = "حفظ المهمة المجدولة", Width = 180, Height = 34 };
        saveBtn.Click += OnSaveClick;

        footer.Controls.AddRange([cancelBtn, saveBtn]);

        Controls.Add(scrollPanel);
        Controls.Add(footer);
        CancelButton = cancelBtn;

        UpdateScheduleFieldStates();
    }

    private CheckBox MakeActionCheck(string text, ScheduledActionFlags flag)
    {
        return new CheckBox
        {
            Text = text,
            AutoSize = true,
            Checked = ResultRule.Actions.HasFlag(flag),
            AccessibleName = text
        };
    }

    private void UpdateScheduleFieldStates()
    {
        var freq = (ScheduleFrequency)Math.Max(0, _freqCombo.SelectedIndex);
        bool usesClock = freq is ScheduleFrequency.Daily or ScheduleFrequency.Weekly or ScheduleFrequency.Monthly;
        _hourNum.Enabled = usesClock;
        _minuteNum.Enabled = usesClock;
        foreach (var cb in _dayChecks.Values) cb.Enabled = freq == ScheduleFrequency.Weekly;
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
        if (_actTemp.Checked) flags |= ScheduledActionFlags.CleanTempFiles;
        if (_actBrowsers.Checked) flags |= ScheduledActionFlags.CleanBrowserCaches;
        if (_actWinUpdate.Checked) flags |= ScheduledActionFlags.CleanWindowsUpdateCache;
        if (_actRecycleBin.Checked) flags |= ScheduledActionFlags.EmptyRecycleBin;
        if (_actRamLight.Checked) flags |= ScheduledActionFlags.OptimizeRamLight;
        if (_actRamDeep.Checked) flags |= ScheduledActionFlags.OptimizeRamDeep;
        if (_actDrives.Checked) flags |= ScheduledActionFlags.OptimizeDrives;

        if (flags == ScheduledActionFlags.None)
        {
            NvdaHelper.Announce(this, "يرجى اختيار مهمة صيانة واحدة على الأقل.", urgent: true);
            MessageBox.Show(this, "يرجى اختيار مهمة صيانة واحدة على الأقل لتنفيذها.", "اختيار مطلوب", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _actTemp.Focus();
            return;
        }

        var freq = (ScheduleFrequency)Math.Max(0, _freqCombo.SelectedIndex);
        var selectedDays = _dayChecks.Where(kv => kv.Value.Checked).Select(kv => kv.Key).ToList();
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
        ResultRule.SkipOnBattery = _skipBatteryBox.Checked;
        ResultRule.OnlyWhenIdle = _onlyIdleBox.Checked;
        ResultRule.NotifyOnCompletion = _notifyBox.Checked;

        DialogResult = DialogResult.OK;
        Close();
    }
}
