# Run with Windows PowerShell -STA after a Release build.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,System.Net.Http
Add-Type -ReferencedAssemblies System.Net.Http -TypeDefinition @'
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Net.Http;
public class SampleHttp : HttpMessageHandler {
    public byte[] Bytes;
    public int Requests;
    public string Range;
    public int Partial;
    public int Status=200;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token) {
        Requests++;
        token.ThrowIfCancellationRequested();
        Range=request.Headers.Range==null ? "" : request.Headers.Range.ToString();
        if (Partial!=0) {
            var response=new HttpResponseMessage(HttpStatusCode.PartialContent){Content=new ByteArrayContent(Bytes)};
            response.Content.Headers.ContentRange=new System.Net.Http.Headers.ContentRangeHeaderValue(Partial,4,5);
            return Task.FromResult(response);
        }
        return Task.FromResult(new HttpResponseMessage((HttpStatusCode)Status){Content=new ByteArrayContent(Bytes)});
    }
}
'@
. "$PSScriptRoot\Test-Updates.ps1"
$app=[Windows.Application]::new()
$app.ShutdownMode='OnExplicitShutdown'
$dir=Join-Path $env:TEMP ([guid]::NewGuid().ToString())
$null=New-Item -ItemType Directory -Path $dir
$http=[SampleHttp]::new()
$client=[Net.Http.HttpClient]::new($http)
$client.BaseAddress=[uri]'https://example.invalid/'
$none=[Threading.CancellationToken]::None
$serviceType=$asm.GetType('Your_Maid.Updates.UpdateService')
$ctor=$serviceType.GetConstructors(36) | Where-Object { $_.GetParameters().Length -eq 3 }
$svc=$ctor.Invoke(@($client,"$dir\baseline.json","$dir"))
function Invoke-AsyncMethod($name,$arguments) {
    $task=$serviceType.GetMethod($name,36).Invoke($svc,$arguments)
    $task.GetAwaiter().GetResult()
}
try {
    $http.Bytes=[byte[]]::new(50)
    $result=Invoke-AsyncMethod Check @( $none )
    if ("$(Get-Value $result Status)" -ne 'Untrusted' -or $http.Requests -ne 1) { throw 'Bad index accepted' }
    foreach ($code in 302,404,503,200) {
        $http.Status=$code
        $http.Bytes=[byte[]]::new(66001)
        $previous=$http.Requests
        $blocked=$false
        try { $null=Invoke-AsyncMethod Check @($none) }
        catch {
            $problem=$_.Exception.GetBaseException()
            $blocked=if ($code -eq 200) { $problem -is [IO.InvalidDataException] } else { $problem -is [Net.Http.HttpRequestException] }
        }
        if (!$blocked -or $http.Requests -ne $previous+1) { throw "Unexpected index response $code" }
    }
    Write-Host 'PASS redirect, missing index, unavailable server and oversized index'
    if (Test-Path $path) {
        $http.Bytes=[IO.File]::ReadAllBytes($path)
        $result=Invoke-AsyncMethod Check @( $none )
        if ("$(Get-Value $result Status)" -ne 'Current') { throw 'Valid index rejected' }
    }
    $index.version=$next
    $index.expiresUtc='2099-01-01T00:00:00Z'
    $index.notes=[IO.File]::ReadAllText("$PSScriptRoot\..\Updates\notes.json") | ConvertFrom-Json
    $target=New-TestManifest $next
    $payload=[Text.Encoding]::UTF8.GetBytes('Hello')
    $target.files[0].size=5
    $target.files[0].sha256='185f8db32271fe25f561a6fc938b2e264306ec304eda518007d1764826381969'
    $plan=Test-Plan Available
    $full=Test-Plan FullInstaller -baseline $null
    $serviceType.GetField('manifest',36).SetValue($svc,(ConvertTo-Bytes $target))
    $stageArgs=@($plan,$null,$none)
    $http.Bytes=[Text.Encoding]::UTF8.GetBytes('Wrong')
    $rejected=$false
    try { Invoke-AsyncMethod Stage $stageArgs } catch { $rejected=$_.Exception.GetBaseException() -is [IO.InvalidDataException] }
    if (!$rejected -or (Get-ChildItem $dir -Recurse -File)) { throw 'Bad file retained' }
    $http.Bytes=$payload
    $cancelled=$false
    try { Invoke-AsyncMethod Stage @($plan,$null,[Threading.CancellationToken]::new($true)) }
    catch { $cancelled=$_.Exception.GetBaseException() -is [OperationCanceledException] }
    if (!$cancelled) { throw 'Cancellation failed' }
    $object="$dir\$($index.manifestSha256)\$($target.files[0].sha256)"
    $http.Bytes=$payload[0..1]
    try { Invoke-AsyncMethod Stage $stageArgs } catch { if ($_.Exception.GetBaseException() -isnot [IO.EndOfStreamException]) { throw } }
    if ((Get-Item "$object.part").Length -ne 2) { throw 'Lost partial bytes' }
    $http.Bytes=$payload[2..4]
    $http.Partial=2
    $null=Invoke-AsyncMethod Stage $stageArgs
    if ($http.Range -ne 'bytes=2-' -or [IO.File]::ReadAllText($object) -cne 'Hello') { throw 'Range resume' }
    [IO.File]::Move($object,"$object.part")
    [IO.File]::WriteAllBytes("$object.part",$payload[0..1])
    $http.Partial=1
    try { Invoke-AsyncMethod Stage $stageArgs } catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw } }
    if ((Test-Path $object) -or (Test-Path "$object.part")) { throw 'Wrong range accepted' }
    [IO.File]::WriteAllBytes("$object.part",$payload[0..1])
    $http.Partial=0
    $http.Status=416
    try { $null=Invoke-AsyncMethod Stage $stageArgs } catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw } }
    if ((Test-Path $object) -or (Test-Path "$object.part")) { throw 'HTTP 416 did not discard unusable partial' }
    $http.Status=200
    [IO.File]::WriteAllBytes("$object.part",[Text.Encoding]::UTF8.GetBytes('Wrong'))
    $previous=$http.Requests
    try { $null=Invoke-AsyncMethod Stage $stageArgs } catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw } }
    if ((Test-Path $object) -or (Test-Path "$object.part") -or $http.Requests -ne $previous) { throw 'Corrupt complete partial accepted' }
    [IO.File]::WriteAllBytes("$object.part",$payload[0..1])
    Write-Host 'PASS HTTP 416 and corrupt full-length partial rejection'
    $http.Bytes=$payload
    $null=Invoke-AsyncMethod Stage $stageArgs
    if ($http.Range -ne 'bytes=2-' -or [IO.File]::ReadAllText($object) -cne 'Hello') { throw 'HTTP 200 fallback' }
    Write-Host 'PASS partial download, HTTP 206 resume, invalid range rejection, HTTP 200 fallback'
    $requests=$http.Requests
    $null=Invoke-AsyncMethod Stage $stageArgs
    if ($http.Requests -ne $requests -or !(Test-Path "$dir\*\$($target.files[0].sha256)")) { throw 'Cache miss' }
    Write-Host 'PASS bounded HTTP, signature gate, corrupt object rejection, cancellation and reuse'
    $prefs=$asm.GetType('Your_Maid.Preferences')
    $type=$asm.GetType('Your_Maid.Updates.UpdateWindow')
    $due=$type.GetMethod('Due',40)
    $now=[DateTime]::UtcNow
    if ($due.Invoke($null,@($now.AddHours(-23),$now)) -or
        !$due.Invoke($null,@($now.AddDays(-1),$now)) -or
        !$due.Invoke($null,@($now.AddDays(1),$now))) { throw 'Reminder interval' }
    Write-Host 'PASS reminder interval and clock rollback'
    foreach ($large in $false,$true) {
        $sheet=[Windows.Media.DrawingVisual]::new()
        $draw=$sheet.RenderOpen()
        foreach ($i in 1..5) {
            $prefs.GetProperty('Language',40).SetValue($null,[Enum]::ToObject($language,$i))
            $prefs.GetProperty('LargeText',40).SetValue($null,$large)
            $asm.GetType('Your_Maid.L10n').GetMethod('Refresh',40).Invoke($null,$null)
            foreach ($sample in $plan,$full) {
                $win=[Activator]::CreateInstance($type,$true)
                $type.GetMethod('Render',38).Invoke($win,@($sample))
                $content=$win.Content
                $content.Measure([Windows.Size]::new(460,540))
                $content.Arrange([Windows.Rect]::new(0,0,460,540))
                $content.UpdateLayout()
                $shot=[Windows.Media.Imaging.RenderTargetBitmap]::new(460,540,96,96,[Windows.Media.PixelFormats]::Pbgra32)
                $shot.Render($content)
                $bounds=[Windows.Rect]::new(($i-1)*464,([int]($sample -eq $full))*544,460,540)
                $draw.DrawRectangle($win.Background,$null,$bounds)
                $draw.DrawImage($shot,$bounds)
                if ($win.FindName('Notes').Text -cne @($index.notes.zh,$index.notes.en,$index.notes.ja,$index.notes.es,$index.notes.fr)[$i-1]) { throw 'Notes mismatch' }
                foreach ($name in 'ActionButton','Dismiss') {
                    $button=$win.FindName($name)
                    if (!$button.Content -or $button.ActualWidth -lt 150 -or $button.ActualHeight -lt 32) { throw "Missing $name" }
                    $label=$button.Template.FindName('Caption',$button)
                    if (!$label -or $label.Text -cne $button.Content -or $label.TextWrapping -ne 'Wrap' -or
                        $label.ActualWidth -gt $button.ActualWidth - 19 -or $label.ActualHeight -gt $button.ActualHeight - 21) {
                        throw "Clipped $name in language $i (large=$large)"
                    }
                }
                $win.Close()
            }
        }
        $draw.Close()
        $sheetImage=[Windows.Media.Imaging.RenderTargetBitmap]::new(1450,680,60,60,[Windows.Media.PixelFormats]::Pbgra32)
        $sheetImage.Render($sheet)
        $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
        $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($sheetImage))
        $output=[IO.File]::Create("$PSScriptRoot\..\obj\UpdateUI-$large.png")
        try { $encoder.Save($output) } finally { $output.Dispose() }
    }
    Write-Host 'PASS 20 update window layouts'
} finally {
    $client.Dispose()
    if ((Split-Path $dir -Parent) -eq $env:TEMP.TrimEnd('\') -and (Split-Path $dir -Leaf) -match '^[a-f0-9-]{36}$') {
        Remove-Item -LiteralPath $dir -Recurse -Force
    }
}
