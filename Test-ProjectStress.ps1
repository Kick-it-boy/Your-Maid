# Windows PowerShell 5.1 -STA. Creates 100 small text files per department in a unique temporary folder.
param([ValidateRange(3,500)][int]$Departments=100)
# Run with Windows PowerShell 5.1 -STA after building Release.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
# Windows PowerShell doesn't use the app's generated binding redirects.
$dir = (Resolve-Path "$PSScriptRoot\bin\Release").Path
$resolve = [ResolveEventHandler]{
    param($sender,$evt)
    $name = $evt.Name.Split(',')[0]
    if ($name -in 'SQLitePCLRaw.core','System.Memory','SQLitePCLRaw.batteries_v2','SQLitePCLRaw.provider.winsqlite3') {
        return [Reflection.Assembly]::LoadFrom("$dir\$name.dll")
    }
    return $null
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($resolve)
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\bin\Release\Your-Maid.exe").Path)
[Windows.Application]::ResourceAssembly = $assembly
$app = [Windows.Application]::new()
$app.ShutdownMode = [Windows.ShutdownMode]::OnExplicitShutdown
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
$assembly.GetType('Your_Maid.L10n').GetMethod('Refresh',40).Invoke($null,$null)
$engine = [Activator]::CreateInstance($assembly.GetType('Your_Maid.InferenceEngine'),$true)
$chat = $assembly.GetType('Your_Maid.ChatWindow')
$store = $assembly.GetType('Your_Maid.ChatHistory')
$path = [IO.Path]::Combine([IO.Path]::GetTempPath(), "YourMaid-" + [guid]::NewGuid() + ".db")
$prefs = $assembly.GetType('Your_Maid.Preferences')
$prefs.GetProperty('StartPrivate',40).SetValue($null,$false)
$prefs.GetProperty('CacheText',40).SetValue($null,$true)
$root = $path + '.stress'
$files = [Collections.Generic.List[string]]::new()
$dirs = [Collections.Generic.List[string]]::new()
$indexFile=$path+'.test'
$token = [Threading.CancellationToken]::None
try {
    if ([IO.Directory]::Exists($root)) { throw 'Existing scratch directory' }
    [void][IO.Directory]::CreateDirectory($root)
    $data = 'invoice details '*64
    foreach ($i in 1..$Departments){
        $folder = [IO.Path]::Combine($root,"dept$i")
        $dirs.Add($folder)
        [void][IO.Directory]::CreateDirectory($folder)
        foreach($n in 1..100){
            $ext=if($n%2){'txt'}else{'md'}
            $name=[IO.Path]::Combine($folder,"report$n.$ext")
            $files.Add($name)
            [IO.File]::WriteAllText($name,"Key$i-$n "+$data)
        }
    }
    $p=[Activator]::CreateInstance($store.GetNestedType('Project',32),$true)
    $p.Folder=$root
    $p.IncludeSubs=$true
    $kind=$assembly.GetType('Your_Maid.ProjectIndex')
    $ix=$kind.GetConstructors(36)[0].Invoke(@($indexFile,$p))
    $scan=$kind.GetMethod('Scan',36)
    $items=$kind.GetMethod('Items',36)
    $watch=[Diagnostics.Stopwatch]::StartNew()
    $start=[Diagnostics.Process]::GetCurrentProcess().WorkingSet64
    if (!$scan.Invoke($ix,@($token,$null,$null))) {throw 'Partial'}
    "initial $($watch.ElapsedMilliseconds) ms"
    $watch.Restart()
    $rows=$items.Invoke($ix,$null)
    "list $($watch.ElapsedMilliseconds) ms count $($rows.Count)"
    if ($rows.Count -ne ($Departments*100)) {throw 'count'}
    $watch.Restart()
    [void]$scan.Invoke($ix,@($token,$null,$null))
    "unchanged $($watch.ElapsedMilliseconds) ms"
    $edits=[string[]]$files.GetRange(0,100).ToArray()
    foreach($file in $edits){[IO.File]::AppendAllText($file,' edited')}
    $watch.Restart()
    [void]$scan.Invoke($ix,@($token,$null,$edits))
    "100 changes $($watch.ElapsedMilliseconds) ms"
    $rows=$items.Invoke($ix,$null)
    $sizes = @{}
    foreach ($row in $rows) { $sizes[$row.Path] = $row.Size }
    foreach ($edit in $edits) {
        if ($sizes[$edit] -ne [IO.FileInfo]::new($edit).Length) { throw "Edit missed: $edit" }
    }
    $find=$assembly.GetType('Your_Maid.Retrieval').GetMethod('Find',40)
    foreach($q in 'invoice','invoice','report33.txt'){
        $watch.Restart()
        $hits=$find.Invoke($null,@($ix,$rows,$q,[string[]]@(),3,$token))
        if ($hits.GetType().GetField('Documents',36).GetValue($hits).Count -ne 3){throw 'search'}
        "$q $($watch.ElapsedMilliseconds) ms"
    }
    $source = [Threading.CancellationTokenSource]::new()
    $source.CancelAfter(10)
    try { [void]$scan.Invoke($ix,@($source.Token,$null,$null)); throw 'cancel failed' }
    catch { if ($_.Exception.GetBaseException() -isnot [OperationCanceledException]){throw} }
    if ($items.Invoke($ix,$null).Count -ne ($Departments*100)){throw 'cancel data loss'}
    "index bytes $([IO.FileInfo]::new($indexFile).Length) host WS delta MiB $([math]::Round(([Diagnostics.Process]::GetCurrentProcess().WorkingSet64-$start)/1MB,1))"
    'PASS stress'
} finally {
    $engine.Dispose()
    [IO.File]::Delete($indexFile)
    foreach($file in $files){[IO.File]::Delete($file)}
    foreach($folder in $dirs){[IO.Directory]::Delete($folder)}
    if ($dirs.Count -gt 0){[IO.Directory]::Delete($root)}
}
