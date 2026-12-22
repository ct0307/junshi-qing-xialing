param([string[]]$TestArgs)
$ErrorActionPreference = 'Stop'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'EndlessV2Tests.cs'
$binary = Join-Path $PSScriptRoot 'bin/EndlessV2Tests.exe'
[void][IO.Directory]::CreateDirectory((Split-Path $binary))
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw 'EndlessV2Tests 编译失败' }
& $binary @TestArgs
if ($LASTEXITCODE -ne 0) { throw 'EndlessV2Tests 执行失败' }
