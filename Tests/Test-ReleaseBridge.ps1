# One Windows PowerShell process per released baseline. Never writes to an installed application.
param([Parameter(Mandatory)][ValidateSet('0.3.4','0.3.5')][string]$From,[switch]$Public)
Set-Location "$PSScriptRoot\.."
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Net.Http
$old=(Resolve-Path ("obj/ReleaseBase"+$From.Replace(".",""))).Path
$asm=[Reflection.Assembly]::LoadFrom("$old\Your-Maid.exe")
$svc=$asm.GetType('Your_Maid.Updates.UpdateService',$true)
$http=$svc.GetField("R2",40).GetValue($null)
$base="$old\update-manifest.json"
$pub=$http.GetByteArrayAsync("updates/v1/releases/$From/manifest.json").GetAwaiter().GetResult()
if ([Convert]::ToBase64String($pub) -cne [Convert]::ToBase64String([IO.File]::ReadAllBytes($base))) { throw "Baseline differs from public $From" }
function Field($o,$k){$o.GetType().GetProperty($k,36).GetValue($o)}
$cache=Join-Path $old ("check-"+[guid]::NewGuid())
$client=$svc.GetConstructors(36) | Where-Object {$_.GetParameters().Length -eq 3}
$instance=$client.Invoke(@($http,$base,$cache.ToString()))
$ct=[Threading.CancellationToken]::None
if($public){
 $plan=$svc.GetMethod("Check",36).Invoke($instance,@($ct)).GetAwaiter().GetResult()
} else {
 $dir=(Resolve-Path dist/updates/v1).Path
 $plan=$asm.GetType("Your_Maid.Updates.SignedRelease").GetMethod("Preview",40).Invoke($null,@([IO.File]::ReadAllBytes("$dir\latest.signed"),$pub,[IO.File]::ReadAllBytes("$dir\manifest.json"),[version]"1.0.0",[DateTimeOffset]::UtcNow))
}
$expected=if($From -eq '0.3.5'){2336256}else{2511573}
$stream=$asm.GetManifestResourceStream("Your-Maid.Updater.exe")
try { $mem=[IO.MemoryStream]::new(); $stream.CopyTo($mem); $helper=[Reflection.Assembly]::Load($mem.ToArray()) }finally{$stream.Dispose()}
foreach($bin in $asm,$helper) {
    $verify=$bin.GetType('Your_Maid.Updates.SignedRelease').GetMethod('Verify',40)
    foreach($gen in 'v1','v2') {
        $signed=if($Public){$http.GetByteArrayAsync("updates/$gen/latest.signed").GetAwaiter().GetResult()}else{[IO.File]::ReadAllBytes("$pwd\dist\updates\$gen\latest.signed")}
        $valid=$verify.Invoke($null,@([byte[]]$signed,$false))
        if (($null -ne $valid) -ne ($gen -eq 'v1')) {throw 'Wrong bridge signature generation'}
        if ($gen -eq 'v1' -and $Public) {
            $preview=$bin.GetType('Your_Maid.Updates.SignedRelease').GetMethod('Preview',40)
            $index=[Text.Encoding]::UTF8.GetString($valid)|ConvertFrom-Json
            $expiry=[DateTimeOffset]::Parse($index.expiresUtc)
            if ($index.version -ne '0.3.6' -or $expiry -lt [DateTimeOffset]::Parse('2031-12-23T02:44:01Z')) {throw 'Unexpected bridge lifetime'}
            $target=$http.GetByteArrayAsync('updates/v1/releases/0.3.6/manifest.json').GetAwaiter().GetResult()
            foreach($delta in -1,1) {
                $sim=$preview.Invoke($null,@([byte[]]$signed,$pub,$target,[version]'1.0.0',$expiry.AddSeconds($delta)))
                $want=if($delta -lt 0){'Available'}else{'Expired'}
                if ("$(Field $sim Status)" -ne $want){throw "Wrong status near expiry: expected $want"}
            }
            Write-Host "PASS $From $($bin.GetName().Name) expiry boundary $($index.expiresUtc)"
        }
    }
}
$status=Field $plan Status
$size=Field $plan DownloadBytes
$version=Field (Field $plan Release) Version
Write-Host "$From baseline verified, public=$public status=$status target=$version size=$size"
if("$status" -ne 'Available' -or "$version" -ne '0.3.6' -or (Field $plan ModelChanged) -or $size -ne $expected){throw "Plan mismatch"}
if($public){
 $null=$svc.GetMethod('Stage',36).Invoke($instance,@($plan,$null,$ct)).GetAwaiter().GetResult()
 $files=Get-ChildItem $cache -Recurse -File
 $files | Select-Object Name,Length
 if ($files.Count -ne ((Field $plan Changed).Count+2)){throw 'stage incomplete'}
 Write-Host "PASS public $From incremental download"
}
