# Shared source-input identity for build and test receipts. No environment/configuration values are captured.
function Get-ClientBuildInputIdentity {
    param([Parameter(Mandatory)][string]$RepositoryRoot)
    $files = @(& git -C $RepositoryRoot -c core.quotePath=false ls-files --cached --others --exclude-standard |
        Where-Object { $_ -match '^(src/|tests/|scripts/|Directory\.(Build|Packages)\.(props|targets)$|global\.json$|NuGet\.config$|MyWHMS\.WinForms\.sln$|\.gitignore$|\.gitattributes$)' } |
        Sort-Object -Unique)
    if ($LASTEXITCODE -ne 0 -or $files.Count -eq 0) { throw 'Cannot identify build inputs.' }
    $entries = @($files | ForEach-Object {
        [ordered]@{ path = $_; sha256 = (Get-FileHash -LiteralPath (Join-Path $RepositoryRoot $_) -Algorithm SHA256).Hash.ToLowerInvariant() }
    })
    $canonical = ($entries | ForEach-Object { $_.path + '=' + $_.sha256 }) -join "`n"
    return [pscustomobject]@{ sha256 = Get-ClientTextSha256 $canonical; files = $entries }
}

# Validate evaluated, repository-local inputs in addition to Git's tracked/unignored file set.
# Generated SDK/locked-package inputs are derived from the pinned toolchain/restore graph,
# not collected as source files. Do not read or hash ignored local-state payloads.
function Assert-ClientEffectiveProjectInputs {
    param(
        [Parameter(Mandatory)][string]$RepositoryRoot,
        [Parameter(Mandatory)]$Inputs,
        [Parameter(Mandatory)][string[]]$BuildProperties,
        [Parameter(Mandatory)][string]$ArtifactsPath
    )
    $root = [IO.Path]::GetFullPath($RepositoryRoot)
    $outputs = [IO.Path]::GetFullPath($ArtifactsPath, $root).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    $comparison = $(if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal })
    $comparer = $(if ($IsWindows) { [StringComparer]::OrdinalIgnoreCase } else { [StringComparer]::Ordinal })
    $known = [Collections.Generic.HashSet[string]]::new($comparer)
    foreach ($entry in $Inputs.files) { [void]$known.Add([string]$entry.path) }

    function Assert-RecordedInput([string]$Path, [string]$Kind, [string]$ProjectDirectory, [string]$ProjectName) {
        if ([string]::IsNullOrWhiteSpace($Path)) { return }
        $full = [IO.Path]::GetFullPath($Path, $ProjectDirectory)
        $relative = [IO.Path]::GetRelativePath($root, $full).Replace('\','/')
        # SDK and locked package inputs outside the repository are toolchain/restore inputs.
        # Project-local source/resource/content/explicit imports must be recorded.
        if ([IO.Path]::IsPathRooted($relative) -or $relative -eq '..' -or $relative.StartsWith('../', [StringComparison]::Ordinal)) { return }
        if ($Kind -eq 'GeneratedImport' -and $full.StartsWith($outputs, $comparison) -and
            $full -match '\.nuget\.g\.(props|targets)$') { return }
        if (-not $known.Contains($relative)) {
            throw "Unrecorded effective build input ($Kind) in $ProjectName. Record the legitimate input or explicitly exclude local state from the project."
        }
    }

    Push-Location $root
    try {
        foreach ($project in @('src/MyWHMS.WinForms/MyWHMS.WinForms.csproj', 'tests/MyWHMS.Client.Tests/MyWHMS.Client.Tests.csproj')) {
            $projectDirectory = Split-Path ([IO.Path]::GetFullPath($project, $root))
            $projectName = Split-Path $project -Leaf
            $json = & dotnet msbuild $project -nologo @BuildProperties '-getItem:Compile,EmbeddedResource,Content,None,AdditionalFiles,Analyzer,ProjectReference,Reference' '-getProperty:MSBuildAllProjects,DirectoryBuildPropsPath,DirectoryBuildTargetsPath,ApplicationManifest,AppConfig,Win32Resource,ApplicationIcon'
            if ($LASTEXITCODE -ne 0) { throw "Cannot evaluate build inputs for $projectName." }
            $evaluation = ($json | Out-String) | ConvertFrom-Json
            foreach ($group in $evaluation.Items.PSObject.Properties) {
                foreach ($item in $group.Value) {
                    if ($group.Name -eq 'None') {
                        $copy = @($item.PSObject.Properties | Where-Object { $_.Name -in @('CopyToOutputDirectory','CopyToPublishDirectory') -and $_.Value -and $_.Value -ne 'Never' })
                        if ($copy.Count -eq 0) { continue }
                    }
                    if ($group.Name -eq 'Reference') {
                        $hint = $item.PSObject.Properties['HintPath']
                        if ($null -ne $hint) { Assert-RecordedInput $hint.Value 'Reference' $projectDirectory $projectName }
                        continue
                    }
                    Assert-RecordedInput $item.FullPath $group.Name $projectDirectory $projectName
                }
            }
            foreach ($property in @('DirectoryBuildPropsPath','DirectoryBuildTargetsPath','ApplicationManifest','AppConfig','Win32Resource','ApplicationIcon')) {
                Assert-RecordedInput $evaluation.Properties.$property $property $projectDirectory $projectName
            }
            foreach ($import in ($evaluation.Properties.MSBuildAllProjects -split ';')) {
                Assert-RecordedInput $import 'GeneratedImport' $projectDirectory $projectName
            }
        }
    } finally { Pop-Location }
}

function Get-ClientTextSha256 {
    param([Parameter(Mandatory)][AllowEmptyString()][string]$Text)
    $hash = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($hash.ComputeHash([Text.Encoding]::UTF8.GetBytes($Text))).Replace('-', '').ToLowerInvariant() }
    finally { $hash.Dispose() }
}

function Get-ClientBuildSnapshot {
    param([Parameter(Mandatory)][string]$RepositoryRoot)
    $sourceSha = (& git -C $RepositoryRoot rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Cannot identify source commit.' }
    $status = & git -C $RepositoryRoot status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'Cannot identify working-tree state.' }
    return [pscustomobject]@{
        sourceSha = $sourceSha; worktreeDirty = -not [string]::IsNullOrWhiteSpace(($status | Out-String))
        utc = [DateTime]::UtcNow.ToString('o'); inputs = Get-ClientBuildInputIdentity -RepositoryRoot $RepositoryRoot
    }
}

function Assert-ClientBuildSnapshotUnchanged {
    param([Parameter(Mandatory)]$Before, [Parameter(Mandatory)]$After)
    if ($Before.sourceSha -ne $After.sourceSha -or $Before.inputs.sha256 -ne $After.inputs.sha256 -or $Before.worktreeDirty -ne $After.worktreeDirty) {
        throw 'Source commit, build inputs or working-tree state changed during the build. No success receipt or package manifest can be issued; rebuild the stable candidate.'
    }
}

function Get-ClientFileInventorySha256 {
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Files)
    # Explicit key access works for both in-memory dictionaries and JSON-deserialized objects.
    $canonical = ($Files | Sort-Object -Property { [string]$_.path } -CaseSensitive | ForEach-Object { $_.path + '=' + $_.length + '=' + $_.sha256 }) -join "`n"
    return Get-ClientTextSha256 $canonical
}

function Get-ClientFileInventory {
    param([Parameter(Mandatory)][string]$Directory, [string[]]$Exclude = @())
    $root = [IO.Path]::GetFullPath($Directory)
    $pending = [Collections.Generic.Stack[IO.DirectoryInfo]]::new()
    $pending.Push([IO.DirectoryInfo]::new($root))
    $files = [Collections.Generic.List[object]]::new()
    while ($pending.Count -gt 0) {
        $current = $pending.Pop()
        if (($current.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw 'Build/package directories may not contain reparse points.' }
        foreach ($item in $current.EnumerateFileSystemInfos()) {
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw 'Build/package files may not contain reparse points.' }
            if (($item.Attributes -band [IO.FileAttributes]::Directory) -ne 0) { $pending.Push([IO.DirectoryInfo]$item); continue }
            $relativePath = [IO.Path]::GetRelativePath($root, $item.FullName).Replace('\','/')
            if ($relativePath -in $Exclude) { continue }
            $files.Add([ordered]@{ path = $relativePath; length = $item.Length; sha256 = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash.ToLowerInvariant() })
        }
    }
    $entries = @($files | Sort-Object -Property { [string]$_.path } -CaseSensitive)
    return [pscustomobject]@{ sha256 = Get-ClientFileInventorySha256 -Files $entries; files = $entries }
}

function Assert-ClientTestBuildIdentity {
    param([Parameter(Mandatory)]$Build)
    if ($null -eq $Build.testOutput -or -not $Build.testOutput.sha256) {
        throw 'Build receipt has no complete test output inventory. Rebuild the candidate.'
    }
    $directory = Split-Path $Build.testExecutable
    $applicationCopy = Join-Path $directory 'MyWHMS.WinForms.exe'
    if (-not (Test-Path -LiteralPath $Build.testExecutable -PathType Leaf) -or
        (Get-FileHash -LiteralPath $Build.testExecutable -Algorithm SHA256).Hash.ToLowerInvariant() -ne $Build.testSha256 -or
        -not (Test-Path -LiteralPath $applicationCopy -PathType Leaf) -or
        (Get-FileHash -LiteralPath $applicationCopy -Algorithm SHA256).Hash.ToLowerInvariant() -ne $Build.appSha256) {
        throw 'Test executable or referenced application copy does not match the build receipt.'
    }
    $actual = Get-ClientFileInventory -Directory $directory
    if ((Get-ClientFileInventorySha256 -Files @($Build.testOutput.files)) -ne $Build.testOutput.sha256 -or
        $actual.sha256 -ne $Build.testOutput.sha256) {
        throw 'Test output inventory no longer matches the recorded build.'
    }
    return $actual.sha256
}

function Assert-ClientPackageBuildIdentity {
    param([Parameter(Mandatory)]$Build, [Parameter(Mandatory)][string]$PackageDirectory)
    $manifestPath = Join-Path $PackageDirectory 'mywhms-package.json'
    if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) { throw 'Package manifest is missing.' }
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    foreach ($field in @('buildId', 'configuration', 'outputMode', 'inputsSha256', 'appSha256', 'filesSha256')) {
        if ($field -notin $manifest.PSObject.Properties.Name) { throw 'Package manifest has no current build provenance. Stage the current build again.' }
    }
    if ($Build.outputMode -ne 'fresh-package' -or $manifest.outputMode -ne 'fresh-package') {
        throw 'Package qualification requires a fresh-package build and manifest. Run Build-Client.ps1 with an explicit PackageDirectory.'
    }
    if ($manifest.schemaVersion -ne 1 -or $manifest.sourceSha -ne $Build.sourceSha -or $manifest.buildId -ne $Build.buildId -or
        $manifest.configuration -ne $Build.configuration -or $manifest.inputsSha256 -ne $Build.inputs.sha256 -or
        $manifest.appSha256 -ne $Build.appSha256 -or $manifest.filesSha256 -ne $Build.appOutput.sha256 -or
        $manifest.worktreeDirty -ne $Build.worktreeDirty -or $manifest.targetFramework -ne $Build.targetFramework -or
        $manifest.platform -ne $Build.platform -or $manifest.sdk -ne $Build.sdk) {
        throw 'Staged package does not match the current build and its exact source inputs.'
    }
    $expectedLocks = ($Build.locks | Sort-Object -Property { [string]$_.path } | ForEach-Object { $_.path + '=' + $_.sha256 }) -join "`n"
    $packageLocks = ($manifest.locks | Sort-Object -Property { [string]$_.path } | ForEach-Object { $_.path + '=' + $_.sha256 }) -join "`n"
    if ($expectedLocks -ne $packageLocks -or (Get-ClientFileInventorySha256 -Files @($manifest.files)) -ne $Build.appOutput.sha256) {
        throw 'Package dependency locks or recorded inventory do not match the current build.'
    }
    $actual = Get-ClientFileInventory -Directory $PackageDirectory -Exclude 'mywhms-package.json'
    $appExe = Join-Path $PackageDirectory 'MyWHMS.WinForms.exe'
    if ($actual.sha256 -ne $Build.appOutput.sha256 -or -not (Test-Path -LiteralPath $appExe -PathType Leaf) -or
        (Get-FileHash -LiteralPath $appExe -Algorithm SHA256).Hash.ToLowerInvariant() -ne $Build.appSha256) {
        throw 'Staged executable or package files no longer match the current build output.'
    }
    return [pscustomobject]@{
        directory = $PackageDirectory; buildId = $manifest.buildId; sourceSha = $manifest.sourceSha; outputMode = $manifest.outputMode
        inputsSha256 = $manifest.inputsSha256; appSha256 = $manifest.appSha256; filesSha256 = $manifest.filesSha256
        manifestSha256 = (Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash.ToLowerInvariant()
    }
}
