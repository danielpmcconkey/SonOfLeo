# Slice 2 — tests failing against the Src (step 11)

Two of the 56 slice-2 tests fail. Neither test is weakened and neither Src is changed.

## `REQ-MC-5.2 an Assumption Set missing a listed parameter fails, naming the set and the parameter`

- **Setup:** the embedded Assumption Sets file with Vanguard's `bonds.volatility` removed, read by
  `MonteCarloDataConverters.readAssumptionSets`. (The test's first vector passes: an invented set with
  no stock-return convention fails with `AssumptionSetConventionMissing("Invented", "the stock return")`.)
- **Observed:** a generic JSON error, `Failed to deserialize JSON string into type
  …AssumptionSetsInput. Missing field for record type …AssetAssumptionsInput: volatility`. It does not
  say which set or which asset class.
- **Expected:** a failure that names the set (Vanguard) and the parameter (the bond volatility).
- **Src or spec: Src.** REQ-MC-5.2 lists the parameters every set gives, and the slice ruling says a
  set missing one fails, naming it. The reader fails, but its message names only the record type's
  field. There are four sets and two assets with a `volatility`, so the user cannot tell which one is
  missing. No `MonteCarloError` case exists for a missing parameter. Because none exists, the test
  checks the message text rather than a typed case. When a case is added, the test should match it.

## `REQ-MC-5.2 a value filled from an outside source is marked filled and names that source`

- **Observed:** the six income yields of Vanguard, J.P. Morgan and BlackRock have
  `filledFrom = "current"`.
- **Expected:** each names the outside source the data file states. For stock yields that is
  "S&P Dow Jones Indices, S&P 500 monthly factsheet". For bond yields it is "iShares Core U.S.
  Aggregate Bond ETF (AGG)". Both are in `Specs/Data/MonteCarloAssumptionSets.md`, "Current income
  yields".
- **Src or spec: Src, most likely.** REQ-MC-5.2 says a value is filled "from a named other set or a
  named outside source". The embedded JSON, derived from the md, keeps the md's table label
  "(current)" but drops the source names the md gives. So the report (spec section 14) can say only
  "current". If Hobson rules that "current" is enough to name the md's current-yields section, this
  is a spec clarification instead. The test's expectation would then change by that ruling, not by
  this agent.
