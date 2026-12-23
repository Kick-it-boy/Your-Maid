# Run with Windows PowerShell after a Release build.
$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::LoadFrom("$PSScriptRoot\..\bin\Release\Your-Maid.exe")
$manager=$asm.GetType('Your_Maid.Updates.UpdateManager')
$preview=$manager.GetMethod('Preview',40)
$current=$manager.GetField('Current',40).GetValue($null)
$next="$($current.Major).$($current.Minor).$($current.Build+10)"
$language=$asm.GetType('Your_Maid.AppLanguage')
function ConvertTo-Bytes($data) {
    return ,([Text.Encoding]::UTF8.GetBytes(($data | ConvertTo-Json -Depth 8 -Compress)))
}
function New-TestManifest($version) {
    return @{
        schema=1; product='Your-Maid'; platform='win-x64'; channel='stable'; version=$version
        files=@(
            @{path='Your-Maid.exe';component='app';size=500;sha256='a'*64}
            @{path='Runtime/llama/llama-server.exe';component='runtime';size=800;sha256='b'*64}
            @{path='Models/test.gguf';component='model';size=2740937888;sha256='c'*64}
        )
    }
}
$base=New-TestManifest $current.ToString()
$base.files+=@{path='old.dll';component='app';size=300;sha256='d'*64}
$installed=ConvertTo-Bytes $base
$target=New-TestManifest $next
$target.files[0].sha256='e'*64
$target.files+=@{path='copy.dll';component='app';size=500;sha256='e'*64}
$index=@{
    schema=1; product='Your-Maid'; platform='win-x64'; channel='stable'; version=$next
    minimumUpdaterVersion='1.0.0'; expiresUtc='2099-01-01T00:00:00Z'
    notes=@{zh='zh';en='en';ja='ja';es='es';fr='fr'}
}
function Get-Value($obj,$key) {
    return ,$obj.GetType().GetProperty($key,36).GetValue($obj)
}
function Test-Plan($expected,$updater='1.0.0',$baseline=$installed,[switch]$Corrupt) {
    $bytes=ConvertTo-Bytes $target
    $sha=[Security.Cryptography.SHA256]::Create()
    try { $index.manifestSha256=[BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-','').ToLowerInvariant() }
    finally { $sha.Dispose() }
    if ($Corrupt) { $bytes[0]=0 }
    $plan=$preview.Invoke($null,@((ConvertTo-Bytes $index),$baseline,$bytes,[version]$updater,[DateTimeOffset]::UtcNow))
    $status=Get-Value $plan Status
    if ("$status" -ne $expected) { throw "Expected $expected, got $status" }
    $messages=foreach ($i in 1..5) {
        $lang=[Enum]::ToObject($language,$i)
        $plan.GetType().GetMethod('Message',36).Invoke($plan,@($lang))
    }
    if (($messages | Sort-Object -Unique).Count -ne 5) { throw "Missing translations for $status" }
    return $plan
}
$plan=Test-Plan Available
if ((Get-Value $plan DownloadBytes) -ne 500 -or (Get-Value $plan ModelChanged) -or
    (Get-Value $plan Changed).Count -ne 2 -or (Get-Value $plan Obsolete).Count -ne 1) { throw 'Bad diff' }
$release=Get-Value $plan Release
$notes=foreach ($i in 1..5) {
    $release.GetType().GetMethod('Notes',36).Invoke($release,@([Enum]::ToObject($language,$i)))
}
if (($notes -join ',') -ne 'zh,en,ja,es,fr') { throw 'Wrong notes' }
$target.files[2].sha256='f'*64
$plan=Test-Plan Available
if (!(Get-Value $plan ModelChanged) -or (Get-Value $plan DownloadBytes) -ne 2740938388) { throw 'Bad model size' }
$null=Test-Plan FullInstaller '0.9.0'
$null=Test-Plan FullInstaller -baseline $null
$null=Test-Plan Invalid -Corrupt
foreach ($path in '../test.dll','C:/test.dll','Models/CON.gguf','Models/../test.gguf','Models/test.gguf:stream','old.dll') {
    $target.files[2].path=$path
    $null=Test-Plan Invalid
}
$target=New-TestManifest $next
$target.files+=@{path='Models/TEST.gguf';component='model';size=500;sha256='a'*64}
$null=Test-Plan Invalid
$target=New-TestManifest $current.ToString()
$null=Test-Plan Invalid
$index.version='0.03.4'
$null=Test-Plan Invalid
$index.version='0.0.0'
$null=Test-Plan Rollback
$index.version=$current.ToString()
$null=Test-Plan Current
$index.expiresUtc='2000-01-01T00:00:00Z'
$null=Test-Plan Expired
$index.Remove('notes')
$null=Test-Plan Invalid
Write-Host 'PASS update planning, integrity checks, path validation and five languages'

$signed=$asm.GetType('Your_Maid.Updates.SignedRelease',$true).GetMethod('Preview',40)
function Test-SignedPreview([byte[]]$data,$expected) {
    $result=$signed.Invoke($null,@($data,$null,$null,$null,[DateTimeOffset]::UtcNow))
    if ("$(Get-Value $result Status)" -ne $expected) { throw "Expected signed result $expected" }
    $messages=foreach ($i in 1..5) {
        $result.GetType().GetMethod('Message',36).Invoke($result,@([Enum]::ToObject($language,$i)))
    }
    if (($messages | Sort-Object -Unique).Count -ne 5) { throw 'Missing signature messages' }
}
Test-SignedPreview ([byte[]]::new(0)) Untrusted
Test-SignedPreview ([byte[]]::new(66000)) Untrusted
Test-SignedPreview (ConvertTo-Bytes $index) Untrusted
$path="$PSScriptRoot\..\dist\updates\v2\latest.signed"
if (Test-Path $path) {
    $data=[IO.File]::ReadAllBytes($path)
    Test-SignedPreview $data Current
    foreach ($pos in 0,384,($data.Length-1)) {
        $bad=$data.Clone()
        $bad[$pos]=$bad[$pos] -bxor 1
        Test-SignedPreview $bad Untrusted
    }
    Write-Host 'PASS current signed release and tampering checks'
}
$probe="$PSScriptRoot\..\dist\updates\v2\probe\latest.signed"
if (Test-Path $probe) { Test-SignedPreview ([IO.File]::ReadAllBytes($probe)) Untrusted }
Write-Host 'PASS signature rejection in five languages'
