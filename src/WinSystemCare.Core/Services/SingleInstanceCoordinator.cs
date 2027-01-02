using System.Diagnostics;
using System.IO.Pipes;
using System.Text;

namespace WinSystemCare.Core.Services;

public enum SingleInstanceCommandKind
{
    Activate,
    OpenDriverBackup,
    ImportScheduledTasks
}

public sealed record SingleInstanceCommand(SingleInstanceCommandKind Kind, string? FilePath = null);

/// <summary>
/// منسّق النسخة الوحيدة (Single-Instance) لأداة صيانة النظام:
/// يمنع تشغيل أكثر من نسخة في صينية النظام في نفس الوقت، وعند محاولة تشغيل نسخة ثانية
/// يقوم بتمرير أمر «إحضار النافذة» أو «فتح ملف نسخة احتياطية للتعريفات (.wscdrv)»
/// أو «استيراد ملف مهام مجدولة (.wsctasks)» إلى النسخة الشغالة فعلياً عبر Named Pipe محلي ثم يُغلق النسخة الجديدة فوراً.
/// </summary>
public sealed class SingleInstanceCoordinator : IDisposable
{
    private const string DefaultKeyPrefix = "WinSystemCare_SingleInstance_v1";
    private const string ActivatePayload = "ACTIVATE";
    private const string OpenDriverBackupPrefix = "OPEN_DRIVER_BACKUP|";
    private const string ImportScheduledTasksPrefix = "IMPORT_TASKS|";

    private readonly string _mutexName;
    private readonly string _pipeName;
    private Mutex? _mutex;
    private bool _ownsMutex;
    private CancellationTokenSource? _listenerCts;
    private Task? _listenerTask;
    private bool _disposed;

    public bool IsPrimaryInstance => _ownsMutex;

    public SingleInstanceCoordinator(string? customInstanceKey = null)
    {
        if (!string.IsNullOrWhiteSpace(customInstanceKey))
        {
            var sanitized = customInstanceKey.Trim();
            _mutexName = OperatingSystem.IsWindows() ? $@"Local\{sanitized}_Mutex" : $"{sanitized}_Mutex";
            _pipeName = $"{sanitized}_Pipe";
        }
        else
        {
            int sessionId = GetCurrentSessionIdSafe();
            _mutexName = OperatingSystem.IsWindows()
                ? $@"Local\{DefaultKeyPrefix}_Mutex"
                : $"{DefaultKeyPrefix}_Mutex_{sessionId}";
            _pipeName = $"{DefaultKeyPrefix}_Pipe_{sessionId}";
        }
    }

    /// <summary>
    /// يحاول حجز قفل النسخة الوحيدة. يعيد true إذا كانت هذه هي النسخة الوحيدة الشغالة،
    /// و false إذا كانت هناك نسخة أخرى تعمل فعلاً في نفس الجلسة.
    /// </summary>
    public bool TryAcquirePrimaryInstance()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_ownsMutex)
            return true;

        try
        {
            _mutex = new Mutex(initiallyOwned: true, name: _mutexName, createdNew: out bool createdNew);
            if (createdNew)
            {
                _ownsMutex = true;
                return true;
            }

            // تحسباً لتوقف نسخة سابقة بشكل مفاجئ (AbandonedMutex)، نحاول الاستحواذ الفوري بدون انتظار
            try
            {
                if (_mutex.WaitOne(0, exitContext: false))
                {
                    _ownsMutex = true;
                    return true;
                }
            }
            catch (AbandonedMutexException)
            {
                _ownsMutex = true;
                return true;
            }

            _mutex.Dispose();
            _mutex = null;
            _ownsMutex = false;
            return false;
        }
        catch
        {
            // في حال تعذر إنشاء Mutex على مستوى النظام لأي ظرف نادر، نسمح بالتشغيل بدلاً من تعليق الأداة
            _mutex?.Dispose();
            _mutex = null;
            _ownsMutex = true;
            return true;
        }
    }

    /// <summary>
    /// يبدأ الاستماع للأوامر القادمة من أي محاولة تشغيل ثانية (إحضار النافذة أو فتح ملف .wscdrv).
    /// </summary>
    public void StartListening(Action<SingleInstanceCommand> onCommandReceived)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_ownsMutex || _listenerTask != null)
            return;

        _listenerCts = new CancellationTokenSource();
        var ct = _listenerCts.Token;

        _listenerTask = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        _pipeName,
                        PipeDirection.In,
                        maxNumberOfServerInstances: 1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(ct).ConfigureAwait(false);

                    using var reader = new StreamReader(server, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
                    var payload = await reader.ReadLineAsync(ct).ConfigureAwait(false);

                    var command = ParsePayload(payload);
                    if (command != null)
                    {
                        try
                        {
                            onCommandReceived(command);
                        }
                        catch
                        {
                            // لا نوقف حلقة الاستماع بسبب أي خطأ عارض في واجهة المستقبِل
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    if (ct.IsCancellationRequested)
                        break;

                    try
                    {
                        await Task.Delay(150, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
        }, ct);
    }

    /// <summary>
    /// يرسل أمراً إلى النسخة الأساسية الشغالة فعلاً (مثل إحضار النافذة من صينية النظام أو فتح ملف .wscdrv).
    /// </summary>
    public bool NotifyPrimaryInstance(SingleInstanceCommand command, int timeoutMs = 2000)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out, PipeOptions.None);
            client.Connect(timeoutMs);

            var payload = SerializePayload(command);
            using var writer = new StreamWriter(client, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), bufferSize: 1024, leaveOpen: true)
            {
                AutoFlush = true
            };
            writer.WriteLine(payload);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string SerializePayload(SingleInstanceCommand command)
    {
        if (command.Kind == SingleInstanceCommandKind.OpenDriverBackup && !string.IsNullOrWhiteSpace(command.FilePath))
        {
            var cleanPath = command.FilePath.Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();
            return OpenDriverBackupPrefix + cleanPath;
        }

        if (command.Kind == SingleInstanceCommandKind.ImportScheduledTasks && !string.IsNullOrWhiteSpace(command.FilePath))
        {
            var cleanPath = command.FilePath.Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();
            return ImportScheduledTasksPrefix + cleanPath;
        }

        return ActivatePayload;
    }

    public static SingleInstanceCommand? ParsePayload(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
            return null;

        var trimmed = payload.Trim();
        if (trimmed.Equals(ActivatePayload, StringComparison.OrdinalIgnoreCase))
            return new SingleInstanceCommand(SingleInstanceCommandKind.Activate);

        if (trimmed.StartsWith(OpenDriverBackupPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var path = trimmed[OpenDriverBackupPrefix.Length..].Trim();
            if (!string.IsNullOrWhiteSpace(path))
                return new SingleInstanceCommand(SingleInstanceCommandKind.OpenDriverBackup, path);

            return new SingleInstanceCommand(SingleInstanceCommandKind.Activate);
        }

        if (trimmed.StartsWith(ImportScheduledTasksPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var path = trimmed[ImportScheduledTasksPrefix.Length..].Trim();
            if (!string.IsNullOrWhiteSpace(path))
                return new SingleInstanceCommand(SingleInstanceCommandKind.ImportScheduledTasks, path);

            return new SingleInstanceCommand(SingleInstanceCommandKind.Activate);
        }

        return null;
    }

    private static int GetCurrentSessionIdSafe()
    {
        try
        {
            using var proc = Process.GetCurrentProcess();
            return proc.SessionId;
        }
        catch
        {
            return 0;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        try
        {
            _listenerCts?.Cancel();
            _listenerCts?.Dispose();
        }
        catch
        {
            // تجاهل آمن أثناء الإغلاق
        }

        if (_mutex != null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch
                {
                    // تجاهل آمن
                }
            }

            _mutex.Dispose();
            _mutex = null;
            _ownsMutex = false;
        }
    }
}
