param(
    $Game = 'C:\Program Files (x86)\Steam\steamapps\common\BloonsTD6',
    $Compiler = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe',
    $Runtime = 'C:\Program Files\dotnet\shared\Microsoft.NETCore.App\6.0.36'
)
$ErrorActionPreference='Stop'
$bin=Join-Path $PSScriptRoot 'bin'
[void][IO.Directory]::CreateDirectory($bin)
$gzip=[IO.Compression.GZipStream]::new([IO.File]::Create("$bin\bosses.gz"),[IO.Compression.CompressionLevel]::Optimal)
try {
    $bytes=[IO.File]::ReadAllBytes("$PSScriptRoot\archive.json")
    $gzip.Write($bytes,0,$bytes.Length)
} finally { $gzip.Dispose() }
$refs=Get-ChildItem $Runtime -Filter '*.dll' | Where-Object { $_.Name -match '^(System\.(?!.*Native\.dll)|netstandard)' } | ForEach-Object { '/reference:'+$_.FullName }
$refs+='/reference:'+"$Game\Mods\Btd6ModHelper.dll"
$refs+= @('MelonLoader','0Harmony','Il2CppInterop.Runtime') | ForEach-Object { "/reference:$Game\MelonLoader\net6\$_.dll" }
$refs+= @('Assembly-CSharp','Il2Cppmscorlib','Il2CppNinjaKiwi.Common','Il2CppNinjaKiwi.Localization','UnityEngine.CoreModule','UnityEngine.InputLegacyModule','UnityEngine.UIModule','UnityEngine.UI','Unity.TextMeshPro','UnityEngine.TextRenderingModule','UnityEngine.AnimationModule','UnityEngine.AudioModule') | ForEach-Object { "/reference:$Game\MelonLoader\Il2CppAssemblies\$_.dll" }
$src=(Get-ChildItem $PSScriptRoot -Filter '*.cs').FullName
$refs+='/reference:'+"$Game\MelonLoader\Il2CppAssemblies\Unity.ResourceManager.dll"
$refs+="/resource:$PSScriptRoot\solo.json.gz,solo.json.gz"
$refs+='/reference:'+"$Game\MelonLoader\Il2CppAssemblies\Il2CppNinjaKiwi.LiNK.Client.dll"
$refs+='/reference:'+"$Game\MelonLoader\Il2CppAssemblies\Il2CppNinjaKiwi.LiNK.dll"
& $Compiler /nologo /noconfig /nostdlib+ /target:library /optimize+ /deterministic+ /langversion:10.0 /utf8output /codepage:65001 "/resource:$bin\bosses.gz,bosses.gz" "/out:$bin\BossArchive.dll" @refs @src
if($LASTEXITCODE -ne 0){ throw "Build failed" }

