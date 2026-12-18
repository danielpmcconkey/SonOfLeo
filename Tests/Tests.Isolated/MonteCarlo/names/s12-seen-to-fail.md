# Slice 12: seen to fail

Every assertion's expected value was perturbed, the class run, the failure read, and the value put back
(`dotnet test --filter FullyQualifiedName~ResultsStoreTests` on the results test database, 2026-12-18).
Perturbations went in six rounds: one per test per round, so that each assertion was reached with the ones before it intact.
Each round failed exactly the perturbed tests plus the step-9 placeholder. The first line of each failure is quoted
(with the line after it where the first line alone says nothing). Unperturbed: 28 pass, 1 placeholder fails.

| Test | Perturbation | Failure |
|---|---|---|
| REQ-MC-13.2 a stored Run's start instant reads back as the same instant to the tick | instant +10 ticks | `Assert.Equal() Failure: Values differ / Expected: 2051-12-18T14:03:27Z` |
| REQ-MC-13.2 a stored Run's start instant reads back as the same instant to the tick | tick literal +10 | `Assert.Equal() Failure: Values differ / Expected: 25865210071234570` |
| REQ-MC-13.2 a stored Run's as-of date reads back as the date written | as-of 15th -> 16th | `Assert.Equal() Failure: Values differ / Expected: Saturday, 16 December 2051` |
| REQ-MC-2.2 REQ-MC-13.2 a stored Start State reads back equal to the one written, every account line, cash balance and liability included | expected text + one space | `Assert.Equal() Failure: Strings differ / ↓ (pos 1208)` |
| REQ-MC-2.2 REQ-MC-13.2 a stored Start State reads back equal to the one written, every account line, cash balance and liability included | bond market value 2158.20 -> 2158.21 | `Assert.Equal() Failure: Collections differ / Expected: [Tuple ("Example Total Stock Index", 54050.99), Tuple ("Example Bond Index", 2158.21), Tuple ("Example Money Market", 7310.55)]` |
| REQ-MC-2.2 REQ-MC-13.2 a stored Start State reads back equal to the one written, every account line, cash balance and liability included | liability 1317.62 -> 1317.63 | `Assert.Equal() Failure: Collections differ / Expected: [Tuple ("1110", 8422.17), Tuple ("1120", 15200.00), Tuple ("2110", 1317.63)]` |
| REQ-MC-2.2 a stored Start State's reported lots read back lot for lot as written | second lot basis 14102.40 -> 14102.41 | `Assert.Equal() Failure: Collections differ / Expected: [Tuple ("2044-03-11", 300.125, 24010.00), Tuple ("2051-08-02", 112.25, 14102.41)]` |
| REQ-MC-2.2 a value absent from the stored Start State reads back absent, not as zero | bond cost-basis key name altered | `the bond line's cost basis key is gone` |
| REQ-MC-2.2 a value absent from the stored Start State reads back absent, not as zero | bond cost basis Null -> NotNull | `Assert.NotNull() Failure: Value is null` |
| REQ-MC-2.2 a value absent from the stored Start State reads back absent, not as zero | Roth basis key name altered | `the Roth account's contribution basis key is gone` |
| REQ-MC-2.2 a value absent from the stored Start State reads back absent, not as zero | Roth basis Null -> NotNull | `Assert.NotNull() Failure: Value is null` |
| REQ-MC-13.2 a stored household configuration reads back equal to the one written, every field included | expected exemplar text + x | `Assert.Equal() Failure: Strings differ / ↓ (pos 8072)` |
| REQ-MC-13.2 a stored Run's rules data version reads back as the version written | 1.3 -> 1.4 | `Assert.Equal() Failure: Strings differ / ↓ (pos 17)` |
| REQ-MC-13.2 each of a Run's two Assumption Sets reads back with its own values, none swapped or merged | second set's stock return 0.043 -> 0.057 (the first set's) | `Assert.Equal() Failure: Collections differ / Expected: [Tuple ("First Example Set", 0.057, 0.148, 0.0712345678901, 0.02), Tuple ("Second Example Set", 0.057, 0.161, 0.049, 0.027)]` |
| REQ-MC-13.2 an Assumption Set rate with more decimal places than a cent reads back with every digit | expected text drops last digit | `Assert.Equal() Failure: Strings differ / Expected: "0.071234567890"` |
| REQ-MC-13.2 an Assumption Set rate with more decimal places than a cent reads back with every digit | decimal drops last digit | `Assert.Equal() Failure: Values differ / Expected: 0.071234567890` |
| REQ-MC-13.2 a stored Run's market history file version reads back as the version written | 30.2 -> 30.3 | `Assert.Equal() Failure: Strings differ / ↓ (pos 26)` |
| REQ-MC-13.2 the training, validation and test Future sets each read back with the number of Lives written for that set | validation and test counts swapped | `Assert.Equal() Failure: Collections differ / Expected: [Tuple (Training, 2000), Tuple (Validation, 300), Tuple (Test, 700)]` |
| REQ-MC-13.2 a stored Run's policy reads back with its name and every parameter value written | policy name drops last letter | `Assert.Equal() Failure: Strings differ / Expected: "example-guardrail"` |
| REQ-MC-13.2 a stored Run's policy reads back with its name and every parameter value written | version 3 -> 4 | `Assert.Equal() Failure: Values differ / Expected: 4` |
| REQ-MC-13.2 a stored Run's policy reads back with its name and every parameter value written | guardrailLower 0.8125 -> 0.8126 | `Assert.Equal() Failure: Collections differ / Expected: [Tuple ("floorShare", 0.035000000000000003), Tuple ("guardrailUpper", 1.2), Tuple ("guardrailLower", 0.81259999999999999)]` |
| REQ-MC-13.2 a stored Run's code version reads back as the version written | ...1a -> ...1b | `Assert.Equal() Failure: Strings differ / ↓ (pos 7)` |
| REQ-MC-13.2 a model version whose major and minor numbers differ reads back with each number in its own place | major 4 -> 11 (the minor) | `Assert.Equal() Failure: Values differ / Expected: 11` |
| REQ-MC-13.2 a model version whose major and minor numbers differ reads back with each number in its own place | minor 11 -> 4 (the major) | `Assert.Equal() Failure: Values differ / Expected: 4` |
| REQ-MC-13.2 two Runs stored one after the other each read back their own header, the first unchanged by the second | first expected with another code version | `Assert.Equal() Failure: Values differ / Expected: { runId = 6bf0d95e-7753-498d-81fc-5a168cc57bb7` |
| REQ-MC-13.2 two Runs stored one after the other each read back their own header, the first unchanged by the second | second expected as the first Run's header | `Assert.Equal() Failure: Values differ / Expected: { runId = dfce2bad-4547-4c6d-a821-fa13c7b09ff9` |
| REQ-MC-11.1 a stored Projection Life reads back with its available funds, countable wealth and cumulative inflation at every candidate month written | 2052-03 inflation 1.0062 -> 1.0063 | `Assert.Equal() Failure: Collections differ / Expected: [Tuple (Test, 41, "2052-01", 812004.5, 1402550, 1.0021), Tuple (Test, 41, "2052-02", 818310.25, 1409812.5, 1.0039), Tuple (Test, 41, "2052-03", 820007, 1411000.25, 1.0063), Tuple (Test, 41, "2052-04", 826115.75, 1420333, 1.008)]` |
| REQ-MC-11.1 a stored Projection Life reads back with its available funds, countable wealth and cumulative inflation at every candidate month written | 2052-04 dropped | `Assert.Equal() Failure: Collections differ / Expected: [Tuple (Test, 41, "2052-01", 812004.5, 1402550, 1.0021), Tuple (Test, 41, "2052-02", 818310.25, 1409812.5, 1.0039), Tuple (Test, 41, "2052-03", 820007, 1411000.25, 1.0062)]` |
| REQ-MC-11.1 a stored Retirement Life reads back under the Future, policy, Retirement Date and tested pair it was written for | expected scope id Guid.Empty | `Assert.Equal() Failure: Values differ / Expected: 00000000-0000-0000-0000-000000000000` |
| REQ-MC-11.1 a stored Retirement Life reads back under the Future, policy, Retirement Date and tested pair it was written for | correlation 0.1 -> 0.2 | `Assert.Equal() Failure: Values differ / Expected: Tuple (8e3463f3-b83d-46e6-b74f-e7428a46fecf, "First Example Set", 0.20000000000000001)` |
| REQ-MC-11.1 a stored Retirement Life reads back under the Future, policy, Retirement Date and tested pair it was written for | Future n 17 -> 18 | `Assert.Equal() Failure: Values differ / Expected: Tuple (Validation, 18)` |
| REQ-MC-11.1 a stored Retirement Life reads back under the Future, policy, Retirement Date and tested pair it was written for | policy name -> another | `Assert.Equal() Failure: Strings differ / ↓ (pos 0)` |
| REQ-MC-11.1 a stored Retirement Life reads back under the Future, policy, Retirement Date and tested pair it was written for | Retirement Date 2056-04 -> 2056-05 | `Assert.Equal() Failure: Strings differ / ↓ (pos 6)` |
| REQ-MC-11.1 a stored Retirement Life reads back under the Future, policy, Retirement Date and tested pair it was written for | locked 430,000 -> 430,001 | `Assert.Equal() Failure: Values differ / Expected: Tuple (1250000, 430001)` |
| REQ-MC-11.1 a stored bankrupt Retirement Life reads back bankrupt, with its bankruptcy month and Years Short as written | Years Short 6.4167 -> 6.4168 | `Assert.Equal() Failure: Values differ / Expected: Some((2074-07, 6.4168))` |
| REQ-MC-11.1 a stored Retirement Life that was not bankrupt reads back not bankrupt, with no bankruptcy month and no Years Short | expected a bankruptcy | `Assert.Equal() Failure: Values differ / Expected: Some({ month = Month 24894` |
| REQ-MC-11.1 a Retirement Life reads back every Forced Equity Sale written and no other, each with its own month and amount | third amount +0.01 | `Assert.Equal() Failure: Collections differ / Expected: [Tuple ("2058-02", 18250.75), Tuple ("2058-03", 4100), Tuple ("2063-11", 61007.339999999997)]` |
| REQ-MC-11.1 a Retirement Life reads back every Forced Equity Sale written and no other, each with its own month and amount | third sale dropped | `Assert.Equal() Failure: Collections differ / Expected: [Tuple ("2058-02", 18250.75), Tuple ("2058-03", 4100)]` |
| REQ-MC-11.1 a Retirement Life with no Forced Equity Sale reads back with none | Empty -> NotEmpty | `Assert.NotEmpty() Failure: Collection was empty` |
| REQ-MC-11.1 a stored Retirement Life's lowest Funded Ratio and its month read back as written | 0.8317 -> 0.8318 | `Assert.Equal() Failure: Values differ / Expected: Ratio 0.8318` |
| REQ-MC-11.1 a stored Retirement Life's lowest Funded Ratio and its month read back as written | month 2069-09 -> 2069-10 | `Assert.Equal() Failure: Strings differ / ↓ (pos 5)` |
| REQ-MC-11.1 a stored Stress-free Retirement Life reads back Stress-free | True -> False | `a Stress-free Life read back not Stress-free` |
| REQ-MC-11.1 a stored Retirement Life that was not Stress-free reads back not Stress-free | False -> True | `a Life that was not Stress-free read back Stress-free` |
| REQ-MC-11.1 a stored Retirement Life's Portfolio and countable wealth read back for every year end written, in year order | 2058 countable +0.01 | `Assert.Equal() Failure: Collections differ / Expected: [Tuple (2056, 1712450.25, 1655000.5), Tuple (2057, 1698002.75, 1640120), Tuple (2058, 1731884, 1602333.26), Tuple (2059, 1689100.5, 1590010.75)]` |
| REQ-MC-11.1 a stored Retirement Life's Portfolio and countable wealth read back for every year end written, in year order | 2058 and 2059 rows swapped | `Assert.Equal() Failure: Collections differ / Expected: [Tuple (2056, 1712450.25, 1655000.5), Tuple (2057, 1698002.75, 1640120), Tuple (2059, 1689100.5, 1590010.75), Tuple (2058, 1731884, 1602333.25)]` |
| REQ-MC-11.1 a stored Retirement Life's taxes, healthcare costs and credit received read back for every year written, each against its own year | 2057 row labelled 2033 | `Assert.Equal() Failure: Collections differ / Expected: [Tuple (2056, 18420.110000000001, 9310.3999999999996, 0), Tuple (2058, 21007.93, 13880.02, 4215.5), Tuple (2058, 19550, 14402.77, 5120.25), Tuple (2059, 22731.599999999999, 15010, 3998.75)]` |
| REQ-MC-11.1 Life records stored for two Runs each read back under their own Run and not the other's | first Run expected without its first Life | `Assert.Equal() Failure: Collections differ / Expected: [Tuple (735afb0f-63fa-4897-b284-319bce8588df, 5)]` |
| REQ-MC-11.1 Life records stored for two Runs each read back under their own Run and not the other's | second Life's n 8 -> 9 | `Assert.Equal() Failure: Collections differ / Expected: [Tuple (a20b3393-384f-4519-9b73-9ae8e2648df2, 9)]` |
| REQ-MC-11.1 Life records stored for two Runs each read back under their own Run and not the other's | first Run's projection under the second scope | `Assert.Equal() Failure: Collections differ / Expected: [Tuple (3d233311-2715-4963-9672-a0d3d1569423, 12)]` |
| REQ-MC-11.1 Life records stored for two Runs each read back under their own Run and not the other's | second Run's projection under the first scope | `Assert.Equal() Failure: Collections differ / Expected: [Tuple (8d2cc434-7a06-49d3-806e-6989acd52205, 13)]` |
| REQ-MC-11.1 a Run's aggregates read back with every value written, from a store apart from its Life records, and reading the Life records returns no aggregate | every grid point's Stress-free count +1 | `Assert.Equal() Failure: Collections differ / Expected: [{ scopeId = ddf7e628-afa7-4663-9b3a-549988e95ff0` |
| REQ-MC-11.1 a Run's aggregates read back with every value written, from a store apart from its Life records, and reading the Life records returns no aggregate | second correlation's least passing None -> Some 1 | `Assert.Equal() Failure: Collections differ / Expected: [Tuple (Some(1250000), [···])]` |
| REQ-MC-11.1 a Run's aggregates read back with every value written, from a store apart from its Life records, and reading the Life records returns no aggregate | every measure's bankruptcy share +0.0001 | `Assert.Equal() Failure: Collections differ / Expected: [{ requirement = { runId = bb67c4ad-75a5-4627-93fe-4080d308cd10` |
| REQ-MC-11.1 a Run's aggregates read back with every value written, from a store apart from its Life records, and reading the Life records returns no aggregate | Life records expected to hold one more record | `Assert.Equal() Failure: Collections differ / Expected: [3596de8e-1eaa-4c1f-9e4b-4581bb5dad84, 00000000-0000-0000-0000-000000000000]` |

Not written (step 9 concern, left failing): `REQ-MC-2.2 a Run explained after SonOfLeo's data for its as-of date has changed shows the Start State it stored, not the changed read`.

## Fixer pass (review CR-1): added round trips

Each perturbation applied alone to its own test (the not-running one to the Src), run, then restored.

| Test | Perturbation | Failure seen |
|---|---|---|
| REQ-MC-11.1 a stored fully funded Retirement Life reads back fully funded, not as a ratio | expected FullyFunded -> Ratio 1.0 | `Assert.Equal() Failure: Values differ / Expected: Ratio 1.0 / Actual: FullyFunded` |
| REQ-MC-11.1 a Run's replay results read back each with its own start month, outcome, window and Funded Ratio at the window's end | the fully funded replay expected at Ratio 1.0 | `Assert.Equal() Failure: Collections differ / Expected: [{ requirement = { runId = ...` |
| REQ-MC-13.2 a Run marked completed reads back completed at its completion instant | completion instant 12:00 -> 12:01 | `Assert.Equal() Failure: Values differ / Expected: Ended (RunCompleted, 2051-12-18T12:01:00Z)` |
| REQ-MC-13.2 a Run marked failed reads back failed with its failure message and completion instant | failure message +"X" | `Assert.Equal() Failure: Values differ / Expected: Ended` |
| REQ-MC-13.2 marking complete a Run that is not running is refused, and the Run keeps the ending it had | Src: `markCompleted` without `and status = 'Running'` | `Assert.Equal() Failure: Strings differ / Expected: "ResultsRunNotRunning" / Actual: "Ok"` |
| REQ-MC-13.2 a Run's alternate rules files read back each with its own version and contents | second file's contents version .2 -> .1 | `Assert.Equal() Failure: Collections differ / Expected: [..., Tuple ("rules-2027-06-15.2", "{\"version\":\"rules-2027-06-15.1\"...` |
| REQ-MC-13.2 a re-run reads back naming the Run it re-ran, and the first Run reads back naming none | expected Some firstId -> Some rerunId | `Assert.Equal() Failure: Values differ / Expected: Some(bcdb8c7e-...)` |
| REQ-MC-11.1 a Run's present position results read back each with its own shares and outcomes | every replaysPassed flipped | `Assert.Equal() Failure: Collections differ / Expected: [{ runId = ...` |
| REQ-MC-11.1 a Run's position checks read back each against its own candidate month | every countable amount +0.01 | `Assert.Equal() Failure: Collections differ / Expected: [{ runId = ...` |
| REQ-MC-11.1 a Run's household path reads back each candidate month's share crossed | third month dropped from expected | `Assert.Equal() Failure: Collections differ / Expected: [{ runId = ...` |
| REQ-MC-11.1 a Run's projected splits read back each under its own scope and candidate with its amounts and median Life | every median Life +1 | `Assert.Equal() Failure: Collections differ / Expected: [{ runId = ...` |

## Fixer pass (review AR-5): `Checks/check-results-isolation.sh`

Seeded `// seeded: let x (t: DbTransaction) = executeNonQuery t` at the end of
`Src/Business.FinancialServices.MonteCarloResults/HouseholdPath.fs`: the check printed the line and exited 1.
Removed: it exits 0.
