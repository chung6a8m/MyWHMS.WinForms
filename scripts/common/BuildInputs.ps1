# Shared source-input identity for build and test receipts. No environment/configuration values are captured.
function Get-ClientBuildInputIdentity {
    param([Parameter(Mandatory)][string]$RepositoryRoot)
    $files = @(& git -C $RepositoryRoot ls-files --cached --others --exclude-standard |
        Where-Object { $_ -match '^(src/|tests/|scripts/|Directory\.(Build|Packages)\.(props|targets)$|global\.json$|NuGet\.config$|MyWHMS\.WinForms\.sln$)' } |
        Sort-Object -Unique)
    if ($LASTEXITCODE -ne 0 -or $files.Count -eq 0) { throw 'Cannot identify build inputs.' }
    $entries = @($files | ForEach-Object {
        [ordered]@{ path = $_; sha256 = (Get-FileHash -LiteralPath (Join-Path $RepositoryRoot $_) -Algorithm SHA256).Hash.ToLowerInvariant() }
    })
    $canonical = ($entries | ForEach-Object { $_.path + '=' + $_.sha256 }) -join "`n"
    return [pscustomobject]@{ sha256 = Get-ClientTextSha256 $canonical; files = $entries }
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
