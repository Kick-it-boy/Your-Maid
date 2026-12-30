# Windows PowerShell, after building Release. Optional real, offline model inference.
param([switch]$Cpu,[switch]$LiveSearch,[switch]$WebStress,[switch]$EnvironmentOnly)
$ErrorActionPreference='Stop'
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Push-Location "$PSScriptRoot\..\bin\Release"
try {
    $probes=@('LayoutProbe','PetSizeProbe','WebChatProbe')
    if ($Cpu) { $probes+='CpuProbe' }
    if ($WebStress) { $probes=@('WebChatProbe') }
    if ($EnvironmentOnly) { $probes=@('EnvironmentProbe') }
    foreach ($probe in $probes) {
        $exe=Join-Path $PWD ("{0}-{1}.exe" -f $probe,[guid]::NewGuid())
        try {
            & "$fx\csc.exe" /nologo /codepage:65001 "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\PresentationCore.dll" /r:System.Xaml.dll /r:System.Net.Http.dll "/out:$exe" "$PSScriptRoot\$probe.cs"
            if ($LASTEXITCODE) {throw "$probe compile failed"}
            Copy-Item -LiteralPath Your-Maid.exe.config -Destination "$exe.config"
            if ($probe -eq 'PetSizeProbe') { & $exe --update-start ([guid]::NewGuid().ToString('N')) }
            elseif ($WebStress) {
                if ($Cpu) { & $exe --stress-cpu } else { & $exe --stress }
            }
            elseif ($probe -eq 'WebChatProbe' -and $LiveSearch) { & $exe --live-search }
            else { & $exe }
            if ($LASTEXITCODE) {throw "$probe failed"}
        } finally {
            foreach ($item in $exe,"$exe.config") {
                if (Test-Path -LiteralPath $item) {Remove-Item -LiteralPath $item}
            }
        }
    }
} finally { Pop-Location }
