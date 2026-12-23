# Windows PowerShell 5.1. Uses disposable test credentials and an isolated installation.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$vs=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
$csc="$vs\MSBuild\Current\Bin\Roslyn\csc.exe"
$work=Join-Path "$root\obj" ('update-test-'+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Path $work
$utf8=[Text.UTF8Encoding]::new($false)
$rsa=[Security.Cryptography.RSACryptoServiceProvider]::new(3072)
$rsa.PersistKeyInCsp=$false
function Write-JsonFile($path,$obj) {
    [IO.File]::WriteAllText($path,($obj | ConvertTo-Json -Depth 6 -Compress),$utf8)
}
function Get-Digest($path) { (Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant() }
function New-Entry($source,$path,$kind) {
    @{path=$path;component=$kind;size=(Get-Item $source).Length;sha256=(Get-Digest $source)}
}
function Build-Fixture($version,$path) {
    $code=@'
using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
[assembly:System.Reflection.AssemblyInformationalVersion("VERSION")]
class Fixture {
    static int Main(string[] args) {
        if (args.Length==0) { File.WriteAllText("restored","VERSION"); return 0; }
        if (args[0]=="--update-start") {
            if (File.Exists("fail-start")) return 8;
            using(var ready=EventWaitHandle.OpenExisting("YourMaid.Started."+args[1])) ready.Set();
            File.WriteAllText("started","VERSION");
            Thread.Sleep(1800);
            return 0;
        }
        string id=Guid.NewGuid().ToString("N");
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,"YourMaid.Prepared."+id))
        using(var child=Process.Start("Your-Maid.Updater.exe",Process.GetCurrentProcess().Id+" "+id+" "+args[0]+" 1")) {
            File.WriteAllText("pid",child.Id.ToString());
            return ready.WaitOne(10000)?0:9;
        }
    }
}
'@
    [IO.File]::WriteAllText("$work\Fixture.cs",$code.Replace('VERSION',$version),$utf8)
    & $csc /nologo /target:winexe "/out:$path" "$work\Fixture.cs"
    if ($LASTEXITCODE) { throw 'Fixture compile failed' }
}
try {
    $current=(Get-Item "$root\bin\Release\Your-Maid.exe").VersionInfo.ProductVersion
    $next=([version]$current).Major.ToString()+'.'+([version]$current).Minor+'.'+(([version]$current).Build+1)
    Build-Fixture $current "$work\old.exe"
    Build-Fixture $next "$work\new.exe"
    [IO.File]::WriteAllText("$work\key.xml",$rsa.ToXmlString($false),$utf8)
    # Only redirect profile I/O and modal error notifications in the isolated build.
    $source=[IO.File]::ReadAllText("$root\Updates\Updater.cs").Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','Root').Replace('MessageBox.Show(text,"Your-Maid",MessageBoxButtons.OK,MessageBoxIcon.Warning);','File.WriteAllText(Path.Combine(Root,"notice"),text);')
    $source=$source.Replace('change.Apply();','change.Apply(); if (File.Exists("cut-first")) Environment.Exit(71);').Replace('tx.Install(args[2]);','tx.Install(args[2]); if (File.Exists("cut-last")) Environment.Exit(72);')
    $source=$source.Replace('changes[i].Undo();','changes[i].Undo(); if (File.Exists("cut-undo")) Environment.Exit(73);')
    [IO.File]::WriteAllText("$work\Updater.cs",$source,$utf8)
    & $csc /nologo /target:winexe /define:UPDATER "/resource:$work\key.xml,UpdatePublic.xml" "/out:$work\Your-Maid.Updater.exe" "$root\VersionInfo.cs" "$root\Updates\UpdateManifest.cs" "$root\Updates\UpdateManager.cs" "$root\Updates\TrustedSigners.cs" "$root\Updates\SignedRelease.cs" "$root\Updates\Recovery.cs" "$work\Updater.cs"
    if ($LASTEXITCODE) { throw 'Updater compile failed' }
    foreach ($case in 'runtime-corrupt','model-missing','success','fail-start','locked','tampered','bad-object','expired','cut-first','cut-last') {
        $dir="$work\$case"
        $null=New-Item -ItemType Directory -Path $dir
        Copy-Item "$work\old.exe" "$dir\Your-Maid.exe"
        Copy-Item "$work\Your-Maid.Updater.exe" $dir
        foreach ($name in 'obsolete.dll','replace.dll','user.txt','common','new.dll') {
            [IO.File]::WriteAllText("$dir\$name",$name,$utf8)
        }
        $common=@((New-Entry "$dir\common" 'Models/test.gguf' model),(New-Entry "$dir\common" 'Runtime/llama/llama-server.exe' runtime))
        foreach ($entry in $common) {
            $dest=Join-Path $dir $entry.path
            $null=New-Item -ItemType Directory -Path (Split-Path $dest -Parent) -Force
            if ($case -eq 'model-missing' -and $entry.component -eq 'model') { continue }
            Copy-Item "$dir\common" $dest
            if ($case -eq 'runtime-corrupt' -and $entry.component -eq 'runtime') { [IO.File]::WriteAllText($dest,'broken',$utf8) }
        }
        $doc=@{schema=1;platform='win-x64';channel='stable';product='Your-Maid';version=$current
            files=@((New-Entry "$work\old.exe" 'Your-Maid.exe' app),(New-Entry "$dir\obsolete.dll" obsolete.dll app),(New-Entry "$dir\replace.dll" replace.dll app))+$common}
        Write-JsonFile "$dir\update-manifest.json" $doc
        $before=Get-Digest "$dir\update-manifest.json"
        $doc.version=$next
        $doc.files=@((New-Entry "$work\new.exe" 'Your-Maid.exe' app),(New-Entry "$dir\new.dll" added.dll app),(New-Entry "$dir\new.dll" replace.dll app))+$common
        Write-JsonFile "$dir\target.json" $doc
        $hash=Get-Digest "$dir\target.json"
        $cache="$dir\Your-Maid\Updates\$hash"
        $null=New-Item -ItemType Directory -Path $cache -Force
        Copy-Item "$dir\target.json" "$cache\manifest.json"
        Copy-Item "$work\new.exe" "$cache\$($doc.files[0].sha256)"
        Copy-Item "$dir\new.dll" "$cache\$($doc.files[1].sha256)"
        $index=@{schema=1;platform='win-x64';channel='stable';product='Your-Maid';version=$next
            minimumUpdaterVersion='1.0.0';expiresUtc='2099-01-01T00:00:00Z';manifestSha256=$hash
            notes=@{zh='zh';en='en';ja='ja';es='es';fr='fr'}}
        if ($case -eq 'expired') { $index.expiresUtc='2000-01-01T00:00:00Z' }
        $payload=$utf8.GetBytes('Your-Maid/stable/v1'+[char]10+($index|ConvertTo-Json -Depth 5 -Compress))
        [byte[]]$signed=$rsa.SignData($payload,'SHA256')+$payload
        if ($case -eq 'tampered') { $signed[0]=$signed[0] -bxor 1 }
        [IO.File]::WriteAllBytes("$cache\latest.signed",$signed)
        if ($case -eq 'bad-object') { [IO.File]::AppendAllText("$cache\$($doc.files[1].sha256)",'!') }
        if ($case -eq 'fail-start') { [IO.File]::WriteAllText("$dir\fail-start",'1') }
        $lock=$null
        if ($case -like 'cut-*') { [IO.File]::WriteAllText("$dir\$case",'1') }
        try {
            if ($case -eq 'locked') { $lock=[IO.File]::OpenRead("$dir\replace.dll") }
            $start=[Diagnostics.ProcessStartInfo]::new("$dir\Your-Maid.exe",$hash)
            $start.UseShellExecute=$false
            $start.WorkingDirectory=$dir
            $parent=[Diagnostics.Process]::Start($start)
            if (!$parent.WaitForExit(15000) -or $parent.ExitCode) { throw "Parent handoff failed: $case" }
            $helper=Get-Process -Id ([int][IO.File]::ReadAllText("$dir\pid")) -ErrorAction SilentlyContinue
            if ($helper -and !$helper.WaitForExit(20000)) { throw "Helper timeout: $case" }
            if ($case -like 'cut-*') {
                if (!(Test-Path "$dir\.maid-pending") -or (Get-Digest "$dir\Your-Maid.exe") -ne (Get-Digest "$work\new.exe")) { throw 'Crash not injected' }
                $start.Arguments='recover'
                if ($case -eq 'cut-first') {
                    $journal=(Get-Item "$dir\.maid-rollback-*\backup.tsv").FullName
                    $original=[IO.File]::ReadAllBytes($journal)
                    [IO.File]::AppendAllText($journal,'!')
                    $reject=[Diagnostics.Process]::Start($start)
                    if (!$reject.WaitForExit(15000) -or $reject.ExitCode) { throw 'Recovery handoff failed' }
                    $child=Get-Process -Id ([int][IO.File]::ReadAllText("$dir\pid")) -ErrorAction SilentlyContinue
                    if ($child -and !$child.WaitForExit(20000)) { throw 'Recovery check timeout' }
                    if (!(Test-Path "$dir\.maid-pending") -or !(Test-Path $journal) -or (Test-Path "$dir\restored") -or
                        (Get-Digest "$dir\Your-Maid.exe") -ne (Get-Digest "$work\new.exe") -or
                        (Get-Content "$dir\notice" -Raw) -notlike 'Recovery failed*') { throw 'Damaged journal accepted' }
                    [IO.File]::WriteAllBytes($journal,$original)
                    Write-Host 'PASS damaged journal refusal and retention'
                }
                if ($case -eq 'cut-last') {
                    [IO.File]::WriteAllText("$dir\cut-undo",'1')
                    $first=[Diagnostics.Process]::Start($start)
                    if (!$first.WaitForExit(15000) -or $first.ExitCode) { throw 'First recovery handoff failed' }
                    $child=Get-Process -Id ([int][IO.File]::ReadAllText("$dir\pid")) -ErrorAction SilentlyContinue
                    if ($child -and !$child.WaitForExit(20000)) { throw 'First recovery timeout' }
                    if (!(Test-Path "$dir\.maid-pending") -or (Get-Digest "$dir\update-manifest.json") -ne $before) { throw 'Expected interrupted recovery' }
                    Remove-Item -LiteralPath "$dir\cut-undo"
                }
                $recovery=[Diagnostics.Process]::Start($start)
                if (!$recovery.WaitForExit(15000) -or $recovery.ExitCode) { throw 'Recovery handoff failed' }
                $helper=Get-Process -Id ([int][IO.File]::ReadAllText("$dir\pid")) -ErrorAction SilentlyContinue
                if ($helper -and !$helper.WaitForExit(20000)) { throw 'Recovery timeout' }
            }
        } finally { if ($lock) { $lock.Dispose() } }
        Start-Sleep -Milliseconds 1100
        if ((Get-Content "$dir\user.txt") -ne 'user.txt') { throw 'Unmanaged file changed' }
        if ($case -in 'runtime-corrupt','model-missing') {
            if ((Get-Content "$dir\notice") -notlike 'Local files*' -or (Test-Path "$dir\started")) { throw 'Damaged installation accepted' }
        }
        if ($case -eq 'success') {
            if (Test-Path $cache) { throw 'Staged objects not cleared' }
            if ((Get-Content "$dir\started") -ne $next -or (Get-Digest "$dir\update-manifest.json") -ne $hash -or
                (Test-Path "$dir\obsolete.dll") -or (Get-Content "$dir\added.dll") -ne 'new.dll' -or
                (Get-Content "$dir\replace.dll") -ne 'new.dll') { throw 'Commit failed' }
        } else {
            if (!(Test-Path $cache)) { throw 'Retry cache missing' }
            if ((Get-Content "$dir\restored") -ne $current -or (Get-Digest "$dir\update-manifest.json") -ne $before -or
                (Get-Digest "$dir\Your-Maid.exe") -ne (Get-Digest "$work\old.exe") -or
                (Get-Content "$dir\obsolete.dll") -ne 'obsolete.dll' -or (Test-Path "$dir\added.dll") -or
                (Get-Content "$dir\replace.dll") -ne 'replace.dll') { throw "Rollback failed: $case" }
        }
        if ((Test-Path "$dir\.maid-rollback-*") -or (Test-Path "$dir\.maid-pending")) { throw 'Backup not cleared' }
        Write-Host "PASS $case"
    }
} finally {
    $rsa.Dispose()
    $resolved=(Resolve-Path -LiteralPath $work).Path
    if ((Split-Path $resolved -Parent) -eq "$root\obj" -and (Split-Path $resolved -Leaf) -match '^update-test-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
