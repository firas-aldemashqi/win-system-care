using WinSystemCare.App.Accessibility;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Dialogs;

/// <summary>
/// نافذة الإنقاذ السريع لإغلاق البرامج العالقة (غير المستجيبة) أو المفتوحة على سطح المكتب:
/// تُظهر البرامج العالقة أولاً وتتيح إغلاق أي برنامج بالضغط المباشر على رقمه (1..9) أو Enter، أو Escape للإلغاء.
/// </summary>
public sealed class HungAppRescueDialog : Form
{
    private readonly List<DesktopAppWindowInfo> _apps;
    private readonly ListBox _appsList;

    public string? OutcomeMessageAr { get; private set; }
    public bool ClosedAnApp { get; private set; }

    public HungAppRescueDialog(List<DesktopAppWindowInfo> apps)
    {
        _apps = apps;

        NvdaHelper.ApplyRtlDefaults(this);
        Text = "الإنقاذ السريع — إغلاق البرامج العالقة والمفتوحة";
        AccessibleName = Text;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        Width = 620;
        Height = 420;
        KeyPreview = true;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            RowCount = 3,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        int hungCount = _apps.Count(a => !a.IsResponding);
        var headerText = hungCount == 1
            ? $"البرنامج التالي لا يستجيب: {_apps[0].DisplayNameAr}. اضغط Enter أو 1 لإغلاقه فوراً، أو Escape للإلغاء."
            : hungCount > 1
                ? $"يوجد {hungCount} برامج لا تستجيب حالياً (تظهر أولاً). اضغط الرقم (1..9) أو Enter لإغلاق البرنامج المحدد، أو Escape للإلغاء."
                : "لا توجد برامج عالقة حالياً؛ فيما يلي البرامج المفتوحة على سطح المكتب. اضغط الرقم (1..9) أو Enter لإغلاق أي منها، أو Escape للإلغاء.";

        var headerLabel = new Label
        {
            Text = headerText,
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 8),
            AccessibleName = "إرشادات نافذة الإنقاذ السريع"
        };

        _appsList = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            ItemHeight = 30,
            AccessibleName = "قائمة البرامج العالقة والمفتوحة",
            AccessibleDescription = "تصفح بالأسهم واضغط Enter أو اضغط رقم البرنامج من 1 إلى 9 لإغلاقه فوراً"
        };
        NvdaHelper.AttachListBoxShortcuts(_appsList);

        for (int i = 0; i < _apps.Count; i++)
        {
            var app = _apps[i];
            var statusTag = app.IsResponding ? string.Empty : " [لا يستجيب]";
            var prefix = i < 9 ? $"{i + 1} — " : "• ";
            _appsList.Items.Add($"{prefix}{app.DisplayNameAr}{statusTag}");
        }

        if (_appsList.Items.Count > 0)
            _appsList.SelectedIndex = 0;

        _appsList.DoubleClick += (_, _) => CloseSelectedIndex(_appsList.SelectedIndex);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 6, 0, 0)
        };
        var closeSelectedBtn = NvdaHelper.CreateAccessibleButton(
            "إغلاق البرنامج المحدد (Enter)",
            "إنهاء البرنامج المحدد فوراً",
            (_, _) => CloseSelectedIndex(_appsList.SelectedIndex),
            210);
        var cancelBtn = new Button
        {
            Text = "إلغاء (Escape)",
            DialogResult = DialogResult.Cancel,
            Width = 125,
            Height = 34
        };
        footer.Controls.AddRange([closeSelectedBtn, cancelBtn]);

        layout.Controls.Add(headerLabel, 0, 0);
        layout.Controls.Add(_appsList, 0, 1);
        layout.Controls.Add(footer, 0, 2);
        Controls.Add(layout);

        CancelButton = cancelBtn;

        Shown += (_, _) =>
        {
            Activate();
            _appsList.Focus();

            var announcement = BuildInitialAnnouncement(hungCount);
            NvdaHelper.Announce(this, announcement, urgent: true);
        };
    }

    private string BuildInitialAnnouncement(int hungCount)
    {
        if (hungCount == 1)
            return $"البرنامج التالي لا يستجيب: {_apps[0].DisplayNameAr}. اضغط 1 أو Enter لإغلاقه فوراً، أو Escape للإلغاء.";

        var topItems = _apps
            .Take(5)
            .Select((a, idx) => $"اضغط {idx + 1} لإغلاق {a.DisplayNameAr}{(a.IsResponding ? "" : " (لا يستجيب)")}");

        var intro = hungCount > 1
            ? $"يوجد {hungCount} برامج لا تستجيب. "
            : $"يوجد {_apps.Count} برامج مفتوحة. ";

        return intro + string.Join("، ", topItems) + "، أو Escape للإلغاء.";
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var keyCode = keyData & Keys.KeyCode;
        var modifiers = keyData & Keys.Modifiers;

        if (modifiers == Keys.None)
        {
            if (keyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }

            if (keyCode == Keys.Enter && _appsList.SelectedIndex >= 0)
            {
                CloseSelectedIndex(_appsList.SelectedIndex);
                return true;
            }

            if (keyCode >= Keys.D1 && keyCode <= Keys.D9)
            {
                int idx = keyCode - Keys.D1;
                if (idx < _apps.Count)
                {
                    CloseSelectedIndex(idx);
                    return true;
                }
            }

            if (keyCode >= Keys.NumPad1 && keyCode <= Keys.NumPad9)
            {
                int idx = keyCode - Keys.NumPad1;
                if (idx < _apps.Count)
                {
                    CloseSelectedIndex(idx);
                    return true;
                }
            }
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void CloseSelectedIndex(int index)
    {
        if (index < 0 || index >= _apps.Count)
            return;

        var target = _apps[index];
        var res = WindowRescueService.ForceCloseApp(target);
        OutcomeMessageAr = res.MessageAr;
        ClosedAnApp = res.Success;
        DialogResult = res.Success ? DialogResult.OK : DialogResult.Abort;
        Close();
    }
}
