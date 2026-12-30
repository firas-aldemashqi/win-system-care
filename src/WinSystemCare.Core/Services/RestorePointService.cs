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
        var script = $"Enable-ComputerRestore -Drive \"$env:SystemDrive\\\" -ErrorAction SilentlyContinue; " +
                     $"Checkpoint-Computer -Description '{safeDesc}' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop";

        try
        {
            var result = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 90_000);
            if (result.Success)
            {
                return new OperationOutcome
                {
                    Success = true,
                    MessageAr = $"تم إنشاء نقطة استعادة للنظام بنجاح: {description}"
                };
            }

            return new OperationOutcome
            {
                Success = false,
                MessageAr = "تعذر إنشاء نقطة الاستعادة (قد يكون ويندوز أنشأ نقطة أخرى خلال آخر 24 ساعة أو أن الحماية معطلة).",
                TechnicalDetails = result.StandardError
            };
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
}
