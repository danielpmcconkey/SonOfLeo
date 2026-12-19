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
