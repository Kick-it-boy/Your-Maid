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
function Open-TestChat([string]$database) {
    $ctor = $chat.GetConstructors(36) | Where-Object { $_.GetParameters().Length -eq 2 }
    $ctor.Invoke(@($engine,$database))
}
function New-TestTurn($window,[string]$question,[string]$answer) {
    $label = [Windows.Controls.TextBlock]::new()
    $label.Text = $question
    $chat.GetMethod('BeginReply',36).Invoke($window,@($question,$label))
    $chat.GetField('partialAnswer',36).SetValue($window,$answer)
}
try {
    $db = $store.GetConstructors(36)[0].Invoke(@($path))
    try {
        foreach ($i in 1..33) {
            $question = "Question '$i'"
            $id = $store.GetMethod('Begin',36).Invoke($db,@($question,$question,($i -eq 32)))
            $store.GetMethod('Save',36).Invoke($db,@($id,$question,"Answer $i",'complete'))
        }
        $id = $store.GetMethod('Begin',36).Invoke($db,@('pending','pending',$false))
        $store.GetMethod('Save',36).Invoke($db,@($id,'pending','checkpoint','pending'))
        # Simulate the first phase's schema before reopening.
        $connection = $store.GetField('db',36).GetValue($db)
        $migration = $connection.CreateCommand()
        try {
            $migration.CommandText = 'PRAGMA foreign_keys=OFF; DROP TABLE CurrentProject; DROP TABLE Projects; DROP INDEX ChatsByProject;
            CREATE TABLE OldChats(Id INTEGER PRIMARY KEY,Title TEXT NOT NULL,UpdatedUtc TEXT NOT NULL);
            INSERT INTO OldChats SELECT Id,Title,UpdatedUtc FROM Conversations;
            DROP TABLE Conversations; ALTER TABLE OldChats RENAME TO Conversations;
            DROP INDEX ConversationMessages; PRAGMA user_version=1;'
            [void]$migration.ExecuteNonQuery()
        } finally { $migration.Dispose() }
    } finally { $db.Dispose() }
    $w = Open-TestChat $path
    # Exercise routed paste without reading or overwriting the user's clipboard.
    $box = $w.FindName('Input')
    $paste = [Windows.Input.ApplicationCommands]::Paste
    $reader = $chat.GetField('ReadClipboard',36)
    $originalReader = $reader.GetValue($w)
    $clip = [Windows.DataObject]::new()
    $reader.SetValue($w,[Func[Windows.IDataObject]]{return $clip})
    try {
        $box.Text = 'abc'
        $box.Select(1,1)
        $clip.SetText("line1`nline2")
        if (!$paste.CanExecute($null,$box)) { throw 'Paste disabled' }
        $paste.Execute($null,$box)
        if ($box.Text -ne "aline1`r`nline2c") { throw 'Multiline selection paste' }
        $clip.SetText('X')
        $w.FindName('PasteButton').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
        if ($box.Text -ne "aline1`r`nline2Xc") { throw 'Paste button or caret' }
        $clip = [Windows.DataObject]::new()
        $clip.SetImage([Windows.Media.Imaging.WriteableBitmap]::new(200,120,96,96,[Windows.Media.PixelFormats]::Bgra32,$null))
        if (!$paste.CanExecute($null,$box)) { throw 'Image paste disabled' }
        $paste.Execute($null,$box)
        $timer = [Diagnostics.Stopwatch]::StartNew()
        while ($chat.GetField('importing',36).GetValue($w)) {
            if ($timer.Elapsed.TotalSeconds -gt 15) { throw 'Image paste timeout' }
            $w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::Background)
            Start-Sleep -Milliseconds 20
        }
        if ($w.FindName('FileStatus').Text -notlike 'Screenshot-*' -or $box.Text -ne "aline1`r`nline2Xc") {
            throw 'Blank screenshot should report an error and keep the draft'
        }
        Write-Output 'PASS: routed multiline paste, paste button, blank screenshot and draft preservation'
    } finally {
        $reader.SetValue($w,$originalReader)
        $box.Clear()
        $chat.GetMethod('Status',36).Invoke($w,@(''))
    }
    $messages = $w.FindName('Messages').Children
    $db = $chat.GetField('historyStore',36).GetValue($w)
    $export = $store.GetMethod('Export',36)
    $scopeType = $export.GetParameters()[1].ParameterType
    $export.Invoke($db,@("$path-export.json",[Enum]::ToObject($scopeType,0),$true))
    $full = [IO.File]::ReadAllText("$path-export.json") | ConvertFrom-Json
    if ($full.Count -ne 68 -or $full[-1].state -ne 'interrupted') { throw 'Paged export' }
    if ($messages.Count -ne 61 -or $messages[60].Child.Text -notlike 'checkpoint*') { throw 'Restore page' }
    $chat.GetMethod('LoadOlder',36).Invoke($w,@($null,$null))
    if ($messages.Count -ne 69 -or $messages[1].Child.Text -ne "Question '1'") { throw 'Paging' }
    $turns = $chat.GetField('turns',36).GetValue($w)
    if ($turns.Count -ne 13 -or $turns[10].content -ne 'Answer 31' -or $turns[12].content -ne 'Answer 33') { throw 'Context' }
    $catalog = $assembly.GetType('Your_Maid.SkillCatalog')
    $root = "$path-skills\Skills"
    try {
        foreach ($id in 'extra','meeting-notes','broken','tools','duplicate-tools','mixed-tools','bad-manifest','too-large','missing-body') {
            $null = [IO.Directory]::CreateDirectory("$root\$id")
            $yaml = "name: $id`ndescription: >`n  Test`n  skill"
            if ($id -eq 'broken') { $yaml += "`nname: broken" }
            if ($id -eq 'duplicate-tools') { $yaml += "`nallowed-tools: local_time local_time" }
            if ($id -eq 'mixed-tools') { $yaml += "`nallowed-tools: text_count Shell" }
            if ($id -eq 'tools') { $yaml += "`nallowed-tools: Shell" }
            [IO.File]::WriteAllText("$root\$id\SKILL.md","---`n$yaml`n---`nTEST_BODY",[Text.Encoding]::UTF8)
        }
        [IO.File]::WriteAllText("$root\bad-manifest\manifest.json",'{"id":"bad-manifest","command":"unexpected"}')
        [IO.File]::WriteAllText("$root\too-large\SKILL.md",('x'*32769))
        [IO.File]::WriteAllText("$root\missing-body\SKILL.md","---`nname: missing-body`ndescription: empty`n---`n")
        $registry = $catalog.GetMethod('Discover',40).Invoke($null,@("$dir\Skills\BuiltIn",$root))
        $entries = @($catalog.GetProperty('Entries',36).GetValue($registry))
        if ($entries.Count -ne 8 -or $catalog.GetProperty('Skipped',36).GetValue($registry) -ne 8) { throw 'Skill discovery' }
        [IO.File]::WriteAllText("$root\bad-manifest\manifest.json",'{"id":"bad-manifest","offline":true}')
        $recovered=$catalog.GetMethod('Discover',40).Invoke($null,@("$dir\Skills\BuiltIn",$root))
        if ($catalog.GetProperty('Skipped',36).GetValue($recovered) -ne 7) { throw 'Skill retry' }
        [IO.File]::WriteAllText("$root\bad-manifest\manifest.json",'{')
        'PASS: broken manifests, size limit, missing instructions and repaired skill'
        $select = $chat.GetMethod('SelectSkill',36)
        $system = $chat.GetMethod('SystemMessage',36)
        $idProp=$assembly.GetType('Your_Maid.SkillDefinition').GetProperty('Id',36)
        $workLog=$entries | Where-Object { $idProp.GetValue($_) -eq 'work-log' }
        $extra=$entries | Where-Object { $idProp.GetValue($_) -eq 'extra' }
        $select.Invoke($w,@($extra.PSObject.BaseObject))
        if ($system.Invoke($w,@('', $true)).content -notlike '*TEST_BODY*' -or
            $system.Invoke($w,@('', $false)).content -like '*TEST_BODY*' -or $turns[0].content -like '*TEST_BODY*') { throw 'Skill isolation' }
        $select.Invoke($w,@($null))
        $centerType = $assembly.GetType('Your_Maid.SkillCenter')
        function New-TestCenter {
            $ui = $centerType.GetConstructors(36)[0].Invoke(@($null,$null))
            $centerType.GetField('catalog',36).SetValue($ui,$registry)
            [void]$centerType.GetMethod('Render',38).Invoke($ui,$null)
            return $ui
        }
        $ui = New-TestCenter
        $ui.FindName('Query').Text = 'WEEKLY-REPORT'
        $rowsUI = $ui.FindName('Rows').Children
        if ($rowsUI.Count -ne 1) { throw 'Skill search' }
        $click = [Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent)
        $rowsUI[0].Child.Children[0].Children[0].RaiseEvent($click)
        if (![IO.File]::Exists("$root\weekly-report\SKILL.md")) { throw 'Offline install' }
        $ui.FindName('Query').Text = 'weekly-report'
        $rowsUI[0].Child.Children[0].Children[0].RaiseEvent($click)
        $registry = $catalog.GetMethod('Discover',40).Invoke($null,@("$dir\Skills\BuiltIn",$root))
        $report = $catalog.GetProperty('Entries',36).GetValue($registry) | Where-Object { $idProp.GetValue($_) -eq 'weekly-report' }
        if (!$report -or $catalog.GetMethod('Enabled',36).Invoke($registry,@($report.PSObject.BaseObject))) { throw 'Disable persistence' }
        $rowsUI[0].Child.Children[0].Children[0].RaiseEvent($click)
        if (!$catalog.GetMethod('Enabled',36).Invoke($registry,@($report.PSObject.BaseObject))) { throw 'Enable persistence' }
        $imported = $catalog.GetMethod('ImportText',40).Invoke($null,@("$root\weekly-report\SKILL.md"))
        try {
            $catalog.GetMethod('Install',36).Invoke($registry,@('weekly-report',$imported))
            throw 'Unexpected overwrite'
        } catch { if ($_.Exception.GetBaseException().Message -ne 'DuplicateSkill') { throw } }
        $ui.Close()
        $dist = "$PSScriptRoot\dist\skills\v2"
        if (Test-Path "$dist\index.txt") {
            $library = $assembly.GetType('Your_Maid.OfficialLibrary')
            $verifyIndex = $library.GetMethod('VerifyIndex',40)
            $verifyFile = $library.GetMethod('VerifyFile',40)
            $indexBytes = [IO.File]::ReadAllBytes("$dist\index.txt")
            $remote = $verifyIndex.Invoke($null,(,$indexBytes))
            if ($remote.Count -ne 2) { throw 'Unexpected catalog size' }
            $indexBytes[0] = if ($indexBytes[0] -eq 65) { 66 } else { 65 }
            try { $verifyIndex.Invoke($null,(,$indexBytes)); throw 'Unsigned manifest accepted' }
            catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw } }
            Add-Type -ReferencedAssemblies System.Net.Http -TypeDefinition @"
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
public sealed class FakeLibrary : HttpMessageHandler {
    public string Root;
    public bool Offline;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken token) {
        if (req.Method != HttpMethod.Get || req.Content != null || req.RequestUri.Scheme != "https" ||
            !req.RequestUri.AbsolutePath.StartsWith("/skills/v2/")) throw new Exception("Unexpected request");
        if (Offline) return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
        var bytes = File.ReadAllBytes(Path.Combine(Root,Path.GetFileName(req.RequestUri.AbsolutePath)));
        return Task.FromResult(new HttpResponseMessage { Content = new ByteArrayContent(bytes) });
    }
}
"@
            $transport = [FakeLibrary]::new()
            $transport.Root = $dist
            $clientField = $library.GetField('Client',40)
            $original = $clientField.GetValue($null)
            $fakeClient = [Net.Http.HttpClient]::new($transport)
            try {
                $clientField.SetValue($null,$fakeClient)
                $ui = New-TestCenter
                $browse = $ui.FindName('BrowseButton')
                $browse.IsEnabled = $true
                $transport.Offline = $true
                $browse.RaiseEvent($click)
                if ($ui.FindName('Status').Text -ne $app.Resources['Ui.LibraryOffline']) { throw 'Offline UI' }
                $transport.Offline = $false
                $browse.RaiseEvent($click)
                $cards = $ui.FindName('Rows').Children
                if ($cards.Count -ne 2) { throw 'Browse online' }
                $cards[0].Child.Children[0].Children[0].RaiseEvent($click)
                if ($cards[0].Child.Children[0].Children.Count -ne 2) { throw 'Online install UI' }
                $ui.Close()
                'PASS: simulated outage, online catalog and one-click download'
            } finally {
                $clientField.SetValue($null,$original)
                $fakeClient.Dispose()
            }
            foreach ($hash in $remote.Values) {
                $md = [IO.File]::ReadAllBytes("$dist\$hash.md")
                $body = $verifyFile.Invoke($null,@($hash,$md))
                if ($body -notmatch 'name: (team-[a-z]+)') { throw 'Missing skill ID' }
                if (!(Test-Path "$root\$($Matches[1])\SKILL.md")) {
                    $installed = $catalog.GetMethod('Install',36).Invoke($registry,@($Matches[1],$body))
                }
                $md[0] = 0
                try { $verifyFile.Invoke($null,@($hash,$md)); throw 'Bad hash accepted' }
                catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw } }
            }
            'PASS: signed index, content integrity, tamper rejection and installation'
        }
        'PASS: offline skill install, search, enable, disable, duplicate rejection'
        'PASS: skill discovery, invalid YAML, duplicate, tools, isolated injection'
    } finally {
        if ([IO.Directory]::Exists("$path-skills")) { [IO.Directory]::Delete("$path-skills",$true) }
    }
    New-TestTurn $w 'cancel' 'partial'
    $chat.GetMethod('FinishReply',36).Invoke($w,@('stopped','partial'))
    New-TestTurn $w 'close' 'unfinished'
    $w.Close()
    $w = Open-TestChat $path
    $messages = $w.FindName('Messages').Children
    if ($messages[58].Child.Text -notlike 'partial*' -or $messages[60].Child.Text -notlike 'unfinished*') { throw 'Close and stop' }
    $w.Close()
    $w = Open-TestChat $path
    $list = $w.FindName('Chats')
    $first = $list.Items[0].Id
    $w.FindName('Input').Text = 'draft'
    $chat.GetField('files',36).GetValue($w).Add('file.txt','data')
    $chat.GetMethod('NewChat',36).Invoke($w,@($null,$null))
    if ($list.Items.Count -ne 1 -or $w.FindName('Messages').Children.Count -ne 1 -or
        $chat.GetField('files',36).GetValue($w).Count -ne 0) { throw 'New chat isolation' }
    New-TestTurn $w 'second chat' 'needle'
    $chat.GetMethod('FinishReply',36).Invoke($w,@('complete','needle'))
    if ($list.Items.Count -ne 2) { throw 'Chat list' }
    $second = ($list.Items | Where-Object Active).Id
    $chat.GetMethod('ChangeChat',36).Invoke($w,@($second,"Renamed 100%"))
    $db = $chat.GetField('historyStore',36).GetValue($w)
    foreach ($term in 'renamed','100%','NEEDLE') {
        $matchesFound = $store.GetMethod('Search',36).Invoke($db,@($term,[Threading.CancellationToken]::None))
        if ($matchesFound.Count -ne 1 -or $matchesFound[0].Id -ne $second) { throw "Search $term" }
    }
    $query = $w.FindName('SearchBox')
    $query.Text = 'pending'
    $query.Text = 'needle'
    $frame = [Windows.Threading.DispatcherFrame]::new()
    $timer = [Windows.Threading.DispatcherTimer]::new()
    $timer.Interval = [TimeSpan]::FromMilliseconds(50)
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $timer.add_Tick({
        if (($list.Items.Count -eq 1 -and $list.Items[0].Id -eq $second) -or $watch.ElapsedMilliseconds -gt 4000) {
            $timer.Stop()
            $frame.Continue = $false
        }
    })
    $timer.Start()
    [Windows.Threading.Dispatcher]::PushFrame($frame)
    if ($list.Items.Count -ne 1 -or $list.Items[0].Id -ne $second) { throw "Async filter: count=$($list.Items.Count), first=$($list.Items[0].Id), expected=$second, status=$($w.FindName('FileStatus').Text), search=$($chat.GetField('search',36).GetValue($w)), dispatcher=$($app.Dispatcher.HasShutdownStarted)" }
    $query.Clear()
    if ($list.Items.Count -ne 2) { throw 'Clear search' }
    $chat.GetMethod('SwitchChat',36).Invoke($w,@($first))
    if ($w.FindName('Input').Text -ne 'draft') { throw 'Restore draft' }
    $w.Close()
    $w = Open-TestChat $path
    $list = $w.FindName('Chats')
    if (($list.Items | Where-Object Active).Id -ne $first) { throw 'Last selection' }
    $chat.GetMethod('ChangeChat',36).Invoke($w,@($first,$null))
    if ($list.Items.Count -ne 1 -or $w.FindName('Messages').Children.Count -ne 1) { throw 'Delete current' }
    $chat.GetMethod('SwitchChat',36).Invoke($w,@($second))
    if ($w.FindName('Messages').Children[2].Child.Text -ne 'needle') { throw 'Other conversation changed' }
    $db = $chat.GetField('historyStore',36).GetValue($w)
    $saveProject = $store.GetMethod('SaveProject',36)
    $switch = $chat.GetMethod('SwitchProject',36)
    $folder = [IO.Directory]::CreateDirectory($path + '.docs').FullName
    $a = $saveProject.Invoke($db,@([long]0,'Finance',$folder,'FinanceOnly',$true,$true))
    $b = $saveProject.Invoke($db,@([long]0,'People',$folder,'PeopleOnly',$true,$true))
    $switch.Invoke($w,@($a))
    $picker = $w.FindName('ProjectPicker')
    if ($list.Items.Count -ne 0 -or $picker.Items.Count -ne 3) { throw 'Project creation' }
    $w.FindName('Input').Text = 'draft A'
    $picker.SelectedValue = $b
    if ($w.FindName('Input').Text) { throw 'Draft leaked' }
    $picker.SelectedValue = $a
    if ($w.FindName('Input').Text -ne 'draft A') { throw 'Project draft lost' }
    $w.FindName('Input').Clear()
    New-TestTurn $w 'same title' 'private A'
    $chat.GetMethod('FinishReply',36).Invoke($w,@('complete','private A'))
    $chatA = $list.Items[0].Id
    $chat.GetField('files',36).GetValue($w).Add('file.txt','project A')
    $picker.SelectedValue = $b
    if ($chat.GetField('files',36).GetValue($w).Count) { throw 'Project attachment leaked' }
    New-TestTurn $w 'same title' 'private B'
    $chat.GetMethod('FinishReply',36).Invoke($w,@('complete','private B'))
    if ($list.Items.Count -ne 1 -or $list.Items[0].Id -eq $chatA) { throw 'Chat list leaked' }
    $found = $store.GetMethod('Search',36).Invoke($db,@('private A',[Threading.CancellationToken]::None))
    if ($found.Count) { throw 'Search leaked' }
    $store.GetMethod('Rename',36).Invoke($db,@($chatA,'bad'))
    $store.GetMethod('Delete',36).Invoke($db,@($chatA))
    $picker.SelectedValue = $a
    $context = $chat.GetField('turns',36).GetValue($w)
    if ($list.Items[0].Title -ne 'same title' -or $context.Count -ne 3 -or
        $context[0].content -notlike '*FinanceOnly*' -or $context[2].content -ne 'private A') { throw 'Project context' }
    $picker.SelectedValue = [long]0
    if ($list.Items.Count -ne 1 -or $list.Items[0].Id -ne $second) { throw 'General chats' }
    $picker.SelectedValue = $b
    $null = $saveProject.Invoke($db,@($b,'People',$path,'PeopleOnly',$true,$true))
    $w.Close()
    $w = Open-TestChat $path
    if ($w.FindName('ProjectPicker').SelectedValue -ne $b -or
        $w.FindName('FolderLabel').Text -ne $app.Resources['Ui.MissingFolder'] -or
        $w.FindName('Messages').Children[2].Child.Text -ne 'private B') { throw 'Missing folder recovery' }
    $db = $chat.GetField('historyStore',36).GetValue($w)
    $null = $saveProject.Invoke($db,@($b,'People',$folder,'PeopleOnly',$true,$true))
    $switch.Invoke($w,@($b))
    if ($w.FindName('FolderLabel').Text -ne $folder) { throw 'Relink' }
    'PASS: project migration, creation, filtering, context, drafts, attachments, folder recovery, relink'
    function Wait-ProjectScan([int]$count,[string]$relative) {
        $loop = [Windows.Threading.DispatcherFrame]::new()
        $poll = [Windows.Threading.DispatcherTimer]::new()
        $poll.Interval = [TimeSpan]::FromMilliseconds(80)
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $poll.add_Tick({
            $items = $chat.GetField('indexed',36).GetValue($w)
            if (($null -eq $chat.GetField('scan',36).GetValue($w) -and $items.Count -eq $count -and
                (!$relative -or $items.Relative -contains $relative)) -or $clock.ElapsedMilliseconds -gt 7500) {
                $poll.Stop()
                $loop.Continue = $false
            }
        })
        $poll.Start()
        [Windows.Threading.Dispatcher]::PushFrame($loop)
        if ($clock.ElapsedMilliseconds -gt 7500) { throw "Watch timeout: $relative $($chat.GetField('scanNote',36).GetValue($w))" }
    }
    Wait-ProjectScan 0 ''
    $index = $chat.GetField('projectIndex',36).GetValue($w)
    $kind = $index.GetType()
    $token = [Threading.CancellationToken]::None
    $txt = [IO.Path]::Combine($folder,'note.txt')
    $renamed = [IO.Path]::Combine($folder,'renamed.txt')
    $sub = [IO.Directory]::CreateDirectory([IO.Path]::Combine($folder,'sub')).FullName
    $other = [IO.Path]::Combine($sub,'other.md')
    $tempOffice = [IO.Path]::Combine($folder,'~$ignore.docx')
    [IO.File]::WriteAllText($tempOffice,'skip')
    [IO.File]::WriteAllText($txt,'alpha')
    [IO.File]::WriteAllText($other,'notes')
    Wait-ProjectScan 2 'note.txt'
    $read = $kind.GetMethod('Read',36)
    $itemsMethod = $kind.GetMethod('Items',36)
    if ($read.Invoke($index,@($txt,$token)) -notlike '*alpha*') { throw 'Parse' }
    if (($itemsMethod.Invoke($index,$null) | Where-Object Cached).Count -ne 1) { throw 'Cache not created' }
    $time = [IO.File]::GetLastWriteTimeUtc($txt)
    [IO.File]::WriteAllText($txt,'bravo')
    [IO.File]::SetLastWriteTimeUtc($txt,$time)
    if ($read.Invoke($index,@($txt,$token)) -notlike '*bravo*') { throw 'Stale cache' }
    $null = $read.Invoke($index,@($other,$token))
    $find = $assembly.GetType('Your_Maid.Retrieval').GetMethod('Find',40)
    $rows = $itemsMethod.Invoke($index,$null)
    $keys = @(([string][char]0x8D22 + [char]0x52A1),'forecast',([string][char]0x4E88 + [char]0x7B97),('n' + [char]0xF3 + 'mina'),('d' + [char]0xE9 + 'penses'))
    [IO.File]::WriteAllText($txt,($keys -join ' '))
    foreach ($key in $keys) {
        $hit = $find.Invoke($null,@($index,$rows,$key,[string[]]@(),3,$token))
        $docs = $hit.GetType().GetField('Documents',36).GetValue($hit)
        if ($docs.Count -ne 1 -or $docs[0].GetType().GetField('Name',36).GetValue($docs[0]) -ne 'note.txt') { throw "Retrieval $key" }
    }
    $hit = $find.Invoke($null,@($index,$rows,'other.md forecast',[string[]]@(),3,$token))
    $docs = $hit.GetType().GetField('Documents',36).GetValue($hit)
    if ($docs.Count -ne 1 -or $docs[0].GetType().GetField('Name',36).GetValue($docs[0]) -ne 'sub\other.md') { throw 'Explicit filename' }
    $hit = $find.Invoke($null,@($index,$rows,'noSuchTokenXYZ',[string[]]@(),3,$token))
    if ($hit.GetType().GetField('Documents',36).GetValue($hit).Count) { throw 'False match' }
    $outside = [IO.Path]::ChangeExtension($path,'txt')
    try {
        [IO.File]::WriteAllText($outside,'private')
        $allowed = $assembly.GetType('Your_Maid.Retrieval').GetMethod('Allowed',40)
        if ($allowed.Invoke($null,@($index,$outside))) { throw 'Outside project root' }
    } finally { [IO.File]::Delete($outside) }
    'PASS: five-language body matches, explicit filename priority, no match and scope checks'
    [IO.File]::Move($txt,$renamed)
    Wait-ProjectScan 2 'renamed.txt'
    $rows = $itemsMethod.Invoke($index,$null)
    if (($rows | Where-Object Cached).Count -ne 1 -or ($rows | Where-Object Cached).Path -ne $other) { throw 'Incremental cache invalidation' }
    $kind.GetMethod('Clear',36).Invoke($index,$null)
    if (($itemsMethod.Invoke($index,$null) | Where-Object Cached) -or ![IO.File]::Exists($other)) { throw 'Clear' }
    $prefs.GetProperty('CacheText',40).SetValue($null,$false)
    $null = $read.Invoke($index,@($other,$token))
    if ($itemsMethod.Invoke($index,$null) | Where-Object Cached) { throw 'Cache opt-out ignored' }
    $prefs.GetProperty('CacheText',40).SetValue($null,$true)
    $null = $read.Invoke($index,@($other,$token))
    $measure = $store.GetMethod('Measure',36)
    $usage = $measure.Invoke($db,@($false))
    if ($usage.GetType().GetField('Cached',36).GetValue($usage) -le 0) { throw 'Cache not measured' }
    $usage = $measure.Invoke($db,@($true))
    if ($usage.GetType().GetField('Cached',36).GetValue($usage) -ne 0 -or ![IO.File]::Exists($other)) { throw 'Global cache purge' }
    [IO.File]::Delete($renamed)
    Wait-ProjectScan 1 'sub\other.md'
    $null = $saveProject.Invoke($db,@($b,'People',$folder,'PeopleOnly',$false,$false))
    $switch.Invoke($w,@($b))
    Wait-ProjectScan 0 ''
    if ($chat.GetField('watcher',36).GetValue($w)) { throw 'Watcher still active' }
    'PASS: real folder changes, nested files, temporary files, fingerprints, cache clear, watcher settings'
    foreach ($i in 1..5) {
        $lang = [Enum]::ToObject($assembly.GetType('Your_Maid.AppLanguage'),$i)
        $assembly.GetType('Your_Maid.Preferences').GetProperty('Language',40).SetValue($null,$lang)
        $chat.GetMethod('ApplyPreferences',36).Invoke($w,$null)
        $w.Content.Measure([Windows.Size]::new(960,480))
        $w.Content.Arrange([Windows.Rect]::new(0,0,960,480))
        if (!$w.FindName('SearchHint').Text -or !$app.Resources['Ui.ConfirmDelete']) { throw 'Translation' }
        $dialog = $assembly.GetType('Your_Maid.ProjectWindow').GetConstructors(36)[0].Invoke(@($null))
        $dialog.Content.Measure([Windows.Size]::new(470,640))
        if (!$dialog.Title -or !$app.Resources['Ui.EditProject']) { throw 'Project localization' }
        $filesDialog = [Activator]::CreateInstance($assembly.GetType('Your_Maid.ProjectFilesWindow'),$true)
        $filesDialog.GetType().GetMethod('ShowItems',36).Invoke($filesDialog,(,$rows))
        $filesDialog.Content.Measure([Windows.Size]::new(670,440))
        if (!$filesDialog.Title -or !$filesDialog.FindName('Stats').Text) { throw 'Project files language' }
        foreach ($uiKey in 'AutoSearch','FindingSources','SourcePart','SourceFull','ProjectSources','AttachmentSources','LimitedSearch','NoSources') {
            if (!$app.Resources["Ui.$uiKey"]) { throw "Missing translation $uiKey" }
        }
        $privacy = [Activator]::CreateInstance($assembly.GetType('Your_Maid.SettingsWindow'))
        $privacy.FindName('Tabs').SelectedIndex = 1
        $privacy.Content.Measure([Windows.Size]::new(550,680))
        if (!$privacy.FindName('PrivateDefault').Content -or !$privacy.FindName('PrivacyTab').Header) { throw 'Privacy language' }
        $privacy.FindName('PrivacyTab').Header
        $privacy.Close()
        $ui = New-TestCenter
        $ui.Content.Measure([Windows.Size]::new(680,480))
        if (!$ui.Title -or !$ui.FindName('ImportButton').Content) { throw 'Skill center language' }
        $ui.Title
        if (!$ui.FindName('BrowseButton').Content) { throw 'Official library language' }
        if ($remote) {
            $centerType.GetField('online',36).SetValue($ui,$remote)
            [void]$centerType.GetMethod('Render',38).Invoke($ui,$null)
            if ($ui.FindName('Rows').Children.Count -ne 2) { throw 'Online rows' }
            $ui.FindName('Rows').Children[0].Child.Children[1].Children[0].Text
        }
        $ui.Close()
        foreach ($installed in $true,$false) {
            $dialog=$assembly.GetType('Your_Maid.SkillConsent').GetConstructors(36)[0].Invoke(@($workLog.PSObject.BaseObject,$installed))
            $dialog.Content.Measure([Windows.Size]::new(540,560))
            if (!$dialog.Title -or !$dialog.FindName('Allow').Content -or !$dialog.FindName('Reject').Content -or
                $dialog.FindName('Scope').Text -ne ($app.Resources['Ui.ScopeTime'] + "`n`n" + $app.Resources['Ui.ScopeCount'])) { throw 'Skill consent' }
            $dialog.FindName('Allow').Content
            $dialog.Close()
        }
        $privateTest = Open-TestChat $path
        $switchMode = $chat.GetMethod('SetPrivate',36)
        foreach ($entry in $entries[0..6]) {
            $select.Invoke($privateTest,@($entry))
            $privateTest.FindName('SkillTag').Content
            if (!$privateTest.FindName('SkillTag').ToolTip -or !$app.Resources['Ui.RemoveSkill']) { throw 'Skill language' }
        }
        $switchMode.Invoke($privateTest,@($true))
        if ($privateTest.FindName('SkillTag').Visibility -ne 'Collapsed') { throw 'Skill leaked into private chat' }
        if ($privateTest.FindName('PrivateButton').Content -ne $app.Resources['Ui.ExitPrivate']) { throw 'Exit label' }
        $switchMode.Invoke($privateTest,@($false))
        if ($privateTest.FindName('PrivateButton').Content -ne $app.Resources['Ui.PrivateChat']) { throw 'Private label' }
        $privateTest.Close()
        $app.Resources['Ui.ProjectSources']
        $filesDialog.Title
        $filesDialog.Close()
        $dialog.Title
        $dialog.Close()
    }
    $mode = $chat.GetMethod('SetPrivate',36)
    $w.FindName('Input').Text = 'regular draft'
    $mode.Invoke($w,@($true))
    if ($chat.GetField('historyStore',36).GetValue($w) -or $chat.GetField('projectIndex',36).GetValue($w) -or
        $w.FindName('Input').Text -or $w.FindName('Messages').Children.Count -ne 1) { throw 'Temporary isolation' }
    $digest = (Get-FileHash -LiteralPath $path).Hash
    New-TestTurn $w 'never-store-this' 'private answer'
    $chat.GetMethod('FinishReply',36).Invoke($w,@('complete','private answer'))
    if ((Get-FileHash -LiteralPath $path).Hash -ne $digest) { throw 'Temporary chat wrote to DB' }
    $mode.Invoke($w,@($false))
    if ($w.FindName('Input').Text -ne 'regular draft') { throw 'Lost regular draft' }
    Wait-ProjectScan 0 ''
    $db = $chat.GetField('historyStore',36).GetValue($w)
    $export = $store.GetMethod('Export',36)
    $scopeType = $export.GetParameters()[1].ParameterType
    $export.Invoke($db,@("$path-export.json",[Enum]::ToObject($scopeType,2),$true))
    $all = [IO.File]::ReadAllText("$path-export.json")
    $data = $all | ConvertFrom-Json
    if ($data.Count -ne 6 -or $all.Contains('never-store-this') -or !$all.Contains('private A') -or !$all.Contains('private B')) { throw 'All export' }
    $export.Invoke($db,@("$path-export.txt",[Enum]::ToObject($scopeType,0),$false))
    $single = [IO.File]::ReadAllText("$path-export.txt")
    if ($single.Contains('private A') -or !$single.Contains('private B')) { throw 'Single export' }
    $export.Invoke($db,@("$path-export.txt",[Enum]::ToObject($scopeType,1),$false))
    if ([IO.File]::ReadAllText("$path-export.txt") -ne $single) { throw 'Project export' }
    $measure = $store.GetMethod('Measure',36)
    $usage = $measure.Invoke($db,@($true))
    if ($usage.GetType().GetField('Messages',36).GetValue($usage) -ne 6 -or
        $usage.GetType().GetField('Cached',36).GetValue($usage) -ne 0 -or !(Test-Path -LiteralPath $other)) { throw 'Storage cleanup' }
    $store.GetMethod('EraseHistory',36).Invoke($db,$null)
    $chat.GetMethod('AfterCleanup',36).Invoke($w,@($true))
    $store.GetMethod('Compact',36).Invoke($db,$null)
    $usage = $measure.Invoke($db,@($false))
    if ($usage.GetType().GetField('Messages',36).GetValue($usage) -ne 0 -or
        $w.FindName('ProjectPicker').Items.Count -ne 3 -or $w.FindName('Input').Text) { throw 'History cleanup' }
    $w.Close()
    $prefs.GetProperty('StartPrivate',40).SetValue($null,$true)
    $w = Open-TestChat ($path + '.private')
    if ([IO.File]::Exists($path + '.private') -or $w.FindName('PrivateInfo').Visibility -ne 'Visible') { throw 'Private startup' }
    $w.Close()
    $prefs.GetProperty('StartPrivate',40).SetValue($null,$false)
    'PASS: temporary chat, no database writes, all export scopes, JSON, TXT, cleanup and private startup'
    'PASS: new chat, search, selection, draft, rename, delete, five languages'
    $w = Open-TestChat (Join-Path $path 'invalid.db')
    if ($w.FindName('SaveWarning').Visibility -ne 'Visible') { throw 'Storage warning' }
    $w.Close()
    'PASS: paging, context, attachment isolation, checkpoint, stop, close, storage failure'
} finally {
    if ($w) { $w.Close() }
    if ($db) { $db.Dispose() }
    [AppDomain]::CurrentDomain.remove_AssemblyResolve($resolve)
    $engine.Dispose()
    foreach ($testFile in $txt,$renamed,$other,$tempOffice,"$path-export.txt","$path-export.json","$path.files.1","$path.files.2") {
        if ($testFile -and [IO.File]::Exists($testFile)) { [IO.File]::Delete($testFile) }
    }
    if ($sub -and [IO.Directory]::Exists($sub)) { [IO.Directory]::Delete($sub) }
    if ($folder -and [IO.Directory]::Exists($folder)) { [IO.Directory]::Delete($folder) }
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
}
