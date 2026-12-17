param(
    [ValidateSet('Trio','WindowsTrio','AndroidMobileB3','MobileB3','WindowsMobileB3','AndroidMobileB2','MobileB2','WindowsMobileB2','Meta','WindowsMetaB1','AndroidMetaB1','Roguelite','WindowsRoguelite','WindowsMusicV3','AndroidMusicV3','AndroidRoguelite','WindowsAudioRemaster','Expansion','WindowsExpansion','AndroidExpansion','WideScreen','MobileUpgrade','WindowsMobileUpgrade','AndroidMobileUpgrade','Relief','WindowsRelief','AndroidRelief','UiRedesign','WindowsUiRedesign','MapTopology','WindowsMapTopology','Verify','Ui','Jade','Harmony','Header','App','Experience','FactionArmy','WindowsFactionArmy','AndroidFactionArmy','Race','WindowsRace','AndroidRace','Sensation','WindowsSensation','AndroidSensation','Audio','AudioPlayback','AudioRegressions','Android','Windows','WindowsJade','WindowsExperience','StoryV1','WindowsStoryV1')][string]$Target = 'Verify',
    [string]$UnityEditor = 'F:\Development\Unity\Editors\6000.3.28f1\Editor\Unity.exe',
    [string]$ProjectDirectory = ''
)
$ErrorActionPreference = 'Stop'
if ($env:UNITY_EDITOR_PATH) { $UnityEditor = $env:UNITY_EDITOR_PATH }
if (-not (Test-Path -LiteralPath $UnityEditor)) { throw ('Unity editor not found: ' + $UnityEditor) }
if (-not $ProjectDirectory) { $ProjectDirectory = Join-Path $PSScriptRoot '..\UnityGame' }
$projectRoot = [IO.Path]::GetFullPath($ProjectDirectory)
if (-not (Test-Path -LiteralPath (Join-Path $projectRoot 'Assets'))) { throw ('Unity Assets not found: ' + $projectRoot) }
if ($Target -in @('AndroidMobileB3','AndroidMobileB2','Android','AndroidFactionArmy','AndroidRace','AndroidSensation','AndroidRelief','AndroidMobileUpgrade','AndroidExpansion','AndroidRoguelite','AndroidMusicV3','AndroidMetaB1') -and $projectRoot -match '[^\x00-\x7F]') {
    throw 'Android构建要求纯英文工程路径；请将Assets、Packages、ProjectSettings复制到F盘英文目录，再使用-ProjectDirectory指定。'
}
$logDirectory = Join-Path $projectRoot 'Logs'
New-Item -ItemType Directory -Path $logDirectory -Force | Out-Null
$method = @{Verify='YanyiBuild.VerifyProject';StoryV1='UiStoryChecks.Run';Ui='UiBattleRenderChecks.Run';Jade='UiBattleRenderChecks.RunJade';Harmony='UiBattleRenderChecks.RunHarmony';Header='UiBattleRenderChecks.RunHeader';App='UiBattleRenderChecks.RunApp';Experience='UiBattleRenderChecks.RunExperience';Audio='UiAudioChecks.RunFromCommandLine';AudioPlayback='AudioPlaybackChecks.RunFromCommandLine';AudioRegressions='AudioPlaybackChecks.RunRegressionsFromCommandLine';Android='YanyiBuild.BuildAndroid';Windows='YanyiBuild.BuildWindows';WindowsJade='YanyiBuild.BuildWindowsJade';WindowsExperience='YanyiBuild.BuildWindowsExperience'}[$Target]
$logFile = Join-Path $logDirectory ('build-' + $Target.ToLowerInvariant() + '.log')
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
if ($Target -eq 'WindowsStoryV1') { $method = 'YanyiBuild.BuildWindowsStoryV1' }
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
if ($Target -notin @('StoryV1','Trio','MobileB3','MobileB2','Meta','Roguelite','Expansion','WideScreen','MobileUpgrade','Relief','UiRedesign','Ui','Jade','Harmony','Header','App','Experience','FactionArmy','Race','Sensation','MapTopology') -and -not $playback) { $arguments += '-nographics' }
if ($Target -in @('AndroidMobileB3','AndroidMobileB2','Android','AndroidFactionArmy','AndroidRace','AndroidSensation','AndroidRelief','AndroidMobileUpgrade','AndroidExpansion','AndroidRoguelite','AndroidMusicV3','AndroidMetaB1')) { $arguments += @('-buildTarget','Android') }
$startInfo = New-Object System.Diagnostics.ProcessStartInfo
$startInfo.FileName = $UnityEditor
$startInfo.Arguments = $arguments -join ' '
$startInfo.UseShellExecute = $false
$startInfo.CreateNoWindow = $true
if ($Target -eq 'WindowsStoryV1') { $startInfo.EnvironmentVariables['YANYI_STORY_CHECKER'] = Join-Path $PSScriptRoot 'check_story_content.py' }
# 部分命令环境省略此变量，Unity 6.3包管理器会因此收到未定义路径；仅补齐子进程环境。
if ([string]::IsNullOrWhiteSpace($startInfo.EnvironmentVariables['ALLUSERSPROFILE'])) {
    $startInfo.EnvironmentVariables['ALLUSERSPROFILE'] = [Environment]::GetFolderPath('CommonApplicationData')
}
$process = [System.Diagnostics.Process]::Start($startInfo)
$process.WaitForExit()
Get-Content -LiteralPath $logFile -Tail 45 -Encoding UTF8
if ($process.ExitCode -ne 0) { throw ('Unity process returned ' + $process.ExitCode + '. Log: ' + $logFile) }
Write-Output ('Unity task finished: ' + $Target)
