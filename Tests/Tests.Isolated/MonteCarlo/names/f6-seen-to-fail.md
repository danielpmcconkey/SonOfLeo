# Sixth build (montecarlo-build-6) — seen to fail

Every assertion of every test written for f6-names.md, and of every existing test whose assertions or setup changed, was
perturbed and seen to fail. The Src was at 0ec359b. No Src in the working tree was edited: the Src mutants, and the
scratch edits to plain assertions, were made in a copy of the tree outside the repository.

## Method

As f4-seen-to-fail.md: `Check` (FiTestStubs.fs; MonteCarloResume.fs's own for the integrated tests) numbers a test's
assertions, and `MC_PERTURB=n` perturbs the n-th of every test. Rounds ran on one build until a round had no failure:

- n = 1 … 17 over MoneySearch's 42 stand-in tests, and 1 … 4 over its three on the exemplar;
- n = 1 … 6 over the Search and Report tests on the search, its bands and its ceilings;
- n = 1 … 92 over Sanity's tests on stand-in Lives;
- n = 1 … 11 over MoneySearchStored's four progress tests, 1 … 8 over its other three;
- n = 1 … 10 over the ten MonteCarloResume tests changed.

In every test listed the rounds that failed are exactly 1 … k, and round k + 1 passed, k being the assertions the test
makes. Each failure is at the assertion's own line, in round order (×m: m consecutive rounds at one line).

## Isolated tests, MC_PERTURB rounds

| Test | Rounds failed | Round k + 1 | Assertion lines, round by round | Round 1 failure |
|---|---|---|---|---|
| `MoneySearch` `REQ-MC-12.14 a grid amount the search did not test is in no named pair, though its neighbours were tested` | 1–2 | passed | MoneySearch.fs:709, MoneySearch.fs:714 | the amounts tested: expected [0.0; 10.0; 30.0; 80.0]; got [0.0; 10.0; 30.0; 80.0] |
| `MoneySearch` `REQ-MC-12.14 two tested amounts with untested grid amounts between them are named when a share moves the wrong way between them by more than two stand…` | 1–2 | passed | MoneySearch.fs:694, MoneySearch.fs:698 | the amounts tested: expected [0.0; 10.0; 20.0; 30.0; 70.0; 160.0]; got [0.0; 10.0; 20.0; 30.0; 70.0; 160.0] |
| `MoneySearch` `REQ-MC-12.4 REQ-MC-14.1 apart from the measurement's figures at a Requirement, the report gives a share, a verdict or a place in the failing amounts t…` | 1–5 | passed | MoneySearch.fs:583, MoneySearch.fs:586, MoneySearch.fs:589, MoneySearch.fs:595, MoneySearch.fs:596 | the amounts with measured shares: expected ["$1,400,000"; "$900,000"]; got ["$1,400,000"; "$900,000"] |
| `MoneySearch` `REQ-MC-12.4 REQ-MC-14.1 at a Requirement one correlation value's search never tested, the report prints under that value the shares of that value's ow…` | 1–3 | passed | MoneySearch.fs:645, MoneySearch.fs:646, MoneySearch.fs:668 | the Requirement: expected Reachable 1000000.0; got Reachable 1000000.0 |
| `MoneySearch` `REQ-MC-12.4 REQ-MC-14.1 the report says each Requirement is the least passing amount found by halving the grid and confirmed on the configured number …` | 1–16 | passed | MoneySearch.fs:619, MoneySearch.fs:620, MoneySearch.fs:621, MoneySearch.fs:622, MoneySearch.fs:619, MoneySearch.fs:620, MoneySearch.fs:621, MoneySearch.fs:622, MoneySearch.fs:619, MoneySearch.fs:620, MoneySearch.fs:621, MoneySearch.fs:622, MoneySearch.fs:619, MoneySearch.fs:620, MoneySearch.fs:621, MoneySearch.fs:622 | count 2: how the Requirement was found |
| `MoneySearch` `REQ-MC-12.4 a confirmation amount the halving already found passing counts toward the confirmation count, and no further amount is tested in its place` | 1–8 | passed | MoneySearch.fs:298 ×8 | the amounts tested in order, AvailableSearch -0.3: expected [80.0; 30.0; 10.0; 20.0; 40.0]; got [80.0; 30.0; 1 |
| `MoneySearch` `REQ-MC-12.4 a failing confirmation directly below the ceiling gives the ceiling as the Requirement` | 1–8 | passed | MoneySearch.fs:350 ×8 | the amounts tested in order, AvailableSearch -0.3: expected [80.0; 30.0; 50.0; 60.0; 70.0]; got [80.0; 30.0; 5 |
| `MoneySearch` `REQ-MC-12.4 a search failing at its ceiling under one correlation value is still halved to its least passing amount under the other` | 1–12 | passed | MoneySearch.fs:482, MoneySearch.fs:483, MoneySearch.fs:484, MoneySearch.fs:482, MoneySearch.fs:483, MoneySearch.fs:484, MoneySearch.fs:482, MoneySearch.fs:483, MoneySearch.fs:484, MoneySearch.fs:482, MoneySearch.fs:483, MoneySearch.fs:484 | AvailableSearch under the failing value -0.3: expected ([160.0], None); got ([160.0], None) |
| `MoneySearch` `REQ-MC-12.4 a search gives a Requirement only when the configured number of grid amounts directly above it, or all up to the ceiling where fewer, were…` | 1–9 | passed | MoneySearch.fs:285, MoneySearch.fs:287 ×8 | searches whose Requirement was not confirmed, or that tested other amounts above it: expected []; got [] |
| `MoneySearch` `REQ-MC-12.4 a search in which every grid amount passes tests zero itself before giving a Requirement of zero, then confirms the amounts directly above…` | 1–8 | passed | MoneySearch.fs:206 ×8 | the amounts tested in order, AvailableSearch -0.3: expected [80.0; 30.0; 10.0; 0.0; 20.0]; got [80.0; 30.0; 10 |
| `MoneySearch` `REQ-MC-12.4 a search in which only the ceiling passes gives the ceiling as the Requirement after testing the amount directly below it and finding it f…` | 1–8 | passed | MoneySearch.fs:211 ×8 | the amounts tested in order, AvailableSearch -0.3: expected [80.0; 30.0; 50.0; 60.0; 70.0]; got [80.0; 30.0; 5 |
| `MoneySearch` `REQ-MC-12.4 a search runs each amount's Lives at most once, though the halving, the confirmations and a resumed search all come to it` | 1–12 | passed | MoneySearch.fs:241, MoneySearch.fs:243, MoneySearch.fs:241, MoneySearch.fs:243, MoneySearch.fs:250, MoneySearch.fs:251, MoneySearch.fs:241, MoneySearch.fs:243, MoneySearch.fs:241, MoneySearch.fs:243, MoneySearch.fs:250, MoneySearch.fs:251 | the amounts tested in order, AvailableSearch -0.3: expected [160.0; 70.0; 30.0; 50.0; 40.0; 60.0; 110.0; 80.0; |
| `MoneySearch` `REQ-MC-12.4 a search that fails at its ceiling is unreachable after testing exactly one amount, the ceiling` | 1–8 | passed | MoneySearch.fs:220 ×2, MoneySearch.fs:221, MoneySearch.fs:222, MoneySearch.fs:220 ×2, MoneySearch.fs:221, MoneySearch.fs:222 | the amounts tested, AvailableSearch -0.3: expected [80.0]; got [80.0] |
| `MoneySearch` `REQ-MC-12.4 after a failing confirmation the search resumes with the lower middle of the grid amounts between that failure and the ceiling, and, where…` | 1–8 | passed | MoneySearch.fs:321 ×8 | the amounts tested in order, AvailableSearch -0.3: expected [170.0; 80.0; 30.0; 10.0; 20.0; 40.0; 100.0; 70.0; |
| `MoneySearch` `REQ-MC-12.4 an Available search failing at the Available ceiling tests that one amount, and the Total search still halves to its Requirement` | 1–6 | passed | MoneySearch.fs:414, MoneySearch.fs:415, MoneySearch.fs:414, MoneySearch.fs:415, MoneySearch.fs:416, MoneySearch.fs:417 | the Available search -0.3: expected [80.0]; got [80.0] |
| `MoneySearch` `REQ-MC-12.4 an amount that would fail above the confirmations, never tested, is not reported and leaves the Requirement as it is` | 1–10 | passed | MoneySearch.fs:381 ×8, MoneySearch.fs:384 ×2 | the amounts tested in order, AvailableSearch -0.3: expected [160.0; 70.0; 30.0; 50.0; 60.0; 80.0; 90.0]; got [ |
| `MoneySearch` `REQ-MC-12.4 every configured confirmation amount is tested even when a lower one has failed` | 1–8 | passed | MoneySearch.fs:314 ×8 | the amounts tested in order, AvailableSearch -0.3: expected [160.0; 70.0; 110.0; 90.0; 100.0; 120.0; 130.0; 14 |
| `MoneySearch` `REQ-MC-12.4 every tested amount that failed above a tested passing one is reported, whether a confirmation or a resumed halving tested it, and no amou…` | 1–10 | passed | MoneySearch.fs:372 ×8, MoneySearch.fs:375 ×2 | the amounts tested in order, AvailableSearch -0.3: expected [170.0; 80.0; 30.0; 10.0; 20.0; 40.0; 100.0; 70.0; |
| `MoneySearch` `REQ-MC-12.4 on $50,000 steps to a $3,000,000 ceiling with a confirmation count of 2 and exactly the amounts from $2,000,000 up passing, the search tes…` | 1–8 | passed | MoneySearch.fs:161 ×2, MoneySearch.fs:162, MoneySearch.fs:163, MoneySearch.fs:161 ×2, MoneySearch.fs:162, MoneySearch.fs:163 | the amounts tested in order, AvailableSearch -0.3: expected [3000000.0; 1450000.0; 2200000.0; 1800000.0; 20000 |
| `MoneySearch` `REQ-MC-12.4 on bands of uneven steps, the search halves by grid position: the amount it tests next has as many grid amounts on one side as on the othe…` | 1–2 | passed | MoneySearch.fs:195, MoneySearch.fs:201 | passing from 240: expected [3440.0; 140.0; 440.0; 240.0]; got [3440.0; 140.0; 440.0; 240.0] |
| `MoneySearch` `REQ-MC-12.4 on the invented exemplar, a search with no failing confirmation tests at most one, plus the base-2 logarithm of its grid's size rounded up…` | 1–3 | passed | MoneySearch.fs:866, MoneySearch.fs:867, MoneySearch.fs:868 | every search has a failing confirmation |
| `MoneySearch` `REQ-MC-12.4 on the invented exemplar, each amount a search tests has the same Life-by-Life outcomes and verdict as when every grid amount is tested` | 1–3 | passed | MoneySearch.fs:854, MoneySearch.fs:858, MoneySearch.fs:859 | the tested amounts' outcomes and verdicts: expected [("AvailableSearch -0.3", { walkedAmount = 2000000.0 walke |
| `MoneySearch` `REQ-MC-12.4 on the invented exemplar, each search whose results, had every grid amount been tested, would pass at every amount above the least that pa…` | 1–3 | passed | MoneySearch.fs:827, MoneySearch.fs:836, MoneySearch.fs:840 | Assert.Equal() Failure: Values differ Expected: 5 Actual: 4 |
| `MoneySearch` `REQ-MC-12.4 the Available search tests the Available ceiling first and never an amount above it, while the Total search tests the ceiling first and ha…` | 1–8 | passed | MoneySearch.fs:397, MoneySearch.fs:398, MoneySearch.fs:397, MoneySearch.fs:398, MoneySearch.fs:404, MoneySearch.fs:405, MoneySearch.fs:404, MoneySearch.fs:405 | the Available search -0.3: expected [80.0; 30.0; 50.0; 40.0; 60.0]; got [80.0; 30.0; 50.0; 40.0; 60.0] |
| `MoneySearch` `REQ-MC-12.4 the amounts tested under each correlation value follow from that value's own outcomes: changing the other value's outcomes changes none of…` | 1–4 | passed | MoneySearch.fs:467, MoneySearch.fs:469, MoneySearch.fs:467, MoneySearch.fs:469 | the amounts tested under -0.3: expected [[30.0; 40.0; 50.0; 60.0; 70.0; 160.0]; [30.0; 40.0; 50.0; 60.0; 70.0; |
| `MoneySearch` `REQ-MC-12.4 the least passing amount a resumed search finds is confirmed by the full confirmation count in its turn, and a failure there resumes the s…` | 1–8 | passed | MoneySearch.fs:357 ×8 | the amounts tested in order, AvailableSearch -0.3: expected [320.0; 150.0; 70.0; 30.0; 10.0; 20.0; 40.0; 50.0; |
| `MoneySearch` `REQ-MC-12.4 when both of two confirmation amounts fail, the search resumes above the greater and tests nothing more below it` | 1–9 | passed | MoneySearch.fs:329 ×8, MoneySearch.fs:332 | the amounts tested in order, AvailableSearch -0.3: expected [170.0; 80.0; 30.0; 10.0; 20.0; 40.0; 50.0; 110.0; |
| `MoneySearch` `REQ-MC-12.4 when the greater of two confirmation amounts fails and the lesser passes, every amount above the greater passing from some amount up, the …` | 1–8 | passed | MoneySearch.fs:338 ×8 | the amounts tested in order, AvailableSearch -0.3: expected [160.0; 70.0; 30.0; 10.0; 20.0; 40.0; 50.0; 100.0; |
| `MoneySearch` `REQ-MC-12.4 when the lesser of two confirmation amounts fails and the greater passes, as does every amount above it, the Requirement is the greater` | 1–8 | passed | MoneySearch.fs:344 ×8 | the amounts tested in order, AvailableSearch -0.3: expected [160.0; 70.0; 30.0; 10.0; 20.0; 40.0; 50.0; 100.0; |
| `MoneySearch` `REQ-MC-12.4 where fewer grid amounts than the confirmation count lie between the least passing amount and the ceiling, the search tests every one of t…` | 1–8 | passed | MoneySearch.fs:292 ×8 | the amounts tested in order, AvailableSearch -0.3: expected [80.0; 30.0; 50.0; 40.0; 60.0; 70.0]; got [80.0; 3 |
| `MoneySearch` `REQ-MC-12.4 where the Projected Split's locked funds are zero, no amount is tested but those of the one search from the ceiling` | 1–1 | passed | MoneySearch.fs:447 | every search and amount a replay or validation Life ran at, in the order first asked: expected [(AvailableSear |
| `MoneySearch` `REQ-MC-12.4 where the Projected Split's locked funds are zero, the one search confirms its least passing amount on the amounts directly above it even …` | 1–3 | passed | MoneySearch.fs:430 ×2, MoneySearch.fs:432 | the one search -0.3: expected [160.0; 70.0; 110.0; 90.0; 80.0; 100.0]; got [160.0; 70.0; 110.0; 90.0; 80.0; 10 |
| `MoneySearch` `REQ-MC-12.4 whichever grid amount is the least to pass, every amount below it failing and every amount above it passing, the search gives that amount …` | 1–2 | passed | MoneySearch.fs:144, MoneySearch.fs:152 | searches with a wrong Requirement or too many amounts: expected []; got [] |
| `MoneySearch` `REQ-MC-12.4 with a confirmation count of zero, the search tests nothing after the halving ends and gives the least amount the halving found passing as…` | 1–16 | passed | MoneySearch.fs:305 ×8, MoneySearch.fs:307 ×8 | the amounts tested in order, AvailableSearch -0.3: expected [80.0; 30.0; 50.0; 40.0]; got [80.0; 30.0; 50.0; 4 |
| `MoneySearch` `REQ-MC-12.4 with an even number of grid amounts between the greatest known failure and the least known pass, the search tests the lower of the two mid…` | 1–3 | passed | MoneySearch.fs:170, MoneySearch.fs:177, MoneySearch.fs:178 | passing from the fourth amount: expected (Some 3, [4; 1; 2; 3]); got (Some 3, [4; 1; 2; 3]) |
| `MoneySearch` `REQ-MC-12.6 REQ-MC-12.4 at a Requirement one correlation value's search never tested, all N validation Lives are run under that value and its validati…` | 1–6 | passed | MoneySearch.fs:875, MoneySearch.fs:876, MoneySearch.fs:878, MoneySearch.fs:881, MoneySearch.fs:882, MoneySearch.fs:883 | the Requirement: expected Reachable 1000000.0; got Reachable 1000000.0 |
| `MoneySearch` `REQ-MC-14.1 a stored Run of a model version before the halving search is reported as having tested every amount on its grid` | 1–1 | passed | MoneySearch.fs:922 | said by 3.0, 3.1: expected [true; false]; got [true; false] |
| `MoneySearch` `REQ-MC-14.7 a confirmation count the configuration omitted is printed as 2, marked default` | 1–2 | passed | MoneySearch.fs:537, MoneySearch.fs:540 | omitted: expected "2 (default)"; got "2 (default)" |
| `MoneySearch` `REQ-MC-3.1 REQ-MC-3.22 REQ-MC-12.4 a confirmation count that is not a whole number fails the Run before any Life is simulated with an error naming the…` | 1–2 | passed | MoneySearch.fs:529, MoneySearch.fs:530 | one and a half: expected ["test.confirmationCount"]; got ["test.confirmationCount"] |
| `MoneySearch` `REQ-MC-3.1 REQ-MC-3.22 REQ-MC-12.4 a negative confirmation count fails the Run before any Life is simulated with an error naming the confirmation coun…` | 1–1 | passed | MoneySearch.fs:524 | the items named: expected ["test.confirmationCount"]; got ["test.confirmationCount"] |
| `MoneySearch` `REQ-MC-3.22 REQ-MC-12.4 a confirmation count of zero is accepted and is the value used` | 1–1 | passed | MoneySearch.fs:519 | the count: expected (0, 0); got (0, 0) |
| `MoneySearch` `REQ-MC-3.22 REQ-MC-12.4 a given confirmation count is the value used, replacing the default of 2` | 1–1 | passed | MoneySearch.fs:514 | the count: expected (5, 5); got (5, 5) |
| `MoneySearch` `REQ-MC-3.22 REQ-MC-12.4 with no confirmation count given, the confirmation count is 2` | 1–1 | passed | MoneySearch.fs:509 | the count: expected (2, 2); got (2, 2) |
| `MoneySearch` `REQ-MC-6.4 REQ-MC-12.4 a Run whose Lives fail in both of a candidate's searches names the same Life on one thread, on several and in shuffled task ord…` | 1–1 | passed | MoneySearch.fs:914 | the Life each Run names: expected ["RulesRowNotFound "AvailableSearch 40 3""; "RulesRowNotFound "AvailableSear |
| `MoneySearch` `the run-time estimate is the sampled candidate's searches and measurement times the Run's candidates and searched variants, plus each group's Projecti…` | 1–6 | passed | MoneySearch.fs:943, MoneySearch.fs:944, MoneySearch.fs:945, MoneySearch.fs:949, MoneySearch.fs:950, MoneySearch.fs:952 | Assert.Equal() Failure: Values are not within 6 decimal places Expected: 134001 (rounded from 134001) Actual:  |
| `Sanity` `REQ-MC-12.14 REQ-MC-12.6 a pair one of whose amounts was decided early is judged over Lives 1 to the smaller of the two Life counts, no Life beyond it…` | 1–6 | passed | Sanity.fs:750, Sanity.fs:755, Sanity.fs:756 ×3, Sanity.fs:757 | a pair named beyond Lives 1 to 100: |
| `Sanity` `REQ-MC-12.14 REQ-MC-12.6 an amount decided early is judged on the Lives it ran: its share and standard error use that count, not the Future set's N` | 1–9 | passed | Sanity.fs:406, Sanity.fs:410, Sanity.fs:411 ×7 | named as if the early amount ran N Lives: |
| `Sanity` `REQ-MC-12.14 a Stress-free share that falls by two standard errors of the difference or less is not named` | 1–3 | passed | Sanity.fs:349, Sanity.fs:351, Sanity.fs:354 | Assert.Equal() Failure: Values differ Expected: 1 Actual: 0 |
| `Sanity` `REQ-MC-12.14 a bankruptcy share falling and a Stress-free share rising, by any amount, are not named` | 1–2 | passed | Sanity.fs:362, Sanity.fs:366 | a right-way step is named: |
| `Sanity` `REQ-MC-12.14 a bankruptcy share that rises by two standard errors of the difference or less is not named` | 1–3 | passed | Sanity.fs:335, Sanity.fs:337, Sanity.fs:340 | Assert.Equal() Failure: Values differ Expected: 1 Actual: 0 |
| `Sanity` `REQ-MC-12.14 a pair in which either amount ran no Life is not judged and never named` | 1–3 | passed | Sanity.fs:772, Sanity.fs:775, Sanity.fs:778 | a pair with 200 named: |
| `Sanity` `REQ-MC-12.14 a pair's difference is the mean, over the Lives both amounts ran, of each Life's outcome at the higher amount less its outcome at the low…` | 1–12 | passed | Sanity.fs:702, Sanity.fs:703 ×3, Sanity.fs:711, Sanity.fs:712 ×3, Sanity.fs:721, Sanity.fs:722 ×3 | Assert.Equal() Failure: Values differ Expected: 2 Actual: 1 |
| `Sanity` `REQ-MC-12.14 a share's standard error is the square root of p(1 − p)/n over the n Lives it was measured on, and for a stored Run holding no per-Life o…` | 1–14 | passed | Sanity.fs:375, Sanity.fs:376 ×7, Sanity.fs:388 ×3, Sanity.fs:392, Sanity.fs:394, Sanity.fs:395 | Assert.Equal() Failure: Values differ Expected: 2 Actual: 1 |
| `Sanity` `REQ-MC-12.14 a wrong-way move within two independent standard errors of the difference but beyond two paired standard errors is named` | 1–5 | passed | Sanity.fs:734, Sanity.fs:735 ×3, Sanity.fs:739 | Assert.Equal() Failure: Values differ Expected: 2 Actual: 1 |
| `Sanity` `REQ-MC-12.14 grid amounts are compared only within one candidate, Assumption Set, correlation value, Future set and search, and each named pair carrie…` | 1–91 | passed | Sanity.fs:457, Sanity.fs:459, Sanity.fs:460, Sanity.fs:461, Sanity.fs:462, Sanity.fs:463, Sanity.fs:459, Sanity.fs:460, Sanity.fs:461, Sanity.fs:462, Sanity.fs:463, Sanity.fs:459, Sanity.fs:460, Sanity.fs:461, Sanity.fs:462, Sanity.fs:463, Sanity.fs:459, Sanity.fs:460, Sanity.fs:461, Sanity.fs:462, Sanity.fs:463, Sanity.fs:459, Sanity.fs:460, Sanity.fs:461, Sanity.fs:462, Sanity.fs:463, Sanity.fs:459, Sanity.fs:460, Sanity.fs:461, Sanity.fs:462, Sanity.fs:463, Sanity.fs:466 ×7, Sanity.fs:476 ×3, Sanity.fs:466 ×7, Sanity.fs:476 ×3, Sanity.fs:466 ×7, Sanity.fs:476 ×3, Sanity.fs:478 ×7, Sanity.fs:488 ×3, Sanity.fs:478 ×7, Sanity.fs:488 ×3, Sanity.fs:478 ×7, Sanity.fs:488 ×3 | Assert.Equal() Failure: Values differ Expected: 7 Actual: 6 |
| `Sanity` `REQ-MC-12.14 on any two of a search's tested amounts, a Stress-free share that falls by more than two standard errors of the difference is named as a …` | 1–21 | passed | Sanity.fs:314, Sanity.fs:316 ×7, Sanity.fs:326 ×3, Sanity.fs:316 ×7, Sanity.fs:326 ×3 | Assert.Equal() Failure: Values differ Expected: 3 Actual: 2 |
| `Sanity` `REQ-MC-12.14 on any two of a search's tested amounts, a bankruptcy share that rises by more than two standard errors of the difference is named as a w…` | 1–21 | passed | Sanity.fs:288, Sanity.fs:290 ×7, Sanity.fs:300 ×3, Sanity.fs:290 ×7, Sanity.fs:300 ×3 | Assert.Equal() Failure: Values differ Expected: 3 Actual: 2 |
| `Sanity` `REQ-MC-12.14 two grid amounts that are not neighbours are named when a share moves the wrong way between them by more than two standard errors of the …` | 1–11 | passed | Sanity.fs:677, Sanity.fs:678 ×7, Sanity.fs:688 ×3 | Assert.Equal() Failure: Values differ Expected: 2 Actual: 1 |
| `Search` `REQ-MC-12.4 a Total search failing at the ceiling reports the Total Requirement unreachable at the ceiling, and the candidate keeps its Available Requ…` | 1–3 | passed | Search.fs:760, Search.fs:762, Search.fs:763 | the Total Requirement: expected Unreachable; got Unreachable |
| `Search` `REQ-MC-12.4 a band starting at an end that is not a multiple of its own step takes its amounts as that start plus multiples of its step, not as multip…` | 1–1 | passed | Search.fs:715 | the amounts tested: expected [[0.0; 30.0; 60.0; 90.0; 140.0; 180.0; 220.0; 250.0]]; got [[0.0; 30.0; 60.0; 90. |
| `Search` `REQ-MC-12.4 an Available search failing at the Available ceiling reports the Available Requirement unreachable at the Available ceiling, and the candi…` | 1–3 | passed | Search.fs:748, Search.fs:751, Search.fs:752 | the Available Requirement: expected Unreachable; got Unreachable |
| `Search` `REQ-MC-12.4 no grid amount but the ceiling lies at or above the ceiling and no amount appears twice, even where a band's end equals or passes the ceil…` | 1–3 | passed | Search.fs:722, Search.fs:725, Search.fs:728 | a band ending at the ceiling: expected [[0.0; 100.0; 200.0; 300.0]]; got [[0.0; 100.0; 200.0; 300.0]] |
| `Search` `REQ-MC-12.4 the grid's amounts are zero, then for each band its start plus each multiple of its step up to and including its end, then the ceiling, an…` | 1–1 | passed | Search.fs:707 | the amounts tested: expected [[0.0; 50.0; 100.0; 150.0; 200.0; 300.0; 400.0; 500.0; 750.0; 1000.0]]; got [[0.0 |
| `Search` `REQ-MC-12.4 where the Projected Split's locked funds are zero and the one search's Requirement is above the Available ceiling, the Available Requireme…` | 1–2 | passed | Search.fs:791, Search.fs:792 | the Available Requirement: expected Unreachable; got Unreachable |
| `Search` `REQ-MC-12.4 where the Projected Split's locked funds are zero, the one search runs to the ceiling and its Requirement is the Available Requirement whe…` | 1–5 | passed | Search.fs:777, Search.fs:778, Search.fs:779, Search.fs:780, Search.fs:781 | the one search's pairs, first correlation: expected [(100.0, 0.0); (200.0, 0.0); (300.0, 0.0)]; got [(100.0, 0 |
| `Search` `REQ-MC-12.4 with two bands, a candidate that passes at every amount from one inside the second band has as its Requirement the least such second-band …` | 1–2 | passed | Search.fs:737, Search.fs:738 | the Available Requirement: expected Reachable 380.0; got Reachable 380.0 |

## Integrated tests, MC_PERTURB rounds

| Test | Rounds failed | Round k + 1 | Assertion lines, round by round | Round 1 failure |
|---|---|---|---|---|
| `MoneySearchStored` `REQ-MC-12.14 REQ-MC-13.7 progress names a wrong-way pair of stored amounts that have untested grid amounts between them` | 1–4 | passed | MoneySearchStored.fs:297, MoneySearchStored.fs:307, MoneySearchStored.fs:309, MoneySearchStored.fs:310 | Assert.Equal() Failure: Collections differ Expected: [20000] Actual: [14000, 20000] |
| `MoneySearchStored` `REQ-MC-12.4 for each candidate, Assumption Set, correlation value and search, a stored Run holds a grid point for every amount that search tested and …` | 1–3 | passed | MoneySearchStored.fs:155, MoneySearchStored.fs:178, MoneySearchStored.fs:180 | Assert.Equal() Failure: Values differ Expected: 25 Actual: 24 |
| `MoneySearchStored` `REQ-MC-13.2 REQ-MC-13.4 REQ-MC-12.4 a Run given a confirmation count other than the default, re-run from its stored inputs, tests exactly the amounts …` | 1–5 | passed | MoneySearchStored.fs:187, MoneySearchStored.fs:194, MoneySearchStored.fs:195, MoneySearchStored.fs:203, MoneySearchStored.fs:204 | Assert.Equal() Failure: Values differ Expected: 2 Actual: 1 |
| `MoneySearchStored` `REQ-MC-13.6 REQ-MC-12.4 a Run resumed between a candidate's two correlation values tests, under the second, the amounts the same Run uninterrupted tes…` | 1–7 | passed | MoneySearchStored.fs:324, MoneySearchStored.fs:331, MoneySearchStored.fs:333, MoneySearchStored.fs:334, MoneySearchStored.fs:331, MoneySearchStored.fs:333, MoneySearchStored.fs:334 | Assert.Equal() Failure: Values differ Expected: 00000000-0000-0000-0000-000000000000 Actual: 8ca27ca7-eff4-4e4 |
| `MoneySearchStored` `REQ-MC-13.7 REQ-MC-12.4 once both correlation values are stored but not the measurement, at a Requirement one value's search never tested, progress sa…` | 1–10 | passed | MoneySearchStored.fs:276, MoneySearchStored.fs:278, MoneySearchStored.fs:282, MoneySearchStored.fs:283, MoneySearchStored.fs:287, MoneySearchStored.fs:276, MoneySearchStored.fs:278, MoneySearchStored.fs:282, MoneySearchStored.fs:283, MoneySearchStored.fs:287 | the second value tested 12000 |
| `MoneySearchStored` `REQ-MC-13.7 REQ-MC-12.4 progress lists every tested amount that failed above a tested passing one, and no grid amount without a stored grid point` | 1–5 | passed | MoneySearchStored.fs:236, MoneySearchStored.fs:239, MoneySearchStored.fs:240, MoneySearchStored.fs:244, MoneySearchStored.fs:261 | Assert.Equal() Failure: Collections differ Expected: [2000, 3000, 4000, 5000, 6000, ···] Actual: [1000, 2000,  |
| `MoneySearchStored` `REQ-MC-13.7 REQ-MC-12.4 under one correlation value alone, with untested grid amounts above and below it, progress gives as a candidate's Requirement …` | 1–4 | passed | MoneySearchStored.fs:213, MoneySearchStored.fs:215, MoneySearchStored.fs:222, MoneySearchStored.fs:224 | Assert.Equal() Failure: Collections differ Expected: [11000, 12000, 13000, 14000, 20000] Actual: [9000, 11000, |
| `MonteCarloResume` `REQ-MC-12.14 REQ-MC-13.7 progress --json holds the same wrong-way pairs, shares, differences and standard errors as the printed progress` | 1–3 | passed | MonteCarloResume.fs:1473, MonteCarloResume.fs:1474, MonteCarloResume.fs:1477 | progress --json names no wrong-way step |
| `MonteCarloResume` `REQ-MC-12.14 REQ-MC-13.7 progress names every wrong-way pair among the stored grid points with the two amounts, both shares and their standard errors,…` | 1–2 | passed | MonteCarloResume.fs:1448, MonteCarloResume.fs:1450 | no bankruptcy step from $0 to $10,000 among the stored points: [{ wwKind = Main wwRules = "2027.1" wwSet = "Va |
| `MonteCarloResume` `REQ-MC-12.14 REQ-MC-13.7 progress names no wrong-way step when the stored grid points' shares move only the right way or within two standard errors of…` | 1–4 | passed | MonteCarloResume.fs:1463, MonteCarloResume.fs:1464, MonteCarloResume.fs:1465, MonteCarloResume.fs:1466 | no share moves the wrong way from $10,000 to $20,000: [({ wwKind = Main wwRules = "2027.1" wwSet = "Vanguard"  |
| `MonteCarloResume` `REQ-MC-12.14 REQ-MC-13.7 progress on a stored Run holding no per-Life outcomes names its wrong-way pairs judged with the independent error, and says s…` | 1–4 | passed | MonteCarloResume.fs:1564, MonteCarloResume.fs:1566, MonteCarloResume.fs:1569, MonteCarloResume.fs:1570 | a grid point still holds per-Life outcomes |
| `MonteCarloResume` `REQ-MC-12.14 the wrong-way steps a completed Run's report names are exactly those the check finds on the Run's stored grid points` | 1–4 | passed | MonteCarloResume.fs:1488, MonteCarloResume.fs:1492, MonteCarloResume.fs:1495, MonteCarloResume.fs:1497 | the resume failed: Ok "Run: 52f96ad5-aa33-4173-8a17-9af8f7a1b18b Report: /tmp/sonofleo-mc-cli-4f898419c03747f3 |
| `MonteCarloResume` `REQ-MC-13.7 REQ-MC-12.4 progress gives as a candidate's Requirement the stored second-band grid amount at and above which every tested amount passes, …` | 1–4 | passed | MonteCarloResume.fs:1546, MonteCarloResume.fs:1547, MonteCarloResume.fs:1549, MonteCarloResume.fs:1550 | Assert.Equal() Failure: Collections differ Expected: [15000, 20000] Actual: [10000, 15000, 20000] |
| `MonteCarloResume` `REQ-MC-13.7 REQ-MC-12.4 progress reports an Available Requirement unreachable at the Available ceiling, naming that ceiling, beside the candidate's To…` | 1–7 | passed | MonteCarloResume.fs:1510, MonteCarloResume.fs:1514, MonteCarloResume.fs:1518, MonteCarloResume.fs:1519, MonteCarloResume.fs:1520, MonteCarloResume.fs:1528, MonteCarloResume.fs:1530 | Assert.Equal() Failure: Collections differ Expected: [10000, 20000] Actual: [10000] |
| `MonteCarloResume` `REQ-MC-13.7 progress --json writes JSON holding the same units, hours left, figures and provisional marks as the printed progress` | 1–3 | passed | MonteCarloResume.fs:1403, MonteCarloResume.fs:1404, MonteCarloResume.fs:1405 | too few lines to say anything |
| `MonteCarloResume` `REQ-MC-13.7 progress reports, for each candidate finished under a set and correlation value, its Available and Total Requirements, the bankruptcy and …` | 1–9 | passed | MonteCarloResume.fs:1198, MonteCarloResume.fs:1209 ×6, MonteCarloResume.fs:1213, MonteCarloResume.fs:1214 | Assert.Equal() Failure: Collections differ Expected: [Tuple ("Main", "2026-11", 0.29999999999999999), Tuple (" |
| `MonteCarloResume` `REQ-MC-13.7 under one correlation value alone, progress gives as a candidate's Requirement that value's least tested amount at and above which every t…` | 1–5 | passed | MonteCarloResume.fs:1292, MonteCarloResume.fs:1295, MonteCarloResume.fs:1296, MonteCarloResume.fs:1295, MonteCarloResume.fs:1296 | Assert.Equal() Failure: Collections differ Expected: [-0.29999999999999999, -0.29999999999999999] Actual: [-0. |

## Src mutants of GridSearch.bisect

Each run against MoneySearch's 42 stand-in tests. Unmutated, all 42 pass.

| Mutant | Tests failing | Among them |
|---|---|---|
| the upper of two middles | 28 | `… the search tests the lower of the two middle ones next …` |
| no confirmation at all | 25 | `… gives a Requirement only when the configured number of grid amounts directly above it … were tested and passed …` |
| one confirmation more than configured | 16 | `with a confirmation count of zero …`, `a confirmation amount the halving already found passing counts …` |
| after a failing confirmation, the amount above it taken with no search | 10 | `after a failing confirmation the search resumes with the lower middle …` |
| known results tested again | 2 | `a search runs each amount's Lives at most once …` |
| confirming stops at the first failure | 4 | `every configured confirmation amount is tested even when a lower one has failed` |
| a failing ceiling searched below | 4 | `a search that fails at its ceiling is unreachable after testing exactly one amount …` |
| the search resumes above the least failing confirmation, not the greatest | 1 | `when both of two confirmation amounts fail, the search resumes above the greater …` |

The last mutant passed every test at first: on the seventeen-amount grid that test then used, both rules came to the same
amounts in the same order. The test now uses eighteen amounts, on which they differ, and fails for it.

## Plain assertions (scratch edits)

| Test | Edit | Failure |
|---|---|---|
| `Search` `REQ-MC-12.4 a candidate passing at 100 and 120 upward but failing at 110, …` | 110 passes, among the tested points | Search.fs:360 `Collections differ` |
| same | `reachable 100.0` for 120 | Search.fs:363 `Expected: Reachable 100.0 / Actual: Reachable 120.0` |
| `Search` `REQ-MC-12.4 a candidate failing at the ceiling is unreachable …` | `reachable 60.0` for `Unreachable` | Search.fs:375 `Expected: Reachable 60.0 / Actual: Unreachable` |
| same | `reachable 10.0` for 0 | Search.fs:376 `Expected: Reachable 10.0 / Actual: Reachable 0.0` |
| `Search` `REQ-MC-12.4 every tested amount failing above a tested passing one is reported, …` | 60 left out of the first value's | Search.fs:384 `Collections differ` |
| `Search` `REQ-MC-12.4 a tested amount failing above a passing one under the second correlation value only, …` | 30 passes under the second | Search.fs:399 `Collections differ` |
| same | 30 reported under both | Search.fs:402 `Collections differ` |
| `Search` the nine `REQ-MC-12.2` tests that read the point at 100 | `at100` gives the opposite verdicts and one Life more | all nine fail, `Expected: [Tuple (False, 1000), …] / Actual: [Tuple (True, 1001), …]` and the like |
| `Report` `REQ-MC-12.14 the Run's report names no wrong-way step …` | the old "no pair of amounts" sentence | Report.fs:1633 `Collections differ` |

Not perturbed, with the reason:

- **Report:** `REQ-MC-12.4 REQ-MC-14.1 the report lists every tested amount that fails above a passing one`: renamed only.
- **Sanity:** `REQ-MC-12.14 on the invented exemplar, … no pair of tested amounts moves …`: renamed only.
- **Report's helpers:** made public so that MoneySearch.fs can use them; no assertion changed.

## Existing tests renegotiated

Each encoded the walk over every grid amount, which REQ-MC-12.4, *The search*, replaces. (…) stands for words unchanged.

| Old name | New name | Reason, and what the body asserts |
|---|---|---|
| `Search` `the Available search tests no grid amount above the Available ceiling, while the Total search tests every grid amount to the ceiling` | retired | Replaced by `MoneySearch` `the Available search tests the Available ceiling first and never an amount above it, while the Total search tests the ceiling first and halves the grid below that`, which asserts both searches' amounts in order, an Available ceiling between two steps (the old case) included. |
| `Search` `every grid amount failing above a passing one is reported, each of two separate cliffs included` | `every tested amount failing above a tested passing one is reported, each of two separate cliffs included` | The old amounts would not all be tested. The grid now runs to 320, and the search comes to both cliffs (40 and 60). |
| `Search` `a candidate passing at 100 and 120 upward but failing at 110 has a Requirement of 120, not 100` | `(…) failing at 110, where the search tests 100 and then 110 to confirm it, has a Requirement of 120, not 100` | True only where the search tests 110. The points it tested are now asserted too. |
| `Search` `a grid amount failing above a passing one under the second correlation value only is reported` | `a tested amount failing above a passing one under the second correlation value only, both values' searches testing it, is reported under the second alone` | "Second only" means nothing unless both values test the amount: now asserted, 30 tested under both. |
| `Report` `the report lists every grid amount that fails above a passing one` | `(…) every tested amount (…)` | Wording. |
| `Sanity` `on any two of a search's grid amounts, a bankruptcy share that rises (…)` and `(…) a Stress-free share that falls (…)` | `on any two of a search's tested amounts, (…)` | REQ-MC-12.14 judges pairs of tested amounts. |
| `Sanity` `on the invented exemplar, (…) no pair of grid amounts moves (…)` | `(…) no pair of tested amounts moves (…)` | As above. |
| `MonteCarloResume` `progress reports, for each candidate finished (…), and every failing grid amount above a passing one` | `(…), and every tested amount that failed above a passing one` | Only tested amounts are stored. |
| `MonteCarloResume` `under one correlation value alone, progress gives as a candidate's Requirement that value's least grid amount at and above which every grid amount passes` | `(…) least tested amount at and above which every tested amount passes` | As above. |
| `MonteCarloResume` `(…) the stored second-band grid amount at and above which every grid amount passes, (…)` | `(…) every tested amount passes, (…)` | As above. $0 is no longer tested, and the points asserted say so. |

Names kept, bodies changed for the same reason:

- **Search, the REQ-MC-12.2 tests:** read the point at 100 by its amount, not by its place; a search failing there holds
  one point.
- **Search** `a candidate failing at the ceiling is unreachable …, though lower grid amounts pass`: the lower amounts are
  no longer tested, so that they pass is shown by moving the ceiling to 50.
- **Search**, the band tests: a confirmation count of 20, so a search in which everything passes tests the whole grid.
- **Search** `where the Projected Split's locked funds are zero, the one search runs to the ceiling …`: the amounts asked
  for are 100, 200 and 300; zero is not tested.
- **Sanity** `grid amounts are compared only within one candidate …`: the wrong-way series failed at its ceiling, which
  is now the only amount such a search tests. It now passes there with 90 Lives bankrupt; the same six pairs are named.
- **Report** `the Run's report names no wrong-way step …`: "no pair of tested amounts".
- **FiTestOrchestration** `REQ-MC-12.2 a candidate's pass verdict is reported under each configured correlation value …`:
  each verdict is now asserted with its amount; the second value's search never tests zero. With the old expected list it
  failed (`Collections differ`).
- **HouseholdConfiguration** `REQ-MC-3.1 for each required item …`: the confirmation count, which has a default, joins the
  optional items. Without that it failed (`Expected failure; got success`).
- **MonteCarloResume:** tests that needed a failure above a pass, or a wrong-way pair, made the ceiling fail. They now
  make the middle amount fail ($0 passes, $10,000 fails). The printed wordings follow the Src's "tested amounts", and
  the test on the Available ceiling of $10,000 expects that one amount tested.

No existing test showed a Src bug. `LifeExactness`'s hash is unchanged.

## Tests beside the names of f6-names.md

- `MoneySearch` `REQ-MC-6.4 REQ-MC-12.4 a Run whose Lives fail in both of a candidate's searches names the same Life …`
- `MoneySearch` `REQ-MC-14.1 a stored Run of a model version before the halving search is reported as having tested every
  amount on its grid`
- `MoneySearch` `the run-time estimate is the sampled candidate's searches and measurement times …`
- `MoneySearchStored` `REQ-MC-13.6 REQ-MC-12.4 a Run resumed between a candidate's two correlation values tests, under the
  second, the amounts the same Run uninterrupted tested, with the same results`

## After the code review

The review (build-report §13.6) changed Src and these tests. Same method (`MC_PERTURB`, one build): each failed in
exactly the rounds shown, one an assertion, and passed in the next.

| Test | Rounds failed | Why it is new or changed |
|---|---|---|
| `the run-time estimate's sample is the middle candidate's own units under both correlation values, or, where a search there is unreachable, those of the candidate halfway on to the last` | 1–7 | New: nothing ran `estimateSample`. |
| `REQ-MC-12.6 where the validation shares at a Requirement miss a threshold under one correlation value, the report says so …` | 1–3 | New: spec-edits F6-8. Named from the spec's sentence before its Src was tested. |
| `REQ-MC-14.7 a stored Run of a model version before the halving search is given no confirmation count` | 1 | New: a 3.0 Run was shown the default of 2. |
| `the run-time estimate is the sampled candidate's searches and measurement times …` | 1–6 | A present position costs one search's share of a measurement, not all of it. |
| `REQ-MC-12.4 a search gives a Requirement only when the configured number of grid amounts directly above it …` | 1–8 seen (its later rounds as in the table above) | Also checks, over every pattern, that the amount read back from the tested points is the one found. |
| `REQ-MC-12.4 REQ-MC-14.1 the report says each Requirement is the least passing amount found by halving …` | 1–8 seen (as above) | The wording now holds at the ceiling and after a failed confirmation. |
| `REQ-MC-3.1 REQ-MC-3.22 REQ-MC-12.4 a negative confirmation count …` | 1 | The negative count is now refused beside the grid's other settings. |
| `REQ-MC-14.7 a confirmation count the configuration omitted is printed as 2, marked default` | 1–2 | Its stored Run is now one of the current model version. |
