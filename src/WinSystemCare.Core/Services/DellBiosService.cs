using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

/// <summary>
/// خدمة التحكم الحقيقي في إعدادات بايوس أجهزة ديل عبر أداة Dell Command | Configure (cctk.exe).
/// تتولى اكتشاف أجهزة ديل، التنزيل الرسمي والتحقق من السلامة والتثبيت الصامت مع إزالة الاختصارات،
/// القراءة الحية للخيارات المدعومة فعلياً على الجهاز فقط، التطبيق الدفعي، النسخ الاحتياطي، والاستعادة.
/// </summary>
public sealed class DellBiosService
{
    public const string FallbackInstallerVersion = "5.2.1.16";
    public const string FallbackInstallerUrl =
        "https://dl.dell.com/FOLDER13914977M/1/Dell-Command-Configure-Application_5RNW8_WIN64_5.2.1.16_A00.EXE";
    public const string FallbackInstallerSha256 =
        "521FAFC70F7F587B49B3F48CCD5FD24474320A43F34ACDF4CC6A72ED22A1E648";
    public const long FallbackInstallerApproxBytes = 86_000_000;

    private const string WingetManifestDirApi =
        "https://api.github.com/repos/microsoft/winget-pkgs/contents/manifests/d/Dell/CommandConfigure";

    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    private static readonly HashSet<string> CliMetaTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "help", "h", "version", "infile", "i", "outfile", "o", "logfile", "l",
        "ovrwrt", "valsetuppwd", "valsyspwd", "valownerpwd", "xml", "report",
        "bootorder", "activebootlist", "bootlisttype", "sequence", "enabledevice", "disabledevice",
        "s", "search", "saveconfig", "completioncode", "advsm"
    };

    private static readonly HashSet<string> ReadOnlySystemInfoTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "sysname", "sysid", "sysrev", "biosver", "biosromsize", "bioscharacteristics",
        "bioscurlang", "bioslistinstalllang", "cctkgenengver", "svctag", "uuid",
        "mfgdate", "firstpowerondate", "reportlogotype", "cpucount", "cpuspeed",
        "hddinfo", "lastbiosupdate", "mem", "minsizeofcontigmem", "tpmclear"
    };

    private static readonly HashSet<string> PasswordTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "setuppwd", "syspwd", "hddpwd"
    };

    private static readonly JsonSerializerOptions CacheJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("WinSystemCare", "1.6.0"));
        return client;
    }

    public static bool IsDellManufacturer(string? manufacturer)
    {
        if (string.IsNullOrWhiteSpace(manufacturer))
            return false;

        return manufacturer.Contains("dell", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// فحص سريع وفوري من السجل لاكتشاف ما إذا كان الجهاز من شركة Dell دون تأخير عند فتح البرنامج.
    /// </summary>
    public DellSystemDetectionResult DetectDellSystemFast()
    {
        if (!OperatingSystem.IsWindows())
            return new DellSystemDetectionResult { IsDell = false };

        try
        {
            string manufacturer = string.Empty;
            string model = string.Empty;
            string biosVersion = string.Empty;

            using (var biosKey = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
            {
                if (biosKey != null)
                {
                    manufacturer = biosKey.GetValue("SystemManufacturer")?.ToString()?.Trim() ?? string.Empty;
                    model = biosKey.GetValue("SystemProductName")?.ToString()?.Trim() ?? string.Empty;
                    biosVersion = biosKey.GetValue("BIOSVersion")?.ToString()?.Trim() ?? string.Empty;
                }
            }

            if (string.IsNullOrWhiteSpace(manufacturer))
            {
                using var sysKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SystemInformation");
                if (sysKey != null)
                {
                    manufacturer = sysKey.GetValue("SystemManufacturer")?.ToString()?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(model))
                        model = sysKey.GetValue("SystemProductName")?.ToString()?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(biosVersion))
                        biosVersion = sysKey.GetValue("BIOSVersion")?.ToString()?.Trim() ?? string.Empty;
                }
            }

            return new DellSystemDetectionResult
            {
                IsDell = IsDellManufacturer(manufacturer),
                Manufacturer = manufacturer,
                Model = model,
                BiosVersion = biosVersion
            };
        }
        catch
        {
            return new DellSystemDetectionResult { IsDell = false };
        }
    }

    public async Task<DellSystemDetectionResult> DetectDellSystemFullAsync(CancellationToken cancellationToken = default)
    {
        var fast = DetectDellSystemFast();
        if (!OperatingSystem.IsWindows())
            return fast;

        try
        {
            const string ps =
                "$cs = Get-CimInstance Win32_ComputerSystem -ErrorAction SilentlyContinue; " +
                "$b = Get-CimInstance Win32_BIOS -ErrorAction SilentlyContinue; " +
                "[PSCustomObject]@{ Manufacturer=$cs.Manufacturer; Model=$cs.Model; BiosVersion=$b.SMBIOSBIOSVersion; ServiceTag=$b.SerialNumber } | ConvertTo-Json -Compress";

            var res = await ProcessRunner.RunPowerShellAsync(ps, cancellationToken, timeoutMs: 15_000);
            if (!res.Success || string.IsNullOrWhiteSpace(res.StandardOutput))
                return fast;

            using var doc = JsonDocument.Parse(res.StandardOutput.Trim());
            var root = doc.RootElement;
            string manufacturer = root.TryGetProperty("Manufacturer", out var m) ? m.GetString()?.Trim() ?? fast.Manufacturer : fast.Manufacturer;
            string model = root.TryGetProperty("Model", out var mo) ? mo.GetString()?.Trim() ?? fast.Model : fast.Model;
            string biosVer = root.TryGetProperty("BiosVersion", out var bv) ? bv.GetString()?.Trim() ?? fast.BiosVersion : fast.BiosVersion;
            string tag = root.TryGetProperty("ServiceTag", out var st) ? st.GetString()?.Trim() ?? string.Empty : string.Empty;

            return new DellSystemDetectionResult
            {
                IsDell = IsDellManufacturer(manufacturer),
                Manufacturer = manufacturer,
                Model = model,
                BiosVersion = biosVer,
                ServiceTag = tag
            };
        }
        catch
        {
            return fast;
        }
    }

    public DellCctkInstallInfo FindInstalledCctk(string? customPath = null)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(customPath))
            candidates.Add(customPath.Trim());

        if (OperatingSystem.IsWindows())
        {
            var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            var pf64 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

            if (!string.IsNullOrWhiteSpace(pf86))
            {
                candidates.Add(Path.Combine(pf86, "Dell", "Command Configure", "X86_64", "cctk.exe"));
                candidates.Add(Path.Combine(pf86, "Dell", "Command Configure", "X86", "cctk.exe"));
            }

            if (!string.IsNullOrWhiteSpace(pf64))
            {
                candidates.Add(Path.Combine(pf64, "Dell", "Command Configure", "X86_64", "cctk.exe"));
                candidates.Add(Path.Combine(pf64, "Dell", "Command Configure", "X86", "cctk.exe"));
            }
        }

        foreach (var path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(path))
            {
                return new DellCctkInstallInfo
                {
                    IsInstalled = true,
                    CctkExePath = path
                };
            }
        }

        return new DellCctkInstallInfo { IsInstalled = false };
    }

    /// <summary>
    /// يجلب رابط الحزمة الرسمية الأحدث من Dell عبر دليل Winget الرسمي (مع التحقق الصارم من نطاق dl.dell.com وبصمة SHA-256)،
    /// ويعود للنسخة الرسمية الموثّقة 5.2.1.16 تلقائياً إذا تعذر الاتصال بـ GitHub.
    /// </summary>
    public async Task<DellInstallerPackageInfo> ResolveLatestInstallerAsync(CancellationToken cancellationToken = default)
    {
        var fallback = new DellInstallerPackageInfo
        {
            Version = FallbackInstallerVersion,
            DownloadUrl = FallbackInstallerUrl,
            Sha256 = FallbackInstallerSha256,
            ExpectedSizeBytes = FallbackInstallerApproxBytes
        };

        try
        {
            using var dirReq = new HttpRequestMessage(HttpMethod.Get, WingetManifestDirApi);
            dirReq.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var dirResp = await SharedHttpClient.SendAsync(dirReq, cancellationToken);
            if (!dirResp.IsSuccessStatusCode)
                return fallback;

            using var dirDoc = JsonDocument.Parse(await dirResp.Content.ReadAsStringAsync(cancellationToken));
            if (dirDoc.RootElement.ValueKind != JsonValueKind.Array)
                return fallback;

            var versions = new List<(string Raw, Version Parsed)>();
            foreach (var item in dirDoc.RootElement.EnumerateArray())
            {
                var name = item.TryGetProperty("name", out var n) ? n.GetString() : null;
                if (!string.IsNullOrWhiteSpace(name) && Version.TryParse(name, out var parsed))
                {
                    versions.Add((name, parsed));
                }
            }

            if (versions.Count == 0)
                return fallback;

            var latest = versions.OrderByDescending(v => v.Parsed).First();
            var manifestUrl = $"{WingetManifestDirApi}/{latest.Raw}/Dell.CommandConfigure.installer.yaml";
            using var manReq = new HttpRequestMessage(HttpMethod.Get, manifestUrl);
            manReq.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var manResp = await SharedHttpClient.SendAsync(manReq, cancellationToken);
            if (!manResp.IsSuccessStatusCode)
                return fallback;

            using var manDoc = JsonDocument.Parse(await manResp.Content.ReadAsStringAsync(cancellationToken));
            if (!manDoc.RootElement.TryGetProperty("content", out var contentProp))
                return fallback;

            var base64 = (contentProp.GetString() ?? string.Empty).Replace("\n", "").Replace("\r", "");
            var yaml = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
            var parsedPkg = ParseWingetInstallerYaml(yaml);
            return parsedPkg ?? fallback;
        }
        catch
        {
            return fallback;
        }
    }

    public static DellInstallerPackageInfo? ParseWingetInstallerYaml(string yaml)
    {
        if (string.IsNullOrWhiteSpace(yaml))
            return null;

        var verMatch = Regex.Match(yaml, @"^\s*PackageVersion:\s*([^\s#]+)", RegexOptions.Multiline);
        var urlMatch = Regex.Match(yaml, @"^\s*InstallerUrl:\s*(https://[^\s#]+)", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        var shaMatch = Regex.Match(yaml, @"^\s*InstallerSha256:\s*([0-9A-Fa-f]{64})", RegexOptions.Multiline);

        if (!urlMatch.Success || !shaMatch.Success)
            return null;

        var url = urlMatch.Groups[1].Value.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            !uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ||
            !uri.Host.Equals("dl.dell.com", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return new DellInstallerPackageInfo
        {
            Version = verMatch.Success ? verMatch.Groups[1].Value.Trim() : FallbackInstallerVersion,
            DownloadUrl = url,
            Sha256 = shaMatch.Groups[1].Value.Trim().ToUpperInvariant(),
            ExpectedSizeBytes = FallbackInstallerApproxBytes
        };
    }

    /// <summary>
    /// ينزّل أداة Dell Command | Configure مباشرة من خادم Dell الرسمي مع الإبلاغ عن الحجم الفعلي،
    /// يتحقق من البصمة الرقمية، يثبّتها بصمت تام (/s)، ويزيل اختصارات سطح المكتب وقائمة ابدأ.
    /// </summary>
    public async Task<(bool Success, string? CctkExePath, string MessageAr)> DownloadAndInstallCctkAsync(
        IProgress<DellInstallProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return (false, null, "تثبيت أداة ديل متاح على نظام ويندوز فقط.");

        progress?.Report(new DellInstallProgress { StageAr = "جاري التحقق من أحدث إصدار رسمي من Dell..." });
        var pkg = await ResolveLatestInstallerAsync(cancellationToken);

        var tempInstaller = Path.Combine(
            Path.GetTempPath(),
            $"Dell_Command_Configure_{pkg.Version}_{Guid.NewGuid():N}.exe");

        try
        {
            using var resp = await SharedHttpClient.GetAsync(pkg.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            resp.EnsureSuccessStatusCode();

            long totalBytes = resp.Content.Headers.ContentLength ?? pkg.ExpectedSizeBytes;
            progress?.Report(new DellInstallProgress
            {
                StageAr = $"جاري تنزيل Dell Command | Configure ({pkg.Version}) — الحجم: {ByteSizeFormatter.Format(totalBytes)}",
                BytesDownloaded = 0,
                TotalBytes = totalBytes
            });

            await using (var remoteStream = await resp.Content.ReadAsStreamAsync(cancellationToken))
            await using (var localStream = File.Create(tempInstaller))
            {
                var buffer = new byte[81920];
                long downloaded = 0;
                int read;
                while ((read = await remoteStream.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await localStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    downloaded += read;
                    progress?.Report(new DellInstallProgress
                    {
                        StageAr = $"جاري تنزيل أداة ديل الرسمية ({ByteSizeFormatter.Format(downloaded)} من {ByteSizeFormatter.Format(totalBytes)})...",
                        BytesDownloaded = downloaded,
                        TotalBytes = totalBytes
                    });
                }
            }

            progress?.Report(new DellInstallProgress
            {
                StageAr = "جاري التحقق من سلامة الملف المحمّل من خادم ديل...",
                BytesDownloaded = totalBytes,
                TotalBytes = totalBytes
            });

            var actualHash = ComputeFileSha256(tempInstaller);
            if (!actualHash.Equals(pkg.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                TryDeleteFile(tempInstaller);
                return (false, null, "فشل التحقق من سلامة ملف التثبيت المحمّل؛ تم إلغاء التثبيت تلقائياً لحمايتك.");
            }

            progress?.Report(new DellInstallProgress
            {
                StageAr = "جاري التثبيت الصامت لأداة Dell Command | Configure (قد يستغرق دقيقة)...",
                BytesDownloaded = totalBytes,
                TotalBytes = totalBytes
            });

            var installRes = await ProcessRunner.RunWithArgumentListAsync(
                tempInstaller,
                ["/s"],
                cancellationToken,
                timeoutMs: 360_000);

            TryDeleteFile(tempInstaller);

            if (!installRes.Success && installRes.ExitCode != 3010)
            {
                return (false, null,
                    $"تعذر إكمال التثبيت الصامت لأداة ديل (رمز الخروج: {installRes.ExitCode}). تأكد من تشغيل البرنامج كمسؤول.");
            }

            // بعض حزم Dell Update Package تطلق عملية تثبيت فرعية تستغرق ثوانٍ إضافية بعد خروج الملف الأول
            var found = FindInstalledCctk();
            for (int waitAttempt = 0; !found.IsInstalled && waitAttempt < 18; waitAttempt++)
            {
                await Task.Delay(1500, cancellationToken);
                found = FindInstalledCctk();
            }

            // إزالة اختصارات سطح المكتب وقائمة ابدأ حتى يبقى التحكم عبر أداتنا وحدها بدون فوضى
            RemoveDellGuiShortcuts();

            if (!found.IsInstalled || string.IsNullOrWhiteSpace(found.CctkExePath))
            {
                return (false, null,
                    "اكتمل تشغيل المثبّت، لكن لم يتم العثور على الملف cctk.exe في المسار القياسي. يمكنك تحديد مساره يدوياً أو إعادة المحاولة.");
            }

            return (true, found.CctkExePath,
                $"تم تنزيل وتثبيت أداة Dell Command | Configure ({pkg.Version}) بنجاح وبشكل صامت، مع تنظيف الاختصارات الزائدة.");
        }
        catch (OperationCanceledException)
        {
            TryDeleteFile(tempInstaller);
            return (false, null, "تم إلغاء تنزيل أو تثبيت أداة ديل.");
        }
        catch (Exception ex)
        {
            TryDeleteFile(tempInstaller);
            return (false, null, $"حدث خطأ أثناء تنزيل أو تثبيت أداة ديل: {ex.Message}");
        }
    }

    public static int RemoveDellGuiShortcuts()
    {
        if (!OperatingSystem.IsWindows())
            return 0;

        int removed = 0;
        var dirsToCheck = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs", "Dell"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "Dell"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Dell"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Dell")
        };

        foreach (var dir in dirsToCheck.Where(d => !string.IsNullOrWhiteSpace(d) && Directory.Exists(d)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                foreach (var lnk in Directory.EnumerateFiles(dir, "*.lnk", SearchOption.AllDirectories))
                {
                    var name = Path.GetFileName(lnk);
                    if (name.Contains("Command", StringComparison.OrdinalIgnoreCase) &&
                        name.Contains("Configure", StringComparison.OrdinalIgnoreCase))
                    {
                        TryDeleteFile(lnk);
                        removed++;
                    }
                }
            }
            catch
            {
                // تجاهل آمن إن لم تتوفر صلاحية على مجلد معين
            }
        }

        return removed;
    }

    /// <summary>
    /// يقرأ جميع خيارات البايوس المدعومة فعلياً على هذا الجهاز بصرامة (عبر دمج cctk -o مع cctk -h والاستعلام المباشر)،
    /// مع جلب القيم المتاحة للقوائم المنسدلة لكل خيار، وترتيب الإقلاع، وحالة كلمات المرور.
    /// </summary>
    public async Task<DellBiosScanResult> ReadLiveBiosAsync(
        string cctkExePath,
        IProgress<DellBiosScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new DellBiosScanResult
            {
                Success = false,
                MessageAr = "قراءة بايوس ديل متاحة على نظام ويندوز فقط."
            };
        }

        if (string.IsNullOrWhiteSpace(cctkExePath) || !File.Exists(cctkExePath))
        {
            return new DellBiosScanResult
            {
                Success = false,
                MessageAr = "لم يتم العثور على ملف أداة ديل (cctk.exe). يرجى تثبيتها أولاً."
            };
        }

        var workingDir = Path.GetDirectoryName(cctkExePath);
        var tempIni = Path.Combine(Path.GetTempPath(), $"wsc_dell_bios_{Guid.NewGuid():N}.ini");

        try
        {
            progress?.Report(new DellBiosScanProgress { StageAr = "جاري قراءة معلومات الجهاز وإصدار أداة ديل..." });
            var sysInfo = await DetectDellSystemFullAsync(cancellationToken);

            // 1. نسخة الأداة
            var verRes = await ProcessRunner.RunWithArgumentListAsync(
                cctkExePath, ["--version"], cancellationToken, timeoutMs: 20_000, workingDirectory: workingDir);
            var cctkVersion = ParseCctkVersion(verRes.StandardOutput);

            // 2. تصدير خيارات البايوس الأساسية عبر cctk -o
            progress?.Report(new DellBiosScanProgress { StageAr = "جاري قراءة الإعدادات الأساسية من البايوس..." });
            var dumpRes = await ProcessRunner.RunWithArgumentListAsync(
                cctkExePath, ["-o", tempIni], cancellationToken, timeoutMs: 45_000, workingDirectory: workingDir);

            if (!File.Exists(tempIni))
            {
                var err = DellBiosCatalog.TranslateErrorAr(dumpRes.ExitCode, dumpRes.StandardError + "\n" + dumpRes.StandardOutput);
                return new DellBiosScanResult
                {
                    Success = false,
                    SystemInfo = sysInfo,
                    CctkVersion = cctkVersion,
                    CctkExePath = cctkExePath,
                    MessageAr = $"تعذرت قراءة إعدادات البايوس من أداة ديل: {err}"
                };
            }

            var iniContent = await File.ReadAllTextAsync(tempIni, cancellationToken);
            var parsedPairs = ParseOutfileIni(iniContent);

            // 3. الاكتشاف الصارم: قراءة قائمة جميع الأوامر المدعومة فعلياً من cctk -h
            progress?.Report(new DellBiosScanProgress { StageAr = "جاري فحص القائمة الشاملة للخيارات المتوافقة مع جهازك (cctk -h)..." });
            var helpListRes = await ProcessRunner.RunWithArgumentListAsync(
                cctkExePath, ["-h"], cancellationToken, timeoutMs: 20_000, workingDirectory: workingDir);
            var (helpEditableTokens, helpReadOnlyTokens) = ParseHelpCommandList(
                helpListRes.StandardOutput + "\n" + helpListRes.StandardError);

            // استبعاد أي خيار أعلنت Dell أنه للقراءة فقط من معلومات النظام (مثل SvcTag*)
            foreach (var ro in helpReadOnlyTokens)
            {
                if (ReadOnlySystemInfoTokens.Contains(ro))
                    parsedPairs.Remove(ro);
            }

            // استعلام مباشر عن أي خيار قابل للتعديل ظهر في cctk -h ولم يظهر في cctk -o
            var discoveredFromHelp = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var missingEditableTokens = helpEditableTokens
                .Where(t => !parsedPairs.ContainsKey(t) &&
                            !PasswordTokens.Contains(t) &&
                            !t.Equals("restorebiossettings", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (missingEditableTokens.Count > 0)
            {
                progress?.Report(new DellBiosScanProgress
                {
                    StageAr = $"جاري التحقق من {missingEditableTokens.Count} خيار إضافي لم يظهر في التصدير الأساسي..."
                });

                foreach (var token in missingEditableTokens)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var qRes = await ProcessRunner.RunWithArgumentListAsync(
                        cctkExePath, [$"--{token}"], cancellationToken, timeoutMs: 10_000, workingDirectory: workingDir);
                    var qVal = ParseDirectQueryValue(qRes.StandardOutput + "\n" + qRes.StandardError, token);
                    if (qVal != null)
                    {
                        parsedPairs[token] = qVal;
                        discoveredFromHelp.Add(token);
                    }
                }
            }

            // 4. فحص كلمات المرور (SetupPwd / SysPwd / HddPwd) مع الاعتماد على cctk -h أيضاً
            var setupPwdStatus = await QueryPasswordStateAsync(
                cctkExePath, workingDir, "--setuppwd",
                listedInHelp: helpEditableTokens.Contains("setuppwd", StringComparer.OrdinalIgnoreCase),
                cancellationToken);
            var sysPwdStatus = await QueryPasswordStateAsync(
                cctkExePath, workingDir, "--syspwd",
                listedInHelp: helpEditableTokens.Contains("syspwd", StringComparer.OrdinalIgnoreCase),
                cancellationToken);
            var hddPwdStatus = await QueryPasswordStateAsync(
                cctkExePath, workingDir, "--hddpwd",
                listedInHelp: helpEditableTokens.Contains("hddpwd", StringComparer.OrdinalIgnoreCase),
                cancellationToken);

            // 5. قراءة ترتيب الإقلاع الحي (مع بديل uefi / legacy وملف INI عند فراغ الجدول الافتراضي)
            progress?.Report(new DellBiosScanProgress { StageAr = "جاري قراءة ترتيب أجهزة الإقلاع..." });
            var bootOrderRes = await ProcessRunner.RunWithArgumentListAsync(
                cctkExePath, ["bootorder"], cancellationToken, timeoutMs: 20_000, workingDirectory: workingDir);
            var bootOrder = ParseBootOrderOutput(bootOrderRes.StandardOutput);

            if (bootOrder.Items.Count == 0)
            {
                var uefiBootRes = await ProcessRunner.RunWithArgumentListAsync(
                    cctkExePath, ["bootorder", "--bootlisttype=uefi"], cancellationToken, timeoutMs: 15_000, workingDirectory: workingDir);
                var uefiBoot = ParseBootOrderOutput(uefiBootRes.StandardOutput);
                if (uefiBoot.Items.Count > 0)
                {
                    bootOrder = uefiBoot;
                }
                else
                {
                    var legacyBootRes = await ProcessRunner.RunWithArgumentListAsync(
                        cctkExePath, ["bootorder", "--bootlisttype=legacy"], cancellationToken, timeoutMs: 15_000, workingDirectory: workingDir);
                    var legacyBoot = ParseBootOrderOutput(legacyBootRes.StandardOutput);
                    if (legacyBoot.Items.Count > 0)
                        bootOrder = legacyBoot;
                }
            }

            if (bootOrder.Items.Count == 0)
            {
                var iniBootFallback = ParseBootOrderFromIniFallback(iniContent);
                if (iniBootFallback.IsSupported)
                    bootOrder = iniBootFallback;
            }

            // 6. بناء قائمة الخيارات الحية مرتبة حسب ترتيب شاشة البايوس
            var options = BuildLiveOptions(parsedPairs, setupPwdStatus, sysPwdStatus, hddPwdStatus, discoveredFromHelp);

            // 7. تجهيز القيم المتاحة للقوائم المنسدلة لكل خيار مسبقاً وحفظها في الذاكرة المؤقتة
            await PreloadAllSupportedValuesAsync(cctkExePath, options, progress, cancellationToken);

            var scanTime = DateTimeOffset.UtcNow;
            return new DellBiosScanResult
            {
                Success = true,
                SystemInfo = sysInfo,
                CctkVersion = cctkVersion,
                CctkExePath = cctkExePath,
                ScannedAtUtc = scanTime,
                LoadedFromCache = false,
                DiscoveredFromHelpCount = discoveredFromHelp.Count,
                IsSetupPasswordSet = setupPwdStatus.IsSet,
                IsSystemPasswordSet = sysPwdStatus.IsSet,
                Options = options,
                BootOrder = bootOrder,
                MessageAr = $"تم فحص وقراءة {options.Count} إعداداً متوافقاً من بايوس جهازك ({sysInfo.Model}) وتجهيز جميع القوائم المنسدلة."
            };
        }
        catch (Exception ex)
        {
            return new DellBiosScanResult
            {
                Success = false,
                MessageAr = $"حدث خطأ أثناء قراءة إعدادات بايوس ديل: {ex.Message}"
            };
        }
        finally
        {
            TryDeleteFile(tempIni);
        }
    }

    private async Task PreloadAllSupportedValuesAsync(
        string cctkExePath,
        List<DellBiosLiveOption> options,
        IProgress<DellBiosScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        var needHelpQuery = new List<DellBiosLiveOption>();

        foreach (var opt in options)
        {
            if (opt.IsReadOnly || opt.ValueKind == DellBiosValueKind.Password || opt.ValueKind == DellBiosValueKind.FreeText)
            {
                opt.IsSupportedValuesLoaded = true;
                continue;
            }

            if (opt.ValueKind == DellBiosValueKind.PrimaryBatteryCharge)
            {
                opt.SupportedValues = opt.Metadata?.CommonValues.ToList()
                    ?? ["Adaptive", "Standard", "ExpressCharge", "PrimAcUse", "Custom"];
                opt.IsSupportedValuesLoaded = true;
                continue;
            }

            if (opt.ValueKind == DellBiosValueKind.NumericRange &&
                opt.Metadata?.RangeMin is int min &&
                opt.Metadata?.RangeMax is int max)
            {
                opt.SupportedValues = BuildRangeValues(min, max, opt.Metadata.RangeStep, opt.CurrentValue);
                opt.IsSupportedValuesLoaded = true;
                continue;
            }

            needHelpQuery.Add(opt);
        }

        if (needHelpQuery.Count == 0)
            return;

        int total = needHelpQuery.Count;
        int done = 0;
        using var gate = new SemaphoreSlim(4, 4);

        var tasks = needHelpQuery.Select(async opt =>
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                await LoadOptionHelpAsync(cctkExePath, opt, cancellationToken);
                int current = Interlocked.Increment(ref done);
                if (current == 1 || current == total || current % 10 == 0)
                {
                    progress?.Report(new DellBiosScanProgress
                    {
                        StageAr = $"جاري تجهيز القيم المتاحة للقوائم المنسدلة ({current} من {total})...",
                        Completed = current,
                        Total = total
                    });
                }
            }
            finally
            {
                gate.Release();
            }
        });

        await Task.WhenAll(tasks);
    }

    private static async Task<(bool IsSupported, bool IsSet, string StatusAr)> QueryPasswordStateAsync(
        string cctkExePath,
        string? workingDir,
        string tokenArg,
        bool listedInHelp,
        CancellationToken cancellationToken)
    {
        try
        {
            var res = await ProcessRunner.RunWithArgumentListAsync(
                cctkExePath, [tokenArg], cancellationToken, timeoutMs: 12_000, workingDirectory: workingDir);
            var combined = (res.StandardOutput + "\n" + res.StandardError).ToLowerInvariant();

            if (combined.Contains("not supported") || combined.Contains("not available"))
                return (false, false, "غير مدعومة");

            if (combined.Contains("is not set") || combined.Contains("not set"))
                return (true, false, "غير مضبوطة");

            if (combined.Contains("is set") || combined.Contains("password is set"))
                return (true, true, "مضبوطة");

            if (combined.Contains("requires an argument") || listedInHelp)
                return (true, false, "مدعومة (تُدار عبر نافذة كلمة المرور)");

            return (res.Success, false, res.Success ? "غير مضبوطة" : "غير مدعومة");
        }
        catch
        {
            return listedInHelp
                ? (true, false, "مدعومة (تُدار عبر نافذة كلمة المرور)")
                : (false, false, "غير مدعومة");
        }
    }

    /// <summary>
    /// يجلب القيم المدعومة فعلياً والوصف الدقيق لخيار واحد (cctk.exe -h --token) ويخزّنها في الخيار.
    /// </summary>
    public async Task<DellOptionHelpInfo> LoadOptionHelpAsync(
        string cctkExePath,
        DellBiosLiveOption option,
        CancellationToken cancellationToken = default)
    {
        if (option.IsSupportedValuesLoaded)
        {
            return new DellOptionHelpInfo
            {
                SupportedValues = option.SupportedValues,
                Description = option.RawHelpDescription,
                IsReadOnly = option.DetectedReadOnlyFromHelp
            };
        }

        if (option.ValueKind == DellBiosValueKind.NumericRange &&
            option.Metadata?.RangeMin is int metaMin &&
            option.Metadata?.RangeMax is int metaMax)
        {
            option.SupportedValues = BuildRangeValues(metaMin, metaMax, option.Metadata.RangeStep, option.CurrentValue);
            option.IsSupportedValuesLoaded = true;
            return new DellOptionHelpInfo
            {
                SupportedValues = option.SupportedValues,
                RangeMin = metaMin,
                RangeMax = metaMax
            };
        }

        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(cctkExePath) || !File.Exists(cctkExePath))
        {
            var fallbackValues = InferFallbackValues(option.CurrentValue, option.Metadata);
            option.SupportedValues = fallbackValues;
            option.IsSupportedValuesLoaded = true;
            return new DellOptionHelpInfo { SupportedValues = fallbackValues };
        }

        try
        {
            var workingDir = Path.GetDirectoryName(cctkExePath);
            var res = await ProcessRunner.RunWithArgumentListAsync(
                cctkExePath, ["-h", $"--{option.Token}"], cancellationToken, timeoutMs: 15_000, workingDirectory: workingDir);

            var help = ParseOptionHelpOutput(res.StandardOutput + "\n" + res.StandardError, option.Token);

            List<string> finalValues;
            if (help.SupportedValues.Count > 0)
            {
                finalValues = [.. help.SupportedValues];
            }
            else if (help.RangeMin is int hMin && help.RangeMax is int hMax && hMax >= hMin && (hMax - hMin) <= 101)
            {
                finalValues = BuildRangeValues(hMin, hMax, 1, option.CurrentValue);
            }
            else
            {
                finalValues = InferFallbackValues(option.CurrentValue, option.Metadata);
            }

            if (!string.IsNullOrWhiteSpace(option.CurrentValue) &&
                option.ValueKind is DellBiosValueKind.EnumChoice or DellBiosValueKind.NumericRange &&
                finalValues.Count > 0 &&
                !finalValues.Any(v => DellBiosLiveOption.AreValuesEquivalent(v, option.CurrentValue)))
            {
                finalValues.Insert(0, option.CurrentValue);
            }

            option.SupportedValues = finalValues;
            option.RawHelpDescription = help.Description;
            option.DetectedReadOnlyFromHelp = help.IsReadOnly;
            option.IsSupportedValuesLoaded = true;

            return help;
        }
        catch
        {
            option.SupportedValues = InferFallbackValues(option.CurrentValue, option.Metadata);
            option.IsSupportedValuesLoaded = true;
            return new DellOptionHelpInfo { SupportedValues = option.SupportedValues };
        }
    }

    // ==================== الذاكرة المؤقتة الدائمة على القرص (DellBiosCache.json) ====================

    public static string GetCacheFilePath(string dataDirectory)
        => Path.Combine(dataDirectory, "DellBiosCache.json");

    public static void SaveScanCache(string dataDirectory, DellBiosScanResult scan)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory) || !scan.Success)
            return;

        try
        {
            Directory.CreateDirectory(dataDirectory);
            var doc = new DellBiosCacheDocument
            {
                SchemaVersion = 2,
                ScannedAtUtc = scan.ScannedAtUtc,
                SystemInfo = scan.SystemInfo,
                CctkVersion = scan.CctkVersion,
                CctkExePath = scan.CctkExePath,
                IsSetupPasswordSet = scan.IsSetupPasswordSet,
                IsSystemPasswordSet = scan.IsSystemPasswordSet,
                DiscoveredFromHelpCount = scan.DiscoveredFromHelpCount,
                BootOrder = scan.BootOrder.Clone(),
                Options = scan.Options.Select(o => new DellBiosCachedOption
                {
                    Token = o.Token,
                    CurrentValue = o.CurrentValue,
                    SupportedValues = [.. o.SupportedValues],
                    IsSupportedValuesLoaded = o.IsSupportedValuesLoaded,
                    RawHelpDescription = o.RawHelpDescription,
                    DetectedReadOnlyFromHelp = o.DetectedReadOnlyFromHelp,
                    DiscoveredFromHelp = o.DiscoveredFromHelp
                }).ToList()
            };

            var cachePath = GetCacheFilePath(dataDirectory);
            var tmpPath = cachePath + ".tmp";
            var json = JsonSerializer.Serialize(doc, CacheJsonOptions);
            File.WriteAllText(tmpPath, json, Encoding.UTF8);
            File.Move(tmpPath, cachePath, overwrite: true);
        }
        catch
        {
            // فشل حفظ الذاكرة المؤقتة لا يجب أن يوقف عمل القسم أبداً
        }
    }

    public static DellBiosScanResult? TryLoadScanCache(
        string dataDirectory,
        string? expectedCctkExePath = null,
        DellSystemDetectionResult? currentSystemInfo = null)
    {
        try
        {
            var cachePath = GetCacheFilePath(dataDirectory);
            if (!File.Exists(cachePath))
                return null;

            var json = File.ReadAllText(cachePath, Encoding.UTF8);
            var doc = JsonSerializer.Deserialize<DellBiosCacheDocument>(json, CacheJsonOptions);
            if (doc == null || doc.SchemaVersion != 2 || doc.Options.Count == 0)
                return null;

            if (currentSystemInfo != null &&
                !string.IsNullOrWhiteSpace(currentSystemInfo.Model) &&
                !string.IsNullOrWhiteSpace(doc.SystemInfo.Model) &&
                !currentSystemInfo.Model.Equals(doc.SystemInfo.Model, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (currentSystemInfo != null &&
                !string.IsNullOrWhiteSpace(currentSystemInfo.BiosVersion) &&
                !string.IsNullOrWhiteSpace(doc.SystemInfo.BiosVersion) &&
                !currentSystemInfo.BiosVersion.Equals(doc.SystemInfo.BiosVersion, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var options = doc.Options
                .Where(o => !string.IsNullOrWhiteSpace(o.Token))
                .Select(o =>
                {
                    var meta = DellBiosCatalog.Find(o.Token);
                    var values = o.SupportedValues.Count > 0
                        ? o.SupportedValues
                        : InferFallbackValues(o.CurrentValue, meta);

                    return new DellBiosLiveOption
                    {
                        Token = o.Token,
                        CurrentValue = o.CurrentValue,
                        SupportedValues = values,
                        IsSupportedValuesLoaded = o.IsSupportedValuesLoaded || values.Count > 0,
                        RawHelpDescription = o.RawHelpDescription,
                        DetectedReadOnlyFromHelp = o.DetectedReadOnlyFromHelp,
                        DiscoveredFromHelp = o.DiscoveredFromHelp,
                        Metadata = meta
                    };
                })
                .OrderBy(o => (int)o.Category)
                .ThenBy(o => o.DisplayOrder)
                .ThenByDescending(o => o.IsCataloged)
                .ThenBy(o => o.TitleAr, StringComparer.CurrentCulture)
                .ToList();

            var localTime = doc.ScannedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            return new DellBiosScanResult
            {
                Success = true,
                SystemInfo = doc.SystemInfo,
                CctkVersion = doc.CctkVersion,
                CctkExePath = string.IsNullOrWhiteSpace(expectedCctkExePath) ? doc.CctkExePath : expectedCctkExePath,
                ScannedAtUtc = doc.ScannedAtUtc,
                LoadedFromCache = true,
                DiscoveredFromHelpCount = doc.DiscoveredFromHelpCount,
                IsSetupPasswordSet = doc.IsSetupPasswordSet,
                IsSystemPasswordSet = doc.IsSystemPasswordSet,
                Options = options,
                BootOrder = doc.BootOrder.Clone(),
                MessageAr = $"تم عرض {options.Count} إعداداً متوافقاً من النتائج المحفوظة (آخر فحص: {localTime}). اضغط «إعادة تحميل الإعدادات المتوافقة» للتحديث من البايوس."
            };
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// يطبّق جميع التغييرات المعلّقة دفعة واحدة (مثل زر Apply في شاشة البايوس)،
    /// ويسجّل التغييرات القابلة للرجوع تلقائياً في دفتر الرجوع الشامل.
    /// </summary>
    public async Task<DellBiosApplyBatchResult> ApplyPendingChangesAsync(
        string cctkExePath,
        IReadOnlyList<DellBiosPendingChange> pendingChanges,
        string? setupPassword,
        AppSettings? settings,
        SettingsStore? settingsStore,
        RollbackService? rollbackService,
        ExecutionLogger? logger,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new DellBiosApplyBatchResult
            {
                Success = false,
                MessageAr = "تطبيق تعديلات بايوس ديل متاح على نظام ويندوز فقط."
            };
        }

        if (pendingChanges.Count == 0)
        {
            return new DellBiosApplyBatchResult
            {
                Success = true,
                MessageAr = "لا توجد تعديلات معلّقة لتطبيقها."
            };
        }

        var workingDir = Path.GetDirectoryName(cctkExePath);
        var results = new List<DellBiosApplyItemResult>();
        bool anyRestartRequired = false;
        bool needsSetupPassword = false;

        foreach (var change in pendingChanges)
        {
            var effectiveNewValue = change.NewValue;
            var args = new List<string> { $"--{change.Token}={effectiveNewValue}" };
            if (!string.IsNullOrEmpty(setupPassword))
            {
                args.Add($"--valsetuppwd={setupPassword}");
            }

            var cmd = await ProcessRunner.RunWithArgumentListAsync(
                cctkExePath, args, cancellationToken, timeoutMs: 30_000, workingDirectory: workingDir);

            var combined = (cmd.StandardOutput + "\n" + cmd.StandardError).Trim();
            bool ok = cmd.Success;

            // بعض خيارات cctk تقبل Enable/Disable وبعضها يقبل Enabled/Disabled (رمز الخطأ 65 = Invalid argument)
            if (!ok && (cmd.ExitCode == 65 || combined.Contains("invalid argument", StringComparison.OrdinalIgnoreCase)))
            {
                var altValue = GetAlternateCliValue(effectiveNewValue);
                if (altValue != null)
                {
                    var retryArgs = new List<string> { $"--{change.Token}={altValue}" };
                    if (!string.IsNullOrEmpty(setupPassword))
                        retryArgs.Add($"--valsetuppwd={setupPassword}");

                    var retryCmd = await ProcessRunner.RunWithArgumentListAsync(
                        cctkExePath, retryArgs, cancellationToken, timeoutMs: 30_000, workingDirectory: workingDir);

                    if (retryCmd.Success)
                    {
                        cmd = retryCmd;
                        combined = (cmd.StandardOutput + "\n" + cmd.StandardError).Trim();
                        ok = true;
                        effectiveNewValue = altValue;
                    }
                }
            }

            if (!ok && (cmd.ExitCode == 191 ||
                        combined.Contains("setup password is required", StringComparison.OrdinalIgnoreCase) ||
                        combined.Contains("valsetuppwd", StringComparison.OrdinalIgnoreCase)))
            {
                needsSetupPassword = true;
            }

            var msgAr = ok
                ? (change.RequiresRestart
                    ? "تم التطبيق بنجاح (يبدأ مفعوله بعد إعادة التشغيل)."
                    : "تم التطبيق بنجاح.")
                : DellBiosCatalog.TranslateErrorAr(cmd.ExitCode, combined);

            if (ok && change.RequiresRestart)
                anyRestartRequired = true;

            results.Add(new DellBiosApplyItemResult
            {
                Token = change.Token,
                TitleAr = change.TitleAr,
                OldValue = change.OldValue,
                NewValue = change.NewValue,
                Success = ok,
                ExitCode = cmd.ExitCode,
                MessageAr = msgAr,
                RequiresRestart = change.RequiresRestart
            });

            // لا نطبع قيم كلمات المرور في السجل أبداً!
            var logDetail = change.IsPasswordChange
                ? $"{change.TitleAr}: {(ok ? "تم التحديث بنجاح" : msgAr)}"
                : $"{change.TitleAr} ({change.Token}): {change.OldValue} -> {change.NewValue} | {msgAr}";
            logger?.Append("بايوس ديل", $"تعديل: {change.TitleAr}", ok, logDetail);

            if (ok && change.IsReversible && !change.IsPasswordChange &&
                settings != null && settingsStore != null && rollbackService != null &&
                !string.IsNullOrWhiteSpace(change.OldValue))
            {
                rollbackService.Record(settings, settingsStore, new RollbackEntry
                {
                    Kind = RollbackKind.DellBios,
                    TitleAr = $"تعديل بايوس ديل: {change.TitleAr}",
                    RestoreDescriptionAr = $"إعادة {change.TitleAr} ({change.Token}) من {change.NewValueDisplayAr} إلى {change.OldValueDisplayAr}",
                    TargetKey = change.Token,
                    PreviousValue = change.OldValue
                });
            }
        }

        int applied = results.Count(r => r.Success);
        int failed = results.Count - applied;

        var summary = failed == 0
            ? (anyRestartRequired
                ? $"تم تطبيق جميع التعديلات بنجاح ({applied} تعديل). يرجى إعادة تشغيل الجهاز لتفعيل التغييرات في البايوس."
                : $"تم تطبيق جميع التعديلات بنجاح ({applied} تعديل).")
            : (applied == 0
                ? $"فشل تطبيق التعديلات ({failed} تعديل). {results.First(r => !r.Success).MessageAr}"
                : $"تم تطبيق {applied} تعديل وفشل {failed} تعديل. راجع التفاصيل أدناه.");

        return new DellBiosApplyBatchResult
        {
            Success = failed == 0,
            HasWarnings = applied > 0 && failed > 0,
            AppliedCount = applied,
            FailedCount = failed,
            RequiresRestart = anyRestartRequired,
            NeedsSetupPassword = needsSetupPassword,
            MessageAr = summary,
            Items = results
        };
    }

    /// <summary>
    /// يطبّق تعديل خيار واحد (يُستخدم أيضاً من دفتر الرجوع الشامل RollbackService).
    /// </summary>
    public async Task<OperationOutcome> ApplySingleOptionAsync(
        string token,
        string value,
        string? setupPassword = null,
        string? customCctkPath = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "تعديل بايوس ديل متاح على نظام ويندوز فقط." };

        var install = FindInstalledCctk(customCctkPath);
        if (!install.IsInstalled || string.IsNullOrWhiteSpace(install.CctkExePath))
            return new OperationOutcome { Success = false, MessageAr = "أداة Dell Command | Configure غير مثبتة." };

        var args = new List<string> { $"--{token}={value}" };
        if (!string.IsNullOrEmpty(setupPassword))
            args.Add($"--valsetuppwd={setupPassword}");

        var res = await ProcessRunner.RunWithArgumentListAsync(
            install.CctkExePath,
            args,
            cancellationToken,
            timeoutMs: 30_000,
            workingDirectory: Path.GetDirectoryName(install.CctkExePath));

        var msg = DellBiosCatalog.TranslateErrorAr(res.ExitCode, res.StandardOutput + "\n" + res.StandardError);
        return new OperationOutcome
        {
            Success = res.Success,
            MessageAr = res.Success
                ? $"تمت إعادة خيار البايوس ({token}) إلى القيمة ({value}) بنجاح. قد تحتاج لإعادة التشغيل لتفعيل الأثر."
                : msg
        };
    }

    /// <summary>
    /// يطبّق تغييرات ترتيب الإقلاع (UEFI / Legacy وترتيب وتفعيل الأجهزة).
    /// </summary>
    public async Task<OperationOutcome> ApplyBootOrderAsync(
        string cctkExePath,
        DellBootOrderState desiredState,
        string? previousActiveBootList,
        string? setupPassword,
        ExecutionLogger? logger,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "تعديل ترتيب الإقلاع متاح على ويندوز فقط." };

        var workingDir = Path.GetDirectoryName(cctkExePath);
        var messages = new List<string>();
        bool allOk = true;

        if (!string.IsNullOrWhiteSpace(desiredState.ActiveBootList) &&
            !string.Equals(desiredState.ActiveBootList, previousActiveBootList, StringComparison.OrdinalIgnoreCase))
        {
            var modeArgs = new List<string> { "bootorder", $"--activebootlist={desiredState.ActiveBootList}" };
            if (!string.IsNullOrEmpty(setupPassword)) modeArgs.Add($"--valsetuppwd={setupPassword}");

            var modeRes = await ProcessRunner.RunWithArgumentListAsync(cctkExePath, modeArgs, cancellationToken, 30_000, workingDir);
            if (!modeRes.Success)
            {
                allOk = false;
                messages.Add("وضع الإقلاع: " + DellBiosCatalog.TranslateErrorAr(modeRes.ExitCode, modeRes.StandardOutput + "\n" + modeRes.StandardError));
            }
        }

        if (desiredState.Items.Count > 0)
        {
            var orderedKeys = desiredState.Items
                .OrderBy(i => i.OrderNumber)
                .Select(i => i.DeviceKey)
                .Where(k => !string.IsNullOrWhiteSpace(k))
                .ToList();

            var enabledKeys = desiredState.Items.Where(i => i.IsEnabled && !string.IsNullOrWhiteSpace(i.DeviceKey)).Select(i => i.DeviceKey).ToList();
            var disabledKeys = desiredState.Items.Where(i => !i.IsEnabled && !string.IsNullOrWhiteSpace(i.DeviceKey)).Select(i => i.DeviceKey).ToList();

            var seqArgs = new List<string> { "bootorder" };
            if (!string.IsNullOrWhiteSpace(desiredState.ActiveBootList))
                seqArgs.Add($"--bootlisttype={desiredState.ActiveBootList}");
            if (orderedKeys.Count > 0)
                seqArgs.Add($"--sequence={string.Join(",", orderedKeys)}");
            if (enabledKeys.Count > 0)
                seqArgs.Add($"--enabledevice={string.Join(",", enabledKeys)}");
            if (disabledKeys.Count > 0)
                seqArgs.Add($"--disabledevice={string.Join(",", disabledKeys)}");
            if (!string.IsNullOrEmpty(setupPassword))
                seqArgs.Add($"--valsetuppwd={setupPassword}");

            var seqRes = await ProcessRunner.RunWithArgumentListAsync(cctkExePath, seqArgs, cancellationToken, 30_000, workingDir);
            if (!seqRes.Success)
            {
                allOk = false;
                messages.Add(DellBiosCatalog.TranslateErrorAr(seqRes.ExitCode, seqRes.StandardOutput + "\n" + seqRes.StandardError));
            }
        }

        var summary = allOk
            ? "تم حفظ ترتيب الإقلاع بنجاح. سيُطبّق الترتيب الجديد عند إعادة التشغيل القادمة."
            : $"تعذر حفظ بعض إعدادات ترتيب الإقلاع: {string.Join(" | ", messages)}";

        logger?.Append("بايوس ديل", "تعديل ترتيب الإقلاع", allOk, summary);
        return new OperationOutcome { Success = allOk, MessageAr = summary };
    }

    public async Task<OperationOutcome> ExportBackupIniAsync(
        string cctkExePath,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "التصدير متاح على ويندوز فقط." };

        var res = await ProcessRunner.RunWithArgumentListAsync(
            cctkExePath,
            ["-o", destinationPath],
            cancellationToken,
            timeoutMs: 45_000,
            workingDirectory: Path.GetDirectoryName(cctkExePath));

        return res.Success && File.Exists(destinationPath)
            ? new OperationOutcome { Success = true, MessageAr = $"تم حفظ نسخة احتياطية كاملة لإعدادات البايوس في:\n{destinationPath}" }
            : new OperationOutcome { Success = false, MessageAr = DellBiosCatalog.TranslateErrorAr(res.ExitCode, res.StandardOutput + "\n" + res.StandardError) };
    }

    public async Task<OperationOutcome> ImportBackupIniAsync(
        string cctkExePath,
        string iniPath,
        string? setupPassword,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new OperationOutcome { Success = false, MessageAr = "الاستعادة متاحة على ويندوز فقط." };

        if (!File.Exists(iniPath))
            return new OperationOutcome { Success = false, MessageAr = "ملف النسخة الاحتياطية المحدد غير موجود." };

        var args = new List<string> { "-i", iniPath };
        if (!string.IsNullOrEmpty(setupPassword))
            args.Add($"--valsetuppwd={setupPassword}");

        var res = await ProcessRunner.RunWithArgumentListAsync(
            cctkExePath,
            args,
            cancellationToken,
            timeoutMs: 60_000,
            workingDirectory: Path.GetDirectoryName(cctkExePath));

        return res.Success
            ? new OperationOutcome { Success = true, MessageAr = "تمت استعادة إعدادات البايوس من النسخة الاحتياطية بنجاح. يرجى إعادة تشغيل الجهاز لتطبيق كافة الإعدادات." }
            : new OperationOutcome
            {
                Success = false,
                HasWarnings = true,
                MessageAr = $"اكتملت الاستعادة مع بعض الملاحظات أو الأخطاء: {DellBiosCatalog.TranslateErrorAr(res.ExitCode, res.StandardOutput + "\n" + res.StandardError)}"
            };
    }

    // ==================== أدوات التحليل النقية (قابلة للاختبار الكامل على Linux وWindows) ====================

    public static string ParseCctkVersion(string? output)
    {
        if (string.IsNullOrWhiteSpace(output)) return string.Empty;
        var m = Regex.Match(output, @"(\d+\.\d+(?:\.\d+){0,2})");
        return m.Success ? m.Groups[1].Value : output.Trim();
    }

    public static Dictionary<string, string> ParseOutfileIni(string iniContent)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(iniContent))
            return result;

        var lines = iniContent.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#') || line.StartsWith('['))
                continue;

            int eq = line.IndexOf('=');
            if (eq <= 0)
                continue;

            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();

            if (key.Length == 0 || CliMetaTokens.Contains(key) || ReadOnlySystemInfoTokens.Contains(key))
                continue;

            result[key] = value;
        }

        return result;
    }

    /// <summary>
    /// يحلّل مخرجات cctk -h لاستخراج كل الخيارات القابلة للتعديل (--Token) وخيارات القراءة فقط (--Token*).
    /// </summary>
    public static (List<string> EditableTokens, List<string> ReadOnlyTokens) ParseHelpCommandList(string helpOutput)
    {
        var editable = new List<string>();
        var readOnly = new List<string>();
        if (string.IsNullOrWhiteSpace(helpOutput))
            return (editable, readOnly);

        var seenEditable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenReadOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match m in Regex.Matches(helpOutput, @"--([A-Za-z][A-Za-z0-9_]+)(\*?)"))
        {
            var token = m.Groups[1].Value.Trim();
            bool isReadOnly = m.Groups[2].Value == "*";

            if (token.Length == 0 || CliMetaTokens.Contains(token))
                continue;

            if (isReadOnly)
            {
                if (seenReadOnly.Add(token))
                    readOnly.Add(token);
            }
            else
            {
                if (seenEditable.Add(token))
                    editable.Add(token);
            }
        }

        return (editable, readOnly);
    }

    /// <summary>
    /// يستخرج قيمة خيار واحد من ناتج الاستعلام المباشر (cctk --token) إن كان مدعوماً.
    /// </summary>
    public static string? ParseDirectQueryValue(string output, string token)
    {
        if (string.IsNullOrWhiteSpace(output) || string.IsNullOrWhiteSpace(token))
            return null;

        var lower = output.ToLowerInvariant();
        if (lower.Contains("not available") ||
            lower.Contains("not supported") ||
            lower.Contains("usage error") ||
            lower.Contains("requires an argument"))
        {
            return null;
        }

        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            int eq = line.IndexOf('=');
            if (eq <= 0)
                continue;

            var key = line[..eq].Trim();
            if (key.Equals(token, StringComparison.OrdinalIgnoreCase))
                return line[(eq + 1)..].Trim();
        }

        return null;
    }

    public static List<string> BuildRangeValues(int min, int max, int step = 1, string? currentValue = null)
    {
        if (step <= 0) step = 1;
        var list = new List<string>();
        for (int v = min; v <= max; v += step)
            list.Add(v.ToString());

        if (!string.IsNullOrWhiteSpace(currentValue) &&
            !list.Contains(currentValue.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            list.Insert(0, currentValue.Trim());
        }

        return list;
    }

    public static string? GetAlternateCliValue(string? value)
    {
        var trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Equals("Disable", StringComparison.OrdinalIgnoreCase))
            return "Disabled";
        if (trimmed.Equals("Disabled", StringComparison.OrdinalIgnoreCase))
            return "Disable";
        if (trimmed.Equals("Enable", StringComparison.OrdinalIgnoreCase))
            return "Enabled";
        if (trimmed.Equals("Enabled", StringComparison.OrdinalIgnoreCase))
            return "Enable";
        return null;
    }

    public static List<string> InferFallbackValues(string? currentValue, DellBiosOptionMetadata? meta)
    {
        if (meta != null)
        {
            if (meta.ValueKind == DellBiosValueKind.NumericRange &&
                meta.RangeMin is int min && meta.RangeMax is int max)
            {
                return BuildRangeValues(min, max, meta.RangeStep, currentValue);
            }

            if (meta.CommonValues.Count > 0)
            {
                var list = meta.CommonValues.ToList();
                if (!string.IsNullOrWhiteSpace(currentValue) &&
                    meta.ValueKind == DellBiosValueKind.EnumChoice &&
                    !list.Any(v => DellBiosLiveOption.AreValuesEquivalent(v, currentValue)))
                {
                    list.Insert(0, currentValue.Trim());
                }
                return list;
            }
        }

        var trimmed = (currentValue ?? string.Empty).Trim();
        if (trimmed.Equals("Enabled", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Disabled", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Enable", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Disable", StringComparison.OrdinalIgnoreCase))
            return ["Enable", "Disable"];

        if (trimmed.Equals("On", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Off", StringComparison.OrdinalIgnoreCase))
            return ["On", "Off"];

        if (trimmed.Equals("Yes", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("No", StringComparison.OrdinalIgnoreCase))
            return ["Yes", "No"];

        if (trimmed.Equals("Keep", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Clear", StringComparison.OrdinalIgnoreCase))
            return ["Keep", "Clear"];

        if (trimmed.Equals("Lock", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("Unlock", StringComparison.OrdinalIgnoreCase))
            return ["Lock", "Unlock"];

        return string.IsNullOrWhiteSpace(trimmed) ? [] : [trimmed];
    }

    public static List<DellBiosLiveOption> BuildLiveOptions(
        IReadOnlyDictionary<string, string> parsedPairs,
        (bool IsSupported, bool IsSet) setupPwdState,
        (bool IsSupported, bool IsSet) sysPwdState)
    {
        return BuildLiveOptions(
            parsedPairs,
            (setupPwdState.IsSupported, setupPwdState.IsSet, setupPwdState.IsSet ? "مضبوطة" : "غير مضبوطة"),
            (sysPwdState.IsSupported, sysPwdState.IsSet, sysPwdState.IsSet ? "مضبوطة" : "غير مضبوطة"),
            (false, false, "غير مدعومة"),
            null);
    }

    public static List<DellBiosLiveOption> BuildLiveOptions(
        IReadOnlyDictionary<string, string> parsedPairs,
        (bool IsSupported, bool IsSet, string StatusAr) setupPwdState,
        (bool IsSupported, bool IsSet, string StatusAr) sysPwdState,
        (bool IsSupported, bool IsSet, string StatusAr) hddPwdState,
        IReadOnlySet<string>? discoveredFromHelp)
    {
        var list = new List<DellBiosLiveOption>();

        foreach (var kv in parsedPairs)
        {
            var meta = DellBiosCatalog.Find(kv.Key);
            list.Add(new DellBiosLiveOption
            {
                Token = kv.Key,
                CurrentValue = kv.Value,
                DiscoveredFromHelp = discoveredFromHelp?.Contains(kv.Key) ?? false,
                Metadata = meta
            });
        }

        // إدراج خيارات إدارة كلمات مرور البايوس والنظام والقرص إذا كان الجهاز يدعمها
        if (setupPwdState.IsSupported && !parsedPairs.ContainsKey("setuppwd"))
        {
            list.Add(new DellBiosLiveOption
            {
                Token = "setuppwd",
                CurrentValue = setupPwdState.StatusAr,
                DiscoveredFromHelp = true,
                Metadata = DellBiosCatalog.Find("setuppwd")
            });
        }

        if (sysPwdState.IsSupported && !parsedPairs.ContainsKey("syspwd"))
        {
            list.Add(new DellBiosLiveOption
            {
                Token = "syspwd",
                CurrentValue = sysPwdState.StatusAr,
                DiscoveredFromHelp = true,
                Metadata = DellBiosCatalog.Find("syspwd")
            });
        }

        if (hddPwdState.IsSupported && !parsedPairs.ContainsKey("hddpwd"))
        {
            list.Add(new DellBiosLiveOption
            {
                Token = "hddpwd",
                CurrentValue = hddPwdState.StatusAr,
                DiscoveredFromHelp = true,
                Metadata = DellBiosCatalog.Find("hddpwd")
            });
        }

        return list
            .OrderBy(o => (int)o.Category)
            .ThenBy(o => o.DisplayOrder)
            .ThenByDescending(o => o.IsCataloged)
            .ThenBy(o => o.TitleAr, StringComparer.CurrentCulture)
            .ToList();
    }

    public static DellOptionHelpInfo ParseOptionHelpOutput(string helpOutput, string token)
    {
        if (string.IsNullOrWhiteSpace(helpOutput))
            return new DellOptionHelpInfo();

        var lower = helpOutput.ToLowerInvariant();
        bool isReadOnly = lower.Contains("read-only") ||
                          lower.Contains("read only") ||
                          lower.Contains("cannot be modified");

        var plusValues = new List<string>();
        var genericValues = new List<string>();
        var descLines = new List<string>();
        int? rangeMin = null;
        int? rangeMax = null;

        var lines = helpOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        bool inDesc = false;
        bool inArgumentsBlock = false;

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;

            // صيغة Dell للقيم المدعومة على الجهاز الحالي: "+enable" أو "+ahci" (بينما "-" تعني غير مدعوم على هذا الجهاز)
            var plusMatch = Regex.Match(line, @"^\+\s*([A-Za-z0-9_\-\.:]+)\b");
            if (plusMatch.Success)
            {
                var v = plusMatch.Groups[1].Value.Trim();
                if (!plusValues.Contains(v, StringComparer.OrdinalIgnoreCase))
                    plusValues.Add(v);
                continue;
            }

            // صيغة Usage: cctk --sataoperation=<ahci|raid|disabled> أو --fastboot=minimal|thorough|auto
            var usageMatch = Regex.Match(
                line,
                $@"--?{Regex.Escape(token)}\s*=\s*<?([A-Za-z0-9_\-\.\|\s,]+)>?",
                RegexOptions.IgnoreCase);
            if (usageMatch.Success && usageMatch.Groups[1].Value.Contains('|'))
            {
                foreach (var part in usageMatch.Groups[1].Value.Split('|', StringSplitOptions.RemoveEmptyEntries))
                {
                    var v = part.Trim().Trim('<', '>', '[', ']');
                    if (v.Length > 0 && !v.Contains(' ') && !genericValues.Contains(v, StringComparer.OrdinalIgnoreCase))
                        genericValues.Add(v);
                }
            }

            // صيغة Valid arguments: enable, disable أو Possible values: ...
            var validArgsMatch = Regex.Match(line, @"^(?:Valid\s+arguments?|Possible\s+values?|Arguments?)\s*:\s*(.*)$", RegexOptions.IgnoreCase);
            if (validArgsMatch.Success)
            {
                inDesc = false;
                var rest = validArgsMatch.Groups[1].Value.Trim();
                if (rest.Length == 0)
                {
                    inArgumentsBlock = true;
                }
                else
                {
                    inArgumentsBlock = false;
                    foreach (var part in rest.Split([',', '|', '/'], StringSplitOptions.RemoveEmptyEntries))
                    {
                        var v = part.Trim().Trim('.');
                        if (v.Length > 0 && !v.Contains(' ') && !genericValues.Contains(v, StringComparer.OrdinalIgnoreCase))
                            genericValues.Add(v);
                    }
                }
                continue;
            }

            // استخراج مدى رقمي مثل (0 - 23) أو 15 to 100 أو <0-15>
            if (rangeMin == null)
            {
                var rangeMatch = Regex.Match(line, @"(?:range|between|values?|\(|<|\[)\s*(\d{1,3})\s*(?:-|to|\.\.)\s*(\d{1,3})", RegexOptions.IgnoreCase);
                if (rangeMatch.Success &&
                    int.TryParse(rangeMatch.Groups[1].Value, out int rMin) &&
                    int.TryParse(rangeMatch.Groups[2].Value, out int rMax) &&
                    rMax > rMin && (rMax - rMin) <= 101)
                {
                    rangeMin = rMin;
                    rangeMax = rMax;
                }
            }

            if (inArgumentsBlock)
            {
                if (line.StartsWith("Example", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("Note", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("Usage", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("Description", StringComparison.OrdinalIgnoreCase))
                {
                    inArgumentsBlock = false;
                }
                else
                {
                    if (line.Contains('|') || line.Contains(',') || line.Contains('/'))
                    {
                        foreach (var part in line.Split(['|', ',', '/'], StringSplitOptions.RemoveEmptyEntries))
                        {
                            var v = part.Trim().Trim('<', '>', '[', ']', '.');
                            if (v.Length > 0 && !v.Contains(' ') && !v.StartsWith('-') && !genericValues.Contains(v, StringComparer.OrdinalIgnoreCase))
                                genericValues.Add(v);
                        }
                    }
                    else
                    {
                        var argLineMatch = Regex.Match(line, @"^([A-Za-z0-9_\-\.]+)\s*(?::|-|\s|$)");
                        if (argLineMatch.Success)
                        {
                            var v = argLineMatch.Groups[1].Value.Trim();
                            if (v.Length > 0 && !v.StartsWith('-') && !genericValues.Contains(v, StringComparer.OrdinalIgnoreCase))
                                genericValues.Add(v);
                        }
                    }
                    continue;
                }
            }

            if (line.StartsWith("Description", StringComparison.OrdinalIgnoreCase))
            {
                inDesc = true;
                int colon = line.IndexOf(':');
                if (colon >= 0 && colon + 1 < line.Length)
                    descLines.Add(line[(colon + 1)..].Trim());
                continue;
            }

            if (inDesc)
            {
                if (line.StartsWith("Usage", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("Example", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("Valid", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("Note", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith('-') || line.StartsWith('+'))
                {
                    inDesc = false;
                }
                else
                {
                    descLines.Add(line);
                }
            }
        }

        // إذا أرجعت Dell قيماً مسبوقة بعلامة + (المدعومة فعلياً على الجهاز الحالي)، نعتمدها حصراً
        var chosenValues = plusValues.Count > 0 ? plusValues : genericValues;

        return new DellOptionHelpInfo
        {
            SupportedValues = chosenValues,
            Description = string.Join(" ", descLines).Trim(),
            IsReadOnly = isReadOnly,
            RangeMin = rangeMin,
            RangeMax = rangeMax
        };
    }

    /// <summary>
    /// بديل ذكي لقراءة ترتيب الإقلاع من مخرجات cctk -o إذا أرجع أمر cctk bootorder جدولاً فارغاً.
    /// </summary>
    public static DellBootOrderState ParseBootOrderFromIniFallback(string iniContent)
    {
        if (string.IsNullOrWhiteSpace(iniContent))
            return new DellBootOrderState { IsSupported = false };

        string activeList = string.Empty;
        var items = new List<DellBootOrderItem>();

        foreach (var raw in iniContent.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (!line.StartsWith("BootOrder=", StringComparison.OrdinalIgnoreCase))
                continue;

            var payload = line["BootOrder=".Length..].Trim();
            if (payload.StartsWith("activebootlist,", StringComparison.OrdinalIgnoreCase))
            {
                activeList = payload["activebootlist,".Length..].Trim().ToLowerInvariant();
                continue;
            }

            var parts = payload.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string deviceType = string.IsNullOrWhiteSpace(activeList) ? "UEFI" : activeList.ToUpperInvariant();
            int order = 1;

            foreach (var part in parts)
            {
                if (part.Equals("uefitype", StringComparison.OrdinalIgnoreCase))
                {
                    deviceType = "UEFI";
                    continue;
                }
                if (part.Equals("legacytype", StringComparison.OrdinalIgnoreCase))
                {
                    deviceType = "Legacy";
                    continue;
                }

                bool enabled = !part.StartsWith('-');
                var key = part.TrimStart('+', '-').Trim();
                if (key.Length == 0) continue;

                items.Add(new DellBootOrderItem
                {
                    OrderNumber = order++,
                    DeviceType = deviceType,
                    DeviceKey = key,
                    IsEnabled = enabled,
                    Name = key.Equals("hdd", StringComparison.OrdinalIgnoreCase)
                        ? "القرص الداخلي / نظام التشغيل (HDD / UEFI)"
                        : key
                });
            }
        }

        return new DellBootOrderState
        {
            IsSupported = items.Count > 0 || !string.IsNullOrWhiteSpace(activeList),
            ActiveBootList = string.IsNullOrWhiteSpace(activeList) ? "uefi" : activeList,
            Items = items,
            RawOutput = iniContent
        };
    }

    public static DellBootOrderState ParseBootOrderOutput(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
            return new DellBootOrderState { IsSupported = false, RawOutput = string.Empty };

        var activeList = string.Empty;
        var items = new List<DellBootOrderItem>();

        var activeMatch = Regex.Match(output, @"Active\s+Boot\s+List\s*:\s*([A-Za-z]+)", RegexOptions.IgnoreCase);
        if (activeMatch.Success)
            activeList = activeMatch.Groups[1].Value.Trim().ToLowerInvariant();

        // أمثلة مخرجات cctk bootorder الحقيقية:
        // BootList Type : uefi
        // 1    UEFI   uefi.1    Enabled    Windows Boot Manager
        // أو جدول مفصول بمسافات/Tab:
        // DeviceType   OrderNumber   Device   Status   Description
        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 ||
                line.StartsWith("Boot", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Active", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Device", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Order", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("---", StringComparison.Ordinal))
            {
                continue;
            }

            // نمط 1: <Order> <Type> <DeviceKey> <Enabled|Disabled> <Description...>
            var m1 = Regex.Match(line, @"^(\d+)\s+(UEFI|Legacy|HDD|USB|CDROM|Floppy|NIC)\s+([^\s]+)\s+(Enabled|Disabled)\s+(.+)$", RegexOptions.IgnoreCase);
            if (m1.Success)
            {
                items.Add(new DellBootOrderItem
                {
                    OrderNumber = int.Parse(m1.Groups[1].Value),
                    DeviceType = m1.Groups[2].Value.Trim(),
                    DeviceKey = m1.Groups[3].Value.Trim(),
                    IsEnabled = m1.Groups[4].Value.Equals("Enabled", StringComparison.OrdinalIgnoreCase),
                    Name = m1.Groups[5].Value.Trim()
                });
                continue;
            }

            // نمط 2: <Type> <Order> <DeviceKey> <Enabled|Disabled> <Description...>
            var m2 = Regex.Match(line, @"^(UEFI|Legacy)\s+(\d+)\s+([^\s]+)\s+(Enabled|Disabled)\s+(.+)$", RegexOptions.IgnoreCase);
            if (m2.Success)
            {
                items.Add(new DellBootOrderItem
                {
                    DeviceType = m2.Groups[1].Value.Trim(),
                    OrderNumber = int.Parse(m2.Groups[2].Value),
                    DeviceKey = m2.Groups[3].Value.Trim(),
                    IsEnabled = m2.Groups[4].Value.Equals("Enabled", StringComparison.OrdinalIgnoreCase),
                    Name = m2.Groups[5].Value.Trim()
                });
                continue;
            }

            // نمط 3 (إصدارات أحدث): <Order> <DeviceKey> <Enabled|Disabled> <Description...>
            var m3 = Regex.Match(line, @"^(\d+)\s+([^\s]+)\s+(Enabled|Disabled)\s+(.+)$", RegexOptions.IgnoreCase);
            if (m3.Success)
            {
                items.Add(new DellBootOrderItem
                {
                    OrderNumber = int.Parse(m3.Groups[1].Value),
                    DeviceType = string.IsNullOrWhiteSpace(activeList) ? "UEFI" : activeList.ToUpperInvariant(),
                    DeviceKey = m3.Groups[2].Value.Trim(),
                    IsEnabled = m3.Groups[3].Value.Equals("Enabled", StringComparison.OrdinalIgnoreCase),
                    Name = m3.Groups[4].Value.Trim()
                });
            }
        }

        return new DellBootOrderState
        {
            IsSupported = items.Count > 0 || !string.IsNullOrWhiteSpace(activeList),
            ActiveBootList = string.IsNullOrWhiteSpace(activeList) ? "uefi" : activeList,
            Items = items.OrderBy(i => i.OrderNumber).ToList(),
            RawOutput = output
        };
    }

    private static string ComputeFileSha256(string filePath)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        return Convert.ToHexString(sha.ComputeHash(stream));
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch { }
    }
}
