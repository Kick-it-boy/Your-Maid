# Explicit live test. Sends only the fixed public queries below.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Net.Http
$assembly=[Reflection.Assembly]::LoadFrom("$PSScriptRoot\..\bin\Release\Your-Maid.exe")
$provider=$assembly.GetType('Your_Maid.Search.DirectSearchProvider',$true).GetField('Shared',40).GetValue($null)
$type=$assembly.GetType('Your_Maid.Search.WebSearchSession',$true)
$session=$type.GetConstructors(36)[0].Invoke(@($provider,8000))
$null=$type.GetMethod('SetEnabled',36).Invoke($session,@($true))
$mode=[Enum]::ToObject($assembly.GetType('Your_Maid.Performance'),0)
$failed=0
foreach ($sample in @(
    @(1,'Excel SUMIF','MicrosoftLearn'),
    @(1,([string][char]0x5317+[char]0x4eac),'Wikipedia'),
    @(2,'Pacific Ocean','Wikipedia'),
    @(3,'Microsoft Excel','MicrosoftLearn'),
    @(4,'Madrid','Wikipedia'),
    @(5,'Microsoft Excel','MicrosoftLearn'),
    @(2,'climate change research','Crossref')
)) {
    $lang=[Enum]::ToObject($assembly.GetType('Your_Maid.AppLanguage'),$sample[0])
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $task=$type.GetMethod('SearchAsync',36).Invoke($session,@($sample[1],$lang,$mode,[Threading.CancellationToken]::None))
    $answer=$task.GetAwaiter().GetResult()
    $status=$answer.GetType().GetProperty('Status',36).GetValue($answer)
    $hits=$answer.GetType().GetProperty('Hits',36).GetValue($answer)
    $source='-'
    $title='-'
    if ($hits.Count -gt 0) {
        $hit=$hits[0]
        $source=$hit.GetType().GetProperty('Source',36).GetValue($hit)
        $title=$hit.GetType().GetProperty('Title',36).GetValue($hit)
        if (!$hit.GetType().GetMethod('SourceLabel',36).Invoke($hit,@($lang))) { throw 'Missing source label' }
    }
    Write-Host "$lang $status $source $($hits.Count) hits $($clock.ElapsedMilliseconds) ms $title"
    if ("$source" -ne $sample[2] -or !$hits.Count -or $hits.Count -gt 3) { $failed++ }
    Start-Sleep -Milliseconds 450
}
if ($failed) { throw "$failed live queries missed their expected source" }
