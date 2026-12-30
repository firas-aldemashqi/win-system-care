using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Safety;

/// <summary>
/// سياسة الأمان المركزية (حد الأمان) لحماية نواة ويندوز، قارئ الشاشة NVDA، خدمات الصوت، والمكونات الأساسية.
/// </summary>
public static class SafetyPolicy
{
    // عمليات قارئات الشاشة وإمكانية الوصول - محمية بشكل مطلق
    private static readonly HashSet<string> ScreenReaderProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "nvda",
        "nvda_slave",
        "nvda_uiaccess",
        "nvda_eoaproxy",
        "narrator",
        "jfw",
        "jhookldr",
        "magnify",
        "osk",
        "sapisvr",
        "speechruntime",
        "audiodg"
    };

    // عمليات نواة ويندوز والنظام الحرجة - محمية بشكل مطلق
    private static readonly HashSet<string> CriticalSystemProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "idle",
        "system",
        "registry",
        "memory compression",
        "secure system",
        "smss",
        "csrss",
        "wininit",
        "winlogon",
        "services",
        "lsass",
        "lsaiso",
        "svchost",
        "dwm",
        "fontdrvhost",
        "sihost",
        "ctfmon",
        "conhost",
        "wudfhost",
        "ntoskrnl",
        "msmpeng",
        "nissrv",
        "securityhealthservice",
        "securityhealthsystray",
        "smartscreen",
        "taskhostw",
        "runtimebroker",
        "dllhost",
        "startmenuexperiencehost",
        "shellexperiencehost",
        "searchhost",
        "textinputhost",
        "winmgmt",
        "vds",
        "dashost",
        "wlanext",
        "applicationframehost",
        "winsystemcare"
    };

    // عمليات مساعدة يتطلب إيقافها تحذيراً وتأكيداً صريحاً
    private static readonly Dictionary<string, string> CautionProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["explorer"] = "إغلاق مستكشف ويندوز سيؤدي لاختفاء سطح المكتب وشريط المهام مؤقتاً حتى إعادة تشغيله.",
        ["spoolsv"] = "إيقاف خدمة التخزين المؤقت للطباعة سيوقف عمل الطابعات مؤقتاً.",
        ["searchindexer"] = "إيقاف فهرس البحث قد يبطئ البحث في الملفات مؤقتاً حتى يعود للعمل.",
        ["onedrive"] = "إغلاق OneDrive سيوقف مزامنة الملفات السحابية مؤقتاً.",
        ["msiexec"] = "توجد عملية تثبيت أو إزالة برامج قيد التشغيل؛ إيقافها قد يترك التثبيت غير مكتمل.",
        ["tiworker"] = "عملية تحديث مكونات ويندوز تعمل حالياً؛ إيقافها قد يعطل تثبيت تحديث جارٍ.",
        ["trustedinstaller"] = "مثبّت مكونات ويندوز يعمل حالياً؛ لا يُنصح بإيقافه أثناء التحديثات.",
        ["taskmgr"] = "هذا هو مدير المهام في ويندوز.",
        ["powershell"] = "طرفية PowerShell مفتوحة حالياً؛ قد تفقد أمراً قيد التنفيذ عند إغلاقها.",
        ["pwsh"] = "طرفية PowerShell مفتوحة حالياً؛ قد تفقد أمراً قيد التنفيذ عند إغلاقها.",
        ["cmd"] = "موجّه الأوامر مفتوح حالياً؛ قد تفقد أمراً قيد التنفيذ عند إغلاقها."
    };

    // أنماط حزم AppX الأساسية المحمية بشكل مطلق
    private static readonly string[] ProtectedAppPatterns =
    [
        "Windows.ImmersiveControlPanel",
        "Windows.CBSPreview",
        "Microsoft.Windows.SecHealthUI",
        "Microsoft.SecHealthUI",
        "Microsoft.Windows.ShellExperienceHost",
        "Microsoft.Windows.StartMenuExperienceHost",
        "Microsoft.Windows.Search",
        "Microsoft.Windows.CloudExperienceHost",
        "Microsoft.Windows.OOBENetwork",
        "Microsoft.Windows.AssignedAccessLockApp",
        "Microsoft.LockApp",
        "Microsoft.AAD.BrokerPlugin",
        "Microsoft.AccountsControl",
        "Microsoft.AsyncTextService",
        "Microsoft.CredDialogHost",
        "Microsoft.ECApp",
        "Microsoft.BioEnrollment",
        "Microsoft.Win32WebViewHost",
        "Microsoft.Windows.NarratorQuickStart",
        "Microsoft.Windows.Apprep.ChxApp",
        "Microsoft.Windows.CapturePicker",
        "Microsoft.Windows.PinningConfirmationDialog",
        "Microsoft.Windows.XGpuEjectDialog",
        "Microsoft.DesktopAppInstaller",
        "Microsoft.VCLibs",
        "Microsoft.UI.Xaml",
        "Microsoft.NET.Native",
        "Microsoft.WindowsAppRuntime",
        "Microsoft.Services.Store.Engagement",
        "MicrosoftWindows.Client",
        "MicrosoftWindows.UndockedDevKit",
        "NcsiUwpApp",
        "Windows.PrintDialog",
        "WebView",
        "Narrator",
        "Accessibility",
        "1527c705-839a-4832-9118-54d4Bd6a0c89",
        "c5e2524a-ea46-4f67-841f-6a9465d9d515",
        "E2A4F912-2574-4A75-9BB0-0D023378592B",
        "F46D4000-FD22-4DB4-AC8E-4E1DDDE828FE"
    ];

    // تطبيقات يتطلب حذفها تحذيراً واضحاً
    private static readonly Dictionary<string, (string NameAr, string WarningAr)> CautionApps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Microsoft.WindowsStore"] = ("متجر مايكروسوفت", "حذف متجر مايكروسوفت سيمنعك من تثبيت أو تحديث تطبيقات المتجر لاحقاً بسهولة."),
        ["Microsoft.WindowsCalculator"] = ("الحاسبة", "تطبيق الحاسبة الافتراضي في ويندوز؛ يمكنك استعادته لاحقاً من المتجر."),
        ["Microsoft.Windows.Photos"] = ("تطبيق الصور", "العارض الافتراضي للصور في ويندوز؛ ستحتاج بديلاً لفتح الصور إذا حذفته."),
        ["Microsoft.WindowsNotepad"] = ("المفكرة", "محرر النصوص الافتراضي في ويندوز (Notepad)."),
        ["Microsoft.WindowsCamera"] = ("الكاميرا", "تطبيق الكاميرا المدمج في ويندوز."),
        ["Microsoft.ScreenSketch"] = ("أداة القص والتقاط الشاشة", "الأداة الافتراضية لالتقاط صور الشاشة في ويندوز."),
        ["Microsoft.Paint"] = ("الرسام", "تطبيق الرسام الافتراضي في ويندوز."),
        ["Microsoft.WindowsSoundRecorder"] = ("مسجل الصوت", "تطبيق تسجيل الصوت المدمج في ويندوز."),
        ["Microsoft.WindowsAlarms"] = ("الساعة والمنبهات", "تطبيق الساعة والمنبه والمؤقت في ويندوز."),
        ["Microsoft.WindowsTerminal"] = ("الطرفية (Windows Terminal)", "الطرفية الحديثة لتشغيل الأوامر في ويندوز."),
        ["Microsoft.YourPhone"] = ("رابط الهاتف (Phone Link)", "تطبيق ربط الهاتف الذكي بالكمبيوتر."),
        ["Microsoft.XboxIdentityProvider"] = ("مزوّد هوية Xbox", "قد تحتاجه بعض الألعاب أو تطبيقات مايكروسوفت لتسجيل الدخول.")
    };

    // تطبيقات مرفقة آمنة للإزالة مع أسماء ووصف واضح بالعربية
    private static readonly Dictionary<string, (string NameAr, string DescAr)> KnownSafeBloatwareApps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Clipchamp.Clipchamp"] = ("محرر الفيديو Clipchamp", "تطبيق مونتاج فيديو مرفق مع ويندوز ويمكن إزالته بأمان."),
        ["Microsoft.BingNews"] = ("الأخبار (Bing News)", "تطبيق عرض الأخبار المرفق مع ويندوز."),
        ["Microsoft.BingWeather"] = ("الطقس (Bing Weather)", "تطبيق حالة الطقس المرفق مع ويندوز."),
        ["Microsoft.BingFinance"] = ("المال والأعمال", "تطبيق أخبار الأسواق والعملات."),
        ["Microsoft.BingSports"] = ("الرياضة", "تطبيق الأخبار الرياضية."),
        ["Microsoft.BingSearch"] = ("ملحق بحث Bing", "تطبيق بحث إضافي لـ Bing."),
        ["Microsoft.GamingApp"] = ("تطبيق Xbox للألعاب", "تطبيق Xbox الرئيسي للألعاب (آمن للحذف إذا لم تستخدم ألعاب Xbox)."),
        ["Microsoft.XboxApp"] = ("تطبيق Xbox القديم", "تطبيق Xbox المرفق مع ويندوز."),
        ["Microsoft.XboxGameOverlay"] = ("طبقة ألعاب Xbox", "واجهة عرض فوق الألعاب أثناء اللعب."),
        ["Microsoft.XboxGamingOverlay"] = ("شريط ألعاب Xbox (Game Bar)", "شريط تسجيل ولقطات الألعاب المرفق مع ويندوز."),
        ["Microsoft.XboxSpeechToTextOverlay"] = ("تحويل الكلام لنص في Xbox", "ميزة خاصة بألعاب Xbox فقط ولا تؤثر على NVDA."),
        ["Microsoft.Xbox.TCUI"] = ("واجهة مجتمع Xbox", "مكوّن إضافي خاص بمجتمع ألعاب Xbox."),
        ["Microsoft.MicrosoftSolitaireCollection"] = ("ألعاب سوليتير", "مجموعة ألعاب الورق المرفقة مع ويندوز."),
        ["Microsoft.GetHelp"] = ("الحصول على مساعدة (Get Help)", "تطبيق الدعم التفاعلي من مايكروسوفت."),
        ["Microsoft.Getstarted"] = ("تلميحات البداية (Tips)", "تطبيق النصائح الإرشادية لويندوز."),
        ["Microsoft.MicrosoftOfficeHub"] = ("تطبيق Microsoft 365 Hub", "اختصار وترويج لحزمة Microsoft 365 (لا يحذف برامج Office المثبتة)."),
        ["Microsoft.Microsoft3DViewer"] = ("عارض ثلاثي الأبعاد", "تطبيق عرض المجسمات ثلاثية الأبعاد."),
        ["Microsoft.MixedReality.Portal"] = ("بوابة الواقع المختلط", "تطبيق خاص بنظارات الواقع المختلط."),
        ["Microsoft.People"] = ("الأشخاص (People)", "تطبيق جهات الاتصال المرفق."),
        ["Microsoft.SkypeApp"] = ("سكايب (Skype)", "تطبيق المحادثات سكايب المرفق."),
        ["Microsoft.Todos"] = ("قائمة المهام (Microsoft To Do)", "تطبيق إدارة المهام من مايكروسوفت."),
        ["Microsoft.WindowsFeedbackHub"] = ("مركز الملاحظات (Feedback Hub)", "تطبيق إرسال الملاحظات لمايكروسوفت."),
        ["Microsoft.WindowsMaps"] = ("الخرائط (Windows Maps)", "تطبيق الخرائط المرفق مع ويندوز."),
        ["Microsoft.ZuneMusic"] = ("مشغل الوسائط (Media Player / Groove)", "تطبيق تشغيل الصوتيات المرفق."),
        ["Microsoft.ZuneVideo"] = ("الأفلام والتلفزيون", "تطبيق تشغيل الفيديو المرفق."),
        ["Microsoft.549981C3F5F10"] = ("كورتانا (Cortana)", "المساعد الصوتي القديم كورتانا."),
        ["Microsoft.PowerAutomateDesktop"] = ("Power Automate Desktop", "تطبيق الأتمتة المكتبية من مايكروسوفت."),
        ["Microsoft.OutlookForWindows"] = ("تطبيق Outlook الجديد", "تطبيق البريد الجديد المرفق مع ويندوز."),
        ["MicrosoftCorporationII.QuickAssist"] = ("المساعدة السريعة (Quick Assist)", "تطبيق الدعم عن بُعد المرفق."),
        ["MicrosoftTeams"] = ("تطبيق الدردشة Teams", "تطبيق Microsoft Teams المرفق مع ويندوز."),
        ["MSTeams"] = ("تطبيق Microsoft Teams", "تطبيق المحادثات Teams المرفق."),
        ["Microsoft.Copilot"] = ("تطبيق Copilot", "تطبيق المساعد الذكي Copilot المرفق.")
    };

    // خدمات ويندوز الحرجة (بما فيها الصوت والمجدول والشبكة والأمان) - محمية بشكل مطلق
    private static readonly HashSet<string> ProtectedServices = new(StringComparer.OrdinalIgnoreCase)
    {
        // خدمات الصوت وإمكانية الوصول - حماية مطلقة لضمان عمل NVDA والصوت دائماً
        "Audiosrv",
        "AudioEndpointBuilder",
        "MMCSS",
        "TextInputManagementService",

        // خدمات نواة ويندوز الأساسية
        "RpcSs",
        "RpcEptMapper",
        "DcomLaunch",
        "LSM",
        "SamSs",
        "ProfSvc",
        "EventLog",
        "PlugPlay",
        "Power",
        "BrokerInfrastructure",
        "CoreMessagingRegistrar",
        "CryptSvc",
        "BFE",
        "MpsSvc",
        "WinDefend",
        "SecurityHealthService",
        "Sense",
        "WdNisSvc",
        "Schedule",
        "SystemEventsBroker",
        "TimeBrokerSvc",
        "UserManager",
        "VaultSvc",
        "Winmgmt",
        "TrustedInstaller",
        "StateRepository",
        "AppXSvc",
        "Appinfo",
        "gpsvc",
        "SENS",
        "EventSystem",
        "FontCache",
        "KeyIso",
        "Netlogon",
        "ShellHWDetection",

        // خدمات الشبكة والإنترنت الأساسية
        "Dhcp",
        "Dnscache",
        "nsi",
        "netprofm",
        "NlaSvc",
        "Wcmsvc",
        "WlanSvc",
        "LanmanWorkstation",
        "LanmanServer",

        // خدمات التحديثات والإشعارات والسمات (حماية للتحديثات وإمكانية الوصول)
        "BITS",
        "WpnService",
        "Themes"
    };

    // خدمات نظام مهمة ليست في قائمة الخدمات الاختيارية المقترحة، لكن عند عرض جميع الخدمات تحصل على تحذير صريح بما سيتوقف
    private static readonly Dictionary<string, (string DescAr, string WarningAr)> CautionSystemServices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["iphlpsvc"] = (
            "خدمة مساعد IP (IP Helper) لاتصالات IPv6 والأنفاق الشبكية.",
            "تعطيل خدمة iphlpsvc سيوقف تقنيات اتصال IPv6 (مثل 6to4 وISATAP وTeredo) وقد يعطّل بعض اتصالات VPN وشبكات الألعاب."),
        ["TermService"] = (
            "خدمة سطح المكتب البعيد (Remote Desktop Services).",
            "تعطيل خدمة TermService سيوقف الاتصال بسطح المكتب البعيد (RDP) وميزات الجلسات البعيدة."),
        ["NcaSvc"] = (
            "خدمة مساعد اتصال الشبكة (Network Connectivity Assistant).",
            "تعطيل خدمة NcaSvc سيوقف مساعد حالة الاتصال لميزات DirectAccess وبعض الشبكات المؤسسية."),
        ["CDPSvc"] = (
            "خدمة منصة الأجهزة المتصلة (Connected Devices Platform).",
            "تعطيل خدمة CDPSvc سيوقف سجل الحافظة المتزامن والمشاركة القريبة وربط الهاتف (Phone Link) والتزامن بين الأجهزة.")
    };

    // خدمات اختيارية معروفة وآمنة للتعطيل أو التحويل إلى يدوي
    private static readonly Dictionary<string, (string DescAr, SafetyLevel Level, string? WarningAr)> KnownOptionalServices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DiagTrack"] = ("خدمة جمع بيانات التشخيص والتتبع وإرسالها لمايكروسوفت (Telemetry).", SafetyLevel.Safe, null),
        ["dmwappushservice"] = ("خدمة توجيه رسائل الدفع والقياس عن بُعد.", SafetyLevel.Safe, null),
        ["Fax"] = ("خدمة إرسال واستقبال الفاكس عبر الكمبيوتر.", SafetyLevel.Safe, null),
        ["MapsBroker"] = ("خدمة إدارة الخرائط المحمّلة دون اتصال.", SafetyLevel.Safe, null),
        ["RetailDemo"] = ("خدمة وضع العرض الترويجي للأجهزة في المتاجر.", SafetyLevel.Safe, null),
        ["XblAuthManager"] = ("خدمة إدارة مصادقة حسابات Xbox Live.", SafetyLevel.Safe, null),
        ["XblGameSave"] = ("خدمة حفظ تقدم ألعاب Xbox سحابياً.", SafetyLevel.Safe, null),
        ["XboxGipSvc"] = ("خدمة ملحقات وأذرع التحكم الخاصة بـ Xbox.", SafetyLevel.Safe, null),
        ["XboxNetApiSvc"] = ("خدمة شبكات ألعاب Xbox Live.", SafetyLevel.Safe, null),
        ["RemoteRegistry"] = ("تسمح بتعديل سجل النظام عن بُعد (تعطيلها يزيد الأمان).", SafetyLevel.Safe, null),
        ["WerSvc"] = ("خدمة إرسال تقارير أخطاء ويندوز عند تعطل البرامج.", SafetyLevel.Safe, null),
        ["WpcMonSvc"] = ("خدمة الرقابة الأبوية من مايكروسوفت.", SafetyLevel.Safe, null),
        ["SysMain"] = ("خدمة التحميل المسبق للتطبيقات (Superfetch)؛ قد يقلل تعطيلها استهلاك القرص والرام لكنه قد يبطئ فتح بعض البرامج قليلاً.", SafetyLevel.Caution, "تعطيل SysMain آمن للنظام لكنه يوقف التحميل المسبق للبرامج التي تستخدمها بكثرة."),
        ["Spooler"] = ("خدمة الطباعة (Print Spooler)؛ يمكن تعطيلها إذا لم تكن تستخدم أي طابعة.", SafetyLevel.Caution, "تعطيل هذه الخدمة سيوقف الطباعة (بما في ذلك الطباعة إلى PDF) حتى إعادة تفعيلها."),
        ["WSearch"] = ("خدمة فهرسة البحث في ويندوز؛ تعطيلها يقلل استهلاك القرص لكنه يبطئ البحث في الملفات.", SafetyLevel.Caution, "تعطيل فهرسة البحث سيجعل البحث داخل مجلدات ويندوز أبطأ."),
        ["bthserv"] = ("خدمة البلوتوث؛ يمكن تعطيلها إذا لم تستخدم أجهزة بلوتوث.", SafetyLevel.Caution, "تعطيل خدمة البلوتوث سيوقف سماعات ولوحات مفاتيح البلوتوث فوراً."),
        ["wuauserv"] = ("خدمة تحديثات ويندوز (Windows Update).", SafetyLevel.Caution, "تعطيل تحديثات ويندوز يوقف التحديثات الأمنية؛ يُفضّل تحويلها إلى (يدوي) بدلاً من تعطيلها بالكامل.")
    };

    public static SafetyDecision EvaluateProcess(string processName, int processId, IEnumerable<string>? userWhitelist = null)
    {
        var normalized = NormalizeProcessName(processName);

        if (processId <= 4)
        {
            return SafetyDecision.Protected("عملية نواة أساسية لنظام ويندوز.");
        }

        if (processId == Environment.ProcessId || normalized.Equals("winsystemcare", StringComparison.OrdinalIgnoreCase))
        {
            return SafetyDecision.Protected("عملية أداة صيانة النظام نفسها.");
        }

        if (ScreenReaderProcesses.Contains(normalized))
        {
            return SafetyDecision.Protected("عملية قارئ الشاشة أو نظام الصوت — محمية تلقائياً لضمان استمرار النطق والصوت.");
        }

        if (CriticalSystemProcesses.Contains(normalized))
        {
            return SafetyDecision.Protected("عملية أساسية لنظام ويندوز؛ إيقافها قد يسبب تعليق الجهاز أو الشاشة الزرقاء.");
        }

        if (userWhitelist != null && userWhitelist.Any(w => NormalizeProcessName(w).Equals(normalized, StringComparison.OrdinalIgnoreCase)))
        {
            return SafetyDecision.Protected("عملية مضافة في قائمة الاستثناءات الخاصة بك.");
        }

        if (CautionProcesses.TryGetValue(normalized, out var warning))
        {
            return SafetyDecision.Caution("عملية مساعدة للنظام تتطلب حذراً.", warning);
        }

        return SafetyDecision.Safe("تطبيق مستخدم عادي يمكن تقليص ذاكرته أو إغلاقه بأمان.");
    }

    public static SafetyDecision EvaluateAppPackage(string packageName, out string displayNameAr, out string descriptionAr)
    {
        if (string.IsNullOrWhiteSpace(packageName))
        {
            displayNameAr = "حزمة غير معروفة";
            descriptionAr = string.Empty;
            return SafetyDecision.Protected("اسم حزمة غير صالح.");
        }

        if (ProtectedAppPatterns.Any(p => packageName.Contains(p, StringComparison.OrdinalIgnoreCase)))
        {
            displayNameAr = packageName;
            descriptionAr = "مكوّن أساسي لنظام ويندوز أو حزمة تشغيل تعتمد عليها تطبيقات النظام.";
            return SafetyDecision.Protected("مكوّن أساسي لنظام ويندوز أو إمكانية الوصول ومقفل ضد الحذف.");
        }

        if (KnownSafeBloatwareApps.TryGetValue(packageName, out var safeInfo))
        {
            displayNameAr = safeInfo.NameAr;
            descriptionAr = safeInfo.DescAr;
            return SafetyDecision.Safe("تطبيق مرفق غير أساسي ويمكن إزالته بأمان.");
        }

        if (CautionApps.TryGetValue(packageName, out var cautionInfo))
        {
            displayNameAr = cautionInfo.NameAr;
            descriptionAr = cautionInfo.WarningAr;
            return SafetyDecision.Caution("تطبيق مدمج قد تحتاجه لاحقاً.", cautionInfo.WarningAr);
        }

        // أي تطبيق غير مصنف صراحةً يُعامل بحذر لحماية المستخدم
        displayNameAr = CleanFallbackAppName(packageName);
        descriptionAr = "تطبيق مثبت في النظام أو من متجر مايكروسوفت؛ تحقق من وظيفته قبل حذفه.";
        return SafetyDecision.Caution(
            "تطبيق غير مدرج في قائمة التطبيقات الثانوية المعروفة.",
            $"التطبيق ({displayNameAr}) غير مصنف كتطبيق ثانوي معتاد. تأكد أنك لا تحتاجه قبل الحذف.");
    }

    public static bool HasCuratedAppName(string packageName)
    {
        return KnownSafeBloatwareApps.ContainsKey(packageName) || CautionApps.ContainsKey(packageName);
    }

    /// <summary>
    /// تنظيف اسم حزمة المتجر كحل أخير فقط إذا لم يتوفر الاسم الفعلي من StartApps أو AppxManifest،
    /// بإزالة بادئات الناشر الرقمية/الست عشرية مثل 5319275A.WhatsAppDesktop -> WhatsApp Desktop.
    /// </summary>
    public static string CleanFallbackAppName(string packageName)
    {
        if (string.IsNullOrWhiteSpace(packageName))
            return "تطبيق غير معروف";

        var cleaned = packageName.Trim();

        // إزالة بادئات مثل 5319275A. أو 22450PublisherName. أو 4DF9E0F8.
        int dotIndex = cleaned.IndexOf('.');
        if (dotIndex > 0 && dotIndex < cleaned.Length - 1)
        {
            var prefix = cleaned[..dotIndex];
            bool startsWithDigit = char.IsDigit(prefix[0]);
            bool isHexId = prefix.Length is >= 6 and <= 16 && prefix.All(c => Uri.IsHexDigit(c));
            bool isGenericMicrosoftPrefix =
                prefix.Equals("Microsoft", StringComparison.OrdinalIgnoreCase) ||
                prefix.Equals("MicrosoftCorporationII", StringComparison.OrdinalIgnoreCase) ||
                prefix.Equals("MicrosoftWindows", StringComparison.OrdinalIgnoreCase);

            if (startsWithDigit || isHexId || isGenericMicrosoftPrefix)
            {
                cleaned = cleaned[(dotIndex + 1)..];
            }
        }

        // إزالة أي بادئة رقمية ملتصقة في بداية الاسم المتبقي
        cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"^[0-9A-Fa-f]{6,}[._-]*", string.Empty);
        if (string.IsNullOrWhiteSpace(cleaned))
            cleaned = packageName.Trim();

        cleaned = cleaned.Replace('.', ' ').Replace('_', ' ');
        // فصل الكلمات المركبة CamelCase بشكل لطيف لقارئ الشاشة (مثل WhatsAppDesktop -> WhatsApp Desktop)
        cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"([a-z])([A-Z])", "$1 $2");
        cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\s+", " ").Trim();

        return string.IsNullOrWhiteSpace(cleaned) ? packageName.Trim() : cleaned;
    }

    public static SafetyDecision EvaluateWindowsService(string serviceName, out string descriptionAr)
    {
        if (string.IsNullOrWhiteSpace(serviceName))
        {
            descriptionAr = string.Empty;
            return SafetyDecision.Protected("اسم خدمة غير صالح.");
        }

        bool isPerUserPushNotification = serviceName.StartsWith("WpnUserService_", StringComparison.OrdinalIgnoreCase);
        if (ProtectedServices.Contains(serviceName) || isPerUserPushNotification)
        {
            if (serviceName.Equals("Audiosrv", StringComparison.OrdinalIgnoreCase) ||
                serviceName.Equals("AudioEndpointBuilder", StringComparison.OrdinalIgnoreCase))
            {
                descriptionAr = "خدمة الصوت الأساسية في ويندوز — محمية تلقائياً لضمان استمرار عمل قارئ الشاشة NVDA.";
            }
            else if (serviceName.Equals("BITS", StringComparison.OrdinalIgnoreCase))
            {
                descriptionAr = "خدمة النقل الذكي في الخلفية (BITS) — محمية لأن تعطيلها يوقف تنزيل تحديثات ويندوز وتطبيقات المتجر وتحديثات الحماية.";
            }
            else if (serviceName.Equals("WpnService", StringComparison.OrdinalIgnoreCase) || isPerUserPushNotification)
            {
                descriptionAr = "خدمة إشعارات ويندوز — محمية لأن تعطيلها يوقف إشعارات النظام والتطبيقات والتنبيهات المقروءة عبر NVDA.";
            }
            else if (serviceName.Equals("Themes", StringComparison.OrdinalIgnoreCase))
            {
                descriptionAr = "خدمة السمات في ويندوز (Themes) — محمية لأن تعطيلها يعطّل المظهر القياسي وأنماط التباين العالي لإمكانية الوصول.";
            }
            else
            {
                descriptionAr = "خدمة أساسية ضرورية لاستقرار ويندوز والشبكة والأمان.";
            }
            return SafetyDecision.Protected(descriptionAr);
        }

        var cautionLookupName = serviceName.StartsWith("CDPUserSvc_", StringComparison.OrdinalIgnoreCase)
            ? "CDPSvc"
            : serviceName;
        if (CautionSystemServices.TryGetValue(cautionLookupName, out var cautionSvc))
        {
            descriptionAr = cautionSvc.DescAr;
            return SafetyDecision.Caution("خدمة نظام مهمة — تعطيلها يوقف ميزة محددة.", cautionSvc.WarningAr);
        }

        if (KnownOptionalServices.TryGetValue(serviceName, out var info))
        {
            descriptionAr = info.DescAr;
            return info.Level == SafetyLevel.Safe
                ? SafetyDecision.Safe("خدمة اختيارية غير أساسية ويمكن تعطيلها أو تحويلها إلى يدوي بأمان.")
                : SafetyDecision.Caution("خدمة قد تؤثر على ميزة معينة.", info.WarningAr ?? info.DescAr);
        }

        // قاعدة أمان صارمة: أي خدمة غير معروفة تُصنّف "يتطلب حذراً" ولا تُصنّف "آمن" أبداً
        descriptionAr = "خدمة نظام أو برنامج مثبت؛ تأكد من عدم اعتماد برامجك عليها قبل تعديلها.";
        return SafetyDecision.Caution(
            "خدمة غير مدرجة ضمن القائمة الاختيارية المعروفة.",
            $"الخدمة ({serviceName}) غير مصنفة كخدمة اختيارية شائعة. سيُحفظ نسخ احتياطي لحالتها الأصلية قبل التعديل لتتمكن من استعادتها.");
    }

    public static IReadOnlyCollection<string> GetKnownOptionalServiceNames() => KnownOptionalServices.Keys;

    public static SafetyDecision EvaluateStartupItem(string name, string command)
    {
        var combined = $"{name} {command}";

        string[] protectedPatterns =
        [
            "nvda",
            "narrator",
            "jfw",
            "jaws",
            "securityhealth",
            "windowsdefender",
            "msmpeng",
            "realtek",
            "rtkaud",
            "ravcpl",
            "wavesmaxx",
            "dolby",
            "nahimic",
            "winsystemcare"
        ];

        if (protectedPatterns.Any(p => combined.Contains(p, StringComparison.OrdinalIgnoreCase)))
        {
            return SafetyDecision.Protected("عنصر بدء تشغيل مرتبط بقارئ الشاشة NVDA أو الأمان أو الصوت، ومقفل لحمايتك.");
        }

        string[] cautionPatterns =
        [
            "onedrive",
            "dropbox",
            "googledrive",
            "synaptics",
            "elan",
            "igfx",
            "nvbackend",
            "amd",
            "bluetooth"
        ];

        if (cautionPatterns.Any(p => combined.Contains(p, StringComparison.OrdinalIgnoreCase)))
        {
            return SafetyDecision.Caution(
                "برنامج مزامنة أو عتاد مساند.",
                $"تعطيل ({name}) من بدء التشغيل آمن للنظام لكنه سيوقف تشغيله تلقائياً عند الإقلاع حتى تفتحه يدوياً أو تعيد تفعيله.");
        }

        // قائمة معتمدة فقط للبرامج الثانوية المعروفة التي يمكن تعطيل بدء تشغيلها التلقائي بأمان
        string[] knownSafeStartupPatterns =
        [
            "spotify",
            "discord",
            "steam",
            "epicgameslauncher",
            "epicwebhelper",
            "telegram",
            "whatsapp",
            "viber",
            "skype",
            "zoom",
            "slack",
            "teams",
            "utorrent",
            "qbittorrent",
            "bittorrent",
            "idm",
            "internet download manager",
            "ccleaner",
            "adobeupdater",
            "adobearm",
            "adobecc",
            "acrotray",
            "creative cloud",
            "edgeupdate",
            "microsoftedgeautolaunch",
            "braveupdate",
            "chrome_updater",
            "opera",
            "vlc",
            "itunes",
            "ituneshelper",
            "gog galaxy",
            "ea desktop",
            "ubisoft",
            "battle.net",
            "riotclient",
            "obs64",
            "obs32",
            "clipchamp",
            "canva",
            "notion",
            "todoist",
            "winamp",
            "foobar2000",
            "potplayer"
        ];

        if (knownSafeStartupPatterns.Any(p => combined.Contains(p, StringComparison.OrdinalIgnoreCase)))
        {
            return SafetyDecision.Safe("برنامج بدء تشغيل اختياري معروف يمكن تعطيله بأمان لتسريع الإقلاع وتوفير الرام، مع إمكانية إعادة تفعيله لاحقاً.");
        }

        // قاعدة أمان صارمة مثل الخدمات: أي عنصر بدء تشغيل غير معروف يُعامل بحذر ولا يُصنّف «آمن»
        return SafetyDecision.Caution(
            "عنصر بدء تشغيل غير معروف في القائمة المعتمدة.",
            $"عنصر بدء التشغيل ({name}) غير مدرج ضمن البرامج الثانوية المعروفة. قد يكون مرتبطاً ببرنامج حماية أو تعريف عتاد أو أداة وصول؛ تأكد من وظيفته قبل تعطيله (سيُحفظ نسخ احتياطي لإعادة تفعيله لاحقاً).");
    }

    public static SafetyDecision EvaluateWin32Program(string displayName, string publisher)
    {
        var combined = $"{displayName} {publisher}";

        string[] protectedPatterns =
        [
            "nvda",
            "nonvisual desktop access",
            "jaws",
            "microsoft visual c++",
            "windows desktop runtime",
            "microsoft .net runtime",
            "microsoft edge webview2",
            "realtek high definition audio",
            "realtek audio",
            "windows security",
            "win system care",
            "أداة صيانة النظام"
        ];

        if (protectedPatterns.Any(p => combined.Contains(p, StringComparison.OrdinalIgnoreCase)))
        {
            return SafetyDecision.Protected("برنامج أساسي لقارئ الشاشة أو الصوت أو مكتبات تشغيل البرامج، ومقفل لحماية جهازك.");
        }

        string[] cautionPatterns =
        [
            "driver",
            "chipset",
            "graphics",
            "nvidia",
            "amd software",
            "intel",
            "antivirus",
            "security",
            "office",
            "microsoft 365",
            ".net"
        ];

        if (cautionPatterns.Any(p => combined.Contains(p, StringComparison.OrdinalIgnoreCase)))
        {
            return SafetyDecision.Caution(
                "برنامج مهم أو تعريف عتاد.",
                $"البرنامج ({displayName}) يبدو مرتبطاً بتعريف عتاد أو حزمة أساسية. تأكد من رغبتك في إلغاء تثبيته قبل المتابعة.");
        }

        return SafetyDecision.Safe("برنامج مستخدم عادي يمكن تشغيل أداة إلغاء التثبيت الرسمية الخاصة به.");
    }

    public static string NormalizeProcessName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var trimmed = name.Trim();
        return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? trimmed[..^4]
            : trimmed;
    }
}
