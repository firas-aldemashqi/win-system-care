using WinSystemCare.App.Accessibility;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Native;
using WinSystemCare.Core.Services;

namespace WinSystemCare.App.Dialogs;

/// <summary>
/// نافذة التقاط الاختصار العالمي بأسلوب NVDA (Input Gestures):
/// تركز تلقائياً وتستمع مباشرة لضغطة الاختصار، تفحص فوراً هل هو محجوز في الأداة أو في ويندوز،
/// ثم تطلب تأكيد المستخدم قبل الاعتماد.
/// </summary>
public sealed class HotkeyCaptureDialog : Form
{
    private const int ProbeHotkeyId = 9899;

    private readonly IReadOnlyList<ScheduledTaskRule> _existingRules;
    private readonly string? _currentRuleId;
    private readonly GlobalHotkeySpec? _currentlyOwnedSpec;
    private readonly GlobalHotkeySpec? _additionalReservedSpec;
    private readonly string _additionalReservedLabel;
    private readonly string _targetNameAr;

    private readonly TextBox _captureBox;
    private readonly Label _statusLabel;

    public GlobalHotkeySpec? CapturedSpec { get; private set; }

    public HotkeyCaptureDialog(
        IEnumerable<ScheduledTaskRule> existingRules,
        string? currentRuleId = null,
        GlobalHotkeySpec? currentlyOwnedSpec = null,
        GlobalHotkeySpec? additionalReservedSpec = null,
        string? additionalReservedLabel = null,
        string? targetNameAr = null)
    {
        _existingRules = existingRules.ToList();
        _currentRuleId = currentRuleId;
        _currentlyOwnedSpec = currentlyOwnedSpec;
        _additionalReservedSpec = additionalReservedSpec;
        _additionalReservedLabel = string.IsNullOrWhiteSpace(additionalReservedLabel) ? "ميزة أخرى داخل الأداة" : additionalReservedLabel;
        _targetNameAr = string.IsNullOrWhiteSpace(targetNameAr) ? "هذه المهمة" : targetNameAr;

        NvdaHelper.ApplyRtlDefaults(this);
        Text = $"تعيين اختصار عالمي — {_targetNameAr}";
        AccessibleName = Text;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Width = 540;
        Height = 250;
        KeyPreview = true;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            RowCount = 4,
            ColumnCount = 1
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        var promptLabel = new Label
        {
            Text = $"اضغط الآن الاختصار الذي تريد تعيينه لـ ({_targetNameAr}) (مثلاً Ctrl + Alt + R)، أو اضغط Escape للإلغاء:",
            Dock = DockStyle.Fill,
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 6)
        };

        _captureBox = new TextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BackColor = SystemColors.Window,
            TextAlign = HorizontalAlignment.Center,
            Font = new Font(NvdaHelper.DefaultUiFont.FontFamily, 11f, FontStyle.Bold),
            Text = "بانتظار ضغط الاختصار...",
            AccessibleName = "مربع التقاط الاختصار العالمي",
            AccessibleDescription = "اضغط الاختصار الذي تريد تعيينه لهذه المهمة الآن مثل Ctrl+Alt+R، أو اضغط Escape للإلغاء"
        };

        _statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            Text = "يجب أن يتضمن الاختصار مفتاح تعديل واحد على الأقل (Ctrl أو Alt أو Shift) مع حرف أو رقم أو مفتاح F1..F12.",
            AccessibleName = "حالة فحص الاختصار"
        };

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 4, 0, 0)
        };
        var cancelBtn = new Button
        {
            Text = "إلغاء",
            DialogResult = DialogResult.Cancel,
            Width = 110,
            Height = 32
        };
        footer.Controls.Add(cancelBtn);

        layout.Controls.Add(promptLabel, 0, 0);
        layout.Controls.Add(_captureBox, 0, 1);
        layout.Controls.Add(_statusLabel, 0, 2);
        layout.Controls.Add(footer, 0, 3);
        Controls.Add(layout);

        CancelButton = cancelBtn;

        Shown += (_, _) =>
        {
            _captureBox.Focus();
            NvdaHelper.Announce(this, "اضغط الاختصار الذي تريد تعيينه لهذه المهمة الآن، أو اضغط Escape للإلغاء.");
        };
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var keyCode = keyData & Keys.KeyCode;
        var modifiers = keyData & Keys.Modifiers;

        if (keyCode == Keys.Escape && modifiers == Keys.None)
        {
            DialogResult = DialogResult.Cancel;
            Close();
            return true;
        }

        // تجاهل مفاتيح التعديل وحدها أثناء الضغط عليها
        if (keyCode is Keys.ControlKey or Keys.Menu or Keys.ShiftKey or Keys.LWin or Keys.RWin or Keys.None)
            return true;

        // السماح بزر Tab للوصول لزر إلغاء عند عدم وجود تعديل
        if (keyCode == Keys.Tab && modifiers == Keys.None)
            return base.ProcessCmdKey(ref msg, keyData);

        bool ctrl = (modifiers & Keys.Control) == Keys.Control;
        bool alt = (modifiers & Keys.Alt) == Keys.Alt;
        bool shift = (modifiers & Keys.Shift) == Keys.Shift;

        var keyName = MapWinFormsKeyToAllowedName(keyCode);
        if (keyName == null || (!ctrl && !alt && !shift))
        {
            var err = "الاختصار غير صالح؛ يجب الجمع بين Ctrl أو Alt أو Shift مع حرف (A-Z) أو رقم (0-9) أو مفتاح (F1-F12).";
            _statusLabel.Text = err;
            NvdaHelper.Announce(this, err, urgent: true);
            return true;
        }

        if (!GlobalHotkeyHelper.TryCreateSpec(ctrl, alt, shift, keyName, out var spec, out var parseErr) || spec == null)
        {
            var err = parseErr ?? "تعذر قراءة الاختصار المضغوط.";
            _statusLabel.Text = err;
            NvdaHelper.Announce(this, err, urgent: true);
            return true;
        }

        _captureBox.Text = spec.DisplayText;

        // 1. فحص التعارض مع أي مهمة أخرى داخل الأداة
        var conflictingRule = _existingRules.FirstOrDefault(r =>
            r.HasEffectiveGlobalHotkey &&
            !string.Equals(r.Id, _currentRuleId, StringComparison.OrdinalIgnoreCase) &&
            GlobalHotkeyHelper.TryCreateSpec(r.HotkeyCtrl, r.HotkeyAlt, r.HotkeyShift, r.HotkeyKey, out var otherSpec, out _) &&
            otherSpec != null &&
            otherSpec.Equals(spec));

        if (conflictingRule != null)
        {
            var msgAr = $"الاختصار ({spec.DisplayText}) محجوز حالياً لمهمة أخرى داخل الأداة: «{conflictingRule.Name}». اضغط اختصاراً آخر، أو Escape للإلغاء.";
            _statusLabel.Text = msgAr;
            NvdaHelper.Announce(this, msgAr, urgent: true);
            return true;
        }

        if (_additionalReservedSpec != null && _additionalReservedSpec.Equals(spec))
        {
            var msgAr = $"الاختصار ({spec.DisplayText}) محجوز حالياً لـ «{_additionalReservedLabel}». اضغط اختصاراً آخر، أو Escape للإلغاء.";
            _statusLabel.Text = msgAr;
            NvdaHelper.Announce(this, msgAr, urgent: true);
            return true;
        }

        // 2. فحص التعارض على مستوى نظام ويندوز (مع استثناء الاختصار المسجل حالياً لنفس المهمة عند التعديل)
        bool isAlreadyOwnedByThisRule = _currentlyOwnedSpec != null && _currentlyOwnedSpec.Equals(spec);
        if (!isAlreadyOwnedByThisRule && OperatingSystem.IsWindows() && IsHandleCreated)
        {
            bool registered = WindowsNative.RegisterHotKey(Handle, ProbeHotkeyId, spec.Modifiers, spec.VirtualKey);
            if (registered)
            {
                WindowsNative.UnregisterHotKey(Handle, ProbeHotkeyId);
            }
            else
            {
                var msgAr = $"الاختصار ({spec.DisplayText}) محجوز حالياً من قِبل ويندوز أو برنامج آخر. اضغط اختصاراً آخر، أو Escape للإلغاء.";
                _statusLabel.Text = msgAr;
                NvdaHelper.Announce(this, msgAr, urgent: true);
                return true;
            }
        }

        // 3. الاختصار متاح — نطلب تأكيد المستخدم بأسلوب واضح
        var okMsg = $"اخترت الاختصار ({spec.DisplayText}) وهو متاح وغير محجوز.";
        _statusLabel.Text = okMsg;
        NvdaHelper.Announce(this, okMsg);

        var confirm = MessageBox.Show(
            this,
            $"اخترت الاختصار ({spec.DisplayText}) وهو متاح.\r\nهل تريد المتابعة واعتماده لـ ({_targetNameAr})؟",
            "تأكيد الاختصار العالمي",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button1,
            MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);

        if (confirm == DialogResult.Yes)
        {
            CapturedSpec = spec;
            DialogResult = DialogResult.OK;
            Close();
        }
        else
        {
            _captureBox.Text = "بانتظار ضغط اختصار آخر...";
            _captureBox.Focus();
            NvdaHelper.Announce(this, "اضغط اختصاراً آخر، أو اضغط Escape للإلغاء.");
        }

        return true;
    }

    private static string? MapWinFormsKeyToAllowedName(Keys keyCode)
    {
        if (keyCode >= Keys.A && keyCode <= Keys.Z)
            return keyCode.ToString().ToUpperInvariant();

        if (keyCode >= Keys.D0 && keyCode <= Keys.D9)
            return ((char)('0' + (keyCode - Keys.D0))).ToString();

        if (keyCode >= Keys.NumPad0 && keyCode <= Keys.NumPad9)
            return ((char)('0' + (keyCode - Keys.NumPad0))).ToString();

        if (keyCode >= Keys.F1 && keyCode <= Keys.F12)
            return keyCode.ToString().ToUpperInvariant();

        return null;
    }
}
