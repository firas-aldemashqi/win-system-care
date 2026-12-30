namespace WinSystemCare.Core.Models;

/// <summary>
/// مستوى الأمان الموحّد لجميع عناصر النظام والعمليات والتطبيقات والخدمات.
/// يُعرض كنص صريح بالعربية لضمان وضوحه الكامل مع قارئ الشاشة NVDA دون الاعتماد على الألوان.
/// </summary>
public enum SafetyLevel
{
    /// <summary>آمن تماماً للإجراء المطلوب.</summary>
    Safe = 0,

    /// <summary>يتطلب حذراً وتأكيداً صريحاً من المستخدم مع عرض تحذير واضح.</summary>
    Caution = 1,

    /// <summary>محمي ومقفل بشكل صارم؛ مكوّن أساسي للنظام أو لقارئ الشاشة أو للصوت ولا يُسمح بإيقافه أو حذفه.</summary>
    Protected = 2
}

public static class SafetyLevelExtensions
{
    public static string ToArabicLabel(this SafetyLevel level) => level switch
    {
        SafetyLevel.Safe => "آمن",
        SafetyLevel.Caution => "يتطلب حذراً",
        SafetyLevel.Protected => "محمي - مقفل",
        _ => "غير محدد"
    };

    public static string ToArabicDescription(this SafetyLevel level) => level switch
    {
        SafetyLevel.Safe => "يمكن تنفيذ الإجراء بأمان دون التأثير على استقرار نظام ويندوز.",
        SafetyLevel.Caution => "قد يؤثر هذا الإجراء على ميزة أو برنامج مستخدم؛ يرجى قراءة التحذير والتأكيد قبل المتابعة.",
        SafetyLevel.Protected => "مكوّن أساسي لاستقرار ويندوز أو قارئ الشاشة أو الصوت، ومقفل تلقائياً لحمايتك.",
        _ => string.Empty
    };
}

public static class ByteSizeFormatter
{
    private static readonly string[] Units = ["بايت", "كيلوبايت", "ميجابايت", "جيجابايت", "تيرابايت"];

    public static string Format(long bytes)
    {
        if (bytes < 0) bytes = 0;
        double value = bytes;
        int unitIndex = 0;
        while (value >= 1024.0 && unitIndex < Units.Length - 1)
        {
            value /= 1024.0;
            unitIndex++;
        }

        return unitIndex == 0
            ? $"{value:0} {Units[unitIndex]}"
            : $"{value:0.##} {Units[unitIndex]}";
    }
}
