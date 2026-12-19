# Slice 5: placeholders carried to a later slice

Each stays as named (the contract), marked `[<Fact(Skip = "carried to slice N: ...")>]`. Slice N's
test writer un-skips and writes it. N is the first slice in `Architecture/MonteCarlo/build-plan.md`
that builds the behaviour the name claims.

| Name | File | Slice | Why |
|---|---|---|---|
| `REQ-MC-3.19 a configured level of the wage base gives each pre-retirement year's earnings as that year's wage base, the same as no configured level` | SocialSecurity.fs | 3 | Reading an explicit wage-base level and an absent one alike is the configuration reader's. |
| `REQ-MC-3.19 the spouse's record is used exactly as configured, with zero earnings for the as-of year and every later year` | SocialSecurity.fs | 8 | No code in slice 5 builds the spouse's record (review CR-5); the retirement month builds each Person's entitlement from the configured records. |
| `REQ-MC-3.19 REQ-MC-7.10 earnings for the Retirement Date's year equal the REQ-MC-7.10 wages paid before the Retirement Date: ...` | SocialSecurity.fs | 8 | The record takes that year's wages as one figure; slice 8 owns REQ-MC-7.10's wages. |
| `REQ-MC-3.19 REQ-MC-7.10 while the Retirement Date's year wages are below the wage base, raising the pre-tax deferral percentage lowers that year's earnings by exactly the extra deferral` | SocialSecurity.fs | 8 | Same. |
| `REQ-MC-3.19 REQ-MC-7.10 a Retirement Date of January 1 records zero earnings for its year` | SocialSecurity.fs | 8 | Same. |
| `REQ-MC-7.3 a Life records each month's scheduled benefit beside its payable benefit, ...` | SocialSecurity.fs | 10 | The Retirement Life keeps the Life's records. |
| `REQ-MC-7.3 the FI test counts payable benefits, ...` | SocialSecurity.fs | 11 | The FI test. |
| `REQ-MC-8.2 REQ-MC-6.5 the premium's age is the Person's age on the month's first day, so a birthday on the 2nd keeps the previous age's ratio for that month` | Healthcare.fs | 8 | The premium takes the age as an input; the retirement month's outflows rate it by the Person's age in the month (slice 3's `Ages`). |
| `REQ-MC-8.2 with no configured tax household the credit uses the two-person poverty line` | Healthcare.fs | 9 | The credit takes a household size; the annual plan computes the credit from the configured tax household. |
| `REQ-MC-8.2 a tax household of three configured for a year uses the three-person poverty line in that year only` | Healthcare.fs | 9 | Same, by year. |
| `REQ-MC-8.3 in the Retirement Date's year the estimated credit is shared equally over the months from the Retirement Date's month to December` | Healthcare.fs | 9 | The outflow takes the plan's month count; the annual plan (REQ-MC-9.2) sets it. |
| `REQ-MC-8.4 REQ-MC-7.10 for a lookback year that is the Retirement Date's year the surcharge tier uses the Medicare income REQ-MC-7.10 computes for that year: ...` | Healthcare.fs | 8 | The premiums take the Medicare income by tax year; slice 8 computes that year's. |
| `REQ-MC-8.4 each Person on Medicare pays their own premiums and surcharges, so two Persons on Medicare pay both` | Healthcare.fs | 8 | Premiums here are per Person; the retirement month's outflows add the household's. |
| `REQ-MC-8.5 REQ-MC-8.1 in the Retirement Date's year out-of-pocket is charged for the months from the Retirement Date's month only, none before` | Healthcare.fs | 8 | Out-of-pocket here is per month; the retirement month's outflows decide which months charge it. |
| `REQ-MC-8.5 the household's out-of-pocket cost for a year is the configured per-Person amount counted once for each Person` | Healthcare.fs | 8 | Out-of-pocket here is per Person; the outflows add the household's. |
| `REQ-MC-8.7 REQ-MC-6.5 a non-qualified HSA withdrawal in the month the holder turns 65 on the 15th bears the additional tax, and one in the next month does not` | Healthcare.fs | 7 | The holder's age is an input; the funding order (`HsaPolicy`, with `Ages`) applies the holder's age in the month. |

Not carried, though step 9 left them as placeholders: the two Medicare start-month names (renamed,
see `s5-step9-concerns.md`) and `REQ-MC-8.7 Medicare premiums paid from other money do not raise the
unreimbursed total`. The fix built their behaviour in this slice (`Medicare.firstMonth`,
`Marketplace.isCovered` by birthdate, `Hsa.Withdrawal.outOfPocketUnpaid`), so they are written and
seen to fail (`s5-seen-to-fail.md`).

## Written in slice 9

The three names carried to slice 9 (the two REQ-MC-8.2 poverty-line names and the REQ-MC-8.3 credit share) are
written in AnnualPlan.fs, their skipped placeholders deleted from Healthcare.fs; each comment says "(From slice 5.)".
All pass (s9-seen-to-fail.md).
