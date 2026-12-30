# Dot-sourced by Test-Automation.ps1. Only use its temporary database.
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Get-Review($client='A',[int]$revision=1) {
    $type.GetMethod('Review',36).Invoke($store,@($client,'2026-12-21',$revision))
}
function Invoke-Review($snapshot,$action,$text,$reason=$null,$file=$null,[bool]$repeat=$false,[bool]$deny=$false) {
    try {
        $type.GetMethod('ApplyReview',36).Invoke($store,@($snapshot,$action,$text,$reason,$file,$repeat))
    } catch {
        if ($deny -and ($_.Exception.GetBaseException() -is [IO.InvalidDataException] -or
            $_.Exception.GetBaseException() -is [IO.IOException])) {return}
        throw
    }
    if ($deny) {throw "Allowed $action"}
}
function Read-DocText($path) {
    $zip=[IO.Compression.ZipFile]::OpenRead($path)
    try {
        if (!$zip.GetEntry('[Content_Types].xml') -or !$zip.GetEntry('_rels/.rels')) {throw 'Package'}
        $reader=[IO.StreamReader]::new($zip.GetEntry('word/document.xml').Open())
        try { ([xml]$reader.ReadToEnd()).DocumentElement.InnerText } finally {$reader.Dispose()}
    } finally {$zip.Dispose()}
}
$db="$root\review.db"
$store=New-Store
$null=Test-Import $json
# Recreate the stage-two schema, then reopen to exercise migration with existing rows.
$conn=$type.GetMethod('Open',36).Invoke($store,$null)
try {
    $cmd=$conn.CreateCommand()
    $cmd.CommandText='DROP TABLE ReviewEvents; PRAGMA user_version=1;'
    $null=$cmd.ExecuteNonQuery()
} finally {$conn.Dispose()}
$a=Get-Review
$original=Get-Field $a Body
$file="$root\approved.docx"
Invoke-Review $a Export $original -file $file -deny $true
Invoke-Review (Get-Review D) Approve 'bad' -deny $true
Invoke-Review (Get-Review D) Export 'bad' -file $file -deny $true
Invoke-Review $a Return $original ' ' -deny $true
Invoke-Review $a Return $original 'Check wording'
Test-Count "ReviewEvents WHERE reason='Check wording'" 1
Invoke-Review $a Approve $original -deny $true
Invoke-Review (Get-Review) Submit $original -deny $true
Invoke-Review (Get-Review) Export $original -file $file -deny $true
$copy='Reviewed A & B <verified>'
Invoke-Review (Get-Review) Edit $copy
Invoke-Review (Get-Review) Approve $copy -deny $true
Invoke-Review (Get-Review) Submit $copy
Invoke-Review (Get-Review) Approve $copy
$store=New-Store
$a=Get-Review
if ((Get-Field $a State) -ne 'approved' -or (Get-Field $a Body) -ne $copy -or
    (Get-Field $a Report).Summary -ne 'Lead volume increased.') {throw 'Review restart'}
Invoke-Review $a Export 'different' -file $file -deny $true
Invoke-Review $a Export $copy -deny $true
Invoke-Review $a Export $copy -file "$root\missing\bad.docx" -deny $true
Test-Count "ReviewEvents WHERE action='Export'" 0
Invoke-Review $a Export $copy -file $file
$doc=Read-DocText $file
foreach ($value in @($copy,'Demo A','2026-12-21','2026-12-27','20.00 CAD','21.82%','10.91','37.50%')) {
    if (!$doc.Contains($value)) {throw "Missing $value"}
}
if ($doc.Contains('Lead volume increased.')) {throw 'Source draft exported'}
Invoke-Review (Get-Review) Export $copy -file "$root\second.docx" -deny $true
Invoke-Review (Get-Review) Export $copy -file $file -repeat $true -deny $true
Test-Count "ReviewEvents WHERE action='Export'" 1
Invoke-Review (Get-Review) Export $copy -file "$root\second.docx" -repeat $true
Invoke-Review (Get-Review) Edit 'New text'
Invoke-Review (Get-Review) Export 'New text' -file "$root\bad.docx" -repeat $true -deny $true
Invoke-Review (Get-Review) Approve 'New text'
$c=Get-Review C
$body=Get-Field $c Body
Invoke-Review $c Approve $body
Invoke-Review (Get-Review C) Export $body -file "$root\zero.docx"
$doc=Read-DocText "$root\zero.docx"
if (!$doc.Contains('N/A') -or !$doc.Contains('ZERO_LEADS')) {throw 'Missing risk or N/A'}
$a=Get-Review
$null=Test-Import $revised
Invoke-Review $a Export 'New text' -file "$root\bad.docx" -repeat $true -deny $true
Invoke-Review (Get-Review) Edit 'Old' -deny $true
if ((Get-Field (Get-Review A 2) State) -ne 'pending_review' -or (Test-Path "$root\bad.docx")) {throw 'Revision'}
$type.GetMethod('ClearDemo',36).Invoke($store,$null)
Test-Count ReviewEvents 0
'PASS migration, review transitions, immutable draft, restart, DOCX contents, replay, write failures, stale versions and demo cleanup'
$office=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\obj\Release\MaidOffice.exe").Path)
$compute=$office.GetType('OfficeFunctions').GetMethod('Compute',40)
if ($compute.Invoke($null,@('excel_stats','1,2,3')) -ne '3|6|2|1|3') {throw 'Excel stats'}
$word=$compute.Invoke($null,@('word_document','Original & <text>'))
[IO.File]::WriteAllBytes("$root\tool.docx",[Convert]::FromBase64String($word))
if ((Read-DocText "$root\tool.docx") -ne 'Original & <text>') {throw 'Word tool'}
'PASS Office child Word rendering and Excel statistics'
$detail=$window.FindName('DetailLines')
function Get-ReviewButton($key) {
    $detail.Children | Where-Object {$_ -is [Windows.Controls.WrapPanel]} |
        ForEach-Object {$_.Children} | Where-Object {$_.Tag -eq $key}
}
function Invoke-ReviewButton($key) {
    $button=Get-ReviewButton $key
    if (!$button -or !$button.IsEnabled) {throw "Disabled $key"}
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
}
$row=(Get-Field (Get-Field $window reportPage) Rows)[0]
$chat.GetMethod('ShowDetail',36).Invoke($window,@($row))
$boxes=@($detail.Children | Where-Object {$_ -is [Windows.Controls.TextBox]})
if ((Get-ReviewButton Return).IsEnabled) {throw 'No reason'}
$boxes[1].Text='Clarify the trend'
Invoke-ReviewButton Return
($detail.Children | Where-Object {$_ -is [Windows.Controls.TextBox]}).Text='Updated draft'
Invoke-ReviewButton Edit
Invoke-ReviewButton Submit
Invoke-ReviewButton Approve
if (!(Get-ReviewButton Export).IsEnabled) {throw 'Approved export'}
($detail.Children | Where-Object {$_ -is [Windows.Controls.TextBox]}).Text='Unsaved revision'
if ((Get-ReviewButton Export).IsEnabled) {throw 'Dirty export'}
Invoke-ReviewButton Edit
if (Get-ReviewButton Export) {throw 'Edited export'}
'PASS WPF return, edit, submit, approve and export gating'
