param([switch]$BowangDrill)
$ErrorActionPreference = 'Stop'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'PvpCampaignBalanceSim.cs'
$binary = Join-Path $PSScriptRoot 'bin/PvpCampaignBalanceSim.exe'
[void][IO.Directory]::CreateDirectory((Split-Path $binary))
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw 'PvpCampaignBalanceSim 编译失败' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if ($BowangDrill) { & $binary $root --bowang-drill } else { & $binary $root }
if ($LASTEXITCODE -ne 0) { throw 'PvpCampaignBalanceSim 执行失败' }
