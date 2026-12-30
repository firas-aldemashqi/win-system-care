using System.Text.Json;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

public sealed class RestorePointService
{
    public async Task<OperationOutcome> CreateRestorePointAsync(string description, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = "إنشاء نقاط الاستعادة متاح على نظام ويندوز فقط."
            };
        }

        var safeDesc = description.Replace("'", "''");
        var script = $$"""
            $before = @(Get-ComputerRestorePoint -ErrorAction SilentlyContinue)
            $beforeCount = $before.Count
            $beforeMax = if ($beforeCount -gt 0) { [int](($before | Measure-Object -Property SequenceNumber -Maximum).Maximum) } else { 0 }

            Enable-ComputerRestore -Drive "$env:SystemDrive\" -ErrorAction SilentlyContinue
            $rpWarn = $null
            $rpErr = $null
            try {
                Checkpoint-Computer -Description '{{safeDesc}}' -RestorePointType 'MODIFY_SETTINGS' -WarningVariable rpWarn -ErrorAction Stop
            } catch {
                $rpErr = $_.Exception.Message
            }

            $after = @(Get-ComputerRestorePoint -ErrorAction SilentlyContinue)
            $afterCount = $after.Count
            $afterMax = if ($afterCount -gt 0) { [int](($after | Measure-Object -Property SequenceNumber -Maximum).Maximum) } else { 0 }

            [PSCustomObject]@{
                BeforeCount = $beforeCount
                BeforeMax = $beforeMax
                AfterCount = $afterCount
                AfterMax = $afterMax
                Warning = [string]($rpWarn -join ' ')
                Error = [string]$rpErr
            } | ConvertTo-Json -Compress
            """;

        try
        {
            var result = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 90_000);
            if (!result.Success || string.IsNullOrWhiteSpace(result.StandardOutput))
            {
                return new OperationOutcome
                {
                    Success = false,
                    MessageAr = "تعذر إنشاء نقطة الاستعادة (تأكد من تفعيل حماية النظام على قرص ويندوز).",
                    TechnicalDetails = result.StandardError
                };
            }

            using var doc = JsonDocument.Parse(result.StandardOutput.Trim());
            var root = doc.RootElement;
            int beforeCount = root.TryGetProperty("BeforeCount", out var bc) && bc.TryGetInt32(out var bcv) ? bcv : 0;
            int beforeMax = root.TryGetProperty("BeforeMax", out var bm) && bm.TryGetInt32(out var bmv) ? bmv : 0;
            int afterCount = root.TryGetProperty("AfterCount", out var ac) && ac.TryGetInt32(out var acv) ? acv : 0;
            int afterMax = root.TryGetProperty("AfterMax", out var am) && am.TryGetInt32(out var amv) ? amv : 0;
            string warning = root.TryGetProperty("Warning", out var w) ? w.GetString() ?? string.Empty : string.Empty;
            string error = root.TryGetProperty("Error", out var e) ? e.GetString() ?? string.Empty : string.Empty;

            return EvaluateRestorePointVerification(description, beforeMax, beforeCount, afterMax, afterCount, warning, error);
        }
        catch (Exception ex)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = "حدث خطأ أثناء محاولة إنشاء نقطة استعادة للنظام.",
                TechnicalDetails = ex.Message
            };
        }
    }

    public static OperationOutcome EvaluateRestorePointVerification(
        string description,
        int beforeMaxSeq,
        int beforeCount,
        int afterMaxSeq,
        int afterCount,
        string warningText,
        string errorText)
    {
        bool createdNewPoint = afterMaxSeq > beforeMaxSeq || afterCount > beforeCount;
        if (createdNewPoint && string.IsNullOrWhiteSpace(errorText))
        {
            return new OperationOutcome
            {
                Success = true,
                MessageAr = $"تم إنشاء نقطة استعادة للنظام بنجاح: {description}"
            };
        }

        var combined = $"{warningText} {errorText}".Trim();
        bool throttledBy24Hours =
            combined.Contains("1440", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("24 hour", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("frequency", StringComparison.OrdinalIgnoreCase) ||
            combined.Contains("already been created", StringComparison.OrdinalIgnoreCase);

        if (throttledBy24Hours)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = "لم يُنشئ ويندوز نقطة استعادة جديدة لأنه تم إنشاء نقطة أخرى خلال آخر 24 ساعة.",
                TechnicalDetails = combined
            };
        }

        return new OperationOutcome
        {
            Success = false,
            MessageAr = "تعذر إنشاء نقطة استعادة جديدة للنظام (قد تكون حماية النظام معطّلة أو هناك نقطة أُنشئت خلال آخر 24 ساعة).",
            TechnicalDetails = combined
        };
    }
}
