$ErrorActionPreference = 'Stop'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'MapStrategyTests.cs'
$binary = Join-Path $PSScriptRoot 'bin/MapStrategyTests.exe'
[void][IO.Directory]::CreateDirectory((Split-Path $binary))
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw '地图策略测试编译失败' }
& $binary (Join-Path $PSScriptRoot '../Assets/Resources/Game/database-topology.json') (Join-Path $PSScriptRoot '../../docs/ui/map-topology-20261126/strategy-results.json')
if ($LASTEXITCODE -ne 0) { throw '地图策略测试失败' }
