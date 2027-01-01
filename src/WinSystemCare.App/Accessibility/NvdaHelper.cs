using System.Windows.Forms.Automation;

namespace WinSystemCare.App.Accessibility;

/// <summary>
/// أدوات مساعدة لضمان التوافق الكامل مع قارئ الشاشة NVDA عبر إشعارات UI Automation القياسية.
/// </summary>
public static class NvdaHelper
{
    public static readonly Font DefaultUiFont = new("Segoe UI", 10F, FontStyle.Regular);
    public static readonly Font HeadingFont = new("Segoe UI", 12F, FontStyle.Bold);

    /// <summary>
    /// إرسال إعلان صوتي مباشر إلى NVDA عبر واجهة UI Automation دون نقل تركيز لوحة المفاتيح.
    /// </summary>
    public static void Announce(Control? host, string message, bool urgent = false)
    {
        if (host == null || host.IsDisposed || string.IsNullOrWhiteSpace(message))
            return;

        void Raise()
        {
            if (host.IsDisposed || !host.IsHandleCreated)
                return;

            try
            {
                host.AccessibilityObject.RaiseAutomationNotification(
                    urgent ? AutomationNotificationKind.ActionAborted : AutomationNotificationKind.ActionCompleted,
                    urgent ? AutomationNotificationProcessing.ImportantMostRecent : AutomationNotificationProcessing.MostRecent,
                    message);
            }
            catch
            {
                // تجاهل آمن في حال عدم توفر مستمع UIA
            }
        }

        if (!host.IsHandleCreated)
            return;

        if (host.InvokeRequired)
            host.BeginInvoke((Action)Raise);
        else
            Raise();
    }

    public static void ApplyRtlDefaults(Form form)
    {
        form.RightToLeft = RightToLeft.Yes;
        form.RightToLeftLayout = true;
        form.Font = DefaultUiFont;
    }

    public static void ApplyRtlDefaults(UserControl control)
    {
        control.RightToLeft = RightToLeft.Yes;
        control.Font = DefaultUiFont;
    }

    public static Button CreateAccessibleButton(string text, string description, EventHandler onClick, int width = 165)
    {
        var btn = new Button
        {
            Text = text,
            AccessibleName = text,
            AccessibleDescription = description,
            AutoSize = false,
            Width = width,
            Height = 34,
            Margin = new Padding(4)
        };
        btn.Click += onClick;
        return btn;
    }

    public static Label CreateHeading(string text)
    {
        return new Label
        {
            Text = text,
            Font = HeadingFont,
            AutoSize = true,
            AccessibleName = text,
            AccessibleRole = AccessibleRole.StaticText,
            Margin = new Padding(4, 6, 4, 8)
        };
    }

    public static ListView CreateAccessibleListView(
        string accessibleName,
        string accessibleDescription,
        bool checkBoxes = false,
        bool allowSelectAllShortcut = true)
    {
        var lv = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            HideSelection = false,
            CheckBoxes = checkBoxes,
            MultiSelect = false,
            RightToLeft = RightToLeft.Yes,
            RightToLeftLayout = true,
            AccessibleName = accessibleName,
            AccessibleDescription = accessibleDescription,
            Dock = DockStyle.Fill
        };

        lv.KeyDown += (_, e) =>
        {
            if (lv.Items.Count == 0)
                return;

            if (e.KeyCode == Keys.PageUp && e.Modifiers == Keys.None)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                SelectListViewIndex(lv, 0);
                return;
            }

            if (e.KeyCode == Keys.PageDown && e.Modifiers == Keys.None)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                SelectListViewIndex(lv, lv.Items.Count - 1);
                return;
            }

            if (!lv.CheckBoxes || !allowSelectAllShortcut)
                return;

            if (e.Control && !e.Shift && !e.Alt && e.KeyCode == Keys.A)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                lv.BeginUpdate();
                foreach (ListViewItem item in lv.Items)
                    item.Checked = true;
                lv.EndUpdate();
                Announce(lv, $"تم تحديد الكل ({lv.Items.Count} عنصر).");
            }
            else if ((e.Control && e.Shift && !e.Alt && e.KeyCode == Keys.A) ||
                     (e.Control && !e.Shift && !e.Alt && e.KeyCode == Keys.D))
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                lv.BeginUpdate();
                foreach (ListViewItem item in lv.Items)
                    item.Checked = false;
                lv.EndUpdate();
                Announce(lv, "تم إلغاء تحديد جميع العناصر.");
            }
        };

        return lv;
    }

    /// <summary>
    /// يضيف اختصارات Page Up (العنصر الأول) وPage Down (العنصر الأخير)،
    /// ومع CheckedListBox يضيف أيضاً Ctrl+A (تحديد الكل) وCtrl+Shift+A / Ctrl+D (إلغاء تحديد الكل).
    /// </summary>
    public static void AttachListBoxShortcuts(ListBox listBox)
    {
        listBox.KeyDown += (_, e) =>
        {
            if (listBox.Items.Count == 0)
                return;

            if (e.KeyCode == Keys.PageUp && e.Modifiers == Keys.None)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                listBox.SelectedIndex = 0;
                return;
            }

            if (e.KeyCode == Keys.PageDown && e.Modifiers == Keys.None)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                listBox.SelectedIndex = listBox.Items.Count - 1;
                return;
            }

            if (listBox is not CheckedListBox clb)
                return;

            if (e.Control && !e.Shift && !e.Alt && e.KeyCode == Keys.A)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                clb.BeginUpdate();
                for (int i = 0; i < clb.Items.Count; i++)
                    clb.SetItemChecked(i, true);
                clb.EndUpdate();
                Announce(clb, $"تم تحديد الكل ({clb.Items.Count} عنصر).");
            }
            else if ((e.Control && e.Shift && !e.Alt && e.KeyCode == Keys.A) ||
                     (e.Control && !e.Shift && !e.Alt && e.KeyCode == Keys.D))
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                clb.BeginUpdate();
                for (int i = 0; i < clb.Items.Count; i++)
                    clb.SetItemChecked(i, false);
                clb.EndUpdate();
                Announce(clb, "تم إلغاء تحديد جميع العناصر.");
            }
        };
    }

    private static void SelectListViewIndex(ListView lv, int index)
    {
        int safe = Math.Clamp(index, 0, lv.Items.Count - 1);
        lv.SelectedItems.Clear();
        lv.Items[safe].Selected = true;
        lv.Items[safe].Focused = true;
        lv.EnsureVisible(safe);
    }
}
