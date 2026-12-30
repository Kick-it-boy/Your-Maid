# Windows PowerShell 5.1 -STA, after building Release. Only uses a fresh temporary folder.
param([int]$MockPort=0)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$dir=(Resolve-Path "$PSScriptRoot\..\bin\Release").Path
$resolve=[ResolveEventHandler]{
    param($sender,$eventArgs)
    $name=$eventArgs.Name.Split(',')[0]
    if ($name -in 'SQLitePCLRaw.core','System.Memory','SQLitePCLRaw.batteries_v2','SQLitePCLRaw.provider.winsqlite3') {
        return [Reflection.Assembly]::LoadFrom("$dir\$name.dll")
    }
    return $null
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($resolve)
$asm=[Reflection.Assembly]::LoadFrom("$dir\Your-Maid.exe")
[Windows.Application]::ResourceAssembly=$asm
$app=[Windows.Application]::new()
$app.ShutdownMode='OnExplicitShutdown'
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new())
$root=Join-Path ([IO.Path]::GetTempPath()) ("MaidReports-"+[guid]::NewGuid())
$null=New-Item -ItemType Directory -Path $root
$sample="$PSScriptRoot\Automation\Fixtures\batch.json"
$json=[IO.File]::ReadAllText($sample)
$db="$root\chat.db.automation.db"
$type=$asm.GetType('Your_Maid.ReportStore')
$chat=$asm.GetType('Your_Maid.ChatWindow')
$prefs=$asm.GetType('Your_Maid.Preferences')
$prefs.GetProperty('StartPrivate',40).SetValue($null,$false)
$asm.GetType('Your_Maid.L10n').GetMethod('Refresh',40).Invoke($null,$null)
$engine=[Activator]::CreateInstance($asm.GetType('Your_Maid.InferenceEngine'),$true)
function New-Store { $type.GetConstructors(36)[0].Invoke(@($db)) }
function Get-Field($target,$name) { $target.GetType().GetField($name,36).GetValue($target) }
function Read-Page { $type.GetMethod('Read',36).Invoke($store,(,$null)) }
function Test-Count($query,$expected) {
    $connection=$type.GetMethod('Open',36).Invoke($store,$null)
    try {
        $cmd=$connection.CreateCommand()
        $cmd.CommandText="SELECT COUNT(*) FROM $query"
        if ($cmd.ExecuteScalar() -ne $expected) {throw "Unexpected count for $query"}
    } finally {$connection.Dispose()}
}
function Test-Import([string]$content,[string]$errorCode='', [bool]$demo=$true) {
    [IO.File]::WriteAllText("$root\data.json",$content)
    $r=$type.GetMethod('Import',36).Invoke($store,@("$root\data.json",$demo))
    $actual=Get-Field $r Error
    if ([string]$actual -ne $errorCode) {throw "Expected '$errorCode', got '$actual'."}
    return $r
}
function Invoke-Sidebar($file) {
    $task=$chat.GetMethod('LoadReports',36).Invoke($window,@($null,$file,$true,$false))
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while (!$task.IsCompleted) {
        $window.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::Background)
        if ($timer.Elapsed.TotalSeconds -gt 15) {throw 'Timeout'}
        Start-Sleep -Milliseconds 10
    }
    $task.GetAwaiter().GetResult() | Out-Null
}
function Test-Layout([double]$width,[double]$height) {
    foreach ($pass in 1..2) {
        $window.Content.Measure([Windows.Size]::new($width,$height))
        $window.Content.Arrange([Windows.Rect]::new(0,0,$width,$height))
        $window.Content.UpdateLayout()
    }
    $list=$window.FindName('ReportRows')
    $item=$list.ItemContainerGenerator.ContainerFromIndex(0)
    if ($list.ActualHeight -lt 55 -or !$item -or $item.ActualWidth -gt $list.ActualWidth -or
        $item.ActualWidth -lt $list.ActualWidth-30) {throw 'Report list clipped'}
}
try {
    $store=New-Store
    if ((Get-Field (Read-Page) Rows).Count -ne 0) {throw 'Not empty'}
    $first=Test-Import $json
    if ((Get-Field $first Added) -ne 5) {throw 'First import'}
    $second=Test-Import ($json.Replace('14:05:00','15:00:00').Replace('37.5','37.50'))
    if ((Get-Field $second Skipped) -ne 5) {throw 'Duplicate'}
    $reordered=$json.Replace('"client_id": "A",','"extra": "Demo A",').Replace('"client_name": "Demo A",','"client_id": "A",').Replace('"extra":','"client_name":')
    if ((Get-Field (Test-Import $reordered) Skipped) -ne 5) {throw 'Reordered'}
    $store=New-Store
    $rows=Get-Field (Read-Page) Rows
    if ($rows.Count -ne 5 -or ($rows.Id -join '') -ne 'ABCDE' -or ($rows.Status -join ',') -ne 'ready,ready,ready,data_error,ready') {throw 'Persistence'}
    if ($rows[0].Metrics[1] -ne 21.82 -or $rows[1].Flags[0] -ne 'LEADS_DOWN' -or $null -ne $rows[2].Metrics[0]) {throw 'Values'}
    'PASS first import, normalized duplicates, restart, 5/4/1 and metrics'
    $null=Test-Import ($json.Replace('"schema_version": 1','"schema_version": 2')) Schema
    $null=Test-Import ($json.Replace('"client_id": "B"','"client_id": "A"')) Duplicate
    $null=Test-Import ($json.Replace('2026-12-21','2026-12-22')) Week
    $null=Test-Import ($json.Replace('2026-12-21','2026-12-14')) Week
    $null=Test-Import ($json.Replace('21.82','21.83')) Metrics
    $null=Test-Import ($json.Replace('"ready"','"data_error"')) Invalid
    $null=Test-Import ($json.TrimEnd().TrimEnd('}') + ',}') Invalid
    $null=Test-Import ([IO.File]::ReadAllText("$PSScriptRoot\Automation\Fixtures\bad-truncated.json")) Invalid
    $null=Test-Import ('x' * (5MB+1)) TooBig
    $changed=$json.Replace('demo-001','new-batch').Replace('"client_id": "A"','"client_id": "Z"').Replace('Demo E','Conflict')
    $null=Test-Import $changed Conflict
    if ((Get-Field (Read-Page) Rows).Count -ne 5) {throw 'Partial write'}
    Test-Count 'Reports' 5
    Test-Count 'Batches' 1
    Test-Count 'Members' 5
    Test-Count "Reports WHERE review='pending_review'" 4
    Test-Count "Reports WHERE review IS NULL" 1
    Test-Count "Imports WHERE result='Conflict' AND added=0" 1
    'PASS malformed, oversized, duplicate, wrong week/schema/metrics, last-row conflict rollback'
    $revised=$json.Replace('demo-001','revision-two').Replace('"revision": 1','"revision": 2').Replace('Demo A','New A')
    $null=Test-Import $revised
    $null=Test-Import ($json.Replace('demo-001','old-batch'))
    if ((Get-Field (Read-Page) Rows)[0].Name -ne 'New A') {throw 'Old version won'}
    $null=Test-Import ($json.Replace('demo-001','regular')) '' $false
    $type.GetMethod('ClearDemo',36).Invoke($store,$null)
    $page=Read-Page
    if ((Get-Field $page HasDemo) -or (Get-Field $page Rows).Count -ne 5 -or (Get-Field $page Rows)[0].Revision -ne 1) {throw 'Demo cleanup'}
    'PASS old version, latest version and shared demo cleanup'
    $ctor=$chat.GetConstructors(36) | Where-Object {$_.GetParameters().Length -eq 2}
    $window=$ctor.Invoke(@($engine,"$root\chat.db"))
    Invoke-Sidebar $sample
    $chat.GetMethod('SetAutomationOpen',36).Invoke($window,@($true))
    if ($window.FindName('ReportRows').Items.Count -ne 5) {throw $window.FindName('ReportNotice').Text}
    $guideMethod=$chat.GetMethod('ExtractWeeklyGuide',40)
    $codes=@('zh','en','ja','es','fr')
    $guideLabels=@()
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $kitLabels=@()
    $envLabels=@()
    $envType=$asm.GetType('Your_Maid.AutomationEnvironment')
    $keyFile="$root\protected.dat"
    $key=$envType.GetMethod('LoadOrCreateToken',40).Invoke($null,@($keyFile))
    if ($key.Length -lt 32 -or $envType.GetMethod('LoadOrCreateToken',40).Invoke($null,@($keyFile)) -cne $key -or
        [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($keyFile)).Contains($key)) {throw 'Protected model token'}
    $listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    try {
        $listener.Start()
        if (!$envType.GetMethod('PortInUse',40).Invoke($null,@($listener.LocalEndpoint.Port))) {throw 'Port collision'}
    } finally {$listener.Stop()}
    $kitMethod=$chat.GetMethod('WriteWeeklyKit',40)
    foreach ($lang in 1..5) {
        $prefs.GetProperty('Language',40).SetValue($null,[Enum]::ToObject($asm.GetType('Your_Maid.AppLanguage'),$lang))
        $chat.GetMethod('ApplyPreferences',36).Invoke($window,$null)
        $envLabel=$window.FindName('EnvironmentButton').Content
        if (!$envLabel -or $envLabels -contains $envLabel) {throw 'Local environment localization'}
        $envLabels+=$envLabel
        $window.FindName('EnvironmentView').Visibility='Visible'
        $window.FindName('ReportWorkspace').Visibility='Collapsed'
        $chat.GetMethod('RenderEnvironment',36).Invoke($window,$null)
        $window.Content.Measure([Windows.Size]::new(740,460))
        $window.Content.Arrange([Windows.Rect]::new(0,0,740,460))
        $window.Content.UpdateLayout()
        foreach ($control in 'LaunchEditor','LaunchApi','CopyApi','CheckEnvironment') {
            $btn=$window.FindName($control)
            if (!$btn.Content -or $btn.ActualWidth -gt $window.FindName('EnvironmentView').ActualWidth) {throw "Environment layout $control"}
        }
        if ($window.FindName('CopyApi').IsEnabled) {throw 'Inactive API key'}
        $window.FindName('EnvironmentView').Visibility='Collapsed'
        $window.FindName('ReportWorkspace').Visibility='Visible'
        $label=$window.FindName('WeeklyGuideButton').Content
        if (!$label -or $guideLabels -contains $label) {throw 'Guide button localization'}
        $guideLabels+=$label
        $code=$codes[$lang-1]
        $culture=[Globalization.CultureInfo]::GetCultureInfo($code)
        $choice=$prefs.GetProperty('Language',40).GetValue($null)
        $system=[Enum]::ToObject($choice.GetType(),0)
        $pdf=$guideMethod.Invoke($null,@($choice,[Globalization.CultureInfo]::InvariantCulture))
        if ($pdf -ne $guideMethod.Invoke($null,@($system,$culture))) {throw 'System guide language'}
        $source="$PSScriptRoot\..\docs\automation\manual\weekly-$code.pdf"
        if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $pdf).Hash) {throw 'Embedded guide mismatch'}
        $label=$window.FindName('WeeklyKitButton').Content
        if (!$label -or $kitLabels -contains $label) {throw 'Kit button localization'}
        $kitLabels+=$label
        $archive="$root\kit-$code.zip"
        $kitMethod.Invoke($null,@($archive,$choice,$culture))
        $unpacked="$root\lab $code"
        [IO.Compression.ZipFile]::ExtractToDirectory($archive,$unpacked)
        $assets=@('Clients.csv','Performance.csv','measurements.csv','Guide.pdf','start-local-model.ps1',
            'Your-Maid-Weekly-03.json','Your-Maid-Weekly-04-Mock.json','Your-Maid-Weekly-04.json','Your-Maid-Weekly-05.json')
        if (@(Get-ChildItem -LiteralPath $unpacked -Force).Count -ne $assets.Count) {throw 'Unexpected kit contents'}
        foreach ($asset in $assets) {
            $original=switch ($asset) {
                'Guide.pdf' {$source}
                'measurements.csv' {"$PSScriptRoot\..\docs\automation\$asset"}
                'Clients.csv' {"$PSScriptRoot\Automation\Fixtures\$asset"}
                'Performance.csv' {"$PSScriptRoot\Automation\Fixtures\$asset"}
                default {"$PSScriptRoot\..\Workflows\weekly\$asset"}
            }
            if ((Get-FileHash -LiteralPath $original).Hash -ne (Get-FileHash -LiteralPath "$unpacked\$asset").Hash) {
                throw "Kit mismatch $asset"
            }
        }
        Test-Layout 740 460
        Test-Layout 1440 850
        $prefs.GetProperty('LargeText',40).SetValue($null,$true)
        $chat.GetMethod('ApplyPreferences',36).Invoke($window,$null)
        Test-Layout 740 460
        $prefs.GetProperty('LargeText',40).SetValue($null,$false)
        $window.FindName('ReportTotals').Text
        if (!$window.FindName('ReportTotals').Text) {throw 'Translation'}
    }
    'PASS five guide labels, explicit and system languages, embedded PDF integrity'
    'PASS local environment labels and layout, API token persistence and port collision'
    try { $kitMethod.Invoke($null,@($archive,$choice,$culture)); throw 'Overwrote kit' }
    catch { if ($_.Exception.GetBaseException() -isnot [IO.IOException]) {throw} }
    $launcher="$unpacked\start-local-model.ps1"
    $oldLocal=$env:LOCALAPPDATA
    try {
        $env:LOCALAPPDATA="$root\isolated profile"
        $install="$env:LOCALAPPDATA\Programs\Your-Maid"
        $null=New-Item -ItemType Directory -Path "$install\Runtime\llama","$install\Models" -Force
        $null=New-Item -ItemType File -Path "$install\Runtime\llama\llama-server.exe"
        try { & $launcher -CheckOnly; throw 'Missing model accepted' }
        catch { if ($_.Exception.Message -notlike 'Missing file:*gguf*') {throw} }
        $null=New-Item -ItemType File -Path "$install\Models\Qwen3.5-4B-Q4_K_M.gguf"
        if ((& $launcher -CheckOnly) -ne 'OK') {throw 'Default install lookup'}
        $env:LOCALAPPDATA=$root
        if ((& $launcher -AppDir $install -CheckOnly) -ne 'OK') {throw 'Custom install lookup'}
    } finally { $env:LOCALAPPDATA=$oldLocal }
    'PASS five localized kits, 45 file hashes, no overwrite, launcher paths and missing model'
    foreach ($pair in @(@('RiskReports',3),@('ErrorReports',1),@('AllReports',5))) {
        $button=$window.FindName($pair[0])
        $button.IsChecked=$true
        $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
        if ($window.FindName('ReportRows').Items.Count -ne $pair[1]) {throw $pair[0]}
    }
    $chat.GetMethod('ShowDetail',36).Invoke($window,@($rows[0]))
    if (($window.FindName('DetailLines').Children.Text -join ' ') -notmatch '21.82%') {throw 'Detail'}
    $chat.GetMethod('ShowOverview',36).Invoke($window,$null)
    Invoke-Sidebar "$PSScriptRoot\Automation\Fixtures\bad-truncated.json"
    if ($window.FindName('ReportRows').Items.Count -ne 5) {throw 'Lost reports'}
    'PASS sidebar import, five languages, dimensions, filters, detail and failed reimport'
    $other=$json | ConvertFrom-Json
    $other.batch_id='previous'
    $other.week_start='2026-12-14'
    $other.reports[0].status='draft_error'
    $other.reports[0].draft=$null
    $other.reports[0].errors=@('INVALID_DRAFT')
    [IO.File]::WriteAllText("$root\previous.json",($other | ConvertTo-Json -Depth 12))
    Invoke-Sidebar "$root\previous.json"
    $picker=$window.FindName('ReportWeek')
    if ($picker.SelectedItem -ne '2026-12-14' -or $picker.Items.Count -ne 2) {throw $window.FindName('ReportNotice').Text}
    Test-Count "Reports WHERE week='2026-12-14' AND review IS NULL" 2
    $picker.SelectedItem='2026-12-21'
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while (Get-Field $window reportBusy) {
        if ($timer.Elapsed.TotalSeconds -gt 10) {throw 'Week selector timeout'}
        $window.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::Background)
        Start-Sleep -Milliseconds 10
    }
    if ((Get-Field (Get-Field $window reportPage) Week) -ne '2026-12-21') {throw 'Week selection'}
    $window.Close()
    $window=$ctor.Invoke(@($engine,"$root\chat.db"))
    Invoke-Sidebar $null
    if ($window.FindName('ReportRows').Items.Count -ne 5 -or $window.FindName('ReportWeek').Items.Count -ne 2) {throw 'Reopen'}
    'PASS audit, week selection, draft errors and reopening chat'
    . "$PSScriptRoot\Test-ReviewCases.ps1"
    if ($MockPort) {
        $window.Close()
        $window=$ctor.Invoke(@($engine,"$root\sync.db"))
        $store=Get-Field $window reportStore
        foreach ($unsafe in 'http://example.invalid/','https://name@example.invalid/','https://example.invalid/?secret=x','file:///x') {
            $window.FindName('SyncEnabled').IsChecked=$true
            $window.FindName('SyncAddress').Text=$unsafe
            $window.FindName('SyncSecret').Password='mock-only'
            $chat.GetMethod('SaveSync',36).Invoke($window,@($null,$null))
            if ((Get-Field $window syncStatusKey) -ne 'Config') {throw 'unsafe URL accepted'}
        }
        function Invoke-WeeklyCheck($route,$expected,$probe=$false,$cancel=$false) {
            $window.FindName('SyncEnabled').IsChecked=$true
            $window.FindName('SyncAddress').Text="http://127.0.0.1:$MockPort/$route"
            $window.FindName('SyncSecret').Password='mock-only'
            $window.FindName('SyncWeek').Text='2026-12-21'
            $chat.GetMethod('SaveSync',36).Invoke($window,@($null,$null))
            if ((Get-Field $window syncStatusKey) -ne 'SavedSync') {throw 'DPAPI save failed'}
            $button=if ($probe) {'ProbeButton'} else {'SyncButton'}
            $chat.GetMethod('RunSync',36).Invoke($window,@($window.FindName($button),$null))
            if ($cancel) {$chat.GetMethod('CancelSync',36).Invoke($window,@($null,$null))}
            $timer=[Diagnostics.Stopwatch]::StartNew()
            while (Get-Field $window reportBusy) {
                $window.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::Background)
                if ($timer.Elapsed.TotalSeconds -gt 40) {throw 'sync timeout'}
                Start-Sleep -Milliseconds 10
            }
            $actual=if ($probe) {Get-Field $window syncStatusKey} else {(Get-Field $window sync).Result}
            if ($actual -ne $expected) {throw "$route expected $expected got $actual"}
        }
        Invoke-WeeklyCheck ok ProbeOk $true
        Test-Count Reports 0
        Invoke-WeeklyCheck retry Imported
        Invoke-WeeklyCheck ok Imported
        if ((Get-Field $window sync).Skipped -ne 5) {throw 'replay'}
        $window.Close()
        $window=$ctor.Invoke(@($engine,"$root\sync.db"))
        if ($window.FindName('SyncSecret').Password -ne 'mock-only' -or
            (Get-Field $window sync).Skipped -ne 5) {throw 'protected settings reload'}
        Invoke-WeeklyCheck 401 Auth401
        Invoke-WeeklyCheck 403 Auth403
        Invoke-WeeklyCheck 429 RateLimit
        Invoke-WeeklyCheck 404 NotReady
        Invoke-WeeklyCheck 409 Incomplete
        Invoke-WeeklyCheck wrong Week
        Invoke-WeeklyCheck invalid Invalid
        Invoke-WeeklyCheck large TooBig
        Invoke-WeeklyCheck redirect Invalid
        Invoke-WeeklyCheck ok Cancelled $false $true
        Invoke-WeeklyCheck slow Timeout
        Test-Count Reports 5
        Test-Count Batches 1
        Test-Count Imports 2
        $window.FindName('SyncEnabled').IsChecked=$false
        $chat.GetMethod('SaveSync',36).Invoke($window,@($null,$null))
        if (Test-Path -LiteralPath (Get-Field $window syncFile)) {throw 'forget settings'}
        'PASS protected settings, probe, sync, replay, cancellation, errors and timeout'
    }
} finally {
    if ($window) {$window.Close()}
    if ($root -and (Split-Path $root -Leaf) -match '^MaidReports-[0-9a-f-]{36}$' -and
        [IO.Path]::GetFullPath($root).StartsWith([IO.Path]::GetTempPath())) {
        Remove-Item -LiteralPath $root -Recurse -Force
    }
}
