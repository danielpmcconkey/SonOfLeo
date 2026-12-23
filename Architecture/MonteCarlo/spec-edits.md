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

## Follow-up build: plan method, save as you go, candidate months (2026-12-19, branch `montecarlo-build-2`)

Dan's rulings of 2026-12-19 (the follow-up brief) added text to REQ-MC-9.2, 3.22 and 12.1 and three new requirements,
REQ-MC-13.6 to 13.8, worded as the brief gave them. The build's clarifications of how to compute what that text means
are dated 2026-12-19 in the spec and listed here apart from Dan's text. None changes a threshold or the definition of
bankruptcy, stress or passing. The Waived and Unenforceable tables are untouched.

| # | Where | The change | Reason | Source |
|---|---|---|---|---|
| F-1 | REQ-MC-9.2 *Method* | The plan's method is configured, `estimate` (default) or `projection`; everything else in 9.2 applies under both. The old *The projection* paragraph is kept word for word as the `projection` method. | Dan: the projection is overkill for the Monte Carlo; keep it behind a setting. | Dan's ruling, brief Change 1 |
| F-2 | REQ-MC-9.2 *The estimate* | The estimate's five bullets (outflows, income, brokerage sales, the year's income, two age bands). | As F-1. | Dan's ruling, brief Change 1 |
| F-3 | REQ-MC-3.22 | Adds the annual plan's method and the candidate months to what is configuration. | As F-1 and F-8. | Dan's ruling, brief Changes 1 and 3 |
| F-4 | REQ-MC-9.2 *How the estimate computes these* | The outflows also hold the tax estimate's instalments and are not reduced by the expected credit; nothing the HSA pays from 65 is taken off. | The brief lists the required outflows but not the tax, which the month rules charge as an outflow; leaving it out, or taking the credit or the HSA's payments off, would plan fewer sales and less income. **Least favourable.** | Build |
| F-5 | REQ-MC-9.2 (same) | Investment income in the months after the plan's first (whose growth has happened); brokerage stocks as qualified dividends, bonds and cash as interest, household cash at the expected cash return; tax-advantaged accounts' income is not the year's income. | "For the months remaining" was open on the plan's first month, and on which accounts' income is taxed. Matches the month rules (REQ-MC-7.1 step 1). | Build |
| F-6 | REQ-MC-9.2 (same) | What the brokerage cannot meet is counted as a tax-deferred distribution; refill only when the expected path is at its Equity Peak in December, on a copy of the state at the plan's start, its sale within the room the cap leaves, its gains those the sale realises; RMDs not met by the planned withdrawal in December; a conversion at the plan's start. | The brief gives the band's order for sales but not what is drawn once the brokerage is empty; an ordinary-income draw is the **least favourable** source. The refill's room is counted in gains, which need the lots it sells. | Build |
| F-7 | REQ-MC-9.2 (same) | The income still planned, seen from each month, is each month's own share of the estimated planned income; sales and draws beyond the planned withdrawal are not planned. The benchmark premiums the credit is figured on are those of the remaining months. | The room rule needs income still planned month by month, which the estimate has only as totals; the split follows the projection's definition of planned income. | Build |
| F-8 | REQ-MC-12.1 | Candidates are the first of each month from search start to end whose month of the year is in the configured candidate months (default all twelve); every rule speaking of candidates speaks of these, adjacent ones in date order; at least one month number 1–12, none twice. | Dan: a quarterly full Run and a weekly shorter one. The last two sentences are the build's, so a configuration that names no month or month 13 fails the Run. | Dan's ruling, brief Change 3; build |
| F-9 | REQ-MC-13.6 | New: save as you go, resume by id, identity with the uninterrupted Run, refusal on other inputs or code, report only when complete. | Dan: "we also want it to save as you go". | Dan's ruling, brief Change 2 |
| F-10 | REQ-MC-13.6 (sub-bullet) | The measurement at a Requirement and the present-position test under one correlation value are units; the Projected Split and Projection Lives are stored with a set's first unit; results spanning candidates are computed after the last unit; a resume keeps the id, reads its inputs from the stored Run, and refuses when they no longer match the header's fingerprint. | A Requirement is the larger of the two correlation values' least passing amounts (REQ-MC-12.4), so its measurement cannot belong to either value's candidate unit. With the inputs read from the stored Run (as a re-run reads them), "the inputs differ" can only mean the stored inputs were altered, which the fingerprint catches; reading the books again on resume would refuse every Run resumed after the books were updated. | Build |
| F-11 | REQ-MC-13.7 | New: `progress <run-id>` and `--json`. | Dan: preliminary results as trends. | Dan's ruling, brief Change 2 |
| F-12 | REQ-MC-13.7 (sub-bullet) | A one-correlation Requirement is that value's least passing amount, its shares its grid point's (early-decided points count the Lives they ran); the measured figures replace them once measured; hours left are the remaining units' Lives at the stored seconds per Life. | Before both correlation values are done there is no Requirement as 12.4 defines it; the provisional figure needed a definition. | Build |
| F-13 | REQ-MC-13.8 | New: coarse-to-fine order. | Dan: see the curve's shape within the first day. | Dan's ruling, brief Change 2 |
| F-14 | REQ-MC-13.8 (sub-bullet) | Counting from the first configured candidate; the other sets in configured order; the sensitivities in REQ-MC-12.12's order, each first then second correlation value; a measurement runs once both values' units are stored; a present-position unit after its set's units under that value. | "Every 12th" needed a start, and the order of the units F-10 adds needed a place. | Build |

### Rulings on the test agent's spec findings (step 9 before Src; `names/f2-names.md` F2-1 to F2-6)

| # | Finding | Ruling and spec change |
|---|---|---|
| F2-1 | Do the refill's gains enter the tax estimate, and so the planned withdrawal? | Yes: they are income of the year for the tax estimate and the credit; only the ACA room for the planned withdrawal is figured without them (as the projection does). Spec text added. The committed name "the planned withdrawal is the same with or without the refill" is aimed wrong; renamed at step 9 to the room claim. |
| F2-2 | Split of the need between two bands: by each band's own outflows, or by months? | By months: each band's share is the need times its months over the plan's months. Spec text added. |
| F2-3 | Header complete at the last unit, yet results spanning candidates come after it. | The results spanning candidates are the Run's last unit; the header records the Run complete when it is stored. Spec text changed. |
| F2-4 | Coarse to fine outside the deciding set's first correlation value. | It applies under every set, sensitivity and correlation value. Spec text added. |
| F2-5 | A search range with no configured month. | Fails the Run before any Life. Spec text added. |
| F2-6 | Resume of an unknown id or of a complete Run. | Refused, as is a failed Run. Spec text added. |

### Rulings at step 9 and 11 on the plan-method and candidate-month tests (`names/f2-names.md`, "Step 9 and 10")

| # | Finding | Ruling |
|---|---|---|
| F2-S11-1 | The Projection Life records every month from the search start, not only configured candidates. | Not a defect in what REQ-MC-6.1/11.1 ask: the record holds each candidate's state and figures; that it also holds the months between is how it is stored (and is what the default, all twelve months, needs anyway). The test was renegotiated to the record at each configured candidate; "and of no other month" and the length checks dropped. Seen to fail after the rewrite. |
| F2-C2 | A draw beyond the brokerage before 59½ is counted as ordinary income with no additional tax. | Stands: the order never takes a withdrawal carrying additional tax (REQ-MC-9.8). Spec text now says so. |
| F2-C3 | The RMD top-up is figured against every estimated tax-deferred draw, the spec said "the planned withdrawal". | The Src is right (any tax-deferred withdrawal counts toward an account's minimum, REQ-MC-9.9); spec wording corrected. |
| F2-C1, C4–C6 | Test-design notes. | Accepted as the test agent wrote them. |

### Rulings at step 9 and 11 on the save-as-you-go tests (`names/f2-names.md`, F2-S11-2 to F2-S11-4, F2-T1, F2-T2)

| # | Finding | Ruling |
|---|---|---|
| F2-S11-2 | After a resume, the first unit of a group whose first unit was already stored counted the group's regenerated Projection Lives in its `run_unit.lives`, so the unit rows differed from the uninterrupted Run's. | Src defect, fixed: a group's Projection Lives count with the unit that stores them. Projection Lives a resume runs again count only in that execution's total Lives. No test change. |
| F2-S11-3 | The hours left cannot be the remaining units' actual Lives, which are unknown until they run. | Spec gap. REQ-MC-13.7 now says how they are estimated: each remaining unit's Retirement Lives at the mean of the stored units of its kind, plus 2 × 2 × N Projection Lives for each set whose Projection Lives have not yet run. Src follows it (Projection Lives no longer inflate the kind means). The test was renegotiated to that rule. |
| F2-S11-4 | A set's Projected Split was printed only inside a finished candidate's entry, and another test requires that an unfinished candidate has no entry. | Both stand. Progress now reports each set's Projected Split at every candidate in a section of its own (JSON `projectedSplits`). REQ-MC-13.7 says so. The test was renegotiated to read that section. |
| F2-T1 | The header is marked Completed in its own step just after the last unit is stored. | Kept. It is what lets a Run be stopped after its last unit and before it is marked complete (the brief's k = last), and a resume of such a Run stores nothing and marks it complete. |
| F2-T2 | A Run asks again for scan Lives when it measures that amount. | Accepted as the test agent checked it (counts, not request sets). |
| (none) | Replays at a candidate ran under both correlation values once the Run became units, so REQ-MC-12.7's "one replay Life for each candidate, tested pair and Assumption Set" broke (found by existing tests). | Src fixed before the tests: replays run once, under the first value; the second value's candidate unit reads which grid amounts failed on replay from the first's, and its present-position unit reads the replay verdict. |

### Code and architecture review of the follow-up (2026-12-19)

| # | Finding | Ruling |
|---|---|---|
| CR2-1 | Making the estimate the default changes what a Life does, but the model version stayed 1.0 (REQ-MC-13.3). | Raised to 2.0. |
| CR2-2 | Nothing stops two processes working on one Run: a resume of a Run still running would collide with it and mark it Failed. | Not fixed in code: holding a lock for a Run's whole life needs a connection the data access layer does not offer. Documented (Src/README: do not resume a Run still running) and put to Dan in the build report. |
| CR2-3 | The estimate counted the whole tax estimate as outflow; only the instalments in the plan's months are paid, and a Horizon before December cuts them. | Fixed: instalment × the plan's months. |
| CR2-4 | The estimate's per-month brokerage sale for the tax-deferred-first band ignored what the earlier band had sold. | Fixed. |
| CR2-5 | A unit order with no runnable unit threw. | Fixed: a typed error. |
| CR2-6 | On a resume, a unit's seconds included regenerating Projection Lives its Lives did not count. | Fixed: those seconds are left out, and `run_unit` now keeps Projection Lives in a column of their own (`projection_lives`), so nothing infers them. |
| CR2-7 | REQ-MC-13.7 said the set's Projected Split is reported "apart from the finished candidates". | The words dropped: every candidate's split is in the split section. |
| CR2-8 | REQ-MC-13.6 makes the replays at a Requirement a unit of their own; the build runs them with the first value's measurement. | Spec follows the build: they run once, with the first correlation value's measurement unit. Wording changed. |
| CR2-11 | The plan method is recorded as a policy parameter named `annualPlanMethod.<method>` = 1. | Kept: a stored policy is a list of named numbers, and the method's name has to be in it for the record and the fingerprint. |
| CR2-12, 13 | A Run without a fingerprint got the "not running" message; unit stores were audited as Run completion. | Own error (RunNotFingerprinted); own audit action (MonteCarloUnitStore). |
| CR2-14 | New source comments carried REQ traceability tags, which the project retired. | Removed. |
| CR2-15 | Unit outputs are kept in memory for the whole Run. | Left: no worse than before; noted. |
| AR2-1 | The core started its own stopwatch; the core has no clock. | Fixed: the caller passes the clock in. |
| AR2-2, 3 | The progress view's hours-left estimate sat in the bridge and read the unit's kind from its name. | Moved to the core (`Estimate.hoursLeft`); kinds come from the unit's key. The figures read from grid points stay in the converter, which reads stored rows into the view. |
| AR2-4, 5, 7 | Progress rendering in the routes; the fingerprint in the routes; RunUnit without `persistBatch`. | Moved to `ReportWriters/MonteCarloProgressWriter.fs`; to `Run.fs`; added. |
| AR2-9 | Src/README usage and design.md's route list. | Updated. |
| AR2-8, CR2-9, 10 | Tally field copies; comment on `dependsOn`; public helpers used only in their module. | Comment fixed; the rest left as nits (the order tests use the helpers). |

## Third build: more money must never make things worse (2026-12-19, branch `montecarlo-build-3`)

The trace behind these edits is `fes-trace.md`. Causes A and B there (the buckets sized without the tax they pay) are
not settled by these edits and wait on Dan and Hobson.

| # | Where | The change | Reason | Source |
|---|---|---|---|---|
| F3-1 | §1 Forced Equity Sale | Only equity in the Portfolio less the HSA counts; the HSA's payments are not Forced Equity Sales. | The HSA is outside the buckets by design (REQ-MC-10.1); the Forced Equity Sale exists to catch the buckets failing. From 65 every deep-drawdown month with a medical bill was a sale (`fes-trace.md`, cause D). | Hobson's ruling under Dan's answer to §9.6 Q13 |
| F3-2 | §1 Forced Equity Sale | Only stocks the bucket rule spends because cash and bonds cannot fund the outflow count; the part of a withdrawal an account pays in stocks because it holds too little of the spent class, not mirrored, does not. A sale because the buckets ran dry counts whatever the wealth. | The brief's test: equity sold for any reason other than the bucket rule choosing it is not forced (`fes-trace.md`, cause C). REQ-MC-10.4's holdings rule is unchanged; only the Forced Equity Sale test changes. | The brief's ruling, applied |
| F3-3 | REQ-MC-12.14 (new) | More money never makes a candidate worse; wrong-way steps beyond two standard errors are named in the report and in `progress`; checked on every Run. | Dan: "Automatic W". The build's words: "two standard errors" is the standard error of the difference between the two shares, √(p(1 − p)/n) each, and early-decided amounts use the Lives they ran. | Dan's ruling, brief Step 3; build |
| F3-4 | REQ-MC-12.15 (new) | Ample money passes on the exemplar (first-year Net Need × (1 + withdrawal tax rate) ≤ 3% of countable wealth). | Dan: "Automatic W". | Dan's ruling, brief Step 3 |
| F3-5 | REQ-MC-9.14 (new) | The tax on a planned withdrawal's excess and on December's RMD top-up is withheld from it into household cash before the rest is reinvested; the share is the plan's marginal tax on its expected excess and top-up (year's estimated tax less the estimated tax without them, over them; 0 to 1). A December true-up beyond it is funded by the order as now. | `fes-trace.md` causes A and B: the buckets paid the tax on money reinvested in stocks, so a richer household drained them faster. Option (a), bucket targets holding the tax, rejected: years of tax in bonds distort the mix. Option (c), refills off the Peak, rejected: REQ-MC-10.3 is Dan's rule. Build's words: "into household cash, from which the year's tax is paid", and the same share on every month's excess and the top-up. | Hobson's ruling (b), under Dan's "Automatic W", 2026-12-19 |
| F3-6 | §1 Forced Equity Sale | The withheld tax, and the planned move's stock sale and reinvestment, are left out of the test. | As F3-5: a self-funded planned move is not equity sold to fund outflows. | Hobson's ruling (b) |

## Fourth build: the money grid by bands, and the open questions answered (2026-12-20, branch `montecarlo-build-4`)

From the fourth brief (Dan, 2026-12-20; rulings by Hobson with Dan holding the decision, except where noted). Every
change to what a Life does (F4-5 to F4-9) raises the model version to 3.0 (REQ-MC-13.3).

| # | Where | The change | Reason | Source |
|---|---|---|---|---|
| F4-1 | REQ-MC-12.4, REQ-MC-3.22 | The grid is an ordered list of bands, each a step and the amount up to which it applies; the last runs to the ceiling. Amounts: zero; each band's start plus each multiple of its step up to its end, below the ceiling; the ceiling (design I-3a). Empty bands, ends not increasing from above zero, an end on the last band or none on an earlier one, or a step of zero or less fail the Run, naming the fault. Default $25k to $1 M, then $50k. Every rule that walks the grid walks these amounts. | Finer steps where a step is a large share of the amount. Build's words: "each band's multiples of its step from the band's start" is read as the start plus each multiple (it differs from k × step only when a band's end is not a multiple of the next step); a band's start is the previous band's end; the last band carries no end, so that the bands cannot disagree with the ceiling. | Dan, 2026-12-20 |
| F4-2 | REQ-MC-12.4, REQ-MC-3.22 | The Available Requirement's search has its own ceiling, defaulting to the ceiling; same bands. Unreachable at a search's ceiling is reported at that ceiling; the other search is unaffected. A candidate is reachable when both its Requirements are; REQ-MC-12.5: no position meets a candidate that is not reachable. | Design I-3: the Available search spent most of its time above its own answer. Build's words: where locked funds are zero one search serves both (design I-4); it runs to the Total ceiling, and the Available Requirement is its result when at or below the Available ceiling, so the Total search stays unaffected. "Reachable" and the REQ-MC-12.5 sentence say what the code already did (`meets` needs both). | Dan, 2026-12-20 |
| F4-3 | REQ-MC-12.14 | The wrong-way check compares every pair of a search's grid amounts, not only neighbours, with the paired standard error of the difference: over the Lives both amounts ran, d = mean of (outcome at higher − outcome at lower), se = √(v/m), v = mean of squares − d². A pair where either amount ran no Life is not judged. A stored Run without per-Life outcomes falls back to the independent error and says so. | Q19: the stricter reading. Per-Life outcomes were not stored for grid amounts (only counts); storing them costs two bits per Life per grid point and is now done (build report §11). Build's words: "the Lives both amounts ran" (amounts decided early ran Lives 1 to n); the variance is the population form, as p(1 − p) is. | Dan, 2026-12-20 (Q19) |
| F4-4 | REQ-MC-12.15 | "Exhausted" is judged as the bucket rule sees the buckets when it spends the stocks: before the month's withheld tax and December's settlement refund and credit arrive; bonds the bucket rule spent but an unmirrored trade left in the holdings count as spent. The rule itself is unchanged and its failure at 2030-07 is recorded. | Q17. The test body that measured at the month's end is renegotiated (its name stands). | Dan, 2026-12-20 (Q17) |
| F4-5 | REQ-MC-9.2 (*Age bands*, the estimate), REQ-MC-9.5 | The planned withdrawal has a 59½–65 part (that band's share of the year's need, within the ACA room) and a from-65 part (what fills the bracket beyond the 59½–65 part, within what ACA room that leaves), each paid in equal parts over its own band's months only. Under both methods a year spanning two bands splits its need by months; under the projection the need is the projected months' required outflows less what household cash and the HSA paid of them. | Q4 (slice 9 concern C-6): the 59½–65 need was spread over the months after 65 too. Build's words: the projection's need as defined here (it used to sum the 59½–65 months' own needs); the from-65 part as fill beyond the 59½–65 part, since that part's distributions count against the bracket. | Hobson, 2026-12-20 (Q4) |
| F4-6 | REQ-MC-7.2; rules data §8.5 and its JSON source | A dually entitled Person is paid own benefit reduced at the worker rate plus the excess of the spousal benefit over own PIA reduced at the spousal rate, never below zero. "Smaller of" and flag 2 dropped. Rules data §8.5's row said "the larger of own and spousal"; corrected in the document and in the JSON row's source; the derived file's hash re-recorded. The rules data's version stays 2027.1: no value changed. | Q6: the law's reading. | Hobson, 2026-12-20 (Q6) |
| F4-7 | REQ-MC-3.19 | Pre-tax plan deferrals (salary and bonus) are added back into the earnings record wherever it is taken from modelled wages; the Person's own HSA contributions are not. REQ-MC-7.10's taxable wages are unchanged. Flag 3 dropped. | Q7. Build's words: the HSA stays out (cafeteria-plan HSA contributions are not FICA wages, and the brief names only plan deferrals). | Hobson, 2026-12-20 (Q7) |
| F4-8 | §1 Funded Ratio | Healthcare in the present value: for each Person on their own dates, the marketplace premium at full price on the age curve before their Medicare month, Medicare Part B and D (no surcharge) and supplemental coverage from it, out-of-pocket throughout; each from its level in the Life in the month, grown at expected inflation plus the medical trend. Flag 4 dropped. | Q8. Build's words: a premium the Person does not pay yet starts at the level the Life's rules give it in the month. | Hobson, 2026-12-20 (Q8) |
| F4-9 | §1 Available funds, REQ-MC-9.3, REQ-MC-9.11 | The rule of 55 reaches the designated Roth account in the plan it covers (the Roth employer plan the configuration names for the primary Person's deferrals) and nothing else; its earnings are taxable with no additional tax. Before 59½ it is drawn after Roth contribution basis. | Q11. Build's words: its place in the before-59½ order (after Roth IRA basis, as REQ-MC-9.11 draws Roth IRAs first). | Hobson, 2026-12-20 (Q11) |

Rulings on the test agent's spec findings (`names/f4-names.md`):

| # | Finding | Ruling |
|---|---|---|
| F4-S1 | The Available ceiling is unvalidated. | A ceiling below the first band's step, or an Available ceiling above the ceiling, fails the Run, naming it. Spec text added to REQ-MC-12.4. |
| F4-S2 | Is the Available ceiling a grid amount? | Yes: each search's grid ends at its own ceiling, always one of its amounts (I-3a for each). Spec text added. |
| F4-S3 | The chart with one Requirement unreachable. | Each Requirement is plotted where it is reachable, even where the other is not (REQ-MC-14.2). |
| F4-S4 | A band ending at or beyond a ceiling. | Accepted, not a fault: with two ceilings a band can end above the Available ceiling and below the ceiling. It is cut at the ceiling and later bands give that search no amounts. Spec text added. |
| F4-S5 | The projection's need redefined in every year. | Intended (F4-5: both methods split the need the same way). The existing 59½–65 funding test is checked at step 9. |

Confirmed as built, no spec change: Q2 (CV-1), Q3 (CL-2), Q12 (rerun refuses another code version). Kept as flags:
Q5 (flag 1), Q9 (flag 5), Q10 (flag 6). Recorded, no change: Q16 (the estimate's credit planning), Q18 (the top-up's tax
through the instalments).

Rulings on the test agent's step-9 concerns (`names/f4-step9-concerns.md`):

| # | Concern | Ruling |
|---|---|---|
| F4-C1 | The REQ-MC-12.9 "Roth employer plan counts as locked before 59½" name contradicts Q11 on the exemplar, where the rule of 55 now reaches the Roth 401k. | Renegotiated: renamed "… when the rule of 55 does not apply to it", and the setup turns the rule off. With it off the pre-tax 401k is locked too, so the expected 2030-07 position is 472,700 (was 972,700). Before the rename it failed at 1,022,700, which shows the assertion tells the Roth account's two treatments apart. |
| F4-C2 | The RothHsa "never drawn when the rule of 55 does not apply" test needs the rule off in its setup. | Accepted; assertions unchanged. |
| F4-C3 | Q8 changed expectations of three FundedRatio tests not on the renegotiation list. | Accepted: more healthcare in the present value, lower ratio, as Q8 intends. |
| F4-C4 to C6 | F4-2 and F4-3 changed report text ("unreachable at $X", "no pair of amounts") and the Sanity right-way count (4 to 6, every pair now judged). | Accepted: consequences of the spec edits, not new behaviour. |
| F4-C7 | The renegotiated REQ-MC-12.15 exhausted-buckets measure rebuilds the buckets after the month, so it could pass a sale made with money still in the buckets. | Accepted as indicative; recorded as a limitation in build-report §11. A strict measure needs the Src to expose the buckets at the moment of each sale. |
| F4-C8 | F4-S5: the existing 59½–65 funding test cannot tell the old and new need apart. | No change; the new need name covers the difference. |
| F4-C9 | The projection's household cash counts only what is there at the plan's start. | Least-favourable reading kept: the projection's figure, a larger need. |
| F4-C10 | F4-S1 (Available ceiling validation) and F4-S2 (each grid ends at its own ceiling) have no names; they are tested only indirectly. | Names owed at the next naming step (from the spec, before Src). Recorded in build-report §11. |

## First real-data validate (2026-12-20, Hobson, local)

| # | Spec | Edit |
|---|---|---|
| V-1 | REQ-MC-2.6 | A taxable line that maps to cash and has no reported cost basis no longer fails the Run; its cost basis is its market value. A money-market fund holds its price and institutions report no basis for it, so the real Start State failed on a brokerage sweep fund. Test: "REQ-MC-2.6 a taxable cash line with no reported cost basis does not fail the Run and takes its market value as its basis". |

## First full real-data Run (2026-12-21, Hobson, local)

| # | Spec | Edit |
|---|---|---|
| R-1 | REQ-MC-12.3 | Locked funds under half a cent are zero. After 59½ the median Life's countable wealth minus its available funds left 5e-10, so the Total search ran and gave a Retirement Life a locked amount no account could hold; the Run stopped. Test: "REQ-MC-12.3 locked funds under half a cent are zero, so only the Available search runs". |
| R-2 | REQ-MC-12.4, 12.14, configuration | The search bisects the grid instead of testing every amount: ceiling first, then halving between the greatest known failure and the least known pass, then a configured number of confirmation amounts above (default 2). A failing confirmation resumes the search above it and is reported. Only tested amounts are stored; REQ-MC-12.14 judges pairs of tested amounts. Replaces the 2026-12-17 "why a grid". Built in the sixth build. |

## Sixth build answered (2026-12-23, Hobson, branch `montecarlo-build-7`)

| # | Spec | Edit |
|---|---|---|
| R-3 | REQ-MC-12.4, 12.6, 13.6 | Question 20: the two correlation values' searches agree. The value whose search gave the smaller amount tests the Requirement as one more confirmation, and a failure there resumes its search above it, until both have passed at the Requirement. F6-8's flag ("the Requirement stands") goes; the agreement is a unit of its own. |
| R-4 | REQ-MC-13.9 (new) | Question 21: the Lives at one tested amount run in parallel, the decision still made on Lives 1 to *k* in ascending *n*; Lives past the deciding one are discarded, never counted and never failing the Run. Results identical on any number of threads. |

## Sixth build (branch `montecarlo-build-6`): building R-2

The test agent's concerns are in `Tests/Tests.Isolated/MonteCarlo/names/f6-names.md` (F6-C1 to C12).

| # | Spec | Edit | Why |
|---|---|---|---|
| F6-1 | REQ-MC-12.4, *Example* | The worked example starts at $1,450,000, not $1,500,000, and gives all nine amounts. | The rule starts "below zero", so sixty amounts lie below the ceiling and the lower middle is $1,450,000. The example treated zero as already failed. The rule is Dan's; the example was wrong (C1). |
| F6-2 | REQ-MC-12.4, *The search* | An amount the search comes to again keeps its result, is not simulated again, and counts among the confirmations. | The text did not say (C3). No result depends on it. |
| F6-3 | REQ-MC-12.4, *The search* | A confirmation count below zero, or not a whole number, fails the Run before any Life, naming it. | From the brief; the spec's bands and ceilings said it, the count did not (C5). |
| F6-4 | REQ-MC-12.4 | The Requirement is the amount *The search* gives, which after a failing confirmation is above a lower amount that passed. | "The least amount that passes" alone would name the lower one (C9). |
| F6-5 | REQ-MC-12.4, 12.6 | The two correlation values search apart, so the one with the smaller amount may never have tested the Requirement. Its figures there are the measurement's, which runs every validation Life under both values. | The old walk tested every amount under both. The measurement already ran this; nothing new is simulated (C4). |
| F6-6 | REQ-MC-12.4 *The grid*, 13.7 | "Every grid amount" becomes "every tested amount"; `progress` says when a value's search did not test the Requirement. | Untested amounts have no result (C4, C6, C10). |
| F6-7 | REQ-MC-14.1 | The report says how the Requirement was found (its confirmations may be cut short by the ceiling or fail) and lists the failing amounts above a passing one. | The brief asks for it; section 14 did not (C8). |
| F6-8 | REQ-MC-12.6 | Where the validation shares at a Requirement miss the thresholds under the value whose own search did not test it, the report says so; the Requirement stands. | The old walk guaranteed a pass under both values; bisection takes the second on trust. Whether a miss should move the Requirement is Dan's (build-report §13, question 20). |

Rulings with no spec edit:

- **C2** (a resumed search runs between the failure and the ceiling, though a lower pass may be known): as written.
- **C7** (`estimate` has no requirement): none added; it is a convenience command, and the build report compares it with a
  measured Run.
- **C11** (one search serving both Requirements can put the Available Requirement above its ceiling after a failing
  confirmation): follows from the text as written.
- **C12** (REQ-MC-12.14 now sees about nine amounts, near the boundary): follows from Dan's decision; recorded as a limit.

## Seventh build (branch `montecarlo-build-7`): building R-3 and R-4

The test agent's concerns are in `Tests/Tests.Isolated/MonteCarlo/names/f7-names.md` (F7-C1 to C13).

| # | Spec | Edit | Why |
|---|---|---|---|
| F7-1 | REQ-MC-12.4, *Agreement* | The Available and Total Requirements agree separately; a resumed search confirms its new amount in full before the other value tests it; a value that passes at the other's amount tests nothing above it; the test is made even with a confirmation count of zero. | The text did not say (C3, C4, C5). Each follows from "one more confirmation", "as after a failing confirmation" and "every Requirement has passed under both". |
| F7-2 | REQ-MC-13.6 | Every candidate has one agreement unit under each set, also where there is nothing to test. | Units are counted before any runs (C7). |
| F7-3 | REQ-MC-13.7 | Between the second value's unit and the agreement, `progress` gives the larger of the two amounts, as before; after the agreement, the agreed amount with each value's own shares. Agreement is a kind of unit of its own for the hours left. | R-3 left this requirement as it was (C6). |
| F7-4 | REQ-MC-13.8 | The agreement runs as soon as both values' units are stored, and the measurement as soon as the agreement is. | It still said the measurement follows the two units directly, which REQ-MC-13.6 now forbids (C6). |
| F7-5 | REQ-MC-13.9, *The Life named* | The order one thread takes, which decides the Life a failing Run names; replays at one amount run in parallel under the same rule; a measurement's Lives in the order the Run already used. | "The Life one thread would have named" needs the order (C9). |
| F7-6 | REQ-MC-14.1 | "How the Requirement was found" includes the agreement. | The report explains the method (C12). |

Rulings with no spec edit:

- **C1** (an agreement can never find a search unreachable, since its ceiling has already passed): right. The one case
  where agreement makes a Requirement unreachable is one search serving both, raised above the Available ceiling (F6-C11).
- **C2** (an amount tested above the one a search gave has always passed, so the "exactly one extra amount" is none where
  the value had already tested it): right.
- **C8** (no measure of "busy"): the reading taken, as many Lives at once as threads while Lives remain, and never more, is
  how it is built.
- **C10** (what "identical" leaves out): ids, times and the thread count.
- **C11, C12** (a Requirement found by 3.1 was not agreed, and is compared with a later one as like with like): by
  REQ-MC-13.3 the change is minor, so it is. A report of a stored 3.1 Run now says its two searches
  were not made to agree, and that a validation row that misses a threshold means the Requirement does not hold there.
- **C13** (what the unsettled-plan counts cover): what one thread counts.
