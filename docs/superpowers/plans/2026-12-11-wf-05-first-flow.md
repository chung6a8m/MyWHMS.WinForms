# WF-05 first-flow qualification plan

Base: eb856ed5c71f2f789f857ed9a625b71701e9e311. Backend contract: 4609ccafcf424718c17a11169769c552f1392ed1. The Owner's roadmap, acceptance contract and WF-04 closeout define the qualification scope.

## Candidate impact and execution

| Case | Planned evidence |
| --- | --- |
| WF-BIZ-01..05, 08; WF-API-01, 02, 07, 10 | Run the first-flow scenario and exact stock-command inspection and replay from a single, freshly migrated loopback fixture. Exercise real master-data lookups, two isolated editor tabs, source-line selection, exact conversion and authoritative receipt/stock/movement/transaction results. Compare with fixed expectations derived from fixture inputs. |
| WF-BIZ-03, 06, 07; WF-API-06 | Exercise receipt cancellation, lifecycle and dependency rejections, signed reversals, warehouse denial and live role/grant revocation. Read authoritative state after rejected writes. |
| WF-REC-01..10; applicable WF-EDIT and WF-UI cases | Exercise same-account recovery and retained open editor state with native HTTP. Run the existing Unit suite for transport/uncertainty, workbench control, close guards and editor regression coverage. Document actual Windows desktop/IME/DPI/Designer observations and gaps separately. |
| Build, Unit, PackageProbe and CI | Run one locked Windows Release build and reuse its output for tests and packaging. Record source/input/executable identities. PR CI runs the regular Windows workflow. Live LocalDB and desktop tests run locally. Main CI and Owner acceptance require their own records. |

- Add a live trial runner in `scripts/test/Invoke-FirstFlowTrial.ps1` and live tests under `tests/MyWHMS.Client.Tests/Integration`. The runner uses the retained pinned backend publish and one isolated LocalDB database. Keep credentials ephemeral, bind HTTP to loopback and retain redacted receipts. No dependency or production configuration change is planned. A discovered product defect needs a behavioral regression and its own impact entry before the fix.
- Add `docs/acceptance/WF-05-WALKTHROUGH.md` for the operator procedure and `docs/acceptance/evidence/WF-05.md` for the candidate receipt. Link their dispositions from the index, roadmap and acceptance contract. Preserve the original tested SHAs of WF-00 through WF-04. Historical records are reference inputs only and do not substitute for WF-05 execution.
- Review the full branch against the acceptance matrix. Verify receipts and links after evidence edits. Preserve the trial database and raw evidence in their owned locations. The isolated fixture and new tests can be withdrawn independently of the application. Keep gate status OPEN wherever platform or applicable behavior coverage remains outstanding.
