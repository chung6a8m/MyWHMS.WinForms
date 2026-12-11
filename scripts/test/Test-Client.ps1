#Requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Unit', 'PackageProbe', 'RunnerQualification', 'FirstFlow')][string]$Suite,
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [Parameter(Mandatory)][string]$ResultsDirectory,
    [string]$PackageDirectory,
    [string]$Method,
    [Guid]$InvocationId = [Guid]::NewGuid()
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$previousPackage = $env:MYWHMS_PACKAGE_DIRECTORY
$previousResults = $env:MYWHMS_TEST_RESULTS_DIRECTORY
. (Join-Path $PSScriptRoot '../common/BuildInputs.ps1')
$receiptReady = $false
$phase = 'results-preflight'
function Save-TestReceipt {
    $receipt.utc = [DateTime]::UtcNow.ToString('o')
    $receipt | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $receiptPath -Encoding utf8NoBOM
    Copy-Item -LiteralPath $receiptPath -Destination $latestReceiptPath
}
Push-Location $repoRoot
try {
    $resultsRoot = [IO.Path]::GetFullPath($ResultsDirectory, $repoRoot)
    $package = $null
    if ($PackageDirectory) {
        $package = [IO.Path]::GetFullPath($PackageDirectory, $repoRoot)
        if ($resultsRoot.Equals($package, [StringComparison]::OrdinalIgnoreCase) -or $resultsRoot.StartsWith($package.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw 'ResultsDirectory must be outside the staged package.'
        }
    }
    $runId = $InvocationId.ToString('N')
    $results = Join-Path $resultsRoot "runs/$runId"
    # Never delete or reuse a previous run's XML, launch captures or receipt.
    New-Item -ItemType Directory -Path $results | Out-Null
    $xmlPath = Join-Path $results 'tests.xml'
    $receiptPath = Join-Path $results 'test-receipt.json'
    $latestReceiptPath = Join-Path $resultsRoot 'test-receipt.json'
    if (Test-Path -LiteralPath $latestReceiptPath -PathType Leaf) {
        Copy-Item -LiteralPath $latestReceiptPath -Destination (Join-Path $results 'previous-test-receipt.json')
    }
    $receipt = [ordered]@{
        schemaVersion = 1; invocationId = $runId; startedUtc = [DateTime]::UtcNow.ToString('o'); utc = $null
        sourceSha = $null; buildId = $null; worktreeDirty = $null; inputsSha256 = $null; testSha256 = $null; testOutputSha256 = $null
        suite = $Suite; method = $Method; configuration = $Configuration; resultsDirectory = $results
        runner = 'xunit.v3 native in-process exe'; runnerPackage = '4.0.4'; runnerStarted = $false; runnerExitCode = $null
        executionPhase = 'preflight'; failureStage = $phase; reportPresent = $false
        total = 0; failed = 0; errors = 0; skipped = 0; notRun = 0; result = 'FAIL'
        os = [Runtime.InteropServices.RuntimeInformation]::OSDescription; sdk = $null; frameworkRelease = $null; locks = @(); package = $null
        githubRunId = $env:GITHUB_RUN_ID; githubRunAttempt = $env:GITHUB_RUN_ATTEMPT; command = @()
    }
    $receiptReady = $true
    Save-TestReceipt
    $phase = 'build-preflight'
    $buildReceiptPath = Join-Path $repoRoot "artifacts/build/$Configuration/build-receipt.json"
    if (-not (Test-Path -LiteralPath $buildReceiptPath -PathType Leaf)) { throw 'Run Build-Client.ps1 for this configuration first.' }
    $build = Get-Content -LiteralPath $buildReceiptPath -Raw | ConvertFrom-Json
    if ('buildId' -notin $build.PSObject.Properties.Name -or 'appOutput' -notin $build.PSObject.Properties.Name -or 'testOutput' -notin $build.PSObject.Properties.Name -or
        $build.schemaVersion -ne 1 -or $build.configuration -ne $Configuration -or $build.exitCode -ne 0 -or $build.result -ne 'PASS') {
        throw 'Build receipt has no current successful build identity. Rebuild the candidate.'
    }
    $snapshot = Get-ClientBuildSnapshot -RepositoryRoot $repoRoot
    $sourceSha = $snapshot.sourceSha
    $receipt.sourceSha = $sourceSha
    $receipt.buildId = $build.buildId
    $receipt.worktreeDirty = $snapshot.worktreeDirty
    $receipt.inputsSha256 = $snapshot.inputs.sha256
    $receipt.testSha256 = $build.testSha256
    $receipt.sdk = $build.sdk
    $receipt.locks = $build.locks
    if ($build.sourceSha -ne $sourceSha) { throw 'Build receipt does not match this source commit. Rebuild the candidate.' }
    if ($snapshot.inputs.sha256 -ne $build.inputs.sha256) { throw 'Source, dependencies or harness inputs changed after the recorded build. Rebuild before testing.' }
    $buildProperties = @("-p:Configuration=$Configuration", '-p:Platform=x64', "-p:SourceRevisionId=$sourceSha", "-p:ArtifactsPath=$($build.artifactsPath)")
    $phase = 'effective-input-preflight'
    Assert-ClientEffectiveProjectInputs -RepositoryRoot $repoRoot -Inputs $snapshot.inputs -BuildProperties $buildProperties -ArtifactsPath $build.artifactsPath
    $testExe = $build.testExecutable
    $phase = 'package-preflight'
    if ($Suite -eq 'PackageProbe') {
        if (-not $package) { throw 'PackageProbe requires an explicit PackageDirectory.' }
        $receipt.package = Assert-ClientPackageBuildIdentity -Build $build -PackageDirectory $package
        $env:MYWHMS_PACKAGE_DIRECTORY = $package
    } elseif ($PackageDirectory) { throw 'PackageDirectory is only valid for PackageProbe.' }
    $phase = 'platform-preflight'
    if (-not $IsWindows) { throw 'This runner executes net48 on Windows. A Linux cross-build is not runtime evidence.' }
    $receipt.frameworkRelease = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full').Release
    $env:MYWHMS_TEST_RESULTS_DIRECTORY = $results
    $runnerArguments = @('-trait', "Suite=$Suite", '-xml', $xmlPath, '-failSkips', '-failWarns', '-noAutoReporters')
    if ($Method) { $runnerArguments += @('-method', $Method) }
    $receipt.command = @($testExe) + $runnerArguments
    $phase = 'test-output-preflight'
    $receipt.testOutputSha256 = Assert-ClientTestBuildIdentity -Build $build
    $phase = 'runner-launch'
    $receipt.executionPhase = 'running'
    $receipt.runnerStarted = $true
    $receipt.failureStage = $phase
    Save-TestReceipt
    & $testExe @runnerArguments 2>&1 | Tee-Object -FilePath (Join-Path $results 'console.txt')
    $receipt.runnerExitCode = $LASTEXITCODE
    $phase = 'test-output-postflight'
    [void](Assert-ClientTestBuildIdentity -Build $build)
    $phase = 'runner-report'
    $receipt.reportPresent = Test-Path -LiteralPath $xmlPath -PathType Leaf
    if ($receipt.reportPresent) {
        [xml]$report = Get-Content -LiteralPath $xmlPath -Raw
        foreach ($assembly in $report.SelectNodes('/assemblies/assembly')) {
            $receipt.total += [int]$assembly.GetAttribute('total')
            $receipt.failed += [int]$assembly.GetAttribute('failed')
            $receipt.errors += [int]$assembly.GetAttribute('errors')
            $receipt.skipped += [int]$assembly.GetAttribute('skipped')
            $receipt.notRun += [int]$assembly.GetAttribute('not-run')
        }
    }
    $passed = $receipt.reportPresent -and $receipt.total -gt 0 -and $receipt.runnerExitCode -eq 0 -and
        $receipt.failed -eq 0 -and $receipt.errors -eq 0 -and $receipt.skipped -eq 0 -and $receipt.notRun -eq 0
    $receipt.executionPhase = 'completed'
    $receipt.result = $(if ($passed) { 'PASS' } else { 'FAIL' })
    $receipt.failureStage = $(if ($passed) { $null } else { 'test-results' })
    Save-TestReceipt
    if (-not $passed) {
        throw "Suite failed: total=$($receipt.total) failed=$($receipt.failed) errors=$($receipt.errors) skipped=$($receipt.skipped) notRun=$($receipt.notRun) runnerExit=$($receipt.runnerExitCode). Zero-test runs never pass."
    }
    Write-Host "$Suite passed: $($receipt.total) tests, 0 failures. Tested source $sourceSha; invocation $runId."
} catch {
    if ($receiptReady) {
        $receipt.result = 'FAIL'
        if ($receipt.executionPhase -ne 'completed') { $receipt.failureStage = $phase }
        Save-TestReceipt
    }
    Write-Error $_ -ErrorAction Continue
    exit 1
} finally {
    $env:MYWHMS_PACKAGE_DIRECTORY = $previousPackage
    $env:MYWHMS_TEST_RESULTS_DIRECTORY = $previousResults
    Pop-Location
}
exit 0
