# Windows PowerShell 5.1. Standalone: actual Release resources and existing v1 signatures.
# Test-CrossVersion supplies a separate build and four temporary signers. No production private keys.
param([string]$Fixture,[object[]]$Keys,[byte[]]$Payload,[switch]$Public)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
function Resource($owner,$name) {
    $s=$owner.GetManifestResourceStream($name)
    if (!$s) { throw "Missing resource $name" }
    try {
        $buffer=[IO.MemoryStream]::new()
        $s.CopyTo($buffer)
        return ,$buffer.ToArray()
    } finally { $s.Dispose() }
}
function Assert-Update($owner,[byte[]]$bytes,$expected) {
    $verify=$owner.GetType('Your_Maid.Updates.SignedRelease',$true).GetMethod('Verify',40)
    $result=$verify.Invoke($null,@($bytes,$false))
    if (($null -ne $result) -ne $expected) { throw "Unexpected update signature result in $($owner.FullName)" }
}
function Assert-Skills([byte[]]$bytes,$expected) {
    $ok=$true
    try { $null=$verifySkills.Invoke($null,(,$bytes)) }
    catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw }; $ok=$false }
    if ($ok -ne $expected) { throw 'Unexpected catalog signature result' }
}
if ($Fixture) {
    $app=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($Fixture))
} else {
    $app=[Reflection.Assembly]::LoadFrom("$root\bin\Release\Your-Maid.exe")
}
$updater=[Reflection.Assembly]::Load((Resource $app 'Your-Maid.Updater.exe'))
$verifySkills=$app.GetType('Your_Maid.OfficialLibrary',$true).GetMethod('VerifyIndex',40)
$names='UpdatePublic.xml','UpdatePublic.v2.xml','LibraryPublic.xml','LibraryPublic.v2.xml'
$seen=@()
for($i=0;$i -lt 4;$i++) {
    $name=$names[$i]
    $area=if ($i -lt 2) {'Updates'} else {'Skills'}
    $xml=[Text.Encoding]::UTF8.GetString((Resource $app $name))
    $expected=if ($Fixture) {$Keys[$i].ToXmlString($false)} else {[IO.File]::ReadAllText("$root\$area\$name")}
    if ($xml -cne $expected -or $xml -cin $seen -or
        $xml -cnotmatch '\A<RSAKeyValue><Modulus>[a-zA-Z0-9+/]{512}</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>\s*\z') {
        throw "Wrong, duplicate or nonpublic resource $name"
    }
    $seen+=$xml
    if ($i -lt 2) {
        if ([Text.Encoding]::UTF8.GetString((Resource $updater $name)) -cne $xml) {throw 'Updater trust mismatch'}
    } elseif ($updater.GetManifestResourceNames() -contains $name) { throw 'Catalog key in updater' }
}
Write-Host 'PASS four distinct public keys, matching app/updater keys, no catalog keys in updater'
if (!$Fixture) {
    $stable="$root\dist\updates\v1\latest.signed"
    $catalog="$root\dist\skills\v1\index.txt"
    if (Test-Path $stable) {
        foreach($assembly in $app,$updater) { Assert-Update $assembly ([IO.File]::ReadAllBytes($stable)) $true }
        Write-Host 'PASS existing release envelope in both binaries'
    }
    if (Test-Path $catalog) {
        Assert-Skills ([IO.File]::ReadAllBytes($catalog)) $true
        Write-Host 'PASS existing catalog signature'
    }
    if ($Public) {
        Add-Type -AssemblyName System.Net.Http
        $service=$app.GetType('Your_Maid.Updates.UpdateService',$true)
        $http=$service.GetField('R2',40).GetValue($null)
        $index=$http.GetByteArrayAsync('updates/v2/latest.signed').GetAwaiter().GetResult()
        foreach ($assembly in $app,$updater) {
            Assert-Update $assembly $index $true
            $preview=$assembly.GetType('Your_Maid.Updates.SignedRelease').GetMethod('Preview',40)
            $plan=$preview.Invoke($null,@($index,$null,$null,$null,[DateTimeOffset]::UtcNow))
            $status=$plan.GetType().GetProperty('Status',36).GetValue($plan)
            if ("$status" -notin 'Current','FullInstaller','Rollback') { throw "Unexpected index status $status" }
            Write-Host "PASS public index verified by $($assembly.GetName().Name): $status"
        }
    }
    return
}
$csp=[Security.Cryptography.CspParameters]::new(24)
$csp.Flags=[Security.Cryptography.CspProviderFlags]::CreateEphemeralKey
$unknown=[Security.Cryptography.RSACryptoServiceProvider]::new(3072,$csp)
try {
    $data=[Text.Encoding]::UTF8.GetBytes('[]')
    foreach($signer in ($Keys+@($unknown))) {
        $update=$signer -in $Keys[0..1]
        $skill=$signer -in $Keys[2..3]
        [byte[]]$envelope=$signer.SignData($Payload,'SHA256')+$Payload
        foreach ($assembly in $app,$updater) {
            Assert-Update $assembly $envelope $update
            $modified=$envelope.Clone()
            $modified[-1]=$modified[-1] -bxor 1
            Assert-Update $assembly $modified $false
            $probe=[Text.Encoding]::ASCII.GetBytes("Your-Maid/test/v1"+[char]10+'{}')
            Assert-Update $assembly ([byte[]]($signer.SignData($probe,'SHA256')+$probe)) $false
        }
        $sig=$signer.SignData($data,'SHA256')
        $text=[Convert]::ToBase64String($sig)+'.'+[Convert]::ToBase64String($data)
        Assert-Skills ([Text.Encoding]::ASCII.GetBytes($text)) $skill
        $sig[0]=$sig[0] -bxor 1
        $bad=[Convert]::ToBase64String($sig)+'.'+[Convert]::ToBase64String($data)
        Assert-Skills ([Text.Encoding]::ASCII.GetBytes($bad)) $false
    }
    Write-Host 'PASS v1/v2 acceptance, cross-role rejection, untrusted signer, test-channel isolation and tampering'
} finally { $unknown.Dispose() }
