# Slice 8 — step 7 (independent name review applied) and step 9 concerns

## Step 7: the independent grader's report applied (before Src was read)

- Every name below 80 rewritten as the grader proposed, except where the slice rulings bind:
  - REQ-MC-9.10 "is judged to carry" kept (slice ruling 1).
  - The REQ-MC-3.14 Funded Ratio name rewritten as proposed and carried to slice 10 (slice ruling 6).
  - The REQ-MC-7.5 negative name ("not its amount grown at the Assumption Set's expected inflation") folded into
    the positive name (the grader's proposal for both the 60-score name and the uncovered 7.5 clause).
  - The REQ-MC-9.9 1959/1960 instance replaced by the universal name; the birth-year boundary is used as the
    test's data-driven instance.
- REQ-MC-3.12's start: the requirement gives the stream no start. "From the Retirement Date's month" follows from
  REQ-MC-3.4 (before the Retirement Date the household's spending and earnings are not modelled), so the name cites it.
- REQ-MC-3.12's "never below zero" floor: no requirement supports it, so it is dropped (general ruling).
- REQ-MC-3.12's price-indexed stream cites REQ-MC-3.3 (today's dollars are the as-of date's; slice ruling 5).
- Parallelism: 7.4 bond income and cash interest names close "not as qualified dividends"; the 3.14 Earnings Lump
  Sum in the Retirement Date's month names its amount like its sibling.
- Uncovered clauses given names: 3.14 buckets, 7.5 amount (the rewrite), 7.9 the estimate, 7.10 a spouse's HSA.
  None belongs to another slice's requirement.

## Step 9 concerns

No committed name is aimed wrong. Notes from reading the Src:

1. **Which month's inflation a charge carries.** Slice 8 ruling 3 says a month's Floor Line and Lump Sum charges
   include that month's own inflation. The Src grows every today's-dollar amount by `WorkingLife.inflationAt`, the
   cumulative inflation at the month's *start*: the Floor and Lump Sums (two failures, s8-failures.md), and also the
   spouse's income, the healthcare growth (`medicalGrowthAt`) and the pre-retirement Lump Sum. The ruling names only
   the Floor and Lump Sums; the spouse-income and healthcare tests here are built with no inflation in the month
   charged, so they hold under either reading. A ruling that settles the convention for every indexed amount would
   let the fix be one change.
2. **The RMD's prior December 31 balance in the Retirement Date's year** is the balance at the Retirement Date
   (`TaxSettlement.start`). Failure, s8-failures.md.
3. **REQ-MC-9.10's per-year parameter** cannot be configured. Failure, s8-failures.md.
4. **"does not make the Life bankrupt" before the Retirement Date** (REQ-MC-3.14). The working life has no bankruptcy:
   the test reaches it as the step succeeding, the shortfall being paid from earnings (`lumpSumFromEarnings`), and the
   next working month following. That is the honest reach; noted in case a reader expects a bankrupt flag.
5. **No RMD before the Retirement Date** is held by the order of the Life (`Rmd.topUp` has no Retirement Date guard;
   only the retirement month calls it). The test lives a Person past the RMD age through a working December.
