using System.Reflection;
using WinSystemCare.App.Accessibility;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

public sealed class AboutPanel : UserControl, INavigableSection
{
    private readonly UpdateService _updateService;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;
    private readonly Action _requestAppExitCallback;
    private readonly SettingsHubPanel _hub;

    private readonly Version _currentVersion;
    private readonly AppInstallMode _installMode;

    // 1. صفحة البحث عن تحديثات
    private readonly Label _updateStatusLabel;
    private readonly Button _btnRecheckUpdates;
    private readonly Panel _updateAvailablePanel;
    private readonly Label _updateDetailsLabel;
    private readonly TextBox _updateNotesBox;
    private readonly Button _btnDownloadUpdate;
    private readonly Button _btnLaterUpdate;
    private readonly Panel _downloadProgressPanel;
    private readonly ProgressBar _downloadProgressBar;
    private readonly Button _btnCancelDownload;

    // 2. صفحة سجل التغييرات (آخر إصدار فقط)
    private readonly Label _changelogHeaderLabel;
    private readonly TextBox _changelogBox;
    private readonly Button _btnRefreshChangelog;

    // 3. صفحة عن الأداة
    private readonly TextBox _aboutTextBox;

    private UpdateCheckResult? _latestResult;
    private CancellationTokenSource? _downloadCts;
    private bool _isChecking;
    private bool _isDownloading;
    private bool _skipNextAutoCheck;
    private int _lastAnnouncedMilestone = -1;

    public Version CurrentVersion => _currentVersion;
    public bool CanGoBack => _hub.CanGoBack;
    public bool TryGoBack() => _hub.TryGoBack();
    public void ResetToHub() => _hub.ResetToHub();
    public void FocusPrimaryControl() => _hub.FocusPrimaryControl();

    public AboutPanel(
        UpdateService updateService,
        ExecutionLogger logger,
        Action<string, bool> statusCallback,
        Action requestAppExitCallback)
    {
        _updateService = updateService;
        _logger = logger;
        _statusCallback = statusCallback;
        _requestAppExitCallback = requestAppExitCallback;

        var rawVer = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 7, 0);
        _currentVersion = new Version(rawVer.Major, rawVer.Minor, Math.Max(0, rawVer.Build));
        _installMode = UpdateService.DetectInstallMode(Environment.ProcessPath ?? Application.ExecutablePath);

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "حول";

        _hub = new SettingsHubPanel(
            "حول",
            "اختر قسماً بالأسهم واضغط Enter أو مسافة لفتحه (Escape أو Alt+سهم يمين للرجوع).");

        var updatesPage = new Panel { Dock = DockStyle.Fill };
        (
            _updateStatusLabel,
            _btnRecheckUpdates,
            _updateAvailablePanel,
            _updateDetailsLabel,
            _updateNotesBox,
            _btnDownloadUpdate,
            _btnLaterUpdate,
            _downloadProgressPanel,
            _downloadProgressBar,
            _btnCancelDownload
        ) = BuildUpdatesPage(updatesPage);

        var changelogPage = new Panel { Dock = DockStyle.Fill };
        (_changelogHeaderLabel, _changelogBox, _btnRefreshChangelog) = BuildChangelogPage(changelogPage);

        var aboutPage = new Panel { Dock = DockStyle.Fill };
        _aboutTextBox = BuildAboutInfoPage(aboutPage);

        _hub.AddSubPage(
            "البحث عن تحديثات",
            "التحقق من توفر إصدار جديد مع عرض المستجدات وخيار التنزيل المباشر أو التأجيل.",
            updatesPage,
            async () =>
            {
                if (_skipNextAutoCheck)
                {
                    _skipNextAutoCheck = false;
                    return;
                }
                if (!_isDownloading)
                    await CheckForUpdatesAsync(silentIfUpToDate: false);
            });

        _hub.AddSubPage(
            "سجل التغييرات",
            "عرض المستجدات والتغييرات في آخر إصدار فقط.",
            changelogPage,
            () => LoadLatestChangelogAsync(forceRefresh: false));

        _hub.AddSubPage(
            "عن الأداة",
            "معلومات الأداة وفكرة المشروع.",
            aboutPage);

        Controls.Add(_hub);
    }

    private (Label, Button, Panel, Label, TextBox, Button, Button, Panel, ProgressBar, Button) BuildUpdatesPage(Panel page)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 4,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var editionAr = GetEditionLabelAr();
        var statusLabel = new Label
        {
            Text = $"الإصدار الحالي: {UpdateService.FormatVersion(_currentVersion)} ({editionAr}).",
            AutoSize = true,
            Margin = new Padding(4, 4, 4, 8),
            AccessibleName = "حالة التحديثات"
        };

        var topBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 8)
        };
        var btnRecheck = NvdaHelper.CreateAccessibleButton(
            "البحث عن تحديثات",
            "البحث الآن عن توفر إصدار جديد من الأداة",
            async (_, _) => await CheckForUpdatesAsync(silentIfUpToDate: false),
            175);
        topBar.Controls.Add(btnRecheck);

        // لوحة التحديث المتاح (تظهر فقط عند وجود تحديث جديد)
        var availablePanel = new Panel { Dock = DockStyle.Fill, Visible = false };
        var availLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        availLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        availLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        availLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var detailsLabel = new Label
        {
            AutoSize = true,
            Font = new Font(NvdaHelper.DefaultUiFont, FontStyle.Bold),
            Margin = new Padding(4, 2, 4, 6),
            AccessibleName = "تفاصيل التحديث الجديد"
        };

        var notesGroup = new GroupBox
        {
            Text = "المستجدات في هذا التحديث",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var notesBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "المستجدات في هذا التحديث"
        };
        notesGroup.Controls.Add(notesBox);

        var actionBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        var btnDownload = NvdaHelper.CreateAccessibleButton(
            "تنزيل",
            "تنزيل التحديث وتثبيته مباشرة من داخل الأداة",
            async (_, _) => await DownloadAndInstallUpdateAsync(),
            145);
        var btnLater = NvdaHelper.CreateAccessibleButton(
            "لاحقاً",
            "تأجيل التحديث والعودة إلى قائمة حول",
            (_, _) =>
            {
                _statusCallback("تم تأجيل التحديث. يمكنك العودة لتنزيله في أي وقت.", false);
                TryGoBack();
            },
            130);
        actionBar.Controls.AddRange([btnDownload, btnLater]);

        availLayout.Controls.Add(detailsLabel, 0, 0);
        availLayout.Controls.Add(notesGroup, 0, 1);
        availLayout.Controls.Add(actionBar, 0, 2);
        availablePanel.Controls.Add(availLayout);

        // شريط تقدم التنزيل (يظهر أثناء التنزيل فقط)
        var progressPanel = new Panel { Dock = DockStyle.Fill, AutoSize = true, Visible = false, Padding = new Padding(0, 8, 0, 0) };
        var progTable = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, RowCount = 1, ColumnCount = 2 };
        progTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        progTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 135));

        var progressBar = new ProgressBar
        {
            Dock = DockStyle.Fill,
            Height = 28,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            AccessibleName = "تقدم تنزيل التحديث"
        };
        var btnCancel = NvdaHelper.CreateAccessibleButton(
            "إلغاء التنزيل",
            "إيقاف تنزيل التحديث الجاري",
            (_, _) => _downloadCts?.Cancel(),
            125);
        btnCancel.Dock = DockStyle.Fill;

        progTable.Controls.Add(progressBar, 0, 0);
        progTable.Controls.Add(btnCancel, 1, 0);
        progressPanel.Controls.Add(progTable);

        layout.Controls.Add(statusLabel, 0, 0);
        layout.Controls.Add(topBar, 0, 1);
        layout.Controls.Add(availablePanel, 0, 2);
        layout.Controls.Add(progressPanel, 0, 3);
        page.Controls.Add(layout);

        return (statusLabel, btnRecheck, availablePanel, detailsLabel, notesBox, btnDownload, btnLater, progressPanel, progressBar, btnCancel);
    }

    private (Label, TextBox, Button) BuildChangelogPage(Panel page)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 3,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var headerLabel = new Label
        {
            Text = $"آخر إصدار — {UpdateService.FormatVersion(_currentVersion)}",
            AutoSize = true,
            Font = new Font(NvdaHelper.DefaultUiFont, FontStyle.Bold),
            Margin = new Padding(4, 4, 4, 8),
            AccessibleName = "عنوان سجل التغييرات لآخر إصدار"
        };

        var box = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "سجل التغييرات في آخر إصدار",
            Text = "جارٍ تحميل سجل التغييرات لآخر إصدار..."
        };

        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        var btnRefresh = NvdaHelper.CreateAccessibleButton(
            "تحديث السجل",
            "إعادة تحميل سجل التغييرات لآخر إصدار",
            async (_, _) => await LoadLatestChangelogAsync(forceRefresh: true),
            145);
        bar.Controls.Add(btnRefresh);

        layout.Controls.Add(headerLabel, 0, 0);
        layout.Controls.Add(box, 0, 1);
        layout.Controls.Add(bar, 0, 2);
        page.Controls.Add(layout);

        return (headerLabel, box, btnRefresh);
    }

    private TextBox BuildAboutInfoPage(Panel page)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 3,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var editionAr = GetEditionLabelAr();

        layout.Controls.Add(NvdaHelper.CreateHeading("أداة صيانة النظام"), 0, 0);
        layout.Controls.Add(new Label
        {
            Text = $"الإصدار الحالي: {UpdateService.FormatVersion(_currentVersion)} ({editionAr})",
            AutoSize = true,
            Margin = new Padding(4, 2, 4, 10),
            AccessibleName = "الإصدار الحالي للأداة"
        }, 0, 1);

        var group = new GroupBox
        {
            Text = "عن الأداة وفكرة المشروع",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };

        // يُترك هذا المربع فارغاً حالياً للاتفاق على الوصف الكامل لاحقاً
        var textBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            Text = string.Empty,
            AccessibleName = "عن الأداة وفكرة المشروع",
            AccessibleDescription = "وصف الأداة وفكرة المشروع"
        };
        group.Controls.Add(textBox);
        layout.Controls.Add(group, 0, 2);
        page.Controls.Add(layout);

        return textBox;
    }

    private string GetEditionLabelAr() => _installMode switch
    {
        AppInstallMode.InstalledSetup => "النسخة المثبّتة الكاملة",
        AppInstallMode.InstalledSetupLight => "النسخة المثبّتة الخفيفة",
        AppInstallMode.PortableLight => "النسخة المحمولة الخفيفة",
        _ => "النسخة المحمولة المستقلة"
    };

    /// <summary>
    /// فحص هادئ عند بدء التشغيل (لا يعرض أي رسالة إذا كان الإصدار محدثاً).
    /// </summary>
    public async Task<UpdateCheckResult?> CheckForUpdatesSilentlyAsync()
    {
        if (_isChecking || _isDownloading)
            return _latestResult;

        _isChecking = true;
        try
        {
            var result = await _updateService.CheckForUpdateAsync(_currentVersion, _installMode);
            _latestResult = result;
            ApplyResultToViews(result, focusUpdateNotes: false);
            return result;
        }
        finally
        {
            _isChecking = false;
        }
    }

    /// <summary>
    /// يفتح صفحة «البحث عن تحديثات» ويبدأ التنزيل مباشرة (عند ضغط «تنزيل» من إشعار بدء التشغيل).
    /// </summary>
    public async Task OpenUpdatesPageAndStartDownloadAsync()
    {
        _skipNextAutoCheck = true;
        await _hub.OpenPageAsync(0);
        if (_latestResult is { Success: true, IsUpdateAvailable: true })
        {
            ApplyResultToViews(_latestResult, focusUpdateNotes: false);
            await DownloadAndInstallUpdateAsync();
        }
    }

    public async Task CheckForUpdatesAsync(bool silentIfUpToDate)
    {
        if (_isChecking || _isDownloading)
            return;

        _isChecking = true;
        _btnRecheckUpdates.Enabled = false;
        if (!silentIfUpToDate)
        {
            _updateStatusLabel.Text = "جارٍ البحث عن تحديثات جديدة...";
            _statusCallback("جارٍ البحث عن تحديثات جديدة...", false);
        }

        try
        {
            var result = await _updateService.CheckForUpdateAsync(_currentVersion, _installMode);
            _latestResult = result;
            ApplyResultToViews(result, focusUpdateNotes: !silentIfUpToDate);

            if (!result.Success)
            {
                if (!silentIfUpToDate)
                    _statusCallback(result.MessageAr, true);
                return;
            }

            if (result.IsUpdateAvailable)
            {
                _statusCallback($"يتوفر تحديث جديد ({result.LatestTag}). يمكنك قراءة المستجدات ثم الضغط على «تنزيل» أو «لاحقاً».", false);
            }
            else if (!silentIfUpToDate)
            {
                _statusCallback(result.MessageAr, false);
            }
        }
        finally
        {
            _isChecking = false;
            _btnRecheckUpdates.Enabled = !_isDownloading;
        }
    }

    private async Task LoadLatestChangelogAsync(bool forceRefresh)
    {
        if (!forceRefresh && _latestResult is { Success: true })
        {
            PopulateChangelogFromResult(_latestResult);
            return;
        }

        if (_isChecking)
            return;

        _btnRefreshChangelog.Enabled = false;
        _changelogBox.Text = "جارٍ تحميل سجل التغييرات لآخر إصدار...";
        try
        {
            var result = await _updateService.CheckForUpdateAsync(_currentVersion, _installMode);
            _latestResult = result;
            if (result.Success)
            {
                ApplyResultToViews(result, focusUpdateNotes: false);
                if (forceRefresh)
                    _statusCallback($"تم تحديث سجل التغييرات للإصدار {result.LatestTag}.", false);
            }
            else
            {
                _changelogBox.Text = "تعذر تحميل سجل التغييرات لآخر إصدار حالياً. تأكد من اتصالك بالإنترنت ثم اضغط (تحديث السجل).";
                if (forceRefresh)
                    _statusCallback(result.MessageAr, true);
            }
        }
        finally
        {
            _btnRefreshChangelog.Enabled = true;
        }
    }

    private void ApplyResultToViews(UpdateCheckResult result, bool focusUpdateNotes)
    {
        if (!result.Success)
        {
            _updateStatusLabel.Text = $"الإصدار الحالي: {UpdateService.FormatVersion(_currentVersion)} — {result.MessageAr}";
            _updateAvailablePanel.Visible = false;
            return;
        }

        PopulateChangelogFromResult(result);

        if (result.IsUpdateAvailable && !string.IsNullOrWhiteSpace(result.AssetDownloadUrl))
        {
            var datePart = result.PublishedAt.HasValue ? $" | تاريخ النشر: {result.PublishedAt.Value:yyyy-MM-dd}" : string.Empty;
            var sizePart = result.AssetSizeBytes > 0 ? $" | الحجم: {ByteSizeFormatter.Format(result.AssetSizeBytes)}" : string.Empty;

            _updateStatusLabel.Text = $"يتوفر تحديث جديد: {result.LatestTag} (إصدارك الحالي {UpdateService.FormatVersion(_currentVersion)}).";
            _updateDetailsLabel.Text = $"الإصدار الجديد: {result.ReleaseTitle}{sizePart}{datePart}";
            _updateNotesBox.Text = string.IsNullOrWhiteSpace(result.ReleaseNotes)
                ? "تحسينات عامة وإصلاحات في الأداة."
                : result.ReleaseNotes;
            _updateAvailablePanel.Visible = true;
            _btnDownloadUpdate.Enabled = !_isDownloading;
            _btnLaterUpdate.Enabled = !_isDownloading;

            if (focusUpdateNotes)
            {
                _updateNotesBox.Focus();
                _updateNotesBox.SelectionStart = 0;
                _updateNotesBox.SelectionLength = 0;
            }
        }
        else
        {
            _updateStatusLabel.Text = result.MessageAr;
            _updateAvailablePanel.Visible = false;
        }
    }

    private void PopulateChangelogFromResult(UpdateCheckResult result)
    {
        var datePart = result.PublishedAt.HasValue ? $" — {result.PublishedAt.Value:yyyy-MM-dd}" : string.Empty;
        _changelogHeaderLabel.Text = $"التغييرات في آخر إصدار: {result.ReleaseTitle}{datePart}";
        _changelogBox.Text = string.IsNullOrWhiteSpace(result.ReleaseNotes)
            ? "لا توجد تفاصيل إضافية مسجّلة لهذا الإصدار."
            : result.ReleaseNotes;
    }

    private async Task DownloadAndInstallUpdateAsync()
    {
        if (_isDownloading || _latestResult == null || !_latestResult.IsUpdateAvailable)
            return;

        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();

        _isDownloading = true;
        _btnRecheckUpdates.Enabled = false;
        _btnDownloadUpdate.Enabled = false;
        _btnLaterUpdate.Enabled = false;
        _downloadProgressBar.Value = 0;
        _downloadProgressPanel.Visible = true;
        _btnCancelDownload.Enabled = true;
        _lastAnnouncedMilestone = -1;

        _updateStatusLabel.Text = $"جارٍ تنزيل التحديث {_latestResult.LatestTag}...";
        _statusCallback($"بدأ تنزيل التحديث {_latestResult.LatestTag} مباشرة داخل الأداة...", false);

        var progress = new Progress<UpdateDownloadProgress>(p =>
        {
            _downloadProgressBar.Value = p.Percent;
            _updateStatusLabel.Text = $"جارٍ تنزيل التحديث {_latestResult.LatestTag}: {p.Percent}% ({ByteSizeFormatter.Format(p.BytesDownloaded)} / {ByteSizeFormatter.Format(p.TotalBytes)})";

            // إعلان صوتي هادئ عند كل 25% فقط منعاً لإزعاج NVDA
            int milestone = p.Percent / 25 * 25;
            if (milestone > 0 && milestone < 100 && milestone != _lastAnnouncedMilestone)
            {
                _lastAnnouncedMilestone = milestone;
                NvdaHelper.Announce(this, $"تم تنزيل {milestone} بالمئة من التحديث.");
            }
        });

        try
        {
            var (ok, downloadedPath, msg) = await _updateService.DownloadAndVerifyUpdateAsync(_latestResult, progress, _downloadCts.Token);
            if (!ok || string.IsNullOrWhiteSpace(downloadedPath))
            {
                _updateStatusLabel.Text = msg;
                _logger.Append("التحديثات", $"تنزيل الإصدار {_latestResult.LatestTag}", false, msg);
                _statusCallback(msg, true);
                return;
            }

            _downloadProgressBar.Value = 100;
            _logger.Append("التحديثات", $"تثبيت الإصدار {_latestResult.LatestTag}", true, "تم التنزيل بنجاح وجارٍ تطبيق التحديث.");

            var currentExe = Environment.ProcessPath ?? Application.ExecutablePath;
            var applyRes = UpdateService.LaunchUpdate(_latestResult, downloadedPath, currentExe, Environment.ProcessId);
            if (!applyRes.Success)
            {
                _updateStatusLabel.Text = applyRes.MessageAr;
                _statusCallback(applyRes.MessageAr, true);
                return;
            }

            _updateStatusLabel.Text = "تم تنزيل التحديث بنجاح؛ ستُغلق الأداة وتُفتح مجدداً بالإصدار الجديد الآن...";
            _statusCallback("تم تنزيل التحديث بنجاح؛ سيتم إغلاق الأداة وتحديثها وإعادة فتحها تلقائياً الآن.", false);
            await Task.Delay(700);
            _requestAppExitCallback();
        }
        finally
        {
            _isDownloading = false;
            _downloadProgressPanel.Visible = false;
            _btnCancelDownload.Enabled = false;
            _btnRecheckUpdates.Enabled = true;
            _btnDownloadUpdate.Enabled = _latestResult is { IsUpdateAvailable: true };
            _btnLaterUpdate.Enabled = _latestResult is { IsUpdateAvailable: true };
        }
    }
}
