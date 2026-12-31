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
/// عنصر تنقل موحّد بنمط «إعدادات ويندوز»:
/// يعرض قائمة فرعية عمودية واضحة (الاسم + الوصف) تفتح بالضغط على Enter أو مسافة،
/// ومع شريط مسار وزر رجوع (Escape / Alt+سهم يمين) يعيد التركيز لنفس العنصر في NVDA.
/// </summary>
public sealed class SettingsHubPanel : UserControl, INavigableSection
{
    private readonly string _sectionTitleAr;
    private readonly List<HubSubPage> _pages = [];

    private readonly Panel _hubView;
    private readonly ListView _hubList;

    private readonly Panel _detailView;
    private readonly Button _backButton;
    private readonly Label _breadcrumbLabel;
    private readonly Panel _detailContentHost;

    private int _activePageIndex = -1;
    private int _lastSelectedHubIndex;

    public bool CanGoBack => _activePageIndex >= 0;

    public SettingsHubPanel(string sectionTitleAr, string sectionSubtitleAr)
    {
        _sectionTitleAr = sectionTitleAr;
        NvdaHelper.ApplyRtlDefaults(this);
        Dock = DockStyle.Fill;
        AccessibleName = sectionTitleAr;

        // 1. عرض القائمة الفرعية (مثل قائمة خيارات "النظام" في إعدادات ويندوز)
        _hubView = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
        var hubLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        hubLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        hubLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        hubLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        hubLayout.Controls.Add(NvdaHelper.CreateHeading(sectionTitleAr), 0, 0);
        hubLayout.Controls.Add(new Label
        {
            Text = sectionSubtitleAr,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            AccessibleName = sectionSubtitleAr
        }, 0, 1);

        _hubList = NvdaHelper.CreateAccessibleListView(
            $"خيارات {sectionTitleAr}",
            $"تصفح خيارات {sectionTitleAr} بالأسهم، واضغط Enter أو مسافة لفتح الأداة المطلوبة");
        _hubList.Columns.Add("الأداة / القسم الفرعي", 260);
        _hubList.Columns.Add("الوصف", 580);
        _hubList.KeyDown += async (_, e) =>
        {
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && _hubList.SelectedIndices.Count > 0)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                await OpenPageAsync(_hubList.SelectedIndices[0]);
            }
        };
        _hubList.MouseClick += async (_, e) =>
        {
            var hit = _hubList.HitTest(e.Location);
            if (hit.Item != null)
            {
                await OpenPageAsync(hit.Item.Index);
            }
        };

        hubLayout.Controls.Add(_hubList, 0, 2);
        _hubView.Controls.Add(hubLayout);

        // 2. عرض الصفحة الفرعية مع شريط مسار وزر رجوع
        _detailView = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), Visible = false };
        var detailLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        detailLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        detailLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var headerBar = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 2 };
        headerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 215));
        headerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _backButton = NvdaHelper.CreateAccessibleButton(
            $"رجوع إلى {sectionTitleAr}",
            $"العودة إلى قائمة خيارات {sectionTitleAr} (Escape أو Alt+سهم يمين)",
            (_, _) => TryGoBack(),
            205);
        _backButton.Dock = DockStyle.Fill;

        _breadcrumbLabel = new Label
        {
            Dock = DockStyle.Fill,
            Font = NvdaHelper.HeadingFont,
            TextAlign = ContentAlignment.MiddleRight,
            Padding = new Padding(8, 0, 8, 0),
            AccessibleName = "مسار الصفحة الحالية"
        };

        headerBar.Controls.Add(_backButton, 0, 0);
        headerBar.Controls.Add(_breadcrumbLabel, 1, 0);

        _detailContentHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };

        detailLayout.Controls.Add(headerBar, 0, 0);
        detailLayout.Controls.Add(_detailContentHost, 0, 1);
        _detailView.Controls.Add(detailLayout);

        Controls.Add(_detailView);
        Controls.Add(_hubView);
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

        var row = new ListViewItem(titleAr);
        row.SubItems.Add(descriptionAr);
        _hubList.Items.Add(row);

        if (_hubList.Items.Count == 1)
        {
            _hubList.Items[0].Selected = true;
            _hubList.Items[0].Focused = true;
        }
    }

    public void ClearSubPages()
    {
        _activePageIndex = -1;
        _lastSelectedHubIndex = 0;
        _detailView.Visible = false;
        _hubView.Visible = true;
        _detailContentHost.Controls.Clear();
        _pages.Clear();
        _hubList.Items.Clear();
    }

    public async Task OpenPageAsync(int index)
    {
        if (index < 0 || index >= _pages.Count)
            return;

        _lastSelectedHubIndex = index;
        _activePageIndex = index;
        var page = _pages[index];

        _breadcrumbLabel.Text = $"{_sectionTitleAr}  ←  {page.TitleAr}";
        _breadcrumbLabel.AccessibleName = $"{_sectionTitleAr}، {page.TitleAr}";

        _detailContentHost.SuspendLayout();
        _detailContentHost.Controls.Clear();
        _detailContentHost.Controls.Add(page.Content);
        _detailContentHost.ResumeLayout();

        _hubView.Visible = false;
        _detailView.Visible = true;

        // نقل التركيز لأول عنصر تفاعلي داخل الأداة الفرعية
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
        _detailView.Visible = false;
        _hubView.Visible = true;

        FocusHubItem(_lastSelectedHubIndex);
        NvdaHelper.Announce(this, $"العودة إلى قائمة: {_sectionTitleAr}");
        return true;
    }

    public void ResetToHub()
    {
        _activePageIndex = -1;
        _detailView.Visible = false;
        _hubView.Visible = true;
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

    private void FocusHubItem(int index)
    {
        if (_hubList.Items.Count == 0) return;
        int safeIdx = Math.Clamp(index, 0, _hubList.Items.Count - 1);
        _hubList.SelectedItems.Clear();
        _hubList.Items[safeIdx].Selected = true;
        _hubList.Items[safeIdx].Focused = true;
        _hubList.EnsureVisible(safeIdx);
        _hubList.Focus();
    }
}
