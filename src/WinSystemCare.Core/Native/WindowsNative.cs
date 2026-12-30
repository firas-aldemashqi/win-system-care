using System.Runtime.InteropServices;

namespace WinSystemCare.Core.Native;

/// <summary>
/// استدعاءات Win32 و NT API الأصلية لإدارة الذاكرة وسلة المحذوفات على نظام ويندوز.
/// </summary>
public static class WindowsNative
{
    public const int SystemMemoryListInformation = 80;
    public const int SystemFileCacheInformation = 21;

    // قيم SystemMemoryListCommand
    public const int MemoryEmptyWorkingSets = 2;
    public const int MemoryFlushModifiedList = 3;
    public const int MemoryPurgeStandbyList = 4;
    public const int MemoryPurgeLowPriorityStandbyList = 5;

    private const uint TokenAdjustPrivileges = 0x0020;
    private const uint TokenQuery = 0x0008;
    private const uint SePrivilegeEnabled = 0x00000002;

    private const uint SherbNoConfirmation = 0x00000001;
    private const uint SherbNoProgressUi = 0x00000002;
    private const uint SherbNoSound = 0x00000004;

    private const uint FoDelete = 0x0003;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofSilent = 0x0004;
    private const ushort FofNoErrorUi = 0x0400;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PerformanceInformation
    {
        public int cb;
        public IntPtr CommitTotal;
        public IntPtr CommitLimit;
        public IntPtr CommitPeak;
        public IntPtr PhysicalTotal;
        public IntPtr PhysicalAvailable;
        public IntPtr SystemCache;
        public IntPtr KernelTotal;
        public IntPtr KernelPaged;
        public IntPtr KernelNonpaged;
        public IntPtr PageSize;
        public uint HandleCount;
        public uint ProcessCount;
        public uint ThreadCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TokenPrivileges
    {
        public uint PrivilegeCount;
        public Luid Luid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemCacheInformation64
    {
        public long CurrentSize;
        public long PeakSize;
        public long PageFaultCount;
        public long MinimumWorkingSet;
        public long MaximumWorkingSet;
        public long Unused1;
        public long Unused2;
        public long Unused3;
        public long Unused4;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileOpStruct
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetPerformanceInfo(out PerformanceInformation pPerformanceInformation, int cb);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool EmptyWorkingSet(IntPtr hProcess);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenProcess(uint processAccess, bool bInheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr hObject);

    [DllImport("ntdll.dll")]
    private static extern int NtSetSystemInformation(int systemInformationClass, IntPtr systemInformation, int systemInformationLength);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LookupPrivilegeValue(string? lpSystemName, string lpName, out Luid lpLuid);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AdjustTokenPrivileges(
        IntPtr tokenHandle,
        [MarshalAs(UnmanagedType.Bool)] bool disableAllPrivileges,
        ref TokenPrivileges newState,
        uint bufferLength,
        IntPtr previousState,
        IntPtr returnLength);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBinW(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperationW(ref ShFileOpStruct fileOp);

    public static bool EnablePrivilege(string privilegeName)
    {
        if (!OperatingSystem.IsWindows()) return false;

        if (!OpenProcessToken(GetCurrentProcess(), TokenAdjustPrivileges | TokenQuery, out var tokenHandle))
            return false;

        try
        {
            if (!LookupPrivilegeValue(null, privilegeName, out var luid))
                return false;

            var tp = new TokenPrivileges
            {
                PrivilegeCount = 1,
                Luid = luid,
                Attributes = SePrivilegeEnabled
            };

            return AdjustTokenPrivileges(tokenHandle, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
        }
        finally
        {
            CloseHandle(tokenHandle);
        }
    }

    public static bool ExecuteMemoryListCommand(int command)
    {
        if (!OperatingSystem.IsWindows()) return false;

        EnablePrivilege("SeProfileSingleProcessPrivilege");
        IntPtr ptr = Marshal.AllocHGlobal(sizeof(int));
        try
        {
            Marshal.WriteInt32(ptr, command);
            int status = NtSetSystemInformation(SystemMemoryListInformation, ptr, sizeof(int));
            return status == 0;
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    public static bool FlushSystemFileCache()
    {
        if (!OperatingSystem.IsWindows()) return false;

        EnablePrivilege("SeIncreaseQuotaPrivilege");
        var info = new SystemCacheInformation64
        {
            MinimumWorkingSet = -1,
            MaximumWorkingSet = -1
        };

        int size = Marshal.SizeOf<SystemCacheInformation64>();
        IntPtr ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(info, ptr, false);
            int status = NtSetSystemInformation(SystemFileCacheInformation, ptr, size);
            return status == 0;
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    public static bool EmptyRecycleBin()
    {
        if (!OperatingSystem.IsWindows()) return false;
        int hr = SHEmptyRecycleBinW(IntPtr.Zero, null, SherbNoConfirmation | SherbNoProgressUi | SherbNoSound);
        // S_OK (0) أو عندما تكون السلة فارغة بالفعل
        return hr == 0 || hr == unchecked((int)0x8000FFFF);
    }

    [DllImport("shlwapi.dll", BestFitMapping = false, CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHLoadIndirectString(string pszSource, System.Text.StringBuilder pszOutBuf, int cchOutBuf, IntPtr ppvReserved);

    public static bool SendToRecycleBin(string path)
    {
        if (!OperatingSystem.IsWindows()) return false;
        var fileOp = new ShFileOpStruct
        {
            wFunc = FoDelete,
            pFrom = path + '\0' + '\0',
            fFlags = FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi
        };
        return SHFileOperationW(ref fileOp) == 0 && !fileOp.fAnyOperationsAborted;
    }

    public static string? ResolveIndirectString(string indirectString)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(indirectString))
            return null;

        var buffer = new System.Text.StringBuilder(512);
        int hr = SHLoadIndirectString(indirectString, buffer, buffer.Capacity, IntPtr.Zero);
        if (hr == 0)
        {
            var resolved = buffer.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(resolved) &&
                !resolved.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
            {
                return resolved;
            }
        }
        return null;
    }

    public static string? ResolveAppxResourceString(string packageFullName, string packageName, string rawManifestDisplayName)
    {
        if (!OperatingSystem.IsWindows() ||
            string.IsNullOrWhiteSpace(packageFullName) ||
            string.IsNullOrWhiteSpace(rawManifestDisplayName))
            return null;

        if (!rawManifestDisplayName.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
            return rawManifestDisplayName.Trim();

        var key = rawManifestDisplayName["ms-resource:".Length..].TrimStart('/');
        var candidates = new List<string>
        {
            $"@{{{packageFullName}?{rawManifestDisplayName}}}",
            $"@{{{packageFullName}?ms-resource://{packageName}/Resources/{key}}}",
            $"@{{{packageFullName}?ms-resource://{packageName}/{key}}}",
            $"@{{{packageFullName}?ms-resource:///Resources/{key}}}"
        };

        foreach (var candidate in candidates)
        {
            var resolved = ResolveIndirectString(candidate);
            if (!string.IsNullOrWhiteSpace(resolved))
                return resolved;
        }

        return null;
    }

    public const int WmHotKey = 0x0312;
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModNoRepeat = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("srclient.dll", SetLastError = true)]
    private static extern uint SRRemoveRestorePoint(uint dwRPNum);

    public static bool RemoveRestorePointBySequenceNumber(int sequenceNumber)
    {
        if (!OperatingSystem.IsWindows() || sequenceNumber <= 0)
            return false;

        try
        {
            return SRRemoveRestorePoint((uint)sequenceNumber) == 0;
        }
        catch
        {
            return false;
        }
    }
}
