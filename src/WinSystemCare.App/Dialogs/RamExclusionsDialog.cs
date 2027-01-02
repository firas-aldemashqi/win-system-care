using WinSystemCare.App.Accessibility;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Safety;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Dialogs;

/// <summary>
/// نافذة اختيار البرامج المستثناة من تحسين الرام (سواء للتنظيف اليدوي أو لمهمة مجدولة محددة).
/// تعرض البرامج الجارية القابلة للتعديل مع البحث وإمكانية إضافة اسم برنامج غير مشغّل حالياً.
/// </summary>
public sealed class RamExclusionsDialog : Form
{
    private sealed record ProcessOption(string NormalizedName, string DisplayLabel);

    private readonly HashSet<string> _selectedNames;
    private readonly List<ProcessOption> _allOptions = [];

    private readonly TextBox _searchBox;
    private readonly CheckedListBox _processList;
    private readonly TextBox _manualNameBox;
    private readonly Label _summaryLabel;
    private bool _suppressItemCheck;

    public List<string> SelectedExclusions => _selectedNames
        .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
        .ToList();

    public RamExclusionsDialog(
        RamService ramService,
        IEnumerable<string> initialExclusions,
        string? contextTitleAr = null)
    {
        _selectedNames = new HashSet<string>(
            initialExclusions
                .Select(SafetyPolicy.NormalizeProcessName)
                .Where(x => !string.IsNullOrWhiteSpace(x)),
            StringComparer.OrdinalIgnoreCase);

        NvdaHelper.ApplyRtlDefaults(this);
        Text = string.IsNullOrWhiteSpace(contextTitleAr)
            ? "اختيار البرامج المستثناة من تحسين الرام"
            : $"اختيار البرامج المستثناة — {contextTitleAr}";
        AccessibleName = Text;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Width = 620;
        Height = 560;

        LoadOptions(ramService);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            RowCount = 6,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var introLabel = new Label
        {
            Text = "حدد البرامج التي لا تريد تقليص ذاكرتها عند تحسين الرام (برامج النظام الأساسية وقارئ الشاشة NVDA محمية دائماً تلقائياً):",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 6)
        };

        var searchRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        searchRow.Controls.Add(new Label { Text = "بحث:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _searchBox = new TextBox
        {
            Width = 310,
            AccessibleName = "البحث في البرامج الجارية"
        };
        _searchBox.TextChanged += (_, _) => RenderFilteredOptions();
        searchRow.Controls.Add(_searchBox);

        var btnClearAll = NvdaHelper.CreateAccessibleButton(
            "إلغاء تحديد الكل",
            "إزالة جميع البرامج من قائمة الاستثناءات",
            (_, _) =>
            {
                _selectedNames.Clear();
                RenderFilteredOptions();
                NvdaHelper.Announce(this, "تم إلغاء تحديد جميع الاستثناءات.");
            },
            145);
        searchRow.Controls.Add(btnClearAll);

        _processList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            IntegralHeight = false,
            AccessibleName = "قائمة البرامج القابلة للاستثناء من تحسين الرام",
            AccessibleDescription = "تصفح البرامج بالأسهم واضغط مسافة لتحديد أو إلغاء استثناء البرنامج"
        };
        NvdaHelper.AttachListBoxShortcuts(_processList);
        _processList.ItemCheck += OnProcessItemCheck;

        var manualRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0)
        };
        manualRow.Controls.Add(new Label { Text = "إضافة برنامج بالاسم:", AutoSize = true, Margin = new Padding(4, 8, 4, 4) });
        _manualNameBox = new TextBox
        {
            Width = 230,
            AccessibleName = "اسم البرنامج لإضافته يدوياً للاستثناءات",
            AccessibleDescription = "اكتب اسم العملية مثل chrome أو obs64 ثم اضغط إضافة"
        };
        var btnAddManual = NvdaHelper.CreateAccessibleButton(
            "إضافة للاستثناءات",
            "إضافة اسم البرنامج المكتوب إلى قائمة الاستثناءات",
            (_, _) => AddManualProcess(),
            150);
        manualRow.Controls.AddRange([_manualNameBox, btnAddManual]);

        _summaryLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            Font = new Font(NvdaHelper.DefaultUiFont, FontStyle.Bold),
            AccessibleName = "ملخص البرامج المستثناة"
        };

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };
        var cancelBtn = new Button { Text = "إلغاء", DialogResult = DialogResult.Cancel, Width = 115, Height = 34 };
        var okBtn = new Button { Text = "حفظ الاستثناءات", DialogResult = DialogResult.OK, Width = 165, Height = 34 };
        footer.Controls.AddRange([cancelBtn, okBtn]);

        layout.Controls.Add(introLabel, 0, 0);
        layout.Controls.Add(searchRow, 0, 1);
        layout.Controls.Add(_processList, 0, 2);
        layout.Controls.Add(manualRow, 0, 3);
        layout.Controls.Add(_summaryLabel, 0, 4);
        layout.Controls.Add(footer, 0, 5);
        Controls.Add(layout);

        CancelButton = cancelBtn;
        AcceptButton = okBtn;

        RenderFilteredOptions();
    }

    private void LoadOptions(RamService ramService)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var running = ramService.GetProcesses(userWhitelist: null);
            foreach (var group in running
                .Where(p => p.Safety != SafetyLevel.Protected)
                .GroupBy(p => SafetyPolicy.NormalizeProcessName(p.ProcessName), StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Sum(x => x.WorkingSetBytes)))
            {
                var norm = group.Key;
                if (string.IsNullOrWhiteSpace(norm) || !seen.Add(norm))
                    continue;

                var firstTitle = group.Select(x => x.WindowTitle).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
                var totalMem = ByteSizeFormatter.Format(group.Sum(x => x.WorkingSetBytes));
                var label = string.IsNullOrWhiteSpace(firstTitle)
                    ? $"{norm} — {totalMem}"
                    : $"{norm} ({firstTitle}) — {totalMem}";
                _allOptions.Add(new ProcessOption(norm, label));
            }
        }
        catch
        {
            // في حال تعذر قراءة العمليات الجارية نكتفي بالقائمة المحفوظة والإضافة اليدوية
        }

        // إضافة أي برامج مستثناة مسبقاً غير مشغّلة حالياً حتى يتمكن المستخدم من رؤيتها أو إزالتها
        foreach (var saved in _selectedNames.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            if (seen.Add(saved))
            {
                _allOptions.Add(new ProcessOption(saved, $"{saved} (مضاف مسبقاً — غير مشغّل حالياً)"));
            }
        }
    }

    private List<ProcessOption> _visibleOptions = [];

    private void RenderFilteredOptions()
    {
        var query = _searchBox.Text.Trim();
        _visibleOptions = string.IsNullOrEmpty(query)
            ? _allOptions.ToList()
            : _allOptions.Where(o =>
                o.NormalizedName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                o.DisplayLabel.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        _suppressItemCheck = true;
        try
        {
            _processList.BeginUpdate();
            _processList.Items.Clear();
            foreach (var opt in _visibleOptions)
            {
                _processList.Items.Add(opt.DisplayLabel, _selectedNames.Contains(opt.NormalizedName));
            }
            _processList.EndUpdate();
        }
        finally
        {
            _suppressItemCheck = false;
        }

        UpdateSummaryLabel();
    }

    private void OnProcessItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (_suppressItemCheck || e.Index < 0 || e.Index >= _visibleOptions.Count)
            return;

        var norm = _visibleOptions[e.Index].NormalizedName;
        if (e.NewValue == CheckState.Checked)
            _selectedNames.Add(norm);
        else
            _selectedNames.Remove(norm);

        BeginInvoke(UpdateSummaryLabel);
    }

    private void AddManualProcess()
    {
        var raw = _manualNameBox.Text.Trim();
        var norm = SafetyPolicy.NormalizeProcessName(raw);
        if (string.IsNullOrWhiteSpace(norm))
        {
            NvdaHelper.Announce(this, "يرجى كتابة اسم برنامج صالح أولاً.", urgent: true);
            _manualNameBox.Focus();
            return;
        }

        _selectedNames.Add(norm);
        if (!_allOptions.Any(o => o.NormalizedName.Equals(norm, StringComparison.OrdinalIgnoreCase)))
        {
            _allOptions.Insert(0, new ProcessOption(norm, $"{norm} (مضاف يدوياً)"));
        }

        _manualNameBox.Clear();
        RenderFilteredOptions();
        NvdaHelper.Announce(this, $"تمت إضافة ({norm}) إلى قائمة البرامج المستثناة.");
    }

    private void UpdateSummaryLabel()
    {
        _summaryLabel.Text = _selectedNames.Count == 0
            ? "لم يتم تحديد أي برامج مستثناة إضافية حالياً."
            : $"عدد البرامج المستثناة المحددة: {_selectedNames.Count} ({string.Join("، ", _selectedNames.Take(5))}{(_selectedNames.Count > 5 ? "..." : "")})";
    }
}
