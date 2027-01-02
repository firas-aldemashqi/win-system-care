using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

/// <summary>
/// قسم «الإعدادات» النظيف الخاص بسلوك الأداة نفسها فقط (بدون أي مهام مجدولة أو إعدادات SYSTEM أو رام تلقائي).
/// </summary>
public sealed class AppSettingsPanel : UserControl, INavigableSection
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly SchedulerService _schedulerService;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;
    private readonly Action<AppSettings>? _onSettingsReplaced;
    private readonly SettingsHubPanel _hub;

    private readonly CheckedListBox _appOptionsList;

    public bool CanGoBack => _hub.CanGoBack;
    public bool TryGoBack() => _hub.TryGoBack();
    public void ResetToHub() => _hub.ResetToHub();
    public void FocusPrimaryControl() => _hub.FocusPrimaryControl();

    public AppSettingsPanel(
        AppSettings settings,
        SettingsStore settingsStore,
        SchedulerService schedulerService,
        ExecutionLogger logger,
        Action<string, bool> statusCallback,
        Action<AppSettings>? onSettingsReplaced = null)
    {
        _settings = settings;
        _settingsStore = settingsStore;
        _schedulerService = schedulerService;
        _logger = logger;
        _statusCallback = statusCallback;
        _onSettingsReplaced = onSettingsReplaced;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "الإعدادات";

        _hub = new SettingsHubPanel(
            "إعدادات أداة صيانة النظام",
            "إعدادات سلوك الأداة والأمان والنسخ الاحتياطي فقط (لإدارة المهام التلقائية والمجدول والاختصار العالمي افتح قسم «المجدول التلقائي»).");

        var generalPanel = new Panel { Dock = DockStyle.Fill };
        _appOptionsList = BuildGeneralSettingsTab(generalPanel);

        var backupPanel = new Panel { Dock = DockStyle.Fill };
        BuildBackupTab(backupPanel);

        _hub.AddSubPage(
            "إعدادات الأداة والأمان",
            "تخصيص نقاط الاستعادة، سلوك حذف الملفات الشخصية إلى سلة المحذوفات، والتحقق التلقائي من التحديثات.",
            generalPanel,
            () => { LoadSettingsIntoControls(); return Task.CompletedTask; });

        _hub.AddSubPage(
            "النسخ الاحتياطي واستعادة الإعدادات",
            "حفظ نسخة احتياطية كاملة من إعدادات الأداة وقوائم الاستثناءات والمهام المجدولة أو استعادتها.",
            backupPanel);

        Controls.Add(_hub);
        LoadSettingsIntoControls();
    }

    private CheckedListBox BuildGeneralSettingsTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var optionsGroup = new GroupBox
        {
            Text = "خيارات سلوك الأداة والأمان (تصفح بالأسهم وحدد بالمسافة)",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };

        var optionsList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            IntegralHeight = false,
            AccessibleName = "قائمة إعدادات الأداة والأمان",
            AccessibleDescription = "استخدم الأسهم ومفتاح المسافة لتفعيل أو تعطيل كل إعداد ثم اضغط حفظ الإعدادات"
        };
        NvdaHelper.AttachListBoxShortcuts(optionsList);
        optionsList.Items.Add("إنشاء نقطة استعادة للنظام تلقائياً قبل حذف التطبيقات أو تعديل الخدمات (موصى به)", false);
        optionsList.Items.Add("نقل الملفات الكبيرة والمكررة المحذوفة يدوياً إلى سلة المحذوفات بدلاً من الحذف النهائي", false);
        optionsList.Items.Add("البحث التلقائي عن التحديثات عند كل تشغيل للأداة", false);
        optionsGroup.Controls.Add(optionsList);

        var noteLabel = new Label
        {
            Text = "ملاحظة: أصبحت جميع المهام التلقائية (الوقت، مراقبة نسبة الرام، والاختصار العالمي) ونطاق التشغيل (SYSTEM) تُدار من قسم «المجدول التلقائي» المستقل، ولا تعمل أيقونة صينية النظام إلا عند وجود مهمة مفعّلة.",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(4, 6, 4, 6),
            ForeColor = SystemColors.ControlDarkDark,
            AccessibleName = "ملاحظة حول تنظيم المجدول وصينية النظام"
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
            "حفظ تفضيلات الأداة والأمان فوراً",
            (_, _) => SaveAppSettings(),
            155));

        layout.Controls.Add(optionsGroup, 0, 0);
        layout.Controls.Add(noteLabel, 0, 1);
        layout.Controls.Add(footer, 0, 2);
        tab.Controls.Add(layout);

        return optionsList;
    }

    private void BuildBackupTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

        var infoBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            Dock = DockStyle.Top,
            Height = 115,
            BackColor = SystemColors.Window,
            BorderStyle = BorderStyle.FixedSingle,
            AccessibleName = "شرح النسخ الاحتياطي للإعدادات",
            Text =
                "يمكنك حفظ نسخة احتياطية كاملة في ملف JSON تشمل:" + Environment.NewLine +
                "• إعدادات الأداة والأمان." + Environment.NewLine +
                "• جميع المهام التلقائية والمجدولة." + Environment.NewLine +
                "• قوائم الاستثناءات المخصصة للتخزين والرام." + Environment.NewLine +
                "وعند استعادة ملف محفوظ، تتم مزامنة المهام المجدولة مع ويندوز تلقائياً."
        };

        var buttonsBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        buttonsBar.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "حفظ نسخة احتياطية...",
            "حفظ نسخة احتياطية من إعدادات الأداة والمهام وقوائم الاستثناءات في ملف",
            (_, _) => ExportSettings(),
            180));
        buttonsBar.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "استعادة نسخة احتياطية...",
            "استعادة إعدادات الأداة والمهام المجدولة من ملف محفوظ سابقاً",
            async (_, _) => await ImportSettingsAsync(),
            190));

        layout.Controls.Add(infoBox, 0, 0);
        layout.Controls.Add(buttonsBar, 0, 1);
        tab.Controls.Add(layout);
    }

    public void LoadSettingsIntoControls()
    {
        _appOptionsList.SetItemChecked(0, _settings.CreateRestorePointBeforeChanges);
        _appOptionsList.SetItemChecked(1, _settings.DeletePersonalFilesToRecycleBin);
        _appOptionsList.SetItemChecked(2, _settings.CheckForUpdatesOnStartup);
    }

    private void SaveAppSettings()
    {
        _settings.CreateRestorePointBeforeChanges = _appOptionsList.GetItemChecked(0);
        _settings.DeletePersonalFilesToRecycleBin = _appOptionsList.GetItemChecked(1);
        _settings.CheckForUpdatesOnStartup = _appOptionsList.GetItemChecked(2);

        _settingsStore.Save(_settings);
        _onSettingsReplaced?.Invoke(_settings);

        _logger.Append("الإعدادات", "حفظ إعدادات الأداة", true, "تم حفظ تفضيلات الأداة والأمان.");
        _statusCallback("تم حفظ إعدادات الأداة بنجاح.", false);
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
            _statusCallback("تم حفظ نسخة احتياطية من جميع الإعدادات والمهام المجدولة وقوائم الاستثناءات بنجاح.", false);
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
            "سيتم استبدال الإعدادات الحالية والمهام المجدولة وقوائم الاستثناءات بمحتويات الملف المختار. هل تريد المتابعة؟",
            "نعم، استيراد الإعدادات"))
            return;

        try
        {
            var imported = _settingsStore.ImportFromFile(dlg.FileName);
            var previousRules = _settings.ScheduledRules.ToList();

            _settings.MigratedToUnifiedRulesV2 = imported.MigratedToUnifiedRulesV2;
            _settings.CreateRestorePointBeforeChanges = imported.CreateRestorePointBeforeChanges;
            _settings.DeletePersonalFilesToRecycleBin = imported.DeletePersonalFilesToRecycleBin;
            _settings.CheckForUpdatesOnStartup = imported.CheckForUpdatesOnStartup;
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

            var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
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
                await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
            }

            await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);

            LoadSettingsIntoControls();
            _onSettingsReplaced?.Invoke(_settings);

            _logger.Append("الإعدادات", "استيراد الإعدادات", true, $"تم الاستيراد ومزامنة المهام المجدولة من: {dlg.FileName}");
            _statusCallback("تم استيراد الإعدادات ومزامنة المهام المجدولة بنجاح.", false);
        }
        catch (Exception ex)
        {
            _statusCallback($"تعذر استيراد ملف الإعدادات: {ex.Message}", true);
        }
    }
}
