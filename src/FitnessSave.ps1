# SPDX-License-Identifier: GPL-3.0-or-later
param(
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [Parameter(Mandatory=$true)][string]$DataRoot,
    [Parameter(Mandatory=$true)][ValidateSet('jason','lucia')][string]$Character,
    [ValidateSet('training','all','cards','magazines','watches')][string]$Mode = 'training',
    [ValidateSet('en','zh-CN')][string]$Language = 'zh-CN'
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
$ProgressPreference = 'SilentlyContinue'
$toolsDir = Join-Path $env:LOCALAPPDATA 'LarpTrainer\tools'
$hash = 'D032C46BB33F4EFB34528C317903576B1F7D0CB1A42B8C68F96D2B453502DB5F'
$package = Join-Path $toolsDir ("StorySave-v1.0.0-" + $hash.Substring(0,12) + '.zip')
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('LarpFitness-' + [Guid]::NewGuid().ToString('N'))
$publish = $null

function Localized([string]$english, [string]$chinese) {
    if ($Language -eq 'zh-CN') { return $chinese }
    return $english
}
function Assert-GameClosed {
    if (Get-Process -Name larp -ErrorAction SilentlyContinue) { throw (Localized 'Exit LARP and wait for the save update to finish before starting it again.' '请退出 LARP，等存档处理完毕后再启动。') }
}
function Latest([string]$slot) {
    $dirs = @(Get-ChildItem -LiteralPath $slot -Directory | Where-Object {$_.Name -match '^v[0-9]+$'} |
        Sort-Object -Property @{Expression={[long]$_.Name.Substring(1)};Descending=$true})
    if (!$dirs.Count) { throw (Localized 'The autosave has no committed revision.' '自动存档没有已提交的版本。') }
    return $dirs[0]
}
function Checked-Cli([string[]]$Arguments) {
    $text = (& $cli @Arguments | Out-String)
    $exitCode = $LASTEXITCODE
    $parsed = $text | ConvertFrom-Json
    if ($exitCode -ne 0 -or !$parsed.ok) { throw ('StorySave: ' + $parsed.error.message) }
    return $parsed.result
}
function Fingerprint([string]$dir) {
    $files = @(Get-ChildItem -LiteralPath $dir -Force | Sort-Object Name)
    if (($files.Name -join ',') -ne '0,1,manifest') { throw (Localized 'This autosave layout is unsupported.' '此自动存档的文件布局未受支持。') }
    foreach ($f in $files) {
        if ($f.PSIsContainer -or ($f.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw (Localized 'The save revision contains an unexpected folder or link.' '存档版本中有意外的目录或链接。') }
        (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash
    }
}
try {
    Assert-GameClosed
    $gameDir = (Get-Content -LiteralPath (Join-Path $GameRoot 'game-dir.txt') -Raw -Encoding UTF8).Trim()
    $image = Join-Path $gameDir 'game_scarlett_master.exe'
    if (!(Test-Path -LiteralPath $image -PathType Leaf)) { throw (Localized 'Choose the game folder in the LARP configuration first.' '请先在 LARP 配置中选择游戏目录。') }
    $saves = Join-Path $DataRoot '7952987A\saves'
    $slots = @(Get-ChildItem -LiteralPath $saves -Directory | ForEach-Object {
        $title = Join-Path $_.FullName '00000000-0000-0000-0000-00007952987a'
        if (Test-Path -LiteralPath $title -PathType Container) {
            Get-ChildItem -LiteralPath $title -Directory | Where-Object { $_.Name -match '^SARC0015~[0-9a-f]{16}$' }
        }
    })
    if ($slots.Count -ne 1) { throw (Localized 'The selected data folder must contain exactly one story autosave.' '需要在所选数据目录中找到唯一的故事模式自动存档。') }
    $slot = $slots[0]
    $rev = Latest $slot.FullName
    $before = (Fingerprint $rev.FullName) -join ','
    $null = [IO.Directory]::CreateDirectory($scratch)
    $null = [IO.Directory]::CreateDirectory($toolsDir)
    if (!(Test-Path -LiteralPath $package)) {
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        $download = Join-Path $toolsDir ('download-' + [Guid]::NewGuid().ToString('N') + '.zip')
        try {
            Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/Cuebert/gta6-save-editor/releases/download/v1.0.0/StorySave-Windows-x64.zip' -OutFile $download
            if ((Get-FileHash -LiteralPath $download).Hash -ne $hash) { throw (Localized 'The downloaded StorySave package failed verification.' 'StorySave 下载校验失败。') }
            [IO.File]::Move($download,$package)
        } finally { if ([IO.File]::Exists($download)) { [IO.File]::Delete($download) } }
    }
    if ((Get-FileHash -LiteralPath $package).Hash -ne $hash) { throw (Localized 'The cached StorySave package failed verification. Remove the damaged package and try again.' 'StorySave 缓存校验失败，请删除损坏的软件包后重试。') }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($package,$scratch)
    $editor = Join-Path $scratch 'StorySave'
    # LARP can align a complete JSAV document with one extra zero-filled
    # 16-byte block. Keep the upstream index, range, identity and integrity
    # checks. This private extraction is removed once the operation finishes.
    $readerFile = Join-Path $editor 'lib\story.cjs'
    if ((Get-FileHash -LiteralPath $readerFile).Hash -ne '9692F882E7C1519DA4BB79A13398F6DA76D6989EBE74218D94EA2FC0770D0182') {
        throw (Localized 'Unrecognized StorySave document reader.' '未知的 StorySave 文档读取器。')
    }
    $scriptText = [IO.File]::ReadAllText($readerFile)
    $oldPadding = 'plain.length-doc.end<16'
    if ($scriptText.IndexOf($oldPadding) -lt 0 -or $scriptText.IndexOf($oldPadding) -ne $scriptText.LastIndexOf($oldPadding)) {
        throw (Localized 'Unrecognized StorySave document alignment check.' '未识别 StorySave 的文档对齐检查。')
    }
    $newPadding = '(plain.length-doc.end<32 && plain.subarray(doc.end).every(byte=>byte===0))'
    [IO.File]::WriteAllText($readerFile,$scriptText.Replace($oldPadding,$newPadding),(New-Object Text.UTF8Encoding($false)))
    $cli = Join-Path $editor 'storysave-cli.exe'
    $snap = Join-Path (Join-Path $scratch 'snapshot') $slot.Name
    $null = [IO.Directory]::CreateDirectory($snap)
    Copy-Item -LiteralPath $rev.FullName -Destination $snap -Recurse
    if (((Fingerprint (Join-Path $snap $rev.Name)) -join ',') -ne $before) { throw (Localized 'The save changed. Please try again.' '存档已变化，请重试。') }
    $source = Join-Path $scratch 'source.jsav'
    $trained = Join-Path $scratch 'trained.jsav'
    $export = Checked-Cli @('export','--input',$snap,'--image',$image,'--format','jsav','--out',$source)
    if ($export.integrityTrailer -ne 'passed') { throw (Localized 'The original autosave failed its integrity check.' '原自动存档未通过完整性检查。') }
    $header = Join-Path $scratch 'header.bin'
    $stream = [IO.File]::OpenRead((Join-Path (Join-Path $snap $rev.Name) '0'))
    try { $reader = New-Object IO.BinaryReader($stream); $bytes = $reader.ReadBytes(368) } finally { $stream.Dispose() }
    if ($bytes.Length -ne 368) { throw (Localized 'The save header is incomplete.' '存档头不完整。') }
    [IO.File]::WriteAllBytes($header,$bytes)
    if ($Mode -eq 'training') {
        $result = (& (Join-Path $editor 'runtime\node.exe') (Join-Path $PSScriptRoot 'fitness.cjs') $editor $Character $source $trained | Out-String)
        if ($LASTEXITCODE -ne 0) { throw (Localized 'Could not verify the training fields. The save was not written.' '无法确认角色训练字段，保存已取消。') }
        $values = $result | ConvertFrom-Json
        $label = if ($Character -eq 'jason') { Localized 'Jason' '杰森' } else { Localized 'Lucia' '露西娅' }
        if ($values.edits -eq 0) { Write-Output (Localized "$label is already at maximum strength ($($values.maxStrength)) and cardio (4)." "$label 已满级，力量 $($values.maxStrength)，有氧 4。"); exit 0 }
    } else {
        $python = Join-Path $scratch 'python'
        [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $PSScriptRoot 'python.zip'),$python)
        [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $PSScriptRoot 'garage.zip'),(Join-Path $scratch 'garage'))
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'story_collectibles.py') -Destination $scratch
        $result = (& (Join-Path $python 'python.exe') -I (Join-Path $scratch 'story_collectibles.py') $source $trained $header $Mode $Character | Out-String)
        if ($LASTEXITCODE -ne 0) {
            $reason = ($result | ConvertFrom-Json).error
            if ($reason -eq 'item_limit') { throw (Localized 'The selected character has insufficient inventory space. Choose another character or collection group.' '所选角色的背包空间不足，请换一位主角或改选其他收集类别。') }
            throw ((Localized 'Could not verify collectible or inventory data. ' '无法确认收集品或背包数据。') + $reason)
        }
        $values = $result | ConvertFrom-Json
        if ($values.edits -eq 0) {
            Write-Output (Localized "No eligible collectibles to add. Watches gated by hideout progress: $($values.heldBack)." "当前可登记的收集品已经齐全。仍受据点进度限制的名表有 $($values.heldBack) 款。")
            exit 0
        }
    }
    $provider = Join-Path $scratch 'provider'
    $null = [IO.Directory]::CreateDirectory($provider)
    $built = Checked-Cli @('progress','--input',$snap,'--image',$image,'--donor',$trained,'--donor-header',$header,'--format','victory','--out',$provider)
    if ($built.integrityTrailer -ne 'passed') { throw (Localized 'The generated save failed its integrity check.' '生成存档未通过完整性检查。') }
    $verify = Join-Path $scratch 'checked.jsav'
    $roundTrip = Checked-Cli @('export','--input',$built.output,'--image',$image,'--format','jsav','--out',$verify)
    if ($roundTrip.integrityTrailer -ne 'passed' -or (Get-FileHash -LiteralPath $verify).Hash -ne (Get-FileHash -LiteralPath $trained).Hash) {
        throw (Localized 'The reopened save differs from the intended result.' '重新打开后的内容与目标不一致。')
    }
    $candidate = Join-Path $built.output 'v1'
    $expected = (Fingerprint $candidate) -join ','
    $publish = Join-Path $slot.FullName ('.lt-' + [Guid]::NewGuid().ToString('N'))
    Copy-Item -LiteralPath $candidate -Destination $publish -Recurse
    if (((Fingerprint $publish) -join ',') -ne $expected) { throw (Localized 'The save on the destination volume failed verification.' '目标卷的存档校验失败。') }
    if ($Mode -ne 'training') {
        $backupRoot = Join-Path (Join-Path $DataRoot 'LarpTrainer-backups') $slot.Name
        $backup = Join-Path $backupRoot ([DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N'))
        $null = [IO.Directory]::CreateDirectory($backup)
        Copy-Item -LiteralPath (Join-Path $snap $rev.Name) -Destination $backup -Recurse
        if (((Fingerprint (Join-Path $backup $rev.Name)) -join ',') -ne $before) {
            throw (Localized 'Backup verification failed.' '原存档备份校验失败。')
        }
    }
    Assert-GameClosed
    if ((Latest $slot.FullName).Name -ne $rev.Name -or ((Fingerprint $rev.FullName) -join ',') -ne $before) { throw (Localized 'The latest save changed. The update was not committed.' '最新存档已经变化，未提交。') }
    $next = Join-Path $slot.FullName ('v' + ([long]$rev.Name.Substring(1) + 1))
    [IO.Directory]::Move($publish,$next)
    $publish = $null
    # Only the exact, superseded revision we verified is eligible for cleanup.
    if (!(Get-Process -Name larp -ErrorAction SilentlyContinue) -and ((Fingerprint $next) -join ',') -eq $expected -and
        ((Fingerprint $rev.FullName) -join ',') -eq $before) {
        try { [IO.Directory]::Delete($rev.FullName,$true) } catch [IO.IOException] { }
    }
    if ($Mode -ne 'training') {
        Write-Output (Localized "Added $($values.cards) card records, $($values.items) pocket items, $($values.magazines) publications and $($values.watches) watch styles. Watches gated by hideout progress: $($values.heldBack). Choose Continue on next launch. Backup: $backup" "新增卡片图鉴 $($values.cards) 张、背包卡片 $($values.items) 张、刊物 $($values.magazines) 本、名表款式 $($values.watches) 款。据点进度暂未开放 $($values.heldBack) 款名表。重新启动后选择继续。备份位置 $backup")
        exit 0
    }
    Write-Output (Localized "Autosave verified for ${label}. Strength: $($values.strength) → $($values.maxStrength). Cardio: $($values.cardio) → 4. Start LARP and choose Continue." "$label 的最新自动存档已核验。力量 $($values.strength) → $($values.maxStrength)，有氧 $($values.cardio) → 4。启动 LARP 后选继续。")
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
} finally {
    foreach ($dir in @($publish,$scratch)) {
        if ($dir -and [IO.Directory]::Exists($dir)) {
            try { [IO.Directory]::Delete($dir,$true) } catch [IO.IOException] { }
        }
    }
}
