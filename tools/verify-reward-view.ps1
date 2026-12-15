$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$source='TierRewardView.cs','RewardPlan.cs','tools/RewardViewFixture.cs'
Add-Type -Path ($source | ForEach-Object { Join-Path $root $_ })
[BossArchive.RewardViewFixture]::Run()
'Verified native reward menu routing in simulated solo and co-op runs, retries, replay, victory and cancellation'
