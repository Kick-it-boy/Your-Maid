# Read-only verification in Windows PowerShell after publishing both bridge channels.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Net.Http
$root=(Resolve-Path "$PSScriptRoot\..").Path
$app=[Reflection.Assembly]::LoadFrom("$root\bin\Release\Your-Maid.exe")
$service=$app.GetType('Your_Maid.Updates.UpdateService',$true)
$http=$service.GetField('R2',40).GetValue($null)
$verifySkills=$app.GetType('Your_Maid.OfficialLibrary',$true).GetMethod('VerifyIndex',40)
$verifyUpdate=$app.GetType('Your_Maid.Updates.SignedRelease',$true).GetMethod('Verify',40)
$ct=[Threading.CancellationTokenSource]::new(90000)
function Fetch([string]$path) {
    $response=$http.GetAsync($path,[Net.Http.HttpCompletionOption]::ResponseHeadersRead,$ct.Token).GetAwaiter().GetResult()
    try {
        $size=$response.Content.Headers.ContentLength
        if ([int]$response.StatusCode -ne 200 -or !$size -or $size -gt 1048576) {throw "Invalid response $path"}
        $reader=[IO.BinaryReader]::new($response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
        return ,$reader.ReadBytes([int]$size)
    } finally { $response.Dispose() }
}
function Verify-Pin($name,[byte[]]$payload,[byte[]]$signature) {
    $p=[Security.Cryptography.CspParameters]::new(24)
    $p.Flags=[Security.Cryptography.CspProviderFlags]::CreateEphemeralKey
    $verifier=[Security.Cryptography.RSACryptoServiceProvider]::new($p)
    try {
        $verifier.FromXmlString([IO.File]::ReadAllText("$root\$name"))
        if (!$verifier.VerifyData($payload,'SHA256',$signature)) {throw "Wrong signer: $name"}
    } finally {$verifier.Dispose()}
}
foreach ($gen in 'v1','v2') {
    $suffix=if ($gen -eq 'v1') {''} else {'.v2'}
    $signed=Fetch "updates/$gen/latest.signed"
    Verify-Pin "Updates\UpdatePublic$suffix.xml" $signed[384..($signed.Length-1)] $signed[0..383]
    $json=$verifyUpdate.Invoke($null,@($signed,$false))
    $idx=[Text.Encoding]::UTF8.GetString($json)|ConvertFrom-Json
    $expected=if($gen -eq 'v1'){'0.3.6'}else{$app.GetName().Version.ToString(3)}
    if ($idx.version -ne $expected -or [DateTimeOffset]::Parse($idx.expiresUtc) -le [DateTimeOffset]::UtcNow) {throw 'Unexpected release'}
    $doc=Fetch "updates/$gen/releases/$expected/manifest.json"
    if ((Get-FileHash -InputStream ([IO.MemoryStream]::new($doc))).Hash -ne $idx.manifestSha256) {throw 'Manifest mismatch'}
    $catalog=Fetch "skills/$gen/index.txt"
    $parts=[Text.Encoding]::UTF8.GetString($catalog).Split('.')
    Verify-Pin "Skills\LibraryPublic$suffix.xml" ([Convert]::FromBase64String($parts[1])) ([Convert]::FromBase64String($parts[0]))
    $entries=$verifySkills.Invoke($null,(,$catalog))
    if (!$entries.Count) { throw 'Empty catalog' }
    foreach($hash in $entries.Values) {
        $md=Fetch "skills/$gen/$hash.md"
        if ((Get-FileHash -InputStream ([IO.MemoryStream]::new($md))).Hash -ne $hash) {throw 'Skill mismatch'}
    }
    Write-Host "PASS $gen update $expected signed to $($idx.expiresUtc) manifest $($idx.manifestSha256), catalog and $($entries.Count) skills"
}
$ct.Dispose()
