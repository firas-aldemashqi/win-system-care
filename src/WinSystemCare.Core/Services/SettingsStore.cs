using System.Text.Json;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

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

    public SettingsStore(string? customDataDirectory = null)
    {
        DataDirectory = customDataDirectory
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinSystemCare");
        Directory.CreateDirectory(DataDirectory);
        SettingsFilePath = Path.Combine(DataDirectory, "settings.json");
    }

    public AppSettings Load()
    {
        lock (_sync)
        {
            if (!File.Exists(SettingsFilePath))
            {
                return new AppSettings();
            }

            try
            {
                var json = File.ReadAllText(SettingsFilePath);
                return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_sync)
        {
            Directory.CreateDirectory(DataDirectory);
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(SettingsFilePath, json);
        }
    }

    public void ExportToFile(AppSettings settings, string targetFilePath)
    {
        lock (_sync)
        {
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(targetFilePath, json);
        }
    }

    public AppSettings ImportFromFile(string sourceFilePath)
    {
        lock (_sync)
        {
            var json = File.ReadAllText(sourceFilePath);
            var imported = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions)
                ?? throw new InvalidDataException("ملف الإعدادات غير صالح أو فارغ.");
            Save(imported);
            return imported;
        }
    }
}
