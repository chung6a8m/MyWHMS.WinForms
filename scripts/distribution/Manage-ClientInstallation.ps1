#Requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Install', 'Launch', 'Recover', 'RestorePrevious', 'Prune')][string]$Action,
    [string]$InstallRoot = (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs/MyWHMS.WinForms'),
    [string]$Archive,
    [ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ExpectedSha256,
    [ValidatePattern('^[a-f0-9]{32}$')][string]$Slot
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($InstallRoot).TrimEnd('\')
$local = [Environment]::GetFolderPath('LocalApplicationData')
$defaultInstall = Join-Path $local 'Programs/MyWHMS.WinForms'
$data = Join-Path $local 'MyWHMS.WinForms'
if ($root -notmatch '^[a-zA-Z]:\\[^\\]' -or $root -eq $data -or
    $root.StartsWith("$data\", [StringComparison]::OrdinalIgnoreCase) -or
    $data.StartsWith("$root\", [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Supply a dedicated local directory separate from MyWHMS user data.'
}
$versions = Join-Path $root 'versions'
$activeFile = Join-Path $root 'active.txt'
$pendingFile = Join-Path $root 'pending.json'
$exeName = 'MyWHMS.WinForms.exe'
$backend = '4609ccafcf424718c17a11169769c552f1392ed1'

function Assert-PlainPath([string]$Path) {
    for ($cursor = $Path; $cursor; $cursor = [IO.Path]::GetDirectoryName($cursor)) {
        $item = Get-Item -LiteralPath $cursor -Force -ErrorAction SilentlyContinue
        if ($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'The installation may not use reparse points.'
        }
    }
}

function Read-Slot([string]$Path) {
    Assert-PlainPath $Path
    $value = [IO.File]::ReadAllText($Path)
    if ($value -cnotmatch '^[a-f0-9]{32}$') { throw 'Invalid release pointer.' }
    $value
}

function Set-Slot([string]$Path, [string]$Value) {
    Assert-PlainPath $Path
    if (!('MyWhmsReleasePointer' -as [type])) {
        Add-Type -TypeDefinition @'
using System.ComponentModel;
using System.Runtime.InteropServices;
public static class MyWhmsReleasePointer
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool MoveFileExW(string source, string destination, uint flags);

    public static void Publish(string source, string destination)
    {
        const uint replaceExisting = 1;
        if (!MoveFileExW(source, destination, replaceExisting))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
'@
    }
    $temporary = Join-Path $root ([guid]::NewGuid().ToString('N') + '.tmp')
    try {
        $stream = [IO.File]::Open($temporary, 'CreateNew', 'Write', 'None')
        try {
            $bytes = [Text.Encoding]::UTF8.GetBytes($Value)
            $stream.Write($bytes, 0, $bytes.Length)
            $stream.Flush($true)
        } finally { $stream.Dispose() }
        [MyWhmsReleasePointer]::Publish($temporary, $Path)
    } finally { [IO.File]::Delete($temporary) }
}

function Get-Executable([string]$ReleaseSlot) {
    if ($ReleaseSlot -cnotmatch '^[a-f0-9]{32}$') { throw 'Invalid release slot.' }
    $executable = Join-Path (Join-Path $versions $ReleaseSlot) $exeName
    Assert-PlainPath $executable
    if (![IO.File]::Exists($executable)) { throw 'The selected release is missing.' }
    $executable
}

function Get-PreviousSlot([string]$ActiveSlot) {
    $link = Join-Path $root "$ActiveSlot.previous"
    Assert-PlainPath $link
    if (![IO.File]::Exists($link)) {
        # Compatibility for an installation created before rollback links were scoped to slots.
        $link = Join-Path $root 'previous.txt'
        Assert-PlainPath $link
    }
    if ([IO.File]::Exists($link)) {
        $previous = Read-Slot $link
        if ($previous -cne $ActiveSlot -and [IO.Directory]::Exists((Join-Path $versions $previous))) { $previous }
    }
}

function Assert-PlainTree([string]$Path) {
    Assert-PlainPath $Path
    foreach ($item in Get-ChildItem -LiteralPath $Path -Force) {
        Assert-PlainPath $item.FullName
        if ($item.PSIsContainer) { Assert-PlainTree $item.FullName }
    }
}

function Remove-ReleaseSlot([string]$ReleaseSlot) {
    if ($ReleaseSlot -cnotmatch '^[a-f0-9]{32}$') { throw 'Invalid release slot.' }
    $path = [IO.Path]::GetFullPath((Join-Path $versions $ReleaseSlot))
    if ([IO.Path]::GetDirectoryName($path) -cne $versions) { throw 'Release slot is outside the installation.' }
    Assert-PlainTree $path
    Remove-Item -LiteralPath $path -Recurse
}

Assert-PlainPath $root
if ($Action -eq 'Launch') {
    $exe = Get-Executable (Read-Slot $activeFile)
    Start-Process -FilePath $exe -WorkingDirectory (Split-Path -Parent $exe)
    return
}

if ($Action -eq 'Install') { [IO.Directory]::CreateDirectory($root) | Out-Null }
$lockPath = Join-Path $root 'instance.lock'
Assert-PlainPath $lockPath
$lease = [IO.File]::Open($lockPath, 'OpenOrCreate', 'ReadWrite', 'None')
$updaterGuard = $null
$newSlot = $null
try {
    $digest = [Security.Cryptography.SHA256]::Create()
    try {
        $identity = [BitConverter]::ToString($digest.ComputeHash([Text.Encoding]::UTF8.GetBytes($root.ToUpperInvariant()))).Replace('-', '').ToLowerInvariant().Substring(0, 16)
    } finally { $digest.Dispose() }
    $onovaName = "MyWHMS.WinForms-$identity"
    if ($root -ne $defaultInstall) { $data = Join-Path $data "Installations/$identity" }
    $updater = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) "Onova/$onovaName/$onovaName.Updater.exe"
    Assert-PlainPath $updater
    if ([IO.File]::Exists($updater)) { $updaterGuard = [IO.File]::Open($updater, 'Open', 'Write', 'None') }
    Assert-PlainPath $pendingFile

    if ($Action -eq 'Install') {
        if (!$Archive -or !$ExpectedSha256) { throw 'Supply the archive and its independently approved SHA-256.' }
        Assert-PlainPath $versions
        if (@(Get-ChildItem -LiteralPath $root -Force | Where-Object {
            $_.Name -ne 'instance.lock' -and !($_.Name -eq 'versions' -and $_.PSIsContainer -and
                @(Get-ChildItem -LiteralPath $versions -Force).Count -eq 0)
        }).Count -ne 0) {
            throw 'First install requires a new or empty installation directory.'
        }
        Add-Type -AssemblyName System.IO.Compression
        $package = (Resolve-Path -LiteralPath $Archive).Path
        Assert-PlainPath $package
        $inputArchive = [IO.File]::Open($package, 'Open', 'Read', 'Read')
        try {
            if ($inputArchive.Length -gt 128MB -or (Get-FileHash -InputStream $inputArchive -Algorithm SHA256).Hash -ne $ExpectedSha256) {
                throw 'The archive differs from the approved SHA-256.'
            }
            $inputArchive.Position = 0
            $zip = [IO.Compression.ZipArchive]::new($inputArchive, 'Read', $true)
            try {
                $names = @{}
                $bytes = 0L
                if ($zip.Entries.Count -gt 512) { throw 'Too many release files.' }
                foreach ($entry in $zip.Entries) {
                    $name = $entry.FullName
                    if ($name.Length -gt 128 -or $name -notmatch '\A(?:[a-z0-9-]{2,16}/)?[a-z0-9_-]+(?:\.[a-z0-9_-]+)*\z' -or
                        $name -match '(?:\A|/)(?:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|\z)' -or
                        $names.ContainsKey($name) -or $name -eq 'client.settings.json') { throw 'Invalid release file name.' }
                    $names.Add($name, $entry)
                    $bytes += $entry.Length
                    if ($bytes -gt 256MB) { throw 'Expanded release exceeds its limit.' }
                }
                foreach ($name in @($exeName, "$exeName.config", 'Krypton.Toolkit.dll', 'Onova.dll', 'appsettings.json', 'release.json')) {
                    if (!$names.ContainsKey($name)) { throw 'Incomplete release archive.' }
                }
                $manifestEntry = $names['release.json']
                if ($manifestEntry.Length -gt 4096) { throw 'Invalid release metadata.' }
                $reader = [IO.StreamReader]::new($manifestEntry.Open())
                try { $metadata = $reader.ReadToEnd() | ConvertFrom-Json }
                finally { $reader.Dispose() }
                if ($metadata.Product -cne 'MyWHMS.WinForms' -or $metadata.Architecture -cne 'x64' -or $metadata.BackendRevision -cne $backend) {
                    throw 'Incompatible release metadata.'
                }

                $newSlot = [guid]::NewGuid().ToString('N')
                $destination = Join-Path $versions $newSlot
                [IO.Directory]::CreateDirectory($destination) | Out-Null
                foreach ($entry in $zip.Entries) {
                    $path = Join-Path $destination $entry.FullName
                    [IO.Directory]::CreateDirectory((Split-Path -Parent $path)) | Out-Null
                    $source = $entry.Open()
                    try {
                        $target = [IO.File]::Open($path, 'CreateNew', 'Write', 'None')
                        try {
                            $buffer = [byte[]]::new(65536)
                            while (($read = $source.Read($buffer, 0, $buffer.Length)) -gt 0) {
                                if ($target.Position + $read -gt $entry.Length) { throw 'Expanded file exceeds its length.' }
                                $target.Write($buffer, 0, $read)
                            }
                            if ($target.Position -ne $entry.Length) { throw 'Incomplete archive entry.' }
                        } finally { $target.Dispose() }
                    } finally { $source.Dispose() }
                }
                $exe = Get-Executable $newSlot
                $identity = [Reflection.AssemblyName]::GetAssemblyName($exe)
                if ($identity.Name -cne 'MyWHMS.WinForms' -or $identity.Version.ToString() -cne $metadata.Version) {
                    throw 'The client executable does not match the release.'
                }
                $header = [IO.BinaryReader]::new([IO.File]::OpenRead($exe))
                try {
                    if ($header.ReadUInt16() -ne 0x5a4d) { throw 'Invalid client executable.' }
                    $header.BaseStream.Position = 0x3c
                    $header.BaseStream.Position = $header.ReadUInt32()
                    if ($header.ReadUInt32() -ne 0x4550 -or $header.ReadUInt16() -ne 0x8664) { throw 'Expected a Windows x64 executable.' }
                } finally { $header.Dispose() }
                $report = Join-Path $root ([guid]::NewGuid().ToString('N') + '.probe')
                try {
                    $probe = Start-Process -FilePath $exe -ArgumentList @('--probe-output', ('"' + $report + '"')) -WindowStyle Hidden -PassThru -Wait
                    if ($probe.ExitCode -ne 0 -or ![IO.File]::Exists($report)) { throw 'The extracted release failed its dependency probe.' }
                } finally { [IO.File]::Delete($report) }
                Set-Slot $activeFile $newSlot
                [pscustomobject]@{ Executable = $exe; InstallRoot = $root; UserData = $data; Version = $metadata.Version }
            } finally { $zip.Dispose() }
        } finally { $inputArchive.Dispose() }
        return
    }

    if ($Action -eq 'Recover') {
        $activeExe = Get-Executable (Read-Slot $activeFile)
        [IO.File]::Delete($pendingFile)
        Write-Output $activeExe
    } elseif ($Action -eq 'RestorePrevious') {
        if ([IO.File]::Exists($pendingFile)) { throw 'Resolve the pending update first.' }
        $previous = Get-PreviousSlot (Read-Slot $activeFile)
        if (!$previous) { throw 'No retained previous release is available.' }
        $previousExe = Get-Executable $previous
        Set-Slot $activeFile $previous
        Write-Output $previousExe
    } else {
        if (!$Slot -or [IO.File]::Exists($pendingFile)) {
            throw 'Specify an inactive, unretained release slot with no update pending.'
        }
        $active = Read-Slot $activeFile
        if ($Slot -eq $active -or $Slot -eq (Get-PreviousSlot $active)) {
            throw 'Specify an inactive, unretained release slot with no update pending.'
        }
        $link = Join-Path $root "$Slot.previous"
        Assert-PlainPath $link
        Remove-ReleaseSlot $Slot
        [IO.File]::Delete($link)
    }
} catch {
    if ($newSlot -and ![IO.File]::Exists($activeFile) -and [IO.Directory]::Exists((Join-Path $versions $newSlot))) {
        try { Remove-ReleaseSlot $newSlot }
        catch { Write-Warning 'The incomplete installation directory could not be removed.' }
    }
    throw
} finally {
    if ($updaterGuard) { $updaterGuard.Dispose() }
    $lease.Dispose()
}
