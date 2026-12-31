using System.Text;
using System.Text.Json;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

/// <summary>
/// يولّد تقريراً تشخيصياً نصياً واحداً (UTF-8) خالياً تماماً من أي كلمات مرور أو أسرار
/// ليتمكن المستخدم من حفظه أو إرساله بسهولة لمن يدعمه.
/// </summary>
public sealed class DiagnosticReportService
{
    public async Task<string> BuildReportAsync(
        StorageService storageService,
        HardwareHealthService hardwareService,
        AppSettings settings,
        string appVersion,
        CancellationToken cancellationToken = default)
    {
        var drives = await storageService.GetDrivesSummaryAsync(cancellationToken);
        var disksHealth = await hardwareService.GetDisksHealthAsync(cancellationToken);
        var battery = await hardwareService.GetBatteryHealthAsync(cancellationToken);
        var updates = await GetWindowsUpdatesSummaryAsync(cancellationToken);
        var problemDevices = await GetProblemDevicesAsync(cancellationToken);

        return FormatReport(
            appVersion,
            DateTime.Now,
            Environment.OSVersion.VersionString,
            drives,
            disksHealth,
            battery,
            settings.ServiceBackups,
            settings.DisabledStartupBackups,
            settings.ScheduledRules,
            updates,
            problemDevices);
    }

    public static string FormatReport(
        string appVersion,
        DateTime generatedAt,
        string osDescription,
        List<DriveSummaryItem> drives,
        List<DiskHealthItem> disksHealth,
        BatteryHealthReport battery,
        List<ServiceBackupEntry> modifiedServices,
        List<DisabledStartupBackup> disabledStartups,
        List<ScheduledTaskRule> scheduledRules,
        List<WindowsUpdateHistoryItem> updates,
        List<DeviceProblemItem> problemDevices)
    {
        var sb = new StringBuilder();
        sb.AppendLine("============================================================");
        sb.AppendLine("التقرير التشخيصي — أداة صيانة النظام");
        sb.AppendLine("============================================================");
        sb.AppendLine($"تاريخ إنشاء التقرير: {generatedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"إصدار الأداة: {appVersion}");
        sb.AppendLine($"نظام التشغيل: {osDescription}");
        sb.AppendLine("ملاحظة أمان: هذا التقرير نص عادي لا يحتوي أي كلمات مرور أو مفاتيح أو أسرار.");
        sb.AppendLine();

        // 1. الأقراص والمساحة
        sb.AppendLine("1. الأقراص والمساحة:");
        if (drives.Count == 0)
        {
            sb.AppendLine("  - لا توجد بيانات أقراص متاحة.");
        }
        else
        {
            foreach (var d in drives)
            {
                sb.AppendLine($"  - القرص {d.Name} ({d.VolumeLabel}) | النوع: {d.MediaTypeAr} | المتاح: {ByteSizeFormatter.Format(d.FreeBytes)} من {ByteSizeFormatter.Format(d.TotalBytes)} (المستخدم: {d.UsedPercent:0.0}%)");
            }
        }
        sb.AppendLine();

        // 2. صحة الأقراص (SMART)
        sb.AppendLine("2. صحة الأقراص والتحذيرات المبكرة:");
        if (disksHealth.Count == 0)
        {
            sb.AppendLine("  - لم تتوفر قراءة صحة الأقراص من النظام.");
        }
        else
        {
            foreach (var d in disksHealth)
            {
                var tempStr = d.TemperatureC.HasValue ? $"{d.TemperatureC}°C" : "غير متاحة";
                var wearStr = d.WearPercent.HasValue ? $"{d.WearPercent}%" : "غير متاحة";
                var warnStr = d.HasEarlyWarning ? $"تحذير: {d.WarningReasonAr}" : "سليم — لا توجد تحذيرات";
                sb.AppendLine($"  - {d.FriendlyName} ({d.MediaTypeAr}) | السعة: {ByteSizeFormatter.Format(d.SizeBytes)} | الصحة: {d.HealthStatusAr} | الحرارة: {tempStr} | التآكل: {wearStr} | {warnStr}");
            }
        }
        sb.AppendLine();

        // 3. البطارية
        sb.AppendLine("3. حالة وصحة البطارية:");
        if (string.IsNullOrWhiteSpace(battery.SummaryAr))
        {
            sb.AppendLine("  - غير متاحة.");
        }
        else
        {
            foreach (var line in battery.SummaryAr.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
                sb.AppendLine($"  - {line}");
        }
        sb.AppendLine();

        // 4. الخدمات التي غيّرتها الأداة
        sb.AppendLine("4. الخدمات التي عدّلتها الأداة:");
        if (modifiedServices.Count == 0)
        {
            sb.AppendLine("  - لم تقم الأداة بتعديل أي خدمة حتى الآن.");
        }
        else
        {
            foreach (var s in modifiedServices)
            {
                sb.AppendLine($"  - {s.ServiceName} | الحالة الأصلية: {s.OriginalStartType} ({s.OriginalStatus}) | تاريخ التعديل: {s.BackedUpAt:yyyy-MM-dd HH:mm}");
            }
        }
        sb.AppendLine();

        // 5. برامج بدء التشغيل المعطّلة عبر الأداة
        sb.AppendLine("5. برامج بدء التشغيل المعطّلة عبر الأداة:");
        if (disabledStartups.Count == 0)
        {
            sb.AppendLine("  - لا توجد برامج معطّلة عبر الأداة حالياً.");
        }
        else
        {
            foreach (var st in disabledStartups)
            {
                sb.AppendLine($"  - {st.Name} | تاريخ التعطيل: {st.DisabledAt:yyyy-MM-dd HH:mm}");
            }
        }
        sb.AppendLine();

        // 6. المهام المجدولة
        sb.AppendLine("6. المهام المجدولة التي أنشأتها الأداة:");
        if (scheduledRules.Count == 0)
        {
            sb.AppendLine("  - لا توجد مهام مجدولة حالياً.");
        }
        else
        {
            foreach (var r in scheduledRules)
            {
                var state = r.IsEnabled ? "مفعّلة" : "متوقفة";
                var last = r.LastRunAt.HasValue ? r.LastRunAt.Value.ToString("yyyy-MM-dd HH:mm") : "لم تُنفّذ بعد";
                sb.AppendLine($"  - {r.Name} ({state}) | التوقيت: {r.GetFrequencySummaryAr()} | المهام: {r.GetActionsSummaryAr()} | آخر تنفيذ: {last}");
            }
        }
        sb.AppendLine();

        // 7. آخر تحديثات ويندوز وما فشل منها
        sb.AppendLine("7. آخر تحديثات ويندوز (المثبتة والفاشلة):");
        if (updates.Count == 0)
        {
            sb.AppendLine("  - لم تتوفر بيانات تحديثات ويندوز.");
        }
        else
        {
            var failed = updates.Where(u => u.IsFailed).ToList();
            var installed = updates.Where(u => !u.IsFailed).ToList();

            if (failed.Count > 0)
            {
                sb.AppendLine($"  [تحديثات فاشلة — عددها {failed.Count}]:");
                foreach (var u in failed)
                    sb.AppendLine($"    * {u.Title} | التاريخ: {u.InstalledOn} | الحالة: {u.StatusAr}");
            }
            else
            {
                sb.AppendLine("  - لا توجد تحديثات فاشلة مسجّلة مؤخراً.");
            }

            if (installed.Count > 0)
            {
                sb.AppendLine($"  [آخر التحديثات المثبتة — عددها {installed.Count}]:");
                foreach (var u in installed)
                    sb.AppendLine($"    * {(string.IsNullOrWhiteSpace(u.HotFixId) ? u.Title : $"{u.HotFixId} — {u.Title}")} | التاريخ: {u.InstalledOn}");
            }
        }
        sb.AppendLine();

        // 8. الأجهزة التي فيها مشكلة
        sb.AppendLine("8. الأجهزة التي بها مشكلة في إدارة الأجهزة:");
        if (problemDevices.Count == 0)
        {
            sb.AppendLine("  - لا توجد أجهزة بها أخطاء في إدارة الأجهزة.");
        }
        else
        {
            foreach (var dev in problemDevices)
            {
                sb.AppendLine($"  - {dev.Name} | رمز الخطأ: {dev.ErrorCode} ({dev.ErrorDescriptionAr})");
            }
        }

        sb.AppendLine("============================================================");
        return sb.ToString();
    }

    public async Task<List<WindowsUpdateHistoryItem>> GetWindowsUpdatesSummaryAsync(CancellationToken cancellationToken = default)
    {
        var list = new List<WindowsUpdateHistoryItem>();
        if (!OperatingSystem.IsWindows())
            return list;

        const string script = """
            $items = New-Object System.Collections.Generic.List[object]
            try {
                $hotfixes = Get-CimInstance -ClassName Win32_QuickFixEngineering -ErrorAction SilentlyContinue |
                    Sort-Object InstalledOn -Descending | Select-Object -First 10
                foreach ($hf in $hotfixes) {
                    $dt = if ($hf.InstalledOn) { ([datetime]$hf.InstalledOn).ToString('yyyy-MM-dd') } else { 'غير محدد' }
                    $items.Add([PSCustomObject]@{
                        HotFixId = [string]$hf.HotFixID
                        Title = [string]$hf.Description
                        InstalledOn = $dt
                        IsFailed = $false
                        StatusAr = 'مثبّت'
                    })
                }
            } catch {}

            try {
                $session = New-Object -ComObject Microsoft.Update.Session
                $searcher = $session.CreateUpdateSearcher()
                $total = $searcher.GetTotalHistoryCount()
                if ($total -gt 0) {
                    $take = [Math]::Min($total, 25)
                    $history = $searcher.QueryHistory(0, $take)
                    foreach ($h in $history) {
                        if ($h.ResultCode -eq 4 -or $h.ResultCode -eq 5) {
                            $items.Add([PSCustomObject]@{
                                HotFixId = ''
                                Title = [string]$h.Title
                                InstalledOn = $h.Date.ToString('yyyy-MM-dd HH:mm')
                                IsFailed = $true
                                StatusAr = if ($h.ResultCode -eq 4) { 'فشل التثبيت' } else { 'أُلغي' }
                            })
                        }
                    }
                }
            } catch {}

            $items | ConvertTo-Json -Compress
            """;

        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 30_000);
        if (!res.Success || string.IsNullOrWhiteSpace(res.StandardOutput))
            return list;

        var json = res.StandardOutput.Trim();
        if (!json.StartsWith('[')) json = $"[{json}]";

        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                list.Add(new WindowsUpdateHistoryItem
                {
                    HotFixId = el.TryGetProperty("HotFixId", out var id) ? id.GetString() ?? string.Empty : string.Empty,
                    Title = el.TryGetProperty("Title", out var t) ? t.GetString() ?? string.Empty : string.Empty,
                    InstalledOn = el.TryGetProperty("InstalledOn", out var d) ? d.GetString() ?? string.Empty : string.Empty,
                    IsFailed = el.TryGetProperty("IsFailed", out var f) && f.ValueKind == JsonValueKind.True,
                    StatusAr = el.TryGetProperty("StatusAr", out var s) ? s.GetString() ?? string.Empty : string.Empty
                });
            }
        }
        catch { }

        return list;
    }

    public async Task<List<DeviceProblemItem>> GetProblemDevicesAsync(CancellationToken cancellationToken = default)
    {
        var list = new List<DeviceProblemItem>();
        if (!OperatingSystem.IsWindows())
            return list;

        const string script = """
            Get-CimInstance -ClassName Win32_PnPEntity -ErrorAction SilentlyContinue |
            Where-Object { $_.ConfigManagerErrorCode -and $_.ConfigManagerErrorCode -ne 0 } |
            Select-Object Name, ConfigManagerErrorCode |
            ConvertTo-Json -Compress
            """;

        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 25_000);
        if (!res.Success || string.IsNullOrWhiteSpace(res.StandardOutput))
            return list;

        var json = res.StandardOutput.Trim();
        if (!json.StartsWith('[')) json = $"[{json}]";

        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var name = el.TryGetProperty("Name", out var n) ? n.GetString() ?? "جهاز غير معروف" : "جهاز غير معروف";
                int code = el.TryGetProperty("ConfigManagerErrorCode", out var c) && c.TryGetInt32(out var cv) ? cv : 0;
                if (code == 0) continue;

                list.Add(new DeviceProblemItem
                {
                    Name = name,
                    ErrorCode = code,
                    ErrorDescriptionAr = TranslateDeviceErrorCodeAr(code)
                });
            }
        }
        catch { }

        return list;
    }

    public static string TranslateDeviceErrorCodeAr(int errorCode) => errorCode switch
    {
        1 => "الجهاز غير مهيأ بشكل صحيح",
        10 => "تعذر بدء تشغيل الجهاز",
        12 => "لا توجد موارد كافية لتشغيل الجهاز",
        14 => "يتطلب إعادة تشغيل الجهاز ليعمل بشكل سليم",
        18 => "يحتاج إعادة تثبيت التعريف",
        22 => "الجهاز معطّل يدوياً من إدارة الأجهزة",
        28 => "التعريف غير مثبت لهذا الجهاز",
        31 => "الجهاز لا يعمل بشكل صحيح لتعذر تحميل التعريف",
        39 => "التعريف تالف أو مفقود",
        43 => "أوقف ويندوز الجهاز بسبب إبلاغه عن عطل",
        45 => "الجهاز غير متصل حالياً",
        52 => "تعذر التحقق من التوقيع الرقمي للتعريف",
        _ => "خطأ في تعريف أو عتاد الجهاز"
    };
}
