using System.Text.Json;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Safety;

namespace WinSystemCare.Core.Services;

public sealed class StartupService
{
    public async Task<List<StartupEntryItem>> GetStartupEntriesAsync(
        AppSettings settings,
        bool includeProtected = true,
        CancellationToken cancellationToken = default)
    {
        var items = new List<StartupEntryItem>();

        if (OperatingSystem.IsWindows())
        {
            const string script = """
                $results = New-Object System.Collections.Generic.List[object]
                $regSources = @(
                    @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; Source = 'RegistryCurrentUserRun' },
                    @{ Path = 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Run'; Source = 'RegistryLocalMachineRun' },
                    @{ Path = 'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run'; Source = 'RegistryLocalMachineWow64Run' }
                )

                foreach ($src in $regSources) {
                    if (Test-Path $src.Path) {
                        $props = Get-ItemProperty -Path $src.Path -ErrorAction SilentlyContinue
                        if ($props) {
                            foreach ($p in $props.PSObject.Properties) {
                                if ($p.Name -in @('PSPath','PSParentPath','PSChildName','PSDrive','PSProvider')) { continue }
                                $val = [string]$p.Value
                                if (-not [string]::IsNullOrWhiteSpace($val)) {
                                    $results.Add([PSCustomObject]@{
                                        Name = [string]$p.Name
                                        Command = $val
                                        Source = $src.Source
                                    })
                                }
                            }
                        }
                    }
                }

                $folderSources = @(
                    @{ Path = [Environment]::GetFolderPath('Startup'); Source = 'StartupFolderUser' },
                    @{ Path = [Environment]::GetFolderPath('CommonStartup'); Source = 'StartupFolderCommon' }
                )
                foreach ($fsrc in $folderSources) {
                    if ($fsrc.Path -and (Test-Path $fsrc.Path)) {
                        Get-ChildItem -LiteralPath $fsrc.Path -File -ErrorAction SilentlyContinue | Where-Object { $_.Name -ne 'desktop.ini' } | ForEach-Object {
                            $results.Add([PSCustomObject]@{
                                Name = [System.IO.Path]::GetFileNameWithoutExtension($_.Name)
                                Command = $_.FullName
                                Source = $fsrc.Source
                            })
                        }
                    }
                }

                $results | ConvertTo-Json -Compress
                """;

            var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 30_000);
            if (res.Success && !string.IsNullOrWhiteSpace(res.StandardOutput))
            {
                var json = res.StandardOutput.Trim();
                if (!json.StartsWith('[')) json = $"[{json}]";
                try
                {
                    using var doc = JsonDocument.Parse(json);
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        var name = el.TryGetProperty("Name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
                        var cmd = el.TryGetProperty("Command", out var c) ? c.GetString() ?? string.Empty : string.Empty;
                        var srcStr = el.TryGetProperty("Source", out var s) ? s.GetString() ?? string.Empty : string.Empty;

                        if (string.IsNullOrWhiteSpace(name))
                            continue;

                        var source = Enum.TryParse<StartupEntrySource>(srcStr, out var parsed)
                            ? parsed
                            : StartupEntrySource.RegistryCurrentUserRun;

                        var decision = SafetyPolicy.EvaluateStartupItem(name, cmd);
                        if (decision.Level == SafetyLevel.Protected && !includeProtected)
                            continue;

                        items.Add(new StartupEntryItem
                        {
                            Id = BuildId(source, name),
                            Name = name,
                            Command = cmd,
                            Source = source,
                            IsEnabled = true,
                            Safety = decision.Level,
                            SafetyReasonAr = decision.ReasonAr
                        });
                    }
                }
                catch { }
            }
        }

        // إضافة العناصر المعطلة مسبقاً والمحفوظة في النسخة الاحتياطية حتى يتمكن المستخدم من إعادة تفعيلها بسهولة
        foreach (var backup in settings.DisabledStartupBackups)
        {
            if (items.Any(i => i.Id.Equals(backup.Id, StringComparison.OrdinalIgnoreCase)))
                continue;

            var decision = SafetyPolicy.EvaluateStartupItem(backup.Name, backup.Command);
            items.Add(new StartupEntryItem
            {
                Id = backup.Id,
                Name = backup.Name,
                Command = backup.Command,
                Source = backup.Source,
                IsEnabled = false,
                Safety = decision.Level,
                SafetyReasonAr = decision.ReasonAr
            });
        }

        // قراءة بيانات أثر بدء التشغيل الحقيقية من سجل أداء الإقلاع في ويندوز إن توفرت (دون أي تخمين)
        var measuredImpacts = OperatingSystem.IsWindows()
            ? await ReadWindowsStartupImpactMsAsync(cancellationToken)
            : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        return ApplyStartupImpactsAndSort(items, measuredImpacts);
    }

    public static List<StartupEntryItem> ApplyStartupImpactsAndSort(
        List<StartupEntryItem> items,
        Dictionary<string, int> measuredImpactsByExe)
    {
        foreach (var item in items)
        {
            var exeName = ExtractExecutableName(item.Command);
            if (!string.IsNullOrWhiteSpace(exeName) &&
                measuredImpactsByExe.TryGetValue(exeName, out int delayMs) &&
                delayMs > 0)
            {
                item.ImpactDelayMs = delayMs;
                item.ImpactAr = FormatImpactAr(delayMs);
            }
            else
            {
                item.ImpactDelayMs = null;
                item.ImpactAr = "غير مقاس من ويندوز";
            }
        }

        // نرتّب العناصر المقاسة فعلياً من الأثقل للأخف في الأعلى، أما غير المقاسة فترتيبها أبجدي دون اختراع ترتيب وهمي
        return items
            .OrderByDescending(i => i.IsEnabled)
            .ThenByDescending(i => i.ImpactDelayMs.HasValue)
            .ThenByDescending(i => i.ImpactDelayMs ?? 0)
            .ThenBy(i => i.Safety)
            .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string FormatImpactAr(int? delayMs)
    {
        if (!delayMs.HasValue || delayMs.Value <= 0)
            return "غير مقاس من ويندوز";

        double seconds = Math.Round(delayMs.Value / 1000.0, 1);
        string level = delayMs.Value >= 1500 ? "مرتفع"
            : delayMs.Value >= 500 ? "متوسط"
            : "منخفض";
        return $"{level} ({seconds:0.0} ثانية)";
    }

    public static string ExtractExecutableName(string rawCommand)
    {
        if (string.IsNullOrWhiteSpace(rawCommand))
            return string.Empty;

        var cmd = rawCommand.Trim();
        string pathPart;
        if (cmd.StartsWith('"'))
        {
            int endQuote = cmd.IndexOf('"', 1);
            pathPart = endQuote > 1 ? cmd[1..endQuote] : cmd.Trim('"');
        }
        else
        {
            int exeIdx = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeIdx >= 0)
                pathPart = cmd[..(exeIdx + 4)];
            else
            {
                int spaceIdx = cmd.IndexOf(' ');
                pathPart = spaceIdx > 0 ? cmd[..spaceIdx] : cmd;
            }
        }

        var clean = pathPart.Trim().Trim('"');
        int lastSep = clean.LastIndexOfAny(['\\', '/']);
        return lastSep >= 0 ? clean[(lastSep + 1)..] : clean;
    }

    public static Dictionary<string, int> ParseStartupImpactEventsJson(string jsonOutput)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(jsonOutput))
            return map;

        var json = jsonOutput.Trim();
        if (!json.StartsWith('[')) json = $"[{json}]";

        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var name = el.TryGetProperty("Name", out var n) ? n.GetString()?.Trim() ?? string.Empty : string.Empty;
                int totalMs = el.TryGetProperty("TotalTimeMs", out var t) && t.TryGetInt32(out var tv) ? tv : 0;
                if (string.IsNullOrWhiteSpace(name) || totalMs <= 0)
                    continue;

                int lastSep = name.LastIndexOfAny(['\\', '/']);
                var fileName = lastSep >= 0 ? name[(lastSep + 1)..] : name;
                if (!map.TryGetValue(fileName, out var existing) || totalMs > existing)
                {
                    map[fileName] = totalMs;
                }
            }
        }
        catch { }

        return map;
    }

    private static async Task<Dictionary<string, int>> ReadWindowsStartupImpactMsAsync(CancellationToken cancellationToken)
    {
        const string script = """
            $out = New-Object System.Collections.Generic.List[object]
            try {
                $events = Get-WinEvent -FilterHashtable @{ LogName = 'Microsoft-Windows-Diagnostics-Performance/Operational'; Id = 101 } -MaxEvents 40 -ErrorAction SilentlyContinue
                foreach ($ev in $events) {
                    try {
                        $xml = [xml]$ev.ToXml()
                        $dataNodes = $xml.Event.EventData.Data
                        $name = ($dataNodes | Where-Object { $_.Name -eq 'Name' } | Select-Object -First 1).'#text'
                        if (-not $name) {
                            $name = ($dataNodes | Where-Object { $_.Name -eq 'FileName' } | Select-Object -First 1).'#text'
                        }
                        $totalMs = ($dataNodes | Where-Object { $_.Name -eq 'TotalTime' } | Select-Object -First 1).'#text'
                        if ($name -and $totalMs -and ([int]$totalMs -gt 0)) {
                            $out.Add([PSCustomObject]@{ Name = [string]$name; TotalTimeMs = [int]$totalMs })
                        }
                    } catch {}
                }
            } catch {}
            $out | ConvertTo-Json -Compress
            """;

        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 20_000);
        return res.Success ? ParseStartupImpactEventsJson(res.StandardOutput) : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<OperationOutcome> DisableEntryAsync(
        StartupEntryItem entry,
        bool confirmedCaution,
        AppSettings settings,
        SettingsStore settingsStore,
        CancellationToken cancellationToken = default)
    {
        var decision = SafetyPolicy.EvaluateStartupItem(entry.Name, entry.Command);
        if (!decision.CanExecute)
        {
            return new OperationOutcome { Success = false, MessageAr = decision.WarningMessageAr };
        }

        if (decision.RequiresConfirmation && !confirmedCaution)
        {
            return new OperationOutcome { Success = false, MessageAr = $"يتطلب تعطيل ({entry.Name}) تأكيداً صريحاً: {decision.WarningMessageAr}" };
        }

        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome { Success = false, MessageAr = "تعطيل برامج بدء التشغيل متاح على نظام ويندوز فقط." };
        }

        string? movedShortcutPath = null;
        if (entry.Source is StartupEntrySource.StartupFolderUser or StartupEntrySource.StartupFolderCommon)
        {
            try
            {
                var backupDir = Path.Combine(settingsStore.DataDirectory, "DisabledStartup");
                Directory.CreateDirectory(backupDir);
                if (File.Exists(entry.Command))
                {
                    movedShortcutPath = Path.Combine(backupDir, $"{Guid.NewGuid():N}_{Path.GetFileName(entry.Command)}");
                    File.Move(entry.Command, movedShortcutPath, overwrite: true);
                }
            }
            catch (Exception ex)
            {
                return new OperationOutcome { Success = false, MessageAr = $"تعذر نقل اختصار بدء التشغيل ({entry.Name}).", TechnicalDetails = ex.Message };
            }
        }
        else
        {
            var regPath = GetRegistryPath(entry.Source);
            var safeName = entry.Name.Replace("'", "''");
            var script = $"Remove-ItemProperty -Path '{regPath}' -Name '{safeName}' -ErrorAction Stop";
            var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken);
            if (!res.Success)
            {
                return new OperationOutcome { Success = false, MessageAr = $"تعذر تعطيل ({entry.Name}) من سجل بدء التشغيل.", TechnicalDetails = res.StandardError };
            }
        }

        settings.DisabledStartupBackups.RemoveAll(b => b.Id.Equals(entry.Id, StringComparison.OrdinalIgnoreCase));
        settings.DisabledStartupBackups.Add(new DisabledStartupBackup
        {
            Id = entry.Id,
            Name = entry.Name,
            Command = entry.Command,
            Source = entry.Source,
            DisabledShortcutBackupPath = movedShortcutPath,
            DisabledAt = DateTime.Now
        });
        settingsStore.Save(settings);

        return new OperationOutcome
        {
            Success = true,
            MessageAr = $"تم تعطيل ({entry.Name}) من بدء التشغيل بأمان مع حفظ نسخة احتياطية لإعادة تفعيله في أي وقت."
        };
    }

    public async Task<OperationOutcome> EnableEntryAsync(
        StartupEntryItem entry,
        AppSettings settings,
        SettingsStore settingsStore,
        CancellationToken cancellationToken = default)
    {
        var backup = settings.DisabledStartupBackups.FirstOrDefault(b =>
            b.Id.Equals(entry.Id, StringComparison.OrdinalIgnoreCase));

        if (backup == null)
        {
            return new OperationOutcome { Success = false, MessageAr = $"لا توجد نسخة احتياطية معطّلة لإعادة تفعيل ({entry.Name})." };
        }

        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome { Success = false, MessageAr = "إعادة تفعيل برامج بدء التشغيل متاحة على ويندوز فقط." };
        }

        if (backup.Source is StartupEntrySource.StartupFolderUser or StartupEntrySource.StartupFolderCommon)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(backup.DisabledShortcutBackupPath) && File.Exists(backup.DisabledShortcutBackupPath))
                {
                    var targetDir = Path.GetDirectoryName(backup.Command);
                    if (!string.IsNullOrWhiteSpace(targetDir)) Directory.CreateDirectory(targetDir);
                    File.Move(backup.DisabledShortcutBackupPath, backup.Command, overwrite: true);
                }
            }
            catch (Exception ex)
            {
                return new OperationOutcome { Success = false, MessageAr = $"تعذرت إعادة اختصار ({entry.Name}).", TechnicalDetails = ex.Message };
            }
        }
        else
        {
            var regPath = GetRegistryPath(backup.Source);
            var safeName = backup.Name.Replace("'", "''");
            var safeVal = backup.Command.Replace("'", "''");
            var script = $"Set-ItemProperty -Path '{regPath}' -Name '{safeName}' -Value '{safeVal}' -ErrorAction Stop";
            var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken);
            if (!res.Success)
            {
                return new OperationOutcome { Success = false, MessageAr = $"تعذرت إعادة تفعيل ({entry.Name}) في سجل بدء التشغيل.", TechnicalDetails = res.StandardError };
            }
        }

        settings.DisabledStartupBackups.Remove(backup);
        settingsStore.Save(settings);

        return new OperationOutcome
        {
            Success = true,
            MessageAr = $"تمت إعادة تفعيل ({entry.Name}) في بدء التشغيل بنجاح."
        };
    }

    public static string BuildId(StartupEntrySource source, string name) => $"{source}:{name}";

    private static string GetRegistryPath(StartupEntrySource source) => source switch
    {
        StartupEntrySource.RegistryCurrentUserRun => @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Run",
        StartupEntrySource.RegistryLocalMachineRun => @"HKLM:\Software\Microsoft\Windows\CurrentVersion\Run",
        StartupEntrySource.RegistryLocalMachineWow64Run => @"HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
        _ => @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
    };
}
