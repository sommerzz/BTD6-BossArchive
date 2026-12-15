param([Reflection.Assembly]$Assembly,[object]$Events,[switch]$Online)
$ErrorActionPreference='Stop'
$store=$Assembly.GetType('BossArchive.RankStore',$true)
$scoreType=$Assembly.GetType('BossArchive.RankedScore',$true)
$boardType=$Assembly.GetType('BossArchive.RankBoard',$true)
[string]$dir=Join-Path (Split-Path $PSScriptRoot) ('bin/test-rank-'+[guid]::NewGuid().ToString('N'))
function Get-Board([string]$id,[bool]$elite){
    $event=$null
    foreach($row in $Events){if($row.id -eq $id){$event=$row;break}}
    if(!$event){throw "Missing $id"}
    $store.GetMethod('Get').Invoke($null,@($event,$elite))
}
function New-Score([long]$value,[long]$time=0){
    $scoreType.GetConstructors()[0].Invoke(@('You',5,$value,$time))
}
try{
    $store.GetMethod('Load').Invoke($null,@($dir))
    $full=0;$partial=0;$tails=0;$total=0
    foreach($event in $Events){
        foreach($elite in $false,$true){
            $board=$store.GetMethod('Get').Invoke($null,@($event,$elite))
            if($event.source -ne 'Open Data'){
                if($board){throw 'Unconfirmed rules offered as ranked'}
                continue
            }
            if(!$board -or !$boardType.GetMethod('Valid').Invoke($board,$null) -or $board.Elite -ne $elite -or $board.Id -ne $event.id){throw "Invalid board $($event.id)"}
            if($board.Rows.Length -eq 1000){$full++}else{$partial++}
            if($board.Thousandth){$tails++}
            $total+=$board.Rows.Length
            if($boardType.GetMethod('Position').Invoke($board,@($board.Rows[0])) -ne 1 -or $boardType.GetMethod('Placement').Invoke($board,@($board.Rows[0])) -notmatch '^Tied #1 '){throw 'Tied rank failure'}
        }
    }
    if($full -lt 26 -or $total -lt 27825 -or $full+$tails -lt 36){throw 'Incomplete seed'}
    $time=Get-Board 'Diamondback9_mx9p70l0' $false
    $cash=Get-Board 'msi6n2qi' $false
    $tiers=Get-Board 'Phayze32_mwnzqnmn' $true
    if($time.Rows[0].Value -ne 133934 -or $scoreType.GetMethod('Display').Invoke($time.Rows[0],@('GameTime')) -ne '2:13.934'){throw 'Wrong time column'}
    if($cash.Rows[0].Value -ne 133880 -or $cash.Thousandth.Value -ne 480915 -or $boardType.GetMethod('Placement').Invoke($cash,@((New-Score 480916 1))) -ne 'Outside top 1,000'){throw 'Wrong partial board cutoff'}
    if($boardType.GetMethod('Placement').Invoke($cash,@((New-Score 480914 1))) -notmatch 'partial'){throw 'Uncertain rank displayed as exact'}
    if($tiers.Rows[0].Value -ne 39 -or $boardType.GetMethod('Position').Invoke($tiers,@((New-Score 39 1))) -ne 1 -or $boardType.GetMethod('Position').Invoke($tiers,@((New-Score 39 2000000))) -le 1){throw 'Incorrect tier or time tiebreak'}
    if($boardType.GetMethod('Position').Invoke($time,@((New-Score 130000))) -ne 1 -or $boardType.GetMethod('Placement').Invoke($time,@((New-Score 9999999))) -ne 'Outside top 1,000'){throw 'Boundary ranking'}
    if($boardType.GetMethod('Target').Invoke($time,@((New-Score 133935))) -notmatch '0:00.002' -or
       $boardType.GetMethod('Target').Invoke($cash,@((New-Score 133881 1))) -notmatch '\$1$'){throw 'Incorrect improvement target'}
    foreach($i in 10,50,100,1000){
        $at=$time.Rows[$i-1]
        if($boardType.GetMethod('Position').Invoke($time,@($at)) -gt $i){throw "Incorrect cutoff $i"}
    }
    $bracket=$boardType.GetMethod('RewardBracket')
    $plan=$Assembly.GetType('BossArchive.RewardPlan',$true).GetMethod('Placement')
    $sampleRows=[Array]::CreateInstance($scoreType,1000)
    foreach($i in 1..1000){$sampleRows[$i-1]=New-Score ($i*1000)}
    $ctor=$boardType.GetConstructors()[0]
    $complete=$ctor.Invoke(@('sample',$false,'GameTime',$sampleRows,$null))
    foreach($test in @(@(1,10),@(10,10),@(11,50),@(50,50),@(51,100),@(100,100),@(101,1000),@(1000,1000),@(1001,0))){
        $place,$expected=$test
        if($bracket.Invoke($complete,@((New-Score ($place*1000)))) -ne $expected){throw "Wrong prize for tie at $place"}
    }
    $prefix=[Array]::CreateInstance($scoreType,25)
    [Array]::Copy($sampleRows,$prefix,25)
    $short=$ctor.Invoke(@('sample',$false,'GameTime',$prefix,$null))
    $unfinished=$scoreType.GetConstructors()[0].Invoke(@('You',4,1L,0L))
    if($bracket.Invoke($short,@((New-Score 25000))) -ne 50 -or
       $bracket.Invoke($short,@((New-Score 25001))) -ne 0 -or
       $bracket.Invoke($complete,@($unfinished)) -ne 0 -or
       $bracket.Invoke($complete,@((New-Score 0))) -ne 0 -or
       $bracket.Invoke($cash,@((New-Score 480914 1))) -ne 1000 -or
       $bracket.Invoke($cash,@((New-Score 480916 1))) -ne 0 -or
       $bracket.Invoke($cash,@((New-Score 1 0))) -ne 0 -or
       $bracket.Invoke($tiers,@((New-Score 39 1))) -ne 10){throw 'Unsafe partial or invalid placement award'}
    foreach($test in @(@(10,500,30,40,4),@(50,450,25,30,3),@(100,400,20,25,3),@(1000,300,10,15,2))){
        $place,$money,$normal,$hard,$insta=$test
        foreach($elite in $false,$true){
            $reward=$plan.Invoke($null,@($place,$elite))
            $trophies=if($elite){$hard}else{$normal}
            $power=if($place -le 50){'CashDrop'}else{$null}
            if($reward.Money -ne $money -or $reward.Trophies -ne $trophies -or $reward.Insta -ne $insta -or
               $reward.Power -ne $power -or $reward.Badge -or $reward.Collection){throw "Wrong top $place prize"}
        }
    }
    if($plan.Invoke($null,@(0,$false))){throw 'Prize awarded outside the top 1,000'}
    'Verified placement prizes, tied cutoffs, missing results and incomplete runs'
    $save=$store.GetMethod('Save');$read=$store.GetMethod('Read')
    foreach($ms in 150000,140000,170000){$null=$save.Invoke($null,@('user1',$time,(New-Score $ms)))}
    $saved=$read.Invoke($null,@('user1',$time))
    if($saved.Best.Value -ne 140000 -or $saved.Last.Value -ne 170000 -or $read.Invoke($null,@('user2',$time)) -or
       $read.Invoke($null,@('user1',(Get-Board $time.Id $true))) -or $read.Invoke($null,@('user1',$cash))){throw 'Personal record isolation'}
    $listType=[System.Collections.Generic.List[int]].GetGenericTypeDefinition().MakeGenericType($scoreType)
    $rows=[Activator]::CreateInstance($listType)
    [string]$missing=@{k=$boardType.GetMethod('PathFor').Invoke($time,@(2));s=200;b=@{success=$true;body=@()}}|ConvertTo-Json -Compress
    if($boardType.GetMethod('Append').Invoke($time,@($missing,1,$rows)) -ne 0 -or $listType.GetProperty('Count').GetValue($rows)){throw 'Skipped a leaderboard page'}
    [string]$bad=@{k=$boardType.GetMethod('PathFor').Invoke($time,@(1));s=200;b=@{success=$true;body=@(@{displayName='Test';scoreParts=@(@{name='Boss Tier';score=5},@{name='Least Cash';type='number';score=10})})}}|ConvertTo-Json -Depth 9 -Compress
    $rejected=$false
    try{$null=$boardType.GetMethod('Append').Invoke($time,@($bad,1,$rows))}catch{$rejected=$true}
    if(!$rejected -or $listType.GetProperty('Count').GetValue($rows)){throw 'Accepted an invalid time score'}
    "Historical Ranked verified: $total consecutive results, $full full and $partial partial boards, $tails additional cutoffs"
    if($Online){
        # Remove only the test process's in-memory seed to simulate a new event.
        $field=$store.GetField('boards','Static,NonPublic')
        $field.FieldType.GetMethod('Clear').Invoke($field.GetValue($null),$null)
        $sample=[Array]::CreateInstance($Events.GetType().GetElementType(),1)
        $sample[0]=$Events|Where-Object id -eq 'Diamondback9_mx9p70l0'|Select-Object -First 1
        $store.GetMethod('Refresh').Invoke($null,(,$sample)).Wait()
        if(@(Get-ChildItem -LiteralPath $dir -Filter '*.board.json').Count -ne 2){throw ('Did not archive both boards: '+$store.GetProperty('Warning').GetValue($null))}
        foreach($path in Get-ChildItem -LiteralPath $dir -Filter '*.board.json'){
            $downloaded=[System.Text.Json.JsonSerializer]::Deserialize([IO.File]::ReadAllText($path.FullName),$boardType,[System.Text.Json.JsonSerializerOptions]$null)
            if(!$boardType.GetMethod('Valid').Invoke($downloaded,$null) -or $downloaded.Rows.Length -ne 1000){throw 'Online results incomplete'}
        }
        $store.GetMethod('Load').Invoke($null,@($dir))
        if(!$read.Invoke($null,@('user1',$time)) -or !(Get-Board $time.Id $true)){throw 'Cache reload failed'}
        'Verified online download, persistence and reload of both solo leaderboards'
    }
}finally{
    if([IO.Directory]::Exists($dir)){
        foreach($file in [IO.Directory]::EnumerateFiles($dir,'*.board.json')){[IO.File]::Delete($file)}
        $records=Join-Path $dir 'Records'
        if([IO.Directory]::Exists($records)){
            foreach($file in [IO.Directory]::EnumerateFiles($records,'*.json')){[IO.File]::Delete($file)}
            [IO.Directory]::Delete($records)
        }
        [IO.Directory]::Delete($dir)
    }
}
