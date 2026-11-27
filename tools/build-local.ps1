param([string]$GameDir = 'D:\steam\steamapps\common\Slay the Spire 2')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$managedDir = Join-Path $GameDir 'data_sts2_windows_x86_64'
if (-not (Test-Path -LiteralPath (Join-Path $managedDir 'sts2.dll'))) { throw 'Game sts2.dll was not found.' }
& dotnet build (Join-Path $projectRoot 'DirectConnectIP.csproj') -c Release "-p:GameManagedDir=$managedDir" --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
& python (Join-Path $PSScriptRoot 'pck_tool.py') update (Join-Path $projectRoot 'DirectConnectIP.pck') (Join-Path $projectRoot 'mod_manifest.json') (Join-Path $projectRoot 'build\DirectConnectIP.pck')
if ($LASTEXITCODE -ne 0) { throw 'PCK metadata update failed.' }
Write-Host "Built mod: $(Join-Path $projectRoot 'build')"
