using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WinSystemCare.Core.Models;

namespace WinSystemCare.Core.Services;

/// <summary>
/// محرك حاوية النسخ الاحتياطي المشفّرة للتعريفات (.wscdrv):
/// يجمع جميع التعريفات في ملف واحد مضغوط ومشفّر بـ AES-256-CBC + HMAC-SHA256
/// لحمايته تماماً من تدخّل مضادات الفيروسات (Windows Defender) مع ترويسة فهرس مقروءة للمعاينة الفورية.
/// يدعم وضعين: «التشفير الآلي» (بمفتاح مدمج خاص بأداة صيانة النظام) أو «كلمة مرور مخصصة».
/// </summary>
public static class DriverBackupCrypto
{
    public const string FileExtension = ".wscdrv";
    private static readonly byte[] MagicBytes = Encoding.ASCII.GetBytes("WSC_DRV_V1");
    private const int SaltLength = 16;
    private const int IvLength = 16;
    private const int HmacLength = 32;
    private const int Pbkdf2Iterations = 120_000;

    // سرّ مدمج خاص بـ «التشفير الآلي» حتى تتعرف أداتنا وحدها على النسخة الاحتياطية وتفكّها دون مطالبة المستخدم بكلمة مرور
    private const string AutoProtectionSecret = "WinSystemCare::AutoDriverVault::v1::A94F2C8E-6B1D-4D7A-9F31-7E2C5B8A04D6";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// يضغط مجلد التعريفات المصدرة في ملف واحد مشفّر بامتداد .wscdrv.
    /// </summary>
    public static void CreateProtectedArchive(
        string sourceDirectory,
        string destinationFilePath,
        DriverBackupManifest manifest,
        DriverBackupProtectionMode protectionMode,
        string? customPassword = null)
    {
        if (!Directory.Exists(sourceDirectory))
            throw new DirectoryNotFoundException("مجلد التعريفات المؤقت غير موجود.");

        if (protectionMode == DriverBackupProtectionMode.CustomPassword && string.IsNullOrEmpty(customPassword))
            throw new ArgumentException("يجب إدخال كلمة مرور عند اختيار وضع التشفير بكلمة مرور مخصصة.");

        manifest.ProtectionMode = protectionMode;
        var manifestBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifest, JsonOptions));

        var tempZip = Path.Combine(Path.GetTempPath(), $"wsc_drv_zip_{Guid.NewGuid():N}.zip");
        var tempOut = destinationFilePath + ".tmp";

        try
        {
            ZipFile.CreateFromDirectory(sourceDirectory, tempZip, CompressionLevel.Optimal, includeBaseDirectory: false);

            var salt = RandomNumberGenerator.GetBytes(SaltLength);
            var iv = RandomNumberGenerator.GetBytes(IvLength);
            var secret = protectionMode == DriverBackupProtectionMode.Auto ? AutoProtectionSecret : customPassword!;
            var (encKey, macKey) = DeriveKeys(secret, salt);

            var parentDir = Path.GetDirectoryName(destinationFilePath);
            if (!string.IsNullOrWhiteSpace(parentDir))
                Directory.CreateDirectory(parentDir);

            // تنسيق الملف:
            // [Magic 10B] [Mode 1B] [ManifestLen 4B] [Manifest UTF8] [Salt 16B] [IV 16B] [HMAC 32B] [AES-256-CBC Ciphertext]
            using (var outStream = new FileStream(tempOut, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                // 1. الترويسة المقروءة
                outStream.Write(MagicBytes);
                outStream.WriteByte((byte)protectionMode);

                Span<byte> lenBuf = stackalloc byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(lenBuf, manifestBytes.Length);
                outStream.Write(lenBuf);
                outStream.Write(manifestBytes);
                outStream.Write(salt);
                outStream.Write(iv);

                long hmacPosition = outStream.Position;
                outStream.Write(new byte[HmacLength]); // حجز مكان بصمة HMAC-SHA256

                // 2. تشفير ملف ZIP إلى المجرى
                using (var aes = Aes.Create())
                {
                    aes.KeySize = 256;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = encKey;
                    aes.IV = iv;

                    using var cryptoStream = new CryptoStream(outStream, aes.CreateEncryptor(), CryptoStreamMode.Write, leaveOpen: true);
                    using var zipStream = File.OpenRead(tempZip);
                    zipStream.CopyTo(cryptoStream);
                    cryptoStream.FlushFinalBlock();
                }

                // 3. حساب بصمة HMAC-SHA256 على كامل الترويسة + النص المشفّر (Encrypt-then-MAC)
                var computedMac = ComputeFileHmac(outStream, hmacPosition, macKey);
                outStream.Position = hmacPosition;
                outStream.Write(computedMac);
                outStream.Flush(flushToDisk: true);
            }

            File.Move(tempOut, destinationFilePath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempOut);
            throw;
        }
        finally
        {
            TryDeleteFile(tempZip);
        }
    }

    /// <summary>
    /// يقرأ فهرس التعريفات ونوع الحماية من ترويسة ملف .wscdrv فوراً دون الحاجة لفك التشفير.
    /// </summary>
    public static DriverBackupManifest ReadManifest(string archiveFilePath)
    {
        if (!File.Exists(archiveFilePath))
            throw new FileNotFoundException("ملف النسخة الاحتياطية غير موجود.", archiveFilePath);

        using var stream = File.OpenRead(archiveFilePath);
        var (_, manifest, _, _, _, _) = ReadHeader(stream);
        return manifest;
    }

    /// <summary>
    /// يتحقق من سلامة ملف .wscdrv وصحة المفتاح/كلمة المرور ثم يفك التعريفات (الكل أو المحدد فقط) إلى مجلد مؤقت.
    /// </summary>
    public static (bool Success, string MessageAr, int ExtractedInfCount) ExtractProtectedArchive(
        string archiveFilePath,
        string destinationDirectory,
        string? customPassword = null,
        IReadOnlySet<string>? selectedFolderNames = null)
    {
        if (!File.Exists(archiveFilePath))
            return (false, "ملف النسخة الاحتياطية غير موجود.", 0);

        var tempZip = Path.Combine(Path.GetTempPath(), $"wsc_drv_dec_{Guid.NewGuid():N}.zip");
        try
        {
            using var inStream = File.OpenRead(archiveFilePath);
            var (mode, _, salt, iv, storedMac, hmacPos) = ReadHeader(inStream);

            if (mode == DriverBackupProtectionMode.CustomPassword && string.IsNullOrEmpty(customPassword))
                return (false, "هذه النسخة الاحتياطية محمية بكلمة مرور مخصصة؛ يرجى إدخال كلمة المرور.", 0);

            var secret = mode == DriverBackupProtectionMode.Auto ? AutoProtectionSecret : customPassword!;
            var (encKey, macKey) = DeriveKeys(secret, salt);

            var computedMac = ComputeFileHmac(inStream, hmacPos, macKey);
            if (!CryptographicOperations.FixedTimeEquals(storedMac, computedMac))
            {
                return (false,
                    mode == DriverBackupProtectionMode.CustomPassword
                        ? "كلمة المرور غير صحيحة أو أن ملف النسخة الاحتياطية تالف."
                        : "تعذر التحقق من سلامة ملف النسخة الاحتياطية (.wscdrv)؛ قد يكون الملف تالفاً أو معدّلاً.",
                    0);
            }

            // فك التشفير إلى ملف ZIP مؤقت
            inStream.Position = hmacPos + HmacLength;
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = encKey;
                aes.IV = iv;

                using var cryptoStream = new CryptoStream(inStream, aes.CreateDecryptor(), CryptoStreamMode.Read, leaveOpen: true);
                using var zipOut = File.Create(tempZip);
                cryptoStream.CopyTo(zipOut);
            }

            Directory.CreateDirectory(destinationDirectory);
            var fullDestRoot = Path.GetFullPath(destinationDirectory);
            if (!fullDestRoot.EndsWith(Path.DirectorySeparatorChar))
                fullDestRoot += Path.DirectorySeparatorChar;

            int infCount = 0;
            using (var archive = ZipFile.OpenRead(tempZip))
            {
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name))
                        continue;

                    var normalized = entry.FullName.Replace('\\', '/').TrimStart('/');
                    var topFolder = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;

                    if (selectedFolderNames != null && selectedFolderNames.Count > 0 &&
                        !selectedFolderNames.Contains(topFolder))
                    {
                        continue;
                    }

                    var targetPath = Path.GetFullPath(Path.Combine(destinationDirectory, entry.FullName));
                    if (!targetPath.StartsWith(fullDestRoot, StringComparison.OrdinalIgnoreCase))
                        continue; // حماية ضد Zip-Slip

                    var targetParent = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrWhiteSpace(targetParent))
                        Directory.CreateDirectory(targetParent);

                    entry.ExtractToFile(targetPath, overwrite: true);
                    if (targetPath.EndsWith(".inf", StringComparison.OrdinalIgnoreCase))
                        infCount++;
                }
            }

            return (true, $"تم فك تشفير واستخراج التعريفات بنجاح ({infCount} ملف تعريف).", infCount);
        }
        catch (CryptographicException)
        {
            return (false, "كلمة المرور غير صحيحة أو أن ملف النسخة الاحتياطية تالف.", 0);
        }
        catch (Exception ex)
        {
            return (false, $"تعذر فتح ملف النسخة الاحتياطية: {ex.Message}", 0);
        }
        finally
        {
            TryDeleteFile(tempZip);
        }
    }

    private static (DriverBackupProtectionMode Mode, DriverBackupManifest Manifest, byte[] Salt, byte[] Iv, byte[] StoredMac, long HmacPos)
        ReadHeader(Stream stream)
    {
        var magic = new byte[MagicBytes.Length];
        ReadExact(stream, magic);
        if (!magic.SequenceEqual(MagicBytes))
            throw new InvalidDataException("هذا الملف ليس نسخة احتياطية صالحة من أداة صيانة النظام (.wscdrv).");

        int modeByte = stream.ReadByte();
        if (modeByte < 0 || modeByte > 1)
            throw new InvalidDataException("وضع الحماية داخل ملف النسخة الاحتياطية غير معروف.");

        var mode = (DriverBackupProtectionMode)modeByte;

        Span<byte> lenBuf = stackalloc byte[4];
        ReadExact(stream, lenBuf);
        int manifestLen = BinaryPrimitives.ReadInt32LittleEndian(lenBuf);
        if (manifestLen <= 0 || manifestLen > 10 * 1024 * 1024)
            throw new InvalidDataException("ترويسة ملف النسخة الاحتياطية تالفة.");

        var manifestBytes = new byte[manifestLen];
        ReadExact(stream, manifestBytes);
        var manifest = JsonSerializer.Deserialize<DriverBackupManifest>(Encoding.UTF8.GetString(manifestBytes), JsonOptions)
                       ?? throw new InvalidDataException("تعذرت قراءة فهرس التعريفات من ملف النسخة الاحتياطية.");
        manifest.ProtectionMode = mode;

        var salt = new byte[SaltLength];
        ReadExact(stream, salt);

        var iv = new byte[IvLength];
        ReadExact(stream, iv);

        long hmacPos = stream.Position;
        var storedMac = new byte[HmacLength];
        ReadExact(stream, storedMac);

        return (mode, manifest, salt, iv, storedMac, hmacPos);
    }

    private static byte[] ComputeFileHmac(Stream stream, long hmacPosition, byte[] macKey)
    {
        using var hmac = new HMACSHA256(macKey);
        var buffer = new byte[81920];

        // 1. الجزء قبل موضع HMAC (الترويسة + Salt + IV)
        stream.Position = 0;
        long remainingHeader = hmacPosition;
        while (remainingHeader > 0)
        {
            int toRead = (int)Math.Min(buffer.Length, remainingHeader);
            int read = stream.Read(buffer, 0, toRead);
            if (read <= 0) break;
            hmac.TransformBlock(buffer, 0, read, null, 0);
            remainingHeader -= read;
        }

        // 2. الجزء بعد موضع HMAC (النص المشفّر كاملاً)
        stream.Position = hmacPosition + HmacLength;
        int n;
        while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            hmac.TransformBlock(buffer, 0, n, null, 0);
        }

        hmac.TransformFinalBlock([], 0, 0);
        return hmac.Hash!;
    }

    private static (byte[] EncKey, byte[] MacKey) DeriveKeys(string secret, byte[] salt)
    {
        var secretBytes = Encoding.UTF8.GetBytes(secret);
        var derived = Rfc2898DeriveBytes.Pbkdf2(secretBytes, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, 64);
        return (derived[..32], derived[32..64]);
    }

    private static void ReadExact(Stream stream, Span<byte> target)
    {
        int totalRead = 0;
        while (totalRead < target.Length)
        {
            int read = stream.Read(target[totalRead..]);
            if (read == 0)
                throw new EndOfStreamException("ملف النسخة الاحتياطية غير مكتمل.");
            totalRead += read;
        }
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
