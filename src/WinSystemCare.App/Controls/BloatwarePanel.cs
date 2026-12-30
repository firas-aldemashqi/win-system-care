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

    private readonly CheckBox _chkAutoRestorePoint;
    private readonly CheckBox _chkShowProtected;

    // تبويب التطبيقات
    private readonly TextBox _appSearchBox;
    private readonly ListView _appsList;
    private readonly CheckBox _chkRemoveProvisioned;
    private readonly Button _btnRemoveApp;
    private List<WindowsAppItem> _apps = [];

    // تبويب الخدمات
    private readonly CheckBox _chkCuratedServicesOnly;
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
            RowCount = 3,
            ColumnCount = 1
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(NvdaHelper.CreateHeading("حذف تطبيقات ويندوز المرفقة وإدارة الخدمات — بحد أمان صارم"), 0, 0);

        var topSafetyBar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        _chkAutoRestorePoint = new CheckBox
        {
            Text = "إنشاء نقطة استعادة للنظام تلقائياً قبل أي حذف أو تعديل (موصى به)",
            AutoSize = true,
            Checked = _settings.CreateRestorePointBeforeChanges
        };
        _chkAutoRestorePoint.CheckedChanged += (_, _) =>
        {
            _settings.CreateRestorePointBeforeChanges = _chkAutoRestorePoint.Checked;
            _settingsStore.Save(_settings);
        };

        _chkShowProtected = new CheckBox
        {
            Text = "إظهار المكونات والخدمات المحمية (مقفلة للقراءة فقط)",
            AutoSize = true,
            Checked = false,
            Margin = new Padding(16, 3, 4, 3)
        };
        _chkShowProtected.CheckedChanged += async (_, _) => await RefreshAllAsync();

        topSafetyBar.Controls.AddRange([_chkAutoRestorePoint, _chkShowProtected]);
        root.Controls.Add(topSafetyBar, 0, 1);

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            RightToLeft = RightToLeft.Yes,
            RightToLeftLayout = true,
            AccessibleName = "تبويبات التطبيقات والخدمات"
        };

        // 1. التطبيقات المرفقة
        var appsTab = new TabPage("تطبيقات ويندوز المرفقة") { Padding = new Padding(8) };
        (_appSearchBox, _appsList, _chkRemoveProvisioned, _btnRemoveApp) = BuildAppsTab(appsTab);

        // 2. خدمات ويندوز
        var servicesTab = new TabPage("خدمات ويندوز الاختيارية") { Padding = new Padding(8) };
        (_chkCuratedServicesOnly, _servicesList, _btnDisableService, _btnManualService, _btnRestoreService) = BuildServicesTab(servicesTab);

        tabs.TabPages.AddRange([appsTab, servicesTab]);
        root.Controls.Add(tabs, 0, 2);
        Controls.Add(root);
    }

    private (TextBox, ListView, CheckBox, Button) BuildAppsTab(TabPage tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        top.Controls.Add(new Label { Text = "بحث عن تطبيق:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        var searchBox = new TextBox { Width = 240, AccessibleName = "بحث في التطبيقات المرفقة" };
        searchBox.TextChanged += (_, _) => RenderApps();
        top.Controls.Add(searchBox);
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("تحميل / تحديث التطبيقات", "قراءة قائمة التطبيقات المرفقة المثبتة في ويندوز", async (_, _) => await LoadAppsAsync(announce: true), 185));

        var list = NvdaHelper.CreateAccessibleListView(
            "جدول تطبيقات ويندوز المرفقة",
            "يعرض التطبيقات المرفقة وتصنيف الأمان النصي. مكونات النظام الأساسية محمية ومقفلة.");
        list.Columns.Add("اسم التطبيق", 230);
        list.Columns.Add("مستوى الأمان", 110);
        list.Columns.Add("الوصف", 340);
        list.Columns.Add("المعرّف التقني للحزمة", 210);
        list.SelectedIndexChanged += (_, _) => UpdateAppButtons();

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var chkProv = new CheckBox
        {
            Text = "حذف نهائي لجميع المستخدمين ومنع عودته مع التحديثات",
            AutoSize = true,
            Checked = false,
            Margin = new Padding(8, 8, 4, 4)
        };
        var btnRemove = NvdaHelper.CreateAccessibleButton("إزالة التطبيق المحدد", "إزالة التطبيق المختار (معطّل للمكونات المحمية)", async (_, _) => await RemoveSelectedAppAsync(), 175);
        btnRemove.Enabled = false;

        bottom.Controls.AddRange([btnRemove, chkProv]);
        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bottom, 0, 2);
        tab.Controls.Add(layout);

        return (searchBox, list, chkProv, btnRemove);
    }

    private (CheckBox, ListView, Button, Button, Button) BuildServicesTab(TabPage tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var curatedChk = new CheckBox
        {
            Text = "عرض الخدمات الاختيارية الشائعة فقط (أكثر أماناً ووضوحاً)",
            AutoSize = true,
            Checked = true,
            Margin = new Padding(8, 8, 4, 4)
        };
        curatedChk.CheckedChanged += async (_, _) => await LoadServicesAsync(announce: false);
        top.Controls.Add(curatedChk);
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("تحميل / تحديث الخدمات", "قراءة قائمة خدمات ويندوز وحالتها الحالية", async (_, _) => await LoadServicesAsync(announce: true), 180));

        var list = NvdaHelper.CreateAccessibleListView(
            "جدول خدمات ويندوز",
            "يعرض اسم الخدمة وحالتها ونمط التشغيل ومستوى الأمان. خدمات الصوت وNVDA والنظام الأساسية محمية ومقفلة.");
        list.Columns.Add("اسم الخدمة", 145);
        list.Columns.Add("الاسم الظاهر", 190);
        list.Columns.Add("الحالة", 85);
        list.Columns.Add("نمط التشغيل", 95);
        list.Columns.Add("مستوى الأمان", 110);
        list.Columns.Add("الوصف", 310);
        list.SelectedIndexChanged += (_, _) => UpdateServiceButtons();

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var btnDisable = NvdaHelper.CreateAccessibleButton("تعطيل الخدمة (مع نسخ احتياطي)", "إيقاف وتعطيل الخدمة مع حفظ حالتها الأصلية", async (_, _) => await ChangeSelectedServiceAsync("disabled"), 220);
        var btnManual = NvdaHelper.CreateAccessibleButton("تحويل إلى يدوي", "تحويل الخدمة إلى بدء تشغيل يدوي عند الحاجة فقط", async (_, _) => await ChangeSelectedServiceAsync("manual"), 145);
        var btnRestore = NvdaHelper.CreateAccessibleButton("استعادة الحالة الأصلية", "استعادة نمط تشغيل الخدمة من النسخة الاحتياطية", async (_, _) => await RestoreSelectedServiceAsync(), 175);
        btnDisable.Enabled = false;
        btnManual.Enabled = false;
        btnRestore.Enabled = false;

        bottom.Controls.AddRange([btnDisable, btnManual, btnRestore]);
        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bottom, 0, 2);
        tab.Controls.Add(layout);

        return (curatedChk, list, btnDisable, btnManual, btnRestore);
    }

    public async Task RefreshAllAsync()
    {
        await LoadAppsAsync(announce: false);
        await LoadServicesAsync(announce: false);
    }

    private async Task LoadAppsAsync(bool announce)
    {
        _statusCallback("جارٍ قراءة تطبيقات ويندوز المرفقة...", false);
        _apps = await _bloatwareService.GetInstalledAppsAsync(includeProtected: _chkShowProtected.Checked);
        RenderApps();
        if (announce)
            _statusCallback($"تم تحميل {_apps.Count} تطبيق مرفق.", false);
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

        bool confirmedCaution = false;
        if (decision.RequiresConfirmation)
        {
            confirmedCaution = SafetyConfirmDialog.Confirm(this, $"تحذير قبل حذف {app.DisplayNameAr}",
                $"{decision.WarningMessageAr}{Environment.NewLine}{Environment.NewLine}هل تريد المتابعة وحذف ({app.DisplayNameAr})؟",
                "نعم، حذف التطبيق");
            if (!confirmedCaution)
            {
                _statusCallback("تم إلغاء حذف التطبيق.", false);
                return;
            }
        }
        else
        {
            if (!SafetyConfirmDialog.Confirm(this, "تأكيد إزالة تطبيق مرفق",
                $"هل تريد إزالة التطبيق ({app.DisplayNameAr})؟",
                "نعم، إزالة التطبيق"))
                return;
        }

        _statusCallback($"جارٍ إزالة ({app.DisplayNameAr})...", false);
        var res = await _bloatwareService.RemoveAppAsync(
            app,
            _chkRemoveProvisioned.Checked,
            confirmedCaution,
            _chkAutoRestorePoint.Checked);

        _logger.Append("يدوي", $"حذف تطبيق: {app.DisplayNameAr}", res.Success, res.MessageAr);
        if (res.Success)
            await LoadAppsAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task LoadServicesAsync(bool announce)
    {
        _statusCallback("جارٍ قراءة خدمات ويندوز...", false);
        _services = await _bloatwareService.GetWindowsServicesAsync(
            onlyCuratedOptional: _chkCuratedServicesOnly.Checked,
            includeProtected: _chkShowProtected.Checked);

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

        bool confirmedCaution = false;
        if (decision.RequiresConfirmation)
        {
            confirmedCaution = SafetyConfirmDialog.Confirm(this, $"تحذير قبل تعديل الخدمة {svc.ServiceName}",
                $"{decision.WarningMessageAr}{Environment.NewLine}{Environment.NewLine}سيتم حفظ نسخة احتياطية للحالة الأصلية لتتمكن من التراجع لاحقاً. هل تريد المتابعة؟",
                "نعم، تعديل الخدمة");
            if (!confirmedCaution)
            {
                _statusCallback("تم إلغاء تعديل الخدمة.", false);
                return;
            }
        }

        _statusCallback($"جارٍ تحديث الخدمة ({svc.ServiceName})...", false);
        var res = await _bloatwareService.SetServiceStartTypeAsync(
            svc, targetStartType, confirmedCaution, _settings, _settingsStore, _chkAutoRestorePoint.Checked);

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
