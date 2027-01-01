param([switch]$Test,[switch]$WindowTest,[switch]$Preview,[switch]$GlassPreview,[switch]$LensPreview)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    . .\refs.ps1
    New-Item -ItemType Directory -Path '.\bin' -Force | Out-Null
    $flags = $refs + @('/utf8output','/warnaserror+','/win32manifest:app.manifest','/win32icon:art\G1.ico')
    $theme = @('src\SystemTheme.cs','src\Accent.cs','src\ThemeIcon.cs','src\ShellIcons.cs','src\GlassMotion.cs')
    # Pack only the static markup. No external tools or executable packers.
    $markup = [IO.File]::ReadAllBytes((Resolve-Path 'src\Panel.xaml').Path)
    $raw = [IO.File]::Create((Join-Path $PSScriptRoot 'bin\Panel.xaml.gz'))
    try {
        $zip = [IO.Compression.GZipStream]::new($raw, [IO.Compression.CompressionMode]::Compress)
        try { $zip.Write($markup, 0, $markup.Length) } finally { $zip.Dispose() }
    } finally { $raw.Dispose() }
    $ui = $flags + @('/resource:bin\Panel.xaml.gz,Panel.xaml.gz')
    & $csc @ui /target:winexe /out:bin\XClip.exe src\*.cs
    if ($LASTEXITCODE -ne 0) {throw 'App compilation failed'}
    & $csc @flags /target:winexe /out:bin\Setup.exe /resource:bin\XClip.exe,XClip.exe @theme installer\Setup.cs
    if ($LASTEXITCODE -ne 0) {throw 'Installer compilation failed'}
    if ($Test) {
        # Test the real event protocol between two non-elevated processes. The
        # fixture has no keyboard hook and never starts a program with runas.
        $assist=Get-Content -Raw -Encoding UTF8 src\WinVAssist.cs
        if(!$assist.Contains('Process.Start(info)') -or !$assist.Contains('|| !Elevated)')){throw 'Assist fixture seam changed'}
        $assist=$assist.Replace('Process.Start(info)','AssistTests.Start(info)').Replace('|| !Elevated)',' )')
        if($assist.Contains('Process.Start(')){throw 'Unexpected process launcher in test copy'}
        Set-Content -Path bin\AssistFixture.cs -Value $assist -Encoding UTF8
        & $csc @flags /out:bin\AssistTests.exe bin\AssistFixture.cs tests\AssistTests.cs
        if ($LASTEXITCODE -ne 0) {throw 'Assist tests failed to compile'}
        & .\bin\AssistTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Assist tests failed'}
        & $csc @flags /out:bin\ThemeTests.exe src\Platform.cs src\SystemTheme.cs tests\ThemeTests.cs
        if ($LASTEXITCODE -ne 0) {throw 'Theme test compilation failed'}
        & .\bin\ThemeTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Theme tests failed'}
        & $csc @ui /main:XClip.Panel /out:bin\AccentTests.exe src\*.cs tests\AccentTests.cs
        if ($LASTEXITCODE -ne 0) {throw 'Accent tests failed to compile'}
        & .\bin\AccentTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Accent tests failed'}
        & $csc @flags /out:bin\StoreTests.exe src\HistoryStore.cs tests\StoreTests.cs
        if ($LASTEXITCODE -ne 0) {throw 'Store test compilation failed'}
        & .\bin\StoreTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Store tests failed'}
        & $csc @flags /out:bin\BridgeTests.exe src\ClipboardBridge.cs tests\BridgeTests.cs
        if ($LASTEXITCODE -ne 0) {throw 'Codec test compilation failed'}
        & .\bin\BridgeTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Codec tests failed'}
        & $csc @ui /main:XClip.Panel /out:bin\AppTests.exe src\*.cs tests\AppTests.cs tests\TextChecks.cs
        if ($LASTEXITCODE -ne 0) {throw 'Application test compilation failed'}
        & .\bin\AppTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Application tests failed'}
        & $csc @ui /main:XClip.Panel /out:bin\SearchTests.exe src\*.cs tests\SearchTests.cs
        if ($LASTEXITCODE -ne 0) {throw 'Search and pin tests failed to compile'}
        & .\bin\SearchTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Search and pin tests failed'}
        & $csc @ui /main:XClip.Panel /out:bin\PictureTests.exe src\*.cs tests\PictureTests.cs tests\TextChecks.cs
        if ($LASTEXITCODE -ne 0) {throw 'Picture test compilation failed'}
        & .\bin\PictureTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Picture tests failed'}
        & $csc @ui /main:XClip.Panel /out:bin\TypographyTests.exe src\*.cs tests\TypographyTests.cs tests\TextChecks.cs
        if ($LASTEXITCODE -ne 0) {throw 'Typography test compilation failed'}
        & .\bin\TypographyTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Typography tests failed'}
        & $csc @ui /main:XClip.Panel /out:bin\NavigationTests.exe src\*.cs tests\NavigationTests.cs
        if ($LASTEXITCODE -ne 0) {throw 'Navigation test compilation failed'}
        & .\bin\NavigationTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Navigation tests failed'}
        & $csc @flags /out:bin\RowTests.exe src\ClipboardBridge.cs src\HistoryStore.cs src\ClipRow.cs src\SearchText.cs src\Strings.cs tests\RowTests.cs
        if ($LASTEXITCODE -ne 0) {throw 'Thumbnail test compilation failed'}
        & .\bin\RowTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Thumbnail tests failed'}
        # Replace clipboard entry points with a test dictionary. Fail closed on source drift.
        $bridgeSource=Get-Content -Encoding UTF8 src\ClipboardBridge.cs -Raw
        $start=$bridgeSource.IndexOf('[DllImport("user32.dll")')
        $end=$bridgeSource.IndexOf('[DllImport("kernel32.dll")]')
        if($start -lt 1 -or $end -le $start){throw 'Clipboard test seam changed'}
        $fake=$bridgeSource.Substring(0,$start)+(Get-Content -Encoding UTF8 tests\MockClipboard.part -Raw)+$bridgeSource.Substring($end)
        if($fake.Contains('user32.dll')){throw 'Clipboard mocks missing'}
        $fake | Set-Content -Encoding UTF8 bin\FakeBridge.cs
        & $csc @flags /out:bin\FakeBridge.exe bin\FakeBridge.cs src\HistoryStore.cs
        if ($LASTEXITCODE -ne 0) {throw 'Mock clipboard test compilation failed'}
        & .\bin\FakeBridge.exe
        if ($LASTEXITCODE -ne 0) {throw 'Mock clipboard tests failed'}
        & $csc @flags /main:SetupViewTests /out:bin\SetupViewTests.exe @theme installer\Setup.cs tests\SetupViewTests.cs tests\TextChecks.cs
        if ($LASTEXITCODE -ne 0) {throw 'Setup view test compilation failed'}
        & .\bin\SetupViewTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Setup view tests failed'}
        # Install to a disposable directory with an in-memory registry.
        $sim=(Get-Content -Encoding UTF8 installer\Setup.cs -Raw).Replace('XClip.Desktop.1','XClip.TestOnly.2C0FE0AB').Replace('RegistryKey registration','MemoryRegistryKey registration').Replace('Registry.CurrentUser','MemoryRegistry.CurrentUser').Replace('Environment.GetFolderPath','LocalFolders.GetFolderPath')
        if($sim.Contains('Environment.GetFolderPath') -or $sim -match '(?<!Memory)Registry\.CurrentUser'){throw 'Registry mocks missing'}
        $sim | Set-Content -Encoding UTF8 bin\SimulatedSetup.cs
        & $csc @flags /main:Simulation /out:bin\Simulation.exe /resource:bin\XClip.exe,XClip.exe @theme bin\SimulatedSetup.cs tests\Simulation.cs tests\ShortcutTests.cs
        if ($LASTEXITCODE -ne 0) {throw 'Setup test compilation failed'}
        Push-Location bin
        try {
            & .\Simulation.exe
            if ($LASTEXITCODE -ne 0) {throw 'Setup tests failed'}
        } finally {Pop-Location}
    }
    if ($Preview -or $GlassPreview -or $LensPreview) {
        & $csc @ui /define:RENDER_PREVIEW /main:XClip.Panel /out:bin\NavigationPreview.exe src\*.cs art\NavigationPreview.cs art\PicturePreview.cs art\ThemePreview.cs art\GlassPreview.cs art\Gif.cs
        if ($LASTEXITCODE -ne 0) {throw 'Preview compilation failed'}
        if ($LensPreview) { & .\bin\NavigationPreview.exe --lens-only }
        elseif ($GlassPreview) { & .\bin\NavigationPreview.exe --glass-only }
        else { & .\bin\NavigationPreview.exe }
        if ($LASTEXITCODE -ne 0) {throw 'Preview export failed'}
    }
    if ($WindowTest) {
        & $csc @ui /main:XClip.Panel /out:bin\WindowTests.exe src\*.cs tests\WindowTests.cs tests\GlassTests.cs tests\TextChecks.cs
        if ($LASTEXITCODE -ne 0) {throw 'Window test compilation failed'}
        & .\bin\WindowTests.exe
        if ($LASTEXITCODE -ne 0) {throw 'Window tests failed'}
    }
    Get-Item .\bin\XClip.exe,.\bin\Setup.exe | Select-Object Name,Length
} finally { Pop-Location }
