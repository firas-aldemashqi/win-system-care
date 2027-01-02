using System.Text;
using System.Text.Json;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

public sealed class SettingsLoadResult
{
    public AppSettings Settings { get; init; } = new();
    public bool LoadedFromBackup { get; init; }
    public bool FellBackToDefaults { get; init; }
    public string? CorruptedBackupPath { get; init; }
    public string? WarningMessageAr { get; init; }
    public string? TechnicalDetails { get; init; }
    public bool HasError => LoadedFromBackup || FellBackToDefaults;
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _sync = new();
    public string DataDirectory { get; }
    public string SettingsFilePath { get; }
    public string BackupFilePath { get; }
    public SettingsLoadResult? LastLoadResult { get; private set; }

    public SettingsStore(string? customDataDirectory = null)
    {
        DataDirectory = customDataDirectory
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinSystemCare");
        Directory.CreateDirectory(DataDirectory);
        SettingsFilePath = Path.Combine(DataDirectory, "settings.json");
        BackupFilePath = Path.Combine(DataDirectory, "settings.json.bak");
    }

    public AppSettings Load()
    {
        var result = LoadWithDiagnostics();
        return result.Settings;
    }

    public SettingsLoadResult LoadWithDiagnostics()
    {
        lock (_sync)
        {
            if (!File.Exists(SettingsFilePath))
            {
                if (File.Exists(BackupFilePath) && TryReadSettingsFile(BackupFilePath, out var recoveredFromBak, out _))
                {
                    var fromBakResult = new SettingsLoadResult
                    {
                        Settings = recoveredFromBak!,
                        LoadedFromBackup = true,
                        WarningMessageAr = "ملف الإعدادات الرئيسي (settings.json) غير موجود؛ تمت استعادة الإعدادات والنسخ الاحتياطية من النسخة الاحتياطية السابقة (settings.json.bak)."
                    };
                    LastLoadResult = fromBakResult;
                    return fromBakResult;
                }

                var freshSettings = new AppSettings { MigratedToUnifiedRulesV2 = true };
                var freshResult = new SettingsLoadResult { Settings = freshSettings };
                LastLoadResult = freshResult;
                return freshResult;
            }

            if (TryReadSettingsFile(SettingsFilePath, out var loaded, out var primaryError))
            {
                if (MigrateLegacySettingsIfNeeded(loaded!))
                {
                    Save(loaded!);
                }
                var okResult = new SettingsLoadResult { Settings = loaded! };
                LastLoadResult = okResult;
                return okResult;
            }

            // حفظ نسخة من الملف التالف حتى لا تضيع بيانات النسخ الاحتياطية للخدمات وبدء التشغيل عند الحفظ التالي
            var corruptCopyPath = PreserveCorruptedFile(SettingsFilePath);

            if (File.Exists(BackupFilePath) && TryReadSettingsFile(BackupFilePath, out var backupSettings, out _))
            {
                if (MigrateLegacySettingsIfNeeded(backupSettings!))
                {
                    Save(backupSettings!);
                }
                var recoveredResult = new SettingsLoadResult
                {
                    Settings = backupSettings!,
                    LoadedFromBackup = true,
                    CorruptedBackupPath = corruptCopyPath,
                    TechnicalDetails = primaryError,
                    WarningMessageAr = corruptCopyPath != null
                        ? $"تعذرت قراءة ملف الإعدادات الرئيسي (settings.json) بسبب تلفه؛ تمت الاستعادة من النسخة الاحتياطية (settings.json.bak) وحُفظ الملف التالف في: {corruptCopyPath}."
                        : "تعذرت قراءة ملف الإعدادات الرئيسي (settings.json) بسبب تلفه؛ تمت الاستعادة من النسخة الاحتياطية (settings.json.bak)."
                };
                LastLoadResult = recoveredResult;
                return recoveredResult;
            }

            var failedResult = new SettingsLoadResult
            {
                Settings = new AppSettings { MigratedToUnifiedRulesV2 = true },
                FellBackToDefaults = true,
                CorruptedBackupPath = corruptCopyPath,
                TechnicalDetails = primaryError,
                WarningMessageAr = corruptCopyPath != null
                    ? $"فشلت قراءة ملف الإعدادات (settings.json) بسبب تلفه ولم تتوفر نسخة احتياطية صالحة؛ تم تحميل الإعدادات الافتراضية مؤقتاً. قد لا تظهر النسخ الاحتياطية السابقة للخدمات وبدء التشغيل — حُفظ الملف التالف للرجوع إليه في: {corruptCopyPath}."
                    : "فشلت قراءة ملف الإعدادات (settings.json) بسبب تلفه ولم تتوفر نسخة احتياطية صالحة؛ تم تحميل الإعدادات الافتراضية مؤقتاً وقد لا تظهر النسخ الاحتياطية السابقة للخدمات وبدء التشغيل."
            };
            LastLoadResult = failedResult;
            return failedResult;
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_sync)
        {
            Directory.CreateDirectory(DataDirectory);
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            WriteFileAtomically(SettingsFilePath, json, BackupFilePath);
        }
    }

    public void ExportToFile(AppSettings settings, string targetFilePath)
    {
        lock (_sync)
        {
            var targetDir = Path.GetDirectoryName(targetFilePath);
            if (!string.IsNullOrWhiteSpace(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            var json = JsonSerializer.Serialize(settings, JsonOptions);
            WriteFileAtomically(targetFilePath, json, backupPath: null);
        }
    }

    public AppSettings ImportFromFile(string sourceFilePath)
    {
        lock (_sync)
        {
            var json = File.ReadAllText(sourceFilePath);
            var imported = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions)
                ?? throw new InvalidDataException("ملف الإعدادات غير صالح أو فارغ.");
            MigrateLegacySettingsIfNeeded(imported);
            Save(imported);
            return imported;
        }
    }

    /// <summary>
    /// يرحّل تلقائياً إعدادات الإصدارات السابقة (مراقب الرام التلقائي، الاختصار العالمي، ونطاق SYSTEM العام)
    /// إلى مهام موحّدة داخل ScheduledRules حتى لا يفقد المستخدم أياً من إعداداته عند الترقية إلى v2.0.0.
    /// </summary>
    public static bool MigrateLegacySettingsIfNeeded(AppSettings settings)
    {
        if (settings.MigratedToUnifiedRulesV2)
            return false;

        if (settings.RunScheduledTasksAsSystem)
        {
            foreach (var r in settings.ScheduledRules.Where(r => r.IsWindowsScheduledTask))
            {
                r.RunAsSystem = true;
            }
        }

        if (settings.AutoRamOptimizeEnabled &&
            !settings.ScheduledRules.Any(r => r.Frequency == ScheduleFrequency.OnRamThreshold))
        {
            settings.ScheduledRules.Add(new ScheduledTaskRule
            {
                Name = "تحسين الرام التلقائي عند الامتلاء",
                IsEnabled = true,
                Actions = ScheduledActionFlags.OptimizeRamLight,
                Frequency = ScheduleFrequency.OnRamThreshold,
                RamThresholdPercent = Math.Clamp(settings.AutoRamThresholdPercent, 50, 98),
                RamCooldownMinutes = Math.Max(5, settings.AutoRamCooldownMinutes),
                NotifyViaScreenReader = settings.AutoRamNotifyViaScreenReader,
                NotifyOnCompletion = false,
                SkipOnBattery = false
            });
        }

        if (settings.GlobalRamHotkeyEnabled &&
            !settings.ScheduledRules.Any(r => r.Frequency == ScheduleFrequency.OnGlobalHotkey))
        {
            settings.ScheduledRules.Add(new ScheduledTaskRule
            {
                Name = "تقليص الرام السريع بالاختصار العالمي",
                IsEnabled = true,
                Actions = ScheduledActionFlags.OptimizeRamLight,
                Frequency = ScheduleFrequency.OnGlobalHotkey,
                HotkeyCtrl = settings.GlobalRamHotkeyCtrl,
                HotkeyAlt = settings.GlobalRamHotkeyAlt,
                HotkeyShift = settings.GlobalRamHotkeyShift,
                HotkeyKey = string.IsNullOrWhiteSpace(settings.GlobalRamHotkeyKey) ? "M" : settings.GlobalRamHotkeyKey,
                NotifyViaScreenReader = true,
                NotifyOnCompletion = false,
                SkipOnBattery = false
            });
        }

        settings.MigratedToUnifiedRulesV2 = true;
        return true;
    }

    private static bool TryReadSettingsFile(string path, out AppSettings? settings, out string? error)
    {
        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            var parsed = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            if (parsed == null)
            {
                settings = null;
                error = "ملف الإعدادات فارغ أو لا يحتوي على كائن JSON صالح.";
                return false;
            }

            settings = parsed;
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            settings = null;
            error = ex.Message;
            return false;
        }
    }

    private static string? PreserveCorruptedFile(string sourcePath)
    {
        try
        {
            var dir = Path.GetDirectoryName(sourcePath) ?? string.Empty;
            var fileName = Path.GetFileName(sourcePath);
            var corruptPath = Path.Combine(dir, $"{fileName}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}");
            File.Copy(sourcePath, corruptPath, overwrite: false);
            return corruptPath;
        }
        catch
        {
            return null;
        }
    }

    private static void WriteFileAtomically(string targetPath, string content, string? backupPath)
    {
        var dir = Path.GetDirectoryName(targetPath);
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = ".";
        }

        var tempPath = Path.Combine(dir, $"{Path.GetFileName(targetPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            using (var writer = new StreamWriter(fs, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                writer.Write(content);
                writer.Flush();
                fs.Flush(flushToDisk: true);
            }

            if (File.Exists(targetPath) && !string.IsNullOrWhiteSpace(backupPath))
            {
                File.Replace(tempPath, targetPath, backupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, targetPath, overwrite: true);
            }
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // تجاهل خطأ تنظيف الملف المؤقت
            }
        }
    }
}
