using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Controls;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Native;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App;

public sealed class MainForm : Form
{
    private const int HungAppRescueHotkeyId = 9050;
    private const int RuleHotkeyIdBase = 9100;

    private readonly SettingsStore _settingsStore;
    private readonly AppSettings _settings;
    private readonly ExecutionLogger _logger;
    private readonly StorageService _storageService;
    private readonly RamService _ramService;
    private readonly BloatwareService _bloatwareService;
    private readonly Win32AppsService _win32AppsService;
    private readonly StartupService _startupService;
    private readonly SystemMaintenanceService _maintenanceService;
    private readonly HardwareHealthService _healthService;
    private readonly RestorePointService _restorePointService;
    private readonly SchedulerService _schedulerService;
    private readonly UpdateService _updateService;
    private readonly RollbackService _rollbackService;
    private readonly DiagnosticReportService _diagnosticService;
    private readonly SessionChangeTrackerService _sessionTrackerService;
    private readonly DellBiosService _dellBiosService;
    private readonly DriverManagementService _driverManagementService;

    private readonly ListBox _navList;
    private readonly Panel _contentHost;
    private readonly Label _shortcutsHint;
    private readonly ToolStripStatusLabel _statusLabel;
    private readonly ContextMenuStrip _trayMenu;
    private readonly NotifyIcon _trayIcon;
    private readonly System.Windows.Forms.Timer _silentRefreshTimer;
    private readonly System.Windows.Forms.Timer _ramRuleMonitorTimer;
    private readonly System.Windows.Forms.Timer _updateCheckTimer;

    private readonly DashboardPanel _dashboardPanel;
    private readonly StoragePanel _storagePanel;
    private readonly RamPanel _ramPanel;
    private readonly BloatwarePanel _bloatwarePanel;
    private readonly SystemHealthPanel _systemHealthPanel;
    private readonly DriversPanel _driversPanel;
    private readonly DellBiosPanel? _dellBiosPanel;
    private readonly SchedulerPanel _schedulerPanel;
    private readonly AppSettingsPanel _settingsPanel;
    private readonly AboutPanel _aboutPanel;
    private readonly UserControl[] _sections;
    private readonly int _dellBiosSectionIndex = -1;
    private readonly int _schedulerSectionIndex;
    private readonly int _settingsSectionIndex;
    private readonly int _aboutSectionIndex;
    private readonly string? _startupSettingsWarningAr;

    private readonly Dictionary<string, DateTime> _lastRamRuleRunUtc = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, (ScheduledTaskRule Rule, GlobalHotkeySpec Spec)> _registeredRuleHotkeys = new();
    private GlobalHotkeySpec? _registeredHungRescueSpec;
    private readonly List<string> _hotkeyConflictWarnings = [];
    private IntPtr _registeredHotkeysHandle = IntPtr.Zero;

    private bool _allowRealClose;
    private bool _isHiddenInBackground;
    private int _activeSectionIndex = -1;
    private bool _isBackgroundUpdateInProgress;
    private string _lastNotifiedUpdateTag = string.Empty;
    private string? _pendingBackgroundUpdateSetupPath;
    private string? _pendingBackgroundUpdateTag;

    public MainForm(
        SettingsStore settingsStore,
        AppSettings settings,
        ExecutionLogger logger,
        StorageService storageService,
        RamService ramService,
        BloatwareService bloatwareService,
        Win32AppsService win32AppsService,
        StartupService startupService,
        SystemMaintenanceService maintenanceService,
        HardwareHealthService healthService,
        RestorePointService restorePointService,
        SchedulerService schedulerService,
        UpdateService updateService,
        RollbackService rollbackService,
        DiagnosticReportService diagnosticService,
        SessionChangeTrackerService sessionTrackerService,
        DellBiosService dellBiosService,
        DriverManagementService driverManagementService,
        bool startMinimized = false,
        string? startupSettingsWarningAr = null,
        string? initialDriverBackupFile = null,
        string? initialScheduledTasksFile = null)
    {
        _settingsStore = settingsStore;
        _settings = settings;
        _logger = logger;
        _storageService = storageService;
        _ramService = ramService;
        _bloatwareService = bloatwareService;
        _win32AppsService = win32AppsService;
        _startupService = startupService;
        _maintenanceService = maintenanceService;
        _healthService = healthService;
        _restorePointService = restorePointService;
        _schedulerService = schedulerService;
        _updateService = updateService;
        _rollbackService = rollbackService;
        _diagnosticService = diagnosticService;
        _sessionTrackerService = sessionTrackerService;
        _dellBiosService = dellBiosService;
        _driverManagementService = driverManagementService;
        _startupSettingsWarningAr = startupSettingsWarningAr;

        NvdaHelper.ApplyRtlDefaults(this);
        Text = "أداة صيانة النظام";
        AccessibleName = "أداة صيانة النظام";
        Width = 1160;
        Height = 740;
        MinimumSize = new Size(940, 620);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        // بناء الأقسام الرئيسية (وقسم «بايوس ديل» يظهر حصراً على أجهزة Dell فقط)
        _dashboardPanel = new DashboardPanel(
            _ramService,
            _storageService,
            _maintenanceService,
            _logger,
            _settings,
            SetStatusAndAnnounce,
            getHotkeySummary: BuildActiveHotkeysSummary);
        _storagePanel = new StoragePanel(_storageService, _settings, _settingsStore, _logger, SetStatusAndAnnounce);
        _ramPanel = new RamPanel(
            _ramService,
            _settings,
            _settingsStore,
            _logger,
            SetStatusAndAnnounce,
            onActiveFeaturesChangedAsync: OnActiveFeaturesChangedAsync,
            onRunHungAppRescue: () => OpenHungAppRescueDialog("قسم الرام"));
        _bloatwarePanel = new BloatwarePanel(_bloatwareService, _win32AppsService, _startupService, _restorePointService, _rollbackService, _settings, _settingsStore, _logger, SetStatusAndAnnounce);
        _systemHealthPanel = new SystemHealthPanel(
            _maintenanceService,
            _healthService,
            _restorePointService,
            _storageService,
            _bloatwareService,
            _startupService,
            _rollbackService,
            _diagnosticService,
            _sessionTrackerService,
            _settings,
            _settingsStore,
            _logger,
            SetStatusAndAnnounce);
        _driversPanel = new DriversPanel(
            _driverManagementService,
            _logger,
            SetStatusAndAnnounce);

        var dellDetection = _dellBiosService.DetectDellSystemFast();
        if (dellDetection.IsDell)
        {
            _dellBiosPanel = new DellBiosPanel(
                _dellBiosService,
                _settings,
                _settingsStore,
                _rollbackService,
                _logger,
                SetStatusAndAnnounce);
        }

        _schedulerPanel = new SchedulerPanel(
            _settings,
            _settingsStore,
            _schedulerService,
            _logger,
            SetStatusAndAnnounce,
            onRulesChanged: OnScheduledRulesChanged,
            getHotkeySummary: BuildActiveHotkeysSummary,
            ramService: _ramService);

        _settingsPanel = new AppSettingsPanel(
            _settings,
            _settingsStore,
            _logger,
            SetStatusAndAnnounce,
            onSettingsSaved: _ => ConfigurePeriodicUpdateTimer());

        _aboutPanel = new AboutPanel(_updateService, _logger, SetStatusAndAnnounce, RequestCleanExitForUpdate);

        var sectionList = new List<UserControl>
        {
            _dashboardPanel,
            _storagePanel,
            _ramPanel,
            _bloatwarePanel,
            _systemHealthPanel,
            _driversPanel
        };
        var navNames = new List<string>
        {
            "المعلومات",
            "التخزين",
            "الرام",
            "البرامج والخدمات",
            "النظام",
            "التعريفات"
        };

        if (_dellBiosPanel != null)
        {
            _dellBiosSectionIndex = sectionList.Count;
            sectionList.Add(_dellBiosPanel);
            navNames.Add("بايوس ديل");
        }

        _schedulerSectionIndex = sectionList.Count;
        sectionList.Add(_schedulerPanel);
        navNames.Add("المجدول التلقائي");

        _settingsSectionIndex = sectionList.Count;
        sectionList.Add(_settingsPanel);
        navNames.Add("الإعدادات");

        _aboutSectionIndex = sectionList.Count;
        sectionList.Add(_aboutPanel);
        navNames.Add("حول");

        _sections = sectionList.ToArray();

        // القائمة الجانبية على يمين الشاشة فعلياً (DockStyle.Left يُعكس إلى اليمين مع RightToLeftLayout=true)
        var navPanel = new Panel
        {
            Dock = DockStyle.Left,
            Width = 230,
            Padding = new Padding(8),
            TabIndex = 0,
            AccessibleName = "قائمة التنقل الرئيسية"
        };

        var navLabel = new Label
        {
            Text = "الأقسام الرئيسية",
            Dock = DockStyle.Top,
            Height = 28,
            Font = new Font(NvdaHelper.DefaultUiFont, FontStyle.Bold)
        };

        // أسماء الأقسام فقط بدون أي أرقام منطوقة في NVDA؛ والاختصارات Alt+1..9/0 مبرمجة داخلياً
        _navList = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            ItemHeight = 36,
            AccessibleName = "الأقسام الرئيسية",
            AccessibleDescription = "تصفح الأقسام بالأسهم أو PageUp/PageDown، واضغط Enter أو مسافة لفتح القسم المحدد"
        };
        NvdaHelper.AttachListBoxShortcuts(_navList);
        _navList.Items.AddRange(navNames.Cast<object>().ToArray());
        _navList.KeyDown += (_, e) =>
        {
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && _navList.SelectedIndex >= 0)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                ShowSection(_navList.SelectedIndex, moveFocusToContent: true, announce: true);
            }
        };
        _navList.MouseClick += (_, e) =>
        {
            int idx = _navList.IndexFromPoint(e.Location);
            if (idx >= 0)
            {
                ShowSection(idx, moveFocusToContent: false, announce: true);
            }
        };

        _shortcutsHint = new Label
        {
            Text = BuildShortcutsHintText(),
            Dock = DockStyle.Bottom,
            Height = 112,
            ForeColor = SystemColors.ControlDarkDark,
            Font = new Font("Segoe UI", 8.5f),
            AccessibleName = "دليل اختصارات لوحة المفاتيح"
        };

        navPanel.Controls.Add(_navList);
        navPanel.Controls.Add(navLabel);
        navPanel.Controls.Add(_shortcutsHint);

        _contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            TabIndex = 1,
            AccessibleName = "محتوى القسم الحالي"
        };

        var statusStrip = new StatusStrip { SizingGrip = false };
        _statusLabel = new ToolStripStatusLabel("جاهز — استخدم الأسهم لاختيار قسم واضغط Enter أو مسافة لفتحه.")
        {
            Spring = true,
            TextAlign = ContentAlignment.MiddleRight
        };
        statusStrip.Items.Add(_statusLabel);

        Controls.Add(_contentHost);
        Controls.Add(navPanel);
        Controls.Add(statusStrip);

        // صينية النظام: تظهر حصراً عند وجود مهام مجدولة/تلقائية مفعّلة فقط
        _trayMenu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Shield,
            Text = "المهام المجدولة — أداة صيانة النظام",
            ContextMenuStrip = _trayMenu,
            Visible = false
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
        RebuildTrayIconState();

        // مؤقت تحديث صامت لأرقام الرام (لا يصدر أي صوت في NVDA)
        _silentRefreshTimer = new System.Windows.Forms.Timer { Interval = 5000 };
        _silentRefreshTimer.Tick += (_, _) =>
        {
            if (Visible && _activeSectionIndex == 2)
                _ramPanel.RefreshRamStatusSilently();
        };
        _silentRefreshTimer.Start();

        // مؤقت مراقبة مهام نسبة الرام التلقائية كل دقيقة
        _ramRuleMonitorTimer = new System.Windows.Forms.Timer { Interval = 60_000 };
        _ramRuleMonitorTimer.Tick += async (_, _) => await CheckRamThresholdRulesAsync();
        _ramRuleMonitorTimer.Start();

        // مؤقت الفحص الدوري للتحديثات (يعمل ضمن نفس العملية الواحدة دون أي عملية إضافية)
        _updateCheckTimer = new System.Windows.Forms.Timer { Interval = 3_600_000 };
        _updateCheckTimer.Tick += async (_, _) => await CheckForUpdatesAutomaticallyAsync(isStartup: false, startMinimized: !Visible);
        ConfigurePeriodicUpdateTimer();

        HandleCreated += (_, _) => SyncRuleGlobalHotkeys();

        Load += async (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(initialDriverBackupFile) && File.Exists(initialDriverBackupFile))
            {
                const int driversSectionIdx = 5; // قسم «التعريفات»
                _navList.SelectedIndex = driversSectionIdx;
                ShowSection(driversSectionIdx, moveFocusToContent: true, announce: false);
                await _driversPanel.OpenRestoreFromFileAsync(initialDriverBackupFile);
            }
            else if (!string.IsNullOrWhiteSpace(initialScheduledTasksFile) && File.Exists(initialScheduledTasksFile))
            {
                _navList.SelectedIndex = _schedulerSectionIndex;
                ShowSection(_schedulerSectionIndex, moveFocusToContent: true, announce: false);
                await _schedulerPanel.ImportTasksFromFileAsync(initialScheduledTasksFile, requireConfirmation: true);
            }
            else
            {
                _navList.SelectedIndex = 0;
                ShowSection(0, moveFocusToContent: false, announce: false);
                _navList.Focus();
            }

            await _storagePanel.RefreshDrivesAsync();
            SyncRuleGlobalHotkeys();
            RebuildTrayIconState();

            if (startMinimized &&
                string.IsNullOrWhiteSpace(initialDriverBackupFile) &&
                string.IsNullOrWhiteSpace(initialScheduledTasksFile))
            {
                if (HasAnyBackgroundWork())
                {
                    _isHiddenInBackground = true;
                    WindowState = FormWindowState.Minimized;
                    Hide();
                }
                else
                {
                    // إذا لم توجد أي مهمة مفعّلة أو ميزة نشطة عند التشغيل الصامت، تُغلق الأداة فوراً
                    _allowRealClose = true;
                    Close();
                    return;
                }
            }

            // إشعار اكتمال التحديث التلقائي بالخلفية مرة واحدة بعد إعادة التشغيل
            if (!string.IsNullOrWhiteSpace(_settings.PendingAutoUpdateCompletedVersion))
            {
                var updatedTag = _settings.PendingAutoUpdateCompletedVersion;
                _settings.PendingAutoUpdateCompletedVersion = string.Empty;
                _settingsStore.Save(_settings);

                var doneMsg = $"تم تحديث أداة صيانة النظام تلقائياً بنجاح إلى الإصدار ({updatedTag}).";
                _logger.Append("التحديث التلقائي", "اكتمال التحديث التلقائي", true, doneMsg);
                if (startMinimized && _trayIcon.Visible)
                {
                    _trayIcon.ShowBalloonTip(4000, "اكتمل تحديث أداة صيانة النظام", doneMsg, ToolTipIcon.Info);
                }
                else
                {
                    SetStatusAndAnnounce(doneMsg, urgent: false);
                }
            }

            if (!string.IsNullOrWhiteSpace(_startupSettingsWarningAr))
            {
                SetStatusAndAnnounce(_startupSettingsWarningAr, urgent: true);
                if (startMinimized && _trayIcon.Visible)
                {
                    _trayIcon.ShowBalloonTip(5000, "تنبيه في ملف الإعدادات", _startupSettingsWarningAr, ToolTipIcon.Warning);
                }
                else
                {
                    MessageBox.Show(
                        this,
                        _startupSettingsWarningAr,
                        "تنبيه: مشكلة في قراءة ملف الإعدادات",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button1,
                        MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
                }
            }
            else if (_hotkeyConflictWarnings.Count > 0)
            {
                var warn = string.Join(" | ", _hotkeyConflictWarnings);
                _logger.Append("المجدول التلقائي", "تسجيل الاختصارات العالمية", false, warn);
                SetStatusAndAnnounce(warn, urgent: true);
                if (startMinimized && _trayIcon.Visible)
                {
                    _trayIcon.ShowBalloonTip(4500, "تعارض في اختصار عالمي", warn, ToolTipIcon.Warning);
                }
            }

            // البحث التلقائي عن التحديثات عند الدخول للأداة
            if (_settings.CheckForUpdatesOnStartup)
            {
                _ = CheckForUpdatesAutomaticallyAsync(isStartup: true, startMinimized: startMinimized);
            }
        };

        FormClosing += (_, e) =>
        {
            if (!_allowRealClose && e.CloseReason == CloseReason.UserClosing)
            {
                if (_dellBiosPanel != null && _dellBiosPanel.HasUnsavedChanges && !_dellBiosPanel.ConfirmLeaveIfUnsaved(this))
                {
                    e.Cancel = true;
                    return;
                }

                if (_driversPanel.IsBusy && !_driversPanel.ConfirmCloseIfBusy(this))
                {
                    e.Cancel = true;
                    return;
                }
            }

            // إذا كان هناك تحديث تلقائي جاهز بانتظار إغلاق المستخدم للنافذة، نطبّقه الآن بهدوء
            if (!_allowRealClose &&
                e.CloseReason == CloseReason.UserClosing &&
                !string.IsNullOrWhiteSpace(_pendingBackgroundUpdateSetupPath) &&
                File.Exists(_pendingBackgroundUpdateSetupPath) &&
                !_driversPanel.IsBusy &&
                (_dellBiosPanel == null || !_dellBiosPanel.HasUnsavedChanges))
            {
                bool keepInTrayAfterUpgrade = HasAnyBackgroundWork();
                LaunchDeferredBackgroundUpgrade(keepInTrayAfterUpgrade);
                _allowRealClose = true;
            }

            // عند إغلاق النافذة مع وجود مهام مجدولة أو ميزات خلفية نشطة:
            // نُغلق الواجهة بصمت دون أي إشعار تصغير، وتبقى العملية في الخلفية لخدمة المهام والميزات فقط
            if (!_allowRealClose && e.CloseReason == CloseReason.UserClosing && HasAnyBackgroundWork())
            {
                e.Cancel = true;
                _isHiddenInBackground = true;
                Hide();
                RebuildTrayIconState();
                return;
            }

            UnregisterAllRuleHotkeys();
            _silentRefreshTimer.Stop();
            _silentRefreshTimer.Dispose();
            _ramRuleMonitorTimer.Stop();
            _ramRuleMonitorTimer.Dispose();
            _updateCheckTimer.Stop();
            _updateCheckTimer.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayMenu.Dispose();

            // تنظيف التخزين المؤقت الخاص بالأداة داخل %TEMP% تلقائياً عند الخروج النهائي (دون حذف المثبّت الجاري تطبيقه الآن)
            if (string.IsNullOrWhiteSpace(_pendingBackgroundUpdateSetupPath))
            {
                UpdateService.CleanupAllAppTempCache();
            }
        };
    }

    private bool HasAnyEnabledScheduledRule() => _settings.ScheduledRules.Any(r => r.IsEnabled);

    private bool HasAnyBackgroundWork() => HasAnyEnabledScheduledRule() || _settings.HasAnyActiveBackgroundFeature;

    private void OnScheduledRulesChanged()
    {
        SyncRuleGlobalHotkeys();
        RebuildTrayIconState();
        _schedulerPanel.RefreshAllViews();
        _shortcutsHint.Text = BuildShortcutsHintText();
        if (_activeSectionIndex == 0 && IsHandleCreated)
        {
            _ = _dashboardPanel.RefreshSummaryAsync(announce: false);
        }
    }

    private async Task OnActiveFeaturesChangedAsync()
    {
        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);
        SyncRuleGlobalHotkeys();
        RebuildTrayIconState();
        _shortcutsHint.Text = BuildShortcutsHintText();
        if (_activeSectionIndex == 0 && IsHandleCreated)
        {
            _ = _dashboardPanel.RefreshSummaryAsync(announce: false);
        }
    }

    private void RebuildTrayIconState()
    {
        var activeOrPausedRules = _settings.ScheduledRules.Where(r => r.IsEnabled).ToList();
        var stoppedRules = _settings.ScheduledRules.Where(r => !r.IsEnabled).ToList();
        int activeFeaturesCount = _settings.HungAppRescueEnabled ? 1 : 0;
        _trayMenu.Items.Clear();

        if (activeOrPausedRules.Count == 0 && activeFeaturesCount == 0)
        {
            _trayIcon.Visible = false;
            return;
        }

        _trayMenu.Items.Add("فتح أداة صيانة النظام", null, (_, _) => RestoreFromTray());
        _trayMenu.Items.Add(new ToolStripSeparator());

        // 1. قائمة فرعية: المهام المجدولة النشطة (وتشمل المعلّقة مؤقتاً)
        if (activeOrPausedRules.Count > 0)
        {
            var activeMenu = new ToolStripMenuItem($"المهام المجدولة النشطة ({activeOrPausedRules.Count})");
            foreach (var rule in activeOrPausedRules)
            {
                var capturedRule = rule;
                var label = capturedRule.IsPaused
                    ? $"{capturedRule.Name} (معلّقة مؤقتاً)"
                    : capturedRule.Name;
                var ruleItem = new ToolStripMenuItem(label);

                var pauseResumeText = capturedRule.IsPaused ? "استئناف المهمة" : "تعليق المهمة مؤقتاً";
                ruleItem.DropDownItems.Add(pauseResumeText, null, async (_, _) => await TogglePauseRuleFromTrayAsync(capturedRule));
                ruleItem.DropDownItems.Add("إيقاف المهمة", null, async (_, _) => await StopRuleFromTrayAsync(capturedRule));
                ruleItem.DropDownItems.Add(new ToolStripSeparator());
                ruleItem.DropDownItems.Add("حذف المهمة...", null, async (_, _) => await DeleteRuleFromTrayAsync(capturedRule));

                activeMenu.DropDownItems.Add(ruleItem);
            }
            _trayMenu.Items.Add(activeMenu);
        }

        // 2. قائمة فرعية: المهام المتوقفة (تظهر فقط إن وُجدت مهام متوقفة)
        if (stoppedRules.Count > 0)
        {
            var stoppedMenu = new ToolStripMenuItem($"المهام المتوقفة ({stoppedRules.Count})");
            foreach (var rule in stoppedRules)
            {
                var capturedRule = rule;
                var ruleItem = new ToolStripMenuItem(capturedRule.Name);
                ruleItem.DropDownItems.Add("تفعيل المهمة", null, async (_, _) => await EnableRuleFromTrayAsync(capturedRule));
                ruleItem.DropDownItems.Add(new ToolStripSeparator());
                ruleItem.DropDownItems.Add("حذف المهمة...", null, async (_, _) => await DeleteRuleFromTrayAsync(capturedRule));
                stoppedMenu.DropDownItems.Add(ruleItem);
            }
            _trayMenu.Items.Add(stoppedMenu);
        }

        // 3. قائمة فرعية: الميزات النشطة (مع مربع تحديد — الضغط على Enter يعطّل الميزة مباشرة)
        if (activeFeaturesCount > 0)
        {
            var featuresMenu = new ToolStripMenuItem($"الميزات النشطة ({activeFeaturesCount})");
            if (_settings.HungAppRescueEnabled)
            {
                var rescueItem = new ToolStripMenuItem($"إغلاق البرامج العالقة ({_settings.GetHungAppRescueHotkeyDisplayText()})")
                {
                    Checked = true,
                    CheckOnClick = false
                };
                rescueItem.Click += async (_, _) => await DisableHungAppRescueFromTrayAsync();
                featuresMenu.DropDownItems.Add(rescueItem);
            }
            _trayMenu.Items.Add(featuresMenu);
        }

        _trayMenu.Items.Add(new ToolStripSeparator());

        // 4. إنهاء (إيقاف) جميع المهام والميزات دفعة واحدة
        string stopAllLabel = (activeOrPausedRules.Count > 0, activeFeaturesCount > 0) switch
        {
            (true, true) => "إنهاء جميع المهام والميزات النشطة",
            (true, false) => "إنهاء جميع المهام",
            _ => "إيقاف جميع الميزات النشطة"
        };
        _trayMenu.Items.Add(stopAllLabel, null, async (_, _) => await StopAllRulesFromTrayAsync());

        string tipText;
        if (activeOrPausedRules.Count > 0 && activeFeaturesCount > 0)
        {
            tipText = $"أداة صيانة النظام ({activeOrPausedRules.Count} مهام | {activeFeaturesCount} ميزات)";
        }
        else if (activeOrPausedRules.Count == 1)
        {
            tipText = activeOrPausedRules[0].IsPaused
                ? $"مهمة معلّقة مؤقتاً: {activeOrPausedRules[0].Name}"
                : $"مهمة مجدولة: {activeOrPausedRules[0].Name}";
        }
        else if (activeOrPausedRules.Count > 1)
        {
            tipText = $"المهام المجدولة ({activeOrPausedRules.Count}) — أداة صيانة النظام";
        }
        else
        {
            tipText = $"الميزات النشطة: إغلاق البرامج العالقة ({_settings.GetHungAppRescueHotkeyDisplayText()})";
        }

        // الحد الأقصى المسموح به في WinForms لـ NotifyIcon.Text هو 63 حرفاً
        _trayIcon.Text = tipText.Length > 63 ? tipText[..60] + "..." : tipText;
        _trayIcon.Visible = true;
    }

    private async Task DisableHungAppRescueFromTrayAsync()
    {
        if (!_settings.HungAppRescueEnabled)
            return;

        _settings.HungAppRescueEnabled = false;
        _settingsStore.Save(_settings);

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);

        const string msg = "تم إيقاف ميزة إغلاق البرامج العالقة — يمكنك إعادة تفعيلها من قسم «الرام».";
        _logger.Append("صينية النظام", "إيقاف ميزة إغلاق البرامج العالقة", true, msg);

        _ramPanel.RefreshActiveFeatureControls();
        SyncRuleGlobalHotkeys();
        RebuildTrayIconState();
        _shortcutsHint.Text = BuildShortcutsHintText();

        if (!HasAnyBackgroundWork() && !Visible)
        {
            _allowRealClose = true;
            Close();
            return;
        }

        NotifyTrayOrStatus(msg);
    }

    private async Task TogglePauseRuleFromTrayAsync(ScheduledTaskRule rule)
    {
        rule.IsPaused = !rule.IsPaused;
        _settingsStore.Save(_settings);

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);

        var msg = rule.IsPaused
            ? $"تم تعليق المهمة ({rule.Name}) مؤقتاً — لن تعمل حتى تضغط «استئناف المهمة»."
            : $"تم استئناف المهمة ({rule.Name}) بنجاح.";
        _logger.Append("صينية النظام", rule.IsPaused ? $"تعليق مهمة: {rule.Name}" : $"استئناف مهمة: {rule.Name}", true, msg);

        OnScheduledRulesChanged();
        NotifyTrayOrStatus(msg);
    }

    private async Task StopRuleFromTrayAsync(ScheduledTaskRule rule)
    {
        rule.IsEnabled = false;
        rule.IsPaused = false;
        _settingsStore.Save(_settings);

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);

        var msg = $"تم إيقاف المهمة المجدولة ({rule.Name}) — تبقى محفوظة في قائمة المهام المتوقفة حتى تعيد تفعيلها.";
        _logger.Append("صينية النظام", $"إيقاف مهمة: {rule.Name}", true, msg);

        OnScheduledRulesChanged();

        if (!HasAnyBackgroundWork() && !Visible)
        {
            _allowRealClose = true;
            Close();
            return;
        }

        NotifyTrayOrStatus(msg);
    }

    private async Task EnableRuleFromTrayAsync(ScheduledTaskRule rule)
    {
        rule.IsEnabled = true;
        rule.IsPaused = false;
        _settingsStore.Save(_settings);

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);

        var msg = $"تم تفعيل المهمة المجدولة ({rule.Name}) بنجاح.";
        _logger.Append("صينية النظام", $"تفعيل مهمة: {rule.Name}", true, msg);

        OnScheduledRulesChanged();
        NotifyTrayOrStatus(msg);
    }

    private async Task DeleteRuleFromTrayAsync(ScheduledTaskRule rule)
    {
        var confirmRes = MessageBox.Show(
            Visible ? this : null,
            $"هل تريد حذف المهمة المجدولة ({rule.Name}) نهائياً من الأداة ومن مجدول مهام ويندوز؟",
            "تأكيد حذف مهمة مجدولة",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2,
            MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);

        if (confirmRes != DialogResult.Yes)
            return;

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        await _schedulerService.RemoveRuleFromWindowsAsync(rule);
        _settings.ScheduledRules.Remove(rule);
        _settingsStore.Save(_settings);
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);

        var msg = $"تم حذف المهمة المجدولة ({rule.Name}) نهائياً من الأداة ومن مجدول ويندوز.";
        _logger.Append("صينية النظام", $"حذف مهمة: {rule.Name}", true, msg);

        OnScheduledRulesChanged();

        if (!HasAnyBackgroundWork() && !Visible)
        {
            _allowRealClose = true;
            Close();
            return;
        }

        NotifyTrayOrStatus(msg);
    }

    private async Task StopAllRulesFromTrayAsync()
    {
        var activeRules = _settings.ScheduledRules.Where(r => r.IsEnabled).ToList();
        bool hadRescueFeature = _settings.HungAppRescueEnabled;
        if (activeRules.Count == 0 && !hadRescueFeature)
            return;

        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        foreach (var rule in activeRules)
        {
            rule.IsEnabled = false;
            rule.IsPaused = false;
            await _schedulerService.SyncRuleToWindowsAsync(rule, exePath, _settingsStore.DataDirectory);
        }

        if (hadRescueFeature)
        {
            _settings.HungAppRescueEnabled = false;
        }

        _settingsStore.Save(_settings);
        await _schedulerService.SyncBackgroundTrayAutoStartAsync(_settings, exePath);

        var msg = (activeRules.Count > 0, hadRescueFeature) switch
        {
            (true, true) => $"تم إيقاف جميع المهام المجدولة ({activeRules.Count}) والميزات النشطة.",
            (true, false) => $"تم إنهاء وإيقاف جميع المهام المجدولة ({activeRules.Count}) — تبقى محفوظة داخل الأداة حتى تعيد تفعيلها.",
            _ => "تم إيقاف جميع الميزات النشطة."
        };
        _logger.Append("صينية النظام", "إيقاف جميع المهام والميزات", true, msg);

        _ramPanel.RefreshActiveFeatureControls();
        OnScheduledRulesChanged();

        if (!Visible)
        {
            _allowRealClose = true;
            Close();
            return;
        }

        SetStatusAndAnnounce(msg, urgent: false);
    }

    private void NotifyTrayOrStatus(string msg)
    {
        if (_trayIcon.Visible && !Visible)
        {
            _trayIcon.ShowBalloonTip(2500, "المهام المجدولة", msg, ToolTipIcon.Info);
        }
        else if (Visible)
        {
            SetStatusAndAnnounce(msg, urgent: false);
        }
    }

    private void UnregisterAllRuleHotkeys()
    {
        if (!OperatingSystem.IsWindows() || !IsHandleCreated)
        {
            _registeredRuleHotkeys.Clear();
            _registeredHungRescueSpec = null;
            _registeredHotkeysHandle = IntPtr.Zero;
            return;
        }

        foreach (var id in _registeredRuleHotkeys.Keys)
        {
            WindowsNative.UnregisterHotKey(Handle, id);
        }

        if (_registeredHungRescueSpec != null)
        {
            WindowsNative.UnregisterHotKey(Handle, HungAppRescueHotkeyId);
            _registeredHungRescueSpec = null;
        }

        _registeredRuleHotkeys.Clear();
        _registeredHotkeysHandle = IntPtr.Zero;
    }

    /// <summary>
    /// يزامن الاختصارات العالمية الخاصة بالمهام المفعّلة غير المعلّقة وأداة إغلاق البرامج العالقة مع التحقق الذكي:
    /// إذا كانت الأداة نفسها قد سجّلت نفس الاختصارات بالفعل على نفس النافذة، لا تعيد تسجيلها ولا تُظهر تعارضاً وهمياً.
    /// </summary>
    private void SyncRuleGlobalHotkeys()
    {
        _hotkeyConflictWarnings.Clear();

        if (!OperatingSystem.IsWindows() || !IsHandleCreated)
            return;

        var desiredRules = _settings.ScheduledRules
            .Where(r => r.IsActiveNow && r.HasEffectiveGlobalHotkey)
            .ToList();

        var desiredEntries = new List<(ScheduledTaskRule Rule, GlobalHotkeySpec Spec)>();
        foreach (var rule in desiredRules)
        {
            if (GlobalHotkeyHelper.TryCreateSpec(rule.HotkeyCtrl, rule.HotkeyAlt, rule.HotkeyShift, rule.HotkeyKey, out var spec, out _) && spec != null)
            {
                desiredEntries.Add((rule, spec));
            }
        }

        GlobalHotkeySpec? desiredRescueSpec = null;
        if (_settings.HungAppRescueEnabled &&
            GlobalHotkeyHelper.TryCreateSpec(
                _settings.HungAppRescueHotkeyCtrl,
                _settings.HungAppRescueHotkeyAlt,
                _settings.HungAppRescueHotkeyShift,
                _settings.HungAppRescueHotkeyKey,
                out var rescueSpec,
                out _) &&
            rescueSpec != null)
        {
            desiredRescueSpec = rescueSpec;
        }

        // التحقق الذكي: إذا كانت نفس الاختصارات مسجّلة لدينا بالفعل على نفس Handle، نبقيها دون إعادة تسجيل
        bool rescueMatches = (_registeredHungRescueSpec == null && desiredRescueSpec == null) ||
                             (_registeredHungRescueSpec != null && desiredRescueSpec != null && _registeredHungRescueSpec.Equals(desiredRescueSpec));
        if (_registeredHotkeysHandle == Handle &&
            _registeredRuleHotkeys.Count == desiredEntries.Count &&
            rescueMatches)
        {
            bool allAlreadyRegistered = true;
            foreach (var (rule, spec) in desiredEntries)
            {
                bool found = _registeredRuleHotkeys.Values.Any(v =>
                    v.Rule.Id.Equals(rule.Id, StringComparison.OrdinalIgnoreCase) &&
                    v.Spec.Equals(spec));
                if (!found)
                {
                    allAlreadyRegistered = false;
                    break;
                }
            }

            if (allAlreadyRegistered)
            {
                _shortcutsHint.Text = BuildShortcutsHintText();
                return;
            }
        }

        UnregisterAllRuleHotkeys();

        int nextId = RuleHotkeyIdBase;
        var seenSpecs = new HashSet<GlobalHotkeySpec>();
        foreach (var (rule, spec) in desiredEntries)
        {
            if (!seenSpecs.Add(spec))
            {
                _hotkeyConflictWarnings.Add($"الاختصار ({spec.DisplayText}) مكرر في أكثر من مهمة داخل المجدول ({rule.Name}).");
                continue;
            }

            int id = nextId++;
            var reg = GlobalHotkeyHelper.RegisterWithConflictDetection(
                true,
                spec,
                (mods, vk) => WindowsNative.RegisterHotKey(Handle, id, mods, vk),
                () => WindowsNative.UnregisterHotKey(Handle, id));

            if (reg.Registered)
            {
                _registeredRuleHotkeys[id] = (rule, spec);
            }
            else if (!string.IsNullOrWhiteSpace(reg.ErrorMessageAr))
            {
                _hotkeyConflictWarnings.Add($"المهمة ({rule.Name}): {reg.ErrorMessageAr}");
            }
        }

        if (desiredRescueSpec != null)
        {
            if (!seenSpecs.Add(desiredRescueSpec))
            {
                _hotkeyConflictWarnings.Add($"اختصار أداة إغلاق البرامج العالقة ({desiredRescueSpec.DisplayText}) مكرر مع مهمة أخرى في المجدول.");
            }
            else
            {
                var reg = GlobalHotkeyHelper.RegisterWithConflictDetection(
                    true,
                    desiredRescueSpec,
                    (mods, vk) => WindowsNative.RegisterHotKey(Handle, HungAppRescueHotkeyId, mods, vk),
                    () => WindowsNative.UnregisterHotKey(Handle, HungAppRescueHotkeyId));

                if (reg.Registered)
                {
                    _registeredHungRescueSpec = desiredRescueSpec;
                }
                else if (!string.IsNullOrWhiteSpace(reg.ErrorMessageAr))
                {
                    _hotkeyConflictWarnings.Add($"أداة إغلاق البرامج العالقة: {reg.ErrorMessageAr}");
                }
            }
        }

        _registeredHotkeysHandle = (_registeredRuleHotkeys.Count > 0 || _registeredHungRescueSpec != null) ? Handle : IntPtr.Zero;
        _shortcutsHint.Text = BuildShortcutsHintText();
    }

    private string BuildActiveHotkeysSummary()
    {
        var parts = _registeredRuleHotkeys.Values.Select(v => $"{v.Spec.DisplayText} ({v.Rule.Name})").ToList();
        if (_registeredHungRescueSpec != null)
        {
            parts.Add($"{_registeredHungRescueSpec.DisplayText} (إغلاق البرامج العالقة)");
        }

        if (parts.Count == 0)
        {
            return _hotkeyConflictWarnings.Count > 0
                ? string.Join(" | ", _hotkeyConflictWarnings)
                : string.Empty;
        }

        var text = $"اختصارات عالمية نشطة: {string.Join("، ", parts)}";
        if (_hotkeyConflictWarnings.Count > 0)
        {
            text += $" | تنبيه: {string.Join("؛ ", _hotkeyConflictWarnings)}";
        }
        return text;
    }

    private string BuildShortcutsHintText()
    {
        var rangeText = _sections.Length >= 10
            ? "Alt+1..9 و Alt+0"
            : $"Alt+1..{_sections.Length}";

        var allHotkeys = _registeredRuleHotkeys.Values.Select(v => v.Spec.DisplayText).ToList();
        if (_registeredHungRescueSpec != null)
        {
            allHotkeys.Add(_registeredHungRescueSpec.DisplayText);
        }

        var hotkeyLine = allHotkeys.Count > 0
            ? $"اختصار عالمي: {string.Join("، ", allHotkeys)}"
            : "الاختصار العالمي: يُضاف من المجدول أو الرام";

        return $"اختصارات سريعة:\nEnter / مسافة: فتح القسم\nF6: تبديل القائمة والمحتوى\n{rangeText}: فتح قسم مباشر\nCtrl+Shift+R: حالة الرام\n{hotkeyLine}";
    }

    private void ConfigurePeriodicUpdateTimer()
    {
        if (!_settings.CheckForUpdatesOnStartup || _settings.UpdateCheckIntervalHours <= 0)
        {
            _updateCheckTimer.Stop();
            return;
        }

        int hours = Math.Clamp(_settings.UpdateCheckIntervalHours, 1, 24);
        _updateCheckTimer.Interval = hours * 3_600_000;
        if (!_updateCheckTimer.Enabled)
            _updateCheckTimer.Start();
    }

    private async Task CheckForUpdatesAutomaticallyAsync(bool isStartup, bool startMinimized)
    {
        if (!_settings.CheckForUpdatesOnStartup || _isBackgroundUpdateInProgress)
            return;

        // إذا كان التحديث جاهزاً بالفعل للتطبيق عند الإغلاق، لا نعيد التنزيل
        if (!string.IsNullOrWhiteSpace(_pendingBackgroundUpdateSetupPath) && File.Exists(_pendingBackgroundUpdateSetupPath))
            return;

        _isBackgroundUpdateInProgress = true;
        try
        {
            var result = await _aboutPanel.CheckForUpdatesSilentlyAsync();
            if (result == null || !result.Success || !result.IsUpdateAvailable || string.IsNullOrWhiteSpace(result.AssetDownloadUrl))
                return;

            if (IsDisposed || !IsHandleCreated)
                return;

            // الوضع 1: التثبيت التلقائي في الخلفية مفعّل
            if (_settings.AutoInstallUpdatesInBackground)
            {
                if (_trayIcon.Visible)
                {
                    _trayIcon.ShowBalloonTip(
                        3500,
                        "تحديث أداة صيانة النظام",
                        $"تم العثور على الإصدار {result.LatestTag} — جارٍ تنزيل التحديث تلقائياً في الخلفية...",
                        ToolTipIcon.Info);
                }
                else if (Visible)
                {
                    SetStatusAndAnnounce($"تم العثور على الإصدار {result.LatestTag} — جارٍ تنزيل التحديث تلقائياً في الخلفية...", urgent: false);
                }

                var dl = await _updateService.DownloadAndVerifyUpdateAsync(result);
                if (!dl.Success || string.IsNullOrWhiteSpace(dl.DownloadedPath))
                {
                    _logger.Append("التحديث التلقائي", $"فشل تنزيل الإصدار {result.LatestTag}", false, dl.MessageAr);
                    return;
                }

                _pendingBackgroundUpdateSetupPath = dl.DownloadedPath;
                _pendingBackgroundUpdateTag = result.LatestTag;

                // إذا كانت النافذة مخفية في صينية النظام ولا توجد عمليات حساسة جارية: نطبّق التحديث صامتاً فوراً
                if ((startMinimized || !Visible) &&
                    !_driversPanel.IsBusy &&
                    (_dellBiosPanel == null || !_dellBiosPanel.HasUnsavedChanges))
                {
                    LaunchDeferredBackgroundUpgrade(launchMinimizedAfterUpgrade: true);
                    _allowRealClose = true;
                    Close();
                }
                else if (Visible)
                {
                    SetStatusAndAnnounce(
                        $"تم تنزيل التحديث ({result.LatestTag}) في الخلفية وسيُثبّت تلقائياً فور إغلاقك للنافذة دون مقاطعة عملك.",
                        urgent: false);
                }

                return;
            }

            // الوضع 2: البحث التلقائي فقط (بدون تثبيت تلقائي)
            if (startMinimized || !Visible)
            {
                // لا نكرر نفس إشعار التحديث كل ساعة لنفس الإصدار
                if (!_lastNotifiedUpdateTag.Equals(result.LatestTag, StringComparison.OrdinalIgnoreCase))
                {
                    _lastNotifiedUpdateTag = result.LatestTag;
                    if (_trayIcon.Visible)
                    {
                        _trayIcon.ShowBalloonTip(
                            4000,
                            "تحديث جديد لأداة صيانة النظام",
                            $"يتوفر الإصدار {result.LatestTag} من أداة صيانة النظام. افتح الأداة لتنزيله وتثبيته.",
                            ToolTipIcon.Info);
                    }
                }
                return;
            }

            if (isStartup && !_lastNotifiedUpdateTag.Equals(result.LatestTag, StringComparison.OrdinalIgnoreCase))
            {
                _lastNotifiedUpdateTag = result.LatestTag;
                if (UpdateAvailableDialog.PromptDownload(this, _aboutPanel.CurrentVersion, result))
                {
                    _navList.SelectedIndex = _aboutSectionIndex;
                    ShowSection(_aboutSectionIndex, moveFocusToContent: false, announce: false);
                    await _aboutPanel.OpenUpdatesPageAndStartDownloadAsync();
                }
                else
                {
                    SetStatusAndAnnounce($"يتوفر تحديث جديد ({result.LatestTag}). يمكنك تنزيله لاحقاً من قسم «حول».", urgent: false);
                }
            }
        }
        finally
        {
            _isBackgroundUpdateInProgress = false;
        }
    }

    private void LaunchDeferredBackgroundUpgrade(bool launchMinimizedAfterUpgrade)
    {
        if (string.IsNullOrWhiteSpace(_pendingBackgroundUpdateSetupPath) || !File.Exists(_pendingBackgroundUpdateSetupPath))
            return;

        var setupPath = _pendingBackgroundUpdateSetupPath;
        var targetTag = _pendingBackgroundUpdateTag ?? string.Empty;
        _pendingBackgroundUpdateSetupPath = null;
        _pendingBackgroundUpdateTag = null;

        _settings.PendingAutoUpdateCompletedVersion = targetTag;
        _settingsStore.Save(_settings);

        var currentExe = Environment.ProcessPath ?? Application.ExecutablePath;
        var mode = UpdateService.DetectInstallMode(currentExe);
        if (mode is AppInstallMode.InstalledSetup or AppInstallMode.InstalledSetupLight)
        {
            UpdateService.LaunchInstallerUpgrade(setupPath, launchMinimized: launchMinimizedAfterUpgrade);
        }
        else
        {
            UpdateService.LaunchInPlaceUpdateScript(setupPath, currentExe, Environment.ProcessId);
        }
    }

    private void RequestCleanExitForUpdate()
    {
        _allowRealClose = true;
        Close();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WindowsNative.WmHotKey)
        {
            int id = m.WParam.ToInt32();
            if (id == HungAppRescueHotkeyId)
            {
                var label = _registeredHungRescueSpec?.DisplayText ?? _settings.GetHungAppRescueHotkeyDisplayText();
                OpenHungAppRescueDialog($"الاختصار العالمي ({label})");
                return;
            }
            if (_registeredRuleHotkeys.TryGetValue(id, out var entry))
            {
                _ = ExecuteBackgroundRuleAsync(entry.Rule, source: $"الاختصار العالمي ({entry.Spec.DisplayText})");
                return;
            }
        }

        base.WndProc(ref m);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Alt | Keys.D1)) { SwitchSection(0); return true; }
        if (keyData == (Keys.Alt | Keys.D2)) { SwitchSection(1); return true; }
        if (keyData == (Keys.Alt | Keys.D3)) { SwitchSection(2); return true; }
        if (keyData == (Keys.Alt | Keys.D4)) { SwitchSection(3); return true; }
        if (keyData == (Keys.Alt | Keys.D5)) { SwitchSection(4); return true; }
        if (keyData == (Keys.Alt | Keys.D6)) { SwitchSection(5); return true; }
        if (keyData == (Keys.Alt | Keys.D7)) { SwitchSection(6); return true; }
        if (keyData == (Keys.Alt | Keys.D8)) { SwitchSection(7); return true; }
        if (keyData == (Keys.Alt | Keys.D9)) { SwitchSection(8); return true; }
        if (keyData == (Keys.Alt | Keys.D0)) { SwitchSection(9); return true; }

        if (keyData == (Keys.Alt | Keys.Right) || keyData == Keys.Escape)
        {
            if (ActiveControl is ComboBox cb && cb.DroppedDown)
                return base.ProcessCmdKey(ref msg, keyData);

            if (_activeSectionIndex >= 0 && _sections[_activeSectionIndex] is INavigableSection nav && nav.TryGoBack())
                return true;
        }

        if (keyData == Keys.F6)
        {
            if (_navList.Focused && _activeSectionIndex >= 0)
            {
                var active = _sections[_activeSectionIndex];
                if (active is INavigableSection nav)
                {
                    nav.FocusPrimaryControl();
                }
                else
                {
                    active.Focus();
                    active.SelectNextControl(active, forward: true, tabStopOnly: true, nested: true, wrap: true);
                }
            }
            else
            {
                _navList.Focus();
            }
            return true;
        }

        if (keyData == (Keys.Control | Keys.Shift | Keys.R))
        {
            var voiceSummary = _dashboardPanel.BuildRamVoiceSummary();
            SetStatusAndAnnounce(voiceSummary, urgent: false);
            return true;
        }

        if (keyData == (Keys.Control | Keys.Shift | Keys.S))
        {
            _ = AnnounceStorageVoiceAsync();
            return true;
        }

        if (keyData == Keys.F5)
        {
            _ = RefreshActiveSectionAsync();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void SwitchSection(int index)
    {
        if (index < 0 || index >= _sections.Length) return;
        _navList.SelectedIndex = index;
        ShowSection(index, moveFocusToContent: true, announce: true);
    }

    private async void ShowSection(int index, bool moveFocusToContent, bool announce)
    {
        if (index < 0 || index >= _sections.Length) return;

        // عند مغادرة قسم «بايوس ديل» وبداخله تعديلات غير محفوظة، ننبّه المستخدم مثل شاشة البايوس تماماً
        if (_activeSectionIndex == _dellBiosSectionIndex &&
            index != _dellBiosSectionIndex &&
            _dellBiosPanel != null &&
            !_dellBiosPanel.ConfirmLeaveIfUnsaved(this))
        {
            _navList.SelectedIndex = _dellBiosSectionIndex;
            return;
        }

        _activeSectionIndex = index;
        var target = _sections[index];
        if (target is INavigableSection navSection)
        {
            navSection.ResetToHub();
        }

        _contentHost.SuspendLayout();
        _contentHost.Controls.Clear();
        _contentHost.Controls.Add(target);
        _contentHost.ResumeLayout();

        if (moveFocusToContent)
        {
            if (target is INavigableSection navFocus)
            {
                navFocus.FocusPrimaryControl();
            }
            else
            {
                target.Focus();
                target.SelectNextControl(target, forward: true, tabStopOnly: true, nested: true, wrap: true);
            }
        }

        if (announce)
        {
            NvdaHelper.Announce(this, $"تم فتح قسم: {target.AccessibleName}");
        }

        try
        {
            if (index == 0)
            {
                await _dashboardPanel.RefreshSummaryAsync(announce: false);
            }
            else if (index == 2)
            {
                _ramPanel.RefreshRamAndProcesses(announce: false);
            }
            else if (index == _dellBiosSectionIndex && _dellBiosPanel != null)
            {
                await _dellBiosPanel.EnsureLoadedAsync();
            }
            else if (index == _schedulerSectionIndex)
            {
                _schedulerPanel.RefreshAllViews();
            }
            else if (index == _settingsSectionIndex)
            {
                _settingsPanel.LoadSettingsIntoControls();
            }
        }
        catch (Exception ex)
        {
            SetStatusAndAnnounce($"تعذر تحديث بيانات القسم: {ex.Message}", urgent: true);
        }
    }

    private async Task RefreshActiveSectionAsync()
    {
        if (_activeSectionIndex == 0)
        {
            await _dashboardPanel.RefreshSummaryAsync(announce: true);
        }
        else if (_activeSectionIndex == 1)
        {
            await _storagePanel.RefreshDrivesAsync();
            SetStatusAndAnnounce("تم تحديث قائمة الأقراص في قسم التخزين.", false);
        }
        else if (_activeSectionIndex == 2)
        {
            _ramPanel.RefreshRamAndProcesses(announce: true);
        }
        else if (_activeSectionIndex == 3)
        {
            await _bloatwarePanel.RefreshAllAsync();
            SetStatusAndAnnounce("تم تحديث قوائم البرامج والخدمات وبدء التشغيل.", false);
        }
        else if (_activeSectionIndex == 4)
        {
            await _systemHealthPanel.RefreshAllAsync();
            SetStatusAndAnnounce("تم تحديث فحص صحة الجهاز والطاقة ونقاط الاستعادة.", false);
        }
        else if (_activeSectionIndex == 5)
        {
            await _driversPanel.RefreshOnF5Async();
        }
        else if (_activeSectionIndex == _dellBiosSectionIndex && _dellBiosPanel != null)
        {
            SetStatusAndAnnounce("تحتفظ أداة بايوس ديل بالنتائج المحفوظة؛ لإعادة الفحص اضغط زر «إعادة تحميل الإعدادات المتوافقة» في الشريط السفلي.", false);
        }
        else if (_activeSectionIndex == _schedulerSectionIndex)
        {
            _schedulerPanel.RefreshAllViews();
            SetStatusAndAnnounce("تم تحديث قائمة المهام المجدولة وسجل التنفيذ.", false);
        }
        else if (_activeSectionIndex == _settingsSectionIndex)
        {
            _settingsPanel.LoadSettingsIntoControls();
            SetStatusAndAnnounce("تم تحديث إعدادات الأداة.", false);
        }
        else if (_activeSectionIndex == _aboutSectionIndex)
        {
            await _aboutPanel.CheckForUpdatesAsync(silentIfUpToDate: false);
        }
    }

    private async Task AnnounceStorageVoiceAsync()
    {
        var summary = await _dashboardPanel.BuildStorageVoiceSummaryAsync();
        SetStatusAndAnnounce(summary, urgent: false);
    }

    private void SetStatusAndAnnounce(string message, bool urgent)
    {
        if (IsDisposed || !IsHandleCreated)
            return;

        void Update()
        {
            if (IsDisposed) return;
            _statusLabel.Text = message;
            NvdaHelper.Announce(this, message, urgent);
        }

        if (InvokeRequired)
            BeginInvoke((Action)Update);
        else
            Update();
    }

    private void ResetWindowToFreshState()
    {
        foreach (var section in _sections)
        {
            if (section is INavigableSection nav)
            {
                nav.ResetToHub();
            }
        }

        _navList.SelectedIndex = 0;
        ShowSection(0, moveFocusToContent: false, announce: false);
        _navList.Focus();
    }

    private void RestoreFromTray()
    {
        bool wasClosedToBackground = _isHiddenInBackground || !Visible;
        _isHiddenInBackground = false;

        Show();
        WindowState = FormWindowState.Normal;
        Activate();

        if (wasClosedToBackground)
        {
            ResetWindowToFreshState();
        }
    }

    /// <summary>
    /// تُستدعى عند فتح الأداة مرة أخرى بينما العملية الخلفية شغالة بالفعل:
    /// - إذا كان المستخدم قد أغلق النافذة (العملية في الخلفية لخدمة المهام والميزات فقط): تُفتح النافذة من جديد بحالة جديدة تماماً.
    /// - إذا كانت النافذة مفتوحة أو مصغّرة في شريط المهام: تُحضر النافذة الحالية كما هي دون فقدان موضعها.
    /// </summary>
    public void ActivateFromAnotherInstance(string? driverBackupFilePath = null, string? scheduledTasksFilePath = null)
    {
        if (IsDisposed || !IsHandleCreated)
            return;

        void BringToFrontCore()
        {
            if (IsDisposed)
                return;

            bool wasClosedToBackground = _isHiddenInBackground || !Visible;
            _isHiddenInBackground = false;

            if (!Visible)
                Show();

            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;

            bool prevTopMost = TopMost;
            TopMost = true;
            BringToFront();
            Activate();
            TopMost = prevTopMost;

            if (!string.IsNullOrWhiteSpace(driverBackupFilePath) && File.Exists(driverBackupFilePath))
            {
                const int driversSectionIdx = 5; // قسم «التعريفات»
                _navList.SelectedIndex = driversSectionIdx;
                ShowSection(driversSectionIdx, moveFocusToContent: true, announce: false);
                _ = _driversPanel.OpenRestoreFromFileAsync(driverBackupFilePath);
            }
            else if (!string.IsNullOrWhiteSpace(scheduledTasksFilePath) && File.Exists(scheduledTasksFilePath))
            {
                _navList.SelectedIndex = _schedulerSectionIndex;
                ShowSection(_schedulerSectionIndex, moveFocusToContent: true, announce: false);
                _ = _schedulerPanel.ImportTasksFromFileAsync(scheduledTasksFilePath, requireConfirmation: true);
            }
            else if (wasClosedToBackground)
            {
                ResetWindowToFreshState();
            }
            else
            {
                NvdaHelper.Announce(this, "تم إحضار نافذة أداة صيانة النظام المفتوحة مسبقاً.");
            }
        }

        if (InvokeRequired)
            BeginInvoke((Action)BringToFrontCore);
        else
            BringToFrontCore();
    }

    private void OpenHungAppRescueDialog(string source)
    {
        var apps = WindowRescueService.GetOpenDesktopApps();
        if (apps.Count == 0)
        {
            const string noAppsMsg = "لا توجد برامج مفتوحة أو عالقة قابلة للإغلاق حالياً.";
            SetStatusAndAnnounce(noAppsMsg, urgent: false);
            if (!Visible && _trayIcon.Visible)
                _trayIcon.ShowBalloonTip(2500, "الإنقاذ السريع", noAppsMsg, ToolTipIcon.Info);
            return;
        }

        using var rescueDlg = new HungAppRescueDialog(apps);
        rescueDlg.ShowDialog(Visible ? this : null);
        if (!string.IsNullOrWhiteSpace(rescueDlg.OutcomeMessageAr))
        {
            _logger.Append(source, "أداة إغلاق البرامج العالقة", rescueDlg.ClosedAnApp, rescueDlg.OutcomeMessageAr);
            SetStatusAndAnnounce(rescueDlg.OutcomeMessageAr, urgent: !rescueDlg.ClosedAnApp);
            if (!Visible && _trayIcon.Visible)
                _trayIcon.ShowBalloonTip(2500, "الإنقاذ السريع", rescueDlg.OutcomeMessageAr, rescueDlg.ClosedAnApp ? ToolTipIcon.Info : ToolTipIcon.Warning);
        }
    }

    private async Task ExecuteBackgroundRuleAsync(ScheduledTaskRule rule, string source)
    {
        if (rule.Actions.HasFlag(ScheduledActionFlags.CloseHungOrOpenApp))
        {
            OpenHungAppRescueDialog(source);

            if ((rule.Actions & ~ScheduledActionFlags.CloseHungOrOpenApp) == ScheduledActionFlags.None)
            {
                if (Visible && _activeSectionIndex == _schedulerSectionIndex)
                    _schedulerPanel.RefreshAllViews();
                return;
            }
        }

        var res = await _schedulerService.ExecuteRuleAsync(rule, _settings, source: source);

        if (Visible)
        {
            if (_activeSectionIndex == 0) await _dashboardPanel.RefreshSummaryAsync(announce: false);
            else if (_activeSectionIndex == 2) _ramPanel.RefreshRamStatusSilently();
            else if (_activeSectionIndex == _schedulerSectionIndex) _schedulerPanel.RefreshAllViews();
        }
        else if (_trayIcon.Visible && rule.NotifyOnCompletion)
        {
            _trayIcon.ShowBalloonTip(2500, $"المجدول التلقائي — {rule.Name}", res.MessageAr, res.Success ? ToolTipIcon.Info : ToolTipIcon.Warning);
        }

        if (rule.NotifyViaScreenReader)
        {
            SetStatusAndAnnounce(res.MessageAr, urgent: !res.Success);
        }
    }

    private bool _isCheckingRamRules;

    private async Task CheckRamThresholdRulesAsync()
    {
        if (_isCheckingRamRules)
            return;

        _isCheckingRamRules = true;
        try
        {
            var ramRules = _settings.ScheduledRules
                .Where(r => r.IsActiveNow && r.Frequency == ScheduleFrequency.OnRamThreshold)
                .ToList();

            if (ramRules.Count == 0)
                return;

            var status = _ramService.GetRamStatus();
            var nowUtc = DateTime.UtcNow;

            foreach (var rule in ramRules)
            {
                if (status.UsagePercent < Math.Clamp(rule.RamThresholdPercent, 50, 98))
                    continue;

                int cooldown = Math.Max(5, rule.RamCooldownMinutes);
                if (_lastRamRuleRunUtc.TryGetValue(rule.Id, out var lastRun) &&
                    (nowUtc - lastRun).TotalMinutes < cooldown)
                    continue;

                _lastRamRuleRunUtc[rule.Id] = nowUtc;
                await ExecuteBackgroundRuleAsync(rule, source: $"المجدول التلقائي (تجاوز الرام {status.UsagePercent:0.0}%)");
            }
        }
        finally
        {
            _isCheckingRamRules = false;
        }
    }
}
