using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Controls;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App;

public sealed class MainForm : Form
{
    private readonly SettingsStore _settingsStore;
    private readonly AppSettings _settings;
    private readonly ExecutionLogger _logger;
    private readonly StorageService _storageService;
    private readonly RamService _ramService;
    private readonly BloatwareService _bloatwareService;
    private readonly SchedulerService _schedulerService;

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
    private readonly SettingsSchedulerPanel _settingsPanel;
    private readonly UserControl[] _sections;

    private DateTime _lastAutoRamRunUtc = DateTime.MinValue;
    private bool _allowRealClose;
    private bool _bloatwareLoadedOnce;
    private int _activeSectionIndex = -1;

    public MainForm(
        SettingsStore settingsStore,
        AppSettings settings,
        ExecutionLogger logger,
        StorageService storageService,
        RamService ramService,
        BloatwareService bloatwareService,
        SchedulerService schedulerService,
        bool startMinimized = false)
    {
        _settingsStore = settingsStore;
        _settings = settings;
        _logger = logger;
        _storageService = storageService;
        _ramService = ramService;
        _bloatwareService = bloatwareService;
        _schedulerService = schedulerService;

        NvdaHelper.ApplyRtlDefaults(this);
        Text = "أداة صيانة النظام — متوافقة مع قارئ الشاشة NVDA";
        AccessibleName = "أداة صيانة النظام";
        Width = 1140;
        Height = 720;
        MinimumSize = new Size(920, 600);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;

        // بناء الأقسام الخمسة
        _dashboardPanel = new DashboardPanel(_ramService, _storageService, _settings, SetStatusAndAnnounce, SwitchSection);
        _storagePanel = new StoragePanel(_storageService, _settings, _settingsStore, _logger, SetStatusAndAnnounce);
        _ramPanel = new RamPanel(_ramService, _settings, _settingsStore, _logger, SetStatusAndAnnounce);
        _bloatwarePanel = new BloatwarePanel(_bloatwareService, _settings, _settingsStore, _logger, SetStatusAndAnnounce);
        _settingsPanel = new SettingsSchedulerPanel(_settings, _settingsStore, _schedulerService, _logger, SetStatusAndAnnounce);

        _sections = [_dashboardPanel, _storagePanel, _ramPanel, _bloatwarePanel, _settingsPanel];

        // القائمة الجانبية: عند تفعيل RightToLeftLayout=true في WinForms يُعكس الإحداثي الأفقي،
        // لذلك DockStyle.Left يضع القائمة فعلياً على يمين الشاشة.
        var navPanel = new Panel
        {
            Dock = DockStyle.Left,
            Width = 235,
            Padding = new Padding(8),
            TabIndex = 0,
            AccessibleName = "قائمة التنقل الرئيسية"
        };

        var navLabel = new Label
        {
            Text = "الأقسام (Alt+1 إلى Alt+5)",
            Dock = DockStyle.Top,
            Height = 28,
            Font = new Font(NvdaHelper.DefaultUiFont, FontStyle.Bold)
        };

        _navList = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            ItemHeight = 36,
            AccessibleName = "قائمة أقسام أداة صيانة النظام",
            AccessibleDescription = "تصفح الأقسام بالأسهم، واضغط Enter أو مسافة لفتح القسم المحدد، أو استخدم Alt+1 حتى Alt+5"
        };
        _navList.Items.AddRange(
        [
            "1. لوحة المعلومات (Alt+1)",
            "2. تنظيم وتحسين التخزين (Alt+2)",
            "3. إدارة وتحسين الرام (Alt+3)",
            "4. تطبيقات وخدمات ويندوز (Alt+4)",
            "5. الإعدادات والمجدول (Alt+5)"
        ]);
        // لا ينتقل التطبيق عند التحرك بالأسهم داخل القائمة؛ ينتقل فقط عند Enter أو مسافة أو النقر بالفأرة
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
            Text = "اختصارات NVDA:\nEnter / مسافة: فتح القسم\nF6: تبديل القائمة والمحتوى\nCtrl+Shift+R: حالة الرام\nCtrl+Shift+S: حالة الأقراص",
            Dock = DockStyle.Bottom,
            Height = 96,
            AccessibleName = "اختصارات لوحة المفاتيح"
        };

        navPanel.Controls.Add(_navList);
        navPanel.Controls.Add(navLabel);
        navPanel.Controls.Add(shortcutsHint);

        _contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(4),
            TabIndex = 1,
            AccessibleName = "منطقة محتوى القسم النشط"
        };

        // شريط الحالة السفلي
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

        // علبة النظام (System Tray)
        var trayMenu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        trayMenu.Items.Add("فتح أداة صيانة النظام", null, (_, _) => RestoreFromTray());
        trayMenu.Items.Add("تحسين الرام السريع الآن", null, async (_, _) => await RunQuickTrayRamOptimizeAsync());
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

        // مؤقت تحديث صامت لأرقام الرام (لا يصدر أي صوت في NVDA!)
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
        };

        FormClosing += (_, e) =>
        {
            if (!_allowRealClose && _settings.MinimizeToTrayOnClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                _trayIcon.ShowBalloonTip(2500, "أداة صيانة النظام",
                    "ما زالت الأداة تعمل في علبة النظام لمتابعة المهام المجدولة. انقر بالزر الأيمن على الأيقونة للخروج النهائي.",
                    ToolTipIcon.Info);
            }
            else
            {
                _silentRefreshTimer.Stop();
                _autoRamMonitorTimer.Stop();
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
        };
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Alt | Keys.D1)) { SwitchSection(0); return true; }
        if (keyData == (Keys.Alt | Keys.D2)) { SwitchSection(1); return true; }
        if (keyData == (Keys.Alt | Keys.D3)) { SwitchSection(2); return true; }
        if (keyData == (Keys.Alt | Keys.D4)) { SwitchSection(3); return true; }
        if (keyData == (Keys.Alt | Keys.D5)) { SwitchSection(4); return true; }

        if (keyData == Keys.F6)
        {
            if (_navList.Focused && _activeSectionIndex >= 0)
            {
                var active = _sections[_activeSectionIndex];
                active.Focus();
                active.SelectNextControl(active, forward: true, tabStopOnly: true, nested: true, wrap: true);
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
        _contentHost.SuspendLayout();
        _contentHost.Controls.Clear();
        _contentHost.Controls.Add(target);
        _contentHost.ResumeLayout();

        if (moveFocusToContent)
        {
            target.Focus();
            target.SelectNextControl(target, forward: true, tabStopOnly: true, nested: true, wrap: true);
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
        else if (index == 3 && !_bloatwareLoadedOnce)
        {
            _bloatwareLoadedOnce = true;
            await _bloatwarePanel.RefreshAllAsync();
        }
        else if (index == 4)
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
                SetStatusAndAnnounce("تم تحديث قوائم التطبيقات والخدمات.", false);
                break;
            case 4:
                _settingsPanel.RefreshAllViews();
                SetStatusAndAnnounce("تم تحديث الإعدادات والمجدول وسجل التنفيذ.", false);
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

    private async Task RunQuickTrayRamOptimizeAsync()
    {
        var res = await _ramService.OptimizeRamAsync(new RamCleanOptions
        {
            TrimWorkingSets = true,
            PurgeLowPriorityStandbyList = true
        }, _settings.ExcludedRamProcesses);

        var msg = $"تحسين الرام السريع: تم تحرير {ByteSizeFormatter.Format(res.FreedBytes)}.";
        _logger.Append("علبة النظام", "تحسين الرام السريع", true, msg);
        _trayIcon.ShowBalloonTip(2500, "أداة صيانة النظام", msg, ToolTipIcon.Info);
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
