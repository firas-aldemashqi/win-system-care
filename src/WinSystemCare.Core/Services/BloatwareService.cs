using System.Text.Json;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Native;
using WinSystemCare.Core.Safety;

namespace WinSystemCare.Core.Services;

public sealed class BloatwareService
{
    private readonly RestorePointService _restorePointService;

    public BloatwareService(RestorePointService restorePointService)
    {
        _restorePointService = restorePointService;
    }

    public async Task<List<WindowsAppItem>> GetInstalledAppsAsync(bool includeProtected = false, CancellationToken cancellationToken = default)
    {
        var items = new List<WindowsAppItem>();
        if (!OperatingSystem.IsWindows())
            return items;

        // نجمع الأسماء الفعلية المعروضة للمستخدم من قائمة ابدأ (Get-StartApps) ومن AppxManifest.xml
        const string script = """
            $startMap = @{}
            try {
                Get-StartApps | ForEach-Object {
                    if ($_.AppID -match '^([^!]+)!') {
                        $fam = $matches[1]
                        if (-not $startMap.ContainsKey($fam) -and -not [string]::IsNullOrWhiteSpace($_.Name)) {
                            $startMap[$fam] = [string]$_.Name
                        }
                    }
                }
            } catch {}

            Get-AppxPackage | Where-Object { -not $_.IsFramework -and -not $_.NonRemovable } | ForEach-Object {
                $pkg = $_
                $startName = if ($pkg.PackageFamilyName -and $startMap.ContainsKey($pkg.PackageFamilyName)) { $startMap[$pkg.PackageFamilyName] } else { '' }
                $manifestDisplay = ''
                $visualDisplay = ''
                try {
                    if ($pkg.InstallLocation) {
                        $manifestPath = Join-Path $pkg.InstallLocation 'AppxManifest.xml'
                        if (Test-Path $manifestPath) {
                            [xml]$xml = Get-Content -LiteralPath $manifestPath -Encoding UTF8 -ErrorAction SilentlyContinue
                            if ($xml.Package.Properties.DisplayName) {
                                $manifestDisplay = [string]$xml.Package.Properties.DisplayName
                            }
                            $appNode = $xml.Package.Applications.Application | Select-Object -First 1
                            if ($appNode -and $appNode.VisualElements -and $appNode.VisualElements.DisplayName) {
                                $visualDisplay = [string]$appNode.VisualElements.DisplayName
                            }
                        }
                    }
                } catch {}

                [PSCustomObject]@{
                    Name = [string]$pkg.Name
                    PackageFullName = [string]$pkg.PackageFullName
                    Publisher = [string]$pkg.Publisher
                    Version = [string]$pkg.Version
                    StartAppName = $startName
                    ManifestDisplayName = $manifestDisplay
                    VisualDisplayName = $visualDisplay
                }
            } | ConvertTo-Json -Compress
            """;

        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 90_000);
        if (!res.Success || string.IsNullOrWhiteSpace(res.StandardOutput))
            return items;

        var json = res.StandardOutput.Trim();
        if (!json.StartsWith('[')) json = $"[{json}]";

        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var name = el.TryGetProperty("Name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
                var fullName = el.TryGetProperty("PackageFullName", out var f) ? f.GetString() ?? string.Empty : string.Empty;
                var publisher = el.TryGetProperty("Publisher", out var p) ? p.GetString() ?? string.Empty : string.Empty;
                var version = el.TryGetProperty("Version", out var v) ? v.GetString() ?? string.Empty : string.Empty;
                var startAppName = el.TryGetProperty("StartAppName", out var sa) ? sa.GetString() : null;
                var manifestDisplay = el.TryGetProperty("ManifestDisplayName", out var md) ? md.GetString() : null;
                var visualDisplay = el.TryGetProperty("VisualDisplayName", out var vd) ? vd.GetString() : null;

                if (string.IsNullOrWhiteSpace(name))
                    continue;

                var decision = SafetyPolicy.EvaluateAppPackage(name, out var catalogDisplayNameAr, out var descAr);
                if (decision.Level == SafetyLevel.Protected && !includeProtected)
                    continue;

                var bestDisplayName = ResolveAppDisplayName(
                    name,
                    fullName,
                    catalogDisplayNameAr,
                    SafetyPolicy.HasCuratedAppName(name),
                    startAppName,
                    visualDisplay,
                    manifestDisplay);

                items.Add(new WindowsAppItem
                {
                    PackageName = name,
                    PackageFullName = fullName,
                    DisplayNameAr = bestDisplayName,
                    DescriptionAr = descAr,
                    Publisher = publisher,
                    Version = version,
                    Safety = decision.Level,
                    SafetyReasonAr = decision.ReasonAr
                });
            }
        }
        catch { }

        return items
            .OrderBy(i => i.Safety)
            .ThenBy(i => i.DisplayNameAr, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// يختار أفضل اسم فعلي ومقروء للتطبيق بالتسلسل:
    /// 1. الاسم العربي المعتمد لتطبيقات ويندوز المعروفة
    /// 2. الاسم الفعلي من قائمة ابدأ (Get-StartApps)
    /// 3. الاسم الفعلي من VisualElements / Properties في AppxManifest.xml (مع فك ms-resource عبر Windows API)
    /// 4. تنظيف اسم الحزمة وإزالة البادئات الرقمية كحل أخير
    /// </summary>
    public static string ResolveAppDisplayName(
        string packageName,
        string packageFullName,
        string catalogDisplayNameAr,
        bool hasCuratedCatalogName,
        string? startAppName,
        string? visualDisplayName,
        string? manifestDisplayName)
    {
        if (hasCuratedCatalogName && !string.IsNullOrWhiteSpace(catalogDisplayNameAr))
            return catalogDisplayNameAr;

        if (IsUsableDisplayName(startAppName))
            return startAppName!.Trim();

        foreach (var candidate in new[] { visualDisplayName, manifestDisplayName })
        {
            if (string.IsNullOrWhiteSpace(candidate))
                continue;

            var trimmed = candidate.Trim();
            if (trimmed.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
            {
                var resolved = WindowsNative.ResolveAppxResourceString(packageFullName, packageName, trimmed);
                if (IsUsableDisplayName(resolved))
                    return resolved!.Trim();
            }
            else if (IsUsableDisplayName(trimmed))
            {
                return trimmed;
            }
        }

        return SafetyPolicy.CleanFallbackAppName(packageName);
    }

    private static bool IsUsableDisplayName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var trimmed = value.Trim();
        if (trimmed.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
            return false;

        if (Guid.TryParse(trimmed, out _))
            return false;

        // تجاهل القيم التي ما زالت تشبه معرّف حزمة رقمي مثل 5319275A.WhatsAppDesktop
        if (System.Text.RegularExpressions.Regex.IsMatch(trimmed, @"^[0-9A-Fa-f]{6,}\."))
            return false;

        return true;
    }

    public async Task<OperationOutcome> RemoveAppAsync(
        WindowsAppItem app,
        bool removeProvisionedForAllUsers,
        bool confirmedCaution,
        bool createRestorePoint,
        CancellationToken cancellationToken = default)
    {
        var decision = SafetyPolicy.EvaluateAppPackage(app.PackageName, out _, out _);
        if (!decision.CanExecute)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = decision.WarningMessageAr
            };
        }

        if (decision.RequiresConfirmation && !confirmedCaution)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = $"يتطلب حذف ({app.DisplayNameAr}) تأكيداً صريحاً: {decision.WarningMessageAr}"
            };
        }

        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome { Success = false, MessageAr = "حذف تطبيقات ويندوز متاح على نظام ويندوز فقط." };
        }

        if (createRestorePoint)
        {
            var rpRes = await _restorePointService.CreateRestorePointAsync($"قبل حذف التطبيق {app.PackageName}", cancellationToken);
            if (!rpRes.Success)
            {
                return new OperationOutcome
                {
                    Success = false,
                    MessageAr = $"تم إيقاف الحذف لأن إنشاء نقطة الاستعادة لم ينجح: {rpRes.MessageAr}",
                    TechnicalDetails = rpRes.TechnicalDetails
                };
            }
        }

        var safeFull = app.PackageFullName.Replace("'", "''");
        var safeName = app.PackageName.Replace("'", "''");

        var script = removeProvisionedForAllUsers
            ? $$"""
                $errors = @()
                $pkgs = @(Get-AppxPackage -AllUsers -Name '{{safeName}}' -ErrorAction SilentlyContinue)
                foreach ($pkg in $pkgs) {
                    try { Remove-AppxPackage -Package $pkg.PackageFullName -AllUsers -ErrorAction Stop }
                    catch { $errors += $_.Exception.Message }
                }
                $prov = @(Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -eq '{{safeName}}' })
                foreach ($p in $prov) {
                    try { Remove-AppxProvisionedPackage -Online -PackageName $p.PackageName -ErrorAction Stop | Out-Null }
                    catch { $errors += $_.Exception.Message }
                }
                $stillInstalled = @(Get-AppxPackage -Name '{{safeName}}' -ErrorAction SilentlyContinue)
                if ($stillInstalled.Count -gt 0 -or $errors.Count -gt 0) {
                    Write-Error ($errors -join '; ')
                    exit 1
                }
                """
            : $"Remove-AppxPackage -Package '{safeFull}' -ErrorAction Stop";

        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 120_000);
        return res.Success
            ? new OperationOutcome { Success = true, MessageAr = $"تمت إزالة التطبيق ({app.DisplayNameAr}) بنجاح." }
            : new OperationOutcome { Success = false, MessageAr = $"تعذرت إزالة التطبيق ({app.DisplayNameAr}) بالكامل.", TechnicalDetails = res.StandardError };
    }

    public async Task<List<WindowsServiceItem>> GetWindowsServicesAsync(
        bool onlyCuratedOptional = true,
        bool includeProtected = false,
        CancellationToken cancellationToken = default)
    {
        var items = new List<WindowsServiceItem>();
        if (!OperatingSystem.IsWindows())
            return items;

        const string script = """
            Get-CimInstance Win32_Service |
            Select-Object Name, DisplayName, State, StartMode |
            ConvertTo-Json -Compress
            """;

        var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 45_000);
        if (!res.Success || string.IsNullOrWhiteSpace(res.StandardOutput))
            return items;

        var json = res.StandardOutput.Trim();
        if (!json.StartsWith('[')) json = $"[{json}]";

        var curated = SafetyPolicy.GetKnownOptionalServiceNames();

        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var name = el.TryGetProperty("Name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
                var display = el.TryGetProperty("DisplayName", out var d) ? d.GetString() ?? name : name;
                var state = el.TryGetProperty("State", out var s) ? s.GetString() ?? string.Empty : string.Empty;
                var startMode = el.TryGetProperty("StartMode", out var m) ? m.GetString() ?? string.Empty : string.Empty;

                if (string.IsNullOrWhiteSpace(name))
                    continue;

                var decision = SafetyPolicy.EvaluateWindowsService(name, out var descAr);

                if (decision.Level == SafetyLevel.Protected && !includeProtected)
                    continue;

                if (onlyCuratedOptional && !curated.Contains(name, StringComparer.OrdinalIgnoreCase))
                    continue;

                items.Add(new WindowsServiceItem
                {
                    ServiceName = name,
                    DisplayName = display,
                    DescriptionAr = descAr,
                    Status = TranslateServiceStateAr(state),
                    StartType = TranslateStartModeAr(startMode),
                    Safety = decision.Level,
                    SafetyReasonAr = decision.ReasonAr
                });
            }
        }
        catch { }

        return items
            .OrderBy(i => i.Safety)
            .ThenBy(i => i.ServiceName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<OperationOutcome> SetServiceStartTypeAsync(
        WindowsServiceItem service,
        string targetStartType,
        bool confirmedCaution,
        AppSettings settings,
        SettingsStore settingsStore,
        bool createRestorePoint,
        CancellationToken cancellationToken = default)
    {
        var decision = SafetyPolicy.EvaluateWindowsService(service.ServiceName, out _);
        if (!decision.CanExecute)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = decision.WarningMessageAr
            };
        }

        if (decision.RequiresConfirmation && !confirmedCaution)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = $"يتطلب تعديل الخدمة ({service.ServiceName}) تأكيداً صريحاً: {decision.WarningMessageAr}"
            };
        }

        var scStartArg = targetStartType.ToLowerInvariant() switch
        {
            "disabled" => "disabled",
            "manual" or "demand" => "demand",
            "auto" or "automatic" => "auto",
            _ => "demand"
        };

        // حفظ نسخة احتياطية للحالة الأصلية أول مرة فقط حتى نتمكن من الاستعادة الحقيقية
        if (!settings.ServiceBackups.Any(b => b.ServiceName.Equals(service.ServiceName, StringComparison.OrdinalIgnoreCase)))
        {
            settings.ServiceBackups.Add(new ServiceBackupEntry
            {
                ServiceName = service.ServiceName,
                OriginalStartType = service.StartType,
                OriginalStatus = service.Status,
                BackedUpAt = DateTime.Now
            });
            settingsStore.Save(settings);
        }

        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome { Success = false, MessageAr = "تعديل خدمات ويندوز متاح على نظام ويندوز فقط." };
        }

        if (createRestorePoint)
        {
            var rpRes = await _restorePointService.CreateRestorePointAsync($"قبل تعديل الخدمة {service.ServiceName}", cancellationToken);
            if (!rpRes.Success)
            {
                return new OperationOutcome
                {
                    Success = false,
                    MessageAr = $"تم إيقاف تعديل الخدمة لأن إنشاء نقطة الاستعادة لم ينجح: {rpRes.MessageAr}",
                    TechnicalDetails = rpRes.TechnicalDetails
                };
            }
        }

        var cfgRes = await ProcessRunner.RunAsync("sc.exe", $"config \"{service.ServiceName}\" start= {scStartArg}", cancellationToken);
        if (!cfgRes.Success)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = $"تعذر تغيير نمط تشغيل الخدمة ({service.ServiceName}).",
                TechnicalDetails = cfgRes.StandardError
            };
        }

        if (scStartArg == "disabled")
        {
            await ProcessRunner.RunAsync("sc.exe", $"stop \"{service.ServiceName}\"", cancellationToken);
        }

        return new OperationOutcome
        {
            Success = true,
            MessageAr = $"تم تحديث الخدمة ({service.ServiceName}) إلى ({TranslateStartModeAr(scStartArg)}) وحفظ نسخة احتياطية للاستعادة."
        };
    }

    public async Task<OperationOutcome> RestoreServiceFromBackupAsync(
        string serviceName,
        AppSettings settings,
        SettingsStore settingsStore,
        CancellationToken cancellationToken = default)
    {
        var backup = settings.ServiceBackups.FirstOrDefault(b =>
            b.ServiceName.Equals(serviceName, StringComparison.OrdinalIgnoreCase));

        if (backup == null)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = $"لا توجد نسخة احتياطية محفوظة للخدمة ({serviceName})."
            };
        }

        var scStart = backup.OriginalStartType.Contains("تلقائي", StringComparison.OrdinalIgnoreCase) ||
                      backup.OriginalStartType.Equals("Auto", StringComparison.OrdinalIgnoreCase)
            ? "auto"
            : backup.OriginalStartType.Contains("معط", StringComparison.OrdinalIgnoreCase) ||
              backup.OriginalStartType.Equals("Disabled", StringComparison.OrdinalIgnoreCase)
                ? "disabled"
                : "demand";

        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome { Success = false, MessageAr = "استعادة الخدمات متاحة على ويندوز فقط." };
        }

        var res = await ProcessRunner.RunAsync("sc.exe", $"config \"{serviceName}\" start= {scStart}", cancellationToken);
        if (!res.Success)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = $"تعذرت استعادة الخدمة ({serviceName}).",
                TechnicalDetails = res.StandardError
            };
        }

        if (backup.OriginalStatus.Contains("تعمل", StringComparison.OrdinalIgnoreCase) ||
            backup.OriginalStatus.Equals("Running", StringComparison.OrdinalIgnoreCase))
        {
            await ProcessRunner.RunAsync("sc.exe", $"start \"{serviceName}\"", cancellationToken);
        }

        settings.ServiceBackups.Remove(backup);
        settingsStore.Save(settings);

        return new OperationOutcome
        {
            Success = true,
            MessageAr = $"تمت استعادة الخدمة ({serviceName}) إلى حالتها الأصلية ({backup.OriginalStartType}) بنجاح."
        };
    }

    private static string TranslateServiceStateAr(string state) => state.ToLowerInvariant() switch
    {
        "running" => "تعمل",
        "stopped" => "متوقفة",
        "paused" => "موقوفة مؤقتاً",
        _ => state
    };

    private static string TranslateStartModeAr(string mode) => mode.ToLowerInvariant() switch
    {
        "auto" or "automatic" => "تلقائي",
        "manual" or "demand" => "يدوي",
        "disabled" => "معطّلة",
        _ => mode
    };
}
