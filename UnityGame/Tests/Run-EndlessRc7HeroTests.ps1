$ErrorActionPreference = 'Stop'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'EndlessRc7HeroTests.cs'
$binary = Join-Path $PSScriptRoot 'bin/EndlessRc7HeroTests.exe'
[void][IO.Directory]::CreateDirectory((Split-Path $binary))
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw 'EndlessRc7HeroTests 编译失败' }
& $binary
if ($LASTEXITCODE -ne 0) { throw 'EndlessRc7HeroTests 执行失败' }
