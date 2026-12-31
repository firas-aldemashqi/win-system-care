using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

/// <summary>
/// فهرس عربي شامل لخيارات بايوس ديل المدعومة في أداة Dell Command | Configure (cctk.exe).
/// يغطي الخيارات الشائعة والنادرة مع شرح واضح وتحذيرات صريحة ومفصّلة للخيارات الحساسة دون منع المستخدم.
/// </summary>
public static class DellBiosCatalog
{
    private static readonly Dictionary<string, DellBiosOptionMetadata> Entries = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> UniversalValueLabelsAr = new(StringComparer.OrdinalIgnoreCase)
    {
        ["enable"] = "مفعّل",
        ["enabled"] = "مفعّل",
        ["disable"] = "معطّل",
        ["disabled"] = "معطّل",
        ["on"] = "تشغيل",
        ["off"] = "إيقاف",
        ["true"] = "نعم",
        ["false"] = "لا",
        ["auto"] = "تلقائي",
        ["automatic"] = "تلقائي",
        ["always"] = "دائماً",
        ["never"] = "أبداً",
        ["none"] = "لا شيء",
        ["default"] = "افتراضي",
        ["custom"] = "مخصص",
        ["standard"] = "قياسي",
        ["adaptive"] = "تكيّفي (موصى به)",
        ["expresscharge"] = "شحن سريع (ExpressCharge)",
        ["primacuse"] = "استخدام أساسي على الشاحن (يحفظ عمر البطارية)",
        ["optimized"] = "متوازن (Optimized)",
        ["cool"] = "تبريد أعلى / بارد (Cool)",
        ["quiet"] = "هادئ / صوت مروحة أقل (Quiet)",
        ["ultraperm"] = "أداء فائق (Ultra Performance)",
        ["ultraperformance"] = "أداء فائق (Ultra Performance)",
        ["ahci"] = "AHCI (الوضع القياسي)",
        ["raid"] = "RAID On",
        ["ata"] = "ATA (قديم)",
        ["nvme"] = "AHCI / NVMe",
        ["uefi"] = "UEFI (الحديث)",
        ["legacy"] = "Legacy (التقليدي)",
        ["thorough"] = "فحص شامل (أبطأ وأدق)",
        ["minimal"] = "سريع (Minimal)",
        ["autoboot"] = "تلقائي",
        ["allon"] = "تشغيل الكل",
        ["alloff"] = "إيقاف الكل",
        ["aconly"] = "على الشاحن فقط",
        ["alwayson"] = "مفعّل دائماً",
        ["dim"] = "خافت",
        ["bright"] = "ساطع",
        ["bright25"] = "سطوع 25%",
        ["bright50"] = "سطوع 50%",
        ["bright75"] = "سطوع 75%",
        ["bright100"] = "سطوع 100%",
        ["5sec"] = "5 ثوانٍ",
        ["10sec"] = "10 ثوانٍ",
        ["15sec"] = "15 ثانية",
        ["30sec"] = "30 ثانية",
        ["1min"] = "دقيقة واحدة",
        ["5min"] = "5 دقائق",
        ["15min"] = "15 دقيقة",
        ["fn"] = "مفاتيح الوظائف F1-F12",
        ["multimedia"] = "مفاتيح الوسائط والصوت",
        ["lockmode"] = "وضع القفل",
        ["lockmodesec"] = "وضع الوظائف الثانوي",
        ["lockmodestd"] = "وضع F1-F12 القياسي",
        ["lockmodedisable"] = "معطّل",
        ["last"] = "آخر حالة قبل الانقطاع",
        ["poweron"] = "تشغيل تلقائي عند عودة الكهرباء",
        ["poweroff"] = "البقاء متوقفاً عند عودة الكهرباء",
        ["everyday"] = "كل يوم",
        ["weekdays"] = "أيام العمل فقط",
        ["selectdays"] = "أيام محددة",
        ["lanonly"] = "الشبكة السلكية فقط (LAN)",
        ["wlanonly"] = "الواي فاي فقط (WLAN)",
        ["lanorwlan"] = "الشبكة السلكية أو الواي فاي",
        ["lanwithpxeboot"] = "الشبكة السلكية مع الإقلاع عبر الشبكة PXE",
        ["enablewpxe"] = "مفعّل مع الإقلاع عبر الشبكة PXE",
        ["enablenopxe"] = "مفعّل بدون PXE",
        ["activate"] = "تفعيل (Activate)",
        ["deactivate"] = "تعطيل مؤقت (Deactivate)",
        ["permanentlydisable"] = "تعطيل نهائي دائم",
        ["lock"] = "مقفول",
        ["unlock"] = "مفتوح",
        ["rebootbypass"] = "تجاوز عند إعادة التشغيل فقط",
        ["s4s5"] = "في وضع الإسبات والإيقاف فقط (S4 وS5)",
        ["s5"] = "في وضع الإيقاف الكامل فقط (S5)",
        ["promptonwarnerr"] = "إيقاف وطلب التأكيد عند الأخطاء والتحذيرات",
        ["contonwarn"] = "المتابعة عند التحذيرات والتوقف عند الأخطاء",
        ["contonwarnerr"] = "المتابعة دائماً دون توقف",
        ["integrated"] = "كرت الشاشة المدمج",
        ["discrete"] = "كرت الشاشة المنفصل",
        ["switchable"] = "تبديل تلقائي بين الكرتين",
        ["nosecurity"] = "بدون أمان إضافي",
        ["userauth"] = "موافقة المستخدم",
        ["secureconnect"] = "اتصال آمن",
        ["displayportonly"] = "شاشة فقط (DisplayPort Only)",
        ["touchpad"] = "لوحة اللمس فقط",
        ["serialmouse"] = "فأرة خارجية",
        ["all"] = "الكل",
        ["one"] = "نواة واحدة",
        ["two"] = "نواتان",
        ["four"] = "4 أنوية",
        ["six"] = "6 أنوية",
        ["eight"] = "8 أنوية",
        ["coresall"] = "جميع الأنوية",
        ["cores1"] = "نواة واحدة",
        ["cores2"] = "نواتان",
        ["cores4"] = "4 أنوية",
        ["deployedmode"] = "الوضع المفعّل (Deployed)",
        ["auditmode"] = "وضع التدقيق (Audit)",
        ["sha1"] = "SHA-1",
        ["sha256"] = "SHA-256 (موصى به)",
        ["always_except_internal_hdd"] = "دائماً باستثناء القرص الداخلي",
        ["alwaysexceptinternalhdd"] = "دائماً باستثناء القرص الداخلي",
        ["alwaysexceptinternalhddandpxe"] = "دائماً باستثناء القرص الداخلي وPXE",
        ["keep"] = "إبقاء السجل",
        ["clear"] = "مسح السجل",
        ["yes"] = "نعم",
        ["no"] = "لا",
        ["enabledpxe"] = "مفعّل مع الإقلاع عبر الشبكة PXE",
        ["enablednopxe"] = "مفعّل بدون PXE",
        ["disablestandard"] = "مفاتيح الوسائط افتراضياً (F1-F12 مع Fn)",
        ["enablestandard"] = "مفاتيح F1-F12 افتراضياً",
        ["enabledbyfnkey"] = "مفعّل عبر زر Fn فقط",
        ["enabledbynumlock"] = "مفعّل عبر زر NumLock",
        ["systemunique"] = "عنوان MAC فريد للجهاز",
        ["integratednic1"] = "عنوان بطاقة الشبكة المدمجة",
        ["softcontrolled"] = "متحكّم به برمجياً",
        ["promptwrnerr"] = "توقف وطلب تأكيد عند التحذيرات والأخطاء",
        ["contwrn"] = "المتابعة عند التحذيرات والتوقف عند الأخطاء",
        ["contwrnerr"] = "المتابعة دائماً دون توقف",
        ["0s"] = "0 ثانية (فوري)",
        ["5s"] = "5 ثوانٍ",
        ["10s"] = "10 ثوانٍ",
        ["15s"] = "15 ثانية",
        ["30s"] = "30 ثانية",
        ["60s"] = "60 ثانية",
        ["1m"] = "دقيقة واحدة",
        ["5m"] = "5 دقائق",
        ["15m"] = "15 دقيقة",
        ["neveroff"] = "لا تنطفئ أبداً",
        ["15w"] = "15 واط",
        ["7.5w"] = "7.5 واط",
        ["com1"] = "COM1",
        ["com2"] = "COM2",
        ["com3"] = "COM3",
        ["com4"] = "COM4",
        ["at"] = "وضع AT القياسي",
        ["ps2"] = "وضع PS/2",
        ["ecp"] = "وضع ECP"
    };

    static DellBiosCatalog()
    {
        RegisterPowerAndBattery();
        RegisterThermalAndPerformance();
        RegisterSystemAndPorts();
        RegisterWirelessAndNetwork();
        RegisterKeyboardDisplayAndPost();
        RegisterSecurityAndPasswords();
        RegisterGeneralAndAdvanced();
        RegisterPrecisionAndExtendedTokens();
    }

    public static IReadOnlyDictionary<string, DellBiosOptionMetadata> AllEntries => Entries;

    public static DellBiosOptionMetadata? Find(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        return Entries.TryGetValue(token.Trim(), out var meta) ? meta : null;
    }

    public static string GetCategoryTitleAr(DellBiosCategory category) => category switch
    {
        DellBiosCategory.BootAndStartup => "الإقلاع وسلوك بدء التشغيل",
        DellBiosCategory.SystemAndPorts => "النظام والتخزين والمنافذ",
        DellBiosCategory.ThermalAndPerformance => "المعالج والأداء والتبريد والمحاكاة الافتراضية",
        DellBiosCategory.PowerAndBattery => "الطاقة والبطارية",
        DellBiosCategory.KeyboardDisplayAndPost => "الشاشة والرسوميات ولوحة المفاتيح",
        DellBiosCategory.WirelessAndNetwork => "الشبكة والاتصال اللاسلكي",
        DellBiosCategory.SecurityAndPasswords => "الأمان وكلمات المرور",
        _ => "الصيانة والإعدادات المتقدمة"
    };

    public static string GetCategoryDescriptionAr(DellBiosCategory category) => category switch
    {
        DellBiosCategory.BootAndStartup => "سرعة الإقلاع، وضع Legacy/UEFI، التحذيرات عند بدء التشغيل، الشعار، والإقلاع عبر الشبكة",
        DellBiosCategory.SystemAndPorts => "وضع الأقراص SATA/RAID/NVMe، منافذ USB وThunderbolt، الصوت، الكاميرا، قارئ البطاقات، والمنافذ التسلسلية",
        DellBiosCategory.ThermalAndPerformance => "المراوح والتبريد، التيربو، أنوية المعالج، Hyper-Threading، والمحاكاة الافتراضية VT-x/VT-d",
        DellBiosCategory.PowerAndBattery => "وضع شحن البطارية (بما فيه الحد المخصص)، Peak Shift، التشغيل المجدول، فتح الغطاء، واليقظة",
        DellBiosCategory.KeyboardDisplayAndPost => "سطوع الشاشة، تبديل كرت الشاشة، إضاءة لوحة المفاتيح، زر Fn، لوحة اللمس، والشاشة اللمسية",
        DellBiosCategory.WirelessAndNetwork => "الواي فاي، البلوتوث، بطاقة الشبكة، مفاتيح التحكم اللاسلكي، والتشغيل عبر الشبكة",
        DellBiosCategory.SecurityAndPasswords => "كلمات مرور البايوس والنظام والقرص، Secure Boot، شريحة TPM، Intel SGX، وحماية الإقلاع",
        _ => "استعادة البايوس، تحديثات البرنامج الثابت، السجلات، رقم الأصول، وخيارات متقدمة أخرى"
    };

    public static string GetRiskLevelAr(DellBiosRiskLevel level) => level switch
    {
        DellBiosRiskLevel.High => "حساس جداً",
        DellBiosRiskLevel.Medium => "متوسط الحساسية",
        _ => "عادي"
    };

    public static string TranslateValueAr(string? rawValue, DellBiosOptionMetadata? meta = null)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return "غير محدد";

        var trimmed = rawValue.Trim();

        // صيغة الشحن المخصص للبطارية: Custom:90-97
        if (trimmed.StartsWith("custom:", StringComparison.OrdinalIgnoreCase))
        {
            var rangePart = trimmed["custom:".Length..].Trim();
            var parts = rangePart.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 2)
                return $"مخصص: بدء الشحن {parts[0]}% — إيقاف عند {parts[1]}% ({trimmed})";
        }

        if (meta != null && meta.ValueLabelsAr.TryGetValue(trimmed, out var specificLabel))
            return $"{specificLabel} ({trimmed})";

        if (UniversalValueLabelsAr.TryGetValue(trimmed, out var universalLabel))
            return $"{universalLabel} ({trimmed})";

        if (meta != null && !string.IsNullOrWhiteSpace(meta.RangeSuffixAr) && int.TryParse(trimmed, out _))
            return $"{trimmed}{meta.RangeSuffixAr}";

        return trimmed;
    }

    public static string TranslateErrorAr(int exitCode, string rawOutput)
    {
        var lower = (rawOutput ?? string.Empty).ToLowerInvariant();

        if (exitCode == 191 || lower.Contains("setup password is required") || lower.Contains("valsetuppwd"))
            return "هذا التعديل يتطلب إدخال كلمة مرور إعدادات البايوس (Setup Password). أدخلها في قسم «نظرة عامة وكلمة المرور» ثم أعد المحاولة.";

        if (exitCode == 192 || lower.Contains("system password is required") || lower.Contains("valsyspwd"))
            return "هذا التعديل يتطلب كلمة مرور النظام في البايوس (System Password).";

        if (exitCode == 194 || exitCode == 195 || lower.Contains("password supplied is incorrect") || lower.Contains("incorrect password"))
            return "كلمة مرور البايوس التي أدخلتها غير صحيحة. تأكد منها ثم حاول مجدداً.";

        if (exitCode == 190 || lower.Contains("not a dell machine"))
            return "أداة Dell Command | Configure تعمل على أجهزة ديل فقط.";

        if (exitCode == 184 || lower.Contains("does not meet criteria"))
            return "كلمة المرور الجديدة لا تطابق شروط القوة المفروضة في البايوس (الطول أو الأحرف المطلوبة).";

        if (exitCode == 186 || lower.Contains("disabled by jumper"))
            return "تغيير كلمة المرور معطّل عبر قاطع على اللوحة الأم (Password Jumper).";

        if (exitCode == 202 || lower.Contains("when tpm is off"))
            return "لا يمكن تعديل هذا الخيار بينما شريحة TPM مطفأة. فعّل TPM أولاً ثم أعد التشغيل.";

        if (exitCode == 203 || lower.Contains("pwdlock"))
            return "لا يمكن تعديل كلمة مرور النظام لأن خيار قفل كلمات المرور (Password Lock) مقفول حالياً.";

        if (lower.Contains("read-only") || lower.Contains("read only") || lower.Contains("cannot be modified"))
            return "هذا الخيار للقراءة فقط أو مقفول من بايوس هذا الجهاز ولا يقبل التعديل.";

        if (lower.Contains("not supported") || lower.Contains("option is not available"))
            return "هذا الخيار أو القيمة المختارة غير مدعوم على إصدار البايوس الحالي لجهازك.";

        if (lower.Contains("wmi-acpi") || lower.Contains("hapi"))
            return "تعذر الاتصال بواجهة البايوس (WMI-ACPI / HAPI). تأكد من تشغيل الأداة كمسؤول وتحديث البايوس إن لزم.";

        if (lower.Contains("administrator") || lower.Contains("privilege"))
            return "يجب تشغيل أداة صيانة النظام بصلاحيات المسؤول لتطبيق تعديلات البايوس.";

        if (exitCode == 0)
            return "تم تطبيق التعديل بنجاح.";

        var firstLine = (rawOutput ?? string.Empty)
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?.Trim();

        return string.IsNullOrWhiteSpace(firstLine)
            ? $"تعذر تطبيق التعديل (رمز الخطأ من أداة ديل: {exitCode})."
            : $"تعذر تطبيق التعديل (رمز {exitCode}): {firstLine}";
    }

    private static void Add(
        string token,
        string titleAr,
        string descriptionAr,
        DellBiosCategory category,
        DellBiosRiskLevel risk = DellBiosRiskLevel.Normal,
        string warningAr = "",
        bool requiresRestart = true,
        DellBiosValueKind valueKind = DellBiosValueKind.EnumChoice,
        string[]? commonValues = null,
        bool isReadOnly = false,
        bool isReversible = true,
        int displayOrder = 500,
        int? rangeMin = null,
        int? rangeMax = null,
        int rangeStep = 1,
        string rangeSuffixAr = "")
    {
        Entries[token] = new DellBiosOptionMetadata
        {
            Token = token,
            TitleAr = titleAr,
            DescriptionAr = descriptionAr,
            Category = category,
            RiskLevel = risk,
            WarningAr = warningAr,
            RequiresRestart = requiresRestart,
            ValueKind = isReadOnly ? DellBiosValueKind.ReadOnly : valueKind,
            CommonValues = commonValues ?? [],
            IsReadOnly = isReadOnly,
            IsReversible = isReversible,
            DisplayOrder = displayOrder,
            RangeMin = rangeMin,
            RangeMax = rangeMax,
            RangeStep = rangeStep,
            RangeSuffixAr = rangeSuffixAr
        };
    }

    private static void RegisterPowerAndBattery()
    {
        Add("primarybatterycfg", "وضع شحن البطارية الأساسي",
            "يحدد طريقة شحن البطارية لحماية عمرها الافتراضي (تكيّفي، قياسي، شحن سريع، استخدام دائم على الشاحن، أو حدود مخصصة).",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            "ملاحظة: اختيار «استخدام أساسي على الشاحن» يحفظ عمر البطارية إذا كنت تُبقي الشاحن متصلاً أغلب الوقت. عند اختيار Custom يمكنك تحديد نسبتي البدء والتوقف.",
            requiresRestart: false,
            commonValues: ["adaptive", "standard", "expresscharge", "primacuse", "custom"]);

        Add("advbatterychargecfg", "وضع الشحن المتقدم المجدول للبطارية",
            "يوازن بين إطالة عمر البطارية خارج أوقات العمل والشحن السريع أثناء ساعات العمل.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal, requiresRestart: false,
            valueKind: DellBiosValueKind.FreeText);

        Add("peakshiftcfg", "تبديل الطاقة في أوقات الذروة (Peak Shift)",
            "يشغّل الجهاز على البطارية خلال ساعات الذروة ثم يعود للشاحن لتقليل استهلاك الكهرباء.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal, requiresRestart: false,
            valueKind: DellBiosValueKind.FreeText);

        Add("peakshift", "تفعيل تبديل الطاقة في أوقات الذروة",
            "تشغيل أو إيقاف ميزة Peak Shift لتقليل سحب الكهرباء أوقات الذروة.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal, requiresRestart: false,
            commonValues: ["enable", "disable"]);

        Add("peakshiftbatterythreshold", "حد البطارية لميزة Peak Shift",
            "أقل نسبة بطارية مسموح بالوصول إليها قبل العودة للشاحن أثناء أوقات الذروة (مثلاً 15% إلى 100%).",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal, requiresRestart: false,
            valueKind: DellBiosValueKind.FreeText);

        Add("acpwrrcvry", "سلوك الجهاز عند عودة الكهرباء بعد انقطاعها",
            "يحدد هل يبقى الجهاز مطفأً أم يعمل تلقائياً أم يعود لآخر حالة عند عودة التيار الكهربائي.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["poweroff", "poweron", "last"]);

        Add("acpower", "إعادة التشغيل عند عودة الكهرباء",
            "يتحكم في تشغيل الجهاز تلقائياً عند توصيل أو عودة الطاقة الكهربائية.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["off", "on", "last"]);

        Add("wakeonac", "تشغيل الجهاز تلقائياً عند توصيل الشاحن",
            "عند تفعيله، يقلع الجهاز تلقائياً بمجرد توصيل سلك الشاحن به.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("wakeondellusbcdock", "تشغيل الجهاز عند توصيل قاعدة Dell USB-C",
            "يشغّل الجهاز تلقائياً عند توصيله بقاعدة التوصيل (Dock) من ديل.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("lidswitch", "مستشعر إغلاق غطاء الشاشة",
            "يفعّل أو يعطّل استجابة الجهاز عند إغلاق الغطاء (مثل الدخول في السكون أو إطفاء الشاشة).",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيل مستشعر الغطاء يجعل الجهاز يستمر بالعمل والشاشة مفتوحة حتى عند إغلاق اللابتوب، مما قد يرفع حرارته داخل الحقيبة.",
            commonValues: ["enable", "disable"]);

        Add("poweronlidopen", "تشغيل الجهاز تلقائياً عند فتح الغطاء",
            "عند تفعيله، يقلع الجهاز تلقائياً بمجرد رفع شاشة اللابتوب دون الحاجة للضغط على زر التشغيل.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("autoon", "التشغيل التلقائي المجدول من البايوس",
            "يسمح للجهاز بالإقلاع تلقائياً في وقت محدد يومياً أو في أيام العمل.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["disable", "everyday", "weekdays", "selectdays"]);

        Add("autoonhr", "ساعة التشغيل التلقائي (0 إلى 23)",
            "تحدد الساعة التي يقلع فيها الجهاز تلقائياً عند تفعيل التشغيل المجدول.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            valueKind: DellBiosValueKind.FreeText);

        Add("autoonmn", "دقيقة التشغيل التلقائي (0 إلى 59)",
            "تحدد الدقيقة التي يقلع فيها الجهاز تلقائياً عند تفعيل التشغيل المجدول.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            valueKind: DellBiosValueKind.FreeText);

        Add("deepsleepctrl", "التحكم في وضع النوم العميق (Deep Sleep)",
            "يقلل استهلاك الطاقة إلى الحد الأدنى عند إيقاف التشغيل أو الإسبات، لكنه يوقف شحن الأجهزة عبر USB أثناء الإطفاء.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["disable", "s5", "s4s5"]);

        Add("usbpowershare", "شحن الأجهزة عبر منفذ USB أثناء الإيقاف (PowerShare)",
            "يسمح بشحن هاتفك من منفذ USB حتى لو كان الجهاز مطفأً أو في السكون.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("usbpowershareindeepsleep", "السماح بشحن USB أثناء النوم العميق",
            "يسمح لميزة PowerShare بالعمل حتى مع تفعيل وضع النوم العميق.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("usbwake", "إيقاظ الجهاز عبر أجهزة USB",
            "يسمح للوحة مفاتيح أو فأرة USB بإيقاظ الجهاز من وضع السكون.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("blocksleep", "منع دخول الجهاز في وضع السكون (S3)",
            "عند تفعيله، يمنع نظام ويندوز من إدخال الجهاز في وضع السكون نهائياً.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Medium,
            "تنبيه: تفعيل هذا الخيار يمنع السكون تماماً، مما قد يؤدي لاستنزاف البطارية أو ارتفاع الحرارة إذا أغلقت الجهاز دون إيقاف تشغيله.",
            commonValues: ["enable", "disable"]);

        Add("blocks3", "منع حالة السكون التقليدية S3",
            "يمنع النظام من استخدام حالة السكون S3.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Medium,
            "تنبيه: قد يمنع الجهاز من الدخول في السكون الاعتيادي.",
            commonValues: ["enable", "disable"]);

        Add("intelrapidstart", "تقنية Intel Rapid Start",
            "تسرّع استئناف النظام من وضع النوم العميق على الأجهزة التي تدعمها.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("chargebehavior", "سلوك شحن البطارية",
            "يتحكم في تفعيل أو إيقاف شحن البطارية أو تخصيص آليته.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Medium,
            "تنبيه: إيقاف الشحن يمنع البطارية من الشحن حتى عند توصيل الشاحن.",
            commonValues: ["enable", "disable"]);

        Add("batteryslicecfg", "إعدادات البطارية الإضافية (Battery Slice)",
            "يحدد طريقة شحن البطارية الإضافية السفلية إن كانت متصلة بالجهاز.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["standard", "expresscharge"]);

        Add("typecconnectorpower", "قوة الطاقة عبر منفذ USB-C",
            "يحدد قدرة الطاقة التي يقبلها أو يخرجها منفذ Type-C.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            valueKind: DellBiosValueKind.FreeText);

        Add("alarmresume", "الإيقاظ عبر منبّه النظام",
            "يسمح لمؤقت التنبيه الداخلي بإيقاظ الجهاز.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("firstpowerondate", "تاريخ أول تشغيل للجهاز (ملكية المصنع)",
            "يحدد ما إذا كان يتم تعيين تاريخ أول تشغيل للجهاز في البايوس.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);
    }

    private static void RegisterThermalAndPerformance()
    {
        Add("thermalmanagement", "وضع التبريد وإدارة الحرارة والمراوح",
            "يحدد التوازن بين سرعة المراوح والهدوء وقوة الأداء (متوازن، بارد، هادئ، أو أداء فائق).",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            "ملاحظة: وضع «الأداء الفائق» يرفع صوت المراوح مقابل أقصى سرعة، ووضع «الهادئ» يقلل الصوت لكنه قد يخفض الأداء تحت الضغط الشديد.",
            requiresRestart: false,
            commonValues: ["optimized", "cool", "quiet", "ultraperm"]);

        Add("fancontroloverride", "تشغيل المراوح بأقصى سرعة دائماً",
            "يجبر مراوح التبريد على العمل بأقصى سرعة طوال الوقت.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            "تنبيه: سيزداد صوت المراوح بشكل ملحوظ وسيزيد استهلاك البطارية.",
            commonValues: ["enable", "disable"]);

        Add("fanspeed", "سرعة مراوح التبريد",
            "يتحكم في نمط سرعة مراوح الجهاز.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            "تنبيه: تأكد من اختيار مستوى تبريد مناسب لطبيعة عملك على الجهاز.");

        Add("turbomode", "وضع التيربو للمعالج (Intel Turbo Boost)",
            "يسمح للمعالج برفع سرعته تلقائياً عند الضغط العالي.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            "ملاحظة: تعطيله يقلل الحرارة وصوت المراوح، لكنه يخفض الأداء في البرامج الثقيلة.",
            commonValues: ["enable", "disable"]);

        Add("speedstep", "توفير طاقة المعالج (Intel SpeedStep)",
            "يعدّل تردد المعالج وجهده تلقائياً حسب الحاجة لتوفير البطارية وتقليل الحرارة.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("intelspeedshift", "تسريع استجابة تردد المعالج (Intel Speed Shift)",
            "يسمح للمعالج برفع سرعته وخفضها بسرعة أعلى بكثير لتحسين استجابة النظام.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("cstatesctrl", "حالات توفير الطاقة العميقة للمعالج (C-States)",
            "يسمح لأنوية المعالج بالراحة عند الخمول لتقليل الحرارة وإطالة عمر البطارية.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("adaptivecstates", "حالات توفير الطاقة التكيّفية للمعالج",
            "تحسّن حالات السكون الداخلي للمعالج تلقائياً.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("logicproc", "تعدد المسارات (Hyper-Threading)",
            "يفعّل تشغيل مسارين لكل نواة في المعالج لزيادة الأداء في تعدد المهام.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيله يقلل عدد المسارات المتاحة لويندوز وقد يبطئ البرامج الحديثة.",
            commonValues: ["enable", "disable"]);

        Add("multicore", "دعم تعدد أنوية المعالج (Multi-Core)",
            "يحدد عدد أنوية المعالج النشطة (الكل أو عدد محدد).",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            "تنبيه: تقليل عدد الأنوية النشطة سيخفض أداء الجهاز بشكل كبير، ولا يُنصح به إلا لأغراض اختبار محددة.",
            commonValues: ["all", "one", "two", "four"]);

        Add("cpucore", "عدد أنوية المعالج النشطة",
            "يحدد كم نواة من المعالج تعمل عند تشغيل الجهاز.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            "تنبيه: تقليل عدد الأنوية يبطئ النظام بشكل واضح.");

        Add("virtualization", "دعم المحاكاة الافتراضية (Intel VT-x)",
            "مطلوب لتشغيل الأنظمة الوهمية (مثل VMware وVirtualBox وHyper-V وWSL2 وبعض ميزات أمان ويندوز).",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيل المحاكاة الافتراضية سيوقف عمل الأنظمة الوهمية وHyper-V وعزل النواة (Core Isolation) في ويندوز.",
            commonValues: ["enable", "disable"]);

        Add("vtfordirectio", "المحاكاة الافتراضية للأجهزة المباشرة (Intel VT-d)",
            "تتيح تمرير الأجهزة المباشر للأنظمة الوهمية وميزات حماية الذاكرة DMA في ويندوز.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيلها قد يوقف بعض ميزات الأمان والأنظمة الوهمية المتقدمة.",
            commonValues: ["enable", "disable"]);

        Add("amdvt", "المحاكاة الافتراضية لمعالجات AMD",
            "يفعّل دعم الأنظمة الوهمية على معالجات AMD.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("amdvtenable", "تفعيل المحاكاة الافتراضية لمعالجات AMD",
            "يفعّل دعم الأنظمة الوهمية (SVM / AMD-V) على معالجات AMD.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("cpuxdsupport", "حماية تنفيذ الذاكرة (CPU XD Support)",
            "ميزة أمان أساسية في المعالج تمنع تشغيل الشيفرات الضارة من مناطق البيانات، وهي مطلوبة لتشغيل ويندوز الحديث.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.High,
            "تحذير هام: نظام ويندوز 10 و11 يتطلب تفعيل ميزة Execute Disable (XD). تعطيلها قد يمنع ويندوز من الإقلاع!",
            commonValues: ["enable", "disable"]);

        Add("adjcacheprefetch", "الجلب المسبق لذاكرة المعالج (Adjacent Cache Prefetch)",
            "يحسّن أداء المعالج بجلب بيانات الذاكرة المجاورة مسبقاً.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("hwprefetcher", "الجلب المسبق العتادي للذاكرة (Hardware Prefetcher)",
            "يسرّع قراءة البيانات المتتابعة في المعالج.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("limitcpuidvalue", "تحديد قيمة CPUID (لأنظمة قديمة جداً)",
            "مخصص لأنظمة التشغيل القديمة جداً فقط ويجب بقاؤه معطلاً مع ويندوز الحديث.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            "تنبيه: تفعيله قد يمنع ويندوز الحديث من الاستفادة من ميزات المعالج الكاملة.",
            commonValues: ["enable", "disable"]);

        Add("switchablegraphics", "التبديل التلقائي بين كرتي الشاشة (Switchable Graphics)",
            "يتحكم في التبديل بين كرت الشاشة المدمج (Intel) والمنفصل (NVIDIA / AMD) لتوفير البطارية أو رفع الأداء.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.High,
            "تحذير هام: تغيير إعدادات كرت الشاشة قد يغيّر طريقة عمل الشاشات الخارجية أو يتطلب تثبيت تعريف كرت الشاشة المناسب في ويندوز.",
            commonValues: ["enable", "disable"]);

        Add("primaryvideo", "كرت الشاشة الأساسي عند الإقلاع",
            "يحدد أي كرت شاشة يُستخدم أولاً عند تشغيل الجهاز.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.High,
            "تحذير هام: اختيار كرت غير متصل بالشاشة الحالية قد يؤدي إلى شاشة سوداء حتى يتم توصيل الشاشة بالمنفذ الصحيح أو إعادة ضبط الإعداد.",
            commonValues: ["auto", "integrated", "discrete"]);

        Add("directgraphicsctrl", "التحكم المباشر بكرت الشاشة المنفصل (Discrete Graphics Direct Output)",
            "يوجه مخارج العرض مباشرة عبر كرت الشاشة المنفصل (مفيد في أجهزة Precision).",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            "تنبيه: تفعيله قد يزيد استهلاك البطارية ويغيّر تعريف الشاشة عند الإقلاع التالي.",
            commonValues: ["enable", "disable"]);

        Add("hybridgraphics", "الرسوميات الهجينة (Hybrid Graphics)",
            "يوازن بين الكرت المدمج والمنفصل تلقائياً.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("acousticnoisemitigation", "تخفيف الضوضاء الكهربائية للمعالج",
            "يقلل أصوات الطنين الكهربائي الخفيفة الصادرة من دوائر طاقة المعالج.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("sgx", "تقنية Intel SGX",
            "مناطق حماية مشفرة داخل المعالج لبعض التطبيقات المتخصصة.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable", "software"]);
    }

    private static void RegisterSystemAndPorts()
    {
        Add("sataoperation", "وضع عمل وحدة التخزين (SATA Operation)",
            "يحدد طريقة تعامل اللوحة الأم مع الأقراص الداخلية (AHCI أو RAID On أو معطّل).",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير بالغ الأهمية: تغيير وضع التخزين بين RAID وAHCI بعد تثبيت ويندوز غالباً ما يسبب شاشة زرقاء (INACCESSIBLE_BOOT_DEVICE) ويمنع ويندوز من الإقلاع ما لم تقم بتفعيل الوضع الآمن في ويندوز قبل التغيير. لا تغيّره إلا إذا كنت تعلم ما تفعل، وتأكد من حفظ نسخة احتياطية أولاً.",
            commonValues: ["ahci", "raid", "disabled"]);

        Add("smartreporting", "الإبلاغ عن أخطاء صحة القرص (SMART Reporting)",
            "يفحص صحة الأقراص عند الإقلاع ويعرض تحذيراً مبكراً إذا اكتشف عطلاً وشيكاً في القرص.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("smarterrors", "إظهار أخطاء SMART عند الإقلاع",
            "ينبّهك عند تشغيل الجهاز إذا أبلغ القرص عن تلف وشيك.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        for (int i = 0; i <= 5; i++)
        {
            Add($"sata{i}", $"منفذ القرص الداخلي SATA-{i}",
                $"يفعّل أو يعطّل منفذ القرص الداخلي رقم {i}.",
                DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
                $"تحذير هام: تعطيل المنفذ المتصل به قرص نظام ويندوز (SATA-{i}) سيمنع الجهاز من الإقلاع!",
                commonValues: ["enable", "disable"]);
        }

        for (int i = 0; i <= 3; i++)
        {
            Add($"m2pcie{i}", $"منفذ القرص السريع M.2 PCIe رقم {i}",
                $"يفعّل أو يعطّل منفذ قرص NVMe / M.2 رقم {i}.",
                DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
                $"تحذير هام: تعطيل المنفذ المتصل به قرص نظام ويندوز سيمنع الجهاز من الإقلاع!",
                commonValues: ["enable", "disable"]);
        }

        Add("usbemu", "تفعيل دعم أجهزة USB قبل إقلاع ويندوز (USB Emulation)",
            "يسمح لمدخلات USB مثل لوحة المفاتيح والفأرة بالعمل داخل البايوس وبيئة الاسترداد قبل تحميل ويندوز.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير هام: تعطيل هذا الخيار قد يمنع لوحة المفاتيح الخارجية من العمل داخل البايوس أو عند الإقلاع من فلاشة.",
            commonValues: ["enable", "disable"]);

        Add("usbports", "تفعيل منافذ USB الخارجية",
            "يفعّل أو يعطّل جميع منافذ USB الخارجية على الجهاز.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير هام: تعطيل منافذ USB سيعطّل جميع الفلاشات ولوحات المفاتيح والفأرة وأي جهاز متصل عبر USB.",
            commonValues: ["enable", "disable"]);

        Add("externalusb", "منافذ USB الخارجية",
            "التحكم في تفعيل أو تعطيل منافذ USB الخارجية.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير هام: تعطيلها يوقف عمل جميع الأجهزة المتصلة بمنافذ USB الخارجية.",
            commonValues: ["enable", "disable"]);

        Add("usbboot", "السماح بالإقلاع من فلاشات وأقراص USB",
            "يتيح تشغيل أنظمة أو أدوات الصيانة من ذاكرة فلاش USB عند بدء التشغيل.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيله يمنع الإقلاع من أي فلاشة ويندوز أو أداة إنقاذ عند الحاجة.",
            commonValues: ["enable", "disable"]);

        Add("rearusbpwr", "تفعيل منافذ USB الخلفية",
            "يفعّل أو يعطّل منافذ USB الموجودة خلف الجهاز.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("frontusbpwr", "تفعيل منافذ USB الأمامية",
            "يفعّل أو يعطّل منافذ USB الموجودة في مقدمة الجهاز.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("thunderbolt", "تفعيل تقنية Thunderbolt",
            "يفعّل أو يعطّل منافذ Thunderbolt السريعة للشاشات والقواعد والأقراص.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيله سيوقف عمل القواعد (Docks) أو الشاشات المتصلة عبر Thunderbolt.",
            commonValues: ["enable", "disable"]);

        Add("thunderboltboot", "الإقلاع عبر أجهزة Thunderbolt",
            "يسمح بالإقلاع من أجهزة التخزين أو الشبكة المتصلة بمنفذ Thunderbolt.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("thunderboltsec", "مستوى أمان منفذ Thunderbolt",
            "يحدد مستوى التحقق الأمني قبل قبول اتصال أجهزة Thunderbolt الجديدة.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            commonValues: ["nosecurity", "userauth", "secureconnect", "displayportonly"]);

        Add("tbtpcie", "دعم تمرير PCIe عبر Thunderbolt",
            "يسمح بنقل بيانات PCIe السريعة عبر منفذ Thunderbolt.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("alwaysallowdelldocks", "السماح الدائم لقواعد التوصيل الرسمية من ديل",
            "يقبل قواعد التوصيل الأصلية من Dell تلقائياً دون طلب موافقة متكررة.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("audio", "بطاقة الصوت المدمجة",
            "يفعّل أو يعطّل بطاقة الصوت الداخلية في الجهاز بالكامل.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير بالغ الأهمية لمستخدمي قارئ الشاشة NVDA: تعطيل بطاقة الصوت سيقطع صوت NVDA تماماً من السماعات وسماعة الرأس الداخلية حتى يُعاد تفعيله!",
            commonValues: ["enable", "disable"]);

        Add("internalspeaker", "السماعات الداخلية للجهاز",
            "يفعّل أو يعطّل السماعات المدمجة في اللابتوب (مع بقاء منفذ السماعات يعمل عادةً).",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير هام لمستخدمي NVDA: تعطيل السماعات الداخلية سيوقف سماع قارئ الشاشة بدون سماعة خارجية!",
            commonValues: ["enable", "disable"]);

        Add("microphone", "الميكروفون المدمج",
            "يفعّل أو يعطّل الميكروفون الداخلي على مستوى العتاد للخصوصية.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            "تنبيه: عند تعطيله لن تتمكن أي برامج من استخدام الميكروفون المدمج حتى تعيد تفعيله.",
            commonValues: ["enable", "disable"]);

        Add("camera", "الكاميرا المدمجة",
            "يفعّل أو يعطّل الكاميرا الداخلية على مستوى اللوحة الأم لزيادة الخصوصية.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("frontcamera", "الكاميرا الأمامية",
            "يفعّل أو يعطّل الكاميرا الأمامية المدمجة.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("backcamera", "الكاميرا الخلفية",
            "يفعّل أو يعطّل الكاميرا الخلفية (في الأجهزة اللوحية والمتحولة).",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("sdcard", "قارئ بطاقات الذاكرة SD",
            "يفعّل أو يعطّل منفذ بطاقات الذاكرة SD المدمج.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("sdcardboot", "الإقلاع من بطاقة الذاكرة SD",
            "يسمح بالإقلاع من بطاقة SD عند تشغيل الجهاز.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("sdcardreadonly", "وضع القراءة فقط لبطاقة SD",
            "يمنع الكتابة أو التعديل على بطاقات SD لحماية البيانات.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("smartcard", "قارئ البطاقات الذكية (Smart Card)",
            "يفعّل أو يعطّل قارئ البطاقات الذكية المدمج.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("fingerprintreader", "مستشعر بصمة الإصبع",
            "يفعّل أو يعطّل قارئ البصمة المدمج في الجهاز.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيله يوقف تسجيل الدخول بالبصمة في ويندوز.",
            commonValues: ["enable", "disable"]);

        Add("touchscreen", "شاشة اللمس",
            "يفعّل أو يعطّل استجابة اللمس في الشاشة إذا كان جهازك يدعم اللمس.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("bltinpntdevice", "أجهزة التأشير المدمجة (لوحة اللمس والمؤشر)",
            "يتحكم في تفعيل لوحة اللمس Touchpad أو تعطيلها عند توصيل فأرة خارجية.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable", "serialmouse", "touchpad"]);

        Add("unobtrusivemode", "الوضع الصامت/المخفي (Unobtrusive Mode)",
            "يسمح بإطفاء الشاشة والأضواء والصوت فوراً عبر اختصار Fn+B في بيئات خاصة.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            "تنبيه لمستخدمي NVDA: تفعيله يسمح بالضغط بالخطأ على Fn+B لإطفاء الصوت والشاشة بالكامل.",
            commonValues: ["enable", "disable"]);

        Add("stealthmode", "الوضع الخفي (Stealth Mode)",
            "يوقف الأضواء والأصوات والمراوح في البيئات الخاصة.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("activityled", "مصباح نشاط القرص",
            "يفعّل أو يعطّل الوميض الضوئي لنشاط القرص الصلب.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("amblightsen", "مستشعر الإضاءة المحيطة",
            "يعدّل سطوع الشاشة تلقائياً حسب إضاءة الغرفة.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("alssensor", "مستشعر الإضاءة التلقائي (ALS)",
            "يفعّل أو يعطّل مستشعر الإضاءة المحيطة.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("serial1", "المنفذ التسلسلي Serial 1",
            "يتحكم في المنفذ التسلسلي COM1 إن وُجد على الجهاز أو القاعدة.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal);

        Add("parallelmode", "وضع المنفذ المتوازي Parallel",
            "يضبط وضع عمل المنفذ المتوازي إن وُجد.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal);

        Add("aspm", "توفير طاقة منافذ PCIe (ASPM)",
            "يتحكم في وضع توفير الطاقة لبطاقات PCI Express.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["auto", "disable", "l1"]);
    }

    private static void RegisterWirelessAndNetwork()
    {
        Add("wirelesslan", "بطاقة الواي فاي المدمجة (WLAN)",
            "يفعّل أو يعطّل شريحة الاتصال اللاسلكي Wi-Fi على مستوى اللوحة الأم.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيلها يقطع اتصال الواي فاي تماماً ولن تظهر شبكة الواي فاي في ويندوز حتى تعيد تفعيلها.",
            commonValues: ["enable", "disable"]);

        Add("wlan", "الواي فاي المدمج (WLAN)",
            "يفعّل أو يعطّل بطاقة الواي فاي المدمجة.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيل الواي فاي يقطع الاتصال اللاسلكي حتى يُعاد تفعيله.",
            commonValues: ["enable", "disable"]);

        Add("bluetoothdevice", "شريحة البلوتوث المدمجة",
            "يفعّل أو يعطّل البلوتوث على مستوى العتاد.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيل البلوتوث سيفصل أي سماعات أو لوحات مفاتيح أو أسطر برايل متصلة بالبلوتوث.",
            commonValues: ["enable", "disable"]);

        Add("wwan", "شريحة الاتصال الخلوي (WWAN / 4G / 5G)",
            "يفعّل أو يعطّل مودم شريحة الاتصال إن كان مثبتاً في الجهاز.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("cellularradio", "راديو الشبكة الخلوية (WWAN)",
            "يفعّل أو يعطّل الاتصال بالشبكة الخلوية.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("gps", "شريحة تحديد الموقع GPS",
            "يفعّل أو يعطّل مستشعر GPS المدمج إن وُجد.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("nfc", "شريحة الاتصال القريب NFC",
            "يفعّل أو يعطّل قارئ NFC المدمج.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("embnic1", "بطاقة الشبكة السلكية المدمجة (Ethernet)",
            "يفعّل أو يعطّل منفذ كابل الإنترنت السلكي ومع إمكانية الإقلاع عبر الشبكة PXE.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيلها يوقف منفذ الإنترنت السلكي تماماً.",
            commonValues: ["enable", "disable", "enablewpxe", "enablenopxe"]);

        Add("integratednic", "بطاقة الشبكة المدمجة",
            "يفعّل أو يعطّل بطاقة الشبكة السلكية المدمجة.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable", "enablewpxe", "enablenopxe"]);

        Add("wakeonlan", "التشغيل عبر الشبكة (Wake-on-LAN)",
            "يسمح بتشغيل الجهاز عن بُعد عبر كابل الشبكة أو الواي فاي.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["disable", "lanonly", "wlanonly", "lanorwlan", "lanwithpxeboot"]);

        Add("wakeonwlan", "التشغيل عن بُعد عبر الواي فاي (Wake-on-WLAN)",
            "يسمح بإيقاظ الجهاز عن بُعد عبر شبكة الواي فاي.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("wakeondock", "الإيقاظ عبر قاعدة التوصيل (Wake-on-Dock)",
            "يسمح بإيقاظ الجهاز عند توصيله أو الضغط على زر القاعدة.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("controlwlanradio", "إيقاف الواي فاي تلقائياً عند توصيل كابل الإنترنت",
            "عند تفعيله، يفصل البايوس الواي فاي تلقائياً بمجرد توصيل كابل شبكة سلكي.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("controlwwanradio", "إيقاف الشريحة الخلوية تلقائياً عند توصيل كابل الإنترنت",
            "يفصل اتصال الشريحة الخلوية تلقائياً عند توفر اتصال سلكي.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("uefinwstack", "دعم الشبكة في بيئة UEFI (UEFI Network Stack)",
            "مطلوب للإقلاع عبر الشبكة (PXE) أو الاسترداد السحابي من البايوس.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("macaddrpassthru", "تمرير عنوان الشبكة MAC إلى القاعدة",
            "يجعل قاعدة التوصيل تستخدم عنوان MAC الخاص بالجهاز نفسه.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable", "systemunique"]);

        Add("wirelessswitchwlan", "السماح لزر اللاسلكي بالتحكم بالواي فاي",
            "يحدد هل يؤثر زر الطيران/اللاسلكي على الواي فاي.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("wirelessswitchbt", "السماح لزر اللاسلكي بالتحكم بالبلوتوث",
            "يحدد هل يؤثر زر اللاسلكي على البلوتوث.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);
    }

    private static void RegisterKeyboardDisplayAndPost()
    {
        Add("kbdbacklight", "إضاءة لوحة المفاتيح الخلفية",
            "يتحكم في إطفاء أو سطوع إضاءة لوحة المفاتيح.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["off", "dim", "bright", "bright25", "bright50", "bright75", "bright100"]);

        Add("kbdbacklightonac", "إضاءة لوحة المفاتيح أثناء الشحن",
            "يحدد مستوى إضاءة لوحة المفاتيح عند توصيل الشاحن.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["off", "dim", "bright"]);

        Add("kbdbacklighttimeoutac", "مهلة إطفاء إضاءة لوحة المفاتيح على الشاحن",
            "المدة قبل انطفاء إضاءة الكيبورد تلقائياً عند عدم الكتابة أثناء الشحن.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["5sec", "10sec", "15sec", "30sec", "1min", "5min", "15min", "never"]);

        Add("kbdbacklighttimeoutbatt", "مهلة إطفاء إضاءة لوحة المفاتيح على البطارية",
            "المدة قبل انطفاء إضاءة الكيبورد تلقائياً لتوفير البطارية.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["5sec", "10sec", "15sec", "30sec", "1min", "5min", "15min", "never"]);

        Add("fnlock", "قفل مفتاح الوظائف (Fn Lock)",
            "يفعّل التبديل بين عمل مفاتيح الصف العلوي كمفاتيح F1-F12 أو كمفاتيح وسائط (الصوت والسطوع).",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["enable", "disable"]);

        Add("fnlockmode", "الوضع الافتراضي لمفاتيح الصف العلوي (Fn Lock Mode)",
            "يحدد هل تعمل المفاتيح كـ F1-F12 مباشرة (مفيد جداً لمستخدمي NVDA والاختصارات) أم كمفاتيح وسائط.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["lockmodestd", "lockmodesec", "lockmodedisable"]);

        Add("fnkeyemulation", "محاكاة مفتاح Fn على لوحات المفاتيح الخارجية",
            "يسمح لمفتاح Scroll Lock في لوحة مفاتيح خارجية بالعمل كمفتاح Fn.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("numlock", "تفعيل قفل الأرقام (NumLock) عند التشغيل",
            "يشغّل لوحة الأرقام الجانبية تلقائياً فور بدء تشغيل الجهاز.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("keypad", "سلوك لوحة الأرقام المدمجة (Keypad)",
            "يحدد كيفية تفعيل الأرقام المدمجة على اللوحة.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal);

        Add("fastboot", "سرعة فحص الإقلاع (Fastboot)",
            "يحدد ما إذا كان البايوس يختصر فحوصات العتاد لتسريع تشغيل الجهاز (سريع، تلقائي، أو شامل).",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["minimal", "thorough", "auto"]);

        Add("extendposttime", "تمديد وقت الانتظار عند الإقلاع (بالثواني)",
            "يضيف ثوانٍ إضافية عند تشغيل الجهاز لإعطائك وقتاً للضغط على F2 أو F12.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["0", "5", "10"]);

        Add("adapterwarnings", "تحذيرات الشاحن غير المناسب",
            "يعرض رسالة تحذير عند الإقلاع إذا تم توصيل شاحن بقدرة أقل من المطلوب للجهاز.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            "ملاحظة: تعطيل التحذير يمنع توقف الإقلاع عند رسالة الشاحن، لكنه لا يرفع قدرة الشاحن الضعيف.",
            commonValues: ["enable", "disable"]);

        Add("warningsanderrors", "التصرف عند ظهور أخطاء أو تحذيرات الإقلاع",
            "يحدد هل يتوقف البايوس لانتظار ضغطة زر أم يواصل الإقلاع إلى ويندوز تلقائياً.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Medium,
            "ملاحظة مفيدة لمستخدمي NVDA: اختيار المتابعة عند التحذيرات يمنع توقف الجهاز على شاشة تحذير غير ناطقة قبل إقلاع ويندوز.",
            commonValues: ["promptonwarnerr", "contonwarn", "contonwarnerr"]);

        Add("f12bootmenu", "تفعيل قائمة الإقلاع السريعة F12",
            "يسمح بالضغط على F12 عند التشغيل لاختيار الإقلاع من فلاشة أو قرص آخر.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيلها يمنع استخدام قائمة F12 السريعة للإقلاع من USB.",
            commonValues: ["enable", "disable"]);

        Add("fullscreenlogo", "عرض شعار ديل بملء الشاشة عند الإقلاع",
            "يعرض شعار الشركة أثناء بدء التشغيل.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("signoflife", "إشارة بدء التشغيل (Sign of Life)",
            "يضيء لوحة المفاتيح أو الشعار فور الضغط على زر التشغيل لتأكيد استجابة الجهاز.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("signoflifekbd", "إضاءة لوحة المفاتيح كإشارة بدء تشغيل",
            "تومض إضاءة الكيبورد فور تشغيل الجهاز لتأكيد إقلاعه.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("supportassistosrecovery", "استرداد النظام عبر SupportAssist OS Recovery",
            "يتيح تشغيل أداة ديل لاستعادة النظام تلقائياً إذا فشل إقلاع ويندوز عدة مرات.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("biosconnect", "ميزة BIOSConnect (الاسترداد السحابي)",
            "تسمح للبايوس بالاتصال بالإنترنت لاستعادة نظام التشغيل عند تلف القرص.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable"]);

        Add("brightness", "سطوع الشاشة الافتراضي في البايوس",
            "يضبط مستوى إضاءة الشاشة قبل دخول ويندوز.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            valueKind: DellBiosValueKind.FreeText);

        Add("displaybrightnessac", "سطوع الشاشة على الشاحن",
            "مستوى سطوع الشاشة عند تشغيل الجهاز على الكهرباء.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            valueKind: DellBiosValueKind.FreeText);

        Add("displaybrightnessbatt", "سطوع الشاشة على البطارية",
            "مستوى سطوع الشاشة عند تشغيل الجهاز على البطارية.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            valueKind: DellBiosValueKind.FreeText);
    }

    private static void RegisterSecurityAndPasswords()
    {
        Add("secureboot", "الإقلاع الآمن (Secure Boot)",
            "يتحقق من التوقيع الرقمي لنظام التشغيل قبل الإقلاع لحماية الجهاز من البرمجيات الخبيثة المبكرة (مطلوب لويندوز 11).",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير بالغ الأهمية: تغيير حالة Secure Boot قد يجعل تشفير BitLocker يطلب مفتاح الاسترداد المكوّن من 48 رقماً في شاشة زرقاء قبل ويندوز لا يعمل فيها NVDA. تأكد من حفظ مفتاح BitLocker أو إيقافه مؤقتاً قبل التغيير.",
            commonValues: ["enable", "disable"]);

        Add("securebootmode", "وضع الإقلاع الآمن (Secure Boot Mode)",
            "يحدد ما إذا كان Secure Boot في وضع التشغيل الفعلي (Deployed) أم وضع التدقيق (Audit).",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير هام: تغيير هذا الوضع يؤثر على تحقق التوقيع الرقمي لنظام التشغيل ومفاتيح BitLocker.",
            commonValues: ["deployedmode", "auditmode"]);

        Add("tpmsecurity", "تفعيل شريحة الأمان TPM",
            "يفعّل أو يعطّل شريحة الأمان المطلوبة لويندوز 11 وتشفير BitLocker وWindows Hello.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير بالغ الأهمية: تعطيل شريحة TPM قد يؤدي إلى طلب مفتاح استرداد BitLocker (48 رقماً) في شاشة غير ناطقة قبل إقلاع ويندوز، وقد يعطّل رمز PIN والبصمة في Windows Hello!",
            commonValues: ["enable", "disable"]);

        Add("tpmactivation", "تنشيط شريحة الأمان TPM",
            "ينشّط أو يوقف تنشيط شريحة TPM بعد تفعيلها.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير هام: تغيير حالة تنشيط TPM يؤثر مباشرة على BitLocker وWindows Hello.",
            commonValues: ["activate", "deactivate"]);

        Add("tpm2algorithm", "خوارزمية التشفير لشريحة TPM 2.0",
            "يحدد خوارزمية البصمة الرقمية للشريحة (SHA-256 هي الموصى بها والأكثر أماناً).",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير هام: تغيير خوارزمية TPM قد يؤثر على مفاتيح BitLocker المخزنة.",
            commonValues: ["sha256", "sha1"]);

        Add("tpmclear", "مسح محتويات شريحة TPM (Clear TPM)",
            "يحذف جميع المفاتيح المخزنة داخل شريحة TPM ويعيدها لحالة المصنع.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير خطير جداً: مسح شريحة TPM يحذف مفاتيح التشفير المخزنة فيها نهائياً! إذا كان قرصك مشفّراً بـ BitLocker ولم تكن تملك مفتاح الاسترداد (48 رقماً)، فستفقد القدرة على فتح بياناتك!",
            commonValues: ["enable", "disable"],
            isReversible: false);

        Add("tpmppi", "السماح لويندوز بإدارة شريحة TPM (PPI)",
            "يحدد ما إذا كان مسموحاً للنظام بطلب عمليات على شريحة TPM.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("tpmppidpo", "تجاوز التأكيد اليدوي لتعطيل TPM",
            "يسمح بتعطيل TPM من داخل النظام دون شاشة تأكيد مادية عند الإقلاع.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير: يقلل الحماية المادية ضد تعديل TPM من داخل النظام.",
            commonValues: ["enable", "disable"]);

        Add("tpmppipo", "تجاوز التأكيد اليدوي لتفعيل TPM",
            "يسمح بتفعيل TPM من داخل النظام دون شاشة تأكيد مادية عند الإقلاع.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("legacyorom", "تفعيل دعم الإقلاع التقليدي (Legacy Option ROMs)",
            "يسمح بتشغيل أنظمة وأجهزة قديمة خارج بيئة UEFI الخالصة (لا يعمل مع تفعيل Secure Boot).",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير هام: تفعيله يتعارض مع Secure Boot في ويندوز 11 وقد يغيّر طريقة تعرف البايوس على القرص.",
            commonValues: ["enable", "disable"]);

        Add("attemptlegacyboot", "محاولة الإقلاع التقليدي Legacy",
            "يحاول الإقلاع بالوضع التقليدي إذا تعذر الإقلاع بـ UEFI.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير هام: تغيير أوضاع الإقلاع قد يؤثر على إقلاع ويندوز أو Secure Boot.",
            commonValues: ["enable", "disable"]);

        Add("setuppwd", "كلمة مرور إعدادات البايوس (Setup / Admin Password)",
            "تضع أو تغيّر أو تزيل كلمة المرور التي تحمي الدخول إلى إعدادات البايوس وتعديلها.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير بالغ الأهمية: عند تعيين كلمة مرور للبايوس ستحتاجها دائماً لتعديل أي إعداد مستقبلاً. نسيانها قد يتطلب صيانة متخصصة من ديل، ولا توجد شاشة ناطقة بـ NVDA عند الدخول للبايوس! اكتبها واحفظها في مكان آمن جداً.",
            valueKind: DellBiosValueKind.Password,
            isReversible: false);

        Add("syspwd", "كلمة مرور تشغيل الجهاز (System Password)",
            "تطلب كلمة مرور فور تشغيل الجهاز وقبل تحميل ويندوز نهائياً.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير بالغ الأهمية لمستخدمي NVDA: كلمة مرور النظام تظهر في شاشة سوداء مبكرة قبل تشغيل ويندوز وقبل عمل NVDA تماماً! إذا نسيتها فلن تستطيع تشغيل جهازك. لا تضعها إلا إذا كنت متأكداً تماماً.",
            valueKind: DellBiosValueKind.Password,
            isReversible: false);

        Add("hddpwd", "كلمة مرور القرص الصلب (Hard Drive Password)",
            "تشفّر القرص الصلب وتطلب كلمة مرور قبل قراءة أي بيانات منه عند الإقلاع.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير خطير جداً: كلمة مرور القرص تظهر قبل ويندوز بدون قارئ شاشة، ونسيانها يؤدي لفقدان القرص وجميع بياناته نهائياً بدون أي إمكانية للاسترجاع!",
            valueKind: DellBiosValueKind.Password,
            isReversible: false);

        Add("adminsetuplockout", "قفل الدخول لإعدادات البايوس لغير المسؤول",
            "يمنع الدخول إلى شاشة البايوس تماماً بدون كلمة مرور المسؤول (Setup Password).",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير هام: تفعيل هذا الخيار يمنع فتح شاشة البايوس بالضغط على F2 بدون كلمة مرور المسؤول.",
            commonValues: ["enable", "disable"]);

        Add("passwordbypass", "تجاوز كلمة مرور النظام عند إعادة التشغيل",
            "يحدد ما إذا كان يتم تخطي طلب كلمة مرور النظام عند إعادة التشغيل من ويندوز.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["disable", "rebootbypass"]);

        Add("pwdlock", "قفل تعديل كلمات المرور",
            "يمنع تغيير أو إزالة كلمات مرور النظام والقرص الصلب بدون كلمة مرور المسؤول.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير هام: قفل هذا الخيار يمنع تغيير كلمات مرور النظام إلا بصلاحية كلمة مرور الإعدادات.",
            commonValues: ["lock", "unlock"]);

        Add("strongpwd", "فرض كلمات مرور قوية للبايوس",
            "يلزم أن تحتوي كلمات مرور البايوس على أحرف كبيرة وصغيرة وأرقام وطول أدنى.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("absolute", "خدمة تتبع وحماية الجهاز (Absolute / Computrace)",
            "خدمة تتبع مؤسسية مدمجة في اللوحة الأم للشركات.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير بالغ الخطورة (قرار دائم لا رجعة فيه!): اختيار «تفعيل (Activate)» أو «تعطيل نهائي (Permanently Disable)» يُكتب بشكل دائم في شريحة اللوحة الأم ولا يمكن تغييره أو التراجع عنه أبداً حتى بعد تحديث البايوس أو الفورمات!",
            commonValues: ["enable", "disable", "permanentlydisable"],
            isReversible: false);

        Add("allowbiosdowngrade", "السماح بالرجوع لإصدار بايوس أقدم (BIOS Downgrade)",
            "يسمح بتثبيت نسخة بايوس أقدم من النسخة المثبتة حالياً.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            "تنبيه: يُفضّل إبقاؤه معطلاً إلا إذا كنت تحتاج الرجوع لإصدار بايوس سابق لسبب محدد.",
            commonValues: ["enable", "disable"]);

        Add("biosdowngrade", "الرجوع لإصدار بايوس أقدم",
            "يتحكم بالسماح أو منع تنزيل إصدار أقدم للبايوس.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("ueficapsulefirmwareupdates", "السماح بتحديث البايوس تلقائياً عبر تحديثات ويندوز",
            "يسمح لـ Windows Update بتنزيل وتثبيت تحديثات البايوس (UEFI Capsule Updates) تلقائياً.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            "ملاحظة: تعطيله يمنع تحديث البايوس المفاجئ عبر Windows Update ويترك التحديث بيدك فقط.",
            commonValues: ["enable", "disable"]);

        Add("capsuleupdate", "تحديثات البايوس عبر UEFI Capsule",
            "يتحكم بالسماح لتحديثات ويندوز بتحديث البايوس تلقائياً.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("smmsecuritymitigation", "حماية وضع الإدارة الداخلي (SMM Security Mitigation)",
            "طبقة حماية متقدمة في البايوس ضد الهجمات العميقة على الذاكرة.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("kerneldmaprotection", "حماية الذاكرة المباشرة للنواة (Kernel DMA Protection)",
            "تحمي الجهاز من الهجمات عبر منافذ Thunderbolt / PCIe أثناء القفل.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("chasintrusion", "مستشعر فتح هيكل الجهاز (Chassis Intrusion)",
            "يكشف إذا تم فتح غطاء الجهاز السفلي ويسجّل تنبيهاً أمنياً عند الإقلاع.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable", "onsilent"]);

        Add("biosrecoveryfromhd", "استرداد البايوس التلقائي من القرص الصلب",
            "يسمح للبايوس بإصلاح نفسه تلقائياً من نسخة احتياطية على القرص في حال تلف تحديث البايوس.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            "تنبيه: يُنصح بشدة بإبقاء هذا الخيار مفعّلاً كصمام أمان ضد تعطل تحديثات البايوس.",
            commonValues: ["enable", "disable"]);

        Add("biosautorecovery", "الإصلاح التلقائي للبايوس عند التلف",
            "ينفّذ استعادة البايوس تلقائياً دون تدخل المستخدم عند اكتشاف تلف.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("uefibootpathsecurity", "التحقق من كلمة مرور المسؤول عند الإقلاع من مسار UEFI",
            "يطلب كلمة مرور المسؤول عند الإقلاع من أجهزة خارجية أو مسارات UEFI.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير هام: تفعيله قد يتسبب بطلب كلمة مرور في شاشة غير ناطقة قبل إقلاع ويندوز.",
            commonValues: ["always", "never", "alwaysexceptinternalhdd", "alwaysexceptinternalhddandpxe"]);

        Add("oromkeyboardaccess", "الوصول إلى إعدادات Option ROM بلوحة المفاتيح",
            "يسمح بالضغط على اختصارات مثل Ctrl+I للدخول لإعدادات وحدة RAID عند الإقلاع.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Normal,
            commonValues: ["enable", "disable", "oneTime"]);

        Add("inteltxt", "تقنية التنفيذ الموثوق (Intel Trusted Execution Technology)",
            "ميزة أمان مؤسسية متقدمة للتحقق من بيئة الإقلاع.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير: يتطلب تفعيل المحاكاة الافتراضية وTPM معاً، وقد يؤثر على بعض الأنظمة عند تغييره.",
            commonValues: ["enable", "disable"]);

        Add("cmosdefaults", "إعادة ضبط البايوس إلى إعدادات المصنع (Load Defaults)",
            "يعيد جميع إعدادات البايوس دفعة واحدة إلى القيم الافتراضية من المصنع.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير بالغ الأهمية: إعادة إعدادات المصنع تعيد جميع الخيارات دفعة واحدة، بما فيها وضع التخزين (RAID/AHCI) وSecure Boot وترتيب الإقلاع! قد يتوقف إقلاع ويندوز إذا كانت إعداداتك الحالية تختلف عن الافتراضية.",
            commonValues: ["enable"],
            isReversible: false);

        Add("wipenextboot", "مسح جميع بيانات القرص عند إعادة التشغيل القادمة (Data Wipe)",
            "يمسح جميع الأقراص الداخلية بالكامل وبشكل نهائي عند التشغيل القادم!",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير خطير جداً ومدمّر للبيانات: تفعيل هذا الخيار سيمسح جميع ملفاتك ونظام ويندوز بالكامل من الأقراص الداخلية فور إعادة التشغيل التالية دون إمكانية للاسترجاع!",
            commonValues: ["enable", "disable"],
            isReversible: false);

        Add("datawipe", "مسح البيانات الآمن من البايوس (Data Wipe)",
            "يمسح الأقراص الداخلية نهائياً عند الإقلاع التالي.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير خطير جداً: سيؤدي إلى حذف نظام ويندوز وجميع بيانات الأقراص الداخلية بالكامل عند إعادة التشغيل التالية!",
            commonValues: ["enable", "disable"],
            isReversible: false);
    }

    private static void RegisterGeneralAndAdvanced()
    {
        Add("biosver", "إصدار البايوس الحالي",
            "رقم إصدار البايوس المثبت حالياً على جهازك (للقراءة فقط).",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            isReadOnly: true);

        Add("servicetag", "الرقم التسلسلي لخدمة ديل (Service Tag)",
            "المعرّف الفريد لجهازك لدى دعم Dell (للقراءة فقط).",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            isReadOnly: true);

        Add("sysid", "معرّف الموديل (System ID)",
            "الرقم التعريفي للوحة الأم لدى ديل (للقراءة فقط).",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            isReadOnly: true);

        Add("sysname", "اسم موديل الجهاز",
            "الاسم المسجّل للجهاز داخل البايوس (للقراءة فقط).",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            isReadOnly: true);

        Add("sysrev", "مراجعة النظام (System Revision)",
            "إصدار مراجعة العتاد في البايوس (للقراءة فقط).",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            isReadOnly: true);

        Add("asset", "وسم الأصول (Asset Tag)",
            "نص تعريفي مخصص يمكنك كتابته في البايوس لتمييز الجهاز في الشركات أو المؤسسات.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            valueKind: DellBiosValueKind.FreeText);

        Add("propowntag", "وسم الملكية (Ownership Tag)",
            "نص قصير يظهر على شاشة الإقلاع لتعريف مالك الجهاز (مثل الاسم أو رقم الهاتف).",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            valueKind: DellBiosValueKind.FreeText);

        Add("bioscurlang", "لغة واجهة البايوس الحالية",
            "اللغة المستخدمة داخل شاشة البايوس.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            isReadOnly: true);

        Add("clearsel", "مسح سجل أحداث النظام في البايوس",
            "يمسح سجل الأخطاء والأحداث المخزن داخل اللوحة الأم.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            commonValues: ["enable"],
            isReversible: false);

        Add("oobmgmt", "الإدارة عن بُعد خارج النظام (OOB Management)",
            "يسمح بإدارة الجهاز عن بُعد عبر تقنيات الشركات مثل Intel AMT.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("amtcap", "تقنية Intel AMT للإدارة المؤسسية",
            "تفعّل أو تعطّل ميزات الإدارة عن بُعد في معالجات Intel vPro.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);

        Add("mebx", "إعدادات Intel MEBx",
            "الوصول إلى قائمة إدارة Intel Management Engine عند الإقلاع.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Medium,
            commonValues: ["enable", "disable"]);
    }

    /// <summary>
    /// تغطية كاملة ومرتّبة لخيارات أجهزة Dell Precision / Latitude / OptiPlex (بما فيها أسماء رموز CCTK 4.x و5.x)،
    /// مع تحويل القيم الرقمية والشحن المخصص إلى قوائم منسدلة منظّمة وترتيبها حسب شاشة البايوس الحقيقية.
    /// </summary>
    private static void RegisterPrecisionAndExtendedTokens()
    {
        // ==================== 1. الإقلاع وسلوك بدء التشغيل (BootAndStartup) ====================
        Add("fastboot", "سرعة الإقلاع (Fastboot)",
            "يحدد مدى شمولية فحص الأجهزة عند بدء التشغيل: فحص شامل (أبطأ وأدق)، سريع (Minimal)، أو تلقائي.",
            DellBiosCategory.BootAndStartup, DellBiosRiskLevel.Normal,
            commonValues: ["Minimal", "Thorough", "Auto"], displayOrder: 10);

        Add("attemptlegacyboot", "محاولة الإقلاع بالوضع التقليدي (Legacy Boot)",
            "يسمح للنظام بمحاولة الإقلاع عبر وضع Legacy إذا لم يُعثر على نظام UEFI.",
            DellBiosCategory.BootAndStartup, DellBiosRiskLevel.Medium,
            "تنبيه: أنظمة ويندوز الحديثة تعمل بوضع UEFI؛ غيّر هذا الخيار فقط إذا كنت تقلع نظاماً قديماً.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 20);

        Add("legacyorom", "دعم وحدات Option ROM التقليدية (Legacy Option ROMs)",
            "يفعّل تحميل تعريفات Legacy Option ROM للأجهزة القديمة أثناء الإقلاع (يتعارض أحياناً مع Secure Boot).",
            DellBiosCategory.BootAndStartup, DellBiosRiskLevel.Medium,
            "تنبيه: لا يمكن تفعيل Legacy Option ROMs مع تفعيل Secure Boot في الوقت نفسه.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 30);

        Add("extposttime", "تمديد وقت فحص بدء التشغيل (Extend BIOS POST Time)",
            "يضيف مهلة انتظار بالثواني عند الإقلاع لتسهيل الضغط على مفاتيح الدخول للبايوس (F2 / F12).",
            DellBiosCategory.BootAndStartup, DellBiosRiskLevel.Normal,
            commonValues: ["0s", "5s", "10s"], displayOrder: 40);

        Add("warningsanderr", "سلوك البايوس عند التحذيرات والأخطاء (Warnings and Errors)",
            "يحدد هل يتوقف الجهاز لطلب التأكيد عند ظهور تحذير أو خطأ أثناء الإقلاع أم يتابع تلقائياً.",
            DellBiosCategory.BootAndStartup, DellBiosRiskLevel.Normal,
            commonValues: ["PromptWrnErr", "ContWrn", "ContWrnErr"], displayOrder: 50);

        Add("powerwarn", "تحذير الشاحن غير الكافي عند الإقلاع (Adapter Warnings)",
            "يعرض تحذيراً عند التشغيل إذا كان الشاحن المتصل بقدرة أقل من المطلوب للجهاز.",
            DellBiosCategory.BootAndStartup, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 60);

        Add("fullscreenlogo", "عرض شعار ديل بملء الشاشة عند الإقلاع",
            "يعرض شعار Dell بحجم كامل أثناء بدء التشغيل بدلاً من رسائل الفحص.",
            DellBiosCategory.BootAndStartup, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 70);

        Add("energystarlogo", "عرض شعار Energy Star عند الإقلاع",
            "يظهر أو يخفي شعار توفير الطاقة Energy Star أثناء بدء التشغيل.",
            DellBiosCategory.BootAndStartup, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 80);

        Add("forcepxeonnextboot", "إجبار الإقلاع عبر الشبكة (PXE) في التشغيل القادم فقط",
            "يجعل الجهاز يقلع عبر الشبكة في إعادة التشغيل القادمة لمرة واحدة فقط.",
            DellBiosCategory.BootAndStartup, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 90);

        Add("oromkeyboardaccess", "الوصول بلوحة المفاتيح لشاشات Option ROM عند الإقلاع",
            "يسمح بالدخول إلى إعدادات متحكمات RAID أو الشبكة عبر اختصارات لوحة المفاتيح أثناء الإقلاع.",
            DellBiosCategory.BootAndStartup, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 100);

        Add("postmebxkey", "اختصار الدخول لشاشة Intel MEBx عند الإقلاع (Ctrl+P)",
            "يفعّل أو يخفي خيار الدخول لإعدادات Intel Management Engine أثناء الإقلاع.",
            DellBiosCategory.BootAndStartup, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 110);

        // ==================== 2. النظام والتخزين والمنافذ (SystemAndPorts) ====================
        Add("embsataraid", "وضع تشغيل أقراص SATA / NVMe (SATA Operation)",
            "يحدد وضع عمل متحكم الأقراص الداخلية (RAID On أو AHCI أو معطّل).",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير حساس جداً: تغيير وضع SATA بين RAID وAHCI بعد تثبيت ويندوز قد يمنع إقلاع ويندوز (شاشة زرقاء) حتى تعيده لوضعه السابق أو تفعّل الوضع الآمن قبل التغيير.",
            commonValues: ["Raid", "Ahci", "Disabled"], displayOrder: 10);

        Add("m2pciessd0", "تفعيل قرص M.2 PCIe SSD الداخلي (المنفذ 0)",
            "يفعّل أو يعطّل منفذ القرص الداخلي السريع M.2 PCIe SSD.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير: تعطيل منفذ قرص النظام سيمنع إقلاع ويندوز حتى تعيد تفعيله.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 20);

        Add("sata0", "منفذ التخزين الداخلي SATA-0",
            "يفعّل أو يعطّل منفذ التخزين SATA-0 في اللوحة الأم.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير: لا تعطّل المنفذ المتصل به قرص النظام.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 25);

        Add("sata1", "منفذ التخزين الداخلي SATA-1",
            "يفعّل أو يعطّل منفذ التخزين SATA-1 في اللوحة الأم.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 26);

        Add("sata3", "منفذ التخزين الداخلي SATA-3",
            "يفعّل أو يعطّل منفذ التخزين SATA-3 في اللوحة الأم.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 27);

        Add("sata4", "منفذ التخزين الداخلي SATA-4",
            "يفعّل أو يعطّل منفذ التخزين SATA-4 في اللوحة الأم.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 28);

        Add("smarterrors", "الإبلاغ عن أخطاء صحة الأقراص (SMART Reporting)",
            "يفحص صحة الأقراص الصلبة ويعرض تحذيراً مبكراً عند الإقلاع إذا كان القرص على وشك التلف.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 35);

        Add("hdfreefallprotect", "حماية القرص الصلب من السقوط (Free Fall Protection)",
            "يوقف رؤوس القرص الصلب الميكانيكي لحظياً عند استشعار سقوط اللابتوب لحماية البيانات.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 36);

        Add("usbportsexternal", "تفعيل منافذ USB الخارجية",
            "يفعّل أو يعطّل جميع منافذ USB الخارجية في الجهاز.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير: تعطيل منافذ USB الخارجية سيوقف الفأرة ولوحة المفاتيح والفلاشات المتصلة عبر USB.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 40);

        Add("usbemu", "دعم الإقلاع وتوافق أجهزة USB في البايوس (Enable USB Boot Support)",
            "يسمح بالإقلاع من فلاشات USB والتعرف على أجهزة USB قبل تحميل ويندوز.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 42);

        Add("usbemunousbboot", "تشغيل USB في البايوس بدون السماح بالإقلاع منه",
            "يسمح باستخدام لوحة مفاتيح وفأرة USB في البايوس مع منع الإقلاع من فلاشات USB.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 43);

        Add("thunderboltports", "تفعيل منافذ Thunderbolt",
            "يفعّل أو يعطّل منافذ Thunderbolt عالية السرعة.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 50);

        Add("thunderboltboot", "السماح بالإقلاع عبر منفذ Thunderbolt",
            "يسمح للجهاز بالإقلاع من أجهزة تخزين أو قواعد متصلة عبر Thunderbolt.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 51);

        Add("thunderboltpreboot", "تفعيل وحدات Thunderbolt قبل الإقلاع (Pre-Boot Modules)",
            "يسمح لأجهزة Thunderbolt (مثل قواعد التوصيل والشاشات) بالعمل قبل بدء ويندوز.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 52);

        Add("thunderboltseclvl", "مستوى أمان Thunderbolt",
            "يحدد مستوى التحقق المطلوب قبل السماح لأجهزة Thunderbolt بالاتصال بالنظام.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Medium,
            commonValues: ["NoSecurity", "UserAuth", "SecureConnect", "DisplayPortOnly"], displayOrder: 53);

        Add("alwaysallowdelldocks", "السماح الدائم بقواعد توصيل ديل (Always Allow Dell Docks)",
            "يسمح بقواعد Dell Dock بالعمل تلقائياً دون الحاجة لتفويض يدوي في كل مرة.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 54);

        Add("integratedaudio", "بطاقة الصوت المدمجة (Integrated Audio)",
            "يفعّل أو يعطّل شريحة الصوت المدمجة في اللوحة الأم.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير هام جداً لمستخدمي قارئ الشاشة (NVDA): تعطيل بطاقة الصوت المدمجة سيوقف الصوت تماماً بما في ذلك الناطق!",
            commonValues: ["Enabled", "Disabled"], displayOrder: 60);

        Add("internalspeaker", "السماعات الداخلية للجهاز",
            "يفعّل أو يعطّل مكبرات الصوت الداخلية للابتوب.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.High,
            "تحذير هام جداً لمستخدمي قارئ الشاشة (NVDA): تعطيل السماعات الداخلية سيقطع صوت الناطق ما لم تكن متصلاً بسماعة خارجية.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 61);

        Add("microphone", "الميكروفون الداخلي",
            "يفعّل أو يعطّل الميكروفون المدمج في الجهاز على مستوى البايوس.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 62);

        Add("micmuteled", "مصباح كتم الميكروفون (Mic Mute LED)",
            "يتحكم في إضاءة مؤشر كتم الميكروفون على لوحة المفاتيح.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 63);

        Add("camera", "الكاميرا المدمجة",
            "يفعّل أو يعطّل الكاميرا المدمجة على مستوى العتاد للخصوصية.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 65);

        Add("sdcard", "قارئ بطاقات الذاكرة (SD Card)",
            "يفعّل أو يعطّل قارئ بطاقات SD المدمج.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 70);

        Add("sdcardboot", "الإقلاع من بطاقة SD",
            "يسمح أو يمنع الإقلاع من بطاقة ذاكرة SD.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 71);

        Add("sdcardreadonly", "وضع القراءة فقط لبطاقة SD",
            "يمنع الكتابة أو الحذف على بطاقات SD للحماية الأمنية.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 72);

        Add("mediacard", "بطاقة الوسائط وقارئ البطاقات (Media Card)",
            "يفعّل أو يعطّل قارئ بطاقات الوسائط المدمج.",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 73);

        Add("serial1", "المنفذ التسلسلي (Serial Port 1)",
            "يتحكم في تفعيل المنفذ التسلسلي وتحديد عنوانه (COM1–COM4 أو معطّل).",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Disabled", "Com1", "Com2", "Com3", "Com4"], displayOrder: 80);

        Add("lptmode", "وضع المنفذ المتوازي (Parallel Port Mode)",
            "يحدد وضع عمل المنفذ المتوازي (AT أو PS/2 أو ECP أو معطّل).",
            DellBiosCategory.SystemAndPorts, DellBiosRiskLevel.Normal,
            commonValues: ["Disabled", "At", "Ps2", "Ecp"], displayOrder: 81);

        // ==================== 3. المعالج والأداء والتبريد (ThermalAndPerformance) ====================
        Add("fanctrlovrd", "تشغيل مراوح التبريد بأقصى سرعة دائماً (Fan Control Override)",
            "يجبر مراوح التبريد على العمل بأقصى سرعة طوال الوقت لتبريد أعلى مقابل صوت مروحة مرتفع.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            "تنبيه: سيزداد صوت المراوح بشكل ملحوظ وسيزيد استهلاك البطارية.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 10);

        Add("turbomode", "وضع التيربو للمعالج (Intel Turbo Boost)",
            "يسمح للمعالج برفع سرعته تلقائياً عند الضغط العالي.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 20);

        Add("speedstep", "توفير طاقة المعالج (Intel SpeedStep)",
            "يعدّل تردد المعالج وجهده تلقائياً حسب الحاجة لتوفير البطارية وتقليل الحرارة.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 25);

        Add("cstatesctrl", "حالات توفير الطاقة العميقة للمعالج (C-States)",
            "يسمح لأنوية المعالج بالراحة عند الخمول لتقليل الحرارة وإطالة عمر البطارية.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 30);

        Add("cpucore", "عدد أنوية المعالج النشطة (Multi Core Support)",
            "يحدد عدد أنوية المعالج المفعّلة (يوصى بـ «جميع الأنوية» دائماً لأفضل أداء).",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            "تنبيه: تقليل عدد الأنوية سيبطئ الجهاز بشكل ملحوظ.",
            commonValues: ["CoresAll", "Cores1", "Cores2", "Cores4"], displayOrder: 35);

        Add("logicproc", "تعدد المسارات (Intel Hyper-Threading)",
            "يفعّل تشغيل مسارين لكل نواة في المعالج لزيادة الأداء في تعدد المهام.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 40);

        Add("virtualization", "المحاكاة الافتراضية للمعالج (Intel Virtualization / VT-x)",
            "ضرورية لتشغيل الأنظمة الافتراضية مثل WSL2 وDocker وVirtualBox وVMware وHyper-V.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 50);

        Add("vtfordirectio", "المحاكاة الافتراضية المباشرة للأجهزة (VT for Direct I/O / VT-d)",
            "يحسّن أداء وعزل الأجهزة الممرّرة للأنظمة الافتراضية وميزات الأمان في ويندوز.",
            DellBiosCategory.ThermalAndPerformance, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 55);

        // ==================== 4. الطاقة والبطارية (PowerAndBattery) ====================
        Add("primarybattchargecfg", "وضع شحن البطارية الأساسي (Primary Battery Charge)",
            "يحدد طريقة شحن البطارية لحماية عمرها الافتراضي (تكيّفي، قياسي، شحن سريع، استخدام دائم على الشاحن، أو حدود مخصصة Start-Stop).",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            "ملاحظة: عند اختيار «مخصص (Custom)» يمكنك اختيار نسبة بدء الشحن ونسبة إيقاف الشحن من القائمتين المنسدلتين مباشرة.",
            requiresRestart: false,
            valueKind: DellBiosValueKind.PrimaryBatteryCharge,
            commonValues: ["Adaptive", "Standard", "ExpressCharge", "PrimAcUse", "Custom"],
            displayOrder: 10);

        Add("primarybatterycfg", "وضع شحن البطارية الأساسي (Primary Battery Charge)",
            "يحدد طريقة شحن البطارية لحماية عمرها الافتراضي (تكيّفي، قياسي، شحن سريع، استخدام دائم على الشاحن، أو حدود مخصصة Start-Stop).",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            "ملاحظة: عند اختيار «مخصص (Custom)» يمكنك اختيار نسبة بدء الشحن ونسبة إيقاف الشحن من القائمتين المنسدلتين مباشرة.",
            requiresRestart: false,
            valueKind: DellBiosValueKind.PrimaryBatteryCharge,
            commonValues: ["Adaptive", "Standard", "ExpressCharge", "PrimAcUse", "Custom"],
            displayOrder: 10);

        Add("advbatterychargecfg", "وضع الشحن المتقدم للبطارية (Advanced Battery Charge)",
            "يوازن بين إطالة عمر البطارية خارج أوقات العمل والشحن السريع أثناء ساعات العمل.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["Disabled", "Enabled"], displayOrder: 20);

        Add("peakshiftcfg", "تبديل الطاقة في أوقات الذروة (Peak Shift)",
            "يشغّل الجهاز على البطارية خلال ساعات الذروة ثم يعود للشاحن لتقليل استهلاك الكهرباء.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["Disabled", "Enabled"], displayOrder: 25);

        Add("peakshiftbatterythreshold", "حد البطارية لميزة Peak Shift (%)",
            "أقل نسبة بطارية مسموح بالوصول إليها قبل العودة للشاحن أثناء أوقات الذروة (من 15% إلى 100%).",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            valueKind: DellBiosValueKind.NumericRange,
            rangeMin: 15, rangeMax: 100, rangeStep: 5, rangeSuffixAr: "%",
            displayOrder: 26);

        Add("typecpower", "قدرة الطاقة عبر منفذ USB Type-C",
            "يحدد قدرة الطاقة التي يخرجها منفذ USB-C (مثل 7.5 واط أو 15 واط).",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["7.5W", "15W"], displayOrder: 30);

        Add("autoon", "التشغيل التلقائي المجدول من البايوس (Auto On Time)",
            "يسمح للجهاز بالإقلاع تلقائياً في وقت محدد يومياً أو في أيام العمل.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["Disabled", "EveryDay", "WeekDays", "SelectDays"], displayOrder: 40);

        Add("autoonhr", "ساعة التشغيل التلقائي (0 إلى 23)",
            "تحدد الساعة التي يقلع فيها الجهاز تلقائياً عند تفعيل التشغيل المجدول.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            valueKind: DellBiosValueKind.NumericRange,
            rangeMin: 0, rangeMax: 23, rangeStep: 1, rangeSuffixAr: " ساعة",
            displayOrder: 41);

        Add("autoonmn", "دقيقة التشغيل التلقائي (0 إلى 59)",
            "تحدد الدقيقة التي يقلع فيها الجهاز تلقائياً عند تفعيل التشغيل المجدول.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            valueKind: DellBiosValueKind.NumericRange,
            rangeMin: 0, rangeMax: 59, rangeStep: 1, rangeSuffixAr: " دقيقة",
            displayOrder: 42);

        Add("wakeonac", "تشغيل الجهاز تلقائياً عند توصيل الشاحن (Wake on AC)",
            "عند تفعيله، يقلع الجهاز تلقائياً بمجرد توصيل سلك الشاحن به.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 50);

        Add("wakeondock", "تشغيل الجهاز عند توصيل قاعدة التوصيل (Wake on Dock)",
            "يشغّل الجهاز تلقائياً عند توصيله بقاعدة التوصيل (Dock).",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 51);

        Add("usbwake", "إيقاظ الجهاز عبر أجهزة USB (USB Wake Support)",
            "يسمح للوحة مفاتيح أو فأرة USB بإيقاظ الجهاز من وضع السكون.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 52);

        Add("usbpowershare", "شحن الأجهزة عبر USB أثناء الإيقاف (USB PowerShare)",
            "يسمح بشحن هاتفك من منفذ USB حتى لو كان الجهاز مطفأً أو في السكون.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 55);

        Add("blocksleep", "منع دخول الجهاز في وضع السكون (Block Sleep)",
            "عند تفعيله، يمنع نظام ويندوز من إدخال الجهاز في وضع السكون نهائياً.",
            DellBiosCategory.PowerAndBattery, DellBiosRiskLevel.Medium,
            "تنبيه: تفعيل هذا الخيار يمنع السكون تماماً، مما قد يستنزف البطارية أو يرفع الحرارة إذا أغلقت الجهاز.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 60);

        // ==================== 5. الشاشة والرسوميات ولوحة المفاتيح (KeyboardDisplayAndPost) ====================
        Add("switchablegraphics", "تبديل كرت الشاشة التلقائي (Switchable Graphics)",
            "يفعّل التبديل بين كرت الشاشة المدمج (Intel) والمنفصل (NVIDIA/AMD) لتوفير الطاقة أو زيادة الأداء.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Medium,
            "تنبيه: تعطيله يجبر الجهاز على استخدام الكرت المنفصل فقط، مما يرفع استهلاك البطارية.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 10);

        Add("dockdisplaythruintgfx", "توجيه شاشات قاعدة التوصيل عبر الكرت المنفصل/المدمج (Graphics Special Mode / Dock Display)",
            "يتحكم في توجيه مخرجات الشاشات المتصلة عبر قاعدة التوصيل (Dock) من خلال كرت الشاشة المدمج.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 12);

        Add("graphicspecmode", "وضع الرسوميات الخاص (Discrete Graphics Controller Direct Output Mode)",
            "يوجّه مخرجات الفيديو مباشرة عبر كرت الشاشة المنفصل في محطات عمل Precision.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 14);

        Add("brightnessac", "سطوع الشاشة عند التوصيل بالشاحن (LCD Brightness on AC)",
            "يحدد مستوى سطوع الشاشة الافتراضي عند تشغيل الجهاز على الشاحن.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            valueKind: DellBiosValueKind.NumericRange,
            rangeMin: 0, rangeMax: 15, rangeStep: 1,
            displayOrder: 20);

        Add("brightnessbattery", "سطوع الشاشة عند العمل على البطارية (LCD Brightness on Battery)",
            "يحدد مستوى سطوع الشاشة الافتراضي عند تشغيل الجهاز على البطارية.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            valueKind: DellBiosValueKind.NumericRange,
            rangeMin: 0, rangeMax: 15, rangeStep: 1,
            displayOrder: 21);

        Add("touchscreen", "شاشة اللمس (Touchscreen)",
            "يفعّل أو يعطّل اللمس على الشاشة على مستوى البايوس.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 25);

        Add("keyboardillumination", "إضاءة لوحة المفاتيح (Keyboard Illumination)",
            "يحدد مستوى إضاءة لوحة المفاتيح الخلفية (معطّل، خافت، ساطع).",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["Disabled", "Dim", "Bright"], displayOrder: 30);

        Add("keyboardbacklightonac", "إبقاء إضاءة لوحة المفاتيح تعمل على الشاحن",
            "يُبقي إضاءة لوحة المفاتيح مفعّلة طالما الشاحن متصل بالجهاز.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["Enabled", "Disabled"], displayOrder: 31);

        Add("kbdbacklighttimeoutac", "مهلة إطفاء إضاءة لوحة المفاتيح على الشاحن",
            "المدة الزمنية التي تنطفئ بعدها إضاءة لوحة المفاتيح تلقائياً عند عدم الكتابة على الشاحن.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["5s", "10s", "15s", "30s", "1m", "5m", "15m", "NeverOff"], displayOrder: 32);

        Add("kbdbacklighttimeoutbatt", "مهلة إطفاء إضاءة لوحة المفاتيح على البطارية",
            "المدة الزمنية التي تنطفئ بعدها إضاءة لوحة المفاتيح تلقائياً عند عدم الكتابة على البطارية.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            requiresRestart: false,
            commonValues: ["5s", "10s", "15s", "30s", "1m", "5m", "15m", "NeverOff"], displayOrder: 33);

        Add("fnlock", "قفل مفتاح الوظائف (Fn Lock)",
            "يتحكم في تبديل السلوك الافتراضي لمفاتيح الصف العلوي بين F1-F12 ومفاتيح الوسائط.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 40);

        Add("fnlockmode", "وضع قفل مفتاح Fn (Fn Lock Mode)",
            "يحدد هل يكون الوضع القياسي لمفاتيح F1-F12 مفعّلاً أم وضع الوسائط.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["DisableStandard", "EnableStandard"], displayOrder: 41);

        Add("numlock", "تفعيل NumLock تلقائياً عند الإقلاع",
            "يفعّل لوحة الأرقام تلقائياً بمجرد تشغيل الجهاز.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 45);

        Add("keypad", "طريقة تفعيل لوحة الأرقام المدمجة (Keypad)",
            "يحدد ما إذا كانت لوحة الأرقام المدمجة تعمل عبر زر Fn أو NumLock.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["EnabledByFnKey", "EnabledByNumLock"], displayOrder: 46);

        Add("externalhotkey", "مفاتيح الاختصار للوحة المفاتيح الخارجية (External USB Keyboard Hot Keys)",
            "يفعّل اختصارات التحكم السريع على لوحات المفاتيح الخارجية.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 47);

        Add("pntdevice", "جهاز التأشير ولوحة اللمس (Pointing Device)",
            "يتحكم في تفعيل لوحة اللمس (Touchpad) أو الفأرة التسلسلية.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["Touchpad", "SerialMouse"], displayOrder: 50);

        Add("unobtrusivemode", "الوضع الخفي (Unobtrusive Mode)",
            "يسمح بإطفاء جميع أضواء وأصوات الجهاز بضغطة اختصار Fn+B.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 55);

        Add("disosdbtn", "تعطيل أزرار الشاشة الفورية (Disable OSD Buttons)",
            "يعطّل أزرار التحكم السريع على الشاشة إن وجدت.",
            DellBiosCategory.KeyboardDisplayAndPost, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 56);

        // ==================== 6. الشبكة والاتصال اللاسلكي (WirelessAndNetwork) ====================
        Add("wirelesslan", "شبكة الواي فاي المدمجة (Wireless LAN)",
            "يفعّل أو يعطّل بطاقة الواي فاي على مستوى البايوس.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 10);

        Add("bluetoothdevice", "البلوتوث المدمج (Bluetooth)",
            "يفعّل أو يعطّل وحدة البلوتوث على مستوى البايوس.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 15);

        Add("wirelesswwan", "بطاقة الاتصال الخلوي (WWAN / شريحة البيانات)",
            "يفعّل أو يعطّل بطاقة الاتصال الخلوي الداخلية إن وجدت.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 20);

        Add("embnic1", "بطاقة الشبكة السلكية المدمجة (Integrated NIC)",
            "يتحكم في تفعيل منفذ الإيثرنت السلكي مع أو بدون الإقلاع عبر الشبكة (PXE).",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Disabled", "Enabled", "EnabledPxe"], displayOrder: 25);

        Add("wakeonlan", "التشغيل عبر الشبكة (Wake on LAN / WLAN)",
            "يسمح بتشغيل الجهاز عن بُعد عبر حزمة شبكة سلكية أو لاسلكية.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Disabled", "LanOnly", "WlanOnly", "LanOrWlan", "LanWithPxeBoot"], displayOrder: 30);

        Add("uefinwstack", "مكدس الشبكة لـ UEFI (UEFI Network Stack)",
            "يفعّل بروتوكولات الشبكة داخل بيئة UEFI للإقلاع الشبكي.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 35);

        Add("macaddrpassthru", "تمرير عنوان MAC عبر قاعدة التوصيل (MAC Address Pass-Through)",
            "يحدد عنوان MAC المستخدم عند الاتصال عبر قاعدة التوصيل (فريد للجهاز أو للبطاقة المدمجة).",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["SystemUnique", "IntegratedNic1", "Disabled"], displayOrder: 40);

        Add("wlanautosense", "إيقاف الواي فاي تلقائياً عند توصيل كابل الشبكة (Control WLAN Radio)",
            "يطفئ الواي فاي تلقائياً بمجرد توصيل كابل إيثرنت سلكي.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 45);

        Add("wwanautosense", "إيقاف الاتصال الخلوي تلقائياً عند اتصال الشبكة",
            "يطفئ اتصال WWAN الخلوي عند توفر شبكة سلكية أو لاسلكية.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 46);

        Add("wirelessswitchwlanctrl", "تحكم زر اللاسلكي في الواي فاي",
            "يحدد هل يتحكم زر/مفتاح اللاسلكي في تشغيل وإيقاف الواي فاي.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 50);

        Add("wirelessswitchbluetoothctrl", "تحكم زر اللاسلكي في البلوتوث",
            "يحدد هل يتحكم زر/مفتاح اللاسلكي في تشغيل وإيقاف البلوتوث.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 51);

        Add("wirelessswitchcellularctrl", "تحكم زر اللاسلكي في الاتصال الخلوي",
            "يحدد هل يتحكم زر/مفتاح اللاسلكي في بطاقة الاتصال الخلوي.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 52);

        Add("wirelessswitchgps", "تحكم زر اللاسلكي في GPS",
            "يحدد هل يتحكم زر/مفتاح اللاسلكي في وحدة تحديد الموقع GPS.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 53);

        Add("wirelessswitchchanges", "السماح بتغيير إعدادات زر اللاسلكي",
            "يسمح أو يمنع تعديل سلوك مفتاح اللاسلكي.",
            DellBiosCategory.WirelessAndNetwork, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 54);

        // ==================== 7. الأمان وكلمات المرور (SecurityAndPasswords) ====================
        Add("setuppwd", "كلمة مرور إعدادات البايوس (Admin / Setup Password)",
            "تحمي شاشة البايوس وتمنع أي تعديل على إعدادات البايوس بدونها.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير حساس جداً: إذا نسيت كلمة مرور البايوس فلن تتمكن من تعديل إعدادات البايوس لاحقاً إلا عبر دعم Dell الرسمي. احفظها في مكان آمن تماماً.",
            valueKind: DellBiosValueKind.Password, isReversible: false, displayOrder: 10);

        Add("syspwd", "كلمة مرور تشغيل النظام (System Password)",
            "تطلب إدخال كلمة المرور فور تشغيل الجهاز قبل إقلاع ويندوز.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير حساس جداً: نسيان كلمة مرور النظام يمنع تشغيل الجهاز تماماً. احتفظ بها في مكان آمن.",
            valueKind: DellBiosValueKind.Password, isReversible: false, displayOrder: 15);

        Add("hddpwd", "كلمة مرور القرص الصلب الداخلي (Internal HDD Password)",
            "تقفل القرص الصلب الداخلي بكلمة مرور على مستوى العتاد لحماية البيانات.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير بالغ الخطورة: نسيان كلمة مرور القرص الصلب قد يجعل القرص غير قابل للقراءة نهائياً حتى لو نُقل لجهاز آخر!",
            valueKind: DellBiosValueKind.Password, isReversible: false, displayOrder: 20);

        Add("secureboot", "الإقلاع الآمن (Secure Boot)",
            "يتحقق من التوقيع الرقمي لنظام التشغيل عند الإقلاع لحماية الجهاز من برمجيات الإقلاع الخبيثة (مطلوب لويندوز 11).",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تنبيه: تغيير Secure Boot قد يطلب مفتاح استرداد BitLocker إذا كان التشفير مفعّلاً على القرص.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 25);

        Add("tpmsecurity", "شريحة الأمان TPM (TPM 2.0 Security)",
            "يفعّل شريحة الأمان المطلوبة لويندوز 11 وBitLocker وWindows Hello.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير: تعطيل TPM قد يمنع فتح الأقراص المشفرة بـ BitLocker أو تعطيل تسجيل الدخول بـ PIN.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 30);

        Add("tpmactivation", "تفعيل عمل شريحة TPM (TPM Activation)",
            "يجعل شريحة TPM نشطة وجاهزة للاستخدام من قِبل نظام التشغيل.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            commonValues: ["Enabled", "Disabled"], displayOrder: 31);

        Add("sha256", "خوارزمية التشفير SHA-256 لشريحة TPM",
            "يفعّل بنك التشفير الحديث SHA-256 داخل شريحة TPM (موصى به).",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 32);

        Add("tpmppipo", "السماح لأوامر نظام التشغيل بتفعيل TPM (PPI Bypass for Enable)",
            "يسمح لنظام التشغيل بتفعيل TPM دون طلب تأكيد يدوي على شاشة الإقلاع.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 33);

        Add("tpmppidpo", "السماح لأوامر نظام التشغيل بتعطيل TPM (PPI Bypass for Disable)",
            "يسمح لنظام التشغيل بتعطيل TPM دون طلب تأكيد يدوي على شاشة الإقلاع.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 34);

        Add("tpmppiclearoverride", "السماح لأوامر نظام التشغيل بمسح TPM (PPI Bypass for Clear)",
            "يسمح بمسح مفاتيح TPM دون تأكيد يدوي عند الإقلاع.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            "تحذير: مسح TPM يحذف مفاتيح BitLocker وWindows Hello.",
            commonValues: ["Enabled", "Disabled"], displayOrder: 35);

        Add("uefibootpathsecurity", "حماية مسار إقلاع UEFI بكلمة المرور",
            "يطلب كلمة مرور المدير عند محاولة الإقلاع من مسار UEFI خارجي (مثل فلاشة USB).",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["Always", "Never", "AlwaysExceptInternalHdd"], displayOrder: 40);

        Add("adminsetuplockout", "قفل الدخول لشاشة البايوس لغير المدير (Admin Setup Lockout)",
            "يمنع فتح شاشة البايوس نهائياً بدون كلمة مرور المدير.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            commonValues: ["Enabled", "Disabled"], displayOrder: 45);

        Add("masterpasswordlockout", "تعطيل كلمة المرور الرئيسية (Master Password Lockout)",
            "يعطّل دعم كلمة المرور الرئيسية للاسترداد (Master Password).",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            commonValues: ["Enabled", "Disabled"], displayOrder: 46);

        Add("passwordlock", "قفل تعديل كلمات المرور (Password Configuration Lock)",
            "يمنع تغيير كلمة مرور النظام والقرص الصلب دون كلمة مرور المدير.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 47);

        Add("passwordbypass", "تجاوز كلمة مرور النظام عند إعادة التشغيل (Password Bypass)",
            "يسمح بتجاوز طلب كلمة مرور النظام عند إعادة التشغيل من داخل ويندوز.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Normal,
            commonValues: ["Disabled", "RebootBypass"], displayOrder: 48);

        Add("strongpassword", "فرض كلمة مرور قوية في البايوس (Strong Password)",
            "يشترط أن تحتوي كلمات مرور البايوس على أحرف كبيرة وصغيرة وأرقام.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 49);

        Add("cpuxdsupport", "حماية تنفيذ الذاكرة للمعالج (CPU XD Support)",
            "يمنع تنفيذ الشيفرات الخبيثة في مناطق البيانات بالذاكرة (يوصى بإبقائه مفعّلاً دائماً).",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 55);

        Add("smmsecuritymitigation", "حماية وضع إدارة النظام (SMM Security Mitigation)",
            "يوفر حماية إضافية على مستوى المعالج ضد هجمات النظام منخفض المستوى.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 56);

        Add("softguarden", "حماية Intel SGX (Software Guard Extensions)",
            "يفعّل مناطق التنفيذ المعزولة في معالجات Intel لحماية البيانات الحساسة.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Normal,
            commonValues: ["Disabled", "Enabled", "SoftControlled"], displayOrder: 57);

        Add("enclavesize", "حجم ذاكرة Intel SGX المحمية (SGX Enclave Size)",
            "يحدد حجم الذاكرة المخصصة لمناطق Intel SGX المعزولة.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Normal,
            commonValues: ["32MB", "64MB", "128MB"], displayOrder: 58);

        Add("trustexecution", "تقنية التنفيذ الموثوق (Intel Trusted Execution / TXT)",
            "توفر بيئة إقلاع موثوقة على مستوى العتاد للأجهزة المؤسسية.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 59);

        Add("sfuenabled", "تحديثات البرنامج الثابت الموقّعة (Signed Firmware Update)",
            "يتحقق من التوقيع الرقمي لأي تحديث بايوس قبل تثبيته لحماية الجهاز.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.High,
            commonValues: ["Yes", "No"], displayOrder: 65);

        Add("capsulefirmwareupdate", "تحديث البايوس عبر Windows Update (UEFI Capsule Firmware Updates)",
            "يسمح بتثبيت تحديثات البايوس الرسمية تلقائياً عبر تحديثات ويندوز.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 66);

        Add("allowbiosdowngrade", "السماح بالرجوع لإصدار بايوس أقدم (BIOS Downgrade)",
            "يسمح أو يمنع تثبيت نسخة بايوس أقدم من النسخة المثبتة حالياً.",
            DellBiosCategory.SecurityAndPasswords, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 67);

        // ==================== 8. الصيانة والإعدادات المتقدمة (AdvancedAndOther) ====================
        Add("biosrcvrfrmhdd", "استعادة البايوس من القرص الصلب (BIOS Recovery from Hard Drive)",
            "يسمح باستعادة البايوس تلقائياً من نسخة احتياطية على القرص في حال تلفه.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 10);

        Add("biosautorcvr", "الاستعادة التلقائية للبايوس (BIOS Auto-Recovery)",
            "يُصلح البايوس تلقائياً عند اكتشاف تلف في الملف الأساسي أثناء الإقلاع.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 15);

        Add("biosintegritycheck", "فحص سلامة البايوس دائماً (Always Perform Integrity Check)",
            "يجري فحصاً إضافياً لسلامة البايوس عند كل تشغيل.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 20);

        Add("bioslogclear", "سجل أحداث البايوس (BIOS Event Log)",
            "إبقاء سجل أحداث البايوس أو مسحه عند إعادة التشغيل القادمة.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            commonValues: ["Keep", "Clear"], displayOrder: 30);

        Add("thermallogclear", "سجل الأحداث الحرارية (Thermal Event Log)",
            "إبقاء سجل أحداث الحرارة أو مسحه.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            commonValues: ["Keep", "Clear"], displayOrder: 31);

        Add("powerlogclear", "سجل أحداث الطاقة (Power Event Log)",
            "إبقاء سجل أحداث الطاقة أو مسحه.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            commonValues: ["Keep", "Clear"], displayOrder: 32);

        Add("watchdogtimer", "مؤقت المراقبة (OS Watchdog Timer)",
            "يعيد تشغيل الجهاز تلقائياً إذا تجمد نظام التشغيل لفترة طويلة.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            commonValues: ["Enabled", "Disabled"], displayOrder: 40);

        Add("usbprovision", "تهيئة Intel AMT عبر USB (USB Provisioning)",
            "يسمح بتهيئة إعدادات الإدارة المؤسسية عبر ذاكرة USB.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Medium,
            commonValues: ["Enabled", "Disabled"], displayOrder: 45);

        Add("asset", "رقم الأصول (Asset Tag)",
            "معرّف نصي اختياري يُسجل في البايوس لتتبع الجهاز في الشركات أو الاستخدام الشخصي.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            requiresRestart: false, valueKind: DellBiosValueKind.FreeText, displayOrder: 80);

        Add("propowntag", "وسم الملكية (Ownership Tag)",
            "نص قصير اختياري يظهر على شاشة الإقلاع لتعريف مالك الجهاز.",
            DellBiosCategory.AdvancedAndOther, DellBiosRiskLevel.Normal,
            requiresRestart: false, valueKind: DellBiosValueKind.FreeText, displayOrder: 81);
    }
}
