# Release validation against the native mod loader. No game executable or save is required.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$trainer = [Reflection.Assembly]::LoadFrom((Resolve-Path (Join-Path $PSScriptRoot '../build/larp-trainer.exe')))
$setup = $trainer.GetType('LarpTrainer.RuntimeSetup', $true).GetMethod('Prepare', [Reflection.BindingFlags]'NonPublic,Static')
$versions = [ordered]@{
    '1.2.4' = '5476a555838c7bf5b4c64cec488a2ce587dc8289485619cf8f6cfadcce96bf65'
    '1.2.5' = 'a4775a802da0a3d3242960582781064f3a08368ea5349832ddf2e96d83c4812f'
    '1.2.6-rc.1' = 'e922a0e1c2c8fb5f446f9e706aaba6ef2bcf2b5e0a496e0984e1b4632681dc35'
}
$root = Join-Path ([IO.Path]::GetTempPath()) ('larp-smoke-' + [guid]::NewGuid())
$previousLocal = $env:LOCALAPPDATA
try {
    foreach ($version in $versions.Keys) {
        $dir = Join-Path $root $version
        $bin = [IO.Directory]::CreateDirectory((Join-Path $dir 'bin'))
        $exe = Join-Path $bin.FullName 'larp.exe'
        $env:LOCALAPPDATA = Join-Path $dir 'user'
        $mods = Join-Path $env:LOCALAPPDATA 'larp/mods'
        if (!$setup.Invoke($null, [string[]]@($exe, $mods))) { throw 'Expected new installation from the trainer EXE.' }
        $zip = Join-Path $dir 'release.zip'
        $source = "https://github.com/larpcity/larp/releases/download/v$version/larp-v$version-windows-UPDATE.zip"
        Invoke-WebRequest -UseBasicParsing $source -OutFile $zip
        if ((Get-FileHash $zip).Hash -ne $versions[$version]) { throw "LARP $version archive hash mismatch." }
        $archive = [IO.Compression.ZipFile]::OpenRead($zip)
        try {
            [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('Larp/bin/larp.exe'), $exe)
        } finally { $archive.Dispose() }
        # LARP scans mods on the execute path, before opening the title.
        $stdout = Join-Path $dir 'stdout.txt'
        $stderr = Join-Path $dir 'stderr.txt'
        $process = Start-Process -FilePath $exe -WorkingDirectory $dir -ArgumentList 'run missing-title.exe --execute' -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
        try {
            if (!$process.WaitForExit(30000)) { $process.Kill(); $process.WaitForExit(); throw "LARP $version timed out." }
        } finally { $process.Dispose() }
        $messages = [IO.File]::ReadAllText($stdout) + [IO.File]::ReadAllText($stderr)
        $hookLog = Join-Path $mods 'ViceHook.log'
        if ($messages -notmatch 'Mod ViceHook loaded' -or !(Test-Path $hookLog) -or [IO.File]::ReadAllText($hookLog) -notmatch 'ViceHook ') {
            throw "LARP $version did not confirm native plugin discovery. $messages"
        }
        Write-Output "LARP $version loaded the bundled ViceHook from the current user's mods directory and wrote its own log."
    }
} finally {
    $env:LOCALAPPDATA = $previousLocal
    if (Test-Path $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
