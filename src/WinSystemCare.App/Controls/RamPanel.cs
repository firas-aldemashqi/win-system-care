using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Safety;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

/// <summary>
/// قسم «الرام» بهيكلية منظّمة (صفحة رئيسية + 3 صفحات فرعية كاملة):
/// 1. تحسين الرام (مع خيار استثناء برامج معينة).
/// 2. العمليات والخدمات النشطة.
/// 3. أداة إغلاق البرامج العالقة (مع اختصار عالمي بأسلوب NVDA وتكامل مع «الميزات النشطة» في صينية النظام).
/// </summary>
public sealed class RamPanel : UserControl, INavigableSection
{
    private readonly RamService _ramService;
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;
    private readonly Func<Task>? _onActiveFeaturesChangedAsync;
    private readonly Action? _onRunHungAppRescue;

    private readonly Panel _pageHost;

    // الصفحة الرئيسية لقسم الرام
    private readonly Panel _homeView;
    private readonly TextBox _ramDetailsBox;
    private readonly Button _btnOpenOptimize;
    private readonly Button _btnOpenProcesses;
    private readonly Button _btnOpenHungRescue;
    private readonly Label _homeSummaryLabel;

    // الصفحة الفرعية 1: تحسين الرام
    private readonly Panel _optimizePage;
    private readonly CheckedListBox _cleanOptionsList;
    private readonly CheckBox _chkManualExclusions;
    private readonly Button _btnSelectManualExclusions;

    // الصفحة الفرعية 2: العمليات والخدمات النشطة
    private readonly Panel _processesPage;
    private readonly TextBox _searchBox;
    private readonly ComboBox _procFilterCombo;
    private readonly ListView _processList;
    private readonly Button _btnTrimProcess;
    private readonly Button _btnCloseProcess;

    // الصفحة الفرعية 3: أداة إغلاق البرامج العالقة
    private readonly Panel _hungRescuePage;
    private readonly CheckBox _chkEnableHungRescue;
    private readonly Label _lblHungRescueHotkey;
    private readonly Button _btnChangeHungRescueHotkey;
    private bool _suppressHungRescueCheckHandler;

    private Panel? _activeSubPage;
    private Button? _lastOpenedTriggerButton;
    private List<ProcessMemoryItem> _allProcesses = [];

    public bool CanGoBack => _activeSubPage != null;

    public RamPanel(
        RamService ramService,
        AppSettings settings,
        SettingsStore settingsStore,
        ExecutionLogger logger,
        Action<string, bool> statusCallback,
        Func<Task>? onActiveFeaturesChangedAsync = null,
        Action? onRunHungAppRescue = null)
    {
        _ramService = ramService;
        _settings = settings;
        _settingsStore = settingsStore;
        _logger = logger;
        _statusCallback = statusCallback;
        _onActiveFeaturesChangedAsync = onActiveFeaturesChangedAsync;
        _onRunHungAppRescue = onRunHungAppRescue;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "إدارة وتحسين الرام";

        _pageHost = new Panel { Dock = DockStyle.Fill };
        Controls.Add(_pageHost);

        (_homeView, _ramDetailsBox, _btnOpenOptimize, _btnOpenProcesses, _btnOpenHungRescue, _homeSummaryLabel) = BuildHomeView();
        (_optimizePage, _cleanOptionsList, _chkManualExclusions, _btnSelectManualExclusions) = BuildOptimizeSubPage();
        (_processesPage, _searchBox, _procFilterCombo, _processList, _btnTrimProcess, _btnCloseProcess) = BuildProcessesSubPage();
        (_hungRescuePage, _chkEnableHungRescue, _lblHungRescueHotkey, _btnChangeHungRescueHotkey) = BuildHungRescueSubPage();

        ShowHomeView(focusControl: null, announce: false);
        UpdateManualExclusionsUi();
        RefreshActiveFeatureControls();
        UpdateProcessActionButtons();
    }

    public bool TryGoBack()
    {
        if (_activeSubPage == null)
            return false;

        ShowHomeView(focusControl: (Control?)_lastOpenedTriggerButton ?? _ramDetailsBox, announce: true);
        return true;
    }

    public void ResetToHub()
    {
        ShowHomeView(focusControl: null, announce: false);
    }

    public void FocusPrimaryControl()
    {
        if (_activeSubPage == null)
        {
            _ramDetailsBox.Focus();
        }
        else if (_activeSubPage == _optimizePage)
        {
            _cleanOptionsList.Focus();
        }
        else if (_activeSubPage == _processesPage)
        {
            _processList.Focus();
        }
        else if (_activeSubPage == _hungRescuePage)
        {
            _chkEnableHungRescue.Focus();
        }
    }

    private (Panel, TextBox, Button, Button, Button, Label) BuildHomeView()
    {
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 4,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(NvdaHelper.CreateHeading("إدارة وتحسين الرام — مع حد أمان صارم لحماية ويندوز وNVDA"), 0, 0);

        var detailsGroup = new GroupBox
        {
            Text = "حالة الذاكرة الحالية (قابلة للقراءة مباشرة بالأسهم)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var ramBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "تفاصيل استهلاك الرام الحالية"
        };
        detailsGroup.Controls.Add(ramBox);
        layout.Controls.Add(detailsGroup, 0, 1);

        var navGroup = new GroupBox
        {
            Text = "أدوات الرام (اضغط Enter أو مسافة لفتح الأداة المطلوبة)",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(10)
        };
        var btnFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(2)
        };

        Button? btnOpt = null;
        Button? btnProc = null;
        Button? btnRescue = null;

        btnOpt = NvdaHelper.CreateAccessibleButton(
            "تحسين الرام",
            "فتح صفحة خيارات تقليص الرام وتفريغ الكاش مع إمكانية استثناء برامج معينة",
            (_, _) => OpenSubPage(_optimizePage, btnOpt!, "تحسين الرام", _cleanOptionsList),
            215);
        btnOpt.Height = 42;

        btnProc = NvdaHelper.CreateAccessibleButton(
            "العمليات والخدمات النشطة",
            "عرض قائمة البرامج والعمليات المستهلكة للرام مع البحث والتقليص والإغلاق الآمن",
            (_, _) =>
            {
                RefreshRamAndProcesses(announce: false);
                OpenSubPage(_processesPage, btnProc!, "العمليات والخدمات النشطة", _processList);
            },
            235);
        btnProc.Height = 42;

        btnRescue = NvdaHelper.CreateAccessibleButton(
            "أداة إغلاق البرامج العالقة",
            "تفعيل أو تعديل اختصار إغلاق البرامج العالقة والمفتوحة (الإنقاذ السريع) أو فتح نافذة الإنقاذ الآن",
            (_, _) =>
            {
                RefreshActiveFeatureControls();
                OpenSubPage(_hungRescuePage, btnRescue!, "أداة إغلاق البرامج العالقة", _chkEnableHungRescue);
            },
            235);
        btnRescue.Height = 42;

        btnFlow.Controls.AddRange([btnOpt, btnProc, btnRescue]);
        navGroup.Controls.Add(btnFlow);
        layout.Controls.Add(navGroup, 0, 2);

        var summaryLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopRight,
            Padding = new Padding(4, 10, 4, 4),
            ForeColor = SystemColors.ControlDarkDark,
            AccessibleName = "ملخص إعدادات الرام النشطة"
        };
        layout.Controls.Add(summaryLabel, 0, 3);

        panel.Controls.Add(layout);
        return (panel, ramBox, btnOpt, btnProc, btnRescue, summaryLabel);
    }

    private Panel CreateSubPageHeader(string titleAr)
    {
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 0, 0, 8)
        };

        var backBtn = NvdaHelper.CreateAccessibleButton(
            "رجوع إلى الرام (Escape)",
            "العودة إلى الصفحة الرئيسية لقسم الرام",
            (_, _) => TryGoBack(),
            195);

        var title = NvdaHelper.CreateHeading(titleAr);
        title.Margin = new Padding(12, 6, 4, 0);

        bar.Controls.AddRange([backBtn, title]);
        return bar;
    }

    private (Panel, CheckedListBox, CheckBox, Button) BuildOptimizeSubPage()
    {
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 4,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));

        layout.Controls.Add(CreateSubPageHeader("تحسين الرام وإدارة الكاش"), 0, 0);

        var cleanGroup = new GroupBox
        {
            Text = "خيارات تقليص الرام وإدارة الكاش (تصفح بالأسهم وحدد بالمسافة — الأثر مؤقت)",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var cleanList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            IntegralHeight = false,
            AccessibleName = "قائمة خيارات تقليص الرام وإدارة الكاش",
            AccessibleDescription = "استخدم الأسهم ومفتاح المسافة لتحديد الخيارات. تقليص Working Set ينقل الصفحات مؤقتاً، وتفريغ الكاش قد يبطئ فتح الملفات مؤقتاً."
        };
        NvdaHelper.AttachListBoxShortcuts(cleanList);
        cleanList.Items.Add("تقليص الذاكرة النشطة للبرامج (Working Set — ينقل الصفحات غير النشطة للانتظار/الترحيل مؤقتاً)", true);
        cleanList.Items.Add("تفريغ قائمة الانتظار منخفضة الأولوية (يمسح صفحات التحميل المسبق فقط)", true);
        cleanList.Items.Add("تفريغ كامل Standby List (يمسح كاش الملفات — قد يبطئ البرامج مؤقتاً حتى يُعاد التحميل)", false);
        cleanList.Items.Add("تفريغ كاش ملفات النظام System File Cache (يضطر النظام لإعادة القراءة من القرص مؤقتاً)", false);
        cleanList.Items.Add("كتابة وتفريغ الصفحات المعدّلة Modified List (ينقل التغييرات إلى القرص مؤقتاً)", false);
        cleanGroup.Controls.Add(cleanList);
        layout.Controls.Add(cleanGroup, 0, 1);

        var exclGroup = new GroupBox
        {
            Text = "استثناء البرامج من تحسين الرام",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(8)
        };
        var exclRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = true
        };
        var chkExcl = new CheckBox
        {
            Text = "استثناء برامج معينة من تحسين الرام",
            AutoSize = true,
            Checked = _settings.UseRamExclusionsInManualClean,
            Margin = new Padding(4, 8, 6, 4),
            AccessibleName = "استثناء برامج معينة من تحسين الرام",
            AccessibleDescription = "عند تفعيل هذا الخيار يظهر زر لاختيار البرامج التي لا تريد تقليص ذاكرتها عند تحسين الرام"
        };
        chkExcl.CheckedChanged += (_, _) =>
        {
            _settings.UseRamExclusionsInManualClean = chkExcl.Checked;
            _settingsStore.Save(_settings);
            UpdateManualExclusionsUi();
            UpdateHomeSummary();
        };

        var btnExcl = NvdaHelper.CreateAccessibleButton(
            "اختيار البرامج المستثناة...",
            "فتح نافذة اختيار البرامج المستثناة من تحسين الرام اليدوي",
            (_, _) => OpenManualExclusionsDialog(),
            215);

        exclRow.Controls.AddRange([chkExcl, btnExcl]);
        exclGroup.Controls.Add(exclRow);
        layout.Controls.Add(exclGroup, 0, 2);

        var actionRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 8, 0, 0)
        };
        actionRow.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "تقليص الرام الآن",
            "تنفيذ خيارات تقليص الرام والكاش المحددة مع حماية NVDA ونظام ويندوز",
            async (_, _) => await RunRamOptimizationAsync(),
            195));
        layout.Controls.Add(actionRow, 0, 3);

        panel.Controls.Add(layout);
        return (panel, cleanList, chkExcl, btnExcl);
    }

    private (Panel, TextBox, ComboBox, ListView, Button, Button) BuildProcessesSubPage()
    {
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 4,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

        layout.Controls.Add(CreateSubPageHeader("العمليات والخدمات النشطة"), 0, 0);

        var filterBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        filterBar.Controls.Add(new Label { Text = "بحث:", AutoSize = true, Margin = new Padding(4, 9, 4, 4) });
        var searchBox = new TextBox { Width = 210, AccessibleName = "البحث في البرامج والعمليات" };
        searchBox.TextChanged += (_, _) => RenderProcesses();
        filterBar.Controls.Add(searchBox);

        filterBar.Controls.Add(new Label { Text = "عرض:", AutoSize = true, Margin = new Padding(10, 9, 4, 4) });
        var filterCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 235,
            AccessibleName = "تصفية عرض البرامج"
        };
        filterCombo.Items.AddRange(
        [
            "جميع البرامج والعمليات (المحمية مقفلة)",
            "البرامج القابلة للتعديل فقط"
        ]);
        filterCombo.SelectedIndex = 0;
        filterCombo.SelectedIndexChanged += (_, _) => RenderProcesses();
        filterBar.Controls.Add(filterCombo);
        filterBar.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث القائمة", "إعادة قراءة استهلاك الرام والعمليات", (_, _) => RefreshRamAndProcesses(announce: true), 135));
        layout.Controls.Add(filterBar, 0, 1);

        var procList = NvdaHelper.CreateAccessibleListView(
            "جدول البرامج والعمليات النشطة",
            "اضغط Shift+F10 لفتح خيارات التحكم بالبرنامج المحدد. برامج النظام وNVDA محمية تلقائياً.");
        procList.Columns.Add("البرنامج / العملية", 200);
        procList.Columns.Add("الرقم", 75);
        procList.Columns.Add("استهلاك الرام", 115);
        procList.Columns.Add("مستوى الأمان", 115);
        procList.Columns.Add("التوضيح", 360);
        procList.SelectedIndexChanged += (_, _) => UpdateProcessActionButtons();

        var procMenu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        procMenu.Items.Add("تخفيف استهلاك الرام لهذا البرنامج", null, (_, _) => TrimSelectedProcess());
        procMenu.Items.Add("إغلاق البرنامج المحدد...", null, (_, _) => CloseSelectedProcess());
        procMenu.Items.Add(new ToolStripSeparator());
        procMenu.Items.Add("تحديث القائمة", null, (_, _) => RefreshRamAndProcesses(announce: true));
        procList.ContextMenuStrip = procMenu;
        layout.Controls.Add(procList, 0, 2);

        var actionBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
        var btnTrim = NvdaHelper.CreateAccessibleButton("تخفيف رام البرنامج", "تقليل الرام المستهلك للبرنامج المختار دون إغلاقه", (_, _) => TrimSelectedProcess(), 175);
        var btnClose = NvdaHelper.CreateAccessibleButton("إغلاق البرنامج...", "إغلاق البرنامج المختار (معطّل تلقائياً للمحمي)", (_, _) => CloseSelectedProcess(), 155);
        actionBar.Controls.AddRange([btnTrim, btnClose]);
        layout.Controls.Add(actionBar, 0, 3);

        panel.Controls.Add(layout);
        return (panel, searchBox, filterCombo, procList, btnTrim, btnClose);
    }

    private (Panel, CheckBox, Label, Button) BuildHungRescueSubPage()
    {
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 4,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(CreateSubPageHeader("أداة إغلاق البرامج العالقة (الإنقاذ السريع)"), 0, 0);

        var infoBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = SystemColors.Control,
            Dock = DockStyle.Fill,
            Height = 82,
            Text = "تتيح لك هذه الميزة تعيين اختصار عالمي يعمل من أي مكان في ويندوز لفتح «نافذة الإنقاذ السريع» لإغلاق البرامج العالقة أو المفتوحة بالأرقام (1..9) دون الحاجة لفتح مدير المهام، مع حماية كاملة لقارئ الشاشة NVDA ونظام ويندوز.\r\nعند تفعيلها تبقى الأداة تعمل بصمت في صينية النظام ضمن قائمة «الميزات النشطة» حتى لو لم تكن لديك مهام مجدولة، ويمكنك تعطيلها من هنا أو من صينية النظام مباشرة.",
            AccessibleName = "شرح أداة إغلاق البرامج العالقة"
        };
        layout.Controls.Add(infoBox, 0, 1);

        var settingsGroup = new GroupBox
        {
            Text = "إعدادات الاختصار العالمي",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(10)
        };
        var settingsTable = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            RowCount = 2,
            ColumnCount = 1
        };
        settingsTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        settingsTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var chkEnable = new CheckBox
        {
            Text = "تفعيل اختصار إغلاق البرامج العالقة والمفتوحة",
            AutoSize = true,
            Margin = new Padding(4, 4, 4, 10),
            AccessibleName = "تفعيل اختصار إغلاق البرامج العالقة والمفتوحة",
            AccessibleDescription = "عند تحديد هذا الخيار يفتح مربع التقاط الاختصار العالمي تلقائياً لتضغط الاختصار الذي تريده"
        };
        chkEnable.CheckedChanged += async (_, _) => await OnHungRescueCheckedChangedAsync();

        var hotkeyRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = true
        };
        var lblHotkey = new Label
        {
            AutoSize = true,
            Margin = new Padding(8, 9, 8, 4),
            Font = new Font(NvdaHelper.DefaultUiFont, FontStyle.Bold),
            AccessibleName = "الاختصار المعيّن لأداة إغلاق البرامج العالقة"
        };
        var btnChange = NvdaHelper.CreateAccessibleButton(
            "تغيير الاختصار...",
            "فتح مربع التقاط الاختصار العالمي لاختيار اختصار جديد لأداة إغلاق البرامج العالقة",
            async (_, _) => await CaptureHungRescueHotkeyAsync(isInitialEnable: false),
            165);
        var btnRunNow = NvdaHelper.CreateAccessibleButton(
            "فتح نافذة الإنقاذ الآن",
            "فتح نافذة إغلاق البرامج العالقة والمفتوحة فوراً للتجربة أو الاستخدام المباشر",
            (_, _) => _onRunHungAppRescue?.Invoke(),
            185);

        hotkeyRow.Controls.AddRange([lblHotkey, btnChange, btnRunNow]);
        settingsTable.Controls.Add(chkEnable, 0, 0);
        settingsTable.Controls.Add(hotkeyRow, 0, 1);
        settingsGroup.Controls.Add(settingsTable);
        layout.Controls.Add(settingsGroup, 0, 2);

        panel.Controls.Add(layout);
        return (panel, chkEnable, lblHotkey, btnChange);
    }

    private void OpenSubPage(Panel subPage, Button triggerBtn, string titleAr, Control primaryFocus)
    {
        _activeSubPage = subPage;
        _lastOpenedTriggerButton = triggerBtn;

        _pageHost.SuspendLayout();
        _pageHost.Controls.Clear();
        _pageHost.Controls.Add(subPage);
        _pageHost.ResumeLayout();

        primaryFocus.Focus();
        NvdaHelper.Announce(this, $"تم فتح: {titleAr}. اضغط Escape للرجوع.");
    }

    private void ShowHomeView(Control? focusControl, bool announce)
    {
        _activeSubPage = null;

        _pageHost.SuspendLayout();
        _pageHost.Controls.Clear();
        _pageHost.Controls.Add(_homeView);
        _pageHost.ResumeLayout();

        UpdateHomeSummary();
        focusControl?.Focus();
        if (announce)
        {
            NvdaHelper.Announce(this, "تم الرجوع إلى صفحة الرام الرئيسية.");
        }
    }

    private void UpdateHomeSummary()
    {
        var parts = new List<string>();
        if (_settings.HungAppRescueEnabled)
        {
            parts.Add($"أداة إغلاق البرامج العالقة: مفعّلة ({_settings.GetHungAppRescueHotkeyDisplayText()})");
        }
        else
        {
            parts.Add("أداة إغلاق البرامج العالقة: غير مفعّلة");
        }

        if (_settings.UseRamExclusionsInManualClean)
        {
            parts.Add($"استثناءات تحسين الرام اليدوي: مفعّلة ({_settings.ExcludedRamProcesses.Count} برنامج)");
        }
        else
        {
            parts.Add("استثناءات تحسين الرام اليدوي: غير مفعّلة (حماية النظام وNVDA مفعّلة دائماً)");
        }

        _homeSummaryLabel.Text = string.Join(" | ", parts);
    }

    private void UpdateManualExclusionsUi()
    {
        bool showBtn = _chkManualExclusions.Checked;
        _btnSelectManualExclusions.Visible = showBtn;
        if (showBtn)
        {
            var text = _settings.ExcludedRamProcesses.Count > 0
                ? $"اختيار البرامج المستثناة ({_settings.ExcludedRamProcesses.Count})..."
                : "اختيار البرامج المستثناة...";
            _btnSelectManualExclusions.Text = text;
            _btnSelectManualExclusions.AccessibleName = text;
        }
    }

    private void OpenManualExclusionsDialog()
    {
        using var dlg = new RamExclusionsDialog(_ramService, _settings.ExcludedRamProcesses, "تحسين الرام اليدوي");
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _settings.ExcludedRamProcesses = dlg.SelectedExclusions;
            _settingsStore.Save(_settings);
            UpdateManualExclusionsUi();
            UpdateHomeSummary();
            var msg = _settings.ExcludedRamProcesses.Count == 0
                ? "تم مسح قائمة البرامج المستثناة من تحسين الرام اليدوي."
                : $"تم حفظ {_settings.ExcludedRamProcesses.Count} برنامج مستثنى من تحسين الرام اليدوي.";
            _statusCallback(msg, false);
        }
    }

    public void RefreshActiveFeatureControls()
    {
        _suppressHungRescueCheckHandler = true;
        try
        {
            _chkEnableHungRescue.Checked = _settings.HungAppRescueEnabled;
        }
        finally
        {
            _suppressHungRescueCheckHandler = false;
        }

        _btnChangeHungRescueHotkey.Enabled = _settings.HungAppRescueEnabled;
        _lblHungRescueHotkey.Text = _settings.HungAppRescueEnabled
            ? $"الاختصار الحالي: {_settings.GetHungAppRescueHotkeyDisplayText()}"
            : "الاختصار الحالي: غير مفعّل";
        UpdateHomeSummary();
    }

    private async Task OnHungRescueCheckedChangedAsync()
    {
        if (_suppressHungRescueCheckHandler)
            return;

        if (_chkEnableHungRescue.Checked)
        {
            bool hasExisting = GlobalHotkeyHelper.TryCreateSpec(
                _settings.HungAppRescueHotkeyCtrl,
                _settings.HungAppRescueHotkeyAlt,
                _settings.HungAppRescueHotkeyShift,
                _settings.HungAppRescueHotkeyKey,
                out var existingSpec,
                out _) && existingSpec != null;

            bool captured = await CaptureHungRescueHotkeyAsync(isInitialEnable: true);
            if (!captured)
            {
                if (!hasExisting)
                {
                    _suppressHungRescueCheckHandler = true;
                    try { _chkEnableHungRescue.Checked = false; }
                    finally { _suppressHungRescueCheckHandler = false; }
                    return;
                }

                // المستخدم ألغى تغيير الاختصار ولديه اختصار محفوظ سابقاً — نُفعّل الميزة بالاختصار المحفوظ
                _settings.HungAppRescueEnabled = true;
                _settingsStore.Save(_settings);
                RefreshActiveFeatureControls();
                if (_onActiveFeaturesChangedAsync != null)
                    await _onActiveFeaturesChangedAsync();
                _statusCallback($"تم تفعيل أداة إغلاق البرامج العالقة بالاختصار ({_settings.GetHungAppRescueHotkeyDisplayText()}).", false);
            }
        }
        else
        {
            _settings.HungAppRescueEnabled = false;
            _settingsStore.Save(_settings);
            RefreshActiveFeatureControls();
            if (_onActiveFeaturesChangedAsync != null)
                await _onActiveFeaturesChangedAsync();
            _statusCallback("تم تعطيل اختصار أداة إغلاق البرامج العالقة.", false);
        }
    }

    private async Task<bool> CaptureHungRescueHotkeyAsync(bool isInitialEnable)
    {
        GlobalHotkeySpec? currentlyOwned = null;
        if (_settings.HungAppRescueEnabled &&
            GlobalHotkeyHelper.TryCreateSpec(
                _settings.HungAppRescueHotkeyCtrl,
                _settings.HungAppRescueHotkeyAlt,
                _settings.HungAppRescueHotkeyShift,
                _settings.HungAppRescueHotkeyKey,
                out var curSpec,
                out _))
        {
            currentlyOwned = curSpec;
        }

        using var captureDlg = new HotkeyCaptureDialog(
            _settings.ScheduledRules,
            currentRuleId: null,
            currentlyOwnedSpec: currentlyOwned,
            targetNameAr: "أداة إغلاق البرامج العالقة");

        if (captureDlg.ShowDialog(this) == DialogResult.OK && captureDlg.CapturedSpec != null)
        {
            var spec = captureDlg.CapturedSpec;
            _settings.HungAppRescueEnabled = true;
            _settings.HungAppRescueHotkeyCtrl = spec.Ctrl;
            _settings.HungAppRescueHotkeyAlt = spec.Alt;
            _settings.HungAppRescueHotkeyShift = spec.Shift;
            _settings.HungAppRescueHotkeyKey = spec.Key;
            _settingsStore.Save(_settings);

            RefreshActiveFeatureControls();
            if (_onActiveFeaturesChangedAsync != null)
                await _onActiveFeaturesChangedAsync();

            var verb = isInitialEnable ? "تفعيل" : "تحديث";
            var msg = $"تم {verb} اختصار أداة إغلاق البرامج العالقة ({spec.DisplayText}) بنجاح.";
            _logger.Append("الميزات النشطة", "أداة إغلاق البرامج العالقة", true, msg);
            _statusCallback(msg, false);
            return true;
        }

        return false;
    }

    public void RefreshRamStatusSilently()
    {
        var ram = _ramService.GetRamStatus();
        _ramDetailsBox.Text =
            $"المستخدم حالياً: {ByteSizeFormatter.Format(ram.UsedPhysicalBytes)} ({ram.UsagePercent:0.0}%) من أصل {ByteSizeFormatter.Format(ram.TotalPhysicalBytes)} | المتاح: {ByteSizeFormatter.Format(ram.AvailablePhysicalBytes)}{Environment.NewLine}" +
            $"الذاكرة المؤقتة للنظام: {ByteSizeFormatter.Format(ram.SystemCacheBytes)} | ذاكرة النظام الأساسية: {ByteSizeFormatter.Format(ram.KernelPagedBytes + ram.KernelNonPagedBytes)} | الذاكرة الافتراضية: {ByteSizeFormatter.Format(ram.CommitTotalBytes)} من {ByteSizeFormatter.Format(ram.CommitLimitBytes)}";
    }

    public void RefreshRamAndProcesses(bool announce = false)
    {
        RefreshRamStatusSilently();
        var activeExclusions = _settings.UseRamExclusionsInManualClean ? _settings.ExcludedRamProcesses : null;
        _allProcesses = _ramService.GetProcesses(activeExclusions);
        RenderProcesses();
        UpdateHomeSummary();
        if (announce)
        {
            _statusCallback($"تم تحديث حالة الرام وقائمة العمليات ({_allProcesses.Count} عملية).", false);
        }
    }

    private void RenderProcesses()
    {
        var query = _searchBox.Text.Trim();
        bool hideProtected = _procFilterCombo.SelectedIndex == 1;

        var filtered = _allProcesses.Where(p =>
        {
            if (hideProtected && p.Safety == SafetyLevel.Protected)
                return false;
            if (!string.IsNullOrEmpty(query) &&
                !p.ProcessName.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !p.WindowTitle.Contains(query, StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }).Take(250).ToList();

        _processList.BeginUpdate();
        _processList.Items.Clear();
        foreach (var p in filtered)
        {
            var displayName = string.IsNullOrWhiteSpace(p.WindowTitle) ? p.ProcessName : $"{p.ProcessName} ({p.WindowTitle})";
            var item = new ListViewItem(displayName) { Tag = p };
            item.SubItems.Add(p.ProcessId.ToString());
            item.SubItems.Add(ByteSizeFormatter.Format(p.WorkingSetBytes));
            item.SubItems.Add(p.IsWhitelisted ? "مستثناة (محمية)" : p.Safety.ToArabicLabel());
            item.SubItems.Add(p.SafetyReasonAr);
            _processList.Items.Add(item);
        }
        _processList.EndUpdate();
        UpdateProcessActionButtons();
    }

    private ProcessMemoryItem? GetSelectedProcess()
    {
        return _processList.SelectedItems.Count > 0 ? _processList.SelectedItems[0].Tag as ProcessMemoryItem : null;
    }

    private void UpdateProcessActionButtons()
    {
        var p = GetSelectedProcess();
        if (p == null)
        {
            _btnTrimProcess.Enabled = false;
            _btnCloseProcess.Enabled = false;
            return;
        }

        _btnTrimProcess.Enabled = p.CanTrimMemory;
        _btnCloseProcess.Enabled = p.CanTerminate;
    }

    private async Task RunRamOptimizationAsync()
    {
        var options = new RamCleanOptions
        {
            TrimWorkingSets = _cleanOptionsList.GetItemChecked(0),
            PurgeLowPriorityStandbyList = _cleanOptionsList.GetItemChecked(1),
            PurgeFullStandbyList = _cleanOptionsList.GetItemChecked(2),
            FlushSystemFileCache = _cleanOptionsList.GetItemChecked(3),
            FlushModifiedPageList = _cleanOptionsList.GetItemChecked(4)
        };

        if (!options.TrimWorkingSets && !options.PurgeLowPriorityStandbyList && !options.PurgeFullStandbyList &&
            !options.FlushSystemFileCache && !options.FlushModifiedPageList)
        {
            _statusCallback("يرجى تحديد خيار واحد على الأقل من قائمة خيارات تقليص الرام.", true);
            return;
        }

        if (options.PurgeFullStandbyList || options.FlushSystemFileCache || options.FlushModifiedPageList)
        {
            if (!SafetyConfirmDialog.Confirm(this, "تأكيد تفريغ الكاش وقوائم الذاكرة",
                "اخترت خيارات تمسح كاش الملفات وقوائم الانتظار في ويندوز (Standby / File Cache / Modified List). سيضطر النظام لإعادة قراءة الملفات والصفحات من القرص، مما قد يجعل فتح البرامج والملفات أبطأ مؤقتاً حتى يُعاد بناء الكاش.\n\nهل تريد المتابعة؟",
                "نعم، المتابعة"))
                return;
        }

        _statusCallback("جارٍ تقليص الذاكرة النشطة مع حماية عمليات النظام وNVDA...", false);
        var exclusions = _settings.UseRamExclusionsInManualClean ? _settings.ExcludedRamProcesses : null;
        var result = await _ramService.OptimizeRamAsync(options, exclusions);
        RefreshRamAndProcesses(announce: false);

        var summary = $"اكتمل تقليص الرام لـ {result.TrimmedProcessCount} برنامج (مع حماية {result.SkippedProtectedCount} عملية) — الاستهلاك الفوري: من {ByteSizeFormatter.Format(result.BeforeUsedBytes)} إلى {ByteSizeFormatter.Format(result.AfterUsedBytes)} (تأثير مؤقت؛ سيعيد ويندوز تحميل الصفحات عند الحاجة).";
        bool cleanOk = result.WarningsAr.Count == 0;
        if (!cleanOk)
        {
            summary += $" | تنبيه: {string.Join("؛ ", result.WarningsAr)}";
        }
        _logger.Append("يدوي", "تقليص الرام", cleanOk, summary);
        _statusCallback(summary, !cleanOk);
    }

    private void TrimSelectedProcess()
    {
        var p = GetSelectedProcess();
        if (p == null) return;

        var activeExclusions = _settings.UseRamExclusionsInManualClean ? _settings.ExcludedRamProcesses : null;
        var outcome = _ramService.TrimSingleProcess(p.ProcessId, activeExclusions);
        RefreshRamAndProcesses(announce: false);
        _logger.Append("يدوي", $"تقليص رام: {p.ProcessName}", outcome.Success, outcome.MessageAr);
        _statusCallback(outcome.MessageAr, !outcome.Success);
    }

    private void CloseSelectedProcess()
    {
        var p = GetSelectedProcess();
        if (p == null) return;

        var activeExclusions = _settings.UseRamExclusionsInManualClean ? _settings.ExcludedRamProcesses : null;
        var decision = SafetyPolicy.EvaluateProcess(p.ProcessName, p.ProcessId, activeExclusions);
        if (!decision.CanExecute)
        {
            _statusCallback(decision.WarningMessageAr, true);
            return;
        }

        bool confirmed = false;
        if (decision.RequiresConfirmation)
        {
            confirmed = SafetyConfirmDialog.Confirm(this, $"تحذير قبل إغلاق {p.ProcessName}",
                $"{decision.WarningMessageAr}{Environment.NewLine}{Environment.NewLine}هل أنت متأكد من رغبتك في إغلاق العملية ({p.ProcessName})؟",
                "نعم، إغلاق العملية");
            if (!confirmed)
            {
                _statusCallback("تم إلغاء إغلاق العملية.", false);
                return;
            }
        }
        else
        {
            if (!SafetyConfirmDialog.Confirm(this, $"تأكيد إغلاق {p.ProcessName}",
                $"سيتم إغلاق العملية ({p.ProcessName}) فوراً؛ تأكد من حفظ أي عمل غير محفوظ بداخلها.",
                "نعم، إغلاق العملية"))
                return;
        }

        var outcome = _ramService.TerminateProcessSafely(p.ProcessId, confirmedCaution: confirmed, activeExclusions);
        RefreshRamAndProcesses(announce: false);
        _logger.Append("يدوي", $"إغلاق عملية: {p.ProcessName}", outcome.Success, outcome.MessageAr);
        _statusCallback(outcome.MessageAr, !outcome.Success);
    }
}
