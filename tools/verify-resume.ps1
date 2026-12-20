$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$source='ArchiveResume.cs','ArchiveCoopSelection.cs','RankBoard.cs','Catalog.cs','ArchiveChallenge.cs','tools/ResumeFixture.cs','tools/LobbyFixture.cs'
Add-Type -Path ($source | ForEach-Object { Join-Path $root $_ })
[BossArchive.ResumeFixture]::Run((Join-Path $root 'archive.json'))
