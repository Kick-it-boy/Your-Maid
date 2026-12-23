# Windows PowerShell. Default is local only. -Probe always uses an isolated R2 prefix.
param([switch]$Publish,[switch]$Probe,[switch]$LegacyBridge,[string]$NotesFile="$PSScriptRoot\notes.json",
      [ValidateRange(1,90)][int]$Days=30)
$ErrorActionPreference='Stop'
if ($Publish -and $LegacyBridge -and !$Probe) { throw 'The v1 bridge is frozen. Use Renew-Index.ps1 -PinBridge for the pinned 0.3.6 index only.' }
$root=(Resolve-Path "$PSScriptRoot\..").Path
$package="$root\obj\Package"
$generation=if ($LegacyBridge) {'v1'} else {'v2'}
$out="$root\dist\updates\$generation"
$prefix="updates/$generation"
$pin=if ($LegacyBridge) {'UpdatePublic.xml'} else {'UpdatePublic.v2.xml'}
$scope='stable'
if ($Probe) {
    $prefix='updates-probes/'+[guid]::NewGuid().ToString('N')
    $scope='test'
    $out="$out\probe"
}
$null=New-Item -ItemType Directory -Force -Path $out
$remote="maid:your-maid-ai/$prefix"
$base="https://pub-297e5a193f804839bc17aaf916ef82ae.r2.dev/$prefix"
$utf8=[Text.UTF8Encoding]::new($false,$true)
$asm=[Reflection.Assembly]::LoadFrom("$package\Your-Maid.exe")
$signType=$asm.GetType('Your_Maid.Updates.SignedRelease',$true)
$verify=$signType.GetMethod('Verify',40)
$notes=[IO.File]::ReadAllText($NotesFile,$utf8) | ConvertFrom-Json
$csp=[Security.Cryptography.CspParameters]::new(24)
$csp.KeyContainerName="Your-Maid.Updates.$generation"
$csp.Flags=[Security.Cryptography.CspProviderFlags]::UseExistingKey
$rsa=[Security.Cryptography.RSACryptoServiceProvider]::new(3072,$csp)

function Test-Envelope([byte[]]$data) {
    $json=$verify.Invoke($null,@($data,[bool]$Probe))
    if (!$json) { throw 'Invalid signature' }
    $null=$asm.GetType('Your_Maid.Updates.ReleaseIndex').GetConstructors(36)[0].Invoke((,$json))
    if ($Probe -and $verify.Invoke($null,@($data,$false))) { throw 'Probe trusted as stable' }
    foreach ($pos in 0,($data.Length-1)) {
        $bad=$data.Clone()
        $bad[$pos]=$bad[$pos] -bxor 1
        if ($verify.Invoke($null,@($bad,[bool]$Probe))) { throw 'Tampering accepted' }
    }
}

function Send-File($path,$key,[switch]$Mutable) {
    $options=@('--s3-no-check-bucket','--retries','2')
    if ($Mutable) { $options+=@('--ignore-times','--header-upload','Cache-Control: no-store') }
    else { $options+=@('--immutable','--checksum') }
    $store=if (!$Probe -and $key.StartsWith('objects/')) {'maid:your-maid-ai/updates/v1'} else {$remote}
    & rclone copyto $path "$store/$key" @options
    if ($LASTEXITCODE) { throw "Upload failed: $key" }
}

function Test-Public($key,$digest,[long]$length) {
    $origin=if (!$Probe -and $key.StartsWith('objects/')) {$base.Replace('/updates/v2','/updates/v1')} else {$base}
    $request=[Net.WebRequest]::Create("$origin/$key")
    $request.AllowAutoRedirect=$false
    $request.Timeout=60000
    $response=$request.GetResponse()
    try {
        if ([int]$response.StatusCode -ne 200 -or $response.ContentLength -ne $length) {
            throw "Unexpected response: $key"
        }
        $stream=$response.GetResponseStream()
        $sha=[Security.Cryptography.SHA256]::Create()
        try {
            $actual=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','')
            if ($actual -ne $digest) { throw "Digest mismatch: $key" }
        } finally { $sha.Dispose(); $stream.Dispose() }
    } finally { $response.Dispose() }
    Write-Host "Verified $origin/$key"
}

function Publish-Version($manifest,$sources) {
    $bytes=[IO.File]::ReadAllBytes($manifest)
    $null=$asm.GetType('Your_Maid.Updates.UpdateManifest').GetConstructors(36)[0].Invoke((,$bytes))
    $doc=$utf8.GetString($bytes) | ConvertFrom-Json
    $version=$doc.version
    if (!$Probe -and $version -ne $asm.GetName().Version.ToString(3)) { throw 'Stale package' }
    if ($LegacyBridge -and !$Probe -and $version -ne '0.3.6') { throw 'v1 reserved for the 0.3.6 bridge' }
    $objects=@{}
    foreach ($file in $doc.files) {
        $path=$sources.($file.path)
        if (!$path -or (Get-Item -LiteralPath $path).Length -ne $file.size -or
            (Get-FileHash -LiteralPath $path).Hash -ne $file.sha256) { throw "Stale source: $($file.path)" }
        $objects[$file.sha256]=$path
    }
    $digest=(Get-FileHash -LiteralPath $manifest).Hash.ToLowerInvariant()
    $index=[ordered]@{
        schema=1; product='Your-Maid'; platform='win-x64'; channel='stable'; version=$version
        minimumUpdaterVersion='1.0.0'; expiresUtc=[DateTime]::UtcNow.AddDays($Days).ToString("yyyy-MM-ddTHH:mm:ssZ",[Globalization.CultureInfo]::InvariantCulture)
        manifestSha256=$digest; notes=$notes
    }
    $json=$index | ConvertTo-Json -Depth 5 -Compress
    $payload=$utf8.GetBytes("Your-Maid/$scope/v1"+[char]10+$json)
    [byte[]]$envelope=$rsa.SignData($payload,'SHA256')+$payload
    Test-Envelope $envelope
    $signed="$out\latest.signed"
    [IO.File]::WriteAllBytes($signed,$envelope)
    [IO.File]::WriteAllBytes("$out\manifest.json",$bytes)
    Write-Host "Signed and verified $version, $($objects.Count) unique objects. Tampering rejected."
    if (!$Publish) { return }
    $keys=@(& rclone lsf $remote --recursive --files-only --s3-no-check-bucket --retries 1)
    if ($LASTEXITCODE -notin 0,3) { throw 'Could not inventory R2' }
    $existing=@{}
    foreach ($key in $keys) {
        $existing[$key]=$true
        if ($key -match '^releases/([0-9.]+)/manifest.json$' -and [version]$Matches[1] -gt [version]$version) {
            throw 'Refusing rollback'
        }
    }
    if (!$Probe -and !$LegacyBridge) {
        $shared=@(& rclone lsf 'maid:your-maid-ai/updates/v1/objects' --files-only --s3-no-check-bucket)
        if ($LASTEXITCODE) { throw 'Could not inventory shared objects' }
        foreach ($hash in $shared) { $existing["objects/$hash"]=$true }
    }
    if (!$Probe -and $LegacyBridge) {
        $bridge="$root\dist\updates\v2"
        if ((Get-FileHash "$bridge\manifest.json").Hash -ne $digest) { throw 'Bridge manifest mismatch' }
        $v2=$base.Replace('/updates/v1','/updates/v2')
        $web=[Net.WebClient]::new()
        try { $ready=$web.DownloadData("$v2/latest.signed") } finally { $web.Dispose() }
        Test-Envelope $ready
        if ([Convert]::ToBase64String($ready) -cne [Convert]::ToBase64String([IO.File]::ReadAllBytes("$bridge\latest.signed"))) {
            throw 'Publish and verify v2 before the bridge'
        }
    }
    $count=0
    foreach ($hash in $objects.Keys) {
        $key="objects/$hash"
        if ($existing[$key]) { continue }
        $path=$objects[$hash]
        Send-File $path $key
        Test-Public $key $hash (Get-Item -LiteralPath $path).Length
        $count++
    }
    $key="releases/$version/manifest.json"
    Send-File $manifest $key
    Test-Public $key $digest $bytes.Length
    Send-File $signed 'latest.signed' -Mutable
    $client=[Net.WebClient]::new()
    try { $public=$client.DownloadData("$base/latest.signed") } finally { $client.Dispose() }
    Test-Envelope $public
    if ([Convert]::ToBase64String($public) -cne [Convert]::ToBase64String($envelope)) { throw 'Stale public index' }
    # Advance the local renewal pin only after a successful production publication.
    $renewal=Join-Path $env:LOCALAPPDATA 'Your-Maid-Release'
    if (!$LegacyBridge) { $renewal=Join-Path $renewal 'v2' }
    if (!$Probe -and (Test-Path -LiteralPath "$renewal\approved.signed")) {
        [IO.File]::WriteAllBytes("$renewal\approved.signed",$envelope)
    }
    Write-Host "Verified $base/latest.signed uploaded=$count reused=$($objects.Count-$count)"
    return $count
}

try {
    if ($rsa.ToXmlString($false) -cne [IO.File]::ReadAllText("$PSScriptRoot\$pin").Trim()) {
        throw 'Signing identity mismatch'
    }
    if (!$Probe) {
        $sources=[IO.File]::ReadAllText("$root\obj\update-sources.json") | ConvertFrom-Json
        $null=Publish-Version "$package\update-manifest.json" $sources
        return
    }
    Write-Host "Probe only: $base"
    foreach ($round in 1,2) {
        $sources=@{}
        $files=foreach ($entry in @(
            @('app','Your-Maid.exe',"app-$round"),
            @('runtime','Runtime/llama/llama-server.exe','runtime'),
            @('model','Models/test.gguf','model')
        )) {
            $path="$out\$($entry[0]).txt"
            [IO.File]::WriteAllText($path,"Your-Maid test data $($entry[2])",$utf8)
            $sources[$entry[1]]=$path
            @{component=$entry[0];path=$entry[1];size=(Get-Item $path).Length;sha256=(Get-FileHash $path).Hash.ToLowerInvariant()}
        }
        $sample=@{schema=1;product='Your-Maid';platform='win-x64';channel='stable';version="0.0.$round";files=$files}
        $path="$out\sample.json"
        [IO.File]::WriteAllText($path,($sample | ConvertTo-Json -Depth 5 -Compress),$utf8)
        $count=Publish-Version $path $sources
        if ($Publish -and $count -ne (5-2*$round)) { throw 'Unexpected incremental upload count' }
    }
} finally { $rsa.Dispose() }
