# Monte Carlo — spec edits for the build (2026-12-18)

The computability clarifications approved in `design-rulings.md` ("The design's proposed spec
clarifications"), written into `Specs/Behavioral/MonteCarlo.md`. Each is the smallest wording
that settles the point, placed in the requirement or term it clarifies and dated 2026-12-18. None
changes a threshold, a policy rule, a tax treatment, or the definition of bankruptcy, stress or
passing. Two later edits (20 and 21, below the table) write least-favourable readings into the spec,
per the build lead's ruling on `plan-review.md` PR-6. The Waived and Unenforceable tables are
untouched. No requirement was added, renumbered
or withdrawn.

| # | Where | The change (text added) | Reason | Design note |
|---|---|---|---|---|
| 1 | §1 Horizon | "A Life's last month is the last that begins before the Horizon birthday." | Which month is a Life's last was open; Years Short and the window's end both count to it. Reworded from the design's first proposal ("the month in which the Horizon birthday falls"), which was wrong for a birthday on the first of a month. | I-22 |
| 2 | §1 Funded Ratio | "The ratio is measured at each month's end, on the flows of the months after it; the nominal rate is applied monthly as (1 + rate)^(1/12) − 1." | The term gives an annual rate and "in a month" without a time within the month; the ratio needs one. The healthcare path is left as the spec words it (AR-7). | I-21 (timing only; its healthcare clause dropped per AR-7) |
| 3 | §1 Percentile Life | "Lives are ranked by countable wealth in today's dollars, each deflated by its own inflation." | Nominal and deflated rankings differ across Lives; every figure the ranking feeds is in today's dollars. | I-20 |
| 4 | REQ-MC-2.1 | "An active Investment Account with no snapshot on or before the date is counted at zero, and the report names it." | The read route omits such an account; the spec did not say what it contributes. | I-27 |
| 5 | REQ-MC-3.11 | "New money in the brokerage buys a holding per asset class." | A target mix is by asset class, but brokerage sales work per holding (average cost, least gain); new money needed a holding to land in. | I-24 |
| 6 | REQ-MC-3.19 | "The primary Person's configured earnings record ends with the year before the as-of year." | The spec assumes earnings from the as-of year on; a configured entry for those years would otherwise be silently overridden. | I-18 |
| 7 | REQ-MC-3.19 | "The configured level is the wage base, or an amount in today's dollars indexed by the wage index and capped at the wage base." | "The configured level" had no stated form other than its default. | I-19 |
| 8 | REQ-MC-3.22 | Fat-tail degrees of freedom: "which must exceed 2". | The Student-t scaling that keeps each series' variance equal to the normal draw's is defined only above 2. Written in 3.22 (where the setting is listed as configuration), since REQ-MC-5.7 is waived. | I-14 |
| 9 | REQ-MC-6.5 | "A Person's age in a month is their age on its first day, except where the rules data says otherwise." | The month is the simulation's step; age-dependent rules needed one age per month. | I-11 |
| 10 | REQ-MC-7.10 | "For the as-of year, wages before the as-of date are taken at the configured salary and bonus." | Months before the as-of date are not simulated, yet a Retirement Date in the as-of year needs the year's wages. Also a least-favourable reading, flagged (`flags.md`). | I-12 |
| 11 | REQ-MC-9.2 (the projection) | "The plan's projection never makes a Life bankrupt: an outflow it cannot fund is left unfunded, and the projection continues." | Bankruptcy is defined on the Life's real months; the projection needed a rule for an unfundable outflow. | I-8 |
| 12 | REQ-MC-9.2 (age bands) | "In a year that holds months of both bands, the planned withdrawal is the larger of the 59½–65 months' need and the bracket fill, within the ACA room." | The 65th birthday falls inside a plan year; the planned amount for such a year was undefined. | I-10 |
| 13 | REQ-MC-9.2 (solving) | "The plan's iteration starts from no withdrawal, no tax and no credit." | Around the ACA cliff the iteration can have two fixed points; its start decides which is reached, so it must be fixed. | I-9 |
| 14 | REQ-MC-9.8 | "When the order is exhausted, sources are drawn in the band's order with caps lifted, then other permitted tax-deferred accounts in REQ-MC-9.13 order, then Roth." | 9.8 names the sources it may reach but not their order. | I-23 |
| 15 | REQ-MC-9.9 | "RMDs begin at the Retirement Date." | A spouse could reach RMD age while the primary Person works; working life is not modelled. | I-29 |
| 16 | REQ-MC-11.1 | "The results database keeps each Life's record where the report uses it, and aggregates elsewhere." | A Run simulates hundreds of millions of Retirement Lives; storing every yearly record would be terabytes. The Life still returns its whole record. | I-32 |
| 17 | REQ-MC-12.4 | "When the Projected Split is zero, the Total Requirement's tested pairs are wholly available." | The Projected Split's proportion is undefined when both its parts are zero. | I-4 |
| 18 | REQ-MC-12.7 | "The window is the configured minimum window, from the candidate; it ends at the Horizon if that comes first. The Life lives on past it for the records, but passes or fails on the window." | The requirement names a "configured minimum window" and then judges "within the window" and "at the window's end" without fixing which span. Ruled from the spec's text (AR-3); the literal and stricter reading, under which the Funded Ratio leg is never vacuous. | I-16, replaced per AR-3 |
| 19 | REQ-MC-12.12 | "The alternate-rules sensitivity has its own Projection Lives and Projected Split." | An alternate rules set changes working-life limits, so reusing the current set's Projection Lives would mix rules. Approved explicitly in the rulings. | I-33 |

## Least-favourable readings written into the spec (plan review PR-6, 2026-12-18)

The spec is the authority the tests are written from, so a reading the build takes where the spec
seems wrong in law, or leaves a treatment open, is written into the requirement it changes; the test
then asserts what the build does. Each edit carries a *Why* in the spec saying it is the least
favourable reading pending Dan's ruling. Both remain flags (`flags.md` 1 and 2).

| # | Where | The change | Reason | Design note |
|---|---|---|---|---|
| 20 | REQ-MC-7.2 | "the spousal benefit where larger" becomes "the spousal benefit", and added: "A Person entitled to both receives the smaller of the rules data's larger of own and spousal benefit, and own benefit plus the reduced excess of half the worker's primary insurance amount over own." | The rules data's rule and the statutory one (42 USC 402(b), (k)) differ in both directions; the build pays the smaller (E-4). Without the edit a test named REQ-MC-7.2 would assert against its requirement (PR-6). Changes a benefit treatment: a question for Dan. | I-35 |
| 21 | REQ-MC-9.11 | "Roth earnings are never treated as qualified: earnings withdrawn are ordinary income and carry additional tax before 59½ (from a Roth employer plan, unless the rule of 55 applies)." | The configuration holds no first Roth contribution year, so the five-year clock cannot be computed; the spec left the treatment open (E-3). Fixes a tax treatment: a question for Dan. | I-34 |

## Proposed but not applied

| Design note | Why not |
|---|---|
| I-16's first clarification ("A replay's window runs from the candidate to the earlier of the end of history and the Horizon") | Replaced by edit 18 per AR-3. |
| I-21's healthcare clause ("Healthcare in the Funded Ratio follows the age curve and Medicare entry …") | Dropped per AR-7: the spec's literal words are built and flagged (`flags.md`). |
| I-25 (the bucket algorithm "if Hobson wants it in the spec") | Not a proposed wording, only an offer. REQ-MC-10.2, 10.3, 2.9 and 9.13 already fix each choice the algorithm makes; it stays in the design (§3.8). |

## Rules data edits from the slice 1 rulings (2026-12-18)

Written into `Specs/Data/MonteCarloRules.md` per the build lead's rulings R1–R3 on slice 1
(`/tmp/mc/s1-rulings.md`). The rules version stays 2027.1: no value law set changes. The derived
`rules-2027.1.json` carries the document's new SHA-256, and `check-montecarlo-data.sh` passes.

| # | Where | The change (text added) | Reason | Ruling |
|---|---|---|---|---|
| 22 | Rules data §10.2, Threshold projection | "The MFJ top is not twice the single top: from 2028 it is projected from its own 750,000 by CPI, rounded to the nearest $1,000." | The section said MFJ = 2× single and that the top was CPI from 2028, without saying whether the MFJ top (750,000, not 2 × 500,000) follows the single top. Projecting its own lower figure is the less favourable reading (a lower threshold brings the surcharge sooner); flagged in `flags.md`. | R1 |
| 23 | Rules data §8.4 | "Months of those twelve before the as-of date grow at the configured as-of inflation rate, as for every row (REQ-MC-4.3)." | The COLA states its own period (twelve months to September), so REQ-MC-4.3's general stand-in for months before the as-of date did not plainly reach it. | R2 |
| 24 | Rules data Conventions | "**Rounding** where a row states none: a projected value is kept to the cent, except every Medicare premium (the Part B standard premium and the Part D base beneficiary premium), which goes to the nearest $0.10. The poverty guidelines go to the nearest $10 and the wage index to the cent, as their rows say. Rounding to the nearest step takes a half step up, as every tie a row here states does." | Several rows (the Medicare amounts, the IRMAA surcharges) state no rounding; the Part D base premium was rounded to the cent while the Part B premium went to $0.10 (REQ-MC-8.4 treats both as premiums). Ties: the rules data's stated ties (bend points, wage base) round up, so one half-up mode serves every nearest rounding (review CR-6). | R3 |
| S3-1 | REQ-MC-2.8 | "An Investment Account none of whose owners is the primary Person or the spouse is not the household's money: it is left out of the Portfolio, needs no kind, and the Run's report names it. (2026-12-18)" | Slice 3 review AR-5: a taxable account owned by a third person (a child's custodial account) was folded into the brokerage, and nothing could exclude it. Leaving it out is the less favourable reading (less Portfolio); flagged in `flags.md`. The report line is slice 13's. | Slice 3 fixer rulings, AR-5 |
| Slice 5 a | REQ-MC-8.2, the lower limit (2026-12-18) | "At or below the rules data's lower limit (in a state the rules data records as a Medicaid expansion state, Medicaid eligibility) there is no credit either" (was "Below ... (in a Medicaid expansion state, ...)") | The rules data (§9.3) puts the Medicaid line at "up to 133% ... plus a 5-point disregard: 138%", so income of exactly 138% is Medicaid-eligible; and whether the state expanded Medicaid is the rules data's (§7.1), not an input. Applied to both limits, which is the less favourable reading at exactly 100% in a non-expansion state too; flagged in `flags.md`. | Slice 5 fixer ruling (s5-failures) |
| Slice 5 b | REQ-MC-8.2 and REQ-MC-8.4, when Medicare begins (2026-12-18) | REQ-MC-8.4: "From the month a Person attains 65 by the rules data's rule (the day before the 65th birthday: for a Person born on the 1st, the month before the birthday month; otherwise the birthday month), a Person is on Medicare"; REQ-MC-8.2: marketplace coverage runs "until the month a Person's Medicare begins (REQ-MC-8.4)" | Medicare Part A and B begin in the month a Person attains 65, the day before the birthday (42 CFR 406.21, 407.25; rules data §8.5 "Attaining an age"). Under the age on the month's first day (REQ-MC-6.5) Medicare began a month late, charging an extra month of marketplace premium. This is REQ-MC-6.5's "except where the rules data says otherwise". The HSA's "from the 65th birthday" (REQ-MC-8.7) is unchanged. | Slice 5 fixer ruling (review CR-2) |

## Slice 4 fixer rulings (2026-12-18)

Computability clarifications of REQ-MC-7.7 from the slice 4 fixer rulings (`/tmp/mc/s4-fix.md`):
the build follows law where the requirement says only "the net investment income tax" and "the
capital loss limit and carryforward". Each is the more favourable side to retiring early only because
law is; none is a least-favourable reading, so none goes in `flags.md`.

| # | Where | The change (text added) | Reason | Ruling |
|---|---|---|---|---|
| S4-1 | REQ-MC-7.7 | "(on net investment income as law defines it)" after "the net investment income tax", and the date. | An allowed net capital loss (up to 3,000) reduces net investment income (Treas. Reg. 1.1411-4(d)); the build had floored the net gain term at zero (`s4-failures.md`). | s4 failures |
| S4-2 | REQ-MC-7.7 (same words as S4-1) | none beyond S4-1 | An allowed rental loss nets into net investment income (Treas. Reg. 1.1411-4(f); Form 8960 line 4a); the design and business description had said "when positive" (review CR-2). | CR-2 |
| S4-3 | REQ-MC-7.7, "the capital loss limit and carryforward" | none | The carryforward is used up only by the lesser of the year's 3,000 deduction and adjusted taxable income (26 USC 1212(b)(2)); the build had always used up the full deduction (review CR-3). | CR-3 |

## Slice 6 fixer rulings (2026-12-18)

Clarifications from the slice 6 rulings (`/tmp/mc/s6-rulings.md` 1–6, binding) and the fixer rulings on the slice 6
review (`/tmp/mc/s6-fix.md`). The least-favourable readings among them are also in `flags.md`.

| # | Where | The change (text added) | Reason | Ruling |
|---|---|---|---|---|
| S6-1 | REQ-MC-3.5 | "Before its effective date, base salary is the configured amount: no raise is applied backwards." | The spec said only that the raise is applied each January after the effective date. | s6 ruling 4 |
| S6-2 | REQ-MC-3.6 | Roth deferrals go to the named Roth employer plan and add to its basis; the match schedule is steps (highest point at or below), the bonus deferral earns no match; a band includes its lower bound and excludes its upper, age and service in completed whole years on January 1; in the bonus month salary deferrals count before the bonus deferral; prior-year wages for the Roth catch-up test are the base salary paid plus that year's bonus and vesting proceeds, gross (for the year before the as-of year, the configured base salary in force plus that year's bonus); a catch-up that must be Roth with no Roth account is not made. | The requirement left each of these open; the build needed one rule for each to be computable. The prior-year wages had been built two ways (review CR-7); the bonus deferral's match and the catch-up with no Roth account were settled silently in code (review CR-8 a, b). | s6 rulings 1, 2, 3; review CR-7, CR-8 a, b |
| S6-3 | REQ-MC-3.7 | The HSA employer amount is in today's dollars, indexed by consumer prices to January 1 of each year after the as-of year (the as-of year's is the configured amount), and fixed within the year. | "Paid in twelve equal monthly parts" cannot hold if the amount is indexed month by month (review CR-3). | review CR-3 |
| S6-4 | REQ-MC-3.10 | The allowance is indexed to January 1 of each year by consumer prices from the as-of date (for the as-of year, by the as-of rate back from the as-of date); proceeds paid in the as-of year before the as-of date count against that year's allowance. | "Indexed by consumer prices" did not say to which date, nor how the as-of year's allowance and its earlier proceeds are treated. | s6 ruling 5 |
| S6-5 | REQ-MC-6.1 | The earnings record recorded at a candidate is every completed year and the current year's wages so far; the as-of month is simulated whole. | "The Social Security earnings record to date" and the as-of month's partial month were open. | s6 ruling 6 |
| S6-6 | REQ-MC-7.10 | "employee pre-tax plan contributions and contributions to the primary Person's own HSA" (was "employee pre-tax plan and HSA contributions"). | The build had subtracted contributions to an HSA the spouse holds from the primary Person's wages (review CR-8 d). | review CR-8 d |

## Slice 11 fixer rulings (2026-12-18)

| # | Where | The change (text added) | Reason | Ruling |
|---|---|---|---|---|
| S11-1 | REQ-MC-12.7 | "whose history covers at least that candidate's window (below)" (was "the configured minimum window"); and "A start month qualifies per candidate: its history need cover only the window as cut short at the Horizon. (2026-12-18)" | The window already ended at the Horizon if sooner; the qualifying rule still asked for the full configured window, so a start month whose history covered the cut window gave no replay (`s11-failures.md`). Least-favourable reading: more replays, each able to fail a candidate; flagged in `flags.md`. | Slice 11 rulings 1; fixer ruling on s11-failures |
| S11-2 | REQ-MC-12.6 | "by more than two of its own standard errors (*p* the test share). (2026-12-18)" | Which share's standard error was meant was open; it is the test share's own, √(*p*(1 − *p*)/N). The build already did this. | Slice 11 rulings 2 |
| S11-3 | REQ-MC-14.1 | "(none, not zero, when no Life is bankrupt) (2026-12-18)" after "the median Years Short among bankrupt Lives" | The median of no values is undefined; reporting zero would read as "bankrupt Lives fell short by nothing". The build already gives none. | Slice 11 rulings 3 |

## Merge of slices 6, 11 and 12: follow-ups (2026-12-18)

| # | Where | The change (text added) | Reason | Ruling |
|---|---|---|---|---|
| M6-1 | REQ-MC-3.6 | "In the as-of year, the deferrals made before the as-of date count against that year's limit: each month of the year before the as-of month (the as-of month is simulated whole, REQ-MC-6.1) is taken as paid at the configured base salary in force, with the configured pre-tax, Roth and bonus deferral percentages, in date order as above. (2026-12-18)" | The limit is per calendar year, but the Life starts at the as-of month; the spec did not say what of the as-of year's limit was already used. The build already did this (`InitialState.accumulateBeforeAsOf`); tests in `WorkingLife.fs` pin the pre-tax and Roth cases. | build lead, merge brief |

## Slice 7 fixer rulings (2026-12-18)

| # | Where | The change (text added) | Reason | Ruling |
|---|---|---|---|---|
| S7-1 | REQ-MC-10.4 | "Which asset class is reduced is the bucket's whatever class it spends: while the bucket rule spends cash, an equal value of cash is exchanged for stocks in the same way, as far as the tax-deferred accounts' cash holdings allow. (2026-12-18)" | The requirement described the mirroring exchange only for bonds; its principle ("which asset class is reduced is the bucket's") covers cash too. The build already mirrored cash (`s7-failures.md`). | Slice 7 fixer ruling on s7-failures |
| S7-2 | REQ-MC-9.11 | "Among Roth accounts the order draws Roth IRAs before Roth employer plans; within a kind, the older owner's accounts before the younger's; within a kind and owner, the larger balance first. (2026-12-18)" | The spec gave no order among Roth accounts (REQ-MC-9.13 covers only tax-deferred ones); the build already used this order, which mirrors REQ-MC-9.13 (review AR-4). | Slice 7 fixer ruling AR-4 |

## Slice 8 fixer rulings (2026-12-18)

| # | Where | The change (text added) | Reason | Ruling |
|---|---|---|---|---|
| S8-1 | REQ-MC-9.10 | "is judged to carry the rules data's additional tax, so REQ-MC-9.8 never takes it (2026-12-18)" in place of "carries the rules data's additional tax" | A withdrawal the order may take must be known to carry no additional tax; a conversion's taxable amount inside its clock before 59½ is taken as carrying it, so it is never a REQ-MC-9.8 source. The build already did this. | Slice 8 rulings 1 |
| S8-2 | REQ-MC-9.10 | "within the five taxable years beginning with the conversion year (rules data §2) (2026-12-18)" in place of "within five years of it" | "Five years" was open between sixty months and taxable years; the law (rules data §2) counts taxable years from January 1 of the conversion year. The build already did this. | Slice 8 rulings 2 |
| S8-3 | REQ-MC-3.3, REQ-MC-7.5 | REQ-MC-3.3: "A price-indexed amount charged or received in a month (a Floor Line, a Lump Sum before or after the Retirement Date, a healthcare premium, supplemental coverage or out-of-pocket cost, the spouse's income) is grown by the Life's cumulative inflation from the as-of date through that month, the month's own inflation included. (2026-12-18)"; REQ-MC-7.5: "through the month charged (REQ-MC-3.3). (2026-12-18)" | Which month's inflation a month's charge carries was open; the build grew every such amount to the month's start, one month's inflation short (`s8-failures.md` 1 and 2). One convention for every indexed amount (review AR-2). | Slice 8 rulings 3; fixer ruling on s8-failures 1 and 2 |
| S8-4 | REQ-MC-7.10 | "are the configured base salary less the modelled pre-tax plan and HSA deferrals, plus any bonus paid in those months; vesting before the as-of date is not known and is not counted" in place of "are taken at the configured salary and bonus" | The deferrals before the as-of date are modelled (REQ-MC-3.6) and lower the wages as after it; no vesting record before the as-of date is configured. The build already did this. | Slice 8 rulings 4 |
| S8-5 | REQ-MC-3.12 | "The amount is in today's dollars (REQ-MC-3.3), indexed as configured from the as-of date. (2026-12-18)" | The stream's dollars and its indexation's start were not stated. | Slice 8 rulings 5 |
| S8-6 | REQ-MC-9.10 | "The conversion parameter is a schedule by year: for each year it names, the amount to convert that year, in that year's dollars; a year it does not name converts nothing. (2026-12-18)"; "(its schedule names no year)" after "off" | One switch for every year could not say "converts in a year when the parameter says so" (`s8-failures.md` 4). The configuration's `policy.rothConversions` is now a map of year to amount; the baseline's is empty. | Slice 8 fixer ruling on s8-failures 4 |
| S8-7 | REQ-MC-9.9 | "A Person reaches the RMD age, and each year's age for the divisor, on the birthday itself (as the IRS counts it, not the day before). In the Retirement Date's year the prior December 31 balance is the Projection Life's, multiplied by the account's rescaling factor (REQ-MC-6.2). (2026-12-18)" | The build counted RMD ages by Social Security's day-before rule (a Person born on January 1 a year early, review CR-1), and used the balance at the Retirement Date in its year (`s8-failures.md` 3). Both fixed. | Slice 8 fixer rulings CR-1 and s8-failures 3 |
| S9-1 | REQ-MC-9.2 | "Between 59½ and 65, as from 65 (REQ-MC-9.5), what the outflows do not use of a month's planned part is reinvested in the brokerage. (2026-12-18)" | The spec said what becomes of the unused planned part only from 65 (`s9-step9-concerns.md` C-8); the build already reinvested it between 59½ and 65 too. | Slice 9 fixer ruling C-8 |
| S9-2 | Rules data §8.4 (`MonteCarloRules.md`, `rules-2027.1.json`) | The enacted cost-of-living adjustments effective December 2000 to December 2024 added to the table and to `socialSecurity.cola`, each by the year it is effective with December's benefit (the table's own convention), from SSA's Office of the Chief Actuary's table (ssa.gov/oact/cola/colaseries.html), read 2026-12-19; a Person whose eligibility year (or indexing year) comes before the data's first year is refused when the Run starts (`SocialSecurityYearBeforeRulesData`). The other series an eligibility or indexing year reaches already reach back: the wage index from 1951, the wage base from 1937, the bend points derived from the wage index. | The COLA row began in 2025, so every Person first eligible before 2025 failed at their first benefit month (`s9-step9-concerns.md` C-1; review: a data defect). | Slice 9 fixer ruling C-1 |
| CL-1 | REQ-MC-9.2 *Solving* | "If the expected credit, having been positive, comes out zero in a later iteration (the year's income crossing a limit of REQ-MC-8.2 back and forth), it is held at zero for the rest of the iteration. (2026-12-19)" | As written the iteration has no fixed point when the credit moves the year's income across a limit: with the credit the year's sales fall to or below the lower limit (no credit), without it they rise above (a credit), so the plan failed the Run in about half of the sampled exemplar Lives (`speed-pass.md` §2). The tax estimate and planned withdrawal go on iterating with the credit held; the year's actual credit is still settled on its actual income. | Build lead's credit-cliff ruling (2026-12-19) |
| CL-2 | REQ-MC-9.2 *Solving* (amends CL-1) | "If the expected credit comes out zero after being positive for the second time (positive, zero, positive, zero: the year's income crossing a limit of REQ-MC-8.2 back and forth), it is held at zero for the rest of the iteration; a single zero iteration followed by a positive credit again is not held. (2026-12-19)" | CL-1 held the credit on any zero after a positive iteration, including a transient pass the damped pace started that the iteration would have left again for a fixed point with the credit (`speed-pass.md` §6). The hold now fires only on a real flip-flop. | Build lead's credit-cliff ruling, round 2 (2026-12-19) |
| S10-1 | REQ-MC-6.2 | "…the locked amount enters the primary Person's employer plan at its configured target mix if that plan is locked at *m*, otherwise the first locked account (2026-12-19)." | With the rule of 55 the primary employer plan can be available at the Retirement Date; putting the locked amount there made the Life hold a different available/locked pair from the one the FI test tested (slice 10 review AR-1). | Slice 10 fixer ruling AR-1 |
| S10-2 | §1 Funded Ratio | "Social Security is the payable benefit (REQ-MC-7.3; the scheduled benefit in the scheduled-benefits sensitivity, REQ-MC-12.12, 2026-12-19)" | REQ-MC-12.12 replaces payable with scheduled benefits for that sensitivity's Lives; the Funded Ratio's definition still named payable only (slice 10 review CR-2). | Slice 10 fixer ruling CR-2 |

## Plan convergence, round 3 (2026-12-19)

| # | Where | The change (text added) | Reason | Ruling |
|---|---|---|---|---|
| CV-1 | REQ-MC-9.2 *Solving* | "A plan that has not converged after 100 iterations does not fail the Run: it takes, among its last 20 iterations, the one with the smallest expected credit, then the largest tax estimate, then the largest planned withdrawal, and the Life is counted as having an unsettled plan. The Run counts the unsettled plans in each Assumption Set and writes the counts to its log. (2026-12-19)" in place of "A plan that has not converged after 100 iterations fails the Run, naming the Life and the year." | The Run cannot complete otherwise: the slice 14 smoke Runs failed in 3 of 4 tiny exemplar Runs, and a few plans in tens of thousands still do not settle within 100 iterations after the solver's fix (`speed-pass.md` §8). | Build lead's convergence ruling, round 3 (2026-12-19) |
| CV-1 note | REQ-MC-9.2 *Solving* (no text change) | Accepted deviation from the convergence ruling's "every plan that converges today must give the same result": 7 plans of about 748,000 in the harvest, which converged only after pass 80 on the old path, now converge sooner on the late path, to a point that also passes the $1 test, so within $1 either way of the old result but not to the same bits. Every benchmark Life is unchanged (`speed-pass.md` §8). | Raising `fullyRelaxedFrom` above 97 to keep those 7 bit for bit would leave M1–M3's swings less room to settle within 100 passes. | Build lead, slice 14 fixer ruling CR-7 (2026-12-19) |
