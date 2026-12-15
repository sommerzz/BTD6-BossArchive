$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$source='ProfileProgress.cs','ProgressCopy.cs','RewardPlan.cs','ArchiveProgress.cs','tools/ProfileCopyFixture.cs'
Add-Type -Path ($source | ForEach-Object { Join-Path $root $_ })
[BossArchive.ProfileCopyFixture]::Run()
'Verified simulated map isolation, unknown data, missing saves, repeat saves and rollback'
