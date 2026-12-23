#Requires -Version 7.4
# Offline maintainer tool, intentionally separate from the desktop app and installer.
param([string]$Destination=(Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Your-Maid-Recovery'))
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$id=[guid]::NewGuid().ToString('N')
$stage=Join-Path $root "obj\kit-$id"
$out=Join-Path $Destination 'Your-Maid-Recovery-Kit-v2.zip'
if(Test-Path $out){throw 'Refusing to replace an existing kit. Choose another -Destination.'}
$null=New-Item -Type Directory -Force -Path $Destination,"$stage\Updates","$stage\Skills","$stage\Bridge"
$null=New-Item -Type Directory -Force -Path "$stage\app"
& dotnet publish "$PSScriptRoot\MaidRecovery.csproj" -c Release -r win-x64 -o "$stage\app" -v minimal
if($LASTEXITCODE){throw 'Build failed'}
Move-Item -LiteralPath "$stage\app\Your-Maid-Recovery.exe" -Destination $stage
[IO.Directory]::Delete("$stage\app")
foreach($file in 'Takeover.ps1','Enable-Renewal.cmd','README.md'){
    Copy-Item -LiteralPath "$PSScriptRoot\$file" -Destination $stage
}
foreach($file in 'Install-Renewal.ps1','Renew-Index.ps1','UpdatePublic.v2.xml'){
    Copy-Item -LiteralPath "$root\Updates\$file" -Destination "$stage\Updates"
}
Copy-Item -LiteralPath "$root\Skills\LibraryPublic.v2.xml" -Destination "$stage\Skills"
Copy-Item -LiteralPath "$root\Updates\UpdatePublic.xml" -Destination "$stage\Bridge"
foreach($file in Get-ChildItem $stage -Filter '*.xml' -Recurse){
    if([IO.File]::ReadAllText($file.FullName).Trim() -cnotmatch '^<RSAKeyValue><Modulus>[A-Za-z0-9+/]{512}</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>$'){throw 'Unexpected key format'}
}
Copy-Item -LiteralPath "$env:LOCALAPPDATA\Your-Maid-Release\bridge-0.3.6.signed" -Destination "$stage\Bridge"
Copy-Item -LiteralPath "$root\dist\updates\v1\manifest.json" -Destination "$stage\Bridge"
if((Get-FileHash "$stage\Bridge\manifest.json").Hash -ne 'b8ca4333249a01acaaafed78d9282f74e1043387a0c8bed4d30cd352db71ae09'){throw 'Unexpected manifest'}
$rsa=[Security.Cryptography.RSA]::Create()
try {
    $rsa.FromXmlString([IO.File]::ReadAllText("$stage\Bridge\UpdatePublic.xml"))
    $envBytes=[IO.File]::ReadAllBytes("$stage\Bridge\bridge-0.3.6.signed")
    if(!$rsa.VerifyData([byte[]]$envBytes[384..($envBytes.Length-1)],[byte[]]$envBytes[0..383],[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)){throw 'Wrong bridge signature'}
}finally{$rsa.Dispose()}
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$out,[IO.Compression.CompressionLevel]::Fastest,$false)
$check=Join-Path $root "obj\verify-kit-$id"
[IO.Compression.ZipFile]::ExtractToDirectory($out,$check)
$files=Get-ChildItem $check -File -Recurse -Force
if($files.Count -ne 11){throw 'Unexpected contents'}
foreach($file in $files){
    $relative=[IO.Path]::GetRelativePath($check,$file.FullName)
    if((Get-FileHash $file.FullName).Hash -ne (Get-FileHash (Join-Path $stage $relative)).Hash){throw "Mismatch: $relative"}
    Write-Host "Verified $relative"
}
$sha=(Get-FileHash $out).Hash
[IO.File]::WriteAllText("$out.sha256","$sha  $([IO.Path]::GetFileName($out))")
Write-Host "$out $sha"
Write-Host "Readback path $check"
