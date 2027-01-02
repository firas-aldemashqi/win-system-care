using WinSystemCare.App.Accessibility;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

/// <summary>
/// قسم «الإعدادات» — صفحة واحدة بسيطة ومباشرة خاصة بسلوك الأداة والأمان والتحديثات فقط
/// (بدون شريط فرعي وبدون تصدير/استيراد إعدادات مكرر).
/// </summary>
public sealed class AppSettingsPanel : UserControl
{
    private static readonly (int Hours, string LabelAr)[] UpdateIntervalChoices =
    [
        (0, "عند تشغيل الأداة فقط"),
        (1, "كل ساعة (أثناء العمل في الخلفية)"),
        (3, "كل 3 ساعات (أثناء العمل في الخلفية)"),
        (6, "كل 6 ساعات (أثناء العمل في الخلفية)"),
        (12, "كل 12 ساعة (أثناء العمل في الخلفية)"),
        (24, "مرة يومياً (كل 24 ساعة)")
    ];

    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;
    private readonly Action<AppSettings>? _onSettingsSaved;

    private readonly CheckedListBox _appOptionsList;
    private readonly ComboBox _updateIntervalCombo;
    private bool _isLoading;

    public AppSettingsPanel(
        AppSettings settings,
        SettingsStore settingsStore,
        ExecutionLogger logger,
        Action<string, bool> statusCallback,
        Action<AppSettings>? onSettingsSaved = null)
    {
        _settings = settings;
        _settingsStore = settingsStore;
        _logger = logger;
        _statusCallback = statusCallback;
        _onSettingsSaved = onSettingsSaved;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "الإعدادات";

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            RowCount = 5,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        layout.Controls.Add(NvdaHelper.CreateHeading("إعدادات أداة صيانة النظام"), 0, 0);

        var optionsGroup = new GroupBox
        {
            Text = "خيارات الأمان والتحديثات (تصفح بالأسهم وحدد بالمسافة)",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };

        _appOptionsList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            IntegralHeight = false,
            AccessibleName = "قائمة إعدادات الأداة والأمان والتحديثات",
            AccessibleDescription = "استخدم الأسهم ومفتاح المسافة لتفعيل أو تعطيل كل إعداد ثم اضغط حفظ الإعدادات"
        };
        NvdaHelper.AttachListBoxShortcuts(_appOptionsList);
        _appOptionsList.Items.Add("إنشاء نقطة استعادة للنظام تلقائياً قبل حذف التطبيقات أو تعديل الخدمات (موصى به)", false);
        _appOptionsList.Items.Add("نقل الملفات الكبيرة والمكررة المحذوفة يدوياً إلى سلة المحذوفات بدلاً من الحذف النهائي", false);
        _appOptionsList.Items.Add("البحث التلقائي عن التحديثات وإظهار إشعار عند توفر إصدار جديد", false);
        _appOptionsList.Items.Add("تنزيل وتثبيت التحديثات تلقائياً في الخلفية (مع إشعار عند البدء والاكتمال)", false);
        _appOptionsList.ItemCheck += (_, e) =>
        {
            if (_isLoading)
                return;

            if (e.Index == 2)
            {
                bool willEnable = e.NewValue == CheckState.Checked;
                if (IsHandleCreated)
                    BeginInvoke(() => UpdateAutoUpdateDependents(willEnable));
                else
                    UpdateAutoUpdateDependents(willEnable);
            }
            else if (e.Index == 3 && e.NewValue == CheckState.Checked && !_appOptionsList.GetItemChecked(2))
            {
                // تفعيل التثبيت التلقائي يفعّل البحث التلقائي تلقائياً
                if (IsHandleCreated)
                    BeginInvoke(() =>
                    {
                        _appOptionsList.SetItemChecked(2, true);
                        UpdateAutoUpdateDependents(true);
                    });
            }
        };
        optionsGroup.Controls.Add(_appOptionsList);

        var intervalGroup = new GroupBox
        {
            Text = "فترة البحث التلقائي عن التحديثات (تعمل ضمن نفس عملية صينية النظام بدون أي عملية إضافية)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var intervalRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        intervalRow.Controls.Add(new Label
        {
            Text = "التحقق من التحديثات:",
            AutoSize = true,
            Margin = new Padding(4, 7, 4, 4)
        });
        _updateIntervalCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 310,
            AccessibleName = "فترة البحث التلقائي عن التحديثات",
            AccessibleDescription = "اختر الفاصل الزمني للتحقق من تحديثات الأداة أثناء عمل المهام المجدولة في الخلفية"
        };
        foreach (var (_, label) in UpdateIntervalChoices)
        {
            _updateIntervalCombo.Items.Add(label);
        }
        intervalRow.Controls.Add(_updateIntervalCombo);
        intervalGroup.Controls.Add(intervalRow);

        var noteLabel = new Label
        {
            Text = "ملاحظة: لا تُنشئ الأداة أي عملية إضافية في مدير المهام لأجل التحديثات؛ الفحص الدوري يعمل فقط أثناء وجود مهام مجدولة مفعّلة في صينية النظام، وإلا فيحدث الفحص عند فتح الأداة فقط.",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(4, 4, 4, 4),
            ForeColor = SystemColors.ControlDarkDark,
            AccessibleName = "ملاحظة حول طريقة عمل التحديث التلقائي"
        };

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };
        footer.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "حفظ الإعدادات",
            "حفظ إعدادات الأداة والأمان والتحديثات فوراً",
            (_, _) => SaveAppSettings(),
            160));

        layout.Controls.Add(optionsGroup, 0, 1);
        layout.Controls.Add(intervalGroup, 0, 2);
        layout.Controls.Add(noteLabel, 0, 3);
        layout.Controls.Add(footer, 0, 4);
        Controls.Add(layout);

        LoadSettingsIntoControls();
    }

    public void LoadSettingsIntoControls()
    {
        _isLoading = true;
        try
        {
            _appOptionsList.SetItemChecked(0, _settings.CreateRestorePointBeforeChanges);
            _appOptionsList.SetItemChecked(1, _settings.DeletePersonalFilesToRecycleBin);
            _appOptionsList.SetItemChecked(2, _settings.CheckForUpdatesOnStartup);
            _appOptionsList.SetItemChecked(3, _settings.CheckForUpdatesOnStartup && _settings.AutoInstallUpdatesInBackground);

            int intervalIdx = Array.FindIndex(UpdateIntervalChoices, c => c.Hours == _settings.UpdateCheckIntervalHours);
            _updateIntervalCombo.SelectedIndex = intervalIdx >= 0 ? intervalIdx : 1; // الافتراضي: كل ساعة
            UpdateAutoUpdateDependents(_settings.CheckForUpdatesOnStartup);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void UpdateAutoUpdateDependents(bool autoCheckEnabled)
    {
        _updateIntervalCombo.Enabled = autoCheckEnabled;
        if (!autoCheckEnabled && _appOptionsList.GetItemChecked(3))
        {
            _isLoading = true;
            try
            {
                _appOptionsList.SetItemChecked(3, false);
            }
            finally
            {
                _isLoading = false;
            }
        }
    }

    private void SaveAppSettings()
    {
        bool checkEnabled = _appOptionsList.GetItemChecked(2);
        bool autoInstall = checkEnabled && _appOptionsList.GetItemChecked(3);
        int selectedIdx = Math.Clamp(_updateIntervalCombo.SelectedIndex, 0, UpdateIntervalChoices.Length - 1);

        _settings.CreateRestorePointBeforeChanges = _appOptionsList.GetItemChecked(0);
        _settings.DeletePersonalFilesToRecycleBin = _appOptionsList.GetItemChecked(1);
        _settings.CheckForUpdatesOnStartup = checkEnabled;
        _settings.AutoInstallUpdatesInBackground = autoInstall;
        _settings.UpdateCheckIntervalHours = UpdateIntervalChoices[selectedIdx].Hours;

        _settingsStore.Save(_settings);
        _onSettingsSaved?.Invoke(_settings);

        _logger.Append("الإعدادات", "حفظ إعدادات الأداة", true, "تم حفظ تفضيلات الأداة والأمان والتحديثات.");
        _statusCallback("تم حفظ إعدادات الأداة بنجاح.", false);
    }
}
