using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Safety;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

public sealed class RamPanel : UserControl
{
    private readonly RamService _ramService;
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;

    private readonly TextBox _ramDetailsBox;
    private readonly CheckedListBox _cleanOptionsList;

    private readonly TextBox _searchBox;
    private readonly ComboBox _procFilterCombo;
    private readonly ListView _processList;
    private readonly Button _btnTrimProcess;
    private readonly Button _btnCloseProcess;
    private readonly Button _btnToggleWhitelist;

    private List<ProcessMemoryItem> _allProcesses = [];

    public RamPanel(
        RamService ramService,
        AppSettings settings,
        SettingsStore settingsStore,
        ExecutionLogger logger,
        Action<string, bool> statusCallback)
    {
        _ramService = ramService;
        _settings = settings;
        _settingsStore = settingsStore;
        _logger = logger;
        _statusCallback = statusCallback;

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "إدارة وتحسين الرام";

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            RowCount = 4,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 148));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(NvdaHelper.CreateHeading("إدارة وتحسين الرام — مع حد أمان صارم لحماية ويندوز وNVDA"), 0, 0);

        // 1. تفاصيل الذاكرة الحالية
        var detailsGroup = new GroupBox { Text = "تفاصيل الذاكرة الحالية (Ctrl+Shift+R للإعلان الصوتي)", Dock = DockStyle.Fill, Padding = new Padding(6) };
        _ramDetailsBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "تفاصيل استهلاك الرام"
        };
        detailsGroup.Controls.Add(_ramDetailsBox);
        layout.Controls.Add(detailsGroup, 0, 1);

        // 2. خيارات تقليص الرام مجمّعة في قائمة واحدة (Tab واحد + الأسهم + المسافة)
        var cleanGroup = new GroupBox { Text = "خيارات تقليص الرام وإدارة الكاش (تصفح بالأسهم وحدد بالمسافة — الأثر مؤقت)", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var cleanGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        cleanGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cleanGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 195));

        _cleanOptionsList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            IntegralHeight = false,
            AccessibleName = "قائمة خيارات تقليص الرام وإدارة الكاش",
            AccessibleDescription = "استخدم الأسهم ومفتاح المسافة لتحديد الخيارات. تقليص Working Set ينقل الصفحات مؤقتاً، وتفريغ الكاش قد يبطئ فتح الملفات مؤقتاً."
        };
        NvdaHelper.AttachListBoxShortcuts(_cleanOptionsList);
        _cleanOptionsList.Items.Add("تقليص الذاكرة النشطة للبرامج (Working Set — ينقل الصفحات غير النشطة للانتظار/الترحيل مؤقتاً)", true);
        _cleanOptionsList.Items.Add("تفريغ قائمة الانتظار منخفضة الأولوية (يمسح صفحات التحميل المسبق فقط)", true);
        _cleanOptionsList.Items.Add("تفريغ كامل Standby List (يمسح كاش الملفات — قد يبطئ البرامج مؤقتاً حتى يُعاد التحميل)", false);
        _cleanOptionsList.Items.Add("تفريغ كاش ملفات النظام System File Cache (يضطر النظام لإعادة القراءة من القرص مؤقتاً)", false);
        _cleanOptionsList.Items.Add("كتابة وتفريغ الصفحات المعدّلة Modified List (ينقل التغييرات إلى القرص مؤقتاً)", false);

        var cleanBtnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(6, 4, 6, 4)
        };
        cleanBtnPanel.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "تقليص الرام الآن",
            "تنفيذ خيارات تقليص الرام والكاش المحددة مع حماية NVDA ونظام ويندوز",
            async (_, _) => await RunRamOptimizationAsync(),
            175));
        cleanBtnPanel.Controls.Add(NvdaHelper.CreateAccessibleButton(
            "سماع حالة الرام الآن",
            "قراءة ملخص حالة الرام صوتياً الآن",
            (_, _) => AnnounceRamNow(),
            175));

        cleanGrid.Controls.Add(_cleanOptionsList, 0, 0);
        cleanGrid.Controls.Add(cleanBtnPanel, 1, 0);
        cleanGroup.Controls.Add(cleanGrid);
        layout.Controls.Add(cleanGroup, 0, 2);

        // 3. جدول البرامج والعمليات والتحكم بها
        var procGroup = new GroupBox { Text = "البرامج والعمليات المستهلكة للرام (اضغط Shift+F10 لقائمة الخيارات)", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var procLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        procLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        procLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        procLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var filterBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        filterBar.Controls.Add(new Label { Text = "بحث:", AutoSize = true, Margin = new Padding(4, 9, 4, 4) });
        _searchBox = new TextBox { Width = 200, AccessibleName = "البحث في البرامج والعمليات" };
        _searchBox.TextChanged += (_, _) => RenderProcesses();
        filterBar.Controls.Add(_searchBox);

        filterBar.Controls.Add(new Label { Text = "عرض:", AutoSize = true, Margin = new Padding(10, 9, 4, 4) });
        _procFilterCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 235,
            AccessibleName = "تصفية عرض البرامج"
        };
        _procFilterCombo.Items.AddRange(
        [
            "جميع البرامج والعمليات (المحمية مقفلة)",
            "البرامج القابلة للتعديل فقط"
        ]);
        _procFilterCombo.SelectedIndex = 0;
        _procFilterCombo.SelectedIndexChanged += (_, _) => RenderProcesses();
        filterBar.Controls.Add(_procFilterCombo);
        filterBar.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث القائمة", "إعادة قراءة استهلاك الرام", (_, _) => RefreshRamAndProcesses(announce: true), 135));

        _processList = NvdaHelper.CreateAccessibleListView(
            "جدول البرامج المستهلكة للرام",
            "اضغط Shift+F10 لفتح خيارات التحكم بالبرنامج المحدد. برامج النظام وNVDA محمية تلقائياً.");
        _processList.Columns.Add("البرنامج / العملية", 200);
        _processList.Columns.Add("الرقم", 75);
        _processList.Columns.Add("استهلاك الرام", 115);
        _processList.Columns.Add("مستوى الأمان", 115);
        _processList.Columns.Add("التوضيح", 360);
        _processList.SelectedIndexChanged += (_, _) => UpdateProcessActionButtons();

        var procMenu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
        procMenu.Items.Add("تخفيف استهلاك الرام لهذا البرنامج", null, (_, _) => TrimSelectedProcess());
        procMenu.Items.Add("إغلاق البرنامج المحدد...", null, (_, _) => CloseSelectedProcess());
        procMenu.Items.Add("إضافة / إزالة من قائمة الاستثناءات", null, (_, _) => ToggleWhitelistSelectedProcess());
        procMenu.Items.Add(new ToolStripSeparator());
        procMenu.Items.Add("تحديث القائمة", null, (_, _) => RefreshRamAndProcesses(announce: true));
        _processList.ContextMenuStrip = procMenu;

        var actionBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        _btnTrimProcess = NvdaHelper.CreateAccessibleButton("تخفيف رام البرنامج", "تقليل الرام المستهلك للبرنامج المختار دون إغلاقه", (_, _) => TrimSelectedProcess(), 175);
        _btnCloseProcess = NvdaHelper.CreateAccessibleButton("إغلاق البرنامج...", "إغلاق البرنامج المختار (معطّل تلقائياً للمحمي)", (_, _) => CloseSelectedProcess(), 150);
        _btnToggleWhitelist = NvdaHelper.CreateAccessibleButton("إضافة للاستثناءات", "استثناء البرنامج من تنظيف الرام", (_, _) => ToggleWhitelistSelectedProcess(), 185);
        actionBar.Controls.AddRange([_btnTrimProcess, _btnCloseProcess, _btnToggleWhitelist]);

        procLayout.Controls.Add(filterBar, 0, 0);
        procLayout.Controls.Add(_processList, 0, 1);
        procLayout.Controls.Add(actionBar, 0, 2);
        procGroup.Controls.Add(procLayout);
        layout.Controls.Add(procGroup, 0, 3);

        Controls.Add(layout);
        UpdateProcessActionButtons();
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
        _allProcesses = _ramService.GetProcesses(_settings.ExcludedRamProcesses);
        RenderProcesses();
        if (announce)
        {
            _statusCallback($"تم تحديث قائمة الرام والعمليات ({_allProcesses.Count} عملية).", false);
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
            _btnToggleWhitelist.Enabled = false;
            return;
        }

        _btnTrimProcess.Enabled = p.CanTrimMemory;
        _btnCloseProcess.Enabled = p.CanTerminate;
        _btnToggleWhitelist.Enabled = p.IsWhitelisted || p.Safety != SafetyLevel.Protected;
        _btnToggleWhitelist.Text = p.IsWhitelisted ? "إزالة من قائمة الاستثناءات" : "إضافة لقائمة الاستثناءات";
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
        var result = await _ramService.OptimizeRamAsync(options, _settings.ExcludedRamProcesses);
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

        var outcome = _ramService.TrimSingleProcess(p.ProcessId, _settings.ExcludedRamProcesses);
        RefreshRamAndProcesses(announce: false);
        _logger.Append("يدوي", $"تقليص رام: {p.ProcessName}", outcome.Success, outcome.MessageAr);
        _statusCallback(outcome.MessageAr, !outcome.Success);
    }

    private void CloseSelectedProcess()
    {
        var p = GetSelectedProcess();
        if (p == null) return;

        var decision = SafetyPolicy.EvaluateProcess(p.ProcessName, p.ProcessId, _settings.ExcludedRamProcesses);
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

        var outcome = _ramService.TerminateProcessSafely(p.ProcessId, confirmedCaution: confirmed, _settings.ExcludedRamProcesses);
        RefreshRamAndProcesses(announce: false);
        _logger.Append("يدوي", $"إغلاق عملية: {p.ProcessName}", outcome.Success, outcome.MessageAr);
        _statusCallback(outcome.MessageAr, !outcome.Success);
    }

    private void ToggleWhitelistSelectedProcess()
    {
        var p = GetSelectedProcess();
        if (p == null) return;

        var normalized = SafetyPolicy.NormalizeProcessName(p.ProcessName);
        var existing = _settings.ExcludedRamProcesses.FirstOrDefault(x =>
            SafetyPolicy.NormalizeProcessName(x).Equals(normalized, StringComparison.OrdinalIgnoreCase));

        if (existing != null)
        {
            _settings.ExcludedRamProcesses.Remove(existing);
            _settingsStore.Save(_settings);
            RefreshRamAndProcesses(announce: false);
            _statusCallback($"تمت إزالة ({p.ProcessName}) من قائمة الاستثناءات.", false);
        }
        else
        {
            _settings.ExcludedRamProcesses.Add(normalized);
            _settingsStore.Save(_settings);
            RefreshRamAndProcesses(announce: false);
            _statusCallback($"تمت إضافة ({p.ProcessName}) إلى قائمة الاستثناءات المحمية.", false);
        }
    }

    private void AnnounceRamNow()
    {
        var ram = _ramService.GetRamStatus();
        var msg = $"حالة الرام الآن: مستخدم {ram.UsagePercent:0.0} بالمئة، {ByteSizeFormatter.Format(ram.UsedPhysicalBytes)} من أصل {ByteSizeFormatter.Format(ram.TotalPhysicalBytes)}، المتاح {ByteSizeFormatter.Format(ram.AvailablePhysicalBytes)}.";
        _statusCallback(msg, false);
    }
}
