#Requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$InstalledPackage,
    [Parameter(Mandatory)][string]$InstalledBuildReceipt,
    [Parameter(Mandatory)][string]$UpdatePackage,
    [Parameter(Mandatory)][string]$UpdateBuildReceipt,
    [Parameter(Mandatory)][string]$ResultsDirectory
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../common/BuildInputs.ps1')

$results = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ResultsDirectory)
if (Test-Path -LiteralPath $results) { throw 'Use a new results directory.' }
[void][IO.Directory]::CreateDirectory($results)
$source = Get-Content -LiteralPath $InstalledBuildReceipt -Raw | ConvertFrom-Json
$update = Get-Content -LiteralPath $UpdateBuildReceipt -Raw | ConvertFrom-Json
if ($source.sourceSha -ne $update.sourceSha -or $source.worktreeDirty -or $update.worktreeDirty -or
    [version]$source.appVersion -ge [version]$update.appVersion) { throw 'Supply clean candidate builds with increasing versions.' }
[void](Assert-ClientTestBuildIdentity -Build $source)
$pack = Join-Path $PSScriptRoot '../distribution/New-ClientRelease.ps1'
$manager = (Resolve-Path (Join-Path $PSScriptRoot '../distribution/Manage-ClientInstallation.ps1')).Path
$initial = & $pack -PackageDirectory $InstalledPackage -BuildReceipt $InstalledBuildReceipt -Archive (Join-Path $results 'initial.zip')
$next = & $pack -PackageDirectory $UpdatePackage -BuildReceipt $UpdateBuildReceipt -Archive (Join-Path $results 'update.zip')
$installArguments = @{
    Action = 'Install'; InstallRoot = Join-Path $results 'installation'; Archive = $initial.Archive; ExpectedSha256 = $initial.Sha256
}
$installation = & $manager @installArguments
[void][IO.Directory]::CreateDirectory($installation.UserData)
Copy-Item -LiteralPath $next.Catalog -Destination (Join-Path $installation.UserData 'update-feed.json')
$probePath = Join-Path $results 'installed-probe.json'
$probe = Start-Process -FilePath $installation.Executable -ArgumentList @('--probe-output', ('"' + $probePath + '"')) -WindowStyle Hidden -Wait -PassThru
if ($probe.ExitCode -ne 0 -or !(Test-Path -LiteralPath $probePath)) { throw 'Installed package did not pass the startup probe.' }

$env:MYWHMS_DISTRIBUTION_INSTALLATION = $installation.InstallRoot
$env:MYWHMS_DISTRIBUTION_USER_DATA = $installation.UserData
$env:MYWHMS_DISTRIBUTION_MANAGER = $manager
$report = Join-Path $results 'trial.xml'
try {
    & $source.testExecutable -trait Suite=DistributionTrial -result-xml $report -failSkips -failWarns -noAutoReporters |
        Tee-Object -FilePath (Join-Path $results 'trial-console.txt')
    $code = $LASTEXITCODE
} finally {
    Remove-Item Env:MYWHMS_DISTRIBUTION_INSTALLATION,Env:MYWHMS_DISTRIBUTION_USER_DATA,Env:MYWHMS_DISTRIBUTION_MANAGER
}
$total = 0
if (Test-Path -LiteralPath $report) {
    [xml]$xml = Get-Content -LiteralPath $report -Raw
    $total = [int]$xml.assemblies.assembly.total
}
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
try {
    $elevated = [Security.Principal.WindowsPrincipal]::new($identity).IsInRole('Administrator')
} finally { $identity.Dispose() }
[ordered]@{
    utc = [DateTime]::UtcNow.ToString('o'); source = $source.sourceSha; build = $source.buildId
    updateBuild = $update.buildId; installed = $initial; available = $next; installation = $installation
    os = [Runtime.InteropServices.RuntimeInformation]::OSDescription; frameworkRelease = $source.frameworkRelease
    architecture = $source.processArchitecture; sdk = $source.sdk; locks = $source.locks; elevated = $elevated
    backend = $next.Backend; probe = $probePath; runner = $source.testExecutable; report = $report
    tests = $total; testExitCode = $code
    result = if ($code -eq 0 -and $total -eq 1) { 'PASS' } else { 'FAIL' }
} | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $results 'trial-receipt.json') -Encoding utf8NoBOM
if ($code -ne 0 -or $total -ne 1) { throw 'The distribution trial failed.' }
