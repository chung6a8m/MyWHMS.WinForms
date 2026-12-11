# Per-user distribution and update contract

Status: **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**. G-DISTRIBUTION remains OPEN; see the [closeout](../acceptance/evidence/WF-06.md#closeout--2026-12-11-asiabangkok) for the qualified local-file Windows 11 subset and remaining Windows 10/hosted HTTPS/platform/recovery checks. Implements OWN-WF-07 and OWN-WF-08 while preserving OWN-WF-03. See the [operator guide](WF-06-OPERATOR.md), [WF-06 evidence](../acceptance/evidence/WF-06.md), [Owner decisions](../decisions/OWNER_DECISIONS.md), [recovery contract](RECOVERY_CONTRACT.md) and [WF-UPD acceptance cases](../acceptance/ACCEPTANCE.md).

## Deployment shape

Release the `net48` client for qualified Windows 10/11 x64 targets. The default per-user installation root is `%LOCALAPPDATA%\Programs\MyWHMS.WinForms`. A versioned directory holds each complete binary set and an active pointer selects the startup version. The installer and updater run with the current account's ordinary permissions.

Settings, layout and logs live under a separate per-user application-data root, such as `%LOCALAPPDATA%\MyWHMS.WinForms`, and are not overwritten with the binary package. Profiles separate server/account context as described by the architecture. Persistent preferences must not contain an editor ViewModel, unsaved line values, authentication cookies, passwords or a mutation queue. Runtime credentials and unsaved business state remain in memory for this baseline.

WF-00 provides an early packaged launch check. WF-06 qualifies the recorded local-file distribution/update lifecycle; hosted release and remaining platform/recovery qualification are separate. Releasing an archive does not prove the Framework prerequisite, Designer compatibility, update channel or recovery procedure has been tested; each claim needs its own evidence.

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

The operator provisions an approved local catalog with the product, architecture, version, backend revision, exact package URI and SHA-256. The authenticated release approval process supplies the trust anchor for the catalog. The resolver accepts that exact local file or HTTPS URI, with redirects and cookies disabled. The extractor checks the pinned digest, archive bounds, release metadata and executable identity before Onova can start replacement. See the [operator guide](WF-06-OPERATOR.md).

Bind the accepted package to the intended product, version, architecture and publisher/source under that mechanism. If a signed manifest or package is used, verify it against the configured trust anchor; do not assume Onova provides that verification. A digest from an unauthenticated source alone does not establish publisher authenticity. Reject malformed or mismatched packages before modifying live binaries. Record the exact mechanism and both successful and rejected-package outcomes.

Document the backend contract pairing or supported compatibility range for each release. The current backend has no client version-discovery contract established by this design; do not invent a `/version` or `/capabilities` endpoint in client assumptions. If automatic enforcement requires such a contract, scope and qualify the backend addition separately. A local file resolver and controlled fixture packages can qualify staging/replacement behavior, but not a hosted feed's end-to-end trust or availability.

Release publication and deployment require the authorization supplied for that release; the initial design-commit request is not authorization to publish binaries or change production hosts.

## Failure and recovery

Preparation failures or cancellation leave the current installation usable. Keep staging/recovery cleanup limited to owned paths and use bounded retention. Do not delete settings or unrelated files to make an update succeed.

Onova copies into a fresh directory while the last active release stays intact. The new process verifies the copied file inventory before opening the Workbench. It writes the candidate slot's rollback link and publishes the active pointer with a same-directory rename. Recovery follows the link for the committed active slot. A stale marker for that same slot can be cleared on startup or before a later update. The [trial evidence](../acceptance/evidence/WF-06.md) identifies the exercised file-copy and startup cases. [Windows rename API](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-movefileexw)

Configuration/layout schema changes must have a compatible recovery policy. Keep them out of binary replacement and avoid destructive migration that makes the documented previous-version recovery impossible. Corrupt layout can reset to a visible default; it must not trigger broad deletion of user data.

The coordinator grants a single exclusive installation lease to the running Workbench and serializes recovery and pruning against that lease. A competing instance receives a startup message. The updater waits for the outgoing process to release a file gate after Workbench shutdown. A persistent marker contains only the candidate slot, version and hashes.

## Evidence required for WF-06

Record client candidate/tested SHA, package digest/version, exact Onova/resolver/configuration, backend pairing, Windows builds/architecture, effective paths, account privilege level and the outcomes for WF-UPD-01..08. Include ordinary launch from the packaged directory, cancelled preparation, invalid package rejection, dirty-editor interaction, unresolved-command blocking, successful update/restart and interrupted-update recovery.

Keep trial evidence distinct from release-channel qualification and Owner acceptance. A package created for review remains a review artifact until the applicable release action is authorized.
