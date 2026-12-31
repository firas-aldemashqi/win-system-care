using System.Text;
using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

/// <summary>
/// قسم التحكم الشامل في إعدادات بايوس أجهزة ديل (يظهر على أجهزة Dell فقط).
/// يعرض فقط الخيارات المدعومة فعلياً على الجهاز الحالي مثل شاشة البايوس الحقيقية تماماً،
/// مع تجهيز التعديلات ثم الحفظ الدفعي (Apply / Discard)، وتنزيل وتثبيت صامت لأداة ديل الرسمية عند الحاجة.
/// </summary>
public sealed class DellBiosPanel : UserControl, INavigableSection
{
    private readonly DellBiosService _biosService;
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly RollbackService _rollbackService;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;

    // عرضان رئيسيان: شاشة التثبيت (إن لم تكن أداة ديل مثبتة) + شاشة البايوس الحية
    private readonly Panel _installView;
    private readonly TextBox _installInfoBox;
    private readonly ProgressBar _installProgressBar;
    private readonly Label _installProgressLabel;
    private readonly Button _autoInstallBtn;
    private readonly Button _cancelInstallBtn;
    private readonly Button _browseCctkBtn;
    private readonly Button _recheckInstallBtn;

    private readonly Panel _biosView;
    private readonly SettingsHubPanel _hub;
    private readonly Label _pendingSummaryLabel;
    private readonly Button _applyAllBtn;
    private readonly Button _discardAllBtn;
    private readonly Button _reloadBiosBtn;

    // مراجع عناصر نظرة عامة وترتيب الإقلاع
    private TextBox? _overviewSummaryBox;
    private TextBox? _sessionSetupPwdBox;
    private Label? _sessionPwdStatusLabel;
    private ComboBox? _bootModeCombo;
    private ListView? _bootOrderList;
    private readonly List<Action> _refreshOptionListActions = [];

    private CancellationTokenSource? _installCts;
    private string? _cctkExePath;
    private string? _sessionSetupPassword;
    private DellBiosScanResult? _lastScan;
    private DellBootOrderState? _workingBootOrder;
    private bool _bootOrderModified;
    private bool _isBusy;
    private int _lastAnnouncedDownloadBucket = -1;

    public bool CanGoBack => _biosView.Visible && _hub.CanGoBack;
    public bool HasUnsavedChanges => GetPendingOptionChanges().Count > 0 || _bootOrderModified;

    public DellBiosPanel(
        DellBiosService biosService,
        AppSettings settings,
        SettingsStore settingsStore,
        RollbackService rollbackService,
        ExecutionLogger logger,
        Action<string, bool> statusCallback)
    {
        _biosService = biosService;
        _settings = settings;
        _settingsStore = settingsStore;
        _rollbackService = rollbackService;
        _logger = logger;
        _statusCallback = statusCallback;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "بايوس ديل";

        // =================== 1. شاشة تثبيت أداة ديل الرسمية ===================
        _installView = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14), Visible = false };
        var installLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        installLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        installLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        installLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        installLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        installLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        installLayout.Controls.Add(NvdaHelper.CreateHeading("تثبيت أداة ديل الرسمية للتحكم في البايوس"), 0, 0);

        _installInfoBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "شرح تثبيت أداة Dell Command | Configure",
            Text =
                "للقراءة والتعديل الحقيقي على إعدادات البايوس في جهازك Dell من داخل ويندوز، نحتاج إلى أداة ديل الرسمية:\r\n" +
                "Dell Command | Configure (cctk.exe)\r\n\r\n" +
                "ماذا ستفعل أداتنا عند الضغط على «تنزيل وتثبيت أداة ديل تلقائياً»:\r\n" +
                "1. التحقق من أحدث نسخة رسمية مباشرة من خادم Dell (الحجم التقريبي ~82 ميجابايت) وإعلامك بالحجم ونسبة التقدم خطوة بخطوة.\r\n" +
                "2. التحقق الصارم من سلامة الملف المحمّل قبل تشغيله.\r\n" +
                "3. التثبيت الصامت الكامل بدون نوافذ مزعجة، وحذف اختصارات سطح المكتب وقائمة ابدأ تلقائياً حتى يبقى التحكم كله من داخل أداتنا فقط.\r\n\r\n" +
                "ملاحظة: إذا كنت قد ثبّت الأداة مسبقاً في مسار مختلف، يمكنك تحديد ملف cctk.exe يدوياً من الزر أدناه."
        };
        installLayout.Controls.Add(_installInfoBox, 0, 1);

        _installProgressLabel = new Label
        {
            Text = "أداة Dell Command | Configure غير مثبتة حالياً على هذا الجهاز.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "حالة تنزيل وتثبيت أداة ديل"
        };
        installLayout.Controls.Add(_installProgressLabel, 0, 2);

        _installProgressBar = new ProgressBar
        {
            Dock = DockStyle.Fill,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            AccessibleName = "شريط تقدم تنزيل وتثبيت أداة ديل"
        };
        installLayout.Controls.Add(_installProgressBar, 0, 3);

        var installBtns = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 8, 0, 0)
        };
        _autoInstallBtn = NvdaHelper.CreateAccessibleButton(
            "تنزيل وتثبيت أداة ديل تلقائياً",
            "ينزّل أداة Dell Command | Configure مباشرة من Dell ويثبّتها بصمت بدون اختصارات",
            async (_, _) => await DownloadAndInstallAsync(),
            250);
        _cancelInstallBtn = NvdaHelper.CreateAccessibleButton(
            "إلغاء التنزيل",
            "إيقاف عملية تنزيل أداة ديل الجارية",
            (_, _) => _installCts?.Cancel(),
            135);
        _cancelInstallBtn.Enabled = false;
        _browseCctkBtn = NvdaHelper.CreateAccessibleButton(
            "تحديد cctk.exe يدوياً...",
            "اختيار مسار ملف cctk.exe إذا كان مثبتاً مسبقاً في مجلد مخصص",
            async (_, _) => await BrowseForCctkAsync(),
            185);
        _recheckInstallBtn = NvdaHelper.CreateAccessibleButton(
            "إعادة الفحص",
            "التحقق مجدداً مما إذا كانت أداة ديل مثبتة الآن",
            async (_, _) => await EnsureLoadedAsync(forceReload: true),
            130);

        installBtns.Controls.AddRange([_autoInstallBtn, _cancelInstallBtn, _browseCctkBtn, _recheckInstallBtn]);
        installLayout.Controls.Add(installBtns, 0, 4);
        _installView.Controls.Add(installLayout);

        // =================== 2. شاشة البايوس الحية + شريط الحفظ الدفعي ===================
        _biosView = new Panel { Dock = DockStyle.Fill, Visible = false };
        var biosRootLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        biosRootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        biosRootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));

        _hub = new SettingsHubPanel(
            "بايوس ديل",
            "اختر قسم البايوس بالأسهم ثم اضغط Enter أو مسافة — تظهر فقط الخيارات المدعومة فعلياً على جهازك، والحفظ يتم دفعة واحدة مثل البايوس تماماً.");

        var pendingBar = new GroupBox
        {
            Text = "التحكم في إعدادات بايوس ديل (حفظ وتطبيق / إلغاء / إعادة تحميل)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 4, 8, 4),
            AccessibleName = "الشريط السفلي للتحكم في إعدادات بايوس ديل"
        };
        var barLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        barLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        barLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _pendingSummaryLabel = new Label
        {
            Text = "لا توجد تعديلات غير محفوظة حالياً.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "ملخص التعديلات وحالة التحميل"
        };

        var barBtns = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = false
        };
        _applyAllBtn = NvdaHelper.CreateAccessibleButton(
            "حفظ وتطبيق التعديلات",
            "مراجعة جميع التعديلات المعلّقة وقراءة تحذيراتها ثم حفظها وتطبيقها دفعة واحدة على البايوس",
            async (_, _) => await ReviewAndApplyAllAsync(),
            185);
        _applyAllBtn.Enabled = false;

        _discardAllBtn = NvdaHelper.CreateAccessibleButton(
            "إلغاء التعديلات",
            "تجاهل جميع التعديلات غير المحفوظة والعودة للقيم الحالية في البايوس",
            (_, _) => DiscardAllPendingChanges(announce: true),
            135);
        _discardAllBtn.Enabled = false;

        _reloadBiosBtn = NvdaHelper.CreateAccessibleButton(
            "إعادة تحميل الإعدادات المتوافقة",
            "إعادة فحص بايوس جهازك بالكامل وتحديث قائمة الإعدادات المتوافقة والقيم المنسدلة المحفوظة",
            async (_, _) => await RefreshLiveBiosWithGuardAsync(),
            230);

        barBtns.Controls.AddRange([_applyAllBtn, _discardAllBtn, _reloadBiosBtn]);
        barLayout.Controls.Add(_pendingSummaryLabel, 0, 0);
        barLayout.Controls.Add(barBtns, 1, 0);
        pendingBar.Controls.Add(barLayout);

        biosRootLayout.Controls.Add(_hub, 0, 0);
        biosRootLayout.Controls.Add(pendingBar, 0, 1);
        _biosView.Controls.Add(biosRootLayout);

        Controls.Add(_biosView);
        Controls.Add(_installView);
    }

    public bool TryGoBack() => _biosView.Visible && _hub.TryGoBack();

    public void ResetToHub()
    {
        if (_biosView.Visible)
            _hub.ResetToHub();
    }

    public void FocusPrimaryControl()
    {
        if (_biosView.Visible)
        {
            _hub.FocusPrimaryControl();
        }
        else if (_installView.Visible)
        {
            _autoInstallBtn.Focus();
        }
    }

    /// <summary>
    /// يتحقق عند مغادرة القسم إذا كانت هناك تعديلات غير محفوظة ويسأل المستخدم (مثل الخروج من البايوس).
    /// يرجع true إذا كان مسموحاً بالمغادرة، وfalse للبقاء داخل القسم.
    /// </summary>
    public bool ConfirmLeaveIfUnsaved(IWin32Window owner)
    {
        if (!HasUnsavedChanges)
            return true;

        int count = GetPendingOptionChanges().Count + (_bootOrderModified ? 1 : 0);
        bool discardAndLeave = SafetyConfirmDialog.Confirm(
            owner,
            "تعديلات بايوس غير محفوظة",
            $"لديك {count} تعديل غير محفوظ في بايوس ديل.\r\n" +
            "إذا غادرت الآن دون حفظ، ستبقى هذه التعديلات غير مطبّقة على البايوس.\r\n\r\n" +
            "اضغط «إلغاء (الآمن)» للبقاء وحفظ تعديلاتك، أو «نعم، مغادرة مع تجاهل التعديلات» لتجاهلها والمغادرة.",
            "نعم، مغادرة مع تجاهل التعديلات");

        if (discardAndLeave)
        {
            DiscardAllPendingChanges(announce: false);
            return true;
        }

        return false;
    }

    public async Task EnsureLoadedAsync(bool forceReload = false)
    {
        if (_isBusy)
            return;

        var installInfo = _biosService.FindInstalledCctk(_settings.CustomDellCctkPath);
        if (!installInfo.IsInstalled || string.IsNullOrWhiteSpace(installInfo.CctkExePath))
        {
            _cctkExePath = null;
            _biosView.Visible = false;
            _installView.Visible = true;
            _statusCallback("أداة Dell Command | Configure غير مثبتة بعد. يمكنك تثبيتها تلقائياً من هنا.", false);
            return;
        }

        _cctkExePath = installInfo.CctkExePath;
        _installView.Visible = false;
        _biosView.Visible = true;

        if (_lastScan != null && _lastScan.Success && !forceReload)
            return;

        // الاحتفاظ بنتائج التحميل المحفوظة على القرص وعدم إعادة الفحص إلا عند الضغط على «إعادة تحميل الإعدادات المتوافقة»
        if (!forceReload)
        {
            var fastInfo = _biosService.DetectDellSystemFast();
            var cached = DellBiosService.TryLoadScanCache(_settingsStore.DataDirectory, _cctkExePath, fastInfo);
            if (cached != null && cached.Success)
            {
                _lastScan = cached;
                _bootOrderModified = false;
                _workingBootOrder = cached.BootOrder.Clone();
                RebuildHubFromScan(cached);
                UpdatePendingBar();
                _statusCallback(cached.MessageAr, false);
                return;
            }
        }

        await LoadLiveBiosAsync();
    }

    private async Task RefreshLiveBiosWithGuardAsync()
    {
        if (HasUnsavedChanges)
        {
            bool ok = SafetyConfirmDialog.Confirm(
                this,
                "إعادة تحميل الإعدادات المتوافقة",
                "لديك تعديلات غير محفوظة حالياً. إعادة تحميل الإعدادات المتوافقة ستلغي التعديلات غير المحفوظة.\r\nهل تريد المتابعة؟",
                "نعم، إعادة التحميل وتجاهل غير المحفوظ");
            if (!ok)
                return;
        }

        await LoadLiveBiosAsync();
    }

    private async Task LoadLiveBiosAsync()
    {
        if (_isBusy || string.IsNullOrWhiteSpace(_cctkExePath))
            return;

        _isBusy = true;
        _reloadBiosBtn.Enabled = false;
        _applyAllBtn.Enabled = false;
        _discardAllBtn.Enabled = false;
        _pendingSummaryLabel.Text = "جاري فحص وقراءة جميع الإعدادات المتوافقة من بايوس جهازك ديل...";
        _statusCallback("جاري فحص وقراءة جميع الإعدادات المتوافقة من بايوس جهازك ديل وتجهيز القوائم المنسدلة...", false);

        try
        {
            var progress = new Progress<DellBiosScanProgress>(p =>
            {
                if (IsDisposed) return;
                _pendingSummaryLabel.Text = p.StageAr;
                _statusCallback(p.StageAr, false);
            });

            var scan = await _biosService.ReadLiveBiosAsync(_cctkExePath, progress);
            _lastScan = scan;
            _bootOrderModified = false;
            _workingBootOrder = scan.BootOrder.Clone();

            if (!scan.Success)
            {
                _hub.ClearSubPages();
                _hub.AddSubPage(
                    "تعذرت قراءة البايوس",
                    scan.MessageAr,
                    BuildErrorControl(scan.MessageAr));
                _statusCallback(scan.MessageAr, true);
                return;
            }

            // حفظ نتائج الفحص والقيم المنسدلة على القرص لتبقى جاهزة في المرات القادمة دون إعادة فحص
            DellBiosService.SaveScanCache(_settingsStore.DataDirectory, scan);

            RebuildHubFromScan(scan);
            UpdatePendingBar();
            _statusCallback(scan.MessageAr, false);
        }
        finally
        {
            _isBusy = false;
            _reloadBiosBtn.Enabled = true;
            UpdatePendingBar();
        }
    }

    private void RebuildHubFromScan(DellBiosScanResult scan)
    {
        _refreshOptionListActions.Clear();
        _hub.ClearSubPages();

        // 1. نظرة عامة والنسخ الاحتياطي وكلمة المرور
        _hub.AddSubPage(
            "نظرة عامة والنسخ الاحتياطي",
            $"معلومات بايوس {scan.SystemInfo.Model}، النسخ الاحتياطي الكامل (.ini)، وإدخال كلمة مرور البايوس للجلسة",
            BuildOverviewPage(scan));

        // 2. البحث الفوري في جميع خيارات البايوس المدعومة على الجهاز
        if (scan.Options.Count > 0)
        {
            var (searchCtrl, refreshSearch) = BuildOptionsCategoryPage(scan.Options, enableSearchBox: true, pageNameAr: "بحث في جميع خيارات البايوس");
            _hub.AddSubPage(
                "بحث في جميع خيارات البايوس",
                $"ابحث بالاسم العربي أو الإنجليزي ضمن جميع الخيارات المدعومة على جهازك ({scan.Options.Count} خيار)",
                searchCtrl,
                onOpenedAsync: () => { refreshSearch(); return Task.CompletedTask; });
        }

        // 3. ترتيب الإقلاع (يظهر فقط إذا كان مدعوماً على الجهاز)
        if (scan.BootOrder.IsSupported)
        {
            _hub.AddSubPage(
                "ترتيب الإقلاع (Boot Sequence)",
                $"تعديل ترتيب أجهزة الإقلاع ({scan.BootOrder.Items.Count} جهاز) وتبديل وضع UEFI / Legacy",
                BuildBootOrderPage());
        }

        // 4. أقسام البايوس بترتيب شاشة بايوس ديل: نُظهر فقط الأقسام التي تحتوي على خيارات مدعومة فعلياً على هذا الجهاز
        var orderedCategories = new[]
        {
            DellBiosCategory.BootAndStartup,
            DellBiosCategory.SystemAndPorts,
            DellBiosCategory.ThermalAndPerformance,
            DellBiosCategory.PowerAndBattery,
            DellBiosCategory.KeyboardDisplayAndPost,
            DellBiosCategory.WirelessAndNetwork,
            DellBiosCategory.SecurityAndPasswords,
            DellBiosCategory.AdvancedAndOther
        };

        foreach (var category in orderedCategories)
        {
            var catOptions = scan.Options.Where(o => o.Category == category).ToList();
            if (catOptions.Count == 0)
                continue; // الخيار أو القسم غير المدعوم لا يظهر أصلاً — تماماً مثل البايوس

            var title = DellBiosCatalog.GetCategoryTitleAr(category);
            var desc = $"{catOptions.Count} خيار مدعوم — {DellBiosCatalog.GetCategoryDescriptionAr(category)}";
            var (catCtrl, refreshCat) = BuildOptionsCategoryPage(catOptions, enableSearchBox: false, pageNameAr: title);
            _hub.AddSubPage(title, desc, catCtrl, onOpenedAsync: () => { refreshCat(); return Task.CompletedTask; });
        }
    }

    private Control BuildOverviewPage(DellBiosScanResult scan)
    {
        var panel = new Panel { Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));

        var localScanTime = scan.ScannedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        var sb = new StringBuilder();
        sb.AppendLine($"الموديل: {(string.IsNullOrWhiteSpace(scan.SystemInfo.Model) ? "جهاز Dell" : scan.SystemInfo.Model)}");
        sb.AppendLine($"إصدار البايوس: {(string.IsNullOrWhiteSpace(scan.SystemInfo.BiosVersion) ? "غير متاح" : scan.SystemInfo.BiosVersion)}");
        if (!string.IsNullOrWhiteSpace(scan.SystemInfo.ServiceTag))
            sb.AppendLine($"الرقم التسلسلي (Service Tag): {scan.SystemInfo.ServiceTag}");
        sb.AppendLine($"إصدار أداة Dell Command | Configure: {(string.IsNullOrWhiteSpace(scan.CctkVersion) ? "مثبتة" : scan.CctkVersion)}");
        sb.AppendLine($"عدد خيارات البايوس المتوافقة مع جهازك: {scan.Options.Count} خيار{(scan.DiscoveredFromHelpCount > 0 ? $" (منها {scan.DiscoveredFromHelpCount} خياراً تم اكتشافه عبر الفحص الصارم)" : "")}");
        sb.AppendLine($"آخر فحص للإعدادات المتوافقة: {localScanTime} {(scan.LoadedFromCache ? "(محمّلة من النتائج المحفوظة)" : "(فحص حي)")}");
        sb.AppendLine($"كلمة مرور إعدادات البايوس (Setup Password): {(scan.IsSetupPasswordSet ? "مضبوطة — ستحتاج لإدخالها أدناه لتطبيق التعديلات" : "غير مضبوطة أو تتطلب التحقق عند التعديل")}");
        sb.AppendLine($"كلمة مرور النظام (System Password): {(scan.IsSystemPasswordSet ? "مضبوطة" : "غير مضبوطة أو تتطلب التحقق عند التعديل")}");
        sb.AppendLine();
        sb.AppendLine("طريقة العمل:");
        sb.AppendLine("- تحتفظ الأداة بنتائج الفحص تلقائياً ولن تعيد تحميل البايوس إلا عند الضغط على «إعادة تحميل الإعدادات المتوافقة» بالأسفل.");
        sb.AppendLine("- اختر القيمة الجديدة لكل إعداد من القائمة المنسدلة واضغط «تجهيز التعديل».");
        sb.AppendLine("- لن يُكتب أي تغيير على البايوس حتى تضغط زر «حفظ وتطبيق التعديلات» في الشريط السفلي وتؤكده.");

        _overviewSummaryBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            Text = sb.ToString(),
            AccessibleName = "معلومات بايوس ديل الحالية"
        };
        layout.Controls.Add(_overviewSummaryBox, 0, 0);

        // مجموعة كلمة مرور البايوس المؤقتة بالذاكرة فقط
        var pwdGroup = new GroupBox
        {
            Text = "كلمة مرور إعدادات البايوس للجلسة الحالية فقط (لا تُحفظ على القرص أبداً)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 4, 8, 4)
        };
        var pwdLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        pwdLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        pwdLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var pwdRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        _sessionSetupPwdBox = new TextBox
        {
            Width = 220,
            UseSystemPasswordChar = true,
            AccessibleName = "كلمة مرور إعدادات البايوس الحالية",
            AccessibleDescription = "أدخل كلمة مرور Setup Password إذا كان بايوس جهازك محمياً بكلمة مرور؛ تبقى بالذاكرة فقط ولا تُحفظ"
        };
        var setPwdBtn = NvdaHelper.CreateAccessibleButton(
            "اعتماد للجلسة",
            "حفظ كلمة مرور البايوس في الذاكرة المؤقتة لتمريرها عند تطبيق التعديلات",
            (_, _) =>
            {
                _sessionSetupPassword = _sessionSetupPwdBox.Text;
                UpdateSessionPwdLabel();
                _statusCallback(string.IsNullOrEmpty(_sessionSetupPassword)
                    ? "تم مسح كلمة مرور البايوس من الذاكرة."
                    : "تم اعتماد كلمة مرور البايوس للجلسة الحالية فقط (في الذاكرة ولن تُحفظ على القرص).", false);
            },
            135);
        var clearPwdBtn = NvdaHelper.CreateAccessibleButton(
            "مسح من الذاكرة",
            "إزالة كلمة مرور البايوس من الذاكرة المؤقتة",
            (_, _) =>
            {
                _sessionSetupPassword = null;
                _sessionSetupPwdBox.Text = string.Empty;
                UpdateSessionPwdLabel();
                _statusCallback("تم مسح كلمة مرور البايوس من الذاكرة.", false);
            },
            135);
        pwdRow.Controls.AddRange([_sessionSetupPwdBox, setPwdBtn, clearPwdBtn]);

        _sessionPwdStatusLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "حالة كلمة مرور الجلسة"
        };
        UpdateSessionPwdLabel();

        pwdLayout.Controls.Add(pwdRow, 0, 0);
        pwdLayout.Controls.Add(_sessionPwdStatusLabel, 0, 1);
        pwdGroup.Controls.Add(pwdLayout);
        layout.Controls.Add(pwdGroup, 0, 1);

        // مجموعة النسخ الاحتياطي والاستعادة
        var backupGroup = new GroupBox
        {
            Text = "النسخ الاحتياطي والاستعادة الكاملة لإعدادات البايوس",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 4, 8, 4)
        };
        var backupFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var exportBtn = NvdaHelper.CreateAccessibleButton(
            "حفظ نسخة احتياطية كاملة (.ini)",
            "تصدير جميع إعدادات البايوس الحالية إلى ملف نسخة احتياطية قياسي من ديل",
            async (_, _) => await ExportBackupAsync(),
            235);
        var importBtn = NvdaHelper.CreateAccessibleButton(
            "استعادة من نسخة احتياطية (.ini)",
            "استعادة إعدادات البايوس من ملف نسخة احتياطية محفوظ مسبقاً",
            async (_, _) => await ImportBackupAsync(),
            235);
        backupFlow.Controls.AddRange([exportBtn, importBtn]);
        backupGroup.Controls.Add(backupFlow);
        layout.Controls.Add(backupGroup, 0, 2);

        panel.Controls.Add(layout);
        return panel;
    }

    private void UpdateSessionPwdLabel()
    {
        if (_sessionPwdStatusLabel == null) return;
        _sessionPwdStatusLabel.Text = string.IsNullOrEmpty(_sessionSetupPassword)
            ? "لم يتم إدخال كلمة مرور للجلسة حالياً (اتركها فارغة إذا لم يكن على البايوس كلمة مرور)."
            : "تم إدخال كلمة مرور البايوس للجلسة الحالية (محفوظة مؤقتاً في الذاكرة فقط).";
    }

    private (Control Content, Action Refresh) BuildOptionsCategoryPage(
        List<DellBiosLiveOption> sourceOptions,
        bool enableSearchBox,
        string pageNameAr)
    {
        var panel = new Panel { Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = enableSearchBox ? 3 : 2
        };

        int row = 0;
        TextBox? searchBox = null;

        if (enableSearchBox)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            var searchBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            var searchLbl = new Label
            {
                Text = "بحث فوري:",
                AutoSize = true,
                Padding = new Padding(0, 7, 0, 0),
                AccessibleName = "بحث في خيارات البايوس"
            };
            searchBox = new TextBox
            {
                Width = 380,
                AccessibleName = "مربع البحث في خيارات بايوس ديل",
                AccessibleDescription = "اكتب كلمة بالعربية أو اسم الخيار بالإنجليزية لتصفية الخيارات المدعومة فوراً"
            };
            var clearSearchBtn = NvdaHelper.CreateAccessibleButton("مسح البحث", "إظهار كل الخيارات المدعومة", (_, _) => searchBox.Clear(), 110);
            searchBar.Controls.AddRange([searchLbl, searchBox, clearSearchBtn]);
            layout.Controls.Add(searchBar, 0, row++);
        }

        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 215));

        var listView = NvdaHelper.CreateAccessibleListView(
            $"قائمة خيارات {pageNameAr}",
            "تصفح خيارات البايوس بالأسهم لقراءة شرحها وتجهيز تعديلها بالأسفل");
        listView.Columns.Add("الخيار", 285);
        listView.Columns.Add("القيمة الحالية", 185);
        listView.Columns.Add("القيمة الجديدة (غير محفوظة)", 190);
        listView.Columns.Add("الحساسية", 110);
        listView.Columns.Add("الرمز", 145);

        // لوحة التفاصيل والتعديل للخيار المحدد
        var editorGroup = new GroupBox
        {
            Text = "تفاصيل الخيار المحدد وتجهيز التعديل",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 4, 8, 4),
            AccessibleName = "تفاصيل وتعديل الخيار المحدد"
        };
        var editorLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        editorLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        editorLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var detailsBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "شرح الخيار والتحذيرات",
            Text = "اختر أي خيار من القائمة أعلاه لقراءة شرحه الكامل وتحذيراته وتجهيز تعديله."
        };

        var controlsRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0)
        };

        var valueLabel = new Label
        {
            Text = "القيمة الجديدة:",
            AutoSize = true,
            Padding = new Padding(0, 7, 0, 0)
        };

        var valueCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 270,
            Visible = true,
            Enabled = false,
            AccessibleName = "اختيار القيمة الجديدة للخيار"
        };

        // قائمتان منسدلتان لنسبتي البدء والتوقف عند اختيار وضع الشحن المخصص للبطارية (Custom:Start-Stop)
        var customStartLabel = new Label
        {
            Text = "بدء الشحن:",
            AutoSize = true,
            Padding = new Padding(0, 7, 0, 0),
            Visible = false
        };
        var customStartCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 78,
            Visible = false,
            AccessibleName = "نسبة بدء الشحن المخصص للبطارية"
        };
        for (int p = 50; p <= 95; p++)
            customStartCombo.Items.Add(new ValueChoiceItem(p.ToString(), $"{p}%"));

        var customStopLabel = new Label
        {
            Text = "إيقاف عند:",
            AutoSize = true,
            Padding = new Padding(0, 7, 0, 0),
            Visible = false
        };
        var customStopCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 78,
            Visible = false,
            AccessibleName = "نسبة إيقاف الشحن المخصص للبطارية"
        };
        for (int p = 55; p <= 100; p++)
            customStopCombo.Items.Add(new ValueChoiceItem(p.ToString(), $"{p}%"));

        var valueText = new TextBox
        {
            Width = 270,
            Visible = false,
            AccessibleName = "كتابة القيمة النصية الجديدة للخيار"
        };

        var stageBtn = NvdaHelper.CreateAccessibleButton(
            "تجهيز التعديل",
            "إضافة هذا التعديل إلى قائمة التعديلات المعلّقة لحفظها لاحقاً دفعة واحدة",
            (_, _) => { },
            135);
        stageBtn.Enabled = false;

        var passwordDialogBtn = NvdaHelper.CreateAccessibleButton(
            "تعيين / إزالة كلمة المرور...",
            "فتح نافذة تعيين أو تغيير أو إزالة كلمة المرور في البايوس مع التحذير الكامل",
            (_, _) => { },
            215);
        passwordDialogBtn.Visible = false;

        var revertSinglePendingBtn = NvdaHelper.CreateAccessibleButton(
            "إلغاء تعديل هذا الخيار",
            "إزالة التعديل المعلّق لهذا الخيار وإعادته لقيمته الحالية",
            (_, _) => { },
            165);
        revertSinglePendingBtn.Enabled = false;

        controlsRow.Controls.AddRange(
        [
            valueLabel, valueCombo,
            customStartLabel, customStartCombo,
            customStopLabel, customStopCombo,
            valueText, stageBtn, passwordDialogBtn, revertSinglePendingBtn
        ]);
        editorLayout.Controls.Add(detailsBox, 0, 0);
        editorLayout.Controls.Add(controlsRow, 0, 1);
        editorGroup.Controls.Add(editorLayout);

        var displayedOptions = new List<DellBiosLiveOption>();
        DellBiosLiveOption? selectedOption = null;

        void UpdateBatteryCustomVisibility()
        {
            bool showCustom = selectedOption?.ValueKind == DellBiosValueKind.PrimaryBatteryCharge &&
                              valueCombo.Visible &&
                              valueCombo.SelectedItem is ValueChoiceItem ch &&
                              ch.RawValue.Equals("custom", StringComparison.OrdinalIgnoreCase);

            customStartLabel.Visible = showCustom;
            customStartCombo.Visible = showCustom;
            customStopLabel.Visible = showCustom;
            customStopCombo.Visible = showCustom;
        }

        valueCombo.SelectedIndexChanged += (_, _) => UpdateBatteryCustomVisibility();

        void PopulateList()
        {
            var query = searchBox?.Text.Trim() ?? string.Empty;
            var prevToken = selectedOption?.Token;

            displayedOptions.Clear();
            foreach (var opt in sourceOptions)
            {
                if (query.Length == 0 ||
                    opt.TitleAr.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    opt.Token.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    opt.DescriptionAr.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    opt.CurrentValue.Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    displayedOptions.Add(opt);
                }
            }

            listView.BeginUpdate();
            listView.Items.Clear();
            int reselectIdx = -1;
            for (int i = 0; i < displayedOptions.Count; i++)
            {
                var opt = displayedOptions[i];
                var item = new ListViewItem(opt.TitleAr);
                item.SubItems.Add(opt.ValueKind == DellBiosValueKind.Password
                    ? opt.CurrentValue
                    : DellBiosCatalog.TranslateValueAr(opt.CurrentValue, opt.Metadata));
                item.SubItems.Add(opt.HasPendingChange
                    ? (opt.ValueKind == DellBiosValueKind.Password
                        ? (string.IsNullOrEmpty(opt.PendingValue) ? "إزالة كلمة المرور (غير محفوظ)" : "تحديث كلمة المرور (غير محفوظ)")
                        : DellBiosCatalog.TranslateValueAr(opt.PendingValue, opt.Metadata))
                    : "—");
                item.SubItems.Add(opt.IsReadOnly ? "للقراءة فقط" : DellBiosCatalog.GetRiskLevelAr(opt.RiskLevel));
                item.SubItems.Add(opt.Token);
                item.Tag = opt;
                listView.Items.Add(item);

                if (prevToken != null && opt.Token.Equals(prevToken, StringComparison.OrdinalIgnoreCase))
                    reselectIdx = i;
            }
            listView.EndUpdate();

            if (reselectIdx >= 0 && reselectIdx < listView.Items.Count)
            {
                listView.Items[reselectIdx].Selected = true;
                listView.Items[reselectIdx].Focused = true;
            }
        }

        void RefreshSingleRow(DellBiosLiveOption opt)
        {
            foreach (ListViewItem item in listView.Items)
            {
                if (ReferenceEquals(item.Tag, opt))
                {
                    item.SubItems[1].Text = opt.ValueKind == DellBiosValueKind.Password
                        ? opt.CurrentValue
                        : DellBiosCatalog.TranslateValueAr(opt.CurrentValue, opt.Metadata);
                    item.SubItems[2].Text = opt.HasPendingChange
                        ? (opt.ValueKind == DellBiosValueKind.Password
                            ? (string.IsNullOrEmpty(opt.PendingValue) ? "إزالة كلمة المرور (غير محفوظ)" : "تحديث كلمة المرور (غير محفوظ)")
                            : DellBiosCatalog.TranslateValueAr(opt.PendingValue, opt.Metadata))
                        : "—";
                    break;
                }
            }
        }

        async Task BindSelectedOptionAsync(DellBiosLiveOption? opt)
        {
            selectedOption = opt;
            if (opt == null)
            {
                detailsBox.Text = "اختر أي خيار من القائمة أعلاه لقراءة شرحه الكامل وتحذيراته وتجهيز تعديله من القائمة المنسدلة.";
                valueCombo.Enabled = false;
                valueText.Visible = false;
                customStartLabel.Visible = false;
                customStartCombo.Visible = false;
                customStopLabel.Visible = false;
                customStopCombo.Visible = false;
                passwordDialogBtn.Visible = false;
                stageBtn.Enabled = false;
                revertSinglePendingBtn.Enabled = false;
                return;
            }

            if (!opt.IsSupportedValuesLoaded && !string.IsNullOrWhiteSpace(_cctkExePath) &&
                opt.ValueKind is not (DellBiosValueKind.Password or DellBiosValueKind.FreeText or DellBiosValueKind.ReadOnly))
            {
                detailsBox.Text = $"جاري قراءة القيم المدعومة للخيار ({opt.TitleAr}) من بايوس جهازك...";
                await _biosService.LoadOptionHelpAsync(_cctkExePath, opt);
                if (_lastScan != null && _lastScan.Success)
                    DellBiosService.SaveScanCache(_settingsStore.DataDirectory, _lastScan);
                if (!ReferenceEquals(selectedOption, opt))
                    return; // المستخدم انتقل لخيار آخر
            }

            var sb = new StringBuilder();
            sb.AppendLine($"الخيار: {opt.TitleAr}  ({opt.Token})");
            sb.AppendLine($"القيمة الحالية: {(opt.ValueKind == DellBiosValueKind.Password ? opt.CurrentValue : DellBiosCatalog.TranslateValueAr(opt.CurrentValue, opt.Metadata))}");
            if (opt.HasPendingChange)
            {
                var pendingDisp = opt.ValueKind == DellBiosValueKind.Password
                    ? (string.IsNullOrEmpty(opt.PendingValue) ? "إزالة كلمة المرور" : "تعيين/تغيير كلمة المرور")
                    : DellBiosCatalog.TranslateValueAr(opt.PendingValue, opt.Metadata);
                sb.AppendLine($"القيمة الجديدة المجهّزة (لم تُحفظ بعد): {pendingDisp}");
            }
            sb.AppendLine($"الشرح: {opt.DescriptionAr}");
            if (!string.IsNullOrWhiteSpace(opt.RawHelpDescription) && opt.IsCataloged)
            {
                sb.AppendLine($"وصف ديل الرسمي: {opt.RawHelpDescription}");
            }
            sb.AppendLine($"مستوى الحساسية: {(opt.IsReadOnly ? "للقراءة فقط من البايوس" : DellBiosCatalog.GetRiskLevelAr(opt.RiskLevel))} | يحتاج إعادة تشغيل: {(opt.RequiresRestart ? "نعم" : "لا")}");
            if (!string.IsNullOrWhiteSpace(opt.WarningAr))
            {
                sb.AppendLine($"تحذير وتوضيح: {opt.WarningAr}");
            }

            detailsBox.Text = sb.ToString();
            revertSinglePendingBtn.Enabled = opt.HasPendingChange;

            customStartLabel.Visible = false;
            customStartCombo.Visible = false;
            customStopLabel.Visible = false;
            customStopCombo.Visible = false;

            if (opt.IsReadOnly)
            {
                valueLabel.Visible = false;
                valueCombo.Visible = false;
                valueText.Visible = false;
                stageBtn.Visible = false;
                passwordDialogBtn.Visible = false;
                return;
            }

            if (opt.ValueKind == DellBiosValueKind.Password)
            {
                valueLabel.Visible = false;
                valueCombo.Visible = false;
                valueText.Visible = false;
                stageBtn.Visible = false;
                passwordDialogBtn.Visible = true;
                passwordDialogBtn.Enabled = true;
                return;
            }

            valueLabel.Visible = true;
            passwordDialogBtn.Visible = false;
            stageBtn.Visible = true;
            stageBtn.Enabled = true;

            if (opt.ValueKind == DellBiosValueKind.FreeText)
            {
                valueCombo.Visible = false;
                valueText.Visible = true;
                valueText.Enabled = true;
                valueText.Text = opt.EffectiveValue;
                return;
            }

            if (opt.ValueKind == DellBiosValueKind.PrimaryBatteryCharge)
            {
                valueText.Visible = false;
                valueCombo.Visible = true;
                valueCombo.Enabled = true;
                valueCombo.Items.Clear();

                var modes = opt.SupportedValues.Count > 0
                    ? opt.SupportedValues
                    : (opt.Metadata?.CommonValues.ToList() ?? ["Adaptive", "Standard", "ExpressCharge", "PrimAcUse", "Custom"]);

                var eff = opt.EffectiveValue.Trim();
                bool isCustom = eff.StartsWith("custom:", StringComparison.OrdinalIgnoreCase) ||
                                eff.Equals("custom", StringComparison.OrdinalIgnoreCase);

                int targetIdx = 0;
                for (int i = 0; i < modes.Count; i++)
                {
                    var m = modes[i];
                    valueCombo.Items.Add(new ValueChoiceItem(m, DellBiosCatalog.TranslateValueAr(m, opt.Metadata)));
                    if ((isCustom && m.Equals("custom", StringComparison.OrdinalIgnoreCase)) ||
                        (!isCustom && m.Equals(eff, StringComparison.OrdinalIgnoreCase)))
                    {
                        targetIdx = i;
                    }
                }

                // استخراج نسبتي البدء والإيقاف الحالية إذا كانت القيمة Custom:90-97
                int startPct = 80;
                int stopPct = 90;
                if (eff.StartsWith("custom:", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = eff["custom:".Length..].Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    if (parts.Length == 2 &&
                        int.TryParse(parts[0], out int sVal) &&
                        int.TryParse(parts[1], out int eVal))
                    {
                        startPct = Math.Clamp(sVal, 50, 95);
                        stopPct = Math.Clamp(eVal, 55, 100);
                    }
                }

                SelectComboByRawValue(customStartCombo, startPct.ToString());
                SelectComboByRawValue(customStopCombo, stopPct.ToString());

                if (valueCombo.Items.Count > 0)
                    valueCombo.SelectedIndex = targetIdx;

                UpdateBatteryCustomVisibility();
                return;
            }

            // جميع الخيارات التحريرية الأخرى (EnumChoice / NumericRange): قائمة منسدلة دوماً
            var dropdownValues = opt.SupportedValues.Count > 0
                ? opt.SupportedValues
                : DellBiosService.InferFallbackValues(opt.CurrentValue, opt.Metadata);

            if (dropdownValues.Count > 0)
            {
                valueText.Visible = false;
                valueCombo.Visible = true;
                valueCombo.Enabled = true;
                valueCombo.Items.Clear();

                int targetIdx = 0;
                for (int i = 0; i < dropdownValues.Count; i++)
                {
                    var rawVal = dropdownValues[i];
                    var display = DellBiosCatalog.TranslateValueAr(rawVal, opt.Metadata);
                    valueCombo.Items.Add(new ValueChoiceItem(rawVal, display));
                    if (DellBiosLiveOption.AreValuesEquivalent(rawVal, opt.EffectiveValue))
                        targetIdx = i;
                }
                if (valueCombo.Items.Count > 0)
                    valueCombo.SelectedIndex = targetIdx;
            }
            else
            {
                valueCombo.Visible = false;
                valueText.Visible = true;
                valueText.Enabled = true;
                valueText.Text = opt.EffectiveValue;
            }
        }

        stageBtn.Click += (_, _) =>
        {
            if (selectedOption == null || selectedOption.IsReadOnly)
                return;

            string newValue;
            if (selectedOption.ValueKind == DellBiosValueKind.PrimaryBatteryCharge &&
                valueCombo.Visible &&
                valueCombo.SelectedItem is ValueChoiceItem modeChoice)
            {
                if (modeChoice.RawValue.Equals("custom", StringComparison.OrdinalIgnoreCase))
                {
                    int startPct = int.TryParse((customStartCombo.SelectedItem as ValueChoiceItem)?.RawValue, out var s) ? s : 80;
                    int stopPct = int.TryParse((customStopCombo.SelectedItem as ValueChoiceItem)?.RawValue, out var e) ? e : 90;
                    if (stopPct < startPct + 5)
                    {
                        MessageBox.Show(
                            this,
                            "يجب أن تكون نسبة إيقاف الشحن أكبر من نسبة بدء الشحن بمقدار 5% على الأقل (مثلاً بدء 80% وإيقاف 90%).",
                            "تنبيه حدود شحن البطارية",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                        return;
                    }
                    newValue = $"Custom:{startPct}-{stopPct}";
                }
                else
                {
                    newValue = modeChoice.RawValue;
                }
            }
            else
            {
                newValue = valueCombo.Visible && valueCombo.SelectedItem is ValueChoiceItem choice
                    ? choice.RawValue
                    : valueText.Text.Trim();
            }

            if (DellBiosLiveOption.AreValuesEquivalent(newValue, selectedOption.CurrentValue))
            {
                selectedOption.PendingValue = null;
                RefreshSingleRow(selectedOption);
                UpdatePendingBar();
                revertSinglePendingBtn.Enabled = false;
                _statusCallback($"تم إرجاع الخيار «{selectedOption.TitleAr}» لقيمته الحالية (لا يوجد تغيير معلّق).", false);
                return;
            }

            selectedOption.PendingValue = newValue;
            RefreshSingleRow(selectedOption);
            UpdatePendingBar();
            revertSinglePendingBtn.Enabled = true;

            var disp = DellBiosCatalog.TranslateValueAr(newValue, selectedOption.Metadata);
            var riskHint = selectedOption.RiskLevel == DellBiosRiskLevel.High
                ? " — تنبيه: هذا خيار عالي الحساسية؛ ستظهر تفاصيل التحذير الكاملة قبل الحفظ."
                : string.Empty;
            _statusCallback($"تم تجهيز تعديل «{selectedOption.TitleAr}» إلى «{disp}» (غير محفوظ بعد){riskHint}", false);
            _ = BindSelectedOptionAsync(selectedOption);
        };

        passwordDialogBtn.Click += (_, _) =>
        {
            if (selectedOption == null) return;
            var res = PromptBiosPasswordChange(selectedOption);
            if (!res.Confirmed) return;

            selectedOption.PendingValue = res.NewPasswordValue;
            RefreshSingleRow(selectedOption);
            UpdatePendingBar();
            revertSinglePendingBtn.Enabled = true;
            _statusCallback(string.IsNullOrEmpty(res.NewPasswordValue)
                ? $"تم تجهيز إزالة «{selectedOption.TitleAr}» (غير محفوظ بعد)."
                : $"تم تجهيز تعيين/تغيير «{selectedOption.TitleAr}» (غير محفوظ بعد).", false);
            _ = BindSelectedOptionAsync(selectedOption);
        };

        revertSinglePendingBtn.Click += (_, _) =>
        {
            if (selectedOption == null) return;
            selectedOption.PendingValue = null;
            RefreshSingleRow(selectedOption);
            UpdatePendingBar();
            _statusCallback($"تم إلغاء التعديل المعلّق للخيار «{selectedOption.TitleAr}».", false);
            _ = BindSelectedOptionAsync(selectedOption);
        };

        listView.SelectedIndexChanged += async (_, _) =>
        {
            if (listView.SelectedItems.Count == 0)
            {
                await BindSelectedOptionAsync(null);
                return;
            }

            if (listView.SelectedItems[0].Tag is DellBiosLiveOption opt)
                await BindSelectedOptionAsync(opt);
        };

        if (searchBox != null)
        {
            searchBox.TextChanged += (_, _) => PopulateList();
        }

        Action refreshAction = () =>
        {
            PopulateList();
            if (selectedOption != null)
                _ = BindSelectedOptionAsync(selectedOption);
        };
        _refreshOptionListActions.Add(refreshAction);

        PopulateList();

        layout.Controls.Add(listView, 0, row++);
        layout.Controls.Add(editorGroup, 0, row);
        panel.Controls.Add(layout);
        return (panel, refreshAction);
    }

    private Control BuildBootOrderPage()
    {
        var panel = new Panel { Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var modeBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var modeLabel = new Label
        {
            Text = "وضع الإقلاع النشط (Active Boot List):",
            AutoSize = true,
            Padding = new Padding(0, 7, 0, 0)
        };
        _bootModeCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 220,
            AccessibleName = "وضع الإقلاع النشط UEFI أو Legacy"
        };
        _bootModeCombo.Items.Add(new ValueChoiceItem("uefi", "UEFI — الحديث (موصى به)"));
        _bootModeCombo.Items.Add(new ValueChoiceItem("legacy", "Legacy — التقليدي"));
        _bootModeCombo.SelectedIndex = string.Equals(_workingBootOrder?.ActiveBootList, "legacy", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        _bootModeCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_workingBootOrder == null || _bootModeCombo.SelectedItem is not ValueChoiceItem c) return;
            if (!c.RawValue.Equals(_workingBootOrder.ActiveBootList, StringComparison.OrdinalIgnoreCase))
            {
                _workingBootOrder.ActiveBootList = c.RawValue;
                _bootOrderModified = true;
                UpdatePendingBar();
            }
        };
        modeBar.Controls.AddRange([modeLabel, _bootModeCombo]);

        _bootOrderList = NvdaHelper.CreateAccessibleListView(
            "قائمة ترتيب أجهزة الإقلاع",
            "استخدم أزرار التحريك لأعلى ولأسفل وتبديل التفعيل لتعديل ترتيب الإقلاع ثم احفظ التغييرات");
        _bootOrderList.Columns.Add("الترتيب", 75);
        _bootOrderList.Columns.Add("الحالة", 100);
        _bootOrderList.Columns.Add("النوع", 95);
        _bootOrderList.Columns.Add("اسم الجهاز", 420);
        _bootOrderList.Columns.Add("الرمز", 130);

        RefreshBootOrderListView();

        var btns = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        var moveUpBtn = NvdaHelper.CreateAccessibleButton("تحريك لأعلى", "تقديم جهاز الإقلاع المحدد درجة للأعلى", (_, _) => MoveSelectedBootItem(-1), 130);
        var moveDownBtn = NvdaHelper.CreateAccessibleButton("تحريك لأسفل", "تأخير جهاز الإقلاع المحدد درجة للأسفل", (_, _) => MoveSelectedBootItem(+1), 130);
        var toggleBtn = NvdaHelper.CreateAccessibleButton("تبديل التفعيل / التعطيل", "تفعيل أو تعطيل جهاز الإقلاع المحدد", (_, _) => ToggleSelectedBootItem(), 185);
        btns.Controls.AddRange([moveUpBtn, moveDownBtn, toggleBtn]);

        layout.Controls.Add(modeBar, 0, 0);
        layout.Controls.Add(_bootOrderList, 0, 1);
        layout.Controls.Add(btns, 0, 2);
        panel.Controls.Add(layout);
        return panel;
    }

    private void RefreshBootOrderListView(int reselectIndex = -1)
    {
        if (_bootOrderList == null || _workingBootOrder == null) return;

        _bootOrderList.BeginUpdate();
        _bootOrderList.Items.Clear();
        for (int i = 0; i < _workingBootOrder.Items.Count; i++)
        {
            var b = _workingBootOrder.Items[i];
            b.OrderNumber = i + 1;
            var row = new ListViewItem(b.OrderNumber.ToString());
            row.SubItems.Add(b.IsEnabled ? "مفعّل" : "معطّل");
            row.SubItems.Add(b.DeviceType);
            row.SubItems.Add(b.Name);
            row.SubItems.Add(b.DeviceKey);
            _bootOrderList.Items.Add(row);
        }
        _bootOrderList.EndUpdate();

        if (reselectIndex >= 0 && reselectIndex < _bootOrderList.Items.Count)
        {
            _bootOrderList.Items[reselectIndex].Selected = true;
            _bootOrderList.Items[reselectIndex].Focused = true;
            _bootOrderList.EnsureVisible(reselectIndex);
        }
    }

    private void MoveSelectedBootItem(int delta)
    {
        if (_bootOrderList == null || _workingBootOrder == null || _bootOrderList.SelectedIndices.Count == 0)
            return;

        int idx = _bootOrderList.SelectedIndices[0];
        int target = idx + delta;
        if (target < 0 || target >= _workingBootOrder.Items.Count)
            return;

        (_workingBootOrder.Items[idx], _workingBootOrder.Items[target]) = (_workingBootOrder.Items[target], _workingBootOrder.Items[idx]);
        _bootOrderModified = true;
        RefreshBootOrderListView(target);
        UpdatePendingBar();
        _statusCallback($"تم تحريك «{_workingBootOrder.Items[target].Name}» إلى الترتيب {target + 1} (غير محفوظ بعد).", false);
    }

    private void ToggleSelectedBootItem()
    {
        if (_bootOrderList == null || _workingBootOrder == null || _bootOrderList.SelectedIndices.Count == 0)
            return;

        int idx = _bootOrderList.SelectedIndices[0];
        var item = _workingBootOrder.Items[idx];
        item.IsEnabled = !item.IsEnabled;
        _bootOrderModified = true;
        RefreshBootOrderListView(idx);
        UpdatePendingBar();
        _statusCallback($"تم {(item.IsEnabled ? "تفعيل" : "تعطيل")} «{item.Name}» في قائمة الإقلاع (غير محفوظ بعد).", false);
    }

    private List<DellBiosPendingChange> GetPendingOptionChanges()
    {
        if (_lastScan == null) return [];

        return _lastScan.Options
            .Where(o => o.HasPendingChange && !o.IsReadOnly)
            .Select(o => new DellBiosPendingChange
            {
                Token = o.Token,
                TitleAr = o.TitleAr,
                OldValue = o.CurrentValue,
                NewValue = o.PendingValue ?? string.Empty,
                OldValueDisplayAr = o.ValueKind == DellBiosValueKind.Password
                    ? o.CurrentValue
                    : DellBiosCatalog.TranslateValueAr(o.CurrentValue, o.Metadata),
                NewValueDisplayAr = o.ValueKind == DellBiosValueKind.Password
                    ? (string.IsNullOrEmpty(o.PendingValue) ? "إزالة كلمة المرور" : "كلمة مرور جديدة")
                    : DellBiosCatalog.TranslateValueAr(o.PendingValue, o.Metadata),
                RiskLevel = o.RiskLevel,
                WarningAr = o.WarningAr,
                RequiresRestart = o.RequiresRestart,
                IsReversible = o.IsReversible,
                IsPasswordChange = o.ValueKind == DellBiosValueKind.Password
            })
            .ToList();
    }

    private void UpdatePendingBar()
    {
        int pendingCount = GetPendingOptionChanges().Count + (_bootOrderModified ? 1 : 0);
        _applyAllBtn.Enabled = pendingCount > 0 && !_isBusy;
        _discardAllBtn.Enabled = pendingCount > 0 && !_isBusy;

        if (_isBusy)
            return;

        string cacheHint = _lastScan != null && _lastScan.Success
            ? $" | آخر تحميل: {_lastScan.ScannedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm}"
            : string.Empty;

        _pendingSummaryLabel.Text = pendingCount == 0
            ? $"لا توجد تعديلات غير محفوظة{cacheHint}"
            : $"لديك {pendingCount} تعديل غير محفوظ — اضغط «حفظ وتطبيق التعديلات»{cacheHint}";
    }

    private void DiscardAllPendingChanges(bool announce)
    {
        if (_lastScan != null)
        {
            foreach (var opt in _lastScan.Options)
                opt.PendingValue = null;

            _workingBootOrder = _lastScan.BootOrder.Clone();
            _bootOrderModified = false;
            RefreshBootOrderListView();
            if (_bootModeCombo != null)
                _bootModeCombo.SelectedIndex = string.Equals(_workingBootOrder.ActiveBootList, "legacy", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        foreach (var refresh in _refreshOptionListActions)
            refresh();

        UpdatePendingBar();
        if (announce)
            _statusCallback("تم إلغاء جميع التعديلات غير المحفوظة والعودة إلى القيم الحالية في البايوس.", false);
    }

    private async Task ReviewAndApplyAllAsync()
    {
        if (_isBusy || string.IsNullOrWhiteSpace(_cctkExePath) || _lastScan == null)
            return;

        var pending = GetPendingOptionChanges();
        bool hasBootChange = _bootOrderModified && _workingBootOrder != null;

        if (pending.Count == 0 && !hasBootChange)
            return;

        // بناء تقرير مراجعة شامل بكل التعديلات والتحذيرات (بدون منع المستخدم أبداً)
        var sb = new StringBuilder();
        sb.AppendLine("ملخص التعديلات التي ستُحفظ الآن في بايوس ديل:");
        sb.AppendLine();

        foreach (var c in pending)
        {
            sb.AppendLine($"• {c.TitleAr} ({c.Token}): من [{c.OldValueDisplayAr}] إلى [{c.NewValueDisplayAr}]");
            if (!string.IsNullOrWhiteSpace(c.WarningAr))
            {
                sb.AppendLine($"  [{DellBiosCatalog.GetRiskLevelAr(c.RiskLevel)}] {c.WarningAr}");
            }
        }

        if (hasBootChange && _workingBootOrder != null)
        {
            sb.AppendLine($"• ترتيب الإقلاع (Boot Order): وضع [{_workingBootOrder.ActiveBootList.ToUpperInvariant()}] — {_workingBootOrder.Items.Count} جهاز");
            if (!string.Equals(_workingBootOrder.ActiveBootList, _lastScan.BootOrder.ActiveBootList, StringComparison.OrdinalIgnoreCase))
            {
                sb.AppendLine("  [تحذير حساس جداً] تغيير وضع الإقلاع بين UEFI وLegacy قد يمنع إقلاع ويندوز حتى تعيده لوضعه السابق.");
            }
        }

        bool anyRestart = hasBootChange || pending.Any(p => p.RequiresRestart);
        if (anyRestart)
        {
            sb.AppendLine();
            sb.AppendLine("ملاحظة: بعض أو كل هذه التغييرات تتطلب إعادة تشغيل الجهاز ليبدأ مفعولها الفعلي.");
        }

        if (_lastScan.IsSetupPasswordSet && string.IsNullOrEmpty(_sessionSetupPassword))
        {
            sb.AppendLine();
            sb.AppendLine("تنبيه: بايوس جهازك محمي بكلمة مرور إعدادات (Setup Password) ولم تدخلها بعد في «نظرة عامة». قد يرفض البايوس التعديل حتى تدخلها.");
        }

        var confirm = SafetyConfirmDialog.ConfirmWithOptions(
            this,
            "مراجعة وحفظ تعديلات بايوس ديل",
            sb.ToString(),
            "نعم، حفظ وتطبيق على البايوس",
            new SafetyDialogOption("auto_backup", "حفظ نسخة احتياطية كاملة تلقائياً للبايوس قبل التطبيق (موصى به)", DefaultChecked: true));

        if (!confirm.Confirmed)
            return;

        _isBusy = true;
        UpdatePendingBar();
        _reloadBiosBtn.Enabled = false;
        _statusCallback("جاري تطبيق تعديلات البايوس عبر أداة ديل الرسمية...", false);

        try
        {
            if (confirm.GetOption("auto_backup", fallback: true))
            {
                var backupDir = Path.Combine(_settingsStore.DataDirectory, "DellBiosBackups");
                Directory.CreateDirectory(backupDir);
                var autoBackupFile = Path.Combine(backupDir, $"bios-backup-{DateTime.Now:yyyyMMdd-HHmmss}.ini");
                await _biosService.ExportBackupIniAsync(_cctkExePath, autoBackupFile);
            }

            var reportSb = new StringBuilder();
            bool anyRestartDone = false;
            bool anyFailure = false;
            var succeededMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var failedPendingMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (pending.Count > 0)
            {
                var batch = await _biosService.ApplyPendingChangesAsync(
                    _cctkExePath,
                    pending,
                    _sessionSetupPassword,
                    _settings,
                    _settingsStore,
                    _rollbackService,
                    _logger);

                reportSb.AppendLine(batch.MessageAr);
                reportSb.AppendLine();
                foreach (var item in batch.Items)
                {
                    reportSb.AppendLine($"• {item.TitleAr}: {(item.Success ? "نجح" : "فشل")} — {item.MessageAr}");
                    if (item.Success)
                        succeededMap[item.Token] = item.NewValue;
                    else
                        failedPendingMap[item.Token] = item.NewValue;
                }

                anyRestartDone |= batch.RequiresRestart;
                anyFailure |= !batch.Success;
            }

            bool bootSucceeded = false;
            if (hasBootChange && _workingBootOrder != null)
            {
                var bootRes = await _biosService.ApplyBootOrderAsync(
                    _cctkExePath,
                    _workingBootOrder,
                    _lastScan.BootOrder.ActiveBootList,
                    _sessionSetupPassword,
                    _logger);

                reportSb.AppendLine();
                reportSb.AppendLine($"• ترتيب الإقلاع: {(bootRes.Success ? "نجح" : "فشل")} — {bootRes.MessageAr}");
                if (bootRes.Success)
                {
                    anyRestartDone = true;
                    bootSucceeded = true;
                }
                else
                {
                    anyFailure = true;
                }
            }

            if (anyRestartDone)
            {
                reportSb.AppendLine();
                reportSb.AppendLine("مهم: يرجى إعادة تشغيل الجهاز في أقرب وقت لتفعيل التعديلات الجديدة في البايوس.");
            }

            // تحديث القيم المطبّقة مباشرة في النتائج المحفوظة دون إعادة تحميل كامل البايوس
            if (_lastScan != null)
            {
                foreach (var opt in _lastScan.Options)
                {
                    if (succeededMap.TryGetValue(opt.Token, out var appliedVal))
                    {
                        opt.CurrentValue = opt.ValueKind == DellBiosValueKind.Password
                            ? (string.IsNullOrEmpty(appliedVal) ? "غير مضبوطة" : "مضبوطة")
                            : appliedVal;
                        opt.PendingValue = null;
                    }
                    else if (failedPendingMap.TryGetValue(opt.Token, out var retryVal))
                    {
                        opt.PendingValue = retryVal;
                    }
                }

                if (bootSucceeded && _workingBootOrder != null)
                {
                    _lastScan.BootOrder.ActiveBootList = _workingBootOrder.ActiveBootList;
                    _lastScan.BootOrder.Items.Clear();
                    _lastScan.BootOrder.Items.AddRange(_workingBootOrder.Items.Select(i => i.Clone()));
                    _bootOrderModified = false;
                }

                DellBiosService.SaveScanCache(_settingsStore.DataDirectory, _lastScan);
            }

            foreach (var refresh in _refreshOptionListActions)
                refresh();
            _isBusy = false;
            UpdatePendingBar();

            var finalSummary = reportSb.ToString().Trim();
            _statusCallback(anyFailure
                ? "اكتمل تطبيق تعديلات البايوس مع وجود بعض الملاحظات أو الأخطاء."
                : (anyRestartDone
                    ? "تم حفظ جميع تعديلات البايوس بنجاح. يرجى إعادة تشغيل الجهاز لتفعيلها."
                    : "تم حفظ جميع تعديلات البايوس بنجاح."),
                anyFailure);

            MessageBox.Show(
                this,
                finalSummary,
                anyFailure ? "نتيجة تطبيق تعديلات بايوس ديل (تنبيه)" : "تم حفظ تعديلات بايوس ديل بنجاح",
                MessageBoxButtons.OK,
                anyFailure ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
        finally
        {
            _isBusy = false;
            _reloadBiosBtn.Enabled = true;
            UpdatePendingBar();
        }
    }

    private async Task DownloadAndInstallAsync()
    {
        if (_isBusy) return;
        _isBusy = true;
        _lastAnnouncedDownloadBucket = -1;
        _autoInstallBtn.Enabled = false;
        _browseCctkBtn.Enabled = false;
        _recheckInstallBtn.Enabled = false;
        _cancelInstallBtn.Enabled = true;
        _installProgressBar.Value = 0;

        _installCts?.Dispose();
        _installCts = new CancellationTokenSource();

        try
        {
            var progress = new Progress<DellInstallProgress>(p =>
            {
                if (IsDisposed) return;
                _installProgressLabel.Text = p.StageAr;
                if (p.Percent >= 0)
                {
                    _installProgressBar.Style = ProgressBarStyle.Blocks;
                    _installProgressBar.Value = p.Percent;

                    int bucket = p.Percent / 20;
                    if (bucket != _lastAnnouncedDownloadBucket)
                    {
                        _lastAnnouncedDownloadBucket = bucket;
                        _statusCallback($"{p.StageAr} ({p.Percent}%)", false);
                    }
                }
                else
                {
                    _installProgressBar.Style = ProgressBarStyle.Marquee;
                    _statusCallback(p.StageAr, false);
                }
            });

            var res = await _biosService.DownloadAndInstallCctkAsync(progress, _installCts.Token);
            _installProgressBar.Style = ProgressBarStyle.Blocks;
            _installProgressLabel.Text = res.MessageAr;
            _logger.Append("بايوس ديل", "تثبيت Dell Command | Configure", res.Success, res.MessageAr);
            _statusCallback(res.MessageAr, !res.Success);

            if (res.Success)
            {
                _isBusy = false;
                await EnsureLoadedAsync(forceReload: true);
            }
            else
            {
                MessageBox.Show(this, res.MessageAr, "تنبيه تثبيت أداة ديل", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        finally
        {
            _isBusy = false;
            _autoInstallBtn.Enabled = true;
            _browseCctkBtn.Enabled = true;
            _recheckInstallBtn.Enabled = true;
            _cancelInstallBtn.Enabled = false;
        }
    }

    private async Task BrowseForCctkAsync()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "اختر ملف cctk.exe الخاص بأداة Dell Command | Configure",
            Filter = "Dell Command Configure (cctk.exe)|cctk.exe|ملفات تنفيذية (*.exe)|*.exe"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        _settings.CustomDellCctkPath = dlg.FileName;
        _settingsStore.Save(_settings);
        _statusCallback($"تم حفظ مسار أداة ديل: {dlg.FileName}", false);
        await EnsureLoadedAsync(forceReload: true);
    }

    private async Task ExportBackupAsync()
    {
        if (string.IsNullOrWhiteSpace(_cctkExePath)) return;

        using var dlg = new SaveFileDialog
        {
            Title = "حفظ نسخة احتياطية كاملة لإعدادات بايوس ديل",
            Filter = "ملف إعدادات ديل (*.ini)|*.ini",
            FileName = $"Dell-BIOS-Backup-{DateTime.Now:yyyyMMdd-HHmm}.ini"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var res = await _biosService.ExportBackupIniAsync(_cctkExePath, dlg.FileName);
        _logger.Append("بايوس ديل", "نسخ احتياطي كامل للبايوس", res.Success, res.MessageAr);
        _statusCallback(res.MessageAr, !res.Success);
        MessageBox.Show(this, res.MessageAr, res.Success ? "تم حفظ النسخة الاحتياطية" : "تعذر الحفظ",
            MessageBoxButtons.OK, res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private async Task ImportBackupAsync()
    {
        if (string.IsNullOrWhiteSpace(_cctkExePath)) return;

        using var dlg = new OpenFileDialog
        {
            Title = "اختر ملف النسخة الاحتياطية لإعدادات بايوس ديل (.ini)",
            Filter = "ملف إعدادات ديل (*.ini;*.cctk)|*.ini;*.cctk|كل الملفات (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        bool confirmed = SafetyConfirmDialog.Confirm(
            this,
            "تأكيد استعادة إعدادات البايوس من ملف",
            $"ستقوم الآن باستعادة جميع إعدادات البايوس من الملف:\r\n{dlg.FileName}\r\n\r\n" +
            "تحذير هام: سيتم تعديل جميع الخيارات الموجودة داخل الملف دفعة واحدة (بما فيها وضع التخزين أو Secure Boot إن تغيّرا منذ أخذ النسخة).\r\nهل تريد المتابعة؟",
            "نعم، استعادة الإعدادات");
        if (!confirmed) return;

        _statusCallback("جاري استعادة إعدادات بايوس ديل من النسخة الاحتياطية...", false);
        var res = await _biosService.ImportBackupIniAsync(_cctkExePath, dlg.FileName, _sessionSetupPassword);
        _logger.Append("بايوس ديل", "استعادة بايوس من ملف", res.Success, res.MessageAr);
        _statusCallback(res.MessageAr, !res.Success);
        MessageBox.Show(this, res.MessageAr, res.Success ? "تمت الاستعادة" : "ملاحظة أثناء الاستعادة",
            MessageBoxButtons.OK, res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        await LoadLiveBiosAsync();
    }

    private (bool Confirmed, string NewPasswordValue) PromptBiosPasswordChange(DellBiosLiveOption opt)
    {
        using var dlg = new Form
        {
            Text = $"تعديل: {opt.TitleAr}",
            AccessibleName = $"نافذة تعديل {opt.TitleAr}",
            Width = 540,
            Height = 410,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent
        };
        NvdaHelper.ApplyRtlDefaults(dlg);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 6 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var warnBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "تحذير كلمة مرور البايوس",
            Text = $"{opt.WarningAr}\r\n\r\n" +
                   "لإزالة كلمة مرور موجودة حالياً: اترك خانتي كلمة المرور الجديدتين فارغتين واضغط موافق (تأكد من إدخال كلمة المرور الحالية في «نظرة عامة» أولاً)."
        };

        var lbl1 = new Label { Text = "كلمة المرور الجديدة (أو اتركها فارغة للإزالة):", Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomRight };
        var pwd1 = new TextBox { Dock = DockStyle.Fill, UseSystemPasswordChar = true, AccessibleName = "كلمة المرور الجديدة" };
        var lbl2 = new Label { Text = "تأكيد كلمة المرور الجديدة:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomRight };
        var pwd2 = new TextBox { Dock = DockStyle.Fill, UseSystemPasswordChar = true, AccessibleName = "تأكيد كلمة المرور الجديدة" };

        var btnRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 6, 0, 0) };
        var cancelBtn = new Button { Text = "إلغاء (الآمن)", DialogResult = DialogResult.Cancel, Width = 130, Height = 34 };
        var okBtn = new Button { Text = "تجهيز تعديل كلمة المرور", Width = 200, Height = 34 };
        okBtn.Click += (_, _) =>
        {
            if (pwd1.Text != pwd2.Text)
            {
                MessageBox.Show(dlg, "كلمتا المرور غير متطابقتين.", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                pwd2.Focus();
                return;
            }
            dlg.DialogResult = DialogResult.OK;
            dlg.Close();
        };
        btnRow.Controls.AddRange([cancelBtn, okBtn]);

        layout.Controls.Add(warnBox, 0, 0);
        layout.Controls.Add(lbl1, 0, 1);
        layout.Controls.Add(pwd1, 0, 2);
        layout.Controls.Add(lbl2, 0, 3);
        layout.Controls.Add(pwd2, 0, 4);
        layout.Controls.Add(btnRow, 0, 5);
        dlg.Controls.Add(layout);
        dlg.CancelButton = cancelBtn;

        if (dlg.ShowDialog(this) == DialogResult.OK)
            return (true, pwd1.Text);

        return (false, string.Empty);
    }

    private static void SelectComboByRawValue(ComboBox combo, string rawValue)
    {
        for (int i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is ValueChoiceItem item &&
                item.RawValue.Equals(rawValue, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }

        if (combo.Items.Count > 0)
            combo.SelectedIndex = 0;
    }

    private static Control BuildErrorControl(string messageAr)
    {
        return new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "رسالة خطأ قراءة بايوس ديل",
            Text = messageAr + "\r\n\r\nتأكد من تشغيل البرنامج بصلاحيات المسؤول وأن جهازك يدعم أداة Dell Command | Configure، ثم اضغط «إعادة تحميل الإعدادات المتوافقة»."
        };
    }

    private sealed record ValueChoiceItem(string RawValue, string DisplayAr)
    {
        public override string ToString() => DisplayAr;
    }
}
