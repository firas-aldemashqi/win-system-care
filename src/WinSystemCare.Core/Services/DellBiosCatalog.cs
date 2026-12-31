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
        ["deployedmode"] = "الوضع المفعّل (Deployed)",
        ["auditmode"] = "وضع التدقيق (Audit)",
        ["sha1"] = "SHA-1",
        ["sha256"] = "SHA-256 (موصى به)",
        ["always_except_internal_hdd"] = "دائماً باستثناء القرص الداخلي",
        ["alwaysexceptinternalhdd"] = "دائماً باستثناء القرص الداخلي",
        ["alwaysexceptinternalhddandpxe"] = "دائماً باستثناء القرص الداخلي وPXE"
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
    }

    public static IReadOnlyDictionary<string, DellBiosOptionMetadata> AllEntries => Entries;

    public static DellBiosOptionMetadata? Find(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        return Entries.TryGetValue(token.Trim(), out var meta) ? meta : null;
    }

    public static string GetCategoryTitleAr(DellBiosCategory category) => category switch
    {
        DellBiosCategory.PowerAndBattery => "الطاقة والبطارية",
        DellBiosCategory.ThermalAndPerformance => "التبريد والأداء والمعالج",
        DellBiosCategory.SystemAndPorts => "النظام والمنافذ والتخزين",
        DellBiosCategory.WirelessAndNetwork => "الشبكة والاتصال اللاسلكي",
        DellBiosCategory.KeyboardDisplayAndPost => "لوحة المفاتيح والشاشة وسلوك الإقلاع",
        DellBiosCategory.SecurityAndPasswords => "الأمان وكلمات المرور",
        _ => "خيارات متقدمة وأخرى"
    };

    public static string GetCategoryDescriptionAr(DellBiosCategory category) => category switch
    {
        DellBiosCategory.PowerAndBattery => "أوضاع شحن البطارية، الشحن السريع، التشغيل عند الكهرباء، فتح الغطاء، والجدولة التلقائية",
        DellBiosCategory.ThermalAndPerformance => "وضع التبريد والمراوح، التيربو، المعالج، المحاكاة الافتراضية، وكرت الشاشة",
        DellBiosCategory.SystemAndPorts => "وضع الأقراص SATA/RAID/AHCI، منافذ USB وThunderbolt، الصوت، الكاميرا، وقارئ البطاقات",
        DellBiosCategory.WirelessAndNetwork => "الواي فاي، البلوتوث، بطاقة الشبكة، التشغيل عبر الشبكة، والتحويل التلقائي",
        DellBiosCategory.KeyboardDisplayAndPost => "إضاءة لوحة المفاتيح، زر Fn، قفل الأرقام، سرعة الإقلاع، والتحذيرات عند التشغيل",
        DellBiosCategory.SecurityAndPasswords => "Secure Boot، شريحة TPM، كلمات مرور البايوس والنظام، الحماية، والتحديثات",
        _ => "خيارات إضافية ونادرة مدعومة في بايوس جهازك ومعلومات عامة"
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

        if (meta != null && meta.ValueLabelsAr.TryGetValue(trimmed, out var specificLabel))
            return $"{specificLabel} ({trimmed})";

        if (UniversalValueLabelsAr.TryGetValue(trimmed, out var universalLabel))
            return $"{universalLabel} ({trimmed})";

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
        bool isReversible = true)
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
            IsReversible = isReversible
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
}
