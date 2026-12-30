using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Safety;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

public sealed class BloatwarePanel : UserControl
{
    private readonly BloatwareService _bloatwareService;
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;

    // تبويب التطبيقات
    private readonly TextBox _appSearchBox;
    private readonly ComboBox _appFilterCombo;
    private readonly ListView _appsList;
    private readonly Button _btnRemoveApp;
    private List<WindowsAppItem> _apps = [];

    // تبويب الخدمات
    private readonly ComboBox _serviceFilterCombo;
    private readonly ListView _servicesList;
    private readonly Button _btnDisableService;
    private readonly Button _btnManualService;
    private readonly Button _btnRestoreService;
    private List<WindowsServiceItem> _services = [];

    public BloatwarePanel(
        BloatwareService bloatwareService,
        AppSettings settings,
        SettingsStore settingsStore,
        ExecutionLogger logger,
        Action<string, bool> statusCallback)
    {
        _bloatwareService = bloatwareService;
        _settings = settings;
        _settingsStore = settingsStore;
        _logger = logger;
        _statusCallback = statusCallback;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "تطبيقات وخدمات ويندوز المرفقة";

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            RowCount = 2,
            ColumnCount = 1
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(NvdaHelper.CreateHeading("تطبيقات وخدمات ويندوز — مع حد أمان صارم"), 0, 0);

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            RightToLeft = RightToLeft.Yes,
            RightToLeftLayout = true,
            AccessibleName = "تبويبات التطبيقات والخدمات"
        };

        var appsTab = new TabPage("تطبيقات ويندوز والمتجر") { Padding = new Padding(8) };
        (_appSearchBox, _appFilterCombo, _appsList, _btnRemoveApp) = BuildAppsTab(appsTab);

        var servicesTab = new TabPage("خدمات ويندوز") { Padding = new Padding(8) };
        (_serviceFilterCombo, _servicesList, _btnDisableService, _btnManualService, _btnRestoreService) = BuildServicesTab(servicesTab);

        tabs.TabPages.AddRange([appsTab, servicesTab]);
        root.Controls.Add(tabs, 0, 1);
        Controls.Add(root);
    }

    private (TextBox, ComboBox, ListView, Button) BuildAppsTab(TabPage tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        top.Controls.Add(new Label { Text = "بحث:", AutoSize = true, Margin = new Padding(4, 9, 4, 4) });
        var searchBox = new TextBox { Width = 220, AccessibleName = "بحث في التطبيقات" };
        searchBox.TextChanged += (_, _) => RenderApps();
        top.Controls.Add(searchBox);

        top.Controls.Add(new Label { Text = "عرض:", AutoSize = true, Margin = new Padding(12, 9, 4, 4) });
        var filterCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 250,
            AccessibleName = "تصفية عرض التطبيقات"
        };
        filterCombo.Items.AddRange(
        [
            "التطبيقات القابلة للإزالة فقط",
            "جميع التطبيقات (مع المحمية للقراءة فقط)"
        ]);
        filterCombo.SelectedIndex = 0;
        filterCombo.SelectedIndexChanged += async (_, _) => await LoadAppsAsync(announce: false);
        top.Controls.Add(filterCombo);

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة تطبيقات ويندوز والمتجر",
            "اضغط Enter أو Delete أو Shift+F10 على أي تطبيق لإزالته. المكونات الأساسية محمية ومقفلة.");
        list.Columns.Add("اسم التطبيق", 230);
        list.Columns.Add("مستوى الأمان", 110);
        list.Columns.Add("الوصف", 340);
        list.Columns.Add("المعرّف التقني للحزمة", 210);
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
        var btnRemove = NvdaHelper.CreateAccessibleButton(
            "إزالة التطبيق المحدد...",
            "فتح نافذة تأكيد حذف التطبيق مع خيار الحذف لجميع المستخدمين",
            async (_, _) => await RemoveSelectedAppAsync(),
            195);
        btnRemove.Enabled = false;
        var btnRefresh = NvdaHelper.CreateAccessibleButton(
            "تحديث القائمة",
            "إعادة قراءة التطبيقات المثبتة من ويندوز",
            async (_, _) => await LoadAppsAsync(announce: true),
            145);

        bottom.Controls.AddRange([btnRemove, btnRefresh]);
        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bottom, 0, 2);
        tab.Controls.Add(layout);

        return (searchBox, filterCombo, list, btnRemove);
    }

    private (ComboBox, ListView, Button, Button, Button) BuildServicesTab(TabPage tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        top.Controls.Add(new Label { Text = "تصفية الخدمات:", AutoSize = true, Margin = new Padding(4, 9, 4, 4) });
        var filterCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 320,
            AccessibleName = "تصفية عرض خدمات ويندوز"
        };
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

    public async Task RefreshAllAsync()
    {
        await LoadAppsAsync(announce: false);
        await LoadServicesAsync(announce: false);
    }

    private async Task LoadAppsAsync(bool announce)
    {
        bool includeProtected = _appFilterCombo.SelectedIndex == 1;
        _statusCallback("جارٍ قراءة تطبيقات ويندوز والمتجر...", false);
        _apps = await _bloatwareService.GetInstalledAppsAsync(includeProtected: includeProtected);
        RenderApps();
        if (announce)
            _statusCallback($"تم تحميل {_apps.Count} تطبيق.", false);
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

        string title = decision.RequiresConfirmation
            ? $"تحذير قبل حذف: {app.DisplayNameAr}"
            : $"تأكيد إزالة التطبيق: {app.DisplayNameAr}";

        string message = decision.RequiresConfirmation
            ? $"{decision.WarningMessageAr}{Environment.NewLine}{Environment.NewLine}هل أنت متأكد من إزالة التطبيق ({app.DisplayNameAr})؟"
            : $"سيتم إزالة التطبيق ({app.DisplayNameAr}) من النظام. يمكنك تحديد خيارات الإزالة الإضافية أدناه قبل المتابعة.";

        // مربع "حذف لجميع المستخدمين" ومربع "نقطة الاستعادة" داخل نافذة التأكيد نفسها لسهولة الوصول بـ NVDA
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

        bool removeAllUsers = confirm.GetOption("allUsers");
        bool createRestorePoint = confirm.GetOption("restorePoint", _settings.CreateRestorePointBeforeChanges);

        _statusCallback($"جارٍ إزالة ({app.DisplayNameAr})...", false);
        var res = await _bloatwareService.RemoveAppAsync(
            app,
            removeProvisionedForAllUsers: removeAllUsers,
            confirmedCaution: true,
            createRestorePoint: createRestorePoint);

        _logger.Append("يدوي", $"حذف تطبيق: {app.DisplayNameAr}", res.Success, res.MessageAr);
        if (res.Success)
            await LoadAppsAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task LoadServicesAsync(bool announce)
    {
        bool onlyCurated = _serviceFilterCombo.SelectedIndex == 0;
        bool includeProtected = _serviceFilterCombo.SelectedIndex == 2;

        _statusCallback("جارٍ قراءة خدمات ويندوز...", false);
        _services = await _bloatwareService.GetWindowsServicesAsync(
            onlyCuratedOptional: onlyCurated,
            includeProtected: includeProtected);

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

        if (announce)
            _statusCallback($"تم تحميل {_services.Count} خدمة.", false);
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
        _btnRestoreService.Enabled = _settings.ServiceBackups.Any(b =>
            b.ServiceName.Equals(svc.ServiceName, StringComparison.OrdinalIgnoreCase));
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

        _statusCallback($"جارٍ تحديث الخدمة ({svc.ServiceName})...", false);
        var res = await _bloatwareService.SetServiceStartTypeAsync(
            svc,
            targetStartType,
            confirmedCaution: true,
            _settings,
            _settingsStore,
            confirm.GetOption("restorePoint", _settings.CreateRestorePointBeforeChanges));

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
}
