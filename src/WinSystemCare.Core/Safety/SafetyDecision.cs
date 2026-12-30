using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Safety;

public sealed class SafetyDecision
{
    public SafetyLevel Level { get; init; }
    public bool CanExecute { get; init; }
    public bool RequiresConfirmation { get; init; }
    public string ReasonAr { get; init; } = string.Empty;
    public string WarningMessageAr { get; init; } = string.Empty;

    public static SafetyDecision Safe(string reasonAr) => new()
    {
        Level = SafetyLevel.Safe,
        CanExecute = true,
        RequiresConfirmation = false,
        ReasonAr = reasonAr
    };

    public static SafetyDecision Caution(string reasonAr, string warningMessageAr) => new()
    {
        Level = SafetyLevel.Caution,
        CanExecute = true,
        RequiresConfirmation = true,
        ReasonAr = reasonAr,
        WarningMessageAr = warningMessageAr
    };

    public static SafetyDecision Protected(string reasonAr) => new()
    {
        Level = SafetyLevel.Protected,
        CanExecute = false,
        RequiresConfirmation = false,
        ReasonAr = reasonAr,
        WarningMessageAr = $"تم حظر هذا الإجراء تلقائياً ضمن حد الأمان: {reasonAr}"
    };
}
