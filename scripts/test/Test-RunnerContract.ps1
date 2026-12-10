#Requires -Version 7.2
[CmdletBinding()]
param([ValidateSet('Debug','Release')][string]$Configuration = 'Release', [string]$ResultsDirectory = 'artifacts/WF-00/runner-contract')
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$results = [IO.Path]::GetFullPath($ResultsDirectory, $repoRoot)
$script = Join-Path $PSScriptRoot 'Test-Client.ps1'
$pwshExecutable = Join-Path $PSHOME $(if ($IsWindows) { 'pwsh.exe' } else { 'pwsh' })
$previous = $env:MYWHMS_RUNNER_NEGATIVE_CONTROL
$receiptReady = $false
$phase = 'results-preflight'
function Save-RunnerContractReceipt {
    $contract.utc = [DateTime]::UtcNow.ToString('o')
    $contract | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $runReceiptPath -Encoding utf8NoBOM
    Copy-Item -LiteralPath $runReceiptPath -Destination $latestReceiptPath
}
function Read-RunnerControlReceipt {
    param([string]$Directory, [Guid]$InvocationId, [string]$Suite, [string]$Method = '')
    $path = Join-Path $Directory 'test-receipt.json'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Runner control did not produce a fresh receipt.' }
    $result = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    $runId = $InvocationId.ToString('N')
    $expectedResults = Join-Path $Directory "runs/$runId"
    if ($result.invocationId -ne $runId -or $result.buildId -ne $expectedBuild.buildId -or
        $result.sourceSha -ne $expectedBuild.sourceSha -or $result.inputsSha256 -ne $expectedBuild.inputs.sha256 -or
        $result.testSha256 -ne $expectedBuild.testSha256 -or $result.testOutputSha256 -ne $expectedBuild.testOutput.sha256 -or $result.configuration -ne $Configuration -or
        $result.suite -ne $Suite -or $result.method -ne $Method -or $result.resultsDirectory -ne $expectedResults -or
        $result.executionPhase -ne 'completed' -or -not $result.runnerStarted -or -not $result.reportPresent) {
        throw 'Runner control did not execute with this invocation, build identity and requested suite/filter. Preflight failures cannot qualify the runner.'
    }
    $xmlPath = Join-Path $expectedResults 'tests.xml'
    $expectedCommand = @($expectedBuild.testExecutable, '-trait', "Suite=$Suite", '-xml', $xmlPath, '-failSkips', '-failWarns', '-noAutoReporters')
    if ($Method) { $expectedCommand += @('-method', $Method) }
    if (-not (Test-Path -LiteralPath $xmlPath -PathType Leaf) -or
        (ConvertTo-Json -InputObject @($result.command) -Compress) -ne (ConvertTo-Json -InputObject $expectedCommand -Compress) -or
        $result.errors -ne 0 -or $result.skipped -ne 0 -or $result.notRun -ne 0) {
        throw 'Runner control has no fresh report for the exact command or contains runner errors/skips.'
    }
    return $result
}
try {
    $contractId = [Guid]::NewGuid().ToString('N')
    $runResults = Join-Path $results "runs/$contractId"
    New-Item -ItemType Directory -Path $runResults | Out-Null
    $runReceiptPath = Join-Path $runResults 'runner-contract.json'
    $latestReceiptPath = Join-Path $results 'runner-contract.json'
    if (Test-Path -LiteralPath $latestReceiptPath -PathType Leaf) {
        Copy-Item -LiteralPath $latestReceiptPath -Destination (Join-Path $runResults 'previous-runner-contract.json')
    }
    $contract = [ordered]@{
        schemaVersion = 1; invocationId = $contractId; startedUtc = [DateTime]::UtcNow.ToString('o'); utc = $null
        sourceSha = $null; buildId = $null; inputsSha256 = $null; testSha256 = $null; testOutputSha256 = $null; configuration = $Configuration
        negativeFixture = 'NOT_RUN'; restoredFixture = 'NOT_RUN'; zeroTests = 'NOT_RUN'; result = 'FAIL'
        failureStage = $phase; resultsDirectory = $runResults; controls = [ordered]@{}
    }
    $receiptReady = $true
    Save-RunnerContractReceipt
    $phase = 'build-preflight'
    $expectedBuild = Get-Content -LiteralPath (Join-Path $repoRoot "artifacts/build/$Configuration/build-receipt.json") -Raw | ConvertFrom-Json
    $contract.sourceSha = $expectedBuild.sourceSha
    $contract.buildId = $expectedBuild.buildId
    $contract.inputsSha256 = $expectedBuild.inputs.sha256
    $contract.testSha256 = $expectedBuild.testSha256
    $contract.testOutputSha256 = $expectedBuild.testOutput.sha256
    foreach ($control in @('negative', 'restored', 'zero-tests')) {
        $contract.controls[$control] = [ordered]@{ invocationId = [Guid]::NewGuid(); directory = Join-Path $runResults $control }
    }
    Save-RunnerContractReceipt
    $phase = 'negative-control'
    $negativeControl = $contract.controls['negative']
    $env:MYWHMS_RUNNER_NEGATIVE_CONTROL = '1'
    & $pwshExecutable -NoProfile -File $script -Suite RunnerQualification -Configuration $Configuration -ResultsDirectory $negativeControl.directory -InvocationId $negativeControl.invocationId
    $negativeExit = $LASTEXITCODE
    $negative = Read-RunnerControlReceipt -Directory $negativeControl.directory -InvocationId $negativeControl.invocationId -Suite RunnerQualification
    if ($negativeExit -eq 0 -or $negative.runnerExitCode -eq 0 -or $negative.total -ne 1 -or $negative.failed -ne 1 -or $negative.result -ne 'FAIL') {
        throw 'The deliberate failing fixture was not discovered/reported as a failure.'
    }
    $contract.negativeFixture = 'FAIL_EXPECTED'
    $phase = 'restored-control'
    $restoredControl = $contract.controls['restored']
    $env:MYWHMS_RUNNER_NEGATIVE_CONTROL = $null
    & $pwshExecutable -NoProfile -File $script -Suite RunnerQualification -Configuration $Configuration -ResultsDirectory $restoredControl.directory -InvocationId $restoredControl.invocationId
    $restoredExit = $LASTEXITCODE
    $restored = Read-RunnerControlReceipt -Directory $restoredControl.directory -InvocationId $restoredControl.invocationId -Suite RunnerQualification
    if ($restoredExit -ne 0 -or $restored.runnerExitCode -ne 0 -or $restored.total -ne 1 -or $restored.failed -ne 0 -or $restored.result -ne 'PASS') {
        throw 'Restored runner fixture did not pass.'
    }
    $contract.restoredFixture = 'PASS'
    $phase = 'zero-test-control'
    $zeroControl = $contract.controls['zero-tests']
    & $pwshExecutable -NoProfile -File $script -Suite Unit -Configuration $Configuration -ResultsDirectory $zeroControl.directory -InvocationId $zeroControl.invocationId -Method '__WF00_NoSuchTest__'
    $zeroExit = $LASTEXITCODE
    $zero = Read-RunnerControlReceipt -Directory $zeroControl.directory -InvocationId $zeroControl.invocationId -Suite Unit -Method '__WF00_NoSuchTest__'
    if ($zeroExit -eq 0 -or $zero.total -ne 0 -or $zero.failed -ne 0 -or $zero.result -ne 'FAIL') { throw 'Zero-test execution was not rejected.' }
    $contract.zeroTests = 'REJECTED'
    $contract.result = 'PASS'
    $contract.failureStage = $null
    Save-RunnerContractReceipt
    Write-Host "Runner contract passed: failure propagation, restored success and zero-test rejection; invocation $contractId."
} catch {
    if ($receiptReady) {
        $contract.result = 'FAIL'
        $contract.failureStage = $phase
        Save-RunnerContractReceipt
    }
    Write-Error $_ -ErrorAction Continue
    exit 1
} finally { $env:MYWHMS_RUNNER_NEGATIVE_CONTROL = $previous }
exit 0
