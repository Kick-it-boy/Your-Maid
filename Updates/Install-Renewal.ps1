# Run in Windows PowerShell as the release owner, after publishing a stable release.
$ErrorActionPreference='Stop'
$dir=Join-Path $env:LOCALAPPDATA 'Your-Maid-Release'
$name='Your-Maid-Renew-Stable-Index'
$user=[Security.Principal.WindowsIdentity]::GetCurrent().Name
$shell="$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
$null=New-Item -ItemType Directory -Force -Path $dir
if (!(Test-Path "$dir\approved.signed")) {
    Copy-Item -LiteralPath "$PSScriptRoot\..\dist\updates\latest.signed" -Destination "$dir\approved.signed"
}
foreach ($file in 'UpdatePublic.xml','Renew-Index.ps1') {
    Copy-Item -LiteralPath "$PSScriptRoot\$file" -Destination $dir -Force
}
& $shell -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File "$dir\Renew-Index.ps1"
if ($LASTEXITCODE) { throw 'Preflight failed' }
$action=New-ScheduledTaskAction -Execute $shell -Argument ('-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File "'+$dir+'\Renew-Index.ps1" -Apply') -WorkingDirectory $dir
$principal=New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
$triggers=@((New-ScheduledTaskTrigger -Daily -At '12:00'),(New-ScheduledTaskTrigger -AtLogOn -User $user))
$settings=New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 10) -RestartCount 3 -RestartInterval (New-TimeSpan -Hours 2)
Register-ScheduledTask -TaskName $name -Action $action -Principal $principal -Trigger $triggers -Settings $settings -Description 'Renew only the approved Your-Maid stable index within 10 days of expiry.' -Force
Start-ScheduledTask -TaskName $name
