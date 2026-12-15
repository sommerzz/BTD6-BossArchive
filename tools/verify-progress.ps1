param([Reflection.Assembly]$Assembly,[object]$Events)
$ErrorActionPreference='Stop'
$codec=$Assembly.GetType('BossArchive.ProgressCopy',$true)
$ledger=$Assembly.GetType('BossArchive.ClaimLedger',$true)
$progress=$Assembly.GetType('BossArchive.ArchiveProgress',$true)
$read=$codec.GetMethod('Merge')
$local=$codec.GetMethod('MergeLocal')
$encode=$codec.GetMethod('Encode')
$owner='test-player'
$boss=$Events | Where-Object { $_.boss -eq 'dreadbloon' -and $_.n -eq 37 } | Select-Object -First 1
if(!$boss){throw 'Missing Dreadbloon #37'}
$id=$boss.id
[string]$a=Join-Path (Split-Path $PSScriptRoot) ('bin/test-desktop-'+[guid]::NewGuid().ToString('N'))
[string]$b=Join-Path (Split-Path $PSScriptRoot) ('bin/test-laptop-'+[guid]::NewGuid().ToString('N'))
[string]$c=Join-Path (Split-Path $PSScriptRoot) ('bin/test-conflict-'+[guid]::NewGuid().ToString('N'))
function New-TestCopy([string]$user){
    [Activator]::CreateInstance($codec,[object[]]@($user))
}
try{
    # Recreate a pre-1.1.6 victory on A, a win without rewards on B, and an interrupted claim.
    foreach($tier in 1..5){
        $key=$ledger.GetMethod('Key').Invoke($null,@($owner,$id,$false,$tier))
        if(!$ledger.GetMethod('Reserve').Invoke($null,@($a,$key))){throw 'Fixture reservation failed'}
        $ledger.GetMethod('Complete').Invoke($null,@($a,$key))
    }
    $blocked=$ledger.GetMethod('Key').Invoke($null,@($owner,$id,$true,1))
    [void]$ledger.GetMethod('Reserve').Invoke($null,@($a,$blocked))
    $progress.GetMethod('Record').Invoke($null,@($b,$owner,$id,$true,5))
    $desktop=New-TestCopy $owner
    if($local.Invoke($desktop,@($a,$Events)) -ne 0){throw 'Spurious import'}
    $payload=$encode.Invoke($desktop,$null)
    $other=New-TestCopy 'second-player'
    if($read.Invoke($other,@($payload)) -or $other.Count){throw 'Cross-profile import'}
    $laptop=New-TestCopy $owner
    foreach($bad in @('BA1.!','unknown',($payload.Substring(0,30)+'Xx'+$payload.Substring(32)),('x'*17000))){
        if($read.Invoke($laptop,@($bad)) -or $laptop.Count){throw 'Malformed profile data accepted'}
    }
    if(!$read.Invoke($laptop,@($payload)) -or $local.Invoke($laptop,@($b,$Events)) -ne 6){
        throw 'Profile records did not arrive on B'
    }
    foreach($tier in 1..5){
        $key=$ledger.GetMethod('Key').Invoke($null,@($owner,$id,$false,$tier))
        if($ledger.GetMethod('Status').Invoke($null,@($b,$key)) -ne 1 -or
           $ledger.GetMethod('Reserve').Invoke($null,@($b,$key))){throw "Duplicate payout possible at tier $tier"}
    }
    if($ledger.GetMethod('Status').Invoke($null,@($b,$blocked)) -ne -1){throw 'Interrupted claim lost'}
    if(!$progress.GetMethod('Cleared').Invoke($null,@($b,$owner,$id,$false))){throw 'Legacy win was not restored'}
    $conflict=New-TestCopy $owner
    $last=$ledger.GetMethod('Key').Invoke($null,@($owner,$id,$false,5))
    [void]$ledger.GetMethod('Reserve').Invoke($null,@($c,$last))
    if(!$read.Invoke($conflict,@($payload)) -or $local.Invoke($conflict,@($c,$Events)) -ne 6 -or
       !$progress.GetMethod('Cleared').Invoke($null,@($c,$owner,$id,$false)) -or
       $ledger.GetMethod('Status').Invoke($null,@($c,$last)) -ne -1){throw 'Unsafe interrupted claim merge'}
    $merged=$encode.Invoke($laptop,$null)
    $again=New-TestCopy $owner
    if(!$read.Invoke($again,@($merged)) -or $local.Invoke($again,@($a,$Events)) -ne 1 -or
       !$progress.GetMethod('Cleared').Invoke($null,@($a,$owner,$id,$true))){throw 'Win without rewards missing on A'}
    $free=$ledger.GetMethod('Key').Invoke($null,@($owner,$id,$true,5))
    if($ledger.GetMethod('Status').Invoke($null,@($a,$free)) -ne 0){throw 'Unclaimed reward was consumed'}
    if(!$read.Invoke($again,@($payload)) -or $local.Invoke($again,@($a,$Events)) -ne 0 -or
       $encode.Invoke($again,$null) -cne $merged){throw 'Old copy changed merged progress'}
    'Profile copy verified across two simulated PCs for Dreadbloon #37, including legacy and interrupted claims'
    $prize=$ledger.GetMethod('PlacementKey')
    $paid=$prize.Invoke($null,@($owner,$id,$false))
    $interrupted=$prize.Invoke($null,@($owner,$id,$true))
    if($paid -eq $prize.Invoke($null,@('another-player',$id,$false)) -or
       $paid -eq $prize.Invoke($null,@($owner,'another-event',$false)) -or
       !$ledger.GetMethod('Reserve').Invoke($null,@($a,$paid)) -or
       !$ledger.GetMethod('Reserve').Invoke($null,@($a,$interrupted))){throw 'Placement identity collision'}
    $ledger.GetMethod('Complete').Invoke($null,@($a,$paid))
    if($ledger.GetMethod('Reserve').Invoke($null,@($a,$paid)) -or
       $local.Invoke($again,@($a,$Events)) -ne 0 -or
       !$read.Invoke($laptop,@($encode.Invoke($again,$null))) -or
       $local.Invoke($laptop,@($b,$Events)) -ne 2 -or
       $local.Invoke($laptop,@($b,$Events)) -ne 0 -or
       $ledger.GetMethod('Status').Invoke($null,@($b,$paid)) -ne 1 -or
       $ledger.GetMethod('Status').Invoke($null,@($b,$interrupted)) -ne -1 -or
       $ledger.GetMethod('Reserve').Invoke($null,@($b,$paid)) -or
       $ledger.GetMethod('Reserve').Invoke($null,@($b,$interrupted)) -or
       $ledger.GetMethod('Status').Invoke($null,@($b,$free)) -ne 0){throw 'Unsafe placement claim merge'}
    'Verified separate placement claims and duplicate prevention on two simulated PCs'
}finally{
    foreach($dir in $a,$b,$c){
        if([IO.Directory]::Exists($dir)){
            foreach($file in [IO.Directory]::EnumerateFiles($dir)){
                if([IO.Path]::GetFileName($file) -match '^[0-9A-F]{64}\.(clear|claim)$'){[IO.File]::Delete($file)}
            }
            [IO.Directory]::Delete($dir)
        }
    }
}
