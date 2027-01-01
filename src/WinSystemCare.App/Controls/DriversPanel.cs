using System.Text;
using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

/// <summary>
/// قسم إدارة التعريفات الشامل:
/// 1. البحث عن تحديثات التعريفات فقط (الأساسية والاختيارية) عبر Windows Update وتثبيتها بالخلفية داخل الأداة.
/// 2. اختيار التعريفات المثبّتة على الجهاز ونسخها احتياطياً في ملف واحد مضغوط ومشفّر (.wscdrv) بالتشفير الآلي أو بكلمة مرور مخصصة.
/// 3. استعادة التعريفات (الكل أو المحدد فقط) من ملف .wscdrv أو مجلد عادي مع نقطة استعادة وتحذيرات الصوت والشاشة.
/// </summary>
public sealed class DriversPanel : UserControl, INavigableSection
{
    private const string WuSearchIdleText = "البحث عن تحديثات التعريفات";
    private const string WuSearchBusyText = "يتم الآن البحث عن تحديثات. يرجى الانتظار";

    private readonly DriverManagementService _driverService;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;

    private readonly SettingsHubPanel _hub;

    // عناصر صفحة تحديثات Windows Update (التعريفات فقط)
    private ListView _wuList = null!;
    private ProgressBar _wuProgressBar = null!;
    private Label _wuStatusLabel = null!;
    private Button _wuSearchBtn = null!;
    private Button _wuInstallBtn = null!;
    private Button _wuSelectAllBtn = null!;
    private Button _wuClearSelBtn = null!;
    private Button _wuCancelBtn = null!;
    private List<WindowsUpdateDriverItem> _lastWuDrivers = [];
    private bool _isSearchingWu;

    // عناصر صفحة النسخ الاحتياطي (.wscdrv) مع قائمة اختيار التعريفات
    private ListView _backupDriversList = null!;
    private Button _backupLoadListBtn = null!;
    private Button _backupSelectAllBtn = null!;
    private Button _backupClearSelBtn = null!;
    private TextBox _backupPathBox = null!;
    private RadioButton _autoEncryptRadio = null!;
    private RadioButton _customPwdRadio = null!;
    private TextBox _backupPwd1Box = null!;
    private TextBox _backupPwd2Box = null!;
    private Label _backupPwdWarnLabel = null!;
    private ProgressBar _backupProgressBar = null!;
    private Label _backupStatusLabel = null!;
    private Button _startBackupBtn = null!;
    private Button _cancelBackupBtn = null!;
    private List<DriverBackupEntry> _installedDrivers = [];
    private bool _installedDriversLoaded;

    // عناصر صفحة الاستعادة
    private TextBox _restoreInfoBox = null!;
    private ListView _restoreDriversList = null!;
    private ProgressBar _restoreProgressBar = null!;
    private Label _restoreStatusLabel = null!;
    private Button _restoreOpenArchiveBtn = null!;
    private Button _restoreOpenFolderBtn = null!;
    private Button _restoreSelectAllBtn = null!;
    private Button _restoreClearSelBtn = null!;
    private Button _restoreStartBtn = null!;
    private Button _restoreCancelBtn = null!;

    private string? _loadedRestorePath;
    private bool _loadedRestoreIsArchive;
    private DriverBackupManifest? _loadedRestoreManifest;

    private CancellationTokenSource? _activeCts;
    private bool _isBusy;

    public bool CanGoBack => _hub.CanGoBack;
    public bool IsBusy => _isBusy;

    /// <summary>
    /// يحذّر المستخدم إذا حاول إغلاق البرنامج أثناء تثبيت أو استعادة أو نسخ التعريفات.
    /// </summary>
    public bool ConfirmCloseIfBusy(IWin32Window owner)
    {
        if (!_isBusy)
            return true;

        bool abortAndClose = SafetyConfirmDialog.Confirm(
            owner,
            "عملية تعريفات جارية حالياً",
            "توجد عملية تعريفات جارية حالياً (بحث أو تثبيت أو نسخ احتياطي أو استعادة).\r\n" +
            "إغلاق البرنامج الآن سيوقف العملية الجارية.\r\n\r\n" +
            "اضغط «إلغاء (الآمن)» للبقاء حتى تكتمل العملية، أو «نعم، إيقاف العملية والإغلاق» للمتابعة.",
            "نعم، إيقاف العملية والإغلاق");

        if (abortAndClose)
        {
            _activeCts?.Cancel();
            return true;
        }

        return false;
    }

    public Task RefreshOnF5Async()
    {
        if (_isBusy)
            return Task.CompletedTask;

        return LoadInstalledDriversAsync(forceReload: true);
    }

    public DriversPanel(
        DriverManagementService driverService,
        ExecutionLogger logger,
        Action<string, bool> statusCallback)
    {
        _driverService = driverService;
        _logger = logger;
        _statusCallback = statusCallback;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "التعريفات";

        _hub = new SettingsHubPanel(
            "التعريفات",
            "تحديث تعريفات الجهاز فقط عبر Windows Update في الخلفية، أو اختيار التعريفات ونسخها احتياطياً في ملف واحد محمي (.wscdrv) واستعادتها بأمان.");

        _hub.AddSubPage(
            "تحديثات التعريفات (Windows Update)",
            "البحث عن تحديثات التعريفات فقط (الأساسية والاختيارية دون تحديثات نظام ويندوز) وتنزيلها وتثبيتها بالخلفية مع نسبة التقدم وإعلانات NVDA.",
            BuildWindowsUpdateDriversPage());

        _hub.AddSubPage(
            "نسخ احتياطي لتعريفات الجهاز",
            "اختيار التعريفات المثبّتة التي تريد تصديرها وحفظها في ملف واحد مضغوط ومشفّر (.wscdrv) محمي من مضادات الفيروسات (بالتشفير الآلي أو بكلمة مرور مخصصة).",
            BuildBackupPage(),
            onOpenedAsync: EnsureInstalledDriversLoadedAsync);

        _hub.AddSubPage(
            "استعادة التعريفات من نسخة احتياطية",
            "فتح ملف نسخة احتياطية محمية (.wscdrv) أو مجلد تعريفات عادي، معاينة التعريفات بداخله، واستعادة الكل أو التعريفات المحددة فقط.",
            BuildRestorePage());

        Controls.Add(_hub);
    }

    public bool TryGoBack() => _hub.TryGoBack();
    public void ResetToHub() => _hub.ResetToHub();
    public void FocusPrimaryControl() => _hub.FocusPrimaryControl();

    /// <summary>
    /// يفتح صفحة استعادة التعريفات مباشرة ويحمّل ملف .wscdrv الممرّر من مستكشف الملفات.
    /// </summary>
    public async Task OpenRestoreFromFileAsync(string archivePath)
    {
        if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
            return;

        await _hub.OpenPageAsync(2); // صفحة «استعادة التعريفات من نسخة احتياطية»
        LoadRestoreSource(archivePath, isArchive: true);
        if (_restoreDriversList.Items.Count > 0)
        {
            _restoreDriversList.Items[0].Selected = true;
            _restoreDriversList.Items[0].Focused = true;
            _restoreDriversList.Focus();
        }
    }

    // ==================== 1. صفحة تحديثات التعريفات (Windows Update) ====================

    private Control BuildWindowsUpdateDriversPage()
    {
        var panel = new Panel { Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // شريط البحث والتحديد أعلى القائمة
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // القائمة
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); // الحالة
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24)); // شريط التقدم
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // أزرار التثبيت والإلغاء

        // شريط علوي أعلى القائمة: البحث + تحديد الكل + إلغاء التحديد
        var topToolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 6)
        };

        _wuSearchBtn = NvdaHelper.CreateAccessibleButton(
            WuSearchIdleText,
            "البحث عبر Windows Update عن تحديثات التعريفات فقط (الأساسية والاختيارية دون تحديثات النظام)",
            async (_, _) =>
            {
                if (_isBusy || _isSearchingWu)
                    return; // أثناء البحث لا ينفذ الضغط أي شيء
                await SearchWindowsUpdateDriversAsync();
            },
            270);

        _wuSelectAllBtn = NvdaHelper.CreateAccessibleButton(
            "تحديد الكل",
            "تحديد جميع التعريفات الظاهرة في القائمة",
            (_, _) => SetAllChecks(_wuList, true),
            110);

        _wuClearSelBtn = NvdaHelper.CreateAccessibleButton(
            "إلغاء التحديد",
            "إلغاء تحديد جميع التعريفات في القائمة",
            (_, _) => SetAllChecks(_wuList, false),
            115);

        topToolbar.Controls.AddRange([_wuSearchBtn, _wuSelectAllBtn, _wuClearSelBtn]);

        _wuList = NvdaHelper.CreateAccessibleListView(
            "قائمة تحديثات التعريفات المتوفرة من Windows Update",
            "استخدم مسافة لتحديد أو إلغاء تحديد التعريفات التي تريد تنزيلها وتثبيتها بالخلفية");
        _wuList.CheckBoxes = true;
        _wuList.Columns.Add("اسم التعريف", 340);
        _wuList.Columns.Add("الفئة", 120);
        _wuList.Columns.Add("الشركة المصنّعة", 145);
        _wuList.Columns.Add("التاريخ", 95);
        _wuList.Columns.Add("الحجم", 85);
        _wuList.Columns.Add("النوع", 95);

        _wuStatusLabel = new Label
        {
            Text = "اضغط «البحث عن تحديثات التعريفات» بالأعلى لفحص التعريفات المتوفرة لجهازك (التعريفات فقط دون تحديثات النظام).",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "حالة فحص وتثبيت التعريفات"
        };

        _wuProgressBar = new ProgressBar
        {
            Dock = DockStyle.Fill,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            AccessibleName = "شريط تقدم فحص أو تثبيت التعريفات"
        };

        var bottomRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0)
        };

        _wuInstallBtn = NvdaHelper.CreateAccessibleButton(
            "تنزيل وتثبيت المحدد",
            "تنزيل وتثبيت التعريفات المحددة فقط بالخلفية دون مغادرة الأداة",
            async (_, _) => await InstallSelectedWindowsUpdateDriversAsync(),
            185);
        _wuInstallBtn.Enabled = false;

        _wuCancelBtn = NvdaHelper.CreateAccessibleButton(
            "إلغاء العملية",
            "إيقاف عملية البحث أو التثبيت الجارية",
            (_, _) => _activeCts?.Cancel(),
            125);
        _wuCancelBtn.Enabled = false;

        bottomRow.Controls.AddRange([_wuInstallBtn, _wuCancelBtn]);

        layout.Controls.Add(topToolbar, 0, 0);
        layout.Controls.Add(_wuList, 0, 1);
        layout.Controls.Add(_wuStatusLabel, 0, 2);
        layout.Controls.Add(_wuProgressBar, 0, 3);
        layout.Controls.Add(bottomRow, 0, 4);

        panel.Controls.Add(layout);
        return panel;
    }

    private async Task SearchWindowsUpdateDriversAsync()
    {
        if (_isBusy || _isSearchingWu) return;
        _isSearchingWu = true;
        _wuSearchBtn.Text = WuSearchBusyText;
        _wuSearchBtn.AccessibleName = WuSearchBusyText;
        SetBusy(true, cancelButton: _wuCancelBtn, keepWuSearchFocusable: true);
        _wuProgressBar.Style = ProgressBarStyle.Marquee;
        _wuStatusLabel.Text = "يتم الآن البحث عن تحديثات التعريفات فقط عبر Windows Update (15–45 ثانية). يرجى الانتظار...";
        _statusCallback(_wuStatusLabel.Text, false);

        try
        {
            var progress = new Progress<DriverOperationProgress>(p =>
            {
                if (IsDisposed) return;
                _wuStatusLabel.Text = p.StageAr;
                _statusCallback(p.StageAr, false);
            });

            var res = await _driverService.SearchWindowsUpdateDriversAsync(progress, _activeCts!.Token);
            _wuProgressBar.Style = ProgressBarStyle.Blocks;
            _wuProgressBar.Value = res.Success ? 100 : 0;
            _wuStatusLabel.Text = res.MessageAr;
            _logger.Append("التعريفات", "البحث عن تحديثات التعريفات (Windows Update)", res.Success, res.MessageAr);
            _statusCallback(res.MessageAr, !res.Success);

            _lastWuDrivers = res.Drivers;
            PopulateWuList();
        }
        finally
        {
            _isSearchingWu = false;
            _wuSearchBtn.Text = WuSearchIdleText;
            _wuSearchBtn.AccessibleName = WuSearchIdleText;
            _wuProgressBar.Style = ProgressBarStyle.Blocks;
            SetBusy(false, cancelButton: _wuCancelBtn);
            _wuInstallBtn.Enabled = _lastWuDrivers.Count > 0;
        }
    }

    private void PopulateWuList()
    {
        _wuList.BeginUpdate();
        _wuList.Items.Clear();
        foreach (var d in _lastWuDrivers)
        {
            var item = new ListViewItem(d.Title) { Checked = !d.IsOptional, Tag = d };
            item.SubItems.Add(string.IsNullOrWhiteSpace(d.DriverClass) ? "عام" : d.DriverClass);
            item.SubItems.Add(string.IsNullOrWhiteSpace(d.Manufacturer) ? "—" : d.Manufacturer);
            item.SubItems.Add(string.IsNullOrWhiteSpace(d.DriverVerDate) ? "—" : d.DriverVerDate);
            item.SubItems.Add(d.MaxDownloadSizeBytes > 0 ? ByteSizeFormatter.Format(d.MaxDownloadSizeBytes) : "—");
            item.SubItems.Add(d.IsOptional ? "اختياري" : "موصى به");
            _wuList.Items.Add(item);
        }
        _wuList.EndUpdate();
        _wuInstallBtn.Enabled = _lastWuDrivers.Count > 0 && !_isBusy;
    }

    private async Task InstallSelectedWindowsUpdateDriversAsync()
    {
        if (_isBusy) return;

        var selected = _wuList.CheckedItems
            .Cast<ListViewItem>()
            .Select(i => i.Tag as WindowsUpdateDriverItem)
            .Where(d => d != null)
            .Cast<WindowsUpdateDriverItem>()
            .ToList();

        if (selected.Count == 0)
        {
            _statusCallback("يرجى تحديد تعريف واحد على الأقل من القائمة قبل الضغط على «تنزيل وتثبيت المحدد».", true);
            MessageBox.Show(this, "يرجى تحديد تعريف واحد على الأقل من القائمة أولاً.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var warnSb = new StringBuilder();
        warnSb.AppendLine($"سيتم الآن تنزيل وتثبيت {selected.Count} تعريف فقط عبر Windows Update في الخلفية (دون تثبيت تحديثات نظام ويندوز):");
        warnSb.AppendLine();
        foreach (var d in selected.Take(12))
            warnSb.AppendLine($"• {d.Title}");
        if (selected.Count > 12)
            warnSb.AppendLine($"... و{selected.Count - 12} تعريفات أخرى.");

        if (selected.Any(d => d.IsSensitiveAudioOrDisplay))
        {
            warnSb.AppendLine();
            warnSb.AppendLine("تحذير هام لمستخدمي قارئ الشاشة (NVDA): القائمة المحددة تحتوي على تعريف صوت أو شاشة؛ قد ينقطع الصوت أو تومض الشاشة لحظياً أثناء التثبيت ثم يعود.");
        }

        var confirm = SafetyConfirmDialog.ConfirmWithOptions(
            this,
            "تأكيد تنزيل وتثبيت التعريفات",
            warnSb.ToString(),
            "نعم، تنزيل وتثبيت المحدد",
            new SafetyDialogOption("restore_point", "إنشاء نقطة استعادة للنظام قبل تثبيت التعريفات (موصى به)", DefaultChecked: true));

        if (!confirm.Confirmed)
            return;

        SetBusy(true, cancelButton: _wuCancelBtn);
        _wuProgressBar.Style = ProgressBarStyle.Blocks;
        _wuProgressBar.Value = 2;

        try
        {
            if (confirm.GetOption("restore_point", fallback: true))
            {
                _wuStatusLabel.Text = "جاري إنشاء نقطة استعادة للنظام قبل تثبيت التعريفات...";
                _statusCallback(_wuStatusLabel.Text, false);
                await ProcessRunner.RunPowerShellAsync(
                    "try { Checkpoint-Computer -Description 'WinSystemCare Driver Update' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction SilentlyContinue } catch {}",
                    _activeCts!.Token,
                    timeoutMs: 60_000);
            }

            var progress = new Progress<DriverOperationProgress>(p =>
            {
                if (IsDisposed) return;
                _wuStatusLabel.Text = p.StageAr;
                if (p.Percent >= 0)
                    _wuProgressBar.Value = Math.Clamp(p.Percent, 0, 100);
                _statusCallback(p.StageAr, false);
            });

            var ids = selected.Select(s => s.UpdateId).ToList();
            var res = await _driverService.DownloadAndInstallWindowsUpdateDriversAsync(ids, progress, _activeCts!.Token);

            _wuProgressBar.Value = res.Success ? 100 : 0;
            _wuStatusLabel.Text = res.MessageAr;
            _logger.Append("التعريفات", "تثبيت تعريفات Windows Update", res.Success, res.MessageAr);
            _statusCallback(res.MessageAr, !res.Success);

            if (res.InstalledCount > 0 && res.FailedCount == 0)
            {
                var installedIdSet = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
                _lastWuDrivers.RemoveAll(d => installedIdSet.Contains(d.UpdateId));
                PopulateWuList();
            }

            var report = new StringBuilder(res.MessageAr);
            if (res.Details.Count > 0)
            {
                report.AppendLine();
                report.AppendLine();
                foreach (var line in res.Details)
                    report.AppendLine(line);
            }

            MessageBox.Show(
                this,
                report.ToString(),
                res.Success ? "اكتمل تثبيت التعريفات" : "نتيجة تثبيت التعريفات",
                MessageBoxButtons.OK,
                res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        finally
        {
            SetBusy(false, cancelButton: _wuCancelBtn);
            _wuInstallBtn.Enabled = _lastWuDrivers.Count > 0;
        }
    }

    // ==================== 2. صفحة نسخ التعريفات احتياطياً (.wscdrv) مع اختيار التعريفات ====================

    private Control BuildBackupPage()
    {
        var panel = new Panel { Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // شريط تحميل القائمة والتحديد أعلى القائمة
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // قائمة تعريفات الجهاز للاختيار
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 66)); // مسار الحفظ
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 178)); // خيارات التشفير
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24)); // الحالة
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22)); // شريط التقدم
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // أزرار بدء النسخ والإلغاء

        // شريط علوي أعلى قائمة التعريفات المثبّتة
        var topToolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 6)
        };
        _backupLoadListBtn = NvdaHelper.CreateAccessibleButton(
            "تحديث قائمة التعريفات المثبّتة",
            "قراءة جميع تعريفات الطرف الثالث المثبّتة على جهازك لتحديد ما تريد نسخه احتياطياً",
            async (_, _) => await LoadInstalledDriversAsync(forceReload: true),
            215);
        _backupSelectAllBtn = NvdaHelper.CreateAccessibleButton(
            "تحديد الكل",
            "تحديد جميع تعريفات الجهاز للنسخ الاحتياطي",
            (_, _) => SetAllChecks(_backupDriversList, true),
            105);
        _backupClearSelBtn = NvdaHelper.CreateAccessibleButton(
            "إلغاء التحديد",
            "إلغاء تحديد جميع التعريفات لاختيار تعريفات محددة فقط",
            (_, _) => SetAllChecks(_backupDriversList, false),
            115);
        topToolbar.Controls.AddRange([_backupLoadListBtn, _backupSelectAllBtn, _backupClearSelBtn]);

        // قائمة التعريفات المثبّتة القابلة للاختيار
        _backupDriversList = NvdaHelper.CreateAccessibleListView(
            "قائمة تعريفات الجهاز المثبّتة للنسخ الاحتياطي",
            "استخدم مسافة لتحديد أو إلغاء تحديد التعريفات التي تريد تصديرها في ملف النسخة الاحتياطية (.wscdrv)");
        _backupDriversList.CheckBoxes = true;
        _backupDriversList.Columns.Add("التعريف", 300);
        _backupDriversList.Columns.Add("الفئة", 115);
        _backupDriversList.Columns.Add("الشركة المصنّعة", 145);
        _backupDriversList.Columns.Add("الإصدار", 105);
        _backupDriversList.Columns.Add("التاريخ", 90);
        _backupDriversList.Columns.Add("الاسم المنشور", 90);

        // 1. اختيار مسار حفظ ملف النسخة الاحتياطية (.wscdrv)
        var pathGroup = new GroupBox
        {
            Text = "مكان حفظ ملف النسخة الاحتياطية المحمية (.wscdrv)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 2, 8, 2),
            AccessibleName = "مكان حفظ ملف النسخة الاحتياطية"
        };
        var pathRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, RightToLeft = RightToLeft.Yes };
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));

        var defaultDesktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var defaultFile = Path.Combine(
            string.IsNullOrWhiteSpace(defaultDesktop) ? Environment.CurrentDirectory : defaultDesktop,
            $"Drivers-Backup-{DateTime.Now:yyyyMMdd-HHmm}{DriverBackupCrypto.FileExtension}");

        _backupPathBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Text = defaultFile,
            AccessibleName = "مسار ملف النسخة الاحتياطية للتعريفات"
        };
        var browseSaveBtn = NvdaHelper.CreateAccessibleButton(
            "اختيار المكان...",
            "اختيار المجلد واسم ملف النسخة الاحتياطية (.wscdrv)",
            (_, _) => BrowseBackupDestination(),
            135);
        pathRow.Controls.Add(_backupPathBox, 0, 0);
        pathRow.Controls.Add(browseSaveBtn, 1, 0);
        pathGroup.Controls.Add(pathRow);

        // 2. خيارات التشفير والحماية (بالتسميات المتفق عليها تماماً)
        var protectGroup = new GroupBox
        {
            Text = "حماية وتشفير ملف النسخة الاحتياطية (يحميه من مضادات الفيروسات)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 4, 8, 4),
            AccessibleName = "خيارات تشفير وحماية النسخة الاحتياطية"
        };
        var protLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        protLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        protLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        protLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        protLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        protLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _autoEncryptRadio = new RadioButton
        {
            Text = "التشفير الآلي",
            Checked = true,
            AutoSize = true,
            AccessibleName = "التشفير الآلي",
            AccessibleDescription = "تقوم الأداة بتشفير النسخة الاحتياطية لك تلقائياً"
        };
        var autoDescLbl = new Label
        {
            Text = "تقوم الأداة بتشفير النسخة الاحتياطية لك تلقائياً وتستعيدها مباشرة دون الحاجة لكلمة مرور.",
            AutoSize = true,
            MaximumSize = new Size(740, 0),
            Padding = new Padding(0, 0, 22, 4),
            AccessibleName = "وصف التشفير الآلي"
        };

        _customPwdRadio = new RadioButton
        {
            Text = "تعيين كلمة مرور للنسخة الاحتياطية",
            Checked = false,
            AutoSize = true,
            AccessibleName = "تعيين كلمة مرور للنسخة الاحتياطية",
            AccessibleDescription = "تشفير النسخة الاحتياطية بكلمة مرور من اختيارك؛ إذا نسيتها لا يمكن استعادة النسخة"
        };

        var pwdRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var pwd1Lbl = new Label { Text = "كلمة المرور:", AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        _backupPwd1Box = new TextBox
        {
            Width = 185,
            UseSystemPasswordChar = true,
            Enabled = false,
            AccessibleName = "كلمة مرور النسخة الاحتياطية"
        };
        var pwd2Lbl = new Label { Text = "تأكيدها:", AutoSize = true, Padding = new Padding(8, 6, 0, 0) };
        _backupPwd2Box = new TextBox
        {
            Width = 185,
            UseSystemPasswordChar = true,
            Enabled = false,
            AccessibleName = "تأكيد كلمة مرور النسخة الاحتياطية"
        };
        pwdRow.Controls.AddRange([pwd1Lbl, _backupPwd1Box, pwd2Lbl, _backupPwd2Box]);

        _backupPwdWarnLabel = new Label
        {
            Text = "تنبيه: إذا نسيت كلمة المرور فلن تتمكن من استعادة النسخة الاحتياطية ولا بأي شكل كان.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopRight,
            Padding = new Padding(0, 2, 22, 0),
            AccessibleName = "تحذير نسيان كلمة مرور النسخة الاحتياطية"
        };

        void SyncEncryptionControls()
        {
            bool custom = _customPwdRadio.Checked;
            _backupPwd1Box.Enabled = custom;
            _backupPwd2Box.Enabled = custom;
        }
        _autoEncryptRadio.CheckedChanged += (_, _) => SyncEncryptionControls();
        _customPwdRadio.CheckedChanged += (_, _) => SyncEncryptionControls();

        protLayout.Controls.Add(_autoEncryptRadio, 0, 0);
        protLayout.Controls.Add(autoDescLbl, 0, 1);
        protLayout.Controls.Add(_customPwdRadio, 0, 2);
        protLayout.Controls.Add(pwdRow, 0, 3);
        protLayout.Controls.Add(_backupPwdWarnLabel, 0, 4);
        protectGroup.Controls.Add(protLayout);

        _backupStatusLabel = new Label
        {
            Text = "حدّد التعريفات المطلوب نسخها احتياطياً من القائمة أعلاه ثم اضغط «بدء النسخ الاحتياطي للمحدد».",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "حالة النسخ الاحتياطي للتعريفات"
        };

        _backupProgressBar = new ProgressBar
        {
            Dock = DockStyle.Fill,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            AccessibleName = "شريط تقدم النسخ الاحتياطي للتعريفات"
        };

        var btnRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 6, 0, 0)
        };
        _startBackupBtn = NvdaHelper.CreateAccessibleButton(
            "بدء النسخ الاحتياطي للمحدد",
            "تصدير وضغط وتشفير التعريفات المحددة فقط في ملف .wscdrv واحد",
            async (_, _) => await StartBackupAsync(),
            215);
        _cancelBackupBtn = NvdaHelper.CreateAccessibleButton(
            "إلغاء العملية",
            "إيقاف عملية النسخ الاحتياطي الجارية",
            (_, _) => _activeCts?.Cancel(),
            125);
        _cancelBackupBtn.Enabled = false;

        btnRow.Controls.AddRange([_startBackupBtn, _cancelBackupBtn]);

        layout.Controls.Add(topToolbar, 0, 0);
        layout.Controls.Add(_backupDriversList, 0, 1);
        layout.Controls.Add(pathGroup, 0, 2);
        layout.Controls.Add(protectGroup, 0, 3);
        layout.Controls.Add(_backupStatusLabel, 0, 4);
        layout.Controls.Add(_backupProgressBar, 0, 5);
        layout.Controls.Add(btnRow, 0, 6);

        panel.Controls.Add(layout);
        return panel;
    }

    private Task EnsureInstalledDriversLoadedAsync()
    {
        if (_installedDriversLoaded)
            return Task.CompletedTask;
        return LoadInstalledDriversAsync(forceReload: false);
    }

    private async Task LoadInstalledDriversAsync(bool forceReload)
    {
        if (_isBusy) return;
        if (_installedDriversLoaded && !forceReload) return;

        SetBusy(true, cancelButton: _cancelBackupBtn);
        _backupStatusLabel.Text = "جاري قراءة قائمة تعريفات الجهاز المثبّتة...";
        _statusCallback(_backupStatusLabel.Text, false);

        try
        {
            var res = await _driverService.ListInstalledThirdPartyDriversAsync(_activeCts!.Token);
            _installedDrivers = res.Drivers;
            _installedDriversLoaded = res.Success;

            _backupDriversList.BeginUpdate();
            _backupDriversList.Items.Clear();
            foreach (var d in _installedDrivers)
            {
                var item = new ListViewItem(d.DisplayName) { Checked = true, Tag = d };
                item.SubItems.Add(string.IsNullOrWhiteSpace(d.ClassName) ? "—" : d.ClassName);
                item.SubItems.Add(string.IsNullOrWhiteSpace(d.Provider) ? "—" : d.Provider);
                item.SubItems.Add(string.IsNullOrWhiteSpace(d.Version) ? "—" : d.Version);
                item.SubItems.Add(string.IsNullOrWhiteSpace(d.Date) ? "—" : d.Date);
                item.SubItems.Add(d.PublishedName);
                _backupDriversList.Items.Add(item);
            }
            _backupDriversList.EndUpdate();

            _backupStatusLabel.Text = res.MessageAr;
            _statusCallback(res.MessageAr, !res.Success);
        }
        finally
        {
            SetBusy(false, cancelButton: _cancelBackupBtn);
        }
    }

    private void BrowseBackupDestination()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "حفظ النسخة الاحتياطية المحمية للتعريفات",
            Filter = "نسخة تعريفات أداة صيانة النظام (*.wscdrv)|*.wscdrv",
            DefaultExt = "wscdrv",
            FileName = $"Drivers-Backup-{DateTime.Now:yyyyMMdd-HHmm}{DriverBackupCrypto.FileExtension}"
        };

        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _backupPathBox.Text = dlg.FileName;
            _statusCallback($"تم اختيار مسار الحفظ: {dlg.FileName}", false);
        }
    }

    private async Task StartBackupAsync()
    {
        if (_isBusy) return;

        var checkedEntries = _backupDriversList.CheckedItems
            .Cast<ListViewItem>()
            .Select(i => i.Tag as DriverBackupEntry)
            .Where(d => d != null)
            .Cast<DriverBackupEntry>()
            .ToList();

        if (_installedDrivers.Count > 0 && checkedEntries.Count == 0)
        {
            _statusCallback("يرجى تحديد تعريف واحد على الأقل من القائمة قبل بدء النسخ الاحتياطي.", true);
            MessageBox.Show(this, "يرجى تحديد تعريف واحد على الأقل من القائمة للنسخ الاحتياطي.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var destPath = _backupPathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(destPath))
        {
            MessageBox.Show(this, "يرجى تحديد مسار واسم ملف النسخة الاحتياطية أولاً.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!destPath.EndsWith(DriverBackupCrypto.FileExtension, StringComparison.OrdinalIgnoreCase))
            destPath += DriverBackupCrypto.FileExtension;

        var mode = _customPwdRadio.Checked
            ? DriverBackupProtectionMode.CustomPassword
            : DriverBackupProtectionMode.Auto;

        string? customPwd = null;
        if (mode == DriverBackupProtectionMode.CustomPassword)
        {
            if (string.IsNullOrEmpty(_backupPwd1Box.Text))
            {
                MessageBox.Show(this, "يرجى إدخال كلمة المرور أو اختيار «التشفير الآلي».", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _backupPwd1Box.Focus();
                return;
            }
            if (_backupPwd1Box.Text != _backupPwd2Box.Text)
            {
                MessageBox.Show(this, "كلمتا المرور غير متطابقتين.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _backupPwd2Box.Focus();
                return;
            }

            bool okPwdWarn = SafetyConfirmDialog.Confirm(
                this,
                "تأكيد التشفير بكلمة مرور مخصصة",
                "تنبيه هام جداً: إذا نسيت كلمة المرور التي عيّنتها الآن فلن تتمكن من استعادة هذه النسخة الاحتياطية ولا بأي شكل كان.\r\n\r\nهل أنت متأكد من حفظ كلمة المرور والمتابعة؟",
                "نعم، حفظ النسخة بكلمة المرور");
            if (!okPwdWarn)
                return;

            customPwd = _backupPwd1Box.Text;
        }

        // إذا حدّد المستخدم الكل نستخدم التصدير الجماعي السريع (*) وإلا نصدّر المحدد فقط
        IReadOnlyList<string>? selectedPublished =
            _installedDrivers.Count > 0 && checkedEntries.Count < _installedDrivers.Count
                ? checkedEntries.Select(e => e.PublishedName).ToList()
                : null;

        SetBusy(true, cancelButton: _cancelBackupBtn);
        _backupProgressBar.Value = 5;

        try
        {
            var progress = new Progress<DriverOperationProgress>(p =>
            {
                if (IsDisposed) return;
                _backupStatusLabel.Text = p.StageAr;
                if (p.Percent >= 0)
                    _backupProgressBar.Value = Math.Clamp(p.Percent, 0, 100);
                _statusCallback(p.StageAr, false);
            });

            var res = await _driverService.BackupDriversToProtectedFileAsync(
                destPath, mode, customPwd, selectedPublished, progress, _activeCts!.Token);
            _backupProgressBar.Value = res.Success ? 100 : 0;
            _backupStatusLabel.Text = res.MessageAr.Replace("\n", " ");
            _logger.Append("التعريفات", "نسخ احتياطي للتعريفات (.wscdrv)", res.Success, res.MessageAr);
            _statusCallback(res.MessageAr.Replace("\n", " "), !res.Success);

            if (res.Success)
            {
                _backupPwd1Box.Clear();
                _backupPwd2Box.Clear();
            }

            MessageBox.Show(
                this,
                res.MessageAr,
                res.Success ? "اكتمل النسخ الاحتياطي للتعريفات" : "تعذر النسخ الاحتياطي",
                MessageBoxButtons.OK,
                res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        finally
        {
            SetBusy(false, cancelButton: _cancelBackupBtn);
        }
    }

    // ==================== 3. صفحة استعادة التعريفات ====================

    private Control BuildRestorePage()
    {
        var panel = new Panel { Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // شريط فتح النسخة والتحديد أعلى القائمة
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 76)); // معلومات النسخة
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // القائمة
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); // الحالة
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24)); // شريط التقدم
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // أزرار الاستعادة والإلغاء

        var topToolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 6)
        };
        _restoreOpenArchiveBtn = NvdaHelper.CreateAccessibleButton(
            "فتح ملف نسخة احتياطية (.wscdrv)...",
            "اختيار ملف نسخة تعريفات محمية بامتداد .wscdrv لمعاينة محتوياته واستعادته",
            (_, _) => OpenRestoreArchiveFile(),
            245);
        _restoreOpenFolderBtn = NvdaHelper.CreateAccessibleButton(
            "فتح مجلد تعريفات عادي...",
            "اختيار مجلد يحتوي على ملفات تعريفات غير مضغوطة (.inf)",
            (_, _) => OpenRestoreFolder(),
            185);
        _restoreSelectAllBtn = NvdaHelper.CreateAccessibleButton(
            "تحديد الكل",
            "تحديد جميع التعريفات في النسخة الاحتياطية",
            (_, _) => SetAllChecks(_restoreDriversList, true),
            105);
        _restoreClearSelBtn = NvdaHelper.CreateAccessibleButton(
            "إلغاء التحديد",
            "إلغاء تحديد جميع التعريفات في القائمة",
            (_, _) => SetAllChecks(_restoreDriversList, false),
            115);
        topToolbar.Controls.AddRange([_restoreOpenArchiveBtn, _restoreOpenFolderBtn, _restoreSelectAllBtn, _restoreClearSelBtn]);

        _restoreInfoBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "معلومات النسخة الاحتياطية للتعريفات",
            Text = "اختر ملف نسخة احتياطية (.wscdrv) أو مجلد تعريفات من الأعلى لعرض تفاصيله وقائمة التعريفات بداخله."
        };

        _restoreDriversList = NvdaHelper.CreateAccessibleListView(
            "قائمة التعريفات داخل النسخة الاحتياطية",
            "حدد التعريفات التي تريد استعادتها بالضغط على مسافة، أو اتركها محددة كلها لاستعادة الجميع");
        _restoreDriversList.CheckBoxes = true;
        _restoreDriversList.Columns.Add("التعريف", 320);
        _restoreDriversList.Columns.Add("الفئة", 125);
        _restoreDriversList.Columns.Add("الإصدار", 110);
        _restoreDriversList.Columns.Add("التاريخ", 95);
        _restoreDriversList.Columns.Add("الحجم", 85);

        _restoreStatusLabel = new Label
        {
            Text = "لم يتم فتح أي نسخة احتياطية بعد.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "حالة استعادة التعريفات"
        };

        _restoreProgressBar = new ProgressBar
        {
            Dock = DockStyle.Fill,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            AccessibleName = "شريط تقدم استعادة التعريفات"
        };

        var bottomRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0)
        };
        _restoreStartBtn = NvdaHelper.CreateAccessibleButton(
            "استعادة التعريفات المحددة",
            "استعادة وتثبيت التعريفات المحددة في القائمة عبر pnputil",
            async (_, _) => await StartRestoreAsync(),
            205);
        _restoreStartBtn.Enabled = false;

        _restoreCancelBtn = NvdaHelper.CreateAccessibleButton(
            "إلغاء العملية",
            "إيقاف عملية الاستعادة الجارية",
            (_, _) => _activeCts?.Cancel(),
            125);
        _restoreCancelBtn.Enabled = false;

        bottomRow.Controls.AddRange([_restoreStartBtn, _restoreCancelBtn]);

        layout.Controls.Add(topToolbar, 0, 0);
        layout.Controls.Add(_restoreInfoBox, 0, 1);
        layout.Controls.Add(_restoreDriversList, 0, 2);
        layout.Controls.Add(_restoreStatusLabel, 0, 3);
        layout.Controls.Add(_restoreProgressBar, 0, 4);
        layout.Controls.Add(bottomRow, 0, 5);

        panel.Controls.Add(layout);
        return panel;
    }

    private void OpenRestoreArchiveFile()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "اختر ملف النسخة الاحتياطية للتعريفات (.wscdrv)",
            Filter = "نسخة تعريفات أداة صيانة النظام (*.wscdrv)|*.wscdrv|كل الملفات (*.*)|*.*"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        LoadRestoreSource(dlg.FileName, isArchive: true);
    }

    private void OpenRestoreFolder()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "اختر مجلد التعريفات الذي يحتوي على ملفات .inf"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        LoadRestoreSource(dlg.SelectedPath, isArchive: false);
    }

    private void LoadRestoreSource(string path, bool isArchive)
    {
        try
        {
            var manifest = DriverManagementService.InspectBackupSource(path);
            _loadedRestorePath = path;
            _loadedRestoreIsArchive = isArchive;
            _loadedRestoreManifest = manifest;

            var protText = !isArchive
                ? "مجلد عادي (غير مشفّر)"
                : (manifest.ProtectionMode == DriverBackupProtectionMode.Auto
                    ? "التشفير الآلي (تتعرف عليه الأداة تلقائياً بدون كلمة مرور)"
                    : "محمية بكلمة مرور مخصصة (ستُطلب عند بدء الاستعادة)");

            var sb = new StringBuilder();
            sb.AppendLine($"المسار: {path}");
            sb.AppendLine($"الحماية: {protText}");
            if (!string.IsNullOrWhiteSpace(manifest.DeviceModel))
                sb.AppendLine($"الجهاز المصدر: {manifest.DeviceModel} | التاريخ: {manifest.CreatedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm} | العدد: {manifest.DriverCount} تعريف");
            else
                sb.AppendLine($"عدد التعريفات المتوفرة للاستعادة: {manifest.DriverCount} تعريف");
            _restoreInfoBox.Text = sb.ToString();

            _restoreDriversList.BeginUpdate();
            _restoreDriversList.Items.Clear();
            foreach (var d in manifest.Drivers)
            {
                var item = new ListViewItem(d.DisplayName) { Checked = true, Tag = d };
                item.SubItems.Add(string.IsNullOrWhiteSpace(d.ClassName) ? "—" : d.ClassName);
                item.SubItems.Add(string.IsNullOrWhiteSpace(d.Version) ? "—" : d.Version);
                item.SubItems.Add(string.IsNullOrWhiteSpace(d.Date) ? "—" : d.Date);
                item.SubItems.Add(d.SizeBytes > 0 ? ByteSizeFormatter.Format(d.SizeBytes) : "—");
                _restoreDriversList.Items.Add(item);
            }
            _restoreDriversList.EndUpdate();

            _restoreStartBtn.Enabled = manifest.Drivers.Count > 0 && !_isBusy;
            _restoreStatusLabel.Text = $"تم تحميل فهرس النسخة الاحتياطية ({manifest.DriverCount} تعريف). حدّد ما تريد استعادته واضغط «استعادة التعريفات المحددة».";
            _statusCallback(_restoreStatusLabel.Text, false);
        }
        catch (Exception ex)
        {
            _restoreStartBtn.Enabled = false;
            var msg = $"تعذرت قراءة النسخة الاحتياطية: {ex.Message}";
            _restoreStatusLabel.Text = msg;
            _statusCallback(msg, true);
            MessageBox.Show(this, msg, "خطأ في قراءة النسخة الاحتياطية", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task StartRestoreAsync()
    {
        if (_isBusy || string.IsNullOrWhiteSpace(_loadedRestorePath) || _loadedRestoreManifest == null)
            return;

        var selected = _restoreDriversList.CheckedItems
            .Cast<ListViewItem>()
            .Select(i => i.Tag as DriverBackupEntry)
            .Where(d => d != null)
            .Cast<DriverBackupEntry>()
            .ToList();

        if (selected.Count == 0)
        {
            MessageBox.Show(this, "يرجى تحديد تعريف واحد على الأقل من القائمة للاستعادة.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string? customPwd = null;
        if (_loadedRestoreIsArchive && _loadedRestoreManifest.ProtectionMode == DriverBackupProtectionMode.CustomPassword)
        {
            var (okPwd, enteredPwd) = PromptRestorePassword();
            if (!okPwd)
                return;
            customPwd = enteredPwd;
        }

        var warnSb = new StringBuilder();
        warnSb.AppendLine($"سيتم الآن استعادة وتثبيت {selected.Count} تعريف من النسخة الاحتياطية إلى نظام ويندوز.");
        if (selected.Any(d => d.IsSensitiveAudioOrDisplay))
        {
            warnSb.AppendLine();
            warnSb.AppendLine("تحذير هام لمستخدمي قارئ الشاشة (NVDA): تتضمن القائمة المحددة تعريف صوت أو شاشة؛ قد ينقطع الصوت أو تومض الشاشة لحظياً أثناء الاستعادة ثم يعود.");
        }

        var confirm = SafetyConfirmDialog.ConfirmWithOptions(
            this,
            "تأكيد استعادة التعريفات",
            warnSb.ToString(),
            "نعم، بدء استعادة التعريفات",
            new SafetyDialogOption("restore_point", "إنشاء نقطة استعادة للنظام قبل استعادة التعريفات (موصى به)", DefaultChecked: true));

        if (!confirm.Confirmed)
            return;

        SetBusy(true, cancelButton: _restoreCancelBtn);
        _restoreProgressBar.Value = 5;

        try
        {
            var progress = new Progress<DriverOperationProgress>(p =>
            {
                if (IsDisposed) return;
                _restoreStatusLabel.Text = p.StageAr;
                if (p.Percent >= 0)
                    _restoreProgressBar.Value = Math.Clamp(p.Percent, 0, 100);
                _statusCallback(p.StageAr, false);
            });

            var res = await _driverService.RestoreDriversAsync(
                _loadedRestorePath,
                _loadedRestoreIsArchive,
                customPwd,
                selected,
                createRestorePoint: confirm.GetOption("restore_point", fallback: true),
                progress,
                _activeCts!.Token);

            _restoreProgressBar.Value = res.Success ? 100 : 0;
            _restoreStatusLabel.Text = res.MessageAr;
            _logger.Append("التعريفات", "استعادة التعريفات من نسخة احتياطية", res.Success, res.MessageAr);
            _statusCallback(res.MessageAr, !res.Success);

            MessageBox.Show(
                this,
                res.MessageAr,
                res.Success ? "اكتملت استعادة التعريفات" : "نتيجة استعادة التعريفات",
                MessageBoxButtons.OK,
                res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        finally
        {
            SetBusy(false, cancelButton: _restoreCancelBtn);
            _restoreStartBtn.Enabled = _loadedRestoreManifest?.Drivers.Count > 0;
        }
    }

    private (bool Confirmed, string Password) PromptRestorePassword()
    {
        using var dlg = new Form
        {
            Text = "إدخال كلمة مرور النسخة الاحتياطية",
            AccessibleName = "نافذة إدخال كلمة مرور النسخة الاحتياطية للتعريفات",
            Width = 460,
            Height = 200,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent
        };
        NvdaHelper.ApplyRtlDefaults(dlg);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

        var lbl = new Label
        {
            Text = "هذه النسخة الاحتياطية محمية بكلمة مرور مخصصة. أدخل كلمة المرور لفك التشفير:",
            AutoSize = true,
            MaximumSize = new Size(420, 0),
            Padding = new Padding(0, 0, 0, 8)
        };
        var pwdBox = new TextBox
        {
            Dock = DockStyle.Fill,
            UseSystemPasswordChar = true,
            AccessibleName = "كلمة مرور النسخة الاحتياطية"
        };

        var btnRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 6, 0, 0) };
        var cancelBtn = new Button { Text = "إلغاء", DialogResult = DialogResult.Cancel, Width = 105, Height = 34 };
        var okBtn = new Button { Text = "موافق", DialogResult = DialogResult.OK, Width = 120, Height = 34 };
        btnRow.Controls.AddRange([cancelBtn, okBtn]);

        layout.Controls.Add(lbl, 0, 0);
        layout.Controls.Add(pwdBox, 0, 1);
        layout.Controls.Add(btnRow, 0, 2);
        dlg.Controls.Add(layout);
        dlg.CancelButton = cancelBtn;
        dlg.AcceptButton = okBtn;

        if (dlg.ShowDialog(this) == DialogResult.OK)
            return (true, pwdBox.Text);

        return (false, string.Empty);
    }

    private void SetBusy(bool busy, Button cancelButton, bool keepWuSearchFocusable = false)
    {
        _isBusy = busy;
        if (busy)
        {
            _activeCts?.Dispose();
            _activeCts = new CancellationTokenSource();
        }
        else
        {
            _activeCts?.Dispose();
            _activeCts = null;
        }

        _wuSearchBtn.Enabled = keepWuSearchFocusable || !busy;
        _wuInstallBtn.Enabled = !busy && _lastWuDrivers.Count > 0;
        _backupLoadListBtn.Enabled = !busy;
        _startBackupBtn.Enabled = !busy;
        _restoreOpenArchiveBtn.Enabled = !busy;
        _restoreOpenFolderBtn.Enabled = !busy;
        _restoreStartBtn.Enabled = !busy && _loadedRestoreManifest?.Drivers.Count > 0;
        cancelButton.Enabled = busy;
    }

    private static void SetAllChecks(ListView list, bool isChecked)
    {
        list.BeginUpdate();
        foreach (ListViewItem item in list.Items)
            item.Checked = isChecked;
        list.EndUpdate();
    }
}
