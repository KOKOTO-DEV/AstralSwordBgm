param(
 [Parameter(Mandatory=$true)][string]$GameDir,
 [string]$OutDir=(Join-Path $PSScriptRoot 'dist')
)
$ErrorActionPreference='Stop'
$GameDir=(Resolve-Path -LiteralPath $GameDir).Path
[IO.Directory]::CreateDirectory($OutDir)|Out-Null
$OutDir=(Resolve-Path -LiteralPath $OutDir).Path
$stage=Join-Path $OutDir ('.build-'+[guid]::NewGuid().ToString('N'))
$package=Join-Path $stage 'package'
$pluginDest=Join-Path $package 'BepInEx/plugins/AstralSwordBgm'
[IO.Directory]::CreateDirectory($pluginDest)|Out-Null
$bin=Join-Path $stage 'bin'
dotnet build (Join-Path $PSScriptRoot 'Plugin/AstralSwordBgm.csproj') -c Release --output $bin "-p:GameDir=$GameDir" "-p:BaseIntermediateOutputPath=$stage/obj/"
if($LASTEXITCODE -ne 0){throw 'Plugin build failed'}
Copy-Item -LiteralPath (Join-Path $bin 'AstralSwordBgm.dll') -Destination $pluginDest
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Assets/hero.wav') -Destination $pluginDest
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '읽어주세요.txt') -Destination $package
$zip=Join-Path $OutDir 'AstralSwordBgm-1.0.0.zip'
Compress-Archive -Path (Join-Path $package '*') -DestinationPath $zip -Force
$dllHash=(Get-FileHash -LiteralPath (Join-Path $pluginDest 'AstralSwordBgm.dll')).Hash
$wavHash=(Get-FileHash -LiteralPath (Join-Path $pluginDest 'hero.wav')).Hash
$setup=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Installer/Setup.cs') -Raw
$setup=[regex]::Replace($setup,'static readonly string\[\] Hashes=\{.*?\};',('static readonly string[] Hashes={"'+$dllHash+'","'+$wavHash+'"};'))
$generated=Join-Path $stage 'Setup.cs'
[IO.File]::WriteAllText($generated,$setup,[Text.UTF8Encoding]::new($true))
$csc=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$exe=Join-Path $OutDir 'AstralSwordBgm-1.0.0-Setup.exe'
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$exe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll "/resource:$zip,payload.zip" $generated
if($LASTEXITCODE -ne 0){throw 'Installer build failed'}
$check=Start-Process -FilePath $exe -ArgumentList '--verify' -WindowStyle Hidden -Wait -PassThru
if($check.ExitCode -ne 0){throw 'Installer embedded-file verification failed'}
Get-FileHash -LiteralPath $zip,$exe | Format-Table Path,Hash -AutoSize
