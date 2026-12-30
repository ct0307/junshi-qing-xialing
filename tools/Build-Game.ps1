param(
    [ValidateSet('Trio','WindowsTrio','AndroidMobileB3','MobileB3','WindowsMobileB3','AndroidMobileB2','MobileB2','WindowsMobileB2','Meta','WindowsMetaB1','AndroidMetaB1','Roguelite','WindowsRoguelite','WindowsMusicV3','AndroidMusicV3','AndroidRoguelite','WindowsAudioRemaster','Expansion','WindowsExpansion','AndroidExpansion','WideScreen','MobileUpgrade','WindowsMobileUpgrade','AndroidMobileUpgrade','Relief','WindowsRelief','AndroidRelief','UiRedesign','WindowsUiRedesign','MapTopology','WindowsMapTopology','Verify','Ui','Jade','Harmony','Header','App','Experience','FactionArmy','WindowsFactionArmy','AndroidFactionArmy','Race','WindowsRace','AndroidRace','Sensation','WindowsSensation','AndroidSensation','Audio','AudioPlayback','AudioRegressions','Android','Windows','WindowsJade','WindowsExperience','StoryV1','WindowsStoryV1','AndroidStoryV1','EndlessV1','EndlessV2','EndlessOrders','EndlessF1','EndlessF1Samples','WindowsEndlessV1','WindowsEndlessRC1','AndroidEndlessV1','WindowsReleaseRC1','AndroidReleaseRC1','WindowsReleaseRC2','AndroidReleaseRC2','WindowsReleaseRC3','AndroidReleaseRC3','WindowsReleaseRC8','AndroidReleaseRC8','WindowsEndlessV13','AndroidEndlessV13','WindowsEndlessV2','AndroidEndlessV2','WindowsLatest','AndroidLatest','PvpBowang')][string]$Target = 'Verify',
    [string]$UnityEditor = 'F:\Development\Unity\Editors\6000.3.28f1\Editor\Unity.exe',
    [string]$ProjectDirectory = '',
    [string]$LogDirectory = '',
    [string]$OutputRoot = '',
    [string]$UiCheckRoot = '',
    [switch]$SyncAndroidStage,
    [string]$AndroidStageDir = 'F:\Development\YanyiAndroidStage'
)
$ErrorActionPreference = 'Stop'
if ($env:UNITY_EDITOR_PATH) { $UnityEditor = $env:UNITY_EDITOR_PATH }
if (-not (Test-Path -LiteralPath $UnityEditor)) { throw ('Unity editor not found: ' + $UnityEditor) }
$sourceGameRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\UnityGame'))
$androidTargets = @('AndroidMobileB3','AndroidMobileB2','Android','AndroidFactionArmy','AndroidRace','AndroidSensation','AndroidRelief','AndroidMobileUpgrade','AndroidExpansion','AndroidRoguelite','AndroidMusicV3','AndroidMetaB1','AndroidEndlessV1','AndroidStoryV1','AndroidReleaseRC1','AndroidReleaseRC2','AndroidReleaseRC3','AndroidReleaseRC8','AndroidEndlessV13','AndroidEndlessV2','AndroidLatest')
if ($Target -in $androidTargets -and (-not $ProjectDirectory -or $SyncAndroidStage)) {
    $stageRoot = [IO.Path]::GetFullPath($AndroidStageDir).TrimEnd('\','/')
    if ($stageRoot -match '[^\x00-\x7F]') { throw ('Android stage dir must be ASCII: ' + $stageRoot) }
    $srcNorm = $sourceGameRoot.TrimEnd('\','/')
    # 防止 -AndroidStageDir 误指向源工程、源工程上下级目录或无关目录
    if ($stageRoot.Equals($srcNorm, [StringComparison]::OrdinalIgnoreCase) -or
        $stageRoot.StartsWith($srcNorm + '\', [StringComparison]::OrdinalIgnoreCase) -or
        $srcNorm.StartsWith($stageRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw ('Refusing to mirror Android stage overlapping source project: ' + $stageRoot)
    }
    $markerFile = Join-Path $stageRoot '.yanyi-android-stage'
    if ((Test-Path -LiteralPath $stageRoot) -and -not (Test-Path -LiteralPath $markerFile)) {
        $existing = @(Get-ChildItem -LiteralPath $stageRoot -Force -ErrorAction SilentlyContinue)
        if ($existing.Count -gt 0) {
            throw ('Refusing to mirror into non-empty directory without .yanyi-android-stage marker: ' + $stageRoot)
        }
    }
    foreach ($sub in @('Assets','Packages','ProjectSettings')) {
        $srcSub = Join-Path $sourceGameRoot $sub
        if (-not (Test-Path -LiteralPath $srcSub)) { throw ('Missing source directory: ' + $srcSub) }
    }
    New-Item -ItemType Directory -Path $stageRoot -Force | Out-Null
    Set-Content -LiteralPath $markerFile -Value ('yanyi-android-stage ' + $srcNorm) -Encoding UTF8
    foreach ($sub in @('Assets','Packages','ProjectSettings')) {
        $srcSub = Join-Path $sourceGameRoot $sub
        $dstSub = Join-Path $stageRoot $sub
        robocopy $srcSub $dstSub /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw ('robocopy sync failed for ' + $sub + ', exit=' + $LASTEXITCODE) }
    }
    Write-Output ('Synced Android stage (Library preserved): ' + $stageRoot)
    $ProjectDirectory = $stageRoot
}
if (-not $ProjectDirectory) { $ProjectDirectory = $sourceGameRoot }
$projectRoot = [IO.Path]::GetFullPath($ProjectDirectory)
if (-not (Test-Path -LiteralPath (Join-Path $projectRoot 'Assets'))) { throw ('Unity Assets not found: ' + $projectRoot) }
if ($Target -in $androidTargets -and $projectRoot -match '[^\x00-\x7F]') {
    throw 'Android构建要求纯英文工程路径；请将Assets、Packages、ProjectSettings复制到F盘英文目录，再使用-ProjectDirectory指定。'
}
if (-not $OutputRoot) {
    $OutputRoot = if (Test-Path -LiteralPath 'F:\Development') { 'F:\Development\JunshiBuilds' } else { Join-Path $sourceGameRoot 'Builds' }
}
if (-not $UiCheckRoot) { $UiCheckRoot = Join-Path $PSScriptRoot '..\.planning\latest-ui' }
$resolvedOutputRoot = [IO.Path]::GetFullPath($OutputRoot)
$resolvedUiCheckRoot = [IO.Path]::GetFullPath($UiCheckRoot)
# 默认写工程 Logs；指定 -LogDirectory 时把固定 build-*.log 隔离到独立批次目录，不覆盖历史日志。
if ($LogDirectory) { $logDirectory = [IO.Path]::GetFullPath($LogDirectory) }
else { $logDirectory = Join-Path $projectRoot 'Logs' }
New-Item -ItemType Directory -Path $logDirectory -Force | Out-Null
$method = @{Verify='YanyiBuild.VerifyProject';StoryV1='UiStoryChecks.Run';Ui='UiBattleRenderChecks.Run';Jade='UiBattleRenderChecks.RunJade';Harmony='UiBattleRenderChecks.RunHarmony';Header='UiBattleRenderChecks.RunHeader';App='UiBattleRenderChecks.RunApp';Experience='UiBattleRenderChecks.RunExperience';Audio='UiAudioChecks.RunFromCommandLine';AudioPlayback='AudioPlaybackChecks.RunFromCommandLine';AudioRegressions='AudioPlaybackChecks.RunRegressionsFromCommandLine';Android='YanyiBuild.BuildAndroid';Windows='YanyiBuild.BuildWindows';WindowsJade='YanyiBuild.BuildWindowsJade';WindowsExperience='YanyiBuild.BuildWindowsExperience'}[$Target]
if ($Target -eq 'EndlessV1') { $method = 'UiEndlessChecks.Run' }
if ($Target -eq 'EndlessV2') { $method = 'UiEndlessV2Checks.Run' }
if ($Target -eq 'EndlessOrders') { $method = 'UiEndlessOrdersChecks.Run' }
if ($Target -eq 'PvpBowang') { $method = 'UiPvpChecks.Run' }
if ($Target -eq 'EndlessF1') { $method = 'UiEndlessChecks.RunF1' }
if ($Target -eq 'EndlessF1Samples') { $method = 'UiEndlessChecks.RunF1Samples' }
if ($Target -eq 'WindowsEndlessV1') { $method = 'YanyiBuild.BuildWindowsEndlessV1' }
if ($Target -eq 'AndroidEndlessV1') { $method = 'YanyiBuild.BuildAndroidEndlessV1' }
$logFile = Join-Path $logDirectory ('build-' + $Target.ToLowerInvariant() + '.log')
if ($Target -eq 'EndlessF1') { $logFile = Join-Path $logDirectory 'build-endlessf1.log' }
if ($Target -in @('Trio','WindowsTrio')) { $logFile = Join-Path $logDirectory ('build-b7-' + $Target.ToLowerInvariant() + '.log') }
if ($Target -eq 'FactionArmy') { $method = 'UiFactionArmyChecks.Run' }
if ($Target -eq 'WindowsFactionArmy') { $method = 'YanyiBuild.BuildWindowsFactionArmy' }
if ($Target -eq 'AndroidFactionArmy') { $method = 'YanyiBuild.BuildAndroidFactionArmy' }
if ($Target -eq 'Race') { $method = 'UiRaceChecks.Run' }
if ($Target -eq 'WindowsRace') { $method = 'YanyiBuild.BuildWindowsRace' }
if ($Target -eq 'AndroidRace') { $method = 'YanyiBuild.BuildAndroidRace' }
if ($Target -eq 'Sensation') { $method = 'UiSensationChecks.Run' }
if ($Target -eq 'UiRedesign') { $method = 'UiRedesignChecks.Run' }
if ($Target -eq 'WindowsUiRedesign') { $method = 'YanyiBuild.BuildWindowsUiRedesign' }
if ($Target -eq 'MapTopology') { $method = 'UiMapTopologyChecks.Run' }
if ($Target -eq 'WindowsMapTopology') { $method = 'YanyiBuild.BuildWindowsMapTopology' }
if ($Target -eq 'WindowsSensation') { $method = 'YanyiBuild.BuildWindowsSensation' }
if ($Target -eq 'AndroidSensation') { $method = 'YanyiBuild.BuildAndroidSensation' }
if ($Target -eq 'Relief') { $method = 'UiReliefChecks.Run' }
if ($Target -eq 'WideScreen') { $method = 'UiWideScreenChecks.Run' }
if ($Target -eq 'MobileUpgrade') { $method = 'UiMobileUpgradeChecks.Run' }
if ($Target -eq 'WindowsMobileUpgrade') { $method = 'YanyiBuild.BuildWindowsMobileUpgrade' }
if ($Target -eq 'AndroidMobileUpgrade') { $method = 'YanyiBuild.BuildAndroidMobileUpgrade' }
if ($Target -eq 'WindowsRelief') { $method = 'YanyiBuild.BuildWindowsRelief' }
if ($Target -eq 'AndroidRelief') { $method = 'YanyiBuild.BuildAndroidRelief' }
if ($Target -eq 'Expansion') { $method = 'UiExpansionChecks.Run' }
if ($Target -eq 'WindowsExpansion') { $method = 'YanyiBuild.BuildWindowsExpansion' }
if ($Target -eq 'AndroidExpansion') { $method = 'YanyiBuild.BuildAndroidExpansion' }
if ($Target -eq 'WindowsAudioRemaster') { $method = 'YanyiBuild.BuildWindowsAudioRemaster' }
if ($Target -eq 'AndroidMobileB3') { $method = 'YanyiBuild.BuildAndroidMobileB3' }
if ($Target -in @('WindowsReleaseRC2','AndroidReleaseRC2','WindowsReleaseRC3','AndroidReleaseRC3','WindowsReleaseRC8','AndroidReleaseRC8','WindowsEndlessV13','AndroidEndlessV13','WindowsEndlessV2','AndroidEndlessV2','WindowsLatest','AndroidLatest')) { $method = 'YanyiBuild.Build' + $Target }
if ($Target -eq 'WindowsReleaseRC1') { $method = 'YanyiBuild.BuildWindowsReleaseRC1' }
if ($Target -eq 'AndroidReleaseRC1') { $method = 'YanyiBuild.BuildAndroidReleaseRC1' }
if ($Target -eq 'WindowsEndlessRC1') { $method = 'YanyiBuild.BuildWindowsEndlessRC1' }
if ($Target -eq 'WindowsStoryV1') { $method = 'YanyiBuild.BuildWindowsStoryV1' }
if ($Target -eq 'AndroidStoryV1') { $method = 'YanyiBuild.BuildAndroidStoryV1' }
if ($Target -eq 'Trio') { $method = 'UiTrioChecks.Run' }
if ($Target -eq 'WindowsTrio') { $method = 'YanyiBuild.BuildWindowsTrio' }
if ($Target -eq 'MobileB3') { $method = 'UiMobileChecks.RunB3' }
if ($Target -eq 'WindowsMobileB3') { $method = 'YanyiBuild.BuildWindowsMobileB3' }
if ($Target -eq 'AndroidMobileB2') { $method = 'YanyiBuild.BuildAndroidMobileB2' }
if ($Target -eq 'MobileB2') { $method = 'UiMobileChecks.Run' }
if ($Target -eq 'WindowsMobileB2') { $method = 'YanyiBuild.BuildWindowsMobileB2' }
if ($Target -eq 'Meta') { $method = 'UiMetaChecks.Run' }
if ($Target -eq 'WindowsMetaB1') { $method = 'YanyiBuild.BuildWindowsMetaB1' }
if ($Target -eq 'AndroidMetaB1') { $method = 'YanyiBuild.BuildAndroidMetaB1' }
if ($Target -eq 'Roguelite') { $method = 'UiRogueliteChecks.Run' }
if ($Target -eq 'WindowsRoguelite') { $method = 'YanyiBuild.BuildWindowsRoguelite' }
if ($Target -eq 'WindowsMusicV3') { $method = 'YanyiBuild.BuildWindowsMusicV3' }
if ($Target -eq 'AndroidMusicV3') { $method = 'YanyiBuild.BuildAndroidMusicV3' }
if ($Target -eq 'AndroidRoguelite') { $method = 'YanyiBuild.BuildAndroidRoguelite' }
$arguments = @('-batchmode','-projectPath',('"' + $projectRoot + '"'),'-executeMethod',$method,'-logFile',('"' + $logFile + '"'))
$playback = $Target -eq 'AudioPlayback' -or $Target -eq 'AudioRegressions'
if ($playback) { $arguments += '-force-audio' } else { $arguments += '-quit' }
if ($Target -notin @('StoryV1','Trio','MobileB3','MobileB2','Meta','Roguelite','Expansion','WideScreen','MobileUpgrade','Relief','UiRedesign','Ui','Jade','Harmony','Header','App','Experience','FactionArmy','Race','Sensation','MapTopology','EndlessV1','EndlessV2','EndlessOrders','EndlessF1','EndlessF1Samples','PvpBowang') -and -not $playback) { $arguments += '-nographics' }
if ($Target -in $androidTargets) { $arguments += @('-buildTarget','Android') }
$startInfo = New-Object System.Diagnostics.ProcessStartInfo
$startInfo.FileName = $UnityEditor
$startInfo.Arguments = $arguments -join ' '
$startInfo.UseShellExecute = $false
$startInfo.CreateNoWindow = $true
$startInfo.Environment['YANYI_BUILD_OUT_ROOT'] = $resolvedOutputRoot
$startInfo.Environment['YANYI_UI_CHECK_ROOT'] = $resolvedUiCheckRoot
if ($Target -in $androidTargets) { $startInfo.Environment['YANYI_ANDROID_ASTC'] = '1' }
if ($Target -in @('WindowsStoryV1','AndroidStoryV1','WindowsEndlessRC1','WindowsReleaseRC1','AndroidReleaseRC1','WindowsReleaseRC2','AndroidReleaseRC2','WindowsReleaseRC3','AndroidReleaseRC3','WindowsReleaseRC8','AndroidReleaseRC8','WindowsEndlessV13','AndroidEndlessV13','WindowsEndlessV2','AndroidEndlessV2','WindowsLatest','AndroidLatest')) { $startInfo.Environment.Add('YANYI_STORY_CHECKER', (Join-Path $PSScriptRoot 'check_story_content.py')) }
# 部分命令环境省略此变量，Unity 6.3包管理器会因此收到未定义路径；仅补齐子进程环境。
if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable('ALLUSERSPROFILE'))) {
    $startInfo.Environment.Add('ALLUSERSPROFILE', [Environment]::GetFolderPath('CommonApplicationData'))
}
# 整合版的 IL2CPP 在小内存机器上限制并行编译，仅对构建子进程生效。
if ($Target -in @('AndroidReleaseRC2','AndroidReleaseRC3','AndroidReleaseRC8','AndroidEndlessV13','AndroidEndlessV2','AndroidLatest') -and !$env:BEE_BUILD_THREADS) { $startInfo.Environment['BEE_BUILD_THREADS'] = '6' }
$process = [System.Diagnostics.Process]::Start($startInfo)
$process.WaitForExit()
Get-Content -LiteralPath $logFile -Tail 45 -Encoding UTF8
if ($process.ExitCode -ne 0) { throw ('Unity process returned ' + $process.ExitCode + '. Log: ' + $logFile) }
Write-Output ('Unity task finished: ' + $Target)
