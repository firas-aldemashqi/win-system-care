using System.Text.Json;
using System.Text.RegularExpressions;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Native;

namespace WinSystemCare.Core.Services;

public sealed class HardwareHealthService
{
    public async Task<List<DiskHealthItem>> GetDisksHealthAsync(CancellationToken cancellationToken = default)
    {
        var items = new List<DiskHealthItem>();
        if (!OperatingSystem.IsWindows())
            return items;

        const string script = """
            Get-PhysicalDisk | ForEach-Object {
                $rel = $null
                try { $rel = $_ | Get-StorageReliabilityCounter -ErrorAction SilentlyContinue } catch {}
                [PSCustomObject]@{
                    FriendlyName = [string]$_.FriendlyName
                    MediaType = [string]$_.MediaType
                    HealthStatus = [string]$_.HealthStatus
                    OperationalStatus = [string]$_.OperationalStatus
                    Size = [int64]$_.Size
                    Temperature = if ($rel -and $rel.Temperature -gt 0) { [int]$rel.Temperature } else { -1 }
                    Wear = if ($rel -and $null -ne $rel.Wear) { [int]$rel.Wear } else { -1 }
                }
            } | ConvertTo-Json -Compress
            """;

        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 30_000);
        if (!res.Success || string.IsNullOrWhiteSpace(res.StandardOutput))
            return items;

        var json = res.StandardOutput.Trim();
        if (!json.StartsWith('[')) json = $"[{json}]";

        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var name = el.TryGetProperty("FriendlyName", out var n) ? n.GetString() ?? "قرص غير معروف" : "قرص غير معروف";
                var media = el.TryGetProperty("MediaType", out var m) ? m.GetString() ?? string.Empty : string.Empty;
                var health = el.TryGetProperty("HealthStatus", out var h) ? h.GetString() ?? string.Empty : string.Empty;
                var op = el.TryGetProperty("OperationalStatus", out var o) ? o.GetString() ?? string.Empty : string.Empty;
                long size = el.TryGetProperty("Size", out var s) && s.TryGetInt64(out var sv) ? sv : 0;
                int temp = el.TryGetProperty("Temperature", out var t) && t.TryGetInt32(out var tv) ? tv : -1;
                int wear = el.TryGetProperty("Wear", out var w) && w.TryGetInt32(out var wv) ? wv : -1;

                items.Add(new DiskHealthItem
                {
                    FriendlyName = name,
                    MediaTypeAr = media.Contains("SSD", StringComparison.OrdinalIgnoreCase) ? "SSD" :
                                  media.Contains("HDD", StringComparison.OrdinalIgnoreCase) ? "HDD" : media,
                    HealthStatusAr = TranslateHealthAr(health),
                    OperationalStatusAr = TranslateOperationalAr(op),
                    SizeBytes = size,
                    TemperatureC = temp > 0 ? temp : null,
                    WearPercent = wear >= 0 ? wear : null
                });
            }
        }
        catch { }

        return items;
    }

    public async Task<BatteryHealthReport> GetBatteryHealthAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new BatteryHealthReport
            {
                HasBattery = false,
                SummaryAr = "تقرير البطارية متاح على أجهزة ويندوز المزوّدة ببطارية."
            };
        }

        const string script = """
            $bat = Get-CimInstance -ClassName Win32_Battery -ErrorAction SilentlyContinue | Select-Object -First 1
            if (-not $bat) {
                [PSCustomObject]@{ HasBattery = $false } | ConvertTo-Json -Compress
                exit 0
            }
            $static = Get-CimInstance -Namespace root\wmi -ClassName BatteryStaticData -ErrorAction SilentlyContinue | Select-Object -First 1
            $full = Get-CimInstance -Namespace root\wmi -ClassName BatteryFullChargedCapacity -ErrorAction SilentlyContinue | Select-Object -First 1
            $cycles = Get-CimInstance -Namespace root\wmi -ClassName BatteryCycleCount -ErrorAction SilentlyContinue | Select-Object -First 1

            [PSCustomObject]@{
                HasBattery = $true
                ChargePercent = [int]$bat.EstimatedChargeRemaining
                BatteryStatus = [int]$bat.BatteryStatus
                DesignCapacity = if ($static) { [int64]$static.DesignedCapacity } else { 0 }
                FullChargeCapacity = if ($full) { [int64]$full.FullChargedCapacity } else { 0 }
                CycleCount = if ($cycles) { [int]$cycles.CycleCount } else { 0 }
            } | ConvertTo-Json -Compress
            """;

        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 25_000);
        if (!res.Success || string.IsNullOrWhiteSpace(res.StandardOutput))
        {
            return new BatteryHealthReport { HasBattery = false, SummaryAr = "تعذرت قراءة بيانات البطارية أو أن الجهاز مكتبي بدون بطارية." };
        }

        try
        {
            using var doc = JsonDocument.Parse(res.StandardOutput.Trim());
            var root = doc.RootElement;
            bool hasBattery = root.TryGetProperty("HasBattery", out var hb) && hb.GetBoolean();
            if (!hasBattery)
            {
                return new BatteryHealthReport
                {
                    HasBattery = false,
                    SummaryAr = "لا توجد بطارية متصلة (جهاز كمبيوتر مكتبي أو البطارية غير مركّبة)."
                };
            }

            int charge = root.TryGetProperty("ChargePercent", out var cp) && cp.TryGetInt32(out var cpv) ? cpv : 0;
            int status = root.TryGetProperty("BatteryStatus", out var bs) && bs.TryGetInt32(out var bsv) ? bsv : 0;
            long design = root.TryGetProperty("DesignCapacity", out var dc) && dc.TryGetInt64(out var dcv) ? dcv : 0;
            long full = root.TryGetProperty("FullChargeCapacity", out var fc) && fc.TryGetInt64(out var fcv) ? fcv : 0;
            int cycles = root.TryGetProperty("CycleCount", out var cc) && cc.TryGetInt32(out var ccv) ? ccv : 0;

            var powerStatusAr = status == 2 ? "متصل بالشاحن / قيد الشحن" : "يعمل على البطارية";
            var report = new BatteryHealthReport
            {
                HasBattery = true,
                ChargePercent = charge,
                PowerStatusAr = powerStatusAr,
                DesignCapacityMwh = design,
                FullChargeCapacityMwh = full,
                CycleCount = cycles
            };

            var capLine = design > 0 && full > 0
                ? $"السعة الأصلية: {design:N0} mWh | السعة الفعلية الحالية: {full:N0} mWh | صحة البطارية: {report.HealthPercent:0.0}% (نسبة التآكل: {report.WearPercent:0.0}%)"
                : "السعة التصميمية غير متاحة من تعريف البطارية.";

            var cycleLine = cycles > 0 ? $"عدد دورات الشحن: {cycles}" : "عدد دورات الشحن غير متاح من العتاد.";

            return new BatteryHealthReport
            {
                HasBattery = true,
                ChargePercent = charge,
                PowerStatusAr = powerStatusAr,
                DesignCapacityMwh = design,
                FullChargeCapacityMwh = full,
                CycleCount = cycles,
                SummaryAr = $"الشحن الحالي: {charge}% ({powerStatusAr}){Environment.NewLine}{capLine}{Environment.NewLine}{cycleLine}"
            };
        }
        catch
        {
            return new BatteryHealthReport { HasBattery = false, SummaryAr = "تعذر تحليل تقرير البطارية." };
        }
    }

    public async Task<List<PowerPlanItem>> GetPowerPlansAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return [];

        var res = await ProcessRunner.RunAsync("powercfg.exe", "/list", cancellationToken, timeoutMs: 20_000);
        return res.Success ? ParsePowerPlansOutput(res.StandardOutput) : [];
    }

    public static List<PowerPlanItem> ParsePowerPlansOutput(string output)
    {
        var list = new List<PowerPlanItem>();
        if (string.IsNullOrWhiteSpace(output)) return list;

        var regex = new Regex(@"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\s+\(([^)]+)\)(\s*\*)?");
        foreach (var line in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var match = regex.Match(line);
            if (!match.Success) continue;

            list.Add(new PowerPlanItem
            {
                Guid = match.Groups[1].Value,
                Name = match.Groups[2].Value.Trim(),
                IsActive = !string.IsNullOrWhiteSpace(match.Groups[3].Value)
            });
        }

        return list;
    }

    public async Task<OperationOutcome> SetActivePowerPlanAsync(PowerPlanItem plan, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "تغيير خطط الطاقة متاح على ويندوز فقط." };

        var res = await ProcessRunner.RunAsync("powercfg.exe", $"/setactive {plan.Guid}", cancellationToken, timeoutMs: 20_000);
        return res.Success
            ? new OperationOutcome { Success = true, MessageAr = $"تم تفعيل خطة الطاقة ({plan.Name}) بنجاح." }
            : new OperationOutcome { Success = false, MessageAr = $"تعذر تفعيل خطة الطاقة ({plan.Name}).", TechnicalDetails = res.StandardError };
    }

    public (bool IsEnabled, long FileSizeBytes) GetHibernationStatus()
    {
        if (!OperatingSystem.IsWindows())
            return (false, 0);

        var sysDrive = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
        var hiberPath = Path.Combine(sysDrive, "hiberfil.sys");
        try
        {
            if (File.Exists(hiberPath))
            {
                var fi = new FileInfo(hiberPath);
                return (true, fi.Length);
            }
        }
        catch { }

        return (false, 0);
    }

    public async Task<OperationOutcome> SetHibernationAsync(bool enable, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "إدارة ملف الإسبات متاحة على ويندوز فقط." };

        var arg = enable ? "/h on" : "/h off";
        var res = await ProcessRunner.RunAsync("powercfg.exe", arg, cancellationToken, timeoutMs: 30_000);
        return res.Success
            ? new OperationOutcome
            {
                Success = true,
                MessageAr = enable
                    ? "تم تفعيل وضع الإسبات وإنشاء ملف hiberfil.sys."
                    : "تم تعطيل وضع الإسبات وحذف ملف hiberfil.sys بنجاح لتوفير مساحة القرص."
            }
            : new OperationOutcome
            {
                Success = false,
                MessageAr = "تعذر تغيير حالة ملف الإسبات (تأكد من صلاحيات المسؤول).",
                TechnicalDetails = res.StandardError
            };
    }

    public async Task<List<RestorePointItem>> GetRestorePointsAsync(CancellationToken cancellationToken = default)
    {
        var list = new List<RestorePointItem>();
        if (!OperatingSystem.IsWindows())
            return list;

        const string script = """
            Get-ComputerRestorePoint -ErrorAction SilentlyContinue | ForEach-Object {
                $dt = try { [System.Management.ManagementDateTimeConverter]::ToDateTime($_.CreationTime).ToString('o') } catch { '' }
                [PSCustomObject]@{
                    SequenceNumber = [int]$_.SequenceNumber
                    Description = [string]$_.Description
                    CreationTime = $dt
                    RestorePointType = [int]$_.RestorePointType
                }
            } | ConvertTo-Json -Compress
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
                int seq = el.TryGetProperty("SequenceNumber", out var s) && s.TryGetInt32(out var sv) ? sv : 0;
                var desc = el.TryGetProperty("Description", out var d) ? d.GetString() ?? "نقطة استعادة" : "نقطة استعادة";
                var dtStr = el.TryGetProperty("CreationTime", out var ct) ? ct.GetString() : null;
                int typeId = el.TryGetProperty("RestorePointType", out var rt) && rt.TryGetInt32(out var rtv) ? rtv : 0;

                DateTime.TryParse(dtStr, out var createdAt);
                list.Add(new RestorePointItem
                {
                    SequenceNumber = seq,
                    Description = desc,
                    CreatedAt = createdAt,
                    RestorePointTypeAr = TranslateRestorePointTypeAr(typeId)
                });
            }
        }
        catch { }

        return list.OrderByDescending(r => r.SequenceNumber).ToList();
    }

    public OperationOutcome DeleteRestorePoint(int sequenceNumber)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "حذف نقاط الاستعادة متاح على ويندوز فقط." };

        bool ok = WindowsNative.RemoveRestorePointBySequenceNumber(sequenceNumber);
        return ok
            ? new OperationOutcome { Success = true, MessageAr = $"تم حذف نقطة الاستعادة رقم ({sequenceNumber}) بنجاح." }
            : new OperationOutcome { Success = false, MessageAr = $"تعذر حذف نقطة الاستعادة رقم ({sequenceNumber})." };
    }

    private static string TranslateHealthAr(string status) => status.ToLowerInvariant() switch
    {
        "healthy" => "سليم",
        "warning" => "تحذير — يُنصح بالنسخ الاحتياطي",
        "unhealthy" => "خطر — يرجى نسخ ملفاتك فوراً",
        _ => string.IsNullOrWhiteSpace(status) ? "غير معروف" : status
    };

    private static string TranslateOperationalAr(string status) => status.ToLowerInvariant() switch
    {
        "ok" => "يعمل بشكل طبيعي",
        "degraded" => "أداء منخفض",
        "error" => "خطأ",
        _ => string.IsNullOrWhiteSpace(status) ? "طبيعي" : status
    };

    private static string TranslateRestorePointTypeAr(int typeId) => typeId switch
    {
        0 => "تثبيت برنامج",
        1 => "إلغاء تثبيت برنامج",
        10 => "تثبيت تعريف",
        12 => "تعديل إعدادات",
        _ => "نقطة نظام"
    };
}
