using System.Text.Json;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

/// <summary>
/// يتتبع التغييرات بين الجلسة السابقة والحالية (المساحة الحرة، بدء التشغيل، الخدمات، وتحديثات ويندوز).
/// في أول تشغيل يصرح بوضوح «لا توجد مقارنة سابقة» دون اختراع أي فروقات وهمية.
/// </summary>
public sealed class SessionChangeTrackerService
{
    private const long SignificantSpaceDeltaBytes = 50L * 1024L * 1024L; // 50 ميجابايت لتفادي الضوضاء العادية

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string SnapshotFilePath { get; }

    public SessionChangeTrackerService(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        SnapshotFilePath = Path.Combine(dataDirectory, "session-snapshot.json");
    }

    public SystemSessionSnapshot? LoadPreviousSnapshot()
    {
        if (!File.Exists(SnapshotFilePath))
            return null;

        try
        {
            var json = File.ReadAllText(SnapshotFilePath);
            return JsonSerializer.Deserialize<SystemSessionSnapshot>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public void SaveSnapshot(SystemSessionSnapshot snapshot)
    {
        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        File.WriteAllText(SnapshotFilePath, json);
    }

    public async Task<SystemSessionSnapshot> CaptureCurrentSnapshotAsync(
        StorageService storageService,
        StartupService startupService,
        BloatwareService bloatwareService,
        DiagnosticReportService diagnosticService,
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        var drives = await storageService.GetDrivesSummaryAsync(cancellationToken);
        var startups = await startupService.GetStartupEntriesAsync(settings, includeProtected: true, cancellationToken: cancellationToken);
        var services = await bloatwareService.GetWindowsServicesAsync(onlyCuratedOptional: true, includeProtected: false, cancellationToken: cancellationToken);
        var updates = await diagnosticService.GetWindowsUpdatesSummaryAsync(cancellationToken);

        return new SystemSessionSnapshot
        {
            CapturedAt = DateTime.Now,
            Drives = drives.Select(d => new DriveSnapshotItem
            {
                Name = d.Name,
                FreeBytes = d.FreeBytes,
                TotalBytes = d.TotalBytes
            }).ToList(),
            StartupEntries = startups.Select(s => new StartupSnapshotItem
            {
                Id = s.Id,
                Name = s.Name,
                IsEnabled = s.IsEnabled
            }).ToList(),
            Services = services.Select(s => new ServiceSnapshotItem
            {
                ServiceName = s.ServiceName,
                DisplayName = s.DisplayName,
                StartType = s.StartType,
                Status = s.Status
            }).ToList(),
            InstalledHotFixIds = updates
                .Where(u => !u.IsFailed && !string.IsNullOrWhiteSpace(u.HotFixId))
                .Select(u => u.HotFixId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
    }

    public static SessionDiffResult CompareSnapshots(SystemSessionSnapshot? previous, SystemSessionSnapshot current)
    {
        if (previous == null)
        {
            return new SessionDiffResult
            {
                HasPreviousSnapshot = false,
                PreviousCapturedAt = null,
                CurrentCapturedAt = current.CapturedAt,
                Changes = [],
                SummaryAr = "لا توجد مقارنة سابقة بعد — تم حفظ حالة جهازك الحالية الآن وستظهر التغييرات في زيارتك القادمة."
            };
        }

        var changes = new List<SessionChangeItem>();

        // 1. تغيّر المساحة الحرة في الأقراص
        var prevDrives = previous.Drives.ToDictionary(d => d.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var cur in current.Drives)
        {
            if (prevDrives.TryGetValue(cur.Name, out var old))
            {
                long delta = cur.FreeBytes - old.FreeBytes;
                if (Math.Abs(delta) >= SignificantSpaceDeltaBytes)
                {
                    var direction = delta > 0 ? "زادت المساحة الحرة بمقدار" : "نقصت المساحة الحرة بمقدار";
                    changes.Add(new SessionChangeItem
                    {
                        CategoryAr = "التخزين",
                        ItemName = $"القرص {cur.Name}",
                        ChangeSummaryAr = $"{direction} {ByteSizeFormatter.Format(Math.Abs(delta))} (المتاح الآن: {ByteSizeFormatter.Format(cur.FreeBytes)})."
                    });
                }
            }
            else
            {
                changes.Add(new SessionChangeItem
                {
                    CategoryAr = "التخزين",
                    ItemName = $"القرص {cur.Name}",
                    ChangeSummaryAr = $"قرص جديد متصل (المساحة الحرة: {ByteSizeFormatter.Format(cur.FreeBytes)})."
                });
            }
        }

        // 2. عناصر بدء التشغيل الجديدة أو التي تغيّرت حالتها
        var prevStartups = previous.StartupEntries.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var cur in current.StartupEntries)
        {
            if (!prevStartups.TryGetValue(cur.Id, out var old))
            {
                changes.Add(new SessionChangeItem
                {
                    CategoryAr = "بدء التشغيل",
                    ItemName = cur.Name,
                    ChangeSummaryAr = cur.IsEnabled ? "عنصر بدء تشغيل جديد مفعّل." : "عنصر بدء تشغيل جديد (معطّل)."
                });
            }
            else if (old.IsEnabled != cur.IsEnabled)
            {
                changes.Add(new SessionChangeItem
                {
                    CategoryAr = "بدء التشغيل",
                    ItemName = cur.Name,
                    ChangeSummaryAr = cur.IsEnabled ? "تم تفعيله في بدء التشغيل." : "تم تعطيله من بدء التشغيل."
                });
            }
        }

        // 3. الخدمات التي تغيّرت حالتها أو نمط تشغيلها
        var prevServices = previous.Services.ToDictionary(s => s.ServiceName, StringComparer.OrdinalIgnoreCase);
        foreach (var cur in current.Services)
        {
            if (prevServices.TryGetValue(cur.ServiceName, out var old))
            {
                if (!string.Equals(old.StartType, cur.StartType, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(old.Status, cur.Status, StringComparison.OrdinalIgnoreCase))
                {
                    changes.Add(new SessionChangeItem
                    {
                        CategoryAr = "خدمات ويندوز",
                        ItemName = $"{cur.DisplayName} ({cur.ServiceName})",
                        ChangeSummaryAr = $"تغيّرت من ({old.StartType} / {old.Status}) إلى ({cur.StartType} / {cur.Status})."
                    });
                }
            }
        }

        // 4. تحديثات ويندوز الجديدة
        var prevUpdates = new HashSet<string>(previous.InstalledHotFixIds, StringComparer.OrdinalIgnoreCase);
        foreach (var kb in current.InstalledHotFixIds)
        {
            if (!prevUpdates.Contains(kb))
            {
                changes.Add(new SessionChangeItem
                {
                    CategoryAr = "تحديثات ويندوز",
                    ItemName = kb,
                    ChangeSummaryAr = "تحديث ويندوز جديد تم تثبيته منذ آخر مقارنة."
                });
            }
        }

        var summary = changes.Count == 0
            ? $"لم يُرصد أي تغيير ملحوظ منذ آخر مقارنة ({previous.CapturedAt:yyyy-MM-dd HH:mm})."
            : $"تم رصد {changes.Count} تغيير منذ آخر مقارنة ({previous.CapturedAt:yyyy-MM-dd HH:mm}).";

        return new SessionDiffResult
        {
            HasPreviousSnapshot = true,
            PreviousCapturedAt = previous.CapturedAt,
            CurrentCapturedAt = current.CapturedAt,
            Changes = changes,
            SummaryAr = summary
        };
    }
}
