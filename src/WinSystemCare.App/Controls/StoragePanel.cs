using System.Diagnostics;
using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

public sealed class StoragePanel : UserControl, INavigableSection
{
    private readonly StorageService _storageService;
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;
    private readonly SettingsHubPanel _hub;

    private List<StorageCategoryItem> _categories;
    private readonly ListView _categoriesList;
    private readonly Label _scanTotalLabel;

    // صفحة محلل حجم المجلدات
    private readonly TextBox _analyzerFolderBox;
    private readonly Label _analyzerSummaryLabel;
    private readonly ListView _analyzerList;
    private readonly Button _btnCancelAnalyzer;
    private CancellationTokenSource? _analyzerCts;

    // صفحة الملفات الكبيرة
    private readonly TextBox _largeFolderBox;
    private readonly NumericUpDown _largeMinMbNum;
    private readonly ListView _largeFilesList;

    // صفحة الملفات المكررة
    private readonly TextBox _dupFolderBox;
    private readonly NumericUpDown _dupMinKbNum;
    private readonly ListView _dupFilesList;

    // صفحة المجلدات الفارغة
    private readonly TextBox _emptyFolderBox;
    private readonly ListView _emptyFoldersList;

    // صفحة الأقراص والاستثناءات
    private readonly ListView _drivesList;
    private readonly ListBox _excludedFoldersList;
    private List<DriveSummaryItem> _drives = [];

    public bool CanGoBack => _hub.CanGoBack;
    public bool TryGoBack() => _hub.TryGoBack();
    public void ResetToHub() => _hub.ResetToHub();
    public void FocusPrimaryControl() => _hub.FocusPrimaryControl();

    public StoragePanel(
        StorageService storageService,
        AppSettings settings,
        SettingsStore settingsStore,
        ExecutionLogger logger,
        Action<string, bool> statusCallback)
    {
        _storageService = storageService;
        _settings = settings;
        _settingsStore = settingsStore;
        _logger = logger;
        _statusCallback = statusCallback;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "تنظيم وتحسين التخزين";

        _categories = _storageService.BuildDefaultCategories();

        _hub = new SettingsHubPanel(
            "تنظيم وتحسين التخزين",
            "اختر أداة تخزين بالأسهم واضغط Enter أو مسافة لفتحها (Escape أو Alt+سهم يمين للرجوع).");

        var cleanPanel = new Panel { Dock = DockStyle.Fill };
        (_categoriesList, _scanTotalLabel) = BuildCleanTab(cleanPanel);

        var analyzerPanel = new Panel { Dock = DockStyle.Fill };
        (_analyzerFolderBox, _analyzerSummaryLabel, _analyzerList, _btnCancelAnalyzer) = BuildFolderAnalyzerTab(analyzerPanel);

        var largePanel = new Panel { Dock = DockStyle.Fill };
        (_largeFolderBox, _largeMinMbNum, _largeFilesList) = BuildLargeFilesTab(largePanel);

        var dupPanel = new Panel { Dock = DockStyle.Fill };
        (_dupFolderBox, _dupMinKbNum, _dupFilesList) = BuildDuplicateFilesTab(dupPanel);

        var emptyPanel = new Panel { Dock = DockStyle.Fill };
        (_emptyFolderBox, _emptyFoldersList) = BuildEmptyFoldersTab(emptyPanel);

        var drivesPanel = new Panel { Dock = DockStyle.Fill };
        (_drivesList, _excludedFoldersList) = BuildDrivesAndExclusionsTab(drivesPanel);

        _hub.AddSubPage(
            "تنظيف التخزين",
            "فحص وحذف الملفات المؤقتة وملفات المتصفحات ومخلّفات التحديثات والنسخ القديمة من ويندوز بتحكم كامل.",
            cleanPanel);

        _hub.AddSubPage(
            "معرفة أكثر المجلدات استهلاكاً للمساحة",
            "حساب أحجام المجلدات وترتيبها من الأكبر للأصغر مع الدخول لأي مجلد بـ Enter لمعرفة أين تذهب المساحة.",
            analyzerPanel);

        _hub.AddSubPage(
            "الباحث عن الملفات الكبيرة",
            "العثور على أكبر الملفات داخل أي مجلد حسب الحجم الذي تحدده وحذف غير المرغوب فيه بأمان.",
            largePanel);

        _hub.AddSubPage(
            "كاشف الملفات المكررة",
            "البحث الدقيق عن الملفات المتطابقة والمكررة وحذف النسخ الزائدة مع إبقاء النسخة الأصلية.",
            dupPanel);

        _hub.AddSubPage(
            "تنظيف المجلدات الفارغة",
            "البحث عن المجلدات الفارغة داخل أي مسار وإزالتها لترتيب القرص.",
            emptyPanel);

        _hub.AddSubPage(
            "تحسين سرعة الأقراص والاستثناءات",
            "تحسين سرعة الأقراص تلقائياً حسب نوع كل قرص، وإدارة قائمة المجلدات التي لا تريد فحصها أبداً.",
            drivesPanel,
            RefreshDrivesAsync);

        Controls.Add(_hub);
        PopulateCategoriesList();
        PopulateExcludedFolders();
    }

    private (ListView, Label) BuildCleanTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var totalLabel = new Label
        {
            Text = "اضغط (فحص الكل) لمعاينة المساحة القابلة للتحرير قبل أي حذف.",
            AutoSize = true,
            AccessibleName = "ملخص فحص التخزين",
            Margin = new Padding(4, 4, 4, 8)
        };

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة فئات تنظيف التخزين",
            "استخدم مفتاح المسافة لتحديد أو إلغاء تحديد كل فئة تنظيف",
            checkBoxes: true);
        list.Columns.Add("الفئة", 250);
        list.Columns.Add("المجموعة", 150);
        list.Columns.Add("الحجم المكتشف", 110);
        list.Columns.Add("الملفات", 75);
        list.Columns.Add("مستوى الأمان", 105);
        list.Columns.Add("الوصف", 260);
        list.ItemChecked += (_, e) =>
        {
            if (e.Item.Tag is StorageCategoryItem cat)
                cat.IsSelected = e.Item.Checked;
        };

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("فحص الكل", "فحص جميع فئات التخزين دون حذف أي ملف", async (_, _) => await ScanAllAsync(), 130));
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("تنظيف المحدد فقط", "تنظيف الفئات المحددة فقط", async (_, _) => await CleanSelectedAsync(), 155));
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديد الآمن فقط", "تحديد جميع الخيارات الآمنة وإلغاء ما يتطلب حذراً", (_, _) => SelectSafeOnly(), 145));
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("إلغاء تحديد الكل", "إلغاء تحديد جميع الفئات", (_, _) => SetAllChecks(false), 145));

        layout.Controls.Add(totalLabel, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bar, 0, 2);
        tab.Controls.Add(layout);

        return (list, totalLabel);
    }

    private (TextBox, NumericUpDown, ListView) BuildLargeFilesTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        top.Controls.Add(new Label { Text = "المجلد:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        var folderBox = new TextBox
        {
            Width = 310,
            Text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            AccessibleName = "مسار مجلد البحث عن الملفات الكبيرة"
        };
        top.Controls.Add(folderBox);
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("استعراض...", "اختيار مجلد للبحث عن الملفات الكبيرة", (_, _) => BrowseFolderInto(folderBox), 100));
        top.Controls.Add(new Label { Text = "أكبر من (ميجابايت):", AutoSize = true, Margin = new Padding(6, 8, 4, 4) });
        var minMb = new NumericUpDown { Minimum = 1, Maximum = 50000, Value = 100, Width = 80, AccessibleName = "الحد الأدنى للحجم بالميجابايت" };
        top.Controls.Add(minMb);
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("بحث", "بدء البحث عن الملفات الكبيرة", async (_, _) => await SearchLargeFilesAsync(), 95));

        var list = NvdaHelper.CreateAccessibleListView("نتائج الملفات الكبيرة", "قائمة أكبر الملفات في المجلد المختار");
        list.Columns.Add("اسم الملف", 220);
        list.Columns.Add("الحجم", 110);
        list.Columns.Add("آخر تعديل", 140);
        list.Columns.Add("المسار الكامل", 420);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        bottom.Controls.Add(NvdaHelper.CreateAccessibleButton("حذف الملف المحدد", "حذف الملف المحدد (إلى سلة المحذوفات وفق الإعدادات)", (_, _) => DeleteSelectedLargeFile(), 165));
        bottom.Controls.Add(NvdaHelper.CreateAccessibleButton("فتح موقع الملف", "فتح المجلد المحتوي على الملف في مستكشف ويندوز", (_, _) => OpenSelectedLargeFileFolder(), 150));

        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bottom, 0, 2);
        tab.Controls.Add(layout);

        return (folderBox, minMb, list);
    }

    private (TextBox, NumericUpDown, ListView) BuildDuplicateFilesTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        top.Controls.Add(new Label { Text = "المجلد:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        var folderBox = new TextBox
        {
            Width = 300,
            Text = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            AccessibleName = "مسار فحص الملفات المكررة"
        };
        top.Controls.Add(folderBox);
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("استعراض...", "اختيار مجلد لفحص الملفات المكررة", (_, _) => BrowseFolderInto(folderBox), 100));
        top.Controls.Add(new Label { Text = "أكبر من (كيلوبايت):", AutoSize = true, Margin = new Padding(6, 8, 4, 4) });
        var minKb = new NumericUpDown { Minimum = 1, Maximum = 1000000, Value = 100, Width = 85, AccessibleName = "الحد الأدنى لحجم الملف المكرر بالكيلوبايت" };
        top.Controls.Add(minKb);
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("فحص المكررات", "البحث الدقيق عن الملفات المتطابقة والمكررة", async (_, _) => await FindDuplicatesAsync(), 130));

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة الملفات المكررة",
            "يتم تحديد النسخ المكررة الزائدة تلقائياً مع إبقاء النسخة الأصلية الأولى غير محددة للأمان",
            checkBoxes: true,
            allowSelectAllShortcut: false);
        list.Columns.Add("المجموعة", 80);
        list.Columns.Add("الحالة", 120);
        list.Columns.Add("الحجم", 110);
        list.Columns.Add("المسار الكامل", 550);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        bottom.Controls.Add(NvdaHelper.CreateAccessibleButton("حذف المكررات المحددة", "نقل النسخ المكررة المحددة إلى سلة المحذوفات مع إبقاء الأصل", (_, _) => DeleteSelectedDuplicates(), 200));

        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bottom, 0, 2);
        tab.Controls.Add(layout);

        return (folderBox, minKb, list);
    }

    private (TextBox, ListView) BuildEmptyFoldersTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        top.Controls.Add(new Label { Text = "المجلد:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        var folderBox = new TextBox
        {
            Width = 360,
            Text = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            AccessibleName = "مسار البحث عن المجلدات الفارغة"
        };
        top.Controls.Add(folderBox);
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("استعراض...", "اختيار مجلد لفحص المجلدات الفارغة", (_, _) => BrowseFolderInto(folderBox), 100));
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("فحص المجلدات الفارغة", "البحث عن جميع المجلدات الفارغة داخل المسار", async (_, _) => await FindEmptyFoldersAsync(), 170));

        var list = NvdaHelper.CreateAccessibleListView("قائمة المجلدات الفارغة", "المجلدات الفارغة المكتشفة", checkBoxes: true);
        list.Columns.Add("مسار المجلد الفارغ", 800);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        bottom.Controls.Add(NvdaHelper.CreateAccessibleButton("حذف المجلدات الفارغة المحددة", "حذف المجلدات الفارغة المحددة فقط", (_, _) => DeleteSelectedEmptyFolders(), 220));

        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bottom, 0, 2);
        tab.Controls.Add(layout);

        return (folderBox, list);
    }

    private (ListView, ListBox) BuildDrivesAndExclusionsTab(Panel tab)
    {
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

        // الأقراص
        var driveGroup = new GroupBox { Text = "تحسين سرعة الأقراص تلقائياً حسب نوع كل قرص", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var dLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        dLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        dLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var drivesList = NvdaHelper.CreateAccessibleListView("قائمة الأقراص الثابتة", "يعرض الأقراص ونوعها والمساحة الحرة");
        drivesList.Columns.Add("القرص", 90);
        drivesList.Columns.Add("الاسم", 140);
        drivesList.Columns.Add("نوع القرص", 190);
        drivesList.Columns.Add("نسبة الاستخدام", 110);
        drivesList.Columns.Add("المساحة الحرة", 130);
        drivesList.Columns.Add("الإجمالي", 130);

        var dBar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        dBar.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث الأقراص", "إعادة قراءة قائمة الأقراص", async (_, _) => await RefreshDrivesAsync(), 140));
        dBar.Controls.Add(NvdaHelper.CreateAccessibleButton("تحسين القرص المحدد", "تحسين سرعة وأداء القرص المختار بالطريقة المناسبة لنوعه تلقائياً", async (_, _) => await OptimizeSelectedDriveAsync(), 180));

        dLayout.Controls.Add(drivesList, 0, 0);
        dLayout.Controls.Add(dBar, 0, 1);
        driveGroup.Controls.Add(dLayout);

        // قائمة الاستثناءات
        var exGroup = new GroupBox { Text = "قائمة المجلدات المستثناة (لا تُفحص ولا تُنظف أبداً)", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var eLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        eLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        eLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var exList = new ListBox
        {
            Dock = DockStyle.Fill,
            AccessibleName = "قائمة المجلدات المستثناة من التخزين"
        };

        var eBar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        eBar.Controls.Add(NvdaHelper.CreateAccessibleButton("إضافة مجلد مستثنى", "اختيار مجلد لاستثنائه نهائياً من الفحص والتنظيف", (_, _) => AddExcludedFolder(), 170));
        eBar.Controls.Add(NvdaHelper.CreateAccessibleButton("إزالة المجلد المحدد", "إزالة المجلد المختار من قائمة الاستثناءات", (_, _) => RemoveSelectedExcludedFolder(), 170));

        eLayout.Controls.Add(exList, 0, 0);
        eLayout.Controls.Add(eBar, 0, 1);
        exGroup.Controls.Add(eLayout);

        split.Controls.Add(driveGroup, 0, 0);
        split.Controls.Add(exGroup, 0, 1);
        tab.Controls.Add(split);

        return (drivesList, exList);
    }

    private void PopulateCategoriesList()
    {
        _categoriesList.BeginUpdate();
        _categoriesList.Items.Clear();
        foreach (var cat in _categories)
        {
            var sizeText = cat.IsCommandBased ? "تنظيف بأمر نظام" : ByteSizeFormatter.Format(cat.ScannedBytes);
            var filesText = cat.IsCommandBased ? "-" : cat.ScannedFilesCount.ToString();
            var item = new ListViewItem(cat.DisplayNameAr)
            {
                Checked = cat.IsSelected,
                Tag = cat
            };
            item.SubItems.Add(cat.GroupNameAr);
            item.SubItems.Add(sizeText);
            item.SubItems.Add(filesText);
            item.SubItems.Add(cat.Safety.ToArabicLabel());
            item.SubItems.Add(cat.DescriptionAr);
            _categoriesList.Items.Add(item);
        }
        _categoriesList.EndUpdate();
    }

    public async Task RefreshDrivesAsync()
    {
        _drives = await _storageService.GetDrivesSummaryAsync();
        _drivesList.BeginUpdate();
        _drivesList.Items.Clear();
        foreach (var d in _drives)
        {
            var item = new ListViewItem(d.Name) { Tag = d };
            item.SubItems.Add(d.VolumeLabel);
            item.SubItems.Add(d.MediaTypeAr);
            item.SubItems.Add($"{d.UsedPercent:0.0}%");
            item.SubItems.Add(ByteSizeFormatter.Format(d.FreeBytes));
            item.SubItems.Add(ByteSizeFormatter.Format(d.TotalBytes));
            _drivesList.Items.Add(item);
        }
        _drivesList.EndUpdate();
    }

    private async Task ScanAllAsync()
    {
        _statusCallback("جارٍ فحص التخزين...", false);
        var progress = new Progress<string>(msg => _scanTotalLabel.Text = msg);
        var summary = await _storageService.ScanCategoriesAsync(_categories, _settings.ExcludedStorageFolders, progress);
        PopulateCategoriesList();
        var msg = $"اكتمل الفحص: تم العثور على {ByteSizeFormatter.Format(summary.TotalBytes)} في {summary.TotalFiles} ملف قابل للتنظيف.";
        _scanTotalLabel.Text = msg;
        _statusCallback(msg, false);
    }

    private async Task CleanSelectedAsync()
    {
        var selected = _categories.Where(c => c.IsSelected).ToList();
        if (selected.Count == 0)
        {
            _statusCallback("لم تحدد أي فئة للتنظيف.", true);
            return;
        }

        var cautionItems = selected.Where(c => c.Safety == SafetyLevel.Caution).ToList();
        if (cautionItems.Count > 0)
        {
            var notes = string.Join(Environment.NewLine, cautionItems.Select(c => $"- {c.DisplayNameAr}: {c.CautionNoteAr}"));
            if (!SafetyConfirmDialog.Confirm(this, "تأكيد خيارات تتطلب حذراً",
                $"اخترت عناصر تتطلب حذراً قبل التنظيف:{Environment.NewLine}{notes}{Environment.NewLine}{Environment.NewLine}هل تريد المتابعة؟"))
            {
                _statusCallback("تم إلغاء عملية التنظيف.", false);
                return;
            }
        }

        _statusCallback("جارٍ تنظيف الفئات المحددة...", false);
        var progress = new Progress<string>(msg => _scanTotalLabel.Text = msg);
        var res = await _storageService.CleanCategoriesAsync(selected, _settings.ExcludedStorageFolders, progress);
        await _storageService.ScanCategoriesAsync(_categories, _settings.ExcludedStorageFolders);
        PopulateCategoriesList();

        var summary = $"اكتمل التنظيف: تم تحرير {ByteSizeFormatter.Format(res.FreedBytes)} وحذف {res.DeletedFilesCount} ملف (تم تخطي {res.SkippedFilesCount} ملف قيد الاستخدام).";
        bool cleanSucceeded = res.Warnings.Count == 0;
        if (!cleanSucceeded)
        {
            summary += $" | ملاحظات: {string.Join("؛ ", res.Warnings)}";
        }
        _scanTotalLabel.Text = summary;
        _logger.Append("يدوي", "تنظيف التخزين", cleanSucceeded, summary);
        _statusCallback(summary, !cleanSucceeded);
    }

    private void SelectSafeOnly()
    {
        foreach (var cat in _categories)
            cat.IsSelected = cat.Safety == SafetyLevel.Safe;
        PopulateCategoriesList();
        _statusCallback("تم تحديد جميع فئات التخزين الآمنة فقط.", false);
    }

    private void SetAllChecks(bool isChecked)
    {
        foreach (var cat in _categories)
            cat.IsSelected = isChecked;
        PopulateCategoriesList();
        _statusCallback(isChecked ? "تم تحديد الكل." : "تم إلغاء تحديد جميع فئات التخزين.", false);
    }

    private async Task SearchLargeFilesAsync()
    {
        var folder = _largeFolderBox.Text.Trim();
        if (!Directory.Exists(folder))
        {
            _statusCallback("المجلد المحدد غير موجود.", true);
            return;
        }

        long minBytes = (long)_largeMinMbNum.Value * 1024L * 1024L;
        _statusCallback("جارٍ البحث عن الملفات الكبيرة...", false);
        var files = await _storageService.FindLargeFilesAsync(folder, minBytes, _settings.ExcludedStorageFolders);

        _largeFilesList.BeginUpdate();
        _largeFilesList.Items.Clear();
        foreach (var f in files)
        {
            var item = new ListViewItem(f.FileName) { Tag = f };
            item.SubItems.Add(ByteSizeFormatter.Format(f.SizeBytes));
            item.SubItems.Add(f.LastModified.ToString("yyyy-MM-dd HH:mm"));
            item.SubItems.Add(f.FullPath);
            _largeFilesList.Items.Add(item);
        }
        _largeFilesList.EndUpdate();

        _statusCallback($"تم العثور على {files.Count} ملف كبير.", false);
    }

    private void DeleteSelectedLargeFile()
    {
        if (_largeFilesList.SelectedItems.Count == 0 || _largeFilesList.SelectedItems[0].Tag is not LargeFileItem file)
        {
            _statusCallback("يرجى اختيار ملف أولاً.", true);
            return;
        }

        var modeText = _settings.DeletePersonalFilesToRecycleBin ? "نقل الملف إلى سلة المحذوفات" : "حذف الملف نهائياً";
        if (!SafetyConfirmDialog.Confirm(this, "تأكيد حذف ملف",
            $"هل تريد {modeText}؟{Environment.NewLine}الملف: {file.FullPath}{Environment.NewLine}الحجم: {ByteSizeFormatter.Format(file.SizeBytes)}",
            "نعم، متابعة الحذف"))
            return;

        if (_storageService.DeleteFileSafely(file.FullPath, _settings.DeletePersonalFilesToRecycleBin))
        {
            _largeFilesList.SelectedItems[0].Remove();
            _logger.Append("يدوي", "حذف ملف كبير", true, $"تم حذف {file.FileName} ({ByteSizeFormatter.Format(file.SizeBytes)})");
            _statusCallback($"تم حذف الملف ({file.FileName}) بنجاح.", false);
        }
        else
        {
            _statusCallback($"تعذر حذف الملف ({file.FileName}).", true);
        }
    }

    private void OpenSelectedLargeFileFolder()
    {
        if (_largeFilesList.SelectedItems.Count == 0 || _largeFilesList.SelectedItems[0].Tag is not LargeFileItem file)
            return;

        try
        {
            if (OperatingSystem.IsWindows())
                Process.Start("explorer.exe", $"/select,\"{file.FullPath}\"");
        }
        catch { }
    }

    private async Task FindDuplicatesAsync()
    {
        var folder = _dupFolderBox.Text.Trim();
        if (!Directory.Exists(folder))
        {
            _statusCallback("المجلد المحدد غير موجود.", true);
            return;
        }

        long minBytes = (long)_dupMinKbNum.Value * 1024L;
        _statusCallback("جارٍ البحث الدقيق عن الملفات المكررة...", false);
        var groups = await _storageService.FindDuplicateFilesAsync(folder, minBytes, _settings.ExcludedStorageFolders);

        _dupFilesList.BeginUpdate();
        _dupFilesList.Items.Clear();
        int groupIndex = 1;
        foreach (var g in groups)
        {
            for (int i = 0; i < g.FilePaths.Count; i++)
            {
                bool isOriginal = i == 0;
                var item = new ListViewItem($"#{groupIndex}")
                {
                    Checked = !isOriginal,
                    Tag = g.FilePaths[i]
                };
                item.SubItems.Add(isOriginal ? "الأصل (محفوظ)" : "نسخة مكررة");
                item.SubItems.Add(ByteSizeFormatter.Format(g.FileSizeBytes));
                item.SubItems.Add(g.FilePaths[i]);
                _dupFilesList.Items.Add(item);
            }
            groupIndex++;
        }
        _dupFilesList.EndUpdate();

        long reclaimable = groups.Sum(g => g.ReclaimableBytes);
        _statusCallback($"تم العثور على {groups.Count} مجموعة ملفات مكررة بمساحة قابلة للتوفير قدرها {ByteSizeFormatter.Format(reclaimable)}.", false);
    }

    private void DeleteSelectedDuplicates()
    {
        var checkedItems = _dupFilesList.CheckedItems.Cast<ListViewItem>().ToList();
        if (checkedItems.Count == 0)
        {
            _statusCallback("لا توجد نسخ مكررة محددة للحذف.", true);
            return;
        }

        if (!SafetyConfirmDialog.Confirm(this, "تأكيد حذف الملفات المكررة",
            $"سيتم حذف {checkedItems.Count} ملف مكرر ({(_settings.DeletePersonalFilesToRecycleBin ? "إلى سلة المحذوفات" : "حذفاً نهائياً")}). هل تريد المتابعة؟",
            "نعم، حذف المكررات المحددة"))
            return;

        int deleted = 0;
        foreach (var item in checkedItems)
        {
            if (item.Tag is string path && _storageService.DeleteFileSafely(path, _settings.DeletePersonalFilesToRecycleBin))
            {
                item.Remove();
                deleted++;
            }
        }

        _logger.Append("يدوي", "حذف ملفات مكررة", true, $"تم حذف {deleted} ملف مكرر.");
        _statusCallback($"تم حذف {deleted} ملف مكرر بنجاح.", false);
    }

    private async Task FindEmptyFoldersAsync()
    {
        var folder = _emptyFolderBox.Text.Trim();
        if (!Directory.Exists(folder))
        {
            _statusCallback("المجلد المحدد غير موجود.", true);
            return;
        }

        _statusCallback("جارٍ البحث عن المجلدات الفارغة...", false);
        var folders = await _storageService.FindEmptyFoldersAsync(folder, _settings.ExcludedStorageFolders);

        _emptyFoldersList.BeginUpdate();
        _emptyFoldersList.Items.Clear();
        foreach (var f in folders)
        {
            _emptyFoldersList.Items.Add(new ListViewItem(f) { Checked = true, Tag = f });
        }
        _emptyFoldersList.EndUpdate();

        _statusCallback($"تم العثور على {folders.Count} مجلد فارغ.", false);
    }

    private void DeleteSelectedEmptyFolders()
    {
        var selected = _emptyFoldersList.CheckedItems.Cast<ListViewItem>()
            .Select(i => i.Tag as string)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Cast<string>()
            .ToList();

        if (selected.Count == 0)
        {
            _statusCallback("لم تحدد أي مجلدات فارغة.", true);
            return;
        }

        int deleted = _storageService.DeleteEmptyFolders(selected);
        foreach (var item in _emptyFoldersList.CheckedItems.Cast<ListViewItem>().ToList())
        {
            if (item.Tag is string p && !Directory.Exists(p))
                item.Remove();
        }

        _logger.Append("يدوي", "تنظيف المجلدات الفارغة", true, $"تم حذف {deleted} مجلد فارغ.");
        _statusCallback($"تم حذف {deleted} مجلد فارغ بنجاح.", false);
    }

    private async Task OptimizeSelectedDriveAsync()
    {
        if (_drivesList.SelectedItems.Count == 0 || _drivesList.SelectedItems[0].Tag is not DriveSummaryItem drive)
        {
            _statusCallback("يرجى اختيار قرص من القائمة أولاً.", true);
            return;
        }

        _statusCallback($"جارٍ تحسين القرص {drive.Name} ({drive.MediaTypeAr})...", false);
        var res = await _storageService.OptimizeDriveAsync(drive);
        _logger.Append("يدوي", $"تحسين القرص {drive.Name}", res.Success, res.MessageAr);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private void PopulateExcludedFolders()
    {
        _excludedFoldersList.Items.Clear();
        foreach (var f in _settings.ExcludedStorageFolders)
            _excludedFoldersList.Items.Add(f);
    }

    private void AddExcludedFolder()
    {
        using var dlg = new FolderBrowserDialog { Description = "اختر مجلداً لاستثنائه من الفحص والتنظيف" };
        if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
        {
            if (!_settings.ExcludedStorageFolders.Contains(dlg.SelectedPath, StringComparer.OrdinalIgnoreCase))
            {
                _settings.ExcludedStorageFolders.Add(dlg.SelectedPath);
                _settingsStore.Save(_settings);
                PopulateExcludedFolders();
                _statusCallback($"تمت إضافة ({dlg.SelectedPath}) إلى قائمة الاستثناءات.", false);
            }
        }
    }

    private void RemoveSelectedExcludedFolder()
    {
        if (_excludedFoldersList.SelectedItem is not string folder)
        {
            _statusCallback("اختر مجلداً من قائمة الاستثناءات لإزالته.", true);
            return;
        }

        _settings.ExcludedStorageFolders.Remove(folder);
        _settingsStore.Save(_settings);
        PopulateExcludedFolders();
        _statusCallback($"تمت إزالة ({folder}) من قائمة الاستثناءات.", false);
    }

    private void BrowseFolderInto(TextBox target)
    {
        using var dlg = new FolderBrowserDialog { InitialDirectory = target.Text };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            target.Text = dlg.SelectedPath;
        }
    }

    private (TextBox, Label, ListView, Button) BuildFolderAnalyzerTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        top.Controls.Add(new Label { Text = "المسار:", AutoSize = true, Margin = new Padding(4, 9, 4, 4) });
        var folderBox = new TextBox
        {
            Width = 300,
            Text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            AccessibleName = "مسار تحليل حجم المجلدات"
        };
        top.Controls.Add(folderBox);
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("استعراض...", "اختيار قرص أو مجلد لتحليل أحجامه", (_, _) => BrowseFolderInto(folderBox), 95));
        top.Controls.Add(NvdaHelper.CreateAccessibleButton("تحليل الأحجام", "حساب أحجام جميع المجلدات الفرعية وترتيبها من الأكبر للأصغر", async (_, _) => await RunFolderAnalyzerAsync(), 130));
        var btnCancel = NvdaHelper.CreateAccessibleButton("إيقاف", "إيقاف التحليل الجاري", (_, _) => _analyzerCts?.Cancel(), 80);
        btnCancel.Enabled = false;
        top.Controls.Add(btnCancel);

        var summaryLabel = new Label
        {
            Text = "اختر مساراً واضغط (تحليل الأحجام). داخل النتائج: Enter للدخول للمجلد، وBackspace للرجوع للأعلى.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "حالة محلل حجم المجلدات"
        };

        var list = NvdaHelper.CreateAccessibleListView(
            "نتائج محلل حجم المجلدات",
            "اضغط Enter للدخول للمجلد المحدد، أو Backspace للرجوع للمجلد الأعلى، أو Shift+F10 لقائمة الخيارات.");
        list.Columns.Add("الاسم", 240);
        list.Columns.Add("النوع", 75);
        list.Columns.Add("الحجم", 115);
        list.Columns.Add("النسبة", 80);
        list.Columns.Add("عدد الملفات", 95);
        list.Columns.Add("المسار الكامل", 300);
        list.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                await DrillIntoSelectedFolderAsync();
            }
            else if (e.KeyCode == Keys.Back)
            {
                e.Handled = true;
                await GoUpAnalyzerFolderAsync();
            }
        };
        list.DoubleClick += async (_, _) => await DrillIntoSelectedFolderAsync();

        var menu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        menu.Items.Add("الدخول للمجلد وتحليله (Enter)", null, async (_, _) => await DrillIntoSelectedFolderAsync());
        menu.Items.Add("الرجوع للمجلد الأعلى (Backspace)", null, async (_, _) => await GoUpAnalyzerFolderAsync());
        menu.Items.Add("فتح في مستكشف ويندوز", null, (_, _) => OpenSelectedAnalyzerItemInExplorer());
        menu.Items.Add("إضافة لقائمة الاستثناءات", null, (_, _) => ExcludeSelectedAnalyzerFolder());
        list.ContextMenuStrip = menu;

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        bottom.Controls.Add(NvdaHelper.CreateAccessibleButton("الدخول للمجلد (Enter)", "تحليل محتويات المجلد الفرعي المحدد", async (_, _) => await DrillIntoSelectedFolderAsync(), 165));
        bottom.Controls.Add(NvdaHelper.CreateAccessibleButton("للأعلى (Backspace)", "العودة للمجلد الأب", async (_, _) => await GoUpAnalyzerFolderAsync(), 155));
        bottom.Controls.Add(NvdaHelper.CreateAccessibleButton("فتح في المستكشف", "فتح المجلد أو الملف المحدد في مستكشف ويندوز", (_, _) => OpenSelectedAnalyzerItemInExplorer(), 145));

        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(summaryLabel, 0, 1);
        layout.Controls.Add(list, 0, 2);
        layout.Controls.Add(bottom, 0, 3);
        tab.Controls.Add(layout);

        return (folderBox, summaryLabel, list, btnCancel);
    }

    private async Task RunFolderAnalyzerAsync()
    {
        var folder = _analyzerFolderBox.Text.Trim();
        if (!Directory.Exists(folder))
        {
            _statusCallback("المسار المحدد للتحليل غير موجود.", true);
            return;
        }

        _analyzerCts?.Cancel();
        _analyzerCts?.Dispose();
        _analyzerCts = new CancellationTokenSource();
        _btnCancelAnalyzer.Enabled = true;

        try
        {
            _statusCallback($"جارٍ تحليل أحجام المجلدات داخل ({folder})...", false);
            var progress = new Progress<string>(msg => _analyzerSummaryLabel.Text = msg);
            var items = await _storageService.AnalyzeFolderSizesAsync(
                folder, _settings.ExcludedStorageFolders, progress, _analyzerCts.Token);

            _analyzerList.BeginUpdate();
            _analyzerList.Items.Clear();
            foreach (var it in items)
            {
                var row = new ListViewItem(it.Name) { Tag = it };
                row.SubItems.Add(it.IsDirectory ? "مجلد" : "ملف");
                row.SubItems.Add(ByteSizeFormatter.Format(it.SizeBytes));
                row.SubItems.Add($"{it.PercentOfParent:0.0}%");
                row.SubItems.Add(it.FileCount.ToString());
                row.SubItems.Add(it.FullPath);
                _analyzerList.Items.Add(row);
            }
            _analyzerList.EndUpdate();

            var total = items.Sum(x => x.SizeBytes);
            var summary = $"اكتمل تحليل ({folder}): إجمالي {ByteSizeFormatter.Format(total)} موزّعة على {items.Count} عنصر.";
            _analyzerSummaryLabel.Text = summary;
            _statusCallback(summary, false);
        }
        catch (OperationCanceledException)
        {
            _analyzerSummaryLabel.Text = "تم إيقاف تحليل حجم المجلدات.";
            _statusCallback("تم إيقاف تحليل حجم المجلدات.", false);
        }
        finally
        {
            _btnCancelAnalyzer.Enabled = false;
        }
    }

    private async Task DrillIntoSelectedFolderAsync()
    {
        if (_analyzerList.SelectedItems.Count == 0 || _analyzerList.SelectedItems[0].Tag is not FolderSizeItem item)
            return;

        if (!item.IsDirectory)
        {
            _statusCallback("العنصر المحدد ملف وليس مجلداً.", true);
            return;
        }

        _analyzerFolderBox.Text = item.FullPath;
        await RunFolderAnalyzerAsync();
    }

    private async Task GoUpAnalyzerFolderAsync()
    {
        var current = _analyzerFolderBox.Text.Trim();
        var parent = Directory.GetParent(current);
        if (parent == null)
        {
            _statusCallback("أنت بالفعل في الجذر الأعلى للقرص.", false);
            return;
        }

        _analyzerFolderBox.Text = parent.FullName;
        await RunFolderAnalyzerAsync();
    }

    private void OpenSelectedAnalyzerItemInExplorer()
    {
        if (_analyzerList.SelectedItems.Count == 0 || _analyzerList.SelectedItems[0].Tag is not FolderSizeItem item)
            return;

        try
        {
            if (OperatingSystem.IsWindows())
            {
                var args = item.IsDirectory ? $"\"{item.FullPath}\"" : $"/select,\"{item.FullPath}\"";
                Process.Start("explorer.exe", args);
            }
        }
        catch { }
    }

    private void ExcludeSelectedAnalyzerFolder()
    {
        if (_analyzerList.SelectedItems.Count == 0 || _analyzerList.SelectedItems[0].Tag is not FolderSizeItem item || !item.IsDirectory)
            return;

        if (!_settings.ExcludedStorageFolders.Any(f => f.Equals(item.FullPath, StringComparison.OrdinalIgnoreCase)))
        {
            _settings.ExcludedStorageFolders.Add(item.FullPath);
            _settingsStore.Save(_settings);
            PopulateExcludedFolders();
            _statusCallback($"تمت إضافة ({item.FullPath}) إلى قائمة الاستثناءات.", false);
        }
    }
}
