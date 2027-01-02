using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Controls;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Native;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App;

public sealed class MainForm : Form
{
    private const int GlobalRamHotkeyId = 9001;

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
    private readonly NotifyIcon _trayIcon;
    private readonly ToolStripMenuItem _trayQuickRamMenuItem;
    private readonly System.Windows.Forms.Timer _silentRefreshTimer;
    private readonly System.Windows.Forms.Timer _autoRamMonitorTimer;

    private readonly DashboardPanel _dashboardPanel;
    private readonly StoragePanel _storagePanel;
    private readonly RamPanel _ramPanel;
    private readonly BloatwarePanel _bloatwarePanel;
    private readonly SystemHealthPanel _systemHealthPanel;
    private readonly DriversPanel _driversPanel;
    private readonly DellBiosPanel? _dellBiosPanel;
    private readonly SettingsSchedulerPanel _settingsPanel;
    private readonly AboutPanel _aboutPanel;
    private readonly UserControl[] _sections;
    private readonly int _dellBiosSectionIndex = -1;
    private readonly int _settingsSectionIndex;
    private readonly int _aboutSectionIndex;
    private readonly string? _startupSettingsWarningAr;

    private DateTime _lastAutoRamRunUtc = DateTime.MinValue;
    private bool _allowRealClose;
    private bool _hotkeyRegistered;
    private GlobalHotkeyRegistrationResult _hotkeyStatus;
    private int _activeSectionIndex = -1;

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
        string? initialDriverBackupFile = null)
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

        var initialSpec = GlobalHotkeyHelper.FromSettings(_settings);
        _hotkeyStatus = new GlobalHotkeyRegistrationResult
        {
            Enabled = _settings.GlobalRamHotkeyEnabled,
            Registered = false,
            ConfiguredSpec = initialSpec,
            StatusSummaryAr = _settings.GlobalRamHotkeyEnabled
                ? $"الاختصار العالمي لتقليص الرام ({initialSpec.DisplayText}): لم يُسجَّل بعد."
                : $"الاختصار العالمي لتقليص الرام ({initialSpec.DisplayText}): متوقف."
        };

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
            getHotkeyStatus: () => _hotkeyStatus);
        _storagePanel = new StoragePanel(_storageService, _settings, _settingsStore, _logger, SetStatusAndAnnounce);
        _ramPanel = new RamPanel(_ramService, _settings, _settingsStore, _logger, SetStatusAndAnnounce);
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

        _settingsPanel = new SettingsSchedulerPanel(
            _settings,
            _settingsStore,
            _schedulerService,
            _logger,
            SetStatusAndAnnounce,
            onGlobalHotkeyChanged: ConfigureGlobalRamHotkey,
            getGlobalHotkeyStatus: () => _hotkeyStatus,
            onSettingsReplaced: updated => { _ = _dashboardPanel.RefreshSummaryAsync(announce: false); });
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

        // أسماء الأقسام فقط بدون أي أرقام منطوقة في NVDA؛ والاختصارات Alt+1..9 مبرمجة داخلياً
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
                _navList.SelectedIndex = idx;
                ShowSection(idx, moveFocusToContent: true, announce: true);
            }
        };

        _shortcutsHint = new Label
        {
            Text = BuildShortcutsHintText(_hotkeyStatus),
            Dock = DockStyle.Bottom,
            Height = 112,
            AccessibleName = "دليل الاختصارات"
        };

        navPanel.Controls.Add(_navList);
        navPanel.Controls.Add(navLabel);
        navPanel.Controls.Add(_shortcutsHint);

        _contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(4),
            TabIndex = 1,
            AccessibleName = "محتوى القسم النشط"
        };

        var statusStrip = new StatusStrip
        {
            RightToLeft = RightToLeft.Yes,
            AccessibleName = "شريط الحالة"
        };
        _statusLabel = new ToolStripStatusLabel("جاهز — استخدم الأسهم لتصفح الأقسام واضغط Enter أو مسافة لفتح القسم.")
        {
            Spring = true,
            TextAlign = ContentAlignment.MiddleRight
        };
        statusStrip.Items.Add(_statusLabel);

        Controls.Add(_contentHost);
        Controls.Add(navPanel);
        Controls.Add(statusStrip);

        // أيقونة الخلفية بجوار الساعة
        var trayMenu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        trayMenu.Items.Add("فتح أداة صيانة النظام", null, (_, _) => RestoreFromTray());
        _trayQuickRamMenuItem = new ToolStripMenuItem(
            BuildTrayQuickRamMenuText(_hotkeyStatus),
            null,
            async (_, _) => await RunQuickTrayRamOptimizeAsync(announceViaNvda: true));
        trayMenu.Items.Add(_trayQuickRamMenuItem);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("خروج نهائي", null, (_, _) =>
        {
            _allowRealClose = true;
            Close();
        });

        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Shield,
            Text = "أداة صيانة النظام",
            ContextMenuStrip = trayMenu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();

        // مؤقت تحديث صامت لأرقام الرام (لا يصدر أي صوت في NVDA)
        _silentRefreshTimer = new System.Windows.Forms.Timer { Interval = 5000 };
        _silentRefreshTimer.Tick += (_, _) =>
        {
            if (Visible && _activeSectionIndex == 2)
                _ramPanel.RefreshRamStatusSilently();
        };
        _silentRefreshTimer.Start();

        // مؤقت مراقبة الرام التلقائي بالخلفية كل دقيقة
        _autoRamMonitorTimer = new System.Windows.Forms.Timer { Interval = 60_000 };
        _autoRamMonitorTimer.Tick += async (_, _) => await CheckAutoRamThresholdAsync();
        _autoRamMonitorTimer.Start();

        HandleCreated += (_, _) => ConfigureGlobalRamHotkey();

        Load += async (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(initialDriverBackupFile) && File.Exists(initialDriverBackupFile))
            {
                const int driversSectionIdx = 5; // قسم «التعريفات»
                _navList.SelectedIndex = driversSectionIdx;
                ShowSection(driversSectionIdx, moveFocusToContent: true, announce: false);
                await _driversPanel.OpenRestoreFromFileAsync(initialDriverBackupFile);
            }
            else
            {
                _navList.SelectedIndex = 0;
                ShowSection(0, moveFocusToContent: false, announce: false);
                _navList.Focus();
            }

            await _storagePanel.RefreshDrivesAsync();
            _settingsPanel.RefreshHotkeyStatus();

            if (startMinimized && string.IsNullOrWhiteSpace(initialDriverBackupFile))
            {
                WindowState = FormWindowState.Minimized;
                Hide();
            }

            if (!string.IsNullOrWhiteSpace(_startupSettingsWarningAr))
            {
                SetStatusAndAnnounce(_startupSettingsWarningAr, urgent: true);
                if (startMinimized)
                {
                    _trayIcon.ShowBalloonTip(5000, "تنبيه في ملف الإعدادات", _startupSettingsWarningAr, ToolTipIcon.Warning);
                }
                else
                {
                    MessageBox.Show(this, _startupSettingsWarningAr, "تنبيه: مشكلة في قراءة ملف الإعدادات", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            else if (_hotkeyStatus is { Enabled: true, Registered: false } && !string.IsNullOrWhiteSpace(_hotkeyStatus.ErrorMessageAr))
            {
                _logger.Append("الاختصار العالمي", "تسجيل الاختصار العالمي", false, _hotkeyStatus.ErrorMessageAr);
                SetStatusAndAnnounce(_hotkeyStatus.ErrorMessageAr, urgent: true);
                if (startMinimized)
                {
                    _trayIcon.ShowBalloonTip(4500, "تعذر تسجيل الاختصار العالمي", _hotkeyStatus.ErrorMessageAr, ToolTipIcon.Warning);
                }
            }

            // البحث التلقائي الهادئ عن التحديثات عند كل دخول للأداة (يعرض نافذة التحديث فقط إذا توفر إصدار أحدث)
            if (_settings.CheckForUpdatesOnStartup)
            {
                _ = CheckStartupUpdatesAsync(startMinimized);
            }
        };

        FormClosing += (_, e) =>
        {
            if (!_allowRealClose && _settings.MinimizeToTrayOnClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                var trayTip = _hotkeyStatus is { Enabled: true, Registered: true }
                    ? $"ما زالت الأداة تعمل في الخلفية بجوار الساعة لمتابعة المجدول والاختصار العالمي {_hotkeyStatus.ConfiguredSpec.DisplayText}."
                    : "ما زالت الأداة تعمل في الخلفية بجوار الساعة لمتابعة المجدول.";
                _trayIcon.ShowBalloonTip(2500, "أداة صيانة النظام", trayTip, ToolTipIcon.Info);
            }
            else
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

                UnregisterGlobalRamHotkey();
                _silentRefreshTimer.Stop();
                _autoRamMonitorTimer.Stop();
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
        };
    }

    private async Task CheckStartupUpdatesAsync(bool startMinimized)
    {
        var result = await _aboutPanel.CheckForUpdatesSilentlyAsync();
        if (result == null || !result.Success || !result.IsUpdateAvailable || string.IsNullOrWhiteSpace(result.AssetDownloadUrl))
            return;

        if (IsDisposed || !IsHandleCreated)
            return;

        if (startMinimized || !Visible)
        {
            _trayIcon.ShowBalloonTip(3500, "تحديث جديد متاح",
                $"يتوفر الإصدار {result.LatestTag} من أداة صيانة النظام. افتح الأداة ثم «حول» لتنزيله.",
                ToolTipIcon.Info);
            return;
        }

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

    private void RequestCleanExitForUpdate()
    {
        _allowRealClose = true;
        Close();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WindowsNative.WmHotKey && m.WParam.ToInt32() == GlobalRamHotkeyId)
        {
            _ = RunQuickTrayRamOptimizeAsync(announceViaNvda: true);
            return;
        }

        base.WndProc(ref m);
    }

    private void UnregisterGlobalRamHotkey()
    {
        if (!OperatingSystem.IsWindows() || !IsHandleCreated || !_hotkeyRegistered)
            return;

        WindowsNative.UnregisterHotKey(Handle, GlobalRamHotkeyId);
        _hotkeyRegistered = false;
    }

    private GlobalHotkeyRegistrationResult ConfigureGlobalRamHotkey()
    {
        var desiredSpec = GlobalHotkeyHelper.FromSettings(_settings);

        if (!OperatingSystem.IsWindows() || !IsHandleCreated)
        {
            _hotkeyStatus = new GlobalHotkeyRegistrationResult
            {
                Enabled = _settings.GlobalRamHotkeyEnabled,
                Registered = false,
                ConfiguredSpec = desiredSpec,
                StatusSummaryAr = _settings.GlobalRamHotkeyEnabled
                    ? $"الاختصار العالمي لتقليص الرام ({desiredSpec.DisplayText}): لم يُسجَّل بعد."
                    : $"الاختصار العالمي لتقليص الرام ({desiredSpec.DisplayText}): متوقف."
            };
            UpdateHotkeyDependentUi();
            return _hotkeyStatus;
        }

        UnregisterGlobalRamHotkey();

        _hotkeyStatus = GlobalHotkeyHelper.RegisterWithConflictDetection(
            _settings.GlobalRamHotkeyEnabled,
            desiredSpec,
            (mods, vk) => WindowsNative.RegisterHotKey(Handle, GlobalRamHotkeyId, mods, vk),
            () => WindowsNative.UnregisterHotKey(Handle, GlobalRamHotkeyId));

        _hotkeyRegistered = _hotkeyStatus.Registered;
        UpdateHotkeyDependentUi();
        return _hotkeyStatus;
    }

    private void UpdateHotkeyDependentUi()
    {
        _shortcutsHint.Text = BuildShortcutsHintText(_hotkeyStatus);
        _trayQuickRamMenuItem.Text = BuildTrayQuickRamMenuText(_hotkeyStatus);
        if (_activeSectionIndex == 0 && IsHandleCreated)
        {
            _ = _dashboardPanel.RefreshSummaryAsync(announce: false);
        }
    }

    private string BuildShortcutsHintText(GlobalHotkeyRegistrationResult status)
    {
        var hotkeyLine = status switch
        {
            { Enabled: false } => "الاختصار العالمي: متوقف",
            { Registered: true } => $"{status.ConfiguredSpec.DisplayText}: تقليص الرام العالمي",
            _ => $"{status.ConfiguredSpec.DisplayText}: لم يُسجَّل (تعارض)"
        };

        return $"اختصارات سريعة:\nEnter / مسافة: فتح القسم\nF6: تبديل القائمة والمحتوى\nAlt+1..{_sections.Length}: فتح قسم مباشر\nCtrl+Shift+R: حالة الرام\n{hotkeyLine}";
    }

    private static string BuildTrayQuickRamMenuText(GlobalHotkeyRegistrationResult status)
    {
        return status is { Enabled: true, Registered: true }
            ? $"تقليص الرام السريع الآن ({status.ConfiguredSpec.DisplayText})"
            : "تقليص الرام السريع الآن";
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
        else if (index == _settingsSectionIndex)
        {
            _settingsPanel.RefreshAllViews();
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
        else if (_activeSectionIndex == _settingsSectionIndex)
        {
            _settingsPanel.RefreshAllViews();
            SetStatusAndAnnounce("تم تحديث الإعدادات والمجدول وسجل التنفيذ.", false);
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

    private void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    /// <summary>
    /// تُستدعى عند محاولة المستخدم فتح الأداة مرة أخرى بينما توجد نسخة شغالة بالفعل
    /// (سواء كانت ظاهرة أو مصغّرة في صينية النظام)، لإحضار النافذة الحالية دون تكرار الأداة.
    /// </summary>
    public void ActivateFromAnotherInstance(string? driverBackupFilePath = null)
    {
        if (IsDisposed || !IsHandleCreated)
            return;

        void BringToFrontCore()
        {
            if (IsDisposed)
                return;

            if (!Visible)
                Show();

            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;

            // كسر قفل النافذة الأمامية (Foreground Lock) في ويندوز لضمان صعود النافذة للمقدمة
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

    private async Task RunQuickTrayRamOptimizeAsync(bool announceViaNvda)
    {
        var res = await _ramService.OptimizeRamAsync(new RamCleanOptions
        {
            TrimWorkingSets = true,
            PurgeLowPriorityStandbyList = true
        }, _settings.ExcludedRamProcesses);

        var msg = $"تقليص الرام السريع لـ {res.TrimmedProcessCount} برنامج — الاستهلاك الفوري: من {ByteSizeFormatter.Format(res.BeforeUsedBytes)} إلى {ByteSizeFormatter.Format(res.AfterUsedBytes)} (أثر مؤقت).";
        bool ok = res.WarningsAr.Count == 0;
        if (!ok)
        {
            msg += $" | تنبيه: {string.Join("؛ ", res.WarningsAr)}";
        }
        _logger.Append("الاختصار العالمي", "تقليص الرام السريع", ok, msg);

        if (Visible)
        {
            if (_activeSectionIndex == 0) await _dashboardPanel.RefreshSummaryAsync(announce: false);
            else if (_activeSectionIndex == 2) _ramPanel.RefreshRamStatusSilently();
        }
        else
        {
            _trayIcon.ShowBalloonTip(2500, "أداة صيانة النظام", msg, ok ? ToolTipIcon.Info : ToolTipIcon.Warning);
        }

        if (announceViaNvda)
        {
            SetStatusAndAnnounce(msg, urgent: !ok);
        }
    }

    private async Task CheckAutoRamThresholdAsync()
    {
        if (!_settings.AutoRamOptimizeEnabled)
            return;

        if ((DateTime.UtcNow - _lastAutoRamRunUtc).TotalMinutes < Math.Max(5, _settings.AutoRamCooldownMinutes))
            return;

        var status = _ramService.GetRamStatus();
        if (status.UsagePercent < _settings.AutoRamThresholdPercent)
            return;

        _lastAutoRamRunUtc = DateTime.UtcNow;
        var res = await _ramService.OptimizeRamAsync(new RamCleanOptions
        {
            TrimWorkingSets = true,
            PurgeLowPriorityStandbyList = true
        }, _settings.ExcludedRamProcesses);

        var msg = $"تقليص تلقائي للرام بعد تجاوز {status.UsagePercent:0.0}% ({res.TrimmedProcessCount} برنامج): من {ByteSizeFormatter.Format(res.BeforeUsedBytes)} إلى {ByteSizeFormatter.Format(res.AfterUsedBytes)} (أثر مؤقت).";
        bool ok = res.WarningsAr.Count == 0;
        if (!ok)
        {
            msg += $" | تنبيه: {string.Join("؛ ", res.WarningsAr)}";
        }
        _logger.Append("المراقب التلقائي للرام", "تقليص تلقائي للرام", ok, msg);

        if (_settings.AutoRamNotifyViaScreenReader)
        {
            SetStatusAndAnnounce(msg, urgent: !ok);
        }
    }
}
