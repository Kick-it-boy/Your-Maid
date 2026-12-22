# Run from the project root after staging the installer payload.
param([string]$CrtDir, [string]$Version, [string]$ModelHash, [string]$PackagePath='obj\Package')
$ErrorActionPreference = 'Stop'
$package = (Resolve-Path -LiteralPath $PackagePath).Path
$assembly = [Reflection.Assembly]::LoadFrom("$package\Your-Maid.exe")
$sources = @{}
$component = $assembly.GetType('Your_Maid.Updates.UpdateFormat').GetMethod('Component',40)

function Get-PayloadEntry($file, $path, $hash) {
    $sources[$path]=$file.FullName
    if (!$hash) { $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash }
    [ordered]@{
        path = $path
        component = $component.Invoke($null,@($path))
        size = $file.Length
        sha256 = $hash.ToLowerInvariant()
    }
}

$files = @(
    foreach ($file in Get-Item "$package\Your-Maid.exe","$package\Your-Maid.exe.config","$package\*.dll") {
        Get-PayloadEntry $file $file.Name
    }
    foreach ($file in Get-ChildItem "$package\Skills\BuiltIn" -File -Recurse) {
        Get-PayloadEntry $file ($file.FullName.Substring($package.Length+1).Replace('\','/'))
    }
    foreach ($file in Get-Item 'Runtime\llama\*',"$CrtDir\*.dll") {
        Get-PayloadEntry $file "Runtime/llama/$($file.Name)"
    }
    foreach ($file in Get-Item 'Installer\Apache-2.0.txt','Installer\Notices.txt') {
        Get-PayloadEntry $file "Licenses/$($file.Name)"
    }
    foreach ($file in Get-Item 'Installer\ReaderLicenses\*.txt') {
        Get-PayloadEntry $file "Licenses/Readers/$($file.Name)"
    }
    $model = Get-Item 'Models\Qwen3.5-4B-Q4_K_M.gguf'
    Get-PayloadEntry $model "Models/$($model.Name)" $ModelHash
)
$manifest = [ordered]@{
    schema = 1
    product = 'Your-Maid'
    platform = 'win-x64'
    channel = 'stable'
    version = $Version
    files = @($files | Sort-Object path -Culture en-US)
}
$bytes = [Text.Encoding]::UTF8.GetBytes(($manifest | ConvertTo-Json -Compress -Depth 5))
# Validate using the same parser that the installed client will use.
$null = $assembly.GetType('Your_Maid.Updates.UpdateManifest').GetConstructors(36)[0].Invoke((,$bytes))
[IO.File]::WriteAllBytes("$package\update-manifest.json",$bytes)
Write-Host "Validated $($files.Count) installed files for $Version."
[IO.File]::WriteAllText("$package\..\update-sources.json",($sources | ConvertTo-Json -Compress))
