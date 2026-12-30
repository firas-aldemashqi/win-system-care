using WinSystemCare.App.Accessibility;

namespace WinSystemCare.App.Dialogs;

public sealed record SafetyDialogOption(string Key, string LabelAr, bool DefaultChecked = false);

public sealed record SafetyConfirmResult(bool Confirmed, Dictionary<string, bool> Options)
{
    public bool GetOption(string key, bool fallback = false) =>
        Options.TryGetValue(key, out var val) ? val : fallback;
}

/// <summary>
/// نافذة تأكيد تحذيرية متوافقة مع NVDA للإجراءات الهامة، مع دعم خيارات مدمجة داخل الحوار نفسه.
/// يكون زر الإلغاء هو الافتراضي دائماً لمنع التنفيذ غير المقصود.
/// </summary>
public sealed class SafetyConfirmDialog : Form
{
    private readonly Dictionary<string, CheckBox> _optionChecks = new(StringComparer.OrdinalIgnoreCase);

    public SafetyConfirmDialog(
        string titleAr,
        string warningMessageAr,
        string confirmButtonTextAr = "نعم، متابعة",
        IEnumerable<SafetyDialogOption>? options = null)
    {
        NvdaHelper.ApplyRtlDefaults(this);
        Text = titleAr;
        AccessibleName = titleAr;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        var optionList = options?.ToList() ?? [];
        Width = 560;
        Height = optionList.Count == 0 ? 300 : 320 + (optionList.Count * 34);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            RowCount = optionList.Count > 0 ? 4 : 3,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        if (optionList.Count > 0)
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var heading = NvdaHelper.CreateHeading(titleAr);

        // مربع نص للقراءة فقط يمكّن مستخدم NVDA من تصفح نص التحذير سطراً بسطر
        var warningBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            Text = warningMessageAr,
            AccessibleName = "تفاصيل التحذير والتأكيد",
            BackColor = SystemColors.Window,
            TabStop = true,
            TabIndex = 0
        };

        layout.Controls.Add(heading, 0, 0);
        layout.Controls.Add(warningBox, 0, 1);

        int nextRow = 2;
        if (optionList.Count > 0)
        {
            var optionsGroup = new GroupBox
            {
                Text = "خيارات إضافية قبل التنفيذ",
                Dock = DockStyle.Top,
                Height = 34 + (optionList.Count * 30),
                Padding = new Padding(10, 6, 10, 6),
                TabIndex = 1
            };

            var optTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = optionList.Count
            };

            for (int i = 0; i < optionList.Count; i++)
            {
                var opt = optionList[i];
                optTable.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
                var cb = new CheckBox
                {
                    Text = opt.LabelAr,
                    AccessibleName = opt.LabelAr,
                    Checked = opt.DefaultChecked,
                    Dock = DockStyle.Fill,
                    TabIndex = i
                };
                _optionChecks[opt.Key] = cb;
                optTable.Controls.Add(cb, 0, i);
            }

            optionsGroup.Controls.Add(optTable);
            layout.Controls.Add(optionsGroup, 0, nextRow++);
        }

        var buttonsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            Padding = new Padding(0, 10, 0, 0),
            TabIndex = 2
        };

        var cancelBtn = new Button
        {
            Text = "إلغاء (الآمن)",
            AccessibleName = "إلغاء الإجراء",
            DialogResult = DialogResult.Cancel,
            Width = 140,
            Height = 36,
            TabIndex = 0
        };

        var confirmBtn = new Button
        {
            Text = confirmButtonTextAr,
            AccessibleName = confirmButtonTextAr,
            DialogResult = DialogResult.OK,
            Width = 220,
            Height = 36,
            TabIndex = 1
        };

        buttonsPanel.Controls.Add(cancelBtn);
        buttonsPanel.Controls.Add(confirmBtn);
        layout.Controls.Add(buttonsPanel, 0, nextRow);

        Controls.Add(layout);

        // زر الإلغاء هو CancelButton ولا نضع AcceptButton على التأكيد منعاً للضغط بالخطأ
        CancelButton = cancelBtn;

        Shown += (_, _) =>
        {
            warningBox.Focus();
            warningBox.SelectionStart = 0;
            warningBox.SelectionLength = 0;
            NvdaHelper.Announce(this, $"{titleAr}. {warningMessageAr}", urgent: true);
        };
    }

    public Dictionary<string, bool> CollectOptions()
    {
        return _optionChecks.ToDictionary(kv => kv.Key, kv => kv.Value.Checked, StringComparer.OrdinalIgnoreCase);
    }

    public static bool Confirm(IWin32Window owner, string titleAr, string warningMessageAr, string confirmTextAr = "نعم، متابعة رغم التحذير")
    {
        using var dlg = new SafetyConfirmDialog(titleAr, warningMessageAr, confirmTextAr);
        return dlg.ShowDialog(owner) == DialogResult.OK;
    }

    public static SafetyConfirmResult ConfirmWithOptions(
        IWin32Window owner,
        string titleAr,
        string warningMessageAr,
        string confirmTextAr,
        params SafetyDialogOption[] options)
    {
        using var dlg = new SafetyConfirmDialog(titleAr, warningMessageAr, confirmTextAr, options);
        bool ok = dlg.ShowDialog(owner) == DialogResult.OK;
        return new SafetyConfirmResult(ok, dlg.CollectOptions());
    }
}
