# Windows PowerShell 5.1. Build locally by default. -Publish uses the maintainer's maid remote.
param([switch]$Publish,[switch]$InitializeKey)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$out = "$PSScriptRoot\dist\skills\v1"
$null = New-Item -ItemType Directory -Path $out -Force
$utf8 = [Text.UTF8Encoding]::new($false,$true)
$key = [Security.Cryptography.CspParameters]::new(24)
$key.KeyContainerName = 'Your-Maid.SkillCatalog.v1'
$key.Flags = [Security.Cryptography.CspProviderFlags]::UseNonExportableKey
$pub = "$PSScriptRoot\Skills\LibraryPublic.xml"
if (!$InitializeKey -or (Test-Path $pub)) { $key.Flags = [Security.Cryptography.CspProviderFlags]::UseExistingKey }
$rsa = [Security.Cryptography.RSACryptoServiceProvider]::new(3072,$key)
if ($InitializeKey -and !(Test-Path $pub)) { [IO.File]::WriteAllText($pub,$rsa.ToXmlString($false),$utf8) }
if ([IO.File]::ReadAllText($pub).Trim() -ne $rsa.ToXmlString($false)) { throw 'Wrong signing identity' }
$items = @()
$objects = @()
foreach ($id in 'team-update','team-faq') {
    $text = [IO.File]::ReadAllText("$PSScriptRoot\SkillLibrary\$id\SKILL.md",$utf8).Replace("`r`n","`n")
    $end = $text.IndexOf("`n---`n")
    if ($end -lt 0 -or !$text.StartsWith("---`nname: $id`n")) { throw "Invalid $id" }
    $bytes = $utf8.GetBytes($text)
    $hash = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($bytes)).Replace('-','').ToLowerInvariant()
    $items += @{id=$id;hash=$hash;preview=$text.Substring(0,$end+5)}
    [IO.File]::WriteAllBytes("$out\$hash.md",$bytes)
    $objects += "$hash.md"
}
$payload=$utf8.GetBytes((ConvertTo-Json -InputObject $items -Compress))
$signature=$rsa.SignData($payload,'SHA256')
$rsa.Dispose()
$index=[Convert]::ToBase64String($signature)+'.'+[Convert]::ToBase64String($payload)
[IO.File]::WriteAllText("$out\index.txt",$index,$utf8)
Copy-Item Installer\Apache-2.0.txt "$out\Apache-2.0.txt"
Write-Host "Signed $($items.Count) skills in $out"
if (!$Publish) { return }
if (!((rclone listremotes) -contains 'maid:')) { throw 'Configure the maid R2 remote first.' }
$base='https://pub-297e5a193f804839bc17aaf916ef82ae.r2.dev/skills/v1'
foreach ($file in ($objects + 'Apache-2.0.txt' + 'index.txt')) {
    & rclone copyto "$out\$file" "maid:your-maid-ai/skills/v1/$file" --s3-no-check-bucket --header-upload 'Cache-Control: no-cache'
    if ($LASTEXITCODE) { throw "Upload failed for $file" }
    $url="$base/$file"
    $resp=Invoke-WebRequest -UseBasicParsing $url -TimeoutSec 30
    $resp.RawContentStream.Position=0
    if ((Get-FileHash -InputStream $resp.RawContentStream).Hash -ne (Get-FileHash "$out\$file").Hash) { throw "Download mismatch $url" }
    Write-Host "Verified $url"
}
