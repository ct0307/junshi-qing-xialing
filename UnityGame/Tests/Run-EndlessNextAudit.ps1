param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [ValidateSet('diag','rescue','routes','full')][string]$Mode = 'diag',
    [float]$VolleyRadius = 155,
    [float]$VolleyNormalPct = 0.24,
    [float]$VolleySpecialPct = 0.12,
    [int]$GuardBlocks = 3,
    [float]$GuardSeconds = 4.0
)
$ErrorActionPreference = 'Stop'
$output = [IO.Path]::GetFullPath($OutputDirectory)
[void][IO.Directory]::CreateDirectory($output)
$binary = Join-Path $output 'EndlessNextAudit.exe'
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot '../Assets/Scripts/Domain') -Filter *.cs | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'EndlessNextAudit.cs'
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /optimize+ /langversion:5 /warnaserror+ /reference:System.Web.Extensions.dll "/out:$binary" $sources
if ($LASTEXITCODE -ne 0) { throw 'EndlessNextAudit 编译失败' }
if ($Mode -eq 'rescue') {
    & $binary $Mode $output $VolleyRadius $VolleyNormalPct $VolleySpecialPct $GuardBlocks $GuardSeconds
} else {
    & $binary $Mode $output
}
if ($LASTEXITCODE -ne 0) { throw 'EndlessNextAudit 执行失败' }
