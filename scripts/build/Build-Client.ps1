#Requires -Version 7.2
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [switch]$LockedRestore,
    [string]$PackageDirectory,
    [ValidatePattern('^\d+\.\d+\.\d+\.\d+$')][string]$ClientVersion
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
. (Join-Path $PSScriptRoot '../common/BuildInputs.ps1')
Push-Location $repoRoot
try {
    $sdk = (Get-Content (Join-Path $repoRoot 'global.json') -Raw | ConvertFrom-Json).sdk.version
    $actualSdk = (& dotnet --version).Trim()
    if ($LASTEXITCODE -ne 0 -or $actualSdk -ne $sdk) { throw "Install the exact SDK $sdk from global.json." }
    $sourceSha = (& git rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Cannot identify source commit.' }
    $stage = $null
    if ($PackageDirectory) {
        $stage = [IO.Path]::GetFullPath($PackageDirectory, $repoRoot)
        if (Test-Path -LiteralPath $stage) {
            if (-not (Test-Path -LiteralPath $stage -PathType Container) -or
                ((Get-Item -LiteralPath $stage).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 -or
                @(Get-ChildItem -LiteralPath $stage -Force).Count -gt 0) {
                throw 'PackageDirectory must be empty or new and may not be a reparse point. Existing content is never deleted.'
            }
        }
    }
    $buildId = [Guid]::NewGuid().ToString('N')
    $receiptDirectory = Join-Path $repoRoot "artifacts/build/$Configuration"
    $buildDirectory = Join-Path $receiptDirectory "runs/$buildId"
    $outputMode = $(if ($stage) { 'fresh-package' } else { 'incremental' })
    $artifactsPath = $(if ($stage) { Join-Path $buildDirectory 'outputs' } else { Join-Path $receiptDirectory 'incremental' })
    New-Item -ItemType Directory -Path $buildDirectory | Out-Null
    # Packaging owns fresh bin/obj; routine builds reuse one SDK tree per configuration.
    # Per-run receipts stay separate, and both modes retain the shared NuGet cache.
    # Pass exactly the same output/configuration properties to restore, build and TargetPath queries.
    $buildProperties = @("-p:Configuration=$Configuration", '-p:Platform=x64', "-p:SourceRevisionId=$sourceSha", "-p:ArtifactsPath=$artifactsPath")
    if ($ClientVersion) { $buildProperties += "-p:Version=$ClientVersion" }
    $restoreArguments = @('restore', 'MyWHMS.WinForms.sln', '--configfile', 'NuGet.config', '--verbosity', 'minimal', '-m:1') + $buildProperties
    if ($LockedRestore) { $restoreArguments += '--locked-mode' }
    & dotnet @restoreArguments
    if ($LASTEXITCODE -ne 0) { throw 'NuGet restore failed.' }
    # Restore may create the first lockfiles. The compilation identity begins only after it completes.
    $beforeBuild = Get-ClientBuildSnapshot -RepositoryRoot $repoRoot
    if ($beforeBuild.sourceSha -ne $sourceSha) { throw 'Source commit changed during restore. Rebuild the stable candidate.' }
    $worktreeDirty = $beforeBuild.worktreeDirty
    $inputs = $beforeBuild.inputs
    Assert-ClientEffectiveProjectInputs -RepositoryRoot $repoRoot -Inputs $inputs -BuildProperties $buildProperties -ArtifactsPath $artifactsPath
    & dotnet build MyWHMS.WinForms.sln --no-restore --verbosity minimal '-m:1' @buildProperties
    if ($LASTEXITCODE -ne 0) { throw 'Client/test build failed.' }
    $afterCompile = Get-ClientBuildSnapshot -RepositoryRoot $repoRoot
    Assert-ClientBuildSnapshotUnchanged -Before $beforeBuild -After $afterCompile
    Assert-ClientEffectiveProjectInputs -RepositoryRoot $repoRoot -Inputs $afterCompile.inputs -BuildProperties $buildProperties -ArtifactsPath $artifactsPath
    $appExe = (& dotnet msbuild src/MyWHMS.WinForms/MyWHMS.WinForms.csproj -nologo @buildProperties '-getProperty:TargetPath').Trim()
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $appExe -PathType Leaf)) { throw 'Built application is missing.' }
    $testExe = (& dotnet msbuild tests/MyWHMS.Client.Tests/MyWHMS.Client.Tests.csproj -nologo @buildProperties '-getProperty:TargetPath').Trim()
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $testExe -PathType Leaf)) { throw 'Built test runner is missing.' }
    foreach ($executable in @($appExe, $testExe)) {
        if (-not [IO.Path]::GetFullPath($executable).StartsWith($artifactsPath + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw 'Built executable is outside the configured SDK output directory.'
        }
    }
    $locks = @($inputs.files | Where-Object { $_.path -in @('src/MyWHMS.WinForms/packages.lock.json', 'tests/MyWHMS.Client.Tests/packages.lock.json') })
    if ($locks.Count -ne 2) { throw 'Both project lockfiles are required.' }
    $msbuild = (& dotnet msbuild -version -nologo | Select-Object -Last 1).Trim()
    $sdkLine = & dotnet --list-sdks | Where-Object { $_.StartsWith("$sdk ") } | Select-Object -First 1
    if ($sdkLine -notmatch '\[(.+)\]$') { throw 'Cannot identify compiler path.' }
    $compiler = (& dotnet (Join-Path $Matches[1] "$sdk/Roslyn/bincore/csc.dll") -version | Out-String).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Cannot identify compiler.' }
    $frameworkRelease = $null
    $visualStudio = @()
    if ($IsWindows) {
        $frameworkRelease = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full').Release
        $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
        if (Test-Path -LiteralPath $vswhere) {
            $visualStudio = @(& $vswhere -products '*' -format json | ConvertFrom-Json | ForEach-Object {
                [ordered]@{ displayName = $_.displayName; installationVersion = $_.installationVersion }
            })
        }
    }
    $outputDirectory = Split-Path $appExe
    $appOutput = Get-ClientFileInventory -Directory $outputDirectory
    $testOutput = Get-ClientFileInventory -Directory (Split-Path $testExe)
    $appSha256 = (Get-FileHash -LiteralPath $appExe -Algorithm SHA256).Hash.ToLowerInvariant()
    $appVersion = [Reflection.AssemblyName]::GetAssemblyName($appExe).Version.ToString()
    $testSha256 = (Get-FileHash -LiteralPath $testExe -Algorithm SHA256).Hash.ToLowerInvariant()
    $testApplicationCopy = Join-Path (Split-Path $testExe) 'MyWHMS.WinForms.exe'
    if (-not (Test-Path -LiteralPath $testApplicationCopy -PathType Leaf) -or
        (Get-FileHash -LiteralPath $testApplicationCopy -Algorithm SHA256).Hash.ToLowerInvariant() -ne $appSha256) {
        throw 'The referenced application in test output differs from the built application.'
    }
    if ($stage) {
        New-Item -ItemType Directory -Path $stage -Force | Out-Null
        Get-ChildItem -LiteralPath $outputDirectory -Force | Copy-Item -Destination $stage -Recurse
        $forbidden = @(Get-ChildItem -LiteralPath $stage -Recurse -Force | Where-Object {
            $_.Name -match '^(client\.settings\.json|appsettings\.Local\.json|logs|local-state|trial-data|\.env.*)$' -or $_.Name -match '\.(secrets\.json|pfx|p12|key)$'
        })
        if ($forbidden.Count -ne 0) { throw 'Package contains disallowed user state or secret file names.' }
        if ((Get-ClientFileInventory -Directory $stage).sha256 -ne $appOutput.sha256) { throw 'Staged files do not match the owned build output.' }
    }
    $verifiedInputs = Get-ClientBuildSnapshot -RepositoryRoot $repoRoot
    Assert-ClientBuildSnapshotUnchanged -Before $beforeBuild -After $verifiedInputs
    Assert-ClientEffectiveProjectInputs -RepositoryRoot $repoRoot -Inputs $verifiedInputs.inputs -BuildProperties $buildProperties -ArtifactsPath $artifactsPath
    $receipt = [ordered]@{
        schemaVersion = 1; buildId = $buildId; sourceSha = $sourceSha; worktreeDirty = $worktreeDirty
        utc = [DateTime]::UtcNow.ToString('o'); configuration = $Configuration
        targetFramework = 'net48'; platform = 'x64'; sdk = $actualSdk; msbuild = $msbuild; compiler = $compiler
        os = [Runtime.InteropServices.RuntimeInformation]::OSDescription
        processArchitecture = [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString()
        frameworkRelease = $frameworkRelease; visualStudio = $visualStudio
        runnerImage = $env:ImageOS; runnerImageVersion = $env:ImageVersion
        githubRunId = $env:GITHUB_RUN_ID; githubRunAttempt = $env:GITHUB_RUN_ATTEMPT
        locks = $locks; appExecutable = $appExe; testExecutable = $testExe
        appSha256 = $appSha256; appVersion = $appVersion; testSha256 = $testSha256
        appOutput = $appOutput; testOutput = $testOutput; buildDirectory = $buildDirectory; artifactsPath = $artifactsPath; outputMode = $outputMode; package = $null
        inputSnapshots = [ordered]@{ beforeBuildUtc = $beforeBuild.utc; afterCompileUtc = $afterCompile.utc; verifiedUtc = $verifiedInputs.utc; unchanged = $true }
        lockedRestore = [bool]$LockedRestore; powerShell = $PSVersionTable.PSVersion.ToString(); inputs = $inputs; exitCode = 0; result = 'PASS'
    }
    [void](Assert-ClientTestBuildIdentity -Build $receipt)
    if ($stage) {
        [ordered]@{
            schemaVersion = 1; buildId = $buildId; sourceSha = $sourceSha; worktreeDirty = $worktreeDirty; utc = $receipt.utc
            configuration = $Configuration; outputMode = $outputMode; targetFramework = 'net48'; platform = 'x64'; sdk = $actualSdk; locks = $locks
            inputsSha256 = $inputs.sha256; appSha256 = $receipt.appSha256; filesSha256 = $appOutput.sha256; files = $appOutput.files
        } | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $stage 'mywhms-package.json') -Encoding utf8NoBOM
        $receipt.package = Assert-ClientPackageBuildIdentity -Build $receipt -PackageDirectory $stage
        Write-Host "Package staged: $stage"
    }
    $receipt | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $buildDirectory 'build-receipt.json') -Encoding utf8NoBOM
    Copy-Item -LiteralPath (Join-Path $outputDirectory 'MyWHMS.WinForms.exe.config') -Destination (Join-Path $buildDirectory 'application.binding.config')
    Copy-Item -LiteralPath (Join-Path $buildDirectory 'build-receipt.json') -Destination (Join-Path $receiptDirectory 'build-receipt.json')
    Copy-Item -LiteralPath (Join-Path $buildDirectory 'application.binding.config') -Destination (Join-Path $receiptDirectory 'application.binding.config')
    Write-Host "Build succeeded: build=$buildId source=$sourceSha sdk=$actualSdk target=net48 x64 dirty=$worktreeDirty mode=$outputMode output=$artifactsPath"
} catch {
    Write-Error $_ -ErrorAction Continue
    exit 1
} finally { Pop-Location }
exit 0
