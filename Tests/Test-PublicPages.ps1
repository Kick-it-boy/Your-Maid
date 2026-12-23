# Explicit live tests of real search and page extraction. Windows PowerShell, after Release build.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Net.Http
$assembly=[Reflection.Assembly]::LoadFrom("$PSScriptRoot\..\bin\Release\Your-Maid.exe")
$provider=$assembly.GetType('Your_Maid.Search.DirectSearchProvider',$true).GetField('Shared',40).GetValue($null)
$type=$assembly.GetType('Your_Maid.Search.WebSearchSession',$true)
$session=$type.GetConstructors(36)[0].Invoke(@($provider,8000))
$null=$type.GetMethod('SetEnabled',36).Invoke($session,@($true))
$mode=[Enum]::ToObject($assembly.GetType('Your_Maid.Performance'),1)
$token=[Threading.CancellationToken]::None
function Get-FieldValue($item,$name) { return ,$item.GetType().GetProperty($name,36).GetValue($item) }
$failures=0
foreach ($sample in @(@(2,'Pacific Ocean','Wikipedia'),@(1,'Excel SUMIF','MicrosoftLearn'))) {
    $lang=[Enum]::ToObject($assembly.GetType('Your_Maid.AppLanguage'),$sample[0])
    $result=$type.GetMethod('SearchAsync',36).Invoke($session,@($sample[1],$lang,$mode,$token)).GetAwaiter().GetResult()
    if ("$(Get-FieldValue $result Status)" -ne 'Success') { $failures++; continue }
    foreach ($round in 1,2) {
        $pages=$type.GetMethod('ReadPagesAsync',36).Invoke($session,@($result,$lang,$mode,$token)).GetAwaiter().GetResult()
        $count=0
        foreach ($page in $pages) {
            $hit=$page.GetType().GetField('Hit',36).GetValue($page)
            $page=[pscustomobject]@{Attempted=$page.GetType().GetField('Attempted',36).GetValue($page);Body=$page.GetType().GetField('Body',36).GetValue($page);Cached=$page.GetType().GetField('Cached',36).GetValue($page)}
            if (!$page.Attempted) { continue }
            $source=Get-FieldValue $hit Source
            $url=Get-FieldValue $hit Url
            Write-Host "$round $source $url chars=$($page.Body.Length) cached=$($page.Cached)"
            if ($page.Body -and "$source" -eq $sample[2] -and ($round -eq 1 -or $page.Cached)) {
                if ($page.Body.Length -gt 6000 -or $page.Body -match '<(script|style)\b') { throw 'Unfiltered output' }
                $count++
            }
        }
        if ($count -eq 0) { $failures++ }
    }
}
$source=[Enum]::Parse($assembly.GetType('Your_Maid.Search.SearchSource'),'Crossref')
$item=$assembly.GetType('Your_Maid.Search.SearchHit').GetConstructors(36)[0].Invoke(@(
    'Office productivity','https://doi.org/10.48028/iiprds/ijasepsm.v10.i1.11','',$source))
$limit=[Threading.CancellationTokenSource]::new(10000)
try {
    $body=$provider.GetType().GetMethod('ReadPageAsync').Invoke($provider,@($item,'en',$limit.Token)).GetAwaiter().GetResult()
    if (!$body -or $body.Length -gt 6000 -or $body -match '<jats:') { throw 'Invalid research abstract' }
    Write-Host "Crossref public abstract chars=$($body.Length)"
} finally { $limit.Dispose() }
if ($failures) { throw "No expected page content in $failures live rounds" }
