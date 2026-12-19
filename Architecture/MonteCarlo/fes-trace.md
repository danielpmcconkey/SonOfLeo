# Forced Equity Sale trace: why more money fails more often (for Hobson's review)

**Branch** `montecarlo-build-3` (from `montecarlo-build-2` at `6584fff`). **Date** 2026-12-19. No Src or spec change
has been made yet. This note is Step 1 of the third build's brief ("trace before fixing"), written up for review before
anything the ruling does not cover is changed. It holds no household facts; every figure comes from the invented
exemplar.

## How it was traced

- Configuration: the exemplar, candidate 2033-01, Assumption Set Vanguard, correlation −0.3, Baseline, Total search,
  the estimate plan method, a total of $8 M (Projected Split from 200 Projection Lives). Retirement Lives 1–200 of the
  Validation Future set, one thread.
- A scratch copy of the core (not on any branch) tagged every addition to `stocksSold` and `stocksBought` in
  `Funding.fundMonth` (`Funding.fs`) and in December's settlement funding (`TaxSettlement.december`, which calls
  `fundMonth`) with the code path that made it. The RMD top-up and refills are not in a month's Forced Equity Sale
  test today (`Life.equityTraded`, `RetirementLife.fs`, reads only the month's funding and the settlement's), so
  they cannot cause one.
- For each month that `ForcedEquitySale.judge` flagged, the tags were summed. Only Lives that fail Stress-free solely
  through Forced Equity Sales (not bankrupt, lowest Funded Ratio ≥ K) were counted: 195 of the 200.

## The attribution

Net equity sold in the 9,198 flagged months of those 195 Lives: **$157.9 M**.

| | Code path | Net equity sold | Flagged months it appears in |
|---|---|---|---|
| A | Planned withdrawal used for outflows; the bucket rule chose **stocks** because household cash, cash and bonds outside the HSA were exhausted (`withdraw` → `AssetClassReduction.bucketSpend`, `Funding.fs:174`) | $83.2 M | 3,363 |
| B | December's settlement true-up; buckets exhausted, so brokerage stocks sold (same path, from `TaxSettlement.december`) | $41.0 M | 290 |
| C | Planned withdrawal used for outflows; the bucket rule spent **bonds or cash**, but the employer plan held only stocks, and no tax-deferred account held the spent class to mirror it (`withdrawSpending`, `Funding.fs:163`; `AssetClassReduction.exchanges`). The unmirrored remainder "moves as actually sold" (REQ-MC-10.4). | $29.3 M | 2,412 |
| D | HSA pays qualified medical costs from 65, selling its holdings pro rata; the stock part is added to `stocksSold` (`payFromHsa`, `Funding.fs:259`, line 281) | $4.3 M | 3,637 |
| – | Planned withdrawal's excess sold as stocks and reinvested in brokerage stocks (`reinvest excess`, `Funding.fs:335`) | ≈ $0 (sold $278.7 M, bought $278.7 M) | 9,103 |
| – | Outflows beyond the planned withdrawal, brokerage stocks | $0.01 M | 11 |

D is small in dollars but appears in most flagged months: from 65, any month in a deep drawdown with a medical bill
is a sale of a few hundred dollars, and one such month is enough to fail the Life. Hobson's reading is confirmed as a
cause. It is not the only one.

## What each fix would do

Stress-free share, 400 Lives, same configuration, recomputed from the tags (D removed; then C and D removed):

| Total | Bankrupt | Stress-free today | Without D | Without C and D |
|---|---|---|---|---|
| $2 M | .005 | .030 | .135 | .135 |
| $3 M | .003 | .158 | .560 | .642 |
| $4 M | .000 | .130 | .495 | .650 |
| $6 M | .000 | .070 | .335 | .530 |
| $8 M | .000 | .033 | .235 | .458 |
| $12 M | .000 | .028 | .147 | .403 |

With C and D fixed, the share still falls from $4 M upwards. A and B cause that.

## Why A and B grow with wealth

One traced Life (Life 2), its cash and bond buckets each December, and its year's flows:

- The buckets are sized from Net Need (`Buckets.targetsOf`, `Buckets.fs:81`): cash 1 year and bonds 4 years of Net
  Need × (1 + the withdrawal tax rate). In the 2050s that is about $60k–$135k cash and $240k–$540k bonds.
- Its actual outflows are dominated by tax. 2053–2057: spending (floor, healthcare) $230k–$290k a year, rent and
  Social Security about $165k, but tax instalments **$550k–$670k** plus a December true-up of **$160k–$200k**. The tax
  is on large planned and RMD withdrawals from the tax-deferred accounts, whose excess over outflows is reinvested in
  brokerage stocks.
- So the buckets fund the tax on money that goes into stocks. At the end of 2053 the buckets held $1.05 M (cash
  $99k, bonds $956k), about 14 years of the target's yearly need ($75.5k), and were empty by the end of 2058. The index was below its Equity Peak from 2054 to 2068, so no refill (REQ-MC-10.3: refill only in a December at
  the Peak), and every later deep drawdown month is a sale under A or B.
- A richer household has larger tax-deferred balances, so larger planned and RMD withdrawals, so more tax paid from
  the buckets. That is the wealth gradient.

Under the ruling as written ("a sale because the buckets ran dry still counts, whatever the household's wealth"), A
and B count. But the buckets ran dry because they were sized without the tax they are made to pay, so the result is
still "more money, worse". Fixing it needs a spec decision.

## Questions for review

1. **C under the ruling.** The bucket rule chose bonds; the account sold stocks only because of where the bonds sit,
   and the mirror had nowhere to go. By the brief's test ("if equity was sold for any other reason, it does not
   [count]"), C stops counting. This contradicts REQ-MC-10.4's last sentence ("the household's mix moves as actually
   sold") only for the Forced Equity Sale test, not for the holdings. Agree?
2. **A and B.** Which, if any, of these is the intended model?
   - (a) The bucket targets include the year's expected tax: years of (Net Need + the expected tax on the year's
     planned withdrawal), so the buckets are sized for what they actually pay.
   - (b) The tax on the planned withdrawal's excess and on the RMD top-up is paid from that withdrawal (withheld)
     before the rest is reinvested, so the buckets pay only the tax on what funds outflows.
   - (c) Something else: for example, a refill in a December that is not at the Peak when the buckets are below some
     floor.
   - (d) Keep A and B as they are and accept that REQ-MC-12.y (ample money passes) fails on the exemplar.
   The build's recommendation is (a): it keeps the bucket rule and refill rule unchanged, scales with wealth the way
   the tax does, and needs only an expected-tax figure the annual plan already computes.
3. **D.** Edit §1's Forced Equity Sale definition so it counts only equity in the Portfolio less the HSA (as the
   brief rules). No question unless you see one.

## What the build will do meanwhile

Fix D and C as the ruling covers them (spec edits logged, tests named from the spec first), and draft REQ-MC-12.x and
12.y. Nothing for A or B until this is answered.
