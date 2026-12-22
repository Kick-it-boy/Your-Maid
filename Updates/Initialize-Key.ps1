# Run once under the Windows account used for releases.
$ErrorActionPreference='Stop'
$pub="$PSScriptRoot\UpdatePublic.xml"
if (Test-Path $pub) { throw 'Public key already exists. Refusing to rotate automatically.' }
$csp=[Security.Cryptography.CspParameters]::new(24)
$csp.KeyContainerName='Your-Maid.Updates.v1'
$csp.Flags=[Security.Cryptography.CspProviderFlags]::UseNonExportableKey
$rsa=[Security.Cryptography.RSACryptoServiceProvider]::new(3072,$csp)
try {
    $rsa.PersistKeyInCsp=$true
    [IO.File]::WriteAllText($pub,$rsa.ToXmlString($false),[Text.UTF8Encoding]::new($false))
} finally { $rsa.Dispose() }
