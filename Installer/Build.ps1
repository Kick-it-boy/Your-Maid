param([string]$Compiler = "$PSScriptRoot\..\obj\Inno\ISCC.exe")
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    $vs = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if (!$vs) { throw 'Visual Studio MSBuild and C++ tools are required.' }
    $crt = Get-Item "$vs\VC\Redist\MSVC\14.*\x64\Microsoft.VC143.CRT" |
        Sort-Object { [version]$_.Parent.Parent.Name } -Descending | Select-Object -First 1
    if (!$crt) { throw 'Missing x64 VC143 CRT.' }
    if (!(Test-Path -LiteralPath $Compiler)) { throw 'Pass -Compiler with the path to Inno Setup 7 ISCC.exe.' }
    $model = Get-FileHash -LiteralPath 'Models\Qwen3.5-4B-Q4_K_M.gguf' -Algorithm SHA256
    if ($model.Hash -ne '00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4') {
        throw 'Unexpected model digest.'
    }
    & "$vs\MSBuild\Current\Bin\MSBuild.exe" Your-Maid.csproj /restore /p:Configuration=Release /p:OutDir=obj\Package\ /v:minimal
    if ($LASTEXITCODE) { throw 'Release build failed.' }
    $app = Get-Item 'obj\Package\Your-Maid.exe'
    if ($app.VersionInfo.FileVersion.Trim() -ne '0.3.2.0') { throw 'Unexpected application version.' }
    foreach ($dll in 'Microsoft.Data.Sqlite','SQLitePCLRaw.core','SQLitePCLRaw.batteries_v2','SQLitePCLRaw.provider.winsqlite3') {
        if (!(Test-Path -LiteralPath "obj\Package\$dll.dll")) { throw "Missing SQLite component: $dll" }
    }
    if (!(Test-Path -LiteralPath 'obj\Package\YamlDotNet.dll')) { throw 'Missing YAML reader.' }
    foreach ($skill in Get-ChildItem 'Skills\BuiltIn' -Directory) {
        $target = "obj\Package\Skills\BuiltIn\$($skill.Name)\SKILL.md"
        if (!(Test-Path -LiteralPath $target) -or (Get-FileHash $target).Hash -ne (Get-FileHash "$($skill.FullName)\SKILL.md").Hash) { throw "Missing or stale skill: $skill" }
    }
    & $Compiler /Q "/DCrtDir=$($crt.FullName)" "$PSScriptRoot\Your-Maid.iss"
    if ($LASTEXITCODE) { throw 'Installer build failed.' }
    $name = 'Your-Maid-0.3.2-win-x64-offline.exe'
    $digest = (Get-FileHash "dist\$name" -Algorithm SHA256).Hash.ToLowerInvariant()
    "$digest  $name" | Set-Content "dist\$name.sha256" -Encoding ascii
    Get-Item "dist\$name" | Format-List FullName, Length
} finally {
    Pop-Location
}
