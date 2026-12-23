# PowerShell 7.4+ on the original release PC. Imports the existing protected
# backups into new, non-exportable per-user containers. Never initializes v1.
#Requires -Version 7.4
$ErrorActionPreference='Stop'
$dir=Join-Path $env:LOCALAPPDATA 'Your-Maid-Release\Identity-v2'
Add-Type -TypeDefinition @'
using System;
using System.Security.Cryptography;
public static class MaidSigningIdentity {
    static void Check(RSACryptoServiceProvider key,string pin) {
        if (key.PublicOnly || key.KeySize!=3072 || key.ToXmlString(false)!=pin ||
            key.CspKeyContainerInfo.Exportable) throw new CryptographicException("Unexpected signing identity or policy");
        byte[] data=RandomNumberGenerator.GetBytes(64);
        using var verify=RSA.Create();
        verify.FromXmlString(pin);
        if (!verify.VerifyData(data,key.SignData(data,"SHA256"),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))
            throw new CryptographicException("Signature self-test failed");
    }
    public static void Install(string role,string encrypted,byte[] password,string pin) {
        if (role!="Updates" && role!="SkillCatalog") throw new ArgumentException();
        using var source=RSA.Create();
        source.ImportFromEncryptedPem(encrypted,password);
        if (source.KeySize!=3072 || source.ToXmlString(false)!=pin)
            throw new CryptographicException("Public key mismatch");
        var csp=new CspParameters(24) { KeyContainerName="Your-Maid."+role+".v2", Flags=CspProviderFlags.UseExistingKey };
        RSACryptoServiceProvider existing=null;
        try { existing=new RSACryptoServiceProvider(3072,csp); }
        catch(CryptographicException e) when ((uint)e.HResult==0x80090016) { }
        if(existing!=null) { using(existing) Check(existing,pin); return; }
        csp.Flags=CspProviderFlags.UseNonExportableKey;
        using (var target=new RSACryptoServiceProvider(3072,csp)) {
            var parts=source.ExportParameters(true);
            try { target.ImportParameters(parts); }
            finally {
                foreach(var b in new[]{parts.D,parts.P,parts.Q,parts.DP,parts.DQ,parts.InverseQ})
                    CryptographicOperations.ZeroMemory(b);
            }
            Check(target,pin);
            target.PersistKeyInCsp=true;
        }
        csp.Flags=CspProviderFlags.UseExistingKey;
        using var reopened=new RSACryptoServiceProvider(3072,csp);
        Check(reopened,pin);
    }
}
'@
foreach ($role in 'Updates','SkillCatalog') {
    $pin=if ($role -eq 'Updates') {"$PSScriptRoot\UpdatePublic.v2.xml"} else {"$PSScriptRoot\..\Skills\LibraryPublic.v2.xml"}
    $secret=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes("$dir\$role.dpapi"),$null,'CurrentUser')
    try {
        [MaidSigningIdentity]::Install($role,[IO.File]::ReadAllText("$dir\Encrypted\$role.encrypted.pem"),$secret,[IO.File]::ReadAllText($pin).Trim())
        Write-Host "PASS $role v2 signer, private key non-exportable, public pin verified"
    } finally { [Array]::Clear($secret) }
}
