using System.Security.Cryptography;
using System.Text.Json;
using WinSystemCare.Core.Models;
using WinSystemCare.Core.Native;

namespace WinSystemCare.Core.Services;

public sealed class StorageService
{
    public List<StorageCategoryItem> BuildDefaultCategories()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (string.IsNullOrWhiteSpace(windowsDir)) windowsDir = @"C:\Windows";
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        if (string.IsNullOrWhiteSpace(programData)) programData = @"C:\ProgramData";

        var list = new List<StorageCategoryItem>
        {
            new()
            {
                Id = StorageCategoryId.UserTemp,
                GroupNameAr = "الملفات المؤقتة",
                DisplayNameAr = "الملفات المؤقتة للمستخدم",
                DescriptionAr = "ملفات مؤقتة تنشئها البرامج أثناء العمل ويمكن حذفها بأمان.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = true,
                TargetPaths = [Path.GetTempPath()]
            },
            new()
            {
                Id = StorageCategoryId.WindowsTemp,
                GroupNameAr = "الملفات المؤقتة",
                DisplayNameAr = "الملفات المؤقتة للنظام",
                DescriptionAr = "ملفات مؤقتة مخزّنة في مجلد ويندوز.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = true,
                TargetPaths = [Path.Combine(windowsDir, "Temp")]
            },
            new()
            {
                Id = StorageCategoryId.WindowsErrorReports,
                GroupNameAr = "الملفات المؤقتة",
                DisplayNameAr = "تقارير أخطاء ويندوز القديمة",
                DescriptionAr = "سجلات الأعطال القديمة غير المستخدمة.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = true,
                TargetPaths =
                [
                    Path.Combine(programData, "Microsoft", "Windows", "WER", "ReportArchive"),
                    Path.Combine(programData, "Microsoft", "Windows", "WER", "ReportQueue"),
                    Path.Combine(localAppData, "Microsoft", "Windows", "WER")
                ]
            },
            new()
            {
                Id = StorageCategoryId.CrashDumps,
                GroupNameAr = "الملفات المؤقتة",
                DisplayNameAr = "ملفات الأعطال القديمة",
                DescriptionAr = "ملفات كبيرة تُحفظ عند توقف برنامج أو تعطل النظام.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = true,
                TargetPaths =
                [
                    Path.Combine(windowsDir, "Minidump"),
                    Path.Combine(localAppData, "CrashDumps")
                ]
            },
            new()
            {
                Id = StorageCategoryId.WindowsUpdateCache,
                GroupNameAr = "بقايا تحديثات ويندوز",
                DisplayNameAr = "ملفات تحديثات ويندوز المحمّلة سابقاً",
                DescriptionAr = "ملفات تحديثات قديمة لم تعد هناك حاجة للاحتفاظ بها بعد التثبيت.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = true,
                TargetPaths = [Path.Combine(windowsDir, "SoftwareDistribution", "Download")]
            },
            new()
            {
                Id = StorageCategoryId.DeliveryOptimization,
                GroupNameAr = "بقايا تحديثات ويندوز",
                DisplayNameAr = "الملفات المؤقتة لتنزيل التحديثات",
                DescriptionAr = "نسخ مؤقتة يستخدمها ويندوز أثناء تنزيل التحديثات.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = true,
                TargetPaths = [Path.Combine(windowsDir, "ServiceProfiles", "NetworkService", "AppData", "Local", "Microsoft", "Windows", "DeliveryOptimization", "Cache")]
            },
            new()
            {
                Id = StorageCategoryId.WinSxSComponentCleanup,
                GroupNameAr = "بقايا تحديثات ويندوز",
                DisplayNameAr = "تنظيف ملفات التحديثات القديمة العميق (متقدم)",
                DescriptionAr = "يزيل النسخ القديمة من التحديثات بأداة ويندوز الرسمية (قد يستغرق عدة دقائق).",
                Safety = SafetyLevel.Caution,
                CautionNoteAr = "هذا التنظيف آمن لكنه قد يستغرق عدة دقائق ولن تتمكن بعده من التراجع عن بعض التحديثات القديمة.",
                SelectedByDefault = false,
                IsCommandBased = true
            },
            new()
            {
                Id = StorageCategoryId.WindowsOldUpgrade,
                GroupNameAr = "بقايا تحديثات ويندوز",
                DisplayNameAr = "نسخة ويندوز السابقة بعد الترقية (Windows.old)",
                DescriptionAr = "نسخة قديمة يحتفظ بها ويندوز بعد الترقية الكبرى وقد تستهلك مساحة كبيرة.",
                Safety = SafetyLevel.Caution,
                CautionNoteAr = "حذف هذه النسخة يُغلق الرجوع إلى إصدار ويندوز السابق نهائياً، ونقطة استعادة النظام لا تُعيدها بعد الحذف؛ تأكد أن جهازك يعمل بشكل ممتاز الآن.",
                SelectedByDefault = false,
                TargetPaths = [Path.Combine(Path.GetPathRoot(windowsDir) ?? @"C:\", "Windows.old")]
            },
            new()
            {
                Id = StorageCategoryId.ThumbnailsCache,
                GroupNameAr = "عناصر إضافية",
                DisplayNameAr = "الصور المصغرة المؤقتة للملفات",
                DescriptionAr = "يعيد ويندوز إنشاءها تلقائياً عند فتح المجلدات.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = true,
                TargetPaths = [Path.Combine(localAppData, "Microsoft", "Windows", "Explorer")]
            },
            new()
            {
                Id = StorageCategoryId.DirectXShaderCache,
                GroupNameAr = "عناصر إضافية",
                DisplayNameAr = "الملفات المؤقتة للرسوميات",
                DescriptionAr = "ملفات عرض مؤقتة تُحفظ لتسريع الرسوميات ويعاد إنشاؤها تلقائياً.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = false,
                TargetPaths = [Path.Combine(localAppData, "D3DSCache")]
            },
            new()
            {
                Id = StorageCategoryId.RecycleBin,
                GroupNameAr = "عناصر إضافية",
                DisplayNameAr = "سلة المحذوفات",
                DescriptionAr = "تفريغ جميع الملفات الموجودة في سلة المحذوفات نهائياً.",
                Safety = SafetyLevel.Caution,
                CautionNoteAr = "سيتم حذف محتويات سلة المحذوفات نهائياً ولن تتمكن من استعادتها منها.",
                SelectedByDefault = false,
                IsCommandBased = true
            },
            new()
            {
                Id = StorageCategoryId.EdgeCache,
                GroupNameAr = "الملفات المؤقتة للمتصفحات",
                DisplayNameAr = "الملفات المؤقتة لمتصفح Edge",
                DescriptionAr = "ملفات تصفح مؤقتة فقط دون حذف كلمات المرور أو المفضلة.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = true,
                TargetPaths =
                [
                    Path.Combine(localAppData, "Microsoft", "Edge", "User Data", "Default", "Cache", "Cache_Data"),
                    Path.Combine(localAppData, "Microsoft", "Edge", "User Data", "Default", "Code Cache")
                ]
            },
            new()
            {
                Id = StorageCategoryId.ChromeCache,
                GroupNameAr = "الملفات المؤقتة للمتصفحات",
                DisplayNameAr = "الملفات المؤقتة لمتصفح Chrome",
                DescriptionAr = "ملفات تصفح مؤقتة فقط دون حذف كلمات المرور أو حساباتك.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = true,
                TargetPaths =
                [
                    Path.Combine(localAppData, "Google", "Chrome", "User Data", "Default", "Cache", "Cache_Data"),
                    Path.Combine(localAppData, "Google", "Chrome", "User Data", "Default", "Code Cache")
                ]
            },
            new()
            {
                Id = StorageCategoryId.BraveCache,
                GroupNameAr = "الملفات المؤقتة للمتصفحات",
                DisplayNameAr = "الملفات المؤقتة لمتصفح Brave",
                DescriptionAr = "ملفات تصفح مؤقتة فقط دون حذف بياناتك.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = true,
                TargetPaths =
                [
                    Path.Combine(localAppData, "BraveSoftware", "Brave-Browser", "User Data", "Default", "Cache", "Cache_Data"),
                    Path.Combine(localAppData, "BraveSoftware", "Brave-Browser", "User Data", "Default", "Code Cache")
                ]
            },
            new()
            {
                Id = StorageCategoryId.FirefoxCache,
                GroupNameAr = "الملفات المؤقتة للمتصفحات",
                DisplayNameAr = "الملفات المؤقتة لمتصفح Firefox",
                DescriptionAr = "ملفات تصفح مؤقتة فقط دون حذف بياناتك.",
                Safety = SafetyLevel.Safe,
                SelectedByDefault = true,
                TargetPaths = GetFirefoxCachePaths(localAppData, appData)
            }
        };

        foreach (var item in list)
        {
            item.IsSelected = item.SelectedByDefault;
        }

        return list;
    }

    private static List<string> GetFirefoxCachePaths(string localAppData, string appData)
    {
        var paths = new List<string>();
        var profilesRoot = Path.Combine(localAppData, "Mozilla", "Firefox", "Profiles");
        if (Directory.Exists(profilesRoot))
        {
            try
            {
                foreach (var profileDir in Directory.GetDirectories(profilesRoot))
                {
                    paths.Add(Path.Combine(profileDir, "cache2"));
                }
            }
            catch { }
        }
        return paths;
    }

    public Task<StorageScanSummary> ScanCategoriesAsync(
        List<StorageCategoryItem> categories,
        IEnumerable<string>? excludedFolders = null,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var exclusions = NormalizeExclusions(excludedFolders);
            foreach (var category in categories)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report($"جارٍ فحص: {category.DisplayNameAr}");
                category.ScannedBytes = 0;
                category.ScannedFilesCount = 0;

                if (category.IsCommandBased)
                    continue;

                foreach (var targetPath in category.TargetPaths)
                {
                    if (!Directory.Exists(targetPath) || IsExcluded(targetPath, exclusions))
                        continue;

                    var filterPattern = category.Id == StorageCategoryId.ThumbnailsCache ? "thumbcache_*.db" : "*";
                    foreach (var file in EnumerateFilesSafe(targetPath, filterPattern, exclusions, cancellationToken))
                    {
                        try
                        {
                            var info = new FileInfo(file);
                            category.ScannedBytes += info.Length;
                            category.ScannedFilesCount++;
                        }
                        catch { }
                    }
                }
            }

            return new StorageScanSummary { Categories = categories };
        }, cancellationToken);
    }

    public async Task<StorageCleanResult> CleanCategoriesAsync(
        IEnumerable<StorageCategoryItem> selectedCategories,
        IEnumerable<string>? excludedFolders = null,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var result = new StorageCleanResult();
        var exclusions = NormalizeExclusions(excludedFolders);

        foreach (var category in selectedCategories.Where(c => c.IsSelected))
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report($"جارٍ تنظيف: {category.DisplayNameAr}");

            if (category.Id == StorageCategoryId.RecycleBin)
            {
                if (OperatingSystem.IsWindows())
                {
                    if (WindowsNative.EmptyRecycleBin())
                    {
                        result.ExecutedCategories.Add(category.DisplayNameAr);
                    }
                    else
                    {
                        result.Warnings.Add("تعذر تفريغ بعض عناصر سلة المحذوفات.");
                    }
                }
                continue;
            }

            if (category.Id == StorageCategoryId.WinSxSComponentCleanup)
            {
                if (OperatingSystem.IsWindows())
                {
                    try
                    {
                        var cmd = await ProcessRunner.RunAsync(
                            "dism.exe",
                            "/Online /Cleanup-Image /StartComponentCleanup",
                            cancellationToken,
                            timeoutMs: 2_700_000);
                        if (cmd.Success)
                            result.ExecutedCategories.Add(category.DisplayNameAr);
                        else
                            result.Warnings.Add($"انتهى تنظيف مخلّفات تحديثات النظام مع ملاحظة (رمز {cmd.ExitCode}).");
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        result.Warnings.Add("تجاوز تنظيف مخلّفات تحديثات النظام المهلة القصوى (45 دقيقة) ولم يكتمل.");
                    }
                }
                continue;
            }

            if (category.Id == StorageCategoryId.WindowsOldUpgrade)
            {
                var winOldPath = category.TargetPaths.FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(winOldPath) && Directory.Exists(winOldPath) && !IsExcluded(winOldPath, exclusions))
                {
                    await CleanWindowsOldDirectoryAsync(winOldPath, exclusions, result, category.DisplayNameAr, cancellationToken);
                }
                continue;
            }

            await Task.Run(() =>
            {
                var filterPattern = category.Id == StorageCategoryId.ThumbnailsCache ? "thumbcache_*.db" : "*";
                foreach (var targetPath in category.TargetPaths)
                {
                    if (!Directory.Exists(targetPath) || IsExcluded(targetPath, exclusions))
                        continue;

                    foreach (var file in EnumerateFilesSafe(targetPath, filterPattern, exclusions, cancellationToken))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            var fi = new FileInfo(file);
                            long size = fi.Length;
                            fi.IsReadOnly = false;
                            fi.Delete();
                            result.FreedBytes += size;
                            result.DeletedFilesCount++;
                        }
                        catch
                        {
                            result.SkippedFilesCount++;
                        }
                    }

                    if (category.Id != StorageCategoryId.ThumbnailsCache)
                    {
                        TryRemoveEmptySubdirectories(targetPath, exclusions);
                    }
                }

                result.ExecutedCategories.Add(category.DisplayNameAr);
            }, cancellationToken);
        }

        return result;
    }

    public Task<List<LargeFileItem>> FindLargeFilesAsync(
        string rootFolder,
        long minSizeBytes,
        IEnumerable<string>? excludedFolders = null,
        int maxResults = 300,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var exclusions = NormalizeExclusions(excludedFolders);
            var items = new List<LargeFileItem>();

            if (!Directory.Exists(rootFolder))
                return items;

            foreach (var file in EnumerateFilesSafe(rootFolder, "*", exclusions, cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var fi = new FileInfo(file);
                    if (fi.Length >= minSizeBytes)
                    {
                        items.Add(new LargeFileItem
                        {
                            FullPath = fi.FullName,
                            FileName = fi.Name,
                            SizeBytes = fi.Length,
                            LastModified = fi.LastWriteTime
                        });
                    }
                }
                catch { }
            }

            return items
                .OrderByDescending(i => i.SizeBytes)
                .Take(maxResults)
                .ToList();
        }, cancellationToken);
    }

    public Task<List<DuplicateFileGroup>> FindDuplicateFilesAsync(
        string rootFolder,
        long minSizeBytes = 1024,
        IEnumerable<string>? excludedFolders = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var exclusions = NormalizeExclusions(excludedFolders);
            if (!Directory.Exists(rootFolder))
                return new List<DuplicateFileGroup>();

            // المرحلة 1: تجميع حسب الحجم الدقيق أولاً لتسريع الفحص
            var bySize = new Dictionary<long, List<string>>();
            foreach (var file in EnumerateFilesSafe(rootFolder, "*", exclusions, cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var fi = new FileInfo(file);
                    if (fi.Length < minSizeBytes)
                        continue;

                    if (!bySize.TryGetValue(fi.Length, out var paths))
                    {
                        paths = [];
                        bySize[fi.Length] = paths;
                    }
                    paths.Add(fi.FullName);
                }
                catch { }
            }

            // المرحلة 2: حساب بصمة SHA-256 فقط للملفات المتساوية في الحجم
            var groups = new List<DuplicateFileGroup>();
            foreach (var kvp in bySize.Where(k => k.Value.Count > 1))
            {
                var byHash = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var path in kvp.Value)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var hash = ComputeSha256(path);
                        if (!byHash.TryGetValue(hash, out var list))
                        {
                            list = [];
                            byHash[hash] = list;
                        }
                        list.Add(path);
                    }
                    catch { }
                }

                foreach (var h in byHash.Where(x => x.Value.Count > 1))
                {
                    groups.Add(new DuplicateFileGroup
                    {
                        HashSha256 = h.Key,
                        FileSizeBytes = kvp.Key,
                        FilePaths = h.Value
                    });
                }
            }

            return groups.OrderByDescending(g => g.ReclaimableBytes).ToList();
        }, cancellationToken);
    }

    public Task<List<string>> FindEmptyFoldersAsync(
        string rootFolder,
        IEnumerable<string>? excludedFolders = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var exclusions = NormalizeExclusions(excludedFolders);
            var emptyFolders = new List<string>();
            if (!Directory.Exists(rootFolder))
                return emptyFolders;

            ScanEmptyFoldersRecursive(rootFolder, rootFolder, exclusions, emptyFolders, cancellationToken);
            return emptyFolders;
        }, cancellationToken);
    }

    private static bool ScanEmptyFoldersRecursive(
        string current,
        string root,
        List<string> exclusions,
        List<string> emptyFolders,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (IsExcluded(current, exclusions))
            return false;

        try
        {
            bool hasFiles = Directory.EnumerateFiles(current).Any();
            bool allSubdirsEmpty = true;
            foreach (var sub in Directory.EnumerateDirectories(current))
            {
                if (!ScanEmptyFoldersRecursive(sub, root, exclusions, emptyFolders, cancellationToken))
                {
                    allSubdirsEmpty = false;
                }
            }

            bool isCurrentEmpty = !hasFiles && allSubdirsEmpty;
            if (isCurrentEmpty && !PathEquals(current, root))
            {
                emptyFolders.Add(current);
            }

            return isCurrentEmpty;
        }
        catch
        {
            return false;
        }
    }

    public int DeleteEmptyFolders(IEnumerable<string> folders)
    {
        int deleted = 0;
        // الحذف من المسارات الأعمق إلى الأعلى
        foreach (var folder in folders.OrderByDescending(f => f.Length))
        {
            try
            {
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                {
                    Directory.Delete(folder, recursive: false);
                    deleted++;
                }
            }
            catch { }
        }
        return deleted;
    }

    public bool DeleteFileSafely(string filePath, bool sendToRecycleBin)
    {
        if (!File.Exists(filePath)) return false;

        try
        {
            if (sendToRecycleBin && OperatingSystem.IsWindows())
            {
                return WindowsNative.SendToRecycleBin(filePath);
            }

            var fi = new FileInfo(filePath);
            fi.IsReadOnly = false;
            fi.Delete();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<List<DriveSummaryItem>> GetDrivesSummaryAsync(CancellationToken cancellationToken = default)
    {
        var ssdLetters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (OperatingSystem.IsWindows())
        {
            try
            {
                const string script = """
                    Get-Partition | Where-Object { $_.DriveLetter } | ForEach-Object {
                        $disk = Get-PhysicalDisk | Where-Object { $_.DeviceId -eq $_.DiskNumber } | Select-Object -First 1
                        if (-not $disk) {
                            $dNum = $_.DiskNumber
                            $disk = Get-PhysicalDisk | Where-Object { $_.DeviceId -eq "$dNum" } | Select-Object -First 1
                        }
                        [PSCustomObject]@{
                            Letter = [string]$_.DriveLetter
                            MediaType = if ($disk) { [string]$disk.MediaType } else { 'Unknown' }
                        }
                    } | ConvertTo-Json -Compress
                    """;
                var res = await ProcessRunner.RunPowerShellAsync(script, cancellationToken, timeoutMs: 15_000);
                if (res.Success && !string.IsNullOrWhiteSpace(res.StandardOutput))
                {
                    var trimmed = res.StandardOutput.Trim();
                    if (!trimmed.StartsWith('[')) trimmed = $"[{trimmed}]";
                    using var doc = JsonDocument.Parse(trimmed);
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        var letter = el.TryGetProperty("Letter", out var l) ? l.GetString() : null;
                        var media = el.TryGetProperty("MediaType", out var m) ? m.GetString() : null;
                        if (!string.IsNullOrWhiteSpace(letter) &&
                            media != null &&
                            media.Contains("SSD", StringComparison.OrdinalIgnoreCase))
                        {
                            ssdLetters.Add(letter.TrimEnd(':'));
                        }
                    }
                }
            }
            catch { }
        }

        var drives = new List<DriveSummaryItem>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady || d.DriveType != DriveType.Fixed)
                    continue;

                var letter = d.Name.TrimEnd('\\', ':');
                bool isSsd = ssdLetters.Contains(letter);
                drives.Add(new DriveSummaryItem
                {
                    Name = d.Name,
                    VolumeLabel = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "قرص محلي" : d.VolumeLabel,
                    DriveFormat = d.DriveFormat,
                    IsSsd = isSsd,
                    MediaTypeAr = isSsd ? "قرص سريع (SSD)" : "قرص صلب قياسي",
                    TotalBytes = d.TotalSize,
                    FreeBytes = d.AvailableFreeSpace
                });
            }
            catch { }
        }

        return drives;
    }

    public async Task<OperationOutcome> OptimizeDriveAsync(DriveSummaryItem drive, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new OperationOutcome { Success = false, MessageAr = "تحسين الأقراص متاح على نظام ويندوز فقط." };
        }

        var driveArg = drive.Name.TrimEnd('\\');
        // على SSD نستخدم ReTrim (/L) فقط ولا نعمل Defrag ضار، وعلى HDD نستخدم /O
        var flags = drive.IsSsd ? $"{driveArg} /L" : $"{driveArg} /O";
        var actionLabel = drive.IsSsd ? "تحسين القرص السريع (SSD)" : "تحسين وترتيب القرص";

        try
        {
            var res = await ProcessRunner.RunAsync("defrag.exe", flags, cancellationToken, timeoutMs: 300_000);
            return res.Success
                ? new OperationOutcome { Success = true, MessageAr = $"تم تنفيذ ({actionLabel}) على القرص {driveArg} بنجاح." }
                : new OperationOutcome { Success = false, MessageAr = $"تعذر إكمال ({actionLabel}) على القرص {driveArg}.", TechnicalDetails = res.StandardError };
        }
        catch (Exception ex)
        {
            return new OperationOutcome { Success = false, MessageAr = $"حدث خطأ أثناء تحسين القرص {driveArg}.", TechnicalDetails = ex.Message };
        }
    }

    private static string ComputeSha256(string filePath)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        return Convert.ToHexString(sha.ComputeHash(stream));
    }

    private static IEnumerable<string> EnumerateFilesSafe(
        string root,
        string searchPattern,
        List<string> exclusions,
        CancellationToken cancellationToken)
    {
        var stack = new Stack<string>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var dir = stack.Pop();

            if (IsExcluded(dir, exclusions))
                continue;

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(dir, searchPattern);
            }
            catch
            {
                continue;
            }

            foreach (var file in files)
            {
                yield return file;
            }

            try
            {
                foreach (var sub in Directory.EnumerateDirectories(dir))
                {
                    if (!IsExcluded(sub, exclusions))
                        stack.Push(sub);
                }
            }
            catch { }
        }
    }

    private static void TryRemoveEmptySubdirectories(string root, List<string> exclusions)
    {
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(root))
            {
                if (IsExcluded(dir, exclusions)) continue;
                TryRemoveEmptySubdirectories(dir, exclusions);
                try
                {
                    if (!Directory.EnumerateFileSystemEntries(dir).Any())
                        Directory.Delete(dir, false);
                }
                catch { }
            }
        }
        catch { }
    }

    private static List<string> NormalizeExclusions(IEnumerable<string>? excludedFolders)
    {
        if (excludedFolders == null) return [];
        return excludedFolders
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool IsExcluded(string path, List<string> exclusions)
    {
        if (exclusions.Count == 0) return false;
        string normalized;
        try
        {
            normalized = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return false;
        }

        foreach (var ex in exclusions)
        {
            if (normalized.Equals(ex, StringComparison.OrdinalIgnoreCase))
                return true;
            if (normalized.StartsWith(ex + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool HasExclusionInsidePath(string rootPath, IEnumerable<string>? excludedFolders)
    {
        var normalizedExclusions = NormalizeExclusions(excludedFolders);
        if (normalizedExclusions.Count == 0 || string.IsNullOrWhiteSpace(rootPath))
            return false;

        string normalizedRoot;
        try
        {
            normalizedRoot = Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return false;
        }

        var prefix = normalizedRoot + Path.DirectorySeparatorChar;
        return normalizedExclusions.Any(ex => ex.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    private static long MeasureDirectorySizeSafe(string rootPath, List<string> exclusions, CancellationToken cancellationToken)
    {
        long total = 0;
        foreach (var file in EnumerateFilesSafe(rootPath, "*", exclusions, cancellationToken))
        {
            try
            {
                total += new FileInfo(file).Length;
            }
            catch { }
        }
        return total;
    }

    private static async Task CleanWindowsOldDirectoryAsync(
        string winOldPath,
        List<string> exclusions,
        StorageCleanResult result,
        string displayNameAr,
        CancellationToken cancellationToken)
    {
        bool hasNestedExclusions = HasExclusionInsidePath(winOldPath, exclusions);

        // إذا كانت هناك استثناءات داخل شجرة Windows.old، ننظف ملفاً بملف احتراماً للاستثناءات ونحسب الحجم الفعلي لكل ملف محذوف
        if (hasNestedExclusions || !OperatingSystem.IsWindows())
        {
            int skippedInWinOld = 0;
            foreach (var file in EnumerateFilesSafe(winOldPath, "*", exclusions, cancellationToken).ToList())
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var fi = new FileInfo(file);
                    long size = fi.Length;
                    fi.IsReadOnly = false;
                    fi.Delete();
                    result.FreedBytes += size;
                    result.DeletedFilesCount++;
                }
                catch (UnauthorizedAccessException) when (OperatingSystem.IsWindows())
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        long size = fi.Length;
                        await ProcessRunner.RunAsync("takeown.exe", $"/F \"{file}\" /A", cancellationToken, timeoutMs: 30_000);
                        await ProcessRunner.RunAsync("icacls.exe", $"\"{file}\" /grant \"*S-1-5-32-544:F\" /Q", cancellationToken, timeoutMs: 30_000);
                        fi.IsReadOnly = false;
                        fi.Delete();
                        result.FreedBytes += size;
                        result.DeletedFilesCount++;
                    }
                    catch
                    {
                        skippedInWinOld++;
                        result.SkippedFilesCount++;
                    }
                }
                catch
                {
                    skippedInWinOld++;
                    result.SkippedFilesCount++;
                }
            }

            TryRemoveEmptySubdirectories(winOldPath, exclusions);
            result.ExecutedCategories.Add(displayNameAr);
            if (skippedInWinOld > 0)
            {
                result.Warnings.Add($"تعذر حذف {skippedInWinOld} ملف مقفل داخل Windows.old (مع احترام جميع المجلدات المستثناة).");
            }
            return;
        }

        // عدم وجود استثناءات داخل الشجرة: نقيس الحجم الفعلي قبل الحذف وبعده (ولا نعتمد على ScannedBytes)
        long beforeBytes = await Task.Run(() => MeasureDirectorySizeSafe(winOldPath, exclusions, cancellationToken), cancellationToken);
        try
        {
            await ProcessRunner.RunAsync("takeown.exe", $"/F \"{winOldPath}\" /R /A /D Y", cancellationToken, timeoutMs: 300_000);
            await ProcessRunner.RunAsync("icacls.exe", $"\"{winOldPath}\" /grant \"*S-1-5-32-544:F\" /T /C /Q", cancellationToken, timeoutMs: 300_000);
            await ProcessRunner.RunAsync("cmd.exe", $"/c rd /s /q \"{winOldPath}\"", cancellationToken, timeoutMs: 300_000);

            long afterBytes = Directory.Exists(winOldPath)
                ? await Task.Run(() => MeasureDirectorySizeSafe(winOldPath, exclusions, cancellationToken), cancellationToken)
                : 0;
            result.FreedBytes += Math.Max(0, beforeBytes - afterBytes);

            if (!Directory.Exists(winOldPath))
            {
                result.ExecutedCategories.Add(displayNameAr);
            }
            else
            {
                result.Warnings.Add("تم حذف معظم محتويات Windows.old لكن بقيت بعض الملفات المقفلة من النظام؛ يُنصح باستكمال إزالتها عبر أداة تنظيف القرص في ويندوز.");
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            long afterBytes = Directory.Exists(winOldPath)
                ? await Task.Run(() => MeasureDirectorySizeSafe(winOldPath, exclusions, cancellationToken), cancellationToken)
                : 0;
            result.FreedBytes += Math.Max(0, beforeBytes - afterBytes);
            result.Warnings.Add("استغرق حذف Windows.old وقتاً أطول من المعتاد؛ بقيت بعض الملفات.");
        }
    }

    private static bool PathEquals(string a, string b)
    {
        return Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Equals(Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// محلل حجم المجلدات: يحسب حجم كل مجلد فرعي مباشر والملفات المباشرة داخل المسار المحدد ويرتبها من الأكبر للأصغر.
    /// </summary>
    public Task<List<FolderSizeItem>> AnalyzeFolderSizesAsync(
        string rootFolder,
        IEnumerable<string>? excludedFolders = null,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var items = new List<FolderSizeItem>();
            if (!Directory.Exists(rootFolder))
                return items;

            var exclusions = NormalizeExclusions(excludedFolders);

            // 1. المجلدات الفرعية المباشرة
            IEnumerable<string> subDirs = [];
            try { subDirs = Directory.EnumerateDirectories(rootFolder).ToList(); } catch { }

            foreach (var subDir in subDirs)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (IsExcluded(subDir, exclusions))
                    continue;

                var dirName = Path.GetFileName(subDir);
                progress?.Report($"جارٍ حساب حجم المجلد: {dirName}");

                long dirBytes = 0;
                int fileCount = 0;
                foreach (var file in EnumerateFilesSafe(subDir, "*", exclusions, cancellationToken))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        dirBytes += new FileInfo(file).Length;
                        fileCount++;
                    }
                    catch { }
                }

                items.Add(new FolderSizeItem
                {
                    Name = dirName,
                    FullPath = subDir,
                    IsDirectory = true,
                    SizeBytes = dirBytes,
                    FileCount = fileCount
                });
            }

            // 2. الملفات الموجودة مباشرة داخل المجلد الجذري
            try
            {
                foreach (var file in Directory.EnumerateFiles(rootFolder))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        var fi = new FileInfo(file);
                        items.Add(new FolderSizeItem
                        {
                            Name = fi.Name,
                            FullPath = fi.FullName,
                            IsDirectory = false,
                            SizeBytes = fi.Length,
                            FileCount = 1
                        });
                    }
                    catch { }
                }
            }
            catch { }

            long total = items.Sum(i => i.SizeBytes);
            foreach (var item in items)
            {
                item.PercentOfParent = total > 0 ? Math.Round((double)item.SizeBytes / total * 100.0, 1) : 0;
            }

            return items.OrderByDescending(i => i.SizeBytes).ToList();
        }, cancellationToken);
    }
}
