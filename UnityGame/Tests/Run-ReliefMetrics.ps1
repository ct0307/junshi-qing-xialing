param(
    [string]$Database = (Join-Path $PSScriptRoot '../Assets/Resources/Game/database-topology.json'),
    [string]$Output = (Join-Path $PSScriptRoot '../../.planning/relief-gameplay-20261202/baseline-metrics.json'),
    [string]$Level = '',
    [string]$Compare = ''
)
$ErrorActionPreference = 'Stop'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'ReliefMetricsTests.cs'
$binary = Join-Path $PSScriptRoot 'bin/ReliefMetricsTests.exe'
[void][IO.Directory]::CreateDirectory((Split-Path $binary))
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw '解压指标采集器编译失败' }

$runArgs = @($Database, $Output)
if ($Level) { $runArgs += @('--level', $Level) }
if ($Compare) { $runArgs += @('--compare', $Compare) }
& $binary @runArgs
if ($LASTEXITCODE -ne 0) { throw '解压指标采集失败' }
