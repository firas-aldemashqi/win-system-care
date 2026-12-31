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

    public static ListView CreateAccessibleListView(string accessibleName, string accessibleDescription, bool checkBoxes = false)
    {
        return new ListView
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
    }
}
