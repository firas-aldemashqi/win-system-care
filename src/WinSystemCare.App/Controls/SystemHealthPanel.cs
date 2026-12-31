using System.Reflection;
using System.Text;
using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

public sealed class SystemHealthPanel : UserControl, INavigableSection
{
    private readonly SystemMaintenanceService _maintenanceService;
    private readonly HardwareHealthService _healthService;
    private readonly RestorePointService _restorePointService;
    private readonly StorageService _storageService;
    private readonly BloatwareService _bloatwareService;
    private readonly StartupService _startupService;
    private readonly RollbackService _rollbackService;
    private readonly DiagnosticReportService _diagnosticService;
    private readonly SessionChangeTrackerService _sessionTrackerService;
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;
    private readonly SettingsHubPanel _hub;

    // 1. صفحة الإصلاح والشبكة
    private readonly ListView _repairToolsList;
    private readonly TextBox _repairOutputBox;

    // 2. صفحة صحة الجهاز والطاقة
    private readonly Label _disksWarningSummaryLabel;
    private readonly ListView _disksHealthList;
    private readonly TextBox _batteryReportBox;
    private readonly ComboBox _powerPlansCombo;
    private readonly Label _hibernationLabel;
    private readonly Button _btnToggleHibernation;
    private List<PowerPlanItem> _powerPlans = [];
    private bool _hibernationEnabled;
    private long _hibernationBytes;

    // 3. صفحة التقرير التشخيصي بضغطة
    private readonly Label _diagSummaryLabel;
    private readonly TextBox _diagReportBox;
    private readonly Button _btnGenerateDiag;
    private readonly Button _btnSaveDiag;
    private readonly Button _btnCopyDiag;

    // 4. صفحة ماذا تغيّر من آخر مرة
    private readonly Label _diffSummaryLabel;
    private readonly ListView _diffList;
    private readonly Button _btnCheckDiff;
    private readonly Button _btnSaveBaseline;
    private SystemSessionSnapshot? _lastCapturedSnapshot;

    // 5. صفحة دفتر الرجوع الشامل
    private readonly Label _rollbackSummaryLabel;
    private readonly ListView _rollbackList;
    private readonly Button _btnRevertLatest;
    private readonly Button _btnRevertSelected;

    // 6. صفحة نقاط الاستعادة
    private readonly Label _restoreSummaryLabel;
    private readonly ListView _restorePointsList;
    private readonly Button _btnDeleteRestorePoint;

    private bool _healthLoadedOnce;
    private bool _diffLoadedOnce;

    public bool CanGoBack => _hub.CanGoBack;
    public bool TryGoBack() => _hub.TryGoBack();
    public void ResetToHub() => _hub.ResetToHub();
    public void FocusPrimaryControl() => _hub.FocusPrimaryControl();

    public SystemHealthPanel(
        SystemMaintenanceService maintenanceService,
        HardwareHealthService healthService,
        RestorePointService restorePointService,
        StorageService storageService,
        BloatwareService bloatwareService,
        StartupService startupService,
        RollbackService rollbackService,
        DiagnosticReportService diagnosticService,
        SessionChangeTrackerService sessionTrackerService,
        AppSettings settings,
        SettingsStore settingsStore,
        ExecutionLogger logger,
        Action<string, bool> statusCallback)
    {
        _maintenanceService = maintenanceService;
        _healthService = healthService;
        _restorePointService = restorePointService;
        _storageService = storageService;
        _bloatwareService = bloatwareService;
        _startupService = startupService;
        _rollbackService = rollbackService;
        _diagnosticService = diagnosticService;
        _sessionTrackerService = sessionTrackerService;
        _settings = settings;
        _settingsStore = settingsStore;
        _logger = logger;
        _statusCallback = statusCallback;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "صيانة النظام وصحة الجهاز";

        _hub = new SettingsHubPanel(
            "صيانة النظام وصحة الجهاز",
            "اختر أداة بالأسهم واضغط Enter أو مسافة لفتحها (Escape أو Alt+سهم يمين للرجوع).");

        var repairPanel = new Panel { Dock = DockStyle.Fill };
        (_repairToolsList, _repairOutputBox) = BuildRepairTab(repairPanel);

        var hardwarePanel = new Panel { Dock = DockStyle.Fill };
        (_disksWarningSummaryLabel, _disksHealthList, _batteryReportBox, _powerPlansCombo, _hibernationLabel, _btnToggleHibernation) = BuildHardwareTab(hardwarePanel);

        var diagPanel = new Panel { Dock = DockStyle.Fill };
        (_diagSummaryLabel, _diagReportBox, _btnGenerateDiag, _btnSaveDiag, _btnCopyDiag) = BuildDiagnosticReportTab(diagPanel);

        var diffPanel = new Panel { Dock = DockStyle.Fill };
        (_diffSummaryLabel, _diffList, _btnCheckDiff, _btnSaveBaseline) = BuildSessionDiffTab(diffPanel);

        var rollbackPanel = new Panel { Dock = DockStyle.Fill };
        (_rollbackSummaryLabel, _rollbackList, _btnRevertLatest, _btnRevertSelected) = BuildRollbackTab(rollbackPanel);

        var restorePanel = new Panel { Dock = DockStyle.Fill };
        (_restoreSummaryLabel, _restorePointsList, _btnDeleteRestorePoint) = BuildRestorePointsTab(restorePanel);

        _hub.AddSubPage(
            "إصلاح النظام والشبكة",
            "أدوات ويندوز الرسمية: إنعاش اتصال الإنترنت، إصلاح الشبكة، فحص وإصلاح ملفات ويندوز، إنعاش سطح المكتب، وإعادة تشغيل الصوت.",
            repairPanel);

        _hub.AddSubPage(
            "صحة الجهاز والبطارية والطاقة",
            "فحص صحة الأقراص مع التحذير المبكر قبل فقدان البيانات، تقرير البطارية المفصّل، خطط الطاقة، وإدارة وضع الإسبات.",
            hardwarePanel,
            async () =>
            {
                if (!_healthLoadedOnce)
                {
                    _healthLoadedOnce = true;
                    await RefreshHardwareAndPowerAsync(announce: false);
                }
            });

        _hub.AddSubPage(
            "التقرير التشخيصي بضغطة",
            "إنشاء ملف نصي شامل (خالٍ من أي كلمات مرور أو أسرار) لإرساله لمن يدعمك عند حدوث مشكلة.",
            diagPanel);

        _hub.AddSubPage(
            "ماذا تغيّر من آخر مرة",
            "مقارنة حالة الجهاز بالجلسة السابقة: المساحة الحرة، برامج بدء التشغيل الجديدة، الخدمات، وتحديثات ويندوز.",
            diffPanel,
            async () =>
            {
                if (!_diffLoadedOnce)
                {
                    _diffLoadedOnce = true;
                    await RefreshSessionDiffAsync(announce: false);
                }
            });

        _hub.AddSubPage(
            "دفتر الرجوع الشامل",
            "استعراض آخر التعديلات القابلة للرجوع والتراجع عن آخر عملية أو أي عملية محددة بضغطة واحدة.",
            rollbackPanel,
            () => { RefreshRollbackList(); return Task.CompletedTask; });

        _hub.AddSubPage(
            "إدارة نقاط الاستعادة",
            "عرض نقاط استعادة النظام الموجودة، إنشاء نقطة استعادة يدوية، أو حذف النقاط القديمة لتوفير المساحة.",
            restorePanel,
            () => RefreshRestorePointsAsync(announce: false));

        Controls.Add(_hub);
    }

    private (ListView, TextBox) BuildRepairTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة أدوات إصلاح النظام والشبكة",
            "اختر أداة بالأسهم واضغط Enter أو زر التنفيذ لتشغيلها. جميع الأدوات رسمية من ويندوز.");
        list.Columns.Add("الأداة", 240);
        list.Columns.Add("مستوى الأمان", 110);
        list.Columns.Add("الوظيفة والتأثير", 510);

        AddRepairRow(list, "dns", "إنعاش وتنظيف اتصال الإنترنت", SafetyLevel.Safe, "تحديث ذاكرة عناوين المواقع لحل بطء فتح الصفحات ومشاكل التصفح البسيطة فوراً.");
        AddRepairRow(list, "winsock", "إصلاح وإعادة ضبط إعدادات الشبكة", SafetyLevel.Caution, "إصلاح مشاكل انقطاع أو تعطل اتصال الإنترنت المستعصية (يُفضل إعادة تشغيل الجهاز بعد التنفيذ).");
        AddRepairRow(list, "sfc", "فحص وإصلاح ملفات ويندوز التالفة", SafetyLevel.Safe, "فحص ملفات النظام الأصلية وإصلاح التالف منها تلقائياً بأداة ويندوز الرسمية (يستغرق عدة دقائق).");
        AddRepairRow(list, "dism", "إصلاح النظام العميق (متقدم)", SafetyLevel.Safe, "إصلاح ملفات النظام الأساسية لحل أخطاء التحديثات والمشاكل المستعصية (قد يستغرق 5 إلى 15 دقيقة).");
        AddRepairRow(list, "explorer", "إعادة تشغيل سطح المكتب وشريط المهام", SafetyLevel.Caution, "إنعاش واجهة ويندوز لحل تعليق شريط المهام أو المجلدات دون إعادة تشغيل الجهاز.");
        AddRepairRow(list, "audio", "إصلاح وإعادة تشغيل الصوت فوراً", SafetyLevel.Caution, "إنعاش الصوت لحل انقطاعه المفاجئ (قد ينقطع صوت NVDA لثانية واحدة ثم يعود فوراً).");

        list.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && list.SelectedItems.Count > 0)
            {
                e.Handled = true;
                await RunSelectedRepairToolAsync();
            }
        };

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("تنفيذ الأداة المحددة", "تشغيل أداة الإصلاح المختارة من القائمة", async (_, _) => await RunSelectedRepairToolAsync(), 175));
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("مسح التقرير", "مسح نص التقرير بالأسفل", (_, _) => _repairOutputBox.Clear(), 120));

        var reportGroup = new GroupBox { Text = "تقرير ونتيجة آخر عملية إصلاح", Dock = DockStyle.Fill, Padding = new Padding(6) };
        var outputBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "تقرير نتيجة أداة الإصلاح",
            Text = "اختر أداة إصلاح من القائمة أعلاه واضغط Enter أو (تنفيذ الأداة المحددة) لعرض التقرير هنا."
        };
        reportGroup.Controls.Add(outputBox);

        layout.Controls.Add(list, 0, 0);
        layout.Controls.Add(bar, 0, 1);
        layout.Controls.Add(reportGroup, 0, 2);
        tab.Controls.Add(layout);

        return (list, outputBox);
    }

    private static void AddRepairRow(ListView list, string key, string title, SafetyLevel level, string desc)
    {
        var item = new ListViewItem(title) { Tag = key };
        item.SubItems.Add(level.ToArabicLabel());
        item.SubItems.Add(desc);
        list.Items.Add(item);
    }

    private (Label, ListView, TextBox, ComboBox, Label, Button) BuildHardwareTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 116));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        // 1. صحة الأقراص مع التحذير المبكر
        var diskGroup = new GroupBox { Text = "صحة وسلامة الأقراص (التحذير المبكر قبل فقدان البيانات)", Dock = DockStyle.Fill, Padding = new Padding(6) };
        var diskInner = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        diskInner.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        diskInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var warnLabel = new Label
        {
            Text = "جارٍ فحص صحة الأقراص...",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "ملخص التحذير المبكر للأقراص"
        };

        var diskList = NvdaHelper.CreateAccessibleListView("جدول صحة الأقراص", "يعرض الحالة الصحية والنوع والحرارة والتآكل وأي تحذير مبكر؛ القيم غير المقروءة تُذكر صراحةً كغير متاحة.");
        diskList.Columns.Add("اسم القرص", 190);
        diskList.Columns.Add("النوع", 115);
        diskList.Columns.Add("الحالة الصحية", 125);
        diskList.Columns.Add("السعة", 95);
        diskList.Columns.Add("الحرارة", 85);
        diskList.Columns.Add("التآكل", 85);
        diskList.Columns.Add("التحذير المبكر", 230);

        diskInner.Controls.Add(warnLabel, 0, 0);
        diskInner.Controls.Add(diskList, 0, 1);
        diskGroup.Controls.Add(diskInner);

        // 2. تقرير البطارية
        var batGroup = new GroupBox { Text = "تقرير صحة البطارية (لأجهزة اللابتوب)", Dock = DockStyle.Fill, Padding = new Padding(6) };
        var batBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "تقرير صحة البطارية"
        };
        batGroup.Controls.Add(batBox);

        // 3. خطط الطاقة ووضع الإسبات
        var powerGroup = new GroupBox { Text = "خطط الطاقة وإدارة وضع الإسبات", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var pTable = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 3 };
        pTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        pTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        pTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        pTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));

        pTable.Controls.Add(new Label { Text = "خطة الطاقة:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight }, 0, 0);
        var planCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, AccessibleName = "خطة الطاقة النشطة في ويندوز" };
        var btnApplyPlan = NvdaHelper.CreateAccessibleButton("تطبيق خطة الطاقة", "تفعيل خطة الطاقة المختارة في ويندوز مع حفظها في دفتر الرجوع", async (_, _) => await ApplySelectedPowerPlanAsync(), 195);
        pTable.Controls.Add(planCombo, 1, 0);
        pTable.Controls.Add(btnApplyPlan, 2, 0);

        pTable.Controls.Add(new Label { Text = "وضع الإسبات:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight }, 0, 1);
        var hiberLabel = new Label { Text = "جارٍ فحص حالة وضع الإسبات...", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, AccessibleName = "حالة وضع الإسبات" };
        var btnHiber = NvdaHelper.CreateAccessibleButton("تعطيل / تفعيل الإسبات", "تعطيل أو تفعيل وضع الإسبات لتوفير مساحة على القرص مع حفظ التغيير في دفتر الرجوع", async (_, _) => await ToggleHibernationAsync(), 195);
        pTable.Controls.Add(hiberLabel, 1, 1);
        pTable.Controls.Add(btnHiber, 2, 1);
        powerGroup.Controls.Add(pTable);

        // 4. شريط تحديث
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        footer.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث فحص صحة الجهاز والطاقة", "إعادة قراءة صحة الأقراص والبطارية وخطط الطاقة", async (_, _) => await RefreshHardwareAndPowerAsync(announce: true), 235));

        layout.Controls.Add(diskGroup, 0, 0);
        layout.Controls.Add(batGroup, 0, 1);
        layout.Controls.Add(powerGroup, 0, 2);
        layout.Controls.Add(footer, 0, 3);
        tab.Controls.Add(layout);

        return (warnLabel, diskList, batBox, planCombo, hiberLabel, btnHiber);
    }

    private (Label, TextBox, Button, Button, Button) BuildDiagnosticReportTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var summaryLabel = new Label
        {
            Text = "اضغط (إنشاء التقرير التشخيصي الآن) لتجهيز ملف نصي خالٍ تماماً من كلمات المرور والأسرار.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "حالة التقرير التشخيصي"
        };

        var reportBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "محتوى التقرير التشخيصي",
            AccessibleDescription = "نص عادي يضم ملخص الأقراص والبطارية والخدمات والمجدول وتحديثات ويندوز والأجهزة التي بها مشاكل دون أي أسرار",
            Text = "اضغط على زر (إنشاء التقرير التشخيصي الآن) بالأسفل لعرض التقرير هنا وحفظه."
        };

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var btnGen = NvdaHelper.CreateAccessibleButton("إنشاء التقرير التشخيصي الآن", "جمع بيانات التشخيص في تقرير نصي واحد خالٍ من الأسرار", async (_, _) => await GenerateDiagnosticReportAsync(), 220);
        var btnSave = NvdaHelper.CreateAccessibleButton("حفظ كملف نصي...", "حفظ التقرير التشخيصي كملف نصي UTF-8 لإرساله للدعم", (_, _) => SaveDiagnosticReportToFile(), 165);
        var btnCopy = NvdaHelper.CreateAccessibleButton("نسخ التقرير", "نسخ كامل نص التقرير إلى الحافظة", (_, _) => CopyDiagnosticReportToClipboard(), 135);
        btnSave.Enabled = false;
        btnCopy.Enabled = false;

        bar.Controls.AddRange([btnGen, btnSave, btnCopy]);

        layout.Controls.Add(summaryLabel, 0, 0);
        layout.Controls.Add(reportBox, 0, 1);
        layout.Controls.Add(bar, 0, 2);
        tab.Controls.Add(layout);

        return (summaryLabel, reportBox, btnGen, btnSave, btnCopy);
    }

    private (Label, ListView, Button, Button) BuildSessionDiffTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var summaryLabel = new Label
        {
            Text = "جارٍ مقارنة حالة الجهاز مع آخر جلسة مسجّلة...",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "ملخص التغييرات منذ آخر مرة"
        };

        var list = NvdaHelper.CreateAccessibleListView(
            "قائمة التغييرات منذ آخر مرة",
            "يعرض الفروقات الحقيقية في المساحة الحرة وبرامج بدء التشغيل والخدمات وتحديثات ويندوز مقارنة بآخر جلسة.");
        list.Columns.Add("الفئة", 145);
        list.Columns.Add("العنصر", 230);
        list.Columns.Add("ما الذي تغيّر", 480);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var btnCheck = NvdaHelper.CreateAccessibleButton("فحص التغييرات الآن", "مقارنة حالة الجهاز الحالية باللقطة السابقة المحفوظة", async (_, _) => await RefreshSessionDiffAsync(announce: true), 175);
        var btnSave = NvdaHelper.CreateAccessibleButton("اعتماد الحالة الحالية كنقطة مقارنة", "حفظ حالة الجهاز الحالية لتكون أساس المقارنة في المرة القادمة", async (_, _) => await SaveNewDiffBaselineAsync(), 240);
        bar.Controls.AddRange([btnCheck, btnSave]);

        layout.Controls.Add(summaryLabel, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bar, 0, 2);
        tab.Controls.Add(layout);

        return (summaryLabel, list, btnCheck, btnSave);
    }

    private (Label, ListView, Button, Button) BuildRollbackTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var summaryLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "ملخص دفتر الرجوع الشامل"
        };

        var list = NvdaHelper.CreateAccessibleListView(
            "دفتر الرجوع الشامل",
            "يعرض العمليات القابلة للتراجع فقط (الخدمات، بدء التشغيل، خطط الطاقة، الإسبات). الحذف النهائي لا يدخل الدفتر.");
        list.Columns.Add("التاريخ والوقت", 145);
        list.Columns.Add("العملية (ماذا تغيّر)", 245);
        list.Columns.Add("كيف سيتم الرجوع", 320);
        list.Columns.Add("الحالة", 120);
        list.SelectedIndexChanged += (_, _) => UpdateRollbackButtons();

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var btnRevertLatest = NvdaHelper.CreateAccessibleButton("التراجع عن آخر عملية", "التراجع الفوري عن أحدث تعديل قابل للرجوع في الدفتر", async (_, _) => await RevertLatestOperationAsync(), 185);
        var btnRevertSelected = NvdaHelper.CreateAccessibleButton("التراجع عن العملية المحددة", "التراجع عن السطر المحدد في دفتر الرجوع", async (_, _) => await RevertSelectedOperationAsync(), 205);
        var btnRefresh = NvdaHelper.CreateAccessibleButton("تحديث الدفتر", "إعادة قراءة قائمة العمليات القابلة للرجوع", (_, _) =>
        {
            RefreshRollbackList();
            _statusCallback(_rollbackSummaryLabel.Text, false);
        }, 135);
        btnRevertLatest.Enabled = false;
        btnRevertSelected.Enabled = false;

        bar.Controls.AddRange([btnRevertLatest, btnRevertSelected, btnRefresh]);

        layout.Controls.Add(summaryLabel, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bar, 0, 2);
        tab.Controls.Add(layout);

        return (summaryLabel, list, btnRevertLatest, btnRevertSelected);
    }

    private (Label, ListView, Button) BuildRestorePointsTab(Panel tab)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var summaryLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "ملخص نقاط الاستعادة"
        };

        var list = NvdaHelper.CreateAccessibleListView("قائمة نقاط استعادة النظام", "يعرض نقاط الاستعادة المحفوظة في ويندوز مع إمكانية إنشاء نقطة جديدة أو حذف النقاط القديمة");
        list.Columns.Add("الرقم", 75);
        list.Columns.Add("تاريخ الإنشاء", 165);
        list.Columns.Add("الوصف", 440);
        list.Columns.Add("النوع", 150);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث القائمة", "إعادة قراءة نقاط استعادة النظام", async (_, _) => await RefreshRestorePointsAsync(announce: true), 140));
        bar.Controls.Add(NvdaHelper.CreateAccessibleButton("إنشاء نقطة استعادة الآن", "إنشاء نقطة استعادة جديدة للنظام لحفظ الحالة الحالية", async (_, _) => await CreateManualRestorePointAsync(), 195));
        var btnDelete = NvdaHelper.CreateAccessibleButton("حذف النقطة المحددة", "حذف نقطة الاستعادة المختارة لتوفير المساحة", async (_, _) => await DeleteSelectedRestorePointAsync(), 165);
        btnDelete.Enabled = false;
        list.SelectedIndexChanged += (_, _) => btnDelete.Enabled = list.SelectedItems.Count > 0;
        bar.Controls.Add(btnDelete);

        layout.Controls.Add(summaryLabel, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(bar, 0, 2);
        tab.Controls.Add(layout);

        return (summaryLabel, list, btnDelete);
    }

    public async Task RefreshAllAsync()
    {
        _healthLoadedOnce = true;
        await RefreshHardwareAndPowerAsync(announce: false);
        RefreshRollbackList();
        await RefreshRestorePointsAsync(announce: false);
    }

    private async Task RunSelectedRepairToolAsync()
    {
        if (_repairToolsList.SelectedItems.Count == 0 || _repairToolsList.SelectedItems[0].Tag is not string key)
        {
            _statusCallback("يرجى اختيار أداة من القائمة أولاً.", true);
            return;
        }

        OperationOutcome outcome;
        switch (key)
        {
            case "dns":
                _statusCallback("جارٍ إنعاش وتنظيف اتصال الإنترنت...", false);
                outcome = await _maintenanceService.FlushDnsAsync();
                break;

            case "winsock":
                if (!SafetyConfirmDialog.Confirm(this, "تأكيد إعادة ضبط الشبكة",
                    "سيتم إعادة ضبط إعدادات الشبكة والإنترنت في ويندوز لحل مشاكل الاتصال. قد يتطلب الأمر إعادة تشغيل الجهاز ليكتمل الإصلاح.\n\nهل تريد المتابعة؟",
                    "نعم، إعادة ضبط الشبكة"))
                    return;
                _statusCallback("جارٍ إعادة ضبط إعدادات الشبكة...", false);
                outcome = await _maintenanceService.ResetNetworkWinsockAsync();
                break;

            case "sfc":
                if (!SafetyConfirmDialog.Confirm(this, "تأكيد فحص وإصلاح ملفات ويندوز",
                    "سيبدأ فحص ملفات ويندوز الرسمية وإصلاح التالف منها تلقائياً. قد تستغرق العملية عدة دقائق وستظهر النتيجة هنا عند اكتمالها.",
                    "نعم، بدء الفحص"))
                    return;
                _statusCallback("جارٍ فحص وإصلاح ملفات ويندوز... يرجى الانتظار.", false);
                outcome = await _maintenanceService.RunSfcScanAsync();
                break;

            case "dism":
                if (!SafetyConfirmDialog.Confirm(this, "تأكيد الإصلاح العميق للنظام",
                    "سيبدأ تشغيل أداة مايكروسوفت الرسمية لإصلاح ملفات النظام الأساسية. قد يستغرق التنفيذ 5 إلى 15 دقيقة حسب الجهاز واتصال الإنترنت.",
                    "نعم، بدء الإصلاح"))
                    return;
                _statusCallback("جارٍ تنفيذ الإصلاح العميق للنظام... يرجى الانتظار.", false);
                outcome = await _maintenanceService.RunDismRestoreHealthAsync();
                break;

            case "explorer":
                if (!SafetyConfirmDialog.Confirm(this, "تأكيد إعادة تشغيل سطح المكتب وشريط المهام",
                    "سيختفي سطح المكتب وشريط المهام لثانية واحدة ثم يعودان للعمل تلقائياً. هل تريد المتابعة؟",
                    "نعم، إعادة التشغيل"))
                    return;
                _statusCallback("جارٍ إعادة تشغيل سطح المكتب وشريط المهام...", false);
                outcome = await _maintenanceService.RestartExplorerAsync();
                break;

            case "audio":
                if (!SafetyConfirmDialog.Confirm(this, "تأكيد إعادة تشغيل الصوت",
                    "سيتم إعادة تشغيل الصوت في ويندوز فوراً؛ قد ينقطع صوت NVDA لثانية واحدة ثم يعود تلقائياً. هل تريد المتابعة؟",
                    "نعم، إعادة تشغيل الصوت"))
                    return;
                _statusCallback("جارٍ إعادة تشغيل الصوت...", false);
                outcome = await _maintenanceService.RestartWindowsAudioAsync();
                break;

            default:
                return;
        }

        var toolTitle = _repairToolsList.SelectedItems[0].Text;
        _repairOutputBox.Text = $"[{DateTime.Now:HH:mm:ss}] {toolTitle}{Environment.NewLine}{outcome.MessageAr}" +
            (string.IsNullOrWhiteSpace(outcome.TechnicalDetails) ? string.Empty : $"{Environment.NewLine}{Environment.NewLine}تفاصيل إضافية:{Environment.NewLine}{outcome.TechnicalDetails}");

        _logger.Append("صيانة النظام", toolTitle, outcome.Success, outcome.MessageAr);
        _statusCallback(outcome.MessageAr, !outcome.Success);
    }

    private async Task RefreshHardwareAndPowerAsync(bool announce)
    {
        _statusCallback("جارٍ فحص صحة الأقراص والبطارية وخطط الطاقة...", false);

        var disks = await _healthService.GetDisksHealthAsync();
        _disksHealthList.BeginUpdate();
        _disksHealthList.Items.Clear();
        foreach (var d in disks)
        {
            var item = new ListViewItem(d.FriendlyName);
            item.SubItems.Add(d.MediaTypeAr);
            item.SubItems.Add(d.HealthStatusAr);
            item.SubItems.Add(d.SizeBytes > 0 ? ByteSizeFormatter.Format(d.SizeBytes) : "غير متاح");
            item.SubItems.Add(d.TemperatureC.HasValue ? $"{d.TemperatureC}°C" : "غير متاح");
            item.SubItems.Add(d.WearPercent.HasValue ? $"{d.WearPercent}%" : "غير متاح");
            item.SubItems.Add(d.HasEarlyWarning ? $"تحذير: {d.WarningReasonAr}" : "سليم — لا توجد تحذيرات");
            _disksHealthList.Items.Add(item);
        }
        _disksHealthList.EndUpdate();

        var warnedDisks = disks.Where(d => d.HasEarlyWarning).ToList();
        if (disks.Count == 0)
        {
            _disksWarningSummaryLabel.Text = "لم تتوفر قراءة صحة الأقراص من تعريف التخزين حالياً.";
        }
        else if (warnedDisks.Count > 0)
        {
            _disksWarningSummaryLabel.Text = $"تنبيه مبكر: يوجد {warnedDisks.Count} قرص يحمل تحذيراً — يُنصح بنسخ ملفاتك المهمة فوراً.";
        }
        else
        {
            _disksWarningSummaryLabel.Text = $"جميع الأقراص المقروءة ({disks.Count}) سليمة ولا توجد علامات فشل مبكر.";
        }

        var battery = await _healthService.GetBatteryHealthAsync();
        _batteryReportBox.Text = battery.SummaryAr;

        _powerPlans = await _healthService.GetPowerPlansAsync();
        _powerPlansCombo.Items.Clear();
        int activeIdx = -1;
        for (int i = 0; i < _powerPlans.Count; i++)
        {
            var p = _powerPlans[i];
            _powerPlansCombo.Items.Add(p.IsActive ? $"{p.Name} (النشطة حالياً)" : p.Name);
            if (p.IsActive) activeIdx = i;
        }
        if (activeIdx >= 0) _powerPlansCombo.SelectedIndex = activeIdx;
        else if (_powerPlansCombo.Items.Count > 0) _powerPlansCombo.SelectedIndex = 0;

        (_hibernationEnabled, _hibernationBytes) = _healthService.GetHibernationStatus();
        _hibernationLabel.Text = _hibernationEnabled
            ? $"مفعّل — يحجز حالياً {ByteSizeFormatter.Format(_hibernationBytes)} من قرص النظام."
            : "معطّل — لا يحجز مساحة على القرص حالياً.";
        _btnToggleHibernation.Text = _hibernationEnabled ? "تعطيل الإسبات وتوفير المساحة" : "تفعيل وضع الإسبات";

        if (announce)
            _statusCallback(_disksWarningSummaryLabel.Text, warnedDisks.Count > 0);
    }

    private async Task ApplySelectedPowerPlanAsync()
    {
        if (_powerPlansCombo.SelectedIndex < 0 || _powerPlansCombo.SelectedIndex >= _powerPlans.Count)
        {
            _statusCallback("يرجى اختيار خطة طاقة أولاً.", true);
            return;
        }

        var previousActive = _powerPlans.FirstOrDefault(p => p.IsActive);
        var plan = _powerPlans[_powerPlansCombo.SelectedIndex];
        var res = await _healthService.SetActivePowerPlanAsync(plan);
        _logger.Append("الطاقة", $"تغيير خطة الطاقة: {plan.Name}", res.Success, res.MessageAr);

        if (res.Success && previousActive != null && !previousActive.Guid.Equals(plan.Guid, StringComparison.OrdinalIgnoreCase))
        {
            _rollbackService.Record(_settings, _settingsStore, new RollbackEntry
            {
                Kind = RollbackKind.PowerPlan,
                TitleAr = $"تغيير خطة الطاقة إلى ({plan.Name})",
                RestoreDescriptionAr = $"العودة إلى خطة الطاقة السابقة ({previousActive.Name})",
                TargetKey = previousActive.Guid,
                PreviousValue = previousActive.Name
            });
            RefreshRollbackList();
        }

        if (res.Success)
            await RefreshHardwareAndPowerAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task ToggleHibernationAsync()
    {
        bool previousEnabled = _hibernationEnabled;
        bool targetEnable = !_hibernationEnabled;
        var title = targetEnable ? "تأكيد تفعيل وضع الإسبات" : "تأكيد تعطيل وضع الإسبات وتوفير المساحة";
        var msg = targetEnable
            ? "سيتم تفعيل وضع الإسبات، مما يحجز عدة جيجابايت من مساحة قرص النظام."
            : $"سيتم تعطيل وضع الإسبات وحذف ملفه مما يوفر نحو {ByteSizeFormatter.Format(_hibernationBytes)} من مساحة قرص النظام.\n\nملاحظة: سيوقف ذلك ميزة «بدء التشغيل السريع» وخيار «الإسبات» فقط (ولن يؤثر على وضع السكون أو إيقاف التشغيل العادي).";

        if (!SafetyConfirmDialog.Confirm(this, title, msg, targetEnable ? "نعم، تفعيل الإسبات" : "نعم، تعطيل وتوفير المساحة"))
            return;

        var res = await _healthService.SetHibernationAsync(targetEnable);
        _logger.Append("الطاقة", targetEnable ? "تفعيل الإسبات" : "تعطيل وضع الإسبات", res.Success, res.MessageAr);

        if (res.Success)
        {
            _rollbackService.Record(_settings, _settingsStore, new RollbackEntry
            {
                Kind = RollbackKind.Hibernation,
                TitleAr = targetEnable ? "تفعيل وضع الإسبات" : "تعطيل وضع الإسبات",
                RestoreDescriptionAr = previousEnabled ? "إعادة تفعيل وضع الإسبات" : "إعادة تعطيل وضع الإسبات",
                TargetKey = "hibernation",
                PreviousValue = previousEnabled ? "on" : "off"
            });
            RefreshRollbackList();
        }

        await RefreshHardwareAndPowerAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task GenerateDiagnosticReportAsync()
    {
        _btnGenerateDiag.Enabled = false;
        _diagSummaryLabel.Text = "جارٍ تجميع بيانات التقرير التشخيصي...";
        _statusCallback("جارٍ إنشاء التقرير التشخيصي الشامل...", false);

        try
        {
            var rawVer = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 5, 0);
            var appVer = UpdateService.FormatVersion(new Version(rawVer.Major, rawVer.Minor, Math.Max(0, rawVer.Build)));

            var reportText = await _diagnosticService.BuildReportAsync(
                _storageService, _healthService, _settings, appVer);

            _diagReportBox.Text = reportText;
            _btnSaveDiag.Enabled = true;
            _btnCopyDiag.Enabled = true;
            _diagSummaryLabel.Text = $"تم إنشاء التقرير التشخيصي بنجاح ({DateTime.Now:HH:mm:ss}) — خالٍ من أي كلمات مرور أو أسرار.";
            _logger.Append("التشخيص", "إنشاء تقرير تشخيصي", true, "تم توليد التقرير التشخيصي بنجاح.");
            _statusCallback("اكتمل إنشاء التقرير التشخيصي. يمكنك قراءته الآن أو حفظه كملف نصي.", false);
        }
        catch (Exception ex)
        {
            _diagSummaryLabel.Text = $"تعذر إنشاء التقرير التشخيصي: {ex.Message}";
            _statusCallback(_diagSummaryLabel.Text, true);
        }
        finally
        {
            _btnGenerateDiag.Enabled = true;
        }
    }

    private void SaveDiagnosticReportToFile()
    {
        if (string.IsNullOrWhiteSpace(_diagReportBox.Text))
            return;

        using var dlg = new SaveFileDialog
        {
            Title = "حفظ التقرير التشخيصي",
            Filter = "ملف نصي UTF-8 (*.txt)|*.txt",
            FileName = $"WinSystemCare-Diagnostic-{DateTime.Now:yyyy-MM-dd-HHmm}.txt"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            File.WriteAllText(dlg.FileName, _diagReportBox.Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            _statusCallback($"تم حفظ التقرير التشخيصي في: {dlg.FileName}", false);
        }
        catch (Exception ex)
        {
            _statusCallback($"تعذر حفظ ملف التقرير: {ex.Message}", true);
        }
    }

    private void CopyDiagnosticReportToClipboard()
    {
        if (string.IsNullOrWhiteSpace(_diagReportBox.Text))
            return;

        try
        {
            Clipboard.SetText(_diagReportBox.Text);
            _statusCallback("تم نسخ التقرير التشخيصي إلى الحافظة بنجاح.", false);
        }
        catch (Exception ex)
        {
            _statusCallback($"تعذر نسخ التقرير: {ex.Message}", true);
        }
    }

    private async Task RefreshSessionDiffAsync(bool announce)
    {
        _btnCheckDiff.Enabled = false;
        _btnSaveBaseline.Enabled = false;
        _diffSummaryLabel.Text = "جارٍ فحص حالة الجهاز ومقارنتها بآخر جلسة...";

        try
        {
            var previous = _sessionTrackerService.LoadPreviousSnapshot();
            var current = await _sessionTrackerService.CaptureCurrentSnapshotAsync(
                _storageService, _startupService, _bloatwareService, _diagnosticService, _settings);
            _lastCapturedSnapshot = current;

            var diff = SessionChangeTrackerService.CompareSnapshots(previous, current);

            // في أول تشغيل فقط نحفظ اللقطة الأولى تلقائياً لتكون أساس المقارنة في المرة القادمة
            if (!diff.HasPreviousSnapshot)
            {
                _sessionTrackerService.SaveSnapshot(current);
            }

            _diffList.BeginUpdate();
            _diffList.Items.Clear();
            foreach (var ch in diff.Changes)
            {
                var item = new ListViewItem(ch.CategoryAr);
                item.SubItems.Add(ch.ItemName);
                item.SubItems.Add(ch.ChangeSummaryAr);
                _diffList.Items.Add(item);
            }
            _diffList.EndUpdate();

            _diffSummaryLabel.Text = diff.SummaryAr;
            if (announce)
                _statusCallback(diff.SummaryAr, false);
        }
        catch (Exception ex)
        {
            _diffSummaryLabel.Text = $"تعذرت مقارنة الجلسة: {ex.Message}";
            if (announce) _statusCallback(_diffSummaryLabel.Text, true);
        }
        finally
        {
            _btnCheckDiff.Enabled = true;
            _btnSaveBaseline.Enabled = true;
        }
    }

    private async Task SaveNewDiffBaselineAsync()
    {
        _btnSaveBaseline.Enabled = false;
        try
        {
            var snap = _lastCapturedSnapshot ?? await _sessionTrackerService.CaptureCurrentSnapshotAsync(
                _storageService, _startupService, _bloatwareService, _diagnosticService, _settings);
            _sessionTrackerService.SaveSnapshot(snap);
            _diffList.Items.Clear();
            _diffSummaryLabel.Text = $"تم اعتماد الحالة الحالية ({snap.CapturedAt:yyyy-MM-dd HH:mm}) كنقطة مقارنة جديدة.";
            _statusCallback(_diffSummaryLabel.Text, false);
        }
        finally
        {
            _btnSaveBaseline.Enabled = true;
        }
    }

    public void RefreshRollbackList()
    {
        var entries = _settings.RollbackJournal;
        _rollbackList.BeginUpdate();
        _rollbackList.Items.Clear();
        foreach (var e in entries)
        {
            var item = new ListViewItem(e.Timestamp.ToString("yyyy-MM-dd HH:mm")) { Tag = e };
            item.SubItems.Add(e.TitleAr);
            item.SubItems.Add(e.RestoreDescriptionAr);
            item.SubItems.Add(e.IsReverted ? "تم التراجع" : "قابل للرجوع");
            _rollbackList.Items.Add(item);
        }
        _rollbackList.EndUpdate();

        int revertible = entries.Count(e => !e.IsReverted);
        _rollbackSummaryLabel.Text = entries.Count == 0
            ? "دفتر الرجوع فارغ حالياً — ستُسجّل هنا كل عملية قابلة للرجوع تلقائياً (الحذف النهائي لا يدخل الدفتر)."
            : $"إجمالي العمليات في الدفتر: {entries.Count} (القابلة للرجوع حالياً: {revertible}).";

        UpdateRollbackButtons();
    }

    private void UpdateRollbackButtons()
    {
        _btnRevertLatest.Enabled = _rollbackService.GetLatestRevertible(_settings) != null;
        var selected = _rollbackList.SelectedItems.Count > 0 ? _rollbackList.SelectedItems[0].Tag as RollbackEntry : null;
        _btnRevertSelected.Enabled = selected != null && !selected.IsReverted;
    }

    private async Task RevertLatestOperationAsync()
    {
        var latest = _rollbackService.GetLatestRevertible(_settings);
        if (latest == null)
        {
            _statusCallback("لا توجد عمليات قابلة للرجوع حالياً.", true);
            return;
        }

        await RevertEntryWithConfirmationAsync(latest);
    }

    private async Task RevertSelectedOperationAsync()
    {
        if (_rollbackList.SelectedItems.Count == 0 || _rollbackList.SelectedItems[0].Tag is not RollbackEntry entry)
            return;

        await RevertEntryWithConfirmationAsync(entry);
    }

    private async Task RevertEntryWithConfirmationAsync(RollbackEntry entry)
    {
        if (!SafetyConfirmDialog.Confirm(this, "تأكيد التراجع عن العملية",
            $"العملية: {entry.TitleAr}{Environment.NewLine}التاريخ: {entry.Timestamp:yyyy-MM-dd HH:mm}{Environment.NewLine}إجراء الرجوع: {entry.RestoreDescriptionAr}{Environment.NewLine}{Environment.NewLine}هل تريد التراجع عن هذه العملية الآن؟",
            "نعم، تنفيذ التراجع"))
            return;

        _statusCallback($"جارٍ التراجع عن ({entry.TitleAr})...", false);
        var res = await _rollbackService.RevertEntryAsync(
            entry, _settings, _settingsStore, _bloatwareService, _startupService, _healthService, _logger);

        RefreshRollbackList();
        if (entry.Kind is RollbackKind.PowerPlan or RollbackKind.Hibernation)
            await RefreshHardwareAndPowerAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task RefreshRestorePointsAsync(bool announce)
    {
        var points = await _healthService.GetRestorePointsAsync();
        _restorePointsList.BeginUpdate();
        _restorePointsList.Items.Clear();
        foreach (var rp in points)
        {
            var item = new ListViewItem(rp.SequenceNumber.ToString()) { Tag = rp };
            item.SubItems.Add(rp.CreatedAt == default ? "غير متاح" : rp.CreatedAt.ToString("yyyy-MM-dd HH:mm"));
            item.SubItems.Add(rp.Description);
            item.SubItems.Add(rp.RestorePointTypeAr);
            _restorePointsList.Items.Add(item);
        }
        _restorePointsList.EndUpdate();

        _restoreSummaryLabel.Text = points.Count == 0
            ? "لا توجد نقاط استعادة مسجلة حالياً — يمكنك إنشاء نقطة استعادة يدوية الآن."
            : $"عدد نقاط الاستعادة الموجودة: {points.Count} نقطة (الأحدث في الأعلى).";
        _btnDeleteRestorePoint.Enabled = false;

        if (announce)
            _statusCallback(_restoreSummaryLabel.Text, false);
    }

    private async Task CreateManualRestorePointAsync()
    {
        _statusCallback("جارٍ إنشاء نقطة استعادة يدوية للنظام...", false);
        var desc = $"أداة صيانة النظام — نقطة يدوية {DateTime.Now:yyyy-MM-dd HH:mm}";
        var res = await _restorePointService.CreateRestorePointAsync(desc);
        _logger.Append("نقاط الاستعادة", "إنشاء نقطة استعادة يدوية", res.Success, res.MessageAr);
        await RefreshRestorePointsAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }

    private async Task DeleteSelectedRestorePointAsync()
    {
        if (_restorePointsList.SelectedItems.Count == 0 || _restorePointsList.SelectedItems[0].Tag is not RestorePointItem rp)
            return;

        if (!SafetyConfirmDialog.Confirm(this, "تأكيد حذف نقطة استعادة",
            $"هل تريد حذف نقطة الاستعادة رقم ({rp.SequenceNumber}) — ({rp.Description}) لتوفير المساحة؟ لن يمكنك التراجع إليها بعد الحذف.",
            "نعم، حذف نقطة الاستعادة"))
            return;

        var res = _healthService.DeleteRestorePoint(rp.SequenceNumber);
        _logger.Append("نقاط الاستعادة", $"حذف نقطة استعادة #{rp.SequenceNumber}", res.Success, res.MessageAr);
        await RefreshRestorePointsAsync(announce: false);
        _statusCallback(res.MessageAr, !res.Success);
    }
}
