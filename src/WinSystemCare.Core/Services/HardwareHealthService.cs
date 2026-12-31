using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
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
            $smartFailCount = 0
            try {
                $smartRows = @(Get-CimInstance -Namespace root\wmi -ClassName MSStorageDriver_FailurePredictStatus -ErrorAction SilentlyContinue)
                $smartFailCount = ($smartRows | Where-Object { $_.PredictFailure -eq $true }).Count
            } catch {}

            Get-PhysicalDisk | ForEach-Object {
                $rel = $null
                try { $rel = $_ | Get-StorageReliabilityCounter -ErrorAction SilentlyContinue } catch {}
                $uncorr = 0
                if ($rel) {
                    if ($null -ne $rel.ReadErrorsUncorrected) { $uncorr += [int64]$rel.ReadErrorsUncorrected }
                    if ($null -ne $rel.WriteErrorsUncorrected) { $uncorr += [int64]$rel.WriteErrorsUncorrected }
                }
                [PSCustomObject]@{
                    FriendlyName = [string]$_.FriendlyName
                    MediaType = [string]$_.MediaType
                    HealthStatus = [string]$_.HealthStatus
                    OperationalStatus = [string]$_.OperationalStatus
                    Size = [int64]$_.Size
                    Temperature = if ($rel -and $rel.Temperature -gt 0) { [int]$rel.Temperature } else { -1 }
                    Wear = if ($rel -and $null -ne $rel.Wear) { [int]$rel.Wear } else { -1 }
                    UncorrectedErrors = $uncorr
                    AnyPredictFailure = ($smartFailCount -gt 0)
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
                long uncorr = el.TryGetProperty("UncorrectedErrors", out var u) && u.TryGetInt64(out var uv) ? uv : 0;
                bool predictFail = el.TryGetProperty("AnyPredictFailure", out var pf) && pf.ValueKind == JsonValueKind.True;

                int? tempVal = temp > 0 ? temp : null;
                int? wearVal = wear >= 0 ? wear : null;
                var warningReason = EvaluateDiskEarlyWarning(health, tempVal, wearVal, predictFail, uncorr);

                items.Add(new DiskHealthItem
                {
                    FriendlyName = name,
                    MediaTypeAr = media.Contains("SSD", StringComparison.OrdinalIgnoreCase) ? "قرص سريع (SSD)" :
                                  media.Contains("HDD", StringComparison.OrdinalIgnoreCase) ? "قرص صلب قياسي" :
                                  string.IsNullOrWhiteSpace(media) ? "غير محدد" : media,
                    HealthStatusAr = TranslateHealthAr(health),
                    OperationalStatusAr = TranslateOperationalAr(op),
                    SizeBytes = size,
                    TemperatureC = tempVal,
                    WearPercent = wearVal,
                    PredictFailure = predictFail,
                    UncorrectedErrors = uncorr,
                    WarningReasonAr = warningReason
                });
            }
        }
        catch { }

        return items;
    }

    public static string EvaluateDiskEarlyWarning(
        string rawHealthStatus,
        int? temperatureC,
        int? wearPercent,
        bool predictFailure,
        long uncorrectedErrors)
    {
        var reasons = new List<string>();

        if (predictFailure)
            reasons.Add("أبلغ القرص عن احتمال فشل وشيك — انسخ ملفاتك المهمة فوراً");

        if (rawHealthStatus.Equals("Unhealthy", StringComparison.OrdinalIgnoreCase))
            reasons.Add("الحالة الصحية للقرص غير سليمة — يُنصح بالنسخ الاحتياطي فوراً");
        else if (rawHealthStatus.Equals("Warning", StringComparison.OrdinalIgnoreCase))
            reasons.Add("القرص في حالة تحذير ويحتاج مراقبة ونسخاً احتياطياً");

        if (uncorrectedErrors > 0)
            reasons.Add($"تم رصد {uncorrectedErrors} خطأ قراءة أو كتابة غير مصحّح");

        if (wearPercent.HasValue && wearPercent.Value >= 85)
            reasons.Add($"نسبة تآكل القرص مرتفعة ({wearPercent.Value}%) واقترب من نهاية عمره الافتراضي");

        if (temperatureC.HasValue && temperatureC.Value >= 55)
            reasons.Add($"حرارة القرص مرتفعة ({temperatureC.Value}°C) — راجع التهوية");

        return string.Join("؛ ", reasons);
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

        // 1. قراءة النسبة الحالية وحالة الشحن من Win32_Battery + احتياطي root\wmi
        int charge = 0;
        int status = 0;
        bool hasBattery = false;
        long wmiDesign = 0;
        long wmiFull = 0;
        int wmiCycles = 0;

        const string script = """
            $bat = Get-CimInstance -ClassName Win32_Battery -ErrorAction SilentlyContinue | Select-Object -First 1
            if (-not $bat) {
                [PSCustomObject]@{ HasBattery = $false } | ConvertTo-Json -Compress
                exit 0
            }
            $static = Get-CimInstance -Namespace root\wmi -ClassName BatteryStaticData -ErrorAction SilentlyContinue | Where-Object { $_.DesignedCapacity -gt 0 } | Select-Object -First 1
            $full = Get-CimInstance -Namespace root\wmi -ClassName BatteryFullChargedCapacity -ErrorAction SilentlyContinue | Where-Object { $_.FullChargedCapacity -gt 0 } | Select-Object -First 1
            $cycles = Get-CimInstance -Namespace root\wmi -ClassName BatteryCycleCount -ErrorAction SilentlyContinue | Where-Object { $_.CycleCount -gt 0 } | Select-Object -First 1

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
        if (res.Success && !string.IsNullOrWhiteSpace(res.StandardOutput))
        {
            try
            {
                using var doc = JsonDocument.Parse(res.StandardOutput.Trim());
                var root = doc.RootElement;
                hasBattery = root.TryGetProperty("HasBattery", out var hb) && hb.GetBoolean();
                if (hasBattery)
                {
                    charge = root.TryGetProperty("ChargePercent", out var cp) && cp.TryGetInt32(out var cpv) ? cpv : 0;
                    status = root.TryGetProperty("BatteryStatus", out var bs) && bs.TryGetInt32(out var bsv) ? bsv : 0;
                    wmiDesign = root.TryGetProperty("DesignCapacity", out var dc) && dc.TryGetInt64(out var dcv) ? dcv : 0;
                    wmiFull = root.TryGetProperty("FullChargeCapacity", out var fc) && fc.TryGetInt64(out var fcv) ? fcv : 0;
                    wmiCycles = root.TryGetProperty("CycleCount", out var cc) && cc.TryGetInt32(out var ccv) ? ccv : 0;
                }
            }
            catch { }
        }

        // 2. قراءة البيانات الدقيقة من تقرير بطارية ويندوز الرسمي بصيغة XML (يعمل بكفاءة عالية على Dell Precision وغيرها)
        string? manufacturer = null;
        string? chemistry = null;
        long xmlDesign = 0;
        long xmlFull = 0;
        int xmlCycles = 0;

        var tempXmlPath = Path.Combine(Path.GetTempPath(), $"wsc_battery_{Guid.NewGuid():N}.xml");
        try
        {
            var repRes = await ProcessRunner.RunAsync("powercfg.exe", $"/batteryreport /xml /output \"{tempXmlPath}\"", cancellationToken, timeoutMs: 25_000);
            if (repRes.Success && File.Exists(tempXmlPath))
            {
                var xmlContent = await File.ReadAllTextAsync(tempXmlPath, cancellationToken);
                var parsed = ParseBatteryReportXml(xmlContent);
                if (parsed.FoundBattery)
                {
                    hasBattery = true;
                    xmlDesign = parsed.DesignCapacityMwh;
                    xmlFull = parsed.FullChargeCapacityMwh;
                    xmlCycles = parsed.CycleCount;
                    manufacturer = parsed.Manufacturer;
                    chemistry = parsed.Chemistry;
                }
            }
        }
        catch { }
        finally
        {
            try { if (File.Exists(tempXmlPath)) File.Delete(tempXmlPath); } catch { }
        }

        if (!hasBattery)
        {
            return new BatteryHealthReport
            {
                HasBattery = false,
                SummaryAr = "لا توجد بطارية متصلة (جهاز كمبيوتر مكتبي أو البطارية غير مركّبة)."
            };
        }

        long design = xmlDesign > 0 ? xmlDesign : wmiDesign;
        long full = xmlFull > 0 ? xmlFull : wmiFull;
        int cycles = xmlCycles > 0 ? xmlCycles : wmiCycles;

        var powerStatusAr = TranslateBatteryStatusAr(status);
        var report = new BatteryHealthReport
        {
            HasBattery = true,
            ChargePercent = charge,
            PowerStatusAr = powerStatusAr,
            DesignCapacityMwh = design,
            FullChargeCapacityMwh = full,
            CycleCount = cycles
        };

        var lines = new List<string>
        {
            $"الشحن الحالي: {charge}% ({powerStatusAr})"
        };

        if (!string.IsNullOrWhiteSpace(manufacturer) || !string.IsNullOrWhiteSpace(chemistry))
        {
            var infoParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(manufacturer)) infoParts.Add($"الشركة المصنّعة: {manufacturer}");
            if (!string.IsNullOrWhiteSpace(chemistry)) infoParts.Add($"النوع: {chemistry}");
            lines.Add(string.Join(" | ", infoParts));
        }

        if (design > 0 && full > 0)
        {
            lines.Add($"السعة التصميمية الأصلية: {design:N0} mWh | سعة الشحن الكامل الحالية: {full:N0} mWh");
            lines.Add($"صحة البطارية: {report.HealthPercent:0.0}% (نسبة التدهور: {report.WearPercent:0.0}%)");
            if (report.WearPercent >= 40)
                lines.Add("تنبيه مبكر: نسبة تدهور البطارية مرتفعة وقد تلاحظ قِصَر مدة التشغيل أو حاجة لاستبدالها قريباً.");
        }
        else
        {
            lines.Add("السعة التصميمية غير متاحة من تعريف البطارية.");
        }

        lines.Add(cycles > 0 ? $"عدد دورات الشحن: {cycles}" : "عدد دورات الشحن: غير مسجّل من متحكم البطارية.");

        return new BatteryHealthReport
        {
            HasBattery = true,
            ChargePercent = charge,
            PowerStatusAr = powerStatusAr,
            DesignCapacityMwh = design,
            FullChargeCapacityMwh = full,
            CycleCount = cycles,
            SummaryAr = string.Join(Environment.NewLine, lines)
        };
    }

    public static (bool FoundBattery, long DesignCapacityMwh, long FullChargeCapacityMwh, int CycleCount, string? Manufacturer, string? Chemistry) ParseBatteryReportXml(string xmlContent)
    {
        if (string.IsNullOrWhiteSpace(xmlContent))
            return (false, 0, 0, 0, null, null);

        try
        {
            var doc = XDocument.Parse(xmlContent);
            var batteries = doc.Descendants()
                .Where(e => e.Name.LocalName.Equals("Battery", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (batteries.Count == 0)
                return (false, 0, 0, 0, null, null);

            long totalDesign = 0;
            long totalFull = 0;
            int maxCycles = 0;
            string? manufacturer = null;
            string? chemistry = null;

            foreach (var b in batteries)
            {
                long d = ParseLongElement(b, "DesignCapacity");
                long f = ParseLongElement(b, "FullChargeCapacity");
                int c = (int)ParseLongElement(b, "CycleCount");

                if (d > 0) totalDesign += d;
                if (f > 0) totalFull += f;
                if (c > maxCycles) maxCycles = c;

                if (string.IsNullOrWhiteSpace(manufacturer))
                    manufacturer = b.Elements().FirstOrDefault(x => x.Name.LocalName.Equals("Manufacturer", StringComparison.OrdinalIgnoreCase))?.Value.Trim();
                if (string.IsNullOrWhiteSpace(chemistry))
                    chemistry = b.Elements().FirstOrDefault(x => x.Name.LocalName.Equals("Chemistry", StringComparison.OrdinalIgnoreCase))?.Value.Trim();
            }

            return (true, totalDesign, totalFull, maxCycles, manufacturer, chemistry);
        }
        catch
        {
            return (false, 0, 0, 0, null, null);
        }
    }

    private static long ParseLongElement(XElement parent, string localName)
    {
        var raw = parent.Elements().FirstOrDefault(x => x.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase))?.Value.Trim();
        return long.TryParse(raw, out var val) ? val : 0;
    }

    public async Task<List<PowerPlanItem>> GetPowerPlansAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return [];

        // 1. المصدر الرسمي الموثوق والمقاوم لمشاكل الترميز العربي: Win32_PowerPlan عبر CIM
        const string cimScript = """
            Get-CimInstance -Namespace root\cimv2\power -ClassName Win32_PowerPlan -ErrorAction SilentlyContinue |
            Select-Object InstanceID, ElementName, IsActive |
            ConvertTo-Json -Compress
            """;

        var cimRes = await ProcessRunner.RunPowerShellAsync(cimScript, cancellationToken, timeoutMs: 25_000);
        if (cimRes.Success && !string.IsNullOrWhiteSpace(cimRes.StandardOutput))
        {
            var fromCim = ParsePowerPlansCimJson(cimRes.StandardOutput);
            if (fromCim.Count > 0)
                return fromCim;
        }

        // 2. بديل احتياطي عبر PowerShell + powercfg /list مع ضمان ترميز UTF-8
        var psRes = await ProcessRunner.RunPowerShellAsync("powercfg.exe /list", cancellationToken, timeoutMs: 20_000);
        if (psRes.Success && !string.IsNullOrWhiteSpace(psRes.StandardOutput))
        {
            var fromPs = ParsePowerPlansOutput(psRes.StandardOutput);
            if (fromPs.Count > 0)
                return fromPs;
        }

        var directRes = await ProcessRunner.RunAsync("powercfg.exe", "/list", cancellationToken, timeoutMs: 20_000);
        return directRes.Success ? ParsePowerPlansOutput(directRes.StandardOutput) : [];
    }

    public static List<PowerPlanItem> ParsePowerPlansCimJson(string jsonOutput)
    {
        var list = new List<PowerPlanItem>();
        if (string.IsNullOrWhiteSpace(jsonOutput))
            return list;

        var json = jsonOutput.Trim();
        if (!json.StartsWith('[')) json = $"[{json}]";

        var guidRegex = new Regex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var instId = el.TryGetProperty("InstanceID", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
                var name = el.TryGetProperty("ElementName", out var nameProp) ? nameProp.GetString()?.Trim() ?? string.Empty : string.Empty;
                bool isActive = el.TryGetProperty("IsActive", out var actProp) && actProp.ValueKind == JsonValueKind.True;

                var match = guidRegex.Match(instId);
                if (!match.Success)
                    continue;

                list.Add(new PowerPlanItem
                {
                    Guid = match.Value,
                    Name = string.IsNullOrWhiteSpace(name) ? match.Value : name,
                    IsActive = isActive
                });
            }
        }
        catch { }

        return list;
    }

    public static List<PowerPlanItem> ParsePowerPlansOutput(string output)
    {
        var list = new List<PowerPlanItem>();
        if (string.IsNullOrWhiteSpace(output)) return list;

        var guidRegex = new Regex(@"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})");
        var parenRegex = new Regex(@"\(([^)]+)\)");

        foreach (var line in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var gMatch = guidRegex.Match(line);
            if (!gMatch.Success) continue;

            var afterGuid = line[(gMatch.Index + gMatch.Length)..];
            var pMatch = parenRegex.Match(afterGuid);
            var name = pMatch.Success ? pMatch.Groups[1].Value.Trim() : gMatch.Value;
            bool isActive = line.Contains('*');

            list.Add(new PowerPlanItem
            {
                Guid = gMatch.Value,
                Name = string.IsNullOrWhiteSpace(name) ? gMatch.Value : name,
                IsActive = isActive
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
                    ? "تم تفعيل وضع الإسبات بنجاح."
                    : "تم تعطيل وضع الإسبات وحذف ملفه بنجاح لتوفير مساحة على القرص."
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

    private static string TranslateBatteryStatusAr(int status) => status switch
    {
        2 => "متصل بالشاحن (مكتمل أو ثابت)",
        3 => "مشحون بالكامل",
        4 => "البطارية منخفضة",
        5 => "البطارية منخفضة جداً",
        6 => "متصل بالشاحن — قيد الشحن",
        7 => "متصل بالشاحن — قيد الشحن (مرتفع)",
        8 => "متصل بالشاحن — قيد الشحن (منخفض)",
        9 => "متصل بالشاحن — قيد الشحن (حرج)",
        11 => "شحن جزئي",
        _ => "يعمل على البطارية"
    };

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
