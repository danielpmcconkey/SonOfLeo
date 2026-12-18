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

## Disposition (fixer, 2026-12-18, per the build lead's slice 3 rulings)

| Id | Disposition |
|---|---|
| CR-1 | Fixed. The five REQ-MC-2.5/2.6 placeholders are written against new Src (CR-2, CR-3). The other three are skipped as carried (`s3-carried.md`): the Floor Line and marketplace premium growth to slice 8, the number of Lives per Future set to slice 11. The premium's name is reworded per the ruling ("grown by the configured medical trend over the Life's consumer-price inflation"). No placeholder fails. |
| CR-2 | Fixed. `HouseholdConfig.householdCashAtStart` is household cash net of the liabilities settled from it. The two REQ-MC-2.5 placeholders are written against it, each comparing with a variant that classifies the liability the other way. |
| CR-3 | Fixed. `StartState.lotsForHoldingPeriod` now gives each lot its `longTermFrom` date, exactly twelve months after its acquisition date. A line without lots is one lot acquired on the as-of date, so it turns long-term exactly twelve months after that date, and is long-term on that day. `isLongTermOn` judges a date. The three REQ-MC-2.6 placeholders are written against it. With lots, the same twelve-month rule is applied per lot, as the ruling says. |
| CR-4 | Fixed. The strict reader names an item given twice in an object (a record or a map) with the new `HouseholdItemRepeated`, before anything parses the text. Test: `REQ-MC-3.1 a configuration giving an item twice ...` (top level, nested, earnings-record year). |
| CR-5 | Fixed. A whole-number item must be a JSON number that fits a whole number, otherwise `HouseholdItemInvalid(item, value, "a whole number")`. Test: `REQ-MC-3.1 for each of three whole-number items, ... a fractional number ...`. |
| CR-6 | Fixed. The primary's 2011–2025 earnings are now round invented amounts below each year's base (105,000 … 165,000), in the exemplar and in its hand transcription. Every other exemplar figure was checked and is round and invented. The 210,030 mortgage ledger balance is a deliberate within-tolerance figure. |
| CR-7 | Fixed. The comment keeps its reason and drops the id. No other REQ annotation is in this slice's Src. |
| CR-8 | Fixed (strengthened). The test now checks every month from 2029-01 to the Horizon, both in the schedule and through `RunTables.rentFor`, the table a Life reads. The assertion is typed in nominal dollars (`float<usd>`), so carrying rent in today's dollars for the Life to inflate would fail it. |
| CR-9 | Fixed (strengthened). The test also reads an invented variant with different reported costs and the same values, so the basis must follow the reported cost. |
| CR-10 | Fixed. Nine isolated tests of the Start State converter on invented route records (REQ-MC-2.1, 2.4, 2.6, 2.8). They cover active ledger accounts, `StartStateBalanceMissing`, Property ownership at the boundaries, an unknown Property use and tax treatment (`StartStateRouteValueInvalid`, both reads), an account with no snapshot, dimensions, and the lots read through. |
| AR-1 | Fixed. The build-plan compile-order table now gives the `.fsproj` order, with the reason. |
| AR-2 | Fixed. Slice 3's "Shared files touched" now lists `MonteCarloError.fs`. |
| AR-3 | Fixed. The tables' field is now `rentScheduled`, commented as unmasked. `RunTables.rentFor t retirementDate month` gives nothing before the Retirement Date, mirroring `floorFor`. Test: `REQ-MC-3.18 the rent a Life reads for a month is nothing before its Retirement Date and the schedule's amount from it`. |
| AR-4 | Not fixed here: these requirements are slice 6's. They are noted in `s3-carried.md` for slice 6, along with the bonus's "works in that month" being left to the Life. |
| AR-5 | Fixed per the ruling (least favourable reading). An Investment Account none of whose owners is the primary Person or the spouse is left out of the Portfolio. It needs no kind and is listed by `HouseholdConfig.excludedAccounts`. The report line is slice 13's. REQ-MC-2.8 is edited (dated 2026-12-18) and logged in `spec-edits.md` (S3-1) and `flags.md`. Test: `REQ-MC-2.8 an Investment Account none of whose owners is the primary Person or the spouse is left out of the Portfolio and needs no kind`. It also shows that an account owned in part by the primary Person still needs its kind. |
