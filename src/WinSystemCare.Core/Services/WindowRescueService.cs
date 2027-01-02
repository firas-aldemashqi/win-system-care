using System.Diagnostics;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

public sealed record DesktopAppWindowInfo(
    int ProcessId,
    string ProcessName,
    string WindowTitle,
    bool IsResponding)
{
    public string DisplayNameAr =>
        string.IsNullOrWhiteSpace(WindowTitle)
            ? ProcessName
            : $"{WindowTitle} ({ProcessName})";
}

/// <summary>
/// خدمة الإنقاذ السريع لإغلاق البرامج العالقة (غير المستجيبة) أو المفتوحة على سطح المكتب
/// مع حماية صارمة تمنع الاقتراب من قارئ الشاشة NVDA ونواة ويندوز وExplorer وأداة صيانة النظام.
/// </summary>
public static class WindowRescueService
{
    private static readonly HashSet<string> ProtectedProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "nvda",
        "nvda_slave",
        "nvda_uiAccess",
        "jfw",
        "narrator",
        "explorer",
        "WinSystemCare",
        "System",
        "Idle",
        "csrss",
        "winlogon",
        "wininit",
        "dwm",
        "lsass",
        "services",
        "smss",
        "svchost",
        "TextInputHost",
        "ShellExperienceHost",
        "StartMenuExperienceHost",
        "SearchHost",
        "Taskmgr"
    };

    public static bool IsProtectedProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
            return true;

        var clean = processName.Trim();
        if (clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            clean = clean[..^4];

        return ProtectedProcesses.Contains(clean);
    }

    /// <summary>
    /// يعيد قائمة البرامج المفتوحة على سطح المكتب مرتّبة بحيث تظهر البرامج العالقة (لا تستجيب) أولاً.
    /// </summary>
    public static List<DesktopAppWindowInfo> GetOpenDesktopApps()
    {
        var list = new List<DesktopAppWindowInfo>();
        if (!OperatingSystem.IsWindows())
            return list;

        int currentPid = Environment.ProcessId;
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.Id == currentPid || IsProtectedProcessName(proc.ProcessName))
                    continue;

                if (proc.MainWindowHandle == IntPtr.Zero)
                    continue;

                var title = proc.MainWindowTitle?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(title))
                    continue;

                bool responding = true;
                try
                {
                    responding = proc.Responding;
                }
                catch
                {
                    responding = true;
                }

                list.Add(new DesktopAppWindowInfo(proc.Id, proc.ProcessName, title, responding));
            }
            catch
            {
                // تجاهل العمليات المحمية أو المنتهية
            }
            finally
            {
                proc.Dispose();
            }
        }

        return OrderAppsForRescue(list);
    }

    public static List<DesktopAppWindowInfo> OrderAppsForRescue(IEnumerable<DesktopAppWindowInfo> apps)
    {
        return apps
            .Where(a => !IsProtectedProcessName(a.ProcessName))
            .OrderBy(a => a.IsResponding) // false (عالق) أولاً، ثم true (مستجيب)
            .ThenBy(a => a.DisplayNameAr, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static OperationOutcome ForceCloseApp(DesktopAppWindowInfo target)
    {
        if (IsProtectedProcessName(target.ProcessName))
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = $"لا يمكن إغلاق ({target.ProcessName}) لأنه محمي لحماية النظام أو قارئ الشاشة."
            };
        }

        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = "إغلاق البرامج العالقة متاح على نظام ويندوز فقط."
            };
        }

        try
        {
            using var proc = Process.GetProcessById(target.ProcessId);
            if (IsProtectedProcessName(proc.ProcessName))
            {
                return new OperationOutcome
                {
                    Success = false,
                    MessageAr = $"لا يمكن إغلاق ({proc.ProcessName}) لأنه محمي."
                };
            }

            proc.Kill(entireProcessTree: true);
            proc.WaitForExit(3000);

            return new OperationOutcome
            {
                Success = true,
                MessageAr = $"تم إغلاق البرنامج ({target.DisplayNameAr}) بنجاح."
            };
        }
        catch (ArgumentException)
        {
            return new OperationOutcome
            {
                Success = true,
                MessageAr = $"البرنامج ({target.DisplayNameAr}) مُغلق بالفعل."
            };
        }
        catch (Exception ex)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = $"تعذر إغلاق البرنامج ({target.DisplayNameAr}): {ex.Message}",
                TechnicalDetails = ex.Message
            };
        }
    }
}
