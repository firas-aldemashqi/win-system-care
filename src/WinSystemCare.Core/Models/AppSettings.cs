namespace WinSystemCare.Core.Models;

public sealed class AppSettings
{
    public bool MigratedToUnifiedRulesV2 { get; set; } = false;
    public bool TrayMinimizeHintShown { get; set; } = false;
    public bool MinimizeToTrayOnClose { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
    public bool RunScheduledTasksAsSystem { get; set; } = false;
    public bool CreateRestorePointBeforeChanges { get; set; } = true;
    public bool DeletePersonalFilesToRecycleBin { get; set; } = true;

    // التحسين التلقائي للرام حسب الحد
    public bool AutoRamOptimizeEnabled { get; set; } = false;
    public int AutoRamThresholdPercent { get; set; } = 82;
    public int AutoRamCooldownMinutes { get; set; } = 15;
    public bool AutoRamNotifyViaScreenReader { get; set; } = false;

    // الاختصار العالمي لتقليص الرام من أي مكان (قابل للتخصيص، الافتراضي Ctrl+Alt+M)
    public bool GlobalRamHotkeyEnabled { get; set; } = true;
    public bool GlobalRamHotkeyCtrl { get; set; } = true;
    public bool GlobalRamHotkeyAlt { get; set; } = true;
    public bool GlobalRamHotkeyShift { get; set; } = false;
    public string GlobalRamHotkeyKey { get; set; } = "M";

    // البحث التلقائي والتثبيت التلقائي للتحديثات
    public bool CheckForUpdatesOnStartup { get; set; } = true;
    public bool AutoInstallUpdatesInBackground { get; set; } = false;
    public int UpdateCheckIntervalHours { get; set; } = 1;
    public string PendingAutoUpdateCompletedVersion { get; set; } = string.Empty;

    // ميزة «أداة إغلاق البرامج العالقة» (تُدار من قسم الرام وتظهر ضمن «الميزات النشطة» في صينية النظام)
    public bool HungAppRescueEnabled { get; set; } = false;
    public bool HungAppRescueHotkeyCtrl { get; set; } = true;
    public bool HungAppRescueHotkeyAlt { get; set; } = true;
    public bool HungAppRescueHotkeyShift { get; set; } = false;
    public string HungAppRescueHotkeyKey { get; set; } = "K";

    // تفعيل استثناء برامج معينة في تحسين الرام اليدوي
    public bool UseRamExclusionsInManualClean { get; set; } = false;

    public bool HasAnyActiveBackgroundFeature => HungAppRescueEnabled;

    public string GetHungAppRescueHotkeyDisplayText()
    {
        var parts = new List<string>(4);
        if (HungAppRescueHotkeyCtrl) parts.Add("Ctrl");
        if (HungAppRescueHotkeyAlt) parts.Add("Alt");
        if (HungAppRescueHotkeyShift) parts.Add("Shift");
        parts.Add(string.IsNullOrWhiteSpace(HungAppRescueHotkeyKey) ? "K" : HungAppRescueHotkeyKey.Trim().ToUpperInvariant());
        return string.Join("+", parts);
    }

    // قوائم الاستثناءات المخصصة للمستخدم
    public List<string> ExcludedStorageFolders { get; set; } = [];
    public List<string> ExcludedRamProcesses { get; set; } = [];

    // المهام المجدولة
    public List<ScheduledTaskRule> ScheduledRules { get; set; } = [];

    // النسخ الاحتياطي لحالات الخدمات الأصلية وبرامج بدء التشغيل المعطلة
    public List<ServiceBackupEntry> ServiceBackups { get; set; } = [];
    public List<DisabledStartupBackup> DisabledStartupBackups { get; set; } = [];

    // دفتر الرجوع الشامل للعمليات القابلة للتراجع فقط (الحذف النهائي لا يدخل الدفتر)
    public List<RollbackEntry> RollbackJournal { get; set; } = [];

    // مسار مخصص لأداة Dell Command | Configure (cctk.exe) إن اختاره المستخدم يدوياً
    public string CustomDellCctkPath { get; set; } = string.Empty;
}
