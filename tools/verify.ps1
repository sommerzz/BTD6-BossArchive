param([switch]$Online)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$binary=Join-Path $root 'bin\BossArchive.dll'
$assembly=[Reflection.Assembly]::LoadFrom($binary)
$catalog=$assembly.GetType('BossArchive.Catalog',$true)
$catalog.GetField('FileName').SetValue($null,(Join-Path $root 'bin\test-cache.json'))
$events=$catalog.GetMethod('Load').Invoke($null,$null)
if($events.Count -lt 286){throw 'Missing embedded catalog'}
$ids=@{}
$previous=[long]::MaxValue
foreach($e in $events){
    if($ids.ContainsKey($e.id) -or $e.start -gt $previous -or !$e.boss -or !$e.map -or !$e.Dates -or !$e.Title){throw "Invalid row $($e.id)"}
    $ids[$e.id]=$true
    $previous=$e.start
    if($e.source -eq 'Map only'){
        if($e.normal -or $e.elite){throw "Unexpected rules $($e.id)"}
        continue
    }
    foreach($r in $e.normal,$e.elite){
        if(!$r.GetType().GetMethod("Valid").Invoke($r,$null) -or !$r._towers.Count -or $r._bloonModifiers.bossSpeedMultiplier -le 0){throw "Bad rules $($e.id)"}
        if($r._towers | Where-Object { !$_.tower -or $_.max -lt -1 -or $_.path1NumBlockedTiers -gt 5 -or $_.path2NumBlockedTiers -gt 5 -or $_.path3NumBlockedTiers -gt 5 }){throw "Invalid tower $($e.id)"}
    }
    if($e.source -eq 'Open Data' -and ($null -eq $e.count -or $e.map -ne $e.elite.map -or $e.map -ne $e.normal.map -or $e.GetType().GetMethod("Score").Invoke($e,(,$true)) -eq 'Unknown' -or $e.GetType().GetMethod("Score").Invoke($e,(,$false)) -eq 'Unknown')){throw "Missing metadata $($e.id)"}
}
$example=$events | Where-Object id -eq 'Diamondback9_mx9p70l0'
if($example.Title -ne 'Diamondback #9' -or $example.map -ne 'Streambed' -or $example.count -ne 14746 -or $example.GetType().GetMethod("Score").Invoke($example,(,$true)) -ne 'Fastest Time' -or $example.GetType().GetMethod("Score").Invoke($example,(,$false)) -ne 'Fastest Time' -or [math]::Abs($example.elite._bloonModifiers.bossSpeedMultiplier-0.65) -gt .001){throw 'Diamondback example mismatch'}
$events | Group-Object source | Select-Object Name,Count
$example | Format-List Title,MapName,Dates,count
if($Online){
    $partial=[Array]::CreateInstance($events.GetType().GetElementType(),$events.Length-1)
    [array]::Copy($events,1,$partial,0,$partial.Length)
    $new=$catalog.GetMethod('Refresh').Invoke($null,(,$partial)).GetAwaiter().GetResult()
    if($new.Length -lt $events.Length -or $new[0].start -lt $events[0].start){throw 'Online merge failed'}
    $again=$catalog.GetMethod('Load').Invoke($null,$null)
    if($again.Length -ne $new.Length){throw 'Cache reload failed'}
    "Refresh and cache verified: $($new.Length) events"
}

