# Monte Carlo — least-favourable readings the build takes (flags)

Dan's brief for this build says that where the spec seems wrong on law or finance, or leaves a tax
or benefit treatment open, the build takes the reading least favourable to retiring early, builds
it and flags it, without stopping (`design-rulings.md`). This file lists each such reading. The
report names flags 1 to 6 in its "What was filled or assumed" section (design §10), so each Run
says what it assumed. Each is a question for Dan. Flags 2, 3 and 4 were settled on 2026-12-20 (fourth build) and
are no longer taken; see "Settled" at the end. The report now names flags 1, 5 and 6. A change to any of them
alters what a Life does, so it raises the model version's major number (REQ-MC-13.3).

"Less favourable" means: under this reading the Requirement can only be the same or higher, or the
household's chances the same or lower, than under the other reading, all else equal. Where a
reading cuts both ways, the entry says so.

## Class (c) readings

### 1. Roth earnings are never qualified (E-3, design I-34)

- **The spec says:** rules data §5 makes a Roth distribution of earnings qualified (tax-free) only
  when the owner is 59½ and five years have passed since the first Roth contribution (for a Roth
  IRA) or the first designated Roth contribution to the plan. The household configuration
  (spec §3) carries no such year, so the clock cannot be computed.
- **The build does:** treats Roth earnings as never qualified. A withdrawal of Roth earnings is
  ordinary income, and before 59½ it carries the additional tax, so REQ-MC-9.8 never permits it
  before 59½. Contribution basis and conversions follow the rules data's ordering as written.
- **Why it is less favourable:** every withdrawal of Roth earnings is taxed at least as much as
  under any start year; a known start year could only make some of them tax-free. Under the
  baseline Roth is drawn last, so this rarely binds.
- **Would settle it:** each Person's first Roth IRA contribution year and the Roth employer plan's
  first designated Roth contribution year, added to the configuration (§3).
- **Spec:** written into REQ-MC-9.11 (2026-12-18, `spec-edits.md` 21), so tests cite it there.

### 5. The as-of year's wages before the as-of date are taken at the configured salary and bonus (AR-8, design I-12)

- **The spec says:** REQ-MC-7.10 counts the Retirement Date year's wages before the Retirement
  Date in that year's income; the Projection Life starts at the as-of month, so for a Retirement
  Date in the as-of year the wages of the months before the as-of date are never simulated. The
  spec (now, clarified) says they are taken at the configured salary and bonus.
- **The build does:** starts the as-of year's working-life accumulators as if base salary had been
  paid at the configured level (on its effective date and raise) from January 1, and the bonus
  counted if its configured month precedes the as-of month. These wages enter that year's tax, ACA
  income and Medicare income, the deferral limit and the Roth catch-up wage test.
- **Why it is less favourable:** it counts a full year's wages the model cannot see. More income in
  a mid-year Retirement Date's year can only raise its tax, cost it the premium tax credit (a
  cliff), and raise the Medicare surcharge tier two years later; it also uses up deferral room
  earlier, so less is saved.
- **Would settle it:** a configured year-to-date wages figure as of the as-of date.

### 6. The capital loss carryforward is taken as wholly long-term (AR-8, design I-31)

- **The spec says:** REQ-MC-3.21: the configuration gives "the capital loss carryforward", one
  figure. Law keeps a carryforward's short-term and long-term character apart.
- **The build does:** treats the whole carryforward as long-term, so it offsets long-term gains
  first, then short-term gains, then up to the annual limit of ordinary income.
- **Why it is less favourable:** long-term gains are taxed at lower rates (often 0% in the
  brackets the baseline aims for) than short-term gains, which are ordinary income. Offsetting the
  lower-taxed gains first saves the least tax.
- **Would settle it:** a short-term/long-term split of the carryforward in the configuration.

## Computability choices that also fall on the less favourable side

These are class (b) decisions (the spec needed a rule to be computable) where the build, having to
choose, chose the side less favourable to retiring early. They are listed so no less-favourable
choice is hidden; they are not shown in the report.

| Design note | Choice | Why it is the less favourable side |
|---|---|---|
| I-9 | The annual plan's iteration starts from no withdrawal, no tax and no credit (clarified in REQ-MC-9.2). | Near the ACA cliff it reaches the fixed point with the smaller credit first. |
| I-11 | The marketplace age-curve ratio uses the age on each month's first day, re-rated monthly (clarified in REQ-MC-6.5). | Practice rates once a year at the age at the plan year's start; monthly re-rating charges the higher ratio sooner. |
| I-16 (AR-3) | A replay passes or fails on the configured minimum window, ending at the Horizon if that comes first (clarified in REQ-MC-12.7). | Judging at the Horizon instead would make the Funded Ratio leg pass by definition whenever history outlasts the Horizon. |
| I-27 | An active Investment Account with no snapshot on or before the as-of date counts as zero (clarified in REQ-MC-2.1). | Money the Start State cannot see is not counted. |
| Slice 1 R1 | From 2028 the MFJ top IRMAA threshold is projected from its own 750,000 by CPI to the nearest $1,000, not taken as twice the projected single top (written in rules data §10.2, `spec-edits.md` 22). | 750,000 is below 2 × 500,000, so the MFJ top stays lower and a married household reaches the top surcharge sooner. |
| Slice 3 AR-5 | An Investment Account none of whose owners is the primary Person or the spouse is left out of the Start State's Portfolio and named in the report (written in REQ-MC-2.8, `spec-edits.md` S3-1). | Money owned by neither Person, such as a child's custodial account, is not counted as the household's. |
| Slice 5 a | ACA income at or below the lower limit gets no credit (REQ-MC-8.2, `spec-edits.md` Slice 5 a): exactly 138% of the poverty line in an expansion state, and exactly 100% elsewhere. | At exactly the limit the household pays the full marketplace premium rather than receiving the credit, since Medicaid is not modelled. |
| Slice 6 ruling 2 | The match schedule is steps: a deferral percentage earns the employer percentage of the highest schedule point at or below it, with no interpolation (REQ-MC-3.6, `spec-edits.md` S6-2). | A deferral between two points earns the lower point's match, never more. |
| Slice 6 CR-8b | A catch-up that must be Roth (prior-year wages over the threshold) when the employer plan has no Roth account is not made (REQ-MC-3.6, `spec-edits.md` S6-2). | The plan receives only the base limit; the catch-up's tax deferral and growth are lost. |
| Slice 11 S11-1 | A replay start month qualifies per candidate when its history covers the window as cut short at the Horizon (written in REQ-MC-12.7, `spec-edits.md` S11-1). | Near a short Horizon more start months give replays, and every replay must pass, so a candidate has more ways to fail. |
| Slice 8 ruling 1 | A withdrawal of a conversion's taxable amount inside its five taxable years, before 59½, is judged to carry the additional tax, so the order (REQ-MC-9.8) never takes it (written in REQ-MC-9.10, `spec-edits.md` S8-1). | Converted money is locked for five taxable years before 59½, so the Life may go bankrupt with it unspent. |
| Slice 8 ruling 3 | A price-indexed amount charged or received in a month carries that month's own inflation (written in REQ-MC-3.3, `spec-edits.md` S8-3). | Each month's Floor, Lump Sums and healthcare cost one month's inflation more; cuts both ways only for the spouse's income, which counts in its sensitivity alone. |
| Credit cliff CL-1 | Once a plan's expected credit falls to zero from positive in its iteration, it is held at zero for the rest of that plan's iteration (written in REQ-MC-9.2, `spec-edits.md` CL-1). | The plan forgoes a credit the household might get by realising income just above the limit; the year is planned (and its credit share paid) without it, and only December's settlement on actual income gives any credit back. |
| Credit cliff CL-2 | The hold of CL-1 fires only when the plan's expected credit comes out zero after being positive for the second time (positive, zero, positive, zero) in its iteration (written in REQ-MC-9.2, `spec-edits.md` CL-2). | A plan whose iteration crosses the credit limit twice on its way to a fixed point with the credit still forgoes it (e.g. LifeExactness's Life 6 in 2037); the year is planned without the credit, and only December's settlement on actual income gives any credit back. |
| Convergence CV-1 | A plan not converged after 100 iterations takes, among its last 20 iterations, the one with the smallest expected credit, then the largest tax estimate, then the largest planned withdrawal (written in REQ-MC-9.2, `spec-edits.md` CV-1). | The unsettled year is planned with the least credit, the most tax set aside and the most drawn from tax-deferred accounts among the iterations it swung between; the Run counts such plans by Assumption Set in its log. |

## Settled (fourth build, 2026-12-20)

Ruled by Hobson, with Dan holding the decision; each changes what a Life does, so the model version is 3.0
(REQ-MC-13.3). Recorded in `spec-edits.md`, "Fourth build".

| Flag | Ruling | Where the spec says it now |
|---|---|---|
| 2. Spousal benefit, the smaller of two readings | The law's reading: own benefit reduced at the worker rate (42 USC 402(q)(1)) plus the excess of the spousal benefit over own PIA, reduced at the spousal rate (402(q)(3)(B)), never below zero (402(k)(3)(A)). Rules data §8.5 corrected to say the same. | REQ-MC-7.2 |
| 3. Social Security earnings exclude pre-tax deferrals | Pre-tax plan deferrals are added back into the earnings record wherever earnings come from modelled wages (42 USC 409(i)(1); IRC 402(e)(3)). | REQ-MC-3.19 |
| 4. Funded Ratio healthcare, the month's cost for life | The marketplace age curve before each Person's Medicare month, Medicare (Part B, Part D, supplemental) from it; full premium, no credit, no surcharge, grown at expected inflation plus the medical trend. | §1, Funded Ratio |
| Slice 7 ruling 2 (computability table): the rule of 55 never reaches the Roth employer plan | It reaches the designated Roth account in the plan it covers (the Roth employer plan the configuration names for the primary Person's deferrals) and nothing else; its earnings are taxable with no additional tax. | §1, Available funds; REQ-MC-9.3; REQ-MC-9.11 |

The text of the settled entries, as they stood:

### 2. The spousal benefit pays the smaller of two readings (E-4, design I-35)

- **The spec said:** REQ-MC-7.2 and rules data §8.5: a dually entitled Person receives "the larger
  of own and spousal" (the spousal benefit where larger). REQ-MC-7.2 now says what the build does
  (2026-12-18, `spec-edits.md` 20); rules data §8.5 still states the larger-of rule, which the build
  computes as one of the two candidates.
- **The build does:** computes both that rule and the statutory one (42 USC 402(b), (k): own
  benefit plus the excess of half the worker's primary insurance amount over the Person's own,
  each reduced for its own start month) and pays the smaller of the two each month.
- **Why it is less favourable:** the two readings differ in both directions depending on the two
  claiming ages; the smaller of two candidates is never more than either. This departs from the
  spec's original words, as the architecture review said (AR-2); per the build lead's ruling on
  plan review PR-6 the spec was edited to match, so the tests assert this reading under REQ-MC-7.2.
- **Would settle it:** Hobson or Dan confirming which rule REQ-MC-7.2 and the rules data should
  state.

### 3. Social Security earnings in the Retirement Date's year exclude pre-tax deferrals (E-5)

- **The spec says:** REQ-MC-3.19: the primary Person's earnings for the Retirement Date's year are
  that year's wages as REQ-MC-7.10 defines them — base salary *less employee pre-tax plan and HSA
  contributions*, plus bonus and vesting proceeds — capped at the wage base.
- **The build does:** exactly that.
- **Why it is less favourable:** Social Security (FICA) wages include pre-tax 401(k) deferrals, so
  the spec's figure understates that year's earnings, which lowers the AIME and the benefit (or
  leaves them unchanged when the year falls outside the top 35 or wages exceed the wage base
  anyway). Already noted by Hobson; listed so it stays visible.
- **Would settle it:** a REQ-MC-3.19 wording that adds back pre-tax plan deferrals for the earnings
  record (not for REQ-MC-7.10's income).

### 4. The Funded Ratio's healthcare is the month's cost, grown, for life (AR-7, design I-21)

- **The spec says:** §1, Funded Ratio: the flows "start at their levels in the Life in that month
  … healthcare at the month's premiums and costs … Only their growth from the month onward is
  deterministic: … healthcare grows at expected inflation plus the medical trend and is taken at
  full premium, with no premium tax credit and no income-related surcharge".
- **The build does:** the literal words. Each Person's healthcare flow is that Person's
  healthcare in the month (marketplace premium at full price before 65; Medicare Part B and D base
  premiums and supplemental coverage from 65; out-of-pocket) grown from there at expected inflation
  plus the medical trend to the Horizon. No marketplace age curve, no switch to Medicare inside the
  present value.
- **Why it is less favourable:** a Person on the marketplace this month is valued as paying a
  full marketplace premium to the Horizon, which costs far more than Medicare from 65; that raises
  the present value and lowers the ratio, so fewer Lives are Stress-free. It cuts the other way for
  the years before 65 alone, since the age curve's rise from the month's age to 64 is left out;
  over a horizon to 95 the marketplace-for-life term dominates, which is the build lead's ruling.
- **Would settle it:** Dan choosing between the literal reading and the age-curve-and-Medicare path
  the first design proposed (a definitional change to "Funded Ratio").


| Slice 7 ruling 2 | The rule of 55 does not reach the Roth employer plan: the Available-funds definition (§1) names only the plan the configuration names as the primary Person's last, so REQ-MC-9.11's "unless the rule of 55 applies" is never met. Without the policy's rollover (a policy parameter; the baseline rolls), a Roth employer plan is not drawn before its owner is 59½ unless its basis covers its whole balance (`s7-step9-concerns.md`). | Every withdrawal before 59½ is part earnings, taken as carrying the additional tax, so the plan's money stays locked until 59½ and the Life may go bankrupt with it unspent; the spec should drop the branch or say which Roth employer plan it reaches. |
