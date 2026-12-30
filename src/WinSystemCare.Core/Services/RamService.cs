using System.Diagnostics;
using System.Runtime.InteropServices;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Native;
using WinSystemCare.Core.Safety;

namespace WinSystemCare.Core.Services;

public sealed class RamService
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint ProcessSetQuota = 0x0100;

    public RamStatusSnapshot GetRamStatus()
    {
        if (OperatingSystem.IsWindows())
        {
            var status = new WindowsNative.MemoryStatusEx
            {
                dwLength = (uint)Marshal.SizeOf<WindowsNative.MemoryStatusEx>()
            };

            long totalPhys = 0;
            long availPhys = 0;
            if (WindowsNative.GlobalMemoryStatusEx(ref status))
            {
                totalPhys = (long)status.ullTotalPhys;
                availPhys = (long)status.ullAvailPhys;
            }

            long cacheBytes = 0;
            long kernelPaged = 0;
            long kernelNonPaged = 0;
            long commitTotal = 0;
            long commitLimit = 0;
            int processCount = 0;
            int threadCount = 0;

            var perf = new WindowsNative.PerformanceInformation();
            int cb = Marshal.SizeOf<WindowsNative.PerformanceInformation>();
            if (WindowsNative.GetPerformanceInfo(out perf, cb))
            {
                long pageSize = perf.PageSize.ToInt64();
                cacheBytes = perf.SystemCache.ToInt64() * pageSize;
                kernelPaged = perf.KernelPaged.ToInt64() * pageSize;
                kernelNonPaged = perf.KernelNonpaged.ToInt64() * pageSize;
                commitTotal = perf.CommitTotal.ToInt64() * pageSize;
                commitLimit = perf.CommitLimit.ToInt64() * pageSize;
                processCount = (int)perf.ProcessCount;
                threadCount = (int)perf.ThreadCount;
            }

            return new RamStatusSnapshot
            {
                TotalPhysicalBytes = totalPhys,
                AvailablePhysicalBytes = availPhys,
                SystemCacheBytes = cacheBytes,
                KernelPagedBytes = kernelPaged,
                KernelNonPagedBytes = kernelNonPaged,
                CommitTotalBytes = commitTotal,
                CommitLimitBytes = commitLimit,
                ProcessCount = processCount,
                ThreadCount = threadCount
            };
        }

        // Fallback للبيئات غير الويندوز (للاختبارات)
        var gcInfo = GC.GetGCMemoryInfo();
        long fallbackTotal = gcInfo.TotalAvailableMemoryBytes;
        long fallbackUsed = Process.GetCurrentProcess().WorkingSet64;
        return new RamStatusSnapshot
        {
            TotalPhysicalBytes = fallbackTotal,
            AvailablePhysicalBytes = Math.Max(0, fallbackTotal - fallbackUsed),
            ProcessCount = Process.GetProcesses().Length
        };
    }

    public List<ProcessMemoryItem> GetProcesses(IEnumerable<string>? userWhitelist = null)
    {
        var whitelist = userWhitelist?.ToList() ?? [];
        var list = new List<ProcessMemoryItem>();

        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                var decision = SafetyPolicy.EvaluateProcess(proc.ProcessName, proc.Id, whitelist);
                bool isWhitelisted = whitelist.Any(w =>
                    SafetyPolicy.NormalizeProcessName(w).Equals(
                        SafetyPolicy.NormalizeProcessName(proc.ProcessName),
                        StringComparison.OrdinalIgnoreCase));

                string title = string.Empty;
                try { title = proc.MainWindowTitle; } catch { }

                list.Add(new ProcessMemoryItem
                {
                    ProcessId = proc.Id,
                    ProcessName = proc.ProcessName,
                    WindowTitle = title,
                    WorkingSetBytes = proc.WorkingSet64,
                    PrivateBytes = proc.PrivateMemorySize64,
                    Safety = decision.Level,
                    SafetyReasonAr = decision.ReasonAr,
                    CanTrimMemory = decision.Level != SafetyLevel.Protected,
                    CanTerminate = decision.CanExecute,
                    IsWhitelisted = isWhitelisted
                });
            }
            catch
            {
                // بعض العمليات النظامية قد ترفض القراءة
            }
            finally
            {
                proc.Dispose();
            }
        }

        return list.OrderByDescending(p => p.WorkingSetBytes).ToList();
    }

    public Task<RamCleanResult> OptimizeRamAsync(
        RamCleanOptions options,
        IEnumerable<string>? userWhitelist = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var before = GetRamStatus();
            var whitelist = userWhitelist?.ToList() ?? [];
            int trimmedCount = 0;
            int skippedProtected = 0;
            var actions = new List<string>();
            var warnings = new List<string>();

            if (options.TrimWorkingSets)
            {
                bool debugPrivOk = !OperatingSystem.IsWindows() || WindowsNative.EnablePrivilege("SeDebugPrivilege");
                int openFailedCount = 0;

                foreach (var proc in Process.GetProcesses())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var decision = SafetyPolicy.EvaluateProcess(proc.ProcessName, proc.Id, whitelist);
                        if (decision.Level == SafetyLevel.Protected)
                        {
                            skippedProtected++;
                            continue;
                        }

                        if (OperatingSystem.IsWindows())
                        {
                            var handle = WindowsNative.OpenProcess(ProcessQueryLimitedInformation | ProcessSetQuota, false, proc.Id);
                            if (handle != IntPtr.Zero)
                            {
                                try
                                {
                                    if (WindowsNative.EmptyWorkingSet(handle))
                                        trimmedCount++;
                                }
                                finally
                                {
                                    WindowsNative.CloseHandle(handle);
                                }
                            }
                            else
                            {
                                openFailedCount++;
                            }
                        }
                    }
                    catch { }
                    finally
                    {
                        proc.Dispose();
                    }
                }

                if (OperatingSystem.IsWindows() && trimmedCount == 0)
                {
                    if (!debugPrivOk)
                        warnings.Add("تعذر تفعيل صلاحية الوصول للعمليات ولم يتم تقليص الذاكرة النشطة لأي برنامج (تأكد من تشغيل الأداة بصلاحيات المسؤول).");
                    else if (openFailedCount > 0)
                        warnings.Add("تعذر الوصول إلى البرامج الجارية لتقليص ذاكرتها النشطة (تأكد من تشغيل الأداة بصلاحيات المسؤول).");
                }
                else if (OperatingSystem.IsWindows() && !debugPrivOk && openFailedCount > 0)
                {
                    warnings.Add($"لم تتوفر صلاحية الوصول الكامل لبعض عمليات النظام (تم تخطي {openFailedCount} عملية).");
                }

                actions.Add($"تقليص الذاكرة النشطة (Working Set) لـ {trimmedCount} برنامج (مع حماية {skippedProtected} عملية أساسية ومستثناة؛ تعود الصفحات تلقائياً عند استخدام البرامج).");
            }

            if (OperatingSystem.IsWindows())
            {
                if (options.PurgeFullStandbyList)
                {
                    if (WindowsNative.ExecuteMemoryListCommand(WindowsNative.MemoryPurgeStandbyList))
                        actions.Add("تم تفريغ كامل قائمة الانتظار (Standby List) ومسح كاش الملفات المخزّنة مؤقتاً.");
                    else
                        warnings.Add("تعذر تفريغ قائمة الانتظار (Standby List) بالكامل (تأكد من التشغيل بصلاحيات المسؤول).");
                }
                else if (options.PurgeLowPriorityStandbyList)
                {
                    if (WindowsNative.ExecuteMemoryListCommand(WindowsNative.MemoryPurgeLowPriorityStandbyList))
                        actions.Add("تم تفريغ قائمة الانتظار منخفضة الأولوية (صفحات التحميل المسبق).");
                    else
                        warnings.Add("تعذر تفريغ قائمة الانتظار منخفضة الأولوية.");
                }

                if (options.FlushModifiedPageList)
                {
                    if (WindowsNative.ExecuteMemoryListCommand(WindowsNative.MemoryFlushModifiedList))
                        actions.Add("تمت كتابة الصفحات المعدّلة للقرص وتفريغ قائمة Modified List.");
                    else
                        warnings.Add("تعذر تفريغ قائمة الصفحات المعدّلة (Modified List).");
                }

                if (options.FlushSystemFileCache)
                {
                    if (WindowsNative.FlushSystemFileCache())
                        actions.Add("تم تفريغ كاش ملفات النظام (سيُعاد بناؤه من القرص عند فتح الملفات).");
                    else
                        warnings.Add("تعذر تفريغ كاش ملفات النظام.");
                }
            }

            var after = GetRamStatus();
            return new RamCleanResult
            {
                BeforeUsedBytes = before.UsedPhysicalBytes,
                AfterUsedBytes = after.UsedPhysicalBytes,
                TrimmedProcessCount = trimmedCount,
                SkippedProtectedCount = skippedProtected,
                ActionsSummaryAr = actions,
                WarningsAr = warnings
            };
        }, cancellationToken);
    }

    public OperationOutcome TrimSingleProcess(int processId, IEnumerable<string>? userWhitelist = null)
    {
        try
        {
            using var proc = Process.GetProcessById(processId);
            var decision = SafetyPolicy.EvaluateProcess(proc.ProcessName, proc.Id, userWhitelist);
            if (decision.Level == SafetyLevel.Protected)
            {
                return new OperationOutcome
                {
                    Success = false,
                    MessageAr = decision.WarningMessageAr
                };
            }

            if (!OperatingSystem.IsWindows())
            {
                return new OperationOutcome { Success = false, MessageAr = "تقليص ذاكرة العملية متاح على ويندوز فقط." };
            }

            bool debugPrivOk = WindowsNative.EnablePrivilege("SeDebugPrivilege");
            var handle = WindowsNative.OpenProcess(ProcessQueryLimitedInformation | ProcessSetQuota, false, proc.Id);
            if (handle == IntPtr.Zero)
            {
                var hint = debugPrivOk ? string.Empty : " بسبب نقص الصلاحيات (تأكد من التشغيل كمسؤول)";
                return new OperationOutcome { Success = false, MessageAr = $"تعذر الوصول للعملية ({proc.ProcessName}){hint}." };
            }

            try
            {
                bool ok = WindowsNative.EmptyWorkingSet(handle);
                return ok
                    ? new OperationOutcome { Success = true, MessageAr = $"تم تقليص استهلاك الرام للعملية ({proc.ProcessName}) بنجاح." }
                    : new OperationOutcome { Success = false, MessageAr = $"تعذر تقليص ذاكرة العملية ({proc.ProcessName})." };
            }
            finally
            {
                WindowsNative.CloseHandle(handle);
            }
        }
        catch (Exception ex)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = "تعذر العثور على العملية أو انتهت بالفعل.",
                TechnicalDetails = ex.Message
            };
        }
    }

    public OperationOutcome TerminateProcessSafely(int processId, bool confirmedCaution, IEnumerable<string>? userWhitelist = null)
    {
        try
        {
            using var proc = Process.GetProcessById(processId);
            var decision = SafetyPolicy.EvaluateProcess(proc.ProcessName, proc.Id, userWhitelist);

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
                    MessageAr = $"يتطلب إغلاق ({proc.ProcessName}) تأكيداً صريحاً: {decision.WarningMessageAr}"
                };
            }

            proc.Kill(entireProcessTree: false);
            return new OperationOutcome
            {
                Success = true,
                MessageAr = $"تم إغلاق العملية ({proc.ProcessName}) بنجاح."
            };
        }
        catch (Exception ex)
        {
            return new OperationOutcome
            {
                Success = false,
                MessageAr = "تعذر إغلاق العملية (قد تكون أُغلقت بالفعل أو تتطلب صلاحيات أعلى).",
                TechnicalDetails = ex.Message
            };
        }
    }
}
