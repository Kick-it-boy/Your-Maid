# Run under Windows PowerShell 5.1 on the NEW release host only.
param([switch]$CheckOnly)
$ErrorActionPreference='Stop'
$task='Your-Maid-Renew-Stable-Index-v2'
$dir=Join-Path $env:LOCALAPPDATA 'Your-Maid-Release\v2'
$dest="$dir\approved.signed"
$base='https://pub-297e5a193f804839bc17aaf916ef82ae.r2.dev/updates/v2'
function Read-PublicFile($url,$limit) {
    $req=[Net.HttpWebRequest]::Create($url)
    $req.AllowAutoRedirect=$false
    $req.Timeout=30000
    $req.ReadWriteTimeout=30000
    $resp=$req.GetResponse()
    try {
        if ([int]$resp.StatusCode -ne 200 -or $resp.ContentLength -lt 1 -or $resp.ContentLength -gt $limit) { throw 'Invalid response' }
        $reader=[IO.BinaryReader]::new($resp.GetResponseStream())
        return ,$reader.ReadBytes([int]$resp.ContentLength)
    } finally { $resp.Dispose() }
}
foreach($role in 'Updates','SkillCatalog') {
    $csp=[Security.Cryptography.CspParameters]::new(24)
    $csp.KeyContainerName="Your-Maid.$role.v2"
    $csp.Flags=[Security.Cryptography.CspProviderFlags]::UseExistingKey
    $rsa=[Security.Cryptography.RSACryptoServiceProvider]::new(3072,$csp)
    try {
        $pin=if($role -eq 'Updates'){'Updates\UpdatePublic.v2.xml'}else{'Skills\LibraryPublic.v2.xml'}
        if($rsa.PublicOnly -or $rsa.CspKeyContainerInfo.Exportable -or
           $rsa.ToXmlString($false) -cne [IO.File]::ReadAllText("$PSScriptRoot\$pin").Trim()){throw 'Signing identity mismatch'}
        if($role -eq 'Updates'){
            $bytes=Read-PublicFile "$base/latest.signed" 66000
            if($bytes.Length -le 384){throw 'Short index'}
            [byte[]]$payload=$bytes[384..($bytes.Length-1)]
            if(!$rsa.VerifyData($payload,'SHA256',[byte[]]$bytes[0..383])){throw 'Invalid v2 signature'}
            $text=[Text.UTF8Encoding]::new($false,$true).GetString($payload)
            $prefix="Your-Maid/stable/v1"+[char]10
            if(!$text.StartsWith($prefix,[StringComparison]::Ordinal)){throw 'Wrong index scope'}
            $index=$text.Substring($prefix.Length)|ConvertFrom-Json
            $version=$index.version
            if($index.product -cne 'Your-Maid' -or $index.channel -cne 'stable' -or $index.platform -cne 'win-x64' -or
               $index.schema -ne 1 -or $version -notmatch '^\d+\.\d+\.\d+$' -or [version]$version -lt [version]'0.3.6'){throw 'Invalid release'}
            $manifest=Read-PublicFile "$base/releases/$version/manifest.json" 1048576
            if((Get-FileHash -InputStream ([IO.MemoryStream]::new($manifest))).Hash -ne $index.manifestSha256){throw 'Manifest mismatch'}
        }
    } finally {$rsa.Dispose()}
}
if(-not ((& rclone.exe listremotes) -contains 'maid:')){ throw 'Configure rclone remote maid on this PC first.' }
Write-Host "Verified v2 release $version, manifest SHA-256 $($index.manifestSha256)"
if($CheckOnly){return}
if(Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue){throw 'Existing host task found. Refusing to overwrite.'}
if(Test-Path $dest){throw 'An approved release already exists. Review before changing hosts.'}
Write-Host 'Only continue after verifying this is the latest trusted release and pausing the old v2 renewal task.'
if ((Read-Host 'Type the exact release version to confirm takeover, or press Enter to cancel') -cne $version) {return}
$null=New-Item -Type Directory -Force -Path $dir
$out=[IO.File]::Open($dest,'CreateNew','Write','None')
try { $out.Write($bytes,0,$bytes.Length) } finally { $out.Dispose() }
$shell="$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
$installed=$false
try {
    [IO.File]::Copy("$PSScriptRoot\Updates\UpdatePublic.v2.xml","$dir\UpdatePublic.xml",$true)
    & $shell -NoProfile -ExecutionPolicy RemoteSigned -File "$PSScriptRoot\Updates\Renew-Index.ps1" -V2 -Probe
    if($LASTEXITCODE){throw 'Isolated R2 probe failed. New task not registered.'}
    & $shell -NoProfile -ExecutionPolicy RemoteSigned -File "$PSScriptRoot\Updates\Install-Renewal.ps1" -V2
    if($LASTEXITCODE){throw 'Task registration failed'}
    $installed=$true
    Start-Sleep -Seconds 3
    for($i=0;$i -lt 60 -and (Get-ScheduledTask -TaskName $task).State -eq 'Running';$i++){Start-Sleep -Seconds 2}
    if((Get-ScheduledTaskInfo -TaskName $task).LastTaskResult -ne 0){throw 'Inspect the new task and renew.log before retiring the old PC.'}
    Write-Host 'PASS v2 renewal task. Do not run a second copy on the old PC.'
} finally {
    if(!$installed -and !(Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue)){
        if((Get-FileHash -LiteralPath $dest).Hash -eq (Get-FileHash -InputStream ([IO.MemoryStream]::new($bytes))).Hash){
            Remove-Item -LiteralPath $dest
        }
    }
}
