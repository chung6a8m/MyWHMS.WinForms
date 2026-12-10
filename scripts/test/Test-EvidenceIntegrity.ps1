#Requires -Version 7.2
[CmdletBinding()]
param([ValidateSet('Debug','Release')][string]$Configuration = 'Release', [string]$ResultsDirectory = 'artifacts/WF-00/evidence-integrity')
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
. (Join-Path $PSScriptRoot '../common/BuildInputs.ps1')
$pwsh = Join-Path $PSHOME 'pwsh.exe'
$resultsRoot = [IO.Path]::GetFullPath($ResultsDirectory, $repoRoot)
$invocationId = [Guid]::NewGuid().ToString('N')
$results = Join-Path $resultsRoot "runs/$invocationId"
$worktree = Join-Path ([IO.Path]::GetTempPath()) ('mywhms-evidence-' + $invocationId)
$worktreeAdded = $false
$priorNegative = $env:MYWHMS_RUNNER_NEGATIVE_CONTROL
$receiptReady = $false
$phase = 'preflight'
function Save-IntegrityReceipt {
    $receipt.utc = [DateTime]::UtcNow.ToString('o')
    $receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $results 'integrity-receipt.json') -Encoding utf8NoBOM
    Copy-Item -LiteralPath (Join-Path $results 'integrity-receipt.json') -Destination (Join-Path $resultsRoot 'integrity-receipt.json')
}
try {
    if (-not $IsWindows) { throw 'Evidence integrity qualification uses the Windows test runner.' }
    New-Item -ItemType Directory -Path $results | Out-Null
    $receipt = [ordered]@{
        schemaVersion = 1; invocationId = $invocationId; utc = $null; sourceSha = $null; buildId = $null
        inputsSha256 = $null; testOutputSha256 = $null; controls = [ordered]@{}
        failureStage = $phase; result = 'FAIL'
    }
    $receiptReady = $true
    Save-IntegrityReceipt
    $build = Get-Content -LiteralPath (Join-Path $repoRoot "artifacts/build/$Configuration/build-receipt.json") -Raw | ConvertFrom-Json
    $snapshot = Get-ClientBuildSnapshot -RepositoryRoot $repoRoot
    if ($build.result -ne 'PASS' -or $build.sourceSha -ne $snapshot.sourceSha -or $build.inputs.sha256 -ne $snapshot.inputs.sha256 -or
        $build.worktreeDirty -or $snapshot.worktreeDirty -or $build.outputMode -ne 'fresh-package') {
        throw 'Use a clean, current fresh-package build for the disposable integrity controls.'
    }
    $receipt.sourceSha = $build.sourceSha
    $receipt.buildId = $build.buildId
    $receipt.inputsSha256 = $build.inputs.sha256
    $receipt.testOutputSha256 = Assert-ClientTestBuildIdentity -Build $build
    $expectedOutput = [IO.Path]::GetFullPath((Join-Path $repoRoot "artifacts/build/$Configuration/runs/$($build.buildId)/outputs"))
    if (-not [IO.Path]::GetFullPath($build.testExecutable).StartsWith($expectedOutput + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'The negative control may touch only the fresh, owned test output.'
    }
    $phase = 'test-output-control'
    # Mutate only a runner config in the fresh owned test output. Restore exact bytes in finally;
    # never touch the staged package, source tree, or user settings.
    $runnerConfig = Join-Path (Split-Path $build.testExecutable) 'xunit.runner.json'
    $original = [IO.File]::ReadAllBytes($runnerConfig)
    $negativeResults = Join-Path $results 'test-output-negative'
    $restoredResults = Join-Path $results 'test-output-restored'
    $env:MYWHMS_RUNNER_NEGATIVE_CONTROL = $null
    try {
        [IO.File]::AppendAllText($runnerConfig, " ")
        & $pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Test-Client.ps1') -Suite RunnerQualification -Configuration $Configuration -ResultsDirectory $negativeResults
        $negativeExit = $LASTEXITCODE
        $negative = Get-Content -LiteralPath (Join-Path $negativeResults 'test-receipt.json') -Raw | ConvertFrom-Json
        if ($negativeExit -eq 0 -or $negative.result -ne 'FAIL' -or $negative.failureStage -ne 'test-output-preflight' -or
            $negative.runnerStarted -or $negative.reportPresent -or $negative.buildId -ne $build.buildId) {
            throw 'Changed test output was not rejected before runner execution.'
        }
    } finally { [IO.File]::WriteAllBytes($runnerConfig, $original) }
    [void](Assert-ClientTestBuildIdentity -Build $build)
    & $pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Test-Client.ps1') -Suite RunnerQualification -Configuration $Configuration -ResultsDirectory $restoredResults
    $restoredExit = $LASTEXITCODE
    $restored = Get-Content -LiteralPath (Join-Path $restoredResults 'test-receipt.json') -Raw | ConvertFrom-Json
    if ($restoredExit -ne 0 -or $restored.result -ne 'PASS' -or $restored.total -ne 1 -or $restored.testOutputSha256 -ne $build.testOutput.sha256) {
        throw 'Restored test output did not execute the passing runner control.'
    }
    $receipt.controls['testOutput'] = [ordered]@{ result = 'PASS'; negativeInvocation = $negative.invocationId; restoredInvocation = $restored.invocationId }

    $phase = 'effective-input-control'
    & git -C $repoRoot worktree add --detach $worktree $build.sourceSha
    if ($LASTEXITCODE -ne 0) { throw 'Cannot create the disposable source worktree.' }
    $worktreeAdded = $true
    $fixtureOutputs = Join-Path $worktree 'artifacts/evaluation'
    $properties = @("-p:Configuration=$Configuration", '-p:Platform=x64', "-p:SourceRevisionId=$($build.sourceSha)", "-p:ArtifactsPath=$fixtureOutputs")
    $before = Get-ClientBuildSnapshot -RepositoryRoot $worktree
    Assert-ClientEffectiveProjectInputs -RepositoryRoot $worktree -Inputs $before.inputs -BuildProperties $properties -ArtifactsPath $fixtureOutputs
    $ignored = Join-Path $worktree 'src/MyWHMS.WinForms/trial-data'
    New-Item -ItemType Directory -Path $ignored | Out-Null
    foreach ($control in @(
        @{ name = 'SyntheticIgnored.cs'; kind = 'Compile'; content = 'internal class SyntheticIgnoredEvidence { }' },
        @{ name = 'SyntheticIgnored.resx'; kind = 'EmbeddedResource'; content = '<?xml version="1.0" encoding="utf-8"?><root />' }
    )) {
        $path = Join-Path $ignored $control.name
        [IO.File]::WriteAllText($path, $control.content)
        & git -C $worktree check-ignore --quiet -- "src/MyWHMS.WinForms/trial-data/$($control.name)"
        if ($LASTEXITCODE -ne 0) { throw 'The fixture must really be ignored by Git.' }
        $withIgnored = Get-ClientBuildSnapshot -RepositoryRoot $worktree
        Assert-ClientBuildSnapshotUnchanged -Before $before -After $withIgnored
        $rejected = $false
        try {
            Assert-ClientEffectiveProjectInputs -RepositoryRoot $worktree -Inputs $withIgnored.inputs -BuildProperties $properties -ArtifactsPath $fixtureOutputs
        } catch {
            if ($_.Exception.Message -notlike "Unrecorded effective build input ($($control.kind))*") { throw }
            $rejected = $true
        } finally { Remove-Item -LiteralPath $path -Force }
        if (-not $rejected) { throw "The ignored $($control.kind) was not rejected." }
        $receipt.controls[$control.kind] = 'REJECTED'
    }
    Assert-ClientEffectiveProjectInputs -RepositoryRoot $worktree -Inputs $before.inputs -BuildProperties $properties -ArtifactsPath $fixtureOutputs

    $phase = 'locked-restore-rerun-control'
    $lockScript = Join-Path $worktree 'scripts/test/Test-LockedRestore.ps1'
    $lockResults = Join-Path $results 'locked-restore-rerun'
    & $pwsh -NoProfile -File $lockScript -ResultsDirectory $lockResults
    $passExit = $LASTEXITCODE
    $latestPath = Join-Path $lockResults 'locked-restore-receipt.json'
    $pass = Get-Content -LiteralPath $latestPath -Raw | ConvertFrom-Json
    if ($passExit -ne 0 -or $pass.result -ne 'PASS' -or $pass.diagnostic -ne 'NU1004') { throw 'Initial locked-restore control did not pass.' }
    $oldReceipt = Join-Path $pass.resultsDirectory 'locked-restore-receipt.json'
    $oldHash = (Get-FileHash -LiteralPath $oldReceipt).Hash
    # Force a real pre-restore failure in this disposable worktree, not a mock receipt.
    $central = Join-Path $worktree 'Directory.Packages.props'
    $changed = (Get-Content -LiteralPath $central -Raw).Replace('Include="Serilog" Version="[4.4.2]"', 'Include="Serilog" Version="[4.3.1]"')
    [IO.File]::WriteAllText($central, $changed, [Text.UTF8Encoding]::new($true))
    & $pwsh -NoProfile -File $lockScript -ResultsDirectory $lockResults
    $failExit = $LASTEXITCODE
    $fail = Get-Content -LiteralPath $latestPath -Raw | ConvertFrom-Json
    if ($failExit -eq 0 -or $fail.result -ne 'FAIL' -or $fail.failureStage -ne 'mutation' -or $fail.invocationId -eq $pass.invocationId -or
        $null -ne $fail.restoreExitCode -or $fail.sourceSha -ne $pass.sourceSha -or -not $fail.worktreeDirty -or
        $fail.inputsSha256 -eq $pass.inputsSha256 -or (Get-FileHash -LiteralPath $oldReceipt).Hash -ne $oldHash -or
        (Test-Path -LiteralPath (Join-Path $fail.resultsDirectory 'negative-console.txt'))) {
        throw 'The failed rerun did not replace the latest receipt while preserving the original PASS.'
    }
    $receipt.controls['lockedRestoreRerun'] = [ordered]@{ result = 'PASS'; priorInvocation = $pass.invocationId; failedInvocation = $fail.invocationId }
    Assert-ClientBuildSnapshotUnchanged -Before $snapshot -After (Get-ClientBuildSnapshot -RepositoryRoot $repoRoot)
    [void](Assert-ClientTestBuildIdentity -Build $build)
    $receipt.failureStage = $null
    $receipt.result = 'PASS'
    Save-IntegrityReceipt
    Write-Host "Evidence integrity controls passed (test runtime closure, ignored Compile/EmbeddedResource inputs, failed locked-restore rerun); invocation $invocationId."
} catch {
    if ($receiptReady) { $receipt.failureStage = $phase; $receipt.result = 'FAIL'; Save-IntegrityReceipt }
    Write-Error $_ -ErrorAction Continue
    exit 1
} finally {
    $env:MYWHMS_RUNNER_NEGATIVE_CONTROL = $priorNegative
    if ($worktreeAdded) {
        & git -C $repoRoot worktree remove --force $worktree
        if ($LASTEXITCODE -ne 0) { Write-Warning 'Could not remove the owned disposable worktree; inspect its path before cleanup.' }
    }
}
exit 0
