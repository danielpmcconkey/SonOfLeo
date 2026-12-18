# Slice 2 — step 9 concerns

## Name review applied (step 7)

Clauses the independent grader found uncovered that belong to other slices, skipped here per the
slice rulings:

- REQ-MC-5.5 "whatever its Retirement Date, policy or rules set — experiences the identical Future":
  slice 10. The REQ-MC-5.5 names kept here pin "Future n and its index, Peak and cumulative
  inflation are the same whatever else is generated", as the build plan cites 5.5 for.
- REQ-MC-5.8 "The FI test is run under the two configured values": the FI test's slice (spec section 12).
- REQ-MC-5.9 the income split by the Historical Assumption Set's yields (spec section 7's income split) and "Market
  history is an input file versioned with the Run": later slices.

Dropped: `REQ-MC-5.8 the exemplar configuration's two stock-bond values are one negative and one
positive`. It states a fact about a data file, not behaviour; the signs are validated at
configuration (slice 3).

## Step 9 (after reading the Src)

No committed name is aimed wrong. All 56 names have bodies. How some are reached:

- `REQ-MC-5.5 a Future's cumulative inflation in each month is the product … up to and including it`:
  `FutureTables.cumulativeInflation` holds the value at each month boundary: 1 at the as-of month's
  start, then one more entry for each month. The test reads "in month t" as "through month t", which
  is the (t + 1)th entry. The 1 at the as-of month's start is asserted too.
- `REQ-MC-5.2 each exemplar Assumption Set names its stated source and that source's stated
  publication date`: the Historical set has no publication date. Its stated date is its period,
  1954-01 to 2023-06, and the test checks that. For Vanguard, the date the data file states is the
  run's "as of September 30, 2026".
- `REQ-MC-5.3 REQ-MC-5.8 under each configured stock-bond value …`: the household configuration is
  slice 3's, so the test uses invented configured values, −0.3 and +0.4.
- "fails the Run before any Life is simulated" (the positive-semidefinite names): no Run exists yet
  (slice 14). The test reaches it at `LognormalGenerator.create`, which slice 14's validation calls.
  No Future can be generated without a generator.
- Monthly rates are compared within 5e-16, two units in the last place of 1.0. `twelfthRoot` (Newton)
  is not correctly rounded. For example, 1.025^(1/12) − 1 is one unit away from the correctly
  rounded value. That is a numerical tolerance, not a finding.
- Fat tails: the test sets persistence to 0, so that inflation is independent month to month and
  Student-t standard errors apply directly. At 5 degrees of freedom the kurtosis is 9, and a
  correlation's standard error is multiplied by √3.
