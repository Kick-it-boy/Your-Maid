# Run with Windows PowerShell 5.1 -STA after building Release.
param([switch]$Stress)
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

$root = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$file = "$root\MaidOffice.exe"
$serviceType=$assembly.GetType('Your_Maid.OfficeDeployment')
$service=$serviceType.GetConstructors(36)[0].Invoke(@([string]$root))
$window=$assembly.GetType('Your_Maid.McpWindow')
function Invoke-McpButton([string]$name) {
    $button=$ui.FindName($name)
    if (!$button.IsEnabled) { throw "Unavailable $name" }
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $watch=[Diagnostics.Stopwatch]::StartNew()
    while (!$ui.FindName('Deploy').IsEnabled -and $watch.Elapsed.TotalSeconds -lt 15) {
        $frame=[Windows.Threading.DispatcherFrame]::new()
        $null=$ui.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::Background,[Action]{$frame.Continue=$false})
        [Windows.Threading.Dispatcher]::PushFrame($frame)
        Start-Sleep -Milliseconds 20
    }
    if ($name -ne 'Remove' -and $ui.FindName('Status').Text -ne $app.Resources['Ui.OfficeReady']) {
        throw "$name failed: $($ui.FindName('Status').Text)"
    }
}

function Invoke-OfficeTask($task) {
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while (!$task.IsCompleted -and $timer.Elapsed.TotalSeconds -lt 20) {
        $frame=[Windows.Threading.DispatcherFrame]::new()
        $null=$app.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::Background,[Action]{$frame.Continue=$false})
        [Windows.Threading.Dispatcher]::PushFrame($frame)
        Start-Sleep -Milliseconds 20
    }
    if (!$task.IsCompleted) { throw 'Office task timeout' }
    $task.GetAwaiter().GetResult()
}
function Test-OfficeFiles {
    Add-Type -AssemblyName System.IO.Compression
    $xlsx="$root\stats.xlsx"
    $doc="$root\test.docx"
    $stream=[IO.File]::Create($xlsx)
    $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
    function New-TestPart($name,$body) {
        $writer=[IO.StreamWriter]::new($zip.CreateEntry($name).Open())
        try { $writer.Write($body) } finally { $writer.Dispose() }
    }
    $ns='http://schemas.openxmlformats.org/spreadsheetml/2006/main'
    $r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'
    $rel='http://schemas.openxmlformats.org/package/2006/relationships'
    try {
        New-TestPart '[Content_Types].xml' '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/></Types>'
        New-TestPart '_rels/.rels' "<Relationships xmlns='$rel'><Relationship Id='rId1' Type='$r/officeDocument' Target='xl/workbook.xml'/></Relationships>"
        New-TestPart 'xl/workbook.xml' "<workbook xmlns='$ns' xmlns:r='$r'><sheets><sheet name='A' sheetId='1' r:id='rId1'/><sheet name='B' sheetId='2' r:id='rId2'/></sheets></workbook>"
        New-TestPart 'xl/_rels/workbook.xml.rels' "<Relationships xmlns='$rel'><Relationship Id='rId1' Type='$r/worksheet' Target='worksheets/sheet1.xml'/><Relationship Id='rId2' Type='$r/worksheet' Target='worksheets/sheet2.xml'/></Relationships>"
        New-TestPart 'xl/worksheets/sheet1.xml' "<worksheet xmlns='$ns'><sheetData><row r='1'><c r='A1' t='inlineStr'><is><t>99</t></is></c></row><row r='2'><c r='A2'><v>3.5</v></c><c r='C2'><v>8</v></c></row><row r='3'><c r='A3'><v>-1.5</v></c></row></sheetData></worksheet>"
        New-TestPart 'xl/worksheets/sheet2.xml' "<worksheet xmlns='$ns'><sheetData><row r='1'><c r='B1'><v>42</v></c></row></sheetData></worksheet>"
    } finally { $zip.Dispose(); $stream.Dispose() }
    $tools=$assembly.GetType('Your_Maid.OfficeTools')
    $stats=Invoke-OfficeTask ($tools.GetMethod('Excel',40).Invoke($null,@($service,$xlsx,[Threading.CancellationToken]::None)))
    $stats
    if ($stats -notmatch '1 . A . 2 . 2 . 1 . -1.5 . 3.5' -or $stats -notmatch '1 . C . 1 . 8' -or $stats -notmatch '2 . B . 1 . 42') { throw 'Statistics' }
    $payload="Office $([char]0x4E2D) <A> & B"+[Environment]::NewLine+'Line 2'
    $null=Invoke-OfficeTask ($tools.GetMethod('WriteWord',40).Invoke($null,@($service,$payload,$doc,[Threading.CancellationToken]::None)))
    $read=$assembly.GetType('Your_Maid.DocumentReader').GetMethod('Read',56)
    $words=$read.Invoke($null,@($doc,[Threading.CancellationToken]::None))
    if (!$words.Contains('<A> & B') -or !$words.Contains('Line 2') -or !$words.Contains([char]0x4E2D)) { throw 'Word round trip' }
    foreach ($case in @(@('calculator','1/0'),@('calculator','2+hello'),@('date_math','2025-02-29 + 1'))) {
        $bad=$serviceType.GetMethod('Execute',36).Invoke($service,@($case[0],$case[1],[Threading.CancellationToken]::None))
        try { $bad.Wait() } catch { if ($bad.Exception.GetBaseException() -isnot [FormatException]) { throw } }
        if (!$bad.IsFaulted) { throw 'Invalid input accepted' }
    }
    if ($Stress) {
        $proc=[Diagnostics.Process]::GetCurrentProcess()
        $proc.ProcessorAffinity=[IntPtr]3
        Add-Type -TypeDefinition @"
using System.IO;
using System.Text;
public static class SheetFixture {
    public static void Write(Stream data,int count) {
        using(var w=new StreamWriter(data)){
            w.Write("<worksheet xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main'><sheetData>");
            for(int n=0;n<count;n++){
                int row=n/10+1;
                if(n%10==0)w.Write("<row r='{0}'>",row);
                w.Write("<c r='{0}{1}'><v>{2}</v></c>",(char)('A'+n%10),row,n+1);
                if(n%10==9 || n==count-1)w.Write("</row>");
            }
            w.Write("</sheetData></worksheet>");
        }
    }
}
"@
        foreach ($n in 100000,100001) {
            $stream=[IO.File]::Open($xlsx,[IO.FileMode]::Open)
            $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Update)
            try {
                $zip.GetEntry('xl/worksheets/sheet1.xml').Delete()
                $zip.GetEntry('xl/worksheets/sheet2.xml').Delete()
                [SheetFixture]::Write($zip.CreateEntry('xl/worksheets/sheet1.xml').Open(),$n)
                [SheetFixture]::Write($zip.CreateEntry('xl/worksheets/sheet2.xml').Open(),0)
            } finally { $zip.Dispose(); $stream.Dispose() }
            if ($n -eq 100000) {
                foreach ($round in 1..3) {
                    [GC]::Collect()
                    $watch=[Diagnostics.Stopwatch]::StartNew()
                    $output=Invoke-OfficeTask ($tools.GetMethod('Excel',40).Invoke($null,@($service,$xlsx,[Threading.CancellationToken]::None)))
                    if ($output -notmatch '1 . A . 10000 . 499960000 . 49996 . 1 . 99991') { throw $output }
                    $proc.Refresh()
                    "XLSX $n round $round ms=$($watch.ElapsedMilliseconds) host peak MiB=$([math]::Round($proc.PeakWorkingSet64/1MB,1))"
                }
                $cancel=[Threading.CancellationTokenSource]::new()
                $task=$tools.GetMethod('Excel',40).Invoke($null,@($service,$xlsx,$cancel.Token))
                $cancel.CancelAfter(10)
                try { Invoke-OfficeTask $task } catch { if (!$task.IsCanceled) {throw} }
                if (!$task.IsCanceled) {throw 'Expected Excel cancellation'}
            } else {
                $task=$tools.GetMethod('Excel',40).Invoke($null,@($service,$xlsx,[Threading.CancellationToken]::None))
                try { Invoke-OfficeTask $task } catch { if (!$task.IsFaulted) {throw} }
                if (!$task.IsFaulted) {throw 'Oversize accepted'}
            }
        }
        [IO.File]::WriteAllText($xlsx,'not a workbook')
        $broken=$tools.GetMethod('Excel',40).Invoke($null,@($service,$xlsx,[Threading.CancellationToken]::None))
        try { Invoke-OfficeTask $broken } catch { if (!$broken.IsFaulted) { throw } }
        if (!$broken.IsFaulted) {throw 'Damaged workbook accepted'}
        $payload='123456789abcdef ' * 4000
        $watch=[Diagnostics.Stopwatch]::StartNew()
        $null=Invoke-OfficeTask ($tools.GetMethod('WriteWord',40).Invoke($null,@($service,$payload,$doc,[Threading.CancellationToken]::None)))
        if ($read.Invoke($null,@($doc,[Threading.CancellationToken]::None)).Trim() -ne $payload.Trim()) {throw 'Large DOCX altered'}
        "DOCX 64000 round trip ms=$($watch.ElapsedMilliseconds)"
        # Exercise the same document readers used by attachments, without Office automation.
        $txt="$root\long.txt"
        [IO.File]::WriteAllText($txt,('A'*900000))
        $watch=[Diagnostics.Stopwatch]::StartNew()
        if ($read.Invoke($null,@($txt,[Threading.CancellationToken]::None)).Length -lt 900000) { throw 'TXT truncated' }
        "TXT 900000 ms=$($watch.ElapsedMilliseconds)"
        $stream=[IO.File]::OpenWrite($txt)
        try { $stream.SetLength(32MB+1) } finally { $stream.Dispose() }
        try { $read.Invoke($null,@($txt,[Threading.CancellationToken]::None)); throw 'Size limit missing' }
        catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw } }
        [IO.File]::Delete($txt)
        $pdf="$root\pages.pdf"
        $pdfText=[Text.StringBuilder]::new()
        $offsets=[Collections.Generic.List[int]]::new()
        function New-PdfObject([string]$content) {
            $offsets.Add($pdfText.Length)
            $null=$pdfText.AppendLine("$($offsets.Count) 0 obj").AppendLine($content).AppendLine('endobj')
        }
        $null=$pdfText.AppendLine('%PDF-1.4')
        New-PdfObject '<< /Type /Catalog /Pages 2 0 R >>'
        $kids=(1..300 | ForEach-Object { "$($_*2+2) 0 R" }) -join ' '
        New-PdfObject "<< /Type /Pages /Kids [$kids] /Count 300 >>"
        New-PdfObject '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>'
        foreach ($page in 1..300) {
            New-PdfObject "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Contents $($page*2+3) 0 R /Resources << /Font << /F1 3 0 R >> >> >>"
            $line="BT /F1 12 Tf 36 720 Td (Fixture-$page) Tj ET"
            New-PdfObject ("<< /Length $($line.Length) >>"+[Environment]::NewLine+"stream"+[Environment]::NewLine+$line+[Environment]::NewLine+'endstream')
        }
        $xref=$pdfText.Length
        $null=$pdfText.AppendLine('xref').AppendLine("0 $($offsets.Count+1)").AppendLine('0000000000 65535 f')
        foreach ($offset in $offsets) { $null=$pdfText.AppendLine($offset.ToString('D10')+' 00000 n') }
        $null=$pdfText.AppendLine('trailer').AppendLine("<< /Size $($offsets.Count+1) /Root 1 0 R >>").AppendLine('startxref').AppendLine([string]$xref).AppendLine('%%EOF')
        [IO.File]::WriteAllText($pdf,$pdfText.ToString(),[Text.Encoding]::ASCII)
        $watch.Restart()
        $pages=$read.Invoke($null,@($pdf,[Threading.CancellationToken]::None))
        if ([regex]::Matches($pages,'Fixture-').Count -ne 300 -or !$pages.Contains('Fixture-300')) { throw 'PDF truncated' }
        "PDF 300 pages ms=$($watch.ElapsedMilliseconds)"
        [IO.File]::Delete($pdf)
        $execute=$serviceType.GetMethod('Execute',36)
        $cancel=[Threading.CancellationTokenSource]::new()
        $task=$execute.Invoke($service,@('word_document',$payload,$cancel.Token))
        $cancel.CancelAfter(15)
        try { Invoke-OfficeTask $task } catch { if (!$task.IsCanceled -and !$task.IsFaulted) {throw} }
        if (!$task.IsCanceled) { throw 'MCP cancellation not propagated' }
        # Only terminate the disposable copy launched in this test's own temp directory.
        $start=[Diagnostics.ProcessStartInfo]::new($file)
        $start.UseShellExecute=$false
        $start.CreateNoWindow=$true
        $start.RedirectStandardInput=$true
        $start.RedirectStandardOutput=$true
        $owned=[Diagnostics.Process]::Start($start)
        try {
            $client=$assembly.GetType('Your_Maid.McpClient')
            $connection=$client.GetConstructors(36)[0].Invoke(@($owned))
            $list=$client.GetMethod('Connect',36).Invoke($connection,$null)
            if ($list.Count -ne 6) { throw 'Missing tools' }
            $owned.Kill()
            if (!$owned.WaitForExit(3000)) { throw 'Test child did not terminate' }
            try {
                $client.GetMethod('Call',36).Invoke($connection,@('local_time',@{}))
                throw 'Dead process accepted'
            } catch { if ($_.Exception.GetBaseException() -isnot [IO.IOException]) { throw } }
        } finally {
            if (!$owned.HasExited) { $owned.Kill(); $owned.WaitForExit() }
            $owned.Dispose()
        }
        [IO.File]::WriteAllText("$file.config",'<configuration/>')
        try {
            $blocked=$execute.Invoke($service,@('local_time','',[Threading.CancellationToken]::None))
            try { $blocked.Wait() } catch { if ($blocked.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw } }
            if (!$blocked.IsFaulted) { throw 'Unexpected external configuration accepted' }
        } finally { [IO.File]::Delete("$file.config") }
        $reply=Invoke-OfficeTask ($execute.Invoke($service,@('calculator','9*8',[Threading.CancellationToken]::None)))
        if ($reply -ne '72') { throw 'MCP retry' }
        'PASS: stress limits, cancellation and MCP recovery'
    }
    [IO.File]::Delete($doc)
    [IO.File]::Delete($xlsx)
    'PASS: XLSX columns and sheets, DOCX round trip, invalid math and date'
}
try {
    foreach ($i in 1..5) {
        $lang=[Enum]::ToObject($assembly.GetType('Your_Maid.AppLanguage'),$i)
        $assembly.GetType('Your_Maid.Preferences').GetProperty('Language',40).SetValue($null,$lang)
        $assembly.GetType('Your_Maid.L10n').GetMethod('Refresh',40).Invoke($null,$null)
        $ui=$window.GetConstructors(36)[0].Invoke(@($service,"A$([char]0x4E2D)`r`nB",2900))
        $ui.Content.Measure([Windows.Size]::new(580,470))
        if (!$ui.Title -or !$ui.FindName('Deploy').Content) { throw 'Missing language' }
        Invoke-McpButton Deploy
        $hash=(Get-FileHash $file).Hash
        if ($i -eq 1) {
            [IO.File]::WriteAllText($file,'broken')
            $bad=$serviceType.GetMethod('Execute',36).Invoke($service,@('text_count',('x' * 3001),[Threading.CancellationToken]::None))
            try { $bad.Wait() } catch { if (!$bad.IsFaulted) { throw } }
            if (!$bad.IsFaulted -or [IO.File]::ReadAllText($file) -ne 'broken') { throw 'Failed staging replaced old file' }
            Invoke-McpButton Deploy
            if ((Get-FileHash $file).Hash -ne $hash) { throw 'Repair' }
        }
        $chat=$assembly.GetType('Your_Maid.ChatWindow')
        $candidate=$chat.GetMethod('Candidate',40)
        $query=$app.Resources['Ui.OfficeCount']
        if (!$ui.FindName('Automatic').IsChecked -or !$ui.FindName('Automatic').Content.Text) { throw 'Auto option' }
        $argsCount=@("$($query): abc",$null)
        $kind=$candidate.Invoke($null,$argsCount)
        if (!$kind -or $argsCount[1] -ne 'abc') { throw "Candidate $query" }
        $opt=$serviceType.GetProperty('Automatic',36)
        $opt.SetValue($service,$false)
        if ($opt.GetValue($serviceType.GetConstructors(36)[0].Invoke(@([string]$root)))) { throw 'Opt out persistence' }
        $opt.SetValue($service,$true)
        Invoke-McpButton Count
        $result=$ui.FindName('Result').Text
        if ($result -notlike '*3*2*' -or !$ui.FindName('Insert').IsEnabled) { throw "Count: $result" }
        "$($ui.Title) - $result"
        Invoke-McpButton Clock
        if ($ui.FindName('Result').Text -notmatch '^\d{4}-\d\d-\d\d ') { throw 'Clock' }
        foreach ($field in 'Calc','Dates','Word','Excel') { if (!$ui.FindName($field).Content) { throw "Missing $field" } }
        $route=$assembly.GetType('Your_Maid.OfficeTools').GetMethod('Match',40)
        if ($route.Invoke($null,@('2024-02-28 + 1 day')) -ne 'date_math' -or
            $route.Invoke($null,@('Calculate (80+20)*15%')) -ne 'calculator' -or
            $route.Invoke($null,@('2024-02-28')) -or $route.Invoke($null,@('Write a report about 3+2'))) { throw 'Auto routing' }
        $ui.FindName('Sample').Text='(80+20)*15% - 0.25'
        Invoke-McpButton Calc
        if ($ui.FindName('Result').Text -notlike '*14.75') { throw 'Calculator' }
        $ui.FindName('Sample').Text='2024-02-28 + 1'
        Invoke-McpButton Dates
        if ($ui.FindName('Result').Text -notlike '*2024-02-29') { throw 'Leap date' }
        $ui.FindName('Sample').Text='2024-03-01 .. 2024-02-28'
        Invoke-McpButton Dates
        if ($ui.FindName('Result').Text -notlike '*-2*') { throw 'Interval' }
        if ($i -eq 1) { Test-OfficeFiles }
        Invoke-McpButton Remove
        if ([IO.File]::Exists($file) -or $ui.FindName('Count').IsEnabled) { throw 'Remove' }
        $ui.Close()
    }
    if ((Get-ChildItem $root).Count) { throw 'Leftover deployment files' }
    'PASS: five languages, deployment, repair, handshake, tools, cleanup'
} finally {
    if ($ui) { $ui.Close() }
    if ([IO.Directory]::Exists($root)) { [IO.Directory]::Delete($root,$true) }
}
