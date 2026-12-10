# Package only the plugins, data and notices used by LARP's built-in mod loader.
param([string]$BuildDir = (Join-Path $PSScriptRoot 'build'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$upstream = 'Kerosene-0.10.1-alpha-larp.zip'
$url = "https://github.com/ACDevkit/Kerosene/releases/download/v0.10.1-alpha/$upstream"
$expected = 'eae4d5c6810efa65087279b0241fba6a45cdfaa9b43cee0549d60d37d0fef537'
[void][IO.Directory]::CreateDirectory($BuildDir)
$sourceFile = Join-Path $BuildDir $upstream
if (!(Test-Path -LiteralPath $sourceFile)) {
    $download = "$sourceFile.$([Guid]::NewGuid().ToString('N')).partial"
    try {
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $download
        if ((Get-FileHash -LiteralPath $download).Hash -ne $expected) { throw 'Upstream package hash mismatch.' }
        [IO.File]::Move($download, $sourceFile)
    } finally { if (Test-Path -LiteralPath $download) { Remove-Item -LiteralPath $download } }
}
if ((Get-FileHash -LiteralPath $sourceFile).Hash -ne $expected) {
    throw "Upstream package hash mismatch. Remove $sourceFile and rebuild."
}
& (Join-Path $PSScriptRoot 'build-kerosene.ps1') -BuildDir $BuildDir
$plugin = Join-Path $BuildDir 'TrainerKerosene.asi'
$hash = (Get-FileHash -LiteralPath $plugin).Hash
[IO.File]::WriteAllText((Join-Path $BuildDir 'RuntimeHashes.cs'), ('namespace LarpTrainer { internal static class RuntimeHashes { internal const string Plugin = "' + $hash + '"; } }'))
$output = Join-Path $BuildDir 'runtime.zip'
$source = [IO.Compression.ZipFile]::OpenRead($sourceFile)
try {
    $file = [IO.File]::Create($output)
    try {
        $bundle = [IO.Compression.ZipArchive]::new($file, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($item in $source.Entries) {
                if (!$item.Name) { continue }
                if ($item.FullName -cmatch '^mods/(ViceHook\.dll|Kerosene\.asi|Kerosene/.+\.(png|ini|txt))$') {
                    $name = $item.FullName.Substring(5)
                } elseif ($item.FullName -cmatch '^licenses/[^/]+\.(txt|md)$') {
                    $name = 'Kerosene/' + $item.FullName
                } else { continue }
                if ($name -ceq 'Kerosene.asi') {
                    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($bundle, $plugin, $name)
                    continue
                }
                $entry = $bundle.CreateEntry($name)
                $entry.LastWriteTime = $item.LastWriteTime
                $inputStream = $item.Open()
                try {
                    $outStream = $entry.Open()
                    try { $inputStream.CopyTo($outStream) } finally { $outStream.Dispose() }
                } finally { $inputStream.Dispose() }
            }
            foreach ($name in 'MinHook-LICENSE.txt','worldsmith.md','save-garage.txt') {
                $notice = Join-Path (Join-Path $PSScriptRoot 'notices') $name
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($bundle, $notice, ('Kerosene/licenses/' + $name))
            }
        } finally { $bundle.Dispose() }
    } finally { $file.Dispose() }
} finally { $source.Dispose() }
