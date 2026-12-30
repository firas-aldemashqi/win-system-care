using WinSystemCare.App.Accessibility;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Dialogs;

/// <summary>
/// نافذة إشعار بوجود تحديث جديد تعرض المستجدات مع زرين واضحين: «تنزيل» و«لاحقاً».
/// متوافقة بالكامل مع قارئ الشاشة NVDA.
/// </summary>
public sealed class UpdateAvailableDialog : Form
{
    public UpdateAvailableDialog(Version currentVersion, UpdateCheckResult updateResult)
    {
        NvdaHelper.ApplyRtlDefaults(this);

        var title = $"تحديث جديد متاح ({updateResult.LatestTag})";
        Text = title;
        AccessibleName = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Width = 600;
        Height = 440;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            RowCount = 4,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var heading = NvdaHelper.CreateHeading($"يتوفر تحديث جديد لأداة صيانة النظام ({updateResult.LatestTag})");

        var datePart = updateResult.PublishedAt.HasValue
            ? $" | تاريخ النشر: {updateResult.PublishedAt.Value:yyyy-MM-dd}"
            : string.Empty;
        var sizePart = updateResult.AssetSizeBytes > 0
            ? $" | الحجم: {ByteSizeFormatter.Format(updateResult.AssetSizeBytes)}"
            : string.Empty;

        var infoLabel = new Label
        {
            Text = $"الإصدار الحالي: {UpdateService.FormatVersion(currentVersion)}  ←  الإصدار الجديد: {updateResult.LatestTag}{sizePart}{datePart}",
            AutoSize = true,
            Margin = new Padding(4, 2, 4, 8),
            AccessibleName = "تفاصيل الإصدار الجديد"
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
            Text = string.IsNullOrWhiteSpace(updateResult.ReleaseNotes)
                ? "تحسينات عامة وإصلاحات في الأداة."
                : updateResult.ReleaseNotes,
            AccessibleName = "المستجدات في هذا التحديث",
            TabIndex = 0
        };
        notesGroup.Controls.Add(notesBox);

        var buttonsBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 10, 0, 0)
        };

        var btnDownload = new Button
        {
            Text = "تنزيل",
            AccessibleName = "تنزيل التحديث الآن",
            AccessibleDescription = "تنزيل التحديث وتثبيته مباشرة من داخل الأداة",
            DialogResult = DialogResult.OK,
            Width = 145,
            Height = 36,
            TabIndex = 1
        };

        var btnLater = new Button
        {
            Text = "لاحقاً",
            AccessibleName = "لاحقاً",
            AccessibleDescription = "إغلاق هذه النافذة والتحديث في وقت لاحق",
            DialogResult = DialogResult.Cancel,
            Width = 130,
            Height = 36,
            TabIndex = 2
        };

        buttonsBar.Controls.Add(btnDownload);
        buttonsBar.Controls.Add(btnLater);

        layout.Controls.Add(heading, 0, 0);
        layout.Controls.Add(infoLabel, 0, 1);
        layout.Controls.Add(notesGroup, 0, 2);
        layout.Controls.Add(buttonsBar, 0, 3);

        Controls.Add(layout);
        CancelButton = btnLater;

        Shown += (_, _) =>
        {
            notesBox.Focus();
            notesBox.SelectionStart = 0;
            notesBox.SelectionLength = 0;
            NvdaHelper.Announce(this,
                $"يتوفر تحديث جديد {updateResult.LatestTag}. يمكنك قراءة المستجدات بالأسهم أو الضغط على تنزيل أو لاحقاً.",
                urgent: true);
        };
    }

    public static bool PromptDownload(IWin32Window owner, Version currentVersion, UpdateCheckResult updateResult)
    {
        using var dlg = new UpdateAvailableDialog(currentVersion, updateResult);
        return dlg.ShowDialog(owner) == DialogResult.OK;
    }
}
