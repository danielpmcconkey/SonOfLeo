# Follow-up build (montecarlo-build-2) — names

Named from `Specs/Behavioral/MonteCarlo.md` alone (REQ-MC-3.22, 9.1, 9.2 *Method* / *The estimate* / *How the estimate
computes these*, 12.1, 12.8–12.10, 13.6–13.8) and `Architecture/MonteCarlo/spec-edits.md` F-1 to F-14, before any Src was
read. Every existing test of the plan stands as named and runs under `projection`; no existing name is changed.
Each name below is committed as a failing placeholder (`Assert.Fail "placeholder: not yet written"`).

| Name | File | REQ / source |
|---|---|---|
| `REQ-MC-3.22 REQ-MC-9.2 with no annual plan method given, the annual plan's method is estimate` | HouseholdConfiguration.fs | 3.22; 9.2 Method |
| `REQ-MC-3.22 REQ-MC-9.2 an annual plan method given as projection is the value used, replacing the estimate default` | HouseholdConfiguration.fs | 3.22; 9.2 Method |
| `REQ-MC-3.22 REQ-MC-9.2 an annual plan method given as estimate is accepted and is the value used` | HouseholdConfiguration.fs | 3.22; 9.2 Method |
| `REQ-MC-3.1 REQ-MC-9.2 an annual plan method other than estimate or projection fails the Run before any Life is simulated with an error naming the annual plan method item` | HouseholdConfiguration.fs | 3.1; 9.2 Method |
| `REQ-MC-3.22 REQ-MC-12.1 with no candidate months given, the candidate months are all twelve, January to December` | HouseholdConfiguration.fs | 3.22; 12.1 |
| `REQ-MC-3.22 REQ-MC-12.1 given candidate months are the values used, replacing the all-twelve default` | HouseholdConfiguration.fs | 3.22; 12.1 |
| `REQ-MC-3.1 REQ-MC-12.1 an empty list of candidate months fails the Run before any Life is simulated with an error naming the candidate months` | HouseholdConfiguration.fs | 12.1 (F-8) |
| `REQ-MC-3.1 REQ-MC-12.1 a candidate month of 0 fails the Run before any Life is simulated with an error naming the candidate months and the month 0` | HouseholdConfiguration.fs | 12.1 (F-8) |
| `REQ-MC-3.1 REQ-MC-12.1 a candidate month of 13 fails the Run before any Life is simulated with an error naming the candidate months and the month 13` | HouseholdConfiguration.fs | 12.1 (F-8) |
| `REQ-MC-12.1 candidate months 1 and 12, the ends of the range, are accepted and each is a value used` | HouseholdConfiguration.fs | 12.1 (F-8) |
| `REQ-MC-3.1 REQ-MC-12.1 a month given twice in the candidate months fails the Run before any Life is simulated with an error naming the candidate months and the repeated month` | HouseholdConfiguration.fs | 12.1 (F-8) |
| `REQ-MC-12.1 with candidate months configured, the candidates are the first of every month from search start to search end whose month of the year is configured, and of no other month` | Search.fs | 12.1 |
| `REQ-MC-12.1 a search start whose month is not a configured candidate month is not a candidate, and the first candidate is the first configured month after it` | Search.fs | 12.1 |
| `REQ-MC-12.1 a search end whose month is not a configured candidate month is not a candidate, and the last candidate is the last configured month before it` | Search.fs | 12.1 |
| `REQ-MC-12.1 REQ-MC-12.4 with candidate months configured, the Run gives a Requirement or unreachable for each configured candidate and for no other month` | Search.fs | 12.1 every rule speaks of these; 12.4 |
| `REQ-MC-6.1 REQ-MC-11.1 REQ-MC-12.1 with candidate months configured, a Projection Life records its state, available funds, countable wealth and cumulative inflation at the first of each configured candidate month and of no other month` | ProjectionLife.fs | 12.1 every rule speaks of these; 6.1; 11.1 |
| `REQ-MC-12.8 REQ-MC-12.1 with candidate months configured, the path gives a crossing share for each configured candidate and for no other month` | PathAndPosition.fs | 12.1; 12.8 |
| `REQ-MC-12.8 REQ-MC-12.1 with candidate months configured out of date order, a Life crosses at the earliest configured candidate by date whose Requirement it meets` | PathAndPosition.fs | 12.1 adjacent candidates in date order; 12.8 |
| `REQ-MC-12.9 REQ-MC-12.1 with candidate months configured, the position check names the earliest configured candidate by date whose Requirement the Start State meets, never a month outside them` | PathAndPosition.fs | 12.1; 12.9 |
| `REQ-MC-12.10 REQ-MC-12.1 when the first of the month after the as-of date lies in the search range but its month is not a configured candidate month, the Run makes no retire-now test` | FiTestOrchestration.fs | 12.1; 12.10 |
| `REQ-MC-12.10 REQ-MC-12.1 when the first of the month after the as-of date is in a configured candidate month, the Run makes the retire-now test there` | FiTestOrchestration.fs | 12.1; 12.10 |
| `REQ-MC-9.1 REQ-MC-9.2 a Retirement Life run under the projection method records projection as the annual plan's method among its policy's parameters` | RetirementLife.fs | 9.1; 9.2 Method |
| `REQ-MC-9.1 REQ-MC-9.2 a Retirement Life run with no annual plan method configured records estimate as the annual plan's method among its policy's parameters` | RetirementLife.fs | 9.1; 9.2 Method; 3.22 |
| `REQ-MC-9.2 a Retirement Life configured with the projection method follows the projection's plan each year, not the estimate's, in a year where the two differ` | AnnualPlanEstimate.fs | 9.2 Method |
| `REQ-MC-9.2 a Retirement Life configured with no plan method follows the estimate's plan each year, not the projection's, in a year where the two differ` | AnnualPlanEstimate.fs | 9.2 Method |
| `REQ-MC-9.2 two Futures with the same state at the plan's start but different past and drawn returns make the same plan under the estimate, value for value` | AnnualPlanEstimate.fs | 9.2 The estimate (same expected values as the projection) |
| `REQ-MC-9.2 in a historical replay the estimate is made at the Assumption Set's expected values, not the replayed returns, inflation or cash return` | AnnualPlanEstimate.fs | 9.2 The estimate; The projection |
| `REQ-MC-9.2 the estimate's expected required outflows hold the Floor Lines, Loan payments and Lump Sums due in each of the plan's months, each grown at the expected inflation as the month rules grow it` | AnnualPlanEstimate.fs | 9.2 outflows; F-4 |
| `REQ-MC-9.2 the estimate's expected required outflows hold each covered Person's marketplace premium in full, not reduced by the expected credit` | AnnualPlanEstimate.fs | 9.2 outflows; F-4 |
| `REQ-MC-9.2 from 65 the estimate's expected required outflows hold the Medicare premiums and out-of-pocket costs in full, a funded HSA taking nothing off them` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-4) |
| `REQ-MC-9.2 a true-up owed and carried into January is in that January estimate's expected required outflows at its full amount` | AnnualPlanEstimate.fs | 9.2 outflows; 7.9 |
| `REQ-MC-9.2 a refund carried from December reduces that January estimate's need by its full amount` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (need) |
| `REQ-MC-9.2 between 59½ and 65, within the ACA room, the estimate's solved planned withdrawal is within $1 of the need: the outflows with full premiums and the tax estimate, less the year's income to household cash and household cash at the plan's start` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-4); Solving |
| `REQ-MC-9.2 the estimate's solved tax estimate is within $1 of the tax on the year's estimated income, the planned withdrawal and the sales' gains included` | AnnualPlanEstimate.fs | 9.2 Solving; the year's income |
| `REQ-MC-9.2 the estimate's solved expected credit is within $1 of the credit on the year's estimated ACA income, figured on the benchmark premiums of the plan's months on the expected path` | AnnualPlanEstimate.fs | 9.2 Solving; F-7 benchmark premiums |
| `REQ-MC-9.2 under the estimate, a plan not converged after 100 iterations is unsettled and takes, among its last 20 iterations, the one with the smallest expected credit` | AnnualPlanEstimate.fs | 9.2 Solving (applies under both) |
| `REQ-MC-9.2 when the expected path's stock index is at its Equity Peak in December, the estimate sells for the bucket refill and counts the gains that sale realises in the year's income` | AnnualPlanEstimate.fs | 9.2 outflows (refill); F-6 |
| `REQ-MC-9.2 when the expected path's stock index is below its Equity Peak in December, the estimate makes no refill: no refill sale and no refill gains` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-6) |
| `REQ-MC-9.2 REQ-MC-9.7 in a marketplace year, the estimate's refill sale is limited to the room the ACA cap leaves after the year's other estimated income` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-6) |
| `REQ-MC-9.2 the estimate's refill gains are those its own sale realises on the brokerage holdings it sells, not its sale times the brokerage's unrealised gain fraction` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-6) |
| `REQ-MC-9.2 REQ-MC-9.7 in a marketplace year the ACA room the estimate's planned withdrawal is held to is figured on the year without the refill's gains, so a refill wanting more than the room left takes only that room and the withdrawal still meets the band's need` (renamed at step 9, F2-1; was `REQ-MC-9.2 the estimate plans the same tax-deferred withdrawal for a year whether or not the expected path reaches its Equity Peak in December, the refill leaving it unchanged`) | AnnualPlanEstimate.fs | 9.2 How the estimate computes (the room figured without the refill's gains; F2-1) |
| `REQ-MC-9.2 the estimate takes Social Security and rent for the plan's months at their scheduled amounts` | AnnualPlanEstimate.fs | 9.2 income |
| `REQ-MC-9.2 the estimate's investment income is the brokerage's stocks at their income yield as qualified dividends, its bonds at theirs and its cash at the expected cash return as interest, each on its balance at the plan's start` | AnnualPlanEstimate.fs | 9.2 income; F-5 |
| `REQ-MC-9.2 the estimate counts household cash at the plan's start at the expected cash return as interest` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-5) |
| `REQ-MC-9.2 balances in tax-deferred accounts, Roth accounts and the HSA add nothing to the estimate's income for the year` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-5) |
| `REQ-MC-9.2 a January estimate earns investment income for February to December and none for January` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-5) |
| `REQ-MC-9.2 an estimate made in the Retirement Date's month earns investment income for the months after it to December and none for that month` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-5) |
| `REQ-MC-9.2 REQ-MC-12.12 in the spouse-income sensitivity, the estimate counts the spouse's income in the plan's months as wages at its scheduled amount` | AnnualPlanEstimate.fs | 9.2 How the estimate computes |
| `REQ-MC-9.2 before 59½ the estimate sells from the brokerage the whole need left after the year's income and household cash, and plans no tax-deferred withdrawal` | AnnualPlanEstimate.fs | 9.2 brokerage sales; How the estimate computes |
| `REQ-MC-9.2 between 59½ and 65 the estimate meets the need with the planned withdrawal first and sells from the brokerage only what the ACA room leaves unmet` | AnnualPlanEstimate.fs | 9.2 brokerage sales; How the estimate computes |
| `REQ-MC-9.2 the estimate's realised gains are its brokerage sales times the brokerage's unrealised gain as a fraction of its value at the plan's start` | AnnualPlanEstimate.fs | 9.2 brokerage sales |
| `REQ-MC-9.2 the estimate splits its realised gains between short- and long-term in the proportion of the brokerage's unrealised short- and long-term gains at the plan's start` | AnnualPlanEstimate.fs | 9.2 brokerage sales |
| `REQ-MC-9.2 the part of the estimate's sales beyond the brokerage's balance at the plan's start is counted in the year's ordinary income as a tax-deferred distribution` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-6) |
| `REQ-MC-9.2 REQ-MC-7.10 the estimate for the Retirement Date's year counts the year-to-date wages and the bucket arrangement's realised gains in the year's income beside its estimates for the remaining months` | AnnualPlanEstimate.fs | 9.2 the year's income; 10.3 |
| `REQ-MC-9.2 REQ-MC-9.7 in a marketplace year the estimate's planned withdrawal keeps the year's estimated ACA income at or below the credit cutoff less the margin` | AnnualPlanEstimate.fs | 9.2 the year's income (caps) |
| `REQ-MC-9.2 REQ-MC-9.5 from 65 the estimate's planned withdrawal brings the year's estimated ordinary taxable income to the top of the configured bracket, even where that exceeds the need` | AnnualPlanEstimate.fs | 9.2 the year's income (caps) |
| `REQ-MC-9.2 REQ-MC-9.9 under the estimate, an RMD the planned withdrawal does not meet is planned for December at the amount left unmet and counted in the year's income` | AnnualPlanEstimate.fs | 9.2 the year's income (RMD); F-6 |
| `REQ-MC-9.2 REQ-MC-9.10 under the estimate, a scheduled Roth conversion is taken at the plan's start and counted in the year's ordinary income at its full amount` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-6) |
| `REQ-MC-9.2 in the year the primary Person reaches 59½, with level monthly outflows, the estimate splits the need by months: the months before 59½ have their share sold from the brokerage and the later months have theirs met by the planned withdrawal` | AnnualPlanEstimate.fs | 9.2 two age bands |
| `REQ-MC-9.2 under the estimate, the planned withdrawal is taken in equal monthly parts over the plan's months from 59½ and none in the months before` | AnnualPlanEstimate.fs | 9.2 Age bands (applies under both) |
| `REQ-MC-9.2 under the estimate, in the year the primary Person reaches 65, the planned withdrawal is the larger of the 59½-to-65 months' share of the need and the bracket fill` | AnnualPlanEstimate.fs | 9.2 Age bands; two age bands |
| `REQ-MC-9.2 under the estimate, the income still planned seen from a month is the planned withdrawal's parts, Social Security, rent less the rental's expenses and the spouse's income in that month and every later one, investment income in every later month, and any RMD still due in December` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-7) |
| `REQ-MC-9.2 under the estimate, brokerage sales and draws beyond the planned withdrawal are in no month's income still planned` | AnnualPlanEstimate.fs | 9.2 How the estimate computes (F-7) |
| `REQ-MC-9.2 under the estimate, a month's unplanned tax-deferred withdrawal in a marketplace year is limited to the cap less the year-to-date actual ACA income and the estimate's income still planned from that month on` | AnnualPlanEstimate.fs | 9.2 room rule (applies under both); F-7 |
| `REQ-MC-13.8 the deciding Assumption Set's units under the first correlation value run before any unit of another set or correlation value` | UnitOrder.fs | 13.8 |
| `REQ-MC-13.8 within the deciding set under the first correlation value, the candidates run every 12th counted from the first, then every 6th not yet run, then every 3rd not yet run, then the rest, each pass in date order` | UnitOrder.fs | 13.8; F-14 |
| `REQ-MC-13.8 REQ-MC-12.1 with candidate months configured, coarse to fine counts the configured candidates from the first configured one, not the calendar months between them` | UnitOrder.fs | 13.8 (F-14); 12.1 |
| `REQ-MC-13.8 after the deciding set's first correlation value its second runs, then each other Assumption Set in its configured order, each under the first correlation value and then the second` | UnitOrder.fs | 13.8; F-14 |
| `REQ-MC-13.8 the sensitivities run after every Assumption Set, in the order scheduled Social Security, the spouse's income, each alternate rules set as configured, parameter uncertainty, each under the first correlation value and then the second` | UnitOrder.fs | 13.8; F-14; 12.12 |
| `REQ-MC-13.8 REQ-MC-13.6 a candidate's measurement unit runs immediately after the later of its two correlation values' candidate units` | UnitOrder.fs | 13.8 (F-14); 13.6 (F-10) |
| `REQ-MC-13.8 REQ-MC-13.6 a set's present-position unit under a correlation value runs after every candidate unit of that set under that value` | UnitOrder.fs | 13.8 (F-14); 13.6 (F-10) |
| `REQ-MC-13.8 every unit of a Run appears in its order exactly once` | UnitOrder.fs | 13.6; 13.8 |
| `REQ-MC-13.8 REQ-MC-13.6 the FI test's results are identical, value for value, whether its units run in REQ-MC-13.8's order or in reverse` | UnitOrder.fs | 13.8 the order never changes a result |
| `REQ-MC-9.1 REQ-MC-13.2 a Run whose configuration names no annual plan method records estimate as the method in its stored policy parameters` | MonteCarloCli.fs | 9.1; 13.2; 9.2 Method |
| `REQ-MC-13.6 a Run stopped after its header and before its first unit is stored, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside` | MonteCarloResume.fs | 13.6 |
| `REQ-MC-13.6 a Run stopped after its first unit is stored, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside` | MonteCarloResume.fs | 13.6; brief |
| `REQ-MC-13.6 a Run stopped after a unit in the middle of its order, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside` | MonteCarloResume.fs | 13.6; brief |
| `REQ-MC-13.6 a Run stopped after its last unit is stored but before it is marked complete, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside` | MonteCarloResume.fs | 13.6; brief |
| `REQ-MC-13.6 a Run stopped after k units holds in the results database the results of exactly those k units and of no later unit` | MonteCarloResume.fs | 13.6 stores as it goes |
| `REQ-MC-13.6 a Run stopped after its first unit holds results for exactly one candidate under one Assumption Set and correlation value` | MonteCarloResume.fs | 13.6 unit size |
| `REQ-MC-13.6 a Run resumed after k units were stored runs exactly the units not stored, none of the k again` | MonteCarloResume.fs | 13.6 |
| `REQ-MC-13.6 a resumed Run keeps the id it was started with, and the resume stores no second Run` | MonteCarloResume.fs | 13.6 (F-10) |
| `REQ-MC-13.6 a Run's header reads incomplete after every stored unit before its last, and complete once its last unit is stored` | MonteCarloResume.fs | 13.6 |
| `REQ-MC-13.6 a Run stopped before it is complete has written no report` | MonteCarloResume.fs | 13.6 |
| `REQ-MC-13.6 a resume under a code version other than the stored Run's is refused, simulating nothing and storing nothing` | MonteCarloResume.fs | 13.6 |
| `REQ-MC-13.6 a resume whose stored inputs no longer match the fingerprint its header recorded is refused, simulating nothing and storing nothing` | MonteCarloResume.fs | 13.6 (F-10) |
| `REQ-MC-13.6 a resume reads nothing from SonOfLeo: SonOfLeo's data changed after the stop leaves the resumed Run identical to the same Run uninterrupted` | MonteCarloResume.fs | 13.6 (F-10) |
| `REQ-MC-13.6 a Run stopped after a set's first unit has stored that set's Projected Split` | MonteCarloResume.fs | 13.6 (F-10) |
| `REQ-MC-13.7 progress on a Run stopped after k units reports k units done and the Run's other units remaining` | MonteCarloResume.fs | 13.7 |
| `REQ-MC-13.7 progress reports the hours left as the remaining units' Lives at the seconds per Life the stored units took` | MonteCarloResume.fs | 13.7 (F-12) |
| `REQ-MC-13.7 progress reports, for each candidate finished under a set and correlation value, its Available and Total Requirements, the bankruptcy and Stress-free shares at them, and every failing grid amount above a passing one` | MonteCarloResume.fs | 13.7 |
| `REQ-MC-13.7 progress reports a finished candidate that does not pass at the ceiling under a correlation value as unreachable` | MonteCarloResume.fs | 13.7 |
| `REQ-MC-13.7 progress reports no Requirement or shares for a candidate none of whose units is stored` | MonteCarloResume.fs | 13.7 (for each finished candidate) |
| `REQ-MC-13.7 progress reports each set's Projected Split once that set's first unit is stored` | MonteCarloResume.fs | 13.7; 13.6 (F-10) |
| `REQ-MC-13.7 every figure progress reports is marked provisional` | MonteCarloResume.fs | 13.7 |
| `REQ-MC-13.7 under one correlation value alone, progress gives as a candidate's Requirement that value's least grid amount at and above which every grid amount passes` | MonteCarloResume.fs | 13.7 (F-12) |
| `REQ-MC-13.7 under one correlation value alone, progress gives a candidate's shares as those of its grid point's Lives, a point decided early counting only the Lives it ran` | MonteCarloResume.fs | 13.7 (F-12) |
| `REQ-MC-13.7 once both correlation values are stored for a candidate, progress gives as its Requirement the larger of the two values' least passing amounts` | MonteCarloResume.fs | 13.7 (F-12); 12.4 |
| `REQ-MC-13.7 once a candidate's measurement is stored, progress gives as its shares the measurement's` | MonteCarloResume.fs | 13.7 (F-12) |
| `REQ-MC-13.7 progress --json writes JSON holding the same units, hours left, figures and provisional marks as the printed progress` | MonteCarloResume.fs | 13.7 |
| `REQ-MC-13.7 progress leaves every row of the results database as it was` | MonteCarloResume.fs | 13.7 it only reads |
| `REQ-MC-13.7 progress read while a Run is running reports the units it has stored so far` | MonteCarloResume.fs | 13.7 read while it runs |
| `REQ-MC-13.7 a Run whose progress is read while it runs ends with stored rows and a report identical to the same Run never read` | MonteCarloResume.fs | 13.7 never changes the Run |

103 names: 73 isolated, 30 integrated.

## Name review (step 7)

**Not independent.** This session had no tool to spawn a separate grader agent, so the grader prompt
(`Skills/TestNameReview/references/grader-prompt.md`) was applied by the test agent to its own names. The skill says
that is the weaker check; an independent pass over this list is still owed before step 9.

Findings, and what was done:

1. *The configured method decides the plan* (two names, AnnualPlanEstimate.fs) — first drafted as "makes each year's
   plan by the projection / estimate": satisfied by a year in which the two methods happen to agree. Now "follows the
   X's plan, not the Y's, in a year where the two differ".
2. *Records / gives a share / names a candidate at configured candidates* (ProjectionLife, Search, PathAndPosition) —
   one-sided ("at the configured months") permits recording at every month. Each now closes "and of no other month".
3. *A candidate month outside 1–12 fails the Run* — two triggers in one name. Split into 0 and 13, and the boundary
   (1 and 12 accepted) named.
4. *Investment income only in months after the plan's first* — two conditions (a January plan, the Retirement Date's
   month's plan). Split into parallel siblings.
5. *Progress for each finished candidate* — one-sided. Added the sibling "reports no Requirement or shares for a
   candidate none of whose units is stored".
6. *Progress only reads / never changes the Run* — "only reads" alone is unfalsifiable. Restated as "leaves every row of
   the results database as it was" and "a Run whose progress is read while it runs ends identical to the same Run never
   read". "Never slows the Run" is not named (see findings for the build lead).
7. *Present-position unit order* — the draft added "and before any unit of another set", which the spec does not say.
   Removed.
8. *Resume identity for several k* — siblings made parallel (stopped after its header / first unit / a middle unit /
   last unit), each "ids and times aside", so a missing k reads as a hole.
9. *The estimate's expected required outflows "are the sum of" the Floor Lines, Loans and Lump Sums* — false as worded,
   since the same outflows also hold healthcare, the carried true-up and the tax instalments. Now "hold".
10. A drafted Search name "with no candidate months configured every month is a candidate" duplicated the
    HouseholdConfiguration default name and the existing REQ-MC-12.1 test; dropped.

Clauses deliberately left unnamed: "Each iteration of the solve is one calculation" (how the estimate computes, not
an outcome a test can see); "it never slows the Run" (no honest test); "results spanning candidates are computed after
the last unit from stored and regenerated values" (internal; held by the resume identity names).

## Findings for the build lead (spec as written)

- **F2-1 Refill and the planned withdrawal.** "The planned withdrawal is solved on the year without them [the refill's
  sale and gains]", yet the tax estimate is part of the outflows the withdrawal funds. If the refill's gains enter the
  tax estimate (and the ACA income the credit is figured on), the withdrawal does change with the refill. The spec does
  not say whether they do. The name "plans the same tax-deferred withdrawal … whether or not the expected path reaches
  its Equity Peak in December" pins the literal reading.
- **F2-2 Two age bands "split by their months".** It is not said whether a band's share is its own months' outflows
  (a Lump Sum falls in one band) or the year's need prorated by the count of months. Named only with level monthly
  outflows, where both readings agree.
- **F2-3 When a Run is complete.** REQ-MC-13.6 says the header is incomplete "until its last unit is stored", and also
  that results spanning candidates are computed after the last unit. Either the header is complete before those results
  exist (a kill then leaves a "complete" Run without them) or the state "stopped after the last unit, before complete"
  that the brief asks to resume from does not exist. Both names are committed in spec words; one of them will not hold.
- **F2-4 Order outside the deciding set's first correlation value.** Coarse to fine is stated "within it" only; the
  order of candidates under the second value, the other sets and the sensitivities is not given. "As soon as both its
  correlation values' units are stored" is named as "immediately after".
- **F2-5 A search range holding no configured month** (say search March–April, candidate months [2]) yields no
  candidate. The spec does not say whether that fails the Run. Not named.
- **F2-6 Resuming an unknown id, or a Run already complete,** is not specified. Not named.
- **F2-7 The integrated placeholders** could not reach their bodies here: `SONOFLEO_TEST_CONNSTR` is not set, so all 30
  fail at the shared fixture. They fail either way; their own failure is unobserved in this session.

## Step 9 and 10 (the annual plan's method and the candidate months)

Read against the Src at 64607eb (AnnualPlan.makeWith's `computeEstimateBase`, `estimate`, `next` and solver;
HouseholdConfig `PlanMethod`, `candidateMonths` and their checks; FiTest.inputsFrom; RetirementLife.policyReference;
ProjectionLife.run; the bridge's `policy.annualPlanMethod` and `test.candidateMonths`). Written: the 41 AnnualPlanEstimate.fs
names, the eleven HouseholdConfiguration.fs ones, the two RetirementLife.fs, four Search.fs, one ProjectionLife.fs, three
PathAndPosition.fs and two FiTestOrchestration.fs ones. The REQ-MC-13.6/13.7/13.8 placeholders (UnitOrder.fs,
MonteCarloResume.fs, the MonteCarloCli.fs stored-policy one) are untouched. Every assertion seen to fail:
f2-seen-to-fail.md.

### Renamed (build lead's ruling F2-1)

- `REQ-MC-9.2 the estimate plans the same tax-deferred withdrawal for a year whether or not the expected path reaches
  its Equity Peak in December, the refill leaving it unchanged` → `REQ-MC-9.2 REQ-MC-9.7 in a marketplace year the ACA
  room the estimate's planned withdrawal is held to is figured on the year without the refill's gains, so a refill
  wanting more than the room left takes only that room and the withdrawal still meets the band's need`. The spec now
  makes the refill's gains income of the year for the tax and the credit, so the withdrawal does move with the refill
  (by the tax on its gains); only the room is figured without them. The room claim is observable only where the refill
  would take more than the room the withdrawal leaves: had the room counted the refill's gains, the first pass's refill
  (made with no withdrawal yet planned) would fill the cap and hold the withdrawal under the need.

### Step-9 maintenance (existing tests the new optional item broke)

- `REQ-MC-3.1 for each required item of the household configuration, a configuration missing it fails the Run ...`
  (HouseholdConfiguration.fs): `policy.annualPlanMethod` is optional (REQ-MC-9.2 *Method*: default `estimate`); added to
  the optional items beside the other defaulted parameters.
- `REQ-MC-9.1 a Retirement Life records the name, version and parameters of the policy it ran under`
  (RetirementLife.fs): the policy now records 7 parameters; the test asserts the method's own,
  `annualPlanMethod.projection` = 1 (the exemplar's method), as well as the count.

### Step-9 concerns (raised; no name softened)

- **F2-C1 Two Futures "with the same state at the plan's start".** The estimate refills only when the expected path's
  index is at its Equity Peak in December, and that peak is the Life's own history (the overlay keeps the Future's past
  index). Two Futures with the same balances but different past returns can so make different estimates where the
  refill would sell from the brokerage. The test reads the Equity Peak as part of the state at the plan's start and
  keeps the refill inside the IRA (exchanges, no gains), so the two estimates agree; if the build lead reads "state" as
  balances only, the name needs a ruling.
- **F2-C2 Draws beyond the brokerage carry no additional tax.** Before 59½ the estimate counts what the brokerage cannot
  meet as a tax-deferred distribution (ordinary income, F-6) but adds nothing to `earlyDistributionBase`, so its tax
  estimate has no 10% additional tax on it, though a Life drawing an IRA before 59½ would owe it (REQ-MC-7.7 additional
  tax). The spec says "counted as a tax-deferred distribution (ordinary income), the least favourable source" and is
  silent on the additional tax; the test (`the part of the estimate's sales beyond the brokerage's balance ...`) keeps
  AGI under every threshold so it does not depend on the answer. Ruling wanted.
- **F2-C3 The RMD top-up counts draws beyond the planned withdrawal.** The spec: "Required minimum distributions not met
  by the planned withdrawal are distributed in December ... as under the projection". The Src's top-up is the RMD less
  the planned withdrawal *and* the draws beyond the brokerage (`topUp = rmds − (plannedWithdrawal + beyond)`), which is
  what the projection's December top-up does (every distribution counts toward the minimum). The test keeps the year's
  need inside the brokerage, so beyond is zero and both readings agree; the spec's wording ("not met by the planned
  withdrawal") reads narrower than the Src. Wording, not a defect, unless the build lead rules otherwise.
- **F2-C4 "A Roth conversion is taken at the plan's start".** Under the estimate nothing observable depends on when the
  conversion is taken (neither account's income is the year's), so the test asserts its full amount in ordinary income
  and its tax only. A first draft put no household cash beside it: the year's tax, with an empty brokerage, was then
  counted as a further tax-deferred distribution (F-6) and the tax came out 2,930.22, not 2,535.05; the test now gives
  household cash to pay the tax.
- **F2-C5 The replayed past moves the plan's price level.** The estimate of a historical replay is made at the set's
  expected inflation from the plan's start, but the Floor's level at the plan's start is the Life's own (the replay's
  inflation lived before it): REQ-MC-9.2 "as the month rules grow it". The test expects 500 × 1.01² × (1 + i)^k; noted
  so the build lead sees the reading taken.
- **F2-C6 Representation of the Projection Life's record.** See F2-S11-1: the record is an array over every month from
  the search start (Requirement.positionAt indexes it by months from its first candidate), so the stand-in Lives of
  the FiTest tests here (Search.monthlyRecord) carry an entry for every month between configured candidates. Those tests
  assert only what the Run gives at configured candidates; they will need their stand-in records reshaped if the Src
  changes the record to configured months only.

### Step 11: tests failing against the Src

- **F2-S11-1 (Src or spec)** `REQ-MC-6.1 REQ-MC-11.1 REQ-MC-12.1 with candidate months configured, a Projection Life
  records its state, available funds, countable wealth and cumulative inflation at the first of each configured
  candidate month and of no other month` (ProjectionLife.fs). Searched 2027-01 to 2027-08 with candidate months [3; 6]:
  the Src's Projection Life records from the search start, 2027-01, at every one of the 8 months (ProjectionLife.run:
  `first = firstCandidate ctx` is the search start, and `record` is called every month; `candidates = monthsFrom first
  last + 1`). Failure: "the first record is at 2027-03; got 2027-01"; with that assertion passed, "Expected: 2 / Actual:
  8" records. The spec: REQ-MC-6.1 and 11.1 record "at the first of each candidate month", and REQ-MC-12.1 "every rule
  that speaks of the candidates speaks of these" (the configured ones). The stored Projection Lives
  (MonteCarloResultsConverters: `availableToday = deflated record.availableFunds ...`) so carry figures for months that
  are not candidates. Left failing. Either the Src records configured months only (and Requirement.positionAt,
  ProjectionRecord and the store follow), or the spec allows the record to hold every month of the range.

### Build lead's step-9 ruling on F2-S11-1 (renamed)

`REQ-MC-6.1 REQ-MC-11.1 REQ-MC-12.1 with candidate months configured, a Projection Life records its state, available funds, countable wealth and cumulative inflation at the first of each configured candidate month and of no other month` is now `... at the first of each configured candidate month`. Whether the record also holds the months between is storage, not a requirement. Rewritten by the build lead: March 503,000 and June 506,000 at their own indices; seen to fail with June perturbed to 506,001 ("Expected: 506001, Actual: 506000").

## Step 9 and 10 (save as you go, resume, progress and the units' order: REQ-MC-13.6–13.8)

Read against the Src at 8b00441 (UnitOrder.fs; FiTest's `unitsOf`, `runUnits`, `runAtStatedLivesInOrder` and the unit
journal; MonteCarloRoutes' `runPreparedStoppingAfter`, `resumeWith`, `progress` and `inputsFingerprint`; RunUnit.fs and
migration 202612191300; the progress converter). Written: the nine UnitOrder.fs names, the 29 MonteCarloResume.fs names
and the MonteCarloCli.fs stored-policy name, and the build lead's ruling on the existing MonteCarloCli.fs policy test
(`annualPlanMethod.projection` = 1 added to its expected parameters, nothing else changed). Every assertion seen to fail:
f2-seen-to-fail.md. No name was renamed, added or dropped.

### How the tests reach the behaviour

- *UnitOrder.fs* reads the order from the Run's own list (`FiTest.unitsOf`), each unit described by kind, set (kind,
  rules set, Assumption Set, variant), correlation value and candidate, on the stand-in Run's inputs; every expected order
  is written out by hand. The order-independence test runs the stand-in Run with every phase (`everyPhase`, as in
  FiTestOrchestration.fs) through `runAtStatedLivesInOrder` in order and with `List.rev`, and checks first that the
  reversed Run really ran in another order (its first Retirement Life is parameter uncertainty's, not the deciding set's).
- *MonteCarloResume.fs* makes every Run in process through the Run's routes, on Run A's configuration (MonteCarloCli.fs)
  with no alternate rules set and two candidates, the first the month after the as-of month (so present-position units
  run): 27 units. The real Life runner is wrapped to record every Retirement Life asked for. A Run is interrupted only by
  `runPreparedStoppingAfter`; the fingerprint and code-version refusals change one header column with plain SQL on the
  results test database. "Ids and times aside" masks the Run's id (and every row id derived from it), the start and
  completion instants, the report's id and instants, and `run_unit.seconds`; `run_unit`'s name, ordinal, Lives, replay
  verdict and counts are compared. Shared Runs (made once, deleted by the class's cleanup): the uninterrupted Run (its
  header's status read after each unit from its log), Runs stopped after 1, 6 and 27 units, a Run stopped after 1 unit
  and resumed, a Run whose progress is read after every unit and by a second thread throughout, and two Runs on a runner
  that makes chosen Lives bankrupt (the second correlation value's $10,000 Available Lives, stopped after 4 units; the
  first value's $20,000 Available Lives, the ceiling, stopped after 1) to give a candidate two different least passing
  amounts and a failing amount above a passing one. "Every row of the results database" is a digest of every row of
  every table of the `montecarlo` schema (test collections do not run in parallel here).
- *MonteCarloCli.fs*, the stored-policy name: Run A's inputs with `policy.annualPlanMethod` removed, stopped once the
  header is stored (the header is where the policy is recorded and nothing later rewrites it).

### Step-10 notes (no name softened)

- **F2-T1 "Complete once its last unit is stored."** The Src marks the Run Completed in its own results operation after
  the last unit is stored, so for a moment (the state the brief's k = last stop leaves) a Run with every unit stored reads
  Running; the F2-3 ruling says "the header records the Run complete when it is stored". The test asserts Running after
  every unit before the last and Completed once the Run returns; it does not assert the status in that moment.
- **F2-T2 Lives asked for twice.** A Run asks for some Retirement Lives twice in one execution (a scan's Lives at the
  amount its measurement then measures are the same requests), so "none of the k again" is checked as counts: the
  stop's and the resume's Lives together equal the uninterrupted Run's, request for request and as many times each.

### Step 11: tests failing against the Src

- **F2-S11-2 (Src)** `REQ-MC-13.6 a Run stopped after its first unit is stored, resumed by its id, ends with stored rows
  and a report identical to the same Run uninterrupted, ids and times aside` and `... stopped after a unit in the middle
  of its order ...`. Every results row, the header and the report are identical; the `run_unit` rows are not. The first
  unit the resume runs in a residency group whose first unit was stored before the stop records the group's regenerated
  Projection Lives among its own: after a stop at 1, unit 2 (`candidate|MainSearch|2027.1|Vanguard|Baseline|c0|...`)
  records 6,706 Lives where the uninterrupted Run's records 2,706 (the 4,000 are 2 correlation values × 2 Future sets ×
  1,000 Projection Lives; FiTest.runUnitsWith, `stateOf` returns the projection Lives the first time a group is needed in
  this execution and `unitLives = projectionLives + lives`). Failure: "Assert.Equal() Failure: Collections differ"
  (MonteCarloResume.fs `assertIdentical`, the unit rows). The spec: "its stored results ... are identical to those of
  the same Run uninterrupted", and the brief masks only `run_unit.seconds`. Suggested fix: count a group's Projection
  Lives only with the unit that stores them (the group's first unit stored), not again with the first unit a resume runs;
  or the build lead rules that `run_unit.lives` is bookkeeping, not a result, and the tests mask it.
- **F2-S11-3 (spec or Src)** `REQ-MC-13.7 progress reports the hours left as the remaining units' Lives at the seconds
  per Life the stored units took`. Seconds per Life is right (the stored units' seconds over their Lives). The hours left
  are not the remaining units' Lives at that rate: on the Run stopped after 6 units, the 21 remaining units' 71,348
  Lives (as the same Run uninterrupted stored them) at the stored rate give 0.0066189 hours; progress says 0.0076113
  (the figures move with the machine's speed from Run to Run; the ratio, about 0.87, does not). The Src takes each
  remaining unit's Lives as the mean of the stored units of its kind (candidate, measurement, present, last), the first
  candidate unit's 4,000 Projection Lives included. Failure: "Assert.InRange() Failure: Value not in range / Range:
  (0.0066189219048247341 - 0.0066189219180625772) / Actual: 0.0076113241812713808". A remaining unit's Lives cannot
  be known before it runs (a scan stops early), so the spec as written cannot be met exactly by any implementation; the
  spec should say how the remaining Lives are estimated (the Src's kind mean is one way, but then counting Projection
  Lives into a candidate unit's mean inflates it) and the test will assert that.
- **F2-S11-4 (Src)** `REQ-MC-13.7 progress reports each set's Projected Split once that set's first unit is stored`.
  After the deciding set's first unit, the set's Projected Split is stored for both candidates, but progress reports it
  only inside a finished candidate's entry, so the second candidate's split (no unit of that candidate stored yet) is not
  reported. Failure: "Assert.Equal() Failure: Values differ / Expected: Some((12491.57031184436, 8553.259926127674)) /
  Actual: null". REQ-MC-13.7 lists "and the Projected Split" beside the per-candidate figures, not as one of them.
  Suggested fix: print and write the set's Projected Split at every candidate once stored (the `Progress.splits` the
  converter already reads), apart from the finished candidates.
