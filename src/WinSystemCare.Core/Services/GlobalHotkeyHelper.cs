using WinSystemCare.Core.Models;
using WinSystemCare.Core.Native;

namespace WinSystemCare.Core.Services;

public sealed class GlobalHotkeySpec : IEquatable<GlobalHotkeySpec>
{
    public bool Ctrl { get; init; }
    public bool Alt { get; init; }
    public bool Shift { get; init; }
    public string Key { get; init; } = "M";
    public uint VirtualKey { get; init; }

    public uint Modifiers
    {
        get
        {
            uint mods = WindowsNative.ModNoRepeat;
            if (Ctrl) mods |= WindowsNative.ModControl;
            if (Alt) mods |= WindowsNative.ModAlt;
            if (Shift) mods |= WindowsNative.ModShift;
            return mods;
        }
    }

    public string DisplayText
    {
        get
        {
            var parts = new List<string>(4);
            if (Ctrl) parts.Add("Ctrl");
            if (Alt) parts.Add("Alt");
            if (Shift) parts.Add("Shift");
            parts.Add(Key);
            return string.Join("+", parts);
        }
    }

    public bool Equals(GlobalHotkeySpec? other)
    {
        if (other is null) return false;
        return Ctrl == other.Ctrl &&
               Alt == other.Alt &&
               Shift == other.Shift &&
               Key.Equals(other.Key, StringComparison.OrdinalIgnoreCase);
    }

    public override bool Equals(object? obj) => Equals(obj as GlobalHotkeySpec);
    public override int GetHashCode() => HashCode.Combine(Ctrl, Alt, Shift, Key.ToUpperInvariant());
}

public sealed class GlobalHotkeyRegistrationResult
{
    public bool Enabled { get; init; }
    public bool Registered { get; init; }
    public GlobalHotkeySpec ConfiguredSpec { get; init; } = GlobalHotkeyHelper.DefaultSpec;
    public GlobalHotkeySpec? SuggestedAlternative { get; init; }
    public string StatusSummaryAr { get; init; } = string.Empty;
    public string? ErrorMessageAr { get; init; }
}

public static class GlobalHotkeyHelper
{
    private static readonly Dictionary<string, uint> KeyMap = BuildKeyMap();

    public static IReadOnlyList<string> AllowedKeys { get; } = BuildAllowedKeys();

    public static GlobalHotkeySpec DefaultSpec { get; } = new()
    {
        Ctrl = true,
        Alt = true,
        Shift = false,
        Key = "M",
        VirtualKey = 0x4D
    };

    private static Dictionary<string, uint> BuildKeyMap()
    {
        var map = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        for (char c = 'A'; c <= 'Z'; c++)
        {
            map[c.ToString()] = c;
        }
        for (int i = 1; i <= 12; i++)
        {
            map[$"F{i}"] = (uint)(0x70 + (i - 1));
        }
        for (char d = '0'; d <= '9'; d++)
        {
            map[d.ToString()] = d;
        }
        return map;
    }

    private static IReadOnlyList<string> BuildAllowedKeys()
    {
        var list = new List<string>(48);
        for (char c = 'A'; c <= 'Z'; c++) list.Add(c.ToString());
        for (int i = 1; i <= 12; i++) list.Add($"F{i}");
        for (char d = '0'; d <= '9'; d++) list.Add(d.ToString());
        return list;
    }

    public static bool IsFunctionKey(string key) =>
        key.Length >= 2 &&
        (key[0] == 'F' || key[0] == 'f') &&
        int.TryParse(key[1..], out int num) &&
        num is >= 1 and <= 12;

    public static bool TryCreateSpec(
        bool ctrl,
        bool alt,
        bool shift,
        string? key,
        out GlobalHotkeySpec? spec,
        out string? errorAr)
    {
        var normalizedKey = (key ?? string.Empty).Trim().ToUpperInvariant();
        if (!KeyMap.TryGetValue(normalizedKey, out uint vk))
        {
            spec = null;
            errorAr = "المفتاح المختار للاختصار العالمي غير مدعوم. اختر حرفاً (A-Z) أو رقماً (0-9) أو مفتاح وظيفة (F1-F12).";
            return false;
        }

        bool hasPrimaryModifier = ctrl || alt;
        if (!hasPrimaryModifier && !(shift && IsFunctionKey(normalizedKey)))
        {
            spec = null;
            errorAr = "يجب اختيار Ctrl أو Alt على الأقل مع الاختصار العالمي (أو Shift مع أحد مفاتيح F1-F12) حتى لا يتعارض مع الكتابة العادية.";
            return false;
        }

        spec = new GlobalHotkeySpec
        {
            Ctrl = ctrl,
            Alt = alt,
            Shift = shift,
            Key = normalizedKey,
            VirtualKey = vk
        };
        errorAr = null;
        return true;
    }

    public static GlobalHotkeySpec FromSettings(AppSettings settings)
    {
        if (TryCreateSpec(
                settings.GlobalRamHotkeyCtrl,
                settings.GlobalRamHotkeyAlt,
                settings.GlobalRamHotkeyShift,
                settings.GlobalRamHotkeyKey,
                out var spec,
                out _) && spec != null)
        {
            return spec;
        }

        return DefaultSpec;
    }

    public static void ApplyToSettings(AppSettings settings, GlobalHotkeySpec spec)
    {
        settings.GlobalRamHotkeyCtrl = spec.Ctrl;
        settings.GlobalRamHotkeyAlt = spec.Alt;
        settings.GlobalRamHotkeyShift = spec.Shift;
        settings.GlobalRamHotkeyKey = spec.Key;
    }

    public static IReadOnlyList<GlobalHotkeySpec> GetAlternativeCandidates(GlobalHotkeySpec failedSpec)
    {
        var rawCandidates = new (bool Ctrl, bool Alt, bool Shift, string Key)[]
        {
            (true, true, true, "M"),
            (true, true, false, "F9"),
            (true, true, true, "R"),
            (true, true, false, "K"),
            (true, false, true, "F10"),
            (true, true, false, "F10"),
            (true, true, true, "F9"),
            (true, true, false, "M")
        };

        var result = new List<GlobalHotkeySpec>();
        foreach (var (ctrl, alt, shift, key) in rawCandidates)
        {
            if (TryCreateSpec(ctrl, alt, shift, key, out var cand, out _) &&
                cand != null &&
                !cand.Equals(failedSpec))
            {
                result.Add(cand);
            }
        }
        return result;
    }

    public static GlobalHotkeyRegistrationResult RegisterWithConflictDetection(
        bool enabled,
        GlobalHotkeySpec desired,
        Func<uint, uint, bool> registerAttempt,
        Action unregisterAction)
    {
        if (!enabled)
        {
            return new GlobalHotkeyRegistrationResult
            {
                Enabled = false,
                Registered = false,
                ConfiguredSpec = desired,
                StatusSummaryAr = $"الاختصار العالمي لتقليص الرام ({desired.DisplayText}): متوقف."
            };
        }

        if (registerAttempt(desired.Modifiers, desired.VirtualKey))
        {
            return new GlobalHotkeyRegistrationResult
            {
                Enabled = true,
                Registered = true,
                ConfiguredSpec = desired,
                StatusSummaryAr = $"الاختصار العالمي لتقليص الرام ({desired.DisplayText}): مفعّل."
            };
        }

        // فشل التسجيل (غالباً لأن برنامجاً آخر يحجز نفس الاختصار) — نفحص البدائل لاقتراح بديل متاح فعلاً
        var candidates = GetAlternativeCandidates(desired);
        GlobalHotkeySpec? availableSuggestion = null;
        foreach (var cand in candidates)
        {
            if (registerAttempt(cand.Modifiers, cand.VirtualKey))
            {
                unregisterAction();
                availableSuggestion = cand;
                break;
            }
        }

        var suggested = availableSuggestion ?? candidates.FirstOrDefault();
        var suggestionText = suggested != null
            ? availableSuggestion != null
                ? $"البديل المتاح المقترح: {suggested.DisplayText}."
                : $"جرّب بديلاً مثل: {suggested.DisplayText}."
            : "اختر تركيبة مفاتيح أخرى من الإعدادات.";

        var errorMsg = $"تعذر تسجيل الاختصار العالمي ({desired.DisplayText}) لأنه محجوز من برنامج آخر أو من النظام. {suggestionText}";
        var summary = suggested != null
            ? $"الاختصار العالمي لتقليص الرام ({desired.DisplayText}): لم يُسجَّل (محجوز من برنامج آخر) — البديل المقترح: {suggested.DisplayText}."
            : $"الاختصار العالمي لتقليص الرام ({desired.DisplayText}): لم يُسجَّل (محجوز من برنامج آخر).";

        return new GlobalHotkeyRegistrationResult
        {
            Enabled = true,
            Registered = false,
            ConfiguredSpec = desired,
            SuggestedAlternative = suggested,
            StatusSummaryAr = summary,
            ErrorMessageAr = errorMsg
        };
    }
}
