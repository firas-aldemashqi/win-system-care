using System.Text.Json;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

public sealed class ExecutionLogger
{
    private const int MaxEntries = 500;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _sync = new();
    public string LogFilePath { get; }

    public ExecutionLogger(string? customDataDirectory = null)
    {
        var dir = customDataDirectory
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinSystemCare");
        Directory.CreateDirectory(dir);
        LogFilePath = Path.Combine(dir, "execution-log.json");
    }

    public List<ExecutionLogEntry> GetAll()
    {
        lock (_sync)
        {
            if (!File.Exists(LogFilePath))
                return [];

            try
            {
                var json = File.ReadAllText(LogFilePath);
                return JsonSerializer.Deserialize<List<ExecutionLogEntry>>(json, JsonOptions) ?? [];
            }
            catch
            {
                return [];
            }
        }
    }

    public void Append(string source, string actionNameAr, bool success, string detailsAr)
    {
        lock (_sync)
        {
            var entries = GetAll();
            entries.Insert(0, new ExecutionLogEntry
            {
                Timestamp = DateTime.Now,
                Source = source,
                ActionNameAr = actionNameAr,
                Success = success,
                DetailsAr = detailsAr
            });

            if (entries.Count > MaxEntries)
            {
                entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);
            }

            var json = JsonSerializer.Serialize(entries, JsonOptions);
            File.WriteAllText(LogFilePath, json);
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            File.WriteAllText(LogFilePath, "[]");
        }
    }
}
