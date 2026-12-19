# Slice 10 — test names (the Retirement Life and its outcomes)

Named from the spec alone (`Specs/Behavioral/MonteCarlo.md` §1, REQ-MC-5.5, 5.9, 6.2, 6.3, 7.1, 9.1, 11.1, 11.2;
also cited REQ-MC-12.7, 12.10, 12.13). Self-grading skipped per the build lead's standing amendment; an independent
grader runs next. All placeholders are `[<Fact>]` (form 1) and fail with "placeholder: not yet written".

## New placeholders (93)

| File | Names | Requirements |
|---|---|---|
| `Rescale.fs` | 21 | REQ-MC-6.2 (rescaling, available/locked judgement per §1), REQ-MC-12.10/12.13 (own state, not rescaled) |
| `FundedRatio.fs` | 14 | REQ-MC-11.1 (the Funded Ratio of §1) |
| `RetirementLife.fs` | 50 | REQ-MC-5.5, 6.2, 6.3, 7.1, 9.1, 11.1, 11.2 |
| `ReplayLife.fs` | 8 | REQ-MC-5.9, 12.7, 12.10 |

## Names carried to slice 10 by earlier slices (owned here, not duplicated)

They stay in their files as skipped placeholders (`Skip = "carried to slice 10: ..."`); slice 10's test writer
un-skips and writes them (moving them to a slice 10 file if their file compiles too early to reach the Life).

| Name | File | From |
|---|---|---|
| `REQ-MC-12.2 no two (Assumption Set, correlation value) pairs share Futures or Projection Lives: ...` | FiTestOrchestration.fs | s11 |
| `REQ-MC-12.7 a replay's month at the candidate lives the history of the replay start month, and each later month the next month of history` | Replays.fs | s11 |
| `REQ-MC-12.7 a replay whose history ends before the Horizon lives as many months as history holds` | Replays.fs | s11 |
| `REQ-MC-12.7 a replay whose history runs past the Horizon stops at the Horizon` | Replays.fs | s11 |
| `REQ-MC-12.7 a replay's recorded Life continues past the window's end until history runs out or the Horizon, whichever comes first` | Replays.fs | s11 |
| `REQ-MC-12.7 the same replay judged under two Assumption Sets with different expected inflation gets, under each, the Funded Ratio computed at that set's expected inflation` | Replays.fs | s11 |
| `REQ-MC-7.3 a Life records each month's scheduled benefit beside its payable benefit, ...` | SocialSecurity.fs | s5 |
| `REQ-MC-3.4 no base salary, deferral, match or other monthly contribution is paid in any month that begins on or after the Retirement Date` | WorkingLife.fs | s6 |
| `REQ-MC-3.6 REQ-MC-3.4 a Retirement Date of January 1 still pays the annual contribution for the year before, in that year's configured month after the Retirement Date` | WorkingLife.fs | s6 |
| `REQ-MC-3.6 REQ-MC-3.4 a Retirement Date of December 1 pays no annual contribution for that year` | WorkingLife.fs | s6 |
| `REQ-MC-3.7 REQ-MC-3.4 a lump contribution dated in a month that begins on or after the Retirement Date is not contributed` | WorkingLife.fs | s6 |
| `REQ-MC-3.8 REQ-MC-3.4 no bonus is paid in a year whose Retirement Date is the 1st of the bonus month` | WorkingLife.fs | s6 |
| `REQ-MC-3.9 REQ-MC-3.4 no new grant is made in a year whose grant day falls in a month that begins on or after the Retirement Date` | WorkingLife.fs | s6 |
| `REQ-MC-3.9 a grant whose vesting month begins on the Retirement Date is forfeited and pays nothing` | WorkingLife.fs | s6 |
| `REQ-MC-3.9 every grant outstanding at the Retirement Date whose vesting month begins on or after it is forfeited, including grants vesting years later` | WorkingLife.fs | s6 |
| `REQ-MC-10.4 a brokerage stock sale fully mirrored by an exchange in a month deeper in Drawdown than the configured depth is not a Forced Equity Sale` | AssetClassReduction.fs | s7 |
| `REQ-MC-10.4 a brokerage stock sale only partly mirrored in a month deeper in Drawdown than the configured depth is a Forced Equity Sale` | AssetClassReduction.fs | s7 |
| `REQ-MC-3.14 a Lump Sum still to come adds the present value of its inflated amount in its month to the Funded Ratio's present value, and a Lump Sum already paid adds nothing` | RetirementMonth.fs | s8 |
| `REQ-MC-7.9 an amount still carried when the Life reaches the Horizon is never charged and does not make the Life bankrupt` | TaxSettlement.fs | s8 |

Carried 19 names; with the 93 new, slice 10 owns 112.

Carried without a name: `Splice.create` and its `SpliceReplayStartsOutsideFuture` (s2-carried). The replay Life's
splice is covered by the carried REQ-MC-12.7 month-of-history name and by `ReplayLife.fs`'s index name. The error has
no requirement: REQ-MC-12.7 uses only start months whose history covers the window, so no name claims it.

## Spec findings (clauses not named)

1. REQ-MC-9.1 says "Every Life records the policy and parameters it ran under", but a Projection Life (a Life, §1)
   runs under no policy. Named for Retirement Lives only.
2. §1 Forced Equity Sale: "a month after the Retirement Date". Whether the Retirement Date's own month (which begins
   on the Retirement Date, and holds the bucket arrangement) can hold a Forced Equity Sale is not settled. Not named.
3. REQ-MC-11.1 "its lowest Funded Ratio and that month": which month is recorded when two months tie is not said.
   Not named.
4. REQ-MC-11.1 "the Portfolio and countable wealth at each year end": whether a Life that ends (Horizon or bankrupt)
   before December records a value for its last, partial year is not said. Not named.

## Independent grading (test writer, before reading Src) and rulings applied — 2026-12-19

No separate grader report exists for this slice; the test writer graded the 93 names against the verbatim
requirements (`/tmp/mc/grader-input.sh` output) with the TestNameReview rubric before opening any Monte Carlo Src,
then applied `rulings-general.md` and `s10-rulings.md`.

### Names, weakest first

| Score | Name (as drafted) | Weak against | Action |
|---|---|---|---|
| 50 | `REQ-MC-9.1 a Retirement Life given a policy other than the baseline withdraws as that policy decides` | vague outcome ("as that policy decides") | Reworded: `... makes that policy's withdrawals in each month, not the baseline's` |
| 65 | `REQ-MC-11.2 two Lives with the same holdings at a year end but different cumulative inflation record the same nominal values and different cumulative inflation` | one instance; a stronger "deflate" form exists | Kept: it is the form that can fail if values are recorded in today's dollars; the sibling names carry the deflation pair |
| 75 | `REQ-MC-11.1 equity reduced ... in a month after the Retirement Date ...` | ruling 2 settles that the Retirement Date's own month counts | Split by condition: `... in a month after the Retirement Date's month ...` and a new own-month name |
| 78 | `REQ-MC-6.2 ... 59½ ...` (four names: before either Person is 59½; other employer plan under 59½; IRA reached 59½ by the Retirement Date; IRA reaching 59½ the month after) | age-in-a-month convention comes from REQ-MC-6.5 | Added REQ-MC-6.5 (general ruling) |
| 80 | `REQ-MC-6.2 rescaling leaves ... the year's wages at the Retirement Date unchanged` | wages in the Retirement Date's year | Added REQ-MC-7.10 (general ruling) |
| 80 | `REQ-MC-6.2 the basis of a Roth employer plan the policy rolls into the Roth IRA ...` | carrying basis as contribution basis is REQ-MC-9.11's text | Added REQ-MC-9.11 |
| 80 | `REQ-MC-7.1 the Retirement Date's month's first plan counts the bucket arrangement's brokerage gains as year-to-date income` | the counting is REQ-MC-10.3's text | Added REQ-MC-10.3 |
| 85 | `REQ-MC-6.2 a tested pair of zero available and zero locked leaves every holding of countable wealth at zero` | edge case | Kept |
| ≥85 | the remaining 82 | — | Kept as drafted |

Parallelism: REQ-MC-7.1 step (2) had a salary name but none for bonus and vesting proceeds; a sibling was added.

### Uncovered clauses — names added (4)

- REQ-MC-7.1 step (2) bonus and vesting: `REQ-MC-7.1 before the Retirement Date, a month's bonus and vesting proceeds arrive after that month's growth and earn no return in that month`
- Ruling 2 (Forced Equity Sale in the Retirement Date's own month): `REQ-MC-11.1 equity reduced, net of equity bought, to fund outflows in the Retirement Date's own month with Drawdown deeper than the configured depth is recorded as a Forced Equity Sale of that month`
- Ruling 3 (tie for the lowest Funded Ratio): `REQ-MC-11.1 when two months tie for a Retirement Life's lowest Funded Ratio, the earlier month is recorded`
- Ruling 4 (no year-end value for a year whose December the Life does not live): `REQ-MC-11.1 a Retirement Life that ends before a year's December records no year-end Portfolio or countable wealth for that year`

### Clauses deliberately not named here

- REQ-MC-11.1 "The results database keeps each Life's record where the report uses it, and aggregates elsewhere" — the
  stored part is cited by slice 14 (build plan PR-2); the Life's record itself is named here.
- REQ-MC-5.9 "Market history is an input file versioned with the Run" — cited by the Run's slice (build plan, slice 14).
- Ruling 1 (REQ-MC-9.1 applies to Retirement Lives only) — the names already say "a Retirement Life".
- Ruling 5 (splice guard) — no requirement, no name.

Slice 10 now owns 97 new names plus 19 carried (116).

## After the review (fixer, 2026-12-19)

- **Withdrawn:** `REQ-MC-9.1 a Retirement Life given a policy other than the baseline makes that policy's withdrawals in
  each month, not the baseline's` (RetirementLife.fs). Version 1 implements the baseline policy only (REQ-MC-9.1), so
  nothing can give a Life another policy; the reachable part (a Life records the policy and parameters it ran under)
  keeps its own 9.1 name. A version that adds a policy names this again. (Build lead's ruling CR-1, s10-step9-concerns.md
  C-2.)
- **Renamed:** `REQ-MC-11.1 rent reduces the Funded Ratio's present value from its level in the month, a price-indexed
  rent growing at expected inflation` → `REQ-MC-11.1 REQ-MC-3.18 rent reduces the Funded Ratio's present value as a
  fixed nominal flow, discounted at the nominal rate` (FundedRatio.fs): REQ-MC-3.18 makes rent fixed nominal (ruling
  CR-1, C-1).
- **Added** (review findings, the lead's rulings): FundedRatio.fs — a Person entitled after the month and before the
  Horizon (levels and a Life's ratio, CR-4); the scheduled-benefits sensitivity's ratio (REQ-MC-12.12, CR-2); a
  not-yet-fixed primary insurance amount (its level, and its independence of the Future after the month, CR-3).
  RetirementLife.fs — a spouse indexed after the Horizon through the runner (CR-5); the runner's kept, dropped,
  recomputed and parallel Projection Lives (REQ-MC-6.4, CR-8); the arrangement's sale and the true-up's sale (CR-9);
  the bankrupt month's ratio and the replay's lived window (CR-10). Rescale.fs — the rule-of-55 locked amount and the
  guard (AR-1).
