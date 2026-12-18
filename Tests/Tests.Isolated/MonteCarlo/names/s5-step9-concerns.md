# Slice 5: step 9 concerns

## From applying the independent name review (step 7)

- Grader's uncovered item 2 (REQ-MC-8.5 "years before the Retirement Date charge each Person the
  same configured out-of-pocket amount"): not added. It contradicts REQ-MC-8.1 (before the
  Retirement Date healthcare is the employer's and is not modelled) and REQ-MC-7.6 (outflows before
  the Retirement Date are only Lump Sums). The build lead's ruling replaces it with the Retirement
  Date's partial-year name.
- Grader's uncovered item 3 (REQ-MC-8.3 "in the year a covered Person reaches 65 the estimated
  credit is shared equally over that year's marketplace months only"): not added. REQ-MC-8.3 says
  "over the plan's months", and REQ-MC-9.2 defines the plan's months as the year's remaining months
  (January to December, or from the Retirement Date's month). The proposal asserts a share the
  spec does not give. If the spec means the marketplace months, REQ-MC-8.3 needs an edit first.
- Grader's proposal for the REQ-MC-8.5 household name (score 80, "the sum of each Person's own
  configured amount") was not applied: 80 is not below 80, and REQ-MC-8.5 does not say whether the
  configured amount is one per Person or one shared figure.

## Step 9: names left as failing placeholders (18)

Slice 5's Src is pure functions. Each one takes ages, month counts, growth factors, the Retirement
Date year's wages and household sizes as inputs. Another slice's code turns the configuration and
the Life into those inputs. For each name below, what the name claims happens entirely in that
other code. A body written here would pass in the value the name is about and get it back. So each
one stays a placeholder until the slice named has merged.

| Name (abridged) | What it claims | Where it can be reached |
|---|---|---|
| `REQ-MC-3.19 a configured level of the wage base ... the same as no configured level` | An absent level and an explicit wage-base level read alike | The configuration reader (slice 3). The core has one wage-base level, and the first REQ-MC-3.19 name's body already reaches it |
| `REQ-MC-3.19 REQ-MC-7.10 earnings for the Retirement Date's year equal the REQ-MC-7.10 wages ...: base salary less ...` | How the year's wages are made up | The REQ-MC-7.10 wages (slices 6 and 8). The record takes the wages as one input figure |
| `REQ-MC-3.19 REQ-MC-7.10 while ... raising the pre-tax deferral percentage lowers that year's earnings ...` | Deferrals reduce those wages | Same |
| `REQ-MC-3.19 REQ-MC-7.10 a Retirement Date of January 1 records zero earnings for its year` | No wages accrue before a January 1 Retirement Date | Same. Here the test would pass 0 in and get 0 back |
| `REQ-MC-7.3 a Life records each month's scheduled benefit beside its payable benefit ...` | The Life's records | The Retirement Life (slice 10) |
| `REQ-MC-7.3 the FI test counts payable benefits ...` | The FI test | Slice 11 |
| `REQ-MC-8.2 REQ-MC-6.5 the premium's age is the Person's age on the month's first day ...` | A Person's age in a month | The age is an input. The month's age (REQ-MC-6.5) is slice 7's |
| `REQ-MC-8.2 REQ-MC-8.4 REQ-MC-6.5 a Person turning 65 on the 15th ...` | Same | Same |
| `REQ-MC-8.2 REQ-MC-8.4 REQ-MC-6.5 a Person turning 65 on the 1st ...` | Same | Same |
| `REQ-MC-8.7 REQ-MC-6.5 a non-qualified HSA withdrawal in the month the holder turns 65 on the 15th ...` | Same | Same |
| `REQ-MC-8.2 with no configured tax household the credit uses the two-person poverty line` | The default tax household | The configuration reader (slice 3). The credit takes a household size |
| `REQ-MC-8.2 a tax household of three configured for a year ... in that year only` | The by-year tax household | Same |
| `REQ-MC-8.3 in the Retirement Date's year the estimated credit is shared equally over the months from the Retirement Date's month to December` | The count of the plan's months | The annual plan (REQ-MC-9.2, slice 9). The outflow takes the count as an input |
| `REQ-MC-8.4 REQ-MC-7.10 for a lookback year that is the Retirement Date's year ...` | That year's Medicare income | The REQ-MC-7.10 income (slice 8). The tier takes the Life's recorded income as an input |
| `REQ-MC-8.4 each Person on Medicare pays their own premiums and surcharges, so two Persons on Medicare pay both` | The household's Medicare total | The Life's monthly outflows (slice 8). Premiums here are per Person |
| `REQ-MC-8.5 REQ-MC-8.1 in the Retirement Date's year out-of-pocket is charged for the months from the Retirement Date's month only, none before` | Which months are charged | Same |
| `REQ-MC-8.5 the household's out-of-pocket cost for a year is the configured per-Person amount counted once for each Person` | The household's total | Same. Out-of-pocket here is per Person |
| `REQ-MC-8.7 Medicare premiums paid from other money do not raise the unreimbursed total` | What the Life adds to the total | The Life's funding (slices 7 and 8). The total's function accepts only out-of-pocket costs |

## Step 9: names written, with a note on how far they reach

- `REQ-MC-3.19 with no configured level ...`: tested on the wage-base level. Reading an absent
  level as that level is the configuration reader's job (see the first placeholder above).
- `REQ-MC-3.19 REQ-MC-3.1 ... fails the Run before any Life is simulated, naming that entry` (both):
  tested where the record is checked, by the typed error that names the year and the as-of year.
  The order "before any Life" belongs to the Run (slice 14).
- `REQ-MC-3.19 a configured level in today's dollars ... grown ... by the Life's wage index`,
  `REQ-MC-8.2 the benchmark premium grows ...`, `REQ-MC-8.4 ... supplemental coverage grown ...`
  and `REQ-MC-8.5 each month ...`: the Life's growth since the as-of date is an input. The tests
  give it by hand and check the compounding with the medical trend, the twelfth and the cap. The
  wage index's own projection is reached through the rules data in
  `REQ-MC-7.2 REQ-MC-4.2 for an indexing year after 2025 ...`.
- `REQ-MC-8.4 for a lookback year wholly before the Retirement Date's year ...`: the Src chooses
  between the configured-salary-plus-bonus figure and the Life's recorded income. The test checks
  that choice. Adding up the salary (with its raises) and the bonus is working life's job (slice 6).
- `REQ-MC-8.3 each month's marketplace outflow is ... one twelfth ...`: the January plan's twelve
  months are passed in.
- `REQ-MC-7.2 each cost-of-living increase is ... paid from the following January`: the test checks
  that January's benefit carries the increase and November's does not. The sibling name covers
  December, where the simulator's benefit month carries the increase (the rules data's "Applies to
  the PIA from December"). The simulator models no payment lag (REQ-MC-3.20's start month is the
  entitlement month). So "paid from January" is true, but December already carries the increase.
  The name does not say otherwise.
- `REQ-MC-8.7 ... plus the 20 percent additional tax` and the other "additional tax" names: the Src
  returns the additional tax's base. The 20% rate is applied with the year's tax (REQ-MC-7.7).
- The ACA credit takes a "Medicaid expansion state" flag that chooses the lower limit (138% or
  100%). No requirement says where it comes from. The tests pass true (North Carolina expanded).
  The configuration or the state's rules row should supply it. This is worth a line in the spec
  or the rules data.

## Fixer rulings (2026-12-18)

- **Renamed (review CR-2).** Medicare, and so the end of marketplace coverage, begins in the month
  the Person attains 65 by the rules data's rule (the day before the birthday). REQ-MC-8.2 and 8.4
  now say so (`spec-edits.md` Slice 5 b):
  - `REQ-MC-8.2 REQ-MC-8.4 REQ-MC-6.5 a Person turning 65 on the 15th is on the marketplace that month and on Medicare from the next`
    → `REQ-MC-8.2 REQ-MC-8.4 REQ-MC-6.5 a Person turning 65 on the 15th is on Medicare from that month, with no marketplace premium, and on the marketplace the month before`
  - `REQ-MC-8.2 REQ-MC-8.4 REQ-MC-6.5 a Person turning 65 on the 1st is on Medicare from that month, with no marketplace premium`
    → `REQ-MC-8.2 REQ-MC-8.4 REQ-MC-6.5 a Person turning 65 on the 1st is on Medicare from the month before, with no marketplace premium that month`
  The ruling said to carry them. But the fix puts the start month in this slice's Src
  (`Medicare.firstMonth` from the birthdate, used by `Marketplace.isCovered`), and fix-general says
  never to skip a test whose behaviour the slice built. So both are written here, not carried.
  The HSA's "from the 65th birthday" keeps the age on the month's first day.
- **Written (review CR-1).** `REQ-MC-8.7 Medicare premiums paid from other money do not raise the
  unreimbursed total`: the HSA now gets out-of-pocket and Medicare premiums as separate inputs.
- **Carried.** The other 15 step-9 placeholders and the CR-5 spouse-record test (`s5-carried.md`).
- The Medicaid-expansion flag noted above now comes from the configured state's rules data
  (`StateRules.medicaidExpansion`, rules data §7.1). `AcaCredit.forYear` takes the state's rules.
