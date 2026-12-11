# WF-02 native integration implementation plan

The Owner requested implementation of the roadmap increment in the current checkout. Client base `43bfdabb508426ade23791877672586aaeec0158`, backend source `4609ccafcf424718c17a11169769c552f1392ed1`. Use `codex/wf-02-native-integration` in the existing checkout.

1. Add `Integration/NativeTransport.cs`, `NativeSession.cs` and their contracts. Test the actual Framework HTTP stack with scripted local HTTP responses for the login, token, account and permission sequence. Test cancellation, stale results, no redirects and bounded refresh. Use the existing JSON package and Framework HTTP assembly.
2. Add `Integration/PurchasingReads.cs` for warehouse, vendor, product and UOM lookups, scoped attachment downloads, and purchasing/stock XLSX export. Assert source-equivalent List permissions, integer/string/date representations on adopted routes, explicit error classification and file content contracts. Document later write, print and editor ownership against the exact backend source.
3. Add `SessionViewModel` and `SessionDialog` with Vietnamese resources, Krypton controls and Toolkit commands. Register the session and typed ports in the existing composition root. Link the dialogue from the Workbench Ribbon and display a separate session status. Preserve the local catalogue and its close guards.
4. Run a locked x64 Release build, full Unit and staged PackageProbe using existing scripts. Exercise a bounded compatible backend fixture where available and record exactly which cases executed. Use a separate review of session/API contracts and network/error behavior. Verify PR CI on the exact candidate where the PR is available.

Rollback is removal of the WF-02 branch delta. The client adds no backend migration, persistent auth state or new dependency pin. See [impact and receipts](../../acceptance/evidence/WF-02.md).
