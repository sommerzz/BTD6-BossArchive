param([switch]$Online,[string]$Binary)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
if(!$Binary){$Binary=Join-Path $root 'bin\BossArchive.dll'}
$assembly=[Reflection.Assembly]::LoadFrom($binary)
$metadata=$assembly.GetType('BossArchive.ModHelperData',$true)
$source=Get-Content -Raw -LiteralPath (Join-Path $root 'ModHelperData.cs')
$required=@{
    Name='Boss Archive'
    RepoOwner='sommerzz'
    RepoName='BTD6-BossArchive'
    Branch='main'
    DllName='BossArchive.dll'
    Author='sommerzz'
    Description=$null
    Version=$null
    WorksOnVersion=$null
}
foreach($key in $required.Keys){
    $value=$metadata.GetField($key).GetRawConstantValue()
    $match=[regex]::Match($source,('\b'+$key+'\s*=\s*"([^"\r\n]+)";[ \t]*[\r\n]'))
    if(!$value -or !$match.Success -or $value -cne $match.Groups[1].Value -or
       ($required[$key] -and $value -cne $required[$key])){
        throw "Invalid Mod Helper metadata for $key"
    }
}
$version=$metadata.GetField('Version').GetRawConstantValue()
$gameVersion=$metadata.GetField('WorksOnVersion').GetRawConstantValue()
if($version -notmatch '^\d+\.\d+\.\d+$' -or $gameVersion -notmatch '^\d+\.\d+(\.\d+)?$'){
    throw 'Invalid release or game version'
}
"Verified Mod Helper metadata for Boss Archive $version on BTD6 $gameVersion"
$catalog=$assembly.GetType('BossArchive.Catalog',$true)
$catalog.GetField('FileName').SetValue($null,(Join-Path $root 'bin\test-cache.json'))
$events=$catalog.GetMethod('Load').Invoke($null,$null)
& (Join-Path $PSScriptRoot 'verify-ranked.ps1') -Assembly $assembly -Events $events -Online:$Online
$filterType=$assembly.GetType('BossArchive.BossFilter',$true)
$selectBoss=$filterType.GetMethod('Select')
$names=@($events.boss | Sort-Object -Unique)
$years=@(0)+@($events.LocalStart.Year | Sort-Object -Unique)
foreach($tab in 0,1){
    foreach($year in $years){
        $filter=$filterType.GetConstructors()[0].Invoke(@($events,[int]$tab,[int]$year))
        $expected=@($events | Where-Object {
            (($_.source -eq 'Map only') -eq ($tab -eq 1)) -and (!$year -or $_.LocalStart.Year -eq $year)
        })
        $sum=0
        foreach($bossName in $names){
            $subset=$selectBoss.Invoke($filter,@($bossName.ToUpperInvariant()))
            $want=@($expected | Where-Object boss -eq $bossName)
            if($subset.Length -ne $want.Count -or ($subset | Where-Object boss -ne $bossName)){
                throw "Boss picker mismatch for $bossName in $year on tab $tab"
            }
            $sum+=$subset.Length
        }
        $allBosses=$selectBoss.Invoke($filter,[object[]]@(''))
        if($allBosses.Length -ne $expected.Count -or $sum -ne $expected.Count){throw 'All bosses count mismatch'}
    }
}
# The list passes only the events remaining after Hide wins.
$remaining=[Array]::CreateInstance($events.GetType().GetElementType(),$events.Length-1)
[array]::Copy($events,1,$remaining,0,$remaining.Length)
$visibleTab=[int]($events[0].source -eq 'Map only')
$filter=$filterType.GetConstructors()[0].Invoke(@($remaining,$visibleTab,0))
if($events[0].id -in $selectBoss.Invoke($filter,@($events[0].boss)).id){throw 'Hidden win reappeared'}
"Verified boss picker for $($names.Count) bosses, both tabs, year filters and hidden wins"
& (Join-Path $PSScriptRoot 'verify-progress.ps1') -Assembly $assembly -Events $events
$navType=$assembly.GetType('BossArchive.ArchiveNavigation',$true)
$locationType=$assembly.GetType('BossArchive.ArchiveLocation',$true)
$nav=[Activator]::CreateInstance($navType,$true)
$viewType=$assembly.GetType('BossArchive.ArchiveView',$true)
function New-ArchiveLocation([string]$name){
    $pageType=[Enum]::Parse($viewType,$name)
    [Activator]::CreateInstance($locationType,[object[]]@('preview',0,2025,3,[single]4.375,$true,'selected',$false,$pageType))
}
$view=New-ArchiveLocation Event
$child=New-ArchiveLocation List
$review=New-ArchiveLocation Review
if(!$view.BackToList -or $child.BackToList -or $review.BackToList){
    throw 'Back should return to the list only when the event was opened from that list'
}
function Assert-ArchiveStep([bool]$top,[bool]$busy,[bool]$visible,[string]$expected){
    $actual=$navType.GetMethod('Next').Invoke($nav,@($top,$busy,$visible)).ToString()
    if($actual -ne $expected){throw "Archive navigation expected $expected, got $actual"}
}
# A dialog over an open archive does not add a navigation level.
Assert-ArchiveStep $true $true $true None
Assert-ArchiveStep $true $false $true None
$navType.GetMethod('Suspend').Invoke($nav,(,$view))
Assert-ArchiveStep $false $false $true Wait
$navType.GetMethod('Suspend').Invoke($nav,(,$child))
Assert-ArchiveStep $false $false $false Wait
Assert-ArchiveStep $true $true $false Wait
Assert-ArchiveStep $true $false $false OpenChallenge
Assert-ArchiveStep $true $false $false Wait
Assert-ArchiveStep $true $true $true Wait
Assert-ArchiveStep $true $false $true Restore
if(![object]::ReferenceEquals($view,$nav.Pending)){throw 'Nested menu changed the archive location'}
if(!$nav.Pending.BackToList -or $nav.Pending.Offset -ne 4.375 -or !$nav.Pending.Elite -or
   $nav.Pending.Boss -ne 3 -or $nav.Pending.Year -ne 2025){
    throw 'The event page lost its return point or difficulty'
}
$navType.GetMethod('Clear').Invoke($nav,$null)
Assert-ArchiveStep $true $false $true None
# Direct return, then a new visit interrupted by a match or the main menu.
$navType.GetMethod('Suspend').Invoke($nav,(,$child))
Assert-ArchiveStep $true $false $true Restore
$navType.GetMethod('Clear').Invoke($nav,$null)
$navType.GetMethod('Suspend').Invoke($nav,(,$review))
Assert-ArchiveStep $false $false $true Wait
Assert-ArchiveStep $true $false $true Restore
if($nav.Pending.BackToList){throw 'A direct challenge review must return to Boss Challenge'}
$navType.GetMethod('Clear').Invoke($nav,$null)
$navType.GetMethod('Suspend').Invoke($nav,(,$view))
Assert-ArchiveStep $true $false $false OpenChallenge
$navType.GetMethod('Clear').Invoke($nav,$null)
Assert-ArchiveStep $true $false $false None
Assert-ArchiveStep $true $false $true None
'Archive return state verified'
$scrollType=$assembly.GetType('BossArchive.ArchiveScroll',$true)
$scroll=[Activator]::CreateInstance($scrollType,$true)
$resetScroll=$scrollType.GetMethod('Reset')
$wheelInput=$scrollType.GetMethod('Wheel')
$advance=$scrollType.GetMethod('Advance')
$resetScroll.Invoke($scroll,@(286,[single](0)))
$wheelInput.Invoke($scroll,@([single](-0.25)))
[void]$advance.Invoke($scroll,@([single](1/60)))
if($scroll.Offset -le 0 -or $scroll.Offset -ge 0.0875){throw 'No continuous motion for fractional wheel input'}
$wheelInput.Invoke($scroll,@([single](-1)))
[void]$advance.Invoke($scroll,@([single](1/60)))
$before=$scroll.Offset
$wheelInput.Invoke($scroll,@([single](0.05)))
[void]$advance.Invoke($scroll,@([single](1/60)))
if($scroll.Offset -ge $before){throw 'Wheel did not reverse immediately'}
foreach($rate in 30,60,120){
    $resetScroll.Invoke($scroll,@(286,[single](0)))
    $wheelInput.Invoke($scroll,@([single](-1)))
    for($i=0;$i -lt $rate/10;$i++){[void]$advance.Invoke($scroll,@([single](1/$rate)))}
    if([math]::Abs($scroll.Offset-0.35*(1-[math]::Exp(-1.6))) -gt 0.001){throw "Scroll depends on frame rate $rate"}
    [void]$advance.Invoke($scroll,@([single]1))
    if([math]::Abs($scroll.Offset-0.35) -gt 0.001){throw 'Unexpected travel per wheel notch'}
}
$resetScroll.Invoke($scroll,@(286,[single](4.375)))
$scrollType.GetMethod('Page').Invoke($scroll,@(1))
[void]$advance.Invoke($scroll,@([single](1)))
if($scroll.Offset -ne 9.375){throw 'Page arrow lost fractional position'}
$resetScroll.Invoke($scroll,@(286,[single](0)))
foreach($i in 1..40){$wheelInput.Invoke($scroll,@([single](-120)))}
[void]$advance.Invoke($scroll,@([single](1)))
if($scroll.Offset -ne 2){throw 'Excess wheel motion queued'}
$visible=$scrollType.GetField('VisibleRows').GetRawConstantValue()
$pool=$scrollType.GetField('PoolSize').GetRawConstantValue()
foreach($count in 0,1,4,5,6,8,9,251,286){
    $resetScroll.Invoke($scroll,@($count,[single](9999)))
    if($scroll.Offset -ne [math]::Max(0,$count-$visible)){throw 'Scroll did not clamp to filtered list'}
    for($i=0;$i -lt $count;$i++){
        $resetScroll.Invoke($scroll,@($count,[single]($i+0.75)))
        $end=[math]::Min($count,[math]::Ceiling($scroll.Offset)+$visible)
        if($scroll.First -lt 0 -or $scroll.First -gt $scroll.Offset -or $scroll.First+$pool -lt $end){
            throw "Missing visible rows at $($scroll.Offset) of $count"
        }
    }
    $resetScroll.Invoke($scroll,@($count,[single](0)))
    $wheelInput.Invoke($scroll,@([single](20)))
    [void]$advance.Invoke($scroll,@([single](1)))
    if($scroll.Offset -ne 0){throw 'Wheel exceeded top of list'}
}
'Continuous scrolling, direction, frame rates, position restore and row pool verified'
$noticeType=$assembly.GetType('BossArchive.TierNotices',$true)
foreach($attempt in 1..2){
    $notices=[Activator]::CreateInstance($noticeType,$true)
    foreach($tier in 1..5){
        $first=$noticeType.GetMethod('First')
        if(!$first.Invoke($notices,@($tier)) -or $first.Invoke($notices,@($tier))){throw 'Wrong tier notification count'}
        foreach($paid in $false,$true){
            $popup=$noticeType.GetMethod('UsePlayOn').Invoke($null,@($tier,$paid))
            if($popup -ne ($paid -and $tier -lt 5)){throw "Unexpected Play On at tier $tier"}
        }
    }
}
'Tier notifications, duplicate callbacks and replay behavior verified'
$planType=$assembly.GetType('BossArchive.RewardPlan',$true)
$ledger=$assembly.GetType('BossArchive.ClaimLedger',$true)
$progress=$assembly.GetType('BossArchive.ArchiveProgress',$true)
$matchesProgress=$progress.GetMethod('Matches')
$initialFilter=$progress.GetMethod('InitialFilter')
$initialHide=$progress.GetMethod('InitialHide')
foreach($mode in 0..3){
    foreach($enabled in $false,$true){
        $normalFilter=$initialHide.Invoke($null,@($enabled,$mode,$false))
        $eliteFilter=$initialHide.Invoke($null,@($enabled,$mode,$true))
        if($normalFilter -ne ($enabled -and $mode -in 0,1) -or
           $eliteFilter -ne ($enabled -and $mode -in 0,2)){
            throw "Wrong filter migration for mode $mode"
        }
    }
}
foreach($wonNormal in $false,$true){
    foreach($wonElite in $false,$true){
        $won=$wonNormal -or $wonElite
        $expected=@($true,$won,$wonNormal,$wonElite,(!$won),(!$wonNormal),(!$wonElite))
        foreach($i in 0..6){
            if($matchesProgress.Invoke($null,@([int]$i,$wonNormal,$wonElite)) -ne $expected[$i]){
                throw "Wrong progress filter $i for Normal=$wonNormal and Elite=$wonElite"
            }
        }
        foreach($checks in 0..3){
            $migrated=$initialFilter.Invoke($null,@([bool]($checks -band 1),[bool]($checks -band 2)))
            if($migrated -ne @(0,5,6,4)[$checks]){
                throw "Wrong migration of win checkboxes $checks"
            }
        }
    }
}
$testEvents=[Array]::CreateInstance($events.GetType().GetElementType(),2)
foreach($i in 0..1){
    $testEvents[$i]=[Activator]::CreateInstance($events.GetType().GetElementType(),$true)
    $testEvents[$i].id='event'+($i+1)
}
$snapshot=$progress.GetMethod('Snapshot')
[string]$fixture=Join-Path $root ('bin\test-claims-'+[guid]::NewGuid().ToString('N'))
$keys=@{}
try{
    $record=$progress.GetMethod('Record')
    $cleared=$progress.GetMethod('Cleared')
    $normal=@($fixture,'profile1','event1',$false)
    $elite=@($fixture,'profile1','event1',$true)
    $marker=$ledger.GetMethod('Key').Invoke($null,@('profile1','event1',$false,5))
    foreach($tier in 1..4){$record.Invoke($null,$normal+@($tier))}
    if($cleared.Invoke($null,$normal)){throw 'Incomplete run marked as cleared'}
    foreach($attempt in 1..2){$record.Invoke($null,$normal+@(5))}
    $marks=$snapshot.Invoke($null,@($fixture,'profile1',$testEvents))
    if($marks.Count -ne 1 -or !$marks['event1'].Item1 -or $marks['event1'].Item2){throw 'Wrong list badges for Normal clear'}
    if($snapshot.Invoke($null,@($fixture,'profile2',$testEvents)).Count -ne 0){throw 'List included another profile'}
    if(!$cleared.Invoke($null,$normal) -or $cleared.Invoke($null,$elite) -or
       $cleared.Invoke($null,@($fixture,'profile2','event1',$false)) -or
       $cleared.Invoke($null,@($fixture,'profile1','event2',$false)) -or
       $ledger.GetMethod('Status').Invoke($null,@($fixture,$marker)) -ne 0){
        throw 'Clear must be specific to one profile, event and difficulty and leave rewards available'
    }
    foreach($eliteMode in $false,$true){
        $money=if($eliteMode){100,100,150,200,250}else{50,50,75,100,125}
        $trophies=if($eliteMode){0,0,5,15,50}else{0,0,0,5,25}
        $powers=if($eliteMode){'CashDrop','SuperMonkeyStorm','MonkeyBoost'}else{'MoabMine','BananaFarmer','TechBot'}
        $instas=if($eliteMode){0,0,0,3,4}else{0,0,0,2,3}
        foreach($tier in 1..5){
            $plan=$planType.GetMethod('For').Invoke($null,@($tier,$eliteMode,$false))
            $ce=$planType.GetMethod('For').Invoke($null,@($tier,$eliteMode,$true))
            $expected=if($tier -lt 5){0}elseif($eliteMode){70}else{35}
            $power=if($tier -ge 3){$powers[$tier-3]}else{$null}
            if($plan.Money -ne $money[$tier-1] -or $plan.Trophies -ne $trophies[$tier-1] -or
                $plan.Badge -ne ($tier -eq 5) -or $plan.Insta -ne $instas[$tier-1] -or
                $plan.Power -ne $power -or $plan.Collection -ne 0 -or $ce.Collection -ne $expected){
                throw "Wrong rewards at tier $tier Elite=$eliteMode"
            }
            foreach($who in 'profile1','profile2'){
                foreach($eventId in 'event1','event2'){
                    $key=$ledger.GetMethod('Key').Invoke($null,@($who,$eventId,$eliteMode,$tier))
                    $pair=[string[]]@($fixture,$key)
                    if($keys.ContainsKey($key) -or $ledger.GetMethod('Status').Invoke($null,$pair) -ne 0){throw 'Overlapping reward keys'}
                    $keys[$key]=$true
                    if(!$ledger.GetMethod('Reserve').Invoke($null,$pair) -or $ledger.GetMethod('Reserve').Invoke($null,$pair) -or
                        $ledger.GetMethod('Status').Invoke($null,$pair) -ne -1){throw 'Duplicate reservation'}
                    if($who -eq 'profile1' -and $eventId -eq 'event1' -and $eliteMode -and $cleared.Invoke($null,$elite)){
                        throw 'Lower tiers or an interrupted tier 5 claim counted as an Elite win'
                    }
                    $ledger.GetMethod('Complete').Invoke($null,$pair)
                    if($ledger.GetMethod('Status').Invoke($null,$pair) -ne 1 -or $ledger.GetMethod('Reserve').Invoke($null,$pair)){throw 'Duplicate claim'}
                }
            }
        }
    }
    if(!$cleared.Invoke($null,$normal) -or !$cleared.Invoke($null,$elite)){throw 'Missing legacy Elite clear'}
    $marks=$snapshot.Invoke($null,@($fixture,'profile1',$testEvents))
    if($marks.Count -ne 2 -or !$marks['event1'].Item2 -or !$marks['event2'].Item1){throw 'Legacy clears missing in list'}
    'Win filter migration, 28 progress filter cases and per-profile list badges verified'
    "Verified completion markers, legacy clears, all tier plans and $($keys.Count) independent claim keys"
}finally{
    if(Test-Path -LiteralPath $fixture){
        if($marker){[IO.File]::Delete((Join-Path $fixture "$marker.clear"))}
        foreach($key in $keys.Keys){[IO.File]::Delete((Join-Path $fixture "$key.claim"))}
        [IO.Directory]::Delete($fixture)
    }
}
if($events.Count -lt 286){throw 'Missing embedded catalog'}
$ids=@{}
$defaults=0
$limited=0
$previous=[long]::MaxValue
foreach($e in $events){
    if($ids.ContainsKey($e.id) -or $e.start -gt $previous -or !$e.boss -or !$e.map -or !$e.Dates -or !$e.Title){throw "Invalid row $($e.id)"}
    $ids[$e.id]=$true
    $previous=$e.start
    if($e.source -eq 'Map only'){
        if($e.HasRules -or $e.RuleLabel -ne 'Map only' -or $e.normal -or $e.elite){throw "Unexpected rules $($e.id)"}
        continue
    }
    if(!$e.HasRules -or $e.RuleLabel -ne 'Event rules'){throw "Unexpected event classification $($e.id)"}
    foreach($r in $e.normal,$e.elite){
        if($r.map -cne $e.map -or $r.roundSets -notcontains 'default'){throw "Incomplete event metadata $($e.id)"}
        if(!$r.GetType().GetMethod("Valid").Invoke($r,$null) -or !$r._towers.Count -or $r._bloonModifiers.bossSpeedMultiplier -le 0){throw "Bad rules $($e.id)"}
        if($r.maxTowers -in 9999,-1){
            if($r.GameMaxTowers -ne -1){throw "Unexpected default on $($e.id)"}
            $defaults++
        }else{
            if($r.GameMaxTowers -ne $r.maxTowers){throw "Changed Max Monkeys limit on $($e.id)"}
            $limited++
        }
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
"Max Monkeys verified for $defaults defaults and $limited explicit limits"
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
    $missing=$events[0].id
    $cacheTest=Join-Path $root ('bin\test-update-'+[guid]::NewGuid().ToString('N')+'.json')
    $catalog.GetField('FileName').SetValue($null,$cacheTest)
    $partial=[Array]::CreateInstance($events.GetType().GetElementType(),$events.Length-1)
    [array]::Copy($events,1,$partial,0,$partial.Length)
    try {
        $new=$catalog.GetMethod('Refresh').Invoke($null,(,$partial)).GetAwaiter().GetResult()
        if($new.Length -lt $events.Length -or $missing -notin $new.id){throw 'Online merge failed'}
        $disk=Get-Content -Raw -LiteralPath $cacheTest | ConvertFrom-Json
        $restored=@($disk | Where-Object id -eq $missing)
        if($restored.Count -ne 1 -or !$restored[0].normal._towers -or !$restored[0].elite._towers){throw 'New rules were not persisted'}
        $again=$catalog.GetMethod('Load').Invoke($null,$null)
        if($again.Length -ne $new.Length -or @($again | Where-Object id -eq $missing).Count -ne 1){throw 'Cache reload failed'}
        "Refresh and cache verified: $($new.Length) events. Recovered $missing"
    } finally {
        [IO.File]::Delete($cacheTest)
        [IO.File]::Delete("$cacheTest.tmp")
    }
}

