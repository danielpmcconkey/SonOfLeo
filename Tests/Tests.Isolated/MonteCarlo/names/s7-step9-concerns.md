# Slice 7 — step 9 concerns

## From applying the independent name review (step 7, before reading Src)

- **REQ-MC-9.3 "the plan was not rolled to an IRA"** (grader's Uncovered 1): no name, by the slice ruling. No
  policy in version 1 rolls the employer plan to an IRA, so the condition cannot be reached.
- **REQ-MC-9.11 "unless the rule of 55 applies"** to a Roth employer plan's earnings (grader's Uncovered 4): no
  name, by the slice ruling. The Available-funds definition (§1) gives the rule of 55 only to the plan the
  configuration names as the primary Person's last, and the ruling reads it as not reaching the Roth employer
  plan (the least favourable reading). Flagged for the spec owner: REQ-MC-9.11 states a branch that the
  definition makes unreachable. The spec should either drop "unless the rule of 55 applies" or say which
  Roth employer plan it can reach.
- **REQ-MC-10.4 cash mirroring** (grader 50): REQ-MC-10.4 describes the mirroring exchange only for bonds
  ("while the bucket rule spends bonds ... an equal value of bonds is exchanged"). The draft name claimed a
  cash exchange that nothing in the spec states. Reworded to what the spec says, as the grader proposed:
  `... while the bucket rule spends cash, no exchange is made inside a tax-deferred account`. The spec is
  silent on this case rather than explicit; flagged for the spec owner to confirm.
- **REQ-MC-6.5 exception "except where the rules data says otherwise"** (grader's Uncovered 3). The rules data
  carries such overrides: §8.5's first month of a Social Security benefit (birth month for those born on the
  1st or 2nd when claiming early; the month the age is attained at or after FRA) and "attaining an age is the
  day before the birthday", and §4's "the first RMD is for the year the Person reaches the RMD age". The
  Social Security ones are already named and tested by slice 5 (`REQ-MC-3.20 REQ-MC-6.5 ...` in
  SocialSecurity.fs). The grader's two rewrites for the Social Security and RMD names ("first paid in the
  first month on whose first day that Person is at their own claiming age"; "RMDs begin in the first month on
  whose first day that Person is at their own RMD age") would contradict those overrides, so they were fixed
  instead to the rules data's own terms:
  - `REQ-MC-6.5 REQ-MC-3.20 each Person's Social Security benefit is first paid in the month the rules data gives for that Person's own claiming age and birthdate, whatever the other Person's age`
  - `REQ-MC-6.5 REQ-MC-9.9 each Person's first required minimum distribution is for the calendar year that Person reaches their own birth year's RMD age, and none is required in an earlier year, whatever the other Person's age`
  - `REQ-MC-6.5 REQ-MC-9.9 a Person's required minimum distribution is drawn only from that Person's own tax-deferred accounts, the other Person's accounts unchanged`
- **REQ-MC-9.8 bracket fill** (grader's Uncovered 2): added, citing REQ-MC-9.5 (slice 9's), which defines the
  bracket fill.
- The grader's rewrites for names scoring 80 to 85 were applied as well where it proposed one (older owner
  "even when the younger owner's holds the larger balance"; "is first drawn" for the spouse's IRA; "no Roth
  earnings are drawn"). Each only strengthens the claim.

## Step 9 (after reading the Src)

No committed name is aimed wrong; none is left as a failing placeholder. Points about how a name is reached:

- `REQ-MC-9.4 REQ-MC-6.5 the last month funded by the 59½ to 65 order is the last on whose first day the primary Person is still 64`.
  `Funding.fundMonth` draws the same sources in the same order from 59½ to 65 and from 65 (tax-deferred within the cap
  room, the brokerage, Roth); the two orders differ only in which cap the plan's room stands for (REQ-MC-9.4's ACA cap,
  REQ-MC-9.5's bracket fill), which slice 9 sets. The test therefore reads the band the month is funded under
  (`FundedMonth.band`) in January and February 2035. When slice 9 builds the plan, a test of the cap each band's plan
  uses would reach the same claim through an outcome.
- `REQ-MC-9.12 from its holder's 65, the HSA pays both Persons' Medicare Part B and Part D premiums ...` and
  `... pays neither supplemental coverage nor marketplace premiums`: `fundMonth` takes the month's qualified costs
  (out-of-pocket and the household's Part B and D) as inputs beside the outflows. These tests show the HSA pays the
  household's Part B and D total it is given and nothing of the outflows outside the qualified inputs. That the
  retirement month puts both Persons' premiums (and no supplemental or marketplace premium) into those inputs is
  slice 8's.
- REQ-MC-9.11's Roth employer plan without the rollover before 59½ is never drawn by `fundMonth` (ruling 2: no rule
  of 55 for it, so its earnings would carry the additional tax). The proportion name is therefore reached through
  `RothWithdrawal.splitEmployerPlan` directly; the from-59½ name and the never-drawn name go through `fundMonth`.
- The two Forced Equity Sale names, the two RMD names and the Social Security name are carried (`s7-carried.md`):
  nothing in slice 7 judges a Forced Equity Sale, makes an RMD or pays Social Security.
- For slice 10: `fundMonth`'s HSA payments sell the HSA's stock part pro rata and add it to `stocksSold`. A Forced
  Equity Sale is a fall in "the household's total equity holdings"; the buckets and countable wealth leave the HSA
  out. Whether HSA equity counts should be settled before slice 10 judges Forced Equity Sales from `stocksSold`.

## Fixer rulings applied (2026-12-18)

- **Renamed, by the build lead's ruling on `s7-failures.md`:** the cash-mirroring name was aimed wrong.
  REQ-MC-10.4's principle is that "which asset class is reduced is the bucket's", so cash is mirrored like bonds.
  `REQ-MC-10.4 when the brokerage sells stocks while the bucket rule spends cash, no exchange is made inside a tax-deferred account`
  is now
  `REQ-MC-10.4 when the brokerage sells stocks while the bucket rule spends cash, an equal value of cash is exchanged for stocks inside a tax-deferred account, leaving the household's stocks unchanged`.
  The Src is kept; the clarification is written into REQ-MC-10.4 (`spec-edits.md` S7-1).
- **REQ-MC-9.3 "the plan was not rolled to an IRA"** stays unnamed (slice ruling 1): no version 1 policy rolls the
  employer plan to an IRA.
- **The rule of 55 and the Roth employer plan** (slice ruling 2): flagged in `flags.md` ("Slice 7 ruling 2").
- **The two HSA premium names** (review CR-5) keep their names. `Funding.MonthInputs` now carries each Person's
  premiums (Part B and D, supplemental coverage, marketplace) separately, and `fundMonth` picks out the qualified
  ones, so both tests can fail for the reason they name.
