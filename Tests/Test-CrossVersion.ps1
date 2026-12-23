# Isolated WPF integration test. No production key, public feed, or installed application is used.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$work=Join-Path "$root\obj" ('cross-version-'+[guid]::NewGuid().ToString('N'))
$src="$work\src"
$live="$work\live"
$utf8=[Text.UTF8Encoding]::new($false)
$vs=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products '*' -requires Microsoft.Component.MSBuild Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$crt=Get-Item "$vs\VC\Redist\MSVC\14.*\x64\Microsoft.VC143.CRT" | Sort-Object { [version]$_.Parent.Parent.Name } -Descending | Select-Object -First 1
$rsa=[Security.Cryptography.RSACryptoServiceProvider]::new(3072)
$rsa.PersistKeyInCsp=$false
function New-TestSigner {
    $csp=[Security.Cryptography.CspParameters]::new(24)
    $csp.Flags=[Security.Cryptography.CspProviderFlags]::CreateEphemeralKey
    return [Security.Cryptography.RSACryptoServiceProvider]::new(3072,$csp)
}
$nextKey=New-TestSigner
$catalog1=New-TestSigner
$catalog2=New-TestSigner
function Write-Text($path,$value) { [IO.File]::WriteAllText($path,$value,$utf8) }
function Edit-Fixture($name,$before,$after) {
    $p="$src\$name"
    $s=[IO.File]::ReadAllText($p)
    if (!$s.Contains($before)) { throw "Test hook missing: $name" }
    Write-Text $p ($s.Replace($before,$after))
}
function Get-Digest($path) { (Get-FileHash -LiteralPath $path).Hash.ToLowerInvariant() }
function Wait-File($name) {
    for ($i=0;$i -lt 240;$i++) {
        if (Test-Path "$live\$name") { return }
        if (Test-Path "$live\error") { throw [IO.File]::ReadAllText("$live\error") }
        Start-Sleep -Milliseconds 250
    }
    throw "Timeout waiting for $name"
}
function Invoke-Pet {
    $info=[Diagnostics.ProcessStartInfo]::new("$live\Your-Maid.exe")
    $info.UseShellExecute=$false
    $info.WorkingDirectory=$live
    $p=[Diagnostics.Process]::Start($info)
    if (!$p.WaitForExit(35000) -or $p.ExitCode) { throw "Old app handoff failed: $($p.ExitCode)" }
}
Push-Location $root
try {
    $null=New-Item -ItemType Directory -Path $src,$live
    Copy-Item *.cs,*.xaml,*.csproj,App.config,Assets,Skills,Updates,Mcp,Search -Destination $src -Recurse
    $null=New-Item -ItemType Directory "$src\Runtime\llama"
    Copy-Item Runtime\llama\*.exe,Runtime\llama\LICENSE-*,Runtime\llama\VERSION.txt "$src\Runtime\llama"
    Write-Text "$src\Updates\UpdatePublic.xml" ($rsa.ToXmlString($false))
    Write-Text "$src\Updates\UpdatePublic.v2.xml" ($nextKey.ToXmlString($false))
    Write-Text "$src\Skills\LibraryPublic.xml" ($catalog1.ToXmlString($false))
    Write-Text "$src\Skills\LibraryPublic.v2.xml" ($catalog2.ToXmlString($false))
    foreach ($name in 'Preferences.cs','Updates\Updater.cs') {
        Edit-Fixture $name 'Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)' 'AppDomain.CurrentDomain.BaseDirectory'
    }
    Edit-Fixture 'Updates\Updater.cs' 'MessageBox.Show(text,"Your-Maid",MessageBoxButtons.OK,MessageBoxIcon.Warning);' 'File.WriteAllText(Path.Combine(Root,"notice"),text);'
    Edit-Fixture 'Updates\Updater.cs' 'tx.Install(args[2]);' 'tx.Install(args[2]); if (File.Exists("interrupt")) Environment.Exit(71);'
    # Replace only transport. The production checker, UI action, handoff and startup confirmation run unchanged.
    $feed=@'
        private sealed class LocalFeed : HttpMessageHandler {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken token) {
                string key=req.RequestUri.AbsolutePath.TrimStart('/');
                File.AppendAllText("requests.txt",key+Environment.NewLine);
                var bytes=File.ReadAllBytes(Path.Combine("feed",key));
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK){Content=new ByteArrayContent(bytes)});
            }
        }
        private static readonly HttpClient R2 = new HttpClient(new LocalFeed()) {
            BaseAddress=new Uri("https://example.invalid/")
        };
'@
    $file="$src\Updates\UpdateService.cs"
    $text=[IO.File]::ReadAllText($file)
    $a=$text.IndexOf('private static readonly HttpClient R2')
    $b=$text.IndexOf('internal UpdateService()')
    Write-Text $file ($text.Substring(0,$a)+$feed+[Environment]::NewLine+$text.Substring($b))
    $driver=@'
            window.Opacity=0;
            window.ContentRendered += async (s,e) => {
                try {
                    if (BuildVersion.Number=="0.3.7" || System.IO.File.Exists("recovering")) {
                        await System.Threading.Tasks.Task.Delay(2400);
                        System.IO.File.WriteAllText("boot-"+BuildVersion.Number,"rendered");
                        app.Shutdown();
                        return;
                    }
                    // The first offer must come from the real timer. Retry explicitly after recovery.
                    if (!System.IO.File.Exists("interrupt")) Updates.UpdateWindow.Open(null);
                    for (int i=0;i<100;i++) {
                        await System.Threading.Tasks.Task.Delay(100);
                        foreach(Window item in app.Windows) {
                            var update=item as Updates.UpdateWindow;
                            if (update==null || !update.IsVisible) continue;
                            var button=(Button)update.FindName("ActionButton");
                            if (!button.IsVisible || !button.Content.Equals(L10n.Get("UpdateNow"))) throw new Exception("No update action");
                            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            await System.Threading.Tasks.Task.Delay(20000);
                            throw new Exception("Restart timeout: "+((TextBlock)update.FindName("Status")).Text);
                        }
                    }
                    throw new Exception("No offer");
                } catch(Exception ex) { System.IO.File.WriteAllText("error",ex.ToString()); app.Shutdown(1); }
            };
            app.Run(window);
'@
    Edit-Fixture 'PetWindow.cs' 'app.Run(window);' $driver
    Edit-Fixture 'Updates\UpdateWindow.xaml.cs' 'InitializeComponent();' 'InitializeComponent(); Opacity=0; ShowInTaskbar=false;'
    Edit-Fixture 'Updates\UpdateWindow.xaml.cs' 'TimeSpan.FromSeconds(45)' 'TimeSpan.FromMilliseconds(750)'
    $model=Get-Digest 'Models\Qwen3.5-4B-Q4_K_M.gguf'
    $versionSource=[IO.File]::ReadAllText("$root\VersionInfo.cs")
    foreach ($ver in '0.3.6','0.3.7') {
        Write-Text "$src\VersionInfo.cs" ($versionSource -replace 'Number = "[0-9.]+"',("Number = ""$ver"""))
        $pkg="$work\$ver\Package"
        & "$vs\MSBuild\Current\Bin\MSBuild.exe" "$src\Your-Maid.csproj" /restore /p:Configuration=Release "/p:OutDir=$pkg\" /p:NuGetAudit=false /v:quiet /nologo
        if ($LASTEXITCODE) { throw "Build failed: $ver" }
        & powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File Installer\New-Manifest.ps1 -CrtDir $crt.FullName -Version $ver -ModelHash $model -PackagePath $pkg
        if ($LASTEXITCODE) { throw "Manifest failed: $ver" }
    }
    $old="$work\0.3.6\Package\update-manifest.json"
    $new="$work\0.3.7\Package\update-manifest.json"
    $sources=[IO.File]::ReadAllText("$work\0.3.6\update-sources.json")|ConvertFrom-Json
    $target=[IO.File]::ReadAllText("$work\0.3.7\update-sources.json")|ConvertFrom-Json
    $base=@{}
    foreach ($file in ([IO.File]::ReadAllText($old)|ConvertFrom-Json).files) {
        $base[$file.path]=$file.sha256
        $dest="$live\$($file.path)"
        $null=New-Item -Type Directory -Force -Path (Split-Path $dest -Parent)
        Copy-Item -LiteralPath $sources.($file.path) -Destination $dest
    }
    Copy-Item $old $live
    $feedRoot="$live\feed\updates\v2"
    $objectRoot="$live\feed\updates\v1\objects"
    $null=New-Item -Type Directory -Path "$objectRoot","$feedRoot\releases\0.3.7"
    Copy-Item $new "$feedRoot\releases\0.3.7\manifest.json"
    $bytes=0L
    foreach ($file in ([IO.File]::ReadAllText($new)|ConvertFrom-Json).files) {
        if ($file.sha256 -eq $base[$file.path]) { continue }
        Copy-Item -LiteralPath $target.($file.path) -Destination "$objectRoot\$($file.sha256)"
        $bytes+=$file.size
    }
    $index=@{schema=1;platform='win-x64';channel='stable';product='Your-Maid';version='0.3.7';minimumUpdaterVersion='1.0.0';expiresUtc='2099-01-01T00:00:00Z';manifestSha256=(Get-Digest $new);notes=([IO.File]::ReadAllText("$root\Updates\notes.json")|ConvertFrom-Json)}
    $payload=$utf8.GetBytes('Your-Maid/stable/v1'+[char]10+($index|ConvertTo-Json -Depth 5 -Compress))
    & "$PSScriptRoot\Test-KeyRotation.ps1" -Fixture "$work\0.3.7\Package\Your-Maid.exe" -Keys @($rsa,$nextKey,$catalog1,$catalog2) -Payload $payload
    [IO.File]::WriteAllBytes("$feedRoot\latest.signed",([byte[]]($rsa.SignData($payload,'SHA256')+$payload)))
    $modelPath="$live\Models\Qwen3.5-4B-Q4_K_M.gguf"
    $stamp=(Get-Item $modelPath).LastWriteTimeUtc
    Write-Text "$live\interrupt" '1'
    Invoke-Pet
    Wait-File '.maid-pending'
    Write-Host 'PASS automatic offer via WPF timer'
    Start-Sleep -Milliseconds 1800
    if ((Get-Item "$live\Your-Maid.exe").VersionInfo.ProductVersion -ne '0.3.7') { throw 'Did not switch executable' }
    Write-Text "$live\recovering" '1'
    Invoke-Pet
    Wait-File 'boot-0.3.6'
    Start-Sleep -Milliseconds 800
    if ((Get-Digest "$live\update-manifest.json") -ne (Get-Digest $old) -or (Test-Path "$live\.maid-pending")) { throw 'Automatic recovery failed' }
    Write-Host 'PASS real WPF startup recovery 0.3.7 -> 0.3.6'
    Remove-Item -LiteralPath "$live\interrupt","$live\recovering"
    # Exercise a signer change after rollback, while reusing the same authenticated objects.
    [IO.File]::WriteAllBytes("$feedRoot\latest.signed",([byte[]]($nextKey.SignData($payload,'SHA256')+$payload)))
    Invoke-Pet
    Wait-File 'boot-0.3.7'
    Start-Sleep -Milliseconds 1000
    if ((Get-Digest "$live\update-manifest.json") -ne (Get-Digest $new) -or (Test-Path "$live\.maid-pending") -or
        (Get-Digest "$live\Your-Maid.exe") -ne (Get-Digest "$work\0.3.7\Package\Your-Maid.exe")) { throw 'Commit failed' }
    if ((Get-Item $modelPath).LastWriteTimeUtc -ne $stamp -or (Get-Digest $modelPath) -ne $model -or
        (Select-String -Path "$live\requests.txt" -Pattern $model)) { throw 'Model touched' }
    Get-Content "$live\requests.txt"
    if (@(Select-String -Path "$live\requests.txt" -Pattern '/objects/').Count -ne 1) { throw 'Unexpected retry download' }
    Write-Host "PASS real WPF upgrade 0.3.6 -> 0.3.7. Changed bytes $bytes. Model unchanged."
    $passed=$true
} finally {
    Pop-Location
    $rsa.Dispose()
    $nextKey.Dispose()
    $catalog1.Dispose()
    $catalog2.Dispose()
    $resolved=(Resolve-Path -LiteralPath $work).Path
    if ($passed -and (Split-Path $resolved -Parent) -eq "$root\obj" -and (Split-Path $resolved -Leaf) -match '^cross-version-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    } else { Write-Host "Test folder: $work" }
}
