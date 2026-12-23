# Windows PowerShell 5.1. The scheduled copy and pinned release live outside the checkout.
[CmdletBinding()]
param([switch]$Apply,[switch]$Probe,[switch]$V2,[switch]$PinBridge)
$ErrorActionPreference='Stop'
$homeDir=Join-Path $env:LOCALAPPDATA 'Your-Maid-Release'
$generation=if ($V2) {'v2'} else {'v1'}
if ($V2) { $homeDir=Join-Path $homeDir 'v2' }
$utf8=[Text.UTF8Encoding]::new($false,$true)
$log="$homeDir\renew.log"
$tmp=Join-Path $homeDir ([guid]::NewGuid().ToString('N'))
$remote="maid:your-maid-ai/updates/$generation"
$base="https://pub-297e5a193f804839bc17aaf916ef82ae.r2.dev/updates/$generation"
$prefix="Your-Maid/stable/v1"+[char]10
$pattern='"expiresUtc":"(?<date>[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z)"'
function Record($text) {
    $line=[DateTime]::UtcNow.ToString('u')+" "+$text
    Add-Content -LiteralPath $log -Value $line -Encoding UTF8
    Write-Host $line
}
function Read-Index([byte[]]$bytes) {
    if ($bytes.Length -le 384 -or $bytes.Length -gt 66000) { throw 'Invalid index length' }
    [byte[]]$signature=$bytes[0..383]
    [byte[]]$body=$bytes[384..($bytes.Length-1)]
    if (!$rsa.VerifyData($body,'SHA256',$signature)) { throw 'Invalid index signature' }
    $payload=$utf8.GetString($bytes,384,$bytes.Length-384)
    if (!$payload.StartsWith($prefix,[StringComparison]::Ordinal) -or [regex]::Matches($payload,$pattern).Count -ne 1) {
        throw 'Unexpected index format'
    }
    return $payload
}
function Public-Bytes($url) {
    $req=[Net.HttpWebRequest]::Create($url)
    $req.AllowAutoRedirect=$false
    $req.Timeout=30000
    $req.ReadWriteTimeout=30000
    $resp=$req.GetResponse()
    try {
        if ([int]$resp.StatusCode -ne 200 -or $resp.ContentLength -lt 1 -or $resp.ContentLength -gt 2097152) { throw 'Unexpected response' }
        $reader=[IO.BinaryReader]::new($resp.GetResponseStream())
        return ,$reader.ReadBytes([int]$resp.ContentLength)
    } finally { $resp.Dispose() }
}
function Digest([byte[]]$data,$algorithm) {
    $hash=[Security.Cryptography.HashAlgorithm]::Create($algorithm)
    try { return [BitConverter]::ToString($hash.ComputeHash($data)).Replace('-','').ToLowerInvariant() }
    finally { $hash.Dispose() }
}
function Put-Index($key,$etag) {
    # Windows PowerShell's native argument parser removes one layer of quotes.
    $header='If-Match: \"'+$etag+'\"'
    & $rclone copyto "$tmp\candidate" $key --s3-no-check-bucket --ignore-times --header-upload $header --header-upload 'Cache-Control: no-store' --retries 1 --low-level-retries 1
    if ($LASTEXITCODE) { throw 'Conditional upload failed. Check for a concurrent release.' }
}
$null=New-Item -ItemType Directory -Path $tmp -Force
try {
    if ($Apply -and $Probe) { throw 'Choose Apply or Probe' }
    if ($PinBridge -and $V2) { throw 'Long-lived metadata is restricted to the legacy bridge' }
    $rclone=(Get-Command rclone.exe -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
    $csp=[Security.Cryptography.CspParameters]::new(24)
    $csp.KeyContainerName="Your-Maid.Updates.$generation"
    $csp.Flags=[Security.Cryptography.CspProviderFlags]::UseExistingKey
    $rsa=[Security.Cryptography.RSACryptoServiceProvider]::new(3072,$csp)
    if ($rsa.ToXmlString($false) -cne [IO.File]::ReadAllText("$homeDir\UpdatePublic.xml").Trim()) { throw 'Unexpected signing identity' }
    $approved=Read-Index ([IO.File]::ReadAllBytes("$homeDir\approved.signed"))
    $key="$remote/latest.signed"
    [byte[]]$current=Public-Bytes "$base/latest.signed"
    $payload=Read-Index $current
    if (($approved -creplace $pattern,'') -cne ($payload -creplace $pattern,'')) { throw 'Different release. Refusing to renew.' }
    $index=$payload.Substring($prefix.Length) | ConvertFrom-Json
    $version=$index.version
    if ($version -notmatch '^\d+\.\d+\.\d+$' -or $index.channel -cne 'stable' -or $index.product -cne 'Your-Maid') { throw 'Invalid release' }
    $format="yyyy-MM-dd'T'HH:mm:ss'Z'"
    $culture=[Globalization.CultureInfo]::InvariantCulture
    $expiry=[DateTimeOffset]::ParseExact([regex]::Match($payload,$pattern).Groups['date'].Value,$format,$culture,[Globalization.DateTimeStyles]::AssumeUniversal)
    $now=[DateTimeOffset]::UtcNow
    if (!$V2 -and ($version -ne '0.3.6' -or $index.manifestSha256 -cne 'b8ca4333249a01acaaafed78d9282f74e1043387a0c8bed4d30cd352db71ae09')) {
        throw 'Unexpected legacy bridge version or manifest'
    }
    if (!$Probe -and ((!$PinBridge -and $expiry -gt $now.AddDays(10)) -or ($PinBridge -and $expiry -gt $now.AddYears(4)))) {
        Record "OK v$version expires $($expiry.ToString('u')) - no write"
        return
    }
    $manifest=Public-Bytes "$base/releases/$version/manifest.json"
    if ((Digest $manifest 'SHA256') -ne $index.manifestSha256) { throw 'Manifest digest mismatch' }
    $until=if ($PinBridge) {$now.AddYears(5)} else {$now.AddDays(30)}
    $date=$until.ToString($format,$culture)
    $next=$payload -creplace $pattern,('"expiresUtc":"'+$date+'"')
    $data=$utf8.GetBytes($next)
    [byte[]]$candidate=$rsa.SignData($data,'SHA256')+$data
    if ((Read-Index $candidate) -cne $next) { throw 'Candidate verification failed' }
    [IO.File]::WriteAllBytes("$tmp\candidate",$candidate)
    # MD5 here identifies the single-part object's R2 ETag only. Authentication uses RSA/SHA-256.
    $etag=Digest $current 'MD5'
    if ($Probe) {
        $key='maid:your-maid-ai/updates-probes/renew-'+[guid]::NewGuid().ToString('N')+'/latest.signed'
        [IO.File]::WriteAllBytes("$tmp\initial",$current)
        & $rclone copyto "$tmp\initial" $key --immutable --s3-no-check-bucket
        if ($LASTEXITCODE) { throw 'Cannot create isolated probe' }
        try {
            Put-Index $key $etag
            & $rclone copyto $key "$tmp\received" --s3-no-check-bucket
            if ($LASTEXITCODE -or (Read-Index ([IO.File]::ReadAllBytes("$tmp\received"))) -cne $next) { throw 'Probe readback failed' }
            Record "PASS isolated renewal v$version to $date"
        } finally {
            & $rclone deletefile $key --s3-no-check-bucket
            if ($LASTEXITCODE) { throw 'Probe cleanup failed' }
        }
    } elseif ($Apply) {
        Put-Index $key $etag
        if ((Read-Index (Public-Bytes "$base/latest.signed")) -cne $next) { throw 'Public index differs after renewal' }
        if ($PinBridge) {
            [IO.File]::WriteAllBytes("$homeDir\bridge-before.signed",$current)
            [IO.File]::WriteAllBytes("$homeDir\bridge-0.3.6.signed",$candidate)
        }
        Record "RENEWED v$version until $date"
    } else { Record "DRY RUN v$version would renew to $date" }
} catch {
    Record ("ERROR "+$_.Exception.Message)
    throw
} finally {
    if ($rsa) { $rsa.Dispose() }
    foreach ($name in 'initial','candidate','received') {
        $path=Join-Path $tmp $name
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
    }
    [IO.Directory]::Delete($tmp)
}
