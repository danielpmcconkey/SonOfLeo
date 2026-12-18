# Slice 3 — fresh review (CodeReviewer, then ArchReviewer)

Diff: `git diff origin/montecarlo-build...montecarlo-build-s3-names` at 55bf2b6.

## Gate 0

- `Checks/run-all.sh`: 14 passed, 0 failed, 1 skipped (traceability, off main).
- `dotnet build SonOfLeo.slnx -m:2`: 0 warnings, 0 errors.
- MonteCarlo tests: Isolated 164 passed, 8 failed (the eight placeholders of `s3-step9-concerns.md`);
  Integrated 10 passed (`StartStateRead`, against `sonofleo_test`).

## The things the brief asked about

- **Read-only, existing routes only.** All six calls in `Routes/MonteCarloStartStateRead.fs` go to
  routes that already exist: Person List, Holding FetchAsOf, InvestmentAccount List,
  Account FetchAll, Account FetchBalances and Property List. Each handler builds
  `Context.create NoTransaction FetchOnly`: directly in the Person and Account routes, and through
  `readOnly` in the Positions routes. No route is added and nothing writes. Balance Accounts are not
  read. Clean.
- **Exemplar privacy.** Names are "Example"/"X-" codes, and most figures are round. One exception
  is CR-6.
- **Strict validation (REQ-MC-3.1).** The reflection walk is sound, and the test that removes every
  required item (252 of them) is strong. CR-4 and CR-5 describe two holes, both confirmed with a
  probe against the built DLLs.

## Findings

| Id | Severity | Where | Problem | Fix |
|---|---|---|---|---|
| CR-1 | blocker | `StartState.fs:136,140,234,238,242`; `HouseholdConfiguration.fs:544,653`; `Schedules.fs:56` (tests) | 8 placeholders are still red, so the slice cannot merge green. REQ-MC-2.5 (settlement), REQ-MC-2.6 (holding period) and REQ-MC-3.3 are owned here but have no passing test. | The lead rules on each item in `s3-step9-concerns.md`. Either build what is missing here (CR-2, CR-3) or move the names to the owning slice. |
| CR-2 | should-fix | `Src/.../HouseholdConfig.fs:330-334` | REQ-MC-2.5 says liabilities are "settled from [household cash] at the start". No function nets them: `householdCash` and `settledLiabilities` are separate. The "named by a Loan is not settled" test only checks that `settledLiabilities` = 2,300. | Add household cash at the start, net of settled liabilities, and test both placeholders against it. Or rule that the netting belongs to slice 6's `InitialState`. |
| CR-3 | should-fix | `Src/.../StartState.fs:110-118` | `lotsForHoldingPeriod` gives a line without lots an acquisition date equal to the as-of date. The spec says long-term *from* twelve months after it. A later slice that applies "more than one year" will be one day late. No test covers this function. | Encode the long-term-from date explicitly per lot, here, and write the three REQ-MC-2.6 tests against it. |
| CR-4 | should-fix | `Src/Ui.InterfaceBridge/BoundaryConverters/MonteCarloHouseholdConverters.fs:109-112` | A duplicated key (for example `horizonAge` twice) throws `ArgumentException` out of `readHouseholdConfiguration` (`JsonNode.Parse` in `normalised`). It does not come back as a named error. Probe: "An item with the same key has already been added. Key: horizonAge". | In `walk`, find repeated property names in `EnumerateObject()` and return a named problem for each path. |
| CR-5 | should-fix | same file, `:30-34` | `expectedKind` accepts any JSON number for an `int` field. Then `horizonAge: 95.5` or `lives: 1000.5` fails in `Json.fromJson` as `JsonDeserializationFailed … Path: $`, which does not name the item. | For `int` fields, require `element.TryGetInt32` and otherwise return `HouseholdItemInvalid(path, raw, "a whole number")`. Add a test. |
| CR-6 | should-fix | `Tests/Tests.Helpers/MonteCarlo/household.exemplar.json:112-115`; `HouseholdConfiguration.fs:236-240` | The primary's earnings record for 2011–2025 equals the published SSA contribution-and-benefit base exactly, every year. These are public numbers, not a leak. But they are not the brief's "round invented figures", and they reproduce the record of any real earner at the cap. | Replace them with round invented amounts below the base (multiples of 1,000), here and in the hand transcription. |
| CR-7 | note | `MonteCarloStartStateConverters.fs:20` | The comment "Active per REQ-AC-1.48" is a REQ annotation in source, which is a retired convention. | Reword it without the id. |
| CR-8 | note | `Schedules.fs:414` (test) | The "rent is fixed nominal … however much inflation" test cannot fail. `rentByMonth` takes no inflation, so the test only repeats the step amount 40 years apart. | Leave it as is, or reword it as a claim about the schedule. |
| CR-9 | note | `StartState.fs:175` (test) | The REQ-MC-2.6 "cost basis is its reported cost basis" test checks a pass-through of the Start State's own field. It is low value but honest. | None needed. |
| CR-10 | note | `MonteCarloStartStateConverters.fs:79-124` | Design §8.4 says the converter is tested isolated, on invented contract records. It has no isolated test. `StartStateRouteValueInvalid`, `StartStateBalanceMissing` and the Property `ownedOnAsOf` calculation are never exercised (the AppError coverage report lists `StartStateRouteValueInvalid` as untested). | Add isolated converter tests on invented `StartStateRouteReads`. |
| AR-1 | note | core `.fsproj` | The compile order differs from the build-plan table: StartState, AssetClassMapping, Ages, Loan, HouseholdConfig, Availability, Schedules, RunTables. The dependencies justify it. | Update the build-plan table so later slices insert their files correctly. |
| AR-2 | note | `MonteCarloError.fs` (+78 lines) | This slice 1 file gains cases but is not listed under "Shared files touched". | Tell the merger. |
| AR-3 | note | `RunTables.fs:162` | `rent` is not masked before the Retirement Date, but `floorFor` masks the Floor. A Life that reads `t.rent` directly would count working-life rent. | Add `rentFor t retirementDate month`, mirroring `floorFor`, or mask the array. |
| AR-4 | note | `Schedules.fs:159-184`; `RunTables.fs:163-175` | Salary, bonus, grants and spouse income (REQ-MC-3.5, 3.8, 3.9, 3.12, all owned by slice 6) are built here and not tested. The placement matches design §3.2. | Slice 6 must test them. The bonus array ignores "works in that month", which is left to the Life. |
| AR-5 | note | `HouseholdConfig.fs:375-383` | `ownerOf` makes a taxable account whose owner is neither the primary nor the spouse (for example, the fixture's custodial account for a child) "Household", and folds it into the brokerage. Every active account needs a kind, and nothing can exclude one, so a third person's money would count as Portfolio. | Needs a spec ruling, either a way to exclude an account or an error. |

**Verdict: CONDITIONAL.** No structural problem was found, and the read path is clean.
