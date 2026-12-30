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

    private readonly ListBox _navList;
    private readonly Panel _contentHost;
    private readonly ToolStripStatusLabel _statusLabel;
    private readonly NotifyIcon _trayIcon;
    private readonly System.Windows.Forms.Timer _silentRefreshTimer;
    private readonly System.Windows.Forms.Timer _autoRamMonitorTimer;

    private readonly DashboardPanel _dashboardPanel;
    private readonly StoragePanel _storagePanel;
    private readonly RamPanel _ramPanel;
    private readonly BloatwarePanel _bloatwarePanel;
    private readonly SystemHealthPanel _systemHealthPanel;
    private readonly SettingsSchedulerPanel _settingsPanel;
    private readonly AboutPanel _aboutPanel;
    private readonly UserControl[] _sections;

    private DateTime _lastAutoRamRunUtc = DateTime.MinValue;
    private bool _allowRealClose;
    private bool _hotkeyRegistered;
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
        bool startMinimized = false)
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

        NvdaHelper.ApplyRtlDefaults(this);
        Text = "أداة صيانة النظام";
        AccessibleName = "أداة صيانة النظام";
        Width = 1160;
        Height = 740;
        MinimumSize = new Size(940, 620);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        // بناء الأقسام السبعة الرئيسية
        _dashboardPanel = new DashboardPanel(_ramService, _storageService, _maintenanceService, _logger, _settings, SetStatusAndAnnounce);
        _storagePanel = new StoragePanel(_storageService, _settings, _settingsStore, _logger, SetStatusAndAnnounce);
        _ramPanel = new RamPanel(_ramService, _settings, _settingsStore, _logger, SetStatusAndAnnounce);
        _bloatwarePanel = new BloatwarePanel(_bloatwareService, _win32AppsService, _startupService, _restorePointService, _settings, _settingsStore, _logger, SetStatusAndAnnounce);
        _systemHealthPanel = new SystemHealthPanel(_maintenanceService, _healthService, _restorePointService, _logger, SetStatusAndAnnounce);
        _settingsPanel = new SettingsSchedulerPanel(
            _settings,
            _settingsStore,
            _schedulerService,
            _logger,
            SetStatusAndAnnounce,
            onGlobalHotkeyChanged: ConfigureGlobalRamHotkey,
            onSettingsReplaced: updated => { _ = _dashboardPanel.RefreshSummaryAsync(announce: false); });
        _aboutPanel = new AboutPanel(_updateService, _logger, SetStatusAndAnnounce, RequestCleanExitForUpdate);

        _sections = [_dashboardPanel, _storagePanel, _ramPanel, _bloatwarePanel, _systemHealthPanel, _settingsPanel, _aboutPanel];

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

        // أسماء الأقسام فقط بدون أي أرقام منطوقة في NVDA؛ والاختصارات Alt+1 إلى Alt+7 مبرمجة داخلياً
        _navList = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            ItemHeight = 36,
            AccessibleName = "الأقسام الرئيسية",
            AccessibleDescription = "تصفح الأقسام بالأسهم، واضغط Enter أو مسافة لفتح القسم المحدد"
        };
        _navList.Items.AddRange(
        [
            "المعلومات",
            "التخزين",
            "الرام",
            "البرامج والخدمات",
            "النظام",
            "الإعدادات",
            "حول"
        ]);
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

        var shortcutsHint = new Label
        {
            Text = "اختصارات سريعة:\nEnter / مسافة: فتح القسم\nF6: تبديل القائمة والمحتوى\nAlt+1..7: فتح قسم مباشر\nCtrl+Shift+R: حالة الرام\nCtrl+Alt+M: تنظيف الرام السريع",
            Dock = DockStyle.Bottom,
            Height = 112,
            AccessibleName = "دليل الاختصارات"
        };

        navPanel.Controls.Add(_navList);
        navPanel.Controls.Add(navLabel);
        navPanel.Controls.Add(shortcutsHint);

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
        trayMenu.Items.Add("تحسين الرام السريع الآن (Ctrl+Alt+M)", null, async (_, _) => await RunQuickTrayRamOptimizeAsync(announceViaNvda: true));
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

        HandleCreated += (_, _) => ConfigureGlobalRamHotkey(_settings.GlobalRamHotkeyEnabled);

        Load += async (_, _) =>
        {
            _navList.SelectedIndex = 0;
            ShowSection(0, moveFocusToContent: false, announce: false);
            _navList.Focus();
            await _storagePanel.RefreshDrivesAsync();

            if (startMinimized)
            {
                WindowState = FormWindowState.Minimized;
                Hide();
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
                _trayIcon.ShowBalloonTip(2500, "أداة صيانة النظام",
                    "ما زالت الأداة تعمل في الخلفية بجوار الساعة لمتابعة المجدول والاختصار السريع Ctrl+Alt+M.",
                    ToolTipIcon.Info);
            }
            else
            {
                ConfigureGlobalRamHotkey(false);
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
            _navList.SelectedIndex = 6;
            ShowSection(6, moveFocusToContent: false, announce: false);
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

    private void ConfigureGlobalRamHotkey(bool enable)
    {
        if (!OperatingSystem.IsWindows() || !IsHandleCreated)
            return;

        if (_hotkeyRegistered)
        {
            WindowsNative.UnregisterHotKey(Handle, GlobalRamHotkeyId);
            _hotkeyRegistered = false;
        }

        if (enable)
        {
            _hotkeyRegistered = WindowsNative.RegisterHotKey(
                Handle,
                GlobalRamHotkeyId,
                WindowsNative.ModControl | WindowsNative.ModAlt | WindowsNative.ModNoRepeat,
                (uint)Keys.M);
        }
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
        else if (index == 5)
        {
            _settingsPanel.RefreshAllViews();
        }
    }

    private async Task RefreshActiveSectionAsync()
    {
        switch (_activeSectionIndex)
        {
            case 0:
                await _dashboardPanel.RefreshSummaryAsync(announce: true);
                break;
            case 1:
                await _storagePanel.RefreshDrivesAsync();
                SetStatusAndAnnounce("تم تحديث قائمة الأقراص في قسم التخزين.", false);
                break;
            case 2:
                _ramPanel.RefreshRamAndProcesses(announce: true);
                break;
            case 3:
                await _bloatwarePanel.RefreshAllAsync();
                SetStatusAndAnnounce("تم تحديث قوائم البرامج والخدمات وبدء التشغيل.", false);
                break;
            case 4:
                await _systemHealthPanel.RefreshAllAsync();
                SetStatusAndAnnounce("تم تحديث فحص صحة الجهاز والطاقة ونقاط الاستعادة.", false);
                break;
            case 5:
                _settingsPanel.RefreshAllViews();
                SetStatusAndAnnounce("تم تحديث الإعدادات والمجدول وسجل التنفيذ.", false);
                break;
            case 6:
                await _aboutPanel.CheckForUpdatesAsync(silentIfUpToDate: false);
                break;
        }
    }

    private async Task AnnounceStorageVoiceAsync()
    {
        var summary = await _dashboardPanel.BuildStorageVoiceSummaryAsync();
        SetStatusAndAnnounce(summary, urgent: false);
    }

    private void SetStatusAndAnnounce(string message, bool urgent)
    {
        void Update()
        {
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

    private async Task RunQuickTrayRamOptimizeAsync(bool announceViaNvda)
    {
        var res = await _ramService.OptimizeRamAsync(new RamCleanOptions
        {
            TrimWorkingSets = true,
            PurgeLowPriorityStandbyList = true
        }, _settings.ExcludedRamProcesses);

        var msg = $"تنظيف الرام السريع: تم تحرير {ByteSizeFormatter.Format(res.FreedBytes)} من {res.TrimmedProcessCount} برنامج.";
        _logger.Append("الاختصار السريع", "تحسين الرام السريع", true, msg);

        if (Visible)
        {
            if (_activeSectionIndex == 0) await _dashboardPanel.RefreshSummaryAsync(announce: false);
            else if (_activeSectionIndex == 2) _ramPanel.RefreshRamStatusSilently();
        }
        else
        {
            _trayIcon.ShowBalloonTip(2500, "أداة صيانة النظام", msg, ToolTipIcon.Info);
        }

        if (announceViaNvda)
        {
            SetStatusAndAnnounce(msg, urgent: false);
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

        var msg = $"تحسين تلقائي للرام بعد تجاوز {status.UsagePercent:0.0}%: تم تحرير {ByteSizeFormatter.Format(res.FreedBytes)}.";
        _logger.Append("المراقب التلقائي للرام", "تحسين تلقائي للرام", true, msg);

        if (_settings.AutoRamNotifyViaScreenReader)
        {
            SetStatusAndAnnounce(msg, urgent: false);
        }
    }
}
