using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Safety;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

public sealed class BloatwarePanel : UserControl, INavigableSection
{
    private readonly BloatwareService _bloatwareService;
    private readonly Win32AppsService _win32AppsService;
    private readonly StartupService _startupService;
    private readonly RestorePointService _restorePointService;
    private readonly RollbackService _rollbackService;
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;
    private readonly SettingsHubPanel _hub;

    // 1. تطبيقات المتجر وويندوز (AppX)
    private readonly TextBox _appSearchBox;
    private readonly ComboBox _appFilterCombo;
    private readonly ListView _appsList;
    private readonly Button _btnRemoveApp;
    private List<WindowsAppItem> _apps = [];
    private bool _appsLoadedOnce;

    // 2. البرامج المثبتة على الجهاز (Win32)
    private readonly TextBox _win32SearchBox;
    private readonly ComboBox _win32FilterCombo;
    private readonly ListView _win32List;
    private readonly Button _btnUninstallWin32;
    private List<Win32ProgramItem> _win32Programs = [];
    private bool _win32LoadedOnce;

    // 3. خدمات ويندوز
    private readonly ComboBox _serviceFilterCombo;
    private readonly ListView _servicesList;
    private readonly Button _btnDisableService;
    private readonly Button _btnManualService;
    private readonly Button _btnRestoreService;
    private List<WindowsServiceItem> _services = [];
    private bool _servicesLoadedOnce;

    // 4. برامج بدء التشغيل (Startup Manager)
    private readonly ComboBox _startupFilterCombo;
    private readonly Label _startupImpactLabel;
    private readonly ListView _startupList;
    private readonly Button _btnDisableStartup;
    private readonly Button _btnEnableStartup;
    private List<StartupEntryItem> _startupEntries = [];
    private bool _startupLoadedOnce;

    public bool CanGoBack => _hub.CanGoBack;
    public bool TryGoBack() => _hub.TryGoBack();
    public void ResetToHub() => _hub.ResetToHub();
    public void FocusPrimaryControl() => _hub.FocusPrimaryControl();

    public BloatwarePanel(
        BloatwareService bloatwareService,
        Win32AppsService win32AppsService,
        StartupService startupService,
        RestorePointService restorePointService,
        RollbackService rollbackService,
        AppSettings settings,
        SettingsStore settingsStore,
        ExecutionLogger logger,
        Action<string, bool> statusCallback)
    {
        _bloatwareService = bloatwareService;
        _win32AppsService = win32AppsService;
        _startupService = startupService;
        _restorePointService = restorePointService;
        _rollbackService = rollbackService;
        _settings = settings;
        _settingsStore = settingsStore;
        _logger = logger;
        _statusCallback = statusCallback;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "البرامج والخدمات وبدء التشغيل";

        _hub = new SettingsHubPanel(
            "البرامج والخدمات وبدء التشغيل",
            "اختر قسماً فرعياً بالأسهم واضغط Enter أو مسافة لفتحه (Escape أو Alt+سهم يمين للرجوع).");

        var appsPanel = new Panel { Dock = DockStyle.Fill };
        (_appSearchBox, _appFilterCombo, _appsList, _btnRemoveApp) = BuildAppsTab(appsPanel);

        var win32Panel = new Panel { Dock = DockStyle.Fill };
        (_win32SearchBox, _win32FilterCombo, _win32List, _btnUninstallWin32) = BuildWin32Tab(win32Panel);

        var servicesPanel = new Panel { Dock = DockStyle.Fill };
        (_serviceFilterCombo, _servicesList, _btnDisableService, _btnManualService, _btnRestoreService) = BuildServicesTab(servicesPanel);

        var startupPanel = new Panel { Dock = DockStyle.Fill };
        (_startupFilterCombo, _startupImpactLabel, _startupList, _btnDisableStartup, _btnEnableStartup) = BuildStartupTab(startupPanel);

        _hub.AddSubPage(
            "تطبيقات ويندوز والمتجر",
            "عرض تطبيقات ويندوز المرفقة وتطبيقات متجر مايكروسوفت بأسمائها الواضحة وحذف غير المرغوب فيها بأمان.",
            appsPanel,
            async () =>
            {
                if (!_appsLoadedOnce)
                {
                    _appsLoadedOnce = true;
                    await LoadAppsAsync(announce: false);
                }
            });

        _hub.AddSubPage(
            "البرامج المثبتة على الجهاز",
            "إدارة وإلغاء تثبيت البرامج المثبتة على جهازك مع حماية قارئ الشاشة NVDA وبرامج التشغيل الأساسية.",
            win32Panel,
            async () =>
            {
                if (!_win32LoadedOnce)
                {
                    _win32LoadedOnce = true;
                    await LoadWin32ProgramsAsync(announce: false);
                }
            });

        _hub.AddSubPage(
            "خدمات ويندوز",
            "تعطيل أو إيقاف الخدمات غير الضرورية مع حفظ نسخة احتياطية للاستعادة وحماية خدمات الصوت والنظام.",
            servicesPanel,
            async () =>
            {
                if (!_servicesLoadedOnce)
                {
                    _servicesLoadedOnce = true;
                    await LoadServicesAsync(announce: false);
                }
            });

        _hub.AddSubPage(
            "برامج بدء التشغيل",
            "التحكم في البرامج التي تفتح تلقائياً عند تشغيل الجهاز لتسريع التشغيل وتوفير الرام، مع حماية NVDA والحماية والصوت.",
            startupPanel,
            async () =>
            {
                if (!_startupLoadedOnce)
                {
                    _startupLoadedOnce = true;
                    await LoadStartupEntriesAsync(announce: false);
                }
            });

        Controls.Add(_hub);
    }

    private (TextBox, ComboBox, ListView, Button) BuildAppsTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        top.Controls.Add(new Label { Text = "بحث:", AutoSize = true, Margin = new Padding(4, 9, 4, 4) });
        var searchBox = new TextBox { Width = 220, AccessibleName = "بحث في تطبيقات ويندوز والمتجر" };
        searchBox.TextChanged += (_, _) => RenderApps();
        top.Controls.Add(searchBox);

        top.Controls.Add(new Label { Text = "عرض:", AutoSize = true, Margin = new Padding(12, 9, 4, 4) });
        var filterCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250, AccessibleName = "تصفية عرض التطبيقات" };
        filterCombo.Items.AddRange(["التطبيقات القابلة للإزالة فقط", "جميع التطبيقات (مع المحمية للقراءة فقط)"]);
        filterCombo.SelectedIndex = 0;
        filterCombo.SelectedIndexChanged += async (_, _) => await LoadAppsAsync(announce: false);
        top.Controls.Add(filterCombo);

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة تطبيقات ويندوز والمتجر",
            "اضغط Enter أو Delete أو Shift+F10 على أي تطبيق لإزالته. المكونات الأساسية محمية ومقفلة.");
        list.Columns.Add("اسم التطبيق", 230);
        list.Columns.Add("مستوى الأمان", 110);
        list.Columns.Add("الوصف", 340);
        list.Columns.Add("الاسم البرمجي", 210);
        list.SelectedIndexChanged += (_, _) => UpdateAppButtons();
        list.KeyDown += async (_, e) =>
        {
            if (e.KeyCode is Keys.Delete or Keys.Enter && _btnRemoveApp.Enabled)
            {
                e.Handled = true;
                await RemoveSelectedAppAsync();
            }
        };

        var appMenu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        appMenu.Items.Add("إزالة التطبيق المحدد...", null, async (_, _) => await RemoveSelectedAppAsync());
        appMenu.Items.Add("تحديث القائمة", null, async (_, _) => await LoadAppsAsync(announce: true));
        list.ContextMenuStrip = appMenu;

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var btnRemove = NvdaHelper.CreateAccessibleButton("إزالة التطبيق المحدد...", "فتح نافذة تأكيد حذف التطبيق مع خيار الحذف لجميع المستخدمين", async (_, _) => await RemoveSelectedAppAsync(), 195);
        btnRemove.Enabled = false;
        bottom.Controls.Add(btnRemove);
        bottom.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث القائمة", "إعادة قراءة التطبيقات المثبتة", async (_, _) => await LoadAppsAsync(announce: true), 145));

        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bottom, 0, 2);
        tab.Controls.Add(layout);

        return (searchBox, filterCombo, list, btnRemove);
    }

    private (TextBox, ComboBox, ListView, Button) BuildWin32Tab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        top.Controls.Add(new Label { Text = "بحث:", AutoSize = true, Margin = new Padding(4, 9, 4, 4) });
        var searchBox = new TextBox { Width = 220, AccessibleName = "بحث في البرامج المثبتة على الجهاز" };
        searchBox.TextChanged += (_, _) => RenderWin32Programs();
        top.Controls.Add(searchBox);

        top.Controls.Add(new Label { Text = "عرض:", AutoSize = true, Margin = new Padding(12, 9, 4, 4) });
        var filterCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250, AccessibleName = "تصفية البرامج المثبتة" };
        filterCombo.Items.AddRange(["البرامج القابلة للإزالة فقط", "جميع البرامج (مع البرامج المحمية مثل NVDA)"]);
        filterCombo.SelectedIndex = 0;
        filterCombo.SelectedIndexChanged += async (_, _) => await LoadWin32ProgramsAsync(announce: false);
        top.Controls.Add(filterCombo);

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة البرامج المثبتة على الجهاز",
            "اضغط Enter أو Delete لتشغيل أداة إلغاء التثبيت الرسمية للبرنامج المحدد. NVDA وبرامج التشغيل الأساسية محمية.");
        list.Columns.Add("اسم البرنامج", 250);
        list.Columns.Add("الحجم التقريبي", 105);
        list.Columns.Add("الإصدار", 100);
        list.Columns.Add("مستوى الأمان", 110);
        list.Columns.Add("الناشر", 180);
        list.Columns.Add("تاريخ التثبيت", 105);
        list.SelectedIndexChanged += (_, _) => UpdateWin32Buttons();
        list.KeyDown += async (_, e) =>
        {
            if (e.KeyCode is Keys.Delete or Keys.Enter && _btnUninstallWin32.Enabled)
            {
                e.Handled = true;
                await UninstallSelectedWin32Async();
            }
        };

        var menu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        menu.Items.Add("إلغاء تثبيت البرنامج المحدد...", null, async (_, _) => await UninstallSelectedWin32Async());
        menu.Items.Add("تحديث القائمة", null, async (_, _) => await LoadWin32ProgramsAsync(announce: true));
        list.ContextMenuStrip = menu;

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var btnUninstall = NvdaHelper.CreateAccessibleButton("إلغاء تثبيت البرنامج المحدد...", "تشغيل أداة إلغاء التثبيت الرسمية للبرنامج المختار", async (_, _) => await UninstallSelectedWin32Async(), 215);
        btnUninstall.Enabled = false;
        bottom.Controls.Add(btnUninstall);
        bottom.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث القائمة", "إعادة قراءة البرامج المثبتة على الجهاز", async (_, _) => await LoadWin32ProgramsAsync(announce: true), 145));

        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bottom, 0, 2);
        tab.Controls.Add(layout);

        return (searchBox, filterCombo, list, btnUninstall);
    }

    private (ComboBox, ListView, Button, Button, Button) BuildServicesTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        top.Controls.Add(new Label { Text = "تصفية الخدمات:", AutoSize = true, Margin = new Padding(4, 9, 4, 4) });
        var filterCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320, AccessibleName = "تصفية عرض خدمات ويندوز" };
        filterCombo.Items.AddRange(
        [
            "الخدمات الاختيارية الشائعة فقط (أكثر أماناً ووضوحاً)",
            "جميع الخدمات القابلة للتعديل",
            "جميع الخدمات (مع المحمية للقراءة فقط)"
        ]);
        filterCombo.SelectedIndex = 0;
        filterCombo.SelectedIndexChanged += async (_, _) => await LoadServicesAsync(announce: false);
        top.Controls.Add(filterCombo);
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث الخدمات", "إعادة قراءة قائمة خدمات ويندوز", async (_, _) => await LoadServicesAsync(announce: true), 140));

        var list = NvdaHelper.CreateAccessibleListView(
            "جدول خدمات ويندوز",
            "استخدم قائمة السياق (Shift+F10) أو الأزرار بالأسفل لتعطيل الخدمة أو تحويلها إلى يدوي أو استعادتها.");
        list.Columns.Add("اسم الخدمة", 145);
        list.Columns.Add("الاسم الظاهر", 190);
        list.Columns.Add("الحالة", 85);
        list.Columns.Add("نمط التشغيل", 95);
        list.Columns.Add("مستوى الأمان", 110);
        list.Columns.Add("الوصف", 310);
        list.SelectedIndexChanged += (_, _) => UpdateServiceButtons();

        var svcMenu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        svcMenu.Items.Add("تعطيل الخدمة (مع نسخ احتياطي)", null, async (_, _) => await ChangeSelectedServiceAsync("disabled"));
        svcMenu.Items.Add("تحويل إلى يدوي", null, async (_, _) => await ChangeSelectedServiceAsync("manual"));
        svcMenu.Items.Add("استعادة الحالة الأصلية", null, async (_, _) => await RestoreSelectedServiceAsync());
        list.ContextMenuStrip = svcMenu;

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var btnDisable = NvdaHelper.CreateAccessibleButton("تعطيل الخدمة (مع نسخ احتياطي)", "إيقاف وتعطيل الخدمة مع حفظ حالتها الأصلية", async (_, _) => await ChangeSelectedServiceAsync("disabled"), 220);
        var btnManual = NvdaHelper.CreateAccessibleButton("تحويل إلى يدوي", "تحويل الخدمة إلى بدء تشغيل يدوي", async (_, _) => await ChangeSelectedServiceAsync("manual"), 145);
        var btnRestore = NvdaHelper.CreateAccessibleButton("استعادة الحالة الأصلية", "استعادة نمط تشغيل الخدمة من النسخة الاحتياطية", async (_, _) => await RestoreSelectedServiceAsync(), 175);
        btnDisable.Enabled = false;
        btnManual.Enabled = false;
        btnRestore.Enabled = false;

        bottom.Controls.AddRange([btnDisable, btnManual, btnRestore]);
        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bottom, 0, 2);
        tab.Controls.Add(layout);

        return (filterCombo, list, btnDisable, btnManual, btnRestore);
    }

    private (ComboBox, Label, ListView, Button, Button) BuildStartupTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        top.Controls.Add(new Label { Text = "عرض:", AutoSize = true, Margin = new Padding(4, 9, 4, 4) });
        var filterCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 285, AccessibleName = "تصفية برامج بدء التشغيل" };
        filterCombo.Items.AddRange(["جميع برامج بدء التشغيل (المحمية مقفلة)", "البرامج القابلة للتعطيل فقط"]);
        filterCombo.SelectedIndex = 0;
        filterCombo.SelectedIndexChanged += async (_, _) => await LoadStartupEntriesAsync(announce: false);
        top.Controls.Add(filterCombo);
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث القائمة", "إعادة قراءة برامج بدء التشغيل وبيانات أثر الإقلاع", async (_, _) => await LoadStartupEntriesAsync(announce: true), 140));

        var impactLabel = new Label
        {
            Text = "جارٍ قراءة برامج بدء التشغيل وبيانات أثر الإقلاع من ويندوز...",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "حالة قياس أثر بدء التشغيل"
        };

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة برامج بدء التشغيل",
            "يعرض البرامج التي تفتح مع ويندوز مع أثرها الحقيقي على سرعة الإقلاع إن توفر من ويندوز. NVDA والأمان والصوت محمية تلقائياً.");
        list.Columns.Add("اسم البرنامج", 175);
        list.Columns.Add("الحالة", 80);
        list.Columns.Add("أثر بدء التشغيل", 155);
        list.Columns.Add("مستوى الأمان", 105);
        list.Columns.Add("المصدر", 150);
        list.Columns.Add("المسار / الأمر", 260);
        list.SelectedIndexChanged += (_, _) => UpdateStartupButtons();

        var menu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        menu.Items.Add("تعطيل من بدء التشغيل (آمن وقابل للاستعادة)", null, async (_, _) => await DisableSelectedStartupAsync());
        menu.Items.Add("إعادة تفعيل في بدء التشغيل", null, async (_, _) => await EnableSelectedStartupAsync());
        menu.Items.Add("تحديث القائمة", null, async (_, _) => await LoadStartupEntriesAsync(announce: true));
        list.ContextMenuStrip = menu;

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var btnDisable = NvdaHelper.CreateAccessibleButton("تعطيل من بدء التشغيل", "إيقاف إقلاع البرنامج تلقائياً مع ويندوز مع حفظه في دفتر الرجوع", async (_, _) => await DisableSelectedStartupAsync(), 190);
        var btnEnable = NvdaHelper.CreateAccessibleButton("إعادة تفعيل", "إعادة تشغيل البرنامج مع بدء ويندوز من النسخة الاحتياطية", async (_, _) => await EnableSelectedStartupAsync(), 135);
        btnDisable.Enabled = false;
        btnEnable.Enabled = false;
        bottom.Controls.AddRange([btnDisable, btnEnable]);

        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(impactLabel, 0, 1);
        layout.Controls.Add(list, 0, 2);
        layout.Controls.Add(bottom, 0, 3);
        tab.Controls.Add(layout);

        return (filterCombo, impactLabel, list, btnDisable, btnEnable);
    }

    public async Task RefreshAllAsync()
    {
        await LoadAppsAsync(announce: false);
        if (_win32LoadedOnce) await LoadWin32ProgramsAsync(announce: false);
        if (_servicesLoadedOnce) await LoadServicesAsync(announce: false);
        if (_startupLoadedOnce) await LoadStartupEntriesAsync(announce: false);
    }

    private async Task LoadAppsAsync(bool announce)
    {
        bool includeProtected = _appFilterCombo.SelectedIndex == 1;
        _statusCallback("جارٍ قراءة تطبيقات ويندوز والمتجر...", false);
        _apps = await _bloatwareService.GetInstalledAppsAsync(includeProtected: includeProtected);
        RenderApps();
        if (announce) _statusCallback($"تم تحميل {_apps.Count} تطبيق.", false);
    }

    private void RenderApps()
    {
        var query = _appSearchBox.Text.Trim();
        var filtered = _apps.Where(a =>
            string.IsNullOrEmpty(query) ||
            a.DisplayNameAr.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            a.PackageName.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        _appsList.BeginUpdate();
        _appsList.Items.Clear();
        foreach (var app in filtered)
        {
            var item = new ListViewItem(app.DisplayNameAr) { Tag = app };
            item.SubItems.Add(app.Safety.ToArabicLabel());
            item.SubItems.Add(app.DescriptionAr);
            item.SubItems.Add(app.PackageName);
            _appsList.Items.Add(item);
        }
        _appsList.EndUpdate();
        UpdateAppButtons();
    }

    private void UpdateAppButtons()
    {
        var app = _appsList.SelectedItems.Count > 0 ? _appsList.SelectedItems[0].Tag as WindowsAppItem : null;
        _btnRemoveApp.Enabled = app != null && app.CanRemove;
    }

    private async Task RemoveSelectedAppAsync()
    {
        if (_appsList.SelectedItems.Count == 0 || _appsList.SelectedItems[0].Tag is not WindowsAppItem app)
            return;

        var decision = SafetyPolicy.EvaluateAppPackage(app.PackageName, out _, out _);
        if (!decision.CanExecute)
        {
            _statusCallback(decision.WarningMessageAr, true);
            return;
        }

        string title = decision.RequiresConfirmation ? $"تحذير قبل حذف: {app.DisplayNameAr}" : $"تأكيد إزالة التطبيق: {app.DisplayNameAr}";
        string message = decision.RequiresConfirmation
            ? $"{decision.WarningMessageAr}{Environment.NewLine}{Environment.NewLine}هل أنت متأكد من إزالة التطبيق ({app.DisplayNameAr})؟"
            : $"سيتم إزالة التطبيق ({app.DisplayNameAr}) من النظام. يمكنك تحديد خيارات الإزالة الإضافية أدناه قبل المتابعة.";

        var confirm = SafetyConfirmDialog.ConfirmWithOptions(
            this,
            title,
            message,
            "نعم، إزالة التطبيق",
            new SafetyDialogOption("allUsers", "حذف نهائي لجميع المستخدمين ومنع عودته مع تحديثات ويندوز", DefaultChecked: false),
            new SafetyDialogOption("restorePoint", "إنشاء نقطة استعادة للنظام قبل الحذف (موصى به)", DefaultChecked: _settings.CreateRestorePointBeforeChanges));

        if (!confirm.Confirmed)
        {
            _statusCallback("تم إلغاء إزالة التطبيق.", false);
            return;
        }

        if (confirm.GetOption("restorePoint", _settings.CreateRestorePointBeforeChanges))
        {
            if (!await TryCreateRestorePointOrAskAsync($"قبل حذف التطبيق {app.PackageName}"))
                return;
        }

        _statusCallback($"جارٍ إزالة ({app.DisplayNameAr})...", false);
        var res = await _bloatwareService.RemoveAppAsync(
            app,
            removeProvisionedForAllUsers: confirm.GetOption("allUsers"),
            confirmedCaution: true,
            createRestorePoint: false);

        _logger.Append("يدوي", $"حذف تطبيق: {app.DisplayNameAr}", res.Success, res.MessageAr);
        if (res.Success) await LoadAppsAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task<bool> TryCreateRestorePointOrAskAsync(string description)
    {
        _statusCallback("جارٍ إنشاء نقطة استعادة للنظام قبل التنفيذ...", false);
        var rpRes = await _restorePointService.CreateRestorePointAsync(description);
        if (rpRes.Success)
            return true;

        _logger.Append("نقاط الاستعادة", description, false, rpRes.MessageAr);
        bool proceed = SafetyConfirmDialog.Confirm(
            this,
            "تعذر إنشاء نقطة استعادة للنظام",
            $"{rpRes.MessageAr}{Environment.NewLine}{Environment.NewLine}هل تريد المتابعة بدون إنشاء نقطة استعادة، أم إلغاء العملية الآن؟",
            "نعم، المتابعة بدون نقطة استعادة");

        if (!proceed)
        {
            _statusCallback("تم إلغاء العملية لعدم إنشاء نقطة استعادة للنظام.", false);
        }

        return proceed;
    }

    private async Task LoadWin32ProgramsAsync(bool announce)
    {
        bool includeProtected = _win32FilterCombo.SelectedIndex == 1;
        _statusCallback("جارٍ قراءة البرامج المثبتة على الجهاز...", false);
        _win32Programs = await _win32AppsService.GetInstalledProgramsAsync(includeProtected);
        RenderWin32Programs();
        if (announce) _statusCallback($"تم تحميل {_win32Programs.Count} برنامج مثبت.", false);
    }

    private void RenderWin32Programs()
    {
        var query = _win32SearchBox.Text.Trim();
        var filtered = _win32Programs.Where(p =>
            string.IsNullOrEmpty(query) ||
            p.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            p.Publisher.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        _win32List.BeginUpdate();
        _win32List.Items.Clear();
        foreach (var p in filtered)
        {
            var item = new ListViewItem(p.DisplayName) { Tag = p };
            item.SubItems.Add(p.EstimatedSizeBytes > 0 ? ByteSizeFormatter.Format(p.EstimatedSizeBytes) : "-");
            item.SubItems.Add(string.IsNullOrWhiteSpace(p.Version) ? "-" : p.Version);
            item.SubItems.Add(p.Safety.ToArabicLabel());
            item.SubItems.Add(p.Publisher);
            item.SubItems.Add(string.IsNullOrWhiteSpace(p.InstallDate) ? "-" : p.InstallDate);
            _win32List.Items.Add(item);
        }
        _win32List.EndUpdate();
        UpdateWin32Buttons();
    }

    private void UpdateWin32Buttons()
    {
        var p = _win32List.SelectedItems.Count > 0 ? _win32List.SelectedItems[0].Tag as Win32ProgramItem : null;
        _btnUninstallWin32.Enabled = p != null && p.CanUninstall;
    }

    private async Task UninstallSelectedWin32Async()
    {
        if (_win32List.SelectedItems.Count == 0 || _win32List.SelectedItems[0].Tag is not Win32ProgramItem p)
            return;

        var decision = SafetyPolicy.EvaluateWin32Program(p.DisplayName, p.Publisher);
        if (!decision.CanExecute)
        {
            _statusCallback(decision.WarningMessageAr, true);
            return;
        }

        var msg = decision.RequiresConfirmation
            ? $"{decision.WarningMessageAr}{Environment.NewLine}{Environment.NewLine}سيتم فتح معالج إلغاء التثبيت الرسمي للبرنامج ({p.DisplayName})."
            : $"سيتم تشغيل معالج إلغاء التثبيت الرسمي للبرنامج ({p.DisplayName}) من ({p.Publisher}).";

        var confirm = SafetyConfirmDialog.ConfirmWithOptions(
            this,
            $"تأكيد إلغاء تثبيت: {p.DisplayName}",
            msg,
            "نعم، تشغيل إلغاء التثبيت",
            new SafetyDialogOption("restorePoint", "إنشاء نقطة استعادة للنظام قبل إلغاء التثبيت", DefaultChecked: _settings.CreateRestorePointBeforeChanges));

        if (!confirm.Confirmed)
            return;

        if (confirm.GetOption("restorePoint", _settings.CreateRestorePointBeforeChanges))
        {
            if (!await TryCreateRestorePointOrAskAsync($"قبل إزالة البرنامج {p.DisplayName}"))
                return;
        }

        _statusCallback($"جارٍ تشغيل إلغاء تثبيت ({p.DisplayName})...", false);
        var res = await _win32AppsService.LaunchUninstallerAsync(
            p,
            confirmedCaution: true,
            createRestorePoint: false);

        _logger.Append("يدوي", $"إلغاء تثبيت برنامج: {p.DisplayName}", res.Success, res.MessageAr);
        await LoadWin32ProgramsAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task LoadServicesAsync(bool announce)
    {
        bool onlyCurated = _serviceFilterCombo.SelectedIndex == 0;
        bool includeProtected = _serviceFilterCombo.SelectedIndex == 2;

        _statusCallback("جارٍ قراءة خدمات ويندوز...", false);
        _services = await _bloatwareService.GetWindowsServicesAsync(onlyCurated, includeProtected);

        _servicesList.BeginUpdate();
        _servicesList.Items.Clear();
        foreach (var svc in _services)
        {
            var item = new ListViewItem(svc.ServiceName) { Tag = svc };
            item.SubItems.Add(svc.DisplayName);
            item.SubItems.Add(svc.Status);
            item.SubItems.Add(svc.StartType);
            item.SubItems.Add(svc.Safety.ToArabicLabel());
            item.SubItems.Add(svc.DescriptionAr);
            _servicesList.Items.Add(item);
        }
        _servicesList.EndUpdate();
        UpdateServiceButtons();

        if (announce) _statusCallback($"تم تحميل {_services.Count} خدمة.", false);
    }

    private void UpdateServiceButtons()
    {
        var svc = _servicesList.SelectedItems.Count > 0 ? _servicesList.SelectedItems[0].Tag as WindowsServiceItem : null;
        if (svc == null)
        {
            _btnDisableService.Enabled = false;
            _btnManualService.Enabled = false;
            _btnRestoreService.Enabled = false;
            return;
        }

        _btnDisableService.Enabled = svc.CanModify;
        _btnManualService.Enabled = svc.CanModify;
        _btnRestoreService.Enabled = _settings.ServiceBackups.Any(b => b.ServiceName.Equals(svc.ServiceName, StringComparison.OrdinalIgnoreCase));
    }

    private async Task ChangeSelectedServiceAsync(string targetStartType)
    {
        if (_servicesList.SelectedItems.Count == 0 || _servicesList.SelectedItems[0].Tag is not WindowsServiceItem svc)
            return;

        var decision = SafetyPolicy.EvaluateWindowsService(svc.ServiceName, out _);
        if (!decision.CanExecute)
        {
            _statusCallback(decision.WarningMessageAr, true);
            return;
        }

        var actionNameAr = targetStartType == "disabled" ? "تعطيل الخدمة" : "تحويل الخدمة إلى يدوي";
        var warnText = decision.RequiresConfirmation
            ? $"{decision.WarningMessageAr}{Environment.NewLine}{Environment.NewLine}سيتم حفظ نسخة احتياطية للحالة الأصلية لتتمكن من استعادتها لاحقاً."
            : $"سيتم تنفيذ ({actionNameAr}) للخدمة ({svc.ServiceName}) مع حفظ نسخة احتياطية لحالتها الأصلية.";

        var confirm = SafetyConfirmDialog.ConfirmWithOptions(
            this,
            $"تأكيد {actionNameAr}: {svc.ServiceName}",
            warnText,
            $"نعم، {actionNameAr}",
            new SafetyDialogOption("restorePoint", "إنشاء نقطة استعادة للنظام قبل التعديل (موصى به)", DefaultChecked: _settings.CreateRestorePointBeforeChanges));

        if (!confirm.Confirmed)
        {
            _statusCallback("تم إلغاء تعديل الخدمة.", false);
            return;
        }

        if (confirm.GetOption("restorePoint", _settings.CreateRestorePointBeforeChanges))
        {
            if (!await TryCreateRestorePointOrAskAsync($"قبل تعديل الخدمة {svc.ServiceName}"))
                return;
        }

        _statusCallback($"جارٍ تحديث الخدمة ({svc.ServiceName})...", false);
        var res = await _bloatwareService.SetServiceStartTypeAsync(
            svc, targetStartType, confirmedCaution: true, _settings, _settingsStore,
            createRestorePoint: false);

        if (res.Success)
        {
            _rollbackService.Record(_settings, _settingsStore, new RollbackEntry
            {
                Kind = RollbackKind.WindowsService,
                TitleAr = $"{actionNameAr}: {svc.DisplayName} ({svc.ServiceName})",
                RestoreDescriptionAr = $"استعادة الخدمة إلى حالتها السابقة ({svc.StartType})",
                TargetKey = svc.ServiceName,
                PreviousValue = svc.StartType
            });
        }

        _logger.Append("يدوي", $"تعديل خدمة: {svc.ServiceName}", res.Success, res.MessageAr);
        await LoadServicesAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task RestoreSelectedServiceAsync()
    {
        if (_servicesList.SelectedItems.Count == 0 || _servicesList.SelectedItems[0].Tag is not WindowsServiceItem svc)
            return;

        _statusCallback($"جارٍ استعادة الحالة الأصلية للخدمة ({svc.ServiceName})...", false);
        var res = await _bloatwareService.RestoreServiceFromBackupAsync(svc.ServiceName, _settings, _settingsStore);
        _logger.Append("يدوي", $"استعادة خدمة: {svc.ServiceName}", res.Success, res.MessageAr);
        await LoadServicesAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task LoadStartupEntriesAsync(bool announce)
    {
        bool includeProtected = _startupFilterCombo.SelectedIndex == 0;
        _statusCallback("جارٍ قراءة برامج بدء التشغيل وبيانات أثر الإقلاع...", false);
        _startupEntries = await _startupService.GetStartupEntriesAsync(_settings, includeProtected);

        _startupList.BeginUpdate();
        _startupList.Items.Clear();
        foreach (var entry in _startupEntries)
        {
            var item = new ListViewItem(entry.Name) { Tag = entry };
            item.SubItems.Add(entry.IsEnabled ? "مفعّل" : "معطّل");
            item.SubItems.Add(entry.ImpactAr);
            item.SubItems.Add(entry.Safety.ToArabicLabel());
            item.SubItems.Add(entry.SourceAr);
            item.SubItems.Add(entry.Command);
            _startupList.Items.Add(item);
        }
        _startupList.EndUpdate();
        UpdateStartupButtons();

        int measuredCount = _startupEntries.Count(e => e.ImpactDelayMs.HasValue);
        _startupImpactLabel.Text = measuredCount > 0
            ? $"بيانات أثر الإقلاع من ويندوز متاحة لـ {measuredCount} برنامج (مرتّبة من الأثقل للأخف في الأعلى)."
            : "بيانات أثر بدء التشغيل غير متاحة حالياً من ويندوز لهذه العناصر (تُعرض بترتيبها العادي دون تخمين).";

        if (announce) _statusCallback($"تم تحميل {_startupEntries.Count} عنصر في بدء التشغيل. {_startupImpactLabel.Text}", false);
    }

    private void UpdateStartupButtons()
    {
        var entry = _startupList.SelectedItems.Count > 0 ? _startupList.SelectedItems[0].Tag as StartupEntryItem : null;
        if (entry == null)
        {
            _btnDisableStartup.Enabled = false;
            _btnEnableStartup.Enabled = false;
            return;
        }

        _btnDisableStartup.Enabled = entry.IsEnabled && entry.CanModify;
        _btnEnableStartup.Enabled = !entry.IsEnabled;
    }

    private async Task DisableSelectedStartupAsync()
    {
        if (_startupList.SelectedItems.Count == 0 || _startupList.SelectedItems[0].Tag is not StartupEntryItem entry)
            return;

        var decision = SafetyPolicy.EvaluateStartupItem(entry.Name, entry.Command);
        if (!decision.CanExecute)
        {
            _statusCallback(decision.WarningMessageAr, true);
            return;
        }

        bool confirmed = true;
        if (decision.RequiresConfirmation)
        {
            confirmed = SafetyConfirmDialog.Confirm(this, $"تأكيد تعطيل بدء التشغيل: {entry.Name}",
                decision.WarningMessageAr, "نعم، تعطيل من بدء التشغيل");
            if (!confirmed) return;
        }

        var res = await _startupService.DisableEntryAsync(entry, confirmedCaution: confirmed, _settings, _settingsStore);
        if (res.Success)
        {
            _rollbackService.Record(_settings, _settingsStore, new RollbackEntry
            {
                Kind = RollbackKind.StartupEntry,
                TitleAr = $"تعطيل برنامج بدء التشغيل: {entry.Name}",
                RestoreDescriptionAr = $"إعادة تفعيل ({entry.Name}) في بدء التشغيل",
                TargetKey = entry.Id,
                PreviousValue = entry.Name
            });
        }

        _logger.Append("بدء التشغيل", $"تعطيل: {entry.Name}", res.Success, res.MessageAr);
        await LoadStartupEntriesAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task EnableSelectedStartupAsync()
    {
        if (_startupList.SelectedItems.Count == 0 || _startupList.SelectedItems[0].Tag is not StartupEntryItem entry)
            return;

        var res = await _startupService.EnableEntryAsync(entry, _settings, _settingsStore);
        _logger.Append("بدء التشغيل", $"إعادة تفعيل: {entry.Name}", res.Success, res.MessageAr);
        await LoadStartupEntriesAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }
}
