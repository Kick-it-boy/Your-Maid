# Optional live startup against an isolated, disposable profile. No Google or user workflows.
$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\bin\Release\Your-Maid.exe").Path)
$local=$asm.GetType('Your_Maid.AutomationEnvironment')
$node=$local.GetMethod('Node',40).Invoke($null,$null)
$lab=$local.GetProperty('Lab',40).GetValue($null)
if (!$node -or !$local.GetProperty('Installed',40).GetValue($null)) {throw 'Install Node and n8n as in tutorial'}
$root=Join-Path ([IO.Path]::GetTempPath()) ('MaidEditor-'+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Path $root
function Get-FreeEditorPort {
    $probe=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    try {$probe.Start(); $probe.LocalEndpoint.Port} finally {$probe.Stop()}
}
$port=Get-FreeEditorPort
$info=$local.GetMethod('StartInfo',40).Invoke($null,@($node,$lab,$port))
$info.EnvironmentVariables['N8N_USER_FOLDER']=$root
$info.EnvironmentVariables['N8N_RUNNERS_BROKER_PORT']=[string](Get-FreeEditorPort)
$info.EnvironmentVariables['N8N_VERSION_NOTIFICATIONS_ENABLED']='false'
$info.EnvironmentVariables['N8N_TEMPLATES_ENABLED']='false'
$info.EnvironmentVariables['N8N_PERSONALIZATION_ENABLED']='false'
$info.EnvironmentVariables['N8N_COMMUNITY_PACKAGES_ENABLED']='false'
$info.EnvironmentVariables['N8N_LOG_LEVEL']='error'
$child=$job=$null
try {
    $child=[Diagnostics.Process]::Start($info)
    $job=$asm.GetType('Your_Maid.EngineJob').GetMethod('Attach',40).Invoke($null,@($child))
    $probe=$local.GetMethod('ReadyAsync',40)
    $ready=$false
    foreach ($i in 1..65) {
        if ($child.HasExited) {throw "Node exit $($child.ExitCode)"}
        if ($probe.Invoke($null,@($port,[Threading.CancellationToken]::None)).GetAwaiter().GetResult()) {$ready=$true;break}
        Start-Sleep -Milliseconds 900
    }
    if (!$ready -or !(Test-Path "$root\.n8n\database.sqlite")) {throw 'Isolated profile did not become ready'}
    $address=$local.GetField('Workflows',40).GetRawConstantValue()
    if ($address -ne 'http://localhost:5678/home/workflows') {throw 'Unexpected workflow URL'}
    'PASS real n8n startup, isolated profile, readiness and workflow route'
} finally {
    if ($job) {$job.Dispose()} elseif ($child -and !$child.HasExited) {$child.Kill()}
    if ($child) {$null=$child.WaitForExit(5000);$child.Dispose()}
    $target=(Resolve-Path -LiteralPath $root).Path
    if ($target -eq $root -and (Split-Path $target -Leaf) -match '^MaidEditor-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $target -Force -Recurse
    }
}
