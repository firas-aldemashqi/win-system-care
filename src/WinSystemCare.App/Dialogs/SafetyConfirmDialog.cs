using WinSystemCare.App.Accessibility;

namespace WinSystemCare.App.Dialogs;

/// <summary>
/// نافذة تأكيد تحذيرية متوافقة مع NVDA للإجراءات المصنّفة "يتطلب حذراً".
/// يكون زر الإلغاء هو الافتراضي دائماً لمنع التنفيذ غير المقصود.
/// </summary>
public sealed class SafetyConfirmDialog : Form
{
    public SafetyConfirmDialog(string titleAr, string warningMessageAr, string confirmButtonTextAr = "نعم، متابعة رغم التحذير")
    {
        NvdaHelper.ApplyRtlDefaults(this);
        Text = titleAr;
        AccessibleName = titleAr;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Width = 540;
        Height = 290;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            RowCount = 3,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var heading = NvdaHelper.CreateHeading("تحذير أمان — يرجى القراءة قبل المتابعة");

        // مربع نص للقراءة فقط يمكّن مستخدم NVDA من تصفح التحذير سطراً بسطر وكلمة بكلمة
        var warningBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            Text = warningMessageAr,
            AccessibleName = "نص التحذير",
            AccessibleDescription = "تفاصيل التحذير الأمني قبل تنفيذ الإجراء",
            BackColor = SystemColors.Window,
            TabStop = true
        };

        var buttonsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            Padding = new Padding(0, 10, 0, 0)
        };

        var cancelBtn = new Button
        {
            Text = "إلغاء (الآمن)",
            AccessibleName = "إلغاء الإجراء",
            DialogResult = DialogResult.Cancel,
            Width = 140,
            Height = 36
        };

        var confirmBtn = new Button
        {
            Text = confirmButtonTextAr,
            AccessibleName = confirmButtonTextAr,
            DialogResult = DialogResult.OK,
            Width = 220,
            Height = 36
        };

        buttonsPanel.Controls.Add(cancelBtn);
        buttonsPanel.Controls.Add(confirmBtn);

        layout.Controls.Add(heading, 0, 0);
        layout.Controls.Add(warningBox, 0, 1);
        layout.Controls.Add(buttonsPanel, 0, 2);

        Controls.Add(layout);

        // زر الإلغاء هو CancelButton ولا نضع AcceptButton على التأكيد منعاً للضغط بالخطأ
        CancelButton = cancelBtn;

        Shown += (_, _) =>
        {
            warningBox.Focus();
            warningBox.SelectionStart = 0;
            warningBox.SelectionLength = 0;
            NvdaHelper.Announce(this, $"تحذير أمان: {warningMessageAr}", urgent: true);
        };
    }

    public static bool Confirm(IWin32Window owner, string titleAr, string warningMessageAr, string confirmTextAr = "نعم، متابعة رغم التحذير")
    {
        using var dlg = new SafetyConfirmDialog(titleAr, warningMessageAr, confirmTextAr);
        return dlg.ShowDialog(owner) == DialogResult.OK;
    }
}
