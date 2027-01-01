using WinSystemCare.App.Accessibility;

namespace WinSystemCare.App.Controls;

public interface INavigableSection
{
    bool CanGoBack { get; }
    bool TryGoBack();
    void ResetToHub();
    void FocusPrimaryControl();
}

public sealed class HubSubPage
{
    public string TitleAr { get; init; } = string.Empty;
    public string DescriptionAr { get; init; } = string.Empty;
    public Control Content { get; init; } = null!;
    public Func<Task>? OnOpenedAsync { get; init; }
}

/// <summary>
/// عنصر تنقل موحّد بتخطيط مزدوج متوازن (Master-Detail RTL):
/// شريط جانبي فرعي بعرض مقارب للشريط الرئيسي (~275 بكسل) يعرض أسماء الأقسام الفرعية بوضوح،
/// وبقية الشاشة على اليسار مفتوحة دائماً لعرض وصف القسم أو فتح مكوناته وأدواته مباشرة.
/// متوافق بصرياً للمبصرين وسمعياً بالكامل مع NVDA (Enter/مسافة للفتح، Escape/Alt+سهم يمين للرجوع للقائمة الفرعية).
/// </summary>
public sealed class SettingsHubPanel : UserControl, INavigableSection
{
    private readonly string _sectionTitleAr;
    private readonly string _sectionSubtitleAr;
    private readonly List<HubSubPage> _pages = [];

    private readonly ListBox _subNavList;
    private readonly Button _backToSubNavBtn;
    private readonly Label _breadcrumbLabel;

    private readonly Panel _previewPanel;
    private readonly Label _previewTitleLabel;
    private readonly TextBox _previewDescBox;
    private readonly Button _openSelectedBtn;

    private readonly Panel _detailContentHost;

    private int _activePageIndex = -1;
    private int _lastSelectedHubIndex;

    public bool CanGoBack => _activePageIndex >= 0;

    public SettingsHubPanel(string sectionTitleAr, string sectionSubtitleAr)
    {
        _sectionTitleAr = sectionTitleAr;
        _sectionSubtitleAr = sectionSubtitleAr;
        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = sectionTitleAr;

        // تخطيط مزدوج (RTL): العمود 0 (يمين) للشريط الفرعي بعرض ~275 بكسل، العمود 1 (يسار) لبقية الشاشة
        var rootLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            RightToLeft = RightToLeft.Yes
        };
        rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 275));
        rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // =================== 1. الشريط الفرعي (اليمين) ===================
        var subNavContainer = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 10, 8, 10),
            BorderStyle = BorderStyle.FixedSingle
        };
        var subNavLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        subNavLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        subNavLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var subHeading = NvdaHelper.CreateHeading(sectionTitleAr);
        subHeading.Padding = new Padding(0, 0, 0, 6);

        _subNavList = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            BorderStyle = BorderStyle.FixedSingle,
            AccessibleName = $"الأقسام الفرعية في {sectionTitleAr}",
            AccessibleDescription = $"تصفح الأقسام الفرعية في {sectionTitleAr} بالأسهم، واضغط Enter أو مسافة لفتح الأداة في المساحة المجاورة"
        };
        NvdaHelper.AttachListBoxShortcuts(_subNavList);

        _subNavList.SelectedIndexChanged += (_, _) =>
        {
            if (_subNavList.SelectedIndex >= 0 && _subNavList.SelectedIndex < _pages.Count)
            {
                _lastSelectedHubIndex = _subNavList.SelectedIndex;
                UpdatePreviewCard(_subNavList.SelectedIndex);
            }
        };

        _subNavList.KeyDown += async (_, e) =>
        {
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && _subNavList.SelectedIndex >= 0)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                await OpenPageAsync(_subNavList.SelectedIndex);
            }
        };

        _subNavList.MouseClick += async (_, e) =>
        {
            int idx = _subNavList.IndexFromPoint(e.Location);
            if (idx >= 0 && idx < _pages.Count)
            {
                _subNavList.SelectedIndex = idx;
                await OpenPageAsync(idx);
            }
        };

        subNavLayout.Controls.Add(subHeading, 0, 0);
        subNavLayout.Controls.Add(_subNavList, 0, 1);
        subNavContainer.Controls.Add(subNavLayout);

        // =================== 2. مساحة المحتوى والعمل (اليسار — بقية الشاشة) ===================
        var workspaceContainer = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 8, 10, 8)
        };
        var workspaceLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        workspaceLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        workspaceLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var headerBar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            RightToLeft = RightToLeft.Yes
        };
        headerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _breadcrumbLabel = new Label
        {
            Dock = DockStyle.Fill,
            Font = NvdaHelper.HeadingFont,
            TextAlign = ContentAlignment.MiddleRight,
            Text = sectionTitleAr,
            AccessibleName = "عنوان الصفحة الحالية"
        };

        _backToSubNavBtn = NvdaHelper.CreateAccessibleButton(
            "القائمة الفرعية (Esc)",
            $"إرجاع التركيز إلى قائمة الأقسام الفرعية في {sectionTitleAr} (Escape أو Alt+سهم يمين)",
            (_, _) => TryGoBack(),
            175);
        _backToSubNavBtn.Visible = false;

        headerBar.Controls.Add(_breadcrumbLabel, 0, 0);
        headerBar.Controls.Add(_backToSubNavBtn, 1, 0);

        // بطاقة المعاينة والوصف (تظهر عند التصفح في الشريط الفرعي قبل الضغط على Enter)
        _previewPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6) };
        var previewLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        previewLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        previewLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        previewLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        previewLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var subtitleLbl = new Label
        {
            Text = sectionSubtitleAr,
            AutoSize = true,
            MaximumSize = new Size(800, 0),
            Padding = new Padding(0, 0, 0, 10),
            AccessibleName = sectionSubtitleAr
        };

        _previewTitleLabel = NvdaHelper.CreateHeading("اختر قسماً فرعياً من القائمة");
        _previewTitleLabel.Padding = new Padding(0, 4, 0, 6);

        _previewDescBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Window,
            AccessibleName = "وصف القسم الفرعي المحدد",
            Text = sectionSubtitleAr
        };

        var previewBtnRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Padding = new Padding(0, 10, 0, 0)
        };
        _openSelectedBtn = NvdaHelper.CreateAccessibleButton(
            "فتح القسم المحدد",
            "فتح مكونات القسم الفرعي المحدد والانتقال إليه مباشرة",
            async (_, _) =>
            {
                if (_subNavList.SelectedIndex >= 0)
                    await OpenPageAsync(_subNavList.SelectedIndex);
            },
            175);
        previewBtnRow.Controls.Add(_openSelectedBtn);

        previewLayout.Controls.Add(subtitleLbl, 0, 0);
        previewLayout.Controls.Add(_previewTitleLabel, 0, 1);
        previewLayout.Controls.Add(_previewDescBox, 0, 2);
        previewLayout.Controls.Add(previewBtnRow, 0, 3);
        _previewPanel.Controls.Add(previewLayout);

        // حاوية محتوى القسم الفرعي المفتوح
        _detailContentHost = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 4, 0, 0),
            Visible = false
        };

        var contentStack = new Panel { Dock = DockStyle.Fill };
        contentStack.Controls.Add(_detailContentHost);
        contentStack.Controls.Add(_previewPanel);

        workspaceLayout.Controls.Add(headerBar, 0, 0);
        workspaceLayout.Controls.Add(contentStack, 0, 1);
        workspaceContainer.Controls.Add(workspaceLayout);

        rootLayout.Controls.Add(subNavContainer, 0, 0);
        rootLayout.Controls.Add(workspaceContainer, 1, 0);
        Controls.Add(rootLayout);
    }

    public void AddSubPage(string titleAr, string descriptionAr, Control content, Func<Task>? onOpenedAsync = null)
    {
        content.Dock = DockStyle.Fill;
        var page = new HubSubPage
        {
            TitleAr = titleAr,
            DescriptionAr = descriptionAr,
            Content = content,
            OnOpenedAsync = onOpenedAsync
        };
        _pages.Add(page);
        _subNavList.Items.Add(titleAr);

        if (_subNavList.Items.Count == 1)
        {
            _subNavList.SelectedIndex = 0;
            UpdatePreviewCard(0);
        }
    }

    public void ClearSubPages()
    {
        _activePageIndex = -1;
        _lastSelectedHubIndex = 0;
        _detailContentHost.Visible = false;
        _detailContentHost.Controls.Clear();
        _previewPanel.Visible = true;
        _backToSubNavBtn.Visible = false;
        _breadcrumbLabel.Text = _sectionTitleAr;
        _pages.Clear();
        _subNavList.Items.Clear();
        _previewTitleLabel.Text = "اختر قسماً فرعياً من القائمة";
        _previewDescBox.Text = _sectionSubtitleAr;
    }

    public async Task OpenPageAsync(int index)
    {
        if (index < 0 || index >= _pages.Count)
            return;

        _lastSelectedHubIndex = index;
        _activePageIndex = index;
        if (_subNavList.SelectedIndex != index)
            _subNavList.SelectedIndex = index;

        var page = _pages[index];

        _breadcrumbLabel.Text = $"{_sectionTitleAr}  ←  {page.TitleAr}";
        _breadcrumbLabel.AccessibleName = $"{_sectionTitleAr}، {page.TitleAr}";
        _backToSubNavBtn.Visible = true;

        _detailContentHost.SuspendLayout();
        _detailContentHost.Controls.Clear();
        _detailContentHost.Controls.Add(page.Content);
        _detailContentHost.ResumeLayout();

        _previewPanel.Visible = false;
        _detailContentHost.Visible = true;

        // نقل التركيز لأول عنصر تفاعلي داخل الأداة الفرعية مع بقاء الشريط الفرعي ظاهراً بجانبها
        page.Content.Focus();
        page.Content.SelectNextControl(page.Content, forward: true, tabStopOnly: true, nested: true, wrap: true);

        NvdaHelper.Announce(this, $"تم فتح: {page.TitleAr}");

        if (page.OnOpenedAsync != null)
        {
            await page.OnOpenedAsync();
        }
    }

    public bool TryGoBack()
    {
        if (_activePageIndex < 0)
            return false;

        _activePageIndex = -1;
        _detailContentHost.Visible = false;
        _previewPanel.Visible = true;
        _backToSubNavBtn.Visible = false;
        _breadcrumbLabel.Text = _sectionTitleAr;

        FocusHubItem(_lastSelectedHubIndex);
        UpdatePreviewCard(_lastSelectedHubIndex);
        NvdaHelper.Announce(this, $"العودة إلى قائمة: {_sectionTitleAr}");
        return true;
    }

    public void ResetToHub()
    {
        _activePageIndex = -1;
        _detailContentHost.Visible = false;
        _previewPanel.Visible = true;
        _backToSubNavBtn.Visible = false;
        _breadcrumbLabel.Text = _sectionTitleAr;
        if (_pages.Count > 0)
            UpdatePreviewCard(Math.Clamp(_lastSelectedHubIndex, 0, _pages.Count - 1));
    }

    public void FocusPrimaryControl()
    {
        if (_activePageIndex >= 0 && _activePageIndex < _pages.Count)
        {
            var content = _pages[_activePageIndex].Content;
            content.Focus();
            content.SelectNextControl(content, forward: true, tabStopOnly: true, nested: true, wrap: true);
        }
        else
        {
            FocusHubItem(_lastSelectedHubIndex);
        }
    }

    private void UpdatePreviewCard(int index)
    {
        if (index < 0 || index >= _pages.Count)
            return;

        var page = _pages[index];
        _previewTitleLabel.Text = page.TitleAr;
        _previewDescBox.Text =
            $"{page.DescriptionAr}\r\n\r\n" +
            "اضغط Enter أو مسافة (أو زر «فتح القسم المحدد» أدناه) لفتح مكونات هذا القسم في هذه المساحة.";
    }

    private void FocusHubItem(int index)
    {
        if (_subNavList.Items.Count == 0) return;
        int safeIdx = Math.Clamp(index, 0, _subNavList.Items.Count - 1);
        _subNavList.SelectedIndex = safeIdx;
        _subNavList.Focus();
    }
}
