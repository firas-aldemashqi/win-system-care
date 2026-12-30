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

        return items
            .OrderByDescending(i => i.IsEnabled)
            .ThenBy(i => i.Safety)
            .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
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
