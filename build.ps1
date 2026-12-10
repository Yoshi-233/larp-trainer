param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { throw 'The Windows .NET Framework 4.x x64 compiler is required.' }
New-Item -ItemType Directory -Force build | Out-Null
& (Join-Path $PSScriptRoot 'pack-runtime.ps1')
& (Join-Path $PSScriptRoot 'pack-collections.ps1')
$runtime = @('/reference:System.IO.Compression.dll', '/resource:native\legacy-assets.sha256,LarpTrainer.LegacyAssets', '/resource:build\runtime.zip,LarpTrainer.Runtime.zip', 'src\RuntimeSetup.cs', 'build\RuntimeHashes.cs')
$fitness = @('/resource:src\FitnessSave.ps1,LarpTrainer.FitnessSave.ps1','/resource:src\fitness.cjs,LarpTrainer.fitness.cjs','/resource:src\story_collectibles.py,LarpTrainer.story_collectibles.py','/resource:build\garage.zip,LarpTrainer.garage.zip','/resource:build\python-3.13.12-embed-amd64.zip,LarpTrainer.python.zip','src\FitnessSave.cs')
& $csc /nologo /warnaserror+ /codepage:65001 /optimize+ /platform:x64 /target:winexe /out:build\larp-trainer.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll @runtime @fitness src\Ui.cs src\Lab.cs src\Launcher.cs src\Panel.cs src\BetaPanel.cs src\Companion.cs /resource:native\actions.tsv,LarpTrainer.Actions src\Program.cs
if ($LASTEXITCODE) { exit $LASTEXITCODE }
if ($Test) {
    $pythonDir = Join-Path ([IO.Path]::GetTempPath()) ('larp-collection-test-' + [Guid]::NewGuid().ToString('N'))
    try {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $PSScriptRoot 'build\python-3.13.12-embed-amd64.zip'),$pythonDir)
        & (Join-Path $pythonDir 'python.exe') -I (Join-Path $PSScriptRoot 'tests\CollectionTests.py')
        if ($LASTEXITCODE) { throw 'Collection integration tests failed.' }
    } finally { if ([IO.Directory]::Exists($pythonDir)) { [IO.Directory]::Delete($pythonDir,$true) } }
    & $csc /nologo /warnaserror+ /codepage:65001 /target:exe /out:build\protocol-tests.exe src\Ui.cs src\Lab.cs tests\ProtocolTests.cs
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    & .\build\protocol-tests.exe
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    & $csc /nologo /warnaserror+ /codepage:65001 /platform:x64 /target:exe /out:build\launcher-tests.exe @runtime src\Ui.cs src\Launcher.cs tests\LauncherTests.cs
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    & .\build\launcher-tests.exe
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    & $csc /nologo /warnaserror+ /codepage:65001 /target:exe /out:build\runtime-tests.exe @runtime src\Ui.cs tests\RuntimeTests.cs
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    & .\build\runtime-tests.exe
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    $ui = Start-Process -FilePath (Resolve-Path build\larp-trainer.exe) -ArgumentList '--smoke-test' -PassThru
    if (!$ui.WaitForExit(20000)) { $ui.Kill(); throw 'UI smoke test timed out.' }
    if ($ui.ExitCode -ne 0) { throw "UI smoke test failed ($($ui.ExitCode))." }
    & (Join-Path $PSScriptRoot 'tests/BetaTests.ps1')
    Write-Output 'Windows panel smoke test passed.'
}
Write-Output 'build\larp-trainer.exe'
