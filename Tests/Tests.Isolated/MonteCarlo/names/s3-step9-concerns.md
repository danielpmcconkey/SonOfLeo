# Slice 3 — step 9 concerns

## Clauses skipped at step 7 (owned by another slice)

- REQ-MC-2.1, "and the report names it" (an active Investment Account with no snapshot): the Run's
  report is slice 13's. No name here.
- REQ-MC-2.7, "the Run's report says so, naming the account" (a Roth account with no contribution
  basis): slice 13's. No name here.
- The parameter-uncertainty standard deviations are listed among the REQ-MC-3.22 items without a
  default; the requirement they serve is waived, so no name cites it.
- The two REQ-MC-2.1 no-snapshot names were merged into one (the grader's duplicate finding): the
  integrated `... is counted at zero` reads it through the real route; the isolated one was deleted.

## Names left failing: they cannot be reached honestly through slice 3's Src

1. `REQ-MC-3.22 the configured number of Lives is the number of Lives in each Future set`. There is no
   Future set in this slice's Src. The configuration holds `test.lives` (asserted by the exemplar
   test), but nothing here builds a Future set. This is reachable when the Future sets are built
   (slices 2 and 11). Either move the name to that slice or leave it failing until then.
2. `REQ-MC-3.3 REQ-MC-3.22 the configured age-21 benchmark marketplace premium is in the as-of date's
   dollars, grown by the Life's inflation from the as-of date`. The premium is held in today's dollars
   (`healthcare.benchmarkPremiumAge21Today`, `float<usdToday>`), and nothing in this slice grows it.
   The name may also be aimed wrong. `MonteCarloRules.md` §9.5 says the premium's growth is the
   configured medical trend, which suggests inflation plus the trend, not inflation alone. The
   healthcare slice (5) should own a reworded name, such as "grown from the as-of date by the Life's
   inflation and the medical trend (§9.5)". A ruling is needed.
3. `REQ-MC-3.3 REQ-MC-3.13 a consumer-price-indexed Floor Line's charge ... grown by the Life's inflation
   from the as-of date ...`. `Schedules.floorInMonth` and `RunTables.floorFor` hold consumer-price lines
   in today's dollars ("the Life inflates them"). No slice 3 function applies the Life's inflation, so
   the growth from the as-of date, as opposed to from the Retirement Date, cannot be observed until the
   Life exists (slices 6 and 8).
4. `REQ-MC-2.6 a taxable line with reported lots takes each lot's acquisition date as its holding
   period, so a lot acquired more than a year before the as-of date is long-term at the start`
5. `REQ-MC-2.6 a taxable line with reported lots has a lot acquired within the year before the as-of
   date short-term until one year after its acquisition date`
6. `REQ-MC-2.6 a taxable line without lots is short-term on the day before twelve months after the
   as-of date and long-term from twelve months after the as-of date`.
   For 4 to 6, the Src makes no long-term or short-term judgement. `StartState.lotsForHoldingPeriod`
   returns only acquisition dates (a line without lots becomes one lot acquired on the as-of date).
   Classifying a sale belongs to the slice that sells and taxes (REQ-MC-2.9, slices 4 and 8). There is
   an edge for that slice to honour: the spec says long-term *from* twelve months after the as-of
   date. Applying the tax-law "more than one year" rule to an as-of acquisition date would make it
   long-term only from the next day.
7. `REQ-MC-2.5 a ledger liability the configuration names as settled at the start reduces household
   cash at the start by the liability's Start State balance`
8. `REQ-MC-2.5 a ledger liability the configuration explicitly excludes neither reduces household cash
   nor appears as a Loan`.
   For 7 and 8, `HouseholdConfig` exposes household cash before settlement (`householdCash`) and the
   settled total (`settledLiabilities`) separately. No function gives household cash at the start
   net of what is settled, because that is the Projection Life's starting state (slice 6). Testing
   `settledLiabilities` alone would pass even if the subtraction were never made. The sibling `... named
   by a Loan is not settled from household cash at the start` is about which liabilities are settled,
   and it is tested through `settledLiabilities`.

## Notes on how names were reached (no name changed)

- REQ-MC-3.18: the rent names are read through `Schedules.rentByMonth`, which receives nothing before
  the Retirement Date. `RunTables.rent`, the month table a Life is likely to read, is *not* masked
  before the Retirement Date, unlike the Floor (`RunTables.floorFor`). Whoever builds the Life must
  mask it, or must read rent through `rentByMonth`. Nothing in this slice fails because of this.
- REQ-MC-3.22, the "search range" item: the search start has a default (REQ-MC-12.1), so the
  omission test omits only the search end. The value-used test shows that a given search start is
  used.
- REQ-MC-3.22, the medical trend, chained-CPI gap and real-wage differential: the value used is
  read through `RulesProjection.settings` with the configured economy, as the Run will read it. No
  slice 3 function joins the two.
- REQ-MC-3.1 Floor Line amount: the error names the item by position (`floor[4].monthlyToday`), not
  by the Floor Line's name. That is taken as naming the item.
- REQ-MC-3.2, a Person not found: the configuration also fails on the accounts that Person owns.
  The test asserts that the Person's own error is among the problems (`Assert.Contains`).
- REQ-MC-3.1, every required item: the test removes each item of the exemplar in turn. It treats
  as optional only the items the spec defaults or makes optional, plus items a household may lack.
  Each other item (252 of them) must fail alone, with `HouseholdItemMissing` naming it. An account's
  kind fails with `HouseholdAccountKindMissing`, which names the account.
