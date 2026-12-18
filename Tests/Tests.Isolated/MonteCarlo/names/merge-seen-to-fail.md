# Merge of slices 6, 11 and 12 — follow-ups seen to fail

Each perturbation was made in Src (not committed), the Isolated suite's affected class run, and the Src restored.

## 1. REQ-MC-3.6: the as-of year's deferrals before the as-of date count against its limit

The code already did this (`InitialState.accumulateBeforeAsOf`). Existing test plus one new one, `WorkingLife.fs`:

- `REQ-MC-3.6 REQ-MC-7.10 in the as-of year, the months before the as-of date count against the limit as deferrals at the configured salary and percentages` (existing)
- `REQ-MC-3.6 in the as-of year, the Roth deferrals of the months before the as-of date count against the limit as well as the pre-tax ones` (new)

Perturbations:

- `accumulateBeforeAsOf` adds only the pre-tax deferrals to the year's employee contributions (Roth ignored):
  the new test fails, Expected 300 / Actual 1200 (December's pre-tax deferral). The existing test passes
  (it has no Roth deferral), which is why the new one was added.
- `accumulateBeforeAsOf` skips every month before the as-of month (`if true then Ok()`): both tests fail
  (the existing one and the new one), with five other WorkingLife tests that depend on the as-of year's
  accumulators (prior-year wages, allowance).

## 2. REQ-MC-6.5: `Deferrals.ageForLimit` uses `Ages.attainsAgeByYearEnd`

New test, `WorkingLife.fs`:

- `REQ-MC-3.6 REQ-MC-6.5 a Person born on January 1 attains an age on December 31 of the year before, so the age-50 catch-up is in the limit of the year before their fiftieth birthday`

Perturbation: `ageForLimit` back to `year - birthdate.Year` (the age by birthday). The test fails,
Expected 4000 / Actual 1500 (July 2027's deferral: the limit without the age-50 catch-up).

## 3. `TaxForYear.allOk` replaced by `MonteCarloError.sequenceResults`

No test exercised an error through `TaxForYear`'s sequencing, so one was added, `Taxes.fs`:

- `REQ-MC-4.3 REQ-MC-7.7 the year's tax rules on a price path that ends before the year fail the Run naming an indexed row and that year`

Perturbation: `sequenceResults` drops an `Error` and keeps the rest (`| Error _, acc -> acc`). The test fails,
"Expected failure; got success".
