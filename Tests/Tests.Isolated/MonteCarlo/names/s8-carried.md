# Slice 8 — placeholders carried to a later slice

Each stays as named (the contract), marked `[<Fact(Skip = "carried to slice N: ...")>]`. Slice N's test writer
un-skips and writes it.

| Name | File | Slice | Why |
|---|---|---|---|
| `REQ-MC-3.12 outside the spouse-income sensitivity a configured spouse income stream leaves the year's Net Need and taxed income unchanged` | RetirementMonth.fs | 9 | Net Need (the year's need that sizes the buckets) is first computed by the buckets and the plan. The taxed-income half is reachable now (`fundStep` adds the spouse's income to wages only when counted), but the name asserts both. |
| `REQ-MC-3.12 in the spouse-income sensitivity the year's Net Need is the baseline Net Need less the year's spouse income` | RetirementMonth.fs | 9 | Same. |
| `REQ-MC-3.14 a Lump Sum in a year leaves that year's Net Need unchanged` | RetirementMonth.fs | 9 | Same. |
| `REQ-MC-3.14 a Lump Sum leaves every bucket's target size unchanged` | RetirementMonth.fs | 9 | The buckets' targets (`Buckets.targets`) are slice 9's. |
| `REQ-MC-3.14 a Lump Sum still to come adds the present value of its inflated amount in its month to the Funded Ratio's present value, and a Lump Sum already paid adds nothing` | RetirementMonth.fs | 10 | Slice 8 ruling 6: the Funded Ratio is the Retirement Life's. |
| `REQ-MC-7.9 the January estimate is the tax on the year's planned income, so a year that unfolds exactly as planned has a December true-up of zero` | TaxSettlement.fs | 9 | The estimate is made by the plan (`AnnualPlan.make`); slice 8 takes the instalment as a plan value. |
| `REQ-MC-7.9 the amount carried into January is among that year's planned required outflows` | TaxSettlement.fs | 9 | Same: the next January's plan. Slice 8's January outflows do charge it (written: the further-tax and lost-credit names). |
| `REQ-MC-7.9 an amount still carried when the Life reaches the Horizon is never charged and does not make the Life bankrupt` | TaxSettlement.fs | 10 | The Horizon ends the Retirement Life (slice 10). |
| `REQ-MC-7.10 the estimate paid in instalments in the Retirement Date's year is the year's estimated whole tax less the tax on its wages alone` | TaxSettlement.fs | 9 | The Retirement Date's month's plan and its estimate are slice 9's. The settled year's equivalent (`lifeTax`) is written here. |

## Written here, carried from earlier slices

All 21 placeholders carried to slice 8 (s3, s4, s5 and s7 `-carried.md`) are written and moved into slice 8's files,
because their files compile before the retirement month's harness (RetirementMonth.fs) and could not reach it. Each
keeps its name; its comment says "(From slice N.)". The skipped placeholders were deleted from their old files.

- From slice 3: the price-indexed Floor Line from the as-of date (Schedules.fs → RetirementMonth.fs); the benchmark
  premium in as-of dollars grown by trend and inflation (HouseholdConfiguration.fs → RetirementMonth.fs). Both pass.
- From slice 4: every month taxed together; the 65-or-older additional deduction per spouse (Taxes.fs →
  TaxSettlement.fs); the five rental names (Rental.fs → RetirementMonth.fs). All pass.
- From slice 5: the premium's age on the month's first day; the Medicare lookback to the Retirement Date's year;
  two Persons on Medicare; out-of-pocket from the Retirement Date's month; the household's out-of-pocket (Healthcare.fs
  → RetirementMonth.fs); the four earnings-record names (SocialSecurity.fs → TaxSettlement.fs). All pass.
- From slice 7: the two RMD-per-Person names (Funding.fs → RmdConversion.fs) and the Social Security first month
  (Funding.fs → RetirementMonth.fs). All pass.
- The slice 6 behaviour carried without a name (the annual employer contribution still owed, paid after the
  Retirement Date, `RetirementMonth.payEmployerContribution`) has no name here either; its two REQ-MC-3.6 names stay
  carried to slice 10 as slice 6 said.

## Written in slice 9

The seven names carried to slice 9 are written in slice 9's files (their skipped placeholders deleted from
RetirementMonth.fs and TaxSettlement.fs), each comment saying "(From slice 8.)": the two REQ-MC-3.12 names and the
two REQ-MC-3.14 names in Buckets.fs; the two REQ-MC-7.9 names and the REQ-MC-7.10 estimate in AnnualPlan.fs. All
pass (s9-seen-to-fail.md).
