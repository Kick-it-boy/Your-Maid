# Run with Windows PowerShell 5.1 -STA after building Release.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
# Windows PowerShell doesn't use the app's generated binding redirects.
$dir = (Resolve-Path "$PSScriptRoot\..\bin\Release").Path
$resolve = [ResolveEventHandler]{
    param($sender,$evt)
    $name = $evt.Name.Split(',')[0]
    if ($name -in 'SQLitePCLRaw.core','System.Memory','SQLitePCLRaw.batteries_v2','SQLitePCLRaw.provider.winsqlite3') {
        return [Reflection.Assembly]::LoadFrom("$dir\$name.dll")
    }
    return $null
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($resolve)
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\bin\Release\Your-Maid.exe").Path)
[Windows.Application]::ResourceAssembly = $assembly
$app = [Windows.Application]::new()
$app.ShutdownMode = [Windows.ShutdownMode]::OnExplicitShutdown
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
$assembly.GetType('Your_Maid.L10n').GetMethod('Refresh',40).Invoke($null,$null)

$root = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$local = "$root\Skills"
$catalog = $assembly.GetType('Your_Maid.SkillCatalog')
$center = $assembly.GetType('Your_Maid.SkillCenter')
function Get-Registry { $catalog.GetMethod('Discover',40).Invoke($null,@("$dir\Skills\BuiltIn",$local)) }
try {
 $ui=$center.GetConstructors(36)[0].Invoke(@($null,$null))
 $center.GetField('catalog',36).SetValue($ui,(Get-Registry))
 $browse=$ui.FindName('BrowseButton')
 $browse.IsEnabled=$true
 function Click-OnlineButton($button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $watch=[Diagnostics.Stopwatch]::StartNew()
    while (!$browse.IsEnabled -and $watch.Elapsed.TotalSeconds -lt 25) {
       $frame = [Windows.Threading.DispatcherFrame]::new()
       $null=$ui.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::Background,[Action]{$frame.Continue=$false})
       [Windows.Threading.Dispatcher]::PushFrame($frame)
       Start-Sleep -Milliseconds 30
    }
    Write-Host $ui.FindName('Status').Text
    if (!$browse.IsEnabled) { throw 'Timeout' }
 }
 Click-OnlineButton $browse
 $online=$center.GetField('online',36).GetValue($ui)
 if ($online.Count -ne 2) { throw 'Public catalog unavailable' }
 foreach ($id in 'team-update','team-faq') {
    $ui.FindName('Query').Text=$id
    $rows=$ui.FindName('Rows').Children
    if ($rows.Count -ne 1) { throw 'Search failed' }
    Click-OnlineButton $rows[0].Child.Children[0].Children[0]
    $ui.FindName('Query').Text=$id
    if ($rows[0].Child.Children[0].Children.Count -ne 2) { throw 'Use button missing' }
    $path="$local\$id\SKILL.md"
    $hash=(Get-FileHash $path).Hash.ToLowerInvariant()
    if ($hash -notin $online.Values) { throw 'Hash mismatch' }
    Write-Host "Installed $id $hash"
 }
 $reloaded=Get-Registry
 $entries=@($catalog.GetProperty('Entries',36).GetValue($reloaded))
 if ($entries.Count -ne 9) { throw 'Registry reload' }
 foreach($item in $entries) {if (!$catalog.GetMethod('Enabled',36).Invoke($reloaded,@($item))) { throw 'Disabled' }}
 Write-Host 'PASS public install and reload'
} finally {
 if ($ui) { $ui.Close() }
 if ([IO.Directory]::Exists($root)) { [IO.Directory]::Delete($root,$true) }
}
