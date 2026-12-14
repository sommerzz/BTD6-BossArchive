param([switch]$Online,[string]$Binary)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
if(!$Binary){$Binary=Join-Path $root 'bin\BossArchive.dll'}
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
        $maxBlocked=if($e.source -eq 'Wiki'){4}else{5}
        foreach($t in $r._towers){
            if(!$t.tower -or $t.max -lt -1){throw "Invalid tower $($e.id)"}
            foreach($blocked in $t.path1NumBlockedTiers,$t.path2NumBlockedTiers,$t.path3NumBlockedTiers){
                if($blocked -lt 0 -or $blocked -gt $maxBlocked){throw "Invalid tier cap $($e.id) $($t.tower)"}
            }
        }
    }
    if($e.source -eq 'Open Data' -and ($null -eq $e.count -or $e.map -ne $e.elite.map -or $e.map -ne $e.normal.map -or $e.GetType().GetMethod("Score").Invoke($e,(,$true)) -eq 'Unknown' -or $e.GetType().GetMethod("Score").Invoke($e,(,$false)) -eq 'Unknown')){throw "Missing metadata $($e.id)"}
}
function Assert-ArchiveTower($Id,$Name,$Caps,$Max=-1){
    $eventRow=$events | Where-Object id -eq $Id
    foreach($rules in $eventRow.normal,$eventRow.elite){
        $tower=$rules._towers | Where-Object tower -eq $Name
        $available=(5-$tower.path1NumBlockedTiers),(5-$tower.path2NumBlockedTiers),(5-$tower.path3NumBlockedTiers) -join '-'
        if(!$tower -or $available -ne $Caps -or $tower.max -ne $Max){throw "$Id $Name expected $Caps max $Max, got $available max $($tower.max)"}
    }
}
Assert-ArchiveTower blastapopoulos-2025-01-04 BananaFarm 5-2-5
Assert-ArchiveTower blastapopoulos-2025-01-04 MonkeyVillage 5-5-4
Assert-ArchiveTower blastapopoulos-2025-01-04 SuperMonkey 5-5-5 0
Assert-ArchiveTower vortex-2023-12-30 HeliPilot 5-3-5
Assert-ArchiveTower vortex-2022-10-01 EngineerMonkey 5-4-3 1
Assert-ArchiveTower vortex-2022-10-01 BananaFarm 4-5-5
Assert-ArchiveTower vortex-2022-10-01 SniperMonkey 5-5-5 15
$abr=$events | Where-Object id -eq 'bloonarius-2024-07-13'
if($abr.normal.roundSets -notcontains 'alternateRound140' -or $abr.elite.mode -ne 'AlternateBloonsRounds'){throw 'Alternate rounds mismatch'}
foreach($id in 'bloonarius-2024-11-30','dreadbloon-2025-11-22'){
    $row=$events | Where-Object id -eq $id
    foreach($rules in $row.normal,$row.elite){
        if($rules.mode -ne 'Clicks' -or $rules.maxLives -ne 1 -or !$rules.disableMK -or !$rules.disableSelling -or $rules.roundSets -notcontains 'chimpsbloonarius'){throw "CHIMPS mismatch $id"}
    }
}
$split=$events | Where-Object id -eq 'vortex-2025-12-27'
if($split.ns -ne 'LeastCash' -or $split.es -ne 'LeastTiers' -or $split.normal.startingCash -ne 5000 -or $split.elite.startingCash -ne 11000){throw 'Normal/Elite mismatch'}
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

