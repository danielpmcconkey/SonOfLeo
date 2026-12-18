# Slice 6 — step 9 concerns

## From applying the independent name review (step 7, before reading Src)

- `REQ-MC-3.6 REQ-MC-7.10 in the as-of year, the months before the as-of date count against the limit as deferrals at the configured salary and percentages`
  The grader (70) found REQ-MC-3.6 does not contain this clause. Kept under the general ruling because it
  follows from REQ-MC-7.10's "for the as-of year, wages before the as-of date are taken at the configured
  salary and bonus" (those wages are net of pre-tax deferrals, so deferrals before the as-of date are taken
  at the configured percentages) together with REQ-MC-3.6's limit on "a Person's employee contributions in
  a calendar year". The spec should say so in REQ-MC-3.6 itself; flagged for the fixer.
- No uncovered clause the grader listed belongs to another slice; all were added as placeholders.

## Step 9 (after reading the Src)

Left as failing placeholders, each failing with a message that points here.

- `REQ-MC-3.4 a month is a working month exactly when its first day is before the Retirement Date: with a Retirement Date of the 1st that month is not worked, with any later day in the month it is`
- `REQ-MC-3.4 with a Retirement Date after the 1st of a month, that month's base salary, deferrals and match are paid in full and the next month's are not`
- `REQ-MC-3.6 REQ-MC-3.4 a Retirement Date of December 15 still pays that year's annual contribution in the next year's configured month`

  Unreachable. These three are the independent grader's Uncovered #1. They are about a Retirement Date after the
  1st of a month, but REQ-MC-12.1 makes every candidate Retirement Date "the first of each month". No Life
  can have such a date, so no test can reach the case honestly. The first name's "Retirement Date of the 1st"
  half is the ordinary case, and the carried REQ-MC-3.4 / 3.8 / 3.9 boundary names cover it (slice 10).
  Recommendation: the fixer drops the three names, or the spec says that REQ-MC-3.4's "begins before" is
  stated for a general date while REQ-MC-12.1 only ever supplies firsts.

- `REQ-MC-6.1 a Projection Life's first month is the as-of date's month and its last month is the search range's last month`
- `REQ-MC-6.1 in a Projection Life salary deferrals are made in every month from the as-of month to the search range's last month, whatever Retirement Date is configured`

  Aimed wrong. A Projection Life's only output is its record at the first of each candidate month, taken
  before that month's step. A step in the search range's last month (the last candidate's own month) would
  change nothing that is ever recorded, so neither name can be shown true or false. `ProjectionLife.run` steps
  from the as-of month to the month before the search end and records at the first of the search end. That is
  everything REQ-MC-6.1 and 6.2 need. The configuration also has no "configured Retirement Date": the
  candidates are the Retirement Dates. The observable parts are written:
  `REQ-MC-6.1 the as-of month is simulated whole …` (the first month) and
  `REQ-MC-6.1 a state is recorded at the first of each candidate month and at no other month` (every month
  up to the last candidate is lived: the 401k grows by one month's deferral per record). Recommendation:
  reword to "steps every month from the as-of month to the month before the last candidate".

## Observations (no name affected)

- No slice in `Architecture/MonteCarlo/build-plan.md` names paying, after the Retirement Date, the annual
  employer contribution earned by working in December. The Projection Life carries the amount owed and its
  month in the state (`LifeState.employerContributionOwed`), and nothing reads it after the Retirement Date.
  The two names carried to slice 10 depend on that payment (`s6-carried.md`).
- `Deferrals.ageForLimit` is `year − birth year` (the age reached on the birthday in the year). The rules
  data says "a Person's age for a limit is the age reached by December 31 of the year". For a 1 January
  birthday, "attaining an age is the day before the birthday" (MonteCarloRules.md §8) would make the age
  one higher a year earlier. That row is stated for Social Security, so no name was raised. Flagged for the
  fixer in case it should apply to limits too.

## Build lead's rulings (fixer, 2026-12-18)

- The three names about a Retirement Date after the 1st of a month are **deleted** (unreachable: REQ-MC-12.1 makes
  every candidate Retirement Date the 1st of a month):
  `REQ-MC-3.4 a month is a working month exactly when its first day is before the Retirement Date: …`,
  `REQ-MC-3.4 with a Retirement Date after the 1st of a month, …`,
  `REQ-MC-3.6 REQ-MC-3.4 a Retirement Date of December 15 still pays …`.
- The two REQ-MC-6.1 "search range's last month" names are **deleted** (nothing a Projection Life records can show a
  step in that month): `REQ-MC-6.1 a Projection Life's first month is the as-of date's month and its last month is the
  search range's last month`, `REQ-MC-6.1 in a Projection Life salary deferrals are made in every month from the as-of
  month to the search range's last month, whatever Retirement Date is configured`.
- The annual employer contribution still owed after the Retirement Date is built in slice 8 (`s6-carried.md`).
