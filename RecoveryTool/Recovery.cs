using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace MaidRecovery;

public static class Recovery
{
    // This kit is paired with one verified backup. Never trust keys taken from the ZIP itself.
    private static readonly string BackupHash = ReadResource("BackupHash");
    private static string Pin(string role) => ReadResource(role + ".xml");
    private static readonly string[] Roles = { "Updates", "SkillCatalog" };
    private static string ReadResource(string name)
    {
        using var stream = typeof(Recovery).Assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Trim();
    }

    private static void Challenge(RSA key, string pin)
    {
        using var verifier = RSA.Create();
        verifier.FromXmlString(pin);
        if (key.KeySize != 3072 || key.ToXmlString(false) != pin) throw new CryptographicException();
        var data = RandomNumberGenerator.GetBytes(64);
        var signature = key.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (!verifier.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            throw new CryptographicException();
        data[0] ^= 1;
        if (verifier.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            throw new CryptographicException();
    }

    private static RSA Unlock(ZipArchive zip, string role, string code)
    {
        var key = RSA.Create();
        try
        {
            using var entry = zip.GetEntry(role + ".encrypted.pem")!.Open();
            using var reader = new StreamReader(entry);
            key.ImportFromEncryptedPem(reader.ReadToEnd(), code.Trim());
            Challenge(key, Pin(role));
            return key;
        }
        catch (CryptographicException)
        {
            key.Dispose();
            throw new InvalidDataException(role + " 恢复码错误或密钥与内置公钥不匹配。");
        }
        catch { key.Dispose(); throw; }
    }

    private static RSACryptoServiceProvider? Existing(string name)
    {
        try
        {
            return new RSACryptoServiceProvider(3072, new CspParameters(24) {
                KeyContainerName = name, Flags = CspProviderFlags.UseExistingKey });
        }
        catch (CryptographicException e) when ((uint)e.HResult == 0x80090016) { return null; }
    }

    private static void CheckStore(RSACryptoServiceProvider key, string role)
    {
        if (key.PublicOnly || key.CspKeyContainerInfo.Exportable || key.ToXmlString(false) != Pin(role))
            throw new InvalidDataException(role + " 已有容器的身份或导出策略冲突。为保护原密钥，已停止。");
        Challenge(key, Pin(role));
    }

    private static void Import(RSA source, RSACryptoServiceProvider target)
    {
        var parts = source.ExportParameters(true);
        try { target.ImportParameters(parts); }
        finally
        {
            foreach (var bytes in new[]{parts.D,parts.P,parts.Q,parts.DP,parts.DQ,parts.InverseQ})
                CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static void InstallPair(RSA[] keys, string[] names)
    {
        // Validate both destinations before changing either. An interrupted import is safe to retry.
        for (int i=0;i<2;i++)
        {
            using var current = Existing(names[i]);
            if (current != null) CheckStore(current,Roles[i]);
        }
        for (int i=0;i<2;i++)
        {
            using var current = Existing(names[i]);
            if (current != null) { CheckStore(current,Roles[i]); continue; }
            using (var target = new RSACryptoServiceProvider(3072, new CspParameters(24) {
                KeyContainerName = names[i], Flags = CspProviderFlags.UseNonExportableKey }))
            {
                target.PersistKeyInCsp = false;
                Import(keys[i],target);
                CheckStore(target,Roles[i]);
                target.PersistKeyInCsp = true;
            }
            using var reopened = Existing(names[i]) ?? throw new CryptographicException();
            CheckStore(reopened,Roles[i]);
        }
    }

    public static string Run(string path,string updates,string skills,bool restore)
    {
        using var mutex = new Mutex(false,@"Local\Your-Maid-Recovery-v2");
        if (!mutex.WaitOne(0)) throw new InvalidDataException("已有恢复操作正在执行。");
        try
        {
            using var input = new FileStream(path, FileMode.Open, FileAccess.Read,FileShare.Read);
            if (input.Length > 1024*1024 || Convert.ToHexString(SHA256.HashData(input)) != BackupHash)
                throw new InvalidDataException("备份包校验失败。请使用未修改的 Your-Maid-v2-encrypted.zip。");
            input.Position = 0;
            using var zip = new ZipArchive(input, ZipArchiveMode.Read);
            using var update = Unlock(zip,Roles[0],updates);
            using var skill = Unlock(zip,Roles[1],skills);
            if (restore)
            {
                InstallPair(new[]{update,skill},Roles.Select(role=>"Your-Maid."+role+".v2").ToArray());
            }
            else
            {
                // Do not touch any persistent CSP container, even when a test is interrupted.
                foreach (var (source,role) in new[]{(update,Roles[0]),(skill,Roles[1])})
                {
                    using var temp = new RSACryptoServiceProvider(3072,new CspParameters(24) {
                        Flags=CspProviderFlags.CreateEphemeralKey|CspProviderFlags.UseNonExportableKey });
                    Import(source,temp);
                    Challenge(temp,Pin(role));
                }
            }
            return $"UTC {DateTime.UtcNow:u}\r\n" + (restore ? "已恢复或确认当前用户的 v2 密钥，容器不可导出。" : "离线自测通过，未修改正式密钥。") +
                "\r\nUpdates、SkillCatalog 公钥匹配，签名、验签及篡改拒绝均通过。";
        }
        finally { mutex.ReleaseMutex(); }
    }
}
