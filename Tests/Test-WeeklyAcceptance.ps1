# Run from the checkout. No real model, n8n, accounts or release tooling.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
$folder=Join-Path $root ('obj\WeeklyAcceptance-'+[guid]::NewGuid().ToString('N'))
Push-Location $root
try {
    $ms=(Get-Command MSBuild.exe -ErrorAction SilentlyContinue | Select-Object -First 1).Source
    if (!$ms) {
        $ms=(Get-ChildItem 'C:\Program Files*\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\MSBuild.exe' |
            Sort-Object FullName -Descending | Select-Object -First 1).FullName
    }
    if (!$ms) {throw 'MSBuild missing. Use Visual Studio developer PowerShell.'}
    $null=New-Item -ItemType Directory -Path $folder
    $env:TEMP=$env:TMP=$folder
    & $ms Your-Maid.csproj /p:Configuration=Release /v:minimal /nologo
    if ($LASTEXITCODE) {throw 'Release build failed'}
    node --version
    $suites=Get-ChildItem Tests/Automation -Filter '*.test.js' | Sort-Object Name | Select-Object -ExpandProperty FullName
    node --test @suites
    if ($LASTEXITCODE) {throw 'Node regression failed'}
    node Workflows/weekly/validate-draft.js
    if ($LASTEXITCODE) {throw 'Draft validation failed'}
    node Tests/Automation/mock-weekly.js --test
    if ($LASTEXITCODE) {throw 'Desktop and loopback tests failed'}
    foreach ($script in 'Test-ChatHistory.ps1','Test-Mcp.ps1') {
        powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File $script
        if ($LASTEXITCODE) {throw "$script failed"}
    }
} finally {
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
    Pop-Location
    if (Test-Path -LiteralPath $folder) {
        $target=(Resolve-Path -LiteralPath $folder).Path
        if ((Split-Path $target -Parent) -ne (Join-Path $root 'obj') -or
            (Split-Path $target -Leaf) -notmatch '^WeeklyAcceptance-[a-f0-9]{32}$') {throw 'Unexpected temporary path'}
        Remove-Item -LiteralPath $target -Recurse -Force
    }
}
'PASS weekly acceptance (offline simulations only)'
