param(
    [ValidateRange(0,100000)][int]$Start = 0,
    [ValidateRange(1,1000)][int]$Pairs = 72,
    [ValidateSet('Master','Standard')][string]$Tier = 'Master',
    [ValidateSet('Plan','Both','Bot')][string]$Mode = 'Plan'
)
$ErrorActionPreference = 'Stop'
$sources = (Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs).FullName
$sources += Join-Path $PSScriptRoot 'BowangMatchups.cs'
$bin = Join-Path $PSScriptRoot 'bin'
[void][IO.Directory]::CreateDirectory($bin)
$exe = Join-Path $bin 'BowangMatchups.exe'
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /optimize+ /reference:System.Web.Extensions.dll "/out:$exe" $sources
if ($LASTEXITCODE -ne 0) { throw 'BowangMatchups 编译失败' }
& $exe (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path $Start $Pairs $Tier $Mode
if ($LASTEXITCODE -ne 0) { throw '博望流派模拟未完成' }
