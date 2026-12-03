param(
    [string]$UnityPath = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Unity.exe',
    [string]$ValidationRoot = 'C:\Users\DPC_00186\AppData\Local\Temp\opencode\MinimalGameplayValidation',
    [switch]$Build
)

$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if ($projectRoot -eq [System.IO.Path]::GetFullPath($ValidationRoot)) {
    throw 'Use a separate validation project.'
}
$validationSettings = Join-Path $ValidationRoot 'ProjectSettings\ProjectSettings.asset'
if (!(Test-Path -LiteralPath $validationSettings)) {
    throw 'Create an isolated Unity validation project before running these checks.'
}
$product = (Select-String -LiteralPath $validationSettings -Pattern '^  productName:').Line
$sourceProduct = (Select-String -LiteralPath (Join-Path $projectRoot 'ProjectSettings\ProjectSettings.asset') -Pattern '^  productName:').Line
if ($product -eq $sourceProduct) {
    throw 'Give the validation project a distinct productName to keep player saves separate.'
}
$validationAssets = Join-Path $ValidationRoot 'Assets'
Get-ChildItem -LiteralPath (Join-Path $projectRoot 'Assets') | Copy-Item -Destination $validationAssets -Recurse -Force
Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Copy-Item -Destination (Join-Path $validationAssets 'Editor') -Force
$steps = @('GameplayValidation', 'CombatSceneValidation', 'CombatCaptureValidation', 'CombatPlayValidation')
if ($Build) { $steps += 'CombatBuildValidation' }
foreach ($step in $steps) {
    $log = Join-Path $ValidationRoot "$step.log"
    $arguments = @('-batchmode', '-force-d3d11', '-projectPath', ('"' + $ValidationRoot + '"'),
        '-executeMethod', "$step.Run", '-logFile', ('"' + $log + '"'))
    $unityProcess = Start-Process -FilePath $UnityPath -ArgumentList $arguments -PassThru -Wait
    if ($unityProcess.ExitCode -ne 0) { throw "$step failed. See $log" }
    Select-String -LiteralPath $log -Pattern 'VALIDATION PASSED:' | ForEach-Object { $_.Line }
}
