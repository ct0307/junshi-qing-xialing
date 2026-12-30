param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidateSet('strategies','heroes','controls')][string]$Mode = 'strategies',
    [int]$FirstSeed = 1,
    [int]$LastSeed = 60,
    [int]$Workers = 8,
    [int]$Hero = -1,
    [ValidateSet('original','diexia')][string]$Road = 'original',
    [int]$Revision = 12,
    [switch]$PerRunRandom,
    [switch]$DumpCommands,
    [switch]$CompileOnly
)
$ErrorActionPreference = 'Stop'
if ($FirstSeed -gt $LastSeed -or $Workers -lt 1) { throw '审计种子和进程数无效' }
$output = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath (Join-Path $output 'runs.csv')) { throw "审计证据目录已使用：$output" }
[void][IO.Directory]::CreateDirectory($output)
$binary = Join-Path $output 'EndlessRc7Audit.exe'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'EndlessRc7Audit.cs'
$sources += Join-Path $PSScriptRoot 'EndlessRc7AuditTests.cs'
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /optimize+ /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw 'RC7 审计编译失败' }
& $binary --self-test
if ($LASTEXITCODE -ne 0) { throw 'RC7 审计自检失败' }
if ($CompileOnly) { return }
$rngMode = if ($PerRunRandom) { 'per-run' } else { 'shared' }
$cmdMode = if ($DumpCommands) { 'dump-commands' } else { '' }
& $binary $Mode $FirstSeed $LastSeed $output $Workers $Hero $Road $Revision $rngMode $cmdMode
if ($LASTEXITCODE -ne 0) { throw 'RC7 审计执行失败' }
