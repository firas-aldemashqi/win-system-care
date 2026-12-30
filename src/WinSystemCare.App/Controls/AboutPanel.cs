using System.Reflection;
using WinSystemCare.App.Accessibility;
using WinSystemCare.App.Dialogs;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Controls;

public sealed class AboutPanel : UserControl
{
    private readonly UpdateService _updateService;
    private readonly ExecutionLogger _logger;
    private readonly Action<string, bool> _statusCallback;
    private readonly Action _requestAppExitCallback;

    private readonly Version _currentVersion;
    private readonly bool _isLightEdition;

    private readonly TextBox _aboutTextBox;
    private readonly Label _versionStatusLabel;
    private readonly ProgressBar _downloadProgressBar;
    private readonly Button _btnCheckUpdates;
    private readonly Button _btnInstallUpdate;
    private readonly Button _btnCancelDownload;
    private readonly TextBox _changelogBox;

    private UpdateCheckResult? _latestResult;
    private CancellationTokenSource? _downloadCts;
    private int _lastAnnouncedMilestone = -1;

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

        var rawVer = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 4, 0);
        _currentVersion = new Version(rawVer.Major, rawVer.Minor, Math.Max(0, rawVer.Build));
        _isLightEdition = UpdateService.DetectIsLightEdition(Environment.ProcessPath ?? Application.ExecutablePath);

        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = "حول";

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            RowCount = 5,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 126));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 6));

        layout.Controls.Add(NvdaHelper.CreateHeading("حول أداة صيانة النظام والتحديثات"), 0, 0);

        // 1. مساحة نص «حول الأداة» — فارغة حالياً للاتفاق على صياغتها لاحقاً
        var aboutGroup = new GroupBox
        {
            Text = "حول الأداة",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        _aboutTextBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            Text = string.Empty,
            AccessibleName = "نبذة عن الأداة",
            AccessibleDescription = "نص تعريفي عن الأداة"
        };
        aboutGroup.Controls.Add(_aboutTextBox);
        layout.Controls.Add(aboutGroup, 0, 1);

        // 2. قسم التحديث المباشر من داخل الأداة (بدون متصفح)
        var updateGroup = new GroupBox
        {
            Text = "التحديثات المباشرة من داخل الأداة",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        var uTable = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        uTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        uTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        uTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));

        var editionAr = _isLightEdition ? "النسخة الخفيفة" : "النسخة الكاملة المستقلة";
        _versionStatusLabel = new Label
        {
            Text = $"الإصدار الحالي: {UpdateService.FormatVersion(_currentVersion)} ({editionAr}) — اضغط (التحقق من وجود تحديثات) للفحص الآن.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = "حالة الإصدار والتحديثات"
        };

        var btnBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        _btnCheckUpdates = NvdaHelper.CreateAccessibleButton(
            "التحقق من وجود تحديثات",
            "فحص أحدث إصدار منشور على GitHub وعرض سجل التغييرات",
            async (_, _) => await CheckForUpdatesAsync(silentIfUpToDate: false),
            195);

        _btnInstallUpdate = NvdaHelper.CreateAccessibleButton(
            "تنزيل وتثبيت التحديث الآن",
            "تنزيل التحديث مباشرة من داخل الأداة بدون متصفح والتحقق من SHA-256 ثم التثبيت",
            async (_, _) => await DownloadAndInstallUpdateAsync(),
            210);
        _btnInstallUpdate.Enabled = false;

        _btnCancelDownload = NvdaHelper.CreateAccessibleButton(
            "إلغاء التنزيل",
            "إيقاف تنزيل التحديث الجاري",
            (_, _) => _downloadCts?.Cancel(),
            120);
        _btnCancelDownload.Enabled = false;

        btnBar.Controls.AddRange([_btnCheckUpdates, _btnInstallUpdate, _btnCancelDownload]);

        _downloadProgressBar = new ProgressBar
        {
            Dock = DockStyle.Fill,
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            AccessibleName = "تقدم تنزيل التحديث"
        };

        uTable.Controls.Add(_versionStatusLabel, 0, 0);
        uTable.Controls.Add(btnBar, 0, 1);
        uTable.Controls.Add(_downloadProgressBar, 0, 2);
        updateGroup.Controls.Add(uTable);
        layout.Controls.Add(updateGroup, 0, 2);

        // 3. سجل التغييرات لآخر إصدار
        var changelogGroup = new GroupBox
        {
            Text = "سجل التغييرات لآخر إصدار",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        _changelogBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "سجل التغييرات لآخر إصدار",
            Text = "اضغط (التحقق من وجود تحديثات) لجلب سجل التغييرات لأحدث إصدار منشور."
        };
        changelogGroup.Controls.Add(_changelogBox);
        layout.Controls.Add(changelogGroup, 0, 3);

        Controls.Add(layout);
    }

    public async Task CheckForUpdatesAsync(bool silentIfUpToDate)
    {
        if (!_btnCheckUpdates.Enabled)
            return;

        _btnCheckUpdates.Enabled = false;
        if (!silentIfUpToDate)
        {
            _versionStatusLabel.Text = "جارٍ التحقق من وجود تحديثات من GitHub Releases...";
            _statusCallback("جارٍ التحقق من وجود تحديثات...", false);
        }

        try
        {
            var result = await _updateService.CheckForUpdateAsync(_currentVersion, _isLightEdition);
            _latestResult = result;

            if (!result.Success)
            {
                _versionStatusLabel.Text = $"الإصدار الحالي: {UpdateService.FormatVersion(_currentVersion)} — {result.MessageAr}";
                _btnInstallUpdate.Enabled = false;
                if (!silentIfUpToDate)
                    _statusCallback(result.MessageAr, true);
                return;
            }

            var datePart = result.PublishedAt.HasValue ? $" | تاريخ النشر: {result.PublishedAt.Value:yyyy-MM-dd}" : string.Empty;
            var sizePart = result.AssetSizeBytes > 0 ? $" | حجم التحديث: {ByteSizeFormatter.Format(result.AssetSizeBytes)}" : string.Empty;

            _changelogBox.Text =
                $"الإصدار: {result.ReleaseTitle} ({result.LatestTag}){datePart}{sizePart}{Environment.NewLine}" +
                $"----------------------------------------{Environment.NewLine}" +
                result.ReleaseNotes;

            _versionStatusLabel.Text = result.MessageAr;
            _btnInstallUpdate.Enabled = result.IsUpdateAvailable && !string.IsNullOrWhiteSpace(result.AssetDownloadUrl);

            if (result.IsUpdateAvailable)
            {
                var alertMsg = $"يتوفر إصدار جديد ({result.LatestTag})! افتح قسم «حول» لتنزيله وتثبيته مباشرة من داخل الأداة.";
                _statusCallback(alertMsg, false);
            }
            else if (!silentIfUpToDate)
            {
                _statusCallback(result.MessageAr, false);
            }
        }
        finally
        {
            _btnCheckUpdates.Enabled = true;
        }
    }

    private async Task DownloadAndInstallUpdateAsync()
    {
        if (_latestResult == null || !_latestResult.IsUpdateAvailable)
            return;

        var sizeText = _latestResult.AssetSizeBytes > 0
            ? ByteSizeFormatter.Format(_latestResult.AssetSizeBytes)
            : "غير محدد";

        if (!SafetyConfirmDialog.Confirm(this, $"تأكيد تنزيل وتثبيت التحديث {_latestResult.LatestTag}",
            $"سيتم تنزيل الإصدار ({_latestResult.LatestTag}) مباشرة داخل الأداة (الملف: {_latestResult.AssetFileName}، الحجم: {sizeText}) والتحقق من سلامته عبر SHA-256، ثم إغلاق الأداة وتحديث الملف وإعادة تشغيلها تلقائياً.\n\nهل تريد المتابعة؟",
            "نعم، تنزيل وتثبيت التحديث"))
            return;

        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();

        _btnCheckUpdates.Enabled = false;
        _btnInstallUpdate.Enabled = false;
        _btnCancelDownload.Enabled = true;
        _downloadProgressBar.Value = 0;
        _lastAnnouncedMilestone = -1;

        _statusCallback($"بدأ تنزيل التحديث {_latestResult.LatestTag} مباشرة داخل الأداة...", false);

        var progress = new Progress<UpdateDownloadProgress>(p =>
        {
            _downloadProgressBar.Value = p.Percent;
            _versionStatusLabel.Text = $"جارٍ تنزيل التحديث {_latestResult.LatestTag}: {p.Percent}% ({ByteSizeFormatter.Format(p.BytesDownloaded)} / {ByteSizeFormatter.Format(p.TotalBytes)})";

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
                _versionStatusLabel.Text = msg;
                _logger.Append("التحديثات", $"تنزيل الإصدار {_latestResult.LatestTag}", false, msg);
                _statusCallback(msg, true);
                return;
            }

            _downloadProgressBar.Value = 100;
            _logger.Append("التحديثات", $"تثبيت الإصدار {_latestResult.LatestTag}", true, "تم التنزيل والتحقق بنجاح وجارٍ تطبيق التحديث.");

            var currentExe = Environment.ProcessPath ?? Application.ExecutablePath;
            var applyRes = UpdateService.LaunchInPlaceUpdateScript(downloadedPath, currentExe, Environment.ProcessId);
            if (!applyRes.Success)
            {
                _versionStatusLabel.Text = applyRes.MessageAr;
                _statusCallback(applyRes.MessageAr, true);
                return;
            }

            _statusCallback("تم تنزيل التحديث بنجاح؛ سيتم إغلاق الأداة وتحديثها وإعادة فتحها تلقائياً الآن.", false);
            await Task.Delay(700);
            _requestAppExitCallback();
        }
        finally
        {
            _btnCancelDownload.Enabled = false;
            _btnCheckUpdates.Enabled = true;
            _btnInstallUpdate.Enabled = _latestResult is { IsUpdateAvailable: true };
        }
    }
}
