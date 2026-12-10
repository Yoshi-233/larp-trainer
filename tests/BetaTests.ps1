# Check the shipping executable, including the parser that consumes in-game receipts.
$ErrorActionPreference = 'Stop'
$exe = [Reflection.Assembly]::LoadFrom((Resolve-Path (Join-Path $PSScriptRoot '../build/larp-trainer.exe')))
$flags = [Reflection.BindingFlags]'NonPublic,Static'
$panel = $exe.GetType('LarpTrainer.Panel')
$entries = $panel.GetField('Catalogue',$flags).GetValue($null)
$lines = [IO.File]::ReadAllLines((Join-Path $PSScriptRoot '../native/actions.tsv'))
if ($entries.Count -ne $lines.Length -or $entries.Count -lt 50) { throw 'Incomplete action catalogue.' }
$method = $panel.GetMethod('ParseToolReceipt',$flags)
foreach ($entry in $entries) {
    $id = $entry.GetType().GetField('Id',[Reflection.BindingFlags]'NonPublic,Instance').GetValue($entry)
    foreach ($outcome in 'dispatched','opened','on','off','temporary') {
        $argsList = [object[]]@($entry,("trainer $id $outcome" + "`n"),0)
        if (!$method.Invoke($null,$argsList)) { throw "Missing receipt for $id" }
        $expected = if ($outcome -in 'on','temporary') { 0 } elseif ($outcome -eq 'off') { 1 } else { 2 }
        if ($argsList[2] -ne $expected) { throw "Wrong sound for $outcome" }
    }
    foreach ($reply in "trainer OTHER on","> trainer $id","trainer $id unavailable","trainer $id no-vehicle") {
        try { [void]$method.Invoke($null,[object[]]@($entry,$reply,0)); throw 'An invalid receipt succeeded.' }
        catch [System.Management.Automation.MethodInvocationException] { if ($_.Exception.GetBaseException() -isnot [IO.IOException]) { throw } }
    }
}
Write-Output "$($entries.Count) Beta entries, correlated replies, failure paths and sounds passed."

