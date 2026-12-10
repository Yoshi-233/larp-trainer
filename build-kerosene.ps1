param([Parameter(Mandatory=$true)][string]$BuildDir)
$ErrorActionPreference = 'Stop'
$revision = 'cfaa42191c9370c42a05fe49a65b30aed38ccb33'
$src = Join-Path $BuildDir ('kerosene-' + [Guid]::NewGuid().ToString('N'))
try {
    & git clone --quiet --depth 1 --branch v0.10.1-alpha https://github.com/ACDevkit/Kerosene.git $src
    if ($LASTEXITCODE -or ((& git -C $src rev-parse HEAD) -ne $revision)) { throw 'Unexpected Kerosene source revision.' }
    $utf8 = New-Object Text.UTF8Encoding($false)
    function Adapt($file, $anchor, $replacement) {
        $path = Join-Path $src ('src/' + $file)
        $source = [IO.File]::ReadAllText($path)
        if ($source.IndexOf($anchor) -lt 0 -or $source.IndexOf($anchor) -ne $source.LastIndexOf($anchor)) { throw "Source mismatch in $file" }
        [IO.File]::WriteAllText($path,$source.Replace($anchor,$replacement),$utf8)
    }
    $rows = foreach ($line in [IO.File]::ReadAllLines((Join-Path $PSScriptRoot 'native/actions.tsv'))) {
        $c = $line.Split('|')
        if ($c.Length -ne 6 -or $c[0] -cnotmatch '^[a-z_]+$' -or $c[3] -notin @('page','focus','action','toggle','custom') -or ($c[4] + $c[5]) -match '["\\]') { throw "Invalid action: $line" }
        '{"' + $c[0] + '","' + $c[3] + '","' + $c[4] + '","' + $c[5] + '"},'
    }
    [IO.File]::WriteAllLines((Join-Path $src 'src/trainer_rows.inc'), [string[]]$rows, $utf8)
    Copy-Item (Join-Path $PSScriptRoot 'native/trainer.inc') (Join-Path $src 'src/trainer.inc')
    [IO.File]::AppendAllText((Join-Path $src 'src/ui.cpp'), "`n#include ""trainer.inc""`n", $utf8)
    $include = '#include "kerosene.h"'
    Adapt 'lab.cpp' $include ($include + "`nnamespace ui { void trainerRequest(const std::string& id); }")
    Adapt 'lab.cpp' 'if (cmd == "shot") shot' ('if (cmd == "trainer") ui::trainerRequest(arg(1));' + "`n        " + 'else if (cmd == "shot") shot')
    Adapt 'main.cpp' $include ($include + "`nnamespace ui { void trainerTick(double now); }")
    Adapt 'main.cpp' 'if (!g_unloaded) {' ("ui::trainerTick(now);`n        " + 'if (!g_unloaded) {')
    Adapt 'version.h' '"0.10.1-alpha"' '"0.10.1-alpha-lt-beta1"'
    Push-Location $src
    try {
        & cmd.exe /d /c 'build.bat <nul'
        if ($LASTEXITCODE) { throw 'Kerosene build failed.' }
    } finally { Pop-Location }
    Copy-Item (Join-Path $src 'build/Kerosene.asi') (Join-Path $BuildDir 'TrainerKerosene.asi') -Force
} finally { if (Test-Path -LiteralPath $src) { Remove-Item -LiteralPath $src -Recurse -Force } }
