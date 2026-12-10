# Per-user distribution and update contract

Status: **PLANNED / NOT_VERIFIED**. Implements OWN-WF-07 and OWN-WF-08 while preserving OWN-WF-03. See [Owner decisions](../decisions/OWNER_DECISIONS.md), [recovery contract](RECOVERY_CONTRACT.md) and [WF-UPD acceptance cases](../acceptance/ACCEPTANCE.md).

## Deployment shape

Release the `net48` client for qualified Windows 10/11 x64 targets. Application files live in a directory writable by the current Windows account. A proposed default is `%LOCALAPPDATA%\Programs\MyWHMS.WinForms`; the implementation must record the actual installed/staging paths and ownership. Do not require administrator privileges merely to replace files in that per-user location.

Settings, layout and logs live under a separate per-user application-data root, such as `%LOCALAPPDATA%\MyWHMS.WinForms`, and are not overwritten with the binary package. Profiles separate server/account context as described by the architecture. Persistent preferences must not contain an editor ViewModel, unsaved line values, authentication cookies, passwords or a mutation queue. Runtime credentials and unsaved business state remain in memory for this baseline.

WF-00 provides an early packaged launch check. WF-06 qualifies the complete distribution/update lifecycle. Releasing an archive does not prove the Framework prerequisite, Designer compatibility, update channel or recovery procedure has been tested; each claim needs its own evidence.

## Onova boundary

Use Onova behind `IApplicationUpdater` so screens do not manage archive replacement or process exit. Onova's documented scope is in-place updating of portable applications distributed in archives, with an external updater process. It does not by itself establish this project's installer, trust policy, package authenticity, atomic replacement or rollback guarantee. Source: [Onova documentation](https://github.com/Tyrrrz/Onova).

The wrapper owns availability reporting, user consent, application-state guards, package selection, trust/integrity verification, staging, updater coordination and the tested recovery path. Pin the actual Onova version and its effective runtime dependencies in WF-00/WF-06; current package compatibility metadata is only an input to qualification.

## User-visible lifecycle

1. **Check availability.** A background check may report a compatible version without closing editors or applying it. Network/check failures leave normal application work available.
2. **Explicit apply request.** The user chooses Update and restart. Show the target version and relevant compatibility information.
3. **Resolve live work.** Normal editor close rules apply. Save must finish successfully before exit; Cancel aborts the update. Discard is only for unsent edits.
4. **Resolve submitted actions.** An in-flight or uncertain mutation blocks updater launch until its result is reconciled, or the user cancels the update. Never reinterpret transport cancellation as rollback or use Discard to erase uncertainty.
5. **Prepare and verify.** Download/stage the selected package outside live binary replacement. Check its declared product/version/architecture, compatibility and qualified trust/integrity rules before launching replacement.
6. **Coordinate shutdown.** Close eligible application instances normally. Serialize update application per installation. Do not force-kill another instance or unrelated process to release a file lock.
7. **Replace and restart.** Launch the intended version and verify startup using the implemented release/recovery procedure. Preserve settings/layout; start with the RAM-only state boundary intact.

No update path automatically resends business commands. After process restart, re-authentication and authoritative server reads establish current state. Layout restoration must not act as editor-draft restoration.

## Release trust and compatibility

The release increment must choose and document an approved package source/resolver and a concrete authenticity/integrity mechanism before calling its channel qualified. A release from this repository or an explicitly configured trusted feed is a candidate source, not automatic authorization to download from any URL in a manifest.

Bind the accepted package to the intended product, version, architecture and publisher/source under that mechanism. If a signed manifest or package is used, verify it against the configured trust anchor; do not assume Onova provides that verification. A digest from an unauthenticated source alone does not establish publisher authenticity. Reject malformed or mismatched packages before modifying live binaries. Record the exact mechanism and both successful and rejected-package outcomes.

Document the backend contract pairing or supported compatibility range for each release. The current backend has no client version-discovery contract established by this design; do not invent a `/version` or `/capabilities` endpoint in client assumptions. If automatic enforcement requires such a contract, scope and qualify the backend addition separately. A local file resolver and controlled fixture packages can qualify staging/replacement behavior, but not a hosted feed's end-to-end trust or availability.

Release publication and deployment require the authorization supplied for that release; the initial design-commit request is not authorization to publish binaries or change production hosts.

## Failure and recovery

Preparation failures or cancellation leave the current installation usable. Keep staging/recovery cleanup limited to owned paths and use bounded retention. Do not delete settings or unrelated files to make an update succeed.

Before a release is accepted for normal use, prove recovery from an interrupted or failed replacement using either a retained qualified prior package or an equivalent explicit restore procedure. State which file-replacement stages were exercised. Do not claim an in-place multi-file update is atomic or that Onova automatically rolls back. The chosen implementation must restore a coherent release, not a mixture of old and new assemblies.

Configuration/layout schema changes must have a compatible recovery policy. Keep them out of binary replacement and avoid destructive migration that makes the documented previous-version recovery impossible. Corrupt layout can reset to a visible default; it must not trigger broad deletion of user data.

The updater coordinator must handle multiple processes using the same installation. A second apply request waits or reports the existing operation. A process that cannot safely close its live work prevents replacement; no bypass is inferred from the package manager's ability to wait for exits.

## Evidence required for WF-06

Record client candidate/tested SHA, package digest/version, exact Onova/resolver/configuration, backend pairing, Windows builds/architecture, effective paths, account privilege level and the outcomes for WF-UPD-01..08. Include ordinary launch from the packaged directory, cancelled preparation, invalid package rejection, dirty-editor interaction, unresolved-command blocking, successful update/restart and interrupted-update recovery.

Keep trial evidence distinct from release-channel qualification and Owner acceptance. A package created for review remains a review artifact until the applicable release action is authorized.
