#Requires -Version 7.4
# Run on the original release machine. Uses only temporary CSP names, no public writes.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$zip=Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Your-Maid-Recovery\Signing-v2\Your-Maid-v2-encrypted.zip'
$dir=Join-Path $env:LOCALAPPDATA 'Your-Maid-Release\Identity-v2'
$asm=[Reflection.Assembly]::LoadFrom("$root\RecoveryTool\bin\Release\net8.0-windows\win-x64\Your-Maid-Recovery.dll")
$type=$asm.GetType('MaidRecovery.Recovery',$true)
$names=[string[]]@('Updates','SkillCatalog')
$id=[guid]::NewGuid().ToString('N')
$targets=[string[]]@("Maid-Drill-$id-A","Maid-Drill-$id-B")
$keys=[Security.Cryptography.RSA[]]::new(2)
$codes=[string[]]::new(2)
$existing=$type.GetMethod('Existing',40)
$install=$type.GetMethod('InstallPair',40)
foreach ($name in $targets) {
    if ($null -ne $existing.Invoke($null,@($name))) {throw 'Unexpected preexisting drill container'}
}
try {
    for($i=0;$i -lt 2;$i++) {
        $bytes=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes("$dir\$($names[$i]).dpapi"),$null,'CurrentUser')
        try { $codes[$i]=[Text.Encoding]::ASCII.GetString($bytes) } finally {[Array]::Clear($bytes)}
    }
    $msg=$type::Run($zip,$codes[0],$codes[1],$false)
    Write-Host "PASS offline self-test: $msg"
    foreach ($mode in 'wrong-code','swapped','wrong-file') {
        $rejected=$false
        try {
            if ($mode -eq 'wrong-code') { $null=$type::Run($zip,$codes[0],('0'*64),$false) }
            if ($mode -eq 'swapped') { $null=$type::Run($zip,$codes[1],$codes[0],$false) }
            if ($mode -eq 'wrong-file') { $null=$type::Run("$root\VersionInfo.cs",$codes[0],$codes[1],$false) }
        } catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) {throw}; $rejected=$true }
        if (!$rejected) {throw 'Bad recovery input accepted'}
        Write-Host "PASS rejected $mode"
    }
    $archive=[IO.Compression.ZipFile]::OpenRead($zip)
    try {
        for($i=0;$i -lt 2;$i++){
            $keys[$i]=$type.GetMethod('Unlock',40).Invoke($null,@($archive,$names[$i],$codes[$i]))
        }
    } finally {$archive.Dispose()}
    $install.Invoke($null,@($keys,$targets))
    $install.Invoke($null,@($keys,$targets))
    Write-Host 'PASS isolated import, non-exportable CSP, reopen, signed challenge, repeat'
    $blocked=$false
    try { $install.Invoke($null,@($keys,([string[]]@($targets[1],$targets[0])))) }
    catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) {throw}; $blocked=$true }
    if (!$blocked){throw 'Conflicting stores were not rejected'}
    $install.Invoke($null,@($keys,$targets))
    Write-Host 'PASS conflict refused and original drill containers unchanged'
} finally {
    [Array]::Clear($codes)
    foreach($key in $keys){if($key){$key.Dispose()}}
    foreach($name in $targets) {
        if ($name -notin @("Maid-Drill-$id-A","Maid-Drill-$id-B")) {throw 'Invalid cleanup target'}
        $test=$existing.Invoke($null,@($name))
        if ($test) { $test.PersistKeyInCsp=$false; $test.Dispose() }
        if ($null -ne $existing.Invoke($null,@($name))) {throw 'Drill cleanup failed'}
    }
    Write-Host 'Temporary drill containers absent'
}
