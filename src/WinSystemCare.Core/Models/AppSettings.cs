namespace WinSystemCare.Core.Models;

public sealed class AppSettings
{
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public bool CreateRestorePointBeforeChanges { get; set; } = true;
    public bool DeletePersonalFilesToRecycleBin { get; set; } = true;

    // التحسين التلقائي للرام حسب الحد
    public bool AutoRamOptimizeEnabled { get; set; } = false;
    public int AutoRamThresholdPercent { get; set; } = 82;
    public int AutoRamCooldownMinutes { get; set; } = 15;
    public bool AutoRamNotifyViaScreenReader { get; set; } = false;

    // الاختصار العالمي لتنظيف الرام من أي مكان (Ctrl+Alt+M)
    public bool GlobalRamHotkeyEnabled { get; set; } = true;

    // البحث التلقائي عن التحديثات عند كل تشغيل للأداة
    public bool CheckForUpdatesOnStartup { get; set; } = true;

    // قوائم الاستثناءات المخصصة للمستخدم
    public List<string> ExcludedStorageFolders { get; set; } = [];
    public List<string> ExcludedRamProcesses { get; set; } = [];

    // المهام المجدولة
    public List<ScheduledTaskRule> ScheduledRules { get; set; } = [];

    // النسخ الاحتياطي لحالات الخدمات الأصلية وبرامج بدء التشغيل المعطلة
    public List<ServiceBackupEntry> ServiceBackups { get; set; } = [];
    public List<DisabledStartupBackup> DisabledStartupBackups { get; set; } = [];
}
