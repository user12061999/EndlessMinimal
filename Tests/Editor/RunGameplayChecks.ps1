param(
    [string]$UnityPath = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe',
    [string]$ValidationRoot = 'C:\Users\DPC_00186\AppData\Local\Temp\opencode\MinimalGameplayValidation',
    [switch]$Build
)

$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$ValidationRoot = [System.IO.Path]::GetFullPath($ValidationRoot).TrimEnd('\', '/')
if ($projectRoot -eq $ValidationRoot) {
    throw 'Use a separate validation project.'
}
if (!(Test-Path -LiteralPath $UnityPath -PathType Leaf)) {
    throw "Unity was not found: $UnityPath"
}
$validationSettings = Join-Path $ValidationRoot 'ProjectSettings\ProjectSettings.asset'
if (!(Test-Path -LiteralPath $validationSettings)) {
    throw 'Create an isolated Unity validation project before running these checks.'
}
$product = (Select-String -LiteralPath $validationSettings -Pattern '^  productName:').Line
$sourceProduct = (Select-String -LiteralPath (Join-Path $projectRoot 'ProjectSettings\ProjectSettings.asset') -Pattern '^  productName:').Line
if ([string]::IsNullOrWhiteSpace($product) -or $product -eq $sourceProduct) {
    throw 'Give the validation project a distinct productName to keep player saves separate.'
}
$validationAssets = Join-Path $ValidationRoot 'Assets'
Get-ChildItem -LiteralPath (Join-Path $projectRoot 'Assets') | Copy-Item -Destination $validationAssets -Recurse -Force
Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Copy-Item -Destination (Join-Path $validationAssets 'Editor') -Force
$steps = @('CombatSceneValidation', 'GameplayValidation', 'EconomyValidation', 'CombatDepthValidation', 'SideScrollValidation', 'RegionalEnemyValidation', 'RegionalBossValidation', 'AudioSettingsValidation',
    'PartyValidation', 'GoalsValidation', 'EquipmentEnhancementValidation', 'WeaponQualityValidation', 'AdventureFlowValidation', 'TrainingAutomationValidation', 'BossLootValidation', 'DodgeValidation', 'EquipmentLoadoutValidation', 'SkillTrainingValidation', 'SkillAutomationValidation', 'EquipmentSearchValidation', 'BossTraitValidation', 'EconomyPacingValidation', 'CombatCaptureValidation', 'CombatPlayValidation')
if ($Build) { $steps += 'CombatBuildValidation' }
foreach ($step in $steps) {
    $log = Join-Path $ValidationRoot "$step.log"
    $arguments = @('-batchmode', '-force-d3d11', '-projectPath', ('"' + $ValidationRoot + '"'),
        '-executeMethod', "$step.Run", '-logFile', ('"' + $log + '"'))
    if ($step -ne 'CombatSceneValidation' -and $step -ne 'CombatCaptureValidation') { $arguments += '-nographics' }
    Write-Output "Starting $step"
    $unityProcess = Start-Process -FilePath $UnityPath -ArgumentList $arguments -PassThru
    # Unity helper processes can outlive the editor; wait only for the editor itself.
    $unityProcess.WaitForExit()
    $unityProcess.Refresh()
    if ($unityProcess.ExitCode -ne 0) { throw "$step failed. See $log" }
    $passed = @(Select-String -LiteralPath $log -Pattern 'VALIDATION PASSED:')
    if ($passed.Count -eq 0) { throw "$step did not report a successful validation. See $log" }
    $passed | ForEach-Object { $_.Line }
}
