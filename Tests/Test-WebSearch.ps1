# No network or real provider. Compile the production search and localization sources with a fake adapter.
$ErrorActionPreference='Stop'
$vs=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
$csc="$vs\MSBuild\Current\Bin\Roslyn\csc.exe"
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Push-Location "$PSScriptRoot\.."
try {
    $null=New-Item -ItemType Directory -Force obj
    $exe=Join-Path $PWD ("bin\Release\WebSearchProbe-{0}.exe" -f [guid]::NewGuid())
    & $csc /nologo /codepage:65001 "/out:$exe" "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\PresentationCore.dll" /r:System.Xaml.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:bin\Release\HtmlAgilityPack.dll Search\*.cs VersionInfo.cs Preferences.cs Localization.cs PrivacyStrings.cs Mcp\McpStrings.cs Updates\UpdateStrings.cs Tests\WebSearchProbe.cs Tests\WebPageProbe.cs
    if ($LASTEXITCODE) { throw 'Search probe compile failed' }
    & $exe
    if ($LASTEXITCODE) { throw 'Search probe failed' }
} finally {
    if ($exe -and (Test-Path -LiteralPath $exe)) { Remove-Item -LiteralPath $exe }
    Pop-Location
}
