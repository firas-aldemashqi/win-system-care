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
    private readonly CheckBox _chkTrimWorkingSets;
    private readonly CheckBox _chkPurgeLowStandby;
    private readonly CheckBox _chkPurgeFullStandby;
    private readonly CheckBox _chkFlushFileCache;
    private readonly CheckBox _chkFlushModified;

    private readonly TextBox _searchBox;
    private readonly CheckBox _showProtectedCheck;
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
            RowCount = 5,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(NvdaHelper.CreateHeading("إدارة وتحسين الرام — مع حد أمان صارم لحماية ويندوز وNVDA"), 0, 0);

        // 1. تفاصيل الذاكرة الحية (بدون إعلان تلقائي مزعج لـ NVDA)
        var detailsGroup = new GroupBox { Text = "تفاصيل الذاكرة الحالية", Dock = DockStyle.Fill, Padding = new Padding(6) };
        _ramDetailsBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "تفاصيل استهلاك الرام",
            AccessibleDescription = "قراءة تفصيلية للذاكرة. اضغط Ctrl+Shift+R للإعلان الصوتي الفوري عبر NVDA."
        };
        detailsGroup.Controls.Add(_ramDetailsBox);
        layout.Controls.Add(detailsGroup, 0, 1);

        // 2. خيارات تنظيف الرام
        var cleanGroup = new GroupBox { Text = "خيارات تنظيف الرام (يتحكم بها المستخدم)", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(8) };
        var cleanStack = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };

        _chkTrimWorkingSets = new CheckBox { Text = "تقليص ذاكرة العمل للعمليات غير المحمية (آمن)", AutoSize = true, Checked = true };
        _chkPurgeLowStandby = new CheckBox { Text = "تفريغ Standby منخفض الأولوية (آمن)", AutoSize = true, Checked = true };
        _chkPurgeFullStandby = new CheckBox { Text = "تفريغ Standby بالكامل (متقدم)", AutoSize = true, Checked = false };
        _chkFlushFileCache = new CheckBox { Text = "تفريغ كاش ملفات النظام (متقدم)", AutoSize = true, Checked = false };
        _chkFlushModified = new CheckBox { Text = "تفريغ الصفحات المعدّلة (متقدم)", AutoSize = true, Checked = false };

        var btnOptimizeNow = NvdaHelper.CreateAccessibleButton(
            "تنظيف الرام الآن",
            "تنفيذ خيارات تنظيف الرام المحددة مع استثناء جميع العمليات المحمية وقارئ الشاشة NVDA",
            async (_, _) => await RunRamOptimizationAsync(),
            160);

        cleanStack.Controls.AddRange([_chkTrimWorkingSets, _chkPurgeLowStandby, _chkPurgeFullStandby, _chkFlushFileCache, _chkFlushModified, btnOptimizeNow]);
        cleanGroup.Controls.Add(cleanStack);
        layout.Controls.Add(cleanGroup, 0, 2);

        // 3. جدول العمليات مع البحث والتصفية
        var procGroup = new GroupBox { Text = "العمليات المستهلكة للرام (مرتبة من الأعلى استهلاكاً)", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var procLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        procLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        procLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var filterBar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        filterBar.Controls.Add(new Label { Text = "بحث عن عملية:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _searchBox = new TextBox { Width = 220, AccessibleName = "البحث في قائمة العمليات" };
        _searchBox.TextChanged += (_, _) => RenderProcesses();
        filterBar.Controls.Add(_searchBox);

        _showProtectedCheck = new CheckBox
        {
            Text = "إظهار العمليات المحمية (للقراءة فقط - مقفلة)",
            AutoSize = true,
            Checked = true,
            Margin = new Padding(10, 6, 4, 4)
        };
        _showProtectedCheck.CheckedChanged += (_, _) => RenderProcesses();
        filterBar.Controls.Add(_showProtectedCheck);

        filterBar.Controls.Add(NvdaHelper.CreateAccessibleButton("تحديث العمليات", "إعادة قراءة استهلاك الرام للعمليات", (_, _) => RefreshRamAndProcesses(announce: true), 140));

        _processList = NvdaHelper.CreateAccessibleListView(
            "جدول العمليات المستهلكة للرام",
            "يعرض اسم العملية واستهلاك الرام ومستوى الأمان النصي الصريح. العمليات المحمية مقفلة ضد الإغلاق.");
        _processList.Columns.Add("اسم العملية", 190);
        _processList.Columns.Add("المعرّف (PID)", 85);
        _processList.Columns.Add("استهلاك الرام", 115);
        _processList.Columns.Add("مستوى الأمان", 115);
        _processList.Columns.Add("الملاحظة / سبب التصنيف", 360);
        _processList.SelectedIndexChanged += (_, _) => UpdateProcessActionButtons();

        procLayout.Controls.Add(filterBar, 0, 0);
        procLayout.Controls.Add(_processList, 0, 1);
        procGroup.Controls.Add(procLayout);
        layout.Controls.Add(procGroup, 0, 3);

        // 4. أزرار التحكم بالعملية المحددة
        var actionBar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        _btnTrimProcess = NvdaHelper.CreateAccessibleButton("تقليص ذاكرة العملية المحددة", "تقليل الرام المستهلك للعملية المختارة دون إغلاقها", (_, _) => TrimSelectedProcess(), 210);
        _btnCloseProcess = NvdaHelper.CreateAccessibleButton("إغلاق العملية المحددة", "إغلاق العملية المختارة (معطّل تلقائياً للعمليات المحمية)", (_, _) => CloseSelectedProcess(), 175);
        _btnToggleWhitelist = NvdaHelper.CreateAccessibleButton("استثناء / إلغاء استثناء العملية", "إضافة العملية لقائمة الاستثناءات المحمية أو إزالتها منها", (_, _) => ToggleWhitelistSelectedProcess(), 215);
        var btnAnnounce = NvdaHelper.CreateAccessibleButton("إعلان الرام لـ NVDA", "قراءة حالة الرام صوتياً عبر NVDA الآن", (_, _) => AnnounceRamNow(), 165);

        actionBar.Controls.AddRange([_btnTrimProcess, _btnCloseProcess, _btnToggleWhitelist, btnAnnounce]);
        layout.Controls.Add(actionBar, 0, 4);

        Controls.Add(layout);
        UpdateProcessActionButtons();
    }

    public void RefreshRamStatusSilently()
    {
        var ram = _ramService.GetRamStatus();
        _ramDetailsBox.Text =
            $"المستخدم: {ByteSizeFormatter.Format(ram.UsedPhysicalBytes)} ({ram.UsagePercent:0.0}%) من أصل {ByteSizeFormatter.Format(ram.TotalPhysicalBytes)} | المتاح: {ByteSizeFormatter.Format(ram.AvailablePhysicalBytes)}{Environment.NewLine}" +
            $"كاش النظام: {ByteSizeFormatter.Format(ram.SystemCacheBytes)} | نواة Paged: {ByteSizeFormatter.Format(ram.KernelPagedBytes)} | نواة Non-Paged: {ByteSizeFormatter.Format(ram.KernelNonPagedBytes)} | ملف الصفحة: {ByteSizeFormatter.Format(ram.CommitTotalBytes)} / {ByteSizeFormatter.Format(ram.CommitLimitBytes)}";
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
        var filtered = _allProcesses.Where(p =>
        {
            if (!_showProtectedCheck.Checked && p.Safety == SafetyLevel.Protected)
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
            TrimWorkingSets = _chkTrimWorkingSets.Checked,
            PurgeLowPriorityStandbyList = _chkPurgeLowStandby.Checked,
            PurgeFullStandbyList = _chkPurgeFullStandby.Checked,
            FlushSystemFileCache = _chkFlushFileCache.Checked,
            FlushModifiedPageList = _chkFlushModified.Checked
        };

        if (!options.TrimWorkingSets && !options.PurgeLowPriorityStandbyList && !options.PurgeFullStandbyList &&
            !options.FlushSystemFileCache && !options.FlushModifiedPageList)
        {
            _statusCallback("يرجى تحديد خيار واحد على الأقل لتنظيف الرام.", true);
            return;
        }

        if (options.PurgeFullStandbyList || options.FlushSystemFileCache || options.FlushModifiedPageList)
        {
            if (!SafetyConfirmDialog.Confirm(this, "تأكيد تنظيف الرام المتقدم",
                "اخترت خيارات متقدمة لتفريغ الذاكرة المخزنة مؤقتاً (Standby / File Cache / Modified). هذا الإجراء آمن للنظام لكنه قد يسبب بطئاً لحظياً جداً أثناء إعادة تحميل بعض الملفات من القرص.\n\nهل تريد المتابعة؟",
                "نعم، تنفيذ التنظيف المتقدم"))
                return;
        }

        _statusCallback("جارٍ تنظيف الرام مع حماية عمليات النظام وNVDA...", false);
        var result = await _ramService.OptimizeRamAsync(options, _settings.ExcludedRamProcesses);
        RefreshRamAndProcesses(announce: false);

        var summary = $"اكتمل تنظيف الرام: حُرر {ByteSizeFormatter.Format(result.FreedBytes)}، تم تقليص {result.TrimmedProcessCount} عملية وحماية {result.SkippedProtectedCount} عملية أساسية.";
        _logger.Append("يدوي", "تحسين الرام", true, summary);
        _statusCallback(summary, false);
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
