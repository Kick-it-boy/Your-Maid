# Run in a dedicated PowerShell terminal. Ctrl+C stops the foreground server.
param([string]$AppDir, [switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
if (!$AppDir) {
    $AppDir = Join-Path $env:LOCALAPPDATA 'Programs\Your-Maid'
    # Preserve the source checkout workflow when running directly from Workflows/weekly.
    if ($PSScriptRoot -match '[\\/]Workflows[\\/]weekly$' -and
        (Test-Path -LiteralPath (Join-Path $PSScriptRoot '..\..\Your-Maid.csproj') -PathType Leaf)) {
        $AppDir = Join-Path $PSScriptRoot '..\..'
    }
}
$root = [IO.Path]::GetFullPath($AppDir)
$server = Join-Path $root 'Runtime/llama/llama-server.exe'
$model = Join-Path $root 'Models/Qwen3.5-4B-Q4_K_M.gguf'
foreach ($file in @($server, $model)) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing file: $file. Specify -AppDir with the Your-Maid installation folder." }
}
if ($CheckOnly) { Write-Output 'OK'; return }
$secret = Read-Host 'Local Bearer token (at least 32 random ASCII letters/digits)' -AsSecureString
$previous = $env:LLAMA_API_KEY
try {
    $env:LLAMA_API_KEY = [System.Net.NetworkCredential]::new('', $secret).Password
    if ($env:LLAMA_API_KEY -cnotmatch '^[A-Za-z0-9_-]{32,128}$') { throw 'Invalid token format' }
    & $server -m $model --host 127.0.0.1 --port 18084 --alias your-maid-weekly -c 4096 -np 1 --jinja --no-webui --reasoning off
    if ($LASTEXITCODE -ne 0) { throw "llama-server exited with code $LASTEXITCODE" }
} finally {
    $env:LLAMA_API_KEY = $previous
    $secret.Dispose()
}
