# Build the offline collection editor from its pinned, attributed source.
$ErrorActionPreference = 'Stop'
$build = Join-Path $PSScriptRoot 'build'
[void][IO.Directory]::CreateDirectory($build)
$commit = '1ce831edcaaba47e45a57733a44b97c83ffeb064'
$repo = Join-Path $build 'save-garage'
if (!(Test-Path (Join-Path $repo '.git'))) {
    git init --quiet $repo
    if ($LASTEXITCODE) { throw 'Could not initialize the Save Garage source cache.' }
}
$cached = git -C $repo rev-parse --verify --quiet "$commit^{commit}"
if ($cached -ne $commit) {
    git -C $repo fetch --quiet --depth=1 https://github.com/NotHGM/save-garage.git $commit
    if ($LASTEXITCODE) { throw 'Could not retrieve pinned Save Garage v1.56.0.' }
}
$modules = ('carddata challenges cheatdata checklist collectibles2 completiondata discovery featurelib gamekits gamelabels gamenames gamewardrobeitems gangs garmentfamilies garmentnames gundata guns gunvariants hashnames itemcatalog itemnames items meanings money npcgarments outfitdata savedit savekeys statnames textlabels tryonpieces weaponawards weaponunlocks xboxsave').Split(' ')
$paths = @($modules | ForEach-Object { "engine/$_.py" })
$archive = Join-Path $build 'garage.zip'
git -C $repo archive --format=zip --output=$archive $commit LICENSE NOTICE CREDITS.md @paths
if ($LASTEXITCODE) { throw 'Could not package the collection editor.' }
$python = Join-Path $build 'python-3.13.12-embed-amd64.zip'
$hash = '76f238f606250c87c6beac75dccd35ee99070a13490555936abb6cb64ecce3d0'
if (!(Test-Path -LiteralPath $python)) {
    $temp = "$python.$([Guid]::NewGuid().ToString('N')).partial"
    try {
        Invoke-WebRequest -UseBasicParsing 'https://www.python.org/ftp/python/3.13.12/python-3.13.12-embed-amd64.zip' -OutFile $temp
        if ((Get-FileHash -LiteralPath $temp).Hash -ne $hash) { throw 'Embedded Python download failed verification.' }
        [IO.File]::Move($temp,$python)
    } finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp } }
}
if ((Get-FileHash -LiteralPath $python).Hash -ne $hash) { throw 'Embedded Python cache failed verification.' }
