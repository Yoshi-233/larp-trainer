# Exercise a real alpha -> beta installation and the pinned optional installer archive without launching a game.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Join-Path ([IO.Path]::GetTempPath()) ('trainer-upgrade-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($root)
try {
    $asm = [Reflection.Assembly]::LoadFrom((Resolve-Path (Join-Path $PSScriptRoot '../build/larp-trainer.exe')))
    $flags = [Reflection.BindingFlags]'Static,NonPublic'
    $setup = $asm.GetType('LarpTrainer.RuntimeSetup').GetMethod('Prepare',$flags)
    $zip = Join-Path $root 'old.zip'
    Invoke-WebRequest -UseBasicParsing 'https://github.com/ACDevkit/Kerosene/releases/download/v0.9.2-alpha/Kerosene-0.9.2-alpha-larp.zip' -OutFile $zip
    if ((Get-FileHash $zip).Hash -ne '35d5cd041bb3907b96e83989be2d07f9dcdceede6ab087bb013fa14ecf42ffc5') { throw 'Alpha download mismatch.' }
    [IO.Compression.ZipFile]::ExtractToDirectory($zip,$root)
    $mods = Join-Path $root 'mods'
    $cars = Join-Path $mods 'Kerosene/vehicles.txt'
    $peds = Join-Path $mods 'Kerosene/peds.txt'
    $stockPeds = (Get-FileHash $peds).Hash
    [IO.File]::WriteAllText($cars,'user vehicle catalogue')
    if (!$setup.Invoke($null,[string[]]@('',$mods)) -or $setup.Invoke($null,[string[]]@('',$mods))) { throw 'Non-idempotent migration.' }
    if ([IO.File]::ReadAllText($cars) -ne 'user vehicle catalogue' -or (Get-FileHash $peds).Hash -eq $stockPeds) { throw 'User or stock data migration failed.' }
    if ((Get-FileHash (Join-Path $mods 'Kerosene.asi')).Hash -ne (Get-FileHash (Join-Path $PSScriptRoot '../build/TrainerKerosene.asi')).Hash) { throw 'Incorrect upgraded plugin.' }
    $menyoo = Join-Path $root 'menyoo.zip'
    Invoke-WebRequest -UseBasicParsing 'https://github.com/joeplenty/menyoo-dx12/releases/download/v3.4.5/Menyoo-DX12-v3.4.5-Windows-x64.zip' -OutFile $menyoo
    $expander = $asm.GetType('LarpTrainer.Companion').GetMethod('Expand',$flags)
    $stage = Join-Path $root 'companion'
    $installer = $expander.Invoke($null,[string[]]@($menyoo,$stage))
    if (!(Test-Path -LiteralPath $installer -PathType Leaf)) { throw 'Verified official installer missing.' }
    $tokens = $null; $errors = $null
    [void][Management.Automation.Language.Parser]::ParseFile($installer,[ref]$tokens,[ref]$errors)
    if ($errors.Count) { throw 'Invalid Powershell in companion installer.' }
    Write-Output 'Real alpha migration, customized lists, idempotence and official Menyoo archive extraction passed.'
} finally { Remove-Item -Recurse -Force -LiteralPath $root }
