# Windows PowerShell, after building Release. Optional real, offline model inference.
param([switch]$Cpu,[switch]$LiveSearch,[switch]$WebStress,[switch]$EnvironmentOnly,[switch]$DocumentsOnly,[switch]$DocumentModel)
$ErrorActionPreference='Stop'
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Push-Location "$PSScriptRoot\..\bin\Release"
try {
    $probes=@('LayoutProbe','PetSizeProbe','WebChatProbe','DocumentProbe')
    if ($Cpu) { $probes+='CpuProbe' }
    if ($WebStress) { $probes=@('WebChatProbe') }
    if ($EnvironmentOnly) { $probes=@('EnvironmentProbe') }
    if ($DocumentsOnly -or $DocumentModel) { $probes=@('DocumentProbe') }
    foreach ($probe in $probes) {
        $exe=Join-Path $PWD ("{0}-{1}.exe" -f $probe,[guid]::NewGuid())
        try {
            $extra=@()
            if ($probe -eq 'DocumentProbe') {
                $extra=@('/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll',
                    '/r:UglyToad.PdfPig.dll','/r:UglyToad.PdfPig.Core.dll','/r:UglyToad.PdfPig.Tokens.dll','/r:System.Memory.dll')
            }
            & "$fx\csc.exe" /nologo /codepage:65001 "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\PresentationCore.dll" /r:System.Xaml.dll /r:System.Net.Http.dll @extra "/out:$exe" "$PSScriptRoot\$probe.cs"
            if ($LASTEXITCODE) {throw "$probe compile failed"}
            Copy-Item -LiteralPath Your-Maid.exe.config -Destination "$exe.config"
            if ($probe -eq 'PetSizeProbe') { & $exe --update-start ([guid]::NewGuid().ToString('N')) }
            elseif ($probe -eq 'DocumentProbe' -and $DocumentModel) { & $exe --model }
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
