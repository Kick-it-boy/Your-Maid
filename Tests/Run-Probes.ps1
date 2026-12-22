# Windows PowerShell, after building Release. Optional real, offline model inference.
param([switch]$Cpu)
$ErrorActionPreference='Stop'
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Push-Location "$PSScriptRoot\..\bin\Release"
try {
    $probes=@('LayoutProbe','PetSizeProbe')
    if ($Cpu) { $probes+='CpuProbe' }
    foreach ($probe in $probes) {
        $exe=Join-Path $PWD ("{0}-{1}.exe" -f $probe,[guid]::NewGuid())
        try {
            & "$fx\csc.exe" /nologo "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\PresentationCore.dll" /r:System.Xaml.dll "/out:$exe" "$PSScriptRoot\$probe.cs"
            if ($LASTEXITCODE) {throw "$probe compile failed"}
            Copy-Item -LiteralPath Your-Maid.exe.config -Destination "$exe.config"
            if ($probe -eq 'PetSizeProbe') { & $exe --update-start ([guid]::NewGuid().ToString('N')) }
            else { & $exe }
            if ($LASTEXITCODE) {throw "$probe failed"}
        } finally {
            foreach ($item in $exe,"$exe.config") {
                if (Test-Path -LiteralPath $item) {Remove-Item -LiteralPath $item}
            }
        }
    }
} finally { Pop-Location }
