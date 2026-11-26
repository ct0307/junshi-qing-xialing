param([switch]$RulesOnly)
$ErrorActionPreference = 'Stop'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'MapDeploymentTests.cs'
$binary = Join-Path $PSScriptRoot 'bin/MapDeploymentTests.exe'
[void][IO.Directory]::CreateDirectory((Split-Path $binary))
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw '地图部署测试编译失败' }
$arguments = @((Join-Path $PSScriptRoot '../Assets/Resources/Game/database.json'))
if (-not $RulesOnly) { $arguments += Join-Path $PSScriptRoot '../Assets/Resources/Game/database-topology.json' }
& $binary $arguments
if ($LASTEXITCODE -ne 0) { throw '地图部署测试失败' }
