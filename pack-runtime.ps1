# Package only the plugins, data and notices used by LARP's built-in mod loader.
param([string]$BuildDir = (Join-Path $PSScriptRoot 'build'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$upstream = 'Kerosene-0.9.2-alpha-larp.zip'
$url = "https://github.com/ACDevkit/Kerosene/releases/download/v0.9.2-alpha/$upstream"
$expected = '35d5cd041bb3907b96e83989be2d07f9dcdceede6ab087bb013fa14ecf42ffc5'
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
