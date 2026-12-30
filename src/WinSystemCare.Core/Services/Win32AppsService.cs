using System.Diagnostics;
using System.Text.Json;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Safety;

namespace WinSystemCare.Core.Services;

public sealed class Win32AppsService
{
    private readonly RestorePointService _restorePointService;

    public Win32AppsService(RestorePointService restorePointService)
    {
        _restorePointService = restorePointService;
    }

    public async Task<List<Win32ProgramItem>> GetInstalledProgramsAsync(bool includeProtected = false, CancellationToken cancellationToken = default)
    {
        var items = new List<Win32ProgramItem>();
        if (!OperatingSystem.IsWindows())
            return items;

        const string script = """
            $paths = @(
                'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*',
                'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
                'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*'
            )
            Get-ItemProperty $paths -ErrorAction SilentlyContinue |
            Where-Object {
                $_.DisplayName -and
                $_.UninstallString -and
                -not $_.SystemComponent -and
                -not $_.ParentKeyName -and
                $_.ReleaseType -ne 'Update' -and
                $_.ReleaseType -ne 'Security Update'
            } |
            Select-Object DisplayName, Publisher, DisplayVersion, InstallDate, EstimatedSize, UninstallString |
            ConvertTo-Json -Compress
            """;

        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 45_000);
        if (!res.Success || string.IsNullOrWhiteSpace(res.StandardOutput))
            return items;

        var json = res.StandardOutput.Trim();
        if (!json.StartsWith('[')) json = $"[{json}]";

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var name = el.TryGetProperty("DisplayName", out var n) ? n.GetString()?.Trim() ?? string.Empty : string.Empty;
                var publisher = el.TryGetProperty("Publisher", out var p) ? p.GetString()?.Trim() ?? string.Empty : string.Empty;
                var version = el.TryGetProperty("DisplayVersion", out var v) ? v.GetString()?.Trim() ?? string.Empty : string.Empty;
                var installDate = el.TryGetProperty("InstallDate", out var d) ? FormatInstallDate(d.GetString()) : string.Empty;
                var uninstall = el.TryGetProperty("UninstallString", out var u) ? u.GetString()?.Trim() ?? string.Empty : string.Empty;

                long sizeBytes = 0;
                if (el.TryGetProperty("EstimatedSize", out var s) && s.ValueKind == JsonValueKind.Number && s.TryGetInt64(out var kb))
                {
                    sizeBytes = Math.Max(0, kb * 1024L);
                }

                if (string.IsNullOrWhiteSpace(name) || !seen.Add($"{name}|{version}"))
                    continue;

                var decision = SafetyPolicy.EvaluateWin32Program(name, publisher);
                if (decision.Level == SafetyLevel.Protected && !includeProtected)
                    continue;

                items.Add(new Win32ProgramItem
                {
                    DisplayName = name,
                    Publisher = string.IsNullOrWhiteSpace(publisher) ? "غير محدد" : publisher,
                    Version = version,
                    InstallDate = installDate,
                    EstimatedSizeBytes = sizeBytes,
                    UninstallCommand = uninstall,
                    Safety = decision.Level,
                    SafetyReasonAr = decision.ReasonAr
                });
            }
        }
        catch { }

        return items
            .OrderBy(i => i.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<OperationOutcome> LaunchUninstallerAsync(
        Win32ProgramItem program,
        bool confirmedCaution,
        bool createRestorePoint,
        CancellationToken cancellationToken = default)
    {
        var decision = SafetyPolicy.EvaluateWin32Program(program.DisplayName, program.Publisher);
        if (!decision.CanExecute)
        {
            return new OperationOutcome { Success = false, MessageAr = decision.WarningMessageAr };
        }

        if (decision.RequiresConfirmation && !confirmedCaution)
        {
            return new OperationOutcome { Success = false, MessageAr = $"يتطلب إلغاء تثبيت ({program.DisplayName}) تأكيداً صريحاً." };
        }

        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome { Success = false, MessageAr = "إلغاء تثبيت البرامج متاح على ويندوز فقط." };
        }

        if (createRestorePoint)
        {
            var rpRes = await _restorePointService.CreateRestorePointAsync($"قبل إزالة البرنامج {program.DisplayName}", cancellationToken);
            if (!rpRes.Success)
            {
                return new OperationOutcome
                {
                    Success = false,
                    MessageAr = $"تم إيقاف إلغاء التثبيت لأن إنشاء نقطة الاستعادة لم ينجح: {rpRes.MessageAr}",
                    TechnicalDetails = rpRes.TechnicalDetails
                };
            }
        }

        try
        {
            var (fileName, arguments) = ParseUninstallCommand(program.UninstallCommand);
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = true
            });

            if (proc != null)
            {
                await proc.WaitForExitAsync(cancellationToken);
                return EvaluateUninstallExitCode(proc.ExitCode, program.DisplayName);
            }

            return new OperationOutcome
            {
                Success = true,
                MessageAr = $"تم تشغيل معالج إلغاء تثبيت ({program.DisplayName})."
            };
        }
        catch (Exception ex)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = $"تعذر تشغيل أداة إلغاء التثبيت الخاصة بالبرنامج ({program.DisplayName}).",
                TechnicalDetails = ex.Message
            };
        }
    }

    public static OperationOutcome EvaluateUninstallExitCode(int exitCode, string displayName)
    {
        return exitCode switch
        {
            0 => new OperationOutcome
            {
                Success = true,
                MessageAr = $"تم تشغيل وإتمام معالج إلغاء تثبيت ({displayName})."
            },
            3010 => new OperationOutcome
            {
                Success = true,
                MessageAr = $"اكتمل إلغاء تثبيت ({displayName}) بنجاح، ويُنصح بإعادة تشغيل الجهاز لإتمام الإزالة."
            },
            1602 => new OperationOutcome
            {
                Success = false,
                MessageAr = $"تم إلغاء عملية إلغاء تثبيت ({displayName}) من قبل المستخدم."
            },
            _ => new OperationOutcome
            {
                Success = false,
                MessageAr = $"انتهى معالج إلغاء تثبيت ({displayName}) دون اكتمال (رمز الخروج {exitCode})."
            }
        };
    }

    public static (string FileName, string Arguments) ParseUninstallCommand(string rawCommand)
    {
        var cmd = rawCommand.Trim();
        if (cmd.StartsWith('"'))
        {
            int endQuote = cmd.IndexOf('"', 1);
            if (endQuote > 1)
            {
                var exe = cmd[1..endQuote];
                var args = cmd[(endQuote + 1)..].Trim();
                return (exe, args);
            }
        }

        // معالجة msiexec /I{GUID} وتحويلها إلى /X{GUID}
        if (cmd.StartsWith("msiexec", StringComparison.OrdinalIgnoreCase))
        {
            int space = cmd.IndexOf(' ');
            var exe = space > 0 ? cmd[..space] : "msiexec.exe";
            var args = space > 0 ? cmd[(space + 1)..].Trim() : string.Empty;
            args = System.Text.RegularExpressions.Regex.Replace(args, @"(?i)/I\b", "/X");
            return (exe, args);
        }

        int exeIdx = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIdx > 0)
        {
            var exe = cmd[..(exeIdx + 4)].Trim();
            var args = cmd[(exeIdx + 4)..].Trim();
            return (exe, args);
        }

        return ("cmd.exe", $"/c {cmd}");
    }

    private static string FormatInstallDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Length != 8) return string.Empty;
        return $"{raw[..4]}-{raw[4..6]}-{raw[6..8]}";
    }
}
