# Monte Carlo — Layer 2 design, version 1 (the financial independence test)

**Status:** revised for the build, 2026-12-18, on branch `montecarlo-build`. The first version
(1c915ff) was reviewed in `arch-review-design.md` (5fae191); the build lead ruled on both in
`design-rulings.md` (392633a). This version carries every ruling and every accepted finding;
§15 lists how each review finding was settled. The build plan is `build-plan.md`; the spec edits
are logged in `spec-edits.md`; the least-favourable readings built are listed in `flags.md`.

**Authority:** `Specs/Behavioral/MonteCarlo.md` (the spec) wins over this file wherever they
differ. This file decides only what the spec leaves to Layer 2 (§3 configuration format, §13
results schema, §14 report format) and how the build computes what the spec defines. Where the
spec is unclear, §1 says how this design reads it and why. Nothing here changes a threshold, a
policy rule, a tax treatment or the definition of bankruptcy, stress or passing. Where the spec
seems wrong on law or finance, the build takes the reading least favourable to retiring early,
builds it and flags it (class (c), `flags.md`), without stopping. The approved computability
clarifications (class (b)) are written into the spec (`spec-edits.md`).

**Words.** Spec terms (Life, Future, Projection Life, Retirement Life, Candidate, Available
funds, Requirement, …) are used as the spec defines them. *REQ-MC-x.y* cites the spec. A
**scope** is one (search kind of the Run, rules set, Assumption Set, correlation value): the main
test has eight (four sets × two correlations); the sensitivities add more (§11). A **task** is one
(scope, candidate, search) search of the grid. A **residency group** is one (search kind, rules set,
Assumption Set) with both correlation values: the unit whose Futures and Projection Lives
are held in memory together (§6).

Contents:
1. Interpretation notes
2. Project layout
3. Simulation core and numeric types
4. Future generators
5. Random numbers and distributions
6. Parallelism and determinism
7. Rules data, Assumption Sets and market history as files
8. Household configuration, the exemplar, and the Start State for tests
9. Results database
10. The report
11. The FI test orchestration
12. Run-time estimate
13. Model version and code version
14. Testable seams, by spec area
15. Review disposition

---

## 1. Interpretation notes

Each note gives the point, the class, and the resolution. Classes:

- **(a)** resolved from the spec's own text;
- **(b)** a computability decision the build makes; the clarification, where one was approved, is
  now in the spec (`spec-edits.md`);
- **(c)** tax law, benefit or finance in the spec looks wrong, or the spec leaves a tax or benefit
  treatment open; the build takes the reading least favourable to retiring early, builds it and
  flags it in the report (`flags.md`). A class (c) point never stops the build.

### 1.1 The search and its cost

**I-1. The search bisects the grid. (a)** (Sixth build; replaces the walk over every amount.) The
search tests the ceiling, halves by grid index between the greatest known failure and the least
known pass, then confirms the least pass on the configured number of amounts above it; a failing
confirmation resumes it above the failure (REQ-MC-12.4, *The search*). Only tested amounts exist in
the results. "Failing above a passing one" means above *any* lower tested amount that passed. A
point may be decided before all N Lives are simulated when the counts already fix the answer
(§11.4); that saves time without changing any answer. The listing is made per correlation value. The two
values' searches then agree (seventh build, §11.3), so every reachable Requirement has passed under both.

**I-2. The Requirement's shares are measured on fully simulated points. (a)** A point decided
early has no complete shares. At each Requirement the validation set (both correlations) and the
test set (both correlations) are simulated in full (REQ-MC-12.6: shares, standard errors, median
Years Short).

**I-3. One grid for both searches. (a)** REQ-MC-3.22 gives one step and one ceiling. The Available
search therefore ran to the same ceiling as the Total search, which was most of the run time
spent above its answer (§12). (The fourth build gave the Available search its own ceiling.) The step and ceiling are configuration; the run time is governed by
choosing them (E-1 as ruled, §1.5), not by a per-search ceiling.

**I-3a. The ceiling is always a grid point. (a)** REQ-MC-12.4's grid runs "from zero to the
configured ceiling" and judges reachability "at the ceiling", so the ceiling is tested even when
it is not a multiple of the step: the grid is 0, step, 2 × step, … below the ceiling, then the
ceiling itself (AR-19).

**I-4. When the Projected Split's locked funds are zero, one search is run. (a)** REQ-MC-12.4
says the two Requirements are then equal. When the Split's available *and* locked funds are both
zero the Total search's proportion is undefined. **(b)** It is taken as all available, so the two
searches again coincide. Clarification (in REQ-MC-12.4): *"When the Projected Split is zero, the
Total Requirement's tested pairs are wholly available."*

**I-5. Integer thresholds. (b)** A share passes when bankrupt count ≤ ⌊maxFailure × N⌋ and
stress-free count ≥ ⌈minStressFree × N⌉, computed in `decimal` from the configured values so that
no floating-point rounding moves a threshold by one Life. This is the spec's inequality stated in
counts. No clarification needed; recorded so the test writer knows.

### 1.2 Lives, state and the plan

**I-6. Projection Life state per candidate (memory). (b)** A Projection Life records, at the first
of each candidate month (before that month's step 1), a fixed-layout snapshot (§3.4): every holding
slot's value, cost basis and lot fractions, household cash, each Roth account's contribution
basis, HSA unreimbursed total, outstanding grants, the working-life accumulators of the year so far
(wages, deferrals, bonus and vesting proceeds, the spending allowance used, prior-year wages, any
annual employer contribution owed) and the earnings record to date. Index, inflation and Equity Peak
are properties of the Future and are not copied (I-13). About 4.5 KB a snapshot; 84 candidates ×
1,000 Lives ≈ 380 MB per (scope, Future set). One residency group (§6) holds both correlations'
validation and test snapshots, ≈ 1.5 GB, plus its Futures and Future-derived tables (≈ 0.4 GB);
a group with its own alternate-rules Projection Lives resident beside it adds ≈ 1.5 GB more. Peak
memory is therefore about 2–3.5 GB, well inside the desktop's 23 GB (AR-4). No clarification;
REQ-MC-6.1 is met.

**I-7. Partly available accounts (Roth IRA basis and earnings). (a)** REQ-MC-6.2 settles it: a Roth
IRA's contribution basis (capped at its balance) is available and the rest locked. Rescaling
multiplies the basis part by the available factor and the rest by the locked factor; every Roth IRA
holding is then multiplied by the account's new-to-old balance ratio, so the mix is kept, and the
new basis is min(scaled basis, new balance). "Available funds are counted after any rollover the
policy makes at the Retirement Date" (§1): under the baseline policy the Roth employer plan's basis
is counted as Roth IRA contribution basis (available) and its earnings as locked, both before and
after the rollover. Each tax-deferred account is available when its owner is 59½ on the Retirement
Date, or by the rule of 55 for the named last employer plan. The HSA is neither (not countable).
Grants outstanding are not funds; they are forfeited at the Retirement Date (REQ-MC-3.9: the
primary Person does not work in the Retirement Date's month).

**I-8. The annual plan's projection: bankruptcy, RMDs, the HSA. (b)** The projection runs the
Life's own month rules (§3.6) on a scratch copy of the state, with deterministic returns:
- an outflow the projection cannot fund is left unfunded and the projection continues; it is never
  bankruptcy, which is judged only in the Life's real months;
- required minimum distributions are part of the plan: the planned tax-deferred withdrawal is at
  least the year's remaining minimums, and the projection's December performs the RMD top-up;
- from the account holder's 65th birthday the HSA pays qualified medical costs in the projection
  exactly as in the Life;
- the projection's December performs the bucket refill when the deterministic index, continued
  from the Life's index, is at the Life's Equity Peak in December; the refill's brokerage gains then
  enter the year's projected income;
- the carried amount from last December (REQ-MC-7.9) is a January outflow in the projection.
Clarification (in REQ-MC-9.2): *"The plan's projection never makes a Life bankrupt: an outflow it
cannot fund is left unfunded, and the projection continues."*

**I-9. Solving the plan, and the 100-iteration failure. (b)** The unknowns are the planned
tax-deferred withdrawal W, the tax estimate T and the expected credit X. Iteration starts at
W = T = X = 0 and repeats (W, T, X) ← F(W, T, X) (one projection per iteration, §3.7) until each
changes by less than $1; the last computed values are the plan. Starting from zero makes T and W
rise and X fall monotonically in the ordinary case, so the ACA cliff cannot make the iteration
alternate between two fixed points: from X = 0 it reaches the fixed point with the smaller credit
first, which is also the reading least favourable to retiring early (listed in `flags.md`). That
claim is argued, not proved, so `AnnualPlan.make` is tested at an ACA-cliff configuration (a year
whose income sits just under the cutoff) for convergence and for the smaller-credit fixed point
(AR-15). A plan that has not converged after 100 iterations does not fail the Run (REQ-MC-9.2 as
edited 2026-12-19, `spec-edits.md` CV-1; before, it failed the Run and discarded the overnight Run):
it is unsettled, and takes, among its last 20 iterations, the one with the smallest expected credit,
then the largest tax estimate, then the largest planned withdrawal (least favourable to retiring
early, `flags.md`). `AnnualPlan.make` returns the plan with whether it settled; the Life counts its
plans and its unsettled ones in its outcome, and the Run sums them by Assumption Set
(`FiTestResult.unsettledPlans`) and writes them to its log and output (not stored). Clarification (in REQ-MC-9.2): *"The
plan's iteration starts from no withdrawal, no tax and no credit."*
Damping (2026-12-18, slice 9 fixer ruling CR-7). `AnnualPlan.solvePaced` owns the limit and the $1
test; the step is a parameter (`AnnualPlan.solve` is the same rule with no damping, which the tests
drive with scripted steps). The plan's own iteration may start a pass from a damped withdrawal:
after two plain passes, where the steps shrink by a steady ratio it extrapolates the rest (Aitken),
and where they alternate without shrinking it starts from the midpoint of the last two. Damping only
chooses where the next pass starts, as a way to reach the same fixed point sooner: a plan is
accepted only on a pass whose undamped step changes none of W, T and X by $1 or more, so every
accepted plan is a fixed point of F. After 64 passes a pass starts halfway between the last start and
its step in W and T; after 80, in every value the plan carries into the next projection (W, T, the
bracket fill, the caps and the income still planned), by the secant (Barzilai-Borwein) factor of
the last two passes (`speed-pass.md` §7, §8). Where the cap holds W back, X is the credit on the year the next pass
projects: at the cap, or beyond it where outflows the cap cannot hold back take the year past it, so
from X = 0 a year straddling the credit's cliff settles on no credit (tested).

**I-10. How the planned withdrawal is set in each band. (b)** In months of the 59½–65 band the
planned withdrawal is what the outflows of those months still need after household cash and income,
up to the ACA room for the year. In months of the 65-and-over band it is the bracket-fill amount
(the tax-deferred income at which the year's ordinary taxable income, with taxable Social Security
responding, reaches the top of the configured bracket), even beyond the outflows, capped by the ACA
room in a year either Person is on the marketplace; it is zero beyond RMDs when the year's ordinary
taxable income without it already exceeds the cap (REQ-MC-9.6). A year that holds months of both
bands plans max(need of its 59½–65 months, bracket fill), capped by the ACA room. The planned amount
is never below the year's remaining RMDs. Before 59½ nothing is planned. Clarification (in
REQ-MC-9.2): *"In a year that holds months of both bands, the planned withdrawal is the larger of
the 59½–65 months' need and the bracket fill, within the ACA room."*

**I-11. Ages within a month. (b)** A Person is a given age in a month when they are that age on the
month's first day (59½ is attained six months after the 59th birthday, to the day). So the 59½ and
65 bands, the rule of 55's year aside, start in the first month that begins on or after the date.
Exceptions follow the rules data where it states its own rule: Social Security's first benefit
month (rules data §8.5), the contribution-limit age (reached by December 31), the RMD year. The
marketplace age-curve ratio uses the age on the month's first day (re-rated monthly), which is
higher than practice's once-a-year rating and so less favourable (listed in `flags.md`).
Clarification (in REQ-MC-6.5): *"A Person's age in a month is their age on its first day, except
where the rules data says otherwise."*

**I-12. The as-of month and the as-of year's wages. (a)/(c)** The Projection Life's first step is
the as-of date's month, simulated whole (REQ-MC-6.1 "from the as-of date's month"): its growth and
contributions are applied in full. **(c)** The working-life accumulators for the as-of year start
as if base salary had been paid at the configured level (on its effective date and raise) from
January 1 of that year, and the bonus counted if its configured month precedes the as-of month.
They feed REQ-MC-7.10's wages (tax, ACA and Medicare income in a Retirement Date year that is the
as-of year), the deferral limit and the Roth catch-up wage test. This counts income the model
cannot see, which is the least favourable reading (a mid-year retirement keeps its wages, which
can cost the year's credit). It sets tax and ACA income, so it is class (c) and flagged (AR-8).
Clarification (in REQ-MC-7.10): *"For the as-of year, wages before the as-of date are taken at
the configured salary and bonus."*

### 1.3 Futures, replays, Social Security

**I-13. Equity Peak across Projection and Retirement Lives. (a)** The stock total-return index is a
property of the Future: it starts at 1 at the as-of month's start, the Peak includes that 1, and a
Retirement Life on Future n lives the same Future from its candidate, so its index history is the
Projection Life's by construction. "At its Equity Peak" means the month's index (after step 1)
equals the running maximum. In a historical replay the index continues from the starting Projection
Life's index at the candidate, multiplied by history's returns, and the Peak continues from that
Life's Peak.

**I-14. Student-t with non-integer degrees of freedom. (a)/(b)** The chi-square variate W with ν
degrees of freedom is 2 × Gamma(ν/2, 1), which needs no integer ν (§5.4). The scaling
√((ν − 2)/W) makes the variance equal the normal draw's only for ν > 2. **(b)** A configuration with
ν ≤ 2 fails the Run before any Life is simulated, naming the item. Clarification (in REQ-MC-3.22,
where the degrees of freedom are listed as configuration, since REQ-MC-5.7 is waived): *"it must
exceed 2"*.

**I-15. Seeds and the three Future sets. (a)** REQ-MC-5.4 makes the seed a function of the Future
set and n alone. So the Assumption Set, the correlation value and the switches do not enter the
seed: every scope uses the same random draws for the same (set, n), and its own parameters turn them
into its own Futures (REQ-MC-12.2's "own Futures"). This is common random numbers: differences
between Assumption Sets and correlations are not blurred by different luck. Each Future draws from
three independent streams (monthly shocks, chi-square, parameter draws), so switching fat tails or
parameter uncertainty on leaves the monthly normal draws unchanged. Disjointness: §5.6. The training
set is reserved and unused in version 1 (the search uses validation, measurement uses test).

**I-16. The replay window. (a)** Ruled from the spec's text (AR-3). REQ-MC-12.7 names a "configured
minimum window" and then judges "within the window" and "at the window's end": the window is that
configured span, starting at the candidate. A start month qualifies, per candidate, when history
from it holds at least that candidate's window's months, the window cut short at the Horizon
(2026-12-18, slice 11 ruling). The replay Life lives past the window for as many months as
history holds or until the Horizon (for the records: bankrupt month, Years Short), but passes or
fails on the window alone: not bankrupt in any month of it, and its Funded Ratio at the end of its
last month at least K. If the window would run past the Horizon, it ends at the Horizon (the last
month the Life lives, I-22). This is the literal reading and the stricter one: the Funded Ratio leg
is a real test, never vacuous. During a scan a replay's pass or fail is known at the window's end,
and the replay Life stops there; at the Requirement amounts and in the present-position test it
lives on for the records. Clarification (in REQ-MC-12.7): *"The window is the configured minimum
window, from the candidate; it ends at the Horizon if that comes first. The Life lives on past it
for the records, but passes or fails on the window."*

**I-17. Replays do not depend on the correlation value. (a)** A replay's Future is history, its
starting Life is the first correlation's validation median Life, its plan and Funded Ratio use the
Assumption Set's expected values. So a replay's result for (residency group, candidate, tested
pair) is the same under both correlation values. It is computed once at an amount both
correlation values' searches test: the second takes the first's verdict (§11.2 step 4).

**I-18. Earnings record years before the as-of year. (a)/(b)** The configured record is the
primary Person's taxed earnings for years before the as-of year (a year absent from it is a zero, as
in the AIME's 35 years). Years from the as-of year to the year before the Retirement Date's are at
the configured future-earnings level, the Retirement Date's year at REQ-MC-7.10's wages capped at
the wage base. **(b)** A configured entry for the as-of year or later is an item the simulator does
not recognise (REQ-MC-3.1) and fails the Run naming it, rather than being silently overridden. The
spouse's record is used as configured, whatever its years. Clarification (in REQ-MC-3.19): *"The
primary Person's configured earnings record ends with the year before the as-of year."*

**I-19. The future-earnings level. (b)** "The configured level (default: the wage base each year)"
is either `WageBase` or an amount in today's dollars grown by the Life's wage index, capped at each
year's wage base. Clarification (in REQ-MC-3.19): *"The configured level is the wage base, or an
amount in today's dollars indexed by the wage index and capped at the wage base."*

### 1.4 Other readings

**I-20. Ranking Lives "by countable wealth". (b)** Percentile Lives (Projected Split, replays,
REQ-MC-12.13) rank by countable wealth in today's dollars, each Life deflated by its own cumulative
inflation, because every amount the ranking feeds is in today's dollars. Clarification (in §1,
Percentile Life): *"Lives are ranked by countable wealth in today's dollars."*

**I-21. The Funded Ratio's healthcare and its timing. (b) and (c)** **(c), as ruled (AR-7):** the
spec's literal words are built. Each Person's healthcare flow starts at that Person's healthcare in
the month as the Life charges it — marketplace premium at full price (no credit) before 65,
Medicare Part B and D base premiums (no income-related surcharge) and supplemental coverage from
65, plus out-of-pocket — and from the next month on only grows, at expected inflation plus the
medical trend. There is no age curve and no switch to Medicare inside the present value: a Person
on the marketplace this month is valued as on the marketplace to the Horizon. That is what §1 says
and the less favourable reading (a marketplace premium carried for life costs more than Medicare);
it is flagged as a question for Dan (`flags.md`). **(b)** The ratio is measured at each month's
end (after December's settlement), on the flows from the next month to the Horizon, and the
nominal discount rate becomes monthly as (1 + d)^(1/12) − 1. Clarification (in §1, Funded Ratio):
*"The ratio is measured at each month's end, on the flows of the months after it; the nominal rate
is applied monthly as (1 + rate)^(1/12) − 1."*

**I-22. Which months a Life lives. (b)** A Life simulates every month whose first day is before
the Horizon date. Years Short = (number of those months from the bankrupt month to the last,
inclusive) ÷ 12, rounded half up to one decimal. Clarification (in §1, Horizon): *"A Life's last
month is the last that begins before the Horizon birthday."* (The design's first wording, "the month
in which the Horizon birthday falls", was wrong for a birthday on the first of a month.)

**I-23. Withdrawals when the order is exhausted (REQ-MC-9.8). (b)** The spec does not order the
sources 9.8 reaches. The build uses: the band's own order with its caps lifted, then the other
tax-deferred accounts available by their owner's age in REQ-MC-9.13's order, then Roth money
withdrawable without additional tax (Roth IRA basis, then conversions past five years, then
earnings when the owner is 59½). Clarification (in REQ-MC-9.8): *"When the order is exhausted,
sources are drawn in the band's order with caps lifted, then other permitted tax-deferred accounts
in REQ-MC-9.13 order, then Roth."*

**I-24. New money's Securities. (b)** A target mix is by asset class. In the brokerage, new money of
a class buys one synthetic holding per class ("new stocks", "new bonds", "new cash"), with its own
cost basis and lots, so average cost and least-gain selection stay per holding. Bracket-fill and RMD
excess reinvested in the brokerage buy stocks (the brokerage holds stocks, REQ-MC-10.2). In other
accounts each asset class is one position (their holdings of a class are interchangeable: same
return, no basis). Clarification (in REQ-MC-3.11): *"New money in the brokerage buys a holding per
asset class."*

**I-25. Bucket arrangement mechanics (REQ-MC-10.1–10.4). (b)** Pinned algorithm in §3.8: household
cash and the brokerage's own bonds and cash count first; Roth bonds and cash are exchanged to
stocks; the remainder of each target is placed by exchange in the rule-of-55 plan, then other
tax-deferred accounts in REQ-MC-9.13 order; what they cannot hold is bought in the brokerage by
selling stocks least-gain first, within the ACA room. A refill only raises cash and bonds to their
targets. No spec edit: the design offered the algorithm only if Hobson wanted it in the spec, and
REQ-MC-10.2, 10.3 and 2.9 already fix every choice it makes but the order among the other
tax-deferred accounts, which is REQ-MC-9.13's wherever the order draws on them.

**I-26. Start State reads are separate route calls. (b)** Each existing read route opens its own
context, so the Start State is read in about six calls, not one transaction. The Run is meant to
start after the weekly books are updated, and the Start State is stored whole (REQ-MC-2.2), so a
Run is explained by what it read. No change is proposed.

**I-27. An active Investment Account with no snapshot on or before the as-of date. (b)**
`Holding FetchAsOf` omits it. The Run route also reads `InvestmentAccount List`; such an account
contributes nothing and the report names it among the values the Start State lacked (REQ-MC-14.8).
Counting it at zero is the less favourable side (listed in `flags.md`). Clarification (in
REQ-MC-2.1): *"An active Investment Account with no snapshot on or before the date is counted at
zero, and the report names it."*

**I-28. The rental Property named by the configuration. (b)** It must be in the Start State with
use Rental and owned on the as-of date; otherwise the configuration item fails the Run naming it
(REQ-MC-3.1's spirit: an item that names nothing). Same for a Loan's ledger liability code and each
named cash account.

**I-29. RMDs before the Retirement Date. (b)** RMDs are taken only after the Retirement Date
(REQ-MC-7.1 step 6). A spouse reaching RMD age while the primary Person still works is not modelled
(working life). Clarification (in REQ-MC-9.9): *"RMDs begin at the Retirement Date."*

**I-30. Other Social Security income before the Retirement Date. (a)** A spouse's benefit claimed
while the primary Person works is working life's and is not modelled (REQ-MC-3.4).

**I-31. Capital loss carryforward's character. (c)** The configured carryforward is one figure
(REQ-MC-3.21). It is taken as wholly long-term, which offsets lower-taxed gains first — the less
favourable reading. A tax-treatment choice, so class (c) and flagged (AR-8); no configuration
change.

**I-32. Per-Life records. (b)** REQ-MC-11.1's records are what the Life function returns (a pure
value, tested directly). The Run persists them for the Lives the report and re-running need (§9.3),
and aggregates for the rest: a Run simulates several hundred million Retirement Lives, and storing
each one's yearly figures would be terabytes. Clarification (in REQ-MC-11.1): *"The results
database keeps each Life's record where the report uses it, and aggregates elsewhere."*

**I-33. Sensitivities' Projection Lives. (b)** Scheduled Social Security and the spouse's income
change nothing before the Retirement Date, so they reuse the deciding set's Futures, Projection Lives
and Projected Split. An alternate rules set changes working-life rules (limits, wage base), so it
gets its own Projection Lives and Projected Split, like parameter uncertainty (REQ-MC-12.12).
Clarification (in REQ-MC-12.12): *"The alternate-rules sensitivity has its own Projection Lives and
Projected Split."*

**I-34. Roth earnings and the five-year rule. (c)** Rules data §5 makes a Roth distribution
qualified only five years after the first Roth contribution, but the configuration (§3) carries no
such year. The build takes the least favourable reading: Roth earnings are never qualified; they are
ordinary income when withdrawn, and carry additional tax before 59½. Under the baseline Roth comes
last, so this rarely binds. Flagged (E-3), and written into REQ-MC-9.11 (2026-12-18,
`spec-edits.md` 21, per the ruling on plan review PR-6).

**I-35. The spousal benefit. (c)** Rules data §8.5 and REQ-MC-7.2 (before its 2026-12-18 edit) say
a dually entitled Person receives "the larger of own and spousal". Law (42 USC 402(b), (k)) pays own benefit plus the
reduced excess of half the worker's PIA over the Person's own PIA, each reduced for its own start
month; the two differ in both directions depending on claiming ages. The build computes both and
pays the smaller. This departed from the spec's words (AR-2 was right about that); per the ruling on
plan review PR-6, REQ-MC-7.2 now states it (2026-12-18, `spec-edits.md` 20), and it stays flagged
(E-4).

**I-36. Net investment income. (a)** Computed as law defines it: interest, dividends, net capital
gains (after the loss limit, not below zero) and the rental's net income when positive; tax-deferred
and Roth distributions are not investment income.

### 1.5 The first version's escalation candidates, as ruled

None of these stops the build.

- **E-1. Run time — not an escalation yet; configuration.** The grid's step and ceiling, the search
  range and N are configuration (REQ-MC-3.22). The build implements every exact speedup (§11.4),
  the `estimate` command, and a **warning, not a refusal,** before `run` when the estimate exceeds
  10 hours (§12.4). The end-to-end slice measures the real per-Life cost; only if a full Run at a
  reasonable configuration (ceiling about 1.5× the expected Requirement, $25,000 step, N = 1,000)
  still cannot finish in 10 hours does it become an escalation in the build report. Also settles
  AR-1.
- **E-2. One non-converging plan fails the Run — a risk, not an escalation.** It is what REQ-MC-9.2
  says. Mitigated by I-9's start; the failing Life is named deterministically (§6).
- **E-3. Roth five-year clock — least-favourable reading, flagged.** I-34 is built as written.
- **E-4. Spousal benefit — least-favourable reading, flagged.** I-35 is built: compute the rules
  data's "larger of own and spousal" and law's own-plus-reduced-excess, pay the smaller. Settles
  AR-2.
- **E-5. Social Security earnings in the Retirement Date's year exclude pre-tax deferrals — flagged.**
  REQ-MC-3.19 takes them from REQ-MC-7.10's wages, which are after pre-tax deferrals; FICA wages
  include them. The build follows the spec, which understates one year's earnings (less
  favourable).

---

## 2. Project layout

The layering is App ← Business ← Ui ("Dependencies Build From the Base Up"). The simulator is a new
business concept that uses no other concept's types; it sits after classification in "Domains Build
Upward". **Hobson to add "retirement simulation" to that principle in the archimate model.**

### 2.1 Projects

| Project | Tier | References | Holds |
|---|---|---|---|
| `Src/Business.FinancialServices.MonteCarlo` | Business | `App.Utility` only | The pure simulation core: its foundations first — `MonteCarloError` (a DU implementing `IAppError`, no wildcard `ToMessage`, AR-15), units and `Month`, the shared contracts between slices (`Future`, `RulesYear`, `ProjectionRecord`, `RetirementOutcome`, `LifeRequest`, §3.10a) and `ModelVersion` — then rules projection, generators, tax/benefit/healthcare functions, the Life, the FI test orchestration. No database, no I/O, no SonOfLeo domain types, no clock. The canonical data files (§7) as embedded resources, exposed as raw text. |
| `Src/Business.FinancialServices.MonteCarloResults` | Business | the core, `App.Utility`, `App.DataAccessLayer` | The results store: one entity module per results table (`persist`, `persistBatch`, `fetchByRunId`, …), its error DU as the container's foundation, and the report read. Every function takes a `ResultsContext` (a `ResultsTransaction` and the operation's instant), never `App.Session.Context`, so no call can resolve SonOfLeo's data source (AR-9). |
| `Src/Ui.InterfaceBridge` (additions) | Ui | adds direct `ProjectReference`s to the core and the results store, in base-first order: `App.Utility`, `App.DataAccessLayer`, `App.Session`, `Business.FinancialServices.MonteCarlo`, `Business.FinancialServices.MonteCarloResults`, `Business.CrossDomainOrchestration` (AR-16) | Contracts and converters, split by concern so that parallel build slices do not edit one file: `InterfaceContracts/MonteCarloDataContracts.fs` and `BoundaryConverters/MonteCarloDataConverters.fs` (rules data, Assumption Sets, market history → core types); `InterfaceContracts/MonteCarloHouseholdContracts.fs` and `BoundaryConverters/MonteCarloHouseholdConverters.fs` (configuration contract → core configuration with REQ-MC-3.1 strictness); `BoundaryConverters/MonteCarloStartStateConverters.fs` (route returns → Start State); `BoundaryConverters/MonteCarloResultsConverters.fs` (core results → results-store rows) — together called `MonteCarloConverters` below; `ReportWriters/MonteCarloReportWriter.fs` (and `MonteCarloProgressWriter.fs`, the progress view's text and JSON), `Routes/MonteCarloStartStateRead.fs` (calls the existing read route handlers in process, §2.3) and `Routes/MonteCarloRoutes.fs` — the Run flow: `run`, `rerun`, `resume`, `progress`, `report`, `validate`, `estimate` (read → validate → simulate → persist → report), calling the core and the results store (AR-10). Each file placed after the classification files in its layer. |
| `Src/Ui.MonteCarloCli` | Ui (interface) | `Ui.InterfaceBridge` only | `MonteCarloCliError.fs` and `Program.fs`: a thin dispatcher like `Ui.OperatorCli`. It parses arguments (`--household`, `--as-of`, `--report-dir`, `--alternate-rules`, `--threads`) and calls the matching `MonteCarloRoutes` function. No business flow. |

Why two Business projects: the project boundary makes the core's purity a compile-time fact (it
cannot see the data access layer), which is what lets every REQ area be tested as a pure function.

### 2.2 Additive changes outside the new projects (approved by the build lead)

All four are additive and change no existing behaviour, schema or data (`design-rulings.md`).

1. **`App.DataAccessLayer`:** a new module `SimulationResults.fs` (after `ExecuteNonQuery.fs`) with
   a second lazily built data source from the configuration key
   `SimulationResultsConnectionStringEnvVar` (the name of an environment variable, as with the
   existing key); a distinct `ResultsTransaction` type (private record over its own connection and
   transaction; `createResultsTransaction`, `commit`, `rollback`); and results-only execute
   functions (`executeResultsNonQuery`, `executeResultsReader`, `executeResultsScalar`) that take a
   `ResultsTransaction` and resolve only the results data source. There is no `NoTransaction`
   path: reads also run inside a `ResultsTransaction`. So the target is part of the type, and a
   results-store call cannot reach SonOfLeo's database (AR-9). Existing types and functions are
   unchanged. Two new `DalError` cases for the missing setting. Npgsql stays inside this project
   (`Checks/check-npgsql.sh`). No test cites the separate-database requirement, which is waived
   ("enforced by configuration"): a test citing it would make the waiver stale. The type is the
   enforcement.
2. **`DbMigration`:** results scripts in `DbMigration/MonteCarloScripts/`; the Migrator gains a
   target family choice (`--target results`), the results family with environments 4–6 and its
   own connection strings in `appsettings.json`. The existing invocation, with no new argument,
   keeps targeting SonOfLeo exactly as today (AR-23). The migration tool is outside every spec's
   scope (`DataAccessLayer.md`, Scope), so no requirement exists for a test to cite; the implementing
   agent verifies the default by running the existing invocation against the test environment and
   records the output in its slice report. SonOfLeo's scripts and history are untouched.
3. **A new interface side.** The Run route reads through the operator routes' read verbs (§2.3).
   The "UI Layers Build Upward" principle names two sides (report and operator); the simulator is
   a third that uses operator read routes. Approved by the build lead; the archimate addition (and
   "retirement simulation" in "Domains Build Upward") is noted for Hobson in the build report. The
   build does not edit the archimate model.
4. **`Checks/check-montecarlo-data.sh`** (§7.4) and **`Checks/check-montecarlo-determinism.sh`**
   (§5.2, AR-13), both picked up by `Checks/run-all.sh` (it runs every `check-*.sh`).

### 2.3 Reading the Start State (REQ-MC-2.1) — existing routes only

`MonteCarloStartStateRead` (in the bridge) calls route handlers in process (from the
command-route tables, by domain and verb), with the payload JSON the route takes, and keeps each
returned JSON string verbatim for the Run header (REQ-MC-2.2). Every call is read-only
(`FetchOnly`, no transaction).

| Start State item | Route (domain / verb) | Payload | Fields used |
|---|---|---|---|
| Persons: name, birthdate | `Person / List` | none | `personName`, `birthdate` |
| Every active Investment Account with its latest snapshot on or before the date: tax treatment, owners, each line's Security, Benchmark, investment type, market value, reported cost basis; the account's contribution basis; each line's reported lots | `Holding / FetchAsOf` | `{ asOf }` | `accountName`, `taxTreatment`, `owners`, `snapshotDate`, `contributionBasis`; per line `securityName`, `dimensionValues` (the `Benchmark` and `InvestmentType` entries), `marketValue`, `reportedCostBasis`, `lots` (`acquiredDate`, `quantity`, `reportedCostBasis`) |
| Active accounts that have no snapshot (I-27) | `InvestmentAccount / List` | none | `accountName`, `activeBegin`, `activeEnd`, `taxTreatment` |
| Which ledger accounts are cash accounts and liabilities, active on the date | `Account / FetchAll` | `{ activeOnly: false }` | `code`, `name`, `accountTypeSt`, `subType`, `activeBegin`, `activeEnd`; cash = Asset with subtype Cash; liability = type Liability; active per REQ-AC-1.48 against the as-of date (the route's own `activeOnly` uses today, so it is not used) |
| Each cash account's and liability's balance | `Account / FetchBalances` | `{ codes, asOf }` | `netBalance` (normal-balance direction: held for cash, owed for a liability) |
| Each Property's use | `Property / List` | none | `propertyName`, `propertyUse`, `acquisitionDate`, `disposalDate` (owned on the date) |

**No new route is needed.** Balance Accounts are not read (REQ-MC-2.1).

The as-of date is the `run` argument, defaulting to the date of the Run route's context's
initiation instant (`Calendar.dateFromInstant`, `Checks/check-clock.sh`). The Run's start instant
is that same instant.

### 2.4 Tests

| What | Where | Form |
|---|---|---|
| Core functions (every seam in §14), converters from contracts to core types, report writer on a stored-result value | `Tests/Tests.Isolated/MonteCarlo/` | 1 |
| The invented exemplar configuration and Start State builders | `Tests/Tests.Helpers/MonteCarlo/` (`household.exemplar.json` as an `EmbeddedResource`, so isolated tests touch no file system; `MonteCarloExemplar.fs` loads it and builds the invented Start State) | — |
| Results store (write and read back on the results test database) | `Tests/Tests.Integrated/MonteCarlo/` | 3 (test-owned `ResultsTransaction`, rolled back) |
| Start State read from the SonOfLeo test fixture through the existing routes | `Tests/Tests.Integrated/MonteCarlo/` | 2 |
| A whole small Run through the CLI; `rerun` of it gives identical stored results; `report` of it | `Tests/Tests.Integrated/MonteCarlo/` | 5 (deletes its Runs by `run_id` in `finally`; the results tables cascade) |

The traceability script greps every git-tracked file under `Tests/` for the ID pattern, so either
project is seen; a requirement ID may appear only where a test in that file covers it, and never a
waived one (the stale-waiver check). Integrated tests may not hard-wire a near-present date
(`check-hardwired-dates.sh`) and may not create database objects (`check-test-ddl.sh`): the results
test database is built by the migrations. A Run with N ≥ 1,000 is never needed by isolated tests
with real Lives: the N floor is one check at the start of `FiTest.run`, and every inner function
takes N as an argument (§14); stub-Life tests of `FiTest.run` use N = 1,000. The form-5 test uses a configuration with one candidate, a coarse grid and N = 1,000 with
one Assumption Set (a few minutes).

---

## 3. Simulation core and numeric types

### 3.1 Numbers

- Amounts are `float` (IEEE double) with F# units of measure: `float<usd>` for nominal dollars of
  the simulated month, `float<usdToday>` for as-of dollars. Converting between them needs a
  cumulative-inflation factor (`float<usd/usdToday>`), so the compiler rejects mixing them. Zero
  run-time cost. This is the simulator's own Money type the Definitions file anticipates; Money,
  Quantity and Price are not touched.
- Rates and shares are plain `float`. Months are `[<Struct>] Month of int` (absolute,
  year × 12 + month − 1). Dates from the boundary (NodaTime `LocalDate`) are converted once.
- Conversion happens only in `MonteCarloConverters`: route `decimal`s become `float<usdToday>`
  (exactly representable in practice; stored raw anyway); results go to the database as
  `double precision`.
- Every transcendental function the core uses goes through `DeterministicMath` (§5.2) so results do
  not depend on the platform's math library. `sqrt`, `+ − × ÷` are IEEE-exact.

### 3.2 Run tables (immutable, built once per Run)

Built by the core from the validated configuration, Start State and rules data, before any Life:

- **Accounts:** index, kind, owner (primary/spouse), flags (named last employer plan, permits
  partial withdrawal, Roth IRA group per Person).
- **Holding slots:** for the brokerage, one slot per Start State line plus three new-money slots;
  for every other account, one slot per asset class. Each slot: account, asset class.
- **Schedules by month (as-of month to Horizon), configuration-only:** price-indexed Floor total in
  today's dollars and nominal Floor total, each split into rental-tagged and other, with the
  Retirement Date-relative lines kept as separate start/end masks; Lump Sums; Loan payment, interest
  and principal (each Loan's amortisation is fixed by its terms); rent; base salary; bonus month;
  grant grant/vest months; each Person's age in months; the age band; each Person's Social Security
  claim month; spouse income (sensitivity).
- **Per year:** depreciation by asset (straight line, 27.5 years, mid-month), payable fraction.
- **Per (Assumption Set, candidate):** the Funded Ratio annuity vectors (§3.9).

### 3.3 Future-derived tables (immutable, built once per Future)

For each Future (and each replay splice, §4.4), before its Lives run: cumulative inflation at the
start of each month, the stock index after each month, the running Peak and an at-Peak flag, the
CPI and wage index at each January 1, each year's COLA (twelve months to September, rounded to
0.1%, never below zero), and **every rules-data value projected for every year** (§7.2). All of
these are functions of the Future, the rules data and configuration only, identical for every Life
on that Future — computing them once is exact, and they are read-only. (This is not the previous
simulator's fault, which reused one Life's own figures in another.)

### 3.4 Life state (one backing array, mutable, one per task)

`LifeState` keeps **every** field in one backing `float[]` with named offsets fixed per Run by a
`LifeStateLayout` (integer-valued fields — months, counts — are stored as exact small floats).
It has no field outside that array. One instance serves a task and is reset before each Life by
`LifeState.resetFrom`, a whole-array copy from the Life's starting snapshot, so every field — tax
year, MAGI history, plan, bucket targets, lot ring, outcome accumulators — is overwritten by
construction and nothing written by Life n−1 survives into Life n (AR-6). The plan's scratch state
is a second `LifeState` of the same layout, restored the same way per plan iteration. A test runs
Life n after Life m on one instance and checks it equals Life n on a fresh instance (REQ-MC-6.3).
If profiling ever shows allocation does not matter, a fresh instance per Life is equally correct.
The fields:

- per holding slot: `value`, `costBasis`, and for brokerage slots a lot ring: one aggregated
  long-term fraction plus thirteen monthly fractions, keyed by the month from which their shares are
  long-term. Fractions of the slot's shares; a sale consumes them oldest first (REQ-MC-2.9). Lots
  merge into the long-term fraction in the month they turn long-term (they are taxed alike). Shares
  bought in a month turn long-term twelve months later, which twelve entries would hold; the
  thirteenth is for a Start State line reported without lots, taken as bought on the as-of date: when
  that date is after the 1st, its shares turn long-term in the first month that begins on or after
  the date a year on, thirteen months after the as-of month (slice 6 review AR-4, 2026-12-18);
- household cash;
- per Roth IRA group: contribution basis, conversions (year, remaining taxable amount); Roth
  employer plan basis;
- HSA unreimbursed total;
- grants outstanding (value at grant or as-of date, index at that month, vest month);
- working-life accumulators (I-6);
- each account's balance at the last December 31 the Life closed (the Start State's before the
  first), written at the working life's December close: the base of the Retirement Date's year's
  RMDs (slice 8 rulings, 2026-12-18);
- (the tax year and carried tax state are not here: see the tax state below and §3.5);
- the plan: planned withdrawal per tax-deferred-first month, tax instalment, credit share, months
  remaining, income still planned;
- bucket targets;
- outcome accumulators (REQ-MC-11.1).

**The tax state** (2026-12-18, slice 8 review AR-1) is not in the array. From the Retirement Date
the tax year (§3.5) and what the Life carries between years — capital loss carryforward, suspended
passive loss, Medicare income by year, the prior December 31 balance of each account, each
account's withdrawals this year, each Roth IRA's conversions, the amount carried to January — are
an immutable per-Life record, `TaxSettlement.TaxState`, carried beside `LifeState` and returned
from each step. Why: it is safe by construction (every change makes a new record and new arrays,
copy-on-change, and nothing in it is shared between Lives or tasks, nor held at module level), and
it needs no reset: a Life starts a fresh one at its Retirement Date (`TaxSettlement.start`, from
the `LifeState`). The cost is an allocation or two per month, and the plan (§3.7) and snapshots must
carry a `TaxState` beside each `LifeState` they copy: the plan's scratch Life starts from the real
Life's `TaxState` value (no copy is needed, since it is never written in place).

A **snapshot** is a copy of the backing array; restoring is one array copy. Projection Lives
write one snapshot per candidate into a preallocated `float[candidates][lives][layout]` block,
which is read-only once written.

### 3.5 Tax-year accumulators

Reset each January (and carried through the Retirement Date's year from working life): wages
(REQ-MC-7.10), tax-deferred distributions and conversions (with the additional-tax base),
Roth earnings withdrawn (taxable, additional-tax base), HSA non-qualified withdrawals, interest
(household and brokerage cash, bond income), qualified dividends, short- and long-term realised
gains, Social Security received per Person, spouse wages (sensitivity), rent, rental-tagged expenses
other than principal, rental loan interest, marketplace months and benchmark premium per covered
Person, Medicare premiums, HSA qualified payments, instalments paid, the plan's tax estimate and
credit estimate, the carried-in amount. The December settlement computes `TaxForYear` (federal,
state, NIIT, capital loss limit and carryforward, passive loss allowance and suspension, additional
taxes) and `AcaCredit.forYear` from these, subtracts the wages-alone tax in the Retirement Date's
year, and posts the true-up.

### 3.6 One month (REQ-MC-7.1)

**Before the Retirement Date** (Projection Life, and nothing else):
1. growth: each slot by its class's total return (in the brokerage the income yield is reinvested
   and added to basis, REQ-MC-7.4); household cash by the cash return;
2. salary contributions (pre-tax, Roth, match, other monthly contributions, HSA), the bonus in its
   month, vesting proceeds, each net and allowance-adjusted, bought at the account's target mix;
   the annual employer contribution in its paid month;
3. — (income before the Retirement Date is working life's);
4. outflows: Portfolio Lump Sums due;
5. sold from the brokerage least-gain first; any shortfall is earnings' (REQ-MC-3.14).

**From the Retirement Date** (Retirement Life):
1. growth; brokerage income split into yield (to household cash) and price return;
   - in the Retirement Date's month only: the Roth employer plan rollover, the bucket arrangement
     (§3.8), the first plan (§3.7);
   - in January: the year's plan;
2. the annual employer contribution if still owed, in its month;
3. income: rent, Social Security (payable or scheduled), spouse income (sensitivity), household cash
   interest (as built, the brokerage's yields and household cash's return are paid in step 1's
   growth; nothing between steps 1 and 3 reads household cash, so the order's result is the same,
   slice 8 review AR-3);
4. required outflows: Floor Lines due, Lump Sums, healthcare premiums net of the plan's credit
   share, out-of-pocket, the instalment, the carried-in amount in January;
5. funding (§3.8, §9 of the spec): the HSA pays qualified costs from 65; household cash; the planned
   withdrawal part; the band's order within caps; REQ-MC-9.8's sources (I-23); otherwise bankrupt;
6. December: RMD top-up, refill if at Peak, tax settlement and true-up (funded as an outflow by the
   same order; the tax on those withdrawals carried to January);
then the month's Funded Ratio, Forced Equity Sale check, and in December the year-end record.

### 3.7 The annual plan

`AnnualPlan.make` takes the state at the plan's start and the deterministic path of the Assumption
Set under test: stock and bond monthly return (1 + G)^(1/12) − 1 (G geometric; for an arithmetic set
G = e^μ − 1 with μ from REQ-MC-5.3), inflation and cash as REQ-MC-5.3 converts them, the set's
yields; under parameter uncertainty the set's values, not the Future's draws. One iteration copies
the state to a scratch `LifeState`, runs the remaining months with the current (W, T, X), and reads
off the year's projected income to compute T′ (the year's tax less, in the Retirement Date's year,
the wages-alone tax), X′ (the credit on the projected ACA income) and W′ (I-10). Iteration per I-9.
The plan also records the income still planned per remaining month, which sets the cap room an
unplanned withdrawal may use (REQ-MC-9.2).

### 3.8 Funding, buckets, sales

- **Which account** is §9's (order by band; REQ-MC-9.13 among tax-deferred accounts).
- **Which asset class** is the bucket rule's (REQ-MC-10.4): the cash class first, then bonds, then
  stocks — or stocks first when the index is at its Peak. When the chosen account lacks that class,
  it sells what it holds and an equal value of the bucket's class is exchanged into stocks inside
  tax-deferred accounts (rule-of-55 plan first, then REQ-MC-9.13 order), as far as their holdings of
  that class allow. Only the part of a planned tax-deferred withdrawal that funds outflows follows
  the bucket rule; the excess is taken as the account's stocks (mirrored the same way where it holds
  too few) and reinvested as brokerage stocks, so it leaves the household's mix unchanged
  (2026-12-18, slice 7 review CR-1).
- **Cap room within a month:** brokerage gains realised earlier in the month are taken off the
  room before a capped tax-deferred draw (2026-12-18, slice 7 review CR-2).
- **Roth conversions** are threaded through `Funding.MonthInputs.rothConversions` and returned as
  `rothConversionsAfter`, and carried month to month in the tax state (§3.4), while contribution
  basis lives in `LifeState`. Slice 8 built conversions (the policy's conversion parameter is a
  schedule by year), and the conversions stay in the immutable tax state rather than moving into
  `LifeState` (slice 8 review AR-1, superseding slice 7 review AR-3's note, 2026-12-18).
- **A brokerage sale** chooses, within the class, the slot with the least unrealised gain per dollar
  of value; basis out is average cost × fraction sold; the holding period comes from the lot ring,
  oldest first; gains go to the tax year and to ACA income.
- **Arrangement** (Retirement Date month) and **refill** (December at Peak): targets are years ×
  the twelve months' Net Need × (1 + the withdrawal tax rate) (REQ-MC-10.1). Household cash and the
  brokerage's own bonds and cash count first; Roth bonds and cash are exchanged into stocks; the
  rest of each target is exchanged into place in the rule-of-55 plan, then the other tax-deferred
  accounts in REQ-MC-9.13 order; what they cannot hold is bought in the brokerage with stock sales,
  least gain first, within the ACA room (the arrangement's room is the cap less year-to-date
  income). A refill only raises cash and bonds.
- **Forced Equity Sale:** in each month after the Retirement Date, equity sold to fund outflows
  less equity bought that month (exchanges that leave equity unchanged excluded); a positive net
  while the Drawdown is deeper than the configured depth records (month, amount).

### 3.9 Funded Ratio in constant time per month

Every flow in the present value is "level in the Life this month × a deterministic schedule", so
PV(m) = Σ over flow categories of level(m) × A_cat(m), where A_cat(m) = Σ_{j>m} mask_cat(j) ×
shape_cat(j) × ((1 + g_cat) / (1 + d))^(j − m), with d the monthly nominal discount rate (I-21),
computed once per (Assumption Set, candidate) by backward recursion. Categories: price-indexed
Floor, fixed nominal Floor (with Loans), Lump Sums (level = the as-of amount × the Life's
cumulative inflation at m), rent (subtracted), each Person's healthcare, each Person's Social
Security (subtracted; shape = payable fraction by year; a Person not yet entitled has their PIA
grown at expected inflation plus the real-wage differential to entitlement). **Healthcare, as
ruled (AR-7):** the level is that Person's healthcare charged in month m at full premium — the
marketplace premium with no credit, or the Medicare Part B and D base premiums with no surcharge
plus supplemental coverage — plus a twelfth of the year's out-of-pocket; the shape is 1 in every
month to the Horizon; g = expected inflation plus the medical trend. No age curve, no Medicare
switch (flagged, `flags.md`). Monthly cost: a dozen multiplications.

The ratio is a DU, `Ratio of float | FullyFunded` (PV ≤ 0): `FullyFunded` passes any minimum and is
never the lowest ratio while a finite one exists. It is stored as a null `lowest_funded_ratio`
with `fully_funded = true` (AR-17), never as an infinite double. Inside the core, the shared
contract (`RetirementOutcome.lowestFundedRatio`, `ReplayWindowEnd.fundedRatioAtEndOfLivedWindow`,
§3.11) carries the ratio as a float, `FullyFunded` as +∞ (it passes any minimum by `>=`); slice 14
maps +∞ to the report's and the results store's `FullyFunded` before storing (2026-12-19).

A not-yet-fixed primary insurance amount (before the December ahead of the Person's indexing
year) is computed from what the Life knows at the month's end: its own inflation through the
month, the Assumption Set's expected inflation after it, so each later year's wage index grows at
expected inflation plus the real-wage differential; it is January of the eligibility year's amount,
brought back to the month at that expected wage rate, from which the annuity grows it. In the
scheduled-benefits sensitivity the shape is 1 in every year (the Life is judged on the benefits it
is paid, REQ-MC-12.12). A Person whose indexing year is after the Horizon's year is paid nothing in
the Life and is left out (their entitlement is not computed; the Future ends at the Horizon)
(2026-12-19).

### 3.10 Rescaling a Projection Life (REQ-MC-6.2)

`Rescale.forRetirement` takes a snapshot, the candidate, the tested pair (today's dollars) and the
policy. It classifies every slot and Roth part as available or locked (`Availability.classify`, the
same function the Projection Life records, the position check and the crossings use), converts the
pair by the Life's cumulative inflation to the candidate, and multiplies by the two factors (I-7).
Zero available funds: the amount enters the brokerage's new-money slots at its target mix, basis
equal to cost, lots acquired in the candidate month. Zero locked funds: it enters the primary
Person's employer plan at its target mix if that plan is locked at the candidate, otherwise the
first account locked then (never an account available by the rule of 55 or 59½, so the Life holds
the pair tested); a positive locked amount with no locked account is an error the FI test cannot
produce (2026-12-19). The HSA is unchanged. Each account's prior December 31
balance (§3.4) is multiplied by that account's factor (a tax-deferred account is wholly available
or wholly locked), so the Retirement Date's year's RMDs are on the rescaled balance (2026-12-18).

### 3.11 Shared contracts between slices

So that the slices of `build-plan.md` can be built in parallel, the core's foundation files (built
first) fix the types that cross slice boundaries:

- `Future` (§4.1) and `FutureTables` (§3.3: cumulative inflation, stock index, Peak, at-Peak flag,
  CPI and wage index by January 1, COLA by year, `RulesYear` per year);
- `RulesYear`: every projected rules value for one year, by row id, plus the tables (§7.2);
- `ProjectionRecord`: per candidate, available funds, countable wealth and cumulative inflation
  (REQ-MC-11.1), and the snapshot handle;
- `RetirementOutcome`: REQ-MC-11.1's record (bankrupt month option, Years Short, Forced Equity
  Sales, lowest Funded Ratio and month, Stress-free, year-end Portfolio, countable wealth and
  cumulative inflation, year taxes, healthcare and credit), the policy it ran under (a reference to
  the policy's name, version and parameters, REQ-MC-9.1; plan review PR-4) plus, for a replay,
  `windowEnd` and the Funded Ratio at the end of the lived window (at `windowEnd`, or at the
  bankrupt month of a replay bankrupt within the window; 2026-12-19);
- `LifeRequest`: (scope, Future set or replay start month, n, candidate, tested pair or `Unrescaled`,
  `stopAtWindowEnd`);
- `ILifeRunner`: `runProjection` and `runRetirement : LifeRequest -> Result<RetirementOutcome,
  MonteCarloError>`. `FiTest.run` takes it as an argument (§14), so the orchestration is tested with
  a stub and wired to the real Life only in the last slice.

---

## 4. Future generators

### 4.1 One interface

```fsharp
type Future = { firstMonth: Month; months: int
                stockTotal: float[]; bondTotal: float[]; cash: float[]; inflation: float[]
                stockYield: float; bondYield: float }      // monthly income yields for the split
type IFutureGenerator =
    abstract Identity : string                             // recorded with the Run
    abstract Generate : futureSet: FutureSetId -> n: int -> months: int -> Future
```

Implementations: `LognormalGenerator(assumptionSet, correlationOverride, fatTails, parameterUncertainty)`
and `HistoricalReplayGenerator(history, startMonth, historicalSet)` (n ignored; one Future, as long as
history holds).

### 4.2 Monthly parameters (REQ-MC-5.3) — `ParameterConversion`

- Arithmetic A, volatility σ: s² = ln(1 + σ²/(1 + A)²), μ = ln(1 + A) − s²/2.
- Geometric G: start A₀ = G; repeat s² = ln(1 + σ²/(1 + Aₖ)²), Aₖ₊₁ = (1 + G)·e^{s²/2} − 1, until
  |Aₖ₊₁ − Aₖ| < 10⁻¹² and |s²ₖ₊₁ − s²ₖ| < 10⁻¹² (cap 1,000 iterations; it converges in a handful);
  μ = ln(1 + G).
- Monthly log mean μ/12, log variance s²/12.
- Inflation mean μπ = (1 + r)^(1/12) − 1; stationary deviation variance
  v = σ² / (12 + 2·Σ_{k=1..11} (12 − k)·φ^k); shock variance v(1 − φ²).
- Cash spread c = (1 + cash − r)^(1/12) − 1. Yields ÷ 12.
- Initial deviation d₀ = ((1 + π₀)^(1/12) − 1) − μπ, π₀ the configured inflation at the as-of date.

### 4.3 The lognormal path

Covariance of the monthly shocks (stock log, bond log, inflation) = D·R·D with
D = diag(√(s²_stock/12), √(s²_bond/12), √(v(1 − φ²))) and R the set's correlations with stock–bond
replaced by the scope's value. Cholesky factor L (§5.5). Month t:

```
z  = (z1, z2, z3) from the monthly stream          e = L·z
if fat tails: e = e · √((ν − 2) / W),  W = chi-square(ν) from the chi-square stream
stock_t = exp(μs/12 + e1) − 1      bond_t = exp(μb/12 + e2) − 1
d_t = φ·d_{t−1} + e3               inflation_t = μπ + d_t        cash_t = inflation_t + c
```

Parameter uncertainty: at the Future's start, two normals from the parameter stream give the stock
and bond expected annual returns (set value + sd × z, in the set's own convention), converted by
§4.2 for this Future; volatility is unchanged.

### 4.4 Historical replay

The CSV's rows from the start month: stock and bond total returns, bill return as cash, CPI change as
inflation; income split by the Historical Assumption Set's stock and bond income yields, read from
the Assumption Sets file (÷ 12), never written into code (AR-22). For a replay Life the core builds
a **splice**: the starting Projection Life's Future up to the candidate, history after it; §3.3's
tables are computed on the splice (index and Peak continuous, I-13; rules values projected on the
Life's actual inflation path).

---

## 5. Random numbers and distributions (REQ-MC-5.4, pinned)

### 5.1 Generator

**xoshiro256\*\*** (Blackman and Vigna, 2018), state initialised with four successive outputs of
**SplitMix64** from a 64-bit seed. `next()` as the reference C code: `result = rotl(s1 × 5, 7) × 9;
t = s1 << 17; s2 ^= s0; s3 ^= s1; s1 ^= s2; s0 ^= s3; s2 ^= t; s3 = rotl(s3, 45)`. Uniform in [0, 1):
`(next() >>> 11) × 2⁻⁵³`.

### 5.2 Deterministic math

`DeterministicMath.log` and `.exp` are line-for-line ports of fdlibm 5.3 `e_log.c` and `e_exp.c`
(only IEEE `+ − × ÷` and bit manipulation). `pow x y` = `exp(y × log x)` for non-integer y; integer
powers by repeated squaring. .NET does not contract `a × b + c` into fused multiply-add, so the
results are identical on every x64 and ARM64 machine. `sqrt` is `Math.Sqrt` (correctly rounded).
Golden-value tests pin the ports; they run on the build container (x64) and, where one is
available, on ARM64.

`Checks/check-montecarlo-determinism.sh` (AR-13) fails when any `.fs` file of the core other than
`DeterministicMath.fs` contains `Math.Exp`, `Math.Log`, `Math.Pow`, `MathF.`, `Math.FusedMultiplyAdd`,
a float `**`, the F# `exp`, `log` or `log10` functions (`exp `, `exp(`, `log `, `log(`), `Vector<`, `Vector128`/`Vector256`, `TensorPrimitives`, or a module-level `let mutable`.
It is a grep, so it errs toward false alarms; a deliberate exception is allowlisted by file and
line pattern inside the script, with its reason.

### 5.3 Normal

**Marsaglia polar**: u = 2U₁ − 1, v = 2U₂ − 1, s = u² + v²; reject and redraw both when s ≥ 1 or
s = 0; f = √(−2·log(s)/s); return u·f, and keep v·f as the stream's next normal. Both outputs are
used, in that order.

### 5.4 Gamma and chi-square

**Marsaglia–Tsang (2000)** for shape a ≥ 1 (ν > 2 makes a = ν/2 > 1): d = a − 1/3, c = 1/√(9d);
loop: x = normal (from the chi-square stream's own polar generator), t = 1 + c·x; if t ≤ 0 redraw;
v = t³; U uniform; accept d·v if U < 1 − 0.0331·x⁴, or if log U < x²/2 + d·(1 − v + log v).
Chi-square(ν) = 2 × Gamma(ν/2). Student-t vector: e·√((ν − 2)/W), one W per month for all three
series, which keeps the correlations.

### 5.5 Multivariate scaling

Cholesky–Banachiewicz on the 3×3 covariance. A pivot below −10⁻¹² × (largest diagonal) means the
matrix is not positive semidefinite: the Run fails before any Life, naming the set and the override
(REQ-MC-5.2). A pivot within ±10⁻¹² × diagonal is set to zero and its column below it to zero
(semidefinite, singular); that is allowed only when each remainder in the column below it is within
10⁻⁶ × the largest diagonal, and one outside it fails as not positive semidefinite. So "positive
semidefinite" is read within these tolerances: a zero pivot with a remainder of 10⁻⁷ below it
(determinant about −10⁻¹⁴) is accepted (review CR-6, 2026-12-18; harmless for correlations given to
two decimals). The check runs at validation for every (set, correlation value) of the Run.

### 5.6 Seeds and disjoint sets (REQ-MC-5.6)

```
seed = (setCode <<< 60) ||| (streamCode <<< 52) ||| n        n < 2⁵²
setCode: training 1, validation 2, test 3       streamCode: monthly 1, chi-square 2, parameter 3
```

The map from (set, stream, n) to seed is injective, so no seed is in two sets. `Rng.seedFor` refuses a
negative n, whose widening would fill the set and stream bits. A seed depends on the
set and n alone (I-15).

### 5.7 Identity

`GeneratorIdentity = "xoshiro256starstar+splitmix64/polar-pair/marsaglia-tsang/fdlibm53/seedv1"`, a
constant in the core, part of the code version (§13). Changing any piece changes the string and
raises the model version's major number (the Futures change).

---

## 6. Parallelism and determinism (REQ-MC-6.3, 6.4)

- **Unit of parallel work: one Life** (seventh build; before it a whole search, which kept at most two
  threads busy). Units run one at a time (REQ-MC-13.6). Within a unit its searches or measurements run
  at once, and within each the Lives at one tested amount, the replays at it, and a measurement's Lives run in
  parallel; so do the Projection Lives, each writing its own slots of the snapshot block. Which amounts are
  tested, and in what order, is as on one thread: the next amount waits for this one's decision.
- **One pool for the nested loops.** Every parallel loop of a unit runs on one scheduler limited to the
  configured threads (`Context.scheduler`), so two searches at once never put more Lives in progress than
  `--threads` allows, and a search that finishes gives its threads to the other.
- **Taken in order, read in order.** A free thread takes the lowest Life not yet taken at that amount (a batch
  of one). Its outcome goes in slot n, and the slots are read in ascending n until the counts decide
  (`decideInOrder`). Reading stops there and no further Life is started; the ones still in progress are
  discarded. Each thread owns its `LifeState` and scratch plan state, reset whole before each Life (§3.4).
- **A discarded Life leaves nothing.** Its counts, unsettled plans and any error are kept only when its slot is
  read, so none reaches a tally, the store, the report or the Run's failure (REQ-MC-13.9).
- **Nothing written during simulation is shared between Lives** (AR-5). Shared data is immutable:
  run tables, Future arrays and Future-derived tables, and snapshots once written. A search's
  replay verdicts and points belong to its own task. No locks, no caches, no lazily built shared values, no static mutable state
  (`Checks/check-montecarlo-determinism.sh` catches module-level `let mutable`).
- **Results are written to preallocated slots** indexed by (task, grid point) or n. All reductions
  (counts, shares, percentiles, sums) run afterwards, single-threaded, in index order, so
  floating-point sums are the same on any number of threads.
- **Early termination** (§11.4) depends only on the counts of Lives 1..k read in a fixed order, so a
  point's pass/fail, and even how many Lives it evaluated, are the same however tasks are scheduled.
- **Errors** (AR-15). A Life returns `Result<RetirementOutcome, MonteCarloError>`; no exception
  crosses the parallel loop (an unexpected exception inside a task is caught at the task boundary
  and wrapped as `MonteCarloError.LifeFailedUnexpectedly`, naming the Life (its scope, Future set or
  replay start month, n, candidate and pair) and the exception's message). A task writes its
  `Result` into its slot. Every Life has a total-order index (residency group, scope, Future set,
  n, candidate, search, grid amount). On a failure the shared cancellation flag records the least
  failing index so far; a task skips only work whose index is greater than it, and work below it
  completes. The Run then fails with the least failing index's error, so the same inputs always
  name the same Life, whatever the threads did. Within a candidate unit the index is (search, the
  amount's place in the search, replay before Monte Carlo, n): which amounts a search comes to depends
  on its earlier ones, so a search stops at its first failing Life and is ordered whole before or
  after the other (sixth build). In an agreement unit the same index holds. In a measurement unit it is
  (validation before test, n, search).
- **Degree of parallelism and order are parameters.** `FiTest.run` takes `parallelism: int`
  (default the processor count; `--threads`) and `taskOrder: TaskOrder` (`LongestFirst` or
  `Shuffled seed`), so a test compares a Run's results bit for bit across 1 thread, n threads and a
  shuffled order (AR-14).
- **Order of work** (AR-4). The unit of residency is a **residency group**: one (search kind,
  rules set, Assumption Set) with **both** correlation values, validation and test sets. Its
  Futures, Projection Lives and snapshots stay in memory until every measurement
  that needs them is done (§11.2), then are dropped. Groups run one after another; within a group,
  Projection Lives and a unit's searches are queued in `taskOrder`. Peak memory ≈ 2–3.5 GB (I-6).

---

## 7. Rules data, Assumption Sets and market history as files

### 7.1 Where

Embedded resources of the core project, exposed as raw text with their versions; parsing is in the
bridge converters (contracts → core types):

- `RulesData/rules-2027.1.json`, derived from `Specs/Data/MonteCarloRules.md`;
- `AssumptionSets/assumption-sets-2026-09-30.1.json`, from `Specs/Data/MonteCarloAssumptionSets.md`;
- `Specs/Data/MarketHistory.csv`, linked as is (one copy in the repository), with
  `MarketHistory/market-history.version.json` = `{ "version": "2023-06.1", "csvSha256": "…" }`.

An alternate rules set (REQ-MC-4.5) is a file of the same schema supplied by `--alternate-rules
<path>` (repeatable).

**The Run stores what it used, whole** (AR-12): the rules data JSON, each alternate rules JSON, the
Assumption Sets JSON and the market history CSV text are written into the Run header (§9.2) as
read. `rerun` and `report` use the stored content, never the files current at the time, so a Run
made under rules 2027.1 can be re-run and re-reported after the file moves to 2027.2.

### 7.2 Rules data schema

```json
{ "version": "2027.1",
  "derivedFrom": { "file": "Specs/Data/MonteCarloRules.md", "sha256": "…" },
  "rows": [
    { "id": "federal.ordinaryBracket.mfj.22",
      "values": { "2026": 100800, "2027": 104050 },
      "projection": { "rule": "Chained", "rounding": { "mode": "Down", "to": 50 } },
      "source": "Rev. Proc. 2025-32 §4.01; Rev. Proc. 2026-35 §3.01",
      "checked": true } ],
  "tables": { "uniformLifetime": {…}, "rmdAge": […], "fullRetirementAge": […], "ageCurve": {…},
              "awi": {…}, "wageBase": {…}, "payableFraction": […], "applicablePercentage": {…},
              "povertyGuidelines": {…}, "irmaa": {…}, "states": { "NC": {…} } } }
```

- `rule` is one of `CPI`, `Chained`, `Wage`, `Frozen`, `Scheduled` (with the value after the last
  scheduled year), `Trend` (naming the configured trend), or a named row method: `ColaSeptToSept`,
  `BendPointsFromAwi`, `WageBaseFromAwi`, `IrmaaMfjFromSingle`, `IrmaaSurchargeMultiple`
  (REQ-MC-4.3's rows that state their own method).
- `rounding.mode` is `Down` or `Nearest` (a half step rounds up, as every tie the rules data states
  does; merged from `Nearest` and `NearestHalfUp`, slice 1 review CR-6), `to` a dollar step (0.01
  for "to the cent", 0.10 for Medicare premiums).
- **Projection (REQ-MC-4.2, 4.3):** for a year Y after the last set year L, value(Y) =
  round(value(L) × F), F = the growth of the rule's index over the Y − L years ending January 1 of
  Y. The CPI factor over that period is the Life's index ratio, with any part before the as-of
  month at the configured as-of inflation, (1 + π₀)^(months/12); Chained divides by
  (1 + gap)^t, Wage multiplies by (1 + differential)^t, Trend by (1 + trend)^t, t = Y − L. Rounded
  once. Computed per Future for every year (§3.3) by `RulesProjection.valueFor`, a pure function.
- **"Not checked" rows** carry `"checked": false` and the Conventions note; the report names them
  (REQ-MC-14.8). In version 2027.1: the deferral and catch-up rounding, the Roth catch-up threshold
  rounding, and the applicable-percentage linear interpolation (1.36B-3(g)).
- **Version check:** the loader refuses a file whose `version` is absent; the version string is
  stored with the Run (REQ-MC-4.4).

### 7.3 Assumption Sets schema

Each set: `name`, `source`, `asOf`, and for stocks and bonds `{ "return": {"value", "convention":
"Geometric"|"Arithmetic"}, "volatility", "incomeYield" }`, cash `return`, inflation `rate`,
`volatility`, `persistence`, and `correlations` (stock–bond, stock–inflation, bond–inflation).
Every numeric leaf is `{ "value": 1.11, "filledFrom": "…" }` with `filledFrom` absent for a published
value; the report names every filled value (REQ-MC-14.8). The set's own stock–bond correlation is
reported, not used (REQ-MC-5.8).

### 7.4 Keeping the files honest

`Checks/check-montecarlo-data.sh` fails when the SHA-256 of `MonteCarloRules.md`,
`MonteCarloAssumptionSets.md` or `MarketHistory.csv` differs from the hash recorded in its derived
file, or when the version strings differ from the Markdown headers. So a change to a data document
cannot land without re-deriving the machine-readable file. At run time the CSV's hash is checked
against its version file before the version is recorded.

---

## 8. Household configuration, the exemplar, and the Start State for tests

### 8.1 Format

One JSON file, read from the path given by `--household <path>` or the environment variable
`SONOFLEO_MC_HOUSEHOLD` (REQ-MC-3.23; never logged except as "read from the given path"). Shape (all
amounts that the spec gives "in today's dollars" carry the suffix `Today`):

```json
{ "formatVersion": 1,
  "persons": { "primary": "<Person name>", "spouse": "<Person name>" },
  "horizonAge": 95, "state": "NC",
  "accounts": [ { "account": "<Investment Account name>",
                  "kind": "Brokerage|EmployerPlan|Ira|RothIra|RothEmployerPlan|Hsa",
                  "targetMix": { "stocks": 0.9, "bonds": 0.1, "cash": 0 },
                  "monthlyContribution": { "amountToday": 500, "indexation": "ConsumerPrices|FixedNominal" },
                  "lumpContributions": [ { "month": "YYYY-MM", "amount": 6000 } ],
                  "hsaContribution": { "mode": "LimitLessEmployer", "employerAnnualToday": 1000 } } ],
  "assetClassMapping": { "byBenchmark": { "<value>": "Stocks|Bonds|Cash" },
                         "byInvestmentType": { "<value>": "Stocks|Bonds|Cash" } },
  "ledger": { "householdCash": ["<code>"], "excludedCash": ["<code>"],
              "settledLiabilities": ["<code>"], "excludedLiabilities": ["<code>"] },
  "employment": {
    "baseSalary": { "annual": 0, "effective": "YYYY-MM-DD", "annualRaise": 0.03 },
    "serviceStart": "YYYY-MM-DD", "takeHomeRate": 0.6, "spendingAllowanceToday": 0,
    "employerPlan": { "account": "<name>", "rothAccount": "<name>",
                      "permitsPartialWithdrawalsAfterSeparation": true,
                      "pretaxDeferralPercent": 0.1, "rothDeferralPercent": 0, "bonusDeferralPercent": 0,
                      "match": [ { "deferralAtLeast": 0.06, "employerPercent": 0.05 } ],
                      "annualEmployerContribution": { "payCap": 0, "paidMonth": 3,
                        "bands": [ { "agePlusServiceAtLeast": 0, "percent": 0.03 } ] } },
    "bonus": { "percentOfPriorYearBase": 0.1, "paidMonth": 3 },
    "grants": { "outstanding": [ { "grantDate": "…", "valueOnAsOf": 0, "vestingDate": "…" } ],
                "annual": { "valueNominal": 0, "monthDay": "03-15", "vestYears": 3 } } },
  "spouseIncome": { "monthlyToday": 0, "indexation": "ConsumerPrices", "end": "YYYY-MM" },
  "floor": [ { "name": "…", "monthlyToday": 0, "indexation": "ConsumerPrices|FixedNominal",
               "start": "RetirementDate|YYYY-MM", "end": "None|RetirementDate|YYYY-MM",
               "rentalExpenseOf": "<Property name>" } ],
  "lumpSums": [ { "name": "…", "amountToday": 0, "month": "YYYY-MM", "funding": "Earnings|Portfolio" } ],
  "loans": [ { "name": "…", "balance": 0, "annualRate": 0.05, "monthlyPayment": 0,
               "nextPaymentMonth": "YYYY-MM", "financesRental": "<Property name>",
               "ledgerLiability": "<code>" } ],
  "loanBalanceTolerance": 50,
  "rental": { "property": "<Property name>", "rent": [ { "from": "YYYY-MM", "monthly": 0 } ],
              "depreciationAssets": [ { "name": "…", "basis": 0, "placedInService": "YYYY-MM" } ] },
  "socialSecurity": {
    "primary": { "earningsRecord": { "YYYY": 0 }, "futureEarnings": "WageBase",
                 "claimingAge": { "years": 67, "months": 0 } },
    "spouse":  { "earningsRecord": { }, "claimingAge": { "years": 67, "months": 0 } } },
  "carriedFromWorkingLife": { "suspendedRentalLosses": 0, "capitalLossCarryforward": 0,
                              "hsaUnreimbursedExpenses": 0 },
  "healthcare": { "benchmarkPremiumAge21Today": 0, "hsaCoverage": "SelfOnly|Family",
                  "outOfPocketPerPersonYearToday": 0, "supplementalPerPersonMonthlyToday": 0,
                  "acaTaxHouseholdByYear": { "YYYY": 2 } },
  "policy": { "name": "baseline", "cashBucketYears": 1, "bondBucketYears": 4,
              "acaCapMargin": 0, "bracketFillTopRate": 0.12,
              "rothConversions": { "YYYY": 0 }, "rollRothEmployerPlanAtRetirement": true },
  "test": { "maxFailureRate": 0.10, "minStressFreeShare": 0.75,
            "correlations": [ -0.3, 0.3 ], "decidingAssumptionSet": "Vanguard",
            "assumptionSets": [ "Vanguard", "J.P. Morgan", "BlackRock", "Historical" ],
            "searchStart": "YYYY-MM", "searchEnd": "YYYY-MM",
            "gridBands": [ { "step": 25000, "upTo": 1000000 }, { "step": 50000, "upTo": null } ],
            "gridCeiling": 5000000, "availableCeiling": null, "confirmationCount": 2, "lives": 1000,
            "replays": { "startMonths": [ "1966-01" ], "minimumWindowYears": 30 },
            "realDiscountRate": 0.02, "withdrawalTaxRate": 0.15,
            "drawdownDepth": 0.2, "fundedRatioMinimum": 1.0,
            "fatTails": false, "degreesOfFreedom": 5,
            "parameterUncertaintySd": { "stocks": 0.015, "bonds": 0.005 } },
  "economy": { "inflationAtAsOf": 0.027, "chainedCpiGap": 0.002,
               "medicalTrendOverCpi": 0.045, "realWageDifferential": null } }
```

The values shown are placeholders for shape. Optional items and their defaults are those the spec
gives (bonus deferral 0, vest years 3, carried items 0, chained gap 0.2 points, degrees of freedom
5, medical trend = Part B's, search start = the first of the month on or after the 55th birthday,
tax household = the two Persons, real-wage differential = the rules data's, the bracket the bracket
fill reaches = the 12% bracket, `bracketFillTopRate` 0.12). An option set to `null`
takes its default.

### 8.2 Strict reading (REQ-MC-3.1)

The converter walks the JSON document against the contract records by reflection before
deserialising: every property must name a field of its record (else "unrecognised item", with its
JSON path), every non-option field must be present (else "missing item", with its path). Then
`Json.fromJson` deserialises (the shared options are not changed). Then each value is validated and
turned into core types (`HouseholdConfig.create`, returning every error named); with the Start State
it checks REQ-MC-2.4 to 2.8, 3.2, 3.17, I-14, I-18 and I-28. The Run's validation (the `run` route)
then calls the checks each owning slice builds (`build-plan.md`, plan review PR-3): the state carried
by the rules data (REQ-MC-7.7, the tax functions), N ≥ 1,000 (REQ-MC-12.6, `FiTest.run`), positive
semidefinite correlations (REQ-MC-5.2, the generators), rules data carrying a version (REQ-MC-4.4),
alternate rules sets with distinct versions (AR-11), and a code version that carries a commit
(AR-21). All before any Life.

### 8.3 The exemplar (`Tests/Tests.Helpers/MonteCarlo/household.exemplar.json`)

An invented household, every name, date and figure made up, that exercises every part of §3:

- **Persons** "Avery Example" (primary) and "Jordan Example" (spouse, three years younger, so the
  spouse is under 59½ for the primary's first bands); horizon age 95; state NC.
- **Accounts:** a brokerage made of two taxable accounts (one line with reported lots, one without;
  one line mapped by Benchmark, one by investment type, a money-market line as cash, a bond fund);
  the primary's current employer plan with a Roth employer plan part, permitting partial withdrawals
  after separation (rule of 55); the primary's rollover IRA from an earlier employer; the spouse's
  IRA; the primary's Roth IRA with a contribution basis; the spouse's Roth IRA without one (so the
  report's REQ-MC-2.7 line appears); an HSA, family coverage, contribution given as limit less an
  employer amount.
- **Ledger:** two household cash accounts, one excluded cash account (rental operating cash), a
  credit card settled at the start, a primary-residence mortgage and a rental mortgage named by
  Loans (one with a ledger liability inside the tolerance), one excluded liability.
- **Working life:** base salary with a raise, pre-tax and Roth deferrals, a match schedule, the
  annual employer contribution with age-plus-service bands and a pay cap, a bonus with a deferral,
  two outstanding grants and annual grants vesting after three years, a take-home rate and spending
  allowance.
- **Floor:** price-indexed lines, a fixed-nominal line, a line ending at a date, rental-tagged
  expenses; Lump Sums of both fundings (one before and one after the search range).
- **Rental:** rent schedule with a step, two depreciation assets (one fully depreciated before the
  search), suspended losses carried in.
- **Social Security:** earnings records for both (the spouse's shorter), claiming at 67 and 70.
- **Spouse income** for the sensitivity; **policy and test parameters** at the spec's defaults where
  it has them; a search range of 84 months from the 55th birthday.

The CLI form-5 test copies it in memory, aligns names and the as-of date with the SonOfLeo test
fixture, narrows the search to one candidate and the grid to a few points, and writes it to a
temporary file.

### 8.4 The Start State for tests

The core takes `StartState` (core types): as-of date; Persons (name, birthdate); investment accounts
(name, tax treatment, owners, contribution basis option, lines: Security name, Benchmark option,
investment type option, market value, reported cost basis option, lots); cash accounts and
liabilities (code, name, balance); Properties (name, use, owned). Tests build it directly through
`MonteCarloExemplar.startState` (invented, matching the exemplar). The Run route builds the same type from
the routes' JSON with `` convert [StartStateRouteReads] to [StartState] `` (a pure converter, tested
isolated on invented contract records). The stored form (REQ-MC-2.2) is the routes' JSON as read, so
`rerun` re-converts exactly what the original Run converted.

---

## 9. Results database

### 9.1 Database and connection

A separate Postgres database per environment (`sonofleo_montecarlo_dev`, `_test`, `_prod`), schema
`montecarlo`, created by `DbMigration/MonteCarloScripts/`. Connection from the environment variable
named by `SimulationResultsConnectionStringEnvVar` (REQ-MC-13.1, waived: enforced by this
configuration), reached only through `ResultsTransaction` (§2.2), so the results store cannot reach
SonOfLeo's database by type (AR-9). Every table hangs off `run` with `on delete cascade`, so
results can be truncated and regenerated (REQ-MC-13.5).

### 9.2 Tables

| Table (alias) | Key | Columns |
|---|---|---|
| `run` (`mcr`) | `run_id` uuid | `started_at` timestamptz, `completed_at`, `status` (`Running`, `Completed`, `Failed`), `failure_message`, `as_of_date` date, `start_state` json (the routes' JSON as read), `household_config` json (as read, verbatim), `rules_data_version` text, `rules_data` json (the file as used), `alternate_rules` json (array of the files as used, each with its version), `assumption_sets` json (the file as used), `market_history_version` text, `market_history_sha256` text, `market_history_csv` text (as used), `future_sets` jsonb (names and N), `policy` jsonb (name, version, parameters), `code_version` text, `model_major` int, `model_minor` int, `rerun_of` uuid null |
| `run_scope` (`mcs`) | `scope_id` | `run_id`, `kind` (`Main`, `ScheduledSocialSecurity`, `SpouseIncome`, `AlternateRules`, `ParameterUncertainty`), `rules_version`, `assumption_set`, `correlation`, `correlation_ordinal` |
| `projection_life` (`mcpl`) | (`scope_id`, `future_set`, `n`) | `first_candidate` date (the month of each array's first element), `available_today` float8[], `countable_today` float8[], `cumulative_inflation` float8[] — one element per candidate (REQ-MC-11.1); kept for scopes with their own Projection Lives |
| `projected_split` (`mcps`) | (`run_id`, `kind`, `rules_version`, `assumption_set`, `candidate`) | `available_today`, `locked_today`, `median_n` |
| `grid_point` (`mcgp`; only tested amounts have a row) | (`scope_id`, `candidate`, `search`, `amount_today`) | `passed`, `decided_by` (`Replay`, `Counts`, `Full`), `lives_evaluated`, `bankrupt_count`, `stress_free_count` |
| `requirement` (`mcrq`) | (`run_id`, `kind`, `rules_version`, `assumption_set`, `candidate`, `search`) | `amount_today` (null when unreachable), `least_passing_by_correlation` float8[2] |
| `requirement_measure` (`mcrm`) | (`requirement` key, `correlation`, `future_set`) | `bankrupt_share`, `bankrupt_se`, `stress_free_share`, `stress_free_se`, `median_years_short` (null when no Life on the Future set went bankrupt; the report shows "none"), `test_failing` |
| `replay_result` (`mcrr`) | (`run_id`, `kind`, `rules_version`, `assumption_set`, `candidate`, `search`, `amount_today`, `start_month`) | `passed`, `bankrupt_month`, `years_short`, `window_months`, `funded_ratio_at_window_end` (null with `fully_funded_at_window_end`), stored for the Requirement amounts and the present-position test |
| `retirement_life` (`mcrl`) | `retirement_life_id` | `run_id`, `purpose` (`TotalRequirementChart`, `ApproximationCheck`), `scope_id`, `future_set`, `n`, `candidate`, `available_today`, `locked_today`, `bankrupt`, `bankrupt_month`, `years_short`, `lowest_funded_ratio` (null when `fully_funded`), `fully_funded` bool, `lowest_funded_ratio_month`, `stress_free`, `forced_equity_sales` jsonb, `year_end_year` int[] (the year of each year-end element), `year_end_portfolio`, `year_end_countable`, `year_end_cumulative_inflation`, `year_taxes`, `year_healthcare`, `year_credit` (float8[]) |
| `present_position` (`mcpp`) | (`run_id`, `assumption_set`, `correlation`, `future_set`) | `bankrupt_share`, `stress_free_share`, `replays_passed` (whether every present-position replay passed; each replay's own result is not stored, as REQ-MC-14.4 asks only pass or fail), `passed` |
| `position_check` (`mcpc`) | (`run_id`, `candidate`) | `available_today`, `countable_today`, `meets` |
| `household_path` (`mchp`) | (`run_id`, `candidate`) | `share_crossed` |
| `unsettled_plans` (`mcup`) | (`run_id`, `assumption_set`) | `lives`, `lives_with_unsettled_plan`, `plans`, `unsettled_plans` (bigint): the plans not settled within the iteration limit (spec-edits CV-1), shown per set in the report's Run facts (2026-12-19, slice 14 fix AR-4) |

The stored inputs (`start_state`, `household_config`, `rules_data`, `alternate_rules`, `assumption_sets`) are
`json`, not `jsonb` (2026-12-18, slice 12): `json` keeps the text exactly as read, character for character,
where `jsonb` would reorder keys, drop whitespace and renormalise numbers, so the stored Start State and inputs
would no longer be the ones the Run read (REQ-MC-2.2, 13.2). `future_sets`, `policy` and `forced_equity_sales`
are the application's own serialisation and stay `jsonb`.

Row ids the Run derives (scopes, Retirement Lives) are name-based UUIDs, RFC 4122 version 5, with the Run's id as
namespace and the row's key as name, so one Run's rows always carry the same ids (2026-12-19).

Aliases are new and unique across the codebase (SrcDeveloper table). Amounts are `double precision`,
nominal where named so and `_today` where deflated. A rules set is identified by its version
string; a Run that names two alternate rules sets with the same version fails validation, so the
keys stay unique (AR-11).

### 9.3 Volume and what is kept

Per Run, with the §12 configuration: `grid_point` ≈ 16 scopes × 84 × 2 × 200 ≈ 540,000 rows
(≈ 45 MB), `projection_life` ≈ 24,000 rows (≈ 50 MB), `retirement_life` ≈ 1,250 rows, the stored
inputs ≈ 0.5 MB, the rest small. Per-Life records are kept for the REQ-MC-14.5 chart's Lives
(1,000) and the REQ-MC-12.13 Lives (3 per candidate). Everything else the report shows is an
aggregate computed from in-memory records before they are dropped (I-32). There is no switch to keep
every measurement Life's record (an earlier draft's `--keep-lives`, removed 2026-12-19, slice 14 fix
AR-1): the spec requires none, and a Run can be re-run from its stored inputs to see any Life again
(REQ-MC-13.4).

Bulk writes go through the results execute functions (§2.2): rows are sent in chunks of 5,000 as
one `Jsonb` parameter and inserted with `jsonb_to_recordset` (doubles serialise shortest-round-trip,
so values are exact; no NaN or infinity is ever serialised, AR-17). Each table's bulk function is
named `persistBatch` and added to the naming inventory beside `persist` (AR-18).

### 9.4 Writing a Run

The header row is written with status `Running` before any Life, in its own results operation.
Results are written when the computation is complete, in one transaction. Completion (`Completed`
or `Failed` with the error's message, and `completed_at`) is a separate operation,
`Run.markCompleted`, whose own `ResultsContext` supplies the instant the same way `Context.create`
obtains one, so no fresh clock read appears in the results store (`check-clock.sh`, AR-18).
Everything after the header, the simulation, the stored rows and the completion, runs under one guard: an error, or
an exception (`RunFailedUnexpectedly`), marks the Run `Failed` with its message. If marking it fails too, the route
returns `RunNotMarkedFailed`, whose message gives both errors, and the CLI prints it to stderr and exits 1
(2026-12-19, slice 14 fix CR-4).

`rerun <runId>` reads the stored Run, refuses with `MonteCarloError.CodeVersionMismatch` (naming
the stored code version, i.e. the commit to check out) when the stored code version differs from
the running one, and otherwise re-converts the stored Start State, household configuration, rules
data, alternate rules, Assumption Sets and market history, runs, and writes a new Run with
`rerun_of` set. Under the same model and code version its results are identical (REQ-MC-13.4,
AR-12). `report <runId>` reads only stored content.

The code-version refusal stands (build lead, 2026-12-19, slice 14 fix CR-3): a re-run on other code could not
reproduce the stored rows. It is not tested: REQ-MC-13.4 speaks of re-running under the same *model* version and
says nothing of the code version, so no requirement's text supports a test of the refusal.

## 10. The report

One self-contained HTML file, written by `MonteCarloReportWriter` from the stored Run (read back
through the results store), into the directory given by `--report-dir` (the Run route refuses a directory
inside the repository's working tree). It reuses `HtmlComponents` and `BaseCssDeclarations`; charts
are inline SVG with no script. All amounts in today's dollars (deflated by each Life's own
inflation where a Life's figure).

| Spec | Section of the report |
|---|---|
| REQ-MC-14.2 | **The curve.** Line chart over candidates: Available and Total Requirement (deciding set; gaps where unreachable) and the test set Projection Lives' available funds and countable wealth at the 10th–90th percentiles as bands. |
| REQ-MC-14.3 | **The household's path.** Step chart of the share crossed by each candidate; the candidates by which a quarter, half and three quarters have crossed. |
| REQ-MC-14.4 | **Where the household stands.** The position check's earliest candidate met; the present-position test (REQ-MC-12.10) pass or fail by set and correlation, validation and test. |
| REQ-MC-14.1 | **Requirements by candidate.** One table per Assumption Set (deciding set first): Available and Total Requirement or "unreachable", the Projected Split, and at each Requirement under each correlation: bankruptcy share ± SE, Stress-free share, median Years Short, each replay's result, validation and test figures, test failures flagged. Failing amounts above a passing one listed per correlation. Sensitivities' Requirements beside the deciding set's. The Start State's Portfolio by tax treatment. Long tables in `<details>`. |
| REQ-MC-12.13 | **Checking the approximation.** Per candidate, the 10th, 50th, 90th percentile Lives: bankrupt (Years Short), Stress-free, meets the Requirement; disagreements highlighted. |
| REQ-MC-14.5 | **One retirement.** Fan chart of countable wealth at each year end (10th–90th percentiles, bankrupt Lives at zero from bankruptcy), for the candidate by which half have crossed, or the stated fallback. |
| REQ-MC-14.7 | **Everything the Run used.** Every configuration value, threshold, Assumption Set value, the rules data and market history versions, policy and parameters, code and model version. |
| REQ-MC-14.8 | **What was filled or assumed.** Start State gaps (REQ-MC-2.7; I-27), every filled Assumption Set value, every "not checked" rules row; and a fixed list of the least-favourable readings the build takes (`flags.md`: Roth five-year clock, spousal benefit, Retirement Date year's earnings, the Funded Ratio's healthcare, the as-of year's wages, the carryforward's character), each in one sentence, so the report says what it assumed. |

Percentiles of values use PERCENTILE.INC (REQ-MC-14.6): for sorted x₁..x_N and p in [0, 1],
h = (N − 1)p, result = x_⌊h⌋₊₁ + (h − ⌊h⌋)(x_⌊h⌋₊₂ − x_⌊h⌋₊₁); when h = N − 1 exactly (p = 1) the
result is x_N, and N = 1 gives x₁ for every p (AR-20). Tests pin p = 0, p = 1 and an interior p.

---

## 11. The FI test orchestration

### 11.1 Scopes

- **Main:** each Assumption Set A × correlation c ∈ (c₁, c₂).
- **Sensitivities** (deciding set D, both correlations each): scheduled Social Security and spouse
  income (reusing Main(D, c)'s Futures and Projection Lives, I-33); each alternate rules set (own
  Projection Lives, same Futures); parameter uncertainty (own Futures and Projection Lives).

### 11.2 Steps

1. **Validate** everything (§8.2), including the correlation matrices and ν > 2. Build run tables.
   Write the Run header (`Running`).
2. **For each residency group** (§6) — Main(D) with the sensitivities that share or sit beside its
   Futures first, then Main(A) for each other set, then parameter uncertainty — do steps 3 to 12,
   then drop the group.
3. **Futures and Projection Lives, both correlations:** generate N validation and N test Futures
   (as-of month to Horizon) for c₁ and c₂ and their derived tables; run the Projection Lives (as-of
   month to the search end), storing snapshots and the per-candidate available funds, countable
   wealth and cumulative inflation (REQ-MC-6.1, 11.1).
4. **Projected Split and the replay phase.** Projected Split (REQ-MC-12.3) per candidate from the
   c₁ validation Projection Lives: the median Life by countable wealth in today's dollars (rank
   ⌈N/2⌉, ties by n); its available and locked funds. That Life is also the replays' starting Life.
   Replays run within each search, only at the amounts it tests, each stopping at its window's end
   (I-16); the second correlation value's search takes the verdicts of the amounts the first tested.
5. **Grid** (I-3a): zero, then each band's start plus each multiple of its step up to its end and below the
   ceiling, then the ceiling, in today's dollars (fourth build, F4-1). Each search ends at its own ceiling: the
   Available search at the Available ceiling, which defaults to the ceiling (F4-2).
   Available search pairs (g, L*); Total search pairs g × (A*, L*)/(A* + L*) (I-4).
6. **Search under both correlations** (§11.3): each scope's least passing amount Lᶜ and
   failing-above-passing list.
7. **Agreement and Requirement** (§11.3): starting from max(L^c₁, L^c₂), the amount both values have passed;
   unreachable when either is none (REQ-MC-12.4). A unit of its own, stored between the second value's
   candidate unit and the measurements.
8. **Measure** each Requirement in full on the validation and test sets under both correlations
   (all still resident); replays at the Requirement simulated on for the records; test failures by
   the two-standard-error rule (REQ-MC-12.6).
9. **Household path** (REQ-MC-12.8), Main(D) only: c₁ test Projection Lives; each Life crosses at
   the first candidate whose Requirement its available funds and countable wealth (today's dollars)
   both meet; shares by candidate.
10. **Chart Lives** (REQ-MC-14.5), Main(D) only: the candidate by which half have crossed (or the
    stated fallback) is now known; its c₁ test-set Retirement Lives at its Total Requirement are
    re-simulated (1,000 Lives, about a second; pure, so identical to the measurement's) and their
    records kept. Nothing per candidate is held for this.
11. **Approximation check** (REQ-MC-12.13), Main(D) only: c₁ test set; the 10th, 50th and 90th
    percentile Lives by countable wealth at each candidate, retired unrescaled on their own Future.
12. **Present position** (REQ-MC-12.10), Main groups, when the first of the month after the as-of
    date is a candidate: validation and test, both correlations, Lives from their own state
    unrescaled, full N; replays from the median Life's own state, lived on for the records.
13. **Position check** (REQ-MC-12.9), once the deciding set's Requirements are known: Start State
    holdings, no growth, each candidate as the Retirement Date (`Availability.classify` with ages
    at the candidate).
14. Persist, mark the Run `Completed`, then render the report from the stored Run.

### 11.3 One search

```
test(g), at most once for each g:
    replays ← the first correlation value's verdict where its search tested g, else run now
    if any replay fails: point fails (decided by Replay, 0 Lives)
    else
        bankrupt ← 0; stressFree ← 0
        for n in 1..N:
            outcome ← RetirementLife(scope, n, candidate, pair(g))   // Error → task slot, stop (§6)
            update counts
            remaining ← N − n
            if bankrupt > maxB                                   → fail (Counts)
            if stressFree + remaining < minSF                    → fail (Counts)
            if bankrupt + remaining ≤ maxB and stressFree ≥ minSF → pass (Counts)
        (falls through only at n = N: pass iff bankrupt ≤ maxB and stressFree ≥ minSF)

GridSearch.bisect, over grid indices 0..top:
    if test(top) fails: unreachable, stop
    lo ← −1; hi ← top
    repeat
        while hi − lo > 1: m ← lo + ⌊(hi − lo)/2⌋; if test(m) passes then hi ← m else lo ← m
        test hi+1 .. min(hi + confirmationCount, top − 1), every one
        if any fails: lo ← the greatest that failed; hi ← top
    until none failed
    L ← hi
GridSearch.agree, for one Requirement, over both values' verdicts:
    if either found none: unreachable, nothing tested
    repeat
        L ← the larger of the two found
        for the value c that found the smaller: v ← its verdict at L, testing L only if c never did
            passes: c's amount is now L
            fails: resume c's bisect with lo ← L, hi ← top; its amount is what that finds, always above L
    until the two amounts are equal
failingAbovePassing ← { g tested, failed : some tested g′ < g passed }
```

Every rule of `test` is a consequence of the final counts, so its answer is the one full evaluation
would give. L is the one the walk over every amount gave wherever results are monotone. Read back
from the stored points, L is the least tested amount at and above which every tested amount passed.

### 11.4 Exact speedups

1. **Replays first.** A point with a failing replay fails without any Monte Carlo Life.
2. **Count-based early decision** (§11.3). Failing points stop as soon as they are certain;
   passing points can stop at most ⌊maxFailure × N⌋ Lives early.
3. **Bankrupt Lives stop** (spec).
4. **Replay results shared** across the two correlations (I-17), at the amounts both test. (Each sensitivity computes its own replays: its rules change the replay Life.)
   A replay in a scan stops at its window's end, where its pass or fail is decided (I-16).
5. **Shared Futures and Projection Lives** for the scheduled-Social-Security and spouse-income
   sensitivities.
6. **Future-level precomputation** (§3.3): indices, Peaks, COLAs and every projected rules value
   once per Future instead of once per Life.
7. **Constant-time Funded Ratio** (§3.9).
8. **One search when the Split's locked funds are zero** (I-4).

Bisection (sixth build) is not exact where results are not monotone. Dan accepted that (2026-12-22);
the confirmations and REQ-MC-12.14 look for it.

Not used, because they would change answers: a warm-started
plan (changes the fixed point reached), fewer Lives at early grid points.

---

## 12. Run-time estimate

### 12.1 Per-Life cost

A throwaway prototype (`/tmp`, not committed) ran a Retirement Life of 480 months with 14 holding
slots, least-gain sale selection, a December tax function with brackets, Social Security taxation,
NIIT, state and ACA credit, a constant-time Funded Ratio, and an annual plan of k projection
iterations, in F# on .NET 10, Release. Measured on the build container (4 cores):

| Plan iterations | Single-thread ms per 40-year Life |
|---|---|
| 1 | 0.11 |
| 5 | 0.27 |
| 10 | 0.44 |

The real Life does more per month (buckets, mirrored exchanges, Roth ordering, RMDs per account,
two Persons' healthcare and Social Security, lots) and per plan iteration. **Assumed: 1.0 core-ms per
40-year Life** (3.7× the prototype at 5 iterations), with a plausible range 0.6–2.0 ms.

### 12.2 Assumed configuration

84 candidates (seven years monthly), N = 1,000, four Assumption Sets, two correlations, grid step
$25,000, ceiling $5,000,000; sensitivities: scheduled Social Security, spouse income, one alternate
rules set, parameter uncertainty (each under both correlations); average Available Requirement
$1.2 M and Total $2.5 M; horizon age 95 (Retirement Lives average 36.5 years, factor 0.91);
points below a Requirement cost a quarter of a full point on average (most fail on a replay or
within a few hundred Lives).

### 12.3 Arithmetic

Per (scope, candidate), in units of N full Lives:
- above the Requirements (all pass, ≈ 8% saved by early decision): (5.0 − 1.2)/0.025 + (5.0 − 2.5)/0.025
  = 152 + 100 = 252 → 232;
- below: (48 + 100) × 0.25 = 37;
- full measurement at the Requirements (validation and test, two searches): 4;
- total ≈ 273.

Lives ≈ 16 scopes × 84 × 273 × 1,000 ≈ 367 M, × 0.91 ≈ 334 M forty-year equivalents. At 1.0 core-ms:
334,000 core-seconds = 93 core-hours. Futures, Projection Lives, database writes and the report add
under ten minutes.

**One line: about 11.5 hours on 8 cores at the assumed configuration (range 7–23 h for 0.6–2.0 ms per
Life), half of it the sensitivities; about 7.5 hours if the ceiling is 1.5× the expected Total
Requirement ($3.75 M).** Simultaneous multithreading, if the desktop has it, may take 15–25% off.

The `estimate` command (a Run route, `MonteCarloRoutes.estimate`) runs the deciding set's Projection
Lives and the middle candidate's own units (both correlation values' searches and measurements; a later
candidate's where the middle one is unreachable) as a Run would, on the Run's thread count, and multiplies their wall time by the number of groups,
candidates and variants (sixth build). The sample includes the candidate's agreement (seventh build), which
is nothing where its two values already agree, so a Run whose other candidates need one takes a little longer. Until then it timed one thread and divided by the processor
count, but a candidate unit then kept at most two threads busy: on eight threads it came out about
four times too low. It assumes the sampled candidate is typical, and leaves out the last unit.

§12.2, §12.3 and §12.4 describe the walk over every amount; `build-report.md` §13 has the measured cost now.

### 12.4 Verdict (E-1 as ruled)

Not an escalation yet. The grid's step and ceiling, the search range and N are configuration
(REQ-MC-3.22), and the estimate rests on a stretched prototype. The build:

- implements every exact speedup of §11.4;
- implements `estimate`;
- prints the estimate, and its **warning** when it exceeds 10 hours, from the `estimate` command only. `run`
  does not time an estimate sample before a Run (2026-12-19, slice 14 fix CR-16): that is the
  `estimate` command's job, and the operator runs it before an overnight Run;
- in the end-to-end slice, measures the real per-Life cost on the exemplar and reports the projected
  duration at a reasonable configuration (ceiling about 1.5× the expected Total Requirement, $25,000
  step, N = 1,000, four Assumption Sets, the four sensitivities). Only if that still exceeds 10 hours
  does the build report raise it as an escalation.

### 12.5 Memory: the Projection-Life store's budget, and a measured peak (2026-12-19, slice 14 fix AR-2)

The runner's Projection-Life store is bounded by a memory budget, `MonteCarloProjectionStoreBudgetBytes` in
`appsettings.json`, 8 GB when absent. A residency group's first Projection Life sets how many fit: the budget over that
Life's bytes, counted from its arrays (its Future's series, its tables, its record and its candidate snapshots).
Projection Lives past the count are not kept, and a Retirement Life whose Projection Life is not kept simulates it
again, with the same results (tested at a budget that keeps none). At §I-6's sizes, about 0.5 MB a Projection Life
with 84 candidates, 8 GB holds about 16,000, more than a group's 4,000 (two correlations, two Future sets, N = 1,000),
so a full Run on the desktop keeps every one.

Measured: the exemplar, one Assumption Set (Vanguard), candidate 2031-01, N = 1,000, four threads, Release, in process
(`FiTest.run` on `LifeRunner.create`): peak resident set (`VmHWM`) 477 MB, steady from the first minutes through 62
minutes of simulation, when the measurement was stopped before the Run finished. The test host and the loaded
assemblies are included.

---

## 13. Model version and code version (REQ-MC-13.2, 13.3)

- **Model version:** `ModelVersion.current = { major = 1; minor = 0 }`, a constant in the core's
  `ModelVersion.fs`, beside `PolicyId = { name = "baseline"; version = 1 }` and
  `GeneratorIdentity` (§5.7). Raising the major number when a change alters what a Life does is the
  people's judgment (REQ-MC-13.3, unenforceable). A change to `GeneratorIdentity`, the rules-projection
  arithmetic or any month rule is a major change; a report or storage change is minor.
- **Code version:** the core assembly's `AssemblyInformationalVersion`, which the .NET SDK stamps with
  the git commit (`1.0.0+<sha>`), followed by `; generator=<GeneratorIdentity>`. The Run route
  records it in the Run header and the report prints it. A build from a working tree with
  uncommitted changes is marked by an MSBuild property (`SourceRevisionId` suffixed `-dirty` when
  `git status --porcelain` is non-empty).
- **An empty commit is refused** (AR-21): when the stamped version carries no commit SHA (a build
  without `.git`), `run` and `rerun` fail with `MonteCarloError.CodeVersionUnknown` before
  anything is written, because such a Run could never be reproduced by version.
- `rerun` refuses under a different code version and names the one to check out (§9.4, AR-12).
- By build: 2.0 the estimate plan method, 3.0 the fourth build's rules, 3.1 the bisecting search, 3.2 the agreement
  (minor: only which amounts get Lives changed; the `LifeExactness` hash is unchanged). `ModelVersion.correlationsAgree`
  tells `progress` and the report whether a stored Run's searches agreed.
- The model version stayed 1.0 through the build (build lead, 2026-12-19, slice 14 fix AR-3): it is the first
  release and nothing earlier was stored, so no Run compares across a change made before it, such as the
  unsettled-plan fallback (spec-edits CV-1).
- Results are compared only within a major model version; the report prints both numbers.

---

## 14. Testable seams, by spec area

Every function below is pure (inputs in, value out, no I/O, no clock), so a test can call it on
plain invented inputs. Names are indicative; the implementing agent may refine them.

| Spec area | Seam |
|---|---|
| §2 Start State, 2.4–2.9 | `` convert [StartStateRouteReads] to [StartState] ``; `StartState.create` (each REQ-MC-2.x failure named); `AssetClassMapping.classify`; `BrokerageSale.sell` (average cost, FIFO period, least-gain order) |
| §3 configuration, 3.1 | `MonteCarloConverters.readHouseholdConfig` (unknown and missing items named); `HouseholdConfig.create` |
| §3 working life, 3.4–3.12 | `WorkingLife.step` (one pre-retirement month on a `LifeState`); `Deferrals.forMonth` (limit, order, match, Roth catch-up); `AnnualEmployerContribution.forYear`; `Grants.vest`; `Proceeds.netAfterAllowance` |
| §3 Floor, Loans, rent | `Schedules.floorByMonth`; `Loan.amortisation`; `Schedules.rentByMonth` |
| §4 rules data | `RulesProjection.valueFor rules row year cpiPath`; each named row method |
| §5 Futures | `ParameterConversion.monthly` (5.3 golden value); `ParameterConversion.inflationShockVariance`; `Cholesky.factor` (PSD failure); `LognormalGenerator.Generate`; `HistoricalReplayGenerator.Generate`; `Rng.seed`, `Rng.next`, `Normal.next`, `Gamma.next`, `StudentT.scale` (golden values) |
| §6 a Life | `Life.runProjection`; `Availability.classify`; `Rescale.forRetirement`; `Life.runRetirement` returning the REQ-MC-11.1 record; `LifeState.resetFrom` (Life n after Life m on one state equals Life n on a fresh state, REQ-MC-6.3, AR-14) |
| §7 one month, taxes | `RetirementMonth.step`; `TaxForYear.compute` (federal, NIIT, capital loss, additional taxes); `StateTax.forYear`; `SocialSecurityTaxation.taxable`; `Depreciation.forYear`; `PassiveLoss.apply`; `WagesAloneTax.compute` |
| §7 Social Security | `SocialSecurity.primaryInsuranceAmount`; `SocialSecurity.firstBenefitMonth`; `SocialSecurity.monthlyBenefit` (reductions, credits, spousal, COLA, payable fraction) |
| §8 healthcare | `AcaCredit.forYear`; `Marketplace.premiumForMonth`; `Medicare.premiumsForMonth` (IRMAA tier, rounding); `Hsa.qualifiedPayment` |
| §9 policy | `AnnualPlan.make` (convergence, failure after 100, the ACA-cliff configuration, AR-15); `Funding.fundMonth` (each band's order, caps, REQ-MC-9.8, bankruptcy); `Rmd.minimumFor`; `RothWithdrawal.split` |
| §10 buckets | `Buckets.targets`; `Buckets.arrange`; `Buckets.refill`; `Buckets.assetClassToReduce`; `ForcedEquitySale.check` |
| §1 Funded Ratio | `FundedRatio.annuityVectors`; `FundedRatio.compute` |
| §11 outcomes | the `Life.runRetirement` record; `YearsShort.compute` |
| §12 the test | `PassRule.decide` (counts, early decision); `Grid.amounts` (ceiling always included); `GridSearch.bisect gridSize confirmationCount test` → the tested indices and the one found; `GridSearch.agree` → the index both values passed; `GridSearch.ofDecisions` reads the least amount and the failures above a pass from tested points; `Requirement.combine` (larger of two, unreachable); `PercentileLife.rank`; `ProjectedSplit.compute`; `Replay.qualifies`, `Replay.window` and `Replay.passes` (the configured window, ended at the Horizon); `HouseholdPath.crossings`; `PositionCheck.compute`; `TestShare.failing` (two standard errors) |
| §12 orchestration | `FiTest.run inputs lifeRunner parallelism taskOrder`: the orchestration takes the Life functions (`ILifeRunner`, §3.11) as an argument, so tests drive it with a stub whose outcomes are chosen per (n, candidate, amount) and N small; a stub that fails chosen Lives shows the lowest-indexed failure is named whatever the order (AR-15) |
| §6 determinism (REQ-MC-6.4) | `FiTest.run` with the real `ILifeRunner` on the exemplar at small N: identical results at parallelism 1, at n, and under `Shuffled` orders (AR-14); `Threads.fs` holds eight Lives at a rendezvous to show they run at once |
| §13 | `ModelVersion.current`, `GeneratorIdentity`; the results store's round trip (integrated); `run` then `rerun` stores identical results (form 5, REQ-MC-13.4, AR-14); `rerun` under a different code version refuses, naming it |
| §14 | `Percentile.inclusive` (p = 0, p = 1, interior); `MonteCarloReportWriter.write` on a stored-Run value |

---

## 15. Review disposition

How each finding of `arch-review-design.md` was settled (rulings: `design-rulings.md`).

| Finding | Settled |
|---|---|
| AR-1 run time | Settled by E-1's ruling: configuration, all exact speedups, `estimate`, a warning (not a refusal) over 10 h; escalated only if the measured end-to-end cost at a reasonable configuration exceeds 10 h (§12.4). |
| AR-2 spousal benefit | Not accepted as a fix: E-4 ruled to keep I-35 (pay the smaller) as a flagged least-favourable reading; the reviewer was right that it departed from the spec's words, and REQ-MC-7.2 was edited to match (plan review PR-6; I-35, `flags.md`). |
| AR-3 replay window | Ruled from the spec's text: the window is the configured minimum window from the candidate, ended at the Horizon; I-16 replaced and its clarification rewritten (I-16, REQ-MC-12.7). |
| AR-4 order of work | Accepted: residency groups hold both correlations until every measurement is done; memory revised to 2–3.5 GB; chart Lives re-simulated (§6, §11.2, I-6). |
| AR-5 shared mutable replay cache | Accepted: a replay phase builds every splice and replay result into an immutable table before any scan (§6, §11.2 step 4, I-17). Superseded in the sixth build: a replay runs in the search that tests its amount, and its verdict is that task's own. |
| AR-6 reused LifeState | Accepted: one backing array per state, reset whole from the snapshot by construction; tested (§3.4). |
| AR-7 Funded Ratio healthcare | Literal reading built (month's level × inflation plus medical trend, no age curve, no Medicare switch) and flagged; I-21's age-curve clause and its clarification dropped; timing and monthly discount kept (I-21, §3.9). |
| AR-8 tax treatments as computability | Accepted as flags: I-31 and I-12 reclassified (c), flagged, no configuration change (`flags.md`). |
| AR-9 results routing by convention | Accepted: distinct `ResultsTransaction` type and results-only execute functions; the store never takes `Context` (§2.2, §9.1). |
| AR-10 CLI holds the Run flow | Accepted: flow in `Ui.InterfaceBridge/Routes/MonteCarloRoutes.fs`; the CLI is a thin dispatcher referencing only the bridge; third side approved by the build lead, noted for Hobson (§2.1, §2.2). |
| AR-11 alternate rules keys | Accepted: `rules_version` added to the keys of `projected_split`, `requirement`, `replay_result`; duplicate versions fail validation (§9.2). |
| AR-12 rerun and report of old Runs | Accepted: the Run stores the rules data, alternate rules, Assumption Sets and market history as used, plus code and model version; `rerun` refuses under a different code version, naming it (§7.1, §9.2, §9.4, §13). |
| AR-13 determinism rules as prose | Accepted: `Checks/check-montecarlo-determinism.sh`; golden values on x64 and, where available, ARM64 (§5.2). |
| AR-14 test seams for 6.3, 6.4, 13.4 | Accepted: parallelism and task-order parameters, reuse-equals-fresh test, run-then-rerun test (§6, §14). |
| AR-15 error propagation | Accepted: `MonteCarloError` implementing `IAppError` as the core's foundation; `Result` into slots; lowest-indexed failure named; ACA-cliff plan test (§2.1, §6, I-9). |
| AR-16 bridge references | Accepted: direct references to the core and the results store, base-first order listed (§2.1). |
| AR-17 infinite Funded Ratio | Accepted: `FullyFunded` case; stored as null with a `fully_funded` flag (§3.9, §9.2). |
| AR-18 `completed_at`, bulk naming | Accepted: completion is a separate results operation with its own context's instant; bulk writes named `persistBatch` (§9.3, §9.4). |
| AR-19 grid may skip the ceiling | Accepted: the ceiling is always a grid point (I-3a). |
| AR-20 PERCENTILE.INC at p = 1 | Accepted: returns x_N; pinned by a test (§10). |
| AR-21 empty code version | Accepted: `run` and `rerun` refuse when the stamped version has no commit (§13). |
| AR-22 hard-coded replay yields | Accepted: read from the Historical Assumption Set in the data file (§4.4). |
| AR-23 Migrator default | Accepted: the existing invocation keeps targeting SonOfLeo with no new argument; verified by running it and reported, since no requirement covers the migration tool for a test to cite (§2.2). |
