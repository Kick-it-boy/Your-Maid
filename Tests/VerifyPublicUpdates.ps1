# Run with Windows PowerShell after publishing the current stable build to R2.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Net.Http
$package=(Resolve-Path "$PSScriptRoot\..\obj\Package").Path
$assembly=[Reflection.Assembly]::LoadFrom("$package\Your-Maid.exe")
$service=$assembly.GetType('Your_Maid.Updates.UpdateService',$true)
$client=[Activator]::CreateInstance($service,$true)
$check=$service.GetMethod('Check',36).Invoke($client,@([Threading.CancellationToken]::None))
$plan=$check.GetAwaiter().GetResult()
function Get-FieldValue($obj,$name) { $obj.GetType().GetProperty($name,36).GetValue($obj) }
$status=Get-FieldValue $plan Status
if ("$status" -ne 'Current') { throw "Public signed release check returned $status" }
$release=Get-FieldValue $plan Release
$version=Get-FieldValue $release Version
$expires=Get-FieldValue $release ExpiresUtc
$http=$service.GetField('R2',40).GetValue($null)
$base=$http.BaseAddress.AbsoluteUri
$web=[Net.WebClient]::new()
function Assert-Digest([byte[]]$data,$expected) {
    $stream=[IO.MemoryStream]::new($data)
    try { if ((Get-FileHash -InputStream $stream).Hash -ne $expected) { throw 'Public file checksum mismatch' } }
    finally { $stream.Dispose() }
}
try {
    $bytes=$web.DownloadData($base+(Get-FieldValue $release ManifestKey))
    Assert-Digest $bytes (Get-FieldValue $release ManifestHash)
    Assert-Digest $bytes (Get-FileHash "$package\update-manifest.json").Hash
    $null=$assembly.GetType('Your_Maid.Updates.UpdateManifest').GetConstructors(36)[0].Invoke((,$bytes))
    $manifest=[Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json
    if ($manifest.version -ne "$version") { throw 'Version mismatch' }
    $file=$manifest.files | Where-Object path -eq 'Your-Maid.exe'
    if ($file.sha256 -ne (Get-FileHash "$package\Your-Maid.exe").Hash) { throw 'Binary mismatch' }
    $url=$base+'updates/v1/objects/'+$file.sha256
    $stream=[IO.MemoryStream]::new()
    try {
        foreach ($range in @(@(0,65535),@(65536,($file.size-1)))) {
            $request=[Net.HttpWebRequest]::Create($url)
            $request.AllowAutoRedirect=$false
            $request.AddRange([long]$range[0],[long]$range[1])
            $response=$request.GetResponse()
            try {
                if ([int]$response.StatusCode -ne 206 -or
                    $response.Headers['Content-Range'] -ne "bytes $($range[0])-$($range[1])/$($file.size)") { throw 'Unexpected byte range' }
                $response.GetResponseStream().CopyTo($stream)
            } finally { $response.Dispose() }
        }
        Assert-Digest $stream.ToArray() $file.sha256
    } finally { $stream.Dispose() }
    Write-Host "PASS public check $status v$version. Index expires $($expires.ToString('u')). $($manifest.files.Count) manifest entries. Ranged app SHA-256 verified."
} finally { $web.Dispose() }
