# Release validation against the native mod loader. No game executable or save is required.
param([Parameter(Mandatory=$true)][string]$TestVersion, [Parameter(Mandatory=$true)][string]$TrainerPath)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
if ((Get-FileHash -LiteralPath $TrainerPath).Hash -ne '674b8fccab39a302d520f18de35576c52df94efaff7ada185d85dbc094fce7ff') {
    throw 'Expected the published LARP Trainer 0.3.0 executable.'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$trainer = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $TrainerPath).Path)
$setup = $trainer.GetType('LarpTrainer.RuntimeSetup', $true).GetMethod('Prepare', [Reflection.BindingFlags]'NonPublic,Static')
$identify = $trainer.GetType('LarpTrainer.Game', $true).GetMethod('IdentifyBuild', [Reflection.BindingFlags]'NonPublic,Static')
$versions = [ordered]@{
    '1.3.0-rc.1' = '7f452a42f421385fdf1e7e3986f79f0d455f933a603e9e07a2f4effbd2bb578f'
    '1.3.0' = '19497e9de1002550fe7faa16444a5367b49a94ea1d125d4dc5bb083cf5828841'
    '1.3.1-rc.1' = 'e49eebd531a6217796cd1b6903d8957dc1e8ceb001b048453fa3d3edf41ffc1f'
    '1.3.1-rc.2' = '58ba896cc95f29b0e616b10f69c75adf41b7b6751548f90caee950fd73dc5811'
    '1.3.1-rc.3' = '01b9da7003c82354dee938b3edbec9ad6e1632c2f68120f7875560330609f07c'
    '1.3.1-rc.3-test1' = '5d79ae65d77cc8cf4a12121aec5fa8f2be013112e7772353e9b5897aa2791981'
    '1.2.4' = '5476a555838c7bf5b4c64cec488a2ce587dc8289485619cf8f6cfadcce96bf65'
    '1.2.5' = 'a4775a802da0a3d3242960582781064f3a08368ea5349832ddf2e96d83c4812f'
    '1.2.6-rc.1' = 'e922a0e1c2c8fb5f446f9e706aaba6ef2bcf2b5e0a496e0984e1b4632681dc35'
}
$root = Join-Path ([IO.Path]::GetTempPath()) ('larp-smoke-' + [guid]::NewGuid())
$previousLocal = $env:LOCALAPPDATA
try {
    if (!$versions.Contains($TestVersion)) { throw "Unknown version: $TestVersion" }
    $version = $TestVersion
    $dir = Join-Path $root $version
    $bin = [IO.Directory]::CreateDirectory((Join-Path $dir 'bin'))
    $exe = Join-Path $bin.FullName 'larp.exe'
    $env:LOCALAPPDATA = Join-Path $dir 'user'
    $mods = Join-Path $env:LOCALAPPDATA 'larp/mods'
    if (!$setup.Invoke($null, [string[]]@($exe, $mods))) { throw 'Expected new installation from the trainer EXE.' }
    $zip = Join-Path $dir 'release.zip'
    $flavor = if ($version -eq '1.3.1-rc.3-test1') { 'windows-nvidia' } else { 'windows' }
    $source = "https://github.com/larpcity/larp/releases/download/v$version/larp-v$version-$flavor-UPDATE.zip"
    Invoke-WebRequest -UseBasicParsing $source -OutFile $zip
    if ((Get-FileHash $zip).Hash -ne $versions[$version]) { throw "LARP $version archive hash mismatch." }
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('Larp/bin/larp.exe'), $exe)
    } finally { $archive.Dispose() }
    $panelVersion = $identify.Invoke($null, [string[]]@($exe))
    Write-Output "Published panel version label for LARP ${version}: $panelVersion"
    # LARP scans mods on the execute path, before opening the title.
    $stdout = Join-Path $dir 'stdout.txt'
    $stderr = Join-Path $dir 'stderr.txt'
    $process = Start-Process -FilePath $exe -WorkingDirectory $dir -ArgumentList 'run missing-title.exe --execute' -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    try {
        if (!$process.WaitForExit(30000)) { $process.Kill(); $process.WaitForExit(); throw "LARP $version timed out." }
    } finally { $process.Dispose() }
    $messages = [IO.File]::ReadAllText($stdout) + [IO.File]::ReadAllText($stderr)
    $hookLog = Join-Path $mods 'ViceHook.log'
    if (Test-Path -LiteralPath $hookLog) {
        Get-Content -LiteralPath $hookLog -Encoding UTF8 | Select-String -Pattern 'ViceHook|Kerosene' | Select-Object -First 12
    }
    if ($messages -notmatch 'Mod ViceHook loaded' -or !(Test-Path $hookLog) -or [IO.File]::ReadAllText($hookLog) -notmatch 'ViceHook ') {
        throw "LARP $version did not confirm native plugin discovery. $messages"
    }
    Write-Output "LARP $version loaded the bundled ViceHook from the current user's mods directory and wrote its own log."
} finally {
    $env:LOCALAPPDATA = $previousLocal
    if (Test-Path $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
